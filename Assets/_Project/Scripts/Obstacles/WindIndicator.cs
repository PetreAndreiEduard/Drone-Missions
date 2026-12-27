using UnityEngine;

namespace DroneMissions.Obstacles
{
    public class WindIndicator : MonoBehaviour
    {
        [SerializeField] private Transform arrow;
        [SerializeField, Min(0.1f)] private float baseScale = 3f;
        [SerializeField, Min(0f)] private float scalePerSpeed = 1.5f;
        [SerializeField, Min(0.1f)] private float turnSmoothing = 4f;

        public Vector3 Direction { get; private set; } = Vector3.forward;
        public float Strength { get; private set; }

        private void Update()
        {
            Vector3 wind = WindController.CurrentWind;
            wind.y = 0f;

            Strength = wind.magnitude;
            bool hasWind = Strength > 0.01f;

            if (hasWind)
                Direction = wind.normalized;

            if (arrow == null)
                return;

            if (arrow.gameObject.activeSelf != hasWind)
                arrow.gameObject.SetActive(hasWind);

            if (!hasWind)
                return;

            Quaternion target = Quaternion.LookRotation(Direction, Vector3.up);
            arrow.rotation = Quaternion.Slerp(arrow.rotation, target, turnSmoothing * Time.deltaTime);
            arrow.localScale = Vector3.one * (baseScale + Strength * scalePerSpeed);
        }
    }
}