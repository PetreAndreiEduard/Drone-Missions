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

        [Header("Camera Feed")]
        [SerializeField, Min(1)] private int feedFrameInterval = 3;

        [Header("Flight Settings")]
        [SerializeField] private float maxSpeed = 12f;
        [SerializeField] private float smoothTime = 0.5f;
        [SerializeField] private float rotationSpeed = 5f;
        [SerializeField] private float minGroundDistance = 4f;

        [Header("Terrain Look Ahead")]
        [SerializeField, Min(0f)] private float groundLookAhead = 12f;
        [SerializeField, Min(1)] private int groundSamples = 4;

        [Header("Obstacle Steering")]
        [SerializeField, Min(1f)] private float obstacleLookAhead = 18f;
        [SerializeField, Min(0.1f)] private float obstacleProbeRadius = 1.8f;
        [SerializeField, Range(0.1f, 1f)] private float avoidanceSlowdown = 0.5f;

        [Header("Obstacle Avoidance & Separation")]
        [SerializeField] private float separationRadius = 3f;
        [SerializeField] private float obstacleCheckDistance = 6f;
        [SerializeField] private float avoidanceForce = 10f;
        [SerializeField] private LayerMask groundLayer;
        [SerializeField] private LayerMask obstacleLayer;
        [SerializeField] private LayerMask droneLayer;

        public bool IsActive { get; private set; } = true;
        public float CurrentSpeed => IsActive ? measuredSpeed : 0f;
        public RenderTexture CameraFeed { get; private set; }

        public static event Action<DroneAgent> OnDroneDestroyed;

        private Vector3 targetPosition;
        private Vector3 currentVelocity;
        private Vector3 windVelocity;
        private float measuredSpeed;
        private float avoidSide;
        private int feedFrameOffset;
        private Rigidbody rb;
        private SphereCollider sphereCollider;

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            sphereCollider = GetComponent<SphereCollider>();

            sphereCollider.isTrigger = true;
            rb.useGravity = false;
            rb.isKinematic = true;

            if (droneCamera != null)
                droneCamera.enabled = false;

            targetPosition = transform.position;
        }

        private void OnDestroy()
        {
            if (CameraFeed != null)
                CameraFeed.Release();
        }

        public void InitializeFeed(int resolution = 256)
        {
            if (droneCamera == null) return;

            CameraFeed = new RenderTexture(resolution, resolution, 16);
            droneCamera.targetTexture = CameraFeed;
            droneCamera.enabled = true;
            feedFrameOffset = UnityEngine.Random.Range(0, feedFrameInterval);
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

            UpdateFeedRendering();
            SpinPropellers();
            MoveDrone();
        }

        private void UpdateFeedRendering()
        {
            if (droneCamera == null || CameraFeed == null) return;

            droneCamera.enabled = (Time.frameCount + feedFrameOffset) % feedFrameInterval == 0;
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
            Vector3 previousPosition = transform.position;

            Vector3 adjustedTarget = EnforceMinimumGroundHeight(targetPosition);

            if (TryGetLookAheadGroundHeight(out float aheadGroundHeight))
                adjustedTarget.y = Mathf.Max(adjustedTarget.y, aheadGroundHeight + minGroundDistance);

            Vector3 avoidanceOffset = CalculateSeparation() + CalculateObstacleAvoidance();
            Vector3 finalDestination = adjustedTarget + avoidanceOffset;

            finalDestination = ApplyObstacleSteering(finalDestination, out float urgency);
            float speedLimit = Mathf.Lerp(maxSpeed, maxSpeed * avoidanceSlowdown, urgency);

            Vector3 nextPos = Vector3.SmoothDamp(
                transform.position,
                finalDestination,
                ref currentVelocity,
                smoothTime,
                speedLimit
            );

            transform.position = nextPos + (windVelocity * Time.deltaTime);
            transform.position = EnforceMinimumGroundHeight(transform.position);

            if (Time.deltaTime > 0f)
            {
                float rawSpeed = (transform.position - previousPosition).magnitude / Time.deltaTime;
                measuredSpeed = Mathf.Lerp(measuredSpeed, rawSpeed, 8f * Time.deltaTime);
            }

            if (currentVelocity.sqrMagnitude > 0.1f)
            {
                Quaternion targetRot = Quaternion.LookRotation(currentVelocity.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationSpeed * Time.deltaTime);
            }
        }

        private Vector3 ApplyObstacleSteering(Vector3 destination, out float urgency)
        {
            urgency = 0f;

            Vector3 toDestination = destination - transform.position;
            if (toDestination.sqrMagnitude < 0.01f)
                return destination;

            Vector3 desiredDirection = toDestination.normalized;

            bool blocked = Physics.SphereCast(
                transform.position,
                obstacleProbeRadius,
                desiredDirection,
                out RaycastHit hit,
                obstacleLookAhead,
                obstacleLayer,
                QueryTriggerInteraction.Collide
            );

            if (!blocked)
            {
                avoidSide = 0f;
                return destination;
            }

            Vector3 flatNormal = Vector3.ProjectOnPlane(hit.normal, Vector3.up);
            Vector3 slideDirection;

            if (flatNormal.sqrMagnitude < 0.01f)
            {
                slideDirection = Vector3.up;
            }
            else
            {
                flatNormal.Normalize();
                Vector3 tangent = Vector3.Cross(Vector3.up, flatNormal);

                if (avoidSide == 0f)
                    avoidSide = Vector3.Dot(tangent, desiredDirection) >= 0f ? 1f : -1f;

                slideDirection = (tangent * avoidSide + flatNormal * 0.35f).normalized;
            }

            urgency = Mathf.Clamp01((1f - hit.distance / obstacleLookAhead) * 1.5f);

            Vector3 blendedDirection = Vector3.Slerp(desiredDirection, slideDirection, urgency);
            float distance = Mathf.Max(toDestination.magnitude, obstacleLookAhead * 0.5f);

            return transform.position + blendedDirection * distance;
        }

        private bool TryGetLookAheadGroundHeight(out float height)
        {
            Vector3 heading = currentVelocity.sqrMagnitude > 0.25f
                ? currentVelocity
                : targetPosition - transform.position;

            heading = Vector3.ProjectOnPlane(heading, Vector3.up);
            if (heading.sqrMagnitude > 0.0001f)
                heading.Normalize();

            height = float.MinValue;
            bool found = false;

            for (int i = 0; i <= groundSamples; i++)
            {
                float distance = groundLookAhead * i / groundSamples;
                Vector3 samplePoint = transform.position + heading * distance;

                if (Physics.Raycast(samplePoint + Vector3.up * 100f, Vector3.down, out RaycastHit hit, 300f, groundLayer))
                {
                    height = Mathf.Max(height, hit.point.y);
                    found = true;
                }
            }
            return found;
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

            if (droneCamera != null)
                droneCamera.enabled = false;

            sphereCollider.isTrigger = false;
            rb.isKinematic = false;
            rb.useGravity = true;
            rb.AddTorque(UnityEngine.Random.insideUnitSphere * 5f, ForceMode.Impulse);

            OnDroneDestroyed?.Invoke(this);
        }
    }
}