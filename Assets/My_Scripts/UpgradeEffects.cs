using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Celebration effects for the upgrade Confirm button. Everything is built in code, so it works with no assets or setup:
// VehicleUpgradeUI creates one automatically if the scene has none. Add it yourself to tweak the look
// or to hook up the optional screen flash, banner text and sound.
public class UpgradeEffects : MonoBehaviour
{
    [Header("Colors")]
    [SerializeField] private Color accentColor = new Color(1f, 0.82f, 0.25f);
    [SerializeField] private Color highlightColor = Color.white;

    [Header("Vehicle")]
    [Tooltip("The vehicle pops up in size and settles back with a springy wobble.")]
    [SerializeField] private bool punchVehicle = true;
    [Range(0f, 0.3f)] [SerializeField] private float vehiclePunchScale = 0.07f;
    [Min(0.1f)] [SerializeField] private float vehiclePunchTime = 0.7f;

    [Header("Particles")]
    [SerializeField] private bool particles = true;
    [Tooltip("Optional. Leave empty to use a built-in soft glow material.")]
    [SerializeField] private Material particleMaterial;
    [Tooltip("Sparks flying out of the vehicle.")]
    [Min(0)] [SerializeField] private int burstCount = 70;
    [Tooltip("Glowing dots rising around the vehicle.")]
    [Min(0)] [SerializeField] private int sparkleCount = 50;
    [Tooltip("A ring that expands from the ground under the vehicle.")]
    [SerializeField] private bool shockwaveRing = true;

    [Header("Light")]
    [Tooltip("A short glow from a point light on the vehicle.")]
    [SerializeField] private bool lightPulse = true;
    [Min(0f)] [SerializeField] private float lightIntensity = 5f;

    [Header("Camera")]
    [Tooltip("A quick zoom-in punch of the showroom camera.")]
    [SerializeField] private bool cameraPunch = true;
    [Tooltip("Field of view degrees removed at the peak (for an orthographic camera: percent of its size).")]
    [Range(0f, 15f)] [SerializeField] private float cameraPunchAmount = 5f;

    [Header("Screen Flash (optional)")]
    [Tooltip("A full-screen Image (white, raycast target off). Leave empty to skip.")]
    [SerializeField] private Image screenFlash;
    [Range(0f, 1f)] [SerializeField] private float screenFlashAlpha = 0.3f;

    [Header("Banner (optional)")]
    [Tooltip("A text that pops in and fades out, e.g. in the middle of the screen. Leave empty to skip.")]
    [SerializeField] private TMP_Text bannerText;
    [SerializeField] private string bannerString = "UPGRADED!";

    [Header("Sound (optional)")]
    [SerializeField] private AudioClip upgradeSound;
    [Range(0f, 1f)] [SerializeField] private float soundVolume = 1f;

    private readonly Dictionary<Transform, Vector3> baseScales = new Dictionary<Transform, Vector3>();
    private readonly Dictionary<Transform, Coroutine> punchRoutines = new Dictionary<Transform, Coroutine>();
    private readonly Dictionary<Graphic, Color> baseColors = new Dictionary<Graphic, Color>();
    private readonly Dictionary<Graphic, Coroutine> flashRoutines = new Dictionary<Graphic, Coroutine>();

    private Material runtimeMaterial;
    private Texture2D runtimeTexture;
    private Coroutine cameraRoutine;
    private Camera punchedCamera;
    private float cameraBaseValue;
    private Coroutine bannerRoutine;
    private Coroutine screenFlashRoutine;

    public Color AccentColor => accentColor;
    public Color HighlightColor => highlightColor;

    private void OnDisable()
    {
        foreach (var pair in baseScales)
            if (pair.Key != null) pair.Key.localScale = pair.Value;
        baseScales.Clear();
        punchRoutines.Clear();

        foreach (var pair in baseColors)
            if (pair.Key != null) pair.Key.color = pair.Value;
        baseColors.Clear();
        flashRoutines.Clear();

        RestoreCamera();
    }

    private void OnDestroy()
    {
        if (runtimeMaterial != null) Destroy(runtimeMaterial);
        if (runtimeTexture != null) Destroy(runtimeTexture);
    }

    // ---------------------------------------------------------------- vehicle

    /// <summary>Sparks, ring, glow, size punch and camera punch around the vehicle.</summary>
    public void PlayVehicle(Transform vehicle, Camera cam)
    {
        if (vehicle == null) return;

        Bounds bounds = GetBounds(vehicle);

        if (punchVehicle) Punch(vehicle, vehiclePunchScale, vehiclePunchTime, 0f);

        if (particles)
        {
            Material mat = GetParticleMaterial();
            if (mat != null)
            {
                if (burstCount > 0) SpawnBurst(bounds, mat);
                if (sparkleCount > 0) SpawnSparkles(bounds, mat);
                if (shockwaveRing) StartCoroutine(Shockwave(bounds, mat));
            }
        }

        if (lightPulse) StartCoroutine(LightPulse(bounds));
        if (cameraPunch && cam != null) StartCoroutine(CameraPunchRoutine(cam));

        if (upgradeSound != null)
            AudioSource.PlayClipAtPoint(upgradeSound, cam != null ? cam.transform.position : bounds.center, soundVolume);
    }

    private static Bounds GetBounds(Transform vehicle)
    {
        Renderer[] renderers = vehicle.GetComponentsInChildren<Renderer>();
        Bounds bounds = new Bounds(vehicle.position, Vector3.one * 3f);
        bool first = true;

        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] is ParticleSystemRenderer || renderers[i] is LineRenderer) continue;

            if (first) { bounds = renderers[i].bounds; first = false; }
            else bounds.Encapsulate(renderers[i].bounds);
        }
        return bounds;
    }

    private Material GetParticleMaterial()
    {
        if (particleMaterial != null) return particleMaterial;
        if (runtimeMaterial != null) return runtimeMaterial;

        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null)
        {
            Debug.LogWarning("UpgradeEffects: no particle shader found. Assign a Particle Material to see the particles.", this);
            return null;
        }

        runtimeTexture = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < 64; y++)
        {
            for (int x = 0; x < 64; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(31.5f, 31.5f)) / 32f;
                float a = Mathf.Clamp01(1f - d);
                runtimeTexture.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
        }
        runtimeTexture.Apply();

        runtimeMaterial = new Material(shader) { mainTexture = runtimeTexture };
        return runtimeMaterial;
    }

    private static Gradient FadeOutGradient()
    {
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0f, 1f) });
        return g;
    }

    private ParticleSystem CreateSystem(string objectName, Vector3 position, Material mat)
    {
        GameObject go = new GameObject(objectName);
        go.transform.position = position;

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); // configure while stopped

        ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
        psr.material = mat;
        psr.sortingOrder = 10;
        return ps;
    }

    // Sparks that fly out of the vehicle in every direction and fade away.
    private void SpawnBurst(Bounds b, Material mat)
    {
        ParticleSystem ps = CreateSystem("UpgradeBurst", b.center, mat);

        var main = ps.main;
        main.duration = 1f;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 9f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.25f);
        main.startColor = new ParticleSystem.MinMaxGradient(accentColor, highlightColor);
        main.gravityModifier = 0.25f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = Mathf.Max(10, burstCount + 20);
        main.stopAction = ParticleSystemStopAction.Destroy;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Clamp(burstCount, 1, 500)) });

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = Mathf.Max(0.2f, Mathf.Max(b.extents.x, b.extents.z) * 0.5f);

        var color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = new ParticleSystem.MinMaxGradient(FadeOutGradient());

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

        ps.Play();
    }

    // Glowing dots that drift upward around the whole vehicle.
    private void SpawnSparkles(Bounds b, Material mat)
    {
        ParticleSystem ps = CreateSystem("UpgradeSparkles", b.center, mat);

        const float emitTime = 0.7f;

        var main = ps.main;
        main.duration = emitTime;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
        main.startColor = new ParticleSystem.MinMaxGradient(accentColor, highlightColor);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = Mathf.Max(10, sparkleCount * 2);
        main.stopAction = ParticleSystemStopAction.Destroy;

        var emission = ps.emission;
        emission.rateOverTime = sparkleCount / emitTime;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = b.size * 0.95f;

        var velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        velocity.y = new ParticleSystem.MinMaxCurve(1.5f, 3.2f);
        velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);

        var color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = new ParticleSystem.MinMaxGradient(FadeOutGradient());

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));

        ps.Play();
    }

    // A glowing ring that expands over the ground and fades.
    private IEnumerator Shockwave(Bounds b, Material mat)
    {
        Vector3 center = new Vector3(b.center.x, b.min.y + 0.05f, b.center.z);

        GameObject go = new GameObject("UpgradeRing");
        go.transform.position = center;
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // the line faces up, so it lies flat on the ground

        const int points = 72;
        LineRenderer line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.loop = true;
        line.alignment = LineAlignment.TransformZ;
        line.positionCount = points;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.material = mat;
        line.sortingOrder = 9;

        float maxRadius = Mathf.Max(1.5f, Mathf.Max(b.extents.x, b.extents.z) * 2.6f);
        const float duration = 0.8f;
        float t = 0f;

        while (t < duration && go != null)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / duration);
            float radius = Mathf.Lerp(0.3f, maxRadius, 1f - Mathf.Pow(1f - k, 3f));

            for (int i = 0; i < points; i++)
            {
                float a = i / (float)points * Mathf.PI * 2f;
                line.SetPosition(i, center + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
            }

            Color c = accentColor;
            c.a = 1f - k;
            line.startColor = c;
            line.endColor = c;
            line.widthMultiplier = Mathf.Lerp(0.25f, 0.04f, k);
            yield return null;
        }

        if (go != null) Destroy(go);
    }

    private IEnumerator LightPulse(Bounds b)
    {
        GameObject go = new GameObject("UpgradeGlow");
        go.transform.position = b.center + Vector3.up * (b.extents.y + 0.5f);

        Light glow = go.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = accentColor;
        glow.range = Mathf.Max(6f, b.size.magnitude * 3f);
        glow.intensity = 0f;
        glow.shadows = LightShadows.None;

        const float rise = 0.08f;
        const float fall = 0.7f;
        float t = 0f;

        while (t < rise + fall && glow != null)
        {
            t += Time.unscaledDeltaTime;
            float k = t < rise ? t / rise : 1f - (t - rise) / fall;
            glow.intensity = lightIntensity * Mathf.Clamp01(k) * Mathf.Clamp01(k);
            yield return null;
        }

        if (go != null) Destroy(go);
    }

    private IEnumerator CameraPunchRoutine(Camera cam)
    {
        RestoreCamera();

        punchedCamera = cam;
        bool ortho = cam.orthographic;
        cameraBaseValue = ortho ? cam.orthographicSize : cam.fieldOfView;

        const float duration = 0.55f;
        float t = 0f;
        while (t < duration && cam != null)
        {
            t += Time.unscaledDeltaTime;
            float pulse = Mathf.Sin(Mathf.Clamp01(t / duration) * Mathf.PI);
            pulse = pulse * pulse * (3f - 2f * pulse); // softer in and out

            if (ortho) cam.orthographicSize = cameraBaseValue * (1f - cameraPunchAmount * 0.01f * pulse);
            else cam.fieldOfView = cameraBaseValue - cameraPunchAmount * pulse;
            yield return null;
        }

        RestoreCamera();
    }

    private void RestoreCamera()
    {
        if (punchedCamera == null) return;

        if (punchedCamera.orthographic) punchedCamera.orthographicSize = cameraBaseValue;
        else punchedCamera.fieldOfView = cameraBaseValue;
        punchedCamera = null;
    }

    // ---------------------------------------------------------------- ui + general

    /// <summary>Springy size punch for a UI element (or anything with a transform).</summary>
    public void PunchUI(Transform target, float delay = 0f, float strength = 0.3f)
    {
        if (target == null) return;
        Punch(target, strength, 0.5f, delay);
    }

    private void Punch(Transform target, float amount, float duration, float delay)
    {
        if (punchRoutines.TryGetValue(target, out Coroutine running) && running != null)
            StopCoroutine(running);

        if (!baseScales.ContainsKey(target)) baseScales[target] = target.localScale;

        punchRoutines[target] = StartCoroutine(PunchRoutine(target, amount, duration, delay));
    }

    private IEnumerator PunchRoutine(Transform target, float amount, float duration, float delay)
    {
        Vector3 baseScale = baseScales[target];

        for (float w = 0f; w < delay; w += Time.unscaledDeltaTime)
            yield return null;

        float t = 0f;
        while (t < duration && target != null)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / duration);
            float wobble = Mathf.Exp(-4.5f * k) * Mathf.Sin(k * Mathf.PI * 2f * 2.2f);
            target.localScale = baseScale * (1f + amount * wobble);
            yield return null;
        }

        if (target != null) target.localScale = baseScale;
        baseScales.Remove(target);
        punchRoutines.Remove(target);
    }

    /// <summary>Colors a UI graphic and fades it back to the color it had.</summary>
    public void FlashGraphic(Graphic target, Color flashColor, float duration = 0.6f, float delay = 0f)
    {
        if (target == null) return;

        if (flashRoutines.TryGetValue(target, out Coroutine running) && running != null)
            StopCoroutine(running);

        if (!baseColors.ContainsKey(target)) baseColors[target] = target.color;

        flashRoutines[target] = StartCoroutine(FlashRoutine(target, flashColor, duration, delay));
    }

    private IEnumerator FlashRoutine(Graphic target, Color flashColor, float duration, float delay)
    {
        for (float w = 0f; w < delay; w += Time.unscaledDeltaTime)
            yield return null;

        // The color to return to is read at the end, so a color change made in the meantime is respected.
        float t = 0f;
        while (t < duration && target != null)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duration));
            target.color = Color.Lerp(flashColor, baseColors[target], k);
            yield return null;
        }

        if (target != null && baseColors.TryGetValue(target, out Color original)) target.color = original;
        if (target != null)
        {
            baseColors.Remove(target);
            flashRoutines.Remove(target);
        }
    }

    /// <summary>Quick full-screen flash (needs the optional Screen Flash image).</summary>
    public void PlayScreenFlash()
    {
        if (screenFlash == null) return;
        if (screenFlashRoutine != null) StopCoroutine(screenFlashRoutine);
        screenFlashRoutine = StartCoroutine(ScreenFlashRoutine());
    }

    private IEnumerator ScreenFlashRoutine()
    {
        screenFlash.gameObject.SetActive(true);
        Color c = screenFlash.color;

        const float duration = 0.4f;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / duration);
            c.a = screenFlashAlpha * (1f - k) * (1f - k);
            screenFlash.color = c;
            yield return null;
        }

        c.a = 0f;
        screenFlash.color = c;
        screenFlashRoutine = null;
    }

    /// <summary>Pops the banner text in, holds it and fades it out (needs the optional Banner Text).</summary>
    public void PlayBanner()
    {
        if (bannerText == null) return;
        if (bannerRoutine != null) StopCoroutine(bannerRoutine);
        bannerRoutine = StartCoroutine(BannerRoutine());
    }

    private IEnumerator BannerRoutine()
    {
        bannerText.gameObject.SetActive(true);
        bannerText.text = bannerString;

        Transform tf = bannerText.transform;
        Vector3 baseScale = Vector3.one;

        const float popTime = 0.35f;
        const float holdTime = 0.9f;
        const float fadeTime = 0.4f;

        float t = 0f;
        while (t < popTime)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / popTime);
            // overshoots past 1 and settles
            float s = 1f + 2.2f * Mathf.Pow(k - 1f, 3f) + 1.2f * Mathf.Pow(k - 1f, 2f);
            tf.localScale = baseScale * Mathf.Max(0.01f, s);
            bannerText.alpha = Mathf.Clamp01(k * 2f);
            yield return null;
        }

        tf.localScale = baseScale;
        bannerText.alpha = 1f;

        for (float h = 0f; h < holdTime; h += Time.unscaledDeltaTime)
            yield return null;

        t = 0f;
        while (t < fadeTime)
        {
            t += Time.unscaledDeltaTime;
            bannerText.alpha = 1f - Mathf.Clamp01(t / fadeTime);
            yield return null;
        }

        bannerText.alpha = 0f;
        bannerText.gameObject.SetActive(false);
        bannerRoutine = null;
    }
}