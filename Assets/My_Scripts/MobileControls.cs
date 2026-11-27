using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Touch controls for Android and iPhone. Put this on an object that is always active (NOT on the mobile panel itself, it has
// to keep running while the panel is hidden).
//
//  - On Android / iPhone the mobile panel and the nitro button are shown and every button is wired to the car.
//  - On any other platform both are switched off and nothing is wired.
//  - While the pause panel or the game over screen is shown (or the car has crashed) both are hidden again.
public class MobileControls : MonoBehaviour
{
    [Header("Platform")]
    [Tooltip("Show and use the touch controls in the Unity editor too, to test them with the mouse.")]
    [SerializeField] private bool simulateMobileInEditor = false;
    [Tooltip("Keep the screen on while playing on a phone.")]
    [SerializeField] private bool keepScreenAwake = true;

    [Header("Panels")]
    [Tooltip("The panel that holds the control buttons below. Switched on and off as a whole.")]
    [SerializeField] private GameObject mobilePanel;
    [Tooltip("The nitro button. It lives in the nitro panel, not in the mobile panel, so it is switched on and off by itself. The nitro panel (with the nitro gauge) is left alone.")]
    [SerializeField] private Button nitroButton;

    [Header("Hold Buttons (active while the finger is down)")]
    [SerializeField] private Button throttleButton;
    [SerializeField] private Button brakeButton;
    [SerializeField] private Button leftButton;
    [SerializeField] private Button rightButton;

    [Header("Tap Buttons")]
    [SerializeField] private Button gearUpButton;
    [Tooltip("Optional. For the downshift that will be added later.")]
    [SerializeField] private Button gearDownButton;
    [SerializeField] private Button cameraButton;
    [SerializeField] private Button pauseButton;

    [Header("Nitro Button Check")]
    [Tooltip("The nitro button is outside the mobile panel, so other UI (the panel background, the nitro gauge...) can sit on top of it and swallow the touches. " +
             "When the controls appear, this checks what is on top of the button and reports it in the Console.")]
    [SerializeField] private bool checkNitroButton = true;
    [Tooltip("Turn off Raycast Target on plain graphics (images, texts) that cover the nitro button. Interactive UI is never touched.")]
    [SerializeField] private bool fixBlockingGraphics = true;

    [Header("Debug")]
    [Tooltip("Prints in the Console when the touch controls are hidden or shown, and why.")]
    [SerializeField] private bool logVisibility = true;

    [Header("References (auto-found if empty)")]
    [SerializeField] private CameraFollow cameraFollow;
    [SerializeField] private PauseMenuUI pauseMenu;
    [SerializeField] private GameOverUI gameOver;
    [SerializeField] private CarController car;

    private bool isMobile;
    private bool shown;
    private bool visibilityKnown;
    private RunnerBehaviour runner;

    // Runs the visibility check from its own object. That way this script works wherever it is placed, even inside
    // an object that it (or the game over screen) switches off: a script on a switched-off object cannot switch anything back on.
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

        // Not a phone: the touch controls stay off.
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
            if (logVisibility)
                Debug.Log(visible ? "MobileControls: touch controls shown." : $"MobileControls: touch controls hidden ({reason}).", this);

            SetVisible(visible);
            return;
        }

        // Keep the real state in line with what it should be, in case another script switched a panel on or off.
        if (mobilePanel != null && mobilePanel.activeSelf != visible) mobilePanel.SetActive(visible);
        if (nitroButton != null && nitroButton.gameObject.activeSelf != visible) nitroButton.gameObject.SetActive(visible);
    }

    // The touch controls are visible while playing. Returns why they are hidden, or null when they should be shown.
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

    // ------------------------------------------------------------------ nitro button check

    private IEnumerator CheckNitroButtonRoutine()
    {
        // Wait for the canvas to lay out.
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

        // What does a touch in the middle of the nitro button hit first?
        RectTransform rect = (RectTransform)nitroButton.transform;
        Canvas canvas = nitroButton.GetComponentInParent<Canvas>();
        Canvas root = canvas != null ? canvas.rootCanvas : null;
        Camera uiCamera = root != null && root.renderMode != RenderMode.ScreenSpaceOverlay ? root.worldCamera : null;
        Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(uiCamera, rect.TransformPoint(rect.rect.center));

        PointerEventData pointer = new PointerEventData(EventSystem.current) { position = screenPoint };
        List<RaycastResult> hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(pointer, hits); // topmost first

        for (int i = 0; i < hits.Count; i++)
        {
            GameObject hit = hits[i].gameObject;
            if (hit == null) continue;

            if (hit.transform == nitroButton.transform || hit.transform.IsChildOf(nitroButton.transform))
                yield break; // the button is on top: touches reach it

            Graphic graphic = hit.GetComponent<Graphic>();
            bool interactive = hit.GetComponentInParent<Selectable>() != null;

            if (fixBlockingGraphics && graphic != null && !interactive)
            {
                graphic.raycastTarget = false;
                Debug.Log($"MobileControls: '{GetPath(hit.transform)}' was on top of the nitro button and swallowed its touches. Its Raycast Target is now off.", graphic);
                continue; // look at what is below it
            }

            Debug.LogWarning($"MobileControls: the nitro button is covered by '{GetPath(hit.transform)}', so touches never reach it. " +
                             "Move the button above it in the hierarchy (lower in the list) or turn off Raycast Target on that object.", hit);
            yield break;
        }

        Debug.LogWarning("MobileControls: a touch in the middle of the nitro button hits nothing. The button needs an Image (or other Graphic) with Raycast Target on, " +
                         "a Canvas with a Graphic Raycaster above it, and no Canvas Group on its parents with Blocks Raycasts off.", nitroButton);
    }

    // A Canvas Group on a parent (for example on the nitro panel) can switch off touches for everything inside it.
    // The nitro button gets its own group that ignores the parents.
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

        Debug.Log("MobileControls: a Canvas Group above the nitro button had Interactable or Blocks Raycasts turned off. " +
                  "The nitro button now has its own Canvas Group that ignores its parents.", nitroButton);
    }

    private static string GetPath(Transform t)
    {
        string path = t.name;
        for (Transform p = t.parent; p != null; p = p.parent) path = p.name + "/" + path;
        return path;
    }

    // ------------------------------------------------------------------ wiring

    private void WireButtons()
    {
        Hold(throttleButton, held => MobileInput.Throttle = held);
        Hold(brakeButton, held => MobileInput.Brake = held);
        Hold(leftButton, held => MobileInput.Left = held);
        Hold(rightButton, held => MobileInput.Right = held);
        Hold(nitroButton, held => MobileInput.Nitro = held);

        // Gears react the moment the finger touches the button, like a key press. The car decides if the shift is allowed.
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

        // These buttons make their own sounds, so no extra UI click.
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