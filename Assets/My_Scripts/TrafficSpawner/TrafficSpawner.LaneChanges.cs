using System.Collections.Generic;
using UnityEngine;

public partial class TrafficSpawner
{
    private void UpdateLaneChange(ActiveCar c, float dt)
    {
        if (c.crashed || c.dir < 0) return;

        if (c.changing)
        {
            c.changeT += dt / laneChangeDuration;
            float t = Mathf.Clamp01(c.changeT);
            c.x = Mathf.Lerp(c.startX, c.endX, Mathf.SmoothStep(0f, 1f, t));

            if (t >= 1f)
            {
                c.changing = false;
                c.cuttingIn = false;
                c.x = c.endX;
                StopRearIndicators(c);
                c.nextChangeTimer = Random.Range(laneChangeCooldown.x, laneChangeCooldown.y);
                c.triggerTTC = Random.Range(triggerTime.x, triggerTime.y);
            }
            return;
        }

        if (c.signalling)
        {
            c.signalTimer -= dt;
            if (c.signalTimer > 0f) return;

            c.signalling = false;
            if (IsLaneClear(c, c.pendingX, c.pendingCut) && (!c.pendingCut || playerSettled))
                StartChange(c, c.pendingLane, c.pendingX, c.pendingCut);
            else
            {
                c.cuttingIn = false;
                StopRearIndicators(c);
                c.nextChangeTimer = 0.5f;
            }
            return;
        }

        if (!laneChangesActive || c.yielding) return;
        if (!IsNearPlayer(c)) return;

        if (c.aggressive)
        {
            TryStartCutIn(c);
            return;
        }

        if (c.changesLeft <= 0) return;

        c.nextChangeTimer -= dt;
        if (c.nextChangeTimer > 0f) return;
        if (!c.blocked && !PlayerIsApproaching(c)) return;

        if (TryStartLaneChange(c)) c.changesLeft--;
        else c.nextChangeTimer = 0.3f;
    }

    private bool IsNearPlayer(ActiveCar c)
    {
        if (!onlyNearPlayerChangeLanes) return true;

        float dz = c.z - playerZ;
        float ahead = Mathf.Max(laneChangeRangeAhead, playerSpeed * laneChangeRangeAheadSeconds);
        return dz <= ahead && dz >= -laneChangeRangeBehind;
    }

    private bool TryStartCutIn(ActiveCar c)
    {
        if (cutInCooldownTimer > 0f || !playerSettled || !CutInEligible(c)) return false;
        if (CountCutInsInProgress() >= maxSimultaneousCutIns) return false;

        int newLane = c.lane + (playerLane > c.lane ? 1 : -1);
        if (newLane < FirstSameLane || newLane >= carController.LaneCount) return false;

        float newX = carController.GetLaneCenterX(newLane);
        bool intoPlayerLane = newLane == playerLane;
        if (!IsLaneClear(c, newX, intoPlayerLane)) return false;

        BeginChange(c, newLane, newX, intoPlayerLane);
        return true;
    }

    private bool CutInEligible(ActiveCar c)
    {
        if (Mathf.Abs(c.lane - playerLane) != 1) return false;

        float dz = c.z - playerZ;
        float closing = Mathf.Max(0f, playerSpeed - c.speed);
        float required = minCutInDistance + closing * (laneChangeDuration + playerReactionTime);
        float upper = Mathf.Max(cutInMaxDistance, required + 5f);
        return dz >= required && dz <= upper;
    }

    private int CountCutInsInProgress()
    {
        int n = 0;
        for (int i = 0; i < active.Count; i++)
            if (active[i].go != null && active[i].cuttingIn) n++;
        return n;
    }

    private bool TryStartLaneChange(ActiveCar c)
    {
        int laneCount = carController.LaneCount;
        if (laneCount < 2) return false;

        bool targeted = c.preferLane >= 0 && c.preferLane != c.lane;
        int first = targeted ? (int)Mathf.Sign(c.preferLane - c.lane) : (Random.value < 0.5f ? -1 : 1);
        int options = targeted ? 1 : 2;

        for (int k = 0; k < options; k++)
        {
            int newLane = c.lane + (k == 0 ? first : -first);
            if (newLane < FirstSameLane || newLane >= laneCount) continue;

            float newX = carController.GetLaneCenterX(newLane);
            if (!IsLaneClear(c, newX)) continue;

            BeginChange(c, newLane, newX, false);
            return true;
        }
        return false;
    }

    private void BeginChange(ActiveCar c, int newLane, float newX, bool intoPlayerLane)
    {
        float wait = Random.Range(signalTime.x, signalTime.y) * (intoPlayerLane ? 0.5f : 1f);

        if (wait <= 0.01f)
        {
            StartChange(c, newLane, newX, intoPlayerLane);
            return;
        }

        c.signalling = true;
        c.signalTimer = wait;
        c.pendingLane = newLane;
        c.pendingX = newX;
        c.pendingCut = intoPlayerLane;
        c.signalDir = Mathf.Sign(newX - c.x);
        SetRearIndicatorDirection(c, newX - c.x);
        if (intoPlayerLane) c.cuttingIn = true;
    }

    private void StartChange(ActiveCar c, int newLane, float newX, bool intoPlayerLane)
    {
        SetRearIndicatorDirection(c, newX - c.x);
        c.changing = true;
        c.changeT = 0f;
        c.startX = c.x;
        c.endX = newX;
        c.lane = newLane;

        if (intoPlayerLane)
        {
            c.cuttingIn = true;
            c.aggressive = false;
            c.changesLeft = 0;
            cutInCooldownTimer = Random.Range(cutInCooldown.x, cutInCooldown.y);
        }
    }

    private void CacheRearIndicators(ActiveCar c, GameObject vehicle)
    {
        Transform left = FindChildRecursive(vehicle.transform, rearLeftIndicatorName);
        Transform right = FindChildRecursive(vehicle.transform, rearRightIndicatorName);

        c.rearLeftIndicator = CreateRearLampVisual(left);
        c.rearRightIndicator = CreateRearLampVisual(right);
        StopRearIndicators(c);

        if (warnIfRearIndicatorsMissing &&
            (c.rearLeftIndicator == null || c.rearRightIndicator == null) &&
            warnedIndicatorPrefabs.Add(c.prefabIndex))
        {
            Debug.LogWarning(
                $"TrafficSpawner: vehicle prefab '{vehicle.name}' is missing rear indicator child " +
                $"'{(c.rearLeftIndicator == null ? rearLeftIndicatorName : rearRightIndicatorName)}'. " +
                "Check the child names in the Rear Turn Indicators section.", this);
        }
    }

    private static RearLampVisual CreateRearLampVisual(Transform root)
    {
        if (root == null) return null;

        return new RearLampVisual
        {
            root = root,
            lights = root.GetComponentsInChildren<Light>(true),
            renderers = root.GetComponentsInChildren<Renderer>(true),
            propertyBlock = new MaterialPropertyBlock()
        };
    }

    private static Transform FindChildRecursive(Transform parent, string childName)
    {
        if (parent == null || string.IsNullOrWhiteSpace(childName)) return null;

        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);
            if (string.Equals(child.name, childName, System.StringComparison.OrdinalIgnoreCase))
                return child;

            Transform nested = FindChildRecursive(child, childName);
            if (nested != null) return nested;
        }

        return null;
    }

    private void ApplyRearLamp(RearLampVisual lamp, bool isOn, Color color)
    {
        if (lamp == null) return;

        if (lamp.root != null && !lamp.root.gameObject.activeSelf)
            lamp.root.gameObject.SetActive(true);

        if (lamp.lights != null)
        {
            for (int i = 0; i < lamp.lights.Length; i++)
            {
                Light light = lamp.lights[i];
                if (light == null) continue;

                light.color = color;
                light.enabled = isOn;
            }
        }

        if (lamp.renderers == null) return;

        Color visibleColor = isOn ? color : Color.black;
        Color emissionColor = isOn ? color * rearLampEmissionMultiplier : Color.black;

        for (int i = 0; i < lamp.renderers.Length; i++)
        {
            Renderer renderer = lamp.renderers[i];
            if (renderer == null) continue;

            renderer.GetPropertyBlock(lamp.propertyBlock);
            lamp.propertyBlock.SetColor(BaseColorId, visibleColor);
            lamp.propertyBlock.SetColor(ColorId, visibleColor);
            lamp.propertyBlock.SetColor(EmissionColorId, emissionColor);
            renderer.SetPropertyBlock(lamp.propertyBlock);
        }
    }

    private void SetRearIndicatorDirection(ActiveCar c, float lateralDelta)
    {
        if (c == null) return;

        c.indicatorDirection = Mathf.Abs(lateralDelta) < 0.001f
            ? 0
            : (lateralDelta < 0f ? -1 : 1);
        c.indicatorTimer = 0f;
        c.indicatorLit = true;

        if (c.indicatorDirection == -1)
        {
            ApplyRearLamp(c.rearLeftIndicator, true, rearTurnIndicatorColor);
            ApplyRearLamp(c.rearRightIndicator, false, rearRunningLightColor);
        }
        else if (c.indicatorDirection == 1)
        {
            ApplyRearLamp(c.rearLeftIndicator, false, rearRunningLightColor);
            ApplyRearLamp(c.rearRightIndicator, true, rearTurnIndicatorColor);
        }
        else
        {
            StopRearIndicators(c);
        }
    }

    private void UpdateRearIndicatorBlink(ActiveCar c, float dt)
    {
        if (c.indicatorDirection == 0 || c.crashed) return;

        c.indicatorTimer += dt;
        float interval = Mathf.Max(0.05f, indicatorBlinkInterval);
        while (c.indicatorTimer >= interval)
        {
            c.indicatorTimer -= interval;
            c.indicatorLit = !c.indicatorLit;

            if (c.indicatorDirection == -1)
            {
                ApplyRearLamp(c.rearLeftIndicator, c.indicatorLit, rearTurnIndicatorColor);
                ApplyRearLamp(c.rearRightIndicator, false, rearRunningLightColor);
            }
            else
            {
                ApplyRearLamp(c.rearLeftIndicator, false, rearRunningLightColor);
                ApplyRearLamp(c.rearRightIndicator, c.indicatorLit, rearTurnIndicatorColor);
            }
        }
    }

    private void StopRearIndicators(ActiveCar c)
    {
        if (c == null) return;

        c.indicatorDirection = 0;
        c.indicatorTimer = 0f;
        c.indicatorLit = true;

        ApplyRearLamp(c.rearLeftIndicator, true, rearRunningLightColor);
        ApplyRearLamp(c.rearRightIndicator, true, rearRunningLightColor);
    }

    private int NearestLane(float x)
    {
        int nearestLane = 0;
        float shortestDistance = float.MaxValue;
        for (int lane = 0; lane < carController.LaneCount; lane++)
        {
            float distance = Mathf.Abs(carController.GetLaneCenterX(lane) - x);
            if (distance < shortestDistance)
            {
                shortestDistance = distance;
                nearestLane = lane;
            }
        }
        return nearestLane;
    }

    private bool PlayerIsApproaching(ActiveCar c)
    {
        float dist = c.z - playerZ;
        if (dist < minTriggerDistance) return false;

        float closing = Mathf.Max(0f, playerSpeed - c.speed);
        float triggerDist = Mathf.Min(Mathf.Max(baseTriggerDistance, closing * c.triggerTTC), maxTriggerDistance);
        return dist <= triggerDist;
    }

    private bool IsLaneClear(ActiveCar c, float newX, bool ignorePlayer = false)
    {
        float overlap = Overlap;

        for (int i = 0; i < active.Count; i++)
        {
            ActiveCar o = active[i];
            if (o == c || o.go == null || o.dir != c.dir) continue;

            bool inLane = Mathf.Abs(o.x - newX) < overlap ||
                          (o.changing && Mathf.Abs(o.endX - newX) < overlap) ||
                          (o.signalling && Mathf.Abs(o.pendingX - newX) < overlap);
            if (!inLane) continue;

            float dz = o.z - c.z;
            if (dz >= 0f)
            {
                if (dz < clearAhead + Mathf.Max(0f, c.speed - o.speed) * closingTime) return false;
            }
            else if (-dz < clearBehind + Mathf.Max(0f, o.speed - c.speed) * closingTime) return false;
        }

        if (!ignorePlayer && Mathf.Abs(playerX - newX) < overlap)
        {
            float dz = c.z - playerZ;
            if (dz < 0f)
            {
                if (-dz < playerClearance) return false;
            }
            else
            {
                float closing = Mathf.Max(0f, playerSpeed - c.speed);
                if (dz < playerClearance + closing * (laneChangeDuration + 0.3f)) return false;
            }
        }

        return true;
    }

}
