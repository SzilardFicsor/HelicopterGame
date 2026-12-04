using System;
using UnityEngine;

public class MissionManager : MonoBehaviour
{
    public static MissionManager Instance { get; private set; }
    public event Action<MissionInstance> OnMissionStarted;
    public event Action<MissionObjective, int, int> OnProgressUpdated;
    public event Action<MissionObjective> OnObjectiveCompleted;
    public event Action<MissionData> OnMissionCompleted;

    [SerializeField] private MissionData _testMission;

    public MissionInstance ActiveMission { get; private set; }

    private void Start()
    {
        MissionEventsHandler.Instance.OnObjectiveProgress += Instance_OnObjectiveProgress;
        StartMission(_testMission);
    }
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private void OnEnable()
    {
    }
    private void OnDisable()
    {
        MissionEventsHandler.Instance.OnObjectiveProgress -= Instance_OnObjectiveProgress;
    }
    public void StartMission(MissionData missionData)
    {
        if (missionData == null || ActiveMission != null)
            return;

        ActiveMission = new MissionInstance(missionData);

        OnMissionStarted?.Invoke(ActiveMission);
    }

    private void Instance_OnObjectiveProgress(MissionObjective objective, int amount)
    {
        if (ActiveMission == null)
            return;

        ActiveMission.AddProgress(objective, amount);

        int current = ActiveMission.GetProgress(objective);
        int required = ActiveMission.GetRequiredAmount(objective);
        if(current>=objective.RequiredAmount)
        {
            OnObjectiveCompleted?.Invoke(objective);
            Debug.Log("Objective completed" + objective.ObjectiveName);
        }

        OnProgressUpdated?.Invoke(objective, current, required);

        if (ActiveMission.IsCompleted())
            CompleteMission();
    }

    private void CompleteMission()
    {
        MissionData completedMission = ActiveMission.Data;

        // Award rewards here
        

        Debug.Log("Mission completed: " + completedMission.MissionName);

        ActiveMission = null;

        OnMissionCompleted?.Invoke(completedMission);
    }
}
