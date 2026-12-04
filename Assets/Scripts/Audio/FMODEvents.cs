using UnityEngine;
using FMODUnity;

public class FMODEvents : MonoBehaviour
{
    [field: Header("UI SFX")]
    
    [field: Header("Helicopter SFX")]
    [field: SerializeField] public EventReference Helicopter_Engine_Player { get; private set; }
    [field: Header("Explosions SFX")]
    [field: SerializeField] public EventReference Explosion_Hit { get; private set; }
    [field: SerializeField] public EventReference Explosion_Destroyed { get; private set; }
    [field: Header("Missile SFX")]
    [field: SerializeField] public EventReference Missile_Flight { get; private set; }
    [field: SerializeField] public EventReference Missile_Launch { get; private set; }
    [field: Header("Warnings SFX")]
    [field: SerializeField] public EventReference Warning_Inbound { get; private set; }
    [field: SerializeField] public EventReference Warning_Stall { get; private set; }
    public static FMODEvents Instance { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }
}
