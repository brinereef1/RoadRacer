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
        size.size = new ParticleSystem.MinMaxCurve(
            1f, AnimationCurve.EaseInOut(0f, 0.65f, 1f, 2.35f));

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

        float dust = Mathf.InverseLerp(dustStartsAt, dustStartsAt + 18f, speed);

        float braking = Mathf.InverseLerp(
            brakingStartsAt, brakingStartsAt + 9f, deceleration);
        float sliding = Mathf.InverseLerp(
            sidewaysStartsAt, sidewaysStartsAt + 5f, sideways);
        float smoke = Mathf.Max(braking, sliding) * Mathf.InverseLerp(1f, 5f, speed);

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
        float spread = (float)variation.NextDouble() * 2f - 1f;
        float scale = (float)variation.NextDouble();
        float rotation = (float)variation.NextDouble() * 360f;

        Vector3 side = Vector3.ProjectOnPlane(transform.right, normal);
        Vector3 drift = side * (spread * 0.32f);

        var particle = new ParticleSystem.EmitParams
        {
            position = point + normal * 0.025f + side * (spread * 0.025f),
            velocity = drift + normal * (dust ? 0.35f : 0.65f)
                       + velocity * (dust ? 0.06f : 0.025f),
            startLifetime = (dust ? 0.55f : 0.45f) + scale * 0.38f,
            startSize = (dust ? 0.19f : 0.12f) * (0.75f + scale * 0.6f),
            startColor = dust ? dustColor : smokeColor,
            rotation = rotation
        };

        plume.Emit(particle, 1);
    }

    [ContextMenu("Preview Tire Smoke")]
    private void PreviewTireSmoke()
    {
        if (!Application.isPlaying) return;

        if (model == null || tires.Count == 0 || plume == null)
        {
            string modelName = model != null ? model.name : "(none)";
            Debug.LogWarning(
                $"Tire FX preview: model={modelName}, wheels={tires.Count}, " +
                $"particle system ready={plume != null}.",
                this);
            return;
        }

        plume.Play(false);

        foreach (Tire tire in tires)
        {
            Vector3 point = model.TransformPoint(tire.localContact);
            for (int i = 0; i < 12; i++)
            {
                float angle = i * Mathf.PI / 6f;
                plume.Emit(new ParticleSystem.EmitParams
                {
                    position = point + Vector3.up * 0.08f,
                    velocity = new Vector3(Mathf.Cos(angle), 1.2f, Mathf.Sin(angle)) * 0.5f,
                    startColor = new Color(0.85f, 0.85f, 0.85f, 0.8f),
                    startSize = 0.45f,
                    startLifetime = 2f,
                    rotation = i * 31f
                }, 1);
            }
        }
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