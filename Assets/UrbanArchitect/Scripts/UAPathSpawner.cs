using System.Collections.Generic;
using UnityEngine;

namespace RickysSoftware
{
    public class UAPathSpawner : MonoBehaviour
    {
        public UAPathNetwork network;
        public UAPathType pathType = UAPathType.Vehicle;
        public GameObject[] prefabs;
        [Min(0)] public int count = 25;
        public Vector2 speedRange = new(5f, 12f);
        public bool spawnOnStart = true;
        public Transform spawnedParent;
        [Min(0f)] public float minimumSpawnSpacing = 8f;
        [Min(1)] public int placementAttemptsPerAgent = 20;
        public bool distanceCulling = true;
        public Camera targetCamera;
        [Min(1f)] public float activeRange = 250f;
        [Min(0f)] public float cullingHysteresis = 25f;
        [Min(0.05f)] public float cullingInterval = 0.5f;

        [SerializeField, HideInInspector] private List<GameObject> spawned = new();
        private float nextCullingTime;
        private bool cullingWasEnabled;

        private void OnEnable()
        {
            RecoverSpawnedFollowers();
            nextCullingTime = 0f;
        }

        private void Start()
        {
            if (spawnOnStart)
                Spawn();
        }

        private void Update()
        {
            if (!distanceCulling)
            {
                if (cullingWasEnabled) RefreshActiveRange();
                cullingWasEnabled = false;
                return;
            }

            cullingWasEnabled = true;
            if (Time.unscaledTime < nextCullingTime)
                return;

            nextCullingTime = Time.unscaledTime + cullingInterval;
            RefreshActiveRange();
        }

        public void Spawn()
        {
            Clear();
            if (network == null)
                network = FindFirstObjectByType<UAPathNetwork>();
            if (network == null || prefabs == null || prefabs.Length == 0)
                return;

            List<UAPath> availablePaths = network.GetPaths(pathType);
            if (availablePaths.Count == 0)
                return;

            List<(UAPath path, float distance)> occupiedSlots = new();
            for (int i = 0; i < count; i++)
            {
                GameObject prefab = prefabs[Random.Range(0, prefabs.Length)];
                if (prefab == null) continue;
                UAPath path = null;
                float startDistance = 0f;
                bool foundSlot = false;
                for (int attempt = 0; attempt < placementAttemptsPerAgent; attempt++)
                {
                    UAPath candidatePath = availablePaths[Random.Range(0, availablePaths.Count)];
                    float candidateDistance = Random.Range(0f, network.GetLength(candidatePath));
                    bool occupied = occupiedSlots.Exists(slot => ReferenceEquals(slot.path, candidatePath) &&
                        Mathf.Abs(slot.distance - candidateDistance) < minimumSpawnSpacing);
                    if (occupied) continue;

                    path = candidatePath;
                    startDistance = candidateDistance;
                    foundSlot = true;
                    break;
                }
                if (!foundSlot) continue;

                GameObject instance = Instantiate(prefab, spawnedParent != null ? spawnedParent : transform);
                instance.name = prefab.name + " Path Agent";
                UAPathFollower follower = instance.GetComponent<UAPathFollower>();
                if (follower == null)
                    follower = instance.AddComponent<UAPathFollower>();
                follower.speed = Random.Range(speedRange.x, speedRange.y);
                follower.usePathSpeedLimit = false;
                follower.SetPath(network, path, startDistance);
                spawned.Add(instance);
                occupiedSlots.Add((path, startDistance));
            }
            RefreshActiveRange();
        }

        public void RefreshActiveRange()
        {
            if (spawned == null || spawned.Count == 0)
                RecoverSpawnedFollowers();
            if (!distanceCulling)
            {
                foreach (GameObject instance in spawned)
                {
                    if (instance != null && !instance.activeSelf) instance.SetActive(true);
                }
                return;
            }

            if (targetCamera == null)
                targetCamera = Camera.main;
            if (targetCamera == null)
                targetCamera = FindFirstObjectByType<Camera>();
            if (targetCamera == null)
                return;

            Vector3 cameraPosition = targetCamera.transform.position;
            float activateDistanceSquared = activeRange * activeRange;
            float deactivateRange = activeRange + cullingHysteresis;
            float deactivateDistanceSquared = deactivateRange * deactivateRange;
            foreach (GameObject instance in spawned)
            {
                if (instance == null) continue;

                float distanceSquared = (instance.transform.position - cameraPosition).sqrMagnitude;
                bool shouldBeActive = instance.activeSelf
                    ? distanceSquared <= deactivateDistanceSquared
                    : distanceSquared <= activateDistanceSquared;
                if (instance.activeSelf != shouldBeActive)
                    instance.SetActive(shouldBeActive);
            }
        }

        private void RecoverSpawnedFollowers()
        {
            spawned ??= new List<GameObject>();
            spawned.RemoveAll(instance => instance == null);

            Transform root = spawnedParent != null ? spawnedParent : transform;
            foreach (UAPathFollower follower in root.GetComponentsInChildren<UAPathFollower>(true))
            {
                if (follower == null || (network != null && follower.network != network))
                    continue;
                GameObject instance = follower.gameObject;
                if (!spawned.Contains(instance))
                    spawned.Add(instance);
            }
        }

        public void Clear()
        {
            for (int i = spawned.Count - 1; i >= 0; i--)
            {
                if (spawned[i] != null)
                {
                    if (Application.isPlaying)
                    {
                        spawned[i].SetActive(false);
                        Destroy(spawned[i]);
                    }
                    else
                        DestroyImmediate(spawned[i]);
                }
            }
            spawned.Clear();
        }
    }
}
