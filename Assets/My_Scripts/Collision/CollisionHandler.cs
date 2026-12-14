using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-100)]
public class CollisionHandler : MonoBehaviour
{
    [Header("References (auto-found if empty)")]
    [SerializeField] private CarController car;
    [SerializeField] private TrafficSpawner traffic;
    [SerializeField] private CameraFollow cameraFollow;
    [SerializeField] private ScoreManager scoreManager;
    [SerializeField] private BoxCollider playerBox;
    [SerializeField] private string[] zoneTags = { "LowScore", "HighScore" };

    [Header("Contact")]
    [SerializeField] private float skin = 0.02f;
    [SerializeField] private float rearBias = 1f;

    [Header("Front Hit Rule")]
    [Range(0.05f, 0.9f)] [SerializeField] private float crashSpeedFraction = 0.3f;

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
    [SerializeField] private float trafficStopDecel = 30f;
    [Range(1f, 2f)] [SerializeField] private float nitrousImpactMultiplier = 1.4f;

    [Header("Resume After Crash")]
    [Min(1)] [SerializeField] private int blinkCount = 4;
    [Min(0.02f)] [SerializeField] private float blinkInterval = 0.15f;
    [Min(0f)] [SerializeField] private float extraImmunityTime = 0.5f;
    [Min(0.01f)] [SerializeField] private float cameraReturnTime = 0.8f;

    [Header("Game Over")]
    [SerializeField] private GameOverUI gameOverUI;
    [SerializeField] private GameObject shatterGlassImage;

    public struct Rect2
    {
        public float cx, cz, hx, hz;
    }

    private readonly List<TrafficSpawner.TrafficBox> boxes = new List<TrafficSpawner.TrafficBox>();
    private readonly Dictionary<BoxCollider, Rect2> previousTrafficRects = new Dictionary<BoxCollider, Rect2>();
    private Rect2 previousPlayerRect;
    private bool hasPreviousCollisionFrame;
    private bool crashed;
    private readonly HashSet<BoxCollider> touching = new HashSet<BoxCollider>();
    private float lastRearContact = -10f;
    private float nextSideImpact;
    private BoxCollider crashedInto;
    private Transform struckVehicle;
    private Pose playerAtImpact;
    private Pose trafficAtImpact;
    private float impactStart;
    private float impactStrength;
    private float impactOffset;
    private bool headOn;
    private float immuneUntil;

    private void Start()
    {
        if (car == null) car = GetComponent<CarController>();
        if (traffic == null) traffic = FindAnyObjectByType<TrafficSpawner>();
        if (cameraFollow == null) cameraFollow = FindAnyObjectByType<CameraFollow>();
        if (scoreManager == null) scoreManager = FindAnyObjectByType<ScoreManager>();
        if (scoreManager != null) scoreManager.RefreshZones();

        BoxCollider rootBodyBox = GetComponent<BoxCollider>();
        if (playerBox == null || playerBox.transform != transform || IsClosePassZoneCollider(playerBox))
        {
            if (playerBox != null && playerBox.transform != transform)
            {
                Debug.LogWarning("CollisionHandler: Player Box was assigned to a child object. " +
                                 "Using the root GameObject BoxCollider instead; child LowScore/HighScore colliders " +
                                 "are scoring sensors only and cannot cause Game Over.", this);
            }
            playerBox = rootBodyBox;
        }

        if (playerBox == null)
        {
            Debug.LogError("CollisionHandler: no BoxCollider found on the root GameObject. Add the main PlayerBox " +
                           "to the same GameObject as CarController and CollisionHandler. Child scoring colliders " +
                           "are intentionally ignored for crash detection.", this);
        }


        if (gameOverUI == null) gameOverUI = FindAnyObjectByType<GameOverUI>(FindObjectsInactive.Include);

        if (shatterGlassImage != null)
            shatterGlassImage.SetActive(false);
    }

    private void LateUpdate()
    {
        if (Time.timeScale <= 0f) return;
        if (crashed)
        {
            AnimateCrash();
            return;
        }
        if (car != null && playerBox != null && traffic != null)
        {
            traffic.GetTrafficBoxes(boxes);
            Rect2 currentPlayerRect = GetRect(playerBox);
            bool canResolve = Time.time >= immuneUntil && !crashed;

            for (int i = 0; i < boxes.Count; i++)
            {
                BoxCollider box = boxes[i].box;
                if (box == null) continue;

                Rect2 currentTrafficRect = GetRect(box);
                if (canResolve && !crashed)
                {
                    Resolve(boxes[i], currentPlayerRect, currentTrafficRect);
                    currentPlayerRect = GetRect(playerBox);
                }

                if (box != null && box.gameObject.activeInHierarchy)
                    previousTrafficRects[box] = GetRect(box);
            }

            previousPlayerRect = GetRect(playerBox);
            hasPreviousCollisionFrame = true;

            if (previousTrafficRects.Count > boxes.Count + 8)
            {
                List<BoxCollider> stale = null;
                foreach (KeyValuePair<BoxCollider, Rect2> entry in previousTrafficRects)
                {
                    if (entry.Key != null && entry.Key.gameObject.activeInHierarchy) continue;
                    if (stale == null) stale = new List<BoxCollider>();
                    stale.Add(entry.Key);
                }
                if (stale != null)
                    for (int i = 0; i < stale.Count; i++) previousTrafficRects.Remove(stale[i]);
            }
        }
    }

    private bool IsClosePassZoneCollider(BoxCollider box)
    {
        if (box == null) return false;
        if (System.Array.IndexOf(zoneTags, box.gameObject.tag) >= 0) return true;
        return scoreManager != null && scoreManager.IsScoreZoneCollider(box);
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

    private void Resolve(TrafficSpawner.TrafficBox tb, Rect2 p, Rect2 t)
    {
        if (tb.box == null) return;

        float ox = Mathf.Min(p.cx + p.hx, t.cx + t.hx) - Mathf.Max(p.cx - p.hx, t.cx - t.hx);
        float oz = Mathf.Min(p.cz + p.hz, t.cz + t.hz) - Mathf.Max(p.cz - p.hz, t.cz - t.hz);
        bool overlapsNow = ox > 0f && oz > 0f;

        if (tb.oncoming)
        {
            if (crashed) return;

            bool contact = overlapsNow || SweptVehicleContact(tb.box, p, t, tb.speed, out _);
            if (contact)
            {
                if (scoreManager != null) scoreManager.OnTrafficContact(tb.box);
                float relativeZ = t.cz - p.cz;
                float requiredCenterGap = p.hz + t.hz + skin;
                float totalSeparation = Mathf.Max(0f, requiredCenterGap - relativeZ);
                float halfSeparation = totalSeparation * 0.5f;

                Vector3 playerPosition = transform.position;
                playerPosition.z -= halfSeparation;
                transform.position = playerPosition;

                BeginCrash(tb, halfSeparation);
            }
            return;
        }

        bool sweptContact = false;
        bool trafficWasAhead = false;
        if (!crashed && (!overlapsNow || t.cz <= p.cz))
            sweptContact = SweptVehicleContact(tb.box, p, t, tb.speed, out trafficWasAhead);

        bool newContact = false;
        if (overlapsNow || sweptContact)
        {
            if (scoreManager != null) scoreManager.OnTrafficContact(tb.box);
            newContact = touching.Add(tb.box);
            if (newContact && cameraFollow != null)
                cameraFollow.PlayTrafficShot(playerBox, tb.box, CameraFollow.ShotType.Bump);
        }
        else if (ox < -skin * 2f || oz < -skin * 2f)
        {
            touching.Remove(tb.box);
        }

        Vector3 pos = transform.position;

        if (sweptContact)
        {
            float requiredCenterGap = p.hz + t.hz + skin;
            float relativeZ = t.cz - p.cz;

            if (trafficWasAhead)
            {
                float moveBack = Mathf.Max(0f, requiredCenterGap - relativeZ);
                pos.z -= moveBack;
                transform.position = pos;
                HandleFrontHit(tb);
            }
            else
            {
                float moveForward = Mathf.Max(0f, requiredCenterGap + relativeZ);
                pos.z += moveForward;
                transform.position = pos;
                if (newContact) ReactToRearHit(tb);
            }
            return;
        }

        if (!overlapsNow) return;

        if (oz <= ox * rearBias)
        {
            if (t.cz > p.cz)
            {
                pos.z -= oz + skin;
                transform.position = pos;
                HandleFrontHit(tb);
            }
            else
            {
                pos.z += oz + skin;
                transform.position = pos;
                if (newContact) ReactToRearHit(tb);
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
            float strength = ImpactStrength(tb);
            car.SideImpact(dir, sideShoveSpeed * strength, sideLockTime, sideRoll * strength, sideYaw * strength);
            traffic.BumpCar(tb.box, 0f, new Vector3(0f, -dir * sideYaw, -dir * sideRoll) * strength);
            AudioManager.Hit(0.45f);
        }
    }

    private float ImpactStrength(TrafficSpawner.TrafficBox other)
    {
        float playerSpeed = car.CurrentSpeedKmph / 3.6f;
        float closingSpeed = other.oncoming ? playerSpeed + other.speed : Mathf.Abs(playerSpeed - other.speed);
        float strength = Mathf.Lerp(0.45f, 1.25f, Mathf.Clamp01(closingSpeed / 45f));
        return car.IsBoosting ? strength * nitrousImpactMultiplier : strength;
    }

    private void ReactToRearHit(TrafficSpawner.TrafficBox other)
    {
        float pitch = bumpPitch * ImpactStrength(other);
        car.Impact(-pitch, 0f, 0f);
        traffic.BumpCar(other.box, 0f, new Vector3(pitch, 0f, 0f));
    }

    private void HandleFrontHit(TrafficSpawner.TrafficBox tb)
    {
        if (crashed) return;

        bool fresh = Time.time - lastRearContact > 0.15f;
        lastRearContact = Time.time;
        if (!fresh) return;

        float limit = car.TopSpeedKmph * crashSpeedFraction;
        bool crash = car.CurrentSpeedKmph > limit;
        if (crash)
        {
            BeginCrash(tb);
        }
        else
        {
            AudioManager.Hit(Mathf.Clamp01(car.CurrentSpeedKmph / Mathf.Max(1f, limit)));

            float strength = ImpactStrength(tb);
            car.ScaleSpeed(bumpSpeedFactor);
            car.Impact(bumpPitch * strength, 0f, 0f);
            traffic.BumpCar(tb.box, bumpPushSpeed, new Vector3(-bumpPitch * strength, 0f, 0f));
        }

        car.LimitSpeed(tb.speed * 3.6f);
    }

    private bool SweptVehicleContact(
        BoxCollider box,
        Rect2 currentPlayer,
        Rect2 currentTraffic,
        float trafficSpeed,
        out bool trafficWasAhead)
    {
        trafficWasAhead = false;
        if (!hasPreviousCollisionFrame || box == null ||
            !previousTrafficRects.TryGetValue(box, out Rect2 previousTraffic))
            return false;

        float previousRelativeX = previousTraffic.cx - previousPlayerRect.cx;
        float previousRelativeZ = previousTraffic.cz - previousPlayerRect.cz;
        float currentRelativeX = currentTraffic.cx - currentPlayer.cx;
        float currentRelativeZ = currentTraffic.cz - currentPlayer.cz;

        trafficWasAhead = previousRelativeZ > 0f;

        float halfX = Mathf.Max(previousTraffic.hx + previousPlayerRect.hx,
                                currentTraffic.hx + currentPlayer.hx);
        float halfZ = Mathf.Max(previousTraffic.hz + previousPlayerRect.hz,
                                currentTraffic.hz + currentPlayer.hz);

        float relativeStep = Mathf.Abs(currentRelativeZ - previousRelativeZ);
        float expectedStep = (car.CurrentSpeedKmph / 3.6f + Mathf.Max(0f, trafficSpeed)) * Time.deltaTime;
        if (relativeStep > Mathf.Max(halfZ * 3f, expectedStep * 2.5f + skin + 0.5f))
            return false;

        float tMin = 0f;
        float tMax = 1f;
        if (!ClipSegmentAxis(previousRelativeX, currentRelativeX - previousRelativeX,
                             -halfX, halfX, ref tMin, ref tMax))
            return false;
        if (!ClipSegmentAxis(previousRelativeZ, currentRelativeZ - previousRelativeZ,
                             -halfZ, halfZ, ref tMin, ref tMax))
            return false;

        return tMin <= tMax;
    }

    private static bool ClipSegmentAxis(float start, float delta, float min, float max,
                                        ref float tMin, ref float tMax)
    {
        if (Mathf.Abs(delta) < 0.00001f)
            return start >= min && start <= max;

        float a = (min - start) / delta;
        float b = (max - start) / delta;
        if (a > b)
        {
            float swap = a;
            a = b;
            b = swap;
        }

        tMin = Mathf.Max(tMin, a);
        tMax = Mathf.Min(tMax, b);
        return tMin <= tMax;
    }

    private void BeginCrash(TrafficSpawner.TrafficBox other, float trafficForwardSeparation = 0f)
    {
        BoxCollider hit = other.box;
        if (crashed || hit == null) return;

        headOn = other.oncoming;
        impactStrength = ImpactStrength(other);
        Rect2 body = GetRect(playerBox);
        Rect2 target = GetRect(hit);
        impactOffset = Mathf.Clamp((target.cx - body.cx) / Mathf.Max(0.01f, body.hx + target.hx), -1f, 1f);
        impactStart = Time.time;
        playerAtImpact = new Pose(transform.position, transform.rotation);
        struckVehicle = traffic.GetVehicleRoot(hit);
        if (struckVehicle != null)
            trafficAtImpact = new Pose(struckVehicle.position + Vector3.forward * trafficForwardSeparation, struckVehicle.rotation);

        crashed = true;
        crashedInto = hit;

        if (shatterGlassImage != null)
            shatterGlassImage.SetActive(true);
        if (cameraFollow != null) cameraFollow.PlayTrafficShot(playerBox, hit, CameraFollow.ShotType.Crash, headOn);
        AudioManager.Crash(Mathf.Max(1f, car.CurrentSpeedKmph));

        car.BeginImmediateCrashStop();
        traffic.OnPlayerCrash(hit, trafficStopDecel, true, trafficForwardSeparation);

        StartCoroutine(GameOverRoutine());
    }

    private void AnimateCrash()
    {
        // Scaled seconds keep suspension movement and skid in sync with the slow-motion shot.
        float elapsed = Time.time - impactStart;
        float t = Mathf.Clamp01(elapsed / 0.34f);
        float slide = (1f - Mathf.Pow(1f - t, 3f)) * impactStrength;
        float bounce = Mathf.Sin(elapsed * 33f) * Mathf.Exp(-10f * elapsed) * (1f - t) * impactStrength;
        float deflection = impactOffset * slide;

        // Opposing fronts dive and recoil. A rear-ended vehicle surges ahead and squats.
        Vector3 playerSlide = new Vector3(-0.65f * deflection, 0f, (headOn ? -0.8f : 0.38f) * slide);
        Vector3 otherSlide = new Vector3(0.75f * deflection, 0f, (headOn ? 0.68f : 1.65f) * slide);
        float playerPitch = (headOn ? 15f : 10f) * bounce;
        float otherPitch = (headOn ? 13f : -9f) * bounce;
        float roll = impactOffset * 12f * bounce;
        ApplyCrashPose(transform, playerAtImpact, playerSlide, playerPitch, -15f * deflection, roll);
        if (struckVehicle != null)
            ApplyCrashPose(struckVehicle, trafficAtImpact, otherSlide, otherPitch,
                (headOn ? -16f : -22f) * deflection, headOn ? roll : -roll);
    }

    private static void ApplyCrashPose(Transform vehicle, Pose start, Vector3 skid, float pitch, float yaw, float roll)
    {
        // Lift the pivot as the body tips around its wheels.
        skid.y = (Mathf.Abs(pitch) * 0.8f + Mathf.Abs(roll) * 0.45f) * Mathf.Deg2Rad;
        Quaternion rotation = Quaternion.AngleAxis(yaw, Vector3.up) * start.rotation * Quaternion.Euler(pitch, 0f, roll);
        vehicle.SetPositionAndRotation(start.position + skid, rotation);
    }

    public void ResumeAfterCrash()
    {
        if (!crashed) return;

        if (shatterGlassImage != null)
            shatterGlassImage.SetActive(false);

        StopAllCoroutines();

        crashed = false;
        transform.SetPositionAndRotation(playerAtImpact.position, playerAtImpact.rotation);
        struckVehicle = null;
        if (cameraFollow != null) cameraFollow.EndTrafficShot();
        lastRearContact = -10f;
        nextSideImpact = 0f;
        touching.Clear();
        previousTrafficRects.Clear();
        hasPreviousCollisionFrame = false;

        if (traffic != null) traffic.OnPlayerResume(crashedInto);
        crashedInto = null;

        car.ResumeAfterCrash();
        car.Blink(blinkCount, blinkInterval);
        immuneUntil = Time.time + blinkCount * 2f * blinkInterval + extraImmunityTime;

        if (cameraFollow != null)
        {
            cameraFollow.enabled = true;
            cameraFollow.BeginReturn(cameraReturnTime);
        }
    }

    private IEnumerator GameOverRoutine()
    {
        while (cameraFollow != null && cameraFollow.ShotActive) yield return null;

        if (gameOverUI != null)
        {
            gameOverUI.Show();
        }
        else
        {
            Debug.LogWarning("CollisionHandler: no GameOverUI found, restarting the scene.", this);
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}
