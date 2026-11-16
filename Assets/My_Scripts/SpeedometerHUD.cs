using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Drives the speedometer fill and the run-distance label.
/// Distance is displayed as a single decimal number (for example: 125.4), with no unit suffix.
/// </summary>
[DisallowMultipleComponent]
public class SpeedometerHUD : MonoBehaviour
{
    [Header("References (auto-found if empty)")]
    [SerializeField] private CarController car;
    [SerializeField] private ScoreManager scoreManager;

    [Header("Speedometer UI")]
    [Tooltip("The coloured arc image placed over the speedometer background arc.")]
    [SerializeField] private Image speedFillImage;
    [Tooltip("Optional numeric speed label. Leave empty if your existing speed text is driven elsewhere.")]
    [SerializeField] private TMP_Text speedValueText;

    [Header("Distance UI")]
    [Tooltip("Displays only the distance number, formatted with exactly one decimal place and no unit.")]
    [SerializeField] private TMP_Text distanceText;

    [Header("Fill Settings")]
    [Tooltip("0 = automatically use the vehicle's nitrous top speed as the full-scale value.")]
    [Min(0f)] [SerializeField] private float displayMaxSpeedKmph = 0f;
    [Tooltip("Automatically configure the fill image as a radial 360 fill. Turn off if you have configured a custom fill method in the Inspector.")]
    [SerializeField] private bool configureRadialFill = true;
    [Tooltip("Direction used by the radial fill image.")]
    [SerializeField] private bool fillClockwise = true;
    [Tooltip("Unity Image.Origin360: 0 = Bottom, 1 = Right, 2 = Top, 3 = Left.")]
    [Range(0, 3)] [SerializeField] private int radialFillOrigin = 0;

    private static readonly CultureInfo NumberCulture = CultureInfo.InvariantCulture;

    private void Awake()
    {
        ResolveReferences();
        ConfigureFillImage();
    }

    private void Start()
    {
        ResolveReferences();
        ConfigureFillImage();
        RefreshUI();
    }

    private void LateUpdate()
    {
        RefreshUI();
    }

    private void ResolveReferences()
    {
        if (car == null)
            car = FindAnyObjectByType<CarController>();

        if (scoreManager == null)
            scoreManager = FindAnyObjectByType<ScoreManager>();
    }

    private void ConfigureFillImage()
    {
        if (speedFillImage == null || !configureRadialFill)
            return;

        speedFillImage.type = Image.Type.Filled;
        speedFillImage.fillMethod = Image.FillMethod.Radial360;
        speedFillImage.fillOrigin = radialFillOrigin;
        speedFillImage.fillClockwise = fillClockwise;
    }

    private void RefreshUI()
    {
        if (car != null)
        {
            float speed = Mathf.Max(0f, car.CurrentSpeedKmph);
            float maxSpeed = GetDisplayMaxSpeed();

            if (speedFillImage != null)
                speedFillImage.fillAmount = maxSpeed > 0f ? Mathf.Clamp01(speed / maxSpeed) : 0f;

            if (speedValueText != null)
                speedValueText.text = Mathf.RoundToInt(speed).ToString(NumberCulture);
        }

        if (distanceText != null)
        {
            float distance = scoreManager != null ? scoreManager.DistanceTravelled : 0f;
            distanceText.text = distance.ToString("Distance : 0.0", NumberCulture);
        }
    }

    private float GetDisplayMaxSpeed()
    {
        if (displayMaxSpeedKmph > 0f)
            return displayMaxSpeedKmph;

        if (car == null)
            return 1f;

        // Includes nitrous, so the gauge can still move when the Toto reaches boost speed.
        return Mathf.Max(1f, car.NitrousTopSpeedKmph, car.TopSpeedKmph);
    }
}
