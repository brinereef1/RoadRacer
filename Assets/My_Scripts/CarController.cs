using UnityEngine;

public class CarController : MonoBehaviour
{
    public enum SnapAnchor
    {
        World,      // grid anchored to world x = 0
        LaneCenter, // grid anchored so lane centers are valid snap points
        RoadEdge    // grid anchored to the left edge of the road
    }

    [Header("Road Setup")]
    [Tooltip("Number of lanes that make up the drivable road.")]
    [SerializeField] private int laneCount = 4;

    [Tooltip("Width of a single lane (world units).")]
    [SerializeField] private float laneWidth = 3f;

    [Tooltip("How many subdivisions each lane is split into. The car snaps to the nearest one on release.")]
    [SerializeField] private int subdivisionsPerLane = 4;

    [Tooltip("Where the subdivision grid is anchored when snapping.")]
    [SerializeField] private SnapAnchor snapAnchor = SnapAnchor.World;

    [Header("Steering")]
    [Tooltip("Sideways speed while steering (world units per second).")]
    [SerializeField] private float steerSpeed = 8f;

    [Tooltip("Smoothing time toward the target position. 0 = instant, higher = floatier.")]
    [SerializeField] private float smoothing = 0.08f;

    [Header("Body Lean")]
    [Tooltip("Car body to tilt on its Z axis while turning. Leave empty to use this transform.")]
    [SerializeField] private Transform carBody;

    [Tooltip("Maximum Z tilt angle (degrees) reached after holding the turn long enough.")]
    [SerializeField] private float maxTiltAngle = 10f;

    [Tooltip("How fast the lean builds up while holding (degrees per second).")]
    [SerializeField] private float tiltInSpeed = 25f;

    [Tooltip("How fast the body returns to level after releasing (degrees per second).")]
    [SerializeField] private float tiltOutSpeed = 40f;

    [Header("Steer Yaw")]
    [Tooltip("Slight Y rotation (degrees) of the whole car toward the steer direction.")]
    [SerializeField] private float maxYawAngle = 5f;

    [Tooltip("How fast the yaw builds up while holding (degrees per second).")]
    [SerializeField] private float yawInSpeed = 15f;

    [Tooltip("How fast the yaw returns to center after releasing (degrees per second).")]
    [SerializeField] private float yawOutSpeed = 25f;

    [Header("Front Wheels")]
    [Tooltip("Front-left wheel transform (steers on its Y axis).")]
    [SerializeField] private Transform frontLeftWheel;

    [Tooltip("Front-right wheel transform (steers on its Y axis).")]
    [SerializeField] private Transform frontRightWheel;

    [Tooltip("Maximum front wheel steer angle (degrees).")]
    [SerializeField] private float maxWheelSteerAngle = 25f;

    [Tooltip("How fast the front wheels turn to the steered angle (degrees per second).")]
    [SerializeField] private float wheelSteerSpeed = 120f;

    private float minX;
    private float maxX;
    private float subdivisionStep;
    private float anchorX;         // origin point of the subdivision grid
    private float steerTarget;     // free analog target the car eases toward
    private float currentVelocity; // for SmoothDamp
    private bool wasSteering;      // input state last frame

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

        // Road is centered on x = 0; keep the car within the edge lanes.
        float halfRoad = (laneCount * laneWidth) * 0.5f;
        minX = -halfRoad + laneWidth * 0.5f;
        maxX = halfRoad - laneWidth * 0.5f;

        subdivisionStep = laneWidth / subdivisionsPerLane;

        switch (snapAnchor)
        {
            case SnapAnchor.World:      anchorX = 0f; break;
            case SnapAnchor.LaneCenter: anchorX = minX; break; // leftmost lane center
            case SnapAnchor.RoadEdge:   anchorX = -halfRoad; break;
        }

        steerTarget = Mathf.Clamp(transform.position.x, minX, maxX);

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
        }
        else if (wasSteering)
        {
            // On release, lock the target to the nearest subdivision once so it
            // can't flip as the car glides past midpoints.
            steerTarget = SnapToSubdivision(steerTarget);
        }

        Vector3 pos = transform.position;
        pos.x = Mathf.SmoothDamp(pos.x, steerTarget, ref currentVelocity, smoothing);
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

        if (carBody == transform)
        {
            // No separate body assigned: combine yaw and lean on the root.
            transform.localRotation = carBaseRotation * Quaternion.Euler(0f, currentYaw, currentTilt);
        }
        else
        {
            transform.localRotation = carBaseRotation * Quaternion.Euler(0f, currentYaw, 0f);
            carBody.localRotation = bodyBaseRotation * Quaternion.Euler(0f, 0f, currentTilt);
        }
    }

    private float GetSteerInput()
    {
        float input = 0f;
        if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A)) input -= 1f;
        if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D)) input += 1f;
        return input;
    }

    // Finds the nearest subdivision point on the grid (anchored per snapAnchor), then clamps to bounds.
    private float SnapToSubdivision(float x)
    {
        float snapped = anchorX + Mathf.Round((x - anchorX) / subdivisionStep) * subdivisionStep;
        return Mathf.Clamp(snapped, minX, maxX);
    }
}
