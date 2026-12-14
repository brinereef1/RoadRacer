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
        public bool countsTowardStreak = true;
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
    [Min(1f)] [SerializeField] private float distanceInterval = 50f;
    [SerializeField] private int distancePoints = 5;

    [Header("Oncoming Traffic")]
    [Min(1f)] [SerializeField] private float oncomingClosePassMultiplier = 2f;

    [Header("Clean-Pass Streak")]
    [Min(0f)] [SerializeField] private float streakWindowSeconds = 4f;

    [Header("Tagged Zones (child BoxColliders under the car)")]
    [SerializeField] private BoxCollider lowScoreZoneCollider;
    [SerializeField] private string lowScoreTag = "LowScore";
    [SerializeField] private int lowScorePoints = 100;
    [SerializeField] private BoxCollider highScoreZoneCollider;
    [SerializeField] private string highScoreTag = "HighScore";
    [SerializeField] private int highScorePoints = 200;
    [Header("Extra Zones (optional)")]
    [SerializeField] private ScoreZone[] zones = new ScoreZone[0];
    [SerializeField] private bool logZoneSetup = true;

    [Header("Score Text")]
    [SerializeField] private TMP_Text scoreText;
    [SerializeField] private string scoreFormat = "Score: {0}";

    [Header("Popup")]
    [SerializeField] private ScorePopup popupPrefab;
    [SerializeField] private RectTransform popupParent;
    [SerializeField] private string closePassPopupFormat = "CLOSE BY +{0}";
    [Min(0f)] [SerializeField] private float comboWindow = 0.3f;
    [SerializeField] private Vector2 closePassPopupPosition = new Vector2(0.5f, 0.58f);
    [SerializeField] private bool logPopupSetupWarnings = true;

    [Header("Pooled Traffic Safety")]
    [Min(1f)] [SerializeField] private float pooledReuseDistance = 40f;
    [Min(1f)] [SerializeField] private float trafficStateMemorySeconds = 30f;

    private static readonly System.Predicate<BoxCollider> Gone =
        b => b == null || !b.gameObject.activeInHierarchy;
    private static readonly System.Predicate<Pending> PendingGone = p => p.box == null;

    private readonly List<TrafficSpawner.TrafficBox> boxes = new List<TrafficSpawner.TrafficBox>();
    private readonly List<ScoreZone> allZones = new List<ScoreZone>();
    private readonly List<Pending> pending = new List<Pending>();
    private readonly HashSet<BoxCollider> done = new HashSet<BoxCollider>();
    private readonly HashSet<BoxCollider> highPasses = new HashSet<BoxCollider>();
    private CameraFollow shotCamera;
    private BoxCollider playerBody;
    private readonly Dictionary<BoxCollider, TrafficObservation> trafficObservations =
        new Dictionary<BoxCollider, TrafficObservation>();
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
    private int bankedPoints;
    private int streakMultiplier;
    private float lastCleanPassTime;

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
        shotCamera = FindAnyObjectByType<CameraFollow>();
        if (car != null) playerBody = car.GetComponent<BoxCollider>();

        RefreshZones();
        RefreshText();
    }

    public void RefreshZones()
    {
        if (car == null) car = FindAnyObjectByType<CarController>();
        allZones.Clear();
        previousZoneRects.Clear();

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
        if (highPasses.Count > 0) highPasses.RemoveWhere(Gone);
        pending.RemoveAll(PendingGone);
        PruneInactiveZones();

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
                    ResolvePendingForBox(box);
                    done.Remove(box);
                    highPasses.Remove(box);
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
            bool high = zone.box == highScoreZoneCollider || zone.box.gameObject.tag == highScoreTag ||
                        zone.box.gameObject.name == "HighScore";
            CollisionHandler.Rect2 previousZoneRect = previousZoneRects.TryGetValue(zone.box, out var oldZoneRect)
                ? oldZoneRect
                : zoneRect;

            for (int k = 0; k < boxes.Count; k++)
            {
                BoxCollider trafficBox = boxes[k].box;
                if (!IsUsableBox(trafficBox)) continue;
                bool scored = done.Contains(trafficBox);
                if (scored && (!high || highPasses.Contains(trafficBox))) continue;

                CollisionHandler.Rect2 trafficRect = CollisionHandler.GetRect(trafficBox);
                CollisionHandler.Rect2 previousTrafficRect = previousTrafficRects.TryGetValue(trafficBox, out var oldTrafficRect)
                    ? oldTrafficRect
                    : trafficRect;

                if (!RectsOverlap(zoneRect, trafficRect) &&
                    !SweptRectsOverlap(previousZoneRect, zoneRect, previousTrafficRect, trafficRect))
                    continue;

                if (high && highPasses.Add(trafficBox) && shotCamera != null)
                    shotCamera.PlayTrafficShot(playerBody, trafficBox, CameraFollow.ShotType.Pass, boxes[k].oncoming);
                if (scored) continue;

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
                    existing.points = zonePoints;
                }
            }
        }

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
            if (t1 > t2)
            {
                float swap = t1;
                t1 = t2;
                t2 = swap;
            }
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
            if (t1 > t2)
            {
                float swap = t1;
                t1 = t2;
                t2 = swap;
            }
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

        int multiplier = 1;
        if (item.countsTowardStreak)
        {
            streakMultiplier = Time.time - lastCleanPassTime <= streakWindowSeconds
                ? streakMultiplier + 1
                : 1;
            lastCleanPassTime = Time.time;
            multiplier = streakMultiplier;
        }

        int points = item.points * multiplier;
        AddPoints(points, ScoreCategory.ClosePass);
        string popupMessage = string.Format(closePassPopupFormat, points);
        if (multiplier > 1) popupMessage += $"  {multiplier}×";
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

    public void CancelPendingClosePass(BoxCollider box)
    {
        for (int i = pending.Count - 1; i >= 0; i--)
        {
            if (pending[i].box == box)
                pending.RemoveAt(i);
        }
    }

    public void OnTrafficContact(BoxCollider box)
    {
        streakMultiplier = 0;
        CancelPendingClosePass(box);
        done.Add(box);
        highPasses.Add(box);

        // Earlier passes still pay out, but cannot restart the chain after a hit.
        foreach (Pending pass in pending)
            pass.countsTowardStreak = false;
    }

    private bool HasZone(BoxCollider box)
    {
        for (int i = 0; i < allZones.Count; i++)
            if (allZones[i] != null && allZones[i].box == box) return true;
        return false;
    }

    public bool IsScoreZoneCollider(BoxCollider box)
    {
        return box != null && HasZone(box);
    }

    private void PruneInactiveZones()
    {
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
            popup.PlayAtNormalizedPosition(message, popupParent, new Vector2(0.5f, 0.62f));
        }
    }

    private void RefreshText()
    {
        if (scoreText != null)
            scoreText.text = string.Format(scoreFormat, Score);
    }

    public void BankUnclaimedPoints()
    {
        int gained = Score - bankedPoints;
        if (gained <= 0) return;

        bankedPoints = Score;
        CoinWallet.Add(gained);
    }
}
