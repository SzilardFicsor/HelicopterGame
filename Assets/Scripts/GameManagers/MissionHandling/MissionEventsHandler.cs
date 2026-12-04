using System;
using UnityEngine;

public class MissionEventsHandler : MonoBehaviour
{
    public static MissionEventsHandler Instance { get; private set; }
    public event Action<MissionObjective> OnObjectiveFinished;
    public event Action<MissionObjective, int> OnObjectiveProgress;
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        //DontDestroyOnLoad(gameObject);
    }

    public void FinishObjective(MissionObjective objective)
    {
        OnObjectiveFinished?.Invoke(objective);
    }
    public void ReportObjectiveProgress(MissionObjective objective,int amount = 1)
    {
        if (objective == null)
            return;

        OnObjectiveProgress?.Invoke(objective, amount);
    }
}
