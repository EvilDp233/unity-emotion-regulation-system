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
        public float glideMaxFallSpeed = -2.6f;
        public float glideAirDrag = 1.8f;
        public float maxUpdraftRiseSpeed = 4.8f;

        [Header("Dynamic Camera Feedback")]
        public float sprintFovBoost = 3.5f;
        public float glideFovBoost = 6.0f;

        public bool InputBlocked { get; set; }
        public bool GlideEnabled { get; set; } = true;
        public bool IsGrounded { get; private set; }
        public bool IsGliding { get; private set; }
        public bool IsWading { get; private set; }
        public float WaterDepth { get; private set; }
        public float NormalizedSpeed { get; private set; }
        public Vector3 HorizontalVelocity { get; private set; }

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
            }
        }

        public void ApplyUpdraftLift(float liftAcceleration)
        {
            if (liftAcceleration <= 0f) return;
            pendingUpdraftLift = Mathf.Min(24f, Mathf.Max(pendingUpdraftLift, liftAcceleration));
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

            // 1. Ground & slope probe
            ProbeGroundSurface();
            bool rawGrounded = controller.isGrounded && verticalVelocity <= 0.1f;
            bool onSteepSlope = enableOpenWorldPhysics && rawGrounded && hasValidGroundHit && groundSlopeAngle > maxWalkableSlope;
            bool walkableGrounded = rawGrounded && !onSteepSlope;

            // 2. Dusk Lake water depth check (strictly skipped on legacy flat scenes!)
            bool inOpenWorldLake = HasActiveOpenWorldLake(transform.position);
            float rawDepth = inOpenWorldLake ? Mathf.Max(0f, waterLevel - transform.position.y) : 0f;
            WaterDepth = rawDepth;
            bool shallowOrDeeper = inOpenWorldLake && rawDepth >= shallowWaterMinDepth;
            bool inDeepBoundary = inOpenWorldLake && rawDepth > deepWaterPushbackDepth;
            IsWading = shallowOrDeeper;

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
            }

            // 5. Sylva Glide state evaluation
            bool glideInputActive = !InputBlocked && (spaceHeldForGlide || externalGlideRequested);
            bool airborne = !walkableGrounded && !rawGrounded;
            bool canEngageGlide = enableOpenWorldPhysics
                && GlideEnabled
                && glideInputActive
                && airborne
                && !IsWading
                && (IsGliding || verticalVelocity < -0.25f || (externalGlideRequested && verticalVelocity <= 0.6f) || pendingUpdraftLift > 0.1f);

            IsGliding = canEngageGlide;
            if (IsGliding && externalGlideRequested)
            {
                hasGlidedSinceExternalRequest = true;
            }

            // 6. Desired horizontal direction & inertia
            float yaw = orbitCamera != null ? orbitCamera.Yaw : transform.eulerAngles.y;
            Vector3 moveDir = InputBlocked
                ? Vector3.zero
                : Quaternion.Euler(0f, yaw, 0f) * new Vector3(input.x, 0f, input.y);
            if (moveDir.sqrMagnitude > 1f) moveDir.Normalize();

            float targetSpeed = IsGliding ? glideSpeed : (sprint ? sprintSpeed : walkSpeed);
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
                // Keep a gentle forward glide drift when keys are briefly released mid-air
                desiredHorizontal = horizontalVelocity.normalized * Mathf.Min(horizontalVelocity.magnitude, glideSpeed * 0.55f);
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

            // 8. Vertical velocity (gravity / glide / updraft lift / buoyant deep-water safety)
            if (IsGliding)
            {
                verticalVelocity += glideGravity * dt;
                if (pendingUpdraftLift > 0f)
                {
                    verticalVelocity += pendingUpdraftLift * dt;
                    verticalVelocity = Mathf.Min(verticalVelocity, maxUpdraftRiseSpeed);
                }
                else
                {
                    verticalVelocity = Mathf.Max(verticalVelocity, glideMaxFallSpeed);
                }
            }
            else
            {
                verticalVelocity += gravity * dt;
                if (pendingUpdraftLift > 0f && !walkableGrounded)
                {
                    verticalVelocity += pendingUpdraftLift * dt;
                    verticalVelocity = Mathf.Min(verticalVelocity, maxUpdraftRiseSpeed);
                }
                verticalVelocity = Mathf.Max(-28f, verticalVelocity);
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

            IsGrounded = (landedBelow || controller.isGrounded) && !onSteepSlope && !inDeepBoundary;
            wasGrounded = IsGrounded;
            HorizontalVelocity = horizontalVelocity;
            NormalizedSpeed = Mathf.Clamp01(horizontalVelocity.magnitude / Mathf.Max(0.1f, sprintSpeed));

            // 10. Smooth character facing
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

            // 11. Periodic shallow-water wading ripples
            if (IsWading)
            {
                float speed2D = horizontalVelocity.magnitude;
                if (speed2D > 0.28f)
                {
                    wadeStepTimer += dt;
                    wadeDistanceAccum += speed2D * dt;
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

            // 12. Dynamic camera FOV boost while sprinting or gliding
            if (orbitCamera != null)
            {
                float fovBoost = 0f;
                if (IsGliding)
                {
                    fovBoost = glideFovBoost;
                }
                else if (sprint && horizontalVelocity.magnitude > walkSpeed * 1.05f && !InputBlocked)
                {
                    fovBoost = sprintFovBoost * Mathf.Clamp01((horizontalVelocity.magnitude - walkSpeed) / Mathf.Max(0.5f, sprintSpeed - walkSpeed));
                }
                orbitCamera.SetDynamicFovBoost(fovBoost);
            }

            pendingUpdraftLift = 0f;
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
