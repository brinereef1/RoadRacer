
using UnityEngine;

public class EnvironmentSpawner : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GameObject groundPrefab;
    [SerializeField] private Transform target;

    [Header("Ground Settings")]
    [SerializeField] private float groundX = 0f;
    [SerializeField] private float groundY = 2.2f;
    [SerializeField] private float groundLength = 1000f;
    [SerializeField] private float firstGroundZ = 500f;

    private GameObject groundA;
    private GameObject groundB;

    private bool secondGroundSpawned;
    private float nextGroundZ;
    private float nextRecycleTriggerZ;

    private void Start()
    {
        if (groundPrefab == null)
        {
            Debug.LogError("EnvironmentSpawner: Assign a ground prefab!", this);
            enabled = false;
            return;
        }

        if (target == null)
        {
            CarController car = FindAnyObjectByType<CarController>();

            if (car != null)
                target = car.transform;
        }

        if (target == null)
        {
            Debug.LogError("EnvironmentSpawner: No target assigned!", this);
            enabled = false;
            return;
        }

        groundA = Instantiate(
            groundPrefab,
            new Vector3(groundX, groundY, firstGroundZ),
            Quaternion.identity
        );

        nextGroundZ = firstGroundZ + groundLength;
        nextRecycleTriggerZ = firstGroundZ + groundLength * 0.5f;
    }

    private void Update()
    {
        if (target == null)
            return;

        if (!secondGroundSpawned &&
            target.position.z >= firstGroundZ)
        {
            groundB = Instantiate(
                groundPrefab,
                new Vector3(groundX, groundY, nextGroundZ),
                Quaternion.identity
            );

            secondGroundSpawned = true;

            nextGroundZ += groundLength;
        }

        if (!secondGroundSpawned)
            return;

        while (target.position.z >= nextRecycleTriggerZ)
        {
            GameObject oldestGround;

            if (groundA.transform.position.z <
                groundB.transform.position.z)
            {
                oldestGround = groundA;
            }
            else
            {
                oldestGround = groundB;
            }

            oldestGround.transform.position = new Vector3(
                groundX,
                groundY,
                nextGroundZ
            );

            nextGroundZ += groundLength;
            nextRecycleTriggerZ += groundLength;
        }
    }
}
