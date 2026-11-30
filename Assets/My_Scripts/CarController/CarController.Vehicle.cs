using System.Collections;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public partial class CarController
{
    public bool CockpitView => cockpitView;

    public void SetCockpitView(bool inside)
    {
        cockpitView = inside;
        ApplyCockpitState();
    }

    private static string NormalizeName(string value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;

        System.Text.StringBuilder sb = new System.Text.StringBuilder(value.Length);
        for (int i = 0; i < value.Length; i++)
            if (char.IsLetterOrDigit(value[i])) sb.Append(char.ToLowerInvariant(value[i]));
        return sb.ToString();
    }

    private static string PathUnder(Transform root, Transform t)
    {
        string path = t.name;
        for (Transform p = t.parent; p != null && p != root; p = p.parent) path = p.name + "/" + path;
        return path;
    }

    private void ApplyCockpitState()
    {
        if (boundVehicle == null) return;

        for (int i = 0; i < boundVehicle.childCount; i++)
        {
            Transform child = boundVehicle.GetChild(i);

            if (string.Equals(child.name, cockpitChildName, System.StringComparison.OrdinalIgnoreCase))
                child.gameObject.SetActive(cockpitView);
            else if (child.GetComponentInChildren<Renderer>(true) != null)
                child.gameObject.SetActive(!cockpitView);
        }
    }

    public void BindVehicle(Transform vehicle)
    {
        if (vehicle == null) return;

        boundVehicle = vehicle;

        Transform tires = FindDeep(vehicle, tirePartsName);
        Transform tireRoot = tires != null ? tires : vehicle;
        Transform left = FindDeep(tireRoot, frontLeftTireName);
        Transform right = FindDeep(tireRoot, frontRightTireName);

        Transform steering = FindDeep(vehicle, steeringPartsName);
        Transform handle = FindDeep(steering != null ? steering : vehicle, steerHandleName);

        if (left != null) frontLeftWheel = left;
        else Debug.LogWarning($"CarController: '{frontLeftTireName}' not found under '{vehicle.name}'.", this);

        if (right != null) frontRightWheel = right;
        else Debug.LogWarning($"CarController: '{frontRightTireName}' not found under '{vehicle.name}'.", this);

        if (handle != null) steerHandle = handle;
        else Debug.LogWarning($"CarController: '{steerHandleName}' not found under '{vehicle.name}'.", this);

        CaptureVisualBases();
        ApplyCockpitState();
        SetupNitroExhaust(vehicle);

        if (TryGetComponent<TireSurfaceEffects>(out var tireEffects))
        {
            tireEffects.BindVehicle(vehicle, tireRoot, left, right);
        }
        
        ApplyUpgrades(vehicle.name);
    }

    public void ApplyUpgrades(string vehicleName)
    {
        if (!upgradeBaseCaptured)
        {
            baseTopSpeed = topSpeedKmph;
            baseNitrousTop = nitrousTopSpeedKmph;
            baseSteerSpeed = steerSpeed;
            baseSmoothing = smoothing;
            baseBrakeDecel = brakeDecelerationKmph;
            baseNitrousCapacity = nitrousCapacitySeconds;
            upgradeBaseCaptured = true;
        }

        float topMul = 1f + VehicleUpgrades.GetLevel(vehicleName, UpgradeStat.TopSpeed) * topSpeedPerLevel * 0.01f;
        float handleMul = 1f + VehicleUpgrades.GetLevel(vehicleName, UpgradeStat.Handling) * handlingPerLevel * 0.01f;
        float brakeMul = 1f + VehicleUpgrades.GetLevel(vehicleName, UpgradeStat.Braking) * brakingPerLevel * 0.01f;
        float nitroMul = 1f + VehicleUpgrades.GetLevel(vehicleName, UpgradeStat.Nitrous) * nitrousPerLevel * 0.01f;

        topSpeedKmph = baseTopSpeed * topMul;
        nitrousTopSpeedKmph = baseNitrousTop * topMul;
        steerSpeed = baseSteerSpeed * handleMul;
        smoothing = baseSmoothing / handleMul;
        handlingMultiplier = handleMul;
        brakeDecelerationKmph = baseBrakeDecel * brakeMul;
        nitrousCapacitySeconds = baseNitrousCapacity * nitroMul;

        if (!started) return;

        BuildEngineTables();
        SetGearForSpeed(currentSpeedKmph);
        displayRpm = SpeedToRpm();
        nitrousRemaining = nitrousCapacitySeconds;
        UpdateNitrousUI();
    }

    private void CaptureVisualBases()
    {
        if (frontLeftWheel != null) frontLeftBaseRotation = frontLeftWheel.localRotation;
        if (frontRightWheel != null) frontRightBaseRotation = frontRightWheel.localRotation;
        if (steerHandle != null) steerHandleBaseRotation = steerHandle.localRotation;
    }

    private static Transform FindDeep(Transform root, string childName)
    {
        if (root == null || string.IsNullOrEmpty(childName)) return null;

        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t != root && string.Equals(t.name, childName, System.StringComparison.OrdinalIgnoreCase)) return t;
        return null;
    }

    private void ApplySteerHandle()
    {
        if (steerHandle == null || !cockpitView) return;

        float wheelFraction = Mathf.Approximately(maxWheelSteerAngle, 0f) ? 0f : currentWheelSteer / maxWheelSteerAngle;
        float target = manualHandle
            ? manualHandleAngle
            : Mathf.Clamp(wheelFraction, -1f, 1f) * maxHandleAngle * (invertHandle ? -1f : 1f);

        currentHandleAngle = Mathf.SmoothDampAngle(currentHandleAngle, target, ref handleVelocity, handleSmoothTime);
        steerHandle.localRotation = steerHandleBaseRotation * Quaternion.AngleAxis(currentHandleAngle, handleAxis);
    }
}
