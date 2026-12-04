using System.Collections.Generic;
using UnityEngine;
using UnityEngineInternal;

public class MissionInstance
{
    public MissionData Data { get; private set; }
    private Dictionary<MissionObjective,int> _objectiveProgress = new Dictionary<MissionObjective,int>();

    public MissionInstance(MissionData data) 
    {
        Data = data;

        foreach(var requirement in Data.objectives)
        {
            _objectiveProgress[requirement.objective] = 0;
        }
    
    }
    
    public void AddProgress(MissionObjective objective, int progressAmount)
    {
        if (!_objectiveProgress.ContainsKey(objective))
            return;

        int currentProgress = GetProgress(objective);
        int requiredAmount = GetRequiredAmount(objective);

        _objectiveProgress[objective] = Mathf.Min(currentProgress + progressAmount, requiredAmount);
    }

    public int GetProgress(MissionObjective objective)
    {
        return _objectiveProgress.TryGetValue(objective, out int value)
            ? value
            : 0;
    }
    public int GetRequiredAmount(MissionObjective objective)
    {
        foreach (var requirement in Data.objectives)
        {
            if (requirement.objective == objective)
                return requirement.requiredAmount;
        }
        return 0;
    }

    public bool IsCompleted()
    {
        foreach (var requirement in Data.objectives)
        {
            if (GetProgress(requirement.objective) <
                requirement.requiredAmount)
                return false;
        }

        return true;
    }
}
