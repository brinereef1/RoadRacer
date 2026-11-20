using UnityEngine;

public enum TimeOfDay
{
    Day,
    Afternoon,
    Night
}

// Light settings of one time of day.
[System.Serializable]
public class TimeOfDayPreset
{
    [Tooltip("The Filter color of the directional light (the light color when Use Color Temperature is on).")]
    public Color filter = Color.white;

    [Tooltip("The Temperature of the directional light in Kelvin. Low = warm / orange, high = cool / blue.")]
    [Min(1000f)] public float temperature = 6570f;
}

// The time of day chosen in the main menu. It is carried over to the game scene, where TimeOfDaySetup applies it.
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