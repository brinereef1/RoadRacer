using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(-100)]
public class CollisionHandler : MonoBehaviour
{
    [Header("References (auto-found if empty)")]
    [SerializeField] private CarController car;
    [SerializeField] private TrafficSpawner traffic;
    [SerializeField] private CameraFollow cameraFollow;
    [SerializeField] private BoxCollider playerBox;
    [SerializeField] private string[] zoneTags = { "LowScore", "HighScore" };

    [Header("Contact")]
    [SerializeField] private float skin = 0.02f;
    [SerializeField] private float rearBias = 1f;

    [Header("Front Hit Rule")]
    [Range(0.05f, 0.9f)] [SerializeField] private float crashSpeedFraction = 0.3f;
    [SerializeField] private bool logFrontHits = true;

    [Header("Low Speed Bump")]
    [SerializeField] private float bumpSpeedFactor = 0.5f;
    [SerializeField] private float bumpPushSpeed = 6f;
    [SerializeField] private float bumpPitch = 3f;

    [Header("Side Contact")]
    [SerializeField] private float sideSlowKmphPerSecond = 60f;
    [SerializeField] private float sideMinSpeedKmph = 20f;
    [SerializeField] private float sideShoveSpeed = 3f;
    [SerializeField] private float sideLockTime = 0.3f;
    [SerializeField] private float sideRoll = 5f;
    [SerializeField] private float sideYaw = 3f;
    [SerializeField] private float sideImpactCooldown = 0.5f;

    [Header("Rear Hit (Game Over)")]
    [SerializeField] private float playerStopDecelKmph = 200f;
    [SerializeField] private float trafficStopDecel = 30f;

    [Header("Camera Cinematic")]
    [SerializeField] private float cameraHoldTime = 0.9f;
    [SerializeField] private float cameraStopTime = 1.8f;
    [SerializeField] private float maxShakeAngle = 6f;
    [SerializeField] private float maxShakeOffset = 0.5f;
    [SerializeField] private float shakeFrequency = 18f;
    [SerializeField] private float traumaDecay = 0.45f;
    [Range(0f, 0.6f)] [SerializeField] private float slideRumble = 0.3f;
    [Range(0.02f, 0.6f)] [SerializeField] private float fadeStartSpeedFraction = 0.2f;
    [SerializeField] private float maxCinematicTime = 8f;

    [Header("Fade")]
    [SerializeField] private float fadeOutTime = 0.7f;
    [SerializeField] private float blackHoldTime = 0.2f;
    [SerializeField] private float fadeInTime = 0.7f;

    public struct Rect2
    {
        public float cx, cz, hx, hz;
    }

    private static bool fadeInOnLoad;

    private readonly List<TrafficSpawner.TrafficBox> boxes = new List<TrafficSpawner.TrafficBox>();
    private Transform camTf;
    private CanvasGroup overlay;
    private bool crashed;
    private bool cinematic;
    private float lastRearContact = -10f;
    private float nextSideImpact;
    private Vector3 camVelocity;
    private Vector3 camVelocityRef;
    private Vector3 basePos;
    private Quaternion baseRot;
    private float trauma;
    private float shakeTime;
    private float cinematicTimer;
    private float startSpeedKmph;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        fadeInOnLoad = false;
    }

    private void Start()
    {
        if (car == null) car = GetComponent<CarController>();
        if (traffic == null) traffic = FindAnyObjectByType<TrafficSpawner>();
        if (cameraFollow == null) cameraFollow = FindAnyObjectByType<CameraFollow>();
        if (playerBox == null) playerBox = FindBodyBox();

        if (cameraFollow != null) camTf = cameraFollow.transform;
        else if (Camera.main != null) camTf = Camera.main.transform;

        if (fadeInOnLoad)
        {
            fadeInOnLoad = false;
            EnsureOverlay();
            overlay.alpha = 1f;
            StartCoroutine(Fade(1f, 0f, fadeInTime));
        }
    }

    private void LateUpdate()
    {
        if (car != null && playerBox != null && traffic != null)
        {
            traffic.GetTrafficBoxes(boxes);
            for (int i = 0; i < boxes.Count; i++) Resolve(boxes[i]);
        }

        if (cinematic) UpdateCinematic();
    }

    private BoxCollider FindBodyBox()
    {
        foreach (BoxCollider b in GetComponentsInChildren<BoxCollider>())
            if (System.Array.IndexOf(zoneTags, b.gameObject.tag) < 0) return b;
        return null;
    }

    public static Rect2 GetRect(BoxCollider b)
    {
        Transform t = b.transform;
        Vector3 c = t.TransformPoint(b.center);
        Vector3 s = t.lossyScale;
        float ex = Mathf.Abs(b.size.x * s.x) * 0.5f;
        float ez = Mathf.Abs(b.size.z * s.z) * 0.5f;
        float yaw = t.eulerAngles.y * Mathf.Deg2Rad;
        float cos = Mathf.Abs(Mathf.Cos(yaw));
        float sin = Mathf.Abs(Mathf.Sin(yaw));

        return new Rect2 { cx = c.x, cz = c.z, hx = cos * ex + sin * ez, hz = sin * ex + cos * ez };
    }

    private void Resolve(TrafficSpawner.TrafficBox tb)
    {
        Rect2 p = GetRect(playerBox);
        Rect2 t = GetRect(tb.box);

        float ox = Mathf.Min(p.cx + p.hx, t.cx + t.hx) - Mathf.Max(p.cx - p.hx, t.cx - t.hx);
        float oz = Mathf.Min(p.cz + p.hz, t.cz + t.hz) - Mathf.Max(p.cz - p.hz, t.cz - t.hz);
        if (ox <= 0f || oz <= 0f) return;

        Vector3 pos = transform.position;

        if (oz <= ox * rearBias)
        {
            if (t.cz > p.cz)
            {
                pos.z -= oz + skin;
                transform.position = pos;

                bool fresh = Time.time - lastRearContact > 0.15f;
                lastRearContact = Time.time;

                if (fresh && !crashed)
                {
                    float limit = car.TopSpeedKmph * crashSpeedFraction;
                    bool crash = car.CurrentSpeedKmph > limit;
                    if (logFrontHits)
                        Debug.Log($"Front hit at {car.CurrentSpeedKmph:0} km/h, crash above {limit:0} km/h: {(crash ? "crash" : "bump")}", this);

                    if (crash)
                    {
                        BeginCrash(tb.box);
                    }
                    else
                    {
                        car.ScaleSpeed(bumpSpeedFactor);
                        car.Impact(bumpPitch, 0f, 0f);
                        traffic.BumpCar(tb.box, bumpPushSpeed);
                    }
                }

                car.LimitSpeed(tb.speed * 3.6f);
            }
            else
            {
                pos.z += oz + skin;
                transform.position = pos;
            }
            return;
        }

        if (crashed) return;

        int dir = p.cx >= t.cx ? 1 : -1;
        car.BlockSide(pos.x + dir * (ox + skin), dir);
        car.SlowDown(sideSlowKmphPerSecond * Time.deltaTime, sideMinSpeedKmph);

        if (Time.time >= nextSideImpact)
        {
            nextSideImpact = Time.time + sideImpactCooldown;
            car.SideImpact(dir, sideShoveSpeed, sideLockTime, sideRoll, sideYaw);
        }
    }

    private void BeginCrash(BoxCollider hit)
    {
        crashed = true;
        startSpeedKmph = Mathf.Max(1f, car.CurrentSpeedKmph);

        float speed = car.CurrentSpeedKmph / 3.6f;
        car.BeginCrashStop(playerStopDecelKmph);
        traffic.OnPlayerCrash(hit, trafficStopDecel);

        if (camTf != null)
        {
            if (cameraFollow != null) cameraFollow.enabled = false;

            basePos = camTf.position;
            baseRot = camTf.rotation;
            camVelocity = Vector3.forward * speed;
            camVelocityRef = Vector3.zero;
            trauma = 1f;
            cinematic = true;
        }

        cinematicTimer = 0f;
        StartCoroutine(RestartRoutine());
    }

    private void UpdateCinematic()
    {
        float dt = Time.deltaTime;
        cinematicTimer += dt;

        if (cinematicTimer > cameraHoldTime)
            camVelocity = Vector3.SmoothDamp(camVelocity, Vector3.zero, ref camVelocityRef, cameraStopTime);
        basePos += camVelocity * dt;

        float rumble = slideRumble * Mathf.Clamp01(car.CurrentSpeedKmph / startSpeedKmph);
        trauma = Mathf.Max(rumble, trauma - traumaDecay * dt);
        shakeTime += dt * shakeFrequency;

        float s = trauma * trauma;
        Vector3 offset = new Vector3(Noise(0f), Noise(10f), Noise(20f)) * (maxShakeOffset * s);
        Vector3 euler = new Vector3(Noise(30f), Noise(40f), Noise(50f)) * (maxShakeAngle * s);

        camTf.SetPositionAndRotation(basePos + baseRot * offset, baseRot * Quaternion.Euler(euler));
    }

    private float Noise(float seed)
    {
        return Mathf.PerlinNoise(seed, shakeTime) * 2f - 1f;
    }

    private IEnumerator RestartRoutine()
    {
        float startSpeed = Mathf.Max(0.01f, camVelocity.z);

        while (cinematicTimer < maxCinematicTime && camVelocity.z > startSpeed * fadeStartSpeedFraction)
            yield return null;

        yield return Fade(0f, 1f, fadeOutTime);
        yield return new WaitForSeconds(blackHoldTime);

        fadeInOnLoad = true;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    private IEnumerator Fade(float from, float to, float duration)
    {
        EnsureOverlay();

        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            overlay.alpha = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / duration));
            yield return null;
        }
        overlay.alpha = to;
    }

    private void EnsureOverlay()
    {
        if (overlay != null) return;

        GameObject root = new GameObject("CrashFade");
        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 999;

        overlay = root.AddComponent<CanvasGroup>();
        overlay.alpha = 0f;
        overlay.blocksRaycasts = false;
        overlay.interactable = false;

        GameObject black = new GameObject("Black");
        black.transform.SetParent(root.transform, false);
        Image image = black.AddComponent<Image>();
        image.color = Color.black;
        image.raycastTarget = false;

        RectTransform rt = image.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }
}