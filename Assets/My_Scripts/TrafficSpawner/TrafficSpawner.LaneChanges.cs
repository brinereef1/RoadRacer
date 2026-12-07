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
        if (c.replacementTurnGlows == null || c.indicatorDirection == 0)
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
        bool replacement = c.prefabIndex == autoPrefabIndex;
        Transform frontLeft = replacement ? FindChildRecursive(vehicle.transform, "FrontLeft") : null;
        Transform frontRight = replacement ? FindChildRecursive(vehicle.transform, "FrontRight") : null;
        c.frontLeftIndicator = CreateRearLampVisual(frontLeft);
        c.frontRightIndicator = CreateRearLampVisual(frontRight);
        c.replacementTurnGlows = replacement
            ? new[]
            {
                GetTurnGlow(left, vehicle.transform, false),
                GetTurnGlow(frontLeft, vehicle.transform, true),
                GetTurnGlow(right, vehicle.transform, false),
                GetTurnGlow(frontRight, vehicle.transform, true)
            }
            : null;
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

    private SpriteRenderer GetTurnGlow(Transform lamp, Transform vehicle, bool front)
    {
        if (lamp == null) return null;
        string glowName = $"{lamp.name} Traffic Indicator Glow";
        Transform existing = vehicle.Find(glowName);
        if (existing != null) return existing.GetComponent<SpriteRenderer>();

        if (replacementTurnSprite == null)
        {
            const int size = 32;
            replacementTurnTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            replacementTurnTexture.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float radius = Vector2.Distance(new Vector2(x, y), Vector2.one * 15.5f) / 15.5f;
                    float alpha = 1f - Mathf.SmoothStep(0.15f, 1f, radius);
                    replacementTurnTexture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            replacementTurnTexture.Apply(false, true);
            replacementTurnSprite = Sprite.Create(replacementTurnTexture,
                new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size, 0, SpriteMeshType.FullRect);
        }

        var glow = new GameObject(glowName);
        glow.layer = lamp.gameObject.layer;
        glow.transform.SetParent(vehicle, false);
        // Keep the sprite outside the bodywork and independent of the lamp's import scale.
        glow.transform.position = lamp.position + vehicle.forward * (front ? 0.30f : -0.30f);

        SpriteRenderer renderer = glow.AddComponent<SpriteRenderer>();
        renderer.sprite = replacementTurnSprite;
        renderer.color = rearTurnIndicatorColor;
        renderer.enabled = false;
        return renderer;
    }

    private void FaceReplacementTurnGlows(ActiveCar car)
    {
        if (car.replacementTurnGlows == null || car.indicatorDirection == 0 || !car.indicatorLit) return;
        if (indicatorCamera == null) indicatorCamera = Camera.main;
        if (indicatorCamera == null) return;

        Transform cameraTransform = indicatorCamera.transform;
        foreach (SpriteRenderer glow in car.replacementTurnGlows)
        {
            if (glow == null || !glow.enabled) continue;
            Transform marker = glow.transform;
            marker.rotation = cameraTransform.rotation;
            float distance = Vector3.Distance(marker.position, cameraTransform.position);
            marker.localScale = Vector3.one * Mathf.Clamp(distance * 0.015f, 0.48f, 0.95f);
        }
    }

    private void UpdateReplacementTurnGlows(ActiveCar car)
    {
        if (car.replacementTurnGlows == null) return;
        for (int i = 0; i < car.replacementTurnGlows.Length; i++)
        {
            SpriteRenderer glow = car.replacementTurnGlows[i];
            int side = i < 2 ? -1 : 1;
            if (glow != null) glow.enabled = car.indicatorLit && car.indicatorDirection == side;
        }
        UpdateFrontTurnLight(car.frontLeftIndicator, car.indicatorDirection == -1, car.indicatorLit);
        UpdateFrontTurnLight(car.frontRightIndicator, car.indicatorDirection == 1, car.indicatorLit);
    }

    private void UpdateFrontTurnLight(RearLampVisual lamp, bool signalling, bool lit)
    {
        if (lamp == null) return;
        for (int i = 0; i < lamp.lights.Length; i++)
        {
            Light light = lamp.lights[i];
            light.color = signalling ? rearTurnIndicatorColor : lamp.originalLightColors[i];
            light.enabled = signalling ? lit : lamp.originalLightStates[i];
        }
    }

    private static RearLampVisual CreateRearLampVisual(Transform root)
    {
        if (root == null) return null;

        Light[] lights = root.GetComponentsInChildren<Light>(true);
        var lamp = new RearLampVisual
        {
            root = root,
            lights = lights,
            originalLightColors = new Color[lights.Length],
            originalLightStates = new bool[lights.Length],
            renderers = root.GetComponentsInChildren<Renderer>(true),
            propertyBlock = new MaterialPropertyBlock()
        };
        for (int i = 0; i < lights.Length; i++)
        {
            lamp.originalLightColors[i] = lights[i].color;
            lamp.originalLightStates[i] = lights[i].enabled;
        }
        return lamp;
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
        UpdateReplacementTurnGlows(c);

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
            UpdateReplacementTurnGlows(c);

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
        UpdateReplacementTurnGlows(c);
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
