using System.Collections;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public partial class CarController : MonoBehaviour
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
    [BoxGroup("Car/Visuals/Steer Handle")]
    [SerializeField] private GameObject steeringHandlePrefab;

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
        Application.targetFrameRate = 120;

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

    void Update()
    {
        UpdateHandleThrottle();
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
    public float WheelSteerAmount => Mathf.InverseLerp(0f, maxWheelSteerAngle, Mathf.Abs(currentWheelSteer));

    public float MinBrakeSpeedKmph => minBrakeSpeedKmph;

    public event System.Action NitroStarted;

    public event System.Action<float> NitroStopped;

    public float NitroFlameLevel => nitroFlameLevel;

}
