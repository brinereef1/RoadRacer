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
    [Tooltip("The game over panel appears once the crash camera has slowed to this fraction of its starting speed.")]
    [Min(0.01f)] [SerializeField] private float cameraToStaticTime = 0.7f;
    [Range(0.02f, 0.6f)] [SerializeField] private float fadeStartSpeedFraction = 0.2f;
    [SerializeField] private float maxCinematicTime = 8f;

    [Header("Resume After Crash")]
    [Tooltip("How many times the car blinks after resuming.")]
    [Min(1)] [SerializeField] private int blinkCount = 4;
    [Tooltip("Seconds the car stays hidden / shown in each blink.")]
    [Min(0.02f)] [SerializeField] private float blinkInterval = 0.15f;
    [Tooltip("Extra seconds of immunity after the blinking ends.")]
    [Min(0f)] [SerializeField] private float extraImmunityTime = 0.5f;
    [Tooltip("Seconds the camera takes to glide back behind the car.")]
    [Min(0.01f)] [SerializeField] private float cameraReturnTime = 0.8f;

    [Header("Game Over")]
    [Tooltip("Panel shown after a crash. Auto-found if empty (even when inactive).")]
    [SerializeField] private GameOverUI gameOverUI;
    [Tooltip("Full-screen shattered-glass UI image shown immediately when a crash occurs.")]
    [SerializeField] private GameObject shatterGlassImage;

    public struct Rect2
    {
        public float cx, cz, hx, hz;
    }

    private readonly List<TrafficSpawner.TrafficBox> boxes = new List<TrafficSpawner.TrafficBox>();
    // Traffic and player are moved directly by Transform, so retain previous bounds
    // and sweep between frames to catch fast oncoming cars that would otherwise tunnel.
    private readonly Dictionary<BoxCollider, Rect2> previousTrafficRects = new Dictionary<BoxCollider, Rect2>();
    private Rect2 previousPlayerRect;
    private bool hasPreviousCollisionFrame;
    private Transform camTf;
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
    private BoxCollider crashedInto;
    private float immuneUntil;
    private bool movingToStatic;
    private float transitionT;
    private Vector3 transitionFromPos;
    private Quaternion transitionFromRot;
    private float pushSpeed;

    private void Start()
    {
        if (car == null) car = GetComponent<CarController>();
        if (traffic == null) traffic = FindAnyObjectByType<TrafficSpawner>();
        if (cameraFollow == null) cameraFollow = FindAnyObjectByType<CameraFollow>();
        if (scoreManager == null) scoreManager = FindAnyObjectByType<ScoreManager>();
        if (scoreManager != null) scoreManager.RefreshZones();

        // The main crash collider belongs on the same GameObject as CarController and
        // CollisionHandler. LowScore/HighScore colliders are child-only scoring sensors.
        // Never select one of those child sensors as the body collider used for game-over.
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

        if (cameraFollow != null) camTf = cameraFollow.transform;
        else if (Camera.main != null) camTf = Camera.main.transform;

        if (gameOverUI == null) gameOverUI = FindAnyObjectByType<GameOverUI>(FindObjectsInactive.Include);

        // Keep the shatter overlay hidden until a crash occurs.
        if (shatterGlassImage != null)
            shatterGlassImage.SetActive(false);
    }

    private void LateUpdate()
    {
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
                    // A low-speed bump may reposition the player. Use that corrected position
                    // when checking the next traffic vehicle in this same frame.
                    currentPlayerRect = GetRect(playerBox);
                }

                // Store post-resolution bounds, so the next frame starts from the corrected position.
                if (box != null && box.gameObject.activeInHierarchy)
                    previousTrafficRects[box] = GetRect(box);
            }

            previousPlayerRect = GetRect(playerBox);
            hasPreviousCollisionFrame = true;

            // Remove stale references from traffic objects that have been destroyed or unloaded.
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

        if (cinematic) UpdateCinematic();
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

        // Oncoming vehicles are always a crash. Sweep between frames as well as checking
        // current overlap, because both vehicles are moved manually through Transform.
        if (tb.oncoming)
        {
            if (crashed) return;

            bool contact = overlapsNow || SweptVehicleContact(tb.box, p, t, tb.speed, out _);
            if (contact)
            {
                float relativeZ = t.cz - p.cz;
                float requiredCenterGap = p.hz + t.hz + skin;
                float totalSeparation = Mathf.Max(0f, requiredCenterGap - relativeZ);
                float halfSeparation = totalSeparation * 0.5f;

                // Separate both vehicles at impact, leaving the oncoming vehicle ahead.
                Vector3 playerPosition = transform.position;
                playerPosition.z -= halfSeparation;
                transform.position = playerPosition;

                if (logFrontHits)
                    Debug.Log($"Head-on hit at {car.CurrentSpeedKmph:0} km/h: both vehicles stopped immediately", this);

                BeginCrash(tb.box, halfSeparation);
            }
            return;
        }

        // Catch same-direction vehicles that cross the player's collider between frames.
        // The previous relative position tells us whether the traffic was ahead or behind.
        bool sweptContact = false;
        bool trafficWasAhead = false;
        if (!crashed && (!overlapsNow || t.cz <= p.cz))
            sweptContact = SweptVehicleContact(tb.box, p, t, tb.speed, out trafficWasAhead);

        Vector3 pos = transform.position;

        if (sweptContact)
        {
            float requiredCenterGap = p.hz + t.hz + skin;
            float relativeZ = t.cz - p.cz;

            if (trafficWasAhead)
            {
                // Player caught a vehicle ahead. Rewind to just behind its collider so a
                // large frame step can never leave the player on the other side.
                float moveBack = Mathf.Max(0f, requiredCenterGap - relativeZ);
                pos.z -= moveBack;
                transform.position = pos;
                HandleFrontHit(tb);
            }
            else
            {
                // A faster same-direction vehicle caught the player's rear. Keep the player
                // just ahead of it, matching the normal overlapping-collider response.
                float moveForward = Mathf.Max(0f, requiredCenterGap + relativeZ);
                pos.z += moveForward;
                transform.position = pos;
            }
            return;
        }

        if (!overlapsNow) return;

        if (oz <= ox * rearBias)
        {
            if (t.cz > p.cz)
            {
                // Keep the player just behind the vehicle that was hit.
                pos.z -= oz + skin;
                transform.position = pos;
                HandleFrontHit(tb);
            }
            else
            {
                // A vehicle contacting the player's rear is pushed apart without a game over.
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
            AudioManager.Hit(0.45f);
        }
    }

    private void HandleFrontHit(TrafficSpawner.TrafficBox tb)
    {
        if (crashed) return;

        bool fresh = Time.time - lastRearContact > 0.15f;
        lastRearContact = Time.time;
        if (!fresh) return;

        float limit = car.TopSpeedKmph * crashSpeedFraction;
        bool crash = car.CurrentSpeedKmph > limit;
        if (logFrontHits)
            Debug.Log($"Front hit at {car.CurrentSpeedKmph:0} km/h, crash above {limit:0}: {(crash ? "immediate stop" : "bump")}", this);

        if (crash)
        {
            BeginCrash(tb.box);
        }
        else
        {
            AudioManager.Hit(Mathf.Clamp01(car.CurrentSpeedKmph / Mathf.Max(1f, limit)));

            car.ScaleSpeed(bumpSpeedFactor);
            car.Impact(bumpPitch, 0f, 0f);
            traffic.BumpCar(tb.box, bumpPushSpeed);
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
        // Ignore pooled cars that were teleported to a new spawn position between frames.
        if (relativeStep > Mathf.Max(halfZ * 3f, expectedStep * 2.5f + skin + 0.5f))
            return false;

        // Segment vs expanded AABB in relative X/Z space (swept AABB).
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
        if (a > b) { float swap = a; a = b; b = swap; }

        tMin = Mathf.Max(tMin, a);
        tMax = Mathf.Min(tMax, b);
        return tMin <= tMax;
    }

    private void BeginCrash(BoxCollider hit, float trafficForwardSeparation = 0f)
    {
        if (crashed || hit == null) return;

        crashed = true;
        crashedInto = hit;

        // Show shattered glass immediately on impact.
        if (shatterGlassImage != null)
            shatterGlassImage.SetActive(true);
        startSpeedKmph = Mathf.Max(1f, car.CurrentSpeedKmph);

        AudioManager.Crash(startSpeedKmph); // before the car is stopped, so the sound knows how fast the crash was

        float speed = car.CurrentSpeedKmph / 3.6f;

        // Freeze both vehicles in this frame. TrafficSpawner also freezes all other traffic
        // until the player resumes, and optionally separates the hit vehicle after a head-on.
        car.BeginImmediateCrashStop();
        traffic.OnPlayerCrash(hit, trafficStopDecel, true, trafficForwardSeparation);

        if (camTf != null)
        {
            if (cameraFollow != null) cameraFollow.enabled = false;
            car.SetCockpitView(false); // the crash camera watches the car from outside

            pushSpeed = speed;
            camVelocity = Vector3.zero;
            camVelocityRef = Vector3.zero;
            trauma = 0f;
            cinematic = true;

            if (cameraFollow != null && !cameraFollow.IsStaticView)
            {
                // Not in the static view: glide there first, the push starts when the camera arrives.
                movingToStatic = true;
                transitionT = 0f;
                transitionFromPos = camTf.position;
                transitionFromRot = camTf.rotation;
            }
            else
            {
                BeginPush(camTf.position, camTf.rotation);
            }
        }

        cinematicTimer = 0f;
        StartCoroutine(GameOverRoutine());
    }

    /// <summary>
    /// Continue after a crash: the car that was hit disappears, the player blinks and is immune for a moment,
    /// and the run goes on from the same place, distance and points.
    /// </summary>
    public void ResumeAfterCrash()
    {
        if (!crashed) return;

        // Remove the shattered-glass overlay when resuming gameplay.
        if (shatterGlassImage != null)
            shatterGlassImage.SetActive(false);

        StopAllCoroutines();

        crashed = false;
        cinematic = false;
        movingToStatic = false;
        trauma = 0f;
        lastRearContact = -10f;
        nextSideImpact = 0f;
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

    // The push and slow down effect: the camera keeps travelling forward at the speed of the crash, then slows to a stop
    // while shaking.
    private void BeginPush(Vector3 pos, Quaternion rot)
    {
        basePos = pos;
        baseRot = rot;
        camVelocity = Vector3.forward * pushSpeed;
        camVelocityRef = Vector3.zero;
        trauma = 1f;
        cinematicTimer = 0f;
    }

    private void UpdateCinematic()
    {
        float dt = Time.deltaTime;

        if (movingToStatic)
        {
            transitionT += dt / cameraToStaticTime;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(transitionT));

            cameraFollow.GetStaticPose(out Vector3 staticPos, out Quaternion staticRot);
            camTf.SetPositionAndRotation(
                Vector3.Lerp(transitionFromPos, staticPos, k),
                Quaternion.Slerp(transitionFromRot, staticRot, k));

            if (transitionT >= 1f)
            {
                movingToStatic = false;
                BeginPush(staticPos, staticRot);
            }
            return;
        }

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

    private IEnumerator GameOverRoutine()
    {
        // Wait for the camera to reach the static view, the push effect starts after that.
        while (movingToStatic) yield return null;

        float startSpeed = Mathf.Max(0.01f, camVelocity.z);

        while (cinematicTimer < maxCinematicTime && camVelocity.z > startSpeed * fadeStartSpeedFraction)
            yield return null;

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