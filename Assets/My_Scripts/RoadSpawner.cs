using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;

public class RoadSpawner : MonoBehaviour
{
    [TitleGroup("Road Spawning")]
    [Tooltip("The road segment to tile. Should be a single segment that lines up end-to-end.")]
    [Required]
    [SerializeField] private GameObject roadPrefab;

    [TitleGroup("Road Spawning")]
    [InfoBox("Leave empty to auto-find the CarController on the scene.")]
    [Tooltip("What the road follows along Z. Leave empty to auto-find the CarController.")]
    [SerializeField] private Transform target;

    [TitleGroup("Road Spawning")]
    [Tooltip("Length of one segment along Z. 0 = auto-detect from the prefab's renderer bounds.")]
    [MinValue(0)]
    [SuffixLabel("0 = auto")]
    [SerializeField] private float segmentLength = 0f;

    [TitleGroup("Road Spawning")]
    [Tooltip("How many segments to keep spawned ahead of the target.")]
    [MinValue(0)]
    [SerializeField] private int segmentsAhead = 4;

    [TitleGroup("Road Spawning")]
    [Tooltip("How many segments to keep behind the target (for the chase camera).")]
    [MinValue(0)]
    [SerializeField] private int segmentsBehind = 2;

    private bool measured;
    private float[] surfaceY;          // road surface height (world) across its width
    private float surfaceMinX;
    private const float SurfaceStep = 0.25f;

    private readonly Queue<GameObject> pool = new Queue<GameObject>();
    private readonly List<GameObject> active = new List<GameObject>();
    private Transform container;

    private float baseX;          // road's X from the prefab (kept constant)
    private float baseY;          // road's Y from the prefab (kept constant)
    private float centerOffsetZ;  // mesh center Z relative to the transform origin
    private float nextCenterZ;    // center Z where the next front segment goes

    [FoldoutGroup("Debug Runtime")]
    [ShowIf("@UnityEngine.Application.isPlaying")]
    [ShowInInspector, ReadOnly]
    private int ActiveSegmentCount => active.Count;

    [FoldoutGroup("Debug Runtime")]
    [ShowIf("@UnityEngine.Application.isPlaying")]
    [ShowInInspector, ReadOnly]
    private int PooledSegmentCount => pool.Count;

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

        EnsureMeasured();

        if (segmentLength <= 0f)
        {
            Debug.LogError("RoadSpawner: could not determine segment length (no Renderer found). Set it manually.", this);
            enabled = false;
            return;
        }

        // Start a couple segments behind the target and fill forward.
        float startCenter = TargetZ() - segmentsBehind * segmentLength;
        nextCenterZ = Mathf.Round(startCenter / segmentLength) * segmentLength;
        FillAhead();
    }

    void Update()
    {
        FillAhead();
        RecycleBehind();
    }

    private float TargetZ() => target != null ? target.position.z : 0f;

    // Spawns segments until the road covers far enough ahead of the target.
    private void FillAhead()
    {
        float aheadLimit = TargetZ() + segmentsAhead * segmentLength;
        while (nextCenterZ <= aheadLimit)
        {
            PlaceSegment(nextCenterZ);
            nextCenterZ += segmentLength;
        }
    }

    // Returns segments that fell behind the target back to the pool.
    private void RecycleBehind()
    {
        float behindLimit = TargetZ() - segmentsBehind * segmentLength;
        for (int i = active.Count - 1; i >= 0; i--)
        {
            float centerZ = active[i].transform.position.z + centerOffsetZ;
            if (centerZ + segmentLength * 0.5f < behindLimit)
            {
                ReturnToPool(active[i]);
                active.RemoveAt(i);
            }
        }
    }

    private void PlaceSegment(float centerZ)
    {
        GameObject seg = pool.Count > 0 ? pool.Dequeue() : Instantiate(roadPrefab, container);
        seg.transform.position = new Vector3(baseX, baseY, centerZ - centerOffsetZ);
        seg.SetActive(true);
        active.Add(seg);
    }

    private void ReturnToPool(GameObject seg)
    {
        seg.SetActive(false);
        pool.Enqueue(seg);
    }

    // Instantiates one segment to read its world size/center, then reuses it as the first pooled object.
    private void MeasurePrefab()
    {
        GameObject probe = Instantiate(roadPrefab, container);
        Bounds bounds = GetWorldBounds(probe);

        if (segmentLength <= 0f) segmentLength = bounds.size.z;
        baseX = probe.transform.position.x;
        baseY = probe.transform.position.y;
        centerOffsetZ = bounds.center.z - probe.transform.position.z;

        BuildSurfaceTable(probe, bounds);
        ReturnToPool(probe);
    }

    private static Bounds GetWorldBounds(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.zero);

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        return bounds;
    }

    private void EnsureMeasured()
    {
        if (measured) return;
        measured = true;

        container = new GameObject("RoadSegments").transform;
        container.SetParent(transform, false);
        MeasurePrefab();
    }

    /// <summary>Road surface height at world X. X beyond the road edge uses the nearest edge height.</summary>
    public bool TrySurfaceY(float worldX, out float y)
    {
        y = 0f;
        if (roadPrefab == null) return false;

        EnsureMeasured();
        if (surfaceY == null || surfaceY.Length == 0) return false;

        int n = surfaceY.Length;
        int start = Mathf.Clamp(Mathf.RoundToInt((worldX - surfaceMinX) / SurfaceStep), 0, n - 1);

        // Nearest sample that actually hit the mesh.
        for (int d = 0; d < n; d++)
        {
            int a = start - d, b = start + d;
            if (a >= 0 && !float.IsNaN(surfaceY[a])) { y = surfaceY[a]; return true; }
            if (b < n && !float.IsNaN(surfaceY[b])) { y = surfaceY[b]; return true; }
        }
        return false;
    }

    // Reads the road mesh triangles once and stores the surface height across the road's width.
    private void BuildSurfaceTable(GameObject probe, Bounds bounds)
    {
        var tfs = new List<Transform>();
        var datas = new List<GroundMeshData>();

        foreach (MeshFilter mf in probe.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            GroundMeshData d = GroundMeshData.Build(mf.sharedMesh);
            if (d == null) continue;
            tfs.Add(mf.transform);
            datas.Add(d);
        }

        surfaceMinX = bounds.min.x;
        int n = Mathf.CeilToInt(bounds.size.x / SurfaceStep) + 1;
        surfaceY = new float[n];

        float[] zs =
        {
            bounds.center.z,
            bounds.center.z - bounds.size.z * 0.25f,
            bounds.center.z + bounds.size.z * 0.25f
        };

        for (int i = 0; i < n; i++)
        {
            float x = surfaceMinX + i * SurfaceStep;
            float best = float.NegativeInfinity;

            for (int m = 0; m < datas.Count; m++)
                foreach (float z in zs)
                {
                    Vector3 local = tfs[m].InverseTransformPoint(new Vector3(x, tfs[m].position.y, z));
                    if (!datas[m].TryQuery(local.x, local.z, out float ly, out _)) continue;

                    float wy = tfs[m].TransformPoint(new Vector3(local.x, ly, local.z)).y;
                    if (wy > best) best = wy;
                }

            surfaceY[i] = float.IsNegativeInfinity(best) ? float.NaN : best;
        }
    }
}
