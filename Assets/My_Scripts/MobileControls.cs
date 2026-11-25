using UnityEngine;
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

    [Header("References (auto-found if empty)")]
    [SerializeField] private CameraFollow cameraFollow;
    [SerializeField] private PauseMenuUI pauseMenu;
    [SerializeField] private GameOverUI gameOver;
    [SerializeField] private CarController car;

    private bool isMobile;
    private bool shown;
    private bool visibilityKnown;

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

        if (keepScreenAwake) Screen.sleepTimeout = SleepTimeout.NeverSleep;
    }

    private void OnDestroy()
    {
        if (!isMobile) return;

        MobileInput.ResetAll();
        if (keepScreenAwake) Screen.sleepTimeout = SleepTimeout.SystemSetting;
    }

    private void Update()
    {
        bool visible = ShouldShow();
        if (visibilityKnown && visible == shown) return;

        SetVisible(visible);
    }

    // Visible while playing. Hidden while the pause panel or the game over screen is up, and while the car is crashed.
    private bool ShouldShow()
    {
        if (pauseMenu != null && pauseMenu.IsPaused) return false;
        if (gameOver != null && gameOver.IsShown) return false;
        if (car != null && car.IsCrashed) return false;
        return true;
    }

    private void SetVisible(bool visible)
    {
        shown = visible;
        visibilityKnown = true;

        if (mobilePanel != null) mobilePanel.SetActive(visible);
        if (nitroButton != null) nitroButton.gameObject.SetActive(visible);

        if (!visible) MobileInput.ResetAll();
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