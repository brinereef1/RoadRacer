using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;

public class TrafficSpawner : MonoBehaviour
{
    [TitleGroup("Traffic")]
    [Tooltip("Car prefabs to spawn as traffic.")]
    [Required]
    [ListDrawerSettings(ShowFoldout = true, DraggableItems = true)]
    [SerializeField] private GameObject[] trafficPrefabs;

    [TitleGroup("Traffic")]
    [InfoBox("Leave empty to auto-find the CarController on the scene.")]
    [Tooltip("What traffic follows along Z. Leave empty to auto-find the CarController.")]
    [SerializeField] private Transform target;

    [TitleGroup("Spawn Window")]
    [Tooltip("How far ahead of the target to keep spawning traffic.")]
    [MinValue(0)]
    [SuffixLabel("m")]
    [SerializeField] private float spawnAheadDistance = 80f;

    [TitleGroup("Spawn Window")]
    [Tooltip("How far behind the target before traffic is recycled.")]
    [MinValue(0)]
    [SuffixLabel("m")]
    [SerializeField] private float despawnBehindDistance = 20f;

    [TitleGroup("Spawn Window")]
    [Tooltip("Min/max Z gap between successive spawn points.")]
    [MinMaxSlider(5f, 60f, true)]
    [SerializeField] private Vector2 spawnGapZ = new Vector2(15f, 35f);

    [TitleGroup("Spawn Window")]
    [Tooltip("Min Z distance between cars in the same lane.")]
    [MinValue(0)]
    [SuffixLabel("m")]
    [SerializeField] private float minLaneGapZ = 12f;

    [TitleGroup("Traffic Speed")]
    [Tooltip("Random speed range for traffic (km/h). Slower than player base so they get overtaken.")]
    [MinMaxSlider(10f, 80f, true)]
    [SuffixLabel("km/h")]
    [SerializeField] private Vector2 trafficSpeedKmph = new Vector2(20f, 55f);

    [TitleGroup("Placement")]
    [Tooltip("Y position for spawned traffic.")]
    [SerializeField] private float spawnY = 0f;

    [TitleGroup("Placement")]
    [Tooltip("Yaw correction if the prefab faces a different axis.")]
    [SuffixLabel("deg")]
    [SerializeField] private float facingYaw = 0f;

    private const float KmphToUnits = 1000f / 3600f;

    private struct ActiveCar
    {
        public GameObject go;
        public int prefabIndex;
        public float speedUnits;
    }

    private readonly Dictionary<int, Queue<GameObject>> pools = new Dictionary<int, Queue<GameObject>>();
    private readonly List<ActiveCar> active = new List<ActiveCar>();
    private Transform container;
    private CarController carController;
    private float nextSpawnZ;
    private float[] lastSpawnZPerLane;

    [FoldoutGroup("Debug Runtime")]
    [ShowIf("@UnityEngine.Application.isPlaying")]
    [ShowInInspector, ReadOnly]
    private int ActiveTrafficCount => active.Count;

    void Start()
    {
        if (trafficPrefabs == null || trafficPrefabs.Length == 0)
        {
            Debug.LogError("TrafficSpawner: assign at least one traffic prefab.", this);
            enabled = false;
            return;
        }

        if (target == null)
        {
            carController = FindAnyObjectByType<CarController>();
            if (carController != null) target = carController.transform;
        }
        else
        {
            carController = target.GetComponent<CarController>();
            if (carController == null) carController = FindAnyObjectByType<CarController>();
        }

        if (target == null)
        {
            Debug.LogError("TrafficSpawner: no target found.", this);
            enabled = false;
            return;
        }

        if (carController == null)
        {
            Debug.LogError("TrafficSpawner: CarController not found for lane info.", this);
            enabled = false;
            return;
        }

        container = new GameObject("TrafficCars").transform;
        container.SetParent(transform, false);

        lastSpawnZPerLane = new float[carController.LaneCount];
        for (int i = 0; i < lastSpawnZPerLane.Length; i++)
            lastSpawnZPerLane[i] = float.NegativeInfinity;

        nextSpawnZ = TargetZ() + spawnGapZ.x;
    }

    void Update()
    {
        MoveTraffic();
        FillAhead();
        RecycleBehind();
    }

    private float TargetZ() => target != null ? target.position.z : 0f;

    private void MoveTraffic()
    {
        for (int i = 0; i < active.Count; i++)
        {
            ActiveCar car = active[i];
            if (car.go == null) continue;

            Vector3 pos = car.go.transform.position;
            pos.z += car.speedUnits * Time.deltaTime;
            car.go.transform.position = pos;
            active[i] = car;
        }
    }

    private void FillAhead()
    {
        float aheadLimit = TargetZ() + spawnAheadDistance;

        while (nextSpawnZ <= aheadLimit)
        {
            if (!TryPickLane(nextSpawnZ, out int lane))
            {
                nextSpawnZ += Random.Range(spawnGapZ.x, spawnGapZ.y);
                continue;
            }

            int prefabIndex = Random.Range(0, trafficPrefabs.Length);
            float speedKmph = Random.Range(trafficSpeedKmph.x, trafficSpeedKmph.y);
            SpawnCar(prefabIndex, lane, nextSpawnZ, speedKmph * KmphToUnits);
            lastSpawnZPerLane[lane] = nextSpawnZ;
            nextSpawnZ += Random.Range(spawnGapZ.x, spawnGapZ.y);
        }
    }

    private bool TryPickLane(float spawnZ, out int lane)
    {
        int laneCount = carController.LaneCount;
        const int maxAttempts = 8;

        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            int candidate = Random.Range(0, laneCount);
            if (spawnZ - lastSpawnZPerLane[candidate] >= minLaneGapZ)
            {
                lane = candidate;
                return true;
            }
        }

        lane = 0;
        return false;
    }

    private void RecycleBehind()
    {
        float behindLimit = TargetZ() - despawnBehindDistance;

        for (int i = active.Count - 1; i >= 0; i--)
        {
            ActiveCar car = active[i];
            if (car.go == null || car.go.transform.position.z < behindLimit)
            {
                if (car.go != null) ReturnToPool(car.prefabIndex, car.go);
                active.RemoveAt(i);
            }
        }
    }

    private void SpawnCar(int prefabIndex, int lane, float z, float speedUnits)
    {
        GameObject prefab = trafficPrefabs[prefabIndex];
        if (prefab == null) return;

        GameObject go = GetFromPool(prefabIndex, prefab);
        go.transform.SetParent(container, false);
        go.transform.position = new Vector3(carController.GetLaneCenterX(lane), spawnY, z);
        go.transform.rotation = Quaternion.Euler(0f, facingYaw, 0f);
        go.SetActive(true);

        active.Add(new ActiveCar
        {
            go = go,
            prefabIndex = prefabIndex,
            speedUnits = speedUnits
        });
    }

    private GameObject GetFromPool(int prefabIndex, GameObject prefab)
    {
        if (!pools.TryGetValue(prefabIndex, out Queue<GameObject> pool))
        {
            pool = new Queue<GameObject>();
            pools[prefabIndex] = pool;
        }

        return pool.Count > 0 ? pool.Dequeue() : Instantiate(prefab, container);
    }

    private void ReturnToPool(int prefabIndex, GameObject go)
    {
        go.SetActive(false);

        if (!pools.TryGetValue(prefabIndex, out Queue<GameObject> pool))
        {
            pool = new Queue<GameObject>();
            pools[prefabIndex] = pool;
        }

        pool.Enqueue(go);
    }
}
