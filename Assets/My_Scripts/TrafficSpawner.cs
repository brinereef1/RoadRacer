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
    [Tooltip("A new car won't spawn if another car in the same lane is closer than this along Z.")]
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

    // ------------------------------------------------------------ lane changing

    [TitleGroup("Lane Changing")]
    [Tooltip("Let traffic switch lanes randomly while driving.")]
    [SerializeField] private bool enableLaneChanges = true;

    [TitleGroup("Lane Changing")]
    [ShowIf("enableLaneChanges")]
    [Tooltip("Random wait between lane-change attempts.")]
    [MinMaxSlider(0.5f, 15f, true)]
    [SuffixLabel("s")]
    [SerializeField] private Vector2 laneChangeInterval = new Vector2(2f, 6f);

    [TitleGroup("Lane Changing")]
    [ShowIf("enableLaneChanges")]
    [Tooltip("How many lane changes each car makes in its life (min/max, picked per car).")]
    [SerializeField] private Vector2Int laneChangesPerCar = new Vector2Int(1, 4);

    [TitleGroup("Lane Changing")]
    [ShowIf("enableLaneChanges")]
    [Tooltip("Time a lane change takes.")]
    [MinValue(0.2f)]
    [SuffixLabel("s")]
    [SerializeField] private float laneChangeDuration = 1.2f;

    [TitleGroup("Lane Changing")]
    [ShowIf("enableLaneChanges")]
    [Tooltip("Max yaw (degrees) the car turns while changing lanes.")]
    [SuffixLabel("deg")]
    [SerializeField] private float maxLaneChangeYaw = 12f;

    [TitleGroup("Lane Changing")]
    [ShowIf("enableLaneChanges")]
    [Tooltip("Free space needed AHEAD of the car in the target lane.")]
    [SuffixLabel("m")]
    [SerializeField] private float clearAhead = 14f;

    [TitleGroup("Lane Changing")]
    [ShowIf("enableLaneChanges")]
    [Tooltip("Free space needed BEHIND the car in the target lane.")]
    [SuffixLabel("m")]
    [SerializeField] private float clearBehind = 10f;

    [TitleGroup("Lane Changing")]
    [ShowIf("enableLaneChanges")]
    [Tooltip("Extra clearance per m/s of closing speed (seconds of look-ahead).")]
    [SuffixLabel("s")]
    [SerializeField] private float closingTime = 2f;

    [TitleGroup("Lane Changing")]
    [ShowIf("enableLaneChanges")]
    [Tooltip("Traffic won't move into a lane if the player is this close (Z) in that lane.")]
    [SuffixLabel("m")]
    [SerializeField] private float playerClearance = 20f;

    [TitleGroup("Lane Changing")]
    [ShowIf("enableLaneChanges")]
    [Tooltip("A car stuck behind a slower car tries to change lanes sooner.")]
    [SerializeField] private bool overtakeWhenBlocked = true;

    [ShowIf("enableLaneChanges")]
    [Tooltip("ON: a car changes lane when the player is behind it and closing in. OFF: old random timer.")]
    [SerializeField] private bool changeWhenPlayerBehind = true;

    [TitleGroup("Lane Changing")]
    [ShowIf("@enableLaneChanges && changeWhenPlayerBehind")]
    [Tooltip("Each car changes lane when the player would reach it within this many seconds (picked per car). Keep it above Lane Change Duration.")]
    [MinMaxSlider(0.5f, 6f, true)]
    [SuffixLabel("s")]
    [SerializeField] private Vector2 triggerTime = new Vector2(1.6f, 3f);

    [TitleGroup("Lane Changing")]
    [ShowIf("@enableLaneChanges && changeWhenPlayerBehind")]
    [Tooltip("Trigger distance never goes below this, so slow approaches still trigger.")]
    [SuffixLabel("m")]
    [SerializeField] private float baseTriggerDistance = 25f;

    [TitleGroup("Lane Changing")]
    [ShowIf("@enableLaneChanges && changeWhenPlayerBehind")]
    [Tooltip("Trigger distance never goes above this (keep near Spawn Ahead Distance).")]
    [SuffixLabel("m")]
    [SerializeField] private float maxTriggerDistance = 70f;

    [TitleGroup("Lane Changing")]
    [ShowIf("@enableLaneChanges && changeWhenPlayerBehind")]
    [Tooltip("No lane change if the player is already closer than this behind the car (it would feel like an unfair swerve).")]
    [SuffixLabel("m")]
    [SerializeField] private float minTriggerDistance = 8f;

    [TitleGroup("Cut-In (Aggressive Traffic)")]
    [Tooltip("Some traffic cars merge into the player's lane to block them. Needs Enable Lane Changes ON.")]
    [SerializeField] private bool enableCutIn = true;

    [TitleGroup("Cut-In (Aggressive Traffic)")]
    [ShowIf("enableCutIn")]
    [Tooltip("Chance (per car, rolled at spawn) that a car is aggressive.")]
    [Range(0f, 1f)]
    [SerializeField] private float aggressiveChance = 0.6f;

    [TitleGroup("Cut-In (Aggressive Traffic)")]
    [ShowIf("enableCutIn")]
    [Tooltip("Only the N eligible cars closest to the player (ahead of it) may cut in.")]
    [MinValue(1)]
    [SerializeField] private int cutInNearestCount = 2;

    [TitleGroup("Cut-In (Aggressive Traffic)")]
    [ShowIf("enableCutIn")]
    [Tooltip("How many lanes away from the player a car can be and still cut in. 1 = adjacent lanes only.")]
    [Range(1, 3)]
    [SerializeField] private int cutInLaneRange = 1;

    [TitleGroup("Cut-In (Aggressive Traffic)")]
    [ShowIf("enableCutIn")]
    [Tooltip("Never cut in closer than this ahead of the player.")]
    [MinValue(0)]
    [SuffixLabel("m")]
    [SerializeField] private float minCutInDistance = 10f;

    [TitleGroup("Cut-In (Aggressive Traffic)")]
    [ShowIf("enableCutIn")]
    [Tooltip("Cars farther than this ahead of the player don't cut in (grows automatically at high closing speed).")]
    [MinValue(0)]
    [SuffixLabel("m")]
    [SerializeField] private float cutInMaxDistance = 60f;

    [TitleGroup("Cut-In (Aggressive Traffic)")]
    [ShowIf("enableCutIn")]
    [Tooltip("Time the player gets to react once the car has finished merging. Lower = harder.")]
    [MinValue(0)]
    [SuffixLabel("s")]
    [SerializeField] private float playerReactionTime = 0.5f;

    [TitleGroup("Cut-In (Aggressive Traffic)")]
    [ShowIf("enableCutIn")]
    [Tooltip("Random wait between one cut-in and the next.")]
    [MinMaxSlider(0f, 10f, true)]
    [SuffixLabel("s")]
    [SerializeField] private Vector2 cutInCooldown = new Vector2(2f, 5f);

    [TitleGroup("Cut-In (Aggressive Traffic)")]
    [ShowIf("enableCutIn")]
    [Tooltip("How many cars may be merging into the player's lane at the same time.")]
    [MinValue(1)]
    [SerializeField] private int maxSimultaneousCutIns = 1;
    // ------------------------------------------------------------ smart traffic (wall avoidance)

    [TitleGroup("Smart Traffic")]
    [InfoBox("Stops unavoidable crashes: when traffic ahead would cover every lane the player can still reach, one car changes lane, speeds up or slows down to open a gap.")]
    [Tooltip("Master switch for the wall guard.")]
    [SerializeField] private bool enableWallAvoidance = true;

    [TitleGroup("Smart Traffic")]
    [ShowIf("enableWallAvoidance")]
    [Tooltip("Only look at cars the player would reach within this many seconds.")]
    [Range(1f, 10f)]
    [SuffixLabel("s")]
    [SerializeField] private float wallLookAheadTime = 4f;

    [TitleGroup("Smart Traffic")]
    [ShowIf("enableWallAvoidance")]
    [Tooltip("Cars the player reaches within this many seconds of each other count as one row. If a row covers every reachable lane it is a wall.")]
    [MinValue(0.1f)]
    [SuffixLabel("s")]
    [SerializeField] private float wallBandTime = 0.9f;

    [TitleGroup("Smart Traffic")]
    [ShowIf("enableWallAvoidance")]
    [Tooltip("Ignore walls the player would hit sooner than this - it is too late to fix them fairly.")]
    [MinValue(0f)]
    [SuffixLabel("s")]
    [SerializeField] private float wallMinCatchTime = 0.8f;

    [TitleGroup("Smart Traffic")]
    [ShowIf("enableWallAvoidance")]
    [Tooltip("Match the player's CarController steer speed. Used to work out which lanes the player can still reach in time.")]
    [MinValue(0.1f)]
    [SuffixLabel("m/s")]
    [SerializeField] private float playerSteerSpeed = 8f;

    [TitleGroup("Smart Traffic")]
    [ShowIf("enableWallAvoidance")]
    [Tooltip("Human reaction time assumed before the player starts steering.")]
    [MinValue(0f)]
    [SuffixLabel("s")]
    [SerializeField] private float playerReactionDelay = 0.35f;

    [TitleGroup("Smart Traffic")]
    [ShowIf("enableWallAvoidance")]
    [Tooltip("A fix must beat the wall by this factor (x Wall Band Time). Higher = roomier gaps.")]
    [Range(1f, 2.5f)]
    [SerializeField] private float yieldMarginFactor = 1.3f;

    [TitleGroup("Smart Traffic")]
    [ShowIf("enableWallAvoidance")]
    [Tooltip("Try changing lane first when it opens the wall (the move must finish before the player arrives).")]
    [SerializeField] private bool yieldByLaneChange = true;

    [TitleGroup("Smart Traffic")]
    [ShowIf("enableWallAvoidance")]
    [Tooltip("ON: try speeding up before slowing down. OFF: slow down first.")]
    [SerializeField] private bool preferSpeedUp = true;

    [TitleGroup("Smart Traffic")]
    [ShowIf("enableWallAvoidance")]
    [Tooltip("Acceleration of a car that is speeding up to open a gap.")]
    [MinValue(0.1f)]
    [SuffixLabel("m/s²")]
    [SerializeField] private float yieldAccel = 6f;

    [TitleGroup("Smart Traffic")]
    [ShowIf("enableWallAvoidance")]
    [Tooltip("Deceleration of a car that is slowing down to open a gap.")]
    [MinValue(0.1f)]
    [SuffixLabel("m/s²")]
    [SerializeField] private float yieldBrake = 9f;

    [TitleGroup("Smart Traffic")]
    [ShowIf("enableWallAvoidance")]
    [Tooltip("A yielding car goes back to normal after this long, or as soon as the player has passed it.")]
    [MinValue(0.5f)]
    [SuffixLabel("s")]
    [SerializeField] private float yieldMaxDuration = 5f;

    // ------------------------------------------------------------ braking

    [TitleGroup("Braking")]
    [Tooltip("Length of a traffic car (used to compute the bumper-to-bumper gap).")]
    [MinValue(0.1f)]
    [SuffixLabel("m")]
    [SerializeField] private float carLength = 4.5f;

    [TitleGroup("Braking")]
    [Tooltip("Gap (bumper to bumper) a car tries never to go below.")]
    [MinValue(0)]
    [SuffixLabel("m")]
    [SerializeField] private float minFollowGap = 3f;

    [TitleGroup("Braking")]
    [Tooltip("Preferred following time gap behind the car ahead.")]
    [MinValue(0)]
    [SuffixLabel("s")]
    [SerializeField] private float headwayTime = 1f;

    [TitleGroup("Braking")]
    [Tooltip("How hard traffic can brake.")]
    [MinValue(0.1f)]
    [SuffixLabel("m/s²")]
    [SerializeField] private float brakeDecel = 8f;

    [TitleGroup("Braking")]
    [Tooltip("How fast traffic speeds back up after braking.")]
    [MinValue(0.1f)]
    [SuffixLabel("m/s²")]
    [SerializeField] private float accel = 4f;

    [TitleGroup("Braking")]
    [Tooltip("Cars count as being in the same lane if their X distance is below LaneWidth × this.")]
    [Range(0.3f, 1f)]
    [SerializeField] private float lateralOverlapFactor = 0.85f;

    [TitleGroup("Difficulty")]
    [Tooltip("Traffic gets denser the further the player drives.")]
    [SerializeField] private bool difficultyRamp = true;

    [TitleGroup("Difficulty")]
    [ShowIf("difficultyRamp")]
    [Tooltip("Distance driven to reach the maximum density.")]
    [MinValue(1)] [SuffixLabel("m")]
    [SerializeField] private float rampDistance = 3000f;

    [TitleGroup("Difficulty")]
    [Tooltip("Spawn gaps are divided by this at full difficulty. 2 = twice as many cars.")]
    [MinValue(1)]
    [SerializeField] private float maxDensityMultiplier = 2f;

    [TitleGroup("Difficulty")]
    [Tooltip("Spawn at least this many seconds of the player's speed ahead (so fast driving still sees traffic early).")]
    [MinValue(0)] [SuffixLabel("s")]
    [SerializeField] private float spawnAheadSeconds = 4f;

    [TitleGroup("Traffic Mix")]
    [Tooltip("Chance a car is a slow blocker (never changes lanes or brakes).")]
    [Range(0f, 1f)]
    [SerializeField] private float slowChance = 0.15f;

    [TitleGroup("Traffic Mix")]
    [MinMaxSlider(10f, 80f, true)] [SuffixLabel("km/h")]
    [SerializeField] private Vector2 slowSpeedKmph = new Vector2(20f, 35f);

    [TitleGroup("Traffic Mix")]
    [Tooltip("Chance a car is a fast car.")]
    [Range(0f, 1f)]
    [SerializeField] private float fastChance = 0.25f;

    [TitleGroup("Traffic Mix")]
    [MinMaxSlider(30f, 160f, true)] [SuffixLabel("km/h")]
    [SerializeField] private Vector2 fastSpeedKmph = new Vector2(70f, 110f);

    [TitleGroup("Traffic Mix")]
    [Tooltip("Fast cars drive at least this fraction of the player's current speed (capped just under nitrous top speed).")]
    [Range(0f, 1.2f)]
    [SerializeField] private float fastPlayerRatio = 0.85f;

    [TitleGroup("Chaos")]
    [Tooltip("Cars randomly drift their speed by up to this fraction (0.25 = ±25%).")]
    [Range(0f, 0.8f)]
    [SerializeField] private float speedDrift = 0.25f;

    [TitleGroup("Chaos")]
    [SerializeField] private bool enableHardBraking = true;

    [TitleGroup("Chaos")]
    [ShowIf("enableHardBraking")]
    [Tooltip("Share of cars (rolled at spawn) that are able to brake hard.")]
    [Range(0f, 1f)]
    [SerializeField] private float hardBrakerShare = 0.25f;

    [TitleGroup("Chaos")]
    [ShowIf("enableHardBraking")]
    [Tooltip("Chance to brake hard at each check.")]
    [Range(0f, 1f)]
    [SerializeField] private float hardBrakeChance = 0.35f;

    [TitleGroup("Chaos")]
    [ShowIf("enableHardBraking")]
    [MinMaxSlider(0.5f, 10f, true)] [SuffixLabel("s")]
    [SerializeField] private Vector2 hardBrakeCheckInterval = new Vector2(2f, 5f);

    [TitleGroup("Chaos")]
    [ShowIf("enableHardBraking")]
    [MinMaxSlider(0.3f, 4f, true)] [SuffixLabel("s")]
    [SerializeField] private Vector2 hardBrakeDuration = new Vector2(0.8f, 1.8f);

    [TitleGroup("Chaos")]
    [ShowIf("enableHardBraking")]
    [Tooltip("Speed multiplier while braking hard (0.2 = down to 20% of cruise).")]
    [Range(0f, 0.8f)]
    [SerializeField] private float hardBrakeSpeedFactor = 0.2f;

    [TitleGroup("Chaos")]
    [ShowIf("enableHardBraking")]
    [Tooltip("Only brakes hard if the player is behind it by at least this much (keeps it fair).")]
    [SuffixLabel("m")]
    [SerializeField] private float hardBrakeMinDistance = 25f;

    [TitleGroup("Chaos")]
    [ShowIf("enableHardBraking")]
    [Tooltip("...and by no more than this.")]
    [SuffixLabel("m")]
    [SerializeField] private float hardBrakeMaxDistance = 90f;

    [TitleGroup("Erratic Drivers")]
    [Tooltip("Chance a car is erratic: it changes lanes often, even if the player is far away.")]
    [Range(0f, 1f)]
    [SerializeField] private float erraticChance = 0.3f;

    [TitleGroup("Erratic Drivers")]
    [SerializeField] private Vector2Int erraticChanges = new Vector2Int(3, 7);

    [TitleGroup("Erratic Drivers")]
    [MinMaxSlider(0.3f, 8f, true)] [SuffixLabel("s")]
    [SerializeField] private Vector2 erraticInterval = new Vector2(0.8f, 2.5f);

    [TitleGroup("Lane Change Warning")]
    [Tooltip("Warning time before a normal lane change starts.")]
    [MinMaxSlider(0f, 2f, true)] [SuffixLabel("s")]
    [SerializeField] private Vector2 signalTime = new Vector2(0.4f, 0.8f);

    [TitleGroup("Lane Change Warning")]
    [Tooltip("Warning time before a cut-in into the player's lane. Shorter = harder.")]
    [MinMaxSlider(0f, 2f, true)] [SuffixLabel("s")]
    [SerializeField] private Vector2 cutInSignalTime = new Vector2(0.25f, 0.45f);

    [TitleGroup("Lane Change Warning")]
    [Tooltip("Yaw twitch toward the new lane during the warning.")]
    [SuffixLabel("deg")]
    [SerializeField] private float signalYaw = 3f;

    [TitleGroup("Formations")]
    [Tooltip("Chance a spawn point becomes a row of cars with open gap(s).")]
    [Range(0f, 1f)]
    [SerializeField] private float formationChance = 0.2f;

    [TitleGroup("Formations")]
    [Tooltip("Min/max open lanes in a formation. At least one lane is always left open.")]
    [SerializeField] private Vector2Int formationOpenLanes = new Vector2Int(1, 2);

    [TitleGroup("Formations")]
    [Tooltip("Random Z offset per car in a formation, so it isn't a perfect wall.")]
    [SuffixLabel("m")]
    [SerializeField] private float formationStagger = 6f;

    [TitleGroup("Formations")]
    [Tooltip("Z distance skipped after a formation.")]
    [SerializeField] private Vector2 formationRecovery = new Vector2(25f, 45f);

    [TitleGroup("Formations")]
    [Tooltip("Chance a car beside a gap (of 2+ lanes) slides into it as the player approaches.")]
    [Range(0f, 1f)]
    [SerializeField] private float gapCloserChance = 0.35f;
    private const float KmphToUnits = 1000f / 3600f;
    private float startZ;

private enum Archetype { Normal, Slow, Fast }

    private enum YieldMode { None, SpeedUp, Brake, LaneChange }

    // One car the player will reach soon: when, and which lanes its body covers.
    private struct WallThreat
    {
        public ActiveCar car;
        public float ttc;   // seconds until the player reaches it
        public int mask;    // bit n = lane n is covered
    }

    private class ActiveCar
    {
        public GameObject go;
        public int prefabIndex;
        public Archetype type;
        public float triggerTTC;
        public bool aggressive;
        public bool cuttingIn;
        public bool cutInCandidate;
        public float x, z;
        public float baseSpeed;        // cruise speed before drift / braking
        public float desiredSpeed;
        public float speed;

        public int lane;
        public bool changing;
        public float changeT;
        public float startX, endX;
        public float nextChangeTimer;
        public int changesLeft;
        public bool blocked;

        // erratic / chaos
        public bool erratic;
        public float driftTimer;
        public bool canHardBrake;
        public bool hardBraking;
        public float hardBrakeTimer;
        public float brakeCheckTimer;

        // lane change warning
        public bool signalling;
        public float signalTimer;
        public int pendingLane;
        public float pendingX;
        public bool pendingCut;
        public float signalDir;

        // formations
        public int preferLane;         // -1 = none

        // wall avoidance
        public bool yielding;
        public YieldMode yieldMode;
        public float yieldSpeed;
        public float yieldTimer;
    }

    private readonly Dictionary<int, Queue<GameObject>> pools = new Dictionary<int, Queue<GameObject>>();
    private readonly List<ActiveCar> active = new List<ActiveCar>();
    private readonly Stack<ActiveCar> freeStates = new Stack<ActiveCar>();
    private Transform container;
    private CarController carController;
    private float nextSpawnZ;
    private float laneWidth = 3f;
    private float playerX, playerZ, playerSpeed;
    private int playerLane;
    private bool playerSettled;
    private float cutInCooldownTimer;

    private readonly List<WallThreat> threats = new List<WallThreat>();
    private readonly List<WallThreat> trial = new List<WallThreat>();
    private int wallsResolved;
    private const float WallPatience = 1.2f;   // give a fresh fix this long before picking another car
    private static readonly float[] SpeedUpFactors = { 0.8f, 0.9f, 1.0f, 1.1f };   // x player speed
    private static readonly float[] BrakeFactors = { 0.7f, 0.5f, 0.3f, 0.1f };      // x own speed
    private static readonly System.Comparison<WallThreat> ThreatOrder = (a, b) => a.ttc.CompareTo(b.ttc);

    [FoldoutGroup("Debug Runtime")]
    [ShowIf("@UnityEngine.Application.isPlaying")]
    [ShowInInspector, ReadOnly]
    private int ActiveTrafficCount => active.Count;

    [FoldoutGroup("Debug Runtime")]
    [ShowIf("@UnityEngine.Application.isPlaying")]
    [ShowInInspector, ReadOnly]
    private int WallsResolved => wallsResolved;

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

        if (carController.LaneCount > 1)
            laneWidth = Mathf.Abs(carController.GetLaneCenterX(1) - carController.GetLaneCenterX(0));

        nextSpawnZ = TargetZ() + spawnGapZ.x;

        startZ = TargetZ();
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt > 0f) UpdateTraffic(dt);
        FillAhead();
        RecycleBehind();
    }

    private float TargetZ() => target != null ? target.position.z : 0f;
    private float Overlap => laneWidth * lateralOverlapFactor;

    // ------------------------------------------------------------ simulation

    private void UpdateTraffic(float dt)
    {
        playerX = target.position.x;
        playerZ = target.position.z;
        playerSpeed = carController.CurrentSpeedKmph * KmphToUnits;

        playerLane = NearestLane(playerX);
        playerSettled = Mathf.Abs(playerX - carController.GetLaneCenterX(playerLane)) < laneWidth * 0.3f;
        if (cutInCooldownTimer > 0f) cutInCooldownTimer -= dt;
        if (enableCutIn && enableLaneChanges) RankCutInCandidates();
        if (enableWallAvoidance) UpdateWallAvoidance(dt);

        // Pass 1: decide speed and lane changes from the current positions.
        for (int i = 0; i < active.Count; i++)
        {
            ActiveCar c = active[i];
            if (c.go == null) continue;

            UpdateSpeed(c, dt);
            if (enableLaneChanges) UpdateLaneChange(c, dt);
        }

        // Pass 2: move everyone.
        for (int i = 0; i < active.Count; i++)
        {
            ActiveCar c = active[i];
            if (c.go == null) continue;

            c.z += c.speed * dt;
            ApplyTransform(c);
        }
    }

    // ---- braking ----

    private ActiveCar FindLeader(ActiveCar c, out float gap)
    {
        ActiveCar best = null;
        gap = float.MaxValue;
        float overlap = Overlap;

        for (int i = 0; i < active.Count; i++)
        {
            ActiveCar o = active[i];
            if (o == c || o.go == null) continue;
            if (o.z <= c.z) continue;                          // behind us
            if (Mathf.Abs(o.x - c.x) >= overlap) continue;     // not in our path

            float g = o.z - c.z - carLength;
            if (g < gap) { gap = g; best = o; }
        }
        return best;
    }

    private void UpdateSpeed(ActiveCar c, float dt)
    {
        float targetSpeed = c.desiredSpeed;
        bool yieldingSpeed = c.yielding && (c.yieldMode == YieldMode.SpeedUp || c.yieldMode == YieldMode.Brake);
        if (yieldingSpeed) targetSpeed = c.yieldSpeed;
        c.blocked = false;

        ActiveCar leader = FindLeader(c, out float gap);

        if (leader != null)
        {
            // Brake earlier the faster we are closing in.
            float closing = Mathf.Max(0f, c.speed - leader.speed);
            float brakeDist = closing * closing / (2f * brakeDecel);
            float safeGap = minFollowGap + c.speed * headwayTime + brakeDist;

            if (gap < safeGap)
            {
                // 0 at the minimum gap (stop), 1 at the safe gap (match leader).
                float k = Mathf.InverseLerp(minFollowGap, safeGap, gap);
                targetSpeed = Mathf.Min(targetSpeed, leader.speed * k);
                c.blocked = targetSpeed < c.desiredSpeed - 0.1f;
            }
        }

        float rate = yieldingSpeed
            ? (targetSpeed < c.speed ? yieldBrake : yieldAccel)
            : (targetSpeed < c.speed ? brakeDecel : accel);
        c.speed = Mathf.MoveTowards(c.speed, targetSpeed, rate * dt);

        if (leader != null)
        {
            // Hard guarantee: never close the gap below 0.2 m this frame.
            float maxSpeed = leader.speed + Mathf.Max(0f, gap - 0.2f) / dt;
            c.speed = Mathf.Min(c.speed, maxSpeed);
        }

        c.speed = Mathf.Max(0f, c.speed);
    }

    // ---- lane changing ----

    private void UpdateLaneChange(ActiveCar c, float dt)
    {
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
                c.nextChangeTimer = c.erratic
                    ? Random.Range(erraticInterval.x, erraticInterval.y)
                    : Random.Range(laneChangeInterval.x, laneChangeInterval.y);
                c.triggerTTC = Random.Range(triggerTime.x, triggerTime.y);
            }
            return;
        }

        // Warning phase: wiggle toward the new lane, then re-check and go.
        if (c.signalling)
        {
            c.signalTimer -= dt;
            if (c.signalTimer > 0f) return;

            c.signalling = false;
            bool ok = IsLaneClear(c, c.pendingX, c.pendingCut) && (!c.pendingCut || playerSettled);
            if (ok) StartChange(c, c.pendingLane, c.pendingX, c.pendingCut);
            else
            {
                c.cuttingIn = false;      // release the cut-in slot
                c.nextChangeTimer = 0.5f;
            }
            return;
        }

        if (c.yielding) return;   // busy opening a gap for the player

        if (c.aggressive && enableCutIn)
        {
            if (c.cutInCandidate) TryStartCutIn(c);
            return;
        }

        if (c.changesLeft <= 0) return;

        c.nextChangeTimer -= dt;
        if (c.nextChangeTimer > 0f) return;

        // Erratic cars swerve on their own; others react to the player.
        bool want = c.erratic || (changeWhenPlayerBehind ? PlayerIsApproaching(c) : true);
        if (overtakeWhenBlocked && c.blocked) want = true;
        if (!want) return;

        if (TryStartLaneChange(c)) c.changesLeft--;
        else c.nextChangeTimer = 0.3f;
    }

    private bool TrySpawnFormation(float z)
    {
        int laneCount = carController.LaneCount;
        if (laneCount < 3) return false;

        int open = Mathf.Clamp(Random.Range(formationOpenLanes.x, formationOpenLanes.y + 1), 1, laneCount - 1);
        int openStart = Random.Range(0, laneCount - open + 1);

        float baseKmph = Random.Range(trafficSpeedKmph.x, trafficSpeedKmph.y);
        int spawned = 0;

        for (int lane = 0; lane < laneCount; lane++)
        {
            if (lane >= openStart && lane < openStart + open) continue;

            float zz = z + Random.Range(0f, formationStagger);
            if (!IsSpawnClear(carController.GetLaneCenterX(lane), zz)) continue;

            float speed = baseKmph * Random.Range(0.95f, 1.05f) * KmphToUnits;
            ActiveCar c = SpawnCar(Random.Range(0, trafficPrefabs.Length), lane, zz, speed, Archetype.Normal);
            if (c == null) continue;

            // Hold the formation: no cut-ins, swerving or hard braking.
            c.aggressive = false;
            c.erratic = false;
            c.canHardBrake = false;
            c.changesLeft = 0;
            spawned++;

            // Cars beside a wide gap may slide into it as the player approaches.
            bool besideGap = lane == openStart - 1 || lane == openStart + open;
            if (open >= 2 && besideGap && Random.value < gapCloserChance)
            {
                c.changesLeft = 1;
                c.nextChangeTimer = Random.Range(0.5f, 1.5f);
                c.preferLane = lane < openStart ? lane + 1 : lane - 1;
            }
        }
        return spawned >= 2;
    }
    private bool TryStartCutIn(ActiveCar c)
    {
        if (cutInCooldownTimer > 0f) return false;
        if (CountCutInsInProgress() >= maxSimultaneousCutIns) return false;
        if (!playerSettled) return false;

        int newLane = c.lane + (playerLane > c.lane ? 1 : -1);
        if (newLane < 0 || newLane >= carController.LaneCount) return false;

        bool intoPlayerLane = newLane == playerLane;
        float newX = carController.GetLaneCenterX(newLane);

        if (!IsLaneClear(c, newX, intoPlayerLane)) return false;

        BeginChange(c, newLane, newX, intoPlayerLane);
        return true;
    }

    private bool TryStartLaneChange(ActiveCar c)
    {
        int laneCount = carController.LaneCount;
        if (laneCount < 2) return false;

        // Gap closers go straight for their target lane; everyone else picks a random side first.
        bool targeted = c.preferLane >= 0 && c.preferLane != c.lane;
        int first = targeted ? (int)Mathf.Sign(c.preferLane - c.lane) : (Random.value < 0.5f ? -1 : 1);
        int options = targeted ? 1 : 2;

        for (int k = 0; k < options; k++)
        {
            int newLane = c.lane + (k == 0 ? first : -first);
            if (newLane < 0 || newLane >= laneCount) continue;

            float newX = carController.GetLaneCenterX(newLane);
            if (!IsLaneClear(c, newX)) continue;

            BeginChange(c, newLane, newX, false);
            return true;
        }
        return false;
    }

    // Starts the warning (or the move immediately if the warning time is ~0).
    private void BeginChange(ActiveCar c, int newLane, float newX, bool intoPlayerLane)
    {
        float wait = intoPlayerLane
            ? Random.Range(cutInSignalTime.x, cutInSignalTime.y)
            : Random.Range(signalTime.x, signalTime.y);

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

        if (intoPlayerLane) c.cuttingIn = true; // reserve the cut-in slot
    }

    private void UpdateChaos(ActiveCar c, float dt)
    {
        if (c.type == Archetype.Slow) { c.desiredSpeed = c.baseSpeed; return; }

        if (c.hardBraking)
        {
            c.hardBrakeTimer -= dt;
            c.desiredSpeed = c.baseSpeed * hardBrakeSpeedFactor;
            if (c.hardBrakeTimer <= 0f)
            {
                c.hardBraking = false;
                c.desiredSpeed = c.baseSpeed;
            }
            return;
        }

        c.driftTimer -= dt;
        if (c.driftTimer <= 0f)
        {
            c.driftTimer = Random.Range(2f, 6f);
            c.desiredSpeed = c.baseSpeed * Random.Range(1f - speedDrift, 1f + speedDrift);
        }

        if (!enableHardBraking || !c.canHardBrake) return;

        c.brakeCheckTimer -= dt;
        if (c.brakeCheckTimer > 0f) return;
        c.brakeCheckTimer = Random.Range(hardBrakeCheckInterval.x, hardBrakeCheckInterval.y);

        float behind = c.z - playerZ; // > 0: player is behind this car
        if (behind < hardBrakeMinDistance || behind > hardBrakeMaxDistance) return;
        if (c.changing || c.signalling) return;
        if (Random.value > hardBrakeChance) return;

        c.hardBraking = true;
        c.hardBrakeTimer = Random.Range(hardBrakeDuration.x, hardBrakeDuration.y);
    }
    
    private void StartChange(ActiveCar c, int newLane, float newX, bool intoPlayerLane)
    {
        c.changing = true;
        c.changeT = 0f;
        c.startX = c.x;
        c.endX = newX;
        c.lane = newLane;

        if (intoPlayerLane)
        {
            c.cuttingIn = true;
            c.aggressive = false;   // one cut-in per car
            c.changesLeft = 0;
            cutInCooldownTimer = Random.Range(cutInCooldown.x, cutInCooldown.y);
        }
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

    private int CountCutInsInProgress()
    {
        int n = 0;
        for (int i = 0; i < active.Count; i++)
            if (active[i].go != null && active[i].cuttingIn) n++;
        return n;
    }

    // Can this car cut in right now (lane range, and far enough ahead for the player to react)?
    private bool CutInEligible(ActiveCar c)
    {
        if (c.go == null || !c.aggressive || c.changing || c.signalling) return false;

        int offset = Mathf.Abs(c.lane - playerLane);
        if (offset < 1 || offset > cutInLaneRange) return false;

        float dz = c.z - playerZ; // > 0 means ahead of the player
        float closing = Mathf.Max(0f, playerSpeed - c.speed);
        float required = minCutInDistance + closing * (laneChangeDuration + playerReactionTime);
        float upper = Mathf.Max(cutInMaxDistance, required + 5f);

        return dz >= required && dz <= upper;
    }

    // Marks the nearest-to-player eligible cars as candidates for this frame.
    private void RankCutInCandidates()
    {
        for (int i = 0; i < active.Count; i++) active[i].cutInCandidate = false;

        if (cutInCooldownTimer > 0f) return;
        if (CountCutInsInProgress() >= maxSimultaneousCutIns) return;

        for (int k = 0; k < cutInNearestCount; k++)
        {
            ActiveCar best = null;
            float bestDz = float.MaxValue;

            for (int i = 0; i < active.Count; i++)
            {
                ActiveCar c = active[i];
                if (c.cutInCandidate || !CutInEligible(c)) continue;

                float dz = c.z - playerZ;
                if (dz < bestDz) { bestDz = dz; best = c; }
            }

            if (best == null) break;
            best.cutInCandidate = true;
        }
    }
    
    // True when the player is behind this car, close enough (scaled by closing speed), but not too close.
    private bool PlayerIsApproaching(ActiveCar c)
    {
        float dist = c.z - playerZ;                       // > 0 means the player is behind this car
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
            if (o == c || o.go == null) continue;

            // A car mid-change occupies both its start and end lane.
            bool inLane = Mathf.Abs(o.x - newX) < overlap ||
                        (o.changing && Mathf.Abs(o.endX - newX) < overlap) ||
                        (o.signalling && Mathf.Abs(o.pendingX - newX) < overlap);
            if (!inLane) continue;

            float dz = o.z - c.z;
            if (dz >= 0f)
            {
                float need = clearAhead + Mathf.Max(0f, c.speed - o.speed) * closingTime;
                if (dz < need) return false;
            }
            else
            {
                float need = clearBehind + Mathf.Max(0f, o.speed - c.speed) * closingTime;
                if (-dz < need) return false;
            }
        }

        // Never merge into the player's lane if the player would reach us while merging.
        if (!ignorePlayer && Mathf.Abs(playerX - newX) < overlap)
        {
            float dz = c.z - playerZ; // > 0 means the player is behind us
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
        float yaw = facingYaw;

        if (c.changing)
        {
            // Turn slightly toward the new lane (derivative of the SmoothStep).
            float t = Mathf.Clamp01(c.changeT);
            float dxdt = (c.endX - c.startX) * 6f * t * (1f - t) / laneChangeDuration;
            float angle = Mathf.Atan2(dxdt, Mathf.Max(c.speed, 1f)) * Mathf.Rad2Deg;
            yaw += Mathf.Clamp(angle, -maxLaneChangeYaw, maxLaneChangeYaw);
        }
        else if (c.signalling)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 22f);
            yaw += c.signalDir * signalYaw * pulse;
        }

        c.go.transform.SetPositionAndRotation(new Vector3(c.x, spawnY, c.z), Quaternion.Euler(0f, yaw, 0f));
    }

    // ------------------------------------------------------------ wall avoidance

    // Looks ahead for rows of cars that cover every lane the player can still reach,
    // and makes ONE car of that row change lane, speed up or slow down to open a gap.
    private void UpdateWallAvoidance(float dt)
    {
        // Let cars that finished their job go back to normal.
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

        BuildThreats();
        if (threats.Count == 0) return;
        if (!FindWall(threats, wallBandTime, float.MaxValue, out int first, out int last)) return;

        // Someone is already fixing this row - give them a moment before picking another car.
        for (int k = first; k <= last; k++)
        {
            ActiveCar y = threats[k].car;
            if (y.yielding && y.yieldTimer < WallPatience) return;
        }

        ResolveWall(first, last);
    }

    private void ResolveWall(int first, int last)
    {
        float band = wallBandTime * yieldMarginFactor;
        float maxStart = threats[last].ttc + band;   // only judge the row we are fixing

        // Pass 0: normal cars only. Pass 1: slow blockers may help too.
        for (int pass = 0; pass < 2; pass++)
        {
            bool slowOk = pass == 1;
            if (yieldByLaneChange && TryYieldLaneChange(first, last, band, maxStart, slowOk)) return;
            if (TryYieldSpeed(first, last, band, maxStart, slowOk)) return;
        }
    }

    private bool TryYieldLaneChange(int first, int last, float band, float maxStart, bool slowOk)
    {
        if (!enableLaneChanges) return false;

        // The whole move must be finished before the player gets there.
        float needed = laneChangeDuration + signalTime.y + 0.3f;
        if (threats[first].ttc < needed) return false;

        for (int k = first; k <= last; k++)
        {
            ActiveCar c = threats[k].car;
            if (!CanYield(c, slowOk)) continue;

            for (int s = 0; s < 2; s++)
            {
                int newLane = c.lane + (s == 0 ? -1 : 1);
                if (newLane < 0 || newLane >= carController.LaneCount) continue;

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

                if (speedUp ? TrySpeedUp(k, c, band, maxStart) : TryBrake(k, c, band, maxStart))
                    return true;
            }
        }
        return false;
    }

    // Speed up so the player reaches this car much later (or never) - the lane opens up behind it.
    private bool TrySpeedUp(int k, ActiveCar c, float band, float maxStart)
    {
        float hi = carController.NitrousTopSpeedKmph * 0.9f * KmphToUnits;

        ActiveCar leader = FindLeader(c, out float gap);
        if (leader != null && gap < 40f) hi = Mathf.Min(hi, leader.speed + 0.5f);   // can't outrun the car in front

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

    // Slow down so this car is reached clearly BEFORE the rest of the row - the player weaves behind it.
    private bool TryBrake(int k, ActiveCar c, float band, float maxStart)
    {
        if (c.speed < 3f) return false;

        for (int i = 0; i < BrakeFactors.Length; i++)
        {
            float v = c.speed * BrakeFactors[i];

            float t = PredictCatchTime(c, v, yieldBrake);
            if (t < wallMinCatchTime) continue;   // would be on the player too fast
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
        wallsResolved++;
    }

    private bool CanYield(ActiveCar c, bool slowOk)
    {
        if (c.go == null || c.yielding || c.changing || c.signalling || c.cuttingIn) return false;
        return slowOk || c.type != Archetype.Slow;
    }

    // Collects every car the player will reach soon, sorted by arrival time.
    private void BuildThreats()
    {
        threats.Clear();
        for (int i = 0; i < active.Count; i++)
        {
            ActiveCar c = active[i];
            if (c.go == null) continue;

            float t = CatchTime(c);
            if (t < wallMinCatchTime || t > wallLookAheadTime) continue;

            threats.Add(new WallThreat { car = c, ttc = t, mask = CoverMask(c) });
        }
        threats.Sort(ThreatOrder);
    }

    // Seconds until the player reaches this car (infinity if it is not being caught).
    private float CatchTime(ActiveCar c)
    {
        float dz = c.z - playerZ;
        float closing = playerSpeed - c.speed;
        if (dz <= 0f || closing < 0.5f) return float.PositiveInfinity;
        return dz / closing;
    }

    // Same, but if the car ramped to targetSpeed at the given rate (player speed assumed constant).
    private float PredictCatchTime(ActiveCar c, float targetSpeed, float rate)
    {
        const float step = 0.05f;
        float horizon = wallLookAheadTime + 3f;
        float v = c.speed;
        float rel = c.z - playerZ;

        for (float t = 0f; t < horizon; t += step)
        {
            v = Mathf.MoveTowards(v, targetSpeed, rate * step);
            rel += (v - playerSpeed) * step;
            if (rel <= 0f) return t + step;
        }
        return float.PositiveInfinity;
    }

    // Bit mask of the lanes this car occupies (including the lane it is moving or signalling into).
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

    // Lanes the player can still steer into before arriving at time t (own lane always counts).
    private int ReachableMask(float t)
    {
        int mask = 1 << playerLane;
        for (int l = 0; l < carController.LaneCount; l++)
        {
            float lateral = Mathf.Abs(carController.GetLaneCenterX(l) - playerX) / Mathf.Max(0.1f, playerSteerSpeed);
            if (lateral + playerReactionDelay <= t) mask |= 1 << l;
        }
        return mask;
    }

    // Slides a time window over the sorted threats; a wall is a window whose cars cover every reachable lane.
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

    // "What if car k had this arrival time / lane mask instead - would the row still be a wall?"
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

    // ------------------------------------------------------------ spawning

    private void FillAhead()
    {
        float aheadLimit = TargetZ() + CurrentSpawnAhead();
        float density = Mathf.Max(0.1f, CurrentDensity());

        while (nextSpawnZ <= aheadLimit)
        {
            if (Random.value < formationChance && TrySpawnFormation(nextSpawnZ))
            {
                nextSpawnZ += Random.Range(formationRecovery.x, formationRecovery.y) / density;
                continue;
            }

            if (!TryPickLane(nextSpawnZ, out int lane))
            {
                nextSpawnZ += Random.Range(spawnGapZ.x, spawnGapZ.y) / density;
                continue;
            }

            Archetype type = RollArchetype();
            int prefabIndex = Random.Range(0, trafficPrefabs.Length);
            SpawnCar(prefabIndex, lane, nextSpawnZ, RollSpeed(type), type);
            nextSpawnZ += Random.Range(spawnGapZ.x, spawnGapZ.y) / density;
        }
    }

    private bool TryPickLane(float spawnZ, out int lane)
    {
        int laneCount = carController.LaneCount;
        const int maxAttempts = 8;

        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            int candidate = Random.Range(0, laneCount);
            if (IsSpawnClear(carController.GetLaneCenterX(candidate), spawnZ))
            {
                lane = candidate;
                return true;
            }
        }

        lane = 0;
        return false;
    }

    // Checks the cars that really exist now (they change lanes and speeds, so spawn history isn't enough).
    private bool IsSpawnClear(float laneX, float z)
    {
        float overlap = Overlap;

        for (int i = 0; i < active.Count; i++)
        {
            ActiveCar o = active[i];
            if (o.go == null) continue;

            bool inLane = Mathf.Abs(o.x - laneX) < overlap ||
                          (o.changing && Mathf.Abs(o.endX - laneX) < overlap);
            if (!inLane) continue;

            if (Mathf.Abs(o.z - z) < minLaneGapZ) return false;
        }
        return true;
    }

    private void RecycleBehind()
    {
        float behindLimit = TargetZ() - despawnBehindDistance;

        for (int i = active.Count - 1; i >= 0; i--)
        {
            ActiveCar car = active[i];
            if (car.go == null || car.z < behindLimit)
            {
                if (car.go != null) ReturnToPool(car.prefabIndex, car.go);
                car.go = null;
                freeStates.Push(car);
                active.RemoveAt(i);
            }
        }
    }

    private ActiveCar SpawnCar(int prefabIndex, int lane, float z, float speedUnits, Archetype type)
    {
        GameObject prefab = trafficPrefabs[prefabIndex];
        if (prefab == null) return null;

        GameObject go = GetFromPool(prefabIndex, prefab);

        ActiveCar c = freeStates.Count > 0 ? freeStates.Pop() : new ActiveCar();
        c.go = go;
        c.prefabIndex = prefabIndex;
        c.type = type;
        c.x = carController.GetLaneCenterX(lane);
        c.z = z;
        c.baseSpeed = speedUnits;
        c.desiredSpeed = speedUnits;
        c.speed = speedUnits;
        c.lane = lane;
        c.changing = false;
        c.changeT = 0f;
        c.startX = c.endX = c.x;
        c.nextChangeTimer = 0f;
        c.triggerTTC = Random.Range(triggerTime.x, triggerTime.y);
        c.blocked = false;
        c.cuttingIn = false;
        c.cutInCandidate = false;
        c.signalling = false;
        c.hardBraking = false;
        c.preferLane = -1;
        c.yielding = false;
        c.yieldMode = YieldMode.None;
        c.yieldTimer = 0f;
        c.driftTimer = Random.Range(1f, 4f);
        c.brakeCheckTimer = Random.Range(hardBrakeCheckInterval.x, hardBrakeCheckInterval.y);

        bool slow = type == Archetype.Slow;
        c.aggressive = !slow && enableCutIn && Random.value < aggressiveChance;
        c.erratic = !slow && Random.value < erraticChance;
        c.canHardBrake = !slow && enableHardBraking && Random.value < hardBrakerShare;

        if (slow) c.changesLeft = 0;
        else if (c.erratic)
        {
            c.changesLeft = Random.Range(erraticChanges.x, erraticChanges.y + 1);
            c.nextChangeTimer = Random.Range(0.3f, erraticInterval.y);
        }
        else c.changesLeft = Random.Range(laneChangesPerCar.x, laneChangesPerCar.y + 1);

        ApplyTransform(c);
        go.SetActive(true);
        active.Add(c);
        return c;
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

    private float CurrentDensity()
    {
        if (!difficultyRamp) return maxDensityMultiplier;
        float t = Mathf.Clamp01((TargetZ() - startZ) / Mathf.Max(1f, rampDistance));
        return Mathf.Lerp(1f, maxDensityMultiplier, t);
    }

    private float CurrentSpawnAhead()
    {
        float playerMs = carController.CurrentSpeedKmph * KmphToUnits;
        return Mathf.Max(spawnAheadDistance, playerMs * spawnAheadSeconds);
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