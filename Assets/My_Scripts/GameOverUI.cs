using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Put this on the game over panel (needs a CanvasGroup). Leave the panel inactive in the scene,
// CollisionHandler shows it after a crash.
// Points earned are added to the saved coins when the panel shows. If the player resumes and
// crashes again, only the points earned since the last time are added.
[RequireComponent(typeof(CanvasGroup))]
public class GameOverUI : MonoBehaviour
{
    [Header("References (auto-found if empty)")]
    [SerializeField] private ScoreManager score;
    [SerializeField] private CollisionHandler collisionHandler;
    [SerializeField] private CanvasGroup panel;

    [Header("Category Texts")]
    [SerializeField] private TMP_Text speedText;
    [SerializeField] private TMP_Text nitroText;
    [SerializeField] private TMP_Text closePassText;
    [SerializeField] private TMP_Text distanceText;
    [SerializeField] private TMP_Text overtakeText;

    [Header("Formats")]
    [SerializeField] private string speedFormat = "Speed: {0}";
    [SerializeField] private string nitroFormat = "Nitro: {0}";
    [SerializeField] private string closePassFormat = "Close Passes: {0}";
    [SerializeField] private string distanceFormat = "Distance: {0}";
    [SerializeField] private string overtakeFormat = "Overtakes: {0}";

    [Header("Totals (optional)")]
    [SerializeField] private TMP_Text totalText;
    [SerializeField] private string totalFormat = "Total: {0}";
    [Tooltip("Shows the saved coin balance after this run was added.")]
    [SerializeField] private TMP_Text walletText;
    [SerializeField] private string walletFormat = "Coins: {0}";

    [Header("Buttons")]
    [Tooltip("Continues the run from the same place, distance and points. The car you hit disappears.")]
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button restartButton;
    [SerializeField] private Button mainMenuButton;

    [Header("Resume")]
    [Tooltip("How many times the player can resume in one run. 0 = unlimited.")]
    [Min(0)] [SerializeField] private int maxResumes = 1;

    [Header("Scenes")]
    [Tooltip("Scene name of the main menu. Leave empty to use build index 0.")]
    [SerializeField] private string mainMenuSceneName = "MainMenu";

    [Header("Animation")]
    [Tooltip("Short fade of the panel itself. 0 = appears instantly.")]
    [Min(0f)] [SerializeField] private float panelFadeTime = 0.25f;

    [Header("Hide On Game Over (optional)")]
    [Tooltip("HUD objects to hide while the panel is shown, e.g. the live score text. They come back when the player resumes.")]
    [SerializeField] private GameObject[] hideOnGameOver;

    private bool shown;
    private bool leaving;
    private int bankedPoints;
    private int resumesUsed;

    private bool CanResume => collisionHandler != null && (maxResumes == 0 || resumesUsed < maxResumes);

    private void Awake()
    {
        if (panel == null) panel = GetComponent<CanvasGroup>();
        if (resumeButton != null) resumeButton.onClick.AddListener(Resume);
        if (restartButton != null) restartButton.onClick.AddListener(Restart);
        if (mainMenuButton != null) mainMenuButton.onClick.AddListener(GoToMainMenu);
    }

    private void Start()
    {
        // The panel stays hidden until a crash.
        if (!shown) gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (resumeButton != null) resumeButton.onClick.RemoveListener(Resume);
        if (restartButton != null) restartButton.onClick.RemoveListener(Restart);
        if (mainMenuButton != null) mainMenuButton.onClick.RemoveListener(GoToMainMenu);
    }

    public void Show()
    {
        if (shown) return;
        shown = true;

        if (score == null) score = FindAnyObjectByType<ScoreManager>();
        if (collisionHandler == null) collisionHandler = FindAnyObjectByType<CollisionHandler>();

        gameObject.SetActive(true);
        if (panel == null) panel = GetComponent<CanvasGroup>();

        FillTexts();
        SaveCoins();
        RefreshWallet();

        if (resumeButton != null) resumeButton.gameObject.SetActive(CanResume);

        for (int i = 0; i < hideOnGameOver.Length; i++)
            if (hideOnGameOver[i] != null) hideOnGameOver[i].SetActive(false);

        StartCoroutine(FadeIn());
    }

    private void FillTexts()
    {
        if (score == null) return;

        SetText(speedText, speedFormat, score.GetPoints(ScoreCategory.Speed));
        SetText(nitroText, nitroFormat, score.GetPoints(ScoreCategory.Nitro));
        SetText(closePassText, closePassFormat, score.GetPoints(ScoreCategory.ClosePass));
        SetText(distanceText, distanceFormat, score.GetPoints(ScoreCategory.Distance));
        SetText(overtakeText, overtakeFormat, score.GetPoints(ScoreCategory.Overtake));
        SetText(totalText, totalFormat, score.Score);
    }

    private static void SetText(TMP_Text text, string format, int value)
    {
        if (text != null) text.text = string.Format(format, value);
    }

    // Every point earned becomes one coin. Only points not yet saved are added, so a resumed run is never counted twice.
    private void SaveCoins()
    {
        if (score == null) return;

        int gained = score.Score - bankedPoints;
        if (gained <= 0) return;

        CoinWallet.Add(gained);
        bankedPoints = score.Score;
    }

    private void RefreshWallet()
    {
        SetText(walletText, walletFormat, CoinWallet.Coins);
    }

    private IEnumerator FadeIn()
    {
        panel.interactable = false;
        panel.blocksRaycasts = true;

        if (panelFadeTime > 0f)
        {
            panel.alpha = 0f;
            float t = 0f;
            while (t < panelFadeTime)
            {
                t += Time.unscaledDeltaTime;
                panel.alpha = Mathf.SmoothStep(0f, 1f, t / panelFadeTime);
                yield return null;
            }
        }

        panel.alpha = 1f;
        panel.interactable = true;
    }

    private void Resume()
    {
        if (leaving || !shown || !CanResume) return;

        resumesUsed++;
        shown = false;

        StopAllCoroutines();
        panel.alpha = 0f;
        panel.interactable = false;
        panel.blocksRaycasts = false;

        for (int i = 0; i < hideOnGameOver.Length; i++)
            if (hideOnGameOver[i] != null) hideOnGameOver[i].SetActive(true);

        gameObject.SetActive(false);

        collisionHandler.ResumeAfterCrash();
    }

    private void Restart()
    {
        if (leaving) return;
        leaving = true;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    private void GoToMainMenu()
    {
        if (leaving) return;
        leaving = true;

        if (!string.IsNullOrWhiteSpace(mainMenuSceneName) && Application.CanStreamedLevelBeLoaded(mainMenuSceneName))
        {
            SceneManager.LoadScene(mainMenuSceneName);
            return;
        }

        if (!string.IsNullOrWhiteSpace(mainMenuSceneName))
            Debug.LogWarning($"GameOverUI: scene '{mainMenuSceneName}' is not in Build Settings, loading build index 0 instead.", this);

        SceneManager.LoadScene(0);
    }
}