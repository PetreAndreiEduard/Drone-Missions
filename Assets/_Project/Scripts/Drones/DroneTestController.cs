using System.Collections.Generic;
using UnityEngine;
using DroneMissions.Obstacles;

namespace DroneMissions.Drones
{
    public class DroneTestController : MonoBehaviour
    {
        [SerializeField] private DroneSwarmSpawner spawner;
        [SerializeField] private Transform targetPoint;
        [SerializeField] private WindController windController;
        [SerializeField] private bool followTarget = true;

        private readonly List<Vector3> offsets = new List<Vector3>();

        private void OnEnable()
        {
            if (spawner != null)
                spawner.OnSwarmSpawned += HandleSwarmSpawned;
        }

        private void OnDisable()
        {
            if (spawner != null)
                spawner.OnSwarmSpawned -= HandleSwarmSpawned;
        }

        private void HandleSwarmSpawned(IReadOnlyList<DroneAgent> drones)
        {
            offsets.Clear();

            Vector3 centroid = Vector3.zero;
            for (int i = 0; i < drones.Count; i++)
                centroid += drones[i].transform.position;
            centroid /= Mathf.Max(1, drones.Count);

            for (int i = 0; i < drones.Count; i++)
            {
                Vector3 offset = drones[i].transform.position - centroid;
                offset.y = 0f;
                offsets.Add(offset);
            }
        }

        private void Update()
        {
            if (!followTarget || targetPoint == null || spawner == null)
                return;

            IReadOnlyList<DroneAgent> drones = spawner.Drones;
            int count = Mathf.Min(drones.Count, offsets.Count);

            for (int i = 0; i < count; i++)
            {
                if (drones[i] != null && drones[i].IsActive)
                    drones[i].SetTargetPosition(targetPoint.position + offsets[i]);
            }
        }

        [ContextMenu("Crash Random Drone")]
        public void CrashRandomDrone()
        {
            if (spawner == null)
                return;

            List<DroneAgent> active = new List<DroneAgent>();
            foreach (DroneAgent drone in spawner.Drones)
            {
                if (drone != null && drone.IsActive)
                    active.Add(drone);
            }

            if (active.Count > 0)
                active[Random.Range(0, active.Count)].CrashDrone();
        }

        [ContextMenu("Toggle Wind")]
        public void ToggleWind()
        {
            if (windController != null)
                windController.WindEnabled = !windController.WindEnabled;
        }

        [ContextMenu("Respawn Swarm")]
        public void RespawnSwarm()
        {
            if (spawner != null)
                spawner.SpawnSwarm();
        }
        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(10f, 10f, 180f, 120f));

            if (GUILayout.Button("Crash Random Drone"))
                CrashRandomDrone();
            if (GUILayout.Button("Toggle Wind"))
                ToggleWind();
            if (GUILayout.Button("Respawn Swarm"))
                RespawnSwarm();

            GUILayout.EndArea();
        }
    }
}