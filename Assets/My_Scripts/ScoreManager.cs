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
    [SerializeField] private ScoreZone[] zones = new ScoreZone[0];

    [Header("Score Text")]
    [SerializeField] private TMP_Text scoreText;
    [SerializeField] private string scoreFormat = "Score: {0}";

    [Header("Popup")]
    [SerializeField] private ScorePopup popupPrefab;
    [SerializeField] private RectTransform popupParent;
    [SerializeField] private string popupFormat = "+{0}";
    [SerializeField] private float popupHeightOffset = 0.3f;
    [Min(0f)] [SerializeField] private float comboWindow = 0.3f;

    private class Pending
    {
        public BoxCollider box;
        public int points;
        public Transform anchor;
        public Vector3 local;
        public float timer;
    }

    private static readonly System.Predicate<BoxCollider> Gone = b => b == null || !b.gameObject.activeInHierarchy;
    private static readonly System.Predicate<Pending> PendingGone = p => p.box == null || !p.box.gameObject.activeInHierarchy;

    private readonly List<TrafficSpawner.TrafficBox> boxes = new List<TrafficSpawner.TrafficBox>();
    private readonly List<ScoreZone> allZones = new List<ScoreZone>();
    private readonly List<Pending> pending = new List<Pending>();
    private readonly HashSet<BoxCollider> done = new HashSet<BoxCollider>();
    private readonly HashSet<BoxCollider> aheadOfCar = new HashSet<BoxCollider>();
    private readonly int[] categoryPoints = new int[System.Enum.GetValues(typeof(ScoreCategory)).Length];
    private float throttleTimer;
    private float lastCarZ;
    private float distanceTravelled;
    private float distanceAccumulator;
    private bool distanceStarted;

    public int Score { get; private set; }
    public float DistanceTravelled => distanceTravelled;

    public int GetPoints(ScoreCategory category)
    {
        return categoryPoints[(int)category];
    }

    public event System.Action<int> ScoreChanged;

    private void Start()
    {
        if (car == null) car = FindAnyObjectByType<CarController>();
        if (traffic == null) traffic = FindAnyObjectByType<TrafficSpawner>();
        if (popupCamera == null) popupCamera = Camera.main;

        for (int i = 0; i < zones.Length; i++)
            if (zones[i].box != null) allZones.Add(zones[i]);

        if (car != null)
        {
            foreach (BoxCollider b in car.GetComponentsInChildren<BoxCollider>())
            {
                if (HasZone(b)) continue;

                string tag = b.gameObject.tag;
                if (tag == lowScoreTag)
                    allZones.Add(new ScoreZone { label = b.name, box = b, points = lowScorePoints });
                else if (tag == highScoreTag)
                    allZones.Add(new ScoreZone { label = b.name, box = b, points = highScorePoints });
            }
        }

        RefreshText();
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

            if (boosting) AddPoints(throttlePoints * nitrousMultiplier, ScoreCategory.Nitro);
            else AddPoints(throttlePoints, ScoreCategory.Speed);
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

    // A traffic vehicle counts as overtaken once it was ahead of the car and is now behind it.
    private void UpdateOvertakes()
    {
        if (aheadOfCar.Count > 0) aheadOfCar.RemoveWhere(Gone);

        float carZ = car.transform.position.z;

        for (int i = 0; i < boxes.Count; i++)
        {
            if (boxes[i].oncoming) continue; // oncoming cars drive past you, they are not overtaken

            BoxCollider b = boxes[i].box;
            if (b == null) continue;

            float z = b.transform.TransformPoint(b.center).z;

            if (z > carZ + overtakeMargin)
                aheadOfCar.Add(b);
            else if (z < carZ - overtakeMargin && aheadOfCar.Remove(b))
                AddPoints(overtakePoints, ScoreCategory.Overtake);
        }
    }

    private void LateUpdate()
    {
        if (car == null || traffic == null || car.IsCrashed) return;

        traffic.GetTrafficBoxes(boxes);
        if (done.Count > 0) done.RemoveWhere(Gone);
        pending.RemoveAll(PendingGone);
        UpdateOvertakes();

        for (int i = 0; i < allZones.Count; i++)
        {
            ScoreZone zone = allZones[i];
            CollisionHandler.Rect2 a = CollisionHandler.GetRect(zone.box);

            for (int k = 0; k < boxes.Count; k++)
            {
                BoxCollider other = boxes[k].box;
                if (done.Contains(other)) continue;

                CollisionHandler.Rect2 b = CollisionHandler.GetRect(other);
                float x0 = Mathf.Max(a.cx - a.hx, b.cx - b.hx);
                float x1 = Mathf.Min(a.cx + a.hx, b.cx + b.hx);
                float z0 = Mathf.Max(a.cz - a.hz, b.cz - b.hz);
                float z1 = Mathf.Min(a.cz + a.hz, b.cz + b.hz);
                if (x1 <= x0 || z1 <= z0) continue;

                float top = Mathf.Max(TopY(zone.box), TopY(other)) + popupHeightOffset;
                Vector3 local = zone.box.transform.InverseTransformPoint(new Vector3((x0 + x1) * 0.5f, top, (z0 + z1) * 0.5f));

                int zonePoints = boxes[k].oncoming
                    ? Mathf.RoundToInt(zone.points * oncomingClosePassMultiplier)
                    : zone.points;

                Pending p = FindPending(other);
                if (p == null)
                {
                    pending.Add(new Pending { box = other, points = zonePoints, anchor = zone.box.transform, local = local, timer = comboWindow });
                }
                else if (zonePoints > p.points)
                {
                    p.points = zonePoints;
                    p.anchor = zone.box.transform;
                    p.local = local;
                }
            }
        }

        for (int i = pending.Count - 1; i >= 0; i--)
        {
            Pending p = pending[i];
            p.timer -= Time.deltaTime;
            if (p.timer > 0f) continue;

            done.Add(p.box);
            AddPoints(p.points, ScoreCategory.ClosePass);
            SpawnPopup(p.points, p.anchor, p.local);
            pending.RemoveAt(i);
        }
    }

    public void AddPoints(int points, ScoreCategory category = ScoreCategory.ClosePass)
    {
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

    private bool HasZone(BoxCollider b)
    {
        for (int i = 0; i < allZones.Count; i++)
            if (allZones[i].box == b) return true;
        return false;
    }

    private static float TopY(BoxCollider b)
    {
        Transform t = b.transform;
        return t.TransformPoint(b.center).y + b.size.y * 0.5f * Mathf.Abs(t.lossyScale.y);
    }

    private void SpawnPopup(int points, Transform anchor, Vector3 local)
    {
        if (popupPrefab == null || popupParent == null || popupCamera == null) return;

        ScorePopup popup = Instantiate(popupPrefab, popupParent);
        popup.Play(string.Format(popupFormat, points), anchor, local, popupCamera, popupParent);
    }

    private void RefreshText()
    {
        if (scoreText != null) scoreText.text = string.Format(scoreFormat, Score);
    }
}