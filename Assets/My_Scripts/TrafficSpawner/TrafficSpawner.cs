using System.Collections.Generic;
using UnityEngine;

public partial class TrafficSpawner : MonoBehaviour
{
    [System.Serializable]
    public class TrafficLevel
    {
        public string label = "Level";
        public float startDistance;
        [Min(0.1f)] public float spawnDensity = 1f;
        [Range(0f, 1f)] public float laneChangeChance;
        public Vector2Int laneChangesPerCar;
        [Range(0f, 1f)] public float cutInChance;
    }

    [Header("Traffic")]
    [SerializeField] private GameObject[] trafficPrefabs;

    [Header("Vehicle Frequency")]
    [SerializeField] private string frequentVehicleName = "AUTO";
    [Min(1f)] [SerializeField] private float frequentVehicleWeight = 4f;
    [Tooltip("Traffic prefabs named exactly like the menu vehicles. The selected vehicle replaces the AUTO traffic entry.")]
    [SerializeField] private GameObject[] autoReplacementPrefabs;
    private GameObject selectedAutoPrefab;
    private int autoPrefabIndex = -1;
    [SerializeField] private Transform target;
    [SerializeField] private float spawnY = 0f;
    [SerializeField] private float facingYaw = 0f;

    [Header("Levels (startDistance = player car Z)")]
    [SerializeField] private TrafficLevel[] levels =
    {
        new TrafficLevel { label = "Level 1", startDistance = 0f,    spawnDensity = 0.6f,  laneChangeChance = 0f,    laneChangesPerCar = new Vector2Int(0, 0), cutInChance = 0f },
        new TrafficLevel { label = "Level 2", startDistance = 600f,  spawnDensity = 0.85f, laneChangeChance = 0f,    laneChangesPerCar = new Vector2Int(0, 0), cutInChance = 0f },
        new TrafficLevel { label = "Level 3", startDistance = 1400f, spawnDensity = 1.1f,  laneChangeChance = 0.35f, laneChangesPerCar = new Vector2Int(1, 1), cutInChance = 0f },
        new TrafficLevel { label = "Level 4", startDistance = 2400f, spawnDensity = 1.5f,  laneChangeChance = 0.6f,  laneChangesPerCar = new Vector2Int(1, 3), cutInChance = 0.25f },
        new TrafficLevel { label = "Level 5", startDistance = 3600f, spawnDensity = 2f,    laneChangeChance = 0.85f, laneChangesPerCar = new Vector2Int(2, 4), cutInChance = 0.5f }
    };

    [Header("Spawn")]
    [SerializeField] private float spawnAheadDistance = 80f;
    [SerializeField] private float spawnAheadSeconds = 4f;
    [SerializeField] private float despawnBehindDistance = 20f;
    [SerializeField] private Vector2 spawnGapZ = new Vector2(15f, 35f);
    [SerializeField] private float minLaneGapZ = 12f;

    [Header("Two-Way Traffic")]
    [SerializeField] private bool twoWayTraffic = true;
    [Min(0)] [SerializeField] private int oncomingLaneCount = 2;
    [SerializeField] private Vector2 oncomingSpeedKmph = new Vector2(40f, 80f);
    [SerializeField] private Vector2 oncomingSpawnGapZ = new Vector2(35f, 80f);
    [Min(0f)] [SerializeField] private float oncomingSpawnAhead = 180f;
    [Min(0f)] [SerializeField] private float oncomingMinSpawnAhead = 90f;

    [Header("Speed (km/h)")]
    [SerializeField] private Vector2 trafficSpeedKmph = new Vector2(20f, 55f);
    [Range(0f, 1f)] [SerializeField] private float slowChance = 0.15f;
    [SerializeField] private Vector2 slowSpeedKmph = new Vector2(20f, 35f);
    [Range(0f, 1f)] [SerializeField] private float fastChance = 0.25f;
    [SerializeField] private Vector2 fastSpeedKmph = new Vector2(70f, 110f);
    [Range(0f, 1.2f)] [SerializeField] private float fastPlayerRatio = 0.85f;

    [Header("Following")]
    [SerializeField] private float carLength = 4.5f;
    [SerializeField] private float minFollowGap = 3f;
    [SerializeField] private float headwayTime = 1f;
    [SerializeField] private float brakeDecel = 8f;
    [SerializeField] private float accel = 4f;
    [Range(0.3f, 1f)] [SerializeField] private float lateralOverlapFactor = 0.85f;

    [Header("Lane Change")]
    [SerializeField] private float laneChangeDuration = 1.2f;
    [SerializeField] private float maxLaneChangeYaw = 12f;
    [SerializeField] private Vector2 laneChangeCooldown = new Vector2(2f, 6f);
    [SerializeField] private Vector2 signalTime = new Vector2(0.4f, 0.8f);
    [SerializeField] private float signalYaw = 3f;
    [SerializeField] private float clearAhead = 14f;
    [SerializeField] private float clearBehind = 10f;
    [SerializeField] private float closingTime = 2f;
    [SerializeField] private float playerClearance = 20f;
    [SerializeField] private Vector2 triggerTime = new Vector2(1.6f, 3f);
    [SerializeField] private float baseTriggerDistance = 25f;
    [SerializeField] private float maxTriggerDistance = 70f;
    [SerializeField] private float minTriggerDistance = 8f;

    [Header("Rear Turn Indicators")]
    [SerializeField] private string rearLeftIndicatorName = "RearLeft";
    [SerializeField] private string rearRightIndicatorName = "RearRight";
    [Min(0.05f)] [SerializeField] private float indicatorBlinkInterval = 0.45f;
    [SerializeField] private Color rearRunningLightColor = Color.red;
    [SerializeField] private Color rearTurnIndicatorColor = new Color(1f, 0.72f, 0.05f, 1f);
    [Min(0f)] [SerializeField] private float rearLampEmissionMultiplier = 2.5f;
    [SerializeField] private bool warnIfRearIndicatorsMissing = true;

    [Header("Lane Change Range (near the player only)")]
    [SerializeField] private bool onlyNearPlayerChangeLanes = true;
    [Min(0f)] [SerializeField] private float laneChangeRangeAhead = 70f;
    [Min(0f)] [SerializeField] private float laneChangeRangeAheadSeconds = 2.5f;
    [Min(0f)] [SerializeField] private float laneChangeRangeBehind = 10f;

    [Header("Cut-In")]
    [SerializeField] private float minCutInDistance = 10f;
    [SerializeField] private float cutInMaxDistance = 60f;
    [SerializeField] private float playerReactionTime = 0.5f;
    [SerializeField] private Vector2 cutInCooldown = new Vector2(2f, 5f);
    [SerializeField] private int maxSimultaneousCutIns = 1;

    [Header("Formations")]
    [Range(0f, 1f)] [SerializeField] private float formationChance = 0.2f;
    [SerializeField] private Vector2Int formationOpenLanes = new Vector2Int(1, 2);
    [SerializeField] private float formationStagger = 6f;
    [SerializeField] private Vector2 formationRecovery = new Vector2(25f, 45f);
    [Range(0f, 1f)] [SerializeField] private float gapCloserChance = 0.35f;

    [Header("Wall Avoidance")]
    [SerializeField] private bool enableWallAvoidance = true;
    [SerializeField] private float playerSteerSpeed = 8f;
    [SerializeField] private bool preferSpeedUp = true;
    [SerializeField] private float yieldAccel = 6f;
    [SerializeField] private float yieldBrake = 9f;
    [SerializeField] private float yieldMaxDuration = 5f;

    private const float KmphToUnits = 1000f / 3600f;
    private const float JoltPitch = 3f;
    private const float JoltYaw = 2.5f;
    private const float WallLookAheadTime = 4f;
    private const float WallBandTime = 0.9f;
    private const float WallMinCatchTime = 0.8f;
    private const float WallPatience = 1.2f;
    private const float PlayerReactionDelay = 0.35f;
    private const float YieldMargin = 1.3f;

    private static readonly float[] SpeedUpFactors = { 0.8f, 0.9f, 1f, 1.1f };
    private static readonly float[] BrakeFactors = { 0.7f, 0.5f, 0.3f, 0.1f };
    private static readonly System.Comparison<WallThreat> ThreatOrder = (a, b) => a.ttc.CompareTo(b.ttc);

    public struct TrafficBox
    {
        public BoxCollider box;
        public float speed;
        public bool oncoming;
    }

    private enum Archetype { Normal, Slow, Fast }
    private enum YieldMode { None, SpeedUp, Brake, LaneChange }

    private struct WallThreat
    {
        public ActiveCar car;
        public float ttc;
        public int mask;
    }

    private class ActiveCar
    {
        public GameObject go;
        public int dir = 1;
        public int prefabIndex;
        public Archetype type;
        public float x, z;
        public float cruise;
        public float speed;
        public int lane;
        public bool blocked;
        public bool aggressive;
        public bool cuttingIn;
        public bool changing;
        public float changeT;
        public float startX, endX;
        public float nextChangeTimer;
        public float triggerTTC;
        public int changesLeft;
        public int preferLane;
        public bool signalling;
        public float signalTimer;
        public int pendingLane;
        public float pendingX;
        public bool pendingCut;
        public float signalDir;
        public bool yielding;
        public YieldMode yieldMode;
        public float yieldSpeed;
        public float yieldTimer;
        public bool crashed;
        public BoxCollider box;
        public Vector3 joltAngles;
        public float joltTime;
        public float crashDecel;
        public RearLampVisual rearLeftIndicator;
        public RearLampVisual rearRightIndicator;
        public SpriteRenderer[] replacementTurnGlows;
        public RearLampVisual frontLeftIndicator;
        public RearLampVisual frontRightIndicator;
        public int indicatorDirection;
        public float indicatorTimer;
        public bool indicatorLit;
    }

    private sealed class RearLampVisual
    {
        public Transform root;
        public Light[] lights;
        public Renderer[] renderers;
        public MaterialPropertyBlock propertyBlock;
        public Color[] originalLightColors;
        public bool[] originalLightStates;
    }

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private Sprite replacementTurnSprite;
    private Texture2D replacementTurnTexture;
    private Camera indicatorCamera;

    private void OnDestroy()
    {
        if (replacementTurnSprite != null) Destroy(replacementTurnSprite);
        if (replacementTurnTexture != null) Destroy(replacementTurnTexture);
    }

    private readonly Dictionary<int, Queue<GameObject>> pools = new Dictionary<int, Queue<GameObject>>();
    private float[] prefabWeights;
    private float prefabWeightTotal;
    private string weightedForName;
    private float weightedForValue;
    private readonly HashSet<int> warnedIndicatorPrefabs = new HashSet<int>();
    private readonly List<ActiveCar> active = new List<ActiveCar>();
    private readonly Stack<ActiveCar> freeStates = new Stack<ActiveCar>();
    private readonly List<WallThreat> threats = new List<WallThreat>();
    private readonly List<WallThreat> trial = new List<WallThreat>();
    private Transform container;
    private CarController carController;
    private float nextSpawnZ;
    private float nextOncomingZ;
    private float laneWidth = 3f;
    private float playerX, playerZ, playerSpeed;
    private int playerLane;
    private bool playerSettled;
    private float cutInCooldownTimer;
    private int levelIndex;
    private bool laneChangesActive;
    private bool playerCrashed;
    private readonly ActiveCar playerProxy = new ActiveCar();

    public int CurrentLevel => levelIndex + 1;

    private int FirstSameLane => twoWayTraffic
        ? Mathf.Clamp(oncomingLaneCount, 0, Mathf.Max(0, carController.LaneCount - 1))
        : 0;

    private float Overlap => laneWidth * lateralOverlapFactor;
    private float TargetZ() => target != null ? target.position.z : 0f;

    private void Start()
    {
        if (trafficPrefabs == null || trafficPrefabs.Length == 0)
        {
            Debug.LogError("TrafficSpawner: assign at least one traffic prefab.", this);
            enabled = false;
            return;
        }

        if (levels == null || levels.Length == 0)
        {
            Debug.LogError("TrafficSpawner: add at least one level.", this);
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

        if (target == null || carController == null)
        {
            Debug.LogError("TrafficSpawner: no target / CarController found.", this);
            enabled = false;
            return;
        }

        if (autoReplacementPrefabs != null)
        {
            string selectedName = MainMenuUIManager.SelectedVehicleName;
            foreach (GameObject candidate in autoReplacementPrefabs)
            {
                if (candidate == null || candidate.name != selectedName) continue;
                selectedAutoPrefab = candidate;
                autoPrefabIndex = System.Array.FindIndex(trafficPrefabs, prefab =>
                    prefab != null && string.Equals(prefab.name.Trim(), "AUTO", System.StringComparison.OrdinalIgnoreCase));
                break;
            }
        }

        container = new GameObject("TrafficCars").transform;
        container.SetParent(transform, false);

        if (carController.LaneCount > 1)
            laneWidth = Mathf.Abs(carController.GetLaneCenterX(1) - carController.GetLaneCenterX(0));

        nextSpawnZ = TargetZ() + spawnGapZ.x;
        nextOncomingZ = TargetZ() + oncomingMinSpawnAhead;
    }

    private void Update()
    {
        levelIndex = ResolveLevel();
        laneChangesActive = levels[levelIndex].laneChangesPerCar.y > 0;

        float dt = Time.deltaTime;
        if (dt > 0f) UpdateTraffic(dt);
        FillAhead();
        RecycleDistantTraffic();
    }

    public void GetTrafficBoxes(List<TrafficBox> list)
    {
        list.Clear();
        for (int i = 0; i < active.Count; i++)
        {
            ActiveCar c = active[i];
            if (c.go == null || c.box == null) continue;
            list.Add(new TrafficBox { box = c.box, speed = c.speed, oncoming = c.dir < 0 });
        }
    }

    public void BumpCar(BoxCollider hit, float pushSpeed)
    {
        BumpCar(hit, pushSpeed, new Vector3(JoltPitch, Random.value < 0.5f ? -JoltYaw : JoltYaw, 0f));
    }

    public void BumpCar(BoxCollider hit, float pushSpeed, Vector3 angles)
    {
        ActiveCar c = FindCar(hit.transform);
        if (c == null) return;

        c.speed += pushSpeed;
        c.joltAngles = angles;
        c.joltTime = 0f;
    }

    public Transform GetVehicleRoot(BoxCollider hit) => FindCar(hit.transform)?.go.transform;

    public void OnPlayerCrash(BoxCollider hit, float decel, bool stopImmediately = false, float forwardSeparation = 0f)
    {
        playerCrashed = true;
        if (hit == null) return;

        ActiveCar c = FindCar(hit.transform);
        if (c == null) return;

        c.crashed = true;
        c.joltAngles = Vector3.zero;
        c.crashDecel = stopImmediately ? 0f : decel;
        StopRearIndicators(c);

        if (stopImmediately)
        {
            c.z += Mathf.Max(0f, forwardSeparation);
            c.speed = 0f;
        }

        c.changing = false;
        c.changeT = 0f;
        c.startX = c.endX = c.x;
        c.signalling = false;
        c.signalTimer = 0f;
        c.cuttingIn = false;
        c.pendingCut = false;
        c.aggressive = false;
        c.changesLeft = 0;
        c.yielding = false;
        c.yieldMode = YieldMode.None;
        c.yieldTimer = 0f;

        ApplyTransform(c);
    }

    public void SetTrafficAudioPaused(bool paused)
    {
        for (int i = 0; i < active.Count; i++)
        {
            ActiveCar c = active[i];
            if (c == null || c.go == null) continue;

            foreach (AudioSource source in c.go.GetComponentsInChildren<AudioSource>(true))
            {
                if (paused) source.Pause();
                else source.UnPause();
            }
        }
    }

    public void OnPlayerResume(BoxCollider hit)
    {
        playerCrashed = false;
        if (hit == null) return;

        ActiveCar c = FindCar(hit.transform);
        if (c == null) return;

        StopRearIndicators(c);
        c.go.SetActive(false);
        GetPool(c.prefabIndex).Enqueue(c.go);
        c.go = null;
        freeStates.Push(c);
        active.Remove(c);
    }

    private ActiveCar FindCar(Transform t)
    {
        for (int i = 0; i < active.Count; i++)
        {
            ActiveCar c = active[i];
            if (c.go != null && (t == c.go.transform || t.IsChildOf(c.go.transform))) return c;
        }
        return null;
    }

    private int ResolveLevel()
    {
        int best = 0;
        float z = TargetZ();
        for (int i = 0; i < levels.Length; i++)
            if (levels[i].startDistance <= z) best = i;
        return best;
    }

    private void UpdateTraffic(float dt)
    {
        playerX = target.position.x;
        playerZ = target.position.z;
        playerSpeed = carController.CurrentSpeedKmph * KmphToUnits;
        playerLane = NearestLane(playerX);
        playerSettled = Mathf.Abs(playerX - carController.GetLaneCenterX(playerLane)) < laneWidth * 0.3f;
        if (cutInCooldownTimer > 0f) cutInCooldownTimer -= dt;

        playerProxy.x = playerX;
        playerProxy.z = playerZ;
        playerProxy.speed = playerSpeed;

        if (enableWallAvoidance && !playerCrashed) UpdateWallAvoidance(dt);

        for (int i = 0; i < active.Count; i++)
        {
            ActiveCar c = active[i];
            if (c.go == null) continue;
            // CollisionHandler animates both locked vehicles from their contact poses.
            if (playerCrashed && (!c.crashed || c.crashDecel == 0f)) continue;
            UpdateSpeed(c, dt);
            UpdateLaneChange(c, dt);
            UpdateRearIndicatorBlink(c, dt);
        }

        for (int i = 0; i < active.Count; i++)
        {
            ActiveCar c = active[i];
            if (c.go == null) continue;
            if (playerCrashed && (!c.crashed || c.crashDecel == 0f)) continue;
            c.z += c.dir * c.speed * dt;
            ApplyTransform(c);
        }
    }

    private ActiveCar FindLeader(ActiveCar c, out float gap)
    {
        ActiveCar leader = null;
        gap = float.MaxValue;
        float overlap = Overlap;

        for (int i = 0; i < active.Count; i++)
        {
            ActiveCar otherCar = active[i];
            if (otherCar == c || otherCar.go == null || otherCar.dir != c.dir) continue;

            float ahead = (otherCar.z - c.z) * c.dir;
            if (ahead <= 0f) continue;
            if (Mathf.Abs(otherCar.x - c.x) >= overlap) continue;

            float candidateGap = ahead - carLength;
            if (candidateGap < gap)
            {
                gap = candidateGap;
                leader = otherCar;
            }
        }

        if (c.dir > 0 && playerProxy.z > c.z && Mathf.Abs(playerProxy.x - c.x) < overlap)
        {
            float candidateGap = playerProxy.z - c.z - carLength;
            if (candidateGap < gap)
            {
                gap = candidateGap;
                leader = playerProxy;
            }
        }
        return leader;
    }

    private void UpdateSpeed(ActiveCar c, float dt)
    {
        bool yieldSpeed = c.yielding && (c.yieldMode == YieldMode.SpeedUp || c.yieldMode == YieldMode.Brake);
        float targetSpeed = c.crashed ? 0f : (yieldSpeed ? c.yieldSpeed : c.cruise);
        c.blocked = false;

        ActiveCar leader = FindLeader(c, out float gap);
        if (leader != null)
        {
            float closing = Mathf.Max(0f, c.speed - leader.speed);
            float safeGap = minFollowGap + c.speed * headwayTime + closing * closing / (2f * brakeDecel);

            if (gap < safeGap)
            {
                float k = Mathf.InverseLerp(minFollowGap, safeGap, gap);
                targetSpeed = Mathf.Min(targetSpeed, leader.speed * k);
                c.blocked = targetSpeed < c.cruise - 0.1f;
            }
        }

        float rate = c.crashed
            ? c.crashDecel
            : yieldSpeed
                ? (targetSpeed < c.speed ? yieldBrake : yieldAccel)
                : (targetSpeed < c.speed ? brakeDecel : accel);
        c.speed = Mathf.MoveTowards(c.speed, targetSpeed, rate * dt);

        if (leader != null)
            c.speed = Mathf.Min(c.speed, leader.speed + Mathf.Max(0f, gap - 0.2f) / dt);

        c.speed = Mathf.Max(0f, c.speed);
    }

    private void ApplyTransform(ActiveCar c)
    {
        float yaw = facingYaw + (c.dir < 0 ? 180f : 0f);

        if (c.changing)
        {
            float t = Mathf.Clamp01(c.changeT);
            float dxdt = (c.endX - c.startX) * 6f * t * (1f - t) / laneChangeDuration;
            float angle = Mathf.Atan2(dxdt, Mathf.Max(c.speed, 1f)) * Mathf.Rad2Deg;
            yaw += Mathf.Clamp(angle, -maxLaneChangeYaw, maxLaneChangeYaw);
        }
        else if (c.signalling)
        {
            yaw += c.signalDir * signalYaw * (0.5f + 0.5f * Mathf.Sin(Time.time * 22f));
        }

        Vector3 angles = new Vector3(0f, yaw, 0f);
        if (c.joltAngles != Vector3.zero)
        {
            c.joltTime += Time.deltaTime;
            float env = Mathf.Exp(-5f * c.joltTime);
            if (env < 0.01f)
            {
                c.joltAngles = Vector3.zero;
            }
            else
            {
                angles.x += env * c.joltAngles.x * Mathf.Sin(c.joltTime * 22f);
                angles.y += env * c.joltAngles.y * Mathf.Sin(c.joltTime * 15f);
                angles.z += env * c.joltAngles.z * Mathf.Sin(c.joltTime * 18f);
            }
        }

        c.go.transform.SetPositionAndRotation(new Vector3(c.x, spawnY, c.z), Quaternion.Euler(angles));
        FaceReplacementTurnGlows(c);
    }

}
