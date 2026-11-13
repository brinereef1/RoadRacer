using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Put this on an object that is always active (NOT on the panel itself, or the pause key would stop working
// while it is hidden). The panel can stay active or inactive in the scene, it is hidden on start.
public class PauseMenuUI : MonoBehaviour
{
    [Header("References (auto-found if empty)")]
    [SerializeField] private CarController car;
    [SerializeField] private ScoreManager score;

    [Header("Panel")]
    [SerializeField] private CanvasGroup panel;

    [Header("Buttons")]
    [Tooltip("Optional on-screen button that opens the pause panel.")]
    [SerializeField] private Button pauseButton;
    [Tooltip("Optional button on the panel that closes it and continues the game.")]
    [SerializeField] private Button continueButton;
    [SerializeField] private Button restartButton;
    [SerializeField] private Button mainMenuButton;
    [SerializeField] private Button exitButton;

    [Header("Input")]
    [SerializeField] private KeyCode pauseKey = KeyCode.Escape;
    [Tooltip("Second key that also toggles the pause menu (handy in the editor, where Esc can be grabbed by the editor).")]
    [SerializeField] private KeyCode altPauseKey = KeyCode.P;

    [Header("Debug")]
    [SerializeField] private bool logPauseEvents = true;

    [Header("Scenes")]
    [Tooltip("Scene name of the main menu. Leave empty to use build index 0.")]
    [SerializeField] private string mainMenuSceneName = "MainMenu";

    [Header("Options")]
    [Tooltip("Restart in the middle of a run still adds the points earned so far to your coins.")]
    [SerializeField] private bool bankPointsOnRestart = true;
    [SerializeField] private bool pauseAudio = true;

    private bool isPaused;
    private bool leaving;

    public bool IsPaused => isPaused;

    private void Awake()
    {
        if (car == null) car = FindAnyObjectByType<CarController>();
        if (score == null) score = FindAnyObjectByType<ScoreManager>();

        if (panel == null)
            Debug.LogWarning("PauseMenuUI: no panel assigned, the game will freeze with nothing shown.", this);
        else if (transform.IsChildOf(panel.transform))
            Debug.LogWarning("PauseMenuUI: this script is on the pause panel (or inside it). Move it to an object outside the panel, otherwise it cannot read the pause key while the panel is hidden.", this);

        if (pauseButton != null) pauseButton.onClick.AddListener(Pause);
        if (continueButton != null) continueButton.onClick.AddListener(Continue);
        if (restartButton != null) restartButton.onClick.AddListener(Restart);
        if (mainMenuButton != null) mainMenuButton.onClick.AddListener(GoToMainMenu);
        if (exitButton != null) exitButton.onClick.AddListener(Exit);
    }

    private void Start()
    {
        if (!isPaused) HidePanel();
    }

    private void OnDestroy()
    {
        if (pauseButton != null) pauseButton.onClick.RemoveListener(Pause);
        if (continueButton != null) continueButton.onClick.RemoveListener(Continue);
        if (restartButton != null) restartButton.onClick.RemoveListener(Restart);
        if (mainMenuButton != null) mainMenuButton.onClick.RemoveListener(GoToMainMenu);
        if (exitButton != null) exitButton.onClick.RemoveListener(Exit);

        if (isPaused) ReleasePause();
    }

    private void Update()
    {
        if (!Input.GetKeyDown(pauseKey) && !Input.GetKeyDown(altPauseKey)) return;

        if (isPaused) Continue();
        else Pause();
    }

    public void Pause()
    {
        if (isPaused || leaving) return;
        if (car != null && car.IsCrashed)
        {
            if (logPauseEvents) Debug.Log("PauseMenuUI: cannot pause, the car has crashed.", this);
            return;
        }

        if (logPauseEvents) Debug.Log("PauseMenuUI: paused.", this);

        isPaused = true;
        Time.timeScale = 0f;
        if (pauseAudio) AudioListener.pause = true;

        if (panel != null)
        {
            panel.gameObject.SetActive(true);
            panel.alpha = 1f;
            panel.interactable = true;
            panel.blocksRaycasts = true;
        }
    }

    public void Continue()
    {
        if (!isPaused) return;

        if (logPauseEvents) Debug.Log("PauseMenuUI: continued.", this);

        ReleasePause();
        HidePanel();
    }

    private void ReleasePause()
    {
        isPaused = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
    }

    private void HidePanel()
    {
        if (panel == null) return;

        // Hidden through the CanvasGroup only. Deactivating the object would also switch this script off
        // when it sits on the panel, and the pause key would never work again.
        panel.alpha = 0f;
        panel.interactable = false;
        panel.blocksRaycasts = false;
    }

    private void Restart()
    {
        if (leaving) return;
        leaving = true;

        if (bankPointsOnRestart && score != null && score.Score > 0)
            CoinWallet.Add(score.Score);

        ReleasePause();
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    private void GoToMainMenu()
    {
        if (leaving) return;
        leaving = true;

        ReleasePause();

        if (!string.IsNullOrWhiteSpace(mainMenuSceneName) && Application.CanStreamedLevelBeLoaded(mainMenuSceneName))
        {
            SceneManager.LoadScene(mainMenuSceneName);
            return;
        }

        if (!string.IsNullOrWhiteSpace(mainMenuSceneName))
            Debug.LogWarning($"PauseMenuUI: scene '{mainMenuSceneName}' is not in Build Settings, loading build index 0 instead.", this);

        SceneManager.LoadScene(0);
    }

    private void Exit()
    {
        if (leaving) return;
        leaving = true;

        ReleasePause();

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}