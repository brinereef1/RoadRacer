using UnityEngine;

public partial class CarController
{
    public bool CockpitView => cockpitView;

    private GameObject installedHandle;
    private Transform originalHandle;
    private bool originalHandleWasActive;
    private Animator handleAnimator;
    private int accelerationParameter;
    private int handleIdleState;
    private bool handleAnimatorChecked;
    private bool accelerationRequested;
    private bool throttleWasHeld;

    public void SetCockpitView(bool inside)
    {
        if (!inside && handleAnimator != null && handleAnimator.isInitialized)
            handleAnimator.SetBool(accelerationParameter, false);
        accelerationRequested = false;
        cockpitView = inside;
        ApplyCockpitState();
    }

    private static string NormalizeName(string value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;

        var normalized = new System.Text.StringBuilder(value.Length);
        foreach (char character in value)
        {
            if (char.IsLetterOrDigit(character))
                normalized.Append(char.ToLowerInvariant(character));
        }
        return normalized.ToString();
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

        PrepareSteeringHandle(vehicle);

        Transform tires = FindDeep(vehicle, tirePartsName);
        Transform tireRoot = tires != null ? tires : vehicle;
        Transform left = FindDeep(tireRoot, frontLeftTireName);
        Transform right = FindDeep(tireRoot, frontRightTireName);

        if (left != null) frontLeftWheel = left;
        else Debug.LogWarning($"CarController: '{frontLeftTireName}' not found under '{vehicle.name}'.", this);

        if (right != null) frontRightWheel = right;
        else Debug.LogWarning($"CarController: '{frontRightTireName}' not found under '{vehicle.name}'.", this);

        CaptureVisualBases();
        ApplyCockpitState();
        SetupNitroExhaust(vehicle);

        if (TryGetComponent<TireSurfaceEffects>(out var tireEffects))
            tireEffects.BindVehicle(vehicle, tireRoot, left, right);

        ApplyUpgrades(vehicle.name);
    }

    internal void PrepareSteeringHandle(Transform vehicle)
    {
        if (boundVehicle == vehicle) return;
        if (installedHandle != null)
        {
            installedHandle.SetActive(false);
            Destroy(installedHandle);
            installedHandle = null;
            handleAnimator = null;
            if (originalHandle != null) originalHandle.gameObject.SetActive(originalHandleWasActive);
        }
        boundVehicle = vehicle;

        Transform steering = FindDeep(vehicle, steeringPartsName);
        Transform handle = FindDeep(steering != null ? steering : vehicle, steerHandleName);

        if (handle != null) steerHandle = handle;
        else Debug.LogWarning($"CarController: '{steerHandleName}' not found under '{vehicle.name}'.", this);

        if (steeringHandlePrefab != null && installedHandle == null)
        {
            if (steering != null)
                InstallHandle(steering, handle);
            else
                Debug.LogWarning($"CarController: cannot install the handle; '{steeringPartsName}' is missing on '{vehicle.name}'.", this);
        }

    }

    private void InstallHandle(Transform steering, Transform handle)
    {
        installedHandle = Instantiate(steeringHandlePrefab, steering, false);
        steerHandle = installedHandle.transform;
        installedHandle.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        installedHandle.transform.localScale = Vector3.one;
        originalHandle = handle;
        if (handle != null)
        {
            originalHandleWasActive = handle.gameObject.activeSelf;
            handle.gameObject.SetActive(false);
        }

        handleAnimatorChecked = false;
        accelerationRequested = false;
        handleIdleState = 0;
    }

    private void BindHandleAnimator()
    {
        handleAnimatorChecked = true;
        foreach (Animator animator in installedHandle.GetComponentsInChildren<Animator>(true))
        {
            if (animator.runtimeAnimatorController == null) continue;
            foreach (AnimatorControllerParameter parameter in animator.parameters)
            {
                if (parameter.type != AnimatorControllerParameterType.Bool) continue;
                if (parameter.name != "isAccelaration" && parameter.name != "isAccelarating") continue;

                handleAnimator = animator;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                accelerationParameter = parameter.nameHash;
                return;
            }
        }
        Debug.LogWarning($"CarController: '{steeringHandlePrefab.name}' needs an Animator with an isAccelaration bool.", this);
    }

    private void UpdateHandleThrottle()
    {
        bool held = Input.GetKey(throttleKey) || Input.GetKey(altThrottleKey) || MobileInput.Throttle;
        bool pressed = held && !throttleWasHeld;
        throttleWasHeld = held;

        if (!cockpitView || installedHandle == null || !installedHandle.activeInHierarchy) return;
        if (!handleAnimatorChecked) BindHandleAnimator();
        if (handleAnimator == null || !handleAnimator.isActiveAndEnabled) return;

        if (pressed && !crashed && Time.timeScale > 0f) accelerationRequested = true;
        if (!handleAnimator.isInitialized) return;

        if (handleIdleState == 0)
            handleIdleState = handleAnimator.GetCurrentAnimatorStateInfo(0).fullPathHash;

        if (!accelerationRequested || crashed || Time.timeScale <= 0f)
        {
            accelerationRequested = false;
            handleAnimator.SetBool(accelerationParameter, false);
            return;
        }

        if (pressed && handleIdleState != 0 &&
            (handleAnimator.IsInTransition(0) || handleAnimator.GetCurrentAnimatorStateInfo(0).fullPathHash != handleIdleState))
        {
            handleAnimator.Play(handleIdleState, 0, 0f);
            handleAnimator.Update(0f);
        }
        handleAnimator.SetBool(accelerationParameter, true);
        if (handleAnimator.IsInTransition(0) || handleAnimator.GetCurrentAnimatorStateInfo(0).fullPathHash != handleIdleState)
        {
            handleAnimator.SetBool(accelerationParameter, false);
            accelerationRequested = false;
        }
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
