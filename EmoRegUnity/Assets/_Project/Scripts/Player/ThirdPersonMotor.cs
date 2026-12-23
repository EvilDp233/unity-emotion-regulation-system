using UnityEngine;
using UnityEngine.InputSystem;

namespace EmoReg
{
    /// <summary>
    /// Clean third-person CharacterController motor with coyote-time jump.
    /// Never locks or hides the mouse cursor so UI and Esc exit remain reliable.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class ThirdPersonMotor : MonoBehaviour
    {
        public float walkSpeed = 3.2f;
        public float sprintSpeed = 5.4f;
        public float jumpHeight = 1.15f;
        public float gravity = -20f;
        public bool InputBlocked { get; set; }

        private CharacterController controller;
        private OrbitCameraController orbitCamera;
        private float verticalVelocity = -2f;
        private float coyoteTimer;
        private float jumpBufferTimer;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
        }

        public void BindCamera(OrbitCameraController cameraController)
        {
            orbitCamera = cameraController;
        }

        private void Update()
        {
            if (controller == null || !controller.enabled) return;

            Vector2 moveInput = Vector2.zero;
            bool sprint = false;
            bool jumpPressed = false;

            Keyboard kb = Keyboard.current;
            if (!InputBlocked && kb != null)
            {
                float x = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
                float y = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);
                moveInput = new Vector2(x, y);
                sprint = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                jumpPressed = kb.spaceKey.wasPressedThisFrame;
            }

            TickMovement(Time.deltaTime, moveInput, sprint, jumpPressed);
        }

        public void TickMovement(float delta, Vector2 input, bool sprint, bool jumpPressed)
        {
            if (controller == null || !controller.enabled || delta <= 0f) return;

            bool grounded = controller.isGrounded && verticalVelocity <= 0f;
            if (grounded)
            {
                verticalVelocity = -2f;
                coyoteTimer = 0.12f;
            }
            else
            {
                coyoteTimer = Mathf.Max(0f, coyoteTimer - delta);
            }

            if (jumpPressed && !InputBlocked) jumpBufferTimer = 0.12f;
            else jumpBufferTimer = Mathf.Max(0f, jumpBufferTimer - delta);

            if (jumpBufferTimer > 0f && coyoteTimer > 0f)
            {
                verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
                jumpBufferTimer = 0f;
                coyoteTimer = 0f;
            }

            float yaw = orbitCamera != null ? orbitCamera.Yaw : transform.eulerAngles.y;
            Vector3 moveDir = InputBlocked
                ? Vector3.zero
                : Quaternion.Euler(0f, yaw, 0f) * new Vector3(input.x, 0f, input.y).normalized;

            float speed = sprint ? sprintSpeed : walkSpeed;
            verticalVelocity = Mathf.Max(-30f, verticalVelocity + gravity * delta);
            CollisionFlags flags = controller.Move((moveDir * speed + Vector3.up * verticalVelocity) * delta);

            if ((flags & CollisionFlags.Above) != 0 && verticalVelocity > 0f) verticalVelocity = 0f;
            if ((flags & CollisionFlags.Below) != 0 && verticalVelocity <= 0f) verticalVelocity = -2f;

            if (moveDir.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.Slerp(
                    transform.rotation,
                    Quaternion.LookRotation(moveDir),
                    Mathf.Clamp01(delta * 9f));
            }
        }
    }
}
