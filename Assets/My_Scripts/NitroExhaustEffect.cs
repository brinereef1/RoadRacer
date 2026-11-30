using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[System.Serializable]
public class NitroExhaustSettings
{
    public bool enabled = true;

    public string exhaustName = "NitroExhaust";

    public KeyCode previewKey = KeyCode.F9;

    [Header("Size")]
    [Min(0.1f)] public float flameLength = 1f;
    [Min(0.1f)] public float flameWidth = 1f;

    [Header("Colors")]
    public Color coreColor = new Color(0.82f, 0.93f, 1f, 1f);
    public Color flameColor = new Color(0.2f, 0.45f, 1f, 1f);
    public Color tipColor = new Color(1f, 0.5f, 0.15f, 1f);

    [Header("Layers")]
    public bool sparks = true;
    public bool heatSmoke = true;
    public bool igniteAndBackfire = true;
    public bool glowLight = true;
    [Min(0f)] public float lightIntensity = 3f;

    [Header("Response")]
    [Range(0f, 1f)] public float minimumWhileBoosting = 0.3f;
    [Min(0.1f)] public float riseSpeed = 6f;
    [Min(0.1f)] public float fallSpeed = 5f;
    [Range(0f, 1f)] public float afterglow = 0.35f;

    [Header("Materials (optional)")]
    public Material flameMaterial;
    public Material smokeMaterial;
}

public sealed class NitroExhaustEffect
{
    private readonly NitroExhaustSettings settings;
    private readonly Transform root;
    private readonly float seed;

    private ParticleSystem core;
    private ParticleSystem outer;
    private ParticleSystem sparks;
    private ParticleSystem smoke;
    private Light glow;

    private float level;
    private float afterglow;
    private float flash;
    private bool wasBoosting;

    private const float CoreRate = 150f;
    private const float OuterRate = 95f;
    private const float SparkRate = 32f;
    private const float SmokeRate = 16f;

    private NitroExhaustEffect(Transform exhaust, Transform carRoot, NitroExhaustSettings s)
    {
        settings = s;
        seed = Random.value * 100f;

        GameObject go = new GameObject("NitroFlames");
        go.layer = exhaust.gameObject.layer;
        root = go.transform;
        root.SetParent(exhaust, false);

        root.rotation = Quaternion.LookRotation(-carRoot.forward, carRoot.up);

        Vector3 ls = exhaust.lossyScale;
        root.localScale = new Vector3(1f / Mathf.Max(1e-4f, Mathf.Abs(ls.x)), 1f / Mathf.Max(1e-4f, Mathf.Abs(ls.y)), 1f / Mathf.Max(1e-4f, Mathf.Abs(ls.z)));

        Material additive = NitroExhaustMaterials.Additive(s);
        Material alpha = NitroExhaustMaterials.Alpha(s);

        core = BuildCore(additive);
        outer = BuildOuter(additive);
        if (s.sparks) sparks = BuildSparks(additive);
        if (s.heatSmoke) smoke = BuildSmoke(alpha);
        if (s.glowLight) glow = BuildLight();

        core.Play();
        outer.Play();
        if (sparks != null) sparks.Play();
        if (smoke != null) smoke.Play();
    }

    public static NitroExhaustEffect Create(Transform exhaust, Transform carRoot, NitroExhaustSettings settings)
    {
        return new NitroExhaustEffect(exhaust, carRoot, settings);
    }

    public void Dispose()
    {
        if (root != null) Object.Destroy(root.gameObject);
    }

    private ParticleSystem CreateSystem(string name, Material mat, ParticleSystemSimulationSpace space, int sortingOrder)
    {
        GameObject go = new GameObject(name);
        go.layer = root.gameObject.layer;
        go.transform.SetParent(root, false);

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.duration = 1f;
        main.playOnAwake = true;
        main.simulationSpace = space;
        main.scalingMode = ParticleSystemScalingMode.Local;
        main.gravityModifier = 0f;

        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;

        ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
        r.material = mat;
        r.sortingOrder = sortingOrder;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return ps;
    }

    private static Gradient MakeGradient(Color[] colors, float[] colorTimes, float[] alphas, float[] alphaTimes)
    {
        GradientColorKey[] ck = new GradientColorKey[colors.Length];
        for (int i = 0; i < colors.Length; i++) ck[i] = new GradientColorKey(colors[i], colorTimes[i]);
        GradientAlphaKey[] ak = new GradientAlphaKey[alphas.Length];
        for (int i = 0; i < alphas.Length; i++) ak[i] = new GradientAlphaKey(alphas[i], alphaTimes[i]);

        Gradient g = new Gradient();
        g.SetKeys(ck, ak);
        return g;
    }

    private ParticleSystem BuildCore(Material mat)
    {
        ParticleSystem ps = CreateSystem("Core", mat, ParticleSystemSimulationSpace.Local, 6);

        var main = ps.main;
        main.maxParticles = 220;
        main.startColor = Color.white;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 2.5f;
        shape.radius = 0.012f;

    var color = ps.colorOverLifetime;
    color.enabled = true;

    Color ice = Color.Lerp(settings.coreColor, Color.cyan, 0.35f);
    color.color = new ParticleSystem.MinMaxGradient(MakeGradient(
        new[] { settings.coreColor, ice, settings.flameColor, ice, settings.flameColor },
        new[] { 0f, 0.22f, 0.42f, 0.58f, 1f },
        new[] { 1f, 0.95f, 0.45f, 0.8f, 0f },
        new[] { 0f, 0.22f, 0.42f, 0.58f, 1f }));

    var size = ps.sizeOverLifetime;
    size.enabled = true;
    size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
        new Keyframe(0f, 0.65f),
        new Keyframe(0.22f, 1f),
        new Keyframe(0.42f, 0.48f),
        new Keyframe(0.58f, 0.72f),
        new Keyframe(1f, 0.08f)));

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.09f;
        noise.frequency = 5f;
        noise.scrollSpeed = 3f;
        noise.damping = true;

        ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.lengthScale = 3f;
        r.velocityScale = 0.012f;
        return ps;
    }

    private ParticleSystem BuildOuter(Material mat)
    {
        ParticleSystem ps = CreateSystem("Outer", mat, ParticleSystemSimulationSpace.Local, 5);

        var main = ps.main;
        main.maxParticles = 160;
        main.startColor = Color.white;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 7f;
        shape.radius = 0.02f;

        Color violet = Color.Lerp(settings.flameColor, new Color(0.55f, 0.3f, 0.95f, 1f), 0.5f);
        var color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = new ParticleSystem.MinMaxGradient(MakeGradient(
            new[] { settings.flameColor, violet, settings.tipColor },
            new[] { 0f, 0.5f, 0.9f },
            new[] { 0.75f, 0.5f, 0f },
            new[] { 0f, 0.55f, 1f }));

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.55f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.25f)));

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.22f;
        noise.frequency = 3f;
        noise.scrollSpeed = 2.5f;
        noise.damping = true;

        ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Billboard;
        return ps;
    }

    private ParticleSystem BuildSparks(Material mat)
    {
        ParticleSystem ps = CreateSystem("Sparks", mat, ParticleSystemSimulationSpace.World, 7);

        var main = ps.main;
        main.maxParticles = 120;
        main.gravityModifier = 0.9f;
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.9f, 0.55f, 1f), settings.tipColor);

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 13f;
        shape.radius = 0.02f;

        var color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = new ParticleSystem.MinMaxGradient(MakeGradient(
            new[] { Color.white, new Color(1f, 0.55f, 0.15f, 1f), new Color(0.8f, 0.15f, 0.05f, 1f) },
            new[] { 0f, 0.5f, 1f },
            new[] { 1f, 0.9f, 0f },
            new[] { 0f, 0.6f, 1f }));

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.4f));

        ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.lengthScale = 2.2f;
        r.velocityScale = 0.1f;
        return ps;
    }

    private ParticleSystem BuildSmoke(Material mat)
    {
        ParticleSystem ps = CreateSystem("Haze", mat, ParticleSystemSimulationSpace.World, 4);

        var main = ps.main;
        main.maxParticles = 80;
        main.gravityModifier = -0.04f;
        main.startColor = new Color(0.62f, 0.7f, 0.85f, 0.2f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 18f;
        shape.radius = 0.04f;

        var color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = new ParticleSystem.MinMaxGradient(MakeGradient(
            new[] { Color.white, Color.white },
            new[] { 0f, 1f },
            new[] { 0f, 1f, 0f },
            new[] { 0f, 0.2f, 1f }));

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.7f));

        var rotation = ps.rotationOverLifetime;
        rotation.enabled = true;
        rotation.z = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);

        ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Billboard;
        return ps;
    }

    private Light BuildLight()
    {
        GameObject go = new GameObject("FlameLight");
        go.layer = root.gameObject.layer;
        go.transform.SetParent(root, false);
        go.transform.localPosition = new Vector3(0f, 0f, 0.5f);

        Light l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = settings.flameColor;
        l.range = 4f;
        l.intensity = 0f;
        l.shadows = LightShadows.None;
        l.enabled = false;
        return l;
    }

    public void Tick(float flameTarget, float afterglowTarget, bool boosting, float dt)
    {
        if (root == null || !root.gameObject.activeInHierarchy || dt <= 0f) return;

        float follow = flameTarget > level ? settings.riseSpeed : settings.fallSpeed;
        level = Mathf.MoveTowards(level, flameTarget, follow * dt);
        afterglow = Mathf.MoveTowards(afterglow, afterglowTarget * settings.afterglow, 3f * dt);

        if (settings.igniteAndBackfire)
        {
            if (boosting && !wasBoosting) Burst(0.5f, 6, 8);
            if (!boosting && wasBoosting && level > 0.35f) Burst(1f, 10, 26);
        }
        wasBoosting = boosting;

        flash = Mathf.MoveTowards(flash, 0f, 7f * dt);

        float t = Time.time + seed;
        float flicker = 0.88f + 0.24f * Mathf.PerlinNoise(t * 28f, 0.3f);
        float wobble = 0.94f + 0.12f * Mathf.PerlinNoise(t * 35f, 0.7f);

        float len = Mathf.Lerp(0.4f, 1.05f, level) * settings.flameLength * flicker;
        float wid = Mathf.Lerp(0.55f, 1f, level) * settings.flameWidth * wobble;
        float body = Mathf.Pow(level, 0.75f);

        Drive(core, CoreRate * body, 9f, 13f, len, 0.11f, 0.17f, wid, 0.10f, 0.17f);
        Drive(outer, OuterRate * body, 4.5f, 8f, len, 0.22f, 0.4f, wid, 0.17f, 0.32f);

        if (sparks != null)
            Drive(sparks, SparkRate * (level + afterglow * 0.5f), 6f, 15f, Mathf.Lerp(0.6f, 1f, level), 0.016f, 0.036f, 1f, 0.3f, 0.75f);

        if (smoke != null)
            Drive(smoke, SmokeRate * (level * 0.8f + afterglow), 0.6f, 1.8f, 1f, 0.25f, 0.45f, Mathf.Lerp(0.8f, 1.2f, level), 0.5f, 1.1f);

        if (glow != null)
        {
            float lightLevel = Mathf.Clamp01(level + afterglow * 0.4f) + flash;
            float lightFlicker = 0.85f + 0.3f * Mathf.PerlinNoise(t * 22f, 0.9f);
            glow.intensity = settings.lightIntensity * lightLevel * lightFlicker;
            glow.range = Mathf.Lerp(2.5f, 5.5f, Mathf.Clamp01(lightLevel));
            glow.color = Color.Lerp(settings.flameColor, settings.tipColor, Mathf.Clamp01(0.2f + flash * 0.6f));
            glow.enabled = glow.intensity > 0.03f;
        }
    }

    private static void Drive(ParticleSystem ps, float rate, float speedMin, float speedMax, float lengthScale,
                              float sizeMin, float sizeMax, float widthScale, float lifeMin, float lifeMax)
    {
        var main = ps.main;
        main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin * lengthScale, speedMax * lengthScale);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin * widthScale, sizeMax * widthScale);
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);

        var emission = ps.emission;
        emission.rateOverTime = Mathf.Max(0f, rate);
    }

    private void Burst(float strength, int flameCount, int sparkCount)
    {
        flash = Mathf.Max(flash, strength);

        core.Emit(Mathf.RoundToInt(flameCount * strength));
        outer.Emit(Mathf.RoundToInt(flameCount * strength));
        if (sparks != null) sparks.Emit(Mathf.RoundToInt(sparkCount * strength));
        if (smoke != null && strength > 0.8f) smoke.Emit(3);
    }
}

internal static class NitroExhaustMaterials
{
    private static Texture2D glowTexture;
    private static Material additive;
    private static Material alpha;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        glowTexture = null;
        additive = null;
        alpha = null;
    }

    private static Texture2D GlowTexture()
    {
        if (glowTexture != null) return glowTexture;

        const int size = 64;
        glowTexture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f)) / (size * 0.5f);
                float a = Mathf.Clamp01(1f - d);
                a = a * a * (3f - 2f * a);
                glowTexture.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        glowTexture.Apply();
        return glowTexture;
    }

    private static Material Make(string[] shaderNames)
    {
        for (int i = 0; i < shaderNames.Length; i++)
        {
            Shader shader = Shader.Find(shaderNames[i]);
            if (shader == null) continue;

            Material m = new Material(shader) { mainTexture = GlowTexture() };
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
            return m;
        }

        Debug.LogWarning("NitroExhaustEffect: no particle shader was found. Assign a Flame Material and Smoke Material in the Nitro Exhaust settings.");
        return null;
    }

    public static Material Additive(NitroExhaustSettings s)
    {
        if (s.flameMaterial != null) return s.flameMaterial;
        if (additive == null)
            additive = Make(new[] { "Legacy Shaders/Particles/Additive", "Mobile/Particles/Additive", "Particles/Additive", "Sprites/Default" });
        return additive;
    }

    public static Material Alpha(NitroExhaustSettings s)
    {
        if (s.smokeMaterial != null) return s.smokeMaterial;
        if (alpha == null)
            alpha = Make(new[] { "Legacy Shaders/Particles/Alpha Blended", "Mobile/Particles/Alpha Blended", "Sprites/Default" });
        return alpha;
    }
}