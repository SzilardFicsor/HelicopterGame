using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(
    fileName = "New Mission",
    menuName = "Game/Missions/Mission"
)]
public class MissionData : ScriptableObject
{
    [Header("Mission Information")]
    public string MissionName;
    public string MissionDescription;
    [Header("Mission Objectives")]
    public List<MissionObjectiveRequirement> objectives;
    [Header("Mission Rewards")]
    public int cashReward;
    public int rebellionPointReward;
}

[System.Serializable]
public class MissionObjectiveRequirement
{
    public MissionObjective objective;
    public int requiredAmount = 1;
}
