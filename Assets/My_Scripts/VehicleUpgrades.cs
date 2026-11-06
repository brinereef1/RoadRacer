using UnityEngine;

public enum UpgradeStat
{
    TopSpeed,
    Handling,
    Braking,
    Nitrous
}

public static class VehicleUpgrades
{
    public static readonly UpgradeStat[] All =
    {
        UpgradeStat.TopSpeed,
        UpgradeStat.Handling,
        UpgradeStat.Braking,
        UpgradeStat.Nitrous
    };

    private static string Key(string vehicle, UpgradeStat stat)
    {
        return $"Upgrade.{vehicle}.{stat}";
    }

    public static int GetLevel(string vehicle, UpgradeStat stat)
    {
        if (string.IsNullOrEmpty(vehicle)) return 0;
        return Mathf.Max(0, PlayerPrefs.GetInt(Key(vehicle, stat), 0));
    }

    public static void SetLevel(string vehicle, UpgradeStat stat, int level)
    {
        if (string.IsNullOrEmpty(vehicle)) return;
        PlayerPrefs.SetInt(Key(vehicle, stat), Mathf.Max(0, level));
    }

    public static void ResetVehicle(string vehicle)
    {
        for (int i = 0; i < All.Length; i++) SetLevel(vehicle, All[i], 0);
        PlayerPrefs.Save();
    }

    public static void Save()
    {
        PlayerPrefs.Save();
    }
}