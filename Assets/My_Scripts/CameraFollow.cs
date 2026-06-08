using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    public enum CamView
    {
        Follow,       // chase cam with the authored offset
        StaticCenter, // fixed at the center of the road
        Hood,         // mounted on the hood, looking forward
        Inside        // cockpit / driver view
    }

    [Tooltip("What the camera follows. Leave empty to auto-find the CarController.")]
    [SerializeField] private Transform target;

    [Tooltip("Key that cycles through the camera views.")]
    [SerializeField] private KeyCode switchKey = KeyCode.C;

    [Tooltip("View the camera starts in.")]
    [SerializeField] private CamView view = CamView.Follow;

    [Header("Transition")]
    [Tooltip("Smoothing time when moving/turning to the active view. 0 = instant.")]
    [SerializeField] private float smoothing = 0.12f;

    [Header("Follow View")]
    [SerializeField] private bool followX = true;
    [SerializeField] private bool followY = false;
    [SerializeField] private bool followZ = true;

    [Tooltip("Lock the forward (Z) follow exactly to the car so framing doesn't drift, while X/Y stay smooth.")]
    [SerializeField] private bool lockForwardZ = true;

    [Header("Speed-Reactive Distance (Follow)")]
    [Tooltip("Vary the chase distance with the car's speed.")]
    [SerializeField] private bool dynamicDistance = true;

    [Tooltip("Chase distance at base/cruise speed.")]
    [SerializeField] private float nearDistance = 10f;

    [Tooltip("Chase distance near normal top speed.")]
    [SerializeField] private float midDistance = 14f;

    [Tooltip("Chase distance at nitrous top speed.")]
    [SerializeField] private float farDistance = 18f;

    [Tooltip("Smoothing time for distance changes. Higher = lazier zoom.")]
    [SerializeField] private float distanceSmoothing = 0.4f;

    [Header("Hood View (local offset from car)")]
    [SerializeField] private Vector3 hoodOffset = new Vector3(0f, 1f, 1.8f);
    [SerializeField] private Vector3 hoodEuler = new Vector3(5f, 0f, 0f);

    [Header("Inside View (local offset from car)")]
    [SerializeField] private Vector3 insideOffset = new Vector3(0f, 1.3f, 0.2f);
    [SerializeField] private Vector3 insideEuler = new Vector3(3f, 0f, 0f);

    [Header("Camera Roll")]
    [Tooltip("Enable rolling the camera on Z based on the car body's lean.")]
    [SerializeField] private bool enableCameraRoll = true;

    [Tooltip("Max Z roll (degrees) applied opposite to the car body's lean.")]
    [SerializeField] private float maxCameraRoll = 4f;

    private CarController car;         // source of the body lean
    private Vector3 followOffset;     // authored chase offset
    private Vector3 staticPosition;   // authored (road-center) position
    private Quaternion staticRotation;
    private Vector3 positionVelocity; // for SmoothDamp
    private float followDirZ;         // sign of the authored chase Z (behind = -1)
    private float currentDistanceZ;   // smoothed chase distance
    private float distanceVelocity;   // for distance SmoothDamp

    void Start()
    {
        if (target == null)
        {
            car = FindObjectOfType<CarController>();
            if (car != null) target = car.transform;
        }
        else
        {
            car = target.GetComponent<CarController>();
        }

        // Remember the camera's authored placement for the Follow and Static views.
        staticPosition = transform.position;
        staticRotation = transform.rotation;
        if (target != null) followOffset = transform.position - target.position;

        followDirZ = followOffset.z >= 0f ? 1f : -1f;
        currentDistanceZ = Mathf.Abs(followOffset.z);
    }

    void Update()
    {
        if (Input.GetKeyDown(switchKey))
        {
            view = (CamView)(((int)view + 1) % System.Enum.GetValues(typeof(CamView)).Length);
        }
    }

    // LateUpdate runs after the car moves, so the camera never lags a frame behind.
    void LateUpdate()
    {
        GetDesiredTransform(out Vector3 desiredPos, out Quaternion desiredRot);

        if (view != CamView.Follow)
        {
            // Fixed and car-mounted views should not chase their target,
            // especially at low FPS where smoothing can look like jitter.
            positionVelocity = Vector3.zero;
            transform.position = desiredPos;
            transform.rotation = desiredRot;
        }
        else if (smoothing > 0f)
        {
            Vector3 smoothed = Vector3.SmoothDamp(transform.position, desiredPos, ref positionVelocity, smoothing);

            // Lock forward so constant forward speed doesn't leave the camera lagging behind.
            if (lockForwardZ && followZ) smoothed.z = desiredPos.z;

            transform.position = smoothed;
            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, 1f - Mathf.Exp(-Time.deltaTime / smoothing));
        }
        else
        {
            transform.position = desiredPos;
            transform.rotation = desiredRot;
        }
    }

    private void GetDesiredTransform(out Vector3 pos, out Quaternion rot)
    {
        switch (view)
        {
            case CamView.StaticCenter:
                // Stay at the road center on X/Y but follow the car forward on Z.
                pos = staticPosition;
                if (target != null) pos.z = target.position.z + followOffset.z;
                rot = staticRotation;
                break;

            case CamView.Hood:
                if (target == null) goto case CamView.StaticCenter;
                pos = target.TransformPoint(hoodOffset);
                rot = target.rotation * Quaternion.Euler(hoodEuler);
                break;

            case CamView.Inside:
                if (target == null) goto case CamView.StaticCenter;
                pos = target.TransformPoint(insideOffset);
                rot = target.rotation * Quaternion.Euler(insideEuler);
                break;

            case CamView.Follow:
            default:
                if (target == null) { pos = staticPosition; rot = staticRotation; break; }

                Vector3 offset = followOffset;
                if (dynamicDistance && car != null)
                {
                    // Smoothly ease the chase distance toward a speed-based target.
                    float targetDist = SpeedToChaseDistance();
                    currentDistanceZ = Mathf.SmoothDamp(currentDistanceZ, targetDist, ref distanceVelocity, distanceSmoothing);
                    offset.z = followDirZ * currentDistanceZ;
                }

                Vector3 desired = target.position + offset;
                if (!followX) desired.x = staticPosition.x;
                if (!followY) desired.y = staticPosition.y;
                if (!followZ) desired.z = staticPosition.z;
                pos = desired;
                rot = staticRotation;
                break;
        }

        // Roll the camera opposite to the body lean for extra visual variety.
        if (enableCameraRoll && car != null && maxCameraRoll != 0f)
        {
            float roll = -car.LeanFactor * maxCameraRoll;
            rot *= Quaternion.Euler(0f, 0f, roll);
        }
    }

    // Maps the car's speed to a chase distance: near at base, mid near top, far at nitrous top.
    private float SpeedToChaseDistance()
    {
        float speed = car.CurrentSpeedKmph;
        float baseS = car.BaseSpeedKmph;
        float topS = car.TopSpeedKmph;
        float nitroS = car.NitrousTopSpeedKmph;

        if (speed <= topS)
            return Mathf.Lerp(nearDistance, midDistance, Mathf.InverseLerp(baseS, topS, speed));

        return Mathf.Lerp(midDistance, farDistance, Mathf.InverseLerp(topS, nitroS, speed));
    }
}
