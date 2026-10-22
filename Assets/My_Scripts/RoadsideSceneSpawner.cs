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

    public bool alignToSlope = false;
    public float surfaceOffset = 0f;

    [Header("Flat Ground")]
    public bool requireFlat = true;

    [Tooltip("Size across the road (X). Together with Footprint Z this is the area that must be flat.")]
    [Min(1f)] public float footprintWidth = 20f;
}

[System.Serializable]
public class RoadsideLine
{
    public string name = "Power Poles";
    public GameObject prefab;
    public bool left = true;
    public bool right = true;
    [Tooltip("Distance from road centre.")]
    public float xDistance = 11f;
    public float jitterX = 0f;
    [Min(2f)] public float spacing = 30f;
    public bool faceRoad = true;
    public float yawOffset = 0f;
    public float surfaceOffset = 0f;
}

public class RoadsideSceneSpawner : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform target;

    [Header("Road")]
    [Tooltip("Use the middle of the car's lanes as road centre.")]
    [SerializeField] private bool autoRoadCenter = true;
    [SerializeField] private float roadCenterX = 0f;

    [Header("Flat Ground Detection")]
    [Tooltip("Max height difference (m) allowed across a landmark's footprint.")]
    [SerializeField] private float maxHeightVariation = 1.5f;
    [Tooltip("Max surface slope (degrees) at any sample point.")]
    [SerializeField] private float maxSlopeDeg = 12f;
    [Tooltip("Raycast grid size per footprint (5 = 25 rays).")]
    [Range(2, 9)] [SerializeField] private int sampleGrid = 5;
    [Tooltip("How far forward (m) to search for a flat patch before giving up.")]
    [SerializeField] private float searchAhead = 80f;
    [SerializeField] private float searchStep = 8f;
    [Tooltip("Different X distances tried at each Z step.")]
    [SerializeField] private int xTriesPerStep = 3;

    [Header("Filler Spacing")]
    [Tooltip("Minimum distance between consecutive filler prefabs along the road.")]
    [Min(0f)]
    [SerializeField] private float minimumFillerGap = 5f;

    [Tooltip("Divides every filler's Gap After. 1 = as authored, 2.5 = fillers about 2.5x more often.")]
    [Min(0.1f)]
    [SerializeField] private float fillerDensity = 2.5f;

    [Header("Content")]
    [SerializeField] private List<SceneSet> landmarks = new List<SceneSet>();
    [SerializeField] private List<SceneSet> fillers = new List<SceneSet>();
    [SerializeField] private List<RoadsideLine> lines = new List<RoadsideLine>();

    [SerializeField] private RoadSpawner roadSpawner;

    private struct Spawned
    {
        public GameObject go;
        public GameObject prefab;
        public int segment;
    }

    private readonly Dictionary<GameObject, Queue<GameObject>> pools = new Dictionary<GameObject, Queue<GameObject>>();
    private readonly List<Spawned> active = new List<Spawned>();
    private Transform container;

    private readonly float[] cursor = { float.NegativeInfinity, float.NegativeInfinity };
    private readonly float[] gapEnd = { float.NegativeInfinity, float.NegativeInfinity };
    private readonly List<int>[] recent = { new List<int>(), new List<int>() };
    private float[][] lineNextZ;
    private float warnTimer;

    private bool initialized;
    private bool initFailed;
    private int currentSegment;

    private readonly List<GroundMeshPart> groundParts = new List<GroundMeshPart>();
    private readonly List<GameObject> registeredGrounds = new List<GameObject>();
    private readonly Dictionary<Mesh, GroundMeshData> meshCache = new Dictionary<Mesh, GroundMeshData>();

    private void Start()
    {
        EnsureInit();
    }

    public void PopulateSegment(float startZ, float endZ)
    {
        if (!EnsureInit()) return;

        currentSegment = SegmentKey(startZ);

        for (int s = 0; s < 2; s++)
            cursor[s] = Mathf.Max(cursor[s], startZ);

        FillSide(0, endZ);
        FillSide(1, endZ);
        FillLines(startZ, endZ);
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
        for (int i = 0; i < lines.Count; i++)
            lineNextZ[i] = new[] { float.NegativeInfinity, float.NegativeInfinity };

        initialized = true;
        return true;
    }

    private void FillSide(int side, float endZ)
    {
        int guard = 0;
        while (cursor[side] < endZ && guard++ < 4000)
        {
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

                if (!PlaceSet(f, side, z))
                {
                    cursor[side] += f.footprintZ;
                    continue;
                }

                float density = Mathf.Max(0.1f, fillerDensity);

                float minGap = Mathf.Max(
                    minimumFillerGap,
                    Mathf.Min(f.gapAfter.x, f.gapAfter.y) / density);

                float maxGap = Mathf.Max(
                    minGap,
                    Mathf.Max(f.gapAfter.x, f.gapAfter.y) / density);

                cursor[side] += f.footprintZ + Random.Range(minGap, maxGap);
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

                float yaw;

                if (string.Equals(
                    s.name?.Trim(),
                    "Factory",
                    System.StringComparison.OrdinalIgnoreCase))
                {
                    yaw = side == 1 ? 0f : -180f;
                }
                else
                {
                    yaw = (s.faceRoad
                        ? FaceRoadYaw(side)
                        : Random.Range(0f, 360f)) + s.yawOffset;
                }

                if (!Spawn(s.prefab, x, z, yaw, s.surfaceOffset, s.alignToSlope, s.snapChildren))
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
    }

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

                if (lineNextZ[i][side] < first) lineNextZ[i][side] = first;

                while (lineNextZ[i][side] < endZ)
                {
                    float z = lineNextZ[i][side];
                    float dir = side == 0 ? -1f : 1f;
                    float x = roadCenterX + dir * (line.xDistance + Random.Range(-line.jitterX, line.jitterX));
                    float yaw = line.faceRoad ? FaceRoadYaw(side) + line.yawOffset : line.yawOffset;

                    SpawnOnRoad(line.prefab, x, z, yaw, line.surfaceOffset);
                    lineNextZ[i][side] += line.spacing;
                }
            }
        }
    }

    private bool SpawnOnRoad(GameObject prefab, float x, float z, float yaw, float surfaceOffset)
    {
        if (roadSpawner == null || !roadSpawner.TrySurfaceY(x, out float y))
            return Spawn(prefab, x, z, yaw, surfaceOffset, false, false);

        GameObject go = Get(prefab);
        SceneSetInstance inst = go.GetComponent<SceneSetInstance>();
        if (inst != null) inst.ResetKids();

        go.transform.SetPositionAndRotation(
            new Vector3(x, y + surfaceOffset, z), Quaternion.Euler(0f, yaw, 0f));
        go.SetActive(true);

        active.Add(new Spawned { go = go, prefab = prefab, segment = currentSegment });
        return true;
    }

    private bool PlaceSet(SceneSet s, int side, float z)
    {
        if (s.prefab == null) return true;

        float dir = side == 0 ? -1f : 1f;
        float x = roadCenterX + dir * Random.Range(s.xDistance.x, s.xDistance.y);
        float yaw = (s.faceRoad ? FaceRoadYaw(side) : Random.Range(0f, 360f)) + s.yawOffset;

        return Spawn(s.prefab, x, z, yaw, s.surfaceOffset, s.alignToSlope, s.snapChildren);
    }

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

    private SceneSet PickWeighted(List<SceneSet> list, int side, bool useCooldown)
    {
        float total = 0f;
        foreach (SceneSet s in list)
            if (SideOk(s, side)) total += s.weight;
        if (total <= 0f) return null;

        float roll = Random.value * total;
        foreach (SceneSet s in list)
        {
            if (!SideOk(s, side)) continue;
            roll -= s.weight;
            if (roll <= 0f) return s;
        }
        return null;
    }

    private bool SideOk(SceneSet s, int side) =>
        s.prefab != null && s.weight > 0f &&
        (s.side == RoadSide.Either || (side == 0 ? s.side == RoadSide.Left : s.side == RoadSide.Right));

    private bool Eligible(SceneSet s, int side, int index)
    {
        if (!SideOk(s, side)) return false;

        List<int> r = recent[side];
        int check = Mathf.Min(s.cooldown, r.Count);
        for (int i = 0; i < check; i++)
            if (r[r.Count - 1 - i] == index) return false;
        return true;
    }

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
        if (alignSlope)
            rot = Quaternion.FromToRotation(Vector3.up, hitNormal) * rot;

        GameObject go = Get(prefab);
        SceneSetInstance inst = go.GetComponent<SceneSetInstance>();
        if (inst != null) inst.ResetKids();

        go.transform.SetPositionAndRotation(hitPoint + Vector3.up * surfaceOffset, rot);
        go.SetActive(true);

        if (snapKids && inst != null) SnapChildren(go.transform, inst);

        active.Add(new Spawned { go = go, prefab = prefab, segment = currentSegment });
        return true;
    }

    private void SnapChildren(Transform root, SceneSetInstance inst)
    {
        foreach (Transform kid in inst.Kids)
        {
            float relY = kid.position.y - root.position.y;
            Vector3 p = kid.position;

            if (SampleGround(p.x, p.z, out Vector3 hitPoint, out _))
            {
                p.y = hitPoint.y + relY;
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

    private enum FlatResult { Found, None, NotReady }

    private FlatResult FindFlatSpot(SceneSet s, int side, float startZ, out float x, out float z)
    {
        float dir = side == 0 ? -1f : 1f;
        x = roadCenterX + dir * Random.Range(s.xDistance.x, s.xDistance.y);
        z = startZ + s.footprintZ * 0.5f;

        if (!s.requireFlat) return FlatResult.Found;

        bool first = true;
        for (float off = 0f; off <= searchAhead; off += searchStep)
        {
            for (int t = 0; t < Mathf.Max(1, xTriesPerStep); t++)
            {
                float cx = roadCenterX + dir * Random.Range(s.xDistance.x, s.xDistance.y);
                float cz = startZ + s.footprintZ * 0.5f + off;

                bool flat = IsFlat(cx, cz, s.footprintWidth * 0.5f, s.footprintZ * 0.5f, out bool missing);

                if (missing)
                {
                    if (first) return FlatResult.NotReady;
                    continue;
                }

                first = false;
                if (flat)
                {
                    x = cx;
                    z = cz;
                    return FlatResult.Found;
                }
            }
        }
        return FlatResult.None;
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

    private SceneSet PickWeightedFitting(List<SceneSet> list, int side, float availableZ)
    {
        float total = 0f;

        for (int i = 0; i < list.Count; i++)
        {
            SceneSet s = list[i];
            if (SideOk(s, side) && s.footprintZ <= availableZ)
                total += s.weight;
        }

        if (total <= 0f)
            return null;

        float roll = Random.value * total;

        for (int i = 0; i < list.Count; i++)
        {
            SceneSet s = list[i];
            if (!SideOk(s, side) || s.footprintZ > availableZ)
                continue;

            roll -= s.weight;
            if (roll <= 0f)
                return s;
        }

        return null;
    }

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