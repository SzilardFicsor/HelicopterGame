using FMOD.Studio;
using FMODUnity;
using UnityEngine;

public class HelicopterHealthVisualizer : MonoBehaviour
{
    private HealthComponent _healthComponent;
    [Header("HealthValueGagues")]
    [SerializeField] private float _startSmokeThreshold = 0.3f;
    [Header("Particles")]
    [SerializeField] private ParticleSystem _smokeParticle;
    [SerializeField] private ParticleSystem _smokeRingParticle;
    [SerializeField] private float _smokeRate = 10;
    [SerializeField] private ParticleSystem _explosion;
    [SerializeField] private ParticleSystem _stallingSparks;
    [Header("Rotors (optional)")]
    [SerializeField] private Transform mainRotor;
    [SerializeField] private Vector3 mainRotorAxis = Vector3.up;
    [SerializeField] private float mainRotorSpeed = 1080f;
    [SerializeField] private Transform tailRotor;
    [SerializeField] private Vector3 tailRotorAxis = Vector3.right;
    [SerializeField] private float tailRotorSpeed = 1440f;

    private HelicopterController _playerHelicopterController;
    private EventInstance _stallWarningAudioInstance;
    private void Start()
    {
        _stallWarningAudioInstance = RuntimeManager.CreateInstance(FMODEvents.Instance.Warning_Stall);
        _stallWarningAudioInstance.set3DAttributes(RuntimeUtils.To3DAttributes(transform));
    }
    private void Awake()
    {
        _healthComponent = GetComponent<HealthComponent>();
        _playerHelicopterController = GetComponent<HelicopterController>();
    }
    private void OnEnable()
    {
        _healthComponent.OnDamageEventVisual += _healthComponent_OnDamageEvent;
        _healthComponent.OnDeathEvent += _healthComponent_OnDeathEvent;
        if (_playerHelicopterController != null)
        {
            _playerHelicopterController.OnStallEvent += _playerHelicopterController_OnStallEvent;
            _playerHelicopterController.OnEngineStateChanged += _playerHelicopterController_OnEngineStateChanged;
        }
    }


    private void OnDisable()
    {
        _healthComponent.OnDamageEventVisual -= _healthComponent_OnDamageEvent;
        _healthComponent.OnDeathEvent -= _healthComponent_OnDeathEvent;
        if (_playerHelicopterController != null)
        {
            _playerHelicopterController.OnStallEvent -= _playerHelicopterController_OnStallEvent;
            _playerHelicopterController.OnEngineStateChanged -= _playerHelicopterController_OnEngineStateChanged;
        }
        _stallWarningAudioInstance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
        _stallWarningAudioInstance.release();
    }

    private void _playerHelicopterController_OnEngineStateChanged(HelicopterController.EngineState state)
    {
        switch (state)
        {
            case HelicopterController.EngineState.Stalled:
                StartStopStallAlarm(true);
                break;
            case HelicopterController.EngineState.Starting:
                StartStopStallAlarm(false);
                break;
            case HelicopterController.EngineState.Running:
                StartStopStallAlarm(false);
                break;
            case HelicopterController.EngineState.Off:
                StartStopStallAlarm(false);
                break;
            default:
                break;

        }
    }
    private void _healthComponent_OnDeathEvent()
    {
        ExplosionVisual();
        //StopSmoke();
    }
    private void _playerHelicopterController_OnStallEvent()
    {
        StallingVisual();
    }
    private void StallingVisual()
    {
        _stallingSparks.Play();
    }

    private void _healthComponent_OnDamageEvent(float arg1)
    {
        float absHealth = _healthComponent.CurrentHealth / _healthComponent.MaxHealth;

        if (absHealth <= _startSmokeThreshold)
        {
            StartSmoke();
        }
    }
    private void StartStopStallAlarm(bool play)
    {
        if (play)
        {
            _stallWarningAudioInstance.start();
            RuntimeManager.AttachInstanceToGameObject(_stallWarningAudioInstance, transform);
        }
        else
        {
            _stallWarningAudioInstance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
        }
    }
    private void StartSmoke()
    {
        _smokeParticle.Play();
        _smokeRingParticle.Play();
        var rate = _smokeParticle.emission;
        rate.rateOverTime = _smokeRate;

        var rate2 = _smokeRingParticle.emission;
        rate2.rateOverTime = _smokeRate / 2;
    }
    private void StopSmoke()
    {
        var rate = _smokeParticle.emission;
        rate.rateOverTime = 0;

        var rate2 = _smokeRingParticle.emission;
        rate2.rateOverTime = 0;

    }
    private void ExplosionVisual()
    {
        _explosion.Play();
    }

    private void Update()
    {
        UpdateRotors(Time.deltaTime);
    }

    private void UpdateRotors(float dt)
    {
        if (mainRotor != null) mainRotor.Rotate(mainRotorAxis * (mainRotorSpeed * dt), Space.Self);
        if (tailRotor != null) tailRotor.Rotate(tailRotorAxis * (tailRotorSpeed * dt), Space.Self);

    }

}
