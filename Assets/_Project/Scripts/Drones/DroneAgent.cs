using System;
using UnityEngine;

namespace DroneMissions.Drones
{
    [RequireComponent(typeof(SphereCollider), typeof(Rigidbody))]
    public class DroneAgent : MonoBehaviour
    {
        [Header("Visual & Camera References")]
        [SerializeField] private Transform[] propellers;
        [SerializeField] private Camera droneCamera;
        [SerializeField] private float propellerSpinSpeed = 1500f;

        [Header("Flight Settings")]
        [SerializeField] private float maxSpeed = 12f;
        [SerializeField] private float smoothTime = 0.5f;
        [SerializeField] private float rotationSpeed = 5f;
        [SerializeField] private float minGroundDistance = 4f;

        [Header("Obstacle Avoidance & Separation")]
        [SerializeField] private float separationRadius = 3f;
        [SerializeField] private float obstacleCheckDistance = 6f;
        [SerializeField] private float avoidanceForce = 10f;
        [SerializeField] private LayerMask groundLayer;
        [SerializeField] private LayerMask obstacleLayer;
        [SerializeField] private LayerMask droneLayer;

        public bool IsActive { get; private set; } = true;
        public float CurrentSpeed => currentVelocity.magnitude;
        public RenderTexture CameraFeed { get; private set; }

        public static event Action<DroneAgent> OnDroneDestroyed;

        private Vector3 targetPosition;
        private Vector3 currentVelocity;
        private Vector3 windVelocity;
        private Rigidbody rb;
        private SphereCollider sphereCollider;

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            sphereCollider = GetComponent<SphereCollider>();

            sphereCollider.isTrigger = true;
            rb.useGravity = false;
            rb.isKinematic = true;

            targetPosition = transform.position;
        }

        private void OnDestroy()
        {
            if (CameraFeed != null)
                CameraFeed.Release();
        }

        public void InitializeFeed(int resolution = 256)
        {
            if (droneCamera != null)
            {
                CameraFeed = new RenderTexture(resolution, resolution, 16);
                droneCamera.targetTexture = CameraFeed;
            }
        }

        public void SetTargetPosition(Vector3 newTarget)
        {
            targetPosition = newTarget;
        }

        public void SetWind(Vector3 wind)
        {
            windVelocity = wind;
        }

        private void Update()
        {
            if (!IsActive) return;

            SpinPropellers();
            MoveDrone();
        }

        private void SpinPropellers()
        {
            if (propellers == null) return;

            foreach (Transform prop in propellers)
            {
                if (prop != null)
                    prop.Rotate(Vector3.up, propellerSpinSpeed * Time.deltaTime, Space.Self);
            }
        }

        private void MoveDrone()
        {
            Vector3 adjustedTarget = EnforceMinimumGroundHeight(targetPosition);

            Vector3 avoidanceOffset = CalculateSeparation() + CalculateObstacleAvoidance();
            Vector3 finalDestination = adjustedTarget + avoidanceOffset;

            Vector3 nextPos = Vector3.SmoothDamp(
                transform.position,
                finalDestination,
                ref currentVelocity,
                smoothTime,
                maxSpeed
            );

            transform.position = nextPos + (windVelocity * Time.deltaTime);
            transform.position = EnforceMinimumGroundHeight(transform.position);

            if (currentVelocity.sqrMagnitude > 0.1f)
            {
                Quaternion targetRot = Quaternion.LookRotation(currentVelocity.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationSpeed * Time.deltaTime);
            }
        }

        private Vector3 EnforceMinimumGroundHeight(Vector3 pos)
        {
            if (Physics.Raycast(pos + Vector3.up * 50f, Vector3.down, out RaycastHit hit, 100f, groundLayer))
            {
                float minAllowedY = hit.point.y + minGroundDistance;
                if (pos.y < minAllowedY)
                    pos.y = minAllowedY;
            }
            return pos;
        }

        private Vector3 CalculateSeparation()
        {
            Vector3 separation = Vector3.zero;
            Collider[] nearbyDrones = Physics.OverlapSphere(transform.position, separationRadius, droneLayer);

            foreach (Collider col in nearbyDrones)
            {
                if (col.gameObject != gameObject)
                {
                    Vector3 pushDir = transform.position - col.transform.position;
                    float distance = pushDir.magnitude;
                    if (distance > 0.01f)
                        separation += (pushDir.normalized / distance) * avoidanceForce;
                }
            }
            return separation;
        }

        private Vector3 CalculateObstacleAvoidance()
        {
            Vector3 avoidance = Vector3.zero;
            Collider[] obstacles = Physics.OverlapSphere(transform.position, obstacleCheckDistance, obstacleLayer);

            foreach (Collider obs in obstacles)
            {
                Vector3 closestPoint = obs.ClosestPoint(transform.position);
                Vector3 pushDir = transform.position - closestPoint;
                float distance = pushDir.magnitude;

                if (distance > 0.01f)
                    avoidance += (pushDir.normalized / distance) * (avoidanceForce * 1.5f);
            }
            return avoidance;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!IsActive) return;

            if (((1 << collision.gameObject.layer) & (obstacleLayer | groundLayer)) != 0)
                CrashDrone();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!IsActive) return;

            if (((1 << other.gameObject.layer) & obstacleLayer) != 0)
                CrashDrone();
        }

        public void CrashDrone()
        {
            if (!IsActive) return;

            IsActive = false;
            currentVelocity = Vector3.zero;

            sphereCollider.isTrigger = false;
            rb.isKinematic = false;
            rb.useGravity = true;
            rb.AddTorque(UnityEngine.Random.insideUnitSphere * 5f, ForceMode.Impulse);

            OnDroneDestroyed?.Invoke(this);
        }
    }
}