using UnityEngine;
using UnityEngine.Rendering;

// Add one to every game scene. It applies the time of day chosen in the main menu to the scene:
// the Filter and Temperature of the directional light and the skybox material.
// If the scene is started without the menu, nothing is changed.
[DefaultExecutionOrder(-300)]
public class TimeOfDaySetup : MonoBehaviour
{
    [Tooltip("The directional light (sun) of the scene. Leave empty to use the Sun Source of the Lighting settings, or the brightest directional light.")]
    [SerializeField] private Light directionalLight;

    [Tooltip("Refresh the ambient light and reflections after the skybox changed.")]
    [SerializeField] private bool updateEnvironment = true;

    [SerializeField] private bool logApplied = true;

    private void Awake()
    {
        Apply();
    }

    private void Apply()
    {
        if (!TimeOfDaySelection.HasSelection)
        {
            if (logApplied)
                Debug.Log("TimeOfDaySetup: no time of day was chosen in the menu, the scene keeps its own lighting.", this);
            return;
        }

        Light sun = directionalLight != null ? directionalLight : FindSun();
        if (sun != null)
        {
            // Color temperature needs these two switched on.
            GraphicsSettings.lightsUseLinearIntensity = true;
            GraphicsSettings.lightsUseColorTemperature = true;

            sun.useColorTemperature = true;
            sun.color = TimeOfDaySelection.Filter;
            sun.colorTemperature = TimeOfDaySelection.Temperature;
        }
        else
        {
            Debug.LogWarning("TimeOfDaySetup: no directional light was found, so the filter and temperature were not applied.", this);
        }

        if (TimeOfDaySelection.Skybox != null)
            RenderSettings.skybox = TimeOfDaySelection.Skybox;

        if (updateEnvironment)
            DynamicGI.UpdateEnvironment();

        if (logApplied)
            Debug.Log($"TimeOfDaySetup: {TimeOfDaySelection.Selected} | filter #{ColorUtility.ToHtmlStringRGB(TimeOfDaySelection.Filter)} | " +
                      $"temperature {TimeOfDaySelection.Temperature:0}K | skybox {(TimeOfDaySelection.Skybox != null ? TimeOfDaySelection.Skybox.name : "unchanged")}", this);
    }

    private static Light FindSun()
    {
        if (RenderSettings.sun != null) return RenderSettings.sun;

        Light best = null;
        foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (l.type != LightType.Directional) continue;
            if (best == null || l.intensity > best.intensity) best = l;
        }
        return best;
    }
}