using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class SpeedometerHUD : MonoBehaviour
{
    [Header("References (auto-found if empty)")]
    [SerializeField] private CarController car;
    [SerializeField] private ScoreManager scoreManager;

    [Header("Speedometer UI")]
    [SerializeField] private Image speedFillImage;
    [SerializeField] private TMP_Text speedValueText;

    [Header("Distance UI")]
    [SerializeField] private TMP_Text distanceText;

    [Header("Fill Settings")]
    [Min(0f)] [SerializeField] private float displayMaxSpeedKmph = 0f;
    [SerializeField] private bool configureRadialFill = true;
    [SerializeField] private bool fillClockwise = true;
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
            distanceText.text = "Distance: " + Mathf.RoundToInt(distance).ToString(NumberCulture) + " KM";
        }
    }

    private float GetDisplayMaxSpeed()
    {
        if (displayMaxSpeedKmph > 0f)
            return displayMaxSpeedKmph;

        if (car == null)
            return 1f;

        return Mathf.Max(1f, car.NitrousTopSpeedKmph, car.TopSpeedKmph);
    }
}
