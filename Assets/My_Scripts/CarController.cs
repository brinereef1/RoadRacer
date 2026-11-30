using System.Collections;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class CarController : MonoBehaviour
{
    public enum SnapAnchor
    {
        World,
        LaneCenter,
        RoadEdge
    }

    [TabGroup("Car", "Road")]
    [MinValue(1)]
    [SerializeField] private int laneCount = 4;

    [TabGroup("Car", "Road")]
    [MinValue(0.1f)]
    [SuffixLabel("m")]
    [SerializeField] private float laneWidth = 3f;

    [TabGroup("Car", "Road")]
    [MinValue(1)]
    [SerializeField] private int subdivisionsPerLane = 4;

    [TabGroup("Car", "Road")]
    [EnumToggleButtons]
    [SerializeField] private SnapAnchor snapAnchor = SnapAnchor.World;

    [TabGroup("Car", "Motion")]
    [MinValue(0)]
    [SuffixLabel("km/h")]
    [SerializeField] private float baseSpeedKmph = 40f;

    [TabGroup("Car", "Motion")]
    [MinValue(0)]
    [SuffixLabel("km/h")]
    [SerializeField] private float topSpeedKmph = 100f;

    [TabGroup("Car", "Motion")]
    [MinValue(0)]
    [SuffixLabel("km/h/s")]
    [SerializeField] private float decelerationKmph = 35f;

    [TabGroup("Car", "Motion")]
    [MinValue(0)]
    [SuffixLabel("km/h/s")]
    [SerializeField] private float brakeDecelerationKmph = 60f;

    [TabGroup("Car", "Motion")]
    [MinValue(0)]
    [SuffixLabel("km/h")]
    [SerializeField] private float minBrakeSpeedKmph = 10f;

    [TabGroup("Car", "Motion")]
    [MinValue(0)]
    [SuffixLabel("km/h/s")]
    [SerializeField] private float recoverAccelKmph = 25f;

    [TabGroup("Car", "Motion")]
    [SerializeField] private KeyCode throttleKey = KeyCode.UpArrow;

    [TabGroup("Car", "Motion")]
    [SerializeField] private KeyCode brakeKey = KeyCode.DownArrow;

    [TabGroup("Car", "Motion")]
    [SerializeField] private KeyCode altThrottleKey = KeyCode.W;

    [TabGroup("Car", "Motion")]
    [SerializeField] private KeyCode altBrakeKey = KeyCode.S;

    [TabGroup("Car", "Engine")]
    [MinValue(0)]
    [SuffixLabel("rpm")]
    [SerializeField] private float idleRpm = 1000f;

    [TabGroup("Car", "Engine")]
    [MinValue(0)]
    [SuffixLabel("rpm")]
    [SerializeField] private float redlineRpm = 7000f;

    [TabGroup("Car", "Engine")]
    [MinValue(0)]
    [SuffixLabel("rpm")]
    [SerializeField] private float shiftUpRpm = 6200f;

    [TabGroup("Car", "Engine")]
    [MinValue(0)]
    [SuffixLabel("rpm")]
    [SerializeField] private float shiftDownRpm = 3000f;

    [TabGroup("Car", "Engine")]
    [MinValue(0)]
    [SuffixLabel("km/h/s")]
    [SerializeField] private float maxAccelerationKmph = 28f;

    [TabGroup("Car", "Engine")]
    [SerializeField] private AnimationCurve torqueCurve;

    [TabGroup("Car", "Engine")]
    [MinValue(0)]
    [SuffixLabel("s")]
    [SerializeField] private float rpmSmoothTime = 0.07f;

    [TabGroup("Car", "Gears")]
    [MinValue(1)]
    [SerializeField] private int gearCount = 5;

    [TabGroup("Car", "Gears")]
    [Range(0.1f, 0.95f)]
    [SerializeField] private float firstGearTopSpeedFraction = 0.5f;

    [TabGroup("Car", "Gears")]
    [SerializeField] private bool startInFirstGear = true;

    [TabGroup("Car", "Gears")]
    [SerializeField] private KeyCode shiftUpKey = KeyCode.T;

    [TabGroup("Car", "Gears")]
    [SerializeField] private KeyCode shiftDownKey = KeyCode.G;

    [TabGroup("Car", "Gears")]
    [MinValue(0.05f)]
    [SuffixLabel("s")]
    [SerializeField] private float shiftClutchTime = 0.45f;

    [TabGroup("Car", "Gears")]
    [SerializeField] private bool requireThrottleToUpshift = true;

    [TabGroup("Car", "Gears")]
    [Range(0.5f, 1f)]
    [SerializeField] private float upshiftThresholdFraction = 0.97f;

    [TabGroup("Car", "Gears")]
    [SerializeField] private bool revLimiter = true;

    [TabGroup("Car", "Gears")]
    [SerializeField] private bool blockOverRevDownshift = true;

    [TabGroup("Car", "Gears")]
    [ShowIf("blockOverRevDownshift")]
    [MinValue(1)]
    [SerializeField] private float overRevTolerance = 1.05f;

    [TabGroup("Car", "Gears")]
    [MinValue(1)]
    [SerializeField] private float engineBrakeMultiplier = 1.5f;

    [TabGroup("Car", "Gears")]
    [SuffixLabel("deg")]
    [SerializeField] private float shiftDipPitch = 2.2f;

    [TabGroup("Car", "Gears")]
    [SuffixLabel("deg")]
    [SerializeField] private float shiftSurgePitch = 4f;

    [TabGroup("Car", "Gears")]
    [Range(1f, 8f)]
    [SuffixLabel("Hz")]
    [SerializeField] private float shiftPitchFrequency = 3.2f;

    [TabGroup("Car", "Gears")]
    [Range(0.2f, 1.2f)]
    [SerializeField] private float shiftPitchDamping = 0.4f;

    [TabGroup("Car", "Gears")]
    [SuffixLabel("deg")]
    [SerializeField] private float accelTiltAngle = 2f;

    [TabGroup("Car", "Gears")]
    [MinValue(0)]
    [SuffixLabel("deg/s")]
    [SerializeField] private float accelTiltSpeed = 8f;

    [TabGroup("Car", "Nitrous")]
    [SerializeField] private KeyCode nitrousKey = KeyCode.N;

    [TabGroup("Car", "Nitrous")]
    [MinValue(0)]
    [SuffixLabel("km/h")]
    [SerializeField] private float nitrousTopSpeedKmph = 140f;

    [TabGroup("Car", "Nitrous")]
    [MinValue(0)]
    [SuffixLabel("km/h/s")]
    [SerializeField] private float nitrousAccelerationKmph = 45f;

    [TabGroup("Car", "Nitrous")]
    [MinValue(0)]
    [SuffixLabel("s")]
    [SerializeField] private float nitrousCapacitySeconds = 3f;

    [TabGroup("Car", "Nitrous")]
    [MinValue(0)]
    [SuffixLabel("s/s")]
    [SerializeField] private float nitrousRefillRate = 0.5f;

    [TabGroup("Car", "Nitrous")]
    [SerializeField] private Image nitrousFillImage;

    [TabGroup("Car", "Nitrous")]
    [SerializeField] private Volume motionBlurVolume;

    [TabGroup("Car", "Nitrous")]
    [MinValue(0.1f)]
    [SuffixLabel("intensity/s")]
    [SerializeField] private float nitroMotionBlurFollowSpeed = 5f;

    [TabGroup("Car", "Nitrous")]
    [SerializeField] private NitroExhaustSettings nitroExhaust = new NitroExhaustSettings();

    [TabGroup("Car", "Crash")]
    [SerializeField] private ParticleSystem explosionParticleSystem;

    [TabGroup("Car", "Road")]
    [SerializeField] private RoadSpawner roadSpawner;

    private float roadCenterX;
    private const float KmphToUnits = 1000f / 3600f;
    private float[] gearCaps;
    private float[] gearPull;
    private float currentSpeedKmph;
    private int currentGear = 1;
    private float shiftTimer;
    private float shiftTotalTime;
    private float shiftStartSpeed;
    private float shiftTargetSpeed;
    private bool shiftDipping;
    private int shiftFromGear;
    private float pitchVelocity;
    private float displayRpm;
    private float rpmVelocity;
    private float currentPitch;
    private float currentAccelPitch;
    private bool isAccelerating;
    private float nitrousRemaining;
    private bool isBoosting;
    private readonly List<NitroExhaustEffect> nitroExhaustEffects = new List<NitroExhaustEffect>();
    private bool nitroExhaustSearched;
    private float nitroFlameLevel;
    private bool nitroWasBurning;
    private MotionBlur nitroMotionBlur;
    private float nitroMotionBlurStartSpeedKmph;
    private float currentNitroMotionBlurIntensity;
    private bool nitroMotionBlurWasUsed;

    public event System.Action<int, int> GearShifted;

    public event System.Action<int, int> ShiftCompleted;

    public bool UpshiftReady =>
        !crashed && gearCaps != null && shiftTimer <= 0f && currentGear < gearCount &&
        (!requireThrottleToUpshift || IsThrottleHeld()) &&
        currentSpeedKmph >= GearLimitSpeed(currentGear) * upshiftThresholdFraction;

    [FoldoutGroup("Debug Runtime")]
    [ShowIf("@UnityEngine.Application.isPlaying")]
    [ShowInInspector, ReadOnly]
    [SuffixLabel("km/h")]
    public float CurrentSpeedKmph => currentSpeedKmph;

    [FoldoutGroup("Debug Runtime")]
    [ShowIf("@UnityEngine.Application.isPlaying")]
    [ShowInInspector, ReadOnly]
    [SuffixLabel("rpm")]
    public float CurrentRpm => displayRpm;

    [FoldoutGroup("Debug Runtime")]
    [ShowIf("@UnityEngine.Application.isPlaying")]
    [ShowInInspector, ReadOnly]
    [ProgressBar(0, 1)]
    public float RpmNormalized => Mathf.InverseLerp(idleRpm, redlineRpm, CurrentRpm);

    [FoldoutGroup("Debug Runtime")]
    [ShowIf("@UnityEngine.Application.isPlaying")]
    [ShowInInspector, ReadOnly]
    public int CurrentGear => currentGear;

    [FoldoutGroup("Debug Runtime")]
    [ShowIf("@UnityEngine.Application.isPlaying")]
    [ShowInInspector, ReadOnly]
    public bool IsShifting => shiftTimer > 0f;

    [FoldoutGroup("Debug Runtime")]
    [ShowIf("@UnityEngine.Application.isPlaying")]
    [ShowInInspector, ReadOnly]
    public bool IsBoosting => isBoosting;

    public float NitroEffectIntensity => currentNitroMotionBlurIntensity;

    [FoldoutGroup("Debug Runtime")]
    [ShowIf("@UnityEngine.Application.isPlaying")]
    [ShowInInspector, ReadOnly]
    [SuffixLabel("s")]
    public float NitrousRemaining => nitrousRemaining;

    [FoldoutGroup("Debug Runtime")]
    [ShowIf("@UnityEngine.Application.isPlaying")]
    [ShowInInspector, ReadOnly]
    [ProgressBar(0, 1)]
    public float NitrousNormalized => nitrousCapacitySeconds > 0f ? nitrousRemaining / nitrousCapacitySeconds : 0f;

    public int GearCount => gearCount;
    public float CurrentGearTopSpeedKmph => gearCaps == null ? topSpeedKmph : GearLimitSpeed(currentGear);

    public float BaseSpeedKmph => baseSpeedKmph;
    public float TopSpeedKmph => topSpeedKmph;
    public float NitrousTopSpeedKmph => nitrousTopSpeedKmph;

    public int LaneCount => laneCount;
    public float LaneWidth => laneWidth;

    public float GetLaneCenterX(int lane)
    {
        lane = Mathf.Clamp(lane, 0, laneCount - 1);

        float halfRoad = laneCount * laneWidth * 0.5f;

        float minLaneX = roadCenterX
                        - halfRoad
                        + laneWidth * 0.5f;

        return minLaneX + lane * laneWidth;
    }

    [TabGroup("Car", "Steering")]
    [MinValue(0)]
    [SuffixLabel("m/s")]
    [SerializeField] private float steerSpeed = 8f;

    [TabGroup("Car", "Steering")]
    [SerializeField] private bool realisticLateralMotion = true;

    [TabGroup("Car", "Steering")]
    [MinValue(0)]
    [SuffixLabel("s")]
    [SerializeField] private float smoothing = 0.08f;

    [TabGroup("Car", "Steering")]
    [ShowIf("realisticLateralMotion")]
    [MinValue(0.01f)]
    [SuffixLabel("s")]
    [SerializeField] private float lateralSmoothTime = 0.1f;

    [TabGroup("Car", "Steering")]
    [ShowIf("realisticLateralMotion")]
    [MinValue(1)]
    [SerializeField] private float lateralSpeedHeadroom = 1.4f;

    [TabGroup("Car", "Steering")]
    [MinValue(0)]
    [SuffixLabel("s")]
    [SerializeField] private float longPressThreshold = 0.4f;

    [TabGroup("Car", "Steering")]
    [Range(0f, 1f)]
    [SerializeField] private float laneSnapSensitivity = 1f / 3f;

    [TabGroup("Car", "Visuals")]
    [InfoBox("Leave Car Body empty to use this transform for lean and pitch.")]
    [SerializeField] private Transform carBody;

    [TabGroup("Car", "Visuals")]
    [BoxGroup("Car/Visuals/Body Lean")]
    [SuffixLabel("deg")]
    [SerializeField] private float maxTiltAngle = 10f;

    [TabGroup("Car", "Visuals")]
    [BoxGroup("Car/Visuals/Body Lean")]
    [MinValue(0)]
    [SerializeField] private float rollPerLateralAccel = 0.3f;

    [TabGroup("Car", "Visuals")]
    [BoxGroup("Car/Visuals/Body Lean")]
    [Range(0.5f, 5f)]
    [SuffixLabel("Hz")]
    [SerializeField] private float rollFrequency = 1.6f;

    [TabGroup("Car", "Visuals")]
    [BoxGroup("Car/Visuals/Body Lean")]
    [Range(0.2f, 1.5f)]
    [SerializeField] private float rollDamping = 0.55f;

    [TabGroup("Car", "Visuals")]
    [BoxGroup("Car/Visuals/Steer Yaw")]
    [SuffixLabel("deg")]
    [SerializeField] private float maxYawAngle = 10f;

    [TabGroup("Car", "Visuals")]
    [BoxGroup("Car/Visuals/Steer Yaw")]
    [MinValue(0.01f)]
    [SuffixLabel("s")]
    [SerializeField] private float headingSmoothTime = 0.18f;

    [TabGroup("Car", "Visuals")]
    [BoxGroup("Car/Visuals/Front Wheels")]
    [SerializeField] private Transform frontLeftWheel;

    [TabGroup("Car", "Visuals")]
    [BoxGroup("Car/Visuals/Front Wheels")]
    [SerializeField] private Transform frontRightWheel;

    [TabGroup("Car", "Visuals")]
    [BoxGroup("Car/Visuals/Front Wheels")]
    [SuffixLabel("deg")]
    [SerializeField] private float maxWheelSteerAngle = 25f;

    [TabGroup("Car", "Visuals")]
    [BoxGroup("Car/Visuals/Front Wheels")]
    [MinValue(0)]
    [SerializeField] private float wheelSteerPerLateralAccel = 0.8f;

    [TabGroup("Car", "Visuals")]
    [BoxGroup("Car/Visuals/Front Wheels")]
    [MinValue(0)]
    [SuffixLabel("deg/s")]
    [SerializeField] private float wheelSteerSpeed = 120f;

    [TabGroup("Car", "Upgrades")]
    [SerializeField] private VehicleUpgradeConfig upgradeConfig;

    [TabGroup("Car", "Upgrades")]
    [MinValue(0)]
    [SuffixLabel("%")]
    [SerializeField] private float topSpeedPerLevel = 8f;

    [TabGroup("Car", "Upgrades")]
    [MinValue(0)]
    [SuffixLabel("%")]
    [SerializeField] private float handlingPerLevel = 10f;

    [TabGroup("Car", "Upgrades")]
    [MinValue(0)]
    [SuffixLabel("%")]
    [SerializeField] private float brakingPerLevel = 12f;

    [TabGroup("Car", "Upgrades")]
    [MinValue(0)]
    [SuffixLabel("%")]
    [SerializeField] private float nitrousPerLevel = 20f;

    [TabGroup("Car", "Visuals")]
    [BoxGroup("Car/Visuals/Vehicle Parts")]
    [SerializeField] private string tirePartsName = "TIREPARTS";

    [TabGroup("Car", "Visuals")]
    [BoxGroup("Car/Visuals/Vehicle Parts")]
    [SerializeField] private string frontLeftTireName = "TIRE1";

    [TabGroup("Car", "Visuals")]
    [BoxGroup("Car/Visuals/Vehicle Parts")]
    [SerializeField] private string frontRightTireName = "TIRE2";

    [TabGroup("Car", "Visuals")]
    [BoxGroup("Car/Visuals/Vehicle Parts")]
    [SerializeField] private string steeringPartsName = "STEERINGPARTS";

    [TabGroup("Car", "Visuals")]
    [BoxGroup("Car/Visuals/Vehicle Parts")]
    [SerializeField] private string steerHandleName = "STEERINGPART";

    [TabGroup("Car", "Visuals")]
    [BoxGroup("Car/Visuals/Cockpit")]
    [SerializeField] private string cockpitChildName = "Cockpit";

    [TabGroup("Car", "Visuals")]
    [BoxGroup("Car/Visuals/Steer Handle")]
    [SerializeField] private Transform steerHandle;

    [TabGroup("Car", "Visuals")]
    [BoxGroup("Car/Visuals/Steer Handle")]
    [Range(0f, 180f)]
    [SuffixLabel("deg")]
    [SerializeField] private float maxHandleAngle = 60f;

    [TabGroup("Car", "Visuals")]
    [BoxGroup("Car/Visuals/Steer Handle")]
    [MinValue(0f)]
    [SuffixLabel("s")]
    [SerializeField] private float handleSmoothTime = 0.1f;

    [TabGroup("Car", "Visuals")]
    [BoxGroup("Car/Visuals/Steer Handle")]
    [SerializeField] private Vector3 handleAxis = Vector3.up;

    [TabGroup("Car", "Visuals")]
    [BoxGroup("Car/Visuals/Steer Handle")]
    [SerializeField] private bool invertHandle = false;

    [TabGroup("Car", "Visuals")]
    [BoxGroup("Car/Visuals/Steer Handle")]
    [SerializeField] private bool manualHandle = false;

    [TabGroup("Car", "Visuals")]
    [BoxGroup("Car/Visuals/Steer Handle")]
    [ShowIf("manualHandle")]
    [Range(-180f, 180f)]
    [SuffixLabel("deg")]
    [SerializeField] private float manualHandleAngle = 0f;

    private float minX;
    private float maxX;
    private float subdivisionStep;
    private float anchorX;
    private float steerTarget;
    private float currentVelocity;
    private bool wasSteering;
    private float pressDuration;

    private Quaternion bodyBaseRotation;
    private Quaternion carBaseRotation;
    private Quaternion frontLeftBaseRotation;
    private Quaternion frontRightBaseRotation;
    private Quaternion steerHandleBaseRotation;
    private bool started;
    private bool upgradeBaseCaptured;
    private float baseTopSpeed;
    private float baseNitrousTop;
    private float baseSteerSpeed;
    private float baseSmoothing;
    private float baseBrakeDecel;
    private float baseNitrousCapacity;
    private float currentHandleAngle;
    private float handleVelocity;
    private float currentTilt;
    private float currentYaw;
    private float currentWheelSteer;
    private float yawVelocity;
    private float rollVelocity;
    private float lateralMid;
    private float lateralMidVelocity;
    private float lastLateralVelocity;
    private float filteredLateralAccel;
    private float handlingMultiplier = 1f;
    private bool cockpitView;
    private bool crashed;
    private bool crashPositionLocked;
    private Transform boundVehicle;
    private Coroutine blinkRoutine;
    private float crashDecelKmph;
    private int blockDir;
    private float blockTimer;
    private float steerLockTimer;
    private Vector3 impactAmp;
    private float impactTime = 99f;

    public float LeanFactor => Mathf.Approximately(maxTiltAngle, 0f) ? 0f : currentTilt / maxTiltAngle;

    void Start()
    {
        QualitySettings.vSyncCount = 1;
        Application.targetFrameRate = 60;

        if (roadSpawner == null)
            roadSpawner = FindAnyObjectByType<RoadSpawner>();

        roadCenterX = roadSpawner != null
            ? roadSpawner.RoadCenterX
            : 0f;

        if (roadSpawner != null)
        {
            laneWidth = roadSpawner.DrivableRoadWidth
                        / Mathf.Max(1, laneCount);
        }

        float halfRoad = laneCount * laneWidth * 0.5f;

        minX = roadCenterX - halfRoad + laneWidth * 0.5f;
        maxX = roadCenterX + halfRoad - laneWidth * 0.5f;

        subdivisionStep = laneWidth / subdivisionsPerLane;

        switch (snapAnchor)
        {
            case SnapAnchor.World:      anchorX = 0f; break;
            case SnapAnchor.LaneCenter: anchorX = minX; break;
            case SnapAnchor.RoadEdge: anchorX = roadCenterX - halfRoad; break;
        }

        steerTarget = Mathf.Clamp(transform.position.x, minX, maxX);
        lateralMid = transform.position.x;

        currentSpeedKmph = baseSpeedKmph;
        nitrousRemaining = nitrousCapacitySeconds;

        CacheNitroMotionBlur();

        if (nitrousFillImage != null)
        {
            nitrousFillImage.type = Image.Type.Filled;
            UpdateNitrousUI();
        }

        BuildEngineTables();
        SetGearForSpeed(baseSpeedKmph);
        displayRpm = SpeedToRpm();

        carBaseRotation = transform.localRotation;
        if (carBody == null) carBody = transform;
        bodyBaseRotation = carBody.localRotation;

        CaptureVisualBases();
        started = true;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (Application.isPlaying || upgradeConfig == null) return;

        bool changed = upgradeConfig.Sync(topSpeedKmph, steerSpeed, brakeDecelerationKmph, nitrousCapacitySeconds,
            topSpeedPerLevel, handlingPerLevel, brakingPerLevel, nitrousPerLevel);
        if (changed) UnityEditor.EditorUtility.SetDirty(upgradeConfig);
    }
#endif

    public void ResumeAfterCrash()
    {
        crashed = false;
        crashPositionLocked = false;
        crashDecelKmph = 0f;

        currentSpeedKmph = Mathf.Max(currentSpeedKmph, baseSpeedKmph);
        SetGearForSpeed(currentSpeedKmph);
        displayRpm = SpeedToRpm();
        rpmVelocity = 0f;

        shiftTimer = 0f;
        shiftDipping = false;
        currentPitch = 0f;
        pitchVelocity = 0f;
        blockTimer = 0f;
        steerLockTimer = 0f;
        blockDir = 0;
        currentVelocity = 0f;
        lateralMidVelocity = 0f;
        lastLateralVelocity = 0f;
        filteredLateralAccel = 0f;
        wasSteering = false;
        pressDuration = 0f;
        steerTarget = SnapToSubdivision(transform.position.x);
        lateralMid = steerTarget;
    }

    public void Blink(int blinks, float interval)
    {
        if (blinkRoutine != null)
        {
            StopCoroutine(blinkRoutine);
            if (boundVehicle != null) boundVehicle.gameObject.SetActive(true);
        }
        blinkRoutine = StartCoroutine(BlinkRoutine(blinks, interval));
    }

    private IEnumerator BlinkRoutine(int blinks, float interval)
    {
        bool canSwitchVehicle = boundVehicle != null && boundVehicle != transform && !transform.IsChildOf(boundVehicle);

        if (canSwitchVehicle)
        {
            GameObject vehicleObject = boundVehicle.gameObject;

            for (int b = 0; b < blinks; b++)
            {
                vehicleObject.SetActive(false);
                yield return new WaitForSeconds(interval);
                vehicleObject.SetActive(true);
                yield return new WaitForSeconds(interval);
            }

            vehicleObject.SetActive(true);
        }
        else
        {
            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            bool[] wasOn = new bool[renderers.Length];
            for (int i = 0; i < renderers.Length; i++) wasOn[i] = renderers[i].enabled;

            for (int b = 0; b < blinks; b++)
            {
                SetRenderers(renderers, wasOn, false);
                yield return new WaitForSeconds(interval);
                SetRenderers(renderers, wasOn, true);
                yield return new WaitForSeconds(interval);
            }
        }

        blinkRoutine = null;
    }

    private static void SetRenderers(Renderer[] renderers, bool[] wasOn, bool visible)
    {
        for (int i = 0; i < renderers.Length; i++)
            if (renderers[i] != null && wasOn[i]) renderers[i].enabled = visible;
    }

    public bool CockpitView => cockpitView;

    public void SetCockpitView(bool inside)
    {
        cockpitView = inside;
        ApplyCockpitState();
    }

    private static string NormalizeName(string value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;

        System.Text.StringBuilder sb = new System.Text.StringBuilder(value.Length);
        for (int i = 0; i < value.Length; i++)
            if (char.IsLetterOrDigit(value[i])) sb.Append(char.ToLowerInvariant(value[i]));
        return sb.ToString();
    }

    private static string PathUnder(Transform root, Transform t)
    {
        string path = t.name;
        for (Transform p = t.parent; p != null && p != root; p = p.parent) path = p.name + "/" + path;
        return path;
    }

    private void SetupNitroExhaust(Transform searchRoot)
    {
        nitroExhaustSearched = true;

        for (int i = 0; i < nitroExhaustEffects.Count; i++) nitroExhaustEffects[i].Dispose();
        nitroExhaustEffects.Clear();

        if (searchRoot == null || nitroExhaust == null || !nitroExhaust.enabled) return;

        string target = NormalizeName(nitroExhaust.exhaustName);
        if (target.Length == 0) return;

        System.Text.StringBuilder similar = new System.Text.StringBuilder();

        foreach (Transform t in searchRoot.GetComponentsInChildren<Transform>(true))
        {
            if (t == searchRoot) continue;

            string n = NormalizeName(t.name);
            if (n == target || n.StartsWith(target))
            {
                if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);

                nitroExhaustEffects.Add(NitroExhaustEffect.Create(t, transform, nitroExhaust));
            }
            else if (n.Contains("nitro") || n.Contains("exhaust"))
            {
                if (similar.Length > 0) similar.Append(", ");
                similar.Append(PathUnder(searchRoot, t));
            }
        }

        if (nitroExhaustEffects.Count > 0) return;

        Debug.LogWarning($"CarController: no '{nitroExhaust.exhaustName}' object was found under '{searchRoot.name}', so there are no nitro flames." +
                         (similar.Length > 0 ? $" Objects with 'nitro' or 'exhaust' in the name: {similar}." : " No object with 'nitro' or 'exhaust' in its name exists there either."), this);
    }

    private void UpdateNitroExhaust()
    {
        if (!nitroExhaustSearched) SetupNitroExhaust(boundVehicle != null ? boundVehicle : transform);

        bool nitroOn = isBoosting && !crashed;
        float intensity = Mathf.Clamp01(currentNitroMotionBlurIntensity);
        float minimum = nitroExhaust != null ? nitroExhaust.minimumWhileBoosting : 0.3f;
        float riseSpeed = nitroExhaust != null ? nitroExhaust.riseSpeed : 6f;
        float fallSpeed = nitroExhaust != null ? nitroExhaust.fallSpeed : 5f;
        float levelTarget = nitroOn ? Mathf.Lerp(minimum, 1f, intensity) : 0f;
        nitroFlameLevel = Mathf.MoveTowards(nitroFlameLevel, levelTarget, (levelTarget > nitroFlameLevel ? riseSpeed : fallSpeed) * Time.deltaTime);

        if (nitroOn && !nitroWasBurning) NitroStarted?.Invoke();
        else if (!nitroOn && nitroWasBurning) NitroStopped?.Invoke(nitroFlameLevel);
        nitroWasBurning = nitroOn;

        if (nitroExhaustEffects.Count == 0) return;

        bool preview = nitroExhaust.previewKey != KeyCode.None && Input.GetKey(nitroExhaust.previewKey);
        bool burning = (isBoosting || preview) && !crashed;
        float speedIntensity = preview && !isBoosting ? 1f : Mathf.Clamp01(currentNitroMotionBlurIntensity);
        float flameTarget = burning ? Mathf.Lerp(nitroExhaust.minimumWhileBoosting, 1f, speedIntensity) : 0f;
        float afterglowTarget = burning ? 1f : (crashed ? 0f : speedIntensity);

        for (int i = 0; i < nitroExhaustEffects.Count; i++)
            nitroExhaustEffects[i].Tick(flameTarget, afterglowTarget, burning, Time.deltaTime);
    }

    private void ApplyCockpitState()
    {
        if (boundVehicle == null) return;

        for (int i = 0; i < boundVehicle.childCount; i++)
        {
            Transform child = boundVehicle.GetChild(i);

            if (string.Equals(child.name, cockpitChildName, System.StringComparison.OrdinalIgnoreCase))
                child.gameObject.SetActive(cockpitView);
            else if (child.GetComponentInChildren<Renderer>(true) != null)
                child.gameObject.SetActive(!cockpitView);
        }
    }

    public void BindVehicle(Transform vehicle)
    {
        if (vehicle == null) return;

        boundVehicle = vehicle;

        Transform tires = FindDeep(vehicle, tirePartsName);
        Transform tireRoot = tires != null ? tires : vehicle;
        Transform left = FindDeep(tireRoot, frontLeftTireName);
        Transform right = FindDeep(tireRoot, frontRightTireName);

        Transform steering = FindDeep(vehicle, steeringPartsName);
        Transform handle = FindDeep(steering != null ? steering : vehicle, steerHandleName);

        if (left != null) frontLeftWheel = left;
        else Debug.LogWarning($"CarController: '{frontLeftTireName}' not found under '{vehicle.name}'.", this);

        if (right != null) frontRightWheel = right;
        else Debug.LogWarning($"CarController: '{frontRightTireName}' not found under '{vehicle.name}'.", this);

        if (handle != null) steerHandle = handle;
        else Debug.LogWarning($"CarController: '{steerHandleName}' not found under '{vehicle.name}'.", this);

        CaptureVisualBases();
        ApplyCockpitState();
        SetupNitroExhaust(vehicle);
        ApplyUpgrades(vehicle.name);
    }

    public void ApplyUpgrades(string vehicleName)
    {
        if (!upgradeBaseCaptured)
        {
            baseTopSpeed = topSpeedKmph;
            baseNitrousTop = nitrousTopSpeedKmph;
            baseSteerSpeed = steerSpeed;
            baseSmoothing = smoothing;
            baseBrakeDecel = brakeDecelerationKmph;
            baseNitrousCapacity = nitrousCapacitySeconds;
            upgradeBaseCaptured = true;
        }

        float topMul = 1f + VehicleUpgrades.GetLevel(vehicleName, UpgradeStat.TopSpeed) * topSpeedPerLevel * 0.01f;
        float handleMul = 1f + VehicleUpgrades.GetLevel(vehicleName, UpgradeStat.Handling) * handlingPerLevel * 0.01f;
        float brakeMul = 1f + VehicleUpgrades.GetLevel(vehicleName, UpgradeStat.Braking) * brakingPerLevel * 0.01f;
        float nitroMul = 1f + VehicleUpgrades.GetLevel(vehicleName, UpgradeStat.Nitrous) * nitrousPerLevel * 0.01f;

        topSpeedKmph = baseTopSpeed * topMul;
        nitrousTopSpeedKmph = baseNitrousTop * topMul;
        steerSpeed = baseSteerSpeed * handleMul;
        smoothing = baseSmoothing / handleMul;
        handlingMultiplier = handleMul;
        brakeDecelerationKmph = baseBrakeDecel * brakeMul;
        nitrousCapacitySeconds = baseNitrousCapacity * nitroMul;

        if (!started) return;

        BuildEngineTables();
        SetGearForSpeed(currentSpeedKmph);
        displayRpm = SpeedToRpm();
        nitrousRemaining = nitrousCapacitySeconds;
        UpdateNitrousUI();
    }

    private void CaptureVisualBases()
    {
        if (frontLeftWheel != null) frontLeftBaseRotation = frontLeftWheel.localRotation;
        if (frontRightWheel != null) frontRightBaseRotation = frontRightWheel.localRotation;
        if (steerHandle != null) steerHandleBaseRotation = steerHandle.localRotation;
    }

    private static Transform FindDeep(Transform root, string childName)
    {
        if (root == null || string.IsNullOrEmpty(childName)) return null;

        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t != root && string.Equals(t.name, childName, System.StringComparison.OrdinalIgnoreCase)) return t;
        return null;
    }

    private void ApplySteerHandle()
    {
        if (steerHandle == null || !cockpitView) return;

        float wheelFraction = Mathf.Approximately(maxWheelSteerAngle, 0f) ? 0f : currentWheelSteer / maxWheelSteerAngle;
        float target = manualHandle
            ? manualHandleAngle
            : Mathf.Clamp(wheelFraction, -1f, 1f) * maxHandleAngle * (invertHandle ? -1f : 1f);

        currentHandleAngle = Mathf.SmoothDampAngle(currentHandleAngle, target, ref handleVelocity, handleSmoothTime);
        steerHandle.localRotation = steerHandleBaseRotation * Quaternion.AngleAxis(currentHandleAngle, handleAxis);
    }

    void Update()
    {
        if (Time.timeScale <= 0f) return;

        if (crashed)
        {
            isBoosting = false;
            UpdateCrashStop();
            UpdateNitrousMotionBlur();
            UpdateNitrousUI();
            UpdateNitroExhaust();
            return;
        }

        if (blockTimer > 0f) blockTimer -= Time.deltaTime;
        if (steerLockTimer > 0f) steerLockTimer -= Time.deltaTime;

        float input = steerLockTimer > 0f ? 0f : GetSteerInput();

        if (input != 0f)
        {
            steerTarget += input * steerSpeed * Time.deltaTime;
            steerTarget = Mathf.Clamp(steerTarget, minX, maxX);
            pressDuration += Time.deltaTime;
        }
        else if (wasSteering)
        {
            steerTarget = blockTimer > 0f
                ? FreeLaneCenter(steerTarget)
                : (pressDuration >= longPressThreshold)
                    ? SnapToLaneCenter(steerTarget)
                    : SnapToSubdivision(steerTarget);
            pressDuration = 0f;
        }

        float forwardSpeed = UpdateSpeed();

        Vector3 pos = transform.position;
        pos.x = StepLateral(pos.x);
        pos.z += forwardSpeed * Time.deltaTime;
        transform.position = pos;

        UpdateSteerVisuals(currentVelocity);

        UpdateNitrousMotionBlur();
        UpdateNitrousUI();
        UpdateNitroExhaust();
        wasSteering = input != 0f;
    }

    public bool IsCrashed => crashed;

    public bool IsThrottling => !crashed && (Input.GetKey(throttleKey) || Input.GetKey(altThrottleKey) || MobileInput.Throttle);

    public bool IsBrakePressed => !crashed && IsBraking();

    public float MinBrakeSpeedKmph => minBrakeSpeedKmph;

    public event System.Action NitroStarted;

    public event System.Action<float> NitroStopped;

    public float NitroFlameLevel => nitroFlameLevel;

    public void SlowDown(float kmph, float minKmph)
    {
        if (crashed) return;
        currentSpeedKmph = Mathf.Max(Mathf.Min(currentSpeedKmph, minKmph), currentSpeedKmph - kmph);
    }

    public void BlockSide(float x, int awayDir)
    {
        x = Mathf.Clamp(x, minX, maxX);
        Vector3 p = transform.position;
        p.x = x;
        transform.position = p;

        currentVelocity = 0f;
        lateralMid = steerTarget;
        lateralMidVelocity = 0f;
        blockDir = awayDir;
        blockTimer = 0.25f;
        steerTarget = awayDir > 0 ? Mathf.Max(steerTarget, x) : Mathf.Min(steerTarget, x);
        lateralMid = steerTarget;
        lateralMidVelocity = 0f;
    }

    public void ScaleSpeed(float factor)
    {
        if (crashed) return;
        currentSpeedKmph *= factor;
    }

    public void Impact(float pitch, float roll, float yaw)
    {
        impactAmp = new Vector3(pitch, roll, yaw);
        impactTime = 0f;
    }

    public void SideImpact(int awayDir, float shoveSpeed, float lockTime, float roll, float yaw)
    {
        if (crashed) return;
        blockDir = awayDir;
        blockTimer = 0.25f + lockTime;
        steerLockTimer = lockTime;
        steerTarget = FreeLaneCenter(transform.position.x);
        currentVelocity = awayDir * shoveSpeed;
        lateralMid = transform.position.x;
        lateralMidVelocity = 0f;
        Impact(0f, awayDir * roll, awayDir * yaw);
    }

    private Vector3 ImpactOffset()
    {
        impactTime += Time.deltaTime;
        float env = Mathf.Exp(-5f * impactTime);
        if (env < 0.005f) return Vector3.zero;

        return new Vector3(
            impactAmp.x * Mathf.Sin(impactTime * 22f),
            impactAmp.y * Mathf.Sin(impactTime * 18f),
            impactAmp.z * Mathf.Sin(impactTime * 14f)) * env;
    }

    public void LimitSpeed(float kmph)
    {
        currentSpeedKmph = Mathf.Min(currentSpeedKmph, kmph);
    }

    private float FreeLaneCenter(float x)
    {
        float lanePos = (x - minX) / laneWidth;
        int lane = blockDir > 0 ? Mathf.CeilToInt(lanePos) : Mathf.FloorToInt(lanePos);
        return Mathf.Clamp(minX + lane * laneWidth, minX, maxX);
    }

    public void BeginCrashStop(float decelKmph)
    {
        crashed = true;
        crashPositionLocked = false;
        crashDecelKmph = decelKmph;
        shiftTimer = 0f;
        shiftDipping = false;
        isBoosting = false;
        isAccelerating = false;

        if (explosionParticleSystem != null)
        {
            GameObject explosionObject = explosionParticleSystem.gameObject;
            if (!explosionObject.activeSelf)
                explosionObject.SetActive(true);

            explosionParticleSystem.Play(true);
        }
    }

    public void BeginImmediateCrashStop()
    {
        BeginCrashStop(0f);
        crashPositionLocked = true;
        currentSpeedKmph = 0f;

        Vector3 position = transform.position;
        steerTarget = position.x;
        lateralMid = position.x;
        currentVelocity = 0f;
        lateralMidVelocity = 0f;
        lastLateralVelocity = 0f;
        filteredLateralAccel = 0f;
        blockTimer = 0f;
        steerLockTimer = 0f;
        wasSteering = false;
        pressDuration = 0f;
        currentWheelSteer = 0f;
        UpdateRpm();
    }

    private void UpdateCrashStop()
    {
        shiftTimer = Mathf.Max(0f, shiftTimer - Time.deltaTime);

        if (crashPositionLocked)
        {
            currentSpeedKmph = 0f;
            currentVelocity = 0f;
            UpdateRpm();
            return;
        }

        currentSpeedKmph = Mathf.MoveTowards(currentSpeedKmph, 0f, crashDecelKmph * Time.deltaTime);

        Vector3 pos = transform.position;
        pos.x = StepLateral(pos.x);
        pos.z += currentSpeedKmph * KmphToUnits * Time.deltaTime;
        transform.position = pos;

        UpdateSteerVisuals(currentVelocity);
        UpdateRpm();
    }

    private float StepLateral(float x)
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f) return x;

        if (!realisticLateralMotion)
            return Mathf.SmoothDamp(x, steerTarget, ref currentVelocity, smoothing);

        float stageTime = Mathf.Max(0.01f, lateralSmoothTime / handlingMultiplier);
        float maxSideSpeed = steerSpeed * lateralSpeedHeadroom;

        lateralMid = Mathf.SmoothDamp(lateralMid, steerTarget, ref lateralMidVelocity, stageTime, Mathf.Infinity, dt);
        x = Mathf.SmoothDamp(x, lateralMid, ref currentVelocity, stageTime, maxSideSpeed, dt);

        if (Mathf.Abs(steerTarget - x) < 0.001f && Mathf.Abs(currentVelocity) < 0.02f)
        {
            x = steerTarget;
            lateralMid = steerTarget;
            currentVelocity = 0f;
            lateralMidVelocity = 0f;
        }

        return x;
    }

    private void UpdateSteerVisuals(float lateralVelocity)
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f) return;

        float forwardSpeed = Mathf.Max(currentSpeedKmph * KmphToUnits, 8f);
        float targetHeading = Mathf.Clamp(Mathf.Atan2(lateralVelocity, forwardSpeed) * Mathf.Rad2Deg, -maxYawAngle, maxYawAngle);
        currentYaw = Mathf.SmoothDamp(currentYaw, targetHeading, ref yawVelocity, headingSmoothTime, Mathf.Infinity, dt);

        float rawAccel = (lateralVelocity - lastLateralVelocity) / dt;
        lastLateralVelocity = lateralVelocity;
        filteredLateralAccel = Mathf.Lerp(filteredLateralAccel, rawAccel, 1f - Mathf.Exp(-dt / 0.05f));

        float maxRoll = Mathf.Max(maxTiltAngle, 0.01f);
        float rollTarget = maxRoll * (float)System.Math.Tanh(filteredLateralAccel * rollPerLateralAccel / maxRoll);
        float omega = 2f * Mathf.PI * rollFrequency;
        rollVelocity += (omega * omega * (rollTarget - currentTilt) - 2f * rollDamping * omega * rollVelocity) * dt;
        currentTilt += rollVelocity * dt;
        currentTilt = Mathf.Clamp(currentTilt, -maxTiltAngle * 1.3f, maxTiltAngle * 1.3f);

        float speedFactor = Mathf.Lerp(1f, 0.5f, Mathf.InverseLerp(0f, Mathf.Max(topSpeedKmph, 1f), currentSpeedKmph));
        float wheelTarget = Mathf.Clamp(filteredLateralAccel * wheelSteerPerLateralAccel * speedFactor, -maxWheelSteerAngle, maxWheelSteerAngle);
        currentWheelSteer = Mathf.MoveTowards(currentWheelSteer, wheelTarget, wheelSteerSpeed * dt);

        if (frontLeftWheel != null)
            frontLeftWheel.localRotation = frontLeftBaseRotation * Quaternion.Euler(0f, currentWheelSteer, 0f);
        if (frontRightWheel != null)
            frontRightWheel.localRotation = frontRightBaseRotation * Quaternion.Euler(0f, currentWheelSteer, 0f);

        ApplyCarOrientation();
        ApplySteerHandle();
    }

    private void ApplyCarOrientation()
    {
        float pitchDt = Mathf.Min(Time.deltaTime, 0.05f);
        float pitchTarget = shiftDipping && shiftTimer > 0f ? shiftDipPitch : 0f;
        float pitchOmega = PitchOmega;
        pitchVelocity += (pitchOmega * pitchOmega * (pitchTarget - currentPitch) - 2f * shiftPitchDamping * pitchOmega * pitchVelocity) * pitchDt;
        currentPitch += pitchVelocity * pitchDt;

        float targetAccelPitch = isAccelerating && shiftTimer <= 0f ? -accelTiltAngle : 0f;
        currentAccelPitch = Mathf.MoveTowards(currentAccelPitch, targetAccelPitch, accelTiltSpeed * Time.deltaTime);

        Vector3 impact = ImpactOffset();
        float pitch = currentPitch + currentAccelPitch + impact.x;
        float tilt = currentTilt + impact.y;
        float yaw = currentYaw + impact.z;

        if (carBody == transform)
        {
            transform.localRotation = carBaseRotation * Quaternion.Euler(pitch, yaw, tilt);
        }
        else
        {
            transform.localRotation = carBaseRotation * Quaternion.Euler(0f, yaw, 0f);
            carBody.localRotation = bodyBaseRotation * Quaternion.Euler(pitch, 0f, tilt);
        }
    }

    private float GetSteerInput()
    {
        float input = 0f;
        if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A) || MobileInput.Left) input -= 1f;
        if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D) || MobileInput.Right) input += 1f;
        return input;
    }

    private bool IsBraking()
    {
        return Input.GetKey(brakeKey) || Input.GetKey(altBrakeKey) || MobileInput.Brake;
    }

    private float GearLimitSpeed(int gear)
    {
        float cap = gearCaps[Mathf.Clamp(gear, 1, gearCount) - 1];
        if (isBoosting) cap *= nitrousTopSpeedKmph / Mathf.Max(topSpeedKmph, 1f);
        return cap;
    }

    private float EngineBrakeFactor()
    {
        float t = gearCount > 1 ? (currentGear - 1f) / (gearCount - 1f) : 1f;
        return Mathf.Lerp(engineBrakeMultiplier, 1f, t);
    }

    private float UpdateSpeed()
    {
        bool throttle = Input.GetKey(throttleKey) || Input.GetKey(altThrottleKey) || MobileInput.Throttle;
        bool brake = IsBraking();

        bool wasShifting = shiftTimer > 0f;
        shiftTimer = Mathf.Max(0f, shiftTimer - Time.deltaTime);
        if (wasShifting && shiftTimer <= 0f) CompleteGearShift();

        UpdateNitrousCharge();
        HandleManualGearInput();

        isAccelerating = false;
        float gearLimit = revLimiter ? GearLimitSpeed(currentGear) : float.MaxValue;

        if (isBoosting)
        {
            isAccelerating = true;
            float limit = Mathf.Min(nitrousTopSpeedKmph, gearLimit);

            if (currentSpeedKmph > limit)
            {
                currentSpeedKmph = Mathf.MoveTowards(currentSpeedKmph, limit, decelerationKmph * Time.deltaTime);
            }
            else if (shiftTimer <= 0f)
            {
                float accelKmph = maxAccelerationKmph * gearPull[currentGear - 1] + nitrousAccelerationKmph;
                currentSpeedKmph = Mathf.Min(currentSpeedKmph + accelKmph * Time.deltaTime, limit);
            }
        }
        else if (brake)
        {
            if (currentSpeedKmph > minBrakeSpeedKmph)
                currentSpeedKmph = Mathf.Max(minBrakeSpeedKmph, currentSpeedKmph - brakeDecelerationKmph * Time.deltaTime);
        }
        else if (throttle)
        {
            isAccelerating = true;
            float limit = Mathf.Min(topSpeedKmph, gearLimit);

            if (currentSpeedKmph > limit)
            {
                currentSpeedKmph = Mathf.MoveTowards(currentSpeedKmph, limit, decelerationKmph * Time.deltaTime);
            }
            else if (shiftTimer <= 0f)
            {
                float torque = GetTorqueMultiplier();
                float accelKmph = maxAccelerationKmph * torque * gearPull[currentGear - 1];
                currentSpeedKmph = Mathf.Min(currentSpeedKmph + accelKmph * Time.deltaTime, limit);
            }
        }
        else
        {
            float idleRate = currentSpeedKmph < baseSpeedKmph ? recoverAccelKmph : decelerationKmph * EngineBrakeFactor();
            currentSpeedKmph = Mathf.MoveTowards(currentSpeedKmph, baseSpeedKmph, idleRate * Time.deltaTime);
        }

        if (shiftDipping && shiftTimer > 0f)
        {
            float progress = 1f - shiftTimer / Mathf.Max(shiftTotalTime, 0.0001f);
            float dipSpeed = Mathf.Lerp(shiftStartSpeed, shiftTargetSpeed, Mathf.SmoothStep(0f, 1f, progress));
            currentSpeedKmph = Mathf.Min(currentSpeedKmph, dipSpeed);
        }

        UpdateRpm();
        return currentSpeedKmph * KmphToUnits;
    }

    private void UpdateNitrousUI()
    {
        if (nitrousFillImage == null) return;

        nitrousFillImage.fillAmount = NitrousNormalized;
    }

    private void UpdateNitrousCharge()
    {
        bool nitrousHeld = Input.GetKey(nitrousKey) || MobileInput.Nitro;
        bool shouldBoost = nitrousHeld && !IsBraking() && nitrousRemaining > 0f;

        if (shouldBoost && !isBoosting)
        {
            nitroMotionBlurStartSpeedKmph = currentSpeedKmph;
            nitroMotionBlurWasUsed = true;
        }

        isBoosting = shouldBoost;

        if (isBoosting)
        {
            nitrousRemaining = Mathf.Max(0f, nitrousRemaining - Time.deltaTime);
            return;
        }

        if (!nitrousHeld)
        {
            nitrousRemaining = Mathf.Min(
                nitrousCapacitySeconds,
                nitrousRemaining + nitrousRefillRate * Time.deltaTime
            );
        }
    }

    private void CacheNitroMotionBlur()
    {
        if (motionBlurVolume == null)
        {
            Debug.LogWarning("CarController: Assign the Global Volume containing the Motion Blur override to Motion Blur Volume.", this);
            return;
        }

        VolumeProfile runtimeProfile = motionBlurVolume.profile;
        if (runtimeProfile == null || !runtimeProfile.TryGet(out nitroMotionBlur))
        {
            Debug.LogWarning("CarController: The assigned Volume has no Motion Blur override in its Profile.", this);
            nitroMotionBlur = null;
            return;
        }

        nitroMotionBlur.intensity.overrideState = true;
        nitroMotionBlur.intensity.value = 0f;
        currentNitroMotionBlurIntensity = 0f;
    }

    private float GetNormalSpeedLimitForCurrentGear()
    {
        if (!revLimiter || gearCaps == null || gearCaps.Length == 0)
            return topSpeedKmph;

        int gearIndex = Mathf.Clamp(currentGear, 1, gearCaps.Length) - 1;
        return gearCaps[gearIndex];
    }

    private void UpdateNitrousMotionBlur()
    {
        float targetIntensity = 0f;

        if (isBoosting)
        {
            float speedRange = Mathf.Max(0.01f, nitrousTopSpeedKmph - nitroMotionBlurStartSpeedKmph);
            targetIntensity = Mathf.Clamp01(
                (currentSpeedKmph - nitroMotionBlurStartSpeedKmph) / speedRange
            );
        }
        else if (nitroMotionBlurWasUsed)
        {
            float normalLimit = GetNormalSpeedLimitForCurrentGear();
            float boostedLimit = Mathf.Max(normalLimit + 0.01f, nitrousTopSpeedKmph);
            targetIntensity = Mathf.Clamp01(
                (currentSpeedKmph - normalLimit) / (boostedLimit - normalLimit)
            );

            targetIntensity = Mathf.Min(targetIntensity, currentNitroMotionBlurIntensity);
        }

        currentNitroMotionBlurIntensity = Mathf.MoveTowards(
            currentNitroMotionBlurIntensity,
            targetIntensity,
            nitroMotionBlurFollowSpeed * Time.deltaTime
        );

        if (nitroMotionBlur != null)
            nitroMotionBlur.intensity.value = Mathf.Clamp01(currentNitroMotionBlurIntensity);

        if (!isBoosting && currentNitroMotionBlurIntensity <= 0.001f)
        {
            currentNitroMotionBlurIntensity = 0f;
            if (nitroMotionBlur != null) nitroMotionBlur.intensity.value = 0f;
            nitroMotionBlurWasUsed = false;
        }
    }

    private void OnDisable()
    {
        if (nitroMotionBlur != null)
            nitroMotionBlur.intensity.value = 0f;

        currentNitroMotionBlurIntensity = 0f;
        nitroMotionBlurWasUsed = false;
    }

    private void BuildEngineTables()
    {
        if (gearCount < 1) gearCount = 1;

        if (torqueCurve == null || torqueCurve.length == 0)
        {
            torqueCurve = new AnimationCurve(
                new Keyframe(0f, 0.15f),
                new Keyframe(0.3f, 0.65f),
                new Keyframe(0.55f, 1f),
                new Keyframe(0.85f, 0.7f),
                new Keyframe(1f, 0.2f)
            );
        }

        float top = Mathf.Max(topSpeedKmph, 1f);
        float first = Mathf.Clamp(top * firstGearTopSpeedFraction, Mathf.Min(baseSpeedKmph * 1.15f, top), top);

        gearCaps = new float[gearCount];
        gearPull = new float[gearCount];

        for (int i = 0; i < gearCount; i++)
        {
            float t = gearCount > 1 ? i / (gearCount - 1f) : 1f;
            gearCaps[i] = Mathf.Lerp(first, top, t);
            gearPull[i] = gearCaps[0] / gearCaps[i];
        }

        currentGear = Mathf.Clamp(currentGear, 1, gearCount);
    }

    private void SetGearForSpeed(float speedKmph)
    {
        if (startInFirstGear)
        {
            currentGear = 1;
            return;
        }

        float shiftFraction = shiftUpRpm / Mathf.Max(redlineRpm, 1f);
        for (int g = 1; g <= gearCount; g++)
        {
            if (speedKmph <= gearCaps[g - 1] * shiftFraction)
            {
                currentGear = g;
                return;
            }
        }
        currentGear = gearCount;
    }

    private float SpeedToRpm()
    {
        if (gearCaps == null || gearCaps.Length == 0) return idleRpm;
        float rpm = redlineRpm * currentSpeedKmph / Mathf.Max(GearLimitSpeed(currentGear), 1f);
        return Mathf.Clamp(rpm, idleRpm, redlineRpm);
    }

    private void UpdateRpm()
    {
        displayRpm = Mathf.SmoothDamp(displayRpm, SpeedToRpm(), ref rpmVelocity, rpmSmoothTime);
    }

    private float GetTorqueMultiplier()
    {
        return torqueCurve.Evaluate(Mathf.InverseLerp(idleRpm, redlineRpm, SpeedToRpm()));
    }

    private float PitchOmega => 2f * Mathf.PI * shiftPitchFrequency;

    private bool IsThrottleHeld()
    {
        return (Input.GetKey(throttleKey) || Input.GetKey(altThrottleKey) || MobileInput.Throttle || isBoosting) && !IsBraking();
    }

    private void StartGearShift(int previousGear)
    {
        bool upshift = currentGear > previousGear;

        shiftFromGear = previousGear;
        shiftTotalTime = Mathf.Max(0.05f, shiftClutchTime) * (upshift ? 1f : 0.6f);
        shiftTimer = shiftTotalTime;

        shiftStartSpeed = currentSpeedKmph;
        shiftTargetSpeed = Mathf.Min(currentSpeedKmph, baseSpeedKmph);
        shiftDipping = upshift && shiftStartSpeed > shiftTargetSpeed + 0.5f;

        if (!upshift) pitchVelocity += shiftDipPitch * PitchOmega * 0.8f;

        GearShifted?.Invoke(previousGear, currentGear);
    }

    private void CompleteGearShift()
    {
        if (shiftDipping)
        {
            currentSpeedKmph = Mathf.Min(currentSpeedKmph, shiftTargetSpeed);
            shiftDipping = false;
        }

        if (currentGear > shiftFromGear)
            pitchVelocity -= shiftSurgePitch * PitchOmega * 1.6f;

        ShiftCompleted?.Invoke(shiftFromGear, currentGear);
    }

    private void HandleManualGearInput()
    {
        bool touchUp = MobileInput.ConsumeUpshift();
        bool touchDown = MobileInput.ConsumeDownshift();
        bool up = Input.GetKeyDown(shiftUpKey) || touchUp;
        bool down = Input.GetKeyDown(shiftDownKey) || touchDown;
        if (!up && !down) return;

        if (shiftTimer > 0f) return;

        if (up) TryUpshift();
        else ShiftDown();
    }

    private void TryUpshift()
    {
        if (currentGear >= gearCount) return;

        if (UpshiftReady)
        {
            ShiftUp();
            return;
        }
    }

    private void ShiftUp()
    {
        if (currentGear >= gearCount) return;

        int previousGear = currentGear;
        currentGear++;
        StartGearShift(previousGear);
    }

    private void ShiftDown()
    {
        if (currentGear <= 1) return;

        int targetGear = currentGear - 1;

        if (blockOverRevDownshift && currentSpeedKmph > GearLimitSpeed(targetGear) * overRevTolerance)
        {
            return;
        }

        int previousGear = currentGear;
        currentGear = targetGear;
        StartGearShift(previousGear);
    }

    private float SnapToSubdivision(float x)
    {
        float snapped = anchorX + Mathf.Round((x - anchorX) / subdivisionStep) * subdivisionStep;
        return Mathf.Clamp(snapped, minX, maxX);
    }

    private float SnapToLaneCenter(float x)
    {
        float lanePos = (x - minX) / laneWidth;
        int baseLane = Mathf.FloorToInt(lanePos);
        float fractionIntoNext = lanePos - baseLane;

        if (fractionIntoNext < laneSnapSensitivity)
            return Mathf.Clamp(x, minX, maxX);

        float snapped = minX + (baseLane + 1) * laneWidth;
        return Mathf.Clamp(snapped, minX, maxX);
    }
}