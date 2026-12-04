using UnityEngine;
using FMODUnity;
using FMOD.Studio;
using System.Collections;

public class HelicopterAudio : MonoBehaviour
{
    [SerializeField] private EventReference helicopterEvent;
    [SerializeField] private HelicopterType _helicopterType;
    private HelicopterController _helicopterController;
    private enum HelicopterType
    {
        Player,
        Enemy
    }
    [SerializeField] private Vector2 startDelayRange = new Vector2(0.25f, 3f);

    private Rigidbody rb;
    private EventInstance instance;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        instance = RuntimeManager.CreateInstance(helicopterEvent);
        _helicopterController = GetComponent<HelicopterController>();
        CheckHeliType();
        // Set the initial position so it doesn't start at the origin
        instance.set3DAttributes(RuntimeUtils.To3DAttributes(transform, rb));

        StartCoroutine(StartSoundRoutine());
    }
    private void CheckHeliType()
    {
        switch (_helicopterType)
        {
            case HelicopterType.Player: helicopterEvent = FMODEvents.Instance.Helicopter_Engine_Player; break;
            case HelicopterType.Enemy: break;
            default: break;
        }
    }

    private IEnumerator StartSoundRoutine()
    {
        yield return new WaitForSeconds(Random.Range(startDelayRange.x, startDelayRange.y));
        StartEvent();
    }

    public void StartEvent()
    {
        instance.start();
        // Attach AFTER start, so the instance isn't in the stopped state
        RuntimeManager.AttachInstanceToGameObject(instance, transform, rb);
    }
    private void Update()
    {
        if (_helicopterController != null)
        {
            SetRPM(_helicopterController.EngineRpm);

        }
    }
    public void SetRPM(float value)
    {
        instance.setParameterByName("EngineSpeed", value);
    }

    void OnDestroy()
    {
        if (instance.isValid())
        {
            instance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
            instance.release();
        }
    }
}