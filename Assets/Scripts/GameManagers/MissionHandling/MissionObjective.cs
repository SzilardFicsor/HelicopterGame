using UnityEngine;

[CreateAssetMenu(
    fileName = "New Objective",
    menuName = "Game/Missions/MissionObjective"
)]
public class MissionObjective :ScriptableObject
{
    public string ObjectiveName;
    public string Definition;
    public ObjectiveType ObjectiveType;
    public int RequiredAmount = 1;
    public float CashReward;
    public float RebellionPointReward;
}
