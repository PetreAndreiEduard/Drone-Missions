using UnityEngine;

namespace DroneMissions.Obstacles
{
    [RequireComponent(typeof(Rigidbody), typeof(Collider))]
    public class BirdBehavior : MonoBehaviour
    {
        [Header("Roaming")]
        [SerializeField, Min(1f)] private float roamRadius = 40f;
        [SerializeField, Min(0f)] private float verticalRange = 8f;
        [SerializeField, Min(0.5f)] private float arrivalDistance = 2f;

        [Header("Movement")]
        [SerializeField, Min(0.1f)] private float minSpeed = 6f;
        [SerializeField, Min(0.1f)] private float maxSpeed = 10f;
        [SerializeField, Min(0.1f)] private float turnSpeed = 2f;

        [Header("Wings")]
        [SerializeField] private Transform leftWing;
        [SerializeField] private Transform rightWing;
        [SerializeField] private float flapSpeed = 12f;
        [SerializeField] private float flapAngle = 35f;

        private Rigidbody rb;
        private Vector3 home;
        private Vector3 target;
        private float speed;
        private float flapPhase;
        private Quaternion leftWingRest = Quaternion.identity;
        private Quaternion rightWingRest = Quaternion.identity;

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            int obstacleLayer = LayerMask.NameToLayer("Obstacle");
            if (obstacleLayer >= 0)
                gameObject.layer = obstacleLayer;

            if (leftWing != null)
                leftWingRest = leftWing.localRotation;
            if (rightWing != null)
                rightWingRest = rightWing.localRotation;

            home = transform.position;
            flapPhase = Random.value * Mathf.PI * 2f;
            PickTarget();
        }

        private void PickTarget()
        {
            Vector2 circle = Random.insideUnitCircle * roamRadius;
            float height = Random.Range(-verticalRange, verticalRange);

            target = home + new Vector3(circle.x, height, circle.y);
            speed = Random.Range(minSpeed, maxSpeed);
        }

        private void FixedUpdate()
        {
            Vector3 toTarget = target - rb.position;

            if (toTarget.sqrMagnitude <= arrivalDistance * arrivalDistance)
            {
                PickTarget();
                return;
            }

            Quaternion desired = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
            Quaternion newRotation = Quaternion.Slerp(rb.rotation, desired, turnSpeed * Time.fixedDeltaTime);

            rb.MoveRotation(newRotation);
            rb.MovePosition(rb.position + newRotation * Vector3.forward * speed * Time.fixedDeltaTime);
        }

        private void Update()
        {
            AnimateWings();
        }

        private void AnimateWings()
        {
            flapPhase += flapSpeed * Time.deltaTime;
            float angle = Mathf.Sin(flapPhase) * flapAngle;

            if (leftWing != null)
                leftWing.localRotation = leftWingRest * Quaternion.Euler(0f, 0f, angle);
            if (rightWing != null)
                rightWing.localRotation = rightWingRest * Quaternion.Euler(0f, 0f, -angle);
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 center = Application.isPlaying ? home : transform.position;

            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(center, roamRadius);
        }
    }
}