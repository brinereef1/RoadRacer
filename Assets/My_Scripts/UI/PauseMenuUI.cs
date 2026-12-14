using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class PauseMenuUI : MonoBehaviour
{
    [Header("References (auto-found if empty)")]
    [SerializeField] private CarController car;
    [SerializeField] private ScoreManager score;

    [Header("Panel")]
    [SerializeField] private CanvasGroup panel;

    [Header("Buttons")]
    [SerializeField] private Button pauseButton;
    [SerializeField] private Button continueButton;
    [SerializeField] private Button restartButton;
    [SerializeField] private Button mainMenuButton;
    [SerializeField] private Button exitButton;

    [Header("Input")]
    [SerializeField] private KeyCode pauseKey = KeyCode.Escape;
    [SerializeField] private KeyCode altPauseKey = KeyCode.P;

    [Header("Scenes")]
    [SerializeField] private string mainMenuSceneName = "MainMenu";

    [Header("Options")]
    [SerializeField] private bool bankPointsOnRestart = true;
    [SerializeField] private bool pauseAudio = true;

    private bool isPaused;
    private CameraFollow shotCamera;
    private float previousTimeScale;
    private bool audioWasPaused;
    private bool leaving;

    public bool IsPaused => isPaused;

    private void Awake()
    {
        shotCamera = FindAnyObjectByType<CameraFollow>();
        if (car == null) car = FindAnyObjectByType<CarController>();
        if (score == null) score = FindAnyObjectByType<ScoreManager>();

        if (panel == null)
            Debug.LogWarning("PauseMenuUI: no panel assigned, the game will freeze with nothing shown.", this);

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
        if (isPaused || leaving || Time.timeScale <= 0f) return;
        if (car != null && car.IsCrashed) return;
        if (shotCamera != null) shotCamera.EndTrafficShot();

        isPaused = true;
        previousTimeScale = Time.timeScale;
        audioWasPaused = AudioListener.pause;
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

        ReleasePause();
        HidePanel();
    }

    private void ReleasePause()
    {
        if (!isPaused) return;
        isPaused = false;
        Time.timeScale = previousTimeScale;
        if (pauseAudio) AudioListener.pause = audioWasPaused;
    }

    private void HidePanel()
    {
        if (panel == null) return;

        panel.alpha = 0f;
        panel.interactable = false;
        panel.blocksRaycasts = false;
    }

    private void Restart()
    {
        if (leaving) return;
        leaving = true;

        if (bankPointsOnRestart && score != null && score.Score > 0)
            score.BankUnclaimedPoints();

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
