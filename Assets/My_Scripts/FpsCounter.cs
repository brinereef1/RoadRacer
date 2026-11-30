using System.Globalization;
using TMPro;
using UnityEngine;

public class FpsCounter : MonoBehaviour
{
    [SerializeField] private TMP_Text fpsText;

    [SerializeField] private float updateInterval = 0.25f;
    
    [SerializeField] private string suffix = " FPS";

    [Header("Color (optional)")]
    [SerializeField] private bool colorByFps = false;
    
    [SerializeField] private Color goodColor = new Color(0.35f, 1f, 0.45f);
    
    [SerializeField] private Color okayColor = new Color(1f, 0.85f, 0.25f);
    
    [SerializeField] private Color badColor = new Color(1f, 0.35f, 0.3f);

    [SerializeField] private float goodFps = 55f;

    [SerializeField] private float okayFps = 30f;

    private float elapsedTime;
    private int frameCount;

    private void Awake()
    {
        if (fpsText == null) fpsText = GetComponent<TMP_Text>();
        if (fpsText == null) fpsText = GetComponentInChildren<TMP_Text>(true);

        if (fpsText == null)
        {
            Debug.LogWarning("FpsCounter: no TextMeshPro text was assigned or found.", this);
            enabled = false;
        }
    }

    private void Update()
    {
        elapsedTime += Time.unscaledDeltaTime;
        frameCount++;

        if (elapsedTime < updateInterval) return;

        float framesPerSecond = frameCount / elapsedTime;
        elapsedTime = 0f;
        frameCount = 0;

        fpsText.text = framesPerSecond.ToString("0.0", CultureInfo.InvariantCulture) + suffix;

        if (colorByFps)
        {
            if (framesPerSecond >= goodFps)
                fpsText.color = goodColor;
            else if (framesPerSecond >= okayFps)
                fpsText.color = okayColor;
            else
                fpsText.color = badColor;   
        }
    }
}