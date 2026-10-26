using Sirenix.OdinInspector;
using UnityEngine;

public class CarController : MonoBehaviour
{
    public enum SnapAnchor
    {
        World,      // grid anchored to world x = 0
        LaneCenter, // grid anchored so lane centers are valid snap points
        RoadEdge    // grid anchored to the left edge of the road
    }

    [TabGroup("Car", "Road")]
    [Tooltip("Number of lanes that make up the drivable road.")]
    [MinValue(1)]
    [SerializeField] private int laneCount = 4;

    [TabGroup("Car", "Road")]
    [Tooltip("Width of a single lane (world units).")]
    [MinValue(0.1f)]
    [SuffixLabel("m")]
    [SerializeField] private float laneWidth = 3f;

    [TabGroup("Car", "Road")]
    [Tooltip("How many subdivisions each lane is split into. The car snaps to the nearest one on release.")]
    [MinValue(1)]
    [SerializeField] private int subdivisionsPerLane = 4;

    [TabGroup("Car", "Road")]
    [Tooltip("Where the subdivision grid is anchored when snapping.")]
    [EnumToggleButtons]
    [SerializeField] private SnapAnchor snapAnchor = SnapAnchor.World;

    [TabGroup("Car", "Motion")]
    [Tooltip("Cruising speed with no throttle (km/h).")]
    [MinValue(0)]
    [SuffixLabel("km/h")]
    [SerializeField] private float baseSpeedKmph = 40f;

    [TabGroup("Car", "Motion")]
    [Tooltip("Top speed reached while holding the throttle (km/h).")]
    [MinValue(0)]
    [SuffixLabel("km/h")]
    [SerializeField] private float topSpeedKmph = 100f;

    [TabGroup("Car", "Motion")]
    [Tooltip("How fast speed bleeds back to cruising when off throttle (km/h per second).")]
    [MinValue(0)]
    [SuffixLabel("km/h/s")]
    [SerializeField] private float decelerationKmph = 35f;

    [TabGroup("Car", "Motion")]
    [Tooltip("How fast the brake slows the car (km/h per second). Never goes below base speed.")]
    [MinValue(0)]
    [SuffixLabel("km/h/s")]
    [SerializeField] private float brakeDecelerationKmph = 60f;

    [TabGroup("Car", "Motion")]
    [Tooltip("Key that applies throttle.")]
    [SerializeField] private KeyCode throttleKey = KeyCode.UpArrow;

    [TabGroup("Car", "Motion")]
    [Tooltip("Key that applies the brake (won't slow below base speed).")]
    [SerializeField] private KeyCode brakeKey = KeyCode.DownArrow;

    [TabGroup("Car", "Engine")]
    [Tooltip("Engine RPM at idle.")]
    [MinValue(0)]
    [SuffixLabel("rpm")]
    [SerializeField] private float idleRpm = 1000f;

    [TabGroup("Car", "Engine")]
    [Tooltip("Maximum engine RPM (redline).")]
    [MinValue(0)]
    [SuffixLabel("rpm")]
    [SerializeField] private float redlineRpm = 7000f;

    [TabGroup("Car", "Engine")]
    [Tooltip("RPM threshold to trigger an upshift.")]
    [MinValue(0)]
    [SuffixLabel("rpm")]
    [SerializeField] private float shiftUpRpm = 6200f;

    [TabGroup("Car", "Engine")]
    [Tooltip("RPM threshold to trigger a downshift.")]
    [MinValue(0)]
    [SuffixLabel("rpm")]
    [SerializeField] private float shiftDownRpm = 3000f;

    [TabGroup("Car", "Engine")]
    [Tooltip("Peak acceleration in 1st gear at max torque (km/h per second).")]
    [MinValue(0)]
    [SuffixLabel("km/h/s")]
    [SerializeField] private float maxAccelerationKmph = 28f;

    [TabGroup("Car", "Engine")]
    [Tooltip("Torque vs normalized RPM (0 = idle, 1 = redline).")]
    [SerializeField] private AnimationCurve torqueCurve;

    [TabGroup("Car", "Gears")]
    [Tooltip("Number of forward gears.")]
    [MinValue(1)]
    [SerializeField] private int gearCount = 5;

    [TabGroup("Car", "Gears")]
    [Tooltip("Ratio step between gears. Higher = wider spread (e.g. 1.4).")]
    [MinValue(1.01f)]
    [SerializeField] private float gearStep = 1.4f;

    [TabGroup("Car", "Gears")]
    [Tooltip("Brief torque cut during a shift (seconds). Speed stays continuous.")]
    [MinValue(0)]
    [SuffixLabel("s")]
    [SerializeField] private float shiftDuration = 0.15f;

    [TabGroup("Car", "Gears")]
    [Tooltip("Sudden X tilt (pitch) of the body kicked in on each gear shift (degrees).")]
    [SuffixLabel("deg")]
    [SerializeField] private float shiftTiltAngle = 2.5f;

    [TabGroup("Car", "Gears")]
    [Tooltip("How fast the shift pitch settles back to level (degrees per second).")]
    [MinValue(0)]
    [SuffixLabel("deg/s")]
    [SerializeField] private float shiftTiltRecoverSpeed = 25f;

    [TabGroup("Car", "Gears")]
    [Tooltip("Minor X tilt (pitch) of the body held while accelerating (degrees).")]
    [SuffixLabel("deg")]
    [SerializeField] private float accelTiltAngle = 2f;

    [TabGroup("Car", "Gears")]
    [Tooltip("How fast the acceleration pitch lerps in/out (degrees per second).")]
    [MinValue(0)]
    [SuffixLabel("deg/s")]
    [SerializeField] private float accelTiltSpeed = 8f;

    [TabGroup("Car", "Nitrous")]
    [Tooltip("Key that activates nitrous (hold to boost while charge remains).")]
    [SerializeField] private KeyCode nitrousKey = KeyCode.N;

    [TabGroup("Car", "Nitrous")]
    [Tooltip("Boosted top speed while nitrous is active (km/h).")]
    [MinValue(0)]
    [SuffixLabel("km/h")]
    [SerializeField] private float nitrousTopSpeedKmph = 140f;

    [TabGroup("Car", "Nitrous")]
    [Tooltip("Extra acceleration added while boosting (km/h per second).")]
    [MinValue(0)]
    [SuffixLabel("km/h/s")]
    [SerializeField] private float nitrousAccelerationKmph = 45f;

    [TabGroup("Car", "Nitrous")]
    [Tooltip("Total nitrous charge, in seconds of full boost.")]
    [MinValue(0)]
    [SuffixLabel("s")]
    [SerializeField] private float nitrousCapacitySeconds = 3f;

    [TabGroup("Car", "Nitrous")]
    [Tooltip("Nitrous recharge rate (charge-seconds gained per second when not boosting).")]
    [MinValue(0)]
    [SuffixLabel("s/s")]
    [SerializeField] private float nitrousRefillRate = 0.5f;

    [TabGroup("Car", "Road")]
    [Tooltip("Provides the road width and center.")]
    [SerializeField] private RoadSpawner roadSpawner;

    private float roadCenterX;
    private const float KmphToUnits = 1000f / 3600f; // km/h -> m/s (1 unit = 1 m)
    private float[] gearRatios;
    private float[] gearPull;
    private float rpmPerUnitSpeed;
    private float currentSpeedKmph;
    private int currentGear = 1;
    private float shiftTimer;
    private float currentPitch; // transient X tilt from gear shifts
    private float currentAccelPitch; // sustained X tilt while accelerating
    private bool isAccelerating;
    private float nitrousRemaining;
    private bool isBoosting;

    // Exposed for UI / debugging.
    [FoldoutGroup("Debug Runtime")]
    [ShowIf("@UnityEngine.Application.isPlaying")]
    [ShowInInspector, ReadOnly]
    [SuffixLabel("km/h")]
    public float CurrentSpeedKmph => currentSpeedKmph;

    [FoldoutGroup("Debug Runtime")]
    [ShowIf("@UnityEngine.Application.isPlaying")]
    [ShowInInspector, ReadOnly]
    [SuffixLabel("rpm")]
    public float CurrentRpm => SpeedToRpm();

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

    // Reference speeds (km/h) for systems like a speed-reactive camera.
    public float BaseSpeedKmph => baseSpeedKmph;
    public float TopSpeedKmph => topSpeedKmph;
    public float NitrousTopSpeedKmph => nitrousTopSpeedKmph;

    // Lane geometry for traffic / other systems (computed from serialized fields).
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
    [Tooltip("Sideways speed while steering (world units per second).")]
    [MinValue(0)]
    [SuffixLabel("m/s")]
    [SerializeField] private float steerSpeed = 8f;

    [TabGroup("Car", "Steering")]
    [Tooltip("Smoothing time toward the target position. 0 = instant, higher = floatier.")]
    [MinValue(0)]
    [SuffixLabel("s")]
    [SerializeField] private float smoothing = 0.08f;

    [TabGroup("Car", "Steering")]
    [Tooltip("Hold longer than this (seconds) and releasing snaps to the lane center instead of the nearest subdivision.")]
    [MinValue(0)]
    [SuffixLabel("s")]
    [SerializeField] private float longPressThreshold = 0.4f;

    [TabGroup("Car", "Steering")]
    [Tooltip("Fraction of a lane the car must cover before it snaps forward to the next lane's center. " +
             "0.33 means you must be 1/3 into the next lane to commit; otherwise it stays put (no snap).")]
    [Range(0f, 1f)]
    [SerializeField] private float laneSnapSensitivity = 1f / 3f;

    [TabGroup("Car", "Visuals")]
    [InfoBox("Leave Car Body empty to use this transform for lean and pitch.")]
    [Tooltip("Car body to tilt on its Z axis while turning. Leave empty to use this transform.")]
    [SerializeField] private Transform carBody;

    [TabGroup("Car", "Visuals")]
    [BoxGroup("Car/Visuals/Body Lean")]
    [Tooltip("Maximum Z tilt angle (degrees) reached after holding the turn long enough.")]
    [SuffixLabel("deg")]
    [SerializeField] private float maxTiltAngle = 10f;

    [TabGroup("Car", "Visuals")]
    [BoxGroup("Car/Visuals/Body Lean")]
    [Tooltip("How fast the lean builds up while holding (degrees per second).")]
    [MinValue(0)]
    [SuffixLabel("deg/s")]
    [SerializeField] private float tiltInSpeed = 25f;

    [TabGroup("Car", "Visuals")]
    [BoxGroup("Car/Visuals/Body Lean")]
    [Tooltip("How fast the body returns to level after releasing (degrees per second).")]
    [MinValue(0)]
    [SuffixLabel("deg/s")]
    [SerializeField] private float tiltOutSpeed = 40f;

    [TabGroup("Car", "Visuals")]
    [BoxGroup("Car/Visuals/Steer Yaw")]
    [Tooltip("Slight Y rotation (degrees) of the whole car toward the steer direction.")]
    [SuffixLabel("deg")]
    [SerializeField] private float maxYawAngle = 5f;

    [TabGroup("Car", "Visuals")]
    [BoxGroup("Car/Visuals/Steer Yaw")]
    [Tooltip("How fast the yaw builds up while holding (degrees per second).")]
    [MinValue(0)]
    [SuffixLabel("deg/s")]
    [SerializeField] private float yawInSpeed = 15f;

    [TabGroup("Car", "Visuals")]
    [BoxGroup("Car/Visuals/Steer Yaw")]
    [Tooltip("How fast the yaw returns to center after releasing (degrees per second).")]
    [MinValue(0)]
    [SuffixLabel("deg/s")]
    [SerializeField] private float yawOutSpeed = 25f;

    [TabGroup("Car", "Visuals")]
    [BoxGroup("Car/Visuals/Front Wheels")]
    [Tooltip("Front-left wheel transform (steers on its Y axis).")]
    [SerializeField] private Transform frontLeftWheel;

    [TabGroup("Car", "Visuals")]
    [BoxGroup("Car/Visuals/Front Wheels")]
    [Tooltip("Front-right wheel transform (steers on its Y axis).")]
    [SerializeField] private Transform frontRightWheel;

    [TabGroup("Car", "Visuals")]
    [BoxGroup("Car/Visuals/Front Wheels")]
    [Tooltip("Maximum front wheel steer angle (degrees).")]
    [SuffixLabel("deg")]
    [SerializeField] private float maxWheelSteerAngle = 25f;

    [TabGroup("Car", "Visuals")]
    [BoxGroup("Car/Visuals/Front Wheels")]
    [Tooltip("How fast the front wheels turn to the steered angle (degrees per second).")]
    [MinValue(0)]
    [SuffixLabel("deg/s")]
    [SerializeField] private float wheelSteerSpeed = 120f;

    private float minX;
    private float maxX;
    private float subdivisionStep;
    private float anchorX;         // origin point of the subdivision grid
    private float steerTarget;     // free analog target the car eases toward
    private float currentVelocity; // for SmoothDamp
    private bool wasSteering;      // input state last frame
    private float pressDuration;   // how long the current steer has been held

    private Quaternion bodyBaseRotation;
    private Quaternion carBaseRotation;
    private Quaternion frontLeftBaseRotation;
    private Quaternion frontRightBaseRotation;
    private float currentTilt;
    private float currentYaw;
    private float currentWheelSteer;

    // Current body lean as a -1..1 factor (independent of maxTiltAngle). Used by the camera.
    public float LeanFactor => Mathf.Approximately(maxTiltAngle, 0f) ? 0f : currentTilt / maxTiltAngle;

    void Start()
    {
        // Stabilize frame pacing so smooth motion doesn't stutter in the editor.
        QualitySettings.vSyncCount = 1;
        Application.targetFrameRate = 60;

        // Get the road configuration.
        if (roadSpawner == null)
            roadSpawner = FindAnyObjectByType<RoadSpawner>();

        roadCenterX = roadSpawner != null
            ? roadSpawner.RoadCenterX
            : 0f;

        // If a RoadSpawner exists, derive lane width from the
        // configured road width and number of lanes.
        if (roadSpawner != null)
        {
            laneWidth = roadSpawner.DrivableRoadWidth
                        / Mathf.Max(1, laneCount);
        }

        // Calculate the usable horizontal lane-center boundaries.
        float halfRoad = laneCount * laneWidth * 0.5f;

        minX = roadCenterX - halfRoad + laneWidth * 0.5f;
        maxX = roadCenterX + halfRoad - laneWidth * 0.5f;

        subdivisionStep = laneWidth / subdivisionsPerLane;

        switch (snapAnchor)
        {
            case SnapAnchor.World:      anchorX = 0f; break;
            case SnapAnchor.LaneCenter: anchorX = minX; break; // leftmost lane center
            case SnapAnchor.RoadEdge: anchorX = roadCenterX - halfRoad; break;
        }

        steerTarget = Mathf.Clamp(transform.position.x, minX, maxX);

        currentSpeedKmph = baseSpeedKmph;
        nitrousRemaining = nitrousCapacitySeconds;
        BuildEngineTables();
        SetGearForSpeed(baseSpeedKmph);

        carBaseRotation = transform.localRotation;
        if (carBody == null) carBody = transform;
        bodyBaseRotation = carBody.localRotation;

        if (frontLeftWheel != null) frontLeftBaseRotation = frontLeftWheel.localRotation;
        if (frontRightWheel != null) frontRightBaseRotation = frontRightWheel.localRotation;
    }

    void Update()
    {
        float input = GetSteerInput();

        if (input != 0f)
        {
            // Hold to steer: smooth analog movement, clamped to the road edges.
            steerTarget += input * steerSpeed * Time.deltaTime;
            steerTarget = Mathf.Clamp(steerTarget, minX, maxX);
            pressDuration += Time.deltaTime;
        }
        else if (wasSteering)
        {
            // On release: a long press settles on the lane center, a quick tap on
            // the nearest subdivision. Locked once so it can't flip mid-glide.
            steerTarget = (pressDuration >= longPressThreshold)
                ? SnapToLaneCenter(steerTarget)
                : SnapToSubdivision(steerTarget);
            pressDuration = 0f;
        }

        float forwardSpeed = UpdateSpeed();

        Vector3 pos = transform.position;
        pos.x = Mathf.SmoothDamp(pos.x, steerTarget, ref currentVelocity, smoothing);
        pos.z += forwardSpeed * Time.deltaTime;
        transform.position = pos;

        // Don't rotate when pinned against a road edge and still pushing into it (no real turn).
        float steerInput = input;
        if ((input < 0f && steerTarget <= minX) || (input > 0f && steerTarget >= maxX))
        {
            steerInput = 0f;
        }
        ApplyCarOrientation(steerInput);
        ApplyWheelSteer(input);

        wasSteering = input != 0f;
    }

    // Turns the front wheels on their Y axis toward the steered angle.
    private void ApplyWheelSteer(float input)
    {
        currentWheelSteer = Mathf.MoveTowards(currentWheelSteer, input * maxWheelSteerAngle, wheelSteerSpeed * Time.deltaTime);

        if (frontLeftWheel != null)
            frontLeftWheel.localRotation = frontLeftBaseRotation * Quaternion.Euler(0f, currentWheelSteer, 0f);
        if (frontRightWheel != null)
            frontRightWheel.localRotation = frontRightBaseRotation * Quaternion.Euler(0f, currentWheelSteer, 0f);
    }

    // Leans the body on Z and yaws the whole car on Y toward the steer direction.
    // Both ramp up gradually while holding and ease back to neutral on release.
    private void ApplyCarOrientation(float input)
    {
        float tiltSpeed = (input != 0f) ? tiltInSpeed : tiltOutSpeed;
        currentTilt = Mathf.MoveTowards(currentTilt, input * maxTiltAngle, tiltSpeed * Time.deltaTime);

        float yawSpeed = (input != 0f) ? yawInSpeed : yawOutSpeed;
        currentYaw = Mathf.MoveTowards(currentYaw, input * maxYawAngle, yawSpeed * Time.deltaTime);

        // Decay the gear-shift pitch jolt back to level.
        currentPitch = Mathf.MoveTowards(currentPitch, 0f, shiftTiltRecoverSpeed * Time.deltaTime);

        // Lerp a minor sustained pitch while accelerating, easing back when off throttle.
        float targetAccelPitch = isAccelerating ? accelTiltAngle : 0f;
        currentAccelPitch = Mathf.MoveTowards(currentAccelPitch, targetAccelPitch, accelTiltSpeed * Time.deltaTime);

        float pitch = currentPitch + currentAccelPitch;

        if (carBody == transform)
        {
            // No separate body assigned: combine pitch, yaw and lean on the root.
            transform.localRotation = carBaseRotation * Quaternion.Euler(pitch, currentYaw, currentTilt);
        }
        else
        {
            transform.localRotation = carBaseRotation * Quaternion.Euler(0f, currentYaw, 0f);
            carBody.localRotation = bodyBaseRotation * Quaternion.Euler(pitch, 0f, currentTilt);
        }
    }

    private float GetSteerInput()
    {
        float input = 0f;
        if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A)) input -= 1f;
        if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D)) input += 1f;
        return input;
    }

    // Handles throttle, nitrous, RPM-based torque, gear shifts; returns forward speed in world units/sec.
    private float UpdateSpeed()
    {
        bool throttle = Input.GetKey(throttleKey);
        bool brake = Input.GetKey(brakeKey);

        if (shiftTimer > 0f) shiftTimer -= Time.deltaTime;

        UpdateNitrousCharge();

        isAccelerating = false;

        if (isBoosting)
        {
            // Nitrous overrides normal limits: strong push toward the boosted top speed.
            float accelKmph = maxAccelerationKmph * gearPull[currentGear - 1] + nitrousAccelerationKmph;
            currentSpeedKmph += accelKmph * Time.deltaTime;
            currentSpeedKmph = Mathf.Min(currentSpeedKmph, nitrousTopSpeedKmph);
            isAccelerating = true;

            if (TryUpshift())
            {
                currentPitch = shiftTiltAngle;
                shiftTimer = shiftDuration;
            }
        }
        else if (brake)
        {
            currentSpeedKmph = Mathf.MoveTowards(currentSpeedKmph, baseSpeedKmph, brakeDecelerationKmph * Time.deltaTime);
            shiftTimer = 0f;
            TryDownshift();
        }
        else if (throttle)
        {
            isAccelerating = true;

            if (currentSpeedKmph > topSpeedKmph)
            {
                // Bleeding off a nitrous burst: ease back down to the normal top speed.
                currentSpeedKmph = Mathf.MoveTowards(currentSpeedKmph, topSpeedKmph, decelerationKmph * Time.deltaTime);
            }
            else if (shiftTimer <= 0f)
            {
                float torque = GetTorqueMultiplier();
                float accelKmph = maxAccelerationKmph * torque * gearPull[currentGear - 1];
                currentSpeedKmph += accelKmph * Time.deltaTime;
                currentSpeedKmph = Mathf.Min(currentSpeedKmph, topSpeedKmph);
            }

            if (TryUpshift())
            {
                currentPitch = shiftTiltAngle;
                shiftTimer = shiftDuration;
            }
        }
        else
        {
            currentSpeedKmph = Mathf.MoveTowards(currentSpeedKmph, baseSpeedKmph, decelerationKmph * Time.deltaTime);
            shiftTimer = 0f;
            TryDownshift();
        }

        return currentSpeedKmph * KmphToUnits;
    }

    // Drains nitrous while the boost key is held (and charge remains), refills otherwise.
    private void UpdateNitrousCharge()
    {
        if (Input.GetKey(nitrousKey) && nitrousRemaining > 0f)
        {
            isBoosting = true;
            nitrousRemaining = Mathf.Max(0f, nitrousRemaining - Time.deltaTime);
        }
        else
        {
            isBoosting = false;
            nitrousRemaining = Mathf.Min(nitrousCapacitySeconds, nitrousRemaining + nitrousRefillRate * Time.deltaTime);
        }
    }

    private void BuildEngineTables()
    {
        if (gearCount < 1) gearCount = 1;
        if (gearStep < 1.01f) gearStep = 1.4f;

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

        gearRatios = new float[gearCount];
        gearPull = new float[gearCount];

        for (int i = 0; i < gearCount; i++)
        {
            gearRatios[i] = Mathf.Pow(gearStep, gearCount - 1 - i);
            gearPull[i] = gearRatios[0] / gearRatios[i];
        }

        rpmPerUnitSpeed = redlineRpm / Mathf.Max(topSpeedKmph, 1f);
    }

    // Picks the tallest gear whose RPM at the given speed sits in a sensible range (for cruise start).
    private void SetGearForSpeed(float speedKmph)
    {
        int bestGear = 1;
        for (int g = gearCount; g >= 1; g--)
        {
            float rpm = speedKmph * gearRatios[g - 1] * rpmPerUnitSpeed;
            if (rpm >= idleRpm && rpm <= shiftUpRpm)
            {
                bestGear = g;
                break;
            }
        }
        currentGear = bestGear;
    }

    private float SpeedToRpm()
    {
        if (gearRatios == null || gearRatios.Length == 0) return idleRpm;
        int index = Mathf.Clamp(currentGear - 1, 0, gearRatios.Length - 1);
        float rpm = currentSpeedKmph * gearRatios[index] * rpmPerUnitSpeed;
        return Mathf.Clamp(rpm, idleRpm, redlineRpm);
    }

    private float GetTorqueMultiplier()
    {
        float rpmNorm = RpmNormalized;
        return torqueCurve.Evaluate(rpmNorm);
    }

    private bool TryUpshift()
    {
        if (currentGear >= gearCount) return false;
        if (SpeedToRpm() < shiftUpRpm) return false;

        currentGear++;
        return true;
    }

    private void TryDownshift()
    {
        while (currentGear > 1 && SpeedToRpm() < shiftDownRpm)
            currentGear--;
    }

    // Finds the nearest subdivision point on the grid (anchored per snapAnchor), then clamps to bounds.
    private float SnapToSubdivision(float x)
    {
        float snapped = anchorX + Mathf.Round((x - anchorX) / subdivisionStep) * subdivisionStep;
        return Mathf.Clamp(snapped, minX, maxX);
    }

    // Snaps to the next lane center only once the car has covered 'laneSnapSensitivity' of it
    // (1/3 by default). If that threshold isn't reached the car stays put (no snap lerp).
    // minX is the leftmost lane center; lanes are laneWidth apart.
    private float SnapToLaneCenter(float x)
    {
        float lanePos = (x - minX) / laneWidth;
        int baseLane = Mathf.FloorToInt(lanePos);
        float fractionIntoNext = lanePos - baseLane;

        // Less than 1/3 into the next lane: don't snap, hold the current position.
        if (fractionIntoNext < laneSnapSensitivity)
            return Mathf.Clamp(x, minX, maxX);

        float snapped = minX + (baseLane + 1) * laneWidth;
        return Mathf.Clamp(snapped, minX, maxX);
    }
}
