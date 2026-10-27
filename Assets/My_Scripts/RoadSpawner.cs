using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;

public class RoadSpawner : MonoBehaviour
{
    [TitleGroup("Road Spawning")]
    [Tooltip("The full road prefab (with its own fillers and lines).")]
    [Required]
    [SerializeField] private GameObject roadPrefab;

    [TitleGroup("Road Spawning")]
    [InfoBox("Leave empty to auto-find the CarController on the scene.")]
    [Tooltip("What the road follows along Z. Leave empty to auto-find the CarController.")]
    [SerializeField] private Transform target;

    [TitleGroup("Road Segment")]
    [Tooltip("Z of the first road prefab's pivot.")]
    [SerializeField] private float firstRoadZ = 550f;

    [TitleGroup("Road Segment")]
    [Tooltip("Length of one road prefab along Z.")]
    [MinValue(1)]
    [SerializeField] private float roadLength = 1700f;

    [TitleGroup("Road Segment")]
    [Tooltip("Extra distance the car must travel past a segment's end before it is recycled.")]
    [MinValue(0)]
    [SuffixLabel("m")]
    [SerializeField] private float recycleLag = 120f;

    [TitleGroup("Road Width")]
    [Tooltip("Horizontal center of the drivable road.")]
    [SerializeField] private float roadCenterX = 0f;
    [Tooltip("Usable width of the road, excluding shoulders.")]
    [MinValue(0.1f)]
    [SerializeField] private float drivableRoadWidth = 12f;

    [TitleGroup("Road Surface")]
    [Tooltip("Only meshes at least this long (Z) are used to measure the road surface height. Keeps trees and props out of it.")]
    [MinValue(1)]
    [SerializeField] private float surfaceMeshMinLength = 30f;

    [TitleGroup("Bridge")]
    [Tooltip("The bridge child is found by this name (case-insensitive, contains).")]
    [SerializeField] private string bridgeName = "Bridge";
    [Tooltip("Used only if no child named like this is found. World Z of the FIRST road's bridge.")]
    [SerializeField] private float manualBridgeStartZ = 840f;
    [SerializeField] private float manualBridgeEndZ = 915f;

    [TitleGroup("Obstacles")]
    [Tooltip("Renderers in the road prefab bigger than this (X or Z) are ignored, so the road and rails are not counted as obstacles.")]
    [MinValue(1)]
    [SerializeField] private float obstacleMaxSize = 40f;
    [Tooltip("Renderers shorter than this (Y) are ignored, such as road paint.")]
    [MinValue(0)]
    [SerializeField] private float obstacleMinHeight = 0.3f;

    [TitleGroup("Tunnel")]
    [Tooltip("The tunnel child is found by this name (case-insensitive, contains). Its BoxCollider(s) define the zone.")]
    [SerializeField] private string tunnelName = "RoadAndTunnel";

    private readonly List<Vector2> tunnelZones = new List<Vector2>(); // x = rel min Z, y = rel max Z
    private float tunnelRelMin, tunnelRelMax;

    public float RoadCenterX => roadCenterX;
    public float DrivableRoadWidth => drivableRoadWidth;

    private struct Box { public float xMin, xMax, zMin, zMax; } // z relative to the prefab pivot

    private bool measured;
    private float[] surfaceY;
    private float surfaceMinX;
    private const float SurfaceStep = 0.25f;

    private readonly List<Box> obstacles = new List<Box>();
    private float obsRelMinZ, obsRelMaxZ;
    private readonly List<Vector2> bridgeZones = new List<Vector2>(); // x = rel min Z, y = rel max Z
    private float bridgeRelMin, bridgeRelMax;

    private Transform container;
    private float baseX;
    private float baseY;

    private GameObject roadA;
    private GameObject roadB;
    private bool secondRoadSpawned;
    private float nextRoadZ;
    private float nextRecycleTriggerZ;

    void Start()
    {
        if (roadPrefab == null)
        {
            Debug.LogError("RoadSpawner: assign a Road Prefab.", this);
            enabled = false;
            return;
        }

        if (target == null)
        {
            CarController car = FindAnyObjectByType<CarController>();
            if (car != null) target = car.transform;
        }

        if (target == null)
        {
            Debug.LogError("RoadSpawner: no target found.", this);
            enabled = false;
            return;
        }

        EnsureMeasured();

        roadA = CreateRoad(firstRoadZ);

        nextRoadZ = firstRoadZ + roadLength;
        nextRecycleTriggerZ = firstRoadZ + roadLength * 0.5f + recycleLag;
    }

    void Update()
    {
        if (target == null) return;

        if (!secondRoadSpawned && target.position.z >= firstRoadZ)
        {
            roadB = CreateRoad(nextRoadZ);
            secondRoadSpawned = true;
            nextRoadZ += roadLength;
        }

        if (!secondRoadSpawned) return;

        while (target.position.z >= nextRecycleTriggerZ)
        {
            GameObject oldest =
                roadA.transform.position.z <= roadB.transform.position.z ? roadA : roadB;

            oldest.transform.position = new Vector3(baseX, baseY, nextRoadZ);

            nextRoadZ += roadLength;
            nextRecycleTriggerZ += roadLength;
        }
    }

    private GameObject CreateRoad(float z)
    {
        GameObject road = Instantiate(roadPrefab, container);
        road.transform.position = new Vector3(baseX, baseY, z);
        road.SetActive(true);
        return road;
    }

    private void EnsureMeasured()
    {
        if (measured) return;
        measured = true;

        container = new GameObject("RoadSegments").transform;
        container.SetParent(transform, false);

        GameObject probe = Instantiate(roadPrefab, container);
        Bounds bounds = GetWorldBounds(probe);

        baseX = probe.transform.position.x;
        baseY = probe.transform.position.y;
        float pivotZ = probe.transform.position.z;

        List<Transform> bridges = new List<Transform>();
        CollectNamed(probe.transform, bridgeName, bridges);

        BuildSurfaceTable(probe, bounds);
        BuildBridgeZones(bridges, pivotZ);
        BuildTunnelZones(probe, pivotZ);
        BuildObstacles(probe, bridges, pivotZ);

        Destroy(probe);
    }

    private static Bounds GetWorldBounds(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.zero);

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        return bounds;
    }

    // ---------------------------------------------------------------- bridge

    private static void CollectNamed(Transform t, string namePart, List<Transform> result)
    {
        if (string.IsNullOrEmpty(namePart)) return;

        foreach (Transform child in t)
        {
            if (child.name.IndexOf(namePart, System.StringComparison.OrdinalIgnoreCase) >= 0)
                result.Add(child);              // don't descend into a match
            else
                CollectNamed(child, namePart, result);
        }
    }

    private void BuildBridgeZones(List<Transform> bridges, float pivotZ)
    {
        bridgeZones.Clear();

        foreach (Transform b in bridges)
        {
            Renderer[] rs = b.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) continue;

            Bounds bb = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) bb.Encapsulate(rs[i].bounds);

            bridgeZones.Add(new Vector2(bb.min.z - pivotZ, bb.max.z - pivotZ));
        }

        if (bridgeZones.Count == 0)
        {
            // Fallback: manual range, given in world Z of the first road.
            bridgeZones.Add(new Vector2(manualBridgeStartZ - firstRoadZ, manualBridgeEndZ - firstRoadZ));
            Debug.LogWarning($"RoadSpawner: no child named '{bridgeName}' found, using manual bridge range " +
                             $"{manualBridgeStartZ}-{manualBridgeEndZ}.", this);
        }

        bridgeRelMin = float.PositiveInfinity;
        bridgeRelMax = float.NegativeInfinity;
        foreach (Vector2 z in bridgeZones)
        {
            bridgeRelMin = Mathf.Min(bridgeRelMin, z.x);
            bridgeRelMax = Mathf.Max(bridgeRelMax, z.y);
        }
    }

    /// <summary>True if [zMin, zMax] touches a bridge on any road tile. zoneEndZ = end of the touched bridge.</summary>
    public bool OverlapsBridge(float zMin, float zMax, out float zoneEndZ)
    {
        zoneEndZ = 0f;
        if (roadPrefab == null) return false;

        EnsureMeasured();
        if (bridgeZones.Count == 0) return false;

        GetTileRange(zMin, zMax, bridgeRelMin, bridgeRelMax, out int k0, out int k1);

        bool hit = false;
        for (int k = k0; k <= k1; k++)
        {
            float pz = firstRoadZ + k * roadLength;
            foreach (Vector2 z in bridgeZones)
            {
                float s = pz + z.x, e = pz + z.y;
                if (zMin < e && zMax > s)
                {
                    zoneEndZ = hit ? Mathf.Max(zoneEndZ, e) : e;
                    hit = true;
                }
            }
        }
        return hit;
    }

    // ---------------------------------------------------------------- obstacles

    private void BuildObstacles(GameObject probe, List<Transform> bridges, float pivotZ)
    {
        obstacles.Clear();
        obsRelMinZ = float.PositiveInfinity;
        obsRelMaxZ = float.NegativeInfinity;

        foreach (Renderer r in probe.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer) continue;

            Bounds b = r.bounds;
            if (b.size.x > obstacleMaxSize || b.size.z > obstacleMaxSize) continue;
            if (b.size.y < obstacleMinHeight) continue;

            bool underBridge = false;
            foreach (Transform br in bridges)
                if (r.transform.IsChildOf(br)) { underBridge = true; break; }
            if (underBridge) continue;

            var box = new Box
            {
                xMin = b.min.x, xMax = b.max.x,
                zMin = b.min.z - pivotZ, zMax = b.max.z - pivotZ
            };
            obstacles.Add(box);
            obsRelMinZ = Mathf.Min(obsRelMinZ, box.zMin);
            obsRelMaxZ = Mathf.Max(obsRelMaxZ, box.zMax);
        }

        obstacles.Sort((a, b) => a.zMin.CompareTo(b.zMin)); // lets DistanceToObstacle skip most boxes
    }

        /// <summary>Distance from (x, z) to the nearest prop/tree of the road prefab, capped at maxDist.</summary>
    public float DistanceToObstacle(float x, float z, float maxDist)
    {
        if (roadPrefab == null) return maxDist;

        EnsureMeasured();
        if (obstacles.Count == 0) return maxDist;

        float best = maxDist;
        GetTileRange(z - maxDist, z + maxDist, obsRelMinZ, obsRelMaxZ, out int k0, out int k1);

        for (int k = k0; k <= k1; k++)
        {
            float pz = firstRoadZ + k * roadLength;
            int i = FirstObstacleAtOrAfter(z - maxDist - pz - obstacleMaxSize);

            for (; i < obstacles.Count; i++)
            {
                Box b = obstacles[i];
                if (pz + b.zMin - z >= best) break; // sorted by zMin: nothing later can be closer

                float dx = Mathf.Max(b.xMin - x, 0f, x - b.xMax);
                float dz = Mathf.Max(pz + b.zMin - z, 0f, z - (pz + b.zMax));
                if (dx >= best || dz >= best) continue;

                float d = Mathf.Sqrt(dx * dx + dz * dz);
                if (d < best) best = d;
            }
        }
        return best;
    }

    private int FirstObstacleAtOrAfter(float relZ)
    {
        int lo = 0, hi = obstacles.Count;
        while (lo < hi)
        {
            int mid = (lo + hi) >> 1;
            if (obstacles[mid].zMin < relZ) lo = mid + 1; else hi = mid;
        }
        return lo;
    }
    
    /// <summary>True if the world rectangle touches any prop/tree of the road prefab, on any road tile.</summary>
    public bool OverlapsObstacle(float xMin, float xMax, float zMin, float zMax)
    {
        if (roadPrefab == null) return false;

        EnsureMeasured();
        if (obstacles.Count == 0) return false;

        GetTileRange(zMin, zMax, obsRelMinZ, obsRelMaxZ, out int k0, out int k1);

        for (int k = k0; k <= k1; k++)
        {
            float pz = firstRoadZ + k * roadLength;
            for (int i = 0; i < obstacles.Count; i++)
            {
                Box b = obstacles[i];
                if (b.xMax < xMin || b.xMin > xMax) continue;
                if (pz + b.zMax < zMin || pz + b.zMin > zMax) continue;
                return true;
            }
        }
        return false;
    }

    // Road tiles repeat every roadLength starting at firstRoadZ (tile 0 = the first road).
    private void GetTileRange(float zMin, float zMax, float relMin, float relMax, out int k0, out int k1)
    {
        k0 = Mathf.Max(0, Mathf.FloorToInt((zMin - firstRoadZ - relMax) / roadLength));
        k1 = Mathf.FloorToInt((zMax - firstRoadZ - relMin) / roadLength);
    }

    // ---------------------------------------------------------------- road surface

    /// <summary>Road surface height at world X. X beyond the road edge uses the nearest edge height.</summary>
    public bool TrySurfaceY(float worldX, out float y)
    {
        y = 0f;
        if (roadPrefab == null) return false;

        EnsureMeasured();
        if (surfaceY == null || surfaceY.Length == 0) return false;

        int n = surfaceY.Length;
        int start = Mathf.Clamp(Mathf.RoundToInt((worldX - surfaceMinX) / SurfaceStep), 0, n - 1);

        for (int d = 0; d < n; d++)
        {
            int a = start - d, b = start + d;
            if (a >= 0 && !float.IsNaN(surfaceY[a])) { y = surfaceY[a]; return true; }
            if (b < n && !float.IsNaN(surfaceY[b])) { y = surfaceY[b]; return true; }
        }
        return false;
    }

    // Uses only the long road meshes and takes the median height along the road,
    // so trees, props and the bridge deck can't raise the surface.
    private void BuildSurfaceTable(GameObject probe, Bounds bounds)
    {
        var tfs = new List<Transform>();
        var datas = new List<GroundMeshData>();
        var cache = new Dictionary<Mesh, GroundMeshData>();

        foreach (MeshFilter mf in probe.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;

            Renderer r = mf.GetComponent<Renderer>();
            if (r == null || r.bounds.size.z < surfaceMeshMinLength) continue;

            if (!cache.TryGetValue(mf.sharedMesh, out GroundMeshData d))
            {
                d = GroundMeshData.Build(mf.sharedMesh);
                cache[mf.sharedMesh] = d;
            }
            if (d == null) continue;

            tfs.Add(mf.transform);
            datas.Add(d);
        }

        surfaceMinX = bounds.min.x;
        int n = Mathf.CeilToInt(bounds.size.x / SurfaceStep) + 1;
        surfaceY = new float[n];

        const int zSamples = 25;
        var values = new List<float>(zSamples);

        for (int i = 0; i < n; i++)
        {
            float x = surfaceMinX + i * SurfaceStep;
            values.Clear();

            for (int s = 0; s < zSamples; s++)
            {
                float z = Mathf.Lerp(bounds.min.z, bounds.max.z, (s + 0.5f) / zSamples);
                float best = float.NegativeInfinity;

                for (int m = 0; m < datas.Count; m++)
                {
                    Vector3 local = tfs[m].InverseTransformPoint(new Vector3(x, tfs[m].position.y, z));
                    if (!datas[m].TryQuery(local.x, local.z, out float ly, out _)) continue;

                    float wy = tfs[m].TransformPoint(new Vector3(local.x, ly, local.z)).y;
                    if (wy > best) best = wy;
                }

                if (!float.IsNegativeInfinity(best)) values.Add(best);
            }

            if (values.Count == 0) { surfaceY[i] = float.NaN; continue; }

            values.Sort();
            surfaceY[i] = values[values.Count / 2];
        }
    }

    // ---------------------------------------------------------------- tunnel

    private void BuildTunnelZones(GameObject probe, float pivotZ)
    {
        tunnelZones.Clear();

        List<Transform> tunnels = new List<Transform>();
        CollectNamed(probe.transform, tunnelName, tunnels);

        foreach (Transform t in tunnels)
        {
            foreach (BoxCollider box in t.GetComponentsInChildren<BoxCollider>(true))
            {
                // Z extent from the 8 box corners (works with rotation/scale, and needs no physics update).
                float zMin = float.PositiveInfinity, zMax = float.NegativeInfinity;
                Vector3 h = box.size * 0.5f;

                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sy = -1; sy <= 1; sy += 2)
                        for (int sz = -1; sz <= 1; sz += 2)
                        {
                            Vector3 w = box.transform.TransformPoint(box.center + new Vector3(h.x * sx, h.y * sy, h.z * sz));
                            zMin = Mathf.Min(zMin, w.z);
                            zMax = Mathf.Max(zMax, w.z);
                        }

                tunnelZones.Add(new Vector2(zMin - pivotZ, zMax - pivotZ));
            }
        }

        if (tunnelZones.Count == 0)
        {
            Debug.LogWarning($"RoadSpawner: no BoxCollider found under a child named '{tunnelName}'. " +
                            "Landmarks will not avoid the tunnel.", this);
            return;
        }

        tunnelRelMin = float.PositiveInfinity;
        tunnelRelMax = float.NegativeInfinity;
        foreach (Vector2 z in tunnelZones)
        {
            tunnelRelMin = Mathf.Min(tunnelRelMin, z.x);
            tunnelRelMax = Mathf.Max(tunnelRelMax, z.y);
        }
    }

/// <summary>True if [zMin, zMax] touches a tunnel on any road tile. zoneEndZ = end of the touched tunnel.</summary>
    public bool OverlapsTunnel(float zMin, float zMax, out float zoneEndZ)
    {
        zoneEndZ = 0f;
        if (roadPrefab == null) return false;

        EnsureMeasured();
        if (tunnelZones.Count == 0) return false;

        GetTileRange(zMin, zMax, tunnelRelMin, tunnelRelMax, out int k0, out int k1);

        bool hit = false;
        for (int k = k0; k <= k1; k++)
        {
            float pz = firstRoadZ + k * roadLength;
            foreach (Vector2 z in tunnelZones)
            {
                float s = pz + z.x, e = pz + z.y;
                if (zMin < e && zMax > s)
                {
                    zoneEndZ = hit ? Mathf.Max(zoneEndZ, e) : e;
                    hit = true;
                }
            }
        }
        return hit;
    }
}