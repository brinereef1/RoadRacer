using System.Collections;
using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(-200)]
public class VehicleSceneSetup : MonoBehaviour
{
    [Header("Vehicle Parent")]
    [SerializeField] private string vehicleParentObjectName = "VehicleRoot";

    [SerializeField] private string fallbackVehicleName;

    [Min(0f)] [SerializeField] private float startupFadeSeconds = 0.45f;
    private Transform selectedChild;
    private CarController car;
    private CanvasGroup curtain;
    private float previousTimeScale;
    private bool holdingStartupPause;

    [Header("Close-Pass Sensors")]
    [SerializeField] private string lowScoreTag = "LowScore";

    [SerializeField] private string highScoreTag = "HighScore";

    [SerializeField] private bool enableSensorColliders = true;

    private void Awake()
    {
        if (FindAnyObjectByType<MainMenuUIManager>() != null) return;

        string selectedVehicle = MainMenuUIManager.SelectedVehicleName;

        if (string.IsNullOrWhiteSpace(selectedVehicle))
        {
            selectedVehicle = string.IsNullOrWhiteSpace(fallbackVehicleName) ? "AutoPurple" : fallbackVehicleName;
        }

        GameObject vehicleParent = FindSceneObjectIncludingInactive(vehicleParentObjectName);

        if (vehicleParent == null)
        {
            Debug.LogError($"Vehicle parent '{vehicleParentObjectName}' not found!", this);
            return;
        }

        selectedChild = vehicleParent.transform.Find(selectedVehicle);
        if (selectedChild == null)
        {
            Debug.LogError(
                $"Vehicle '{selectedVehicle}' was not found under '{vehicleParentObjectName}'!", this);
            return;
        }

        previousTimeScale = Time.timeScale;
        holdingStartupPause = true;
        Time.timeScale = 0f;
        if (startupFadeSeconds > 0f) CreateCurtain();

        vehicleParent.SetActive(true);
        foreach (Transform child in vehicleParent.transform)
        {
            bool isSelectedVehicle = child == selectedChild;
            bool isDirectSensor = IsScoreSensor(child.gameObject);
            bool isSensorOnlyGroup = !isSelectedVehicle && ContainsSensorWithoutVehicleRenderers(child);

            child.gameObject.SetActive(isSelectedVehicle || isDirectSensor || isSensorOnlyGroup);
        }

        EnableSceneScoreSensors(vehicleParent.transform, selectedChild);

        car = FindAnyObjectByType<CarController>();
        if (car != null)
            car.PrepareSteeringHandle(selectedChild);
        else
            Debug.LogWarning("VehicleSceneSetup: no CarController was found to bind the selected vehicle.", this);

    }

    private IEnumerator Start()
    {
        if (!holdingStartupPause) yield break;
        if (car != null) car.BindVehicle(selectedChild);

        float elapsed = 0f;
        while (curtain != null && elapsed < startupFadeSeconds)
        {
            curtain.alpha = 1f - Mathf.SmoothStep(0f, 1f, elapsed / startupFadeSeconds);
            yield return null;
            elapsed += Time.unscaledDeltaTime;
        }
        EndStartupPause();
    }

    private void CreateCurtain()
    {
        var overlay = new GameObject("Vehicle Startup Fade", typeof(Canvas), typeof(CanvasGroup), typeof(GraphicRaycaster));
        overlay.transform.SetParent(transform, false);
        Canvas canvas = overlay.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MaxValue;
        curtain = overlay.GetComponent<CanvasGroup>();

        var background = new GameObject("Black", typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)background.transform;
        rect.SetParent(overlay.transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        background.GetComponent<Image>().color = Color.black;
    }

    private void OnDisable() => EndStartupPause();

    private void EndStartupPause()
    {
        if (!holdingStartupPause) return;
        holdingStartupPause = false;
        Time.timeScale = previousTimeScale;
        if (curtain != null) Destroy(curtain.gameObject);
        curtain = null;
    }

    private void EnableSceneScoreSensors(
        Transform vehicleRoot,
        Transform selectedVehicle)
    {
        GameObject[] sceneObjects = Resources.FindObjectsOfTypeAll<GameObject>();

        foreach (GameObject obj in sceneObjects)
        {
            if (obj == null || !obj.scene.IsValid() || obj.scene != gameObject.scene)
                continue;

            bool isLow = HasTag(obj, lowScoreTag);
            bool isHigh = HasTag(obj, highScoreTag);
            if (!isLow && !isHigh)
                continue;

            Transform branch = GetDirectBranchUnder(obj.transform, vehicleRoot);

            if (branch != null && branch != selectedVehicle && !IsScoreSensor(branch.gameObject) &&
                !ContainsSensorWithoutVehicleRenderers(branch))
            {
                continue;
            }

            obj.SetActive(true);

            if (enableSensorColliders)
            {
                Collider[] colliders = obj.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < colliders.Length; i++)
                {
                    if (colliders[i] != null)
                        colliders[i].enabled = true;
                }
            }

            if (obj.GetComponent<Collider>() == null && obj.GetComponentInChildren<Collider>(true) == null)
            {
                Debug.LogWarning(
                    $"VehicleSceneSetup: '{obj.name}' has tag '{obj.tag}' but no Collider component was found on it or its children.", obj);
            }
        }
    }

    private bool IsScoreSensor(GameObject obj)
    {
        return obj != null && (HasTag(obj, lowScoreTag) || HasTag(obj, highScoreTag));
    }

    private static bool HasTag(GameObject obj, string tagName)
    {
        return obj != null && !string.IsNullOrEmpty(tagName) && obj.tag == tagName;
    }

    private static Transform GetDirectBranchUnder(Transform item, Transform root)
    {
        if (item == null || root == null || item == root)
            return null;

        Transform current = item;
        while (current.parent != null && current.parent != root)
            current = current.parent;

        return current.parent == root ? current : null;
    }

    private bool ContainsSensorWithoutVehicleRenderers(Transform branch)
    {
        if (branch == null)
            return false;

        bool hasSensor = false;
        Transform[] descendants = branch.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < descendants.Length; i++)
        {
            if (IsScoreSensor(descendants[i].gameObject))
            {
                hasSensor = true;
                break;
            }
        }

        if (!hasSensor)
            return false;

        return branch.GetComponentInChildren<Renderer>(true) == null;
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
}
