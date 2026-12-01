using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
public sealed class TireSurfaceEffects : MonoBehaviour
{
    private enum RoadFinish { UseSurfaceLayers, SandyShoulders, CityAsphalt }

    [Header("Surfaces")]
    private RoadFinish roadFinish;
    [Min(0.1f)] [SerializeField] private float shoulderBlendWidth = 2.5f;
    [SerializeField] private LayerMask groundLayers = Physics.DefaultRaycastLayers;

    [SerializeField] private LayerMask dirtLayers;

    [Header("Wheel Binding")]
    [SerializeField] private string[] additionalWheelNames = new string[0];

    [Header("Traffic Prefabs")]
    [SerializeField] private bool bindOwnModel;

    [SerializeField] private string tireGroupName = "TIREPARTS";
    [SerializeField] private string frontLeftName = "TIRE1";
    [SerializeField] private string frontRightName = "TIRE2";

    [Header("Appearance")]
    [SerializeField] private Color dustColor =
        new Color(0.60f, 0.49f, 0.36f, 0.38f);

    [SerializeField] private Color smokeColor =
        new Color(0.77f, 0.79f, 0.81f, 0.30f);

    [Min(0f)] [SerializeField] private float dustRate = 22f;

    [Min(0f)] [SerializeField] private float smokeRate = 18f;

    [Min(0.05f)] [SerializeField] private float dustSpacing = 0.32f;

    [Min(0.05f)] [SerializeField] private float smokeSpacing = 0.24f;

    [Header("Driving Response")]
    [Min(0f)] [SerializeField] private float dustStartsAt = 2f;

    [Min(0f)] [SerializeField] private float brakingStartsAt = 7f;

    [Min(0f)] [SerializeField] private float sidewaysStartsAt = 2f;

    [Min(0.01f)] [SerializeField] private float sampleInterval = 0.05f;

    [Header("Player Tire Trails")]
    [SerializeField] private bool showTireTrails = true;
    [SerializeField] private Color trailColor = new Color(0.08f, 0.075f, 0.07f, 0.78f);
    [Min(0.05f)] [SerializeField] private float trailWidth = 0.26f;
    [Min(0.1f)] [SerializeField] private float trailLifetime = 1.4f;

    private sealed class Tire
    {
        public Vector3 localContact;
        public Vector3 lastEmissionPoint;
        public float remainder;
        public bool hasEmissionPoint;
        public bool wasOnDirt;
        public Vector3? lastMark;

        public void BreakTrail()
        {
            hasEmissionPoint = false;
            remainder = 0f;
        }
    }

    private readonly List<Tire> tires = new List<Tire>(4);

    private Transform model;
    private RoadSpawner road;
    private ParticleSystem plume;
    private ParticleSystem marks;

    private Vector3 lastPosition;
    private float lastSpeed;
    private float elapsed;
    private bool haveSpeed;
    private bool ownsMaterialReference;
    private System.Random variation;

    private static Material sharedMaterial;
    private static int materialUsers;

    private CarController playerCar;

    [System.Obsolete]
    private void Awake()
    {
        ApplySceneFinish();
        road = FindAnyObjectByType<RoadSpawner>();
        variation = new System.Random(GetEntityId());
        playerCar = GetComponent<CarController>();
    }

    private void ApplySceneFinish()
    {
        switch (gameObject.scene.name)
        {
            case "DesertTheme":
                roadFinish = RoadFinish.SandyShoulders;
                dustColor = new Color(0.72f, 0.56f, 0.39f, 0.53f);
                dustRate = 26f;
                dustSpacing = 0.35f;
                smokeColor = new Color(0.48f, 0.47f, 0.45f, 0.27f);
                smokeRate = 15f;
                smokeSpacing = 0.5f;
                break;
            case "CityTheme":
                roadFinish = RoadFinish.CityAsphalt;
                smokeColor = new Color(0.53f, 0.55f, 0.56f, 0.28f);
                smokeRate = 12f;
                smokeSpacing = 0.65f;
                break;
            default:
                return;
        }

        brakingStartsAt = 3.5f;
        sidewaysStartsAt = 1.8f;
    }

    private void OnEnable()
    {
        ResetMotion();
    }

    private void Start()
    {
        if (!bindOwnModel || model != null) return;

        Transform group = FindPart(transform, tireGroupName);
        if (group == null) group = transform;

        BindVehicle(
            transform,
            group,
            FindPart(group, frontLeftName),
            FindPart(group, frontRightName));
    }

    public void BindVehicle(
        Transform vehicle,
        Transform tireRoot,
        Transform frontLeft,
        Transform frontRight)
    {
        if (plume != null) plume.Clear(false);
        if (marks != null) marks.Clear(false);

        tires.Clear();
        model = vehicle;
        ResetMotion();

        if (vehicle == null) return;
        if (tireRoot == null) tireRoot = vehicle;

        var wheels = new List<Transform>(4);
        AddWheel(wheels, frontLeft);
        AddWheel(wheels, frontRight);

        foreach (string wheelName in additionalWheelNames)
            AddWheel(wheels, FindPart(tireRoot, wheelName));

        foreach (Transform wheel in wheels)
        {
            if (!TryGetWheelBottom(wheel, out Vector3 bottom)) continue;

            tires.Add(new Tire
            {
                localContact = vehicle.InverseTransformPoint(bottom)
            });
        }

        if (tires.Count == 0) return;

        if (plume == null)
            CreatePlume();

        if (plume != null)
        {
            if (playerCar != null && marks == null)
                CreateTireMarks();
            var main = plume.main;
            main.maxParticles = Mathf.Clamp(tires.Count * 100, 100, 500);
        }
    }

    private static void AddWheel(List<Transform> wheels, Transform wheel)
    {
        if (wheel != null && !wheels.Contains(wheel))
            wheels.Add(wheel);
    }

    private static Transform FindPart(Transform root, string partName)
    {
        if (root == null || string.IsNullOrWhiteSpace(partName)) return null;
        if (root.name == partName) return root;

        foreach (Transform child in root)
        {
            Transform match = FindPart(child, partName);
            if (match != null) return match;
        }

        return null;
    }

    private static bool TryGetWheelBottom(Transform wheel, out Vector3 bottom)
    {
        Bounds bounds = default;
        bool foundMesh = false;

        foreach (Renderer mesh in wheel.GetComponentsInChildren<Renderer>(true))
        {
            if (!(mesh is MeshRenderer) && !(mesh is SkinnedMeshRenderer))
                continue;

            if (foundMesh)
                bounds.Encapsulate(mesh.bounds);
            else
                bounds = mesh.bounds;

            foundMesh = true;
        }

        bottom = bounds.center;
        bottom.y = bounds.min.y;
        return foundMesh;
    }

    private void CreatePlume()
    {
        if (sharedMaterial == null)
        {
            Shader shader = Resources.Load<Shader>("TirePlume");
            if (shader == null || !shader.isSupported)
            {
                Debug.LogWarning(
                    "TireSurfaceEffects: Check Assets/Resources/TirePlume.shader " +
                    "and confirm the project uses URP.",
                    this);
                return;
            }

            sharedMaterial = new Material(shader)
            {
                name = "Runtime Tire Plume"
            };
        }

        var child = new GameObject("Tire Dust and Smoke");
        child.layer = gameObject.layer;
        child.transform.SetParent(transform, false);

        plume = child.AddComponent<ParticleSystem>();
        plume.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = plume.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape;

        var emission = plume.emission;
        emission.enabled = false;

        var shape = plume.shape;
        shape.enabled = false;

        var size = plume.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0.00f, 0.65f),
            new Keyframe(0.18f, 1.35f),
            new Keyframe(0.55f, 2.80f),
            new Keyframe(1.00f, 4.00f)));

        var fade = new Gradient();
        fade.SetKeys(
            new[]
            {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(Color.white, 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(1f, 0.12f),
                new GradientAlphaKey(0.55f, 0.48f),
                new GradientAlphaKey(0f, 1f)
            });

        var color = plume.colorOverLifetime;
        color.enabled = true;
        color.color = fade;

        var renderer = plume.GetComponent<ParticleSystemRenderer>();
        var noise = plume.noise;
        noise.enabled = true;
        noise.quality = ParticleSystemNoiseQuality.Low;
        noise.strength = 0.30f;
        noise.frequency = 0.65f;
        noise.scrollSpeed = 0.22f;
        noise.damping = true;

        var spin = plume.rotationOverLifetime;
        spin.enabled = true;
        spin.z = new ParticleSystem.MinMaxCurve(-0.55f, 0.55f);
        renderer.sharedMaterial = sharedMaterial;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        materialUsers++;
        ownsMaterialReference = true;
        plume.Play(false);
    }

    private void CreateTireMarks()
    {
        var child = new GameObject("Player Tire Trails");
        child.layer = gameObject.layer;
        child.transform.SetParent(transform, false);
        marks = child.AddComponent<ParticleSystem>();
        marks.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = marks.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startSize3D = true;
        main.startRotation3D = true;
        main.maxParticles = 8192;
        var emission = marks.emission;
        emission.enabled = false;
        var shape = marks.shape;
        shape.enabled = false;
        var color = marks.colorOverLifetime;
        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.55f), new GradientAlphaKey(0f, 1f) });
        color.color = fade;
        color.enabled = true;
        var renderer = marks.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = sharedMaterial;
        renderer.alignment = ParticleSystemRenderSpace.World;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        marks.Play(false);
    }

    private void LayTireMark(Tire tire, Vector3 point, Vector3 normal, bool changingLane, float opacity)
    {
        point += normal * 0.025f;
        Vector3 previous = tire.lastMark ?? point;
        tire.lastMark = point;
        Vector3 travel = Vector3.ProjectOnPlane(point - previous, normal);
        float length = travel.magnitude;
        if (length < 0.01f) return;

        // Overlap the soft ends of successive ground-aligned stamps.
        Color color = trailColor;
        color.a *= opacity;
        var stamp = new ParticleSystem.EmitParams
        {
            position = (previous + point) * 0.5f,
            rotation3D = Quaternion.LookRotation(normal, travel).eulerAngles,
            startSize3D = new Vector3(trailWidth, length * 1.8f + trailWidth, 1f),
            velocity = Vector3.zero,
            startColor = color,
            startLifetime = trailLifetime
        };
        if (changingLane)
        {
            // Round, overlapping footprints follow the tire even as its lateral direction changes.
            float width = Mathf.Max(0.05f, trailWidth);
            int count = Mathf.Max(1, Mathf.CeilToInt(length / (width * 0.25f)));
            stamp.rotation3D = Quaternion.FromToRotation(Vector3.forward, normal).eulerAngles;
            stamp.startSize3D = new Vector3(width, width, 1f);
            for (int i = 0; i < count; i++)
            {
                stamp.position = Vector3.Lerp(previous, point, (i + 0.5f) / count);
                marks.Emit(stamp, 1);
            }
            return;
        }

        marks.Emit(stamp, 1);
    }

    private void LateUpdate()
    {
        if (plume == null || model == null || tires.Count == 0) return;
        if (Time.deltaTime <= 0f) return;

        elapsed += Time.deltaTime;
        if (elapsed < sampleInterval) return;

        Vector3 displacement = transform.position - lastPosition;

        if (displacement.magnitude > 8f + 100f * elapsed)
        {
            plume.Clear(false);
            ResetMotion();
            return;
        }

        Vector3 velocity = Vector3.ProjectOnPlane(displacement / elapsed, Vector3.up);
        float speed = velocity.magnitude;
        float deceleration = haveSpeed ? (lastSpeed - speed) / elapsed : 0f;
        float sideways = Mathf.Abs(Vector3.Dot(velocity, transform.right));

        float dust = Mathf.Sqrt(Mathf.InverseLerp(
            dustStartsAt, dustStartsAt + 12f, speed));

        float braking = Mathf.InverseLerp(
            brakingStartsAt, brakingStartsAt + 7f, deceleration);

        float sliding = Mathf.InverseLerp(
            sidewaysStartsAt, sidewaysStartsAt + 3.5f, sideways);

        float smoke = Mathf.Sqrt(Mathf.Max(braking, sliding))
                    * Mathf.InverseLerp(0.8f, 3.5f, speed);

        bool brakingPressed = playerCar != null && playerCar.IsBrakePressed;
        if (brakingPressed)
        {
            float brakeWisp = 0.65f * Mathf.InverseLerp(10f, 25f, speed);
            smoke = Mathf.Max(smoke, brakeWisp);
        }

        float steerAmount = playerCar != null ? playerCar.WheelSteerAmount : 0f;
        float trailOpacity = brakingPressed ? Mathf.Lerp(0.5f, 1f, steerAmount) : steerAmount;
        bool marking = showTireTrails && marks != null && playerCar.isActiveAndEnabled &&
            !playerCar.IsCrashed && speed > 0.1f &&
            trailOpacity > 0f;

        foreach (Tire tire in tires)
        {
            if (!marking) tire.lastMark = null;
            if (!marking && dust <= 0f && smoke <= 0f)
            {
                tire.BreakTrail();
                continue;
            }

            Vector3 contact = model.TransformPoint(tire.localContact);

            float shoulderDust = 0f;
            if (roadFinish == RoadFinish.SandyShoulders && road != null)
            {
                float distanceToEdge = road.DrivableRoadWidth * 0.5f - Mathf.Abs(contact.x - road.RoadCenterX);
                shoulderDust = Mathf.SmoothStep(0f, 1f, 1f - distanceToEdge / Mathf.Max(0.1f, shoulderBlendWidth));
                if (shoulderDust > 0f && (road.OverlapsBridge(contact.z, contact.z, out _) ||
                    road.OverlapsTunnel(contact.z, contact.z, out _)))
                    shoulderDust = 0f;
            }

            if (!TryGetSurface(contact, marking || smoke > 0f || shoulderDust > 0f,
                    out Vector3 point, out Vector3 normal, out bool onDirt))
            {
                tire.lastMark = null;
                tire.BreakTrail();
                continue;
            }

            if (marking) LayTireMark(tire, point, normal, sideways > 0.25f || steerAmount > 0f, trailOpacity);

            float dustIntensity = dust;
            if (road != null && roadFinish == RoadFinish.SandyShoulders)
            {
                onDirt = shoulderDust > 0f;
                dustIntensity *= shoulderDust;
            }
            else if (road != null && roadFinish == RoadFinish.CityAsphalt &&
                     Mathf.Abs(point.x - road.RoadCenterX) <= road.DrivableRoadWidth * 0.5f)
            {
                onDirt = false;
            }
            float intensity = onDirt ? dustIntensity : smoke;
            float rate = onDirt ? dustRate : smokeRate;

            if (intensity <= 0f || rate <= 0f)
            {
                tire.BreakTrail();
                continue;
            }

            EmitAlongTrack(tire, point, normal, velocity, onDirt, intensity, rate);
        }

        lastPosition = transform.position;
        lastSpeed = speed;
        haveSpeed = true;
        elapsed = 0f;
    }

    private bool TryGetSurface(
        Vector3 contact,
        bool allowRoadFallback,
        out Vector3 point,
        out Vector3 normal,
        out bool onDirt)
    {
        if (Physics.Raycast(contact + Vector3.up * 0.35f, Vector3.down,
                out RaycastHit hit, 0.75f, groundLayers, QueryTriggerInteraction.Ignore))
        {
            point = hit.point;
            normal = hit.normal;
            onDirt = (dirtLayers.value & (1 << hit.collider.gameObject.layer)) != 0;
            return true;
        }

        point = contact;
        normal = Vector3.up;
        onDirt = false;

        if (allowRoadFallback && road != null &&
            road.TrySurfaceY(contact.x, out float roadY) &&
            Mathf.Abs(contact.y - roadY) <= 0.4f)
        {
            point.y = roadY;
            return true;
        }

        return false;
    }

    private void EmitAlongTrack(
        Tire tire,
        Vector3 point,
        Vector3 normal,
        Vector3 velocity,
        bool onDirt,
        float intensity,
        float rate)
    {
        bool continuous = tire.hasEmissionPoint && tire.wasOnDirt == onDirt;
        Vector3 start = continuous ? tire.lastEmissionPoint : point;

        if (!continuous) tire.remainder = 0f;

        float spacing = Mathf.Max(0.05f, onDirt ? dustSpacing : smokeSpacing);
        float byDistance = Vector3.Distance(start, point) * intensity / spacing;
        float byTime = rate * intensity * Mathf.Min(elapsed, 0.12f);

        float amount = Mathf.Min(Mathf.Max(byDistance, byTime), 8f);
        float carried = tire.remainder;
        int count = Mathf.FloorToInt(carried + amount);
        tire.remainder = carried + amount - count;

        for (int i = 0; i < count; i++)
        {
            float fraction = (i + 1f - carried) / amount;
            Vector3 sample = Vector3.Lerp(start, point, fraction);
            EmitPuff(sample, normal, velocity, onDirt);
        }

        tire.lastEmissionPoint = point;
        tire.wasOnDirt = onDirt;
        tire.hasEmissionPoint = true;
    }

    private void EmitPuff(Vector3 point, Vector3 normal, Vector3 velocity, bool dust)
    {
        float speed = velocity.magnitude;
        Vector3 forward = Vector3.ProjectOnPlane(velocity, normal);

        if (forward.sqrMagnitude < 0.01f)
            forward = Vector3.ProjectOnPlane(transform.forward, normal);

        forward.Normalize();

        Vector3 side = Vector3.Cross(normal, forward).normalized;

        float sideOfVehicle = Vector3.Dot(point - model.position, side);
        Vector3 outward = sideOfVehicle >= 0f ? side : -side;

        bool broadCloud = variation.NextDouble() < (dust ? 0.55 : 0.38);

        float width = dust ? 0.14f : 0.09f;
        Vector3 origin = point
            + side * Range(-width, width)
            + forward * Range(-0.09f, 0.09f);

        float size;
        float lifetime;
        float lift;
        float outwardSpeed;
        Color tint = dust ? dustColor : smokeColor;

        if (dust)
        {
            size = broadCloud ? Range(0.32f, 0.58f) : Range(0.12f, 0.25f);
            lifetime = broadCloud ? Range(0.85f, 1.45f) : Range(0.35f, 0.65f);
            lift = broadCloud ? Range(0.40f, 0.95f) : Range(0.15f, 0.50f);
            outwardSpeed = broadCloud ? Range(0.55f, 1.50f) : Range(0.20f, 0.85f);

            tint.a *= broadCloud ? Range(0.40f, 0.68f) : Range(0.65f, 1f);
        }
        else
        {
            size = broadCloud ? Range(0.24f, 0.42f) : Range(0.10f, 0.20f);
            lifetime = broadCloud ? Range(0.90f, 1.55f) : Range(0.45f, 0.85f);
            lift = broadCloud ? Range(0.75f, 1.40f) : Range(0.35f, 0.80f);
            outwardSpeed = Range(-0.12f, 0.60f);
            tint.a *= broadCloud ? Range(0.48f, 0.78f) : Range(0.70f, 1f);
        }

        if (broadCloud)
        {
            size *= dust ? 1.35f : 1.25f;
            outwardSpeed += dust ? Range(0.55f, 1.05f) : Range(0.20f, 0.55f);
        }

        float wake = Mathf.Min(speed * 0.07f, 2f);
        if (dust && roadFinish == RoadFinish.SandyShoulders)
        {
            lifetime *= 1.65f;
            lift *= 0.55f;
        }
        else if (!dust && roadFinish == RoadFinish.CityAsphalt)
        {
            lifetime *= 0.55f;
        }
        Vector3 particleVelocity =
            normal * lift
            + outward * outwardSpeed
            + forward * wake
            + side * Range(-0.25f, 0.25f);

        origin += normal * (0.025f + size * 0.18f);

        plume.Emit(new ParticleSystem.EmitParams
        {
            position = origin,
            velocity = particleVelocity,
            startSize = size,
            startLifetime = lifetime,
            startColor = tint,
            rotation = Range(0f, 360f)
        }, 1);
    }

    private float Range(float min, float max)
    {
        return Mathf.Lerp(min, max, (float)variation.NextDouble());
    }

    private void ResetMotion()
    {
        lastPosition = transform.position;
        lastSpeed = 0f;
        elapsed = 0f;
        haveSpeed = false;

        foreach (Tire tire in tires)
        {
            tire.lastMark = null;
            tire.BreakTrail();
        }
    }

    private void OnDisable()
    {
        if (marks != null) marks.Clear(false);
        if (plume != null) plume.Clear(false);
    }

    private void OnDestroy()
    {
        if (marks != null) Destroy(marks.gameObject);
        if (plume != null) Destroy(plume.gameObject);
        if (!ownsMaterialReference) return;

        materialUsers--;
        if (materialUsers == 0 && sharedMaterial != null)
        {
            Destroy(sharedMaterial);
            sharedMaterial = null;
        }
    }
}
