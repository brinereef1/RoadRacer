using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
public sealed class TireSurfaceEffects : MonoBehaviour
{
    [Header("Surfaces")]
    [Tooltip("Include driveable ground and road colliders. Exclude vehicle colliders.")]
    [SerializeField] private LayerMask groundLayers = Physics.DefaultRaycastLayers;

    [Tooltip("Ground collider layers that produce dust.")]
    [SerializeField] private LayerMask dirtLayers;

    [Header("Wheel Binding")]
    [Tooltip("Rear or additional wheel names to find under the selected tire group.")]
    [SerializeField] private string[] additionalWheelNames = new string[0];

    [Header("Traffic Prefabs")]
    [Tooltip("Enable for traffic prefabs. CarController binds the player's selected model.")]
    [SerializeField] private bool bindOwnModel;

    [SerializeField] private string tireGroupName = "TIREPARTS";
    [SerializeField] private string frontLeftName = "TIRE1";
    [SerializeField] private string frontRightName = "TIRE2";

    [Header("Appearance")]
    [SerializeField] private Color dustColor =
        new Color(0.60f, 0.49f, 0.36f, 0.38f);

    [SerializeField] private Color smokeColor =
        new Color(0.77f, 0.79f, 0.81f, 0.30f);

    [Tooltip("Time-based emission per tire at full dust intensity.")]
    [Min(0f)] [SerializeField] private float dustRate = 22f;

    [Tooltip("Time-based emission per tire at full skid intensity.")]
    [Min(0f)] [SerializeField] private float smokeRate = 18f;

    [Tooltip("Distance between dust particles at full intensity, in metres.")]
    [Min(0.05f)] [SerializeField] private float dustSpacing = 0.32f;

    [Tooltip("Distance between smoke particles at full intensity, in metres.")]
    [Min(0.05f)] [SerializeField] private float smokeSpacing = 0.24f;

    [Header("Driving Response")]
    [Tooltip("Speed in metres per second at which dust begins.")]
    [Min(0f)] [SerializeField] private float dustStartsAt = 2f;

    [Tooltip("Deceleration in metres per second squared at which smoke begins.")]
    [Min(0f)] [SerializeField] private float brakingStartsAt = 7f;

    [Tooltip("Sideways speed in metres per second at which smoke begins.")]
    [Min(0f)] [SerializeField] private float sidewaysStartsAt = 2f;

    [Min(0.01f)] [SerializeField] private float sampleInterval = 0.05f;

    private sealed class Tire
    {
        public Vector3 localContact;
        public Vector3 lastEmissionPoint;
        public float remainder;
        public bool hasEmissionPoint;
        public bool wasOnDirt;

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

    private Vector3 lastPosition;
    private float lastSpeed;
    private float elapsed;
    private bool haveSpeed;
    private bool ownsMaterialReference;
    private System.Random variation;

    private static Material sharedMaterial;
    private static int materialUsers;

    [System.Obsolete]
    private void Awake()
    {
        road = FindAnyObjectByType<RoadSpawner>();
        variation = new System.Random(GetEntityId());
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

        foreach (Tire tire in tires)
        {
            if (dust <= 0f && smoke <= 0f)
            {
                tire.BreakTrail();
                continue;
            }

            Vector3 contact = model.TransformPoint(tire.localContact);

            if (!TryGetSurface(contact, smoke > 0f,
                    out Vector3 point, out Vector3 normal, out bool onDirt))
            {
                tire.BreakTrail();
                continue;
            }

            float intensity = onDirt ? dust : smoke;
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
            tire.BreakTrail();
    }

    private void OnDisable()
    {
        if (plume != null) plume.Clear(false);
    }

    private void OnDestroy()
    {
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