using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace EmoReg
{
    /// <summary>
    /// Full-physics zero-stress third-person CharacterController motor for Sylva Realm open world
    /// while preserving 100% backward compatibility with legacy flat-ground regulation scenes (01-04).
    /// Features smooth acceleration/deceleration inertia, steep-slope (>42 deg) gentle slide-down,
    /// coyote time (0.14s) + jump buffer (0.14s), landing impact events, Dusk Lake shallow wading
    /// with gentle buoyant deep-water pushback (never drowns), and Sylva Glide + updraft lift.
    /// Never locks or hides the mouse cursor.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class ThirdPersonMotor : MonoBehaviour
    {
        [Header("Core Locomotion")]
        public float walkSpeed = 3.2f;
        public float sprintSpeed = 5.4f;
        public float jumpHeight = 1.15f;
        public float gravity = -20f;

        [Header("Inertia & Slope Physics")]
        public float groundAcceleration = 18f;
        public float groundDeceleration = 14f;
        public float airAcceleration = 6.5f;
        public float airDeceleration = 2.0f;
        public float turnSmoothSpeed = 10f;
        public float maxWalkableSlope = 42f;
        public float slopeSlideSpeed = 4.2f;
        public float coyoteTime = 0.14f;
        public float jumpBufferTime = 0.14f;

        [Header("Open-World Water & Sylva Glide")]
        public float waterLevel = 12.6f;
        public bool enableOpenWorldPhysics = true;
        public bool useGlobalWaterLevel = false;
        public float wadingSpeedMultiplier = 0.72f;
        public float shallowWaterMinDepth = 0.05f;
        public float shallowWaterMaxDepth = 0.85f;
        public float deepWaterPushbackDepth = 0.95f;
        public float wadeStepInterval = 0.42f;
        public bool spawnProceduralWadeRipples = true;

        public float glideGravity = -2.8f;
        public float glideSpeed = 6.8f;
        public float lowSkimGlideSpeed = 10.2f;
        public float lowSkimMinHeight = 0.6f;
        public float lowSkimMaxHeight = 3.8f;
        public float glideDiveSpeedBonus = 2.4f;
        public float glideMaxFallSpeed = -2.6f;
        public float lowSkimMaxFallSpeed = -0.85f;
        public float glideAirDrag = 1.8f;
        public float maxUpdraftRiseSpeed = 4.8f;

        [Header("Banking & Dynamic Camera Feedback")]
        public float maxRunBankAngle = 12f;
        public float maxGlideBankAngle = 22f;
        public float sprintFovBoost = 3.5f;
        public float glideFovBoost = 9.0f;
        public float sprintCameraDistanceOffset = 0.55f;
        public float glideCameraDistanceOffset = 1.6f;

        public bool InputBlocked { get; set; }
        public bool GlideEnabled { get; set; } = true;
        public bool IsGrounded { get; private set; }
        public bool IsGliding { get; private set; }
        public bool IsWading { get; private set; }
        public float WaterDepth { get; private set; }
        public float NormalizedSpeed { get; private set; }
        public Vector3 HorizontalVelocity { get; private set; }
        public float CurrentBankAngle { get; private set; }
        public float GroundClearance { get; private set; }
        public bool IsLowSkimming { get; private set; }

        public event Action<float> OnLanded;
        public event Action<Vector3> OnWadeStep;

        private CharacterController controller;
        private OrbitCameraController orbitCamera;

        private Vector3 horizontalVelocity;
        private float verticalVelocity = -2f;
        private float coyoteTimer;
        private float jumpBufferTimer;
        private bool wasGrounded;
        private float preLandingFallSpeed;

        private bool spaceHeldForGlide;
        private bool externalGlideRequested;
        private bool hasGlidedSinceExternalRequest;
        private float pendingUpdraftLift;

        // Petalwake flight, temporary updraft, wind-ring boost & banking state
        private float tempUpdraftTimer;
        private float tempUpdraftDuration;
        private float tempUpdraftSpeed;
        private float windRingBoostTimer;
        private float windRingBoostTargetSpeed;
        private float glideEnergySpeed;
        private float prevFacingYaw;
        private bool hasPrevFacingYaw;
        private float skimRippleTimer = 0.16f;
        private float wakeSampleTimer = 0.12f;

        private Vector3 groundNormal = Vector3.up;
        private float groundSlopeAngle;
        private bool hasValidGroundHit;

        private Vector3 lastSafeShorePosition;
        private bool hasSafeShorePosition;
        private float wadeStepTimer;
        private float wadeDistanceAccum;

        // Lightweight pooled procedural water ripple rings for Dusk Lake wading
        private sealed class WadeRippleInstance
        {
            public GameObject go;
            public Material mat;
            public float age;
            public float duration;
            public float maxScale;
        }

        private Mesh sharedRippleMesh;
        private readonly List<WadeRippleInstance> activeRipples = new List<WadeRippleInstance>(12);

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            lastSafeShorePosition = transform.position;
            hasSafeShorePosition = true;
        }

        public void BindCamera(OrbitCameraController cameraController)
        {
            orbitCamera = cameraController;
        }

        public void SetGlideRequested(bool active)
        {
            externalGlideRequested = active;
            if (!active)
            {
                hasGlidedSinceExternalRequest = false;
                IsGliding = false;
                IsLowSkimming = false;
            }
        }

        public void ApplyUpdraftLift(float liftAcceleration)
        {
            if (liftAcceleration <= 0f) return;
            pendingUpdraftLift = Mathf.Min(24f, Mathf.Max(pendingUpdraftLift, liftAcceleration));
        }

        /// <summary>
        /// Triggers a gentle temporary rising updraft and enables Sylva Glide readiness.
        /// </summary>
        public void TriggerTemporaryUpdraft(float upwardSpeed, float durationSeconds)
        {
            float safeSpeed = Mathf.Clamp(upwardSpeed, 0.5f, 12f);
            float safeDuration = Mathf.Clamp(durationSeconds, 0.05f, 12f);

            tempUpdraftSpeed = Mathf.Max(tempUpdraftSpeed, safeSpeed);
            tempUpdraftDuration = Mathf.Max(tempUpdraftDuration, safeDuration);
            tempUpdraftTimer = Mathf.Max(tempUpdraftTimer, safeDuration);

            GlideEnabled = true;
            externalGlideRequested = true;
            hasGlidedSinceExternalRequest = false;
            coyoteTimer = 0f;

            if (verticalVelocity < safeSpeed * 0.65f)
            {
                verticalVelocity = safeSpeed * 0.65f;
            }
        }

        /// <summary>
        /// Applies a gentle forward and upward glide impulse when soaring through sky wind rings.
        /// </summary>
        public void ApplyWindRingBoost(Vector3 forwardDir, float boostSpeed, float liftSpeed = 2.2f)
        {
            Vector3 flatDir = new Vector3(forwardDir.x, 0f, forwardDir.z);
            if (flatDir.sqrMagnitude < 0.0001f)
            {
                flatDir = new Vector3(transform.forward.x, 0f, transform.forward.z);
            }
            flatDir = flatDir.sqrMagnitude > 0.0001f ? flatDir.normalized : Vector3.forward;

            float safeBoost = Mathf.Clamp(boostSpeed, 1.0f, 18.0f);
            float safeLift = Mathf.Clamp(liftSpeed, 0f, 9.0f);

            float boostedSpeed = Mathf.Min(15.5f, Mathf.Max(horizontalVelocity.magnitude + safeBoost * 0.45f, safeBoost));
            horizontalVelocity = flatDir * boostedSpeed;
            HorizontalVelocity = horizontalVelocity;

            if (safeLift > 0f)
            {
                verticalVelocity = Mathf.Max(verticalVelocity + safeLift * 0.55f, safeLift);
                verticalVelocity = Mathf.Min(verticalVelocity, Mathf.Max(maxUpdraftRiseSpeed + 2.5f, safeLift + 1.5f));
            }

            windRingBoostTimer = Mathf.Max(windRingBoostTimer, 1.35f);
            windRingBoostTargetSpeed = Mathf.Max(windRingBoostTargetSpeed, boostedSpeed);

            GlideEnabled = true;
            if (!IsGrounded || verticalVelocity > 0.2f)
            {
                externalGlideRequested = true;
                hasGlidedSinceExternalRequest = true;
            }
        }

        private void Update()
        {
            if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
            if (!Cursor.visible) Cursor.visible = true;

            TickActiveRipples(Time.deltaTime);

            if (controller == null || !controller.enabled) return;

            Vector2 moveInput = Vector2.zero;
            bool sprint = false;
            bool jumpPressed = false;
            spaceHeldForGlide = false;

            Keyboard kb = Keyboard.current;
            if (!InputBlocked && kb != null)
            {
                float x = ((kb.dKey.isPressed || kb.rightArrowKey.isPressed) ? 1f : 0f)
                        - ((kb.aKey.isPressed || kb.leftArrowKey.isPressed) ? 1f : 0f);
                float y = ((kb.wKey.isPressed || kb.upArrowKey.isPressed) ? 1f : 0f)
                        - ((kb.sKey.isPressed || kb.downArrowKey.isPressed) ? 1f : 0f);
                moveInput = new Vector2(x, y);
                sprint = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                jumpPressed = kb.spaceKey.wasPressedThisFrame;
                spaceHeldForGlide = kb.spaceKey.isPressed;
            }

            TickMovement(Time.deltaTime, moveInput, sprint, jumpPressed);
        }

        public void TickMovement(float delta, Vector2 input, bool sprint, bool jumpPressed)
        {
            if (controller == null || !controller.enabled || delta <= 0f)
            {
                pendingUpdraftLift = 0f;
                return;
            }

            float dt = Mathf.Min(delta, 0.05f);

            // 1. Ground, slope & clearance probe
            ProbeGroundSurface();
            bool rawGrounded = controller.isGrounded && verticalVelocity <= 0.1f && tempUpdraftTimer <= 0f;
            bool onSteepSlope = enableOpenWorldPhysics && rawGrounded && hasValidGroundHit && groundSlopeAngle > maxWalkableSlope;
            bool walkableGrounded = rawGrounded && !onSteepSlope;

            // 2. Dusk Lake water depth & surface clearance check (strictly skipped on legacy flat scenes!)
            bool inOpenWorldLake = HasActiveOpenWorldLake(transform.position);
            float rawDepth = inOpenWorldLake ? Mathf.Max(0f, waterLevel - transform.position.y) : 0f;
            WaterDepth = rawDepth;
            bool shallowOrDeeper = inOpenWorldLake && rawDepth >= shallowWaterMinDepth;
            bool inDeepBoundary = inOpenWorldLake && rawDepth > deepWaterPushbackDepth;
            IsWading = shallowOrDeeper;
            GroundClearance = ComputeGroundClearance(transform.position, inOpenWorldLake, walkableGrounded);

            if (walkableGrounded && !shallowOrDeeper)
            {
                lastSafeShorePosition = transform.position;
                hasSafeShorePosition = true;
            }

            // 3. Landing event detection
            if (walkableGrounded && !wasGrounded)
            {
                float impactSpeed = preLandingFallSpeed;
                if (impactSpeed > 1.8f)
                {
                    OnLanded?.Invoke(impactSpeed);
                    if (IsWading)
                    {
                        EmitWadeRipple(new Vector3(transform.position.x, waterLevel, transform.position.z), 1.35f);
                    }
                }
                preLandingFallSpeed = 0f;

                if (hasGlidedSinceExternalRequest)
                {
                    externalGlideRequested = false;
                    hasGlidedSinceExternalRequest = false;
                }
            }

            if (walkableGrounded)
            {
                if (verticalVelocity < -2f) verticalVelocity = -2f;
                coyoteTimer = coyoteTime;
                IsGliding = false;
                IsLowSkimming = false;
                glideEnergySpeed = Mathf.MoveTowards(glideEnergySpeed, 0f, 6f * dt);
            }
            else
            {
                coyoteTimer = Mathf.Max(0f, coyoteTimer - dt);
                if (verticalVelocity < 0f)
                {
                    preLandingFallSpeed = Mathf.Max(preLandingFallSpeed, -verticalVelocity);
                }
            }

            // 4. Jump buffer & coyote-time jump
            if (jumpPressed && !InputBlocked)
            {
                jumpBufferTimer = jumpBufferTime;
            }
            else
            {
                jumpBufferTimer = Mathf.Max(0f, jumpBufferTimer - dt);
            }

            bool canJump = coyoteTimer > 0f && !inDeepBoundary;
            if (jumpBufferTimer > 0f && canJump)
            {
                float effectiveJumpHeight = IsWading ? jumpHeight * 0.85f : jumpHeight;
                verticalVelocity = Mathf.Sqrt(effectiveJumpHeight * -2f * gravity);
                jumpBufferTimer = 0f;
                coyoteTimer = 0f;
                walkableGrounded = false;
                IsGliding = false;
                IsLowSkimming = false;
            }

            // 5. Sylva Glide & Petalwake low-skimming state evaluation
            bool glideInputActive = !InputBlocked && (spaceHeldForGlide || externalGlideRequested || tempUpdraftTimer > 0f);
            bool airborne = !walkableGrounded && !rawGrounded;
            bool canEngageGlide = enableOpenWorldPhysics
                && GlideEnabled
                && glideInputActive
                && airborne
                && !IsWading
                && (IsGliding
                    || verticalVelocity < -0.25f
                    || (externalGlideRequested && verticalVelocity <= 0.6f)
                    || pendingUpdraftLift > 0.1f
                    || tempUpdraftTimer > 0f
                    || windRingBoostTimer > 0f);

            IsGliding = canEngageGlide;
            if (IsGliding && externalGlideRequested)
            {
                hasGlidedSinceExternalRequest = true;
            }

            IsLowSkimming = IsGliding && GroundClearance >= 0.45f && GroundClearance <= 4.2f;

            // Ground-effect bell curve across ~0.6m..3.8m above meadow or Dusk Lake
            float lowIn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, Mathf.Max(0.55f, lowSkimMinHeight + 0.25f), GroundClearance));
            float lowOut = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Mathf.Min(3.5f, lowSkimMaxHeight - 0.55f), 4.2f, GroundClearance));
            float groundEffect01 = IsLowSkimming ? (lowIn * lowOut) : 0f;

            // 6. Desired horizontal direction, Petalwake ground-effect boost & inertia
            float yaw = orbitCamera != null ? orbitCamera.Yaw : transform.eulerAngles.y;
            Vector3 moveDir = InputBlocked
                ? Vector3.zero
                : Quaternion.Euler(0f, yaw, 0f) * new Vector3(input.x, 0f, input.y);
            if (moveDir.sqrMagnitude > 1f) moveDir.Normalize();

            // Gentle energy-preserving dive/pull-up feel (zero stalls, zero fall penalty)
            float pullUpLift = 0f;
            if (IsGliding)
            {
                if (verticalVelocity < -1.1f)
                {
                    glideEnergySpeed = Mathf.MoveTowards(glideEnergySpeed, glideDiveSpeedBonus, 2.2f * dt);
                }
                else if (orbitCamera != null && orbitCamera.pitch < 2f && moveDir.sqrMagnitude > 0.05f && glideEnergySpeed > 0.15f)
                {
                    float pullT = Mathf.Clamp01((2f - orbitCamera.pitch) / 14f);
                    float energy01 = Mathf.Clamp01(glideEnergySpeed / Mathf.Max(0.25f, glideDiveSpeedBonus));
                    pullUpLift = 1.35f * pullT * energy01;
                    glideEnergySpeed = Mathf.MoveTowards(glideEnergySpeed, 0f, (1.4f + 1.8f * pullT) * dt);
                }
                else if (!IsLowSkimming)
                {
                    glideEnergySpeed = Mathf.MoveTowards(glideEnergySpeed, 0f, 0.75f * dt);
                }
            }
            else
            {
                glideEnergySpeed = Mathf.MoveTowards(glideEnergySpeed, 0f, 4.5f * dt);
            }

            float targetSpeed;
            if (IsGliding)
            {
                targetSpeed = Mathf.Lerp(glideSpeed, lowSkimGlideSpeed, groundEffect01) + glideEnergySpeed;
                if (windRingBoostTimer > 0f)
                {
                    float boostRemain = Mathf.Clamp01(windRingBoostTimer / 1.35f);
                    targetSpeed = Mathf.Max(targetSpeed, Mathf.Lerp(targetSpeed, windRingBoostTargetSpeed, boostRemain));
                }
            }
            else
            {
                targetSpeed = sprint ? sprintSpeed : walkSpeed;
            }

            if (IsWading)
            {
                float depthDrag = WaterDepth <= shallowWaterMaxDepth
                    ? wadingSpeedMultiplier
                    : Mathf.Lerp(wadingSpeedMultiplier, 0.58f, Mathf.Clamp01((WaterDepth - shallowWaterMaxDepth) / 0.25f));
                targetSpeed *= depthDrag;
            }

            Vector3 desiredHorizontal = moveDir * targetSpeed;
            if (IsGliding && moveDir.sqrMagnitude < 0.01f && horizontalVelocity.sqrMagnitude > 0.2f)
            {
                // Preserve joyful forward glide drift when directional keys are briefly released mid-air
                float driftRatio = IsLowSkimming ? 0.78f : 0.62f;
                desiredHorizontal = horizontalVelocity.normalized * Mathf.Min(horizontalVelocity.magnitude, targetSpeed * driftRatio);
            }

            float accelRate;
            if (IsGliding)
            {
                accelRate = moveDir.sqrMagnitude > 0.01f ? airAcceleration : glideAirDrag;
            }
            else if (walkableGrounded)
            {
                accelRate = moveDir.sqrMagnitude > 0.01f ? groundAcceleration : groundDeceleration;
            }
            else
            {
                accelRate = moveDir.sqrMagnitude > 0.01f ? airAcceleration : airDeceleration;
            }

            float blend = 1f - Mathf.Exp(-accelRate * dt);
            horizontalVelocity = Vector3.Lerp(horizontalVelocity, desiredHorizontal, blend);
            if (moveDir.sqrMagnitude < 0.001f && horizontalVelocity.sqrMagnitude < 0.0004f)
            {
                horizontalVelocity = Vector3.zero;
            }

            // 7. Gentle steep slope slide (>42 deg, zero jitter / zero damage)
            Vector3 extraDisplacement = Vector3.zero;
            if (onSteepSlope)
            {
                Vector3 downhill = Vector3.ProjectOnPlane(Vector3.down, groundNormal);
                if (downhill.sqrMagnitude > 0.0001f)
                {
                    downhill.Normalize();
                    float steepFactor = Mathf.InverseLerp(maxWalkableSlope, 75f, groundSlopeAngle);
                    float slideMag = slopeSlideSpeed * Mathf.Lerp(0.45f, 1.15f, steepFactor);
                    Vector3 slideHorizontal = new Vector3(downhill.x, 0f, downhill.z).normalized * slideMag;
                    horizontalVelocity = Vector3.Lerp(horizontalVelocity, slideHorizontal, 1f - Mathf.Exp(-8f * dt));
                    extraDisplacement.y += downhill.y * slideMag * dt;
                }
            }

            // 8. Vertical velocity (gravity / ground-effect glide / updraft lift / buoyant deep-water safety)
            if (IsGliding)
            {
                float effGlideGravity = Mathf.Lerp(glideGravity, glideGravity * 0.45f, groundEffect01);
                verticalVelocity += (effGlideGravity + pullUpLift) * dt;

                if (tempUpdraftTimer > 0f)
                {
                    float remain01 = Mathf.Clamp01(tempUpdraftTimer / Mathf.Max(0.05f, tempUpdraftDuration));
                    float env = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(remain01 * 2.5f));
                    float desiredLift = tempUpdraftSpeed * env;
                    verticalVelocity = Mathf.Lerp(verticalVelocity, desiredLift, 1f - Mathf.Exp(-7.5f * dt));
                }
                else if (pendingUpdraftLift > 0f)
                {
                    verticalVelocity += pendingUpdraftLift * dt;
                    verticalVelocity = Mathf.Min(verticalVelocity, maxUpdraftRiseSpeed);
                }
                else
                {
                    float maxFall = Mathf.Lerp(glideMaxFallSpeed, lowSkimMaxFallSpeed, groundEffect01);
                    verticalVelocity = Mathf.Max(verticalVelocity, maxFall);

                    // Feather-light ground-effect cushion near 0.6m while moving fast so low-skimming stays smooth
                    if (IsLowSkimming && GroundClearance < 0.85f && horizontalVelocity.magnitude > 5.2f && verticalVelocity < -0.35f)
                    {
                        verticalVelocity = Mathf.Lerp(verticalVelocity, -0.35f, 1f - Mathf.Exp(-6.5f * dt));
                    }
                }
            }
            else
            {
                verticalVelocity += gravity * dt;
                if (tempUpdraftTimer > 0f)
                {
                    float remain01 = Mathf.Clamp01(tempUpdraftTimer / Mathf.Max(0.05f, tempUpdraftDuration));
                    float env = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(remain01 * 2.5f));
                    float desiredLift = tempUpdraftSpeed * env;
                    verticalVelocity = Mathf.Lerp(verticalVelocity, desiredLift, 1f - Mathf.Exp(-7.5f * dt));
                }
                else if (pendingUpdraftLift > 0f && !walkableGrounded)
                {
                    verticalVelocity += pendingUpdraftLift * dt;
                    verticalVelocity = Mathf.Min(verticalVelocity, maxUpdraftRiseSpeed);
                }
                verticalVelocity = Mathf.Max(-28f, verticalVelocity);
            }

            if (tempUpdraftTimer > 0f)
            {
                tempUpdraftTimer = Mathf.Max(0f, tempUpdraftTimer - dt);
                if (tempUpdraftTimer <= 0f)
                {
                    tempUpdraftSpeed = 0f;
                    tempUpdraftDuration = 0f;
                }
            }

            if (windRingBoostTimer > 0f)
            {
                windRingBoostTimer = Mathf.Max(0f, windRingBoostTimer - dt);
                if (windRingBoostTimer <= 0f)
                {
                    windRingBoostTargetSpeed = 0f;
                }
            }

            // Gentle buoyant pushback when approaching deep Dusk Lake water (>0.95m): NEVER drown or fall through!
            if (inDeepBoundary)
            {
                float excess = Mathf.Clamp(WaterDepth - deepWaterPushbackDepth, 0f, 3f);
                // Upward buoyancy cancels sinking and softly floats back toward ~0.85m depth
                float buoyantVel = Mathf.Lerp(1.6f, 4.4f, Mathf.Clamp01(excess * 1.2f));
                verticalVelocity = Mathf.Max(verticalVelocity, buoyantVel);

                // Gentle shoreward guide toward higher ground / last shallow shore
                Vector3 shoreDir = ComputeShorewardDirection(transform.position);
                float pushSpeed = Mathf.Lerp(2.4f, 4.6f, Mathf.Clamp01(excess));
                horizontalVelocity = Vector3.Lerp(horizontalVelocity, shoreDir * pushSpeed, 1f - Mathf.Exp(-7f * dt));
            }

            // 9. Execute CharacterController move
            Vector3 totalMove = (horizontalVelocity + Vector3.up * verticalVelocity) * dt + extraDisplacement;
            CollisionFlags flags = controller.Move(totalMove);

            if ((flags & CollisionFlags.Above) != 0 && verticalVelocity > 0f)
            {
                verticalVelocity = 0f;
            }

            bool landedBelow = (flags & CollisionFlags.Below) != 0;
            if (landedBelow && verticalVelocity <= 0f && !inDeepBoundary)
            {
                verticalVelocity = -2f;
            }

            // Safety floor against lakebed fall-through in deep water
            if (inOpenWorldLake && transform.position.y < waterLevel - 1.35f)
            {
                float liftY = (waterLevel - 1.10f) - transform.position.y;
                if (liftY > 0f)
                {
                    controller.Move(Vector3.up * Mathf.Min(liftY, 4f * dt));
                }
            }

            IsGrounded = (landedBelow || controller.isGrounded) && !onSteepSlope && !inDeepBoundary && tempUpdraftTimer <= 0f;
            wasGrounded = IsGrounded;
            HorizontalVelocity = horizontalVelocity;
            NormalizedSpeed = Mathf.Clamp01(horizontalVelocity.magnitude / Mathf.Max(0.1f, sprintSpeed));

            // Recompute post-move GroundClearance & IsLowSkimming so observers see consistent state
            bool postInLake = HasActiveOpenWorldLake(transform.position);
            GroundClearance = ComputeGroundClearance(transform.position, postInLake, IsGrounded);
            IsLowSkimming = IsGliding && GroundClearance >= 0.45f && GroundClearance <= 4.2f;

            // 10. Smooth character facing & turn banking (CurrentBankAngle in degrees; + = right bank)
            Vector3 facingDir = moveDir.sqrMagnitude > 0.01f
                ? moveDir
                : (horizontalVelocity.sqrMagnitude > 0.25f ? horizontalVelocity.normalized : Vector3.zero);
            if (facingDir.sqrMagnitude > 0.01f)
            {
                float turnSpeed = IsGliding ? turnSmoothSpeed * 0.65f : turnSmoothSpeed;
                transform.rotation = Quaternion.Slerp(
                    transform.rotation,
                    Quaternion.LookRotation(facingDir),
                    1f - Mathf.Exp(-turnSpeed * dt));
            }

            float curYawDeg = transform.eulerAngles.y;
            float yawRateDeg = (hasPrevFacingYaw && dt > 0.0001f)
                ? Mathf.DeltaAngle(prevFacingYaw, curYawDeg) / dt
                : 0f;
            prevFacingYaw = curYawDeg;
            hasPrevFacingYaw = true;

            float horizSpeed = horizontalVelocity.magnitude;
            float targetBankDeg = 0f;
            if (!InputBlocked && horizSpeed > 0.35f)
            {
                float speedFactor = Mathf.Clamp01(horizSpeed / Mathf.Max(1f, walkSpeed));
                float maxBank = IsGliding ? maxGlideBankAngle : maxRunBankAngle;
                float bankSens = IsGliding ? 0.16f : 0.068f;
                targetBankDeg = Mathf.Clamp(yawRateDeg * bankSens * speedFactor, -maxBank, maxBank);
            }
            float bankSmoothRate = IsGliding ? 5.5f : 8.5f;
            CurrentBankAngle = Mathf.Lerp(CurrentBankAngle, targetBankDeg, 1f - Mathf.Exp(-bankSmoothRate * dt));
            if (Mathf.Abs(CurrentBankAngle) < 0.02f && Mathf.Abs(targetBankDeg) < 0.02f)
            {
                CurrentBankAngle = 0f;
            }

            // 11. Periodic shallow-water wading ripples + Dusk Lake low-skimming spray ripples
            if (IsWading)
            {
                if (horizSpeed > 0.28f)
                {
                    wadeStepTimer += dt;
                    wadeDistanceAccum += horizSpeed * dt;
                    if (wadeStepTimer >= wadeStepInterval || wadeDistanceAccum >= 0.85f)
                    {
                        wadeStepTimer = 0f;
                        wadeDistanceAccum = 0f;
                        EmitWadeRipple(new Vector3(transform.position.x, waterLevel, transform.position.z), 1.0f);
                    }
                }
            }
            else
            {
                wadeStepTimer = wadeStepInterval * 0.6f;
                wadeDistanceAccum = 0f;
            }

            bool lowSkimmingOverLake = IsLowSkimming && postInLake && GroundClearance <= 3.2f;
            if (lowSkimmingOverLake)
            {
                if (horizSpeed > 1.2f)
                {
                    skimRippleTimer += dt;
                    float skimInterval = Mathf.Lerp(0.24f, 0.15f, Mathf.Clamp01((horizSpeed - 4f) / 7f));
                    if (skimRippleTimer >= skimInterval)
                    {
                        skimRippleTimer = 0f;
                        float proximityScale = Mathf.Lerp(1.55f, 0.95f, Mathf.Clamp01((GroundClearance - 0.45f) / 2.75f));
                        EmitWadeRipple(new Vector3(transform.position.x, waterLevel, transform.position.z), proximityScale);
                    }
                }
            }
            else
            {
                skimRippleTimer = 0.16f;
            }

            // 11b. Feed decaying wake samples into FoliageInteractionBridge while sprinting or low-skimming
            bool emitFoliageWake = !InputBlocked && (IsLowSkimming || (sprint && IsGrounded && horizSpeed >= walkSpeed * 1.1f));
            if (emitFoliageWake)
            {
                wakeSampleTimer += dt;
                if (wakeSampleTimer >= 0.12f)
                {
                    wakeSampleTimer = 0f;
                    Vector3 wakePos = transform.position;
                    float wakeRadius;
                    float wakeStrength;
                    if (IsLowSkimming)
                    {
                        wakePos.y -= Mathf.Clamp(GroundClearance, 0f, 4.2f);
                        float heightWeight = 1f - Mathf.Clamp01((GroundClearance - 0.45f) / 3.75f);
                        wakeRadius = Mathf.Lerp(2.1f, 2.95f, heightWeight);
                        wakeStrength = Mathf.Lerp(0.68f, 1.0f, heightWeight);
                    }
                    else
                    {
                        float sprintT = Mathf.Clamp01((horizSpeed - walkSpeed) / Mathf.Max(0.5f, sprintSpeed - walkSpeed));
                        wakeRadius = Mathf.Lerp(1.9f, 2.35f, sprintT);
                        wakeStrength = Mathf.Lerp(0.65f, 0.95f, sprintT);
                    }
                    FoliageInteractionBridge.Instance?.RecordWakeSample(wakePos, wakeRadius, wakeStrength);
                }
            }
            else
            {
                wakeSampleTimer = 0.12f;
            }

            // 12. Dynamic camera FOV boost & chase distance offset while sprinting or gliding
            if (orbitCamera != null)
            {
                float fovBoost = 0f;
                float distOffset = 0f;
                if (IsGliding)
                {
                    float speedOverBase = Mathf.Clamp01((horizSpeed - glideSpeed) / Mathf.Max(1f, lowSkimGlideSpeed - glideSpeed));
                    float ringBonus = windRingBoostTimer > 0f ? 2.0f * Mathf.Clamp01(windRingBoostTimer / 1.35f) : 0f;
                    fovBoost = glideFovBoost + speedOverBase * 1.8f + ringBonus;
                    distOffset = glideCameraDistanceOffset + speedOverBase * 0.45f + ringBonus * 0.25f;
                }
                else if (sprint && horizSpeed > walkSpeed * 1.05f && !InputBlocked)
                {
                    float sprintT = Mathf.Clamp01((horizSpeed - walkSpeed) / Mathf.Max(0.5f, sprintSpeed - walkSpeed));
                    fovBoost = sprintFovBoost * sprintT;
                    distOffset = sprintCameraDistanceOffset * sprintT;
                }
                orbitCamera.SetDynamicFovBoost(fovBoost);
                orbitCamera.SetDynamicDistanceOffset(distOffset);
            }

            pendingUpdraftLift = 0f;
        }

        private float ComputeGroundClearance(Vector3 pos, bool inOpenWorldLake, bool grounded)
        {
            float surfaceY = float.NegativeInfinity;

            Terrain activeTerrain = Terrain.activeTerrain;
            if (activeTerrain != null && activeTerrain.terrainData != null)
            {
                Vector3 tPos = activeTerrain.transform.position;
                Vector3 tSize = activeTerrain.terrainData.size;
                if (pos.x >= tPos.x && pos.x <= tPos.x + tSize.x && pos.z >= tPos.z && pos.z <= tPos.z + tSize.z)
                {
                    float terrainY = activeTerrain.SampleHeight(pos) + tPos.y;
                    if (terrainY > surfaceY) surfaceY = terrainY;
                }
            }

            if (inOpenWorldLake && waterLevel > surfaceY)
            {
                surfaceY = waterLevel;
            }

            int groundMask = BuildGroundProbeMask();
            Vector3 rayOrigin = pos + Vector3.up * 0.45f;
            if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, 32f, groundMask, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider != null && hit.collider.transform != transform && !hit.collider.transform.IsChildOf(transform))
                {
                    if (hit.point.y > surfaceY) surfaceY = hit.point.y;
                }
            }

            if (float.IsNegativeInfinity(surfaceY))
            {
                return grounded ? 0f : 10f;
            }

            return Mathf.Max(0f, pos.y - surfaceY);
        }

        private void ProbeGroundSurface()
        {
            hasValidGroundHit = false;
            groundNormal = Vector3.up;
            groundSlopeAngle = 0f;

            if (controller == null) return;

            Vector3 worldCenter = transform.TransformPoint(controller.center);
            float radius = Mathf.Max(0.12f, controller.radius * 0.85f);
            float castDist = (controller.height * 0.5f) - radius + 0.32f;
            int groundMask = BuildGroundProbeMask();

            if (Physics.SphereCast(worldCenter, radius, Vector3.down, out RaycastHit hit, Mathf.Max(0.25f, castDist), groundMask, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider != null && hit.collider.transform != transform && !hit.collider.transform.IsChildOf(transform))
                {
                    hasValidGroundHit = true;
                    groundNormal = hit.normal.normalized;
                    groundSlopeAngle = Vector3.Angle(groundNormal, Vector3.up);
                    return;
                }
            }

            // Fallback center ray
            if (Physics.Raycast(worldCenter, Vector3.down, out RaycastHit rayHit, controller.height * 0.5f + 0.35f, groundMask, QueryTriggerInteraction.Ignore))
            {
                if (rayHit.collider != null && rayHit.collider.transform != transform && !rayHit.collider.transform.IsChildOf(transform))
                {
                    hasValidGroundHit = true;
                    groundNormal = rayHit.normal.normalized;
                    groundSlopeAngle = Vector3.Angle(groundNormal, Vector3.up);
                }
            }
        }

        private static int BuildGroundProbeMask()
        {
            int mask = ~0;
            mask &= ~(1 << 2); // Ignore Raycast
            mask &= ~(1 << 4); // Water
            mask &= ~(1 << 5); // UI
            ExcludeLayer(ref mask, "Player");
            ExcludeLayer(ref mask, "FoliageNoCollide");
            ExcludeLayer(ref mask, "WaterTrigger");
            ExcludeLayer(ref mask, "CameraIgnore");
            return mask;
        }

        private static void ExcludeLayer(ref int mask, string layerName)
        {
            int idx = LayerMask.NameToLayer(layerName);
            if (idx >= 0 && idx < 32) mask &= ~(1 << idx);
        }

        private bool HasActiveOpenWorldLake(Vector3 pos)
        {
            if (!enableOpenWorldPhysics) return false;
            if (useGlobalWaterLevel) return true;

            Terrain activeTerrain = Terrain.activeTerrain;
            if (activeTerrain == null) return false;

            // Open-world Dusk Lake basin lies in West region (center 96,200; water mesh 122x140 -> x:35..157, z:130..270)
            return pos.x > 25f && pos.x < 156f && pos.z > 130f && pos.z < 270f;
        }

        private Vector3 ComputeShorewardDirection(Vector3 pos)
        {
            Terrain activeTerrain = Terrain.activeTerrain;
            if (activeTerrain != null)
            {
                const float eps = 2.5f;
                float hPosX = activeTerrain.SampleHeight(new Vector3(pos.x + eps, 0f, pos.z));
                float hNegX = activeTerrain.SampleHeight(new Vector3(pos.x - eps, 0f, pos.z));
                float hPosZ = activeTerrain.SampleHeight(new Vector3(pos.x, 0f, pos.z + eps));
                float hNegZ = activeTerrain.SampleHeight(new Vector3(pos.x, 0f, pos.z - eps));
                Vector3 uphill = new Vector3(hPosX - hNegX, 0f, hPosZ - hNegZ);
                if (uphill.sqrMagnitude > 0.04f)
                {
                    return uphill.normalized;
                }
            }

            if (hasSafeShorePosition)
            {
                Vector3 toSafe = lastSafeShorePosition - pos;
                toSafe.y = 0f;
                if (toSafe.sqrMagnitude > 0.25f)
                {
                    return toSafe.normalized;
                }
            }

            // Default gentle guide east toward the Dusk Lake pier entrance
            Vector3 toPier = new Vector3(138f - pos.x, 0f, 200f - pos.z);
            return toPier.sqrMagnitude > 0.01f ? toPier.normalized : Vector3.right;
        }

        private void EmitWadeRipple(Vector3 waterPos, float scaleMultiplier)
        {
            OnWadeStep?.Invoke(waterPos);
            if (!spawnProceduralWadeRipples || !Application.isPlaying) return;

            EnsureRippleMesh();
            if (sharedRippleMesh == null) return;

            // Cap concurrent ripples to stay ultra-lightweight
            if (activeRipples.Count >= 10)
            {
                WadeRippleInstance oldest = activeRipples[0];
                activeRipples.RemoveAt(0);
                DestroyRippleInstance(oldest);
            }

            var go = new GameObject("WadeRippleRing");
            go.transform.position = new Vector3(waterPos.x, waterLevel + 0.035f, waterPos.z);
            go.transform.localScale = Vector3.one * 0.25f;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = sharedRippleMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            var mat = new Material(shader);
            ConfigureTransparentUnlit(mat, new Color(0.84f, 0.97f, 1.0f, 0.58f));
            mr.sharedMaterial = mat;

            activeRipples.Add(new WadeRippleInstance
            {
                go = go,
                mat = mat,
                age = 0f,
                duration = 1.05f,
                maxScale = 1.65f * scaleMultiplier
            });
        }

        private void TickActiveRipples(float dt)
        {
            if (activeRipples.Count == 0) return;

            for (int i = activeRipples.Count - 1; i >= 0; i--)
            {
                WadeRippleInstance r = activeRipples[i];
                if (r == null || r.go == null)
                {
                    activeRipples.RemoveAt(i);
                    continue;
                }

                r.age += dt;
                float t = r.age / Mathf.Max(0.05f, r.duration);
                if (t >= 1f)
                {
                    activeRipples.RemoveAt(i);
                    DestroyRippleInstance(r);
                    continue;
                }

                float eased = 1f - (1f - t) * (1f - t);
                float scale = Mathf.Lerp(0.28f, r.maxScale, eased);
                r.go.transform.localScale = new Vector3(scale, 1f, scale);

                if (r.mat != null)
                {
                    float alpha = (1f - t) * (1f - t) * 0.56f;
                    Color col = new Color(0.84f, 0.97f, 1.0f, alpha);
                    if (r.mat.HasProperty("_BaseColor")) r.mat.SetColor("_BaseColor", col);
                    if (r.mat.HasProperty("_Color")) r.mat.SetColor("_Color", col);
                }
            }
        }

        private void EnsureRippleMesh()
        {
            if (sharedRippleMesh != null) return;

            const int segments = 28;
            const float innerR = 0.78f;
            const float outerR = 1.0f;
            var verts = new Vector3[segments * 2];
            var uvs = new Vector2[segments * 2];
            var tris = new int[segments * 6];

            for (int i = 0; i < segments; i++)
            {
                float angle = (i / (float)segments) * Mathf.PI * 2f;
                float c = Mathf.Cos(angle);
                float s = Mathf.Sin(angle);
                verts[i * 2] = new Vector3(c * innerR, 0f, s * innerR);
                verts[i * 2 + 1] = new Vector3(c * outerR, 0f, s * outerR);
                uvs[i * 2] = new Vector2(i / (float)segments, 0f);
                uvs[i * 2 + 1] = new Vector2(i / (float)segments, 1f);

                int next = (i + 1) % segments;
                int ti = i * 6;
                tris[ti] = i * 2;
                tris[ti + 1] = i * 2 + 1;
                tris[ti + 2] = next * 2 + 1;
                tris[ti + 3] = i * 2;
                tris[ti + 4] = next * 2 + 1;
                tris[ti + 5] = next * 2;
            }

            sharedRippleMesh = new Mesh { name = "ProceduralWadeRippleRing" };
            sharedRippleMesh.vertices = verts;
            sharedRippleMesh.uv = uvs;
            sharedRippleMesh.triangles = tris;
            sharedRippleMesh.RecalculateNormals();
            sharedRippleMesh.RecalculateBounds();
        }

        private static void ConfigureTransparentUnlit(Material mat, Color color)
        {
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)CullMode.Off);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
        }

        private static void DestroyRippleInstance(WadeRippleInstance r)
        {
            if (r == null) return;
            if (r.mat != null) Destroy(r.mat);
            if (r.go != null) Destroy(r.go);
        }

        private void OnDestroy()
        {
            for (int i = 0; i < activeRipples.Count; i++)
            {
                DestroyRippleInstance(activeRipples[i]);
            }
            activeRipples.Clear();
            if (sharedRippleMesh != null)
            {
                Destroy(sharedRippleMesh);
                sharedRippleMesh = null;
            }
        }
    }
}
