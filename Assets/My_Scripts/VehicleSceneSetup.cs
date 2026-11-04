using UnityEngine;

[DefaultExecutionOrder(-200)]
public class VehicleSceneSetup : MonoBehaviour
{
    [Header("Vehicle Parent")]
    [SerializeField] private string vehicleParentObjectName = "VehicleRoot";

    [Tooltip("Optional vehicle name for testing this scene directly.")]
    [SerializeField] private string fallbackVehicleName;

    private void Start()
    {
        string selectedVehicle = MainMenuUIManager.SelectedVehicleName;

        if (string.IsNullOrWhiteSpace(selectedVehicle))
        {
            selectedVehicle = fallbackVehicleName;

            if (string.IsNullOrWhiteSpace(selectedVehicle))
                return;
        }

        GameObject vehicleParent = FindSceneObjectIncludingInactive(
            vehicleParentObjectName
        );

        if (vehicleParent == null)
        {
            Debug.LogError(
                $"Vehicle parent '{vehicleParentObjectName}' not found!"
            );
            return;
        }

        vehicleParent.SetActive(true);

        Transform selectedChild = vehicleParent.transform.Find(selectedVehicle);

        if (selectedChild == null)
        {
            Debug.LogError(
                $"Vehicle '{selectedVehicle}' was not found under " +
                $"'{vehicleParentObjectName}'!"
            );
            return;
        }

        foreach (Transform child in vehicleParent.transform)
        {
            child.gameObject.SetActive(child == selectedChild);
        }

        CarController car = FindAnyObjectByType<CarController>();
        if (car != null) car.BindVehicle(selectedChild);
        
        Debug.Log($"Activated gameplay vehicle: {selectedVehicle}");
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