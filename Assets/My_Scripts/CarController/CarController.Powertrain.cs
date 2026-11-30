using System.Collections;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public partial class CarController
{
    private bool IsBraking()
    {
        return Input.GetKey(brakeKey) || Input.GetKey(altBrakeKey) || MobileInput.Brake;
    }

    private float GearLimitSpeed(int gear)
    {
        float cap = gearCaps[Mathf.Clamp(gear, 1, gearCount) - 1];
        if (isBoosting) cap *= nitrousTopSpeedKmph / Mathf.Max(topSpeedKmph, 1f);
        return cap;
    }

    private float EngineBrakeFactor()
    {
        float t = gearCount > 1 ? (currentGear - 1f) / (gearCount - 1f) : 1f;
        return Mathf.Lerp(engineBrakeMultiplier, 1f, t);
    }

    private float UpdateSpeed()
    {
        bool throttle = Input.GetKey(throttleKey) || Input.GetKey(altThrottleKey) || MobileInput.Throttle;
        bool brake = IsBraking();

        bool wasShifting = shiftTimer > 0f;
        shiftTimer = Mathf.Max(0f, shiftTimer - Time.deltaTime);
        if (wasShifting && shiftTimer <= 0f) CompleteGearShift();

        UpdateNitrousCharge();
        HandleManualGearInput();

        isAccelerating = false;
        float gearLimit = revLimiter ? GearLimitSpeed(currentGear) : float.MaxValue;

        if (isBoosting)
        {
            isAccelerating = true;
            float limit = Mathf.Min(nitrousTopSpeedKmph, gearLimit);

            if (currentSpeedKmph > limit)
            {
                currentSpeedKmph = Mathf.MoveTowards(currentSpeedKmph, limit, decelerationKmph * Time.deltaTime);
            }
            else if (shiftTimer <= 0f)
            {
                float accelKmph = maxAccelerationKmph * gearPull[currentGear - 1] + nitrousAccelerationKmph;
                currentSpeedKmph = Mathf.Min(currentSpeedKmph + accelKmph * Time.deltaTime, limit);
            }
        }
        else if (brake)
        {
            if (currentSpeedKmph > minBrakeSpeedKmph)
                currentSpeedKmph = Mathf.Max(minBrakeSpeedKmph, currentSpeedKmph - brakeDecelerationKmph * Time.deltaTime);
        }
        else if (throttle)
        {
            isAccelerating = true;
            float limit = Mathf.Min(topSpeedKmph, gearLimit);

            if (currentSpeedKmph > limit)
            {
                currentSpeedKmph = Mathf.MoveTowards(currentSpeedKmph, limit, decelerationKmph * Time.deltaTime);
            }
            else if (shiftTimer <= 0f)
            {
                float torque = GetTorqueMultiplier();
                float accelKmph = maxAccelerationKmph * torque * gearPull[currentGear - 1];
                currentSpeedKmph = Mathf.Min(currentSpeedKmph + accelKmph * Time.deltaTime, limit);
            }
        }
        else
        {
            float idleRate = currentSpeedKmph < baseSpeedKmph ? recoverAccelKmph : decelerationKmph * EngineBrakeFactor();
            currentSpeedKmph = Mathf.MoveTowards(currentSpeedKmph, baseSpeedKmph, idleRate * Time.deltaTime);
        }

        if (shiftDipping && shiftTimer > 0f)
        {
            float progress = 1f - shiftTimer / Mathf.Max(shiftTotalTime, 0.0001f);
            float dipSpeed = Mathf.Lerp(shiftStartSpeed, shiftTargetSpeed, Mathf.SmoothStep(0f, 1f, progress));
            currentSpeedKmph = Mathf.Min(currentSpeedKmph, dipSpeed);
        }

        UpdateRpm();
        return currentSpeedKmph * KmphToUnits;
    }

    private void BuildEngineTables()
    {
        if (gearCount < 1) gearCount = 1;

        if (torqueCurve == null || torqueCurve.length == 0)
        {
            torqueCurve = new AnimationCurve(
                new Keyframe(0f, 0.15f),
                new Keyframe(0.3f, 0.65f),
                new Keyframe(0.55f, 1f),
                new Keyframe(0.85f, 0.7f),
                new Keyframe(1f, 0.2f)
            );
        }

        float top = Mathf.Max(topSpeedKmph, 1f);
        float first = Mathf.Clamp(top * firstGearTopSpeedFraction, Mathf.Min(baseSpeedKmph * 1.15f, top), top);

        gearCaps = new float[gearCount];
        gearPull = new float[gearCount];

        for (int i = 0; i < gearCount; i++)
        {
            float t = gearCount > 1 ? i / (gearCount - 1f) : 1f;
            gearCaps[i] = Mathf.Lerp(first, top, t);
            gearPull[i] = gearCaps[0] / gearCaps[i];
        }

        currentGear = Mathf.Clamp(currentGear, 1, gearCount);
    }

    private void SetGearForSpeed(float speedKmph)
    {
        if (startInFirstGear)
        {
            currentGear = 1;
            return;
        }

        float shiftFraction = shiftUpRpm / Mathf.Max(redlineRpm, 1f);
        for (int g = 1; g <= gearCount; g++)
        {
            if (speedKmph <= gearCaps[g - 1] * shiftFraction)
            {
                currentGear = g;
                return;
            }
        }
        currentGear = gearCount;
    }

    private float SpeedToRpm()
    {
        if (gearCaps == null || gearCaps.Length == 0) return idleRpm;
        float rpm = redlineRpm * currentSpeedKmph / Mathf.Max(GearLimitSpeed(currentGear), 1f);
        return Mathf.Clamp(rpm, idleRpm, redlineRpm);
    }

    private void UpdateRpm()
    {
        displayRpm = Mathf.SmoothDamp(displayRpm, SpeedToRpm(), ref rpmVelocity, rpmSmoothTime);
    }

    private float GetTorqueMultiplier()
    {
        return torqueCurve.Evaluate(Mathf.InverseLerp(idleRpm, redlineRpm, SpeedToRpm()));
    }

    private float PitchOmega => 2f * Mathf.PI * shiftPitchFrequency;

    private bool IsThrottleHeld()
    {
        return (Input.GetKey(throttleKey) || Input.GetKey(altThrottleKey) || MobileInput.Throttle || isBoosting) && !IsBraking();
    }

    private void StartGearShift(int previousGear)
    {
        bool upshift = currentGear > previousGear;

        shiftFromGear = previousGear;
        shiftTotalTime = Mathf.Max(0.05f, shiftClutchTime) * (upshift ? 1f : 0.6f);
        shiftTimer = shiftTotalTime;

        shiftStartSpeed = currentSpeedKmph;
        shiftTargetSpeed = Mathf.Min(currentSpeedKmph, baseSpeedKmph);
        shiftDipping = upshift && shiftStartSpeed > shiftTargetSpeed + 0.5f;

        if (!upshift) pitchVelocity += shiftDipPitch * PitchOmega * 0.8f;

        GearShifted?.Invoke(previousGear, currentGear);
    }

    private void CompleteGearShift()
    {
        if (shiftDipping)
        {
            currentSpeedKmph = Mathf.Min(currentSpeedKmph, shiftTargetSpeed);
            shiftDipping = false;
        }

        if (currentGear > shiftFromGear)
            pitchVelocity -= shiftSurgePitch * PitchOmega * 1.6f;

        ShiftCompleted?.Invoke(shiftFromGear, currentGear);
    }

    private void HandleManualGearInput()
    {
        bool touchUp = MobileInput.ConsumeUpshift();
        bool touchDown = MobileInput.ConsumeDownshift();
        bool up = Input.GetKeyDown(shiftUpKey) || touchUp;
        bool down = Input.GetKeyDown(shiftDownKey) || touchDown;
        if (!up && !down) return;

        if (shiftTimer > 0f) return;

        if (up) TryUpshift();
        else ShiftDown();
    }

    private void TryUpshift()
    {
        if (currentGear >= gearCount) return;

        if (UpshiftReady)
        {
            ShiftUp();
            return;
        }
    }

    private void ShiftUp()
    {
        if (currentGear >= gearCount) return;

        int previousGear = currentGear;
        currentGear++;
        StartGearShift(previousGear);
    }

    private void ShiftDown()
    {
        if (currentGear <= 1) return;

        int targetGear = currentGear - 1;

        if (blockOverRevDownshift && currentSpeedKmph > GearLimitSpeed(targetGear) * overRevTolerance)
        {
            return;
        }

        int previousGear = currentGear;
        currentGear = targetGear;
        StartGearShift(previousGear);
    }
}
