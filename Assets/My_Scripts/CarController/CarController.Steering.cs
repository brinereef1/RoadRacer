using UnityEngine;

public partial class CarController
{
    private float StepLateral(float x)
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f) return x;

        if (!realisticLateralMotion)
            return Mathf.SmoothDamp(x, steerTarget, ref currentVelocity, smoothing);

        float stageTime = Mathf.Max(0.01f, lateralSmoothTime / handlingMultiplier);
        float maxSideSpeed = steerSpeed * lateralSpeedHeadroom;

        lateralMid = Mathf.SmoothDamp(lateralMid, steerTarget, ref lateralMidVelocity, stageTime, Mathf.Infinity, dt);
        x = Mathf.SmoothDamp(x, lateralMid, ref currentVelocity, stageTime, maxSideSpeed, dt);

        if (Mathf.Abs(steerTarget - x) < 0.001f && Mathf.Abs(currentVelocity) < 0.02f)
        {
            x = steerTarget;
            lateralMid = steerTarget;
            currentVelocity = 0f;
            lateralMidVelocity = 0f;
        }

        return x;
    }

    private void UpdateSteerVisuals(float lateralVelocity)
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f) return;

        float forwardSpeed = Mathf.Max(currentSpeedKmph * KmphToUnits, 8f);
        float targetHeading = Mathf.Clamp(Mathf.Atan2(lateralVelocity, forwardSpeed) * Mathf.Rad2Deg, -maxYawAngle, maxYawAngle);
        currentYaw = Mathf.SmoothDamp(currentYaw, targetHeading, ref yawVelocity, headingSmoothTime, Mathf.Infinity, dt);

        float rawAccel = (lateralVelocity - lastLateralVelocity) / dt;
        lastLateralVelocity = lateralVelocity;
        filteredLateralAccel = Mathf.Lerp(filteredLateralAccel, rawAccel, 1f - Mathf.Exp(-dt / 0.05f));

        float maxRoll = Mathf.Max(maxTiltAngle, 0.01f);
        float rollTarget = maxRoll * (float)System.Math.Tanh(filteredLateralAccel * rollPerLateralAccel / maxRoll);
        float omega = 2f * Mathf.PI * rollFrequency;
        rollVelocity += (omega * omega * (rollTarget - currentTilt) - 2f * rollDamping * omega * rollVelocity) * dt;
        currentTilt += rollVelocity * dt;
        currentTilt = Mathf.Clamp(currentTilt, -maxTiltAngle * 1.3f, maxTiltAngle * 1.3f);

        float speedFactor = Mathf.Lerp(1f, 0.5f, Mathf.InverseLerp(0f, Mathf.Max(topSpeedKmph, 1f), currentSpeedKmph));
        float wheelTarget = Mathf.Clamp(filteredLateralAccel * wheelSteerPerLateralAccel * speedFactor, -maxWheelSteerAngle, maxWheelSteerAngle);
        currentWheelSteer = Mathf.MoveTowards(currentWheelSteer, wheelTarget, wheelSteerSpeed * dt);

        if (frontLeftWheel != null)
            frontLeftWheel.localRotation = frontLeftBaseRotation * Quaternion.Euler(0f, currentWheelSteer, 0f);
        if (frontRightWheel != null)
            frontRightWheel.localRotation = frontRightBaseRotation * Quaternion.Euler(0f, currentWheelSteer, 0f);

        ApplyCarOrientation();
        // ApplySteerHandle(); // The animated handle currently owns its rotation.
    }

    private void ApplyCarOrientation()
    {
        float pitchDt = Mathf.Min(Time.deltaTime, 0.05f);
        float pitchTarget = shiftDipping && shiftTimer > 0f ? shiftDipPitch : 0f;
        float pitchOmega = PitchOmega;
        int steps = Mathf.Max(1, Mathf.CeilToInt(pitchDt * 120f));
        float step = pitchDt / steps;
        for (int i = 0; i < steps; i++)
        {
            pitchVelocity += (pitchOmega * pitchOmega * (pitchTarget - currentPitch) - 2f * shiftPitchDamping * pitchOmega * pitchVelocity) * step;
            currentPitch += pitchVelocity * step;
        }

        float targetAccelPitch = isAccelerating && shiftTimer <= 0f ? -accelTiltAngle : 0f;
        currentAccelPitch = Mathf.MoveTowards(currentAccelPitch, targetAccelPitch, accelTiltSpeed * Time.deltaTime);

        Vector3 impact = ImpactOffset();
        float pitch = currentPitch + currentAccelPitch + impact.x;
        float tilt = currentTilt + impact.y;
        float yaw = currentYaw + impact.z;

        if (carBody == transform)
        {
            transform.localRotation = carBaseRotation * Quaternion.Euler(pitch, yaw, tilt);
        }
        else
        {
            transform.localRotation = carBaseRotation * Quaternion.Euler(0f, yaw, 0f);
            carBody.localRotation = bodyBaseRotation * Quaternion.Euler(pitch, 0f, tilt);
        }
    }

    private float GetSteerInput()
    {
        float input = 0f;
        if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A) || MobileInput.Left) input -= 1f;
        if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D) || MobileInput.Right) input += 1f;
        return input;
    }

    private float SnapToSubdivision(float x)
    {
        float snapped = anchorX + Mathf.Round((x - anchorX) / subdivisionStep) * subdivisionStep;
        return Mathf.Clamp(snapped, minX, maxX);
    }

    private float SnapToLaneCenter(float x)
    {
        float lanePos = (x - minX) / laneWidth;
        int baseLane = Mathf.FloorToInt(lanePos);
        float fractionIntoNext = lanePos - baseLane;

        if (fractionIntoNext < laneSnapSensitivity)
            return Mathf.Clamp(x, minX, maxX);

        float snapped = minX + (baseLane + 1) * laneWidth;
        return Mathf.Clamp(snapped, minX, maxX);
    }
}
