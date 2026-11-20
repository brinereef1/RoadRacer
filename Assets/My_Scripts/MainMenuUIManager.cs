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

    public event Action<string> VehicleChanged;

    public Transform VehicleParent => vehicleParentObject != null ? vehicleParentObject.transform : null;

    /// <summary>The vehicle that is currently shown in the showroom.</summary>
    public Transform CurrentVehicleTransform =>
        currentVehicleIndex >= 0 && currentVehicleIndex < vehicleTransforms.Count ? vehicleTransforms[currentVehicleIndex] : null;

    /// <summary>The showroom camera component (used for the upgrade effect's camera punch).</summary>
    public Camera VehicleCamera => vehicleSelectionCamera != null ? vehicleSelectionCamera.GetComponent<Camera>() : null;

    public string CurrentVehicleName =>
        vehicles != null && currentVehicleIndex >= 0 && currentVehicleIndex < vehicles.Count
            ? vehicles[currentVehicleIndex].vehicleName
            : null;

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

        [Header("Skybox per time of day")]
        public Material daySkybox;
        public Material afternoonSkybox;
        public Material nightSkybox;

        public Material SkyboxFor(TimeOfDay time)
        {
            switch (time)
            {
                case TimeOfDay.Afternoon: return afternoonSkybox;
                case TimeOfDay.Night: return nightSkybox;
                default: return daySkybox;
            }
        }
    }

    [Serializable]
    public class VehicleData
    {
        public string vehicleName;

        [Tooltip("Preview vehicle rotation around the Y axis.")]
        public float previewRotationY;
    }


    [Header("Panels")]
    [SerializeField] private CanvasGroup mainMenuPanel;
    [SerializeField] private CanvasGroup themeSelectionPanel;
    [Tooltip("Optional. The panel between theme and vehicle selection with the Day / Afternoon / Night buttons. Leave empty to skip this step.")]
    [SerializeField] private CanvasGroup timeOfDayPanel;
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


    [Header("Time Of Day Selection UI")]
    [SerializeField] private Button dayButton;
    [SerializeField] private Button afternoonButton;
    [SerializeField] private Button nightButton;

    [Header("Time Of Day Light Settings")]
    [Tooltip("Directional light Filter and Temperature for each time of day. The skybox of each time is set per theme in Available Themes.")]
    [SerializeField] private TimeOfDayPreset dayPreset = new TimeOfDayPreset { filter = Color.white, temperature = 5000f };
    [SerializeField] private TimeOfDayPreset afternoonPreset = new TimeOfDayPreset { filter = Color.white, temperature = 2500f };
    [SerializeField] private TimeOfDayPreset nightPreset = new TimeOfDayPreset { filter = new Color32(0x56, 0x79, 0x9B, 255), temperature = 20000f };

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

    [Header("Vehicle Showroom Positions (local to the vehicle parent)")]
    [Tooltip("Where the vehicle being shown sits.")]
    [SerializeField] private Vector3 showroomPosition = new Vector3(0f, 1f, 0f);

    [Tooltip("Distance between vehicle slots along X. Vehicles before the current one wait at -spacing, -2x spacing...; vehicles after it wait at +spacing, +2x spacing...")]
    [SerializeField] private float vehicleSpacing = 20f;

    [Tooltip("Time (seconds) for vehicles to slide to their new positions when pressing next / previous.")]
    [SerializeField] private float vehicleSlideDuration = 0.7f;

    [Header("Garage Camera")]
    [Tooltip("Camera local X while the garage is closed.")]
    [SerializeField] private float cameraDefaultX = 0f;

    [Tooltip("Camera local X while the garage is open.")]
    [SerializeField] private float cameraGarageX = -3f;

    [Tooltip("Smoothing time (seconds) of the camera move when the garage opens or closes.")]
    [Min(0.01f)] [SerializeField] private float cameraGarageSmoothTime = 0.25f;

    [Header("Animation Settings")]
    [SerializeField] private bool useUnscaledTime = true;


    private GameObject vehicleParentObject;

    private int currentThemeIndex;
    private int currentVehicleIndex;

    private bool isTransitioning;
    private bool isSliding;

    private float DeltaTime =>
        useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;

    private readonly Dictionary<Transform, Quaternion> vehicleInitialRotations = new();

    private readonly Dictionary<Transform, float> vehicleRotationAngles = new();

    private readonly List<Transform> vehicleTransforms = new();
    private bool cameraControlActive;
    private bool garageOpen;
    private float cameraVelocity;

    private bool isDraggingVehicle;
    private float lastMouseX;

    private void Awake()
    {
        SelectedVehicleName = null;
        TimeOfDaySelection.Clear();

        if (dayButton != null) dayButton.onClick.AddListener(SelectDay);
        if (afternoonButton != null) afternoonButton.onClick.AddListener(SelectAfternoon);
        if (nightButton != null) nightButton.onClick.AddListener(SelectNight);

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

        if (timeOfDayPanel != null)
            InitializeHiddenPanel(timeOfDayPanel);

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
        UpdateGarageCamera();

        if (!vehicleSelectionPanel.gameObject.activeInHierarchy ||
            !vehicleSelectionPanel.interactable ||
            isTransitioning ||
            isSliding ||
            vehicleParentObject == null)
        {
            isDraggingVehicle = false;
            return;
        }

        if (Input.GetMouseButtonDown(0))
        {
            if (IsPointerOverInteractiveUI())
                return;

            isDraggingVehicle = true;
            lastMouseX = Input.mousePosition.x;
        }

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
        if (dayButton != null) dayButton.onClick.RemoveListener(SelectDay);
        if (afternoonButton != null) afternoonButton.onClick.RemoveListener(SelectAfternoon);
        if (nightButton != null) nightButton.onClick.RemoveListener(SelectNight);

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

        if (timeOfDayPanel != null)
        {
            // Theme -> time of day -> vehicle
            StartCoroutine(SwitchPanels(themeSelectionPanel, timeOfDayPanel));
            return;
        }

        TimeOfDaySelection.Clear();
        StartCoroutine(SwitchPanels(themeSelectionPanel, vehicleSelectionPanel));
    }

    private void SelectDay() { SelectTime(TimeOfDay.Day); }
    private void SelectAfternoon() { SelectTime(TimeOfDay.Afternoon); }
    private void SelectNight() { SelectTime(TimeOfDay.Night); }

    // Remembers the chosen time of day (light settings + the skybox of the selected theme) and opens vehicle selection.
    private void SelectTime(TimeOfDay time)
    {
        if (isTransitioning || timeOfDayPanel == null)
            return;

        if (themes == null || themes.Count == 0)
            return;

        TimeOfDayPreset preset = time == TimeOfDay.Night ? nightPreset
                               : time == TimeOfDay.Afternoon ? afternoonPreset
                               : dayPreset;

        Material skybox = themes[currentThemeIndex].SkyboxFor(time);

        TimeOfDaySelection.Set(time, preset, skybox);

        Debug.Log($"Time of day: {time} (theme {themes[currentThemeIndex].themeName}, skybox {(skybox != null ? skybox.name : "none")})");

        StartCoroutine(SwitchPanels(timeOfDayPanel, vehicleSelectionPanel));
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

        foreach (Transform child in vehicleParentObject.transform)
        {
            child.gameObject.SetActive(true);

            if (!vehicleInitialRotations.ContainsKey(child))
            {
                vehicleInitialRotations.Add(child, child.localRotation);
                vehicleRotationAngles.Add(child, 0f);
            }
        }

        vehicleTransforms.Clear();
        for (int i = 0; i < vehicles.Count; i++)
        {
            Transform t = vehicleParentObject.transform.Find(vehicles[i].vehicleName);
            if (t == null)
                Debug.LogError($"Vehicle '{vehicles[i].vehicleName}' was not found under '{vehicleParentObjectName}'!");
            vehicleTransforms.Add(t);
        }

        PlaceVehiclesInstantly();
        UpdateVehicleUI();

        cameraControlActive = true;
        garageOpen = false;
        cameraVelocity = 0f;

        Vector3 cameraPosition = vehicleSelectionCamera.localPosition;
        cameraPosition.x = cameraDefaultX;
        vehicleSelectionCamera.localPosition = cameraPosition;
    }

    private Vector3 SlotPosition(int vehicleIndex, int shownIndex)
    {
        return showroomPosition + Vector3.right * (vehicleSpacing * (vehicleIndex - shownIndex));
    }

    private void PlaceVehiclesInstantly()
    {
        for (int i = 0; i < vehicleTransforms.Count; i++)
        {
            if (vehicleTransforms[i] != null)
                vehicleTransforms[i].localPosition = SlotPosition(i, currentVehicleIndex);
        }
    }

    /// <summary>
    /// Called by the garage UI. Slides the showroom camera to the garage X (open) or the default X (closed).
    /// </summary>
    public void SetGarageView(bool open, bool instant)
    {
        garageOpen = open;

        if (!instant || !cameraControlActive || vehicleSelectionCamera == null)
            return;

        Vector3 p = vehicleSelectionCamera.localPosition;
        p.x = open ? cameraGarageX : cameraDefaultX;
        vehicleSelectionCamera.localPosition = p;
        cameraVelocity = 0f;
    }

    private void UpdateGarageCamera()
    {
        if (!cameraControlActive || vehicleSelectionCamera == null)
            return;

        float target = garageOpen ? cameraGarageX : cameraDefaultX;
        Vector3 p = vehicleSelectionCamera.localPosition;

        if (Mathf.Approximately(p.x, target) && cameraVelocity == 0f)
            return;

        p.x = Mathf.SmoothDamp(p.x, target, ref cameraVelocity, cameraGarageSmoothTime, Mathf.Infinity, DeltaTime);

        if (Mathf.Abs(p.x - target) < 0.0005f && Mathf.Abs(cameraVelocity) < 0.001f)
        {
            p.x = target;
            cameraVelocity = 0f;
        }

        vehicleSelectionCamera.localPosition = p;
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

        yield return SlideVehiclesToSlots();

        isSliding = false;
    }


    // The shown vehicle slides to the showroom position while the old one slides out to the side.
    // Every other vehicle shifts by one slot too, so the line of vehicles moves as one.
    private IEnumerator SlideVehiclesToSlots()
    {
        int count = vehicleTransforms.Count;
        Vector3[] start = new Vector3[count];
        Vector3[] target = new Vector3[count];

        for (int i = 0; i < count; i++)
        {
            if (vehicleTransforms[i] == null) continue;
            start[i] = vehicleTransforms[i].localPosition;
            target[i] = SlotPosition(i, currentVehicleIndex);
        }

        float elapsed = 0f;

        while (vehicleSlideDuration > 0f && elapsed < vehicleSlideDuration)
        {
            elapsed += DeltaTime;

            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / vehicleSlideDuration));

            for (int i = 0; i < count; i++)
            {
                if (vehicleTransforms[i] != null)
                    vehicleTransforms[i].localPosition = Vector3.Lerp(start[i], target[i], t);
            }

            yield return null;
        }

        for (int i = 0; i < count; i++)
        {
            if (vehicleTransforms[i] != null)
                vehicleTransforms[i].localPosition = target[i];
        }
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

        VehicleChanged?.Invoke(vehicles[currentVehicleIndex].vehicleName);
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
            if (result.gameObject.GetComponentInParent<Selectable>() != null)
                return true;
        }

        return false;
    }
}