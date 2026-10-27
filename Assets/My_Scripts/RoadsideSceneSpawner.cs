using System.Collections.Generic;
using UnityEngine;

public enum RoadSide { Left, Right, Either }

public class SceneSetInstance : MonoBehaviour
{
    private Transform[] kids;
    private Vector3[] localPos;
    private Quaternion[] localRot;

    private void Awake()
    {
        int n = transform.childCount;
        kids = new Transform[n];
        localPos = new Vector3[n];
        localRot = new Quaternion[n];
        for (int i = 0; i < n; i++)
        {
            kids[i] = transform.GetChild(i);
            localPos[i] = kids[i].localPosition;
            localRot[i] = kids[i].localRotation;
        }
    }

    public void ResetKids()
    {
        for (int i = 0; i < kids.Length; i++)
            kids[i].SetLocalPositionAndRotation(localPos[i], localRot[i]);
    }

    public Transform[] Kids => kids;
}

[System.Serializable]
public class SceneSet
{
    public string name = "New Set";
    public GameObject prefab;
    [Min(0f)] public float weight = 1f;
    public RoadSide side = RoadSide.Either;

    [Tooltip("Distance of the pivot from the road centre (min/max).")]
    public Vector2 xDistance = new Vector2(16f, 22f);

    [Tooltip("Length along Z this set occupies. Prefab pivot should be at its centre.")]
    [Min(1f)] public float footprintZ = 30f;

    [Tooltip("Empty stretch (filled with fillers) after this set, min/max.")]
    public Vector2 gapAfter = new Vector2(25f, 60f);

    [Tooltip("Landmarks that must appear before this one can repeat.")]
    [Min(0)] public int cooldown = 2;

    [Tooltip("Rotate so the prefab's local +Z faces the road.")]
    public bool faceRoad = true;
    public float yawOffset = 0f;

    [Tooltip("Raycast every direct child onto the ground separately.")]
    public bool snapChildren = true;

    [Tooltip("ON: snap to the ground mesh, tilt to the slope; Surface Offset is added on top.\n" +
            "OFF: no snapping; Surface Offset is the prefab's world Y.")]
    public bool alignToSlope = false;

    [Tooltip("ON (align): extra height above the surface.  OFF: world Y of the prefab.")]
    public float surfaceOffset = 0f;

    [Tooltip("Tree: picked more often and spaced randomly closer together (see the Trees settings).")]
    public bool isTree = false;

    [Header("Flat Ground")]
    public bool requireFlat = true;

    [Tooltip("Size across the road (X). Together with Footprint Z this is the area that must be flat.")]
    [Min(1f)] public float footprintWidth = 20f;

    [Tooltip("Half-size (m) of the ground this prefab occupies. Other roadside scenery is kept at least Filler Padding away. Used by fillers; landmarks use their footprint.")]
    [Min(0f)] public float radius = 1.5f;

    [Tooltip("LANDMARKS: spawn exactly once per ground prefab, somewhere in the middle of it.")]
    public bool placeOnce = false;
}

[System.Serializable]
public class RoadsideLine
{
    public string name = "Power Poles";
    public GameObject prefab;

    [Tooltip("Optional. Used only for the first element of a run: the start of the line and after any gap (e.g. the bridge). Same settings as the main prefab.")]
    public GameObject startPrefab;

    public bool left = true;
    public bool right = true;
    [Tooltip("Distance from road centre.")]
    public float xDistance = 11f;
    public float jitterX = 0f;
    [Min(2f)] public float spacing = 30f;
    public bool faceRoad = true;
    public float yawOffset = 0f;

    [Tooltip("ON: sit on the road surface, Surface Offset added on top.\nOFF: Surface Offset is the world Y.")]
    public bool alignToSlope = true;
    public float surfaceOffset = 0f;

    [Tooltip("Space this prefab occupies. Fillers keep away from it.")]
    [Min(0.1f)] public float radius = 0.75f;

    [Tooltip("Skip slots that touch a prop/tree of the road prefab (this also starts a new run, so the Start Prefab is used next).")]
    public bool avoidObstacles = false;
}

public class RoadsideSceneSpawner : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform target;

    [Header("Road")]
    [SerializeField] private bool autoRoadCenter = true;
    [SerializeField] private float roadCenterX = 0f;

    [Header("Flat Ground Detection")]
    [SerializeField] private float maxHeightVariation = 1.5f;
    [SerializeField] private float maxSlopeDeg = 12f;
    [Range(2, 9)] [SerializeField] private int sampleGrid = 5;
    [SerializeField] private float searchAhead = 80f;
    [SerializeField] private float searchStep = 8f;
    [SerializeField] private int xTriesPerStep = 3;

    [Header("Obstacle Avoidance")]
    [Tooltip("Empty space kept between a landmark's footprint and other landmarks, fillers and road props.")]
    [Min(0f)]
    [SerializeField] private float landmarkClearance = 4f;
    [Tooltip("Empty space kept between a filler and anything else (other scenery, road props, trees).")]
    [Min(0f)]
    [SerializeField] private float fillerPadding = 1.5f;

    [Header("Bridge Exclusion")]
    [Min(0f)]
    [SerializeField] private float bridgeMargin = 5f;

    [Header("Filler Spacing")]
    [Min(0f)]
    [SerializeField] private float minimumFillerGap = 5f;
    [Min(0.1f)]
    [SerializeField] private float fillerDensity = 2.5f;

    [Header("Trees (fillers with Is Tree ticked)")]
    [Min(0f)]
    [SerializeField] private float treeWeightBoost = 3f;
    [Min(0.1f)]
    [SerializeField] private float treeDensity = 2.5f;
    [Min(0f)]
    [SerializeField] private float minimumTreeGap = 2f;
    [Range(0f, 1f)]
    [SerializeField] private float treeClusterChance = 0.25f;
    [Tooltip("Spots tried per tree; the one with the most empty space around it wins. Higher = better spacing, slower.")]
    [Range(1, 30)]
    [SerializeField] private int treeCandidates = 10;
    [Tooltip("Candidates are also spread this far forward along Z.")]
    [Min(0f)]
    [SerializeField] private float treeSearchZ = 8f;
    [Tooltip("How far (m) to look for neighbours when scoring empty space.")]
    [Min(1f)]
    [SerializeField] private float treeClearanceScan = 12f;

    [Header("Trees Around Landmarks")]
    [Tooltip("Min/max number of tree fillers placed around each landmark.")]
    [SerializeField] private Vector2Int treesAroundLandmark = new Vector2Int(2, 5);
    [Tooltip("Trees are placed up to this far (m) outside the landmark footprint.")]
    [Min(0f)]
    [SerializeField] private float landmarkTreeRing = 6f;
    [Tooltip("Trees around landmarks stay at least this far from the road centre.")]
    [Min(0f)]
    [SerializeField] private float treeRoadClearance = 12f;

    [Header("Place Once Landmarks")]
    [Tooltip("Where in the ground segment (0 = start, 1 = end) a Place Once landmark may be put.")]
    [SerializeField] private Vector2 onceMiddleRange = new Vector2(0.35f, 0.65f);
    [Min(1)]
    [SerializeField] private int onceAttempts = 8;

    [SerializeField] private RoadSpawner roadSpawner;

    [Header("Tunnel Exclusion (landmarks only)")]
    [Tooltip("Extra empty distance before and after the tunnel where landmarks are not placed.")]
    [Min(0f)]
    [SerializeField] private float tunnelMargin = 0f;

    [Header("Content")]
    [SerializeField] private List<SceneSet> landmarks = new List<SceneSet>();
    [SerializeField] private List<SceneSet> fillers = new List<SceneSet>();
    [SerializeField] private List<RoadsideLine> lines = new List<RoadsideLine>();

    private struct Spawned
    {
        public GameObject go;
        public GameObject prefab;
        public int segment;
    }

    // Occupied ground rectangles, bucketed along Z so queries stay cheap.
    private enum Kind : byte { Line, Filler, Landmark }

    private struct Occupied
    {
        public float xMin, xMax, zMin, zMax;
        public int segment;
        public Kind kind;
    }

    private const float BucketSize = 20f;
    private readonly Dictionary<int, List<Occupied>> buckets = new Dictionary<int, List<Occupied>>();

    private readonly Dictionary<GameObject, Queue<GameObject>> pools = new Dictionary<GameObject, Queue<GameObject>>();
    private readonly List<Spawned> active = new List<Spawned>();
    private Transform container;

    private readonly float[] cursor = { float.NegativeInfinity, float.NegativeInfinity };
    private readonly float[] gapEnd = { float.NegativeInfinity, float.NegativeInfinity };
    private readonly List<int>[] recent = { new List<int>(), new List<int>() };
    private float[][] lineNextZ;
    private bool[][] lineRunOpen;   // true while the current run of a line is continuing
    private float warnTimer;

    private bool initialized;
    private bool initFailed;
    private int currentSegment;

    [Header("Time Slicing")]
    [Tooltip("Max milliseconds per frame spent placing scenery.")]
    [SerializeField] private float populateBudgetMs = 2f;
    [Tooltip("If the car is this close (m) to an unfilled segment, ignore the budget and finish immediately.")]
    [SerializeField] private float panicDistance = 150f;

    private class SegmentJob
    {
        public float startZ, endZ;
        public int key;
        public int stage; // 0 = lines + once-landmarks, 1 = left side, 2 = right side
    }

    private readonly Queue<SegmentJob> pending = new Queue<SegmentJob>();
    private SegmentJob job;

    private readonly List<GroundMeshPart> groundParts = new List<GroundMeshPart>();
    private readonly List<GameObject> registeredGrounds = new List<GameObject>();
    private readonly Dictionary<Mesh, GroundMeshData> meshCache = new Dictionary<Mesh, GroundMeshData>();

    private void Start()
    {
        EnsureInit();
    }

    // ---------------------------------------------------------------- public API

    public void PopulateSegment(float startZ, float endZ)
    {
        if (!EnsureInit()) return;

        pending.Enqueue(new SegmentJob
        {
            startZ = startZ,
            endZ = endZ,
            key = SegmentKey(startZ),
            stage = 0
        });
    }

    private void Update()
    {
        if (job == null && pending.Count > 0) job = pending.Dequeue();
        if (job == null) return;

        float deadline = Time.realtimeSinceStartup + populateBudgetMs * 0.001f;

        // Safety: if the car is about to reach this segment, don't spread the work out.
        if (target != null && job.startZ - target.position.z < panicDistance)
            deadline = float.MaxValue;

        currentSegment = job.key; // Place() and Register() tag objects with this

        if (job.stage == 0)
        {
            for (int s = 0; s < 2; s++)
                cursor[s] = Mathf.Max(cursor[s], job.startZ);

            FillLines(job.startZ, job.endZ);          // first, so fillers can avoid the poles
            PlaceOnceLandmarks(job.startZ, job.endZ); // reserve the middle before the regular layout
            job.stage = 1;
        }

        if (job.stage == 1 && FillSide(0, job.endZ, deadline)) job.stage = 2;
        if (job.stage == 2 && FillSide(1, job.endZ, deadline)) job = null;
    }

    public void ClearSegment(float startZ)
    {
        int key = SegmentKey(startZ);

        for (int i = active.Count - 1; i >= 0; i--)
        {
            if (active[i].segment != key) continue;

            active[i].go.SetActive(false);
            pools[active[i].prefab].Enqueue(active[i].go);
            active.RemoveAt(i);
        }

        var empty = new List<int>();
        foreach (KeyValuePair<int, List<Occupied>> kv in buckets)
        {
            kv.Value.RemoveAll(o => o.segment == key);
            if (kv.Value.Count == 0) empty.Add(kv.Key);
        }
        foreach (int k in empty) buckets.Remove(k);
    }

    private static int SegmentKey(float startZ) => Mathf.RoundToInt(startZ);

    private bool EnsureInit()
    {
        if (initialized) return true;
        if (initFailed) return false;

        CarController car = null;
        if (target == null)
        {
            car = FindAnyObjectByType<CarController>();
            if (car != null) target = car.transform;
        }
        else car = target.GetComponent<CarController>();

        if (roadSpawner == null) roadSpawner = FindAnyObjectByType<RoadSpawner>();

        if (autoRoadCenter && car != null && car.LaneCount > 0)
            roadCenterX = (car.GetLaneCenterX(0) + car.GetLaneCenterX(car.LaneCount - 1)) * 0.5f;

        container = new GameObject("RoadsideScenery").transform;
        container.SetParent(transform, false);

        lineNextZ = new float[lines.Count][];
        lineRunOpen = new bool[lines.Count][];
        for (int i = 0; i < lines.Count; i++)
        {
            lineNextZ[i] = new[] { float.NegativeInfinity, float.NegativeInfinity };
            lineRunOpen[i] = new bool[2];
        }

        initialized = true;
        return true;
    }

    // ---------------------------------------------------------------- occupancy registry

    private void Register(float cx, float cz, float halfW, float halfL, Kind kind)
    {
        var o = new Occupied
        {
            xMin = cx - halfW, xMax = cx + halfW,
            zMin = cz - halfL, zMax = cz + halfL,
            segment = currentSegment,
            kind = kind
        };

        int b0 = Mathf.FloorToInt(o.zMin / BucketSize);
        int b1 = Mathf.FloorToInt(o.zMax / BucketSize);

        for (int b = b0; b <= b1; b++)
        {
            if (!buckets.TryGetValue(b, out List<Occupied> list))
            {
                list = new List<Occupied>();
                buckets[b] = list;
            }
            list.Add(o);
        }
    }

    private bool OverlapsRegistry(float xMin, float xMax, float zMin, float zMax, bool ignoreLines)
    {
        int b0 = Mathf.FloorToInt(zMin / BucketSize);
        int b1 = Mathf.FloorToInt(zMax / BucketSize);

        for (int b = b0; b <= b1; b++)
        {
            if (!buckets.TryGetValue(b, out List<Occupied> list)) continue;

            for (int i = 0; i < list.Count; i++)
            {
                Occupied o = list[i];
                if (ignoreLines && o.kind == Kind.Line) continue;
                if (o.xMax < xMin || o.xMin > xMax || o.zMax < zMin || o.zMin > zMax) continue;
                return true;
            }
        }
        return false;
    }

    private float RegistryDistance(float x, float z, float cap)
    {
        float best = cap;
        int b0 = Mathf.FloorToInt((z - cap) / BucketSize);
        int b1 = Mathf.FloorToInt((z + cap) / BucketSize);

        for (int b = b0; b <= b1; b++)
        {
            if (!buckets.TryGetValue(b, out List<Occupied> list)) continue;

            for (int i = 0; i < list.Count; i++)
            {
                Occupied o = list[i];
                float dx = Mathf.Max(o.xMin - x, 0f, x - o.xMax);
                float dz = Mathf.Max(o.zMin - z, 0f, z - o.zMax);
                if (dx >= best || dz >= best) continue;

                float d = Mathf.Sqrt(dx * dx + dz * dz);
                if (d < best) best = d;
            }
        }
        return best;
    }

    // Distance from a point to the nearest other object (scenery or road prefab prop), capped.
    private float Clearance(float x, float z)
    {
        float d = RegistryDistance(x, z, treeClearanceScan);
        if (roadSpawner != null)
            d = Mathf.Min(d, roadSpawner.DistanceToObstacle(x, z, treeClearanceScan));
        return d;
    }

    // ---------------------------------------------------------------- layout

    private bool FillSide(int side, float endZ, float deadline)
    {
        int guard = 0;
        while (cursor[side] < endZ && guard++ < 4000)
        {
            if (Time.realtimeSinceStartup > deadline) return false; // out of time, resume next frame

            if (cursor[side] < gapEnd[side])
            {
                float remaining = gapEnd[side] - cursor[side];

                SceneSet f = PickWeightedFitting(fillers, side, remaining);

                if (f == null)
                {
                    cursor[side] = gapEnd[side];
                    continue;
                }

                float z = cursor[side] + f.footprintZ * 0.5f;

                if (z > endZ) { cursor[side] = endZ; break; }

                // Nothing roadside inside the bridge zone: jump past it.
                if (roadSpawner != null &&
                    roadSpawner.OverlapsBridge(z - f.footprintZ * 0.5f - bridgeMargin,
                                               z + f.footprintZ * 0.5f + bridgeMargin,
                                               out float bridgeEnd))
                {
                    cursor[side] = Mathf.Max(cursor[side] + 1f, bridgeEnd + bridgeMargin);
                    continue;
                }

                if (!TryPlaceFiller(f, side, z, endZ))
                {
                    // Blocked or no ground: nudge forward and try again.
                    cursor[side] += Mathf.Max(2f, f.footprintZ * 0.5f);
                    continue;
                }

                float density = Mathf.Max(0.1f, fillerDensity);
                float minG = Mathf.Min(f.gapAfter.x, f.gapAfter.y) / density;
                float maxG = Mathf.Max(f.gapAfter.x, f.gapAfter.y) / density;
                float floorGap = minimumFillerGap;

                if (f.isTree)
                {
                    float td = Mathf.Max(0.1f, treeDensity);
                    minG /= td;
                    maxG /= td;
                    floorGap = minimumTreeGap;

                    if (Random.value < treeClusterChance)
                    {
                        minG *= 0.3f;
                        maxG *= 0.5f;
                    }
                }

                minG = Mathf.Max(floorGap, minG);
                maxG = Mathf.Max(minG, maxG);

                cursor[side] += f.footprintZ + Random.Range(minG, maxG);
            }
            else
            {
                int index = PickIndex(landmarks, side);
                if (index < 0) { cursor[side] += 20f; continue; }

                SceneSet s = landmarks[index];

                FlatResult res = FindFlatSpot(s, side, cursor[side], out float x, out float z);

                if (res == FlatResult.NotReady)
                {
                    cursor[side] += searchStep;
                    continue;
                }

                if (res == FlatResult.None)
                {
                    gapEnd[side] = cursor[side] + searchAhead;
                    continue;
                }

                if (z + s.footprintZ * 0.5f > endZ) { cursor[side] = endZ; break; }

                if (!SpawnLandmark(s, side, x, z))
                {
                    cursor[side] += 20f;
                    continue;
                }

                recent[side].Add(index);
                if (recent[side].Count > 16) recent[side].RemoveAt(0);

                cursor[side] = z + s.footprintZ * 0.5f;
                gapEnd[side] = cursor[side] + Random.Range(s.gapAfter.x, s.gapAfter.y);
            }
        }
        return true;
    }

    // ---------------------------------------------------------------- lines

    private void FillLines(float startZ, float endZ)
    {
        for (int i = 0; i < lines.Count; i++)
        {
            RoadsideLine line = lines[i];
            if (line.prefab == null) continue;

            float first = Mathf.Ceil(startZ / line.spacing) * line.spacing;

            for (int side = 0; side < 2; side++)
            {
                if (side == 0 && !line.left) continue;
                if (side == 1 && !line.right) continue;

                if (lineNextZ[i][side] < first)
                {
                    lineNextZ[i][side] = first;
                    lineRunOpen[i][side] = false;
                }

                while (lineNextZ[i][side] < endZ)
                {
                    float z = lineNextZ[i][side];
                    lineNextZ[i][side] += line.spacing;

                    // Bridge zone: nothing spawns, and the run restarts after it.
                    if (roadSpawner != null &&
                        roadSpawner.OverlapsBridge(z - bridgeMargin, z + bridgeMargin, out _))
                    {
                        lineRunOpen[i][side] = false;
                        continue;
                    }

                    float dir = side == 0 ? -1f : 1f;
                    float x = roadCenterX + dir * (line.xDistance + Random.Range(-line.jitterX, line.jitterX));
                    float yaw = line.faceRoad ? FaceRoadYaw(side) + line.yawOffset : line.yawOffset;
                    float r = Mathf.Max(0.1f, line.radius);

                    if (line.avoidObstacles && roadSpawner != null &&
                        roadSpawner.OverlapsObstacle(x - r, x + r, z - r, z + r))
                    {
                        lineRunOpen[i][side] = false;
                        continue;
                    }

                    // First element of a run uses the start prefab (if any).
                    GameObject prefab = (!lineRunOpen[i][side] && line.startPrefab != null)
                        ? line.startPrefab
                        : line.prefab;

                    if (SpawnOnRoad(prefab, x, z, yaw, line.surfaceOffset, line.alignToSlope))
                    {
                        Register(x, z, r, r, Kind.Line);
                        lineRunOpen[i][side] = true;
                    }
                    else
                    {
                        lineRunOpen[i][side] = false;
                    }
                }
            }
        }
    }

    // Lines: ON = road surface height + offset, OFF = offset is the world Y.
    private bool SpawnOnRoad(GameObject prefab, float x, float z, float yaw, float surfaceOffset, bool align)
    {
        Quaternion rot = Quaternion.Euler(0f, yaw, 0f);

        if (!align)
        {
            Place(prefab, new Vector3(x, surfaceOffset, z), rot, false, 0f);
            return true;
        }

        if (roadSpawner != null && roadSpawner.TrySurfaceY(x, out float y))
        {
            Place(prefab, new Vector3(x, y + surfaceOffset, z), rot, false, 0f);
            return true;
        }

        return Spawn(prefab, x, z, yaw, surfaceOffset, true, false);
    }

    // ---------------------------------------------------------------- fillers

    private bool TryPlaceFiller(SceneSet f, int side, float z, float endZ)
    {
        float dir = side == 0 ? -1f : 1f;
        int tries = f.isTree ? Mathf.Max(1, treeCandidates) : 4;

        bool found = false;
        float bestScore = float.NegativeInfinity;
        float bx = 0f, bz = 0f;

        for (int t = 0; t < tries; t++)
        {
            float x = roadCenterX + dir * Random.Range(f.xDistance.x, f.xDistance.y);
            float cz = f.isTree ? z + Random.Range(0f, treeSearchZ) : z;
            if (cz > endZ) continue;

            if (!FillerFree(f, x, cz)) continue;
            if (!SampleGround(x, cz, out _, out _)) continue;

            // Trees: keep the candidate with the most empty space around it.
            float score = f.isTree ? Clearance(x, cz) : 0f;
            if (!found || score > bestScore)
            {
                found = true;
                bestScore = score;
                bx = x;
                bz = cz;
            }

            if (!f.isTree) break;
        }

        return found && CommitFiller(f, side, bx, bz);
    }

    private bool TryPlaceFillerAt(SceneSet f, int side, float x, float z)
    {
        return FillerFree(f, x, z) && CommitFiller(f, side, x, z);
    }

    private bool FillerFree(SceneSet f, float x, float z)
    {
        float r = Mathf.Max(0.1f, f.radius) + fillerPadding;

        if (roadSpawner != null)
        {
            if (roadSpawner.OverlapsBridge(z - r - bridgeMargin, z + r + bridgeMargin, out _)) return false;
            if (roadSpawner.OverlapsObstacle(x - r, x + r, z - r, z + r)) return false;
        }

        return !OverlapsRegistry(x - r, x + r, z - r, z + r, false);
    }

    private bool CommitFiller(SceneSet f, int side, float x, float z)
    {
        float yaw = (f.faceRoad ? FaceRoadYaw(side) : Random.Range(0f, 360f)) + f.yawOffset;

        if (!Spawn(f.prefab, x, z, yaw, f.surfaceOffset, f.alignToSlope, f.snapChildren))
            return false;

        float r = Mathf.Max(0.1f, f.radius);
        Register(x, z, r, r, Kind.Filler);
        return true;
    }

    private SceneSet PickTreeFiller(int side)
    {
        float total = 0f;
        foreach (SceneSet s in fillers)
            if (s.isTree && SideOk(s, side)) total += s.weight;
        if (total <= 0f) return null;

        float roll = Random.value * total;
        foreach (SceneSet s in fillers)
        {
            if (!s.isTree || !SideOk(s, side)) continue;
            roll -= s.weight;
            if (roll <= 0f) return s;
        }
        return null;
    }

    // ---------------------------------------------------------------- landmarks

    private float LandmarkYaw(SceneSet s, int side)
    {
        if (string.Equals(s.name?.Trim(), "Factory", System.StringComparison.OrdinalIgnoreCase))
            return side == 1 ? 0f : -180f;

        return (s.faceRoad ? FaceRoadYaw(side) : Random.Range(0f, 360f)) + s.yawOffset;
    }

    private bool SpawnLandmark(SceneSet s, int side, float x, float z)
    {
        if (!Spawn(s.prefab, x, z, LandmarkYaw(s, side), s.surfaceOffset, s.alignToSlope, s.snapChildren))
            return false;

        Register(x, z, s.footprintWidth * 0.5f, s.footprintZ * 0.5f, Kind.Landmark);
        SpawnTreesAround(s, side, x, z);
        return true;
    }

    private void SpawnTreesAround(SceneSet s, int side, float x, float z)
    {
        int count = Random.Range(treesAroundLandmark.x, treesAroundLandmark.y + 1);
        if (count <= 0) return;

        float halfW = s.footprintWidth * 0.5f;
        float halfL = s.footprintZ * 0.5f;
        float ring = Mathf.Max(0f, landmarkTreeRing);

        int placed = 0;
        int attempts = count * 6;

        for (int a = 0; a < attempts && placed < count; a++)
        {
            SceneSet tree = PickTreeFiller(side);
            if (tree == null) return;

            float r = Mathf.Max(0.1f, tree.radius) + fillerPadding;
            float gap = Random.Range(0f, ring);
            float sign = Random.value < 0.5f ? -1f : 1f;

            float tx, tz;
            if (Random.value < 0.5f)
            {
                // Beside the landmark.
                tx = x + sign * (halfW + r + gap);
                tz = z + Random.Range(-halfL - ring, halfL + ring);
            }
            else
            {
                // In front of / behind the landmark.
                tz = z + sign * (halfL + r + gap);
                tx = x + Random.Range(-halfW - ring, halfW + ring);
            }

            if (Mathf.Abs(tx - roadCenterX) < treeRoadClearance) continue;

            if (TryPlaceFillerAt(tree, side, tx, tz)) placed++;
        }
    }

    // One landmark per ground prefab, somewhere in the middle of it.
    private void PlaceOnceLandmarks(float startZ, float endZ)
    {
        for (int i = 0; i < landmarks.Count; i++)
        {
            SceneSet s = landmarks[i];
            if (!s.placeOnce || s.prefab == null) continue;

            int firstSide = s.side == RoadSide.Left ? 0
                          : s.side == RoadSide.Right ? 1
                          : (Random.value < 0.5f ? 0 : 1);
            int sidesToTry = s.side == RoadSide.Either ? 2 : 1;

            float halfL = s.footprintZ * 0.5f;
            bool placed = false;

            for (int k = 0; k < sidesToTry && !placed; k++)
            {
                int side = (firstSide + k) % 2;

                for (int attempt = 0; attempt < Mathf.Max(1, onceAttempts) && !placed; attempt++)
                {
                    float t = Random.Range(onceMiddleRange.x, onceMiddleRange.y);
                    float targetZ = Mathf.Lerp(startZ, endZ, t);

                    FlatResult res = FindFlatSpot(s, side, targetZ - halfL, out float x, out float z);
                    if (res != FlatResult.Found) continue;
                    if (z - halfL < startZ || z + halfL > endZ) continue;

                    placed = SpawnLandmark(s, side, x, z);
                }
            }
        }
    }

    // ---------------------------------------------------------------- picking

    private static float FaceRoadYaw(int side) => side == 0 ? 90f : -90f;

    private int PickIndex(List<SceneSet> list, int side)
    {
        float total = 0f;
        for (int i = 0; i < list.Count; i++)
            if (Eligible(list[i], side, i)) total += list[i].weight;

        if (total <= 0f)
        {
            recent[side].Clear();
            for (int i = 0; i < list.Count; i++)
                if (Eligible(list[i], side, i)) total += list[i].weight;
            if (total <= 0f) return -1;
        }

        float roll = Random.value * total;
        for (int i = 0; i < list.Count; i++)
        {
            if (!Eligible(list[i], side, i)) continue;
            roll -= list[i].weight;
            if (roll <= 0f) return i;
        }
        return -1;
    }

    private bool SideOk(SceneSet s, int side) =>
        s.prefab != null && s.weight > 0f &&
        (s.side == RoadSide.Either || (side == 0 ? s.side == RoadSide.Left : s.side == RoadSide.Right));

    private bool Eligible(SceneSet s, int side, int index)
    {
        if (s.placeOnce) return false; // handled by PlaceOnceLandmarks
        if (!SideOk(s, side)) return false;

        List<int> r = recent[side];
        int check = Mathf.Min(s.cooldown, r.Count);
        for (int i = 0; i < check; i++)
            if (r[r.Count - 1 - i] == index) return false;
        return true;
    }

    private float PickWeight(SceneSet s) => s.weight * (s.isTree ? treeWeightBoost : 1f);

    private SceneSet PickWeightedFitting(List<SceneSet> list, int side, float availableZ)
    {
        float total = 0f;

        for (int i = 0; i < list.Count; i++)
        {
            SceneSet s = list[i];
            if (SideOk(s, side) && s.footprintZ <= availableZ)
                total += PickWeight(s);
        }

        if (total <= 0f)
            return null;

        float roll = Random.value * total;

        for (int i = 0; i < list.Count; i++)
        {
            SceneSet s = list[i];
            if (!SideOk(s, side) || s.footprintZ > availableZ)
                continue;

            roll -= PickWeight(s);
            if (roll <= 0f)
                return s;
        }

        return null;
    }

    // ---------------------------------------------------------------- spawning

    // Align ON : snap to the ground mesh, tilt to the slope, offset added on top.
    // Align OFF: no snapping, offset is the world Y.
    private bool Spawn(GameObject prefab, float x, float z, float yaw,
                       float surfaceOffset, bool alignSlope, bool snapKids)
    {
        if (!SampleGround(x, z, out Vector3 hitPoint, out Vector3 hitNormal))
        {
            warnTimer += Time.deltaTime;
            if (warnTimer > 3f)
            {
                warnTimer = 0f;
                Debug.LogWarning($"RoadsideSceneSpawner: no ground mesh at X={x:F1}, Z={z:F1}.", this);
            }
            return false;
        }

        Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
        Vector3 pos;

        if (alignSlope)
        {
            rot = Quaternion.FromToRotation(Vector3.up, hitNormal) * rot;
            pos = hitPoint + Vector3.up * surfaceOffset;
        }
        else
        {
            pos = new Vector3(x, surfaceOffset, z);
        }

        Place(prefab, pos, rot, alignSlope && snapKids, surfaceOffset);
        return true;
    }

    private void Place(GameObject prefab, Vector3 pos, Quaternion rot, bool snapKids, float kidOffset)
    {
        GameObject go = Get(prefab);
        SceneSetInstance inst = go.GetComponent<SceneSetInstance>();
        if (inst != null) inst.ResetKids();

        go.transform.SetPositionAndRotation(pos, rot);
        go.SetActive(true);

        if (snapKids && inst != null) SnapChildren(go.transform, inst, kidOffset);

        active.Add(new Spawned { go = go, prefab = prefab, segment = currentSegment });
    }

    private void SnapChildren(Transform root, SceneSetInstance inst, float offset)
    {
        foreach (Transform kid in inst.Kids)
        {
            float relY = kid.position.y - root.position.y;
            Vector3 p = kid.position;

            if (SampleGround(p.x, p.z, out Vector3 hitPoint, out _))
            {
                p.y = hitPoint.y + relY + offset;
                kid.position = p;
            }
        }
    }

    private GameObject Get(GameObject prefab)
    {
        if (!pools.TryGetValue(prefab, out Queue<GameObject> q))
        {
            q = new Queue<GameObject>();
            pools[prefab] = q;
        }

        if (q.Count > 0) return q.Dequeue();

        GameObject go = Instantiate(prefab, container);
        if (go.GetComponent<SceneSetInstance>() == null)
            go.AddComponent<SceneSetInstance>();
        return go;
    }

    // ---------------------------------------------------------------- landmark placement checks

    private enum FlatResult { Found, None, NotReady }

    private FlatResult FindFlatSpot(SceneSet s, int side, float startZ, out float x, out float z)
    {
        float dir = side == 0 ? -1f : 1f;
        x = roadCenterX + dir * Random.Range(s.xDistance.x, s.xDistance.y);
        z = startZ + s.footprintZ * 0.5f;

        float halfW = s.footprintWidth * 0.5f;
        float halfL = s.footprintZ * 0.5f;

        bool first = true;
        for (float off = 0f; off <= searchAhead; off += searchStep)
        {
            for (int t = 0; t < Mathf.Max(1, xTriesPerStep); t++)
            {
                float cx = roadCenterX + dir * Random.Range(s.xDistance.x, s.xDistance.y);
                float cz = startZ + halfL + off;

                if (roadSpawner != null &&
                    roadSpawner.OverlapsTunnel(cz - halfL - tunnelMargin, cz + halfL + tunnelMargin, out _))
                    continue;
                    
                bool ok;
                bool missing = false;

                if (s.requireFlat)
                {
                    ok = IsFlat(cx, cz, halfW, halfL, out missing);
                }
                else
                {
                    ok = SampleGround(cx, cz, out _, out _);
                    missing = !ok;
                }

                if (missing)
                {
                    if (first) return FlatResult.NotReady;
                    continue;
                }

                first = false;
                if (!ok) continue;

                if (IsBlocked(cx, cz, halfW, halfL)) continue;

                x = cx;
                z = cz;
                return FlatResult.Found;
            }
        }
        return FlatResult.None;
    }

    private bool IsBlocked(float cx, float cz, float halfW, float halfL)
    {
        float c = landmarkClearance;

        // Other landmarks and fillers (poles/lamps are ignored for landmarks).
        if (OverlapsRegistry(cx - halfW - c, cx + halfW + c, cz - halfL - c, cz + halfL + c, true))
            return true;

        if (roadSpawner == null) return false;

        if (roadSpawner.OverlapsTunnel(cz - halfL - tunnelMargin, cz + halfL + tunnelMargin, out _))
            return true;

        if (roadSpawner.OverlapsBridge(cz - halfL - bridgeMargin, cz + halfL + bridgeMargin, out _))
            return true;

        return roadSpawner.OverlapsObstacle(cx - halfW - c, cx + halfW + c,
                                            cz - halfL - c, cz + halfL + c);
    }

    private bool IsFlat(float cx, float cz, float halfW, float halfL, out bool missing)
    {
        missing = false;
        float minY = float.PositiveInfinity;
        float maxY = float.NegativeInfinity;
        int n = Mathf.Max(2, sampleGrid);

        for (int i = 0; i < n; i++)
        {
            float x = cx + Mathf.Lerp(-halfW, halfW, i / (n - 1f));
            for (int j = 0; j < n; j++)
            {
                float z = cz + Mathf.Lerp(-halfL, halfL, j / (n - 1f));

                if (!SampleGround(x, z, out Vector3 hitPoint, out Vector3 hitNormal))
                {
                    missing = true;
                    return false;
                }

                if (Vector3.Angle(hitNormal, Vector3.up) > maxSlopeDeg) return false;

                minY = Mathf.Min(minY, hitPoint.y);
                maxY = Mathf.Max(maxY, hitPoint.y);
                if (maxY - minY > maxHeightVariation) return false;
            }
        }
        return true;
    }

    // ---------------------------------------------------------------- ground mesh

    public void RegisterGround(GameObject ground)
    {
        if (ground == null || registeredGrounds.Contains(ground)) return;
        registeredGrounds.Add(ground);

        foreach (MeshFilter mf in ground.GetComponentsInChildren<MeshFilter>())
        {
            Renderer r = mf.GetComponent<Renderer>();
            if (r == null || mf.sharedMesh == null) continue;

            if (!meshCache.TryGetValue(mf.sharedMesh, out GroundMeshData data))
            {
                data = GroundMeshData.Build(mf.sharedMesh);
                meshCache[mf.sharedMesh] = data;
            }
            if (data == null) continue;

            groundParts.Add(new GroundMeshPart { renderer = r, tf = mf.transform, data = data });
        }
    }

    private bool SampleGround(float x, float z, out Vector3 point, out Vector3 normal)
    {
        point = default;
        normal = Vector3.up;
        bool found = false;
        float best = float.NegativeInfinity;

        for (int i = 0; i < groundParts.Count; i++)
        {
            if (!groundParts[i].TrySample(x, z, out Vector3 p, out Vector3 n)) continue;
            if (p.y <= best) continue;
            best = p.y;
            point = p;
            normal = n;
            found = true;
        }
        return found;
    }
}