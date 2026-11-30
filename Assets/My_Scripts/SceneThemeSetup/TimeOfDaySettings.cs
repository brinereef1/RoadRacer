using UnityEngine;

public enum TimeOfDay
{
    Day,
    Afternoon,
    Night
}

[System.Serializable]
public class TimeOfDayPreset
{
    public Color filter = Color.white;

    [Min(1000f)] public float temperature = 6570f;
}

public static class TimeOfDaySelection
{
    public static bool HasSelection { get; private set; }
    public static TimeOfDay Selected { get; private set; }
    public static Color Filter { get; private set; } = Color.white;
    public static float Temperature { get; private set; } = 6570f;
    public static Material Skybox { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Clear();
    }

    public static void Set(TimeOfDay time, TimeOfDayPreset preset, Material skybox)
    {
        HasSelection = true;
        Selected = time;
        Filter = preset.filter;
        Temperature = preset.temperature;
        Skybox = skybox;
    }

    public static void Clear()
    {
        HasSelection = false;
        Skybox = null;
    }
}