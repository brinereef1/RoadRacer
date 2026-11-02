using TMPro;
using UnityEngine;

[RequireComponent(typeof(CanvasGroup))]
[DefaultExecutionOrder(200)]
public class ScorePopup : MonoBehaviour
{
    [SerializeField] private TMP_Text label;
    [SerializeField] private float fadeInTime = 0.15f;
    [SerializeField] private float holdTime = 0.35f;
    [SerializeField] private float fadeOutTime = 0.45f;
    [SerializeField] private float riseDistance = 120f;
    [SerializeField] private float startScale = 0.6f;
    [SerializeField] private float peakScale = 1.25f;
    [SerializeField] private float screenPadding = 20f;

    private CanvasGroup group;
    private RectTransform rect;
    private RectTransform parentRect;
    private Canvas canvas;
    private Camera cam;
    private Transform anchor;
    private Vector3 localOffset;
    private Vector3 lastWorld;
    private float age;
    private float total;

    public void Play(string text, Transform anchorTransform, Vector3 offsetInAnchor, Camera camera, RectTransform parent)
    {
        if (label == null) label = GetComponent<TMP_Text>();
        if (label == null) label = GetComponentInChildren<TMP_Text>();
        group = GetComponent<CanvasGroup>();
        rect = (RectTransform)transform;
        parentRect = parent;
        canvas = parent.GetComponentInParent<Canvas>();
        cam = camera;
        anchor = anchorTransform;
        localOffset = offsetInAnchor;
        lastWorld = anchor.TransformPoint(localOffset);
        total = fadeInTime + holdTime + fadeOutTime;

        label.text = text;
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;
        Place(0f);
    }

    private void LateUpdate()
    {
        age += Time.deltaTime;
        if (age >= total)
        {
            Destroy(gameObject);
            return;
        }

        float alpha;
        float scale;

        if (age < fadeInTime)
        {
            float p = age / fadeInTime;
            alpha = p;
            scale = Mathf.Lerp(startScale, peakScale, Mathf.SmoothStep(0f, 1f, p));
        }
        else if (age < fadeInTime + holdTime)
        {
            float p = (age - fadeInTime) / holdTime;
            alpha = 1f;
            scale = Mathf.Lerp(peakScale, 1f, Mathf.SmoothStep(0f, 1f, p));
        }
        else
        {
            float p = (age - fadeInTime - holdTime) / fadeOutTime;
            alpha = 1f - p;
            scale = 1f;
        }

        float rise = 1f - Mathf.Pow(1f - age / total, 2f);
        group.alpha = alpha;
        rect.localScale = Vector3.one * scale;
        Place(rise * riseDistance);
    }

    private void Place(float rise)
    {
        if (cam == null) return;

        if (anchor != null) lastWorld = anchor.TransformPoint(localOffset);

        Vector3 sp = cam.WorldToScreenPoint(lastWorld);
        if (sp.z < 0f)
        {
            group.alpha = 0f;
            return;
        }

        Camera uiCam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, sp, uiCam, out Vector2 local);

        Rect area = parentRect.rect;
        Vector2 half = rect.rect.size * (0.5f * peakScale) + Vector2.one * screenPadding;
        float x = Mathf.Clamp(local.x, area.xMin + half.x, area.xMax - half.x);
        float y = Mathf.Clamp(local.y + rise, area.yMin + half.y, area.yMax - half.y);
        rect.localPosition = new Vector3(x, y, 0f);
    }
}