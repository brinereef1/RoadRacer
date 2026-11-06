
using UnityEngine;

public class SunController : MonoBehaviour
{
    [Header("Sun Settings")]
    [SerializeField] private Light sun;

    [Header("Time Settings")]
    [SerializeField] private float dayDuration = 120f;
    [Range(0f, 1f)]
    [SerializeField] private float timeOfDay = 0.25f;

    [Header("Sun Intensity")]
    [SerializeField] private float maxIntensity = 1.5f;
    [SerializeField] private float minIntensity = 0f;

    private void Update()
    {
        UpdateTime();
        UpdateSunRotation();
        UpdateSunIntensity();
    }

    private void UpdateTime()
    {
        timeOfDay += Time.deltaTime / dayDuration;

        if (timeOfDay >= 1f)
            timeOfDay = 0f;
    }

    private void UpdateSunRotation()
    {
        float sunAngle = timeOfDay * 360f;

        sun.transform.rotation = Quaternion.Euler(
            sunAngle - 90f,
            170f,
            0f
        );
    }

    private void UpdateSunIntensity()
    {
        float sunHeight = Mathf.Sin(timeOfDay * Mathf.PI * 2f);

        float intensity = Mathf.Clamp01(sunHeight);

        sun.intensity = Mathf.Lerp(
            minIntensity,
            maxIntensity,
            intensity
        );
    }
}
