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
    private Vector2 normalizedScreenPosition;
    private bool useNormalizedScreenPosition;
    private float age;
    private float total;

    /// <summary>Shows a popup above a world-space anchor.</summary>
    public void Play(string text, Transform anchorTransform, Vector3 offsetInAnchor, Camera camera, RectTransform parent)
    {
        if (!Initialize(text, parent)) return;

        useNormalizedScreenPosition = false;
        anchor = anchorTransform;
        localOffset = offsetInAnchor;
        cam = camera != null ? camera : ResolveCamera();
        if (anchor != null)
            lastWorld = anchor.TransformPoint(localOffset);

        if (cam == null)
        {
            Debug.LogWarning("ScorePopup: no camera was available for a world-anchored popup. Showing it near the top-centre of the UI instead.", this);
            PlayAtNormalizedPosition(text, parent, new Vector2(0.5f, 0.68f));
            return;
        }

        Place(0f);
    }

    /// <summary>
    /// Shows a popup at a stable screen position. This is useful for an overtake feed because the passed traffic
    /// vehicle may already be behind or outside the chase camera's view.
    /// </summary>
    public void PlayAtNormalizedPosition(string text, RectTransform parent, Vector2 normalizedPosition)
    {
        if (!Initialize(text, parent)) return;

        anchor = null;
        cam = null;
        useNormalizedScreenPosition = true;
        normalizedScreenPosition = new Vector2(
            Mathf.Clamp01(normalizedPosition.x),
            Mathf.Clamp01(normalizedPosition.y));

        Place(0f);
    }

    private bool Initialize(string text, RectTransform parent)
    {
        if (parent == null)
        {
            Debug.LogError("ScorePopup: popup parent is missing. Assign a RectTransform under your Canvas.", this);
            return false;
        }

        if (label == null) label = GetComponent<TMP_Text>();
        if (label == null) label = GetComponentInChildren<TMP_Text>(true);
        if (label == null)
        {
            Debug.LogError("ScorePopup: no TextMeshPro component was found on the popup prefab or its children.", this);
            return false;
        }

        group = GetComponent<CanvasGroup>();
        group.enabled = true;
        label.enabled = true;
        if (!label.gameObject.activeSelf) label.gameObject.SetActive(true);
        rect = transform as RectTransform;
        parentRect = parent;
        canvas = parent.GetComponentInParent<Canvas>();
        if (canvas == null)
            canvas = GetComponentInParent<Canvas>();

        if (rect == null)
        {
            Debug.LogError("ScorePopup: the popup root must be a UI object with a RectTransform.", this);
            return false;
        }

        age = 0f;
        total = Mathf.Max(0.01f, fadeInTime) + Mathf.Max(0.01f, holdTime) + Mathf.Max(0.01f, fadeOutTime);
        label.text = text;
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;
        rect.localScale = Vector3.one * startScale;
        rect.SetAsLastSibling();
        return true;
    }

    private Camera ResolveCamera()
    {
        if (canvas != null && canvas.worldCamera != null)
            return canvas.worldCamera;

        if (Camera.main != null)
            return Camera.main;

        return FindAnyObjectByType<Camera>();
    }

    private void LateUpdate()
    {
        if (parentRect == null || !gameObject.activeInHierarchy)
            return;

        age += Time.deltaTime;
        if (age >= total)
        {
            Destroy(gameObject);
            return;
        }

        float fadeIn = Mathf.Max(0.01f, fadeInTime);
        float hold = Mathf.Max(0.01f, holdTime);
        float fadeOut = Mathf.Max(0.01f, fadeOutTime);
        float alpha;
        float scale;

        if (age < fadeIn)
        {
            float p = age / fadeIn;
            alpha = p;
            scale = Mathf.Lerp(startScale, peakScale, Mathf.SmoothStep(0f, 1f, p));
        }
        else if (age < fadeIn + hold)
        {
            float p = (age - fadeIn) / hold;
            alpha = 1f;
            scale = Mathf.Lerp(peakScale, 1f, Mathf.SmoothStep(0f, 1f, p));
        }
        else
        {
            float p = Mathf.Clamp01((age - fadeIn - hold) / fadeOut);
            alpha = 1f - p;
            scale = 1f;
        }

        float rise = 1f - Mathf.Pow(1f - Mathf.Clamp01(age / total), 2f);
        group.alpha = alpha;
        rect.localScale = Vector3.one * scale;
        Place(rise * riseDistance);
    }

    private void Place(float rise)
    {
        Rect area = parentRect.rect;
        Vector2 half = rect.rect.size * (0.5f * peakScale) + Vector2.one * screenPadding;

        if (useNormalizedScreenPosition)
        {
            float targetX = Mathf.Lerp(area.xMin, area.xMax, normalizedScreenPosition.x);
            float targetY = Mathf.Lerp(area.yMin, area.yMax, normalizedScreenPosition.y) + rise;
            float x = Mathf.Clamp(targetX, area.xMin + half.x, area.xMax - half.x);
            float y = Mathf.Clamp(targetY, area.yMin + half.y, area.yMax - half.y);
            rect.localPosition = new Vector3(x, y, 0f);
            return;
        }

        if (cam == null)
        {
            group.alpha = 0f;
            return;
        }

        if (anchor != null)
            lastWorld = anchor.TransformPoint(localOffset);

        Vector3 screenPoint = cam.WorldToScreenPoint(lastWorld);
        if (screenPoint.z <= 0f)
        {
            group.alpha = 0f;
            return;
        }

        Camera uiCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? canvas.worldCamera
            : null;

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, screenPoint, uiCamera, out Vector2 local))
        {
            group.alpha = 0f;
            return;
        }

        float clampedX = Mathf.Clamp(local.x, area.xMin + half.x, area.xMax - half.x);
        float clampedY = Mathf.Clamp(local.y + rise, area.yMin + half.y, area.yMax - half.y);
        rect.localPosition = new Vector3(clampedX, clampedY, 0f);
    }
}
