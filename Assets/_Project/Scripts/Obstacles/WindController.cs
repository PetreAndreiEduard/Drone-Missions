using System.Collections.Generic;
using UnityEngine;
using DroneMissions.Drones;

namespace DroneMissions.Obstacles
{
    public class WindController : MonoBehaviour
    {
        [Header("Wind Settings")]
        [SerializeField] private bool windEnabled = true;
        [SerializeField, Range(0f, 360f)] private float directionAngle = 45f;
        [SerializeField, Min(0f)] private float baseStrength = 2f;
        [SerializeField, Min(0f)] private float gustStrength = 1.5f;
        [SerializeField, Min(0.01f)] private float gustFrequency = 0.2f;
        [SerializeField, Range(0f, 90f)] private float maxDirectionSwing = 30f;

        [Header("Drone Lookup")]
        [SerializeField, Min(0.1f)] private float refreshInterval = 1f;

        private readonly List<DroneAgent> drones = new List<DroneAgent>();
        private float refreshTimer;
        private float noiseOffset;

        public static Vector3 CurrentWind { get; private set; }

        public bool WindEnabled
        {
            get => windEnabled;
            set => windEnabled = value;
        }

        private void Awake()
        {
            noiseOffset = Random.value * 1000f;
        }

        private void OnEnable()
        {
            RefreshDrones();
        }

        private void OnDisable()
        {
            CurrentWind = Vector3.zero;
            ApplyWind(Vector3.zero);
        }

        public void SetWind(float angle, float strength)
        {
            directionAngle = Mathf.Repeat(angle, 360f);
            baseStrength = Mathf.Max(0f, strength);
        }

        private void Update()
        {
            refreshTimer -= Time.deltaTime;
            if (refreshTimer <= 0f)
            {
                refreshTimer = refreshInterval;
                RefreshDrones();
            }

            CurrentWind = windEnabled ? ComputeWind() : Vector3.zero;
            ApplyWind(CurrentWind);
        }

        private Vector3 ComputeWind()
        {
            float time = Time.time * gustFrequency;
            float strengthNoise = Mathf.PerlinNoise(time, noiseOffset) * 2f - 1f;
            float swingNoise = Mathf.PerlinNoise(time, noiseOffset + 100f) * 2f - 1f;

            float strength = Mathf.Max(0f, baseStrength + strengthNoise * gustStrength);
            float angle = directionAngle + swingNoise * maxDirectionSwing;

            return Quaternion.Euler(0f, angle, 0f) * Vector3.forward * strength;
        }

        private void RefreshDrones()
        {
            drones.Clear();
            drones.AddRange(FindObjectsByType<DroneAgent>(FindObjectsSortMode.None));
        }

        private void ApplyWind(Vector3 wind)
        {
            for (int i = 0; i < drones.Count; i++)
            {
                if (drones[i] != null)
                    drones[i].SetWind(wind);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 direction = Quaternion.Euler(0f, directionAngle, 0f) * Vector3.forward;
            Vector3 start = transform.position;
            Vector3 end = start + direction * Mathf.Max(1f, baseStrength) * 3f;

            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(start, end);
            Gizmos.DrawSphere(end, 0.4f);
        }
    }
}