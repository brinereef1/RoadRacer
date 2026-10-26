using UnityEngine;
using System.Collections.Generic;

public class EnvironmentSpawner : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GameObject groundPrefab;
    [SerializeField] private Transform target;

    [Header("Ground Settings")]
    [SerializeField] private float groundX = 0f;
    [SerializeField] private float groundY = 2.2f;
    [Min(1f)]
    [SerializeField] private float groundLength = 1000f;
    [SerializeField] private float firstGroundZ = 500f;

    [Tooltip("Extra distance the car must travel past a segment's end before it is recycled.")]
    [Min(0f)]
    [SerializeField] private float recycleLag = 120f;

    [Header("Scenery")]
    [Tooltip("Leave empty to auto-find the RoadsideSceneSpawner.")]
    [SerializeField] private RoadsideSceneSpawner scenery;
    private GameObject groundA;
    private GameObject groundB;
    private bool secondGroundSpawned;
    private float groundMinOffsetZ;
    private float groundMaxOffsetZ;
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
            if (car != null) target = car.transform;
        }

        if (target == null)
        {
            Debug.LogError("EnvironmentSpawner: No target assigned!", this);
            enabled = false;
            return;
        }

        if (scenery == null) scenery = FindAnyObjectByType<RoadsideSceneSpawner>();

        groundA = CreateGround(firstGroundZ);
        PopulateScenery(groundA);
        Physics.SyncTransforms();

        nextGroundZ = firstGroundZ + groundLength;

        nextRecycleTriggerZ = firstGroundZ + groundLength * 0.5f + recycleLag;
    }
    
    private void Update()
    {
        if (target == null) return;

        if (!secondGroundSpawned && target.position.z >= firstGroundZ)
        {
            groundB = CreateGround(nextGroundZ);
            PopulateScenery(groundB);
            Physics.SyncTransforms();

            secondGroundSpawned = true;
            nextGroundZ += groundLength;
        }

        if (!secondGroundSpawned) return;

        while (target.position.z >= nextRecycleTriggerZ)
        {
            GameObject oldest =
                groundA.transform.position.z <= groundB.transform.position.z ? groundA : groundB;

            ClearScenery(oldest);

            oldest.transform.position = new Vector3(groundX, groundY, nextGroundZ);
            Physics.SyncTransforms();
            PopulateScenery(oldest);

            nextGroundZ += groundLength;
            nextRecycleTriggerZ += groundLength;
        }
    }

    private GameObject CreateGround(float z)
    {
        return Instantiate(groundPrefab, new Vector3(groundX, groundY, z), Quaternion.identity, transform);
    }

    private void PopulateScenery(GameObject ground)
    {
        if (scenery == null) return;
        scenery.RegisterGround(ground);
        float z = ground.transform.position.z;
        scenery.PopulateSegment(z - groundLength * 0.5f, z + groundLength * 0.5f);
    }

    private void ClearScenery(GameObject ground)
    {
        if (scenery == null) return;
        scenery.ClearSegment(ground.transform.position.z - groundLength * 0.5f);
    }
}