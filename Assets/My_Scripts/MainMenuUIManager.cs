using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;

public class MainMenuUIManager : MonoBehaviour
{
    public static string SelectedVehicleName { get; private set; }

    public static void ClearSelectedVehicleName()
    {
        SelectedVehicleName = null;
    }

    [Serializable]
    public class ThemeData
    {
        public string themeName;
        public Sprite previewImage;
        public string sceneName;
    }

    [Serializable]
    public class VehicleData
    {
        public string vehicleName;

        [Tooltip("Target camera local X position for this vehicle.")]
        public float cameraLocalX;

        [Tooltip("Preview vehicle rotation around the Y axis.")]
        public float previewRotationY;
    }


    [Header("Panels")]
    [SerializeField] private CanvasGroup mainMenuPanel;
    [SerializeField] private CanvasGroup themeSelectionPanel;
    [SerializeField] private CanvasGroup vehicleSelectionPanel;


    [Header("Main Menu Buttons")]
    [SerializeField] private Button playButton;
    [SerializeField] private Button exitButton;


    [Header("Theme Selection UI")]
    [SerializeField] private CanvasGroup themeContentGroup;
    [SerializeField] private Image themePreviewImage;
    [SerializeField] private TMP_Text themeNameText;

    [SerializeField] private Button previousThemeButton;
    [SerializeField] private Button nextThemeButton;
    [SerializeField] private Button selectThemeButton;

    [Header("Available Themes")]
    [SerializeField] private List<ThemeData> themes = new();


    [Header("Vehicle Selection UI")]
    [SerializeField] private CanvasGroup vehicleInfoGroup;
    [SerializeField] private TMP_Text vehicleNameText;

    [SerializeField] private Button previousVehicleButton;
    [SerializeField] private Button nextVehicleButton;
    [SerializeField] private Button selectVehicleButton;

    [Header("Vehicle References")]
    [Tooltip("Exact name of the parent GameObject containing vehicle previews.")]
    [SerializeField] private string vehicleParentObjectName = "VehicleRoot";

    [Tooltip("Camera used to view the vehicle showroom.")]
    [SerializeField] private Transform vehicleSelectionCamera;

    [Header("Available Vehicles")]
    [SerializeField] private List<VehicleData> vehicles = new();

    [Header("Vehicle Rotation")]
    [SerializeField] private float mouseDragRotationSensitivity = 0.5f;

    [Header("Panel Animation")]
    [SerializeField] private float fadeDuration = 0.3f;

    [Header("Theme Slide Animation")]
    [SerializeField] private float themeSlideDuration = 0.45f;
    [SerializeField] private float themeSlideSpacing = 80f;
    [SerializeField] private float minimumThemeSlideDistance = 400f;

    [Header("Vehicle Camera Animation")]
    [SerializeField] private float cameraMoveDuration = 0.7f;

    [Header("Animation Settings")]
    [SerializeField] private bool useUnscaledTime = true;


    private GameObject vehicleParentObject;

    private int currentThemeIndex;
    private int currentVehicleIndex;

    private bool isTransitioning;
    private bool isSliding;

    private float DeltaTime =>
        useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;

    // Stores each vehicle's original rotation.
    private readonly Dictionary<Transform, Quaternion> vehicleInitialRotations = new();

    // Stores the rotation applied through mouse dragging.
    private readonly Dictionary<Transform, float> vehicleRotationAngles = new();

    private bool isDraggingVehicle;
    private float lastMouseX;

    private void Awake()
    {
        SelectedVehicleName = null;
        
        playButton.onClick.AddListener(Play);
        exitButton.onClick.AddListener(Exit);

        previousThemeButton.onClick.AddListener(PreviousTheme);
        nextThemeButton.onClick.AddListener(NextTheme);
        selectThemeButton.onClick.AddListener(SelectTheme);

        previousVehicleButton.onClick.AddListener(PreviousVehicle);
        nextVehicleButton.onClick.AddListener(NextVehicle);
        selectVehicleButton.onClick.AddListener(SelectVehicle);
    }


    private void Start()
    {
        mainMenuPanel.gameObject.SetActive(true);
        mainMenuPanel.alpha = 1f;
        mainMenuPanel.interactable = true;
        mainMenuPanel.blocksRaycasts = true;

        InitializeHiddenPanel(themeSelectionPanel);

        InitializeHiddenPanel(vehicleSelectionPanel);

        themeContentGroup.alpha = 1f;
        vehicleInfoGroup.alpha = 1f;

        currentThemeIndex = 0;
        currentVehicleIndex = 0;

        UpdateThemePreview();
        UpdateVehicleUI();
    }


    private void InitializeHiddenPanel(CanvasGroup panel)
    {
        panel.gameObject.SetActive(false);
        panel.alpha = 0f;
        panel.interactable = false;
        panel.blocksRaycasts = false;
    }

    private void Update()
    {
        if (!vehicleSelectionPanel.gameObject.activeInHierarchy ||
            !vehicleSelectionPanel.interactable ||
            isTransitioning ||
            isSliding ||
            vehicleParentObject == null)
        {
            isDraggingVehicle = false;
            return;
        }

        // Start dragging.
        if (Input.GetMouseButtonDown(0))
        {
            // Block only actual interactive UI controls.
            if (IsPointerOverInteractiveUI())
                return;

            isDraggingVehicle = true;
            lastMouseX = Input.mousePosition.x;
        }

        // Stop dragging.
        if (Input.GetMouseButtonUp(0))
        {
            isDraggingVehicle = false;
        }

        if (!isDraggingVehicle || !Input.GetMouseButton(0))
            return;

        if (currentVehicleIndex < 0 ||
            currentVehicleIndex >= vehicles.Count)
            return;

        Transform selectedVehicle = vehicleParentObject.transform.Find(
            vehicles[currentVehicleIndex].vehicleName
        );

        if (selectedVehicle == null)
            return;

        if (!vehicleInitialRotations.ContainsKey(selectedVehicle))
            return;

        float currentMouseX = Input.mousePosition.x;
        float mouseDeltaX = currentMouseX - lastMouseX;

        lastMouseX = currentMouseX;

        vehicleRotationAngles[selectedVehicle] +=
            mouseDeltaX * mouseDragRotationSensitivity;

        selectedVehicle.localRotation =
            vehicleInitialRotations[selectedVehicle] *
            Quaternion.Euler(
                0f,
                vehicleRotationAngles[selectedVehicle],
                0f
            );
    }

    private void OnDestroy()
    {
        playButton.onClick.RemoveListener(Play);
        exitButton.onClick.RemoveListener(Exit);

        previousThemeButton.onClick.RemoveListener(PreviousTheme);
        nextThemeButton.onClick.RemoveListener(NextTheme);
        selectThemeButton.onClick.RemoveListener(SelectTheme);

        previousVehicleButton.onClick.RemoveListener(PreviousVehicle);
        nextVehicleButton.onClick.RemoveListener(NextVehicle);
        selectVehicleButton.onClick.RemoveListener(SelectVehicle);
    }

    private void Play()
    {
        if (isTransitioning)
            return;

        StartCoroutine(
            SwitchPanels(mainMenuPanel, themeSelectionPanel)
        );
    }


    private void Exit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }


    private IEnumerator SwitchPanels(
        CanvasGroup fromPanel,
        CanvasGroup toPanel)
    {
        isTransitioning = true;

        fromPanel.interactable = false;
        fromPanel.blocksRaycasts = false;

        yield return FadePanel(fromPanel, 0f);

        fromPanel.gameObject.SetActive(false);

        toPanel.gameObject.SetActive(true);

        if (toPanel == vehicleSelectionPanel)
        {
            PrepareVehicleSelection();
        }
        toPanel.alpha = 0f;

        toPanel.interactable = false;
        toPanel.blocksRaycasts = false;

        yield return FadePanel(toPanel, 1f);

        toPanel.interactable = true;
        toPanel.blocksRaycasts = true;

        isTransitioning = false;
    }


    private IEnumerator FadePanel(
        CanvasGroup panel,
        float targetAlpha)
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

        int nextIndex = currentThemeIndex + direction;

        if (nextIndex < 0 || nextIndex >= themes.Count)
            return;

        StartCoroutine(SlideToTheme(nextIndex, direction));
    }


    private IEnumerator SlideToTheme(int nextIndex, int direction)
    {
        isSliding = true;

        RectTransform rect = themePreviewImage.rectTransform;

        Vector2 center = rect.anchoredPosition;

        float distance = Mathf.Max(
            rect.rect.width + themeSlideSpacing,
            minimumThemeSlideDistance
        );

        Vector2 exitDirection = direction > 0
            ? Vector2.left
            : Vector2.right;

        Vector2 exitPosition = center + exitDirection * distance;

        yield return AnimateTheme(
            rect, center, exitPosition, 1f, 0f
        );

        currentThemeIndex = nextIndex;

        UpdateThemePreview();

        Vector2 entryPosition = center - exitDirection * distance;

        rect.anchoredPosition = entryPosition;

        yield return AnimateTheme(
            rect, entryPosition, center, 0f, 1f
        );

        rect.anchoredPosition = center;
        themeContentGroup.alpha = 1f;

        isSliding = false;
    }


    private IEnumerator AnimateTheme(
        RectTransform rect,
        Vector2 startPosition,
        Vector2 targetPosition,
        float startAlpha,
        float targetAlpha)
    {
        float elapsed = 0f;

        if (themeSlideDuration <= 0f)
        {
            rect.anchoredPosition = targetPosition;
            themeContentGroup.alpha = targetAlpha;
            yield break;
        }

        while (elapsed < themeSlideDuration)
        {
            elapsed += DeltaTime;

            float t = Mathf.Clamp01(
                elapsed / themeSlideDuration
            );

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


    private void UpdateThemePreview()
    {
        if (themes == null || themes.Count == 0)
        {
            previousThemeButton.gameObject.SetActive(false);
            nextThemeButton.gameObject.SetActive(false);
            selectThemeButton.interactable = false;
            return;
        }

        ThemeData selectedTheme = themes[currentThemeIndex];

        themePreviewImage.sprite = selectedTheme.previewImage;
        themeNameText.text = selectedTheme.themeName;

        previousThemeButton.gameObject.SetActive(
            currentThemeIndex > 0
        );

        nextThemeButton.gameObject.SetActive(
            currentThemeIndex < themes.Count - 1
        );

        selectThemeButton.interactable = true;
    }


    private void SelectTheme()
    {
        if (isSliding || isTransitioning)
            return;

        if (themes == null || themes.Count == 0)
            return;

        if (vehicles == null || vehicles.Count == 0)
        {
            Debug.LogError("No vehicles have been configured!");
            return;
        }

        if (vehicleSelectionCamera == null)
        {
            Debug.LogError("Vehicle selection camera is not assigned!");
            return;
        }

        currentVehicleIndex = 0;

        StartCoroutine(
            SwitchPanels(themeSelectionPanel, vehicleSelectionPanel)
        );
    }


    private void PrepareVehicleSelection()
    {
        if (vehicles.Count == 0 || vehicleSelectionCamera == null)
            return;

        if (vehicleParentObject == null)
        {
            vehicleParentObject = FindSceneObjectIncludingInactive(
                vehicleParentObjectName
            );
        }

        if (vehicleParentObject == null)
        {
            Debug.LogError($"'{vehicleParentObjectName}' was not found!");
            return;
        }

        vehicleParentObject.SetActive(true);

        // Enable every showroom vehicle and capture its original rotation.
        foreach (Transform child in vehicleParentObject.transform)
        {
            child.gameObject.SetActive(true);

            // Capture the original rotation only once.
            if (!vehicleInitialRotations.ContainsKey(child))
            {
                vehicleInitialRotations.Add(child, child.localRotation);
                vehicleRotationAngles.Add(child, 0f);
            }
        }

        UpdateVehicleUI();

        Vector3 cameraPosition = vehicleSelectionCamera.localPosition;
        cameraPosition.x = vehicles[currentVehicleIndex].cameraLocalX;

        vehicleSelectionCamera.localPosition = cameraPosition;
    }




    private void PreviousVehicle()
    {
        ChangeVehicle(-1);
    }


    private void NextVehicle()
    {
        ChangeVehicle(1);
    }


    private void ChangeVehicle(int direction)
    {
        if (isSliding || isTransitioning)
            return;

        if (vehicles == null || vehicles.Count < 2)
            return;

        int nextIndex = currentVehicleIndex + direction;

        if (nextIndex < 0 || nextIndex >= vehicles.Count)
            return;

        StartCoroutine(ChangeVehicleRoutine(nextIndex));
    }

    private IEnumerator ChangeVehicleRoutine(int nextIndex)
    {
        isSliding = true;

        currentVehicleIndex = nextIndex;

        UpdateVehicleUI();

        yield return MoveCameraToVehicle(
            vehicles[currentVehicleIndex].cameraLocalX
        );

        isSliding = false;
    }


    private IEnumerator MoveCameraToVehicle(float targetX)
    {
        Vector3 startPosition = vehicleSelectionCamera.localPosition;

        Vector3 targetPosition = startPosition;

        targetPosition.x = targetX;

        float elapsed = 0f;

        if (cameraMoveDuration <= 0f)
        {
            vehicleSelectionCamera.localPosition = targetPosition;
            yield break;
        }

        while (elapsed < cameraMoveDuration)
        {
            elapsed += DeltaTime;

            float t = Mathf.Clamp01(elapsed / cameraMoveDuration);

            t = Mathf.SmoothStep(0f, 1f, t);

            vehicleSelectionCamera.localPosition = Vector3.Lerp(
                startPosition,
                targetPosition,
                t
            );

            yield return null;
        }

        vehicleSelectionCamera.localPosition = targetPosition;
    }

    private void UpdateVehicleUI()
    {
        if (vehicles == null || vehicles.Count == 0)
        {
            previousVehicleButton.gameObject.SetActive(false);
            nextVehicleButton.gameObject.SetActive(false);
            selectVehicleButton.interactable = false;
            return;
        }

        vehicleNameText.text = vehicles[currentVehicleIndex].vehicleName;

        previousVehicleButton.gameObject.SetActive(
            currentVehicleIndex > 0
        );

        nextVehicleButton.gameObject.SetActive(
            currentVehicleIndex < vehicles.Count - 1
        );

        selectVehicleButton.interactable = true;
    }


    private void SelectVehicle()
    {
        if (isSliding || isTransitioning)
            return;

        if (vehicles == null || vehicles.Count == 0)
            return;

        if (themes == null || themes.Count == 0)
            return;

        string sceneName = themes[currentThemeIndex].sceneName;

        string selectedVehicle = vehicles[currentVehicleIndex].vehicleName;

        if (string.IsNullOrWhiteSpace(sceneName) ||
            string.IsNullOrWhiteSpace(selectedVehicle))
        {
            Debug.LogError("Scene name or vehicle name is missing!");
            return;
        }

        SelectedVehicleName = selectedVehicle;

        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError(
                $"Scene '{sceneName}' is not included in Build Settings!"
            );
            return;
        }

        Debug.Log(
            $"Loading {sceneName} with vehicle {SelectedVehicleName}"
        );

        SceneManager.LoadScene(sceneName);
    }


    private GameObject FindSceneObjectIncludingInactive(string objectName)
    {
        GameObject[] objects = Resources.FindObjectsOfTypeAll<GameObject>();

        foreach (GameObject obj in objects)
        {
            if (obj.name == objectName &&
                obj.scene.IsValid() &&
                obj.scene == gameObject.scene)
            {
                return obj;
            }
        }

        return null;
    }

    private bool IsPointerOverInteractiveUI()
    {
        if (EventSystem.current == null)
            return false;

        PointerEventData pointerData =
            new PointerEventData(EventSystem.current);

        pointerData.position = Input.mousePosition;

        List<RaycastResult> results = new List<RaycastResult>();

        EventSystem.current.RaycastAll(pointerData, results);

        foreach (RaycastResult result in results)
        {
            // Ignore decorative images and text.
            // Only block dragging over interactive controls.
            if (result.gameObject.GetComponentInParent<Selectable>() != null)
                return true;
        }

        return false;
    }
}
