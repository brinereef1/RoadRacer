
using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class MainMenuUIManager : MonoBehaviour
{
    [Serializable]
    public class ThemeData
    {
        public string themeName;
        public Sprite previewImage;
        public string sceneName;
    }

    [Header("Panels")]
    [SerializeField] private CanvasGroup mainMenuPanel;
    [SerializeField] private CanvasGroup themeSelectionPanel;

    [Header("Main Menu Buttons")]
    [SerializeField] private Button playButton;
    [SerializeField] private Button exitButton;

    [Header("Theme Selection UI")]
    [SerializeField] private CanvasGroup themeContentGroup;
    [SerializeField] private Image themePreviewImage;
    [SerializeField] private TMP_Text themeNameText;

    [SerializeField] private Button previousArrowButton;
    [SerializeField] private Button nextArrowButton;
    [SerializeField] private Button selectButton;

    [Header("Available Themes")]
    [SerializeField] private List<ThemeData> themes = new List<ThemeData>();

    [Header("Panel Animation")]
    [SerializeField] private float fadeDuration = 0.3f;

    [Header("Theme Slide Animation")]
    [SerializeField] private float slideDuration = 0.45f;
    [SerializeField] private float slideSpacing = 80f;
    [SerializeField] private float minimumSlideDistance = 400f;

    [Header("Animation Settings")]
    [SerializeField] private bool useUnscaledTime = true;

    private int currentThemeIndex;

    private bool isTransitioning;
    private bool isSliding;

    private float DeltaTime =>
        useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;


    private void Awake()
    {
        playButton.onClick.AddListener(Play);
        exitButton.onClick.AddListener(Exit);

        previousArrowButton.onClick.AddListener(PreviousTheme);
        nextArrowButton.onClick.AddListener(NextTheme);

        selectButton.onClick.AddListener(SelectTheme);
    }


    private void Start()
    {
        // Main menu initialization.

        mainMenuPanel.gameObject.SetActive(true);
        mainMenuPanel.alpha = 1f;
        mainMenuPanel.interactable = true;
        mainMenuPanel.blocksRaycasts = true;

        // Theme panel initialization.

        themeSelectionPanel.gameObject.SetActive(false);
        themeSelectionPanel.alpha = 0f;
        themeSelectionPanel.interactable = false;
        themeSelectionPanel.blocksRaycasts = false;

        themeContentGroup.alpha = 1f;

        currentThemeIndex = 0;

        UpdateThemePreview();
    }


    private void OnDestroy()
    {
        playButton.onClick.RemoveListener(Play);
        exitButton.onClick.RemoveListener(Exit);

        previousArrowButton.onClick.RemoveListener(PreviousTheme);
        nextArrowButton.onClick.RemoveListener(NextTheme);

        selectButton.onClick.RemoveListener(SelectTheme);
    }


    // =========================================
    // MAIN MENU
    // =========================================

    private void Play()
    {
        if (isTransitioning)
            return;

        StartCoroutine(SwitchPanels(
            mainMenuPanel,
            themeSelectionPanel
        ));
    }


    private void Exit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }


    // =========================================
    // PANEL TRANSITION
    // =========================================

    private IEnumerator SwitchPanels(
        CanvasGroup fromPanel,
        CanvasGroup toPanel)
    {
        isTransitioning = true;

        fromPanel.interactable = false;
        fromPanel.blocksRaycasts = false;

        // Fade out current panel.

        yield return FadePanel(fromPanel, 0f);

        fromPanel.gameObject.SetActive(false);

        // Enable destination panel.

        toPanel.gameObject.SetActive(true);
        toPanel.alpha = 0f;

        toPanel.interactable = false;
        toPanel.blocksRaycasts = false;

        // Fade in destination panel.

        yield return FadePanel(toPanel, 1f);

        toPanel.interactable = true;
        toPanel.blocksRaycasts = true;

        isTransitioning = false;
    }


    private IEnumerator FadePanel(CanvasGroup panel, float targetAlpha)
    {
        float startAlpha = panel.alpha;
        float elapsed = 0f;

        if (fadeDuration <= 0f)
        {
            panel.alpha = targetAlpha;
            yield break;
        }

        while (elapsed < fadeDuration)
        {
            elapsed += DeltaTime;

            float t = Mathf.Clamp01(elapsed / fadeDuration);
            t = Mathf.SmoothStep(0f, 1f, t);

            panel.alpha = Mathf.Lerp(
                startAlpha,
                targetAlpha,
                t
            );

            yield return null;
        }

        panel.alpha = targetAlpha;
    }


    // =========================================
    // THEME NAVIGATION
    // =========================================

    private void PreviousTheme()
    {
        ChangeTheme(-1);
    }


    private void NextTheme()
    {
        ChangeTheme(1);
    }


    private void ChangeTheme(int direction)
    {
        if (isSliding || isTransitioning)
            return;

        if (themes == null || themes.Count < 2)
            return;

        int nextIndex = currentThemeIndex + direction;

        // Prevent navigation beyond the first or last theme.

        if (nextIndex < 0 || nextIndex >= themes.Count)
            return;

        StartCoroutine(SlideToTheme(nextIndex, direction));
    }


    // =========================================
    // THEME SLIDE + FADE ANIMATION
    // =========================================

    private IEnumerator SlideToTheme(int nextIndex, int direction)
    {
        isSliding = true;

        RectTransform rect = themePreviewImage.rectTransform;

        Vector2 centerPosition = rect.anchoredPosition;

        float slideDistance = Mathf.Max(
            rect.rect.width + slideSpacing,
            minimumSlideDistance
        );

        // Next theme moves current image to the left.
        // Previous theme moves current image to the right.

        Vector2 exitDirection = direction > 0
            ? Vector2.left
            : Vector2.right;

        Vector2 exitPosition =
            centerPosition + exitDirection * slideDistance;

        // STEP 1: Slide out and fade out.

        yield return AnimatePreview(
            rect,
            centerPosition,
            exitPosition,
            1f,
            0f
        );

        // STEP 2: Change theme while invisible.

        currentThemeIndex = nextIndex;

        UpdateThemePreview();

        // Position new image on the opposite side.

        Vector2 entryPosition =
            centerPosition - exitDirection * slideDistance;

        rect.anchoredPosition = entryPosition;

        // STEP 3: Slide in and fade in.

        yield return AnimatePreview(
            rect,
            entryPosition,
            centerPosition,
            0f,
            1f
        );

        // Restore exact position and opacity.

        rect.anchoredPosition = centerPosition;
        themeContentGroup.alpha = 1f;

        isSliding = false;
    }


    private IEnumerator AnimatePreview(
        RectTransform rect,
        Vector2 startPosition,
        Vector2 targetPosition,
        float startAlpha,
        float targetAlpha)
    {
        float elapsed = 0f;

        if (slideDuration <= 0f)
        {
            rect.anchoredPosition = targetPosition;
            themeContentGroup.alpha = targetAlpha;
            yield break;
        }

        while (elapsed < slideDuration)
        {
            elapsed += DeltaTime;

            float t = Mathf.Clamp01(elapsed / slideDuration);

            // Smooth easing for both movement and fading.

            t = Mathf.SmoothStep(0f, 1f, t);

            rect.anchoredPosition = Vector2.Lerp(
                startPosition,
                targetPosition,
                t
            );

            themeContentGroup.alpha = Mathf.Lerp(
                startAlpha,
                targetAlpha,
                t
            );

            yield return null;
        }

        rect.anchoredPosition = targetPosition;
        themeContentGroup.alpha = targetAlpha;
    }


    // =========================================
    // THEME PREVIEW UPDATE
    // =========================================

    private void UpdateThemePreview()
    {
        if (themes == null || themes.Count == 0)
        {
            Debug.LogWarning("No themes have been assigned!");

            previousArrowButton.gameObject.SetActive(false);
            nextArrowButton.gameObject.SetActive(false);

            selectButton.interactable = false;

            return;
        }

        ThemeData selectedTheme = themes[currentThemeIndex];

        // Update preview image.

        themePreviewImage.sprite = selectedTheme.previewImage;

        // Update theme name.

        themeNameText.text = selectedTheme.themeName;

        // Update arrow visibility.

        UpdateArrowVisibility();

        selectButton.interactable = true;
    }


    private void UpdateArrowVisibility()
    {
        // Hide previous arrow on first theme.

        previousArrowButton.gameObject.SetActive(
            currentThemeIndex > 0
        );

        // Hide next arrow on last theme.

        nextArrowButton.gameObject.SetActive(
            currentThemeIndex < themes.Count - 1
        );
    }


    // =========================================
    // SELECT THEME
    // =========================================

    private void SelectTheme()
    {
        if (isSliding || isTransitioning)
            return;

        if (themes == null || themes.Count == 0)
            return;

        string selectedScene = themes[currentThemeIndex].sceneName;

        if (string.IsNullOrWhiteSpace(selectedScene))
        {
            Debug.LogError("Selected theme has no scene name assigned!");
            return;
        }

        Debug.Log(
            "Loading Theme: " + themes[currentThemeIndex].themeName
        );

        SceneManager.LoadScene(selectedScene);
    }
}
