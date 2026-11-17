using UnityEngine;

[DefaultExecutionOrder(-200)]
public class VehicleSceneSetup : MonoBehaviour
{
    [Header("Vehicle Parent")]
    [SerializeField] private string vehicleParentObjectName = "VehicleRoot";

    [Tooltip("Optional vehicle name for testing this scene directly.")]
    [SerializeField] private string fallbackVehicleName;

    [Header("Close-Pass Sensors")]
    [Tooltip("Tag on the child collider used for the lower-value close pass.")]
    [SerializeField] private string lowScoreTag = "LowScore";

    [Tooltip("Tag on the child collider used for the higher-value close pass.")]
    [SerializeField] private string highScoreTag = "HighScore";

    [Tooltip("Also enable the Collider component(s) on the tagged sensor objects.")]
    [SerializeField] private bool enableSensorColliders = true;

    private void Start()
    {
        string selectedVehicle = MainMenuUIManager.SelectedVehicleName;

        if (string.IsNullOrWhiteSpace(selectedVehicle))
        {
            selectedVehicle = fallbackVehicleName;

            if (string.IsNullOrWhiteSpace(selectedVehicle))
            {
                Debug.LogWarning("VehicleSceneSetup: no selected vehicle or fallback vehicle was provided.", this);
                return;
            }
        }

        GameObject vehicleParent = FindSceneObjectIncludingInactive(vehicleParentObjectName);

        if (vehicleParent == null)
        {
            Debug.LogError($"Vehicle parent '{vehicleParentObjectName}' not found!", this);
            return;
        }

        vehicleParent.SetActive(true);

        Transform selectedChild = vehicleParent.transform.Find(selectedVehicle);
        if (selectedChild == null)
        {
            Debug.LogError(
                $"Vehicle '{selectedVehicle}' was not found under '{vehicleParentObjectName}'!", this);
            return;
        }

        // Keep the selected vehicle active. Also preserve shared sensor objects that are
        // direct children of VehicleRoot instead of treating them as vehicle variants.
        foreach (Transform child in vehicleParent.transform)
        {
            bool isSelectedVehicle = child == selectedChild;
            bool isDirectSensor = IsScoreSensor(child.gameObject);
            bool isSensorOnlyGroup = !isSelectedVehicle && ContainsSensorWithoutVehicleRenderers(child);

            child.gameObject.SetActive(isSelectedVehicle || isDirectSensor || isSensorOnlyGroup);
        }

        // Sensors may be siblings of the vehicle models, descendants of the selected
        // vehicle, or attached elsewhere under the player root. Find them in this scene
        // (including inactive objects), enable their GameObjects, and enable their Collider
        // components. Do not reactivate a sensor hidden inside a non-selected vehicle.
        int lowEnabled = 0;
        int highEnabled = 0;
        EnableSceneScoreSensors(vehicleParent.transform, selectedChild, ref lowEnabled, ref highEnabled);

        CarController car = FindAnyObjectByType<CarController>();
        if (car != null)
            car.BindVehicle(selectedChild);
        else
            Debug.LogWarning("VehicleSceneSetup: no CarController was found to bind the selected vehicle.", this);

        Debug.Log(
            $"VehicleSceneSetup: activated vehicle '{selectedVehicle}'. " +
            $"Enabled {lowEnabled} LowScore sensor(s) and {highEnabled} HighScore sensor(s).", this);
    }

    private void EnableSceneScoreSensors(
        Transform vehicleRoot,
        Transform selectedVehicle,
        ref int lowEnabled,
        ref int highEnabled)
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

            // If the sensor belongs to one of the inactive vehicle variants, leave it
            // disabled. Sensors outside VehicleRoot and sensors on the selected vehicle
            // remain eligible for activation.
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

            if (isLow) lowEnabled++;
            if (isHigh) highEnabled++;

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

    // Returns the first child of VehicleRoot that contains this transform.
    // Returns null when the transform is outside VehicleRoot or is VehicleRoot itself.
    private static Transform GetDirectBranchUnder(Transform item, Transform root)
    {
        if (item == null || root == null || item == root)
            return null;

        Transform current = item;
        while (current.parent != null && current.parent != root)
            current = current.parent;

        return current.parent == root ? current : null;
    }

    // Supports a dedicated empty sensor group under VehicleRoot without keeping other
    // vehicle models active. A vehicle model normally contains one or more Renderers.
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