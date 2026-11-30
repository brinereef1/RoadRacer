using System.Collections;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public partial class CarController
{
    public void ResumeAfterCrash()
    {
        crashed = false;
        crashPositionLocked = false;
        crashDecelKmph = 0f;

        currentSpeedKmph = Mathf.Max(currentSpeedKmph, baseSpeedKmph);
        SetGearForSpeed(currentSpeedKmph);
        displayRpm = SpeedToRpm();
        rpmVelocity = 0f;

        shiftTimer = 0f;
        shiftDipping = false;
        currentPitch = 0f;
        pitchVelocity = 0f;
        blockTimer = 0f;
        steerLockTimer = 0f;
        blockDir = 0;
        currentVelocity = 0f;
        lateralMidVelocity = 0f;
        lastLateralVelocity = 0f;
        filteredLateralAccel = 0f;
        wasSteering = false;
        pressDuration = 0f;
        steerTarget = SnapToSubdivision(transform.position.x);
        lateralMid = steerTarget;
    }

    public void Blink(int blinks, float interval)
    {
        if (blinkRoutine != null)
        {
            StopCoroutine(blinkRoutine);
            if (boundVehicle != null) boundVehicle.gameObject.SetActive(true);
        }
        blinkRoutine = StartCoroutine(BlinkRoutine(blinks, interval));
    }

    private IEnumerator BlinkRoutine(int blinks, float interval)
    {
        bool canSwitchVehicle = boundVehicle != null && boundVehicle != transform && !transform.IsChildOf(boundVehicle);

        if (canSwitchVehicle)
        {
            GameObject vehicleObject = boundVehicle.gameObject;

            for (int b = 0; b < blinks; b++)
            {
                vehicleObject.SetActive(false);
                yield return new WaitForSeconds(interval);
                vehicleObject.SetActive(true);
                yield return new WaitForSeconds(interval);
            }

            vehicleObject.SetActive(true);
        }
        else
        {
            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            bool[] wasOn = new bool[renderers.Length];
            for (int i = 0; i < renderers.Length; i++) wasOn[i] = renderers[i].enabled;

            for (int b = 0; b < blinks; b++)
            {
                SetRenderers(renderers, wasOn, false);
                yield return new WaitForSeconds(interval);
                SetRenderers(renderers, wasOn, true);
                yield return new WaitForSeconds(interval);
            }
        }

        blinkRoutine = null;
    }

    private static void SetRenderers(Renderer[] renderers, bool[] wasOn, bool visible)
    {
        for (int i = 0; i < renderers.Length; i++)
            if (renderers[i] != null && wasOn[i]) renderers[i].enabled = visible;
    }

    public void SlowDown(float kmph, float minKmph)
    {
        if (crashed) return;
        currentSpeedKmph = Mathf.Max(Mathf.Min(currentSpeedKmph, minKmph), currentSpeedKmph - kmph);
    }

    public void BlockSide(float x, int awayDir)
    {
        x = Mathf.Clamp(x, minX, maxX);
        Vector3 p = transform.position;
        p.x = x;
        transform.position = p;

        currentVelocity = 0f;
        lateralMid = steerTarget;
        lateralMidVelocity = 0f;
        blockDir = awayDir;
        blockTimer = 0.25f;
        steerTarget = awayDir > 0 ? Mathf.Max(steerTarget, x) : Mathf.Min(steerTarget, x);
        lateralMid = steerTarget;
        lateralMidVelocity = 0f;
    }

    public void ScaleSpeed(float factor)
    {
        if (crashed) return;
        currentSpeedKmph *= factor;
    }

    public void Impact(float pitch, float roll, float yaw)
    {
        impactAmp = new Vector3(pitch, roll, yaw);
        impactTime = 0f;
    }

    public void SideImpact(int awayDir, float shoveSpeed, float lockTime, float roll, float yaw)
    {
        if (crashed) return;
        blockDir = awayDir;
        blockTimer = 0.25f + lockTime;
        steerLockTimer = lockTime;
        steerTarget = FreeLaneCenter(transform.position.x);
        currentVelocity = awayDir * shoveSpeed;
        lateralMid = transform.position.x;
        lateralMidVelocity = 0f;
        Impact(0f, awayDir * roll, awayDir * yaw);
    }

    private Vector3 ImpactOffset()
    {
        impactTime += Time.deltaTime;
        float env = Mathf.Exp(-5f * impactTime);
        if (env < 0.005f) return Vector3.zero;

        return new Vector3(
            impactAmp.x * Mathf.Sin(impactTime * 22f),
            impactAmp.y * Mathf.Sin(impactTime * 18f),
            impactAmp.z * Mathf.Sin(impactTime * 14f)) * env;
    }

    public void LimitSpeed(float kmph)
    {
        currentSpeedKmph = Mathf.Min(currentSpeedKmph, kmph);
    }

    private float FreeLaneCenter(float x)
    {
        float lanePos = (x - minX) / laneWidth;
        int lane = blockDir > 0 ? Mathf.CeilToInt(lanePos) : Mathf.FloorToInt(lanePos);
        return Mathf.Clamp(minX + lane * laneWidth, minX, maxX);
    }

    public void BeginCrashStop(float decelKmph)
    {
        crashed = true;
        crashPositionLocked = false;
        crashDecelKmph = decelKmph;
        shiftTimer = 0f;
        shiftDipping = false;
        isBoosting = false;
        isAccelerating = false;

        if (explosionParticleSystem != null)
        {
            GameObject explosionObject = explosionParticleSystem.gameObject;
            if (!explosionObject.activeSelf)
                explosionObject.SetActive(true);

            explosionParticleSystem.Play(true);
        }
    }

    public void BeginImmediateCrashStop()
    {
        BeginCrashStop(0f);
        crashPositionLocked = true;
        currentSpeedKmph = 0f;

        Vector3 position = transform.position;
        steerTarget = position.x;
        lateralMid = position.x;
        currentVelocity = 0f;
        lateralMidVelocity = 0f;
        lastLateralVelocity = 0f;
        filteredLateralAccel = 0f;
        blockTimer = 0f;
        steerLockTimer = 0f;
        wasSteering = false;
        pressDuration = 0f;
        currentWheelSteer = 0f;
        UpdateRpm();
    }

    private void UpdateCrashStop()
    {
        shiftTimer = Mathf.Max(0f, shiftTimer - Time.deltaTime);

        if (crashPositionLocked)
        {
            currentSpeedKmph = 0f;
            currentVelocity = 0f;
            UpdateRpm();
            return;
        }

        currentSpeedKmph = Mathf.MoveTowards(currentSpeedKmph, 0f, crashDecelKmph * Time.deltaTime);

        Vector3 pos = transform.position;
        pos.x = StepLateral(pos.x);
        pos.z += currentSpeedKmph * KmphToUnits * Time.deltaTime;
        transform.position = pos;

        UpdateSteerVisuals(currentVelocity);
        UpdateRpm();
    }
}
