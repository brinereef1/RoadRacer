using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// One AudioManager for the whole game. Put it in the FIRST scene (the main menu): it survives scene changes, so the music never
// restarts. It finds the CarController and TrafficSpawner of every game scene by itself.
//
//  - Music:   background music, muffled and quiet while the game over screen is shown.
//  - UI:      a click sound on every Button, found automatically.
//  - Engine:  start sound -> engine loop (pitch follows RPM, loudness follows throttle) -> stop sound when braking to a halt
//             -> start sound again when the car picks up speed.
//  - Nitro:   begin sound, a loop that follows the size of the flame (same value that drives the exhaust particles), end sound
//             when the backfire pop happens.
//  - Crash:   crash sound at the moment of the crash, engine and nitro cut, traffic sounds paused. A "hit" sound for bumps and
//             side contacts that do not end the game.
//  - Resume:  the engine starts again and everything comes back.
public class AudioManager : MonoBehaviour
{
    [System.Serializable]
    public class Sfx
    {
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 1f;
        [Tooltip("Random pitch change on every play, so repeated sounds do not sound identical.")]
        [Range(0f, 0.3f)] public float pitchVariation = 0.03f;
    }

    public static AudioManager Instance { get; private set; }

    [Header("Mix")]
    [Range(0f, 1f)] [SerializeField] private float masterVolume = 1f;
    [Range(0f, 1f)] [SerializeField] private float musicVolume = 0.6f;
    [Range(0f, 1f)] [SerializeField] private float sfxVolume = 1f;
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
    [Tooltip("Keep the music playing, but quieter, while the game is paused.")]
    [SerializeField] private bool keepMusicWhilePaused = true;
    [Range(0f, 1f)] [SerializeField] private float pausedMusicLevel = 0.35f;

    [Header("UI")]
    [SerializeField] private Sfx uiClick = new Sfx();
    [Tooltip("Adds the click sound to every Button in every scene (also inactive ones, checked again every couple of seconds).")]
    [SerializeField] private bool autoHookButtons = true;

    [Header("Engine")]
    [Tooltip("Plays when the run starts and every time the car picks up speed again after the engine was stopped.")]
    [SerializeField] private Sfx engineStart = new Sfx();
    [Tooltip("Loop at constant speed. Its pitch follows the engine RPM and its loudness follows the throttle.")]
    [SerializeField] private Sfx engineLoop = new Sfx();
    [Tooltip("Plays first when the car brakes down to its lowest speed. The engine is then silent until the car picks up speed again.")]
    [SerializeField] private Sfx engineStop = new Sfx();

    [Tooltip("The engine loop fades in after this fraction of the start sound has played, so the two blend.")]
    [Range(0f, 1f)] [SerializeField] private float startToLoopBlend = 0.75f;
    [Tooltip("Pitch of the loop at idle RPM and at redline.")]
    [SerializeField] private Vector2 enginePitchRange = new Vector2(0.8f, 1.7f);
    [Min(0.01f)] [SerializeField] private float enginePitchSmoothing = 0.08f;
    [Tooltip("Loop loudness with the throttle held / released.")]
    [Range(0f, 1f)] [SerializeField] private float onThrottleLevel = 1f;
    [Range(0f, 1f)] [SerializeField] private float offThrottleLevel = 0.6f;
    [Tooltip("The loop gets quieter for a moment while the clutch is in during a gear shift.")]
    [Range(0f, 1f)] [SerializeField] private float clutchLevel = 0.65f;
    [Tooltip("The stop sound plays when the brake is held and the speed is within this many km/h of the lowest braking speed.")]
    [Min(0f)] [SerializeField] private float stopTriggerMargin = 15f;
    [Tooltip("After stopping, the start sound plays when the speed has risen by this much (km/h) and the brake is released.")]
    [Min(0f)] [SerializeField] private float restartSpeedGain = 3f;
    [Tooltip("The start sound waits until this fraction of the stop sound has played, so the stop sound is always heard first.")]
    [Range(0f, 1f)] [SerializeField] private float stopMinPlayFraction = 0.7f;
    [Tooltip("Loop loudness while the engine is stopped. 0 = silent.")]
    [Range(0f, 1f)] [SerializeField] private float stoppedLoopLevel = 0f;

    [Header("Gear Shift")]
    [Tooltip("Plays on every gear shift.")]
    [SerializeField] private Sfx gearShift = new Sfx();
    public enum GearShiftMoment { ShiftStart, ShiftComplete }
    [Tooltip("ShiftStart: the moment the shift key is accepted and the clutch goes in (immediate feedback, the camera dips forward here). " +
             "ShiftComplete: when the clutch is released and the power comes back (the camera kicks back here).")]
    [SerializeField] private GearShiftMoment gearShiftPlaysAt = GearShiftMoment.ShiftStart;
    [Tooltip("Also play the sound on downshifts, slightly lower in pitch.")]
    [SerializeField] private bool gearShiftOnDownshift = true;

    [Header("Nitro")]
    [SerializeField] private Sfx nitroBegin = new Sfx();
    [Tooltip("Loop while nitro burns. Its loudness and pitch follow the flame size, so it grows with the nitro speed.")]
    [SerializeField] private Sfx nitroLoop = new Sfx();
    [Tooltip("Plays when nitro ends, together with the backfire pop of the exhaust.")]
    [SerializeField] private Sfx nitroEnd = new Sfx();
    [Tooltip("The loop fades in after this fraction of the begin sound has played.")]
    [Range(0f, 1f)] [SerializeField] private float nitroLoopDelay = 0.5f;
    [Min(0.01f)] [SerializeField] private float nitroLoopFadeIn = 0.3f;
    [Tooltip("The end sound only plays if the flame had reached at least this size.")]
    [Range(0f, 1f)] [SerializeField] private float nitroEndMinLevel = 0.2f;
    [Tooltip("The engine gets a bit higher and louder while nitro burns.")]
    [Range(0f, 0.4f)] [SerializeField] private float nitroEnginePitchBoost = 0.08f;
    [Range(0f, 1f)] [SerializeField] private float nitroEngineVolumeBoost = 0.2f;

    [Header("Collisions")]
    [Tooltip("Plays at the moment of the crash that ends the run.")]
    [SerializeField] private Sfx crash = new Sfx();
    [Tooltip("Plays for bumps and side contacts that do not end the run.")]
    [SerializeField] private Sfx hit = new Sfx();
    [Tooltip("Music loudness (fraction) and cutoff frequency (Hz) while the game over screen is shown. The low cutoff muffles the music.")]
    [Range(0f, 1f)] [SerializeField] private float gameOverMusicLevel = 0.3f;
    [Range(200f, 22000f)] [SerializeField] private float gameOverMusicCutoff = 700f;
    [Min(0.01f)] [SerializeField] private float duckTime = 0.25f;

    [Header("Traffic")]
    [Tooltip("Pause the 3D sounds of the traffic vehicles when the game is over and continue them when the player resumes.")]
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

    // ------------------------------------------------------------------ public API

    /// <summary>Click sound for a button. Every Button gets it automatically, call this for anything else.</summary>
    public static void UiClick()
    {
        if (Instance != null) Instance.PlayUiClick();
    }

    /// <summary>The crash that ends the run (called by CollisionHandler).</summary>
    public static void Crash(float speedKmph)
    {
        if (Instance != null) Instance.PlayCrashSfx(speedKmph);
    }

    /// <summary>A bump or side contact that does not end the run. intensity 0..1 (called by CollisionHandler).</summary>
    public static void Hit(float intensity)
    {
        if (Instance != null) Instance.PlayHitSfx(intensity);
    }

    public void PlayUiClick()
    {
        OneShot(uiClick, 1f, 1f, uiVolume, uiGroup, true);
    }

    // ------------------------------------------------------------------ setup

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

        BuildSources();
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void Start()
    {
        if (isDuplicate) return;

        StartMusic();
        BindScene(); // sceneLoaded is not fired for the scene the manager was created in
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
        s.spatialBlend = 0f; // the player's own sounds are 2D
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

    // Finds the car and the traffic of the scene that was just loaded.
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
            StartEngine(); // the car starts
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
        foreach (Button b in FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (b.GetComponent<NoUiClick>() != null) continue; // touch control buttons make their own sounds
            if (hookedButtons.Add(b)) b.onClick.AddListener(PlayUiClick);
        }
    }

    // ------------------------------------------------------------------ update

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
            // The engine dies, the music is muffled and the traffic goes quiet.
            engineState = EngineState.Off;
            engineStartSource.Stop();
            if (pauseTrafficAudioOnCrash && traffic != null) traffic.SetTrafficAudioPaused(true);
        }
        else
        {
            // The run continues: traffic sounds come back and the engine starts again.
            if (pauseTrafficAudioOnCrash && traffic != null) traffic.SetTrafficAudioPaused(false);
            StartEngine();
        }
    }

    // ------------------------------------------------------------------ engine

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
                    // Braking down to the lowest speed: the engine stops.
                    if (braking && speed <= car.MinBrakeSpeedKmph + stopTriggerMargin)
                        EnterStopped(speed);
                    break;

                case EngineState.Stopped:
                    stopTimer += dt;
                    lowestSpeed = Mathf.Min(lowestSpeed, speed);

                    // The stop sound always plays first, the start sound waits for it.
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

        float volume = Mathf.Clamp01(engineLoop.volume * masterVolume * engineVolume * loopGain * loudness);

        if (volume > 0.002f && engineLoop.clip != null)
        {
            if (!engineLoopSource.isPlaying)
            {
                engineLoopSource.clip = engineLoop.clip;
                engineLoopSource.time = Random.value * engineLoop.clip.length; // never starts at the same point
                engineLoopSource.Play();
            }

            engineLoopSource.volume = volume;
            engineLoopSource.pitch = enginePitch;
        }
        else if (engineLoopSource.isPlaying)
        {
            engineLoopSource.Stop();
        }
    }

    // ------------------------------------------------------------------ gear shift

    // The car fires GearShifted when the clutch goes in and ShiftCompleted when it is released, the same two moments
    // the camera kick and the body pitch use, so the sound is in sync with them.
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

        // Downshifts sound a little lower. Low gears hit a bit harder than high gears.
        float gearT = car.GearCount > 1 ? Mathf.Clamp01((Mathf.Max(from, to) - 1f) / (car.GearCount - 1f)) : 1f;
        float volumeScale = Mathf.Lerp(1f, 0.85f, gearT);
        float pitchScale = upshift ? 1f : 0.92f;

        OneShot(gearShift, volumeScale, pitchScale, engineVolume, engineGroup);
    }

    // ------------------------------------------------------------------ nitro

    // Both events come from the same place that drives the exhaust particles, so sound and flame start and end together.
    private void OnNitroStarted()
    {
        if (car == null || car.IsCrashed) return;

        nitroActive = true;
        nitroOnTime = 0f;
        if (!nitroLoopSource.isPlaying) nitroFade = 0f;

        OneShot(nitroBegin, 1f, 1f, sfxVolume, sfxGroup);
    }

    private void OnNitroStopped(float flameLevel)
    {
        nitroActive = false;

        // The end sound goes with the backfire pop. Not when the run ended in a crash.
        if (car != null && !car.IsCrashed && flameLevel >= nitroEndMinLevel)
            OneShot(nitroEnd, Mathf.Lerp(0.6f, 1f, flameLevel), 1f, sfxVolume, sfxGroup);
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

        // The loop follows the flame size, so it grows with the nitro speed and dies down with the flame.
        float volume = Mathf.Clamp01(nitroLoop.volume * masterVolume * sfxVolume * Mathf.Pow(level, 0.85f) * nitroFade);

        if (volume > 0.002f && nitroLoop.clip != null)
        {
            if (!nitroLoopSource.isPlaying)
            {
                nitroLoopSource.clip = nitroLoop.clip;
                nitroLoopSource.time = Random.value * nitroLoop.clip.length;
                nitroLoopSource.Play();
            }

            nitroLoopSource.volume = volume;
            nitroLoopSource.pitch = Mathf.Lerp(0.9f, 1.12f, level);
        }
        else if (!nitroActive && nitroLoopSource.isPlaying)
        {
            nitroLoopSource.Stop();
            nitroFade = 0f;
        }
    }

    // ------------------------------------------------------------------ collisions

    private void PlayCrashSfx(float speedKmph)
    {
        float topSpeed = car != null ? Mathf.Max(1f, car.TopSpeedKmph) : 100f;
        float intensity = Mathf.Clamp01(speedKmph / topSpeed);

        // Louder and deeper the faster the crash was.
        OneShot(crash, Mathf.Lerp(0.7f, 1f, intensity), Mathf.Lerp(1.04f, 0.94f, intensity), sfxVolume, sfxGroup);
    }

    private void PlayHitSfx(float intensity)
    {
        intensity = Mathf.Clamp01(intensity);
        OneShot(hit, Mathf.Lerp(0.45f, 1f, intensity), Mathf.Lerp(1.06f, 0.92f, intensity), sfxVolume, sfxGroup);
    }

    // ------------------------------------------------------------------ music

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

        // Muffle the music on game over: sweep a low-pass filter down (in octaves, so the sweep sounds even).
        cutoffBlend = Mathf.MoveTowards(cutoffBlend, gameOver ? 1f : 0f, dt / duckTime);
        musicLowpass.cutoffFrequency = Mathf.Exp(Mathf.Lerp(Mathf.Log(OpenCutoff), Mathf.Log(gameOverMusicCutoff), cutoffBlend));

        musicFade = musicFadeInTime > 0f ? Mathf.MoveTowards(musicFade, 1f, dt / musicFadeInTime) : 1f;

        musicSource.volume = music.volume * masterVolume * musicVolume * musicDuck * musicFade;
    }

    // ------------------------------------------------------------------ playing helpers

    private void PlayOn(AudioSource source, Sfx sfx, float volumeScale, float category, AudioMixerGroup group)
    {
        if (sfx == null || sfx.clip == null) return;

        source.outputAudioMixerGroup = group;
        source.clip = sfx.clip;
        source.volume = Mathf.Clamp01(sfx.volume * volumeScale * category * masterVolume);
        source.pitch = 1f + Random.Range(-sfx.pitchVariation, sfx.pitchVariation);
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
        if (ignorePause && s.isPlaying) s = NextOneShot(); // two quick clicks should not cut each other off

        s.outputAudioMixerGroup = group;
        s.ignoreListenerPause = ignorePause;
        s.clip = sfx.clip;
        s.volume = Mathf.Clamp01(sfx.volume * volumeScale * category * masterVolume);
        s.pitch = pitchScale * (1f + Random.Range(-sfx.pitchVariation, sfx.pitchVariation));
        s.Play();
    }
}