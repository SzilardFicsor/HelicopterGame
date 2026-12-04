using DG.Tweening;
using FMOD.Studio;
using FMODUnity;
using System.Collections.Generic;
using UnityEngine;

public class AudioManager : MonoBehaviour
{
    [Header("Volume")]
    [Range(0, 1)]
    public float masterVolume = 1;
    [Range(0, 1)]
    public float musicVolume = 1;
    [Range(0, 1)]
    public float sfxVolume = 1;

    private Bus masterBus;
    private Bus musicBus;
    private Bus sfxBus;
    public static AudioManager Instance {  get; private set; }
    private EventInstance gameMusicEventInstance;
    private List<EventInstance> _eventInstances = new List<EventInstance>();

    private Tween multibandTween;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        //masterVolume = PlayerPrefs.GetFloat("MasterVolume", masterVolume);
        //sfxVolume = PlayerPrefs.GetFloat("SFXVolume", sfxVolume);
        //musicVolume = PlayerPrefs.GetFloat("MusicVolume", musicVolume);

    }

    private void Update()
    {
        masterBus.setVolume(masterVolume);
        musicBus.setVolume(musicVolume);
        sfxBus.setVolume(sfxVolume);
    }

    private void Start()
    {
        //masterBus = RuntimeManager.GetBus("bus:/");
        //musicBus = RuntimeManager.GetBus("bus:/Music");
        //sfxBus =  RuntimeManager.GetBus("bus:/SFX");
        //InitializeMusic(FMODEvents.Instance.GameMusic);
    }

    public void PlayOneShot(EventReference sound, Vector3 worldPos)
    {
        RuntimeManager.PlayOneShot(sound,worldPos);
    }

    private void InitializeMusic(EventReference musicEventReference)
    {
        gameMusicEventInstance = CreateInstance(musicEventReference);
        gameMusicEventInstance.start();
    }

    public EventInstance CreateInstance(EventReference eventReference)
    {
        EventInstance eventInstance = RuntimeManager.CreateInstance(eventReference);
        _eventInstances.Add(eventInstance);
        return eventInstance;
    }

    public void SetMusicLevel(int level)
    {
        //gameMusicEventInstance.setParameterByName("level", (float)level);
    }

    public void SetMultibandSmooth(float targetLevel, float duration = 1f)
    {
        // Optional: kill previous tween to avoid overlap
        multibandTween?.Kill();

        float currentLevel = 0f;

        // Get current value (optional but recommended)
        gameMusicEventInstance.getParameterByName("Multiband", out currentLevel);

        multibandTween = DOTween.To(
            () => currentLevel,
            x =>
            {
                currentLevel = x;
                gameMusicEventInstance.setParameterByName("Multiband", currentLevel);
            },
            targetLevel,
            duration
        ).SetEase(Ease.InOutSine).SetUpdate(true);
    }

}
