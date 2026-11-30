using UnityEngine;

[CreateAssetMenu(fileName = "VehicleUpgradeConfig", menuName = "Vehicle/Upgrade Config")]
public class VehicleUpgradeConfig : ScriptableObject
{
    public float topSpeedKmph = 100f;
    public float steerSpeed = 8f;
    public float brakeDecelKmph = 60f;
    public float nitrousSeconds = 3f;

    public float topSpeedPerLevel = 8f;
    public float handlingPerLevel = 10f;
    public float brakingPerLevel = 12f;
    public float nitrousPerLevel = 20f;

    public float BaseValue(UpgradeStat stat)
    {
        switch (stat)
        {
            case UpgradeStat.TopSpeed: return topSpeedKmph;
            case UpgradeStat.Handling: return steerSpeed;
            case UpgradeStat.Braking: return brakeDecelKmph;
            default: return nitrousSeconds;
        }
    }

    public float PerLevel(UpgradeStat stat)
    {
        switch (stat)
        {
            case UpgradeStat.TopSpeed: return topSpeedPerLevel;
            case UpgradeStat.Handling: return handlingPerLevel;
            case UpgradeStat.Braking: return brakingPerLevel;
            default: return nitrousPerLevel;
        }
    }

    public float ValueAt(UpgradeStat stat, int level)
    {
        return BaseValue(stat) * (1f + level * PerLevel(stat) * 0.01f);
    }

    public bool Sync(float top, float steer, float brake, float nitrous, float topPer, float handlingPer, float brakingPer, float nitrousPer)
    {
        bool changed =
            !Mathf.Approximately(topSpeedKmph, top) ||
            !Mathf.Approximately(steerSpeed, steer) ||
            !Mathf.Approximately(brakeDecelKmph, brake) ||
            !Mathf.Approximately(nitrousSeconds, nitrous) ||
            !Mathf.Approximately(topSpeedPerLevel, topPer) ||
            !Mathf.Approximately(handlingPerLevel, handlingPer) ||
            !Mathf.Approximately(brakingPerLevel, brakingPer) ||
            !Mathf.Approximately(nitrousPerLevel, nitrousPer);

        topSpeedKmph = top;
        steerSpeed = steer;
        brakeDecelKmph = brake;
        nitrousSeconds = nitrous;
        topSpeedPerLevel = topPer;
        handlingPerLevel = handlingPer;
        brakingPerLevel = brakingPer;
        nitrousPerLevel = nitrousPer;
        return changed;
    }
}