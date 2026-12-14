using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(100)]
public partial class CameraFollow : MonoBehaviour
{
    public enum CamView
    {
        Follow,
        StaticCenter,
        Hood,
        Inside
    }

    [TabGroup("Camera", "General")]
    [SerializeField] private Transform target;

    [TabGroup("Camera", "General")]
    [SerializeField] private KeyCode switchKey = KeyCode.C;

    [TabGroup("Camera", "General")]
    [EnumToggleButtons]
    [SerializeField] private CamView view = CamView.Follow;

    [TabGroup("Camera", "General")]
    [MinValue(0)]
    [SuffixLabel("s")]
    [SerializeField] private float smoothing = 0.12f;

    [TabGroup("Camera", "Follow")]
    [HorizontalGroup("Camera/Follow/Axes")]
    [SerializeField] private bool followX = true;

    [TabGroup("Camera", "Follow")]
    [HorizontalGroup("Camera/Follow/Axes")]
    [SerializeField] private bool followY = false;

    [TabGroup("Camera", "Follow")]
    [HorizontalGroup("Camera/Follow/Axes")]
    [SerializeField] private bool followZ = true;

    [TabGroup("Camera", "Follow")]
    [HorizontalGroup("Camera/Follow/Axes")]
    [SerializeField] private bool lockForwardZ = true;

    [TabGroup("Camera", "Follow")]
    [SerializeField] private Vector3 followExtraOffset = Vector3.zero;

    [TabGroup("Camera", "Follow")]
    [SuffixLabel("deg")]
    [SerializeField] private Vector3 followExtraEuler = Vector3.zero;

    [TabGroup("Camera", "Speed Distance")]
    [SerializeField] private bool dynamicDistance = true;

    [TabGroup("Camera", "Speed Distance")]
    [ShowIf("dynamicDistance")]
    [MinValue(0)]
    [SuffixLabel("m")]
    [SerializeField] private float nearDistance = 10f;

    [TabGroup("Camera", "Speed Distance")]
    [ShowIf("dynamicDistance")]
    [MinValue(0)]
    [SuffixLabel("m")]
    [SerializeField] private float midDistance = 14f;

    [TabGroup("Camera", "Speed Distance")]
    [ShowIf("dynamicDistance")]
    [MinValue(0)]
    [SuffixLabel("m")]
    [SerializeField] private float farDistance = 18f;

    [TabGroup("Camera", "Speed Distance")]
    [ShowIf("dynamicDistance")]
    [MinValue(0)]
    [SuffixLabel("s")]
    [SerializeField] private float distanceSmoothing = 0.4f;

    [TabGroup("Camera", "Static")]
    [SerializeField] private Vector3 staticOffset = new Vector3(-2.5f, 5f, 0f);

    [TabGroup("Camera", "Static")]
    [SuffixLabel("deg")]
    [SerializeField] private Vector3 staticEuler = new Vector3(20f, 0f, 0f);

    [TabGroup("Camera", "Hood")]
    [SerializeField] private Vector3 hoodOffset = new Vector3(0f, 1f, 1.8f);

    [TabGroup("Camera", "Hood")]
    [SuffixLabel("deg")]
    [SerializeField] private Vector3 hoodEuler = new Vector3(5f, 0f, 0f);

    [TabGroup("Camera", "Inside")]
    [SerializeField] private Vector3 insideOffset = new Vector3(0f, 1.3f, 0.2f);

    [TabGroup("Camera", "Inside")]
    [SuffixLabel("deg")]
    [SerializeField] private Vector3 insideEuler = new Vector3(3f, 0f, 0f);

    [TabGroup("Camera", "Shift Kick")]
    [SerializeField] private bool enableShiftKick = true;

    [TabGroup("Camera", "Shift Kick")]
    [ShowIf("enableShiftKick")]
    [Range(0f, 3f)]
    [SerializeField] private float shiftKickStrength = 1f;

    [TabGroup("Camera", "Shift Kick")]
    [ShowIf("enableShiftKick")]
    [SuffixLabel("deg")]
    [SerializeField] private float shiftKickPitch = 1.6f;

    [TabGroup("Camera", "Shift Kick")]
    [ShowIf("enableShiftKick")]
    [SuffixLabel("deg")]
    [SerializeField] private float shiftKickFov = 5f;

    [TabGroup("Camera", "Shift Kick")]
    [ShowIf("enableShiftKick")]
    [SuffixLabel("m")]
    [SerializeField] private float shiftKickDistance = 0.55f;

    [TabGroup("Camera", "Shift Kick")]
    [ShowIf("enableShiftKick")]
    [SuffixLabel("deg")]
    [SerializeField] private float shiftKickRoll = 0.6f;

    [TabGroup("Camera", "Shift Kick")]
    [ShowIf("enableShiftKick")]
    [Range(1f, 3f)]
    [SerializeField] private float lowGearKickBoost = 1.5f;

    [TabGroup("Camera", "Shift Kick")]
    [ShowIf("enableShiftKick")]
    [Range(0f, 1.5f)]
    [SerializeField] private float shiftDipKick = 0.55f;

    [TabGroup("Camera", "Shift Kick")]
    [ShowIf("enableShiftKick")]
    [Min(0f)]
    [SuffixLabel("m")]
    [SerializeField] private float shiftKickShake = 0.05f;

    [TabGroup("Camera", "Shift Kick")]
    [ShowIf("enableShiftKick")]
    [MinValue(1)]
    [SerializeField] private float shiftKickStiffness = 120f;

    [TabGroup("Camera", "Shift Kick")]
    [ShowIf("enableShiftKick")]
    [MinValue(0)]
    [SerializeField] private float shiftKickDamping = 14f;

    [TabGroup("Camera", "Speed FOV")]
    [SerializeField] private bool enableSpeedFov = true;

    [TabGroup("Camera", "Speed FOV")]
    [ShowIf("enableSpeedFov")]
    [SuffixLabel("deg")]
    [SerializeField] private float speedFovAdd = 10f;

    [TabGroup("Camera", "Speed FOV")]
    [ShowIf("enableSpeedFov")]
    [MinValue(0)]
    [SuffixLabel("s")]
    [SerializeField] private float speedFovSmoothing = 0.35f;

    [TabGroup("Camera", "Speed Streaks")]
    [SerializeField] private bool enableSpeedStreaks = true;

    [TabGroup("Camera", "Speed Streaks")]
    [ShowIf("enableSpeedStreaks")]
    [Range(8, 80)]
    [SerializeField] private int speedStreakCount = 36;

    [TabGroup("Camera", "Speed Streaks")]
    [ShowIf("enableSpeedStreaks")]
    [SerializeField] private Color speedStreakColor = new Color(0.65f, 0.9f, 1f, 1f);

    [TabGroup("Camera", "Speed Streaks")]
    [ShowIf("enableSpeedStreaks")]
    [Range(0f, 1f)]
    [SerializeField] private float speedStreakMaxOpacity = 0.6f;

    [TabGroup("Camera", "Speed Streaks")]
    [ShowIf("enableSpeedStreaks")]
    [MinValue(0.1f)]
    [SerializeField] private float speedStreakFadeSpeed = 4f;

    [TabGroup("Camera", "Speed Streaks")]
    [ShowIf("enableSpeedStreaks")]
    [SerializeField] private Vector2 speedStreakTravelSpeed = new Vector2(450f, 1500f);

    [TabGroup("Camera", "Speed Streaks")]
    [ShowIf("enableSpeedStreaks")]
    [SerializeField] private Vector2 speedStreakLength = new Vector2(45f, 115f);

    [TabGroup("Camera", "Speed Streaks")]
    [ShowIf("enableSpeedStreaks")]
    [SerializeField] private Vector2 speedStreakThickness = new Vector2(1.2f, 2.5f);

    [TabGroup("Camera", "Speed Streaks")]
    [ShowIf("enableSpeedStreaks")]
    [MinValue(20f)]
    [SerializeField] private float speedStreakSpawnDepth = 180f;

    [TabGroup("Camera", "Roll")]
    [SerializeField] private bool enableCameraRoll = true;

    [TabGroup("Camera", "Roll")]
    [ShowIf("enableCameraRoll")]
    [SuffixLabel("deg")]
    [SerializeField] private float maxCameraRoll = 4f;

    private CarController car;
    private Vector3 followOffset;
    private Vector3 staticPosition;
    private Quaternion staticRotation;
    private Vector3 positionVelocity;
    private float followDirZ;
    private float currentDistanceZ;
    private float distanceVelocity;
    private Camera cam;
    private float baseFov;
    private float kick;
    private float kickVelocity;
    private Vector3 appliedKickPos;
    private Quaternion appliedKickRot = Quaternion.identity;

    private float speedFov;
    private float speedFovVelocity;
    private float rollSign = 1f;
    private float shiftShake;

    private sealed class SpeedStreak
    {
        public RectTransform rect;
        public Vector2 direction;
        public float distance;
        public float length;
    }

    private readonly List<SpeedStreak> speedStreaks = new List<SpeedStreak>();
    private Canvas speedStreakCanvas;
    private CanvasGroup speedStreakCanvasGroup;
    private Sprite speedStreakSprite;
    private float currentSpeedStreakIntensity;

    private float returnTimer;
    private float returnDuration = 1f;

    private const float KickImpulse = 18f;
    private const float ReturnExtraSmoothing = 0.6f;

    void Start()
    {
        if (target == null)
        {
            car = FindAnyObjectByType<CarController>();
            if (car != null) target = car.transform;
        }
        else
        {
            car = target.GetComponent<CarController>();
        }

        staticPosition = transform.position;
        staticRotation = transform.rotation;
        if (target != null) followOffset = transform.position - target.position;

        followDirZ = followOffset.z >= 0f ? 1f : -1f;
        currentDistanceZ = Mathf.Abs(followOffset.z);

        cam = GetComponent<Camera>();
        if (cam != null) baseFov = cam.fieldOfView;

        if (car != null)
        {
            car.GearShifted += OnGearShifted;
            car.ShiftCompleted += OnShiftCompleted;
        }

        if (enableSpeedStreaks)
            CreateSpeedStreaks();

        shotCanvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include);
        AudioManager.CacheSceneSources();
    }

    private void SyncCockpit()
    {
        if (car == null) return;

        bool inside = view == CamView.Inside && !ShotActive;
        if (car.CockpitView != inside) car.SetCockpitView(inside);
    }

    void OnDestroy()
    {
        if (car != null)
        {
            car.GearShifted -= OnGearShifted;
            car.ShiftCompleted -= OnShiftCompleted;
        }

        if (speedStreakCanvas != null)
            Destroy(speedStreakCanvas.gameObject);

        if (speedStreakSprite != null)
            Destroy(speedStreakSprite);
    }

    void OnDisable()
    {
        EndTrafficShot();
        RemoveKick();
        kick = 0f;
        kickVelocity = 0f;
        shiftShake = 0f;
        speedFov = 0f;
        speedFovVelocity = 0f;
        currentSpeedStreakIntensity = 0f;
        if (speedStreakCanvasGroup != null) speedStreakCanvasGroup.alpha = 0f;
        if (cam != null && baseFov > 0f) cam.fieldOfView = baseFov;
    }

    public void CycleView()
    {
        view = (CamView)(((int)view + 1) % System.Enum.GetValues(typeof(CamView)).Length);
    }

    public bool IsStaticView => view == CamView.StaticCenter;

    public void GetStaticPose(out Vector3 pos, out Quaternion rot)
    {
        pos = staticOffset;
        if (target != null) pos.z = target.position.z + followOffset.z + staticOffset.z;
        rot = Quaternion.Euler(staticEuler);
    }

    public void BeginReturn(float duration)
    {
        returnDuration = Mathf.Max(0.01f, duration);
        returnTimer = returnDuration;
        positionVelocity = Vector3.zero;
    }

    private float GearKickScale(int from, int to)
    {
        float gearT = car != null && car.GearCount > 2 ? Mathf.Clamp01((Mathf.Min(from, to) - 1f) / (car.GearCount - 2f)) : 0f;
        return Mathf.Lerp(lowGearKickBoost, 1f, gearT);
    }

    private void OnGearShifted(int from, int to)
    {
        if (!enableShiftKick) return;

        float scale = KickImpulse * shiftKickStrength * GearKickScale(from, to);
        kickVelocity -= to > from ? scale * shiftDipKick : scale;
        rollSign = -rollSign;
    }

    private void OnShiftCompleted(int from, int to)
    {
        if (!enableShiftKick || to <= from) return;

        kickVelocity += KickImpulse * shiftKickStrength * GearKickScale(from, to);
        shiftShake = 1f;
    }

    private void RemoveKick()
    {
        transform.position -= appliedKickPos;
        transform.rotation = transform.rotation * Quaternion.Inverse(appliedKickRot);
        appliedKickPos = Vector3.zero;
        appliedKickRot = Quaternion.identity;
    }

    private void ApplyKick()
    {
        float dt = Time.deltaTime;
        kickVelocity += (-shiftKickStiffness * kick - shiftKickDamping * kickVelocity) * dt;
        kick += kickVelocity * dt;

        if (Mathf.Abs(kick) < 0.0001f && Mathf.Abs(kickVelocity) < 0.0001f)
        {
            kick = 0f;
            kickVelocity = 0f;
        }

        appliedKickPos = -transform.forward * (kick * shiftKickDistance);

        if (shiftShake > 0f)
        {
            shiftShake = Mathf.Max(0f, shiftShake - dt * 3.5f);
            float n = Time.time * 45f;
            float sx = (Mathf.PerlinNoise(n, 0.13f) * 2f - 1f) * shiftShake * shiftKickShake;
            float sy = (Mathf.PerlinNoise(0.57f, n) * 2f - 1f) * shiftShake * shiftKickShake;
            appliedKickPos += transform.right * sx + transform.up * sy;
        }
        appliedKickRot = Quaternion.Euler(-kick * shiftKickPitch, 0f, kick * shiftKickRoll * rollSign);

        transform.position += appliedKickPos;
        transform.rotation = transform.rotation * appliedKickRot;

        if (cam != null)
        {
            float speedTarget = 0f;
            if (enableSpeedFov && car != null)
                speedTarget = speedFovAdd * Mathf.Clamp01(Mathf.InverseLerp(car.BaseSpeedKmph, car.NitrousTopSpeedKmph, car.CurrentSpeedKmph));

            speedFov = Mathf.SmoothDamp(speedFov, speedTarget, ref speedFovVelocity, speedFovSmoothing);
            cam.fieldOfView = baseFov + speedFov + kick * shiftKickFov;
        }

        UpdateSpeedStreaks();
    }

    private void CreateSpeedStreaks()
    {
        GameObject canvasObject = new GameObject(
            "Runtime Speed Streaks Canvas",
            typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));

        speedStreakCanvas = canvasObject.GetComponent<Canvas>();
        speedStreakCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        speedStreakCanvas.overrideSorting = true;
        speedStreakCanvas.sortingOrder = -1;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GraphicRaycaster raycaster = canvasObject.GetComponent<GraphicRaycaster>();
        raycaster.enabled = false;

        GameObject layerObject = new GameObject("Speed Streak Layer", typeof(RectTransform), typeof(CanvasGroup));
        RectTransform layerRect = layerObject.GetComponent<RectTransform>();
        layerRect.SetParent(canvasObject.transform, false);
        layerRect.anchorMin = Vector2.zero;
        layerRect.anchorMax = Vector2.one;
        layerRect.offsetMin = Vector2.zero;
        layerRect.offsetMax = Vector2.zero;
        layerRect.pivot = new Vector2(0.5f, 0.5f);

        speedStreakCanvasGroup = layerObject.GetComponent<CanvasGroup>();
        speedStreakCanvasGroup.alpha = 0f;
        speedStreakCanvasGroup.interactable = false;
        speedStreakCanvasGroup.blocksRaycasts = false;

        Canvas.ForceUpdateCanvases();
        Vector2 initialScreenSize = layerRect.rect.size;

        speedStreakSprite = Sprite.Create(
            Texture2D.whiteTexture,
            new Rect(0f, 0f, 1f, 1f),
            new Vector2(0.5f, 0.5f),
            100f);

        speedStreaks.Clear();
        for (int i = 0; i < speedStreakCount; i++)
        {
            GameObject streakObject = new GameObject(
                $"Speed Streak {i + 1:00}", typeof(RectTransform), typeof(Image));

            RectTransform rect = streakObject.GetComponent<RectTransform>();
            rect.SetParent(layerRect, false);
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);

            Image image = streakObject.GetComponent<Image>();
            image.sprite = speedStreakSprite;
            image.color = speedStreakColor;
            image.raycastTarget = false;

            float length = Random.Range(
                Mathf.Min(speedStreakLength.x, speedStreakLength.y),
                Mathf.Max(speedStreakLength.x, speedStreakLength.y));
            float thickness = Random.Range(
                Mathf.Min(speedStreakThickness.x, speedStreakThickness.y),
                Mathf.Max(speedStreakThickness.x, speedStreakThickness.y));
            rect.sizeDelta = new Vector2(length, thickness);

            Vector2 direction = Random.insideUnitCircle.normalized;
            if (direction.sqrMagnitude < 0.001f) direction = Vector2.right;

            SpeedStreak streak = new SpeedStreak
            {
                rect = rect,
                direction = direction,
                length = length,
                distance = 0f
            };

            speedStreaks.Add(streak);
            ResetSpeedStreak(streak, initialScreenSize, true);
        }
    }

    private void ResetSpeedStreak(SpeedStreak streak, Vector2 screenSize, bool randomDirection)
    {
        if (randomDirection)
        {
            streak.direction = Random.insideUnitCircle.normalized;
            if (streak.direction.sqrMagnitude < 0.001f) streak.direction = Vector2.right;
        }

        float edgeDistance = GetDistanceToScreenEdge(streak.direction, screenSize);
        float depth = Random.Range(0f, Mathf.Max(1f, speedStreakSpawnDepth));
        streak.distance = Mathf.Max(0f, edgeDistance - depth);

        float angle = Mathf.Atan2(streak.direction.y, streak.direction.x) * Mathf.Rad2Deg;
        streak.rect.localRotation = Quaternion.Euler(0f, 0f, angle);
        streak.rect.anchoredPosition = streak.direction * streak.distance;
    }

    private static float GetDistanceToScreenEdge(Vector2 direction, Vector2 screenSize)
    {
        float halfWidth = Mathf.Max(1f, screenSize.x * 0.5f);
        float halfHeight = Mathf.Max(1f, screenSize.y * 0.5f);

        float xDistance = Mathf.Abs(direction.x) > 0.0001f
            ? halfWidth / Mathf.Abs(direction.x)
            : float.PositiveInfinity;
        float yDistance = Mathf.Abs(direction.y) > 0.0001f
            ? halfHeight / Mathf.Abs(direction.y)
            : float.PositiveInfinity;

        return Mathf.Min(xDistance, yDistance);
    }

    private void UpdateSpeedStreaks()
    {
        if (speedStreakCanvasGroup == null || speedStreaks.Count == 0)
            return;

        float targetIntensity = enableSpeedStreaks && car != null
            ? Mathf.Clamp01(car.NitroEffectIntensity)
            : 0f;

        currentSpeedStreakIntensity = Mathf.MoveTowards(
            currentSpeedStreakIntensity,
            targetIntensity,
            speedStreakFadeSpeed * Time.deltaTime);

        speedStreakCanvasGroup.alpha = currentSpeedStreakIntensity * speedStreakMaxOpacity;
        if (currentSpeedStreakIntensity <= 0.001f)
            return;

        Vector2 screenSize = ((RectTransform)speedStreakCanvas.transform).rect.size;
        float travelSpeed = Mathf.Lerp(
            speedStreakTravelSpeed.x,
            speedStreakTravelSpeed.y,
            currentSpeedStreakIntensity);

        for (int i = 0; i < speedStreaks.Count; i++)
        {
            SpeedStreak streak = speedStreaks[i];
            float edgeDistance = GetDistanceToScreenEdge(streak.direction, screenSize);
            streak.distance += travelSpeed * Time.deltaTime;

            if (streak.distance > edgeDistance + streak.length)
                ResetSpeedStreak(streak, screenSize, true);
            else
                streak.rect.anchoredPosition = streak.direction * streak.distance;
        }
    }

    void Update()
    {
        if (Input.GetKeyDown(switchKey)) CycleView();
    }

    void LateUpdate()
    {
        RestoreDrivingPose();
        SyncCockpit();
        RemoveKick();

        GetDesiredTransform(out Vector3 desiredPos, out Quaternion desiredRot);

        if (view != CamView.Follow)
        {
            positionVelocity = Vector3.zero;
            transform.position = desiredPos;
            transform.rotation = desiredRot;
        }
        else if (smoothing > 0f)
        {
            float returnT = returnTimer > 0f ? returnTimer / returnDuration : 0f;
            if (returnTimer > 0f) returnTimer -= Time.deltaTime;
            float sm = smoothing + ReturnExtraSmoothing * returnT;

            Vector3 smoothed = Vector3.SmoothDamp(transform.position, desiredPos, ref positionVelocity, sm);

            if (lockForwardZ && followZ) smoothed.z = Mathf.Lerp(smoothed.z, desiredPos.z, 1f - returnT);

            transform.position = smoothed;
            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, 1f - Mathf.Exp(-Time.deltaTime / sm));
        }
        else
        {
            transform.position = desiredPos;
            transform.rotation = desiredRot;
        }

        ApplyKick();
        if (ShotActive) UpdateTrafficShot();
    }

    private void GetDesiredTransform(out Vector3 pos, out Quaternion rot)
    {
        switch (view)
        {
            case CamView.StaticCenter:
                pos = staticOffset;
                if (target != null) pos.z = target.position.z + followOffset.z + staticOffset.z;
                rot = Quaternion.Euler(staticEuler);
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
                if (target == null)
                {
                    pos = staticPosition;
                    rot = staticRotation;
                    break;
                }

                Vector3 offset = followOffset;
                if (dynamicDistance && car != null)
                {
                    float targetDist = SpeedToChaseDistance();
                    currentDistanceZ = Mathf.SmoothDamp(currentDistanceZ, targetDist, ref distanceVelocity, distanceSmoothing);
                    offset.z = followDirZ * currentDistanceZ;
                }

                Vector3 desired = target.position + offset;
                if (!followX) desired.x = staticPosition.x;
                if (!followY) desired.y = staticPosition.y;
                if (!followZ) desired.z = staticPosition.z;
                pos = desired + followExtraOffset;
                rot = staticRotation * Quaternion.Euler(followExtraEuler);
                break;
        }

        if (enableCameraRoll && car != null && maxCameraRoll != 0f)
        {
            float roll = -car.LeanFactor * maxCameraRoll;
            rot *= Quaternion.Euler(0f, 0f, roll);
        }
    }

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
