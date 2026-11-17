using System.Collections.Generic;
using TMPro;
using UnityEngine;

public enum ScoreCategory
{
    Speed,
    Nitro,
    ClosePass,
    Distance
}

public class ScoreManager : MonoBehaviour
{
    [System.Serializable]
    public class ScoreZone
    {
        public string label = "Zone";
        public BoxCollider box;
        public int points = 100;
    }

    private class Pending
    {
        public BoxCollider box;
        public int points;
        public float timer;
    }

    private struct TrafficObservation
    {
        public CollisionHandler.Rect2 rect;
        public float lastSeenTime;
    }

    [Header("References (auto-found if empty)")]
    [SerializeField] private CarController car;
    [SerializeField] private TrafficSpawner traffic;
    [SerializeField] private Camera popupCamera;

    [Header("Throttle Score")]
    [SerializeField] private int throttlePoints = 1;
    [Min(0.05f)] [SerializeField] private float throttleInterval = 1f;
    [Min(1)] [SerializeField] private int nitrousMultiplier = 2;

    [Header("Distance Score")]
    [Tooltip("Every time the car travels this many meters it earns the distance points below.")]
    [Min(1f)] [SerializeField] private float distanceInterval = 50f;
    [SerializeField] private int distancePoints = 5;

    [Header("Oncoming Traffic")]
    [Tooltip("Close passes with oncoming cars are riskier, so they are worth more. 1 = same as normal traffic.")]
    [Min(1f)] [SerializeField] private float oncomingClosePassMultiplier = 2f;

    [Header("Tagged Zones (child BoxColliders under the car)")]
    [Tooltip("Optional direct reference to the LowScore child collider. Assigning it here avoids relying only on tags.")]
    [SerializeField] private BoxCollider lowScoreZoneCollider;
    [SerializeField] private string lowScoreTag = "LowScore";
    [SerializeField] private int lowScorePoints = 100;
    [Tooltip("Optional direct reference to the HighScore child collider. Assigning it here avoids relying only on tags.")]
    [SerializeField] private BoxCollider highScoreZoneCollider;
    [SerializeField] private string highScoreTag = "HighScore";
    [SerializeField] private int highScorePoints = 200;
    [Tooltip("Print one message the first time a traffic vehicle overlaps a close-pass zone.")]
    [SerializeField] private bool logZoneHits = true;

    [Header("Extra Zones (optional)")]
    [Tooltip("Additional BoxColliders used for close-pass detection. A traffic vehicle only awards one close-pass reward, using the highest overlapping zone value.")]
    [SerializeField] private ScoreZone[] zones = new ScoreZone[0];
    [Tooltip("Prints the number of valid close-pass zones found at startup and when RefreshZones is called.")]
    [SerializeField] private bool logZoneSetup = true;

    [Header("Score Text")]
    [SerializeField] private TMP_Text scoreText;
    [SerializeField] private string scoreFormat = "Score: {0}";

    [Header("Popup")]
    [SerializeField] private ScorePopup popupPrefab;
    [SerializeField] private RectTransform popupParent;
    [Tooltip("Text used when a LowScore/HighScore or extra close-pass zone is triggered.")]
    [SerializeField] private string closePassPopupFormat = "CLOSE BY +{0}";
    [Min(0f)] [SerializeField] private float comboWindow = 0.3f;
    [Tooltip("Normalized position inside the popup parent where LowScore/HighScore close-pass notifications appear. X/Y range: 0 to 1.")]
    [SerializeField] private Vector2 closePassPopupPosition = new Vector2(0.5f, 0.58f);
    [Tooltip("Logs a clear warning when a popup reference is missing instead of silently skipping the popup.")]
    [SerializeField] private bool logPopupSetupWarnings = true;

    [Header("Pooled Traffic Safety")]
    [Tooltip("A pooled traffic collider that jumps farther than this is treated as a newly spawned vehicle, so its previous close-pass state is cleared.")]
    [Min(1f)] [SerializeField] private float pooledReuseDistance = 40f;
    [Tooltip("How long a pooled collider's previous position is remembered for reuse detection.")]
    [Min(1f)] [SerializeField] private float trafficStateMemorySeconds = 30f;

    private static readonly System.Predicate<BoxCollider> Gone =
        b => b == null || !b.gameObject.activeInHierarchy;
    // Keep a pending close-pass reward even if TrafficSpawner deactivates the pooled
    // vehicle before the combo timer expires. The popup no longer needs an active anchor.
    private static readonly System.Predicate<Pending> PendingGone = p => p.box == null;

    private readonly List<TrafficSpawner.TrafficBox> boxes = new List<TrafficSpawner.TrafficBox>();
    private readonly List<ScoreZone> allZones = new List<ScoreZone>();
    private readonly List<Pending> pending = new List<Pending>();
    private readonly HashSet<BoxCollider> done = new HashSet<BoxCollider>();
    private readonly Dictionary<BoxCollider, TrafficObservation> trafficObservations =
        new Dictionary<BoxCollider, TrafficObservation>();
    // Previous-frame rectangles allow a fast traffic vehicle to score even when it crosses
    // a thin trigger zone entirely between two rendered frames.
    private readonly Dictionary<BoxCollider, CollisionHandler.Rect2> previousTrafficRects =
        new Dictionary<BoxCollider, CollisionHandler.Rect2>();
    private readonly Dictionary<BoxCollider, CollisionHandler.Rect2> previousZoneRects =
        new Dictionary<BoxCollider, CollisionHandler.Rect2>();
    private readonly int[] categoryPoints = new int[System.Enum.GetValues(typeof(ScoreCategory)).Length];

    private float throttleTimer;
    private float lastCarZ;
    private float distanceTravelled;
    private float distanceAccumulator;
    private bool distanceStarted;
    private bool popupSetupWarningLogged;

    public int Score { get; private set; }
    public float DistanceTravelled => distanceTravelled;
    public int ActiveZoneCount => allZones.Count;

    public event System.Action<int> ScoreChanged;

    public int GetPoints(ScoreCategory category)
    {
        return categoryPoints[(int)category];
    }

    private void Start()
    {
        if (car == null) car = FindAnyObjectByType<CarController>();
        if (traffic == null) traffic = FindAnyObjectByType<TrafficSpawner>();
        ResolvePopupReferences();

        RefreshZones();
        RefreshText();
    }

    /// <summary>
    /// Rebuilds the close-pass zones from the Inspector array and the player's tagged child colliders.
    /// Call this again if zones are created, enabled, or replaced at runtime.
    /// </summary>
    public void RefreshZones()
    {
        if (car == null) car = FindAnyObjectByType<CarController>();
        allZones.Clear();
        previousZoneRects.Clear();

        // Prefer explicit references for the two dedicated child colliders. This makes the
        // setup reliable even if the child GameObjects have not been assigned the expected tags.
        if (lowScoreZoneCollider != null)
        {
            AddZone(new ScoreZone
            {
                label = lowScoreZoneCollider.name,
                box = lowScoreZoneCollider,
                points = lowScorePoints
            });
        }

        if (highScoreZoneCollider != null)
        {
            AddZone(new ScoreZone
            {
                label = highScoreZoneCollider.name,
                box = highScoreZoneCollider,
                points = highScorePoints
            });
        }

        if (zones != null)
        {
            for (int i = 0; i < zones.Length; i++)
                AddZone(zones[i]);
        }

        if (car != null)
        {
            BoxCollider[] childBoxes = car.GetComponentsInChildren<BoxCollider>(true);
            for (int i = 0; i < childBoxes.Length; i++)
            {
                BoxCollider box = childBoxes[i];
                if (box == null || HasZone(box)) continue;

                string tag = box.gameObject.tag;
                string normalizedName = NormalizeZoneName(box.gameObject.name);

                // Use both tags and child GameObject names. This supports the common setup
                // where LowScore/HighScore are child trigger objects but were left Untagged.
                bool isLowZone = tag == lowScoreTag || normalizedName.Contains("lowscore") ||
                                 normalizedName == "low" || normalizedName == "lowzone";
                bool isHighZone = tag == highScoreTag || normalizedName.Contains("highscore") ||
                                  normalizedName == "high" || normalizedName == "highzone";

                if (isLowZone)
                    AddZone(new ScoreZone { label = box.name, box = box, points = lowScorePoints });
                else if (isHighZone)
                    AddZone(new ScoreZone { label = box.name, box = box, points = highScorePoints });
            }
        }

        if (logZoneSetup)
        {
            Debug.Log($"ScoreManager: {allZones.Count} close-pass zone(s) registered.", this);
            for (int i = 0; i < allZones.Count; i++)
            {
                ScoreZone zone = allZones[i];
                if (zone != null && zone.box != null)
                {
                    Debug.Log($"  Close-pass zone: '{zone.label}' | GameObject: '{zone.box.gameObject.name}' | " +
                              $"Tag: '{zone.box.gameObject.tag}' | Points: {zone.points} | " +
                              $"Enabled: {zone.box.enabled} | Active: {zone.box.gameObject.activeInHierarchy} | " +
                              $"IsTrigger: {zone.box.isTrigger} | Bounds: {zone.box.bounds}", this);
                }
            }

            if (allZones.Count == 0)
            {
                Debug.LogWarning("ScoreManager: no close-pass zones were registered. Drag the LowScore and " +
                                 "HighScore child BoxColliders into their fields, or assign the matching tags.", this);
            }
        }
    }

    private static string NormalizeZoneName(string value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        return value.Replace(" ", string.Empty)
                    .Replace("_", string.Empty)
                    .Replace("-", string.Empty)
                    .ToLowerInvariant();
    }

    private void AddZone(ScoreZone zone)
    {
        if (zone == null || zone.box == null || !zone.box.enabled || zone.points <= 0)
            return;

        if (HasZone(zone.box)) return;
        allZones.Add(zone);
    }

    private void Update()
    {
        if (car == null || car.IsCrashed) return;

        UpdateDistance();
        UpdateThrottle();
    }

    private void UpdateThrottle()
    {
        bool boosting = car.IsBoosting;
        if (!boosting && !car.IsThrottling) return;

        throttleTimer += Time.deltaTime;
        while (throttleTimer >= throttleInterval)
        {
            throttleTimer -= throttleInterval;

            if (boosting)
                AddPoints(throttlePoints * nitrousMultiplier, ScoreCategory.Nitro);
            else
                AddPoints(throttlePoints, ScoreCategory.Speed);
        }
    }

    private void UpdateDistance()
    {
        float z = car.transform.position.z;
        if (!distanceStarted)
        {
            distanceStarted = true;
            lastCarZ = z;
            return;
        }

        float dz = z - lastCarZ;
        lastCarZ = z;
        if (dz <= 0f) return;

        distanceTravelled += dz;
        distanceAccumulator += dz;

        while (distanceAccumulator >= distanceInterval)
        {
            distanceAccumulator -= distanceInterval;
            AddPoints(distancePoints, ScoreCategory.Distance);
        }
    }

    private void LateUpdate()
    {
        if (car == null || traffic == null || car.IsCrashed) return;

        traffic.GetTrafficBoxes(boxes);
        HandlePooledTrafficReuse();

        if (done.Count > 0) done.RemoveWhere(Gone);
        pending.RemoveAll(PendingGone);
        PruneInactiveZones();

        // Traffic proximity rewards are awarded only by the close-pass zones.
        UpdateClosePassZones();
        ResolvePendingPopups();
    }

    private void HandlePooledTrafficReuse()
    {
        previousTrafficRects.Clear();

        for (int i = 0; i < boxes.Count; i++)
        {
            BoxCollider box = boxes[i].box;
            if (!IsUsableBox(box)) continue;

            CollisionHandler.Rect2 currentRect = CollisionHandler.GetRect(box);
            if (trafficObservations.TryGetValue(box, out TrafficObservation previous))
            {
                bool remembered = Time.time - previous.lastSeenTime <= trafficStateMemorySeconds;
                bool teleported = remembered &&
                    Mathf.Abs(currentRect.cz - previous.rect.cz) >= pooledReuseDistance;

                if (teleported)
                {
                    // A pooled GameObject has become a different traffic vehicle. Finish any
                    // close-pass reward earned by the previous use before resetting its state.
                    // Finish any close-pass reward earned by the previous pooled use, then reset it.
                    ResolvePendingForBox(box);
                    done.Remove(box);
                    RemovePending(box);
                }
                else if (remembered)
                {
                    previousTrafficRects[box] = previous.rect;
                }
            }

            trafficObservations[box] = new TrafficObservation
            {
                rect = currentRect,
                lastSeenTime = Time.time
            };
        }

        if (trafficObservations.Count > 0)
        {
            List<BoxCollider> stale = null;
            foreach (KeyValuePair<BoxCollider, TrafficObservation> entry in trafficObservations)
            {
                if (entry.Key != null && Time.time - entry.Value.lastSeenTime <= trafficStateMemorySeconds)
                    continue;

                if (stale == null) stale = new List<BoxCollider>();
                stale.Add(entry.Key);
            }

            if (stale != null)
            {
                for (int i = 0; i < stale.Count; i++)
                    trafficObservations.Remove(stale[i]);
            }
        }
    }

    private void UpdateClosePassZones()
    {
        for (int i = 0; i < allZones.Count; i++)
        {
            ScoreZone zone = allZones[i];
            if (zone == null || !IsUsableBox(zone.box) || zone.points <= 0) continue;

            CollisionHandler.Rect2 zoneRect = CollisionHandler.GetRect(zone.box);
            CollisionHandler.Rect2 previousZoneRect = previousZoneRects.TryGetValue(zone.box, out var oldZoneRect)
                ? oldZoneRect
                : zoneRect;

            for (int k = 0; k < boxes.Count; k++)
            {
                BoxCollider trafficBox = boxes[k].box;
                if (!IsUsableBox(trafficBox) || done.Contains(trafficBox)) continue;

                CollisionHandler.Rect2 trafficRect = CollisionHandler.GetRect(trafficBox);
                CollisionHandler.Rect2 previousTrafficRect = previousTrafficRects.TryGetValue(trafficBox, out var oldTrafficRect)
                    ? oldTrafficRect
                    : trafficRect;

                // A normal trigger callback can miss fast objects when both vehicles are moved
                // directly by Transform. Test current overlap AND the swept path between frames.
                if (!RectsOverlap(zoneRect, trafficRect) &&
                    !SweptRectsOverlap(previousZoneRect, zoneRect, previousTrafficRect, trafficRect))
                    continue;

                if (logZoneHits)
                {
                    Debug.Log($"ScoreManager: CLOSE BY detected. Traffic '{trafficBox.gameObject.name}' " +
                              $"overlapped player zone '{zone.label}' ({zone.points} points).", this);
                }

                int zonePoints = boxes[k].oncoming
                    ? Mathf.RoundToInt(zone.points * oncomingClosePassMultiplier)
                    : zone.points;

                Pending existing = FindPending(trafficBox);
                if (existing == null)
                {
                    pending.Add(new Pending
                    {
                        box = trafficBox,
                        points = zonePoints,
                        timer = comboWindow
                    });
                }
                else if (zonePoints > existing.points)
                {
                    // If several extra zones overlap the same traffic vehicle, keep only the best reward.
                    existing.points = zonePoints;
                }
            }
        }

        // Store current sensor positions after all pairs have been checked. Zones are attached
        // to CarController and therefore move each frame with the player.
        for (int i = 0; i < allZones.Count; i++)
        {
            ScoreZone zone = allZones[i];
            if (zone != null && IsUsableBox(zone.box))
                previousZoneRects[zone.box] = CollisionHandler.GetRect(zone.box);
            else if (zone != null && zone.box != null)
                previousZoneRects.Remove(zone.box);
        }
    }

    private static bool RectsOverlap(CollisionHandler.Rect2 a, CollisionHandler.Rect2 b)
    {
        return Mathf.Abs(a.cx - b.cx) <= a.hx + b.hx &&
               Mathf.Abs(a.cz - b.cz) <= a.hz + b.hz;
    }

    private static bool SweptRectsOverlap(
        CollisionHandler.Rect2 previousZone,
        CollisionHandler.Rect2 currentZone,
        CollisionHandler.Rect2 previousTraffic,
        CollisionHandler.Rect2 currentTraffic)
    {
        float startX = previousTraffic.cx - previousZone.cx;
        float startZ = previousTraffic.cz - previousZone.cz;
        float endX = currentTraffic.cx - currentZone.cx;
        float endZ = currentTraffic.cz - currentZone.cz;

        float halfX = Mathf.Max(
            previousZone.hx + previousTraffic.hx,
            currentZone.hx + currentTraffic.hx);
        float halfZ = Mathf.Max(
            previousZone.hz + previousTraffic.hz,
            currentZone.hz + currentTraffic.hz);

        return SegmentIntersectsAabb(startX, startZ, endX - startX, endZ - startZ,
            -halfX, halfX, -halfZ, halfZ);
    }

    private static bool SegmentIntersectsAabb(
        float startX, float startZ, float deltaX, float deltaZ,
        float minX, float maxX, float minZ, float maxZ)
    {
        float tMin = 0f;
        float tMax = 1f;

        if (Mathf.Abs(deltaX) < 0.00001f)
        {
            if (startX < minX || startX > maxX) return false;
        }
        else
        {
            float inv = 1f / deltaX;
            float t1 = (minX - startX) * inv;
            float t2 = (maxX - startX) * inv;
            if (t1 > t2) { float swap = t1; t1 = t2; t2 = swap; }
            tMin = Mathf.Max(tMin, t1);
            tMax = Mathf.Min(tMax, t2);
            if (tMin > tMax) return false;
        }

        if (Mathf.Abs(deltaZ) < 0.00001f)
        {
            if (startZ < minZ || startZ > maxZ) return false;
        }
        else
        {
            float inv = 1f / deltaZ;
            float t1 = (minZ - startZ) * inv;
            float t2 = (maxZ - startZ) * inv;
            if (t1 > t2) { float swap = t1; t1 = t2; t2 = swap; }
            tMin = Mathf.Max(tMin, t1);
            tMax = Mathf.Min(tMax, t2);
            if (tMin > tMax) return false;
        }

        return tMax >= 0f && tMin <= 1f;
    }

    private void ResolvePendingForBox(BoxCollider box)
    {
        for (int i = pending.Count - 1; i >= 0; i--)
        {
            if (pending[i].box != box) continue;
            CompletePendingPopup(pending[i]);
            pending.RemoveAt(i);
        }
    }

    private void ResolvePendingPopups()
    {
        for (int i = pending.Count - 1; i >= 0; i--)
        {
            Pending item = pending[i];
            if (item.box == null)
            {
                pending.RemoveAt(i);
                continue;
            }

            item.timer -= Time.deltaTime;
            if (item.timer > 0f) continue;

            CompletePendingPopup(item);
            pending.RemoveAt(i);
        }
    }

    private void CompletePendingPopup(Pending item)
    {
        if (item == null || item.points <= 0) return;

        if (item.box != null)
            done.Add(item.box);

        AddPoints(item.points, ScoreCategory.ClosePass);
        string vehicleName = item.box != null ? item.box.name : "traffic vehicle";
        string popupMessage = string.Format(closePassPopupFormat, item.points);
        if (logZoneHits)
            Debug.Log($"ScoreManager: showing close-pass popup '{popupMessage}' for '{vehicleName}'.", this);
        SpawnScreenPopup(popupMessage, closePassPopupPosition);
    }

    public void AddPoints(int points, ScoreCategory category = ScoreCategory.ClosePass)
    {
        if (points <= 0) return;

        categoryPoints[(int)category] += points;
        Score += points;
        RefreshText();
        ScoreChanged?.Invoke(Score);
    }

    private Pending FindPending(BoxCollider box)
    {
        for (int i = 0; i < pending.Count; i++)
            if (pending[i].box == box) return pending[i];
        return null;
    }

    private void RemovePending(BoxCollider box)
    {
        for (int i = pending.Count - 1; i >= 0; i--)
        {
            if (pending[i].box == box)
                pending.RemoveAt(i);
        }
    }

    private bool HasZone(BoxCollider box)
    {
        for (int i = 0; i < allZones.Count; i++)
            if (allZones[i] != null && allZones[i].box == box) return true;
        return false;
    }

    /// <summary>True when a collider is registered as a close-pass scoring zone.</summary>
    public bool IsScoreZoneCollider(BoxCollider box)
    {
        return box != null && HasZone(box);
    }

    private void PruneInactiveZones()
    {
        // Keep configured zones in the list when temporarily inactive; they can become active again.
        // Invalid references are removed so a destroyed zone cannot break the scoring loop.
        for (int i = allZones.Count - 1; i >= 0; i--)
        {
            if (allZones[i] == null || allZones[i].box == null)
                allZones.RemoveAt(i);
        }
    }

    private static bool IsUsableBox(BoxCollider box)
    {
        return box != null && box.enabled && box.gameObject.activeInHierarchy;
    }

    private void ResolvePopupReferences()
    {
        if (popupCamera == null)
        {
            popupCamera = Camera.main;
            if (popupCamera == null)
            {
                CameraFollow follow = FindAnyObjectByType<CameraFollow>();
                if (follow != null) popupCamera = follow.GetComponent<Camera>();
            }
            if (popupCamera == null) popupCamera = FindAnyObjectByType<Camera>();
        }

        if (popupParent == null)
        {
            Canvas canvas = FindAnyObjectByType<Canvas>();
            if (canvas != null) popupParent = canvas.GetComponent<RectTransform>();
        }
    }

    private bool CanSpawnPopup()
    {
        ResolvePopupReferences();

        if (popupPrefab != null && popupParent != null)
            return true;

        if (logPopupSetupWarnings && !popupSetupWarningLogged)
        {
            string missing = popupPrefab == null ? "Popup Prefab" : "Popup Parent";
            Debug.LogWarning($"ScoreManager: cannot show popup because {missing} is not assigned. " +
                             "Assign a ScorePopup prefab and a RectTransform under your gameplay Canvas.", this);
            popupSetupWarningLogged = true;
        }

        return false;
    }

    private ScorePopup CreatePopupInstance()
    {
        ScorePopup popup = Instantiate(popupPrefab, popupParent);
        // Also supports a prefab that was accidentally saved inactive.
        popup.gameObject.SetActive(true);
        ((RectTransform)popup.transform).SetAsLastSibling();
        return popup;
    }

    private void SpawnScreenPopup(string message, Vector2 normalizedPosition)
    {
        if (!CanSpawnPopup()) return;

        ScorePopup popup = CreatePopupInstance();
        popup.PlayAtNormalizedPosition(message, popupParent, normalizedPosition);
    }

    private void SpawnPopup(string message, Transform anchor, Vector3 local)
    {
        if (!CanSpawnPopup() || anchor == null)
            return;

        ScorePopup popup = CreatePopupInstance();
        if (popupCamera != null)
        {
            popup.Play(message, anchor, local, popupCamera, popupParent);
        }
        else
        {
            // A world camera is unavailable, but the notification should still be visible.
            popup.PlayAtNormalizedPosition(message, popupParent, new Vector2(0.5f, 0.62f));
        }
    }

    private void RefreshText()
    {
        if (scoreText != null)
            scoreText.text = string.Format(scoreFormat, Score);
    }
}
