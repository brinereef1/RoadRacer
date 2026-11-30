using System.Collections;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public partial class CarController
{
    private void SetupNitroExhaust(Transform searchRoot)
    {
        nitroExhaustSearched = true;

        for (int i = 0; i < nitroExhaustEffects.Count; i++) nitroExhaustEffects[i].Dispose();
        nitroExhaustEffects.Clear();

        if (searchRoot == null || nitroExhaust == null || !nitroExhaust.enabled) return;

        string target = NormalizeName(nitroExhaust.exhaustName);
        if (target.Length == 0) return;

        System.Text.StringBuilder similar = new System.Text.StringBuilder();

        foreach (Transform t in searchRoot.GetComponentsInChildren<Transform>(true))
        {
            if (t == searchRoot) continue;

            string n = NormalizeName(t.name);
            if (n == target || n.StartsWith(target))
            {
                if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);

                nitroExhaustEffects.Add(NitroExhaustEffect.Create(t, transform, nitroExhaust));
            }
            else if (n.Contains("nitro") || n.Contains("exhaust"))
            {
                if (similar.Length > 0) similar.Append(", ");
                similar.Append(PathUnder(searchRoot, t));
            }
        }

        if (nitroExhaustEffects.Count > 0) return;

        Debug.LogWarning($"CarController: no '{nitroExhaust.exhaustName}' object was found under '{searchRoot.name}', so there are no nitro flames." +
                         (similar.Length > 0 ? $" Objects with 'nitro' or 'exhaust' in the name: {similar}." : " No object with 'nitro' or 'exhaust' in its name exists there either."), this);
    }

    private void UpdateNitroExhaust()
    {
        if (!nitroExhaustSearched) SetupNitroExhaust(boundVehicle != null ? boundVehicle : transform);

        bool nitroOn = isBoosting && !crashed;
        float intensity = Mathf.Clamp01(currentNitroMotionBlurIntensity);
        float minimum = nitroExhaust != null ? nitroExhaust.minimumWhileBoosting : 0.3f;
        float riseSpeed = nitroExhaust != null ? nitroExhaust.riseSpeed : 6f;
        float fallSpeed = nitroExhaust != null ? nitroExhaust.fallSpeed : 5f;
        float levelTarget = nitroOn ? Mathf.Lerp(minimum, 1f, intensity) : 0f;
        nitroFlameLevel = Mathf.MoveTowards(nitroFlameLevel, levelTarget, (levelTarget > nitroFlameLevel ? riseSpeed : fallSpeed) * Time.deltaTime);

        if (nitroOn && !nitroWasBurning) NitroStarted?.Invoke();
        else if (!nitroOn && nitroWasBurning) NitroStopped?.Invoke(nitroFlameLevel);
        nitroWasBurning = nitroOn;

        if (nitroExhaustEffects.Count == 0) return;

        bool preview = nitroExhaust.previewKey != KeyCode.None && Input.GetKey(nitroExhaust.previewKey);
        bool burning = (isBoosting || preview) && !crashed;
        float speedIntensity = preview && !isBoosting ? 1f : Mathf.Clamp01(currentNitroMotionBlurIntensity);
        float flameTarget = burning ? Mathf.Lerp(nitroExhaust.minimumWhileBoosting, 1f, speedIntensity) : 0f;
        float afterglowTarget = burning ? 1f : (crashed ? 0f : speedIntensity);

        for (int i = 0; i < nitroExhaustEffects.Count; i++)
            nitroExhaustEffects[i].Tick(flameTarget, afterglowTarget, burning, Time.deltaTime);
    }

    private void UpdateNitrousUI()
    {
        if (nitrousFillImage == null) return;

        nitrousFillImage.fillAmount = NitrousNormalized;
    }

    private void UpdateNitrousCharge()
    {
        bool nitrousHeld = Input.GetKey(nitrousKey) || MobileInput.Nitro;
        bool shouldBoost = nitrousHeld && !IsBraking() && nitrousRemaining > 0f;

        if (shouldBoost && !isBoosting)
        {
            nitroMotionBlurStartSpeedKmph = currentSpeedKmph;
            nitroMotionBlurWasUsed = true;
        }

        isBoosting = shouldBoost;

        if (isBoosting)
        {
            nitrousRemaining = Mathf.Max(0f, nitrousRemaining - Time.deltaTime);
            return;
        }

        if (!nitrousHeld)
        {
            nitrousRemaining = Mathf.Min(
                nitrousCapacitySeconds,
                nitrousRemaining + nitrousRefillRate * Time.deltaTime
            );
        }
    }

    private void CacheNitroMotionBlur()
    {
        if (motionBlurVolume == null)
        {
            Debug.LogWarning("CarController: Assign the Global Volume containing the Motion Blur override to Motion Blur Volume.", this);
            return;
        }

        VolumeProfile runtimeProfile = motionBlurVolume.profile;
        if (runtimeProfile == null || !runtimeProfile.TryGet(out nitroMotionBlur))
        {
            Debug.LogWarning("CarController: The assigned Volume has no Motion Blur override in its Profile.", this);
            nitroMotionBlur = null;
            return;
        }

        nitroMotionBlur.intensity.overrideState = true;
        nitroMotionBlur.intensity.value = 0f;
        currentNitroMotionBlurIntensity = 0f;
    }

    private float GetNormalSpeedLimitForCurrentGear()
    {
        if (!revLimiter || gearCaps == null || gearCaps.Length == 0)
            return topSpeedKmph;

        int gearIndex = Mathf.Clamp(currentGear, 1, gearCaps.Length) - 1;
        return gearCaps[gearIndex];
    }

    private void UpdateNitrousMotionBlur()
    {
        float targetIntensity = 0f;

        if (isBoosting)
        {
            float speedRange = Mathf.Max(0.01f, nitrousTopSpeedKmph - nitroMotionBlurStartSpeedKmph);
            targetIntensity = Mathf.Clamp01(
                (currentSpeedKmph - nitroMotionBlurStartSpeedKmph) / speedRange
            );
        }
        else if (nitroMotionBlurWasUsed)
        {
            float normalLimit = GetNormalSpeedLimitForCurrentGear();
            float boostedLimit = Mathf.Max(normalLimit + 0.01f, nitrousTopSpeedKmph);
            targetIntensity = Mathf.Clamp01(
                (currentSpeedKmph - normalLimit) / (boostedLimit - normalLimit)
            );

            targetIntensity = Mathf.Min(targetIntensity, currentNitroMotionBlurIntensity);
        }

        currentNitroMotionBlurIntensity = Mathf.MoveTowards(
            currentNitroMotionBlurIntensity,
            targetIntensity,
            nitroMotionBlurFollowSpeed * Time.deltaTime
        );

        if (nitroMotionBlur != null)
            nitroMotionBlur.intensity.value = Mathf.Clamp01(currentNitroMotionBlurIntensity);

        if (!isBoosting && currentNitroMotionBlurIntensity <= 0.001f)
        {
            currentNitroMotionBlurIntensity = 0f;
            if (nitroMotionBlur != null) nitroMotionBlur.intensity.value = 0f;
            nitroMotionBlurWasUsed = false;
        }
    }

    private void OnDisable()
    {
        if (nitroMotionBlur != null)
            nitroMotionBlur.intensity.value = 0f;

        currentNitroMotionBlurIntensity = 0f;
        nitroMotionBlurWasUsed = false;
    }
}
