using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class MobileControls : MonoBehaviour
{
    [Header("Platform")]
    [SerializeField] private bool simulateMobileInEditor = false;
    [SerializeField] private bool keepScreenAwake = true;

    [Header("Panels")]
    [SerializeField] private GameObject mobilePanel;
    [SerializeField] private Button nitroButton;

    [Header("Hold Buttons (active while the finger is down)")]
    [SerializeField] private Button throttleButton;
    [SerializeField] private Button brakeButton;
    [SerializeField] private Button leftButton;
    [SerializeField] private Button rightButton;

    [Header("Tap Buttons")]
    [SerializeField] private Button gearUpButton;
    [SerializeField] private Button gearDownButton;
    [SerializeField] private Button cameraButton;
    [SerializeField] private Button pauseButton;

    [Header("Nitro Button Check")]
    [SerializeField] private bool checkNitroButton = true;
    [SerializeField] private bool fixBlockingGraphics = true;

    [Header("References (auto-found if empty)")]
    [SerializeField] private CameraFollow cameraFollow;
    [SerializeField] private PauseMenuUI pauseMenu;
    [SerializeField] private GameOverUI gameOver;
    [SerializeField] private CarController car;

    private bool isMobile;
    private bool shown;
    private bool visibilityKnown;
    private RunnerBehaviour runner;

    private sealed class RunnerBehaviour : MonoBehaviour
    {
        public System.Action Tick;
        private void Update() { Tick?.Invoke(); }
    }

    public static bool IsMobilePlatform =>
        Application.platform == RuntimePlatform.Android || Application.platform == RuntimePlatform.IPhonePlayer;

    private void Awake()
    {
        isMobile = IsMobilePlatform || (simulateMobileInEditor && Application.isEditor);

        if (!isMobile)
        {
            SetVisible(false);
            enabled = false;
            return;
        }

        if (cameraFollow == null) cameraFollow = FindAnyObjectByType<CameraFollow>();
        if (pauseMenu == null) pauseMenu = FindAnyObjectByType<PauseMenuUI>();
        if (gameOver == null) gameOver = FindAnyObjectByType<GameOverUI>(FindObjectsInactive.Include);
        if (car == null) car = FindAnyObjectByType<CarController>();

        WireButtons();

        GameObject runnerObject = new GameObject("MobileControlsRunner");
        runner = runnerObject.AddComponent<RunnerBehaviour>();
        runner.Tick = Tick;

        if (keepScreenAwake) Screen.sleepTimeout = SleepTimeout.NeverSleep;
    }

    private void OnDestroy()
    {
        if (!isMobile) return;

        MobileInput.ResetAll();
        if (keepScreenAwake) Screen.sleepTimeout = SleepTimeout.SystemSetting;
        if (runner != null) Destroy(runner.gameObject);
    }

    private void Tick()
    {
        string reason = HiddenReason();
        bool visible = reason == null;

        if (!visibilityKnown || visible != shown)
        {
            SetVisible(visible);
            return;
        }

        if (mobilePanel != null && mobilePanel.activeSelf != visible) mobilePanel.SetActive(visible);
        if (nitroButton != null && nitroButton.gameObject.activeSelf != visible) nitroButton.gameObject.SetActive(visible);
    }

    private string HiddenReason()
    {
        if (pauseMenu != null && pauseMenu.IsPaused) return "pause panel is open";
        if (gameOver != null && gameOver.IsShown) return "game over panel is shown";
        if (car != null && car.IsCrashed) return "the car has crashed";
        return null;
    }

    private void SetVisible(bool visible)
    {
        shown = visible;
        visibilityKnown = true;

        if (mobilePanel != null) mobilePanel.SetActive(visible);
        if (nitroButton != null) nitroButton.gameObject.SetActive(visible);

        if (!visible) MobileInput.ResetAll();

        if (visible && checkNitroButton && nitroButton != null && runner != null) runner.StartCoroutine(CheckNitroButtonRoutine());
    }

    private IEnumerator CheckNitroButtonRoutine()
    {
        yield return null;
        yield return null;

        if (nitroButton == null) yield break;

        if (!nitroButton.gameObject.activeInHierarchy)
        {
            Debug.LogWarning("MobileControls: the nitro button is switched on, but one of its parents is not active, so it cannot be seen or touched. " +
                             "Make sure the nitro panel that holds it is active on mobile.", nitroButton);
            yield break;
        }

        EnsureNitroButtonUsable();

        if (EventSystem.current == null)
        {
            Debug.LogWarning("MobileControls: there is no EventSystem in the scene, so no UI button can be touched.", this);
            yield break;
        }

        RectTransform rect = (RectTransform)nitroButton.transform;
        Canvas canvas = nitroButton.GetComponentInParent<Canvas>();
        Canvas root = canvas != null ? canvas.rootCanvas : null;
        Camera uiCamera = root != null && root.renderMode != RenderMode.ScreenSpaceOverlay ? root.worldCamera : null;
        Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(uiCamera, rect.TransformPoint(rect.rect.center));

        PointerEventData pointer = new PointerEventData(EventSystem.current) { position = screenPoint };
        List<RaycastResult> hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(pointer, hits);

        for (int i = 0; i < hits.Count; i++)
        {
            GameObject hit = hits[i].gameObject;
            if (hit == null) continue;

            if (hit.transform == nitroButton.transform || hit.transform.IsChildOf(nitroButton.transform))
                yield break;

            Graphic graphic = hit.GetComponent<Graphic>();
            bool interactive = hit.GetComponentInParent<Selectable>() != null;

            if (fixBlockingGraphics && graphic != null && !interactive)
            {
                graphic.raycastTarget = false;
                continue;
            }

            Debug.LogWarning($"MobileControls: the nitro button is covered by '{GetPath(hit.transform)}', so touches never reach it. " +
                             "Move the button above it in the hierarchy (lower in the list) or turn off Raycast Target on that object.", hit);
            yield break;
        }

        Debug.LogWarning("MobileControls: a touch in the middle of the nitro button hits nothing. The button needs an Image (or other Graphic) with Raycast Target on, " +
                         "a Canvas with a Graphic Raycaster above it, and no Canvas Group on its parents with Blocks Raycasts off.", nitroButton);
    }

    private void EnsureNitroButtonUsable()
    {
        if (nitroButton.targetGraphic != null) nitroButton.targetGraphic.raycastTarget = true;

        bool blockedByParent = false;
        foreach (CanvasGroup group in nitroButton.GetComponentsInParent<CanvasGroup>(true))
        {
            if (group.gameObject == nitroButton.gameObject) continue;
            if (!group.interactable || !group.blocksRaycasts) blockedByParent = true;
        }

        if (!blockedByParent) return;

        CanvasGroup own = nitroButton.GetComponent<CanvasGroup>();
        if (own == null) own = nitroButton.gameObject.AddComponent<CanvasGroup>();
        own.ignoreParentGroups = true;
        own.interactable = true;
        own.blocksRaycasts = true;
        own.alpha = 1f;

    }

    private static string GetPath(Transform t)
    {
        string path = t.name;
        for (Transform p = t.parent; p != null; p = p.parent) path = p.name + "/" + path;
        return path;
    }

    private void WireButtons()
    {
        Hold(throttleButton, held => MobileInput.Throttle = held);
        Hold(brakeButton, held => MobileInput.Brake = held);
        Hold(leftButton, held => MobileInput.Left = held);
        Hold(rightButton, held => MobileInput.Right = held);
        Hold(nitroButton, held => MobileInput.Nitro = held);

        Press(gearUpButton, MobileInput.RequestUpshift);
        Press(gearDownButton, MobileInput.RequestDownshift);

        if (cameraButton != null)
            cameraButton.onClick.AddListener(() => { if (cameraFollow != null) cameraFollow.CycleView(); });

        if (pauseButton != null)
            pauseButton.onClick.AddListener(() => { if (pauseMenu != null) pauseMenu.Pause(); });
    }

    private static MobileHoldButton Attach(Button button)
    {
        MobileHoldButton hold = button.GetComponent<MobileHoldButton>();
        if (hold == null) hold = button.gameObject.AddComponent<MobileHoldButton>();

        if (button.GetComponent<NoUiClick>() == null) button.gameObject.AddComponent<NoUiClick>();
        return hold;
    }

    private static void Hold(Button button, System.Action<bool> onHeldChanged)
    {
        if (button == null) return;
        Attach(button).HeldChanged += onHeldChanged;
    }

    private static void Press(Button button, System.Action onPressed)
    {
        if (button == null) return;
        Attach(button).HeldChanged += held => { if (held) onPressed(); };
    }
}