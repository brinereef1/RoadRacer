using System.Collections.Generic;
using UnityEngine;

public partial class TrafficSpawner
{
    private void UpdateWallAvoidance(float dt)
    {
        for (int i = 0; i < active.Count; i++)
        {
            ActiveCar c = active[i];
            if (!c.yielding) continue;

            c.yieldTimer += dt;
            bool passed = c.z - playerZ < -carLength * 1.5f;
            bool laneDone = c.yieldMode == YieldMode.LaneChange && !c.changing && !c.signalling && c.yieldTimer > 0.05f;
            if (passed || laneDone || c.yieldTimer > yieldMaxDuration)
            {
                c.yielding = false;
                c.yieldMode = YieldMode.None;
            }
        }

        if (playerLane < FirstSameLane) return;

        BuildThreats();
        if (threats.Count == 0) return;
        if (!FindWall(threats, WallBandTime, float.MaxValue, out int first, out int last)) return;

        for (int k = first; k <= last; k++)
        {
            ActiveCar y = threats[k].car;
            if (y.yielding && y.yieldTimer < WallPatience) return;
        }

        ResolveWall(first, last);
    }

    private void ResolveWall(int first, int last)
    {
        float band = WallBandTime * YieldMargin;
        float maxStart = threats[last].ttc + band;

        for (int pass = 0; pass < 2; pass++)
        {
            bool slowOk = pass == 1;
            if (TryYieldLaneChange(first, last, band, maxStart, slowOk)) return;
            if (TryYieldSpeed(first, last, band, maxStart, slowOk)) return;
        }
    }

    private bool TryYieldLaneChange(int first, int last, float band, float maxStart, bool slowOk)
    {
        if (!laneChangesActive) return false;
        if (threats[first].ttc < laneChangeDuration + signalTime.y + 0.3f) return false;

        for (int k = first; k <= last; k++)
        {
            ActiveCar c = threats[k].car;
            if (!CanYield(c, slowOk)) continue;

            for (int s = 0; s < 2; s++)
            {
                int newLane = c.lane + (s == 0 ? -1 : 1);
                if (newLane < FirstSameLane || newLane >= carController.LaneCount) continue;

                float newX = carController.GetLaneCenterX(newLane);
                if (!IsLaneClear(c, newX)) continue;
                if (WallRemains(k, threats[k].ttc, 1 << newLane, band, maxStart)) continue;

                BeginChange(c, newLane, newX, false);
                MarkYield(c, YieldMode.LaneChange, c.speed);
                return true;
            }
        }
        return false;
    }

    private bool TryYieldSpeed(int first, int last, float band, float maxStart, bool slowOk)
    {
        for (int opt = 0; opt < 2; opt++)
        {
            bool speedUp = (opt == 0) == preferSpeedUp;

            for (int k = first; k <= last; k++)
            {
                ActiveCar c = threats[k].car;
                if (!CanYield(c, slowOk)) continue;
                if (speedUp ? TrySpeedUp(k, c, band, maxStart) : TryBrake(k, c, band, maxStart)) return true;
            }
        }
        return false;
    }

    private bool TrySpeedUp(int k, ActiveCar c, float band, float maxStart)
    {
        float hi = carController.NitrousTopSpeedKmph * 0.9f * KmphToUnits;
        ActiveCar leader = FindLeader(c, out float gap);
        if (leader != null && gap < 40f) hi = Mathf.Min(hi, leader.speed + 0.5f);

        for (int i = 0; i < SpeedUpFactors.Length; i++)
        {
            float v = Mathf.Min(playerSpeed * SpeedUpFactors[i], hi);
            if (v < c.speed + 1f) continue;

            float t = PredictCatchTime(c, v, yieldAccel);
            if (WallRemains(k, t, threats[k].mask, band, maxStart)) continue;

            MarkYield(c, YieldMode.SpeedUp, v);
            return true;
        }
        return false;
    }

    private bool TryBrake(int k, ActiveCar c, float band, float maxStart)
    {
        if (c.speed < 3f) return false;

        for (int i = 0; i < BrakeFactors.Length; i++)
        {
            float v = c.speed * BrakeFactors[i];
            float t = PredictCatchTime(c, v, yieldBrake);
            if (t < WallMinCatchTime) continue;
            if (WallRemains(k, t, threats[k].mask, band, maxStart)) continue;

            MarkYield(c, YieldMode.Brake, v);
            return true;
        }
        return false;
    }

    private void MarkYield(ActiveCar c, YieldMode mode, float speed)
    {
        c.yielding = true;
        c.yieldMode = mode;
        c.yieldSpeed = speed;
        c.yieldTimer = 0f;
    }

    private bool CanYield(ActiveCar c, bool slowOk)
    {
        if (c.go == null || c.crashed || c.yielding || c.changing || c.signalling || c.cuttingIn) return false;
        return slowOk || c.type != Archetype.Slow;
    }

    private void BuildThreats()
    {
        threats.Clear();
        for (int i = 0; i < active.Count; i++)
        {
            ActiveCar c = active[i];
            if (c.go == null || c.dir < 0) continue;

            float dz = c.z - playerZ;
            float closing = playerSpeed - c.speed;
            if (dz <= 0f || closing < 0.5f) continue;

            float t = dz / closing;
            if (t < WallMinCatchTime || t > WallLookAheadTime) continue;

            threats.Add(new WallThreat { car = c, ttc = t, mask = CoverMask(c) });
        }
        threats.Sort(ThreatOrder);
    }

    private float PredictCatchTime(ActiveCar c, float targetSpeed, float rate)
    {
        const float step = 0.05f;
        float v = c.speed;
        float rel = c.z - playerZ;

        for (float t = 0f; t < WallLookAheadTime + 3f; t += step)
        {
            v = Mathf.MoveTowards(v, targetSpeed, rate * step);
            rel += (v - playerSpeed) * step;
            if (rel <= 0f) return t + step;
        }
        return float.PositiveInfinity;
    }

    private int CoverMask(ActiveCar c)
    {
        int mask = 0;
        float overlap = Overlap;
        for (int l = 0; l < carController.LaneCount; l++)
        {
            float lx = carController.GetLaneCenterX(l);
            if (Mathf.Abs(c.x - lx) < overlap ||
                (c.changing && Mathf.Abs(c.endX - lx) < overlap) ||
                (c.signalling && Mathf.Abs(c.pendingX - lx) < overlap))
                mask |= 1 << l;
        }
        return mask;
    }

    private int ReachableMask(float t)
    {
        int mask = 1 << playerLane;
        for (int l = FirstSameLane; l < carController.LaneCount; l++)
        {
            float lateral = Mathf.Abs(carController.GetLaneCenterX(l) - playerX) / Mathf.Max(0.1f, playerSteerSpeed);
            if (lateral + PlayerReactionDelay <= t) mask |= 1 << l;
        }
        return mask;
    }

    private bool FindWall(List<WallThreat> list, float band, float maxStart, out int first, out int last)
    {
        first = last = -1;
        for (int i = 0; i < list.Count; i++)
        {
            float start = list[i].ttc;
            if (start > maxStart) break;

            int reach = ReachableMask(start);
            int cover = 0;
            int j = i;
            while (j < list.Count && list[j].ttc <= start + band)
            {
                cover |= list[j].mask;
                j++;
            }

            if ((cover & reach) == reach)
            {
                first = i;
                last = j - 1;
                return true;
            }
        }
        return false;
    }

    private bool WallRemains(int k, float newTtc, int newMask, float band, float maxStart)
    {
        trial.Clear();
        for (int i = 0; i < threats.Count; i++)
        {
            WallThreat threat = threats[i];
            if (i == k)
            {
                threat.ttc = newTtc;
                threat.mask = newMask;
            }
            trial.Add(threat);
        }
        trial.Sort(ThreatOrder);
        return FindWall(trial, band, maxStart, out _, out _);
    }

}
