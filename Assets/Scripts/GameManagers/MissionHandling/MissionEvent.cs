using UnityEngine;

public class MissionEvent : MonoBehaviour
{
    [SerializeField] private MissionObjective _objective;
    private HealthComponent _healthComponent;

    private void Awake()
    {
        _healthComponent = GetComponent<HealthComponent>();
        
    }
    private void OnEnable()
    {
        _healthComponent.OnDeathEvent += ObjectiveCompleted;
    }
    private void OnDisable()
    {
        _healthComponent.OnDeathEvent -= ObjectiveCompleted;
    }

    private void ObjectiveCompleted()
    {
        MissionEventsHandler.Instance.FinishObjective(_objective );

        if (MissionEventsHandler.Instance != null)
        {
            MissionEventsHandler.Instance.ReportObjectiveProgress(
                _objective
            );
        }
    }
}
