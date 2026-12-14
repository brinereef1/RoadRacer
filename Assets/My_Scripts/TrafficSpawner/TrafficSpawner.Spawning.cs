using System.Collections.Generic;
using UnityEngine;

public partial class TrafficSpawner
{
    private void FillOncoming()
    {
        int oncomingLanes = FirstSameLane;
        if (!twoWayTraffic || oncomingLanes <= 0) return;

        float playerMs = carController.CurrentSpeedKmph * KmphToUnits;
        float aheadLimit = TargetZ() + Mathf.Max(oncomingSpawnAhead, playerMs * spawnAheadSeconds);
        float density = Mathf.Max(0.1f, levels[levelIndex].spawnDensity);

        nextOncomingZ = Mathf.Max(nextOncomingZ, TargetZ() + oncomingMinSpawnAhead);

        while (nextOncomingZ <= aheadLimit)
        {
            int lane = Random.Range(0, oncomingLanes);
            if (IsSpawnClear(carController.GetLaneCenterX(lane), nextOncomingZ))
            {
                float kmph = Random.Range(oncomingSpeedKmph.x, oncomingSpeedKmph.y);
                SpawnCar(PickPrefabIndex(), lane, nextOncomingZ, kmph * KmphToUnits, Archetype.Normal, -1);
            }
            nextOncomingZ += RollSpawnGap(oncomingSpawnGapZ, density);
        }
    }

    private void FillAhead()
    {
        FillOncoming();

        float playerMs = carController.CurrentSpeedKmph * KmphToUnits;
        float aheadLimit = TargetZ() + Mathf.Max(spawnAheadDistance, playerMs * spawnAheadSeconds);
        float density = Mathf.Max(0.1f, levels[levelIndex].spawnDensity);

        while (nextSpawnZ <= aheadLimit)
        {
            if (Random.value < formationChance && TrySpawnFormation(nextSpawnZ))
            {
                nextSpawnZ += RollSpawnGap(formationRecovery, density);
                continue;
            }

            if (TryPickLane(nextSpawnZ, out int lane))
            {
                Archetype type = RollArchetype();
                SpawnCar(PickPrefabIndex(), lane, nextSpawnZ, RollSpeed(type), type);
            }
            nextSpawnZ += RollSpawnGap(spawnGapZ, density);
        }
    }

    private static float RollSpawnGap(Vector2 range, float density)
    {
        float gap = Random.Range(range.x, range.y) / density;
        // A zero or negative gap would leave the fill loop stuck behind its target.
        return gap > 0f ? gap : 1f;
    }

    private bool TrySpawnFormation(float z)
    {
        int laneCount = carController.LaneCount;
        int firstLane = FirstSameLane;
        int sameLanes = laneCount - firstLane;
        if (sameLanes < 2) return false;
        if (sameLanes == 2) return TrySpawnTandem(firstLane, z);

        int openLaneCount = Mathf.Clamp(Random.Range(formationOpenLanes.x, formationOpenLanes.y + 1), 1, sameLanes - 1);
        int openStart = Random.Range(firstLane, laneCount - openLaneCount + 1);
        float baseKmph = Random.Range(trafficSpeedKmph.x, trafficSpeedKmph.y);
        int spawned = 0;

        for (int lane = firstLane; lane < laneCount; lane++)
        {
            if (lane >= openStart && lane < openStart + openLaneCount) continue;

            float spawnZ = z + Random.Range(0f, formationStagger);
            if (!IsSpawnClear(carController.GetLaneCenterX(lane), spawnZ)) continue;

            float speed = baseKmph * Random.Range(0.95f, 1.05f) * KmphToUnits;
            ActiveCar trafficCar = SpawnCar(PickPrefabIndex(), lane, spawnZ, speed, Archetype.Normal);
            if (trafficCar == null) continue;

            trafficCar.aggressive = false;
            trafficCar.changesLeft = 0;
            spawned++;

            bool besideGap = lane == openStart - 1 || lane == openStart + openLaneCount;
            if (laneChangesActive && openLaneCount >= 2 && besideGap && Random.value < gapCloserChance)
            {
                trafficCar.changesLeft = 1;
                trafficCar.nextChangeTimer = Random.Range(0.5f, 1.5f);
                trafficCar.preferLane = lane < openStart ? lane + 1 : lane - 1;
            }
        }
        return spawned > 0;
    }

    private bool TrySpawnTandem(int firstLane, float z)
    {
        // Put both cars in one lane so there is a route past the pair.
        int laneOffset = Random.Range(0, 2);
        int lane = firstLane + laneOffset;
        float laneX = carController.GetLaneCenterX(lane);
        float passingX = carController.GetLaneCenterX(firstLane + 1 - laneOffset);
        float frontZ = z + Mathf.Max(minLaneGapZ, carLength) + Random.Range(0f, formationStagger);
        if (!IsSpawnClear(laneX, z) || !IsSpawnClear(laneX, frontZ) ||
            !IsSpawnClear(passingX, z) || !IsSpawnClear(passingX, frontZ)) return false;

        int frontPrefab = PickPrefabIndex();
        int rearPrefab = PickPrefabIndex();
        if (trafficPrefabs[frontPrefab] == null || trafficPrefabs[rearPrefab] == null) return false;

        float speed = Random.Range(trafficSpeedKmph.x, trafficSpeedKmph.y) * KmphToUnits;
        ActiveCar front = SpawnCar(frontPrefab, lane, frontZ, speed, Archetype.Normal);
        ActiveCar rear = SpawnCar(rearPrefab, lane, z, speed, Archetype.Normal);
        front.aggressive = rear.aggressive = false;
        front.changesLeft = rear.changesLeft = 0;
        return true;
    }

    private bool TryPickLane(float spawnZ, out int lane)
    {
        for (int attempt = 0; attempt < 8; attempt++)
        {
            int candidate = Random.Range(FirstSameLane, carController.LaneCount);
            if (IsSpawnClear(carController.GetLaneCenterX(candidate), spawnZ))
            {
                lane = candidate;
                return true;
            }
        }
        lane = 0;
        return false;
    }

    private bool IsSpawnClear(float laneX, float z)
    {
        float overlap = Overlap;
        for (int i = 0; i < active.Count; i++)
        {
            ActiveCar o = active[i];
            if (o.go == null) continue;

            bool inLane = Mathf.Abs(o.x - laneX) < overlap || (o.changing && Mathf.Abs(o.endX - laneX) < overlap);
            if (inLane && Mathf.Abs(o.z - z) < minLaneGapZ) return false;
        }
        return true;
    }

    private void RecycleDistantTraffic()
    {
        float behindLimit = TargetZ() - despawnBehindDistance;
        float maxSpeed = Mathf.Max(carController.TopSpeedKmph, carController.NitrousTopSpeedKmph);
        float spawnRange = Mathf.Max(spawnAheadDistance, maxSpeed * KmphToUnits * spawnAheadSeconds);
        float aheadLimit = TargetZ() + 3f * spawnRange + minLaneGapZ + formationStagger;

        for (int i = active.Count - 1; i >= 0; i--)
        {
            ActiveCar car = active[i];
            if (car.go != null && car.z >= behindLimit && (car.dir < 0 || car.z <= aheadLimit)) continue;

            if (car.go != null)
            {
                StopRearIndicators(car);
                car.go.SetActive(false);
                car.pool.Enqueue(car.go);
            }
            car.go = null;
            freeStates.Push(car);
            active.RemoveAt(i);
        }
    }

    private ActiveCar SpawnCar(int prefabIndex, int lane, float z, float speedUnits, Archetype type, int dir = 1)
    {
        GameObject prefab = prefabIndex == autoPrefabIndex
            ? autoVariants[Random.Range(0, autoVariants.Count)]
            : trafficPrefabs[prefabIndex];
        if (prefab == null) return null;

        Queue<GameObject> pool = GetPool(prefab);
        GameObject go;
        if (pool.Count > 0)
        {
            go = pool.Dequeue();
        }
        else
        {
            go = Instantiate(prefab, container);
            foreach (AudioSource source in go.GetComponentsInChildren<AudioSource>(true))
            {
                source.volume *= AudioManager.SfxGain;
                AudioManager.SetSourcePitch(source, source.pitch);
            }
        }

        TrafficLevel level = levels[levelIndex];
        bool canChange = dir > 0 && type != Archetype.Slow && level.laneChangesPerCar.y > 0;

        ActiveCar c = freeStates.Count > 0 ? freeStates.Pop() : new ActiveCar();
        c.go = go;
        c.dir = dir;
        c.prefabIndex = prefabIndex;
        c.pool = pool;
        c.type = type;
        c.x = carController.GetLaneCenterX(lane);
        c.z = z;
        c.cruise = speedUnits;
        c.speed = speedUnits;
        c.lane = lane;
        c.blocked = false;
        c.cuttingIn = false;
        c.changing = false;
        c.changeT = 0f;
        c.startX = c.endX = c.x;
        c.nextChangeTimer = 0f;
        c.triggerTTC = Random.Range(triggerTime.x, triggerTime.y);
        c.signalling = false;
        c.preferLane = -1;
        c.yielding = false;
        c.yieldMode = YieldMode.None;
        c.yieldTimer = 0f;
        c.crashed = false;
        c.joltAngles = Vector3.zero;
        c.box = go.GetComponentInChildren<BoxCollider>(true);
        CacheRearIndicators(c, go);
        c.aggressive = canChange && Random.value < level.cutInChance;
        c.changesLeft = canChange && Random.value < level.laneChangeChance
            ? Random.Range(level.laneChangesPerCar.x, level.laneChangesPerCar.y + 1)
            : 0;

        ApplyTransform(c);
        go.SetActive(true);
        active.Add(c);
        return c;
    }

    private bool IsFrequentVehicle(GameObject prefab)
    {
        if (prefab == null || string.IsNullOrWhiteSpace(frequentVehicleName)) return false;

        string prefabName = prefab.name.Trim();
        string target = frequentVehicleName.Trim();
        return prefabName.Equals(target, System.StringComparison.OrdinalIgnoreCase) ||
               prefabName.StartsWith(target, System.StringComparison.OrdinalIgnoreCase);
    }

    private void RebuildPrefabWeights()
    {
        prefabWeights = new float[trafficPrefabs.Length];
        prefabWeightTotal = 0f;
        weightedForName = frequentVehicleName;
        weightedForValue = frequentVehicleWeight;
        bool foundFrequentVehicle = false;

        for (int i = 0; i < trafficPrefabs.Length; i++)
        {
            bool frequent = IsFrequentVehicle(trafficPrefabs[i]);
            prefabWeights[i] = frequent ? Mathf.Max(1f, frequentVehicleWeight) : 1f;
            prefabWeightTotal += prefabWeights[i];

            if (frequent) foundFrequentVehicle = true;
        }

        if (!foundFrequentVehicle && !string.IsNullOrWhiteSpace(frequentVehicleName))
        {
            Debug.LogWarning($"TrafficSpawner: no traffic prefab is named '{frequentVehicleName}', so no vehicle is spawned more often. " +
                             "Check the prefab names in Traffic Prefabs.", this);
        }
    }

    private int PickPrefabIndex()
    {
        if (prefabWeights == null || prefabWeights.Length != trafficPrefabs.Length ||
            weightedForName != frequentVehicleName || !Mathf.Approximately(weightedForValue, frequentVehicleWeight))
            RebuildPrefabWeights();

        float roll = Random.value * prefabWeightTotal;
        for (int i = 0; i < prefabWeights.Length; i++)
        {
            roll -= prefabWeights[i];
            if (roll <= 0f) return i;
        }

        return prefabWeights.Length - 1;
    }

    private Queue<GameObject> GetPool(GameObject prefab)
    {
        if (!pools.TryGetValue(prefab, out Queue<GameObject> pool))
        {
            pool = new Queue<GameObject>();
            pools[prefab] = pool;
        }
        return pool;
    }

    private Archetype RollArchetype()
    {
        float r = Random.value;
        if (r < slowChance) return Archetype.Slow;
        if (r < slowChance + fastChance) return Archetype.Fast;
        return Archetype.Normal;
    }

    private float RollSpeed(Archetype t)
    {
        float kmph;
        switch (t)
        {
            case Archetype.Slow:
                kmph = Random.Range(slowSpeedKmph.x, slowSpeedKmph.y);
                break;
            case Archetype.Fast:
                kmph = Random.Range(fastSpeedKmph.x, fastSpeedKmph.y);
                kmph = Mathf.Max(kmph, carController.CurrentSpeedKmph * fastPlayerRatio);
                kmph = Mathf.Min(kmph, carController.NitrousTopSpeedKmph * 0.9f);
                break;
            default:
                kmph = Random.Range(trafficSpeedKmph.x, trafficSpeedKmph.y);
                break;
        }
        return kmph * KmphToUnits;
    }
}
