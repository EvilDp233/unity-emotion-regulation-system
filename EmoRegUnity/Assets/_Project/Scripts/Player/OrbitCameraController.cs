using UnityEngine;
using UnityEngine.InputSystem;

namespace EmoReg
{
    /// <summary>
    /// Right-drag third-person orbit camera with clean focus/scenic override support.
    /// Keeps cursor unlocked and visible at all times.
    /// </summary>
    public sealed class OrbitCameraController : MonoBehaviour
    {
        public float distance = 5.2f;
        public float height = 2.5f;
        public float pitch = 14f;
        public float sensitivity = 0.18f;
        public bool InputBlocked { get; set; }
        public float Yaw { get; private set; }

        private Transform target;
        private bool overrideActive;
        private Vector3 overridePos;
        private Quaternion overrideRot;
        private float overrideFov = 54f;
        private float defaultFov = 60f;
        private Camera cam;

        private void Awake()
        {
            cam = GetComponent<Camera>();
            if (cam != null) defaultFov = cam.fieldOfView;
        }

        public void SetTarget(Transform followTarget, float initialYaw = 0f)
        {
            target = followTarget;
            Yaw = initialYaw;
            overrideActive = false;
            SnapToTarget();
        }

        public void SetCameraOverride(Vector3 worldPos, Quaternion worldRot, float fov = 52f)
        {
            overrideActive = true;
            overridePos = worldPos;
            overrideRot = worldRot;
            overrideFov = fov;
        }

        public void ClearCameraOverride()
        {
            overrideActive = false;
            if (cam != null) cam.fieldOfView = defaultFov;
        }

        public void SnapToTarget()
        {
            if (target == null) return;
            Vector3 focus = target.position + Vector3.up * 1.35f;
            Vector3 offset = Quaternion.Euler(pitch, Yaw, 0f) * new Vector3(0f, 0f, -distance) + Vector3.up * (height * 0.35f);
            transform.position = focus + offset;
            transform.LookAt(focus);
        }

        private void LateUpdate()
        {
            if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
            if (!Cursor.visible) Cursor.visible = true;

            if (overrideActive)
            {
                transform.position = Vector3.Lerp(transform.position, overridePos, Mathf.Clamp01(Time.deltaTime * 5f));
                transform.rotation = Quaternion.Slerp(transform.rotation, overrideRot, Mathf.Clamp01(Time.deltaTime * 5f));
                if (cam != null) cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, overrideFov, Mathf.Clamp01(Time.deltaTime * 5f));
                return;
            }

            if (target == null) return;

            Mouse mouse = Mouse.current;
            if (!InputBlocked && mouse != null && mouse.rightButton.isPressed)
            {
                Yaw += mouse.delta.ReadValue().x * sensitivity;
            }

            Vector3 focus = target.position + Vector3.up * 1.35f;
            Vector3 desired = focus + Quaternion.Euler(pitch, Yaw, 0f) * new Vector3(0f, 0f, -distance) + Vector3.up * (height * 0.35f);

            if (Physics.Linecast(focus, desired, out RaycastHit hit) && hit.collider.transform != target && !hit.collider.transform.IsChildOf(target))
            {
                desired = hit.point + hit.normal * 0.35f;
            }

            transform.position = Vector3.Lerp(transform.position, desired, Mathf.Clamp01(Time.deltaTime * 9f));
            transform.LookAt(focus);
            if (cam != null) cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, defaultFov, Mathf.Clamp01(Time.deltaTime * 6f));
        }
    }
}
