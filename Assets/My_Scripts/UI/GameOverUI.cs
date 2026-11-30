using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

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

    [Header("Formats")]
    [SerializeField] private string speedFormat = "Speed: {0}";
    [SerializeField] private string nitroFormat = "Nitro: {0}";
    [SerializeField] private string closePassFormat = "Close Passes: {0}";
    [SerializeField] private string distanceFormat = "Distance: {0}";

    [Header("Totals (optional)")]
    [SerializeField] private TMP_Text totalText;
    [SerializeField] private string totalFormat = "Total: {0}";
    [SerializeField] private TMP_Text walletText;
    [SerializeField] private string walletFormat = "Coins: {0}";

    [Header("Buttons")]
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button restartButton;
    [SerializeField] private Button mainMenuButton;

    [Header("Scenes")]
    [SerializeField] private string mainMenuSceneName = "MainMenu";

    [Header("Animation")]
    [Min(0f)] [SerializeField] private float panelFadeTime = 0.25f;

    [Header("Hide On Game Over (optional)")]
    [SerializeField] private GameObject[] hideOnGameOver;

    private bool shown;

    public bool IsShown => shown;
    private bool leaving;
    private int bankedPoints;

    private bool CanResume => collisionHandler != null;

    private void Awake()
    {
        if (panel == null) panel = GetComponent<CanvasGroup>();
        if (resumeButton != null) resumeButton.onClick.AddListener(Resume);
        if (restartButton != null) restartButton.onClick.AddListener(Restart);
        if (mainMenuButton != null) mainMenuButton.onClick.AddListener(GoToMainMenu);
    }

    private void Start()
    {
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
        if (score != null) score.BankUnclaimedPoints();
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
        SetText(totalText, totalFormat, score.Score);
    }

    private static void SetText(TMP_Text text, string format, int value)
    {
        if (text != null) text.text = string.Format(format, value);
    }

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