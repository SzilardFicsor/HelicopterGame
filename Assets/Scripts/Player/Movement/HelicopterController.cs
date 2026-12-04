using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Arcade helicopter controller (Rigidbody + new Input System) with an engine / RPM system.
///
/// MOUSE  = moves the camera / aim direction. The helicopter turns to follow the aim.
/// WASD   = move forward / left / back / right relative to the helicopter's heading.
/// Ascend / Descend = vertical movement.
///
/// ENGINE
///  - EngineRpm is 0..1. Off = 0, idle/hover = idleRpm (0.5), full forward/up speed = 1.
///  - Lift and control come from the RPM. Engine off (or stalled) = no lift, the heli falls.
///  - Other scripts control the engine with StartEngine(), StopEngine() and StallEngine().
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class HelicopterController : MonoBehaviour
{
    [System.Serializable]
    public struct AxisSettings
    {
        [Tooltip("Top speed on this axis (m/s).")]
        public float maxSpeed;
        [Tooltip("How fast speed builds up while the input is held (m/s²).")]
        public float acceleration;
        [Tooltip("How fast speed bleeds off when the input is released (m/s²). Lower = floatier.")]
        public float deceleration;

        public AxisSettings(float maxSpeed, float acceleration, float deceleration)
        {
            this.maxSpeed = maxSpeed;
            this.acceleration = acceleration;
            this.deceleration = deceleration;
        }
    }

    public enum EngineState
    {
        Off,        // rpm spins down to 0, no control, no lift once rpm is low enough
        Starting,   // rpm spinning up to idle
        Running,    // normal flight, rpm follows the player's demand
        Stalled     // rpm temporarily dropped, little or no lift
    }

    // ------------------------------------------------------------------ INPUT
    [Header("Input (drag actions from your Input Actions asset)")]
    [Tooltip("Vector2 - WASD.")]
    [SerializeField] private InputActionReference moveAction;
    [Tooltip("Vector2 - Mouse delta.")]
    [SerializeField] private InputActionReference lookAction;
    [Tooltip("Button/float - Space.")]
    [SerializeField] private InputActionReference ascendAction;
    [Tooltip("Button/float - Left Ctrl (or Shift).")]
    [SerializeField] private InputActionReference descendAction;
    [Tooltip("Locks the cursor. Esc releases it, clicking locks it again.")]
    [SerializeField] private bool lockCursor = true;

    // --------------------------------------------------------------- MOVEMENT
    [Header("Movement - per direction")]
    [SerializeField] private AxisSettings forwardAxis = new AxisSettings(25f, 10f, 4f);
    [SerializeField] private AxisSettings backwardAxis = new AxisSettings(12f, 8f, 5f);
    [SerializeField] private AxisSettings rightAxis = new AxisSettings(14f, 8f, 4f);
    [SerializeField] private AxisSettings leftAxis = new AxisSettings(14f, 8f, 4f);
    [SerializeField] private AxisSettings upAxis = new AxisSettings(8f, 6f, 5f);
    [SerializeField] private AxisSettings downAxis = new AxisSettings(10f, 8f, 6f);

    // ----------------------------------------------------------------- ENGINE
    [Header("Engine - Start / Stop")]
    [Tooltip("If true the engine is already running at idle when the scene starts. " +
             "If false the heli sits dead until something calls StartEngine().")]
    [SerializeField] private bool startWithEngineOn = false;

    [Tooltip("RPM the engine settles at with no input (hover). Start-up kicks to this value.")]
    [Range(0.2f, 0.9f)]
    [SerializeField] private float idleRpm = 0.5f;

    [Tooltip("Default start-up speed in RPM per second (0.25 = 2 seconds from 0 to idle). " +
             "StartEngine(speed) can override this.")]
    [SerializeField] private float defaultStartupSpeed = 0.25f;

    [Tooltip("Default spin-down speed in RPM per second after StopEngine().")]
    [SerializeField] private float defaultShutdownSpeed = 0.15f;

    [Header("Engine - Load (what the player does moves the RPM)")]
    [Tooltip("How fast RPM climbs toward the demanded value (RPM per second).")]
    [SerializeField] private float rpmRiseSpeed = 0.8f;
    [Tooltip("How fast RPM drops toward the demanded value (RPM per second).")]
    [SerializeField] private float rpmFallSpeed = 0.5f;

    [Tooltip("How much full-speed travel in each direction pushes RPM toward 1. 1 = reaches 1.0.")]
    [Range(0f, 1f)][SerializeField] private float forwardRpmWeight = 1f;
    [Range(0f, 1f)][SerializeField] private float upRpmWeight = 1f;
    [Range(0f, 1f)][SerializeField] private float sideRpmWeight = 0.6f;
    [Range(0f, 1f)][SerializeField] private float backwardRpmWeight = 0.5f;

    [Tooltip("RPM removed while descending at full rate. Is clamped so RPM never drops below 'Full Lift Rpm' from descending alone.")]
    [Range(0f, 0.5f)][SerializeField] private float descendRpmDrop = 0.1f;

    [Header("Engine - Lift & Control")]
    [Tooltip("At or above this RPM there is full lift and full control.")]
    [Range(0.1f, 0.9f)][SerializeField] private float fullLiftRpm = 0.4f;
    [Tooltip("At or below this RPM there is no lift and no control (free fall).")]
    [Range(0f, 0.8f)][SerializeField] private float noLiftRpm = 0.2f;
    [Tooltip("Gravity multiplier while the heli has no lift.")]
    [SerializeField] private float gravityMultiplier = 1f;
    [SerializeField] private float maxFallSpeed = 40f;
    [Tooltip("Horizontal air drag (m/s²) when there is no power. Scaled by how much lift is missing.")]
    [SerializeField] private float unpoweredDrag = 2f;
    [Tooltip("Extra braking (m/s²) when lift comes back while falling faster than the normal descent speed.")]
    [SerializeField] private float fallRecoveryDeceleration = 15f;

    [Header("Engine - Stall")]
    [Tooltip("RPM the engine drops to during a stall (unless StallEngine passes its own).")]
    [Range(0f, 0.5f)][SerializeField] private float stallRpm = 0.1f;
    [Tooltip("How fast RPM falls into the stall (RPM per second).")]
    [SerializeField] private float stallFallSpeed = 1.5f;
    [Tooltip("How fast RPM climbs back after the stall ends (RPM per second).")]
    [SerializeField] private float stallRecoverSpeed = 0.5f;

    // ---------------------------------------------------------- DAMAGE SYSTEM

    [Header("Damage System")]
    [SerializeField] private HealthComponent healthComponent;

    [Range(0f, 1f)]
    [SerializeField] private float sluggishHealthThreshold = 0.75f;

    [Range(0f, 1f)]
    [SerializeField] private float stallHealthThreshold = 0.50f;

    [Range(0f, 1f)]
    [SerializeField] private float criticalHealthThreshold = 0.20f;

    [Header("Sluggish Controls")]
    [Range(0.1f, 1f)]
    [SerializeField] private float damagedSpeedMultiplier = 0.7f;

    [Range(0.1f, 1f)]
    [SerializeField] private float damagedAccelerationMultiplier = 0.5f;

    [Range(0.1f, 1f)]
    [SerializeField] private float damagedTurningMultiplier = 0.55f;

    [Header("Random Engine Stalling (low health)")]
    [Tooltip("Seconds between random stalls while health is under the stall threshold.")]
    [SerializeField] private Vector2 stallInterval = new Vector2(8f, 18f);
    [Tooltip("How long a stall lasts (also the default for StallEngine()).")]
    [SerializeField] private Vector2 stallDuration = new Vector2(1.5f, 3.5f);

    [Header("Critical Damage - Spiral")]
    [SerializeField] private float criticalDescentSpeed = 8f;
    [SerializeField] private float criticalSpiralSpeed = 5f;
    [SerializeField] private float criticalSpiralRate = 100f;
    [SerializeField] private float criticalSpinSpeed = 540f;
    [SerializeField] private float criticalSpinAcceleration = 180f;
    [Tooltip("RPM per second the engine winds down at when the heli is destroyed.")]
    [SerializeField] private float criticalSpinDownSpeed = 0.2f;

    private bool isSluggish;
    private bool isCritical;

    private float stallCooldown;

    private float criticalSpinAngle;
    private float currentCriticalSpinSpeed;

    private Quaternion modelBaseRotation;

    [Header("Movement - feel")]
    [Tooltip("Smooths the raw key input. Higher = floatier, less twitchy.")]
    [SerializeField] private float inputSmoothTime = 0.06f;
    [Tooltip("Multiplier on braking when you press the opposite direction. 1 = normal.")]
    [SerializeField] private float counterThrustMultiplier = 1f;
    [Tooltip("ANTICIPATION: how long thrust takes to ramp up/reverse after you change input. " +
             "The heli tilts immediately, then the speed change follows. 0 = no delay, 0.15-0.3 = clear lean-before-move.")]
    [SerializeField] private float thrustDelay = 0.15f;
    [Tooltip("Speed difference (m/s) over which thrust fades out as you near your target speed. " +
             "Also controls how long the 'accelerating' tilt lasts before settling into the cruise tilt.")]
    [SerializeField] private float thrustEaseSpeed = 2f;

    // -------------------------------------------------------------- ROTATION
    [Header("Aim (mouse moves the camera, heli follows)")]
    [Tooltip("Degrees per mouse count. Mouse delta is not frame-rate scaled.")]
    [SerializeField] private Vector2 lookSensitivity = new Vector2(0.08f, 0.08f);
    [SerializeField] private bool invertY = false;
    [Tooltip("How far the camera/aim can look up.")]
    [SerializeField] private float lookPitchUp = 35f;
    [Tooltip("How far the camera/aim can look down.")]
    [SerializeField] private float lookPitchDown = 50f;

    [Header("Helicopter body following the aim")]
    [Tooltip("Time for the heli to catch up with the aim direction. Higher = heavier, floatier turning.")]
    [SerializeField] private float yawSmoothTime = 0.15f;
    [Tooltip("Hard cap on turn speed (deg/s).")]
    [SerializeField] private float maxYawSpeed = 220f;
    [Tooltip("Max nose-up angle of the heli body when you aim up.")]
    [SerializeField] private float bodyPitchUp = 15f;
    [Tooltip("Max nose-down angle of the heli body when you aim down.")]
    [SerializeField] private float bodyPitchDown = 12f;
    [SerializeField] private float pitchSmoothTime = 0.12f;

    // ---------------------------------------------------------------- VISUALS
    [Header("Visual tilt - driven by input / commanded acceleration")]
    [Tooltip("Child transform holding the mesh. Tilt and bob are applied here so physics stay clean.")]
    [SerializeField] private Transform modelRoot;
    [Tooltip("Nose-DOWN angle while speeding up forward.")]
    [SerializeField] private float accelPitchTilt = 16f;
    [Tooltip("Nose-UP angle while slowing down (or accelerating backward). Make this bigger than the cruise tilt so braking visibly pitches the nose up.")]
    [SerializeField] private float brakePitchTilt = 20f;
    [Tooltip("Roll angle while accelerating sideways. Also used to counter-tilt when braking a sideways drift.")]
    [SerializeField] private float accelBank = 16f;
    [Tooltip("Small steady nose-down tilt while cruising forward at full speed.")]
    [SerializeField] private float cruisePitchTilt = 6f;
    [Tooltip("Small steady roll while drifting sideways at full speed.")]
    [SerializeField] private float cruiseBank = 4f;
    [Tooltip("Extra roll into turns, based on turn speed.")]
    [SerializeField] private float turnBank = 12f;
    [Tooltip("How quickly the visual tilt follows its target. Higher = snappier lean (leads the thrust more clearly).")]
    [SerializeField] private float tiltResponse = 7f;

    [Header("Hover feel (fades out with engine power)")]
    [Tooltip("Hover bob height in metres.")]
    [SerializeField] private float bobAmplitude = 0.12f;
    [Tooltip("Hover bob cycles per second.")]
    [SerializeField] private float bobFrequency = 0.6f;
    [Tooltip("Small constant pitch/roll wobble in degrees.")]
    [SerializeField] private float swayAngle = 0.8f;

    // ----------------------------------------------------------------- STATE

    private Vector2 LookInput;
    private Rigidbody rb;

    // Aim (what the mouse controls). Pitch: positive = looking UP.
    private float aimYaw;
    private float aimPitch;

    // Heli body (follows the aim)
    private float bodyYaw, bodyYawVelocity;
    private float bodyPitch, bodyPitchVelocity;

    private Vector2 smoothedMove, moveSmoothVelocity;
    private float smoothedVertical, verticalSmoothVelocity;

    // Thrust ramp (per axis) - this is what delays the real acceleration behind the tilt
    private float thrustX, thrustXVelocity;
    private float thrustZ, thrustZVelocity;

    // Commanded acceleration, -1..1. Drives the visual tilt immediately.
    private float accelCmdX, accelCmdZ;

    private Vector3 localVelocity; // x = right, y = up, z = forward (relative to body yaw)
    private Vector3 modelBasePosition;

    // Engine runtime
    private float engineRpm;
    private float activeStartupSpeed;
    private float activeShutdownSpeed;
    private float activeStallRpm;
    private float stallTimer;
    private bool recoveringFromStall;

    // ----------------------------------------------------- PUBLIC READ-OUTS
    /// <summary>Where the player is looking/aiming (yaw, degrees). Camera follows this.</summary>
    public float AimYaw => aimYaw;
    /// <summary>Where the player is looking/aiming (pitch, degrees, positive = up).</summary>
    public float AimPitch => aimPitch;
    /// <summary>World-space direction the player is aiming.</summary>
    public Vector3 AimDirection => Quaternion.Euler(-aimPitch, aimYaw, 0f) * Vector3.forward;
    /// <summary>The helicopter body's actual heading (lags behind the aim).</summary>
    public float Yaw => bodyYaw;
    public Vector3 LocalVelocity => localVelocity;

    /// <summary>Engine RPM, 0..1. 0 = off, idleRpm = hover, 1 = full speed forward/up.</summary>
    public float EngineRpm => engineRpm;
    public EngineState CurrentEngineState { get; private set; } = EngineState.Off;
    /// <summary>True while the engine is starting, running or stalled (i.e. not switched off).</summary>
    public bool IsEngineOn => CurrentEngineState != EngineState.Off;
    public bool IsStalled => CurrentEngineState == EngineState.Stalled;
    /// <summary>0..1 how much lift/control the current RPM gives. 0 = free fall.</summary>
    public float LiftFactor => Mathf.Clamp01(Mathf.InverseLerp(noLiftRpm, fullLiftRpm, engineRpm));

    public Vector3 Velocity
    {
        get
        {
#if UNITY_6000_0_OR_NEWER
            return rb.linearVelocity;
#else
            return rb.velocity;
#endif
        }
        private set
        {
#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = value;
#else
            rb.velocity = value;
#endif
        }
    }

    /// <summary>Fired when a stall begins (existing event, kept for your audio/UI).</summary>
    public event Action OnStallEvent;
    /// <summary>Fired whenever the engine state changes (Off / Starting / Running / Stalled).</summary>
    public event Action<EngineState> OnEngineStateChanged;

    // ---------------------------------------------------------- ENGINE API
    /// <summary>
    /// Starts the engine. RPM spins up from where it is to idleRpm at 'startupSpeed' (RPM per second),
    /// then the heli is in normal flight. Lift and control fade in as RPM rises.
    /// Does nothing if the engine is already on. Pass nothing to use the default speed.
    /// </summary>
    public void StartEngine(float startupSpeed = -1f)
    {
        if (isCritical) return;
        if (CurrentEngineState != EngineState.Off) return;

        activeStartupSpeed = startupSpeed > 0f ? startupSpeed : defaultStartupSpeed;
        recoveringFromStall = false;
        SetEngineState(EngineState.Starting);
    }

    /// <summary>Switches the engine off. Control is lost immediately, RPM winds down and the heli falls.</summary>
    public void StopEngine(float spinDownSpeed = -1f)
    {
        activeShutdownSpeed = spinDownSpeed > 0f ? spinDownSpeed : defaultShutdownSpeed;
        stallTimer = 0f;
        recoveringFromStall = false;
        SetEngineState(EngineState.Off);
    }

    /// <summary>
    /// Temporarily drops the RPM (and with it lift and control), then recovers.
    /// duration &lt; 0 = random value from 'stallDuration'. stallToRpm &lt; 0 = use 'stallRpm'.
    /// Only works while the engine is running (or already stalled, which extends the stall).
    /// </summary>
    public void StallEngine(float duration = -1f, float stallToRpm = -1f)
    {
        if (isCritical) return;
        if (CurrentEngineState != EngineState.Running && CurrentEngineState != EngineState.Stalled) return;

        float d = duration > 0f ? duration : UnityEngine.Random.Range(stallDuration.x, stallDuration.y);
        activeStallRpm = stallToRpm >= 0f ? Mathf.Clamp01(stallToRpm) : stallRpm;

        if (CurrentEngineState == EngineState.Stalled)
        {
            stallTimer = Mathf.Max(stallTimer, d);
            return;
        }

        stallTimer = d;
        SetEngineState(EngineState.Stalled);
        OnStallEvent?.Invoke();
    }

    private void SetEngineState(EngineState newState)
    {
        if (CurrentEngineState == newState) return;
        CurrentEngineState = newState;
        OnEngineStateChanged?.Invoke(newState);
    }

    // ------------------------------------------------------------- LIFECYCLE
    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.useGravity = false;                                  // gravity is applied manually when there is no lift
        rb.constraints = RigidbodyConstraints.FreezeRotation; // rotation is driven by this script
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
#if UNITY_6000_0_OR_NEWER
        rb.linearDamping = 0f;
#else
        rb.drag = 0f;
#endif

        aimYaw = bodyYaw = transform.eulerAngles.y;
        if (modelRoot != null)
        {
            modelBasePosition = modelRoot.localPosition;
            modelBaseRotation = modelRoot.localRotation;
        }

        activeStartupSpeed = defaultStartupSpeed;
        activeShutdownSpeed = defaultShutdownSpeed;
        activeStallRpm = stallRpm;

        if (startWithEngineOn)
        {
            engineRpm = idleRpm;
            CurrentEngineState = EngineState.Running;
        }
        else
        {
            engineRpm = 0f;
            CurrentEngineState = EngineState.Off;
        }
    }

    private void Start()
    {
        if (lockCursor)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private void OnEnable()
    {
        Enable(moveAction); Enable(lookAction); Enable(ascendAction); Enable(descendAction);
        if (healthComponent == null)
            healthComponent = GetComponent<HealthComponent>();

        if (healthComponent != null)
        {
            healthComponent.OnDamageEvent += HandleHealthChanged;
            healthComponent.OnDeathEvent += HealthComponent_OnDeathEvent;
        }
    }

    private void OnDisable()
    {
        Disable(moveAction); Disable(lookAction); Disable(ascendAction); Disable(descendAction);
        if (healthComponent != null)
        {
            healthComponent.OnDamageEvent -= HandleHealthChanged;
            healthComponent.OnDeathEvent -= HealthComponent_OnDeathEvent;
        }
    }

    private void OnValidate()
    {
        inputSmoothTime = Mathf.Max(0f, inputSmoothTime);
        thrustDelay = Mathf.Max(0f, thrustDelay);
        thrustEaseSpeed = Mathf.Max(0.01f, thrustEaseSpeed);
        yawSmoothTime = Mathf.Max(0.001f, yawSmoothTime);
        pitchSmoothTime = Mathf.Max(0.001f, pitchSmoothTime);
        maxYawSpeed = Mathf.Max(1f, maxYawSpeed);
        counterThrustMultiplier = Mathf.Max(0f, counterThrustMultiplier);

        // Keep the engine numbers consistent: noLift < fullLift <= idle, and descending never cuts lift.
        fullLiftRpm = Mathf.Min(fullLiftRpm, idleRpm);
        noLiftRpm = Mathf.Min(noLiftRpm, fullLiftRpm - 0.01f);
        descendRpmDrop = Mathf.Clamp(descendRpmDrop, 0f, Mathf.Max(0f, idleRpm - fullLiftRpm));
        defaultStartupSpeed = Mathf.Max(0.01f, defaultStartupSpeed);
        defaultShutdownSpeed = Mathf.Max(0.01f, defaultShutdownSpeed);
        rpmRiseSpeed = Mathf.Max(0.01f, rpmRiseSpeed);
        rpmFallSpeed = Mathf.Max(0.01f, rpmFallSpeed);
        stallFallSpeed = Mathf.Max(0.01f, stallFallSpeed);
        stallRecoverSpeed = Mathf.Max(0.01f, stallRecoverSpeed);
    }

    private void HandleHealthChanged(float arg1)
    {
        if (isCritical) return;

        float healthPercent = healthComponent.CurrentHealth / healthComponent.MaxHealth;

        isSluggish = healthPercent <= sluggishHealthThreshold;

        //if (healthPercent <= criticalHealthThreshold)
        //{
        //    if (!isCritical)
        //        StartCriticalDamage();

        //    return;
        //}

        if (healthPercent <= stallHealthThreshold && stallCooldown <= 0f)
            stallCooldown = UnityEngine.Random.Range(stallInterval.x, stallInterval.y);
    }

    private void HealthComponent_OnDeathEvent()
    {
        StartCriticalDamage();
    }

    private void StartCriticalDamage()
    {
        isCritical = true;

        stallTimer = 0f;
        recoveringFromStall = false;

        currentCriticalSpinSpeed = 0f;
        criticalSpinAngle = 0f;

        // Clear normal flight inputs and thrust.
        smoothedMove = Vector2.zero;
        smoothedVertical = 0f;

        thrustX = 0f;
        thrustZ = 0f;

        accelCmdX = 0f;
        accelCmdZ = 0f;

        // Engine winds down as the heli goes down.
        StopEngine(criticalSpinDownSpeed);
    }

    /// <summary>Random stalls at low health. Goes through the same StallEngine() other scripts use.</summary>
    private void UpdateRandomStalling(float dt)
    {
        if (healthComponent == null || !isSluggish || CurrentEngineState != EngineState.Running)
            return;

        float healthPercent = healthComponent.CurrentHealth / healthComponent.MaxHealth;
        if (healthPercent > stallHealthThreshold)
            return;

        stallCooldown -= dt;

        if (stallCooldown <= 0f)
        {
            StallEngine();
            stallCooldown = UnityEngine.Random.Range(stallInterval.x, stallInterval.y);
        }
    }

    // ---------------------------------------------------------------- ENGINE
    private void UpdateEngine(float dt)
    {
        float targetRpm;
        float rate;

        switch (CurrentEngineState)
        {
            case EngineState.Off:
                targetRpm = 0f;
                rate = activeShutdownSpeed;
                break;

            case EngineState.Starting:
                targetRpm = idleRpm;
                rate = activeStartupSpeed;
                break;

            case EngineState.Stalled:
                targetRpm = activeStallRpm;
                rate = stallFallSpeed;

                stallTimer -= dt;
                if (stallTimer <= 0f)
                {
                    recoveringFromStall = true;
                    SetEngineState(EngineState.Running);
                }
                break;

            default: // Running
                targetRpm = ComputeRunningTargetRpm();
                rate = recoveringFromStall
                    ? stallRecoverSpeed
                    : (targetRpm > engineRpm ? rpmRiseSpeed : rpmFallSpeed);
                break;
        }

        engineRpm = Mathf.MoveTowards(engineRpm, targetRpm, rate * dt);

        if (CurrentEngineState == EngineState.Starting && engineRpm >= idleRpm - 0.001f)
        {
            engineRpm = idleRpm;
            SetEngineState(EngineState.Running);
        }

        if (recoveringFromStall && CurrentEngineState == EngineState.Running && engineRpm >= targetRpm - 0.01f)
            recoveringFromStall = false;
    }

    /// <summary>
    /// RPM the player is asking for: idle + (how hard / fast they go forward, up, sideways or back),
    /// minus a bit while descending. Uses both input and actual speed so RPM reacts immediately
    /// and fades as the heli slows down.
    /// </summary>
    private float ComputeRunningTargetRpm()
    {
        float s = isSluggish ? damagedSpeedMultiplier : 1f; // "full speed" is relative to what the damaged heli can do

        float fwd = DirectionalLoad(smoothedMove.y, localVelocity.z, forwardAxis.maxSpeed * s);
        float back = DirectionalLoad(-smoothedMove.y, -localVelocity.z, backwardAxis.maxSpeed * s);
        float right = DirectionalLoad(smoothedMove.x, localVelocity.x, rightAxis.maxSpeed * s);
        float left = DirectionalLoad(-smoothedMove.x, -localVelocity.x, leftAxis.maxSpeed * s);
        float up = DirectionalLoad(smoothedVertical, localVelocity.y, upAxis.maxSpeed * s);
        float down = DirectionalLoad(-smoothedVertical, -localVelocity.y, downAxis.maxSpeed * s);

        float load = Mathf.Max(
            fwd * forwardRpmWeight,
            back * backwardRpmWeight,
            Mathf.Max(right, left) * sideRpmWeight,
            up * upRpmWeight);

        load = Mathf.Clamp01(load);

        return Mathf.Clamp01(idleRpm + load * (1f - idleRpm) - down * descendRpmDrop);
    }

    private static float DirectionalLoad(float input, float velocity, float maxSpeed)
    {
        float speedFraction = maxSpeed > 0.01f ? velocity / maxSpeed : 0f;
        return Mathf.Clamp01(Mathf.Max(input, speedFraction));
    }

    // ---------------------------------------------------------------- UPDATE
    // Mouse delta is a per-frame value, so we read and accumulate it in Update.
    private void Look_canceled(UnityEngine.InputSystem.InputAction.CallbackContext obj) { LookInput = Vector2.zero; }
    private void Look_performed(UnityEngine.InputSystem.InputAction.CallbackContext obj)
    {
        LookInput = obj.ReadValue<Vector2>();
    }

    private void Update()
    {
        HandleCursor();

        Vector2 look = Vector2.zero;
        bool cursorOk = !lockCursor || Cursor.lockState == CursorLockMode.Locked;
        if (cursorOk && lookAction != null) look = lookAction.action.ReadValue<Vector2>();

        aimYaw += look.x * lookSensitivity.x;
        aimPitch += look.y * lookSensitivity.y * (invertY ? -1f : 1f);
        aimPitch = Mathf.Clamp(aimPitch, -lookPitchDown, lookPitchUp);

        UpdateVisuals(Time.deltaTime);
    }

    private AxisSettings ScaleAxis(
        AxisSettings axis,
        float speedMultiplier,
        float accelerationMultiplier)
    {
        return new AxisSettings(
            axis.maxSpeed * speedMultiplier,
            axis.acceleration * accelerationMultiplier,
            axis.deceleration * accelerationMultiplier
        );
    }

    private void CriticalFlightUpdate(float dt)
    {
        // Accelerate the visual spin.
        currentCriticalSpinSpeed = Mathf.MoveTowards(
            currentCriticalSpinSpeed,
            criticalSpinSpeed,
            criticalSpinAcceleration * dt
        );

        // Maintain horizontal movement while steering it into a spiral.
        Vector3 horizontalVelocity = new Vector3(
            Velocity.x,
            0f,
            Velocity.z
        );

        if (horizontalVelocity.magnitude < 0.5f)
            horizontalVelocity = transform.forward * criticalSpiralSpeed;

        horizontalVelocity = Quaternion.Euler(
            0f,
            criticalSpiralRate * dt,
            0f
        ) * horizontalVelocity;

        // Override normal flight control and force descent.
        Velocity = new Vector3(
            horizontalVelocity.x,
            -criticalDescentSpeed,
            horizontalVelocity.z
        );
    }

    // ----------------------------------------------------------- FIXEDUPDATE
    private void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;

        // Critical damage overrides all normal flight movement.
        if (isCritical)
        {
            UpdateEngine(dt); // keeps the RPM winding down (for audio)
            CriticalFlightUpdate(dt);
            return;
        }

        UpdateRandomStalling(dt);
        UpdateEngine(dt);

        // How much lift / control the engine currently gives (0 = none, 1 = full).
        float power = LiftFactor;
        bool controlEnabled = CurrentEngineState != EngineState.Off;

        // 1) Read + smooth input (ignored while the engine is off)
        Vector2 rawMove = (controlEnabled && moveAction != null)
            ? Vector2.ClampMagnitude(moveAction.action.ReadValue<Vector2>(), 1f)
            : Vector2.zero;
        float rawVertical = controlEnabled
            ? Mathf.Clamp(ReadFloat(ascendAction) - ReadFloat(descendAction), -1f, 1f)
            : 0f;

        smoothedMove = Vector2.SmoothDamp(smoothedMove, rawMove, ref moveSmoothVelocity, inputSmoothTime, Mathf.Infinity, dt);
        smoothedVertical = Mathf.SmoothDamp(smoothedVertical, rawVertical, ref verticalSmoothVelocity, inputSmoothTime, Mathf.Infinity, dt);

        // 2) Body follows the aim: yaw fully, pitch only a limited amount. Both fade out with engine power.
        float turnMultiplier = (isSluggish ? damagedTurningMultiplier : 1f) * power;

        if (turnMultiplier > 0.01f)
        {
            bodyYaw = Mathf.SmoothDampAngle(
                bodyYaw,
                aimYaw,
                ref bodyYawVelocity,
                yawSmoothTime / turnMultiplier,
                maxYawSpeed * turnMultiplier,
                dt
            );
        }
        else
        {
            bodyYawVelocity = 0f;
        }

        float desiredBodyPitch = Mathf.Clamp(aimPitch, -bodyPitchDown, bodyPitchUp) * power;
        bodyPitch = Mathf.SmoothDamp(bodyPitch, desiredBodyPitch, ref bodyPitchVelocity, pitchSmoothTime, Mathf.Infinity, dt);
        rb.MoveRotation(Quaternion.Euler(-bodyPitch, bodyYaw, 0f));

        // 3) Velocity in yaw-local space (real rigidbody velocity is read every step, so collisions feed back)
        Quaternion yawRot = Quaternion.Euler(0f, bodyYaw, 0f);
        Vector3 local = Quaternion.Inverse(yawRot) * Velocity;

        float speedMultiplier = (isSluggish ? damagedSpeedMultiplier : 1f) * power;
        float accelerationMultiplier = (isSluggish ? damagedAccelerationMultiplier : 1f) * power;

        AxisSettings effectiveRight = ScaleAxis(rightAxis, speedMultiplier, accelerationMultiplier);
        AxisSettings effectiveLeft = ScaleAxis(leftAxis, speedMultiplier, accelerationMultiplier);
        AxisSettings effectiveForward = ScaleAxis(forwardAxis, speedMultiplier, accelerationMultiplier);
        AxisSettings effectiveBackward = ScaleAxis(backwardAxis, speedMultiplier, accelerationMultiplier);
        AxisSettings effectiveUp = ScaleAxis(upAxis, speedMultiplier, accelerationMultiplier);
        AxisSettings effectiveDown = ScaleAxis(downAxis, speedMultiplier, accelerationMultiplier);

        local.x = StepWithThrust(local.x, smoothedMove.x, effectiveRight, effectiveLeft,
            ref thrustX, ref thrustXVelocity, out accelCmdX, dt);

        local.z = StepWithThrust(local.z, smoothedMove.y, effectiveForward, effectiveBackward,
            ref thrustZ, ref thrustZVelocity, out accelCmdZ, dt);

        // Vertical: player control is scaled by lift, missing lift becomes gravity.
        ComputeTargetAndRate(local.y, smoothedVertical, effectiveUp, effectiveDown,
            out float targetY, out float rateY);

        // Lift came back while falling faster than a normal descent: brake harder.
        if (local.y < -effectiveDown.maxSpeed)
            rateY = Mathf.Max(rateY, fallRecoveryDeceleration);

        local.y = Mathf.MoveTowards(local.y, targetY, rateY * power * dt);

        if (power < 1f)
        {
            float missingLift = 1f - power;

            local.y -= -Physics.gravity.y * gravityMultiplier * missingLift * dt;
            local.y = Mathf.Max(local.y, -maxFallSpeed);

            // No power = no thrust, so air drag slowly bleeds off horizontal speed.
            float drag = unpoweredDrag * missingLift * dt;
            local.x = Mathf.MoveTowards(local.x, 0f, drag);
            local.z = Mathf.MoveTowards(local.z, 0f, drag);
        }

        localVelocity = local;
        Velocity = yawRot * local;
    }

    // ------------------------------------------------------------- MOVEMENT
    /// <summary>
    /// Works out the speed the input is asking for and how fast we may change speed.
    /// 'pos' is the +axis (right/forward/up), 'neg' is the -axis (left/back/down).
    /// </summary>
    private void ComputeTargetAndRate(float current, float input, AxisSettings pos, AxisSettings neg,
                                      out float target, out float rate)
    {
        if (Mathf.Abs(input) < 0.001f)
        {
            // No input: drift to a stop using the deceleration of the direction we're moving in.
            target = 0f;
            rate = current >= 0f ? pos.deceleration : neg.deceleration;
            return;
        }

        bool wantsPositive = input > 0f;
        AxisSettings wanted = wantsPositive ? pos : neg;
        target = input * wanted.maxSpeed;

        bool opposing = Mathf.Abs(current) > 0.05f && (current > 0f) != wantsPositive;
        if (opposing)
        {
            // Pushing against current motion: brake and thrust the other way.
            AxisSettings moving = current > 0f ? pos : neg;
            rate = (wanted.acceleration + moving.deceleration) * counterThrustMultiplier;
        }
        else if (Mathf.Abs(target) < Mathf.Abs(current))
        {
            rate = wanted.deceleration; // easing off the stick
        }
        else
        {
            rate = wanted.acceleration;
        }
    }

    /// <summary>
    /// One horizontal axis. 'accelCmd' (-1..1) is the acceleration the player is asking for RIGHT NOW,
    /// and drives the visual tilt. The real acceleration uses 'thrust', which follows accelCmd with a
    /// delay (thrustDelay). That delay is what makes the heli lean first and move second.
    /// </summary>
    private float StepWithThrust(float current, float input, AxisSettings pos, AxisSettings neg,
                                 ref float thrust, ref float thrustVelocity, out float accelCmd, float dt)
    {
        ComputeTargetAndRate(current, input, pos, neg, out float target, out float rate);

        float diff = target - current;
        accelCmd = Mathf.Clamp(diff / thrustEaseSpeed, -1f, 1f);

        thrust = Mathf.SmoothDamp(thrust, accelCmd, ref thrustVelocity, thrustDelay, Mathf.Infinity, dt);

        float next = current + thrust * rate * dt;

        // Don't overshoot the target when moving toward it
        if (diff > 0f) next = Mathf.Min(next, target);
        else if (diff < 0f) next = Mathf.Max(next, target);
        if (Mathf.Abs(target - next) < 0.02f) next = target;

        // Never exceed max speed (but don't fight outside forces that already pushed us past it)
        float lo = Mathf.Min(-neg.maxSpeed, current);
        float hi = Mathf.Max(pos.maxSpeed, current);
        return Mathf.Clamp(next, lo, hi);
    }

    // --------------------------------------------------------------- VISUALS
    private void UpdateVisuals(float dt)
    {
        if (modelRoot == null) return;

        // Critical damage: spin the helicopter model independently
        // of the Rigidbody, preserving physics rotation constraints.
        if (isCritical)
        {
            criticalSpinAngle += currentCriticalSpinSpeed * dt;

            modelRoot.localRotation =
                modelBaseRotation *
                Quaternion.AngleAxis(criticalSpinAngle, Vector3.up);

            // No normal hover bob or movement tilt during critical damage.
            return;
        }

        float power = LiftFactor; // hover bob / sway only make sense while the heli is actually flying

        float nz = NormalizeSpeed(localVelocity.z, forwardAxis, backwardAxis);
        float nx = NormalizeSpeed(localVelocity.x, rightAxis, leftAxis);
        float turn = Mathf.Clamp(bodyYawVelocity / maxYawSpeed, -1f, 1f);

        float t = Time.time;

        // Unity: +X rotation = nose DOWN, +Z rotation = roll LEFT.
        // accelCmdZ > 0  -> speeding up forward        -> nose down
        // accelCmdZ < 0  -> slowing down / going back  -> nose up (tilts back BEFORE speed drops)
        float pitchTilt = (accelCmdZ >= 0f ? accelCmdZ * accelPitchTilt : accelCmdZ * brakePitchTilt)
                          + nz * cruisePitchTilt
                          + Mathf.Sin(t * bobFrequency * 1.3f) * swayAngle * power;

        // accelCmdX > 0 -> pushing right (incl. braking a leftward drift) -> bank right
        float roll = -(accelCmdX * accelBank + nx * cruiseBank)
                     - turn * turnBank
                     + Mathf.Cos(t * bobFrequency * 0.9f) * swayAngle * power;

        Quaternion targetRot = Quaternion.Euler(pitchTilt, 0f, roll);
        modelRoot.localRotation = Quaternion.Slerp(modelRoot.localRotation, targetRot, 1f - Mathf.Exp(-tiltResponse * dt));

        float bob = Mathf.Sin(t * bobFrequency * Mathf.PI * 2f) * bobAmplitude * power;
        modelRoot.localPosition = modelBasePosition + Vector3.up * bob;
    }

    private static float NormalizeSpeed(float v, AxisSettings pos, AxisSettings neg)
    {
        float n = v >= 0f ? v / Mathf.Max(pos.maxSpeed, 0.01f) : v / Mathf.Max(neg.maxSpeed, 0.01f);
        return Mathf.Clamp(n, -1f, 1f);
    }

    // ---------------------------------------------------------------- HELPERS
    private void HandleCursor()
    {
        if (!lockCursor) return;

        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else if (Cursor.lockState != CursorLockMode.Locked &&
                 Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private static float ReadFloat(InputActionReference r) => r != null ? r.action.ReadValue<float>() : 0f;
    private static void Enable(InputActionReference r) { if (r != null) r.action.Enable(); }
    private static void Disable(InputActionReference r) { if (r != null) r.action.Disable(); }
}