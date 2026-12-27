using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace DroneMissions.Core
{
    public class MissionCameraController : MonoBehaviour
    {
        [Header("Terrain Bounds")]
        [SerializeField] private Terrain terrain;
        [SerializeField, Min(0f)] private float boundsMargin = 10f;
        [SerializeField, Min(0f)] private float groundClearance = 3f;

        [Header("Start View")]
        [SerializeField] private Vector3 initialFocus = Vector3.zero;
        [SerializeField, Min(1f)] private float initialDistance = 90f;
        [SerializeField, Range(0f, 360f)] private float initialYaw = 0f;
        [SerializeField, Range(10f, 89f)] private float initialPitch = 55f;

        [Header("Controls")]
        [SerializeField, Min(0.01f)] private float keyboardPanFactor = 0.6f;
        [SerializeField, Min(0.0001f)] private float dragPanFactor = 0.0018f;
        [SerializeField, Min(0.01f)] private float rotateSpeed = 0.25f;
        [SerializeField, Range(0.01f, 0.5f)] private float zoomStep = 0.12f;
        [SerializeField, Min(0.1f)] private float smoothing = 12f;

        [Header("Limits")]
        [SerializeField, Min(1f)] private float minDistance = 10f;
        [SerializeField, Min(1f)] private float maxDistance = 220f;
        [SerializeField, Range(10f, 89f)] private float minPitch = 20f;
        [SerializeField, Range(10f, 89f)] private float maxPitch = 88f;

        private Vector3 focus;
        private float distance;
        private float yaw;
        private float pitch;

        private Vector3 currentFocus;
        private float currentDistance;
        private float currentYaw;
        private float currentPitch;

        private void Awake()
        {
            if (terrain == null)
                terrain = Terrain.activeTerrain;
        }

        private void Start()
        {
            ResetView();
        }

        public void ResetView()
        {
            focus = initialFocus;
            distance = initialDistance;
            yaw = initialYaw;
            pitch = initialPitch;
            ClampTargets();

            currentFocus = focus;
            currentDistance = distance;
            currentYaw = yaw;
            currentPitch = pitch;
            ApplyPose();
        }

        public void FocusOn(Vector3 point)
        {
            focus = point;
            ClampTargets();
        }

        private void LateUpdate()
        {
            float deltaTime = Time.unscaledDeltaTime;

            Quaternion flatRotation = Quaternion.Euler(0f, yaw, 0f);
            Vector3 forward = flatRotation * Vector3.forward;
            Vector3 right = flatRotation * Vector3.right;

            Vector2 move = ReadMoveAxis();
            focus += (forward * move.y + right * move.x) * keyboardPanFactor * distance * deltaTime;

            if (!IsPointerOverUi())
            {
                Vector2 mouseDelta = ReadMouseDelta();

                if (IsRotateHeld())
                {
                    yaw += mouseDelta.x * rotateSpeed;
                    pitch = Mathf.Clamp(pitch - mouseDelta.y * rotateSpeed, minPitch, maxPitch);
                }

                if (IsPanHeld())
                    focus -= (right * mouseDelta.x + forward * mouseDelta.y) * dragPanFactor * distance;

                float scroll = ReadScroll();
                if (scroll != 0f)
                    distance = Mathf.Clamp(distance * (1f - scroll * zoomStep), minDistance, maxDistance);
            }

            ClampTargets();

            float blend = 1f - Mathf.Exp(-smoothing * deltaTime);
            currentFocus = Vector3.Lerp(currentFocus, focus, blend);
            currentDistance = Mathf.Lerp(currentDistance, distance, blend);
            currentYaw = Mathf.LerpAngle(currentYaw, yaw, blend);
            currentPitch = Mathf.Lerp(currentPitch, pitch, blend);

            ApplyPose();
        }

        private void ClampTargets()
        {
            distance = Mathf.Clamp(distance, minDistance, maxDistance);
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);

            if (terrain == null || terrain.terrainData == null)
                return;

            Vector3 origin = terrain.transform.position;
            Vector3 size = terrain.terrainData.size;

            focus.x = Mathf.Clamp(focus.x, origin.x + boundsMargin, origin.x + size.x - boundsMargin);
            focus.z = Mathf.Clamp(focus.z, origin.z + boundsMargin, origin.z + size.z - boundsMargin);
            focus.y = origin.y + terrain.SampleHeight(focus);
        }

        private void ApplyPose()
        {
            Quaternion rotation = Quaternion.Euler(currentPitch, currentYaw, 0f);
            Vector3 position = currentFocus - rotation * Vector3.forward * currentDistance;

            if (terrain != null)
            {
                float groundY = terrain.transform.position.y + terrain.SampleHeight(position);
                position.y = Mathf.Max(position.y, groundY + groundClearance);
            }

            transform.SetPositionAndRotation(position, rotation);
        }

        private static bool IsPointerOverUi()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }

        private static Vector2 ReadMoveAxis()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
                return Vector2.zero;

            float x = 0f;
            float y = 0f;

            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) x += 1f;
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) x -= 1f;
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) y += 1f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) y -= 1f;

            return new Vector2(x, y);
#else
            return new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
#endif
        }

        private static Vector2 ReadMouseDelta()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
#else
            return new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 10f;
#endif
        }

        private static float ReadScroll()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current == null)
                return 0f;

            float value = Mouse.current.scroll.ReadValue().y;
#else
            float value = Input.mouseScrollDelta.y;
#endif
            return Mathf.Approximately(value, 0f) ? 0f : Mathf.Sign(value);
        }

        private static bool IsRotateHeld()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null && Mouse.current.rightButton.isPressed;
#else
            return Input.GetMouseButton(1);
#endif
        }

        private static bool IsPanHeld()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null && Mouse.current.middleButton.isPressed;
#else
            return Input.GetMouseButton(2);
#endif
        }
    }
}