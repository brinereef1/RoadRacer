using System.Collections.Generic;
using UnityEngine;

public class TrafficSpawner : MonoBehaviour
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
    [Tooltip("Traffic prefabs whose name is this (or starts with this, case does not matter, e.g. AUTO, Auto_01, AUTO (1)) appear more often than the others.")]
    [SerializeField] private string frequentVehicleName = "AUTO";
    [Tooltip("How many times more often than a normal vehicle the frequent vehicle is picked. 1 = same as the others, 4 = four times as often.")]
    [Min(1f)] [SerializeField] private float frequentVehicleWeight = 4f;
    [Tooltip("Prints which prefabs were matched and the expected share, and then the real share every 50 spawns, so you can check the setting.")]
    [SerializeField] private bool logFrequentVehicleShare = true;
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
    [Tooltip("The left lanes carry oncoming traffic that drives toward the player. The remaining lanes on the right drive in the same direction as the player.")]
    [SerializeField] private bool twoWayTraffic = true;
    [Tooltip("How many lanes, counted from the left, carry oncoming traffic.")]
    [Min(0)] [SerializeField] private int oncomingLaneCount = 2;
    [Tooltip("Speed range of oncoming cars (km/h). The player closes in at this speed PLUS their own speed.")]
    [SerializeField] private Vector2 oncomingSpeedKmph = new Vector2(40f, 80f);
    [Tooltip("Distance (meters) between oncoming cars as they are spawned ahead of the player. Divided by the level's spawn density.")]
    [SerializeField] private Vector2 oncomingSpawnGapZ = new Vector2(35f, 80f);
    [Tooltip("Oncoming cars appear this far ahead (meters) or further. They come at you fast, so this is larger than the normal spawn distance.")]
    [Min(0f)] [SerializeField] private float oncomingSpawnAhead = 180f;
    [Tooltip("Oncoming cars never appear closer than this to the player (meters).")]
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
    [Tooltip("Exact child name for the vehicle's rear-left indicator GameObject.")]
    [SerializeField] private string rearLeftIndicatorName = "RearLeft";
    [Tooltip("Exact child name for the vehicle's rear-right indicator GameObject.")]
    [SerializeField] private string rearRightIndicatorName = "RearRight";
    [Tooltip("Seconds between indicator on/off changes. Lower values blink faster.")]
    [Min(0.05f)] [SerializeField] private float indicatorBlinkInterval = 0.45f;
    [Tooltip("Rear light colour during normal driving and after a lane change.")]
    [SerializeField] private Color rearRunningLightColor = Color.red;
    [Tooltip("Amber/yellow colour used by the active turn indicator.")]
    [SerializeField] private Color rearTurnIndicatorColor = new Color(1f, 0.72f, 0.05f, 1f);
    [Tooltip("Emission brightness multiplier for indicator meshes that use an emission colour.")]
    [Min(0f)] [SerializeField] private float rearLampEmissionMultiplier = 2.5f;
    [Tooltip("Print one warning per traffic prefab if either rear indicator child cannot be found.")]
    [SerializeField] private bool warnIfRearIndicatorsMissing = true;

    [Header("Lane Change Range (near the player only)")]
    [Tooltip("When on, only traffic close to the player's car is allowed to start a lane change (including cut-ins). Cars further away just keep driving in their lane until the player gets near.")]
    [SerializeField] private bool onlyNearPlayerChangeLanes = true;
    [Tooltip("Cars up to this many meters AHEAD of the player may change lanes. The larger of this and the seconds value below is used.")]
    [Min(0f)] [SerializeField] private float laneChangeRangeAhead = 70f;
    [Tooltip("Same range expressed as seconds of travel at the player's current speed, so the zone grows when the player is faster.")]
    [Min(0f)] [SerializeField] private float laneChangeRangeAheadSeconds = 2.5f;
    [Tooltip("Cars up to this many meters BEHIND the player may still change lanes (e.g. one the player is overtaking).")]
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
        public int dir = 1; // 1 = same direction as the player, -1 = oncoming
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
        public float joltAmp;
        public float joltTime;
        public float joltSign;
        public float crashDecel;
        public RearLampVisual rearLeftIndicator;
        public RearLampVisual rearRightIndicator;
        public int indicatorDirection; // -1 = left, +1 = right, 0 = idle
        public float indicatorTimer;
        public bool indicatorLit;
    }

    private sealed class RearLampVisual
    {
        public Transform root;
        public Light[] lights;
        public Renderer[] renderers;
        public MaterialPropertyBlock propertyBlock;
    }

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private readonly Dictionary<int, Queue<GameObject>> pools = new Dictionary<int, Queue<GameObject>>();
    private float[] prefabWeights;
    private float prefabWeightTotal;
    private string weightedForName;
    private float weightedForValue;
    private int spawnPicks;
    private int frequentPicks;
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

    // First lane (counted from the left) that drives in the player's direction. Lanes before it are oncoming.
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
        RecycleBehind();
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
        ActiveCar c = FindCar(hit.transform);
        if (c == null) return;

        c.speed += pushSpeed;
        c.joltAmp = 1f;
        c.joltTime = 0f;
        c.joltSign = Random.value < 0.5f ? -1f : 1f;
    }

    public void OnPlayerCrash(BoxCollider hit, float decel, bool stopImmediately = false, float forwardSeparation = 0f)
    {
        playerCrashed = true;
        if (hit == null) return;

        ActiveCar c = FindCar(hit.transform);
        if (c == null) return;

        c.crashed = true;
        c.crashDecel = stopImmediately ? 0f : decel;
        StopRearIndicators(c);

        if (stopImmediately)
        {
            // Oncoming traffic is pushed forward (away from the player) and frozen at once.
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

        // Apply the corrected position immediately; UpdateTraffic will keep this car frozen.
        ApplyTransform(c);
    }

    // The player continued after a crash: the car that was hit disappears and the (frozen) traffic moves on again
    // from exactly where it stood.
    /// <summary>Pauses or continues the 3D sounds of all traffic vehicles (game over / resume).</summary>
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
            if (playerCrashed && !c.crashed) continue; // frozen in place until the player resumes
            UpdateSpeed(c, dt);
            UpdateLaneChange(c, dt);
            UpdateRearIndicatorBlink(c, dt);
        }

        for (int i = 0; i < active.Count; i++)
        {
            ActiveCar c = active[i];
            if (c.go == null) continue;
            if (playerCrashed && !c.crashed) continue; // frozen in place until the player resumes
            c.z += c.dir * c.speed * dt;
            ApplyTransform(c);
        }
    }

    // The car directly in front of c in its own direction of travel (same lane, same direction).
    private ActiveCar FindLeader(ActiveCar c, out float gap)
    {
        ActiveCar best = null;
        gap = float.MaxValue;
        float overlap = Overlap;

        for (int i = 0; i < active.Count; i++)
        {
            ActiveCar o = active[i];
            if (o == c || o.go == null || o.dir != c.dir) continue;

            float ahead = (o.z - c.z) * c.dir;
            if (ahead <= 0f) continue;
            if (Mathf.Abs(o.x - c.x) >= overlap) continue;

            float g = ahead - carLength;
            if (g < gap) { gap = g; best = o; }
        }

        // The player drives the same way as the same-direction traffic. Oncoming cars do not react to the player.
        if (c.dir > 0 && playerProxy.z > c.z && Mathf.Abs(playerProxy.x - c.x) < overlap)
        {
            float g = playerProxy.z - c.z - carLength;
            if (g < gap) { gap = g; best = playerProxy; }
        }
        return best;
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

    private void UpdateLaneChange(ActiveCar c, float dt)
    {
        if (c.crashed || c.dir < 0) return; // oncoming cars stay in their lane

        if (c.changing)
        {
            c.changeT += dt / laneChangeDuration;
            float t = Mathf.Clamp01(c.changeT);
            c.x = Mathf.Lerp(c.startX, c.endX, Mathf.SmoothStep(0f, 1f, t));

            if (t >= 1f)
            {
                c.changing = false;
                c.cuttingIn = false;
                c.x = c.endX;
                StopRearIndicators(c);
                c.nextChangeTimer = Random.Range(laneChangeCooldown.x, laneChangeCooldown.y);
                c.triggerTTC = Random.Range(triggerTime.x, triggerTime.y);
            }
            return;
        }

        if (c.signalling)
        {
            c.signalTimer -= dt;
            if (c.signalTimer > 0f) return;

            c.signalling = false;
            if (IsLaneClear(c, c.pendingX, c.pendingCut) && (!c.pendingCut || playerSettled))
                StartChange(c, c.pendingLane, c.pendingX, c.pendingCut);
            else
            {
                c.cuttingIn = false;
                StopRearIndicators(c);
                c.nextChangeTimer = 0.5f;
            }
            return;
        }

        if (!laneChangesActive || c.yielding) return;
        if (!IsNearPlayer(c)) return;

        if (c.aggressive)
        {
            TryStartCutIn(c);
            return;
        }

        if (c.changesLeft <= 0) return;

        c.nextChangeTimer -= dt;
        if (c.nextChangeTimer > 0f) return;
        if (!c.blocked && !PlayerIsApproaching(c)) return;

        if (TryStartLaneChange(c)) c.changesLeft--;
        else c.nextChangeTimer = 0.3f;
    }

    private bool IsNearPlayer(ActiveCar c)
    {
        if (!onlyNearPlayerChangeLanes) return true;

        float dz = c.z - playerZ;
        float ahead = Mathf.Max(laneChangeRangeAhead, playerSpeed * laneChangeRangeAheadSeconds);
        return dz <= ahead && dz >= -laneChangeRangeBehind;
    }

    private bool TryStartCutIn(ActiveCar c)
    {
        if (cutInCooldownTimer > 0f || !playerSettled || !CutInEligible(c)) return false;
        if (CountCutInsInProgress() >= maxSimultaneousCutIns) return false;

        int newLane = c.lane + (playerLane > c.lane ? 1 : -1);
        if (newLane < FirstSameLane || newLane >= carController.LaneCount) return false;

        float newX = carController.GetLaneCenterX(newLane);
        bool intoPlayerLane = newLane == playerLane;
        if (!IsLaneClear(c, newX, intoPlayerLane)) return false;

        BeginChange(c, newLane, newX, intoPlayerLane);
        return true;
    }

    private bool CutInEligible(ActiveCar c)
    {
        if (Mathf.Abs(c.lane - playerLane) != 1) return false;

        float dz = c.z - playerZ;
        float closing = Mathf.Max(0f, playerSpeed - c.speed);
        float required = minCutInDistance + closing * (laneChangeDuration + playerReactionTime);
        float upper = Mathf.Max(cutInMaxDistance, required + 5f);
        return dz >= required && dz <= upper;
    }

    private int CountCutInsInProgress()
    {
        int n = 0;
        for (int i = 0; i < active.Count; i++)
            if (active[i].go != null && active[i].cuttingIn) n++;
        return n;
    }

    private bool TryStartLaneChange(ActiveCar c)
    {
        int laneCount = carController.LaneCount;
        if (laneCount < 2) return false;

        bool targeted = c.preferLane >= 0 && c.preferLane != c.lane;
        int first = targeted ? (int)Mathf.Sign(c.preferLane - c.lane) : (Random.value < 0.5f ? -1 : 1);
        int options = targeted ? 1 : 2;

        for (int k = 0; k < options; k++)
        {
            int newLane = c.lane + (k == 0 ? first : -first);
            if (newLane < FirstSameLane || newLane >= laneCount) continue;

            float newX = carController.GetLaneCenterX(newLane);
            if (!IsLaneClear(c, newX)) continue;

            BeginChange(c, newLane, newX, false);
            return true;
        }
        return false;
    }

    private void BeginChange(ActiveCar c, int newLane, float newX, bool intoPlayerLane)
    {
        float wait = Random.Range(signalTime.x, signalTime.y) * (intoPlayerLane ? 0.5f : 1f);

        if (wait <= 0.01f)
        {
            StartChange(c, newLane, newX, intoPlayerLane);
            return;
        }

        c.signalling = true;
        c.signalTimer = wait;
        c.pendingLane = newLane;
        c.pendingX = newX;
        c.pendingCut = intoPlayerLane;
        c.signalDir = Mathf.Sign(newX - c.x);
        SetRearIndicatorDirection(c, newX - c.x);
        if (intoPlayerLane) c.cuttingIn = true;
    }

    private void StartChange(ActiveCar c, int newLane, float newX, bool intoPlayerLane)
    {
        SetRearIndicatorDirection(c, newX - c.x);
        c.changing = true;
        c.changeT = 0f;
        c.startX = c.x;
        c.endX = newX;
        c.lane = newLane;

        if (intoPlayerLane)
        {
            c.cuttingIn = true;
            c.aggressive = false;
            c.changesLeft = 0;
            cutInCooldownTimer = Random.Range(cutInCooldown.x, cutInCooldown.y);
        }
    }

    private void CacheRearIndicators(ActiveCar c, GameObject vehicle)
    {
        Transform left = FindChildRecursive(vehicle.transform, rearLeftIndicatorName);
        Transform right = FindChildRecursive(vehicle.transform, rearRightIndicatorName);

        c.rearLeftIndicator = CreateRearLampVisual(left);
        c.rearRightIndicator = CreateRearLampVisual(right);
        StopRearIndicators(c);

        if (warnIfRearIndicatorsMissing &&
            (c.rearLeftIndicator == null || c.rearRightIndicator == null) &&
            warnedIndicatorPrefabs.Add(c.prefabIndex))
        {
            Debug.LogWarning(
                $"TrafficSpawner: vehicle prefab '{vehicle.name}' is missing rear indicator child " +
                $"'{(c.rearLeftIndicator == null ? rearLeftIndicatorName : rearRightIndicatorName)}'. " +
                "Check the child names in the Rear Turn Indicators section.", this);
        }
    }

    private static RearLampVisual CreateRearLampVisual(Transform root)
    {
        if (root == null) return null;

        return new RearLampVisual
        {
            root = root,
            lights = root.GetComponentsInChildren<Light>(true),
            renderers = root.GetComponentsInChildren<Renderer>(true),
            propertyBlock = new MaterialPropertyBlock()
        };
    }

    private static Transform FindChildRecursive(Transform parent, string childName)
    {
        if (parent == null || string.IsNullOrWhiteSpace(childName)) return null;

        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);
            if (string.Equals(child.name, childName, System.StringComparison.OrdinalIgnoreCase))
                return child;

            Transform nested = FindChildRecursive(child, childName);
            if (nested != null) return nested;
        }

        return null;
    }

    private void ApplyRearLamp(RearLampVisual lamp, bool isOn, Color color)
    {
        if (lamp == null) return;

        // Keep the lamp GameObject active. We enable/disable its Light components and
        // darken/tint any bulb renderers, avoiding activation side effects on the prefab.
        if (lamp.root != null && !lamp.root.gameObject.activeSelf)
            lamp.root.gameObject.SetActive(true);

        if (lamp.lights != null)
        {
            for (int i = 0; i < lamp.lights.Length; i++)
            {
                Light light = lamp.lights[i];
                if (light == null) continue;

                light.color = color;
                light.enabled = isOn;
            }
        }

        if (lamp.renderers == null) return;

        Color visibleColor = isOn ? color : Color.black;
        Color emissionColor = isOn ? color * rearLampEmissionMultiplier : Color.black;

        for (int i = 0; i < lamp.renderers.Length; i++)
        {
            Renderer renderer = lamp.renderers[i];
            if (renderer == null) continue;

            renderer.GetPropertyBlock(lamp.propertyBlock);
            lamp.propertyBlock.SetColor(BaseColorId, visibleColor);
            lamp.propertyBlock.SetColor(ColorId, visibleColor);
            lamp.propertyBlock.SetColor(EmissionColorId, emissionColor);
            renderer.SetPropertyBlock(lamp.propertyBlock);
        }
    }

    private void SetRearIndicatorDirection(ActiveCar c, float lateralDelta)
    {
        if (c == null) return;

        c.indicatorDirection = Mathf.Abs(lateralDelta) < 0.001f
            ? 0
            : (lateralDelta < 0f ? -1 : 1);
        c.indicatorTimer = 0f;
        c.indicatorLit = true;

        if (c.indicatorDirection == -1)
        {
            // Turning left: left is amber/on initially, right is off.
            ApplyRearLamp(c.rearLeftIndicator, true, rearTurnIndicatorColor);
            ApplyRearLamp(c.rearRightIndicator, false, rearRunningLightColor);
        }
        else if (c.indicatorDirection == 1)
        {
            // Turning right: right is amber/on initially, left is off.
            ApplyRearLamp(c.rearLeftIndicator, false, rearRunningLightColor);
            ApplyRearLamp(c.rearRightIndicator, true, rearTurnIndicatorColor);
        }
        else
        {
            StopRearIndicators(c);
        }
    }

    private void UpdateRearIndicatorBlink(ActiveCar c, float dt)
    {
        if (c.indicatorDirection == 0 || c.crashed) return;

        c.indicatorTimer += dt;
        float interval = Mathf.Max(0.05f, indicatorBlinkInterval);
        while (c.indicatorTimer >= interval)
        {
            c.indicatorTimer -= interval;
            c.indicatorLit = !c.indicatorLit;

            if (c.indicatorDirection == -1)
            {
                ApplyRearLamp(c.rearLeftIndicator, c.indicatorLit, rearTurnIndicatorColor);
                ApplyRearLamp(c.rearRightIndicator, false, rearRunningLightColor);
            }
            else
            {
                ApplyRearLamp(c.rearLeftIndicator, false, rearRunningLightColor);
                ApplyRearLamp(c.rearRightIndicator, c.indicatorLit, rearTurnIndicatorColor);
            }
        }
    }

    private void StopRearIndicators(ActiveCar c)
    {
        if (c == null) return;

        c.indicatorDirection = 0;
        c.indicatorTimer = 0f;
        c.indicatorLit = true;

        // Idle/default state: both rear lamps glow red. No lane-change signal is active.
        ApplyRearLamp(c.rearLeftIndicator, true, rearRunningLightColor);
        ApplyRearLamp(c.rearRightIndicator, true, rearRunningLightColor);
    }

    private int NearestLane(float x)
    {
        int best = 0;
        float bestD = float.MaxValue;
        for (int i = 0; i < carController.LaneCount; i++)
        {
            float d = Mathf.Abs(carController.GetLaneCenterX(i) - x);
            if (d < bestD) { bestD = d; best = i; }
        }
        return best;
    }

    private bool PlayerIsApproaching(ActiveCar c)
    {
        float dist = c.z - playerZ;
        if (dist < minTriggerDistance) return false;

        float closing = Mathf.Max(0f, playerSpeed - c.speed);
        float triggerDist = Mathf.Min(Mathf.Max(baseTriggerDistance, closing * c.triggerTTC), maxTriggerDistance);
        return dist <= triggerDist;
    }

    private bool IsLaneClear(ActiveCar c, float newX, bool ignorePlayer = false)
    {
        float overlap = Overlap;

        for (int i = 0; i < active.Count; i++)
        {
            ActiveCar o = active[i];
            if (o == c || o.go == null || o.dir != c.dir) continue;

            bool inLane = Mathf.Abs(o.x - newX) < overlap ||
                          (o.changing && Mathf.Abs(o.endX - newX) < overlap) ||
                          (o.signalling && Mathf.Abs(o.pendingX - newX) < overlap);
            if (!inLane) continue;

            float dz = o.z - c.z;
            if (dz >= 0f)
            {
                if (dz < clearAhead + Mathf.Max(0f, c.speed - o.speed) * closingTime) return false;
            }
            else if (-dz < clearBehind + Mathf.Max(0f, o.speed - c.speed) * closingTime) return false;
        }

        if (!ignorePlayer && Mathf.Abs(playerX - newX) < overlap)
        {
            float dz = c.z - playerZ;
            if (dz < 0f)
            {
                if (-dz < playerClearance) return false;
            }
            else
            {
                float closing = Mathf.Max(0f, playerSpeed - c.speed);
                if (dz < playerClearance + closing * (laneChangeDuration + 0.3f)) return false;
            }
        }

        return true;
    }

    private void ApplyTransform(ActiveCar c)
    {
        float yaw = facingYaw + (c.dir < 0 ? 180f : 0f); // oncoming cars face the player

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

        float pitch = 0f;
        if (c.joltAmp > 0f)
        {
            c.joltTime += Time.deltaTime;
            float env = Mathf.Exp(-5f * c.joltTime) * c.joltAmp;
            if (env < 0.01f)
            {
                c.joltAmp = 0f;
            }
            else
            {
                pitch = env * JoltPitch * Mathf.Sin(c.joltTime * 22f);
                yaw += env * JoltYaw * c.joltSign * Mathf.Sin(c.joltTime * 15f);
            }
        }

        c.go.transform.SetPositionAndRotation(new Vector3(c.x, spawnY, c.z), Quaternion.Euler(pitch, yaw, 0f));
    }

    private void UpdateWallAvoidance(float dt)
    {
        for (int i = 0; i < active.Count; i++)
        {
            ActiveCar c = active[i];
            if (!c.yielding) continue;

            c.yieldTimer += dt;
            bool passed = c.z - playerZ < -carLength * 1.5f;
            bool laneDone = c.yieldMode == YieldMode.LaneChange && !c.changing && !c.signalling && c.yieldTimer > 0.05f;
            if (passed || laneDone || c.yieldTimer > yieldMaxDuration)
            {
                c.yielding = false;
                c.yieldMode = YieldMode.None;
            }
        }

        // The wall logic keeps an escape lane open on the same-direction side. It does not apply when the player is
        // driving in an oncoming lane, that is the player's own risk.
        if (playerLane < FirstSameLane) return;

        BuildThreats();
        if (threats.Count == 0) return;
        if (!FindWall(threats, WallBandTime, float.MaxValue, out int first, out int last)) return;

        for (int k = first; k <= last; k++)
        {
            ActiveCar y = threats[k].car;
            if (y.yielding && y.yieldTimer < WallPatience) return;
        }

        ResolveWall(first, last);
    }

    private void ResolveWall(int first, int last)
    {
        float band = WallBandTime * YieldMargin;
        float maxStart = threats[last].ttc + band;

        for (int pass = 0; pass < 2; pass++)
        {
            bool slowOk = pass == 1;
            if (TryYieldLaneChange(first, last, band, maxStart, slowOk)) return;
            if (TryYieldSpeed(first, last, band, maxStart, slowOk)) return;
        }
    }

    private bool TryYieldLaneChange(int first, int last, float band, float maxStart, bool slowOk)
    {
        if (!laneChangesActive) return false;
        if (threats[first].ttc < laneChangeDuration + signalTime.y + 0.3f) return false;

        for (int k = first; k <= last; k++)
        {
            ActiveCar c = threats[k].car;
            if (!CanYield(c, slowOk)) continue;

            for (int s = 0; s < 2; s++)
            {
                int newLane = c.lane + (s == 0 ? -1 : 1);
                if (newLane < FirstSameLane || newLane >= carController.LaneCount) continue;

                float newX = carController.GetLaneCenterX(newLane);
                if (!IsLaneClear(c, newX)) continue;
                if (WallRemains(k, threats[k].ttc, 1 << newLane, band, maxStart)) continue;

                BeginChange(c, newLane, newX, false);
                MarkYield(c, YieldMode.LaneChange, c.speed);
                return true;
            }
        }
        return false;
    }

    private bool TryYieldSpeed(int first, int last, float band, float maxStart, bool slowOk)
    {
        for (int opt = 0; opt < 2; opt++)
        {
            bool speedUp = (opt == 0) == preferSpeedUp;

            for (int k = first; k <= last; k++)
            {
                ActiveCar c = threats[k].car;
                if (!CanYield(c, slowOk)) continue;
                if (speedUp ? TrySpeedUp(k, c, band, maxStart) : TryBrake(k, c, band, maxStart)) return true;
            }
        }
        return false;
    }

    private bool TrySpeedUp(int k, ActiveCar c, float band, float maxStart)
    {
        float hi = carController.NitrousTopSpeedKmph * 0.9f * KmphToUnits;
        ActiveCar leader = FindLeader(c, out float gap);
        if (leader != null && gap < 40f) hi = Mathf.Min(hi, leader.speed + 0.5f);

        for (int i = 0; i < SpeedUpFactors.Length; i++)
        {
            float v = Mathf.Min(playerSpeed * SpeedUpFactors[i], hi);
            if (v < c.speed + 1f) continue;

            float t = PredictCatchTime(c, v, yieldAccel);
            if (WallRemains(k, t, threats[k].mask, band, maxStart)) continue;

            MarkYield(c, YieldMode.SpeedUp, v);
            return true;
        }
        return false;
    }

    private bool TryBrake(int k, ActiveCar c, float band, float maxStart)
    {
        if (c.speed < 3f) return false;

        for (int i = 0; i < BrakeFactors.Length; i++)
        {
            float v = c.speed * BrakeFactors[i];
            float t = PredictCatchTime(c, v, yieldBrake);
            if (t < WallMinCatchTime) continue;
            if (WallRemains(k, t, threats[k].mask, band, maxStart)) continue;

            MarkYield(c, YieldMode.Brake, v);
            return true;
        }
        return false;
    }

    private void MarkYield(ActiveCar c, YieldMode mode, float speed)
    {
        c.yielding = true;
        c.yieldMode = mode;
        c.yieldSpeed = speed;
        c.yieldTimer = 0f;
    }

    private bool CanYield(ActiveCar c, bool slowOk)
    {
        if (c.go == null || c.crashed || c.yielding || c.changing || c.signalling || c.cuttingIn) return false;
        return slowOk || c.type != Archetype.Slow;
    }

    private void BuildThreats()
    {
        threats.Clear();
        for (int i = 0; i < active.Count; i++)
        {
            ActiveCar c = active[i];
            if (c.go == null || c.dir < 0) continue;

            float dz = c.z - playerZ;
            float closing = playerSpeed - c.speed;
            if (dz <= 0f || closing < 0.5f) continue;

            float t = dz / closing;
            if (t < WallMinCatchTime || t > WallLookAheadTime) continue;

            threats.Add(new WallThreat { car = c, ttc = t, mask = CoverMask(c) });
        }
        threats.Sort(ThreatOrder);
    }

    private float PredictCatchTime(ActiveCar c, float targetSpeed, float rate)
    {
        const float step = 0.05f;
        float v = c.speed;
        float rel = c.z - playerZ;

        for (float t = 0f; t < WallLookAheadTime + 3f; t += step)
        {
            v = Mathf.MoveTowards(v, targetSpeed, rate * step);
            rel += (v - playerSpeed) * step;
            if (rel <= 0f) return t + step;
        }
        return float.PositiveInfinity;
    }

    private int CoverMask(ActiveCar c)
    {
        int mask = 0;
        float overlap = Overlap;
        for (int l = 0; l < carController.LaneCount; l++)
        {
            float lx = carController.GetLaneCenterX(l);
            if (Mathf.Abs(c.x - lx) < overlap ||
                (c.changing && Mathf.Abs(c.endX - lx) < overlap) ||
                (c.signalling && Mathf.Abs(c.pendingX - lx) < overlap))
                mask |= 1 << l;
        }
        return mask;
    }

    private int ReachableMask(float t)
    {
        int mask = 1 << playerLane;
        for (int l = FirstSameLane; l < carController.LaneCount; l++)
        {
            float lateral = Mathf.Abs(carController.GetLaneCenterX(l) - playerX) / Mathf.Max(0.1f, playerSteerSpeed);
            if (lateral + PlayerReactionDelay <= t) mask |= 1 << l;
        }
        return mask;
    }

    private bool FindWall(List<WallThreat> list, float band, float maxStart, out int first, out int last)
    {
        first = last = -1;
        for (int i = 0; i < list.Count; i++)
        {
            float start = list[i].ttc;
            if (start > maxStart) break;

            int reach = ReachableMask(start);
            int cover = 0;
            int j = i;
            while (j < list.Count && list[j].ttc <= start + band)
            {
                cover |= list[j].mask;
                j++;
            }

            if ((cover & reach) == reach)
            {
                first = i;
                last = j - 1;
                return true;
            }
        }
        return false;
    }

    private bool WallRemains(int k, float newTtc, int newMask, float band, float maxStart)
    {
        trial.Clear();
        for (int i = 0; i < threats.Count; i++)
        {
            WallThreat t = threats[i];
            if (i == k) { t.ttc = newTtc; t.mask = newMask; }
            trial.Add(t);
        }
        trial.Sort(ThreatOrder);
        return FindWall(trial, band, maxStart, out _, out _);
    }

    // Oncoming cars are spawned far ahead in the left lanes and drive toward the player.
    private void FillOncoming()
    {
        int oncomingLanes = FirstSameLane;
        if (!twoWayTraffic || oncomingLanes <= 0) return;

        float playerMs = carController.CurrentSpeedKmph * KmphToUnits;
        float aheadLimit = TargetZ() + Mathf.Max(oncomingSpawnAhead, playerMs * spawnAheadSeconds);
        float density = Mathf.Max(0.1f, levels[levelIndex].spawnDensity);

        // Never right next to the player.
        nextOncomingZ = Mathf.Max(nextOncomingZ, TargetZ() + oncomingMinSpawnAhead);

        while (nextOncomingZ <= aheadLimit)
        {
            int lane = Random.Range(0, oncomingLanes);
            if (IsSpawnClear(carController.GetLaneCenterX(lane), nextOncomingZ))
            {
                float kmph = Random.Range(oncomingSpeedKmph.x, oncomingSpeedKmph.y);
                SpawnCar(PickPrefabIndex(), lane, nextOncomingZ, kmph * KmphToUnits, Archetype.Normal, -1);
            }
            nextOncomingZ += Random.Range(oncomingSpawnGapZ.x, oncomingSpawnGapZ.y) / density;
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
                nextSpawnZ += Random.Range(formationRecovery.x, formationRecovery.y) / density;
                continue;
            }

            if (TryPickLane(nextSpawnZ, out int lane))
            {
                Archetype type = RollArchetype();
                SpawnCar(PickPrefabIndex(), lane, nextSpawnZ, RollSpeed(type), type);
            }
            nextSpawnZ += Random.Range(spawnGapZ.x, spawnGapZ.y) / density;
        }
    }

    private bool TrySpawnFormation(float z)
    {
        int laneCount = carController.LaneCount;
        int firstLane = FirstSameLane;
        int sameLanes = laneCount - firstLane;
        if (sameLanes < 3) return false;

        int open = Mathf.Clamp(Random.Range(formationOpenLanes.x, formationOpenLanes.y + 1), 1, sameLanes - 1);
        int openStart = Random.Range(firstLane, laneCount - open + 1);
        float baseKmph = Random.Range(trafficSpeedKmph.x, trafficSpeedKmph.y);
        int spawned = 0;

        for (int lane = firstLane; lane < laneCount; lane++)
        {
            if (lane >= openStart && lane < openStart + open) continue;

            float zz = z + Random.Range(0f, formationStagger);
            if (!IsSpawnClear(carController.GetLaneCenterX(lane), zz)) continue;

            float speed = baseKmph * Random.Range(0.95f, 1.05f) * KmphToUnits;
            ActiveCar c = SpawnCar(PickPrefabIndex(), lane, zz, speed, Archetype.Normal);
            if (c == null) continue;

            c.aggressive = false;
            c.changesLeft = 0;
            spawned++;

            bool besideGap = lane == openStart - 1 || lane == openStart + open;
            if (laneChangesActive && open >= 2 && besideGap && Random.value < gapCloserChance)
            {
                c.changesLeft = 1;
                c.nextChangeTimer = Random.Range(0.5f, 1.5f);
                c.preferLane = lane < openStart ? lane + 1 : lane - 1;
            }
        }
        return spawned >= 2;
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

    private void RecycleBehind()
    {
        float behindLimit = TargetZ() - despawnBehindDistance;

        for (int i = active.Count - 1; i >= 0; i--)
        {
            ActiveCar car = active[i];
            if (car.go != null && car.z >= behindLimit) continue;

            if (car.go != null)
            {
                StopRearIndicators(car);
                car.go.SetActive(false);
                GetPool(car.prefabIndex).Enqueue(car.go);
            }
            car.go = null;
            freeStates.Push(car);
            active.RemoveAt(i);
        }
    }

    private ActiveCar SpawnCar(int prefabIndex, int lane, float z, float speedUnits, Archetype type, int dir = 1)
    {
        GameObject prefab = trafficPrefabs[prefabIndex];
        if (prefab == null) return null;

        Queue<GameObject> pool = GetPool(prefabIndex);
        GameObject go = pool.Count > 0 ? pool.Dequeue() : Instantiate(prefab, container);

        TrafficLevel level = levels[levelIndex];
        bool canChange = dir > 0 && type != Archetype.Slow && level.laneChangesPerCar.y > 0;

        ActiveCar c = freeStates.Count > 0 ? freeStates.Pop() : new ActiveCar();
        c.go = go;
        c.dir = dir;
        c.prefabIndex = prefabIndex;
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
        c.joltAmp = 0f;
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

    // The weights are rebuilt whenever the name or the weight changes, also while the game is running.
    private void RebuildPrefabWeights()
    {
        prefabWeights = new float[trafficPrefabs.Length];
        prefabWeightTotal = 0f;
        weightedForName = frequentVehicleName;
        weightedForValue = frequentVehicleWeight;
        spawnPicks = 0;
        frequentPicks = 0;

        float frequentTotal = 0f;
        System.Text.StringBuilder matched = new System.Text.StringBuilder();

        for (int i = 0; i < trafficPrefabs.Length; i++)
        {
            bool frequent = IsFrequentVehicle(trafficPrefabs[i]);
            prefabWeights[i] = frequent ? Mathf.Max(1f, frequentVehicleWeight) : 1f;
            prefabWeightTotal += prefabWeights[i];

            if (frequent)
            {
                frequentTotal += prefabWeights[i];
                if (matched.Length > 0) matched.Append(", ");
                matched.Append(trafficPrefabs[i].name);
            }
        }

        if (frequentTotal <= 0f)
        {
            if (!string.IsNullOrWhiteSpace(frequentVehicleName))
                Debug.LogWarning($"TrafficSpawner: no traffic prefab is named '{frequentVehicleName}', so no vehicle is spawned more often. " +
                                 "Check the prefab names in Traffic Prefabs.", this);
            return;
        }

        if (logFrequentVehicleShare)
            Debug.Log($"TrafficSpawner: frequent vehicle '{frequentVehicleName}' matched [{matched}] with weight {frequentVehicleWeight:0.#}. " +
                      $"Expected share of spawns: {frequentTotal / prefabWeightTotal * 100f:0}%", this);
    }

    // Picks which vehicle to spawn. The "frequent" vehicle (AUTO) has a higher weight.
    private int PickPrefabIndex()
    {
        if (prefabWeights == null || prefabWeights.Length != trafficPrefabs.Length ||
            weightedForName != frequentVehicleName || !Mathf.Approximately(weightedForValue, frequentVehicleWeight))
            RebuildPrefabWeights();

        int picked = prefabWeights.Length - 1;
        float roll = Random.value * prefabWeightTotal;
        for (int i = 0; i < prefabWeights.Length; i++)
        {
            roll -= prefabWeights[i];
            if (roll <= 0f) { picked = i; break; }
        }

        if (logFrequentVehicleShare)
        {
            spawnPicks++;
            if (IsFrequentVehicle(trafficPrefabs[picked])) frequentPicks++;
            if (spawnPicks % 50 == 0)
                Debug.Log($"TrafficSpawner: '{frequentVehicleName}' was {frequentPicks} of the last {spawnPicks} spawns ({frequentPicks * 100f / spawnPicks:0}%).", this);
        }

        return picked;
    }

    private Queue<GameObject> GetPool(int prefabIndex)
    {
        if (!pools.TryGetValue(prefabIndex, out Queue<GameObject> pool))
        {
            pool = new Queue<GameObject>();
            pools[prefabIndex] = pool;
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