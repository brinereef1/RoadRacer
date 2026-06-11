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

    private readonly Queue<GameObject> pool = new Queue<GameObject>();
    private readonly List<GameObject> active = new List<GameObject>();
    private Transform container;

    private float baseX;          // road's X from the prefab (kept constant)
    private float baseY;          // road's Y from the prefab (kept constant)
    private float centerOffsetZ;  // mesh center Z relative to the transform origin
    private float nextCenterZ;    // center Z where the next front segment goes

    [FoldoutGroup("Debug / Runtime")]
    [ShowIf("@UnityEngine.Application.isPlaying")]
    [ShowInInspector, ReadOnly]
    private int ActiveSegmentCount => active.Count;

    [FoldoutGroup("Debug / Runtime")]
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
            CarController car = FindObjectOfType<CarController>();
            if (car != null) target = car.transform;
        }

        container = new GameObject("RoadSegments").transform;
        container.SetParent(transform, false);

        MeasurePrefab();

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
}
