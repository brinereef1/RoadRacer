using System.Globalization;
using TMPro;
using UnityEngine;

// Shows the frames per second in a TextMeshPro text with one decimal, e.g. "60.5 FPS".
// It averages over a short interval, so the number is readable instead of jumping every frame.
public class FpsCounter : MonoBehaviour
{
    [Tooltip("The text that shows the FPS. Leave empty to use a TMP text on this object or its children.")]
    [SerializeField] private TMP_Text fpsText;

    [Tooltip("How often the number is refreshed (seconds). The FPS is averaged over this time.")]
    [Min(0.05f)] [SerializeField] private float updateInterval = 0.25f;

    [Tooltip("Text added after the number.")]
    [SerializeField] private string suffix = " FPS";

    [Header("Color (optional)")]
    [SerializeField] private bool colorByFps = false;
    [SerializeField] private Color goodColor = new Color(0.35f, 1f, 0.45f);
    [SerializeField] private Color okayColor = new Color(1f, 0.85f, 0.25f);
    [SerializeField] private Color badColor = new Color(1f, 0.35f, 0.3f);
    [Tooltip("At or above this FPS the text is green.")]
    [SerializeField] private float goodFps = 55f;
    [Tooltip("At or above this FPS the text is yellow, below it is red.")]
    [SerializeField] private float okayFps = 30f;

    private float timer;
    private int frames;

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
        // Real time, so the number keeps working while the game is paused.
        timer += Time.unscaledDeltaTime;
        frames++;

        if (timer < updateInterval) return;

        float fps = frames / timer;
        timer = 0f;
        frames = 0;

        // Invariant culture: always a dot (60.5), never a comma, whatever the language of the phone.
        fpsText.text = fps.ToString("0.0", CultureInfo.InvariantCulture) + suffix;

        if (colorByFps)
            fpsText.color = fps >= goodFps ? goodColor : (fps >= okayFps ? okayColor : badColor);
    }
}