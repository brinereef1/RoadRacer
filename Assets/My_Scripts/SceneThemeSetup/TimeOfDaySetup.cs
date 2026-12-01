using UnityEngine;
using UnityEngine.Rendering;

[DefaultExecutionOrder(-300)]
public class TimeOfDaySetup : MonoBehaviour
{
    [SerializeField] private Light directionalLight;

    [SerializeField] private bool updateEnvironment = true;

    private void Awake()
    {
        Apply();
    }

    private void Apply()
    {
        if (!TimeOfDaySelection.HasSelection)
        {
            return;
        }

        Light sun = directionalLight != null ? directionalLight : FindSun();
        if (sun != null)
        {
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

    }

    private static Light FindSun()
    {
        if (RenderSettings.sun != null) return RenderSettings.sun;

        Light brightest = null;
        foreach (Light light in FindObjectsByType<Light>())
        {
            if (light.type != LightType.Directional) continue;
            if (brightest == null || light.intensity > brightest.intensity)
                brightest = light;
        }
        return brightest;
    }
}