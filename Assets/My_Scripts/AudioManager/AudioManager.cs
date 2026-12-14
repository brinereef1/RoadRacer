using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class AudioManager : MonoBehaviour
{
    [System.Serializable]
    public class Sfx
    {
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 1f;
        [Range(0f, 0.3f)] public float pitchVariation = 0.03f;
    }

    // Store the latest unscaled pitch, including changes made during the shot.
    private static readonly Dictionary<AudioSource, float> normalPitch = new Dictionary<AudioSource, float>();
    private static float playbackRate = 1f;

    public static void CacheSceneSources()
    {
        normalPitch.Clear();
        foreach (AudioSource source in FindObjectsByType<AudioSource>(FindObjectsInactive.Include))
            normalPitch[source] = source.pitch;
    }

    public static void SetPlaybackRate(float rate)
    {
        if (playbackRate == rate) return;
        playbackRate = rate;
        foreach (var entry in normalPitch)
            if (entry.Key != null) entry.Key.pitch = entry.Value * rate;
    }

    public static void EndSlowMotion()
    {
        SetPlaybackRate(1f);
    }

    public static void SetSourcePitch(AudioSource source, float pitch)
    {
        normalPitch[source] = pitch;
        source.pitch = pitch * playbackRate;
    }

    public static AudioManager Instance { get; private set; }

    [Header("Mix")]
    [Range(0f, 1f)] [SerializeField] private float masterVolume = 1f;
    [Range(0f, 1f)] [SerializeField] private float musicVolume = 0.6f;
    [Range(0f, 1f)] [SerializeField] private float sfxVolume = 1f;
    private const string MusicVolumeKey = "Audio.MusicVolume";
    private const string SfxVolumeKey = "Audio.SfxVolume";
    private const string MusicMuteKey = "Audio.MusicMuted";
    private const string SfxMuteKey = "Audio.SfxMuted";

    public float MusicVolume => musicVolume;
    public float SfxVolume => sfxVolume;
    public bool MusicMuted { get; private set; }
    public bool SfxMuted { get; private set; }
    public static float SfxGain => Instance == null ? 1f : Instance.GetSfxGain();

    private float GetSfxGain() => SfxMuted ? 0f : sfxVolume;

    public void SetMusicVolume(float value)
    {
        musicVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(MusicVolumeKey, musicVolume);
    }

    public void SetSfxVolume(float value)
    {
        sfxVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(SfxVolumeKey, sfxVolume);
    }

    public void SetMusicMuted(bool muted)
    {
        MusicMuted = muted;
        musicSource.mute = muted;
        PlayerPrefs.SetInt(MusicMuteKey, muted ? 1 : 0);
    }

    public void SetSfxMuted(bool muted)
    {
        SfxMuted = muted;
        PlayerPrefs.SetInt(SfxMuteKey, muted ? 1 : 0);
    }
    [Range(0f, 1f)] [SerializeField] private float engineVolume = 0.9f;
    [Range(0f, 1f)] [SerializeField] private float uiVolume = 1f;

    [Header("Mixer Groups (optional)")]
    [SerializeField] private AudioMixerGroup musicGroup;
    [SerializeField] private AudioMixerGroup sfxGroup;
    [SerializeField] private AudioMixerGroup engineGroup;
    [SerializeField] private AudioMixerGroup uiGroup;

    [Header("Music")]
    [SerializeField] private Sfx music = new Sfx();
    [Min(0f)] [SerializeField] private float musicFadeInTime = 1.5f;
    [SerializeField] private bool keepMusicWhilePaused = true;
    [Range(0f, 1f)] [SerializeField] private float pausedMusicLevel = 0.35f;

    [Header("UI")]
    [SerializeField] private Sfx uiClick = new Sfx();
    [SerializeField] private bool autoHookButtons = true;

    [Header("Engine")]
    [SerializeField] private Sfx engineStart = new Sfx();
    [SerializeField] private Sfx engineLoop = new Sfx();
    [SerializeField] private Sfx engineStop = new Sfx();

    [Range(0f, 1f)] [SerializeField] private float startToLoopBlend = 0.75f;
    [SerializeField] private Vector2 enginePitchRange = new Vector2(0.8f, 1.7f);
    [Min(0.01f)] [SerializeField] private float enginePitchSmoothing = 0.08f;
    [Range(0f, 1f)] [SerializeField] private float onThrottleLevel = 1f;
    [Range(0f, 1f)] [SerializeField] private float offThrottleLevel = 0.6f;
    [Range(0f, 1f)] [SerializeField] private float clutchLevel = 0.65f;
    [Min(0f)] [SerializeField] private float stopTriggerMargin = 15f;
    [Min(0f)] [SerializeField] private float restartSpeedGain = 3f;
    [Range(0f, 1f)] [SerializeField] private float stopMinPlayFraction = 0.7f;
    [Range(0f, 1f)] [SerializeField] private float stoppedLoopLevel = 0f;

    [Header("Gear Shift")]
    [SerializeField] private Sfx gearShift = new Sfx();
    public enum GearShiftMoment { ShiftStart, ShiftComplete }
    [SerializeField] private GearShiftMoment gearShiftPlaysAt = GearShiftMoment.ShiftStart;
    [SerializeField] private bool gearShiftOnDownshift = true;

    [Header("Nitro")]
    [SerializeField] private Sfx nitroBegin = new Sfx();
    [SerializeField] private Sfx nitroLoop = new Sfx();
    [SerializeField] private Sfx nitroEnd = new Sfx();
    [Range(0f, 1f)] [SerializeField] private float nitroLoopDelay = 0.5f;
    [Min(0.01f)] [SerializeField] private float nitroLoopFadeIn = 0.3f;
    [Range(0f, 1f)] [SerializeField] private float nitroEndMinLevel = 0.2f;
    [Range(0f, 0.4f)] [SerializeField] private float nitroEnginePitchBoost = 0.08f;
    [Range(0f, 1f)] [SerializeField] private float nitroEngineVolumeBoost = 0.2f;

    [Header("Collisions")]
    [SerializeField] private Sfx crash = new Sfx();
    [SerializeField] private Sfx hit = new Sfx();
    [Range(0f, 1f)] [SerializeField] private float gameOverMusicLevel = 0.3f;
    [Range(200f, 22000f)] [SerializeField] private float gameOverMusicCutoff = 700f;
    [Min(0.01f)] [SerializeField] private float duckTime = 0.25f;

    [Header("Traffic")]
    [SerializeField] private bool pauseTrafficAudioOnCrash = true;

    private enum EngineState { Off, Starting, Running, Stopped }

    private const float OpenCutoff = 22000f;

    private AudioSource musicSource;
    private AudioLowPassFilter musicLowpass;
    private AudioSource uiSource;
    private AudioSource engineStartSource;
    private AudioSource engineStopSource;
    private AudioSource engineLoopSource;
    private AudioSource nitroLoopSource;
    private readonly List<AudioSource> oneShots = new List<AudioSource>();
    private int oneShotIndex;

    private readonly HashSet<Button> hookedButtons = new HashSet<Button>();
    private float rescanTimer;

    private CarController car;
    private TrafficSpawner traffic;
    private bool isDuplicate;

    private EngineState engineState = EngineState.Off;
    private float startTimer;
    private float stopTimer;
    private float lowestSpeed;
    private float loopGain;
    private float throttleBlend;
    private float clutchBlend = 1f;
    private float enginePitch = 1f;
    private float enginePitchVelocity;
    private bool wasCrashed;

    private bool nitroActive;
    private float nitroOnTime;
    private float nitroFade;

    private float musicFade;
    private float musicDuck = 1f;
    private float cutoffBlend;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    public static void UiClick()
    {
        if (Instance != null) Instance.PlayUiClick();
    }

    public static void Crash(float speedKmph)
    {
        if (Instance != null) Instance.PlayCrashSfx(speedKmph);
    }

    public static void Hit(float intensity)
    {
        if (Instance != null) Instance.PlayHitSfx(intensity);
    }

    public void PlayUiClick()
    {
        OneShot(uiClick, 1f, 1f, uiVolume, uiGroup, true);
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            isDuplicate = true;
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(transform.root.gameObject);

        musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicVolumeKey, musicVolume));
        sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxVolumeKey, sfxVolume));
        MusicMuted = PlayerPrefs.GetInt(MusicMuteKey, 0) != 0;
        SfxMuted = PlayerPrefs.GetInt(SfxMuteKey, 0) != 0;
        BuildSources();
        musicSource.mute = MusicMuted;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void Start()
    {
        if (isDuplicate) return;

        StartMusic();
        BindScene();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused && Instance == this) PlayerPrefs.Save();
    }

    private void OnDestroy()
    {
        if (isDuplicate) return;

        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (Instance == this) Instance = null;
    }

    private AudioSource CreateSource(string objectName, AudioMixerGroup group, bool loop)
    {
        GameObject go = new GameObject(objectName);
        go.transform.SetParent(transform, false);

        AudioSource s = go.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.loop = loop;
        s.spatialBlend = 0f;
        s.outputAudioMixerGroup = group;
        return s;
    }

    private void BuildSources()
    {
        musicSource = CreateSource("Music", musicGroup, true);
        musicSource.ignoreListenerPause = keepMusicWhilePaused;
        musicLowpass = musicSource.gameObject.AddComponent<AudioLowPassFilter>();
        musicLowpass.cutoffFrequency = OpenCutoff;

        uiSource = CreateSource("UI", uiGroup, false);
        uiSource.ignoreListenerPause = true;

        engineStartSource = CreateSource("EngineStart", engineGroup, false);
        engineStopSource = CreateSource("EngineStop", engineGroup, false);
        engineLoopSource = CreateSource("EngineLoop", engineGroup, true);
        nitroLoopSource = CreateSource("NitroLoop", sfxGroup, true);

        for (int i = 0; i < 8; i++)
            oneShots.Add(CreateSource("OneShot" + i, sfxGroup, false));
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        BindScene();
    }

    private void BindScene()
    {
        UnbindCar();

        car = FindAnyObjectByType<CarController>();
        traffic = FindAnyObjectByType<TrafficSpawner>();

        HookButtons();

        StopEngineAndNitroImmediately();
        wasCrashed = false;
        musicDuck = 1f;
        cutoffBlend = 0f;

        if (car != null)
        {
            car.NitroStarted += OnNitroStarted;
            car.NitroStopped += OnNitroStopped;
            car.GearShifted += OnGearShifted;
            car.ShiftCompleted += OnShiftCompleted;
            StartEngine();
        }
    }

    private void UnbindCar()
    {
        if (car == null) return;

        car.NitroStarted -= OnNitroStarted;
        car.NitroStopped -= OnNitroStopped;
        car.GearShifted -= OnGearShifted;
        car.ShiftCompleted -= OnShiftCompleted;
        car = null;
    }

    private void StopEngineAndNitroImmediately()
    {
        engineState = EngineState.Off;
        loopGain = 0f;
        throttleBlend = 0f;
        nitroActive = false;
        nitroFade = 0f;

        engineStartSource.Stop();
        engineStopSource.Stop();
        engineLoopSource.Stop();
        nitroLoopSource.Stop();
    }

    private void HookButtons()
    {
        if (!autoHookButtons) return;

        hookedButtons.RemoveWhere(b => b == null);
        foreach (Button b in FindObjectsByType<Button>(FindObjectsInactive.Include))
        {
            if (b.GetComponent<NoUiClick>() != null) continue;
            if (hookedButtons.Add(b)) b.onClick.AddListener(PlayUiClick);
        }
    }

    private void Update()
    {
        if (isDuplicate) return;

        float dt = Time.unscaledDeltaTime;

        if (autoHookButtons)
        {
            rescanTimer += dt;
            if (rescanTimer >= 2f)
            {
                rescanTimer = 0f;
                HookButtons();
            }
        }

        UpdateCrashState();
        UpdateEngine(dt);
        UpdateNitro(dt);
        UpdateMusic(dt);
    }

    private void UpdateCrashState()
    {
        bool crashed = car != null && car.IsCrashed;
        if (crashed == wasCrashed) return;
        wasCrashed = crashed;

        if (crashed)
        {
            engineState = EngineState.Off;
            engineStartSource.Stop();
            if (pauseTrafficAudioOnCrash && traffic != null) traffic.SetTrafficAudioPaused(true);
        }
        else
        {
            if (pauseTrafficAudioOnCrash && traffic != null) traffic.SetTrafficAudioPaused(false);
            StartEngine();
        }
    }

    private void StartEngine()
    {
        if (car == null) return;

        engineState = EngineState.Starting;
        startTimer = 0f;

        engineStopSource.Stop();
        PlayOn(engineStartSource, engineStart, 1f, engineVolume, engineGroup);

        if (engineStart.clip == null) engineState = EngineState.Running;
    }

    private void EnterStopped(float speed)
    {
        engineState = EngineState.Stopped;
        stopTimer = 0f;
        lowestSpeed = speed;

        engineStartSource.Stop();
        PlayOn(engineStopSource, engineStop, 1f, engineVolume, engineGroup);
    }

    private void UpdateEngine(float dt)
    {
        if (car == null)
        {
            FadeEngineLoop(dt, 0f, 0f);
            return;
        }

        bool crashed = car.IsCrashed;
        float speed = car.CurrentSpeedKmph;
        bool braking = car.IsBrakePressed;

        if (!crashed)
        {
            switch (engineState)
            {
                case EngineState.Starting:
                    startTimer += dt;
                    float blendAt = engineStart.clip != null ? engineStart.clip.length * startToLoopBlend : 0f;
                    if (startTimer >= blendAt) engineState = EngineState.Running;
                    break;

                case EngineState.Running:
                    if (braking && speed <= car.MinBrakeSpeedKmph + stopTriggerMargin)
                        EnterStopped(speed);
                    break;

                case EngineState.Stopped:
                    stopTimer += dt;
                    lowestSpeed = Mathf.Min(lowestSpeed, speed);

                    bool stopHeard = engineStop.clip == null || !engineStopSource.isPlaying ||
                                     engineStopSource.time >= engineStop.clip.length * stopMinPlayFraction;
                    bool pickingUp = !braking && speed >= lowestSpeed + restartSpeedGain;

                    if (pickingUp && stopHeard) StartEngine();
                    break;
            }
        }

        float gainTarget = crashed ? 0f
                         : engineState == EngineState.Running ? 1f
                         : engineState == EngineState.Stopped ? stoppedLoopLevel
                         : 0f;

        bool load = car.IsThrottling || car.IsBoosting;
        throttleBlend = Mathf.MoveTowards(throttleBlend, load ? 1f : 0f, (load ? 6f : 3f) * dt);
        clutchBlend = Mathf.MoveTowards(clutchBlend, car.IsShifting ? clutchLevel : 1f, 8f * dt);

        float nitroLevel = car.NitroFlameLevel;
        float pitchTarget = Mathf.Lerp(enginePitchRange.x, enginePitchRange.y, Mathf.Clamp01(car.RpmNormalized))
                            * (1f + nitroEnginePitchBoost * nitroLevel);
        enginePitch = Mathf.SmoothDamp(enginePitch, pitchTarget, ref enginePitchVelocity, enginePitchSmoothing, Mathf.Infinity, dt);

        float loudness = Mathf.Lerp(offThrottleLevel, onThrottleLevel, throttleBlend)
                         * clutchBlend
                         * (1f + nitroEngineVolumeBoost * nitroLevel);

        FadeEngineLoop(dt, gainTarget, loudness);
    }

    private void FadeEngineLoop(float dt, float gainTarget, float loudness)
    {
        loopGain = Mathf.MoveTowards(loopGain, gainTarget, (gainTarget > loopGain ? 5f : 9f) * dt);

        float volume = Mathf.Clamp01(engineLoop.volume * masterVolume * engineVolume * SfxGain * loopGain * loudness);

        if (volume > 0.002f && engineLoop.clip != null)
        {
            if (!engineLoopSource.isPlaying)
            {
                engineLoopSource.clip = engineLoop.clip;
                engineLoopSource.time = Random.value * engineLoop.clip.length;
                engineLoopSource.Play();
            }

            engineLoopSource.volume = volume;
            SetSourcePitch(engineLoopSource, enginePitch);
        }
        else if (engineLoopSource.isPlaying)
        {
            engineLoopSource.Stop();
        }
    }

    private void OnGearShifted(int from, int to)
    {
        if (gearShiftPlaysAt == GearShiftMoment.ShiftStart) PlayGearShift(from, to);
    }

    private void OnShiftCompleted(int from, int to)
    {
        if (gearShiftPlaysAt == GearShiftMoment.ShiftComplete) PlayGearShift(from, to);
    }

    private void PlayGearShift(int from, int to)
    {
        if (car == null || car.IsCrashed) return;

        bool upshift = to > from;
        if (!upshift && !gearShiftOnDownshift) return;

        float gearT = car.GearCount > 1 ? Mathf.Clamp01((Mathf.Max(from, to) - 1f) / (car.GearCount - 1f)) : 1f;
        float volumeScale = Mathf.Lerp(1f, 0.85f, gearT);
        float pitchScale = upshift ? 1f : 0.92f;

        OneShot(gearShift, volumeScale, pitchScale, engineVolume, engineGroup);
    }

    private void OnNitroStarted()
    {
        if (car == null || car.IsCrashed) return;

        nitroActive = true;
        nitroOnTime = 0f;
        if (!nitroLoopSource.isPlaying) nitroFade = 0f;

        OneShot(nitroBegin, 1f, 1f, 1f, sfxGroup);
    }

    private void OnNitroStopped(float flameLevel)
    {
        nitroActive = false;

        if (car != null && !car.IsCrashed && flameLevel >= nitroEndMinLevel)
            OneShot(nitroEnd, Mathf.Lerp(0.6f, 1f, flameLevel), 1f, 1f, sfxGroup);
    }

    private void UpdateNitro(float dt)
    {
        float level = car != null ? car.NitroFlameLevel : 0f;

        if (nitroActive)
        {
            nitroOnTime += dt;

            float delay = nitroBegin.clip != null ? nitroBegin.clip.length * nitroLoopDelay : 0f;
            if (nitroOnTime >= delay) nitroFade = Mathf.MoveTowards(nitroFade, 1f, dt / nitroLoopFadeIn);
        }

        float volume = Mathf.Clamp01(nitroLoop.volume * masterVolume * SfxGain * Mathf.Pow(level, 0.85f) * nitroFade);

        if (volume > 0.002f && nitroLoop.clip != null)
        {
            if (!nitroLoopSource.isPlaying)
            {
                nitroLoopSource.clip = nitroLoop.clip;
                nitroLoopSource.time = Random.value * nitroLoop.clip.length;
                nitroLoopSource.Play();
            }

            nitroLoopSource.volume = volume;
            SetSourcePitch(nitroLoopSource, Mathf.Lerp(0.9f, 1.12f, level));
        }
        else if (!nitroActive && nitroLoopSource.isPlaying)
        {
            nitroLoopSource.Stop();
            nitroFade = 0f;
        }
    }

    private void PlayCrashSfx(float speedKmph)
    {
        float topSpeed = car != null ? Mathf.Max(1f, car.TopSpeedKmph) : 100f;
        float intensity = Mathf.Clamp01(speedKmph / topSpeed);

        OneShot(crash, Mathf.Lerp(0.7f, 1f, intensity), Mathf.Lerp(1.04f, 0.94f, intensity), 1f, sfxGroup);
    }

    private void PlayHitSfx(float intensity)
    {
        intensity = Mathf.Clamp01(intensity);
        OneShot(hit, Mathf.Lerp(0.45f, 1f, intensity), Mathf.Lerp(1.06f, 0.92f, intensity), 1f, sfxGroup);
    }

    private void StartMusic()
    {
        if (music.clip == null || musicSource.isPlaying) return;

        musicSource.clip = music.clip;
        musicFade = musicFadeInTime > 0f ? 0f : 1f;
        musicSource.Play();
    }

    private void UpdateMusic(float dt)
    {
        if (music.clip == null) return;

        bool gameOver = car != null && car.IsCrashed;
        bool paused = Time.timeScale <= 0f;

        float duckTarget = gameOver ? gameOverMusicLevel : (paused && keepMusicWhilePaused ? pausedMusicLevel : 1f);
        musicDuck = Mathf.MoveTowards(musicDuck, duckTarget, dt / duckTime);

        cutoffBlend = Mathf.MoveTowards(cutoffBlend, gameOver ? 1f : 0f, dt / duckTime);
        musicLowpass.cutoffFrequency = Mathf.Exp(Mathf.Lerp(Mathf.Log(OpenCutoff), Mathf.Log(gameOverMusicCutoff), cutoffBlend));

        musicFade = musicFadeInTime > 0f ? Mathf.MoveTowards(musicFade, 1f, dt / musicFadeInTime) : 1f;

        musicSource.volume = music.volume * masterVolume * musicVolume * musicDuck * musicFade;
    }

    private void PlayOn(AudioSource source, Sfx sfx, float volumeScale, float category, AudioMixerGroup group)
    {
        if (sfx == null || sfx.clip == null) return;

        source.outputAudioMixerGroup = group;
        source.clip = sfx.clip;
        source.volume = Mathf.Clamp01(sfx.volume * volumeScale * category * masterVolume * SfxGain);
        SetSourcePitch(source, 1f + Random.Range(-sfx.pitchVariation, sfx.pitchVariation));
        source.Play();
    }

    private AudioSource NextOneShot()
    {
        for (int i = 0; i < oneShots.Count; i++)
            if (!oneShots[i].isPlaying) return oneShots[i];

        AudioSource s = oneShots[oneShotIndex];
        oneShotIndex = (oneShotIndex + 1) % oneShots.Count;
        return s;
    }

    private void OneShot(Sfx sfx, float volumeScale, float pitchScale, float category, AudioMixerGroup group, bool ignorePause = false)
    {
        if (sfx == null || sfx.clip == null) return;

        AudioSource s = ignorePause ? uiSource : NextOneShot();
        if (ignorePause && s.isPlaying) s = NextOneShot();

        s.outputAudioMixerGroup = group;
        s.ignoreListenerPause = ignorePause;
        s.clip = sfx.clip;
        s.volume = Mathf.Clamp01(sfx.volume * volumeScale * category * masterVolume * SfxGain);
        SetSourcePitch(s, pitchScale * (1f + Random.Range(-sfx.pitchVariation, sfx.pitchVariation)));
        s.Play();
    }
}
