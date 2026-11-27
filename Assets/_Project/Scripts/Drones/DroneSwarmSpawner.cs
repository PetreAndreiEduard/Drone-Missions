using System;
using System.Collections.Generic;
using UnityEngine;

namespace DroneMissions.Drones
{
    public class DroneSwarmSpawner : MonoBehaviour
    {
        [Header("Spawn Settings")]
        [SerializeField] private DroneAgent dronePrefab;
        [SerializeField] private Transform dronesParent;
        [SerializeField, Min(1)] private int droneCount = 16;
        [SerializeField, Min(1)] private int columns = 4;
        [SerializeField, Min(1f)] private float spacing = 6f;
        [SerializeField, Min(0f)] private float heightAboveGround = 10f;
        [SerializeField] private LayerMask groundLayer;
        [SerializeField] private bool spawnOnStart = true;

        [Header("Camera Feed")]
        [SerializeField, Min(16)] private int feedResolution = 256;

        private readonly List<DroneAgent> drones = new List<DroneAgent>();

        public IReadOnlyList<DroneAgent> Drones => drones;

        public int ActiveCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < drones.Count; i++)
                {
                    if (drones[i] != null && drones[i].IsActive)
                        count++;
                }
                return count;
            }
        }

        public event Action<IReadOnlyList<DroneAgent>> OnSwarmSpawned;

        private void Start()
        {
            if (spawnOnStart)
                SpawnSwarm();
        }

        public void SpawnSwarm()
        {
            ClearSwarm();

            if (dronePrefab == null)
                return;

            int droneLayerIndex = LayerMask.NameToLayer("Drone");

            for (int i = 0; i < droneCount; i++)
            {
                Vector3 position = SnapAboveGround(GetSlotPosition(i));

                DroneAgent drone = Instantiate(dronePrefab, position, transform.rotation, dronesParent);
                drone.name = $"Drone_{i + 1:00}";

                if (droneLayerIndex >= 0)
                    SetLayerRecursively(drone.gameObject, droneLayerIndex);

                drone.InitializeFeed(feedResolution);
                drones.Add(drone);
            }

            OnSwarmSpawned?.Invoke(drones);
        }

        public void ClearSwarm()
        {
            for (int i = 0; i < drones.Count; i++)
            {
                if (drones[i] != null)
                    Destroy(drones[i].gameObject);
            }
            drones.Clear();
        }

        private Vector3 GetSlotPosition(int index)
        {
            int rows = Mathf.CeilToInt(droneCount / (float)columns);
            float width = (columns - 1) * spacing;
            float depth = (rows - 1) * spacing;

            int column = index % columns;
            int row = index / columns;

            Vector3 localOffset = new Vector3(column * spacing - width * 0.5f, 0f, row * spacing - depth * 0.5f);
            return transform.TransformPoint(localOffset);
        }

        private Vector3 SnapAboveGround(Vector3 position)
        {
            Vector3 origin = new Vector3(position.x, position.y + 500f, position.z);

            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 1000f, groundLayer))
                position.y = hit.point.y + heightAboveGround;

            return position;
        }

        private static void SetLayerRecursively(GameObject root, int layer)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                child.gameObject.layer = layer;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.green;
            for (int i = 0; i < droneCount; i++)
                Gizmos.DrawWireSphere(GetSlotPosition(i), 0.5f);
        }
    }
}