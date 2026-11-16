using System.Collections.Generic;
using TMPro;
using UnityEngine;

public enum ScoreCategory
{
    Speed,
    Nitro,
    ClosePass,
    Distance,
    Overtake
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
        public Transform anchor;
        public Vector3 local;
        public float timer;
    }

    private struct TrafficObservation
    {
        public float z;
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

    [Header("Overtake Score")]
    [Tooltip("Points for fully passing a traffic vehicle that was ahead of you.")]
    [SerializeField] private int overtakePoints = 50;
    [Tooltip("How far (meters) a vehicle must be ahead / behind the car's position to count as ahead / passed.")]
    [Min(0f)] [SerializeField] private float overtakeMargin = 1f;

    [Header("Tagged Zones (BoxColliders under the car)")]
    [SerializeField] private string lowScoreTag = "LowScore";
    [SerializeField] private int lowScorePoints = 100;
    [SerializeField] private string highScoreTag = "HighScore";
    [SerializeField] private int highScorePoints = 200;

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
    [Tooltip("Text used for normal close-pass popups.")]
    [SerializeField] private string popupFormat = "+{0}";
    [Tooltip("Text shown when the player passes a same-direction traffic vehicle.")]
    [SerializeField] private string overtakePopupFormat = "OVERTAKE +{0}";
    [SerializeField] private float popupHeightOffset = 0.3f;
    [Min(0f)] [SerializeField] private float comboWindow = 0.3f;
    [SerializeField] private bool showOvertakePopups = true;

    [Header("Pooled Traffic Safety")]
    [Tooltip("A pooled traffic collider that jumps farther than this is treated as a newly spawned vehicle, so its previous close-pass/overtake state is cleared.")]
    [Min(1f)] [SerializeField] private float pooledReuseDistance = 40f;
    [Tooltip("How long a pooled collider's previous position is remembered for reuse detection.")]
    [Min(1f)] [SerializeField] private float trafficStateMemorySeconds = 30f;

    private static readonly System.Predicate<BoxCollider> Gone =
        b => b == null || !b.gameObject.activeInHierarchy;
    private static readonly System.Predicate<Pending> PendingGone =
        p => p.box == null || !p.box.gameObject.activeInHierarchy;

    private readonly List<TrafficSpawner.TrafficBox> boxes = new List<TrafficSpawner.TrafficBox>();
    private readonly List<ScoreZone> allZones = new List<ScoreZone>();
    private readonly List<Pending> pending = new List<Pending>();
    private readonly HashSet<BoxCollider> done = new HashSet<BoxCollider>();
    private readonly HashSet<BoxCollider> aheadOfCar = new HashSet<BoxCollider>();
    private readonly Dictionary<BoxCollider, TrafficObservation> trafficObservations =
        new Dictionary<BoxCollider, TrafficObservation>();
    private readonly int[] categoryPoints = new int[System.Enum.GetValues(typeof(ScoreCategory)).Length];

    private float throttleTimer;
    private float lastCarZ;
    private float distanceTravelled;
    private float distanceAccumulator;
    private bool distanceStarted;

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
        if (popupCamera == null) popupCamera = Camera.main;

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
                if (tag == lowScoreTag)
                    AddZone(new ScoreZone { label = box.name, box = box, points = lowScorePoints });
                else if (tag == highScoreTag)
                    AddZone(new ScoreZone { label = box.name, box = box, points = highScorePoints });
            }
        }

        if (logZoneSetup)
        {
            Debug.Log($"ScoreManager: {allZones.Count} close-pass zone(s) registered. " +
                      "Check the Extra Zones array and LowScore/HighScore tags if this is zero.", this);
        }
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

        UpdateOvertakes();
        UpdateClosePassZones();
        ResolvePendingPopups();
    }

    private void HandlePooledTrafficReuse()
    {
        for (int i = 0; i < boxes.Count; i++)
        {
            BoxCollider box = boxes[i].box;
            if (!IsUsableBox(box)) continue;

            float currentZ = box.transform.TransformPoint(box.center).z;
            if (trafficObservations.TryGetValue(box, out TrafficObservation previous))
            {
                bool remembered = Time.time - previous.lastSeenTime <= trafficStateMemorySeconds;
                bool teleported = remembered && Mathf.Abs(currentZ - previous.z) >= pooledReuseDistance;

                if (teleported)
                {
                    done.Remove(box);
                    aheadOfCar.Remove(box);
                    RemovePending(box);
                }
            }

            trafficObservations[box] = new TrafficObservation
            {
                z = currentZ,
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

    // A traffic vehicle counts as overtaken once it was ahead of the car and is now behind it.
    // Oncoming vehicles are intentionally excluded.
    private void UpdateOvertakes()
    {
        if (aheadOfCar.Count > 0) aheadOfCar.RemoveWhere(Gone);

        float carZ = car.transform.position.z;
        for (int i = 0; i < boxes.Count; i++)
        {
            if (boxes[i].oncoming) continue;

            BoxCollider box = boxes[i].box;
            if (!IsUsableBox(box)) continue;

            float trafficZ = box.transform.TransformPoint(box.center).z;
            if (trafficZ > carZ + overtakeMargin)
            {
                aheadOfCar.Add(box);
            }
            else if (trafficZ < carZ - overtakeMargin && aheadOfCar.Remove(box))
            {
                AddPoints(overtakePoints, ScoreCategory.Overtake);

                if (showOvertakePopups)
                {
                    Vector3 center = box.transform.TransformPoint(box.center);
                    Vector3 popupWorld = new Vector3(center.x, TopY(box) + popupHeightOffset, center.z);
                    Vector3 popupLocal = box.transform.InverseTransformPoint(popupWorld);
                    SpawnPopup(string.Format(overtakePopupFormat, overtakePoints), box.transform, popupLocal);
                }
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

            for (int k = 0; k < boxes.Count; k++)
            {
                BoxCollider trafficBox = boxes[k].box;
                if (!IsUsableBox(trafficBox) || done.Contains(trafficBox)) continue;

                CollisionHandler.Rect2 trafficRect = CollisionHandler.GetRect(trafficBox);
                float x0 = Mathf.Max(zoneRect.cx - zoneRect.hx, trafficRect.cx - trafficRect.hx);
                float x1 = Mathf.Min(zoneRect.cx + zoneRect.hx, trafficRect.cx + trafficRect.hx);
                float z0 = Mathf.Max(zoneRect.cz - zoneRect.hz, trafficRect.cz - trafficRect.hz);
                float z1 = Mathf.Min(zoneRect.cz + zoneRect.hz, trafficRect.cz + trafficRect.hz);
                if (x1 <= x0 || z1 <= z0) continue;

                float top = Mathf.Max(TopY(zone.box), TopY(trafficBox)) + popupHeightOffset;
                Vector3 world = new Vector3((x0 + x1) * 0.5f, top, (z0 + z1) * 0.5f);
                Vector3 local = zone.box.transform.InverseTransformPoint(world);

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
                        anchor = zone.box.transform,
                        local = local,
                        timer = comboWindow
                    });
                }
                else if (zonePoints > existing.points)
                {
                    // If several extra zones overlap the same traffic vehicle, keep only the best reward.
                    existing.points = zonePoints;
                    existing.anchor = zone.box.transform;
                    existing.local = local;
                }
            }
        }
    }

    private void ResolvePendingPopups()
    {
        for (int i = pending.Count - 1; i >= 0; i--)
        {
            Pending item = pending[i];
            if (item.box == null || !item.box.gameObject.activeInHierarchy)
            {
                pending.RemoveAt(i);
                continue;
            }

            item.timer -= Time.deltaTime;
            if (item.timer > 0f) continue;

            done.Add(item.box);
            AddPoints(item.points, ScoreCategory.ClosePass);
            SpawnPopup(string.Format(popupFormat, item.points), item.anchor, item.local);
            pending.RemoveAt(i);
        }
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

    private static float TopY(BoxCollider box)
    {
        Transform t = box.transform;
        return t.TransformPoint(box.center).y + box.size.y * 0.5f * Mathf.Abs(t.lossyScale.y);
    }

    private void SpawnPopup(string message, Transform anchor, Vector3 local)
    {
        if (popupPrefab == null || popupParent == null || popupCamera == null || anchor == null)
            return;

        ScorePopup popup = Instantiate(popupPrefab, popupParent);
        popup.Play(message, anchor, local, popupCamera, popupParent);
    }

    private void RefreshText()
    {
        if (scoreText != null)
            scoreText.text = string.Format(scoreFormat, Score);
    }
}
