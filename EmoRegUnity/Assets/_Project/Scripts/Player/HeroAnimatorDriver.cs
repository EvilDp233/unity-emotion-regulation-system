using System;
using System.Collections.Generic;
using UnityEngine;

namespace EmoReg
{
    /// <summary>
    /// Drives the hero's Animator parameters safely (zero console warnings if parameters are absent),
    /// mounts the non-combat Resonance Staff cleanly to the Humanoid RightHand bone with a crystal
    /// StaffTipAnchor for Lumina Draw VFX, and provides rig-independent procedural pose animation
    /// so the hero NEVER appears in a stiff T-Pose in either PlayMode or EditMode screenshots.
    /// </summary>
    public sealed class HeroAnimatorDriver : MonoBehaviour
    {
        [Header("Staff Mounting")]
        public Vector3 fallbackHandOffset = new Vector3(0.085f, -0.008f, -0.004f);
        public Vector3 fallbackHandEuler = new Vector3(90f, 0f, 0f);
        public float defaultStaffTipLocalY = 1.35f;

        [Header("Animation Tuning")]
        public float speedDampRate = 10f;
        public float castDuration = 0.72f;
        public float maxRunBankDegrees = 12f;
        public float landingRecoilDuration = 0.18f;
        public float jumpStretchDuration = 0.20f;

        public Transform StaffTipAnchor { get; private set; }

        private ThirdPersonMotor motor;
        private Animator animator;
        private Transform rigRoot;
        private GameObject mountedStaffInstance;

        private bool paramsResolved;
        private bool hasSpeedParam;
        private bool hasIsGroundedParam;
        private bool hasIsGlidingParam;
        private bool hasIsWadingParam;
        private bool hasJumpParam;
        private bool hasCastParam;
        private bool hasCompatibleController;

        private float smoothedSpeed;
        private bool wasGrounded = true;
        private float castTimer;
        private float animClock;
        private float stridePhase;
        private string previewPoseName;

        // Locomotion feel state (velocity-coupled stride, turn banking, jump stretch, 0.18s landing knee recoil)
        private float prevYaw;
        private bool hasPrevMotionSample;
        private float prevWorldY;
        private float smoothedVertVelocity;
        private float smoothedBankDeg;
        private float jumpStretchTimer;
        private float landingRecoilTimer;
        private float landingRecoilStrength;

        // Cached humanoid bones & rest rotations for rig-independent T-pose elimination
        private bool bonesCached;
        private Transform hips;
        private Transform spine;
        private Transform chest;
        private Transform upperChest;
        private Transform neck;
        private Transform head;
        private Transform leftShoulder;
        private Transform leftUpperArm;
        private Transform leftLowerArm;
        private Transform leftHand;
        private Transform rightShoulder;
        private Transform rightUpperArm;
        private Transform rightLowerArm;
        private Transform rightHand;
        private Transform leftUpperLeg;
        private Transform leftLowerLeg;
        private Transform leftFoot;
        private Transform rightUpperLeg;
        private Transform rightLowerLeg;
        private Transform rightFoot;

        private readonly Dictionary<Transform, Quaternion> restLocalRotations = new Dictionary<Transform, Quaternion>(24);
        private Vector3 hipsRestLocalPosition;

        // Serialized rest pose prevents double-rotation if a scene is saved after SetPreviewPose() in EditMode
        [SerializeField, HideInInspector] private bool serializedRestCaptured;
        [SerializeField, HideInInspector] private List<Transform> serializedRestBones = new List<Transform>();
        [SerializeField, HideInInspector] private List<Quaternion> serializedRestRotations = new List<Quaternion>();
        [SerializeField, HideInInspector] private Vector3 serializedHipsRestPosition;

        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int IsGroundedHash = Animator.StringToHash("IsGrounded");
        private static readonly int IsGlidingHash = Animator.StringToHash("IsGliding");
        private static readonly int IsWadingHash = Animator.StringToHash("IsWading");
        private static readonly int JumpHash = Animator.StringToHash("Jump");
        private static readonly int CastHash = Animator.StringToHash("Cast");

        private void Awake()
        {
            ResolveAnimatorAndBones();
        }

        public void Bind(ThirdPersonMotor targetMotor, GameObject staffPrefab = null)
        {
            if (motor != null)
            {
                motor.OnLanded -= HandleMotorLanded;
            }

            motor = targetMotor;
            ResolveAnimatorAndBones();

            if (staffPrefab != null)
            {
                MountStaffPrefab(staffPrefab);
            }
            else if (StaffTipAnchor == null)
            {
                ResolveOrCreateFallbackTipAnchor();
            }

            if (motor != null)
            {
                wasGrounded = motor.IsGrounded;
                motor.OnLanded += HandleMotorLanded;
            }

            hasPrevMotionSample = false;
            smoothedBankDeg = 0f;
            smoothedVertVelocity = 0f;
            jumpStretchTimer = 0f;
            landingRecoilTimer = 0f;
            landingRecoilStrength = 0f;
        }

        private void OnDestroy()
        {
            if (motor != null)
            {
                motor.OnLanded -= HandleMotorLanded;
            }
        }

        private void HandleMotorLanded(float impactSpeed)
        {
            landingRecoilTimer = Mathf.Max(0.05f, landingRecoilDuration);
            landingRecoilStrength = Mathf.Clamp(impactSpeed / 9.5f, 0.42f, 1.0f);
            jumpStretchTimer = 0f;
        }

        public void TriggerCastAnimation()
        {
            castTimer = castDuration;
            if (animator != null && animator.enabled && animator.isInitialized && hasCastParam && Application.isPlaying)
            {
                animator.SetTrigger(CastHash);
            }
        }

        /// <summary>
        /// Immediately applies a clean non-T-Pose character posture ("Idle", "Run", "Glide", "Cast")
        /// for EditMode screenshot captures or runtime showcase poses. Pass null/empty to resume live driving.
        /// </summary>
        public void SetPreviewPose(string poseName)
        {
            ResolveAnimatorAndBones();
            previewPoseName = string.IsNullOrWhiteSpace(poseName) ? null : poseName.Trim();

            if (!string.IsNullOrEmpty(previewPoseName))
            {
                // Ensure Animator does not overwrite our requested preview pose in EditMode or fallback mode
                if (animator != null && (!Application.isPlaying || !hasCompatibleController))
                {
                    animator.enabled = false;
                }
                ApplyProceduralPoseByName(previewPoseName, 0.85f);
            }
            else if (animator != null && Application.isPlaying && hasCompatibleController)
            {
                animator.enabled = true;
            }
        }

        private void Update()
        {
            if (!Application.isPlaying) return;

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            animClock += dt;
            if (castTimer > 0f)
            {
                castTimer = Mathf.Max(0f, castTimer - dt);
            }
            if (jumpStretchTimer > 0f)
            {
                jumpStretchTimer = Mathf.Max(0f, jumpStretchTimer - dt);
            }
            if (landingRecoilTimer > 0f)
            {
                landingRecoilTimer = Mathf.Max(0f, landingRecoilTimer - dt);
            }

            if (animator != null && !paramsResolved && animator.runtimeAnimatorController != null && animator.isInitialized)
            {
                CacheAnimatorParameters();
            }

            if (motor == null) return;

            float targetSpeed = motor.NormalizedSpeed;
            smoothedSpeed = Mathf.Lerp(smoothedSpeed, targetSpeed, 1f - Mathf.Exp(-speedDampRate * dt));

            // Sample actual vertical speed & yaw angular velocity for banking, jump stretch, and glide pitch
            Transform refT = motor.transform;
            float curYaw = refT.eulerAngles.y;
            float curY = refT.position.y;
            float yawRate = 0f;
            if (hasPrevMotionSample && dt > 0.0001f)
            {
                yawRate = Mathf.DeltaAngle(prevYaw, curYaw) / dt;
                float dy = curY - prevWorldY;
                if (Mathf.Abs(dy) < 5f)
                {
                    float rawVertVel = Mathf.Clamp(dy / dt, -24f, 24f);
                    smoothedVertVelocity = Mathf.Lerp(smoothedVertVelocity, rawVertVel, 1f - Mathf.Exp(-10f * dt));
                }
                else
                {
                    smoothedVertVelocity = 0f;
                }
            }
            prevYaw = curYaw;
            prevWorldY = curY;
            hasPrevMotionSample = true;

            // Smooth turn banking driven by motor.CurrentBankAngle + yaw rate (clamped +/-12 deg running, wider gliding)
            float actualHorizSpeed = motor.HorizontalVelocity.magnitude;
            float bankLimit = motor.IsGliding ? 24f : maxRunBankDegrees;
            float yawBank = Mathf.Clamp(yawRate * 0.06f * Mathf.Clamp01(actualHorizSpeed / 2.2f), -maxRunBankDegrees, maxRunBankDegrees);
            float targetBank = Mathf.Abs(motor.CurrentBankAngle) > 0.15f
                ? Mathf.Clamp(motor.CurrentBankAngle, -bankLimit, bankLimit)
                : yawBank;
            smoothedBankDeg = Mathf.Lerp(smoothedBankDeg, targetBank, 1f - Mathf.Exp(-9f * dt));

            // Couple running stride phase directly to actual horizontal velocity (eliminates foot slide!)
            if (actualHorizSpeed > 0.05f && (motor.IsGrounded || motor.IsWading) && !motor.IsGliding)
            {
                float fullCycleMeters = Mathf.Lerp(2.05f, 2.65f, Mathf.Clamp01(actualHorizSpeed / 5.4f));
                if (motor.IsWading) fullCycleMeters *= 1.15f;
                float phaseRate = (actualHorizSpeed / fullCycleMeters) * (Mathf.PI * 2f);
                stridePhase += phaseRate * dt;
                if (stridePhase > Mathf.PI * 200f) stridePhase -= Mathf.PI * 200f;
            }

            bool grounded = motor.IsGrounded;
            bool tookOff = wasGrounded && !grounded && !motor.IsWading;
            bool landedFallback = !wasGrounded && grounded;
            wasGrounded = grounded;

            if (tookOff)
            {
                jumpStretchTimer = Mathf.Max(0.06f, jumpStretchDuration);
                landingRecoilTimer = 0f;
            }
            else if (landedFallback && landingRecoilTimer <= 0.001f)
            {
                // Soft knee cushion even on light hops below OnLanded impact threshold
                landingRecoilTimer = Mathf.Max(0.05f, landingRecoilDuration);
                landingRecoilStrength = 0.36f;
            }

            if (animator != null && animator.enabled && animator.isInitialized && hasCompatibleController)
            {
                if (hasSpeedParam) animator.SetFloat(SpeedHash, smoothedSpeed);
                if (hasIsGroundedParam) animator.SetBool(IsGroundedHash, grounded);
                if (hasIsGlidingParam) animator.SetBool(IsGlidingHash, motor.IsGliding);
                if (hasIsWadingParam) animator.SetBool(IsWadingHash, motor.IsWading);
                if (tookOff && hasJumpParam) animator.SetTrigger(JumpHash);
            }
        }

        private void LateUpdate()
        {
            if (!string.IsNullOrEmpty(previewPoseName))
            {
                ApplyProceduralPoseByName(previewPoseName, 0.85f);
                return;
            }

            if (!Application.isPlaying) return;

            // If we have a compatible parameter-driven AnimatorController, let it drive locomotion,
            // and only layer a subtle graceful staff-raise cast accent if the controller lacks a Cast trigger.
            if (animator != null && animator.enabled && hasCompatibleController)
            {
                if (castTimer > 0f && !hasCastParam)
                {
                    float w = Mathf.Sin((castTimer / Mathf.Max(0.05f, castDuration)) * Mathf.PI);
                    BlendAdditiveCastArmAccent(w);
                }
                return;
            }

            // Procedural humanoid pose fallback (guarantees zero T-Pose and zero store battle-attack playback!)
            // NOTE: Never modifies CloakBone* transforms; SecondarySpringSway owns cloak spring simulation cleanly.
            EnsureBonesCached();
            if (!bonesCached) return;

            if (motor != null && motor.IsGliding)
            {
                ApplyGlidePose(animClock, smoothedBankDeg, smoothedVertVelocity);
            }
            else if (castTimer > 0f)
            {
                float w = Mathf.Sin((castTimer / Mathf.Max(0.05f, castDuration)) * Mathf.PI);
                ApplyCastPose(animClock, Mathf.Clamp01(w * 1.15f));
                ApplyLandingRecoilOverlay();
            }
            else if (motor != null && !motor.IsGrounded && !motor.IsWading)
            {
                ApplyAirbornePose(animClock, smoothedVertVelocity, jumpStretchTimer / Mathf.Max(0.05f, jumpStretchDuration));
            }
            else if (smoothedSpeed > 0.06f)
            {
                float runBank = Mathf.Clamp(smoothedBankDeg, -maxRunBankDegrees, maxRunBankDegrees);
                ApplyRunPose(stridePhase, smoothedSpeed, runBank);
                ApplyLandingRecoilOverlay();
            }
            else
            {
                ApplyIdlePose(animClock);
                ApplyLandingRecoilOverlay();
            }
        }

        // ---------------------------------------------------------------- Animator & Bone Discovery

        private void ResolveAnimatorAndBones()
        {
            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>(true);
            }

            rigRoot = animator != null ? animator.transform : transform;

            paramsResolved = false;
            hasSpeedParam = false;
            hasIsGroundedParam = false;
            hasIsGlidingParam = false;
            hasIsWadingParam = false;
            hasJumpParam = false;
            hasCastParam = false;
            hasCompatibleController = false;

            if (animator != null)
            {
                animator.applyRootMotion = false;

                if (animator.runtimeAnimatorController != null && animator.isInitialized)
                {
                    CacheAnimatorParameters();
                }
            }

            EnsureBonesCached();
        }

        private void CacheAnimatorParameters()
        {
            paramsResolved = true;
            hasSpeedParam = false;
            hasIsGroundedParam = false;
            hasIsGlidingParam = false;
            hasIsWadingParam = false;
            hasJumpParam = false;
            hasCastParam = false;
            hasCompatibleController = false;

            if (animator == null || animator.runtimeAnimatorController == null || !animator.isInitialized) return;

            AnimatorControllerParameter[] parameters = animator.parameters;
            if (parameters != null)
            {
                for (int i = 0; i < parameters.Length; i++)
                {
                    AnimatorControllerParameter p = parameters[i];
                    if (p.nameHash == SpeedHash && p.type == AnimatorControllerParameterType.Float) hasSpeedParam = true;
                    else if (p.nameHash == IsGroundedHash && p.type == AnimatorControllerParameterType.Bool) hasIsGroundedParam = true;
                    else if (p.nameHash == IsGlidingHash && p.type == AnimatorControllerParameterType.Bool) hasIsGlidingParam = true;
                    else if (p.nameHash == IsWadingHash && p.type == AnimatorControllerParameterType.Bool) hasIsWadingParam = true;
                    else if (p.nameHash == JumpHash && p.type == AnimatorControllerParameterType.Trigger) hasJumpParam = true;
                    else if (p.nameHash == CastHash && p.type == AnimatorControllerParameterType.Trigger) hasCastParam = true;
                }
            }

            hasCompatibleController = hasSpeedParam || hasIsGroundedParam || hasIsGlidingParam;

            // Prevent store demo combat controllers (e.g., SwordAndShieldStance with 0 params)
            // from cycling into sword attacks or death animations in a zero-combat healing world.
            if (!hasCompatibleController)
            {
                animator.enabled = false;
            }
        }

        private void EnsureBonesCached()
        {
            if (bonesCached) return;

            if (animator != null && animator.isHuman)
            {
                hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                spine = animator.GetBoneTransform(HumanBodyBones.Spine);
                chest = animator.GetBoneTransform(HumanBodyBones.Chest);
                upperChest = animator.GetBoneTransform(HumanBodyBones.UpperChest);
                neck = animator.GetBoneTransform(HumanBodyBones.Neck);
                head = animator.GetBoneTransform(HumanBodyBones.Head);
                leftShoulder = animator.GetBoneTransform(HumanBodyBones.LeftShoulder);
                leftUpperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                leftLowerArm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
                rightShoulder = animator.GetBoneTransform(HumanBodyBones.RightShoulder);
                rightUpperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                rightLowerArm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                leftUpperLeg = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                leftLowerLeg = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
                leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                rightUpperLeg = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                rightLowerLeg = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
                rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            }

            // Name-based fallback for generic / non-humanoid rigs or uninitialized EditMode avatars
            Transform rootSearch = rigRoot != null ? rigRoot : transform;
            if (hips == null) hips = FindBoneByNames(rootSearch, "pelvis", "hips");
            if (spine == null) spine = FindBoneByNames(rootSearch, "spine_01", "spine");
            if (chest == null) chest = FindBoneByNames(rootSearch, "spine_02", "chest");
            if (upperChest == null) upperChest = FindBoneByNames(rootSearch, "spine_03", "upperchest");
            if (neck == null) neck = FindBoneByNames(rootSearch, "neck_01", "neck");
            if (head == null) head = FindBoneByNames(rootSearch, "head");
            if (leftShoulder == null) leftShoulder = FindBoneByNames(rootSearch, "clavicle_l", "leftshoulder", "shoulder_l");
            if (leftUpperArm == null) leftUpperArm = FindBoneByNames(rootSearch, "upperarm_l", "leftupperarm", "arm_l");
            if (leftLowerArm == null) leftLowerArm = FindBoneByNames(rootSearch, "lowerarm_l", "leftlowerarm", "forearm_l");
            if (leftHand == null) leftHand = FindBoneByNames(rootSearch, "hand_l", "lefthand");
            if (rightShoulder == null) rightShoulder = FindBoneByNames(rootSearch, "clavicle_r", "rightshoulder", "shoulder_r");
            if (rightUpperArm == null) rightUpperArm = FindBoneByNames(rootSearch, "upperarm_r", "rightupperarm", "arm_r");
            if (rightLowerArm == null) rightLowerArm = FindBoneByNames(rootSearch, "lowerarm_r", "rightlowerarm", "forearm_r");
            if (rightHand == null) rightHand = FindBoneByNames(rootSearch, "hand_r", "righthand");
            if (leftUpperLeg == null) leftUpperLeg = FindBoneByNames(rootSearch, "thigh_l", "leftupperleg", "upleg_l");
            if (leftLowerLeg == null) leftLowerLeg = FindBoneByNames(rootSearch, "calf_l", "leftlowerleg", "shin_l");
            if (leftFoot == null) leftFoot = FindBoneByNames(rootSearch, "foot_l", "leftfoot");
            if (rightUpperLeg == null) rightUpperLeg = FindBoneByNames(rootSearch, "thigh_r", "rightupperleg", "upleg_r");
            if (rightLowerLeg == null) rightLowerLeg = FindBoneByNames(rootSearch, "calf_r", "rightlowerleg", "shin_r");
            if (rightFoot == null) rightFoot = FindBoneByNames(rootSearch, "foot_r", "rightfoot");

            if (serializedRestCaptured && serializedRestBones != null && serializedRestRotations != null
                && serializedRestBones.Count > 0 && serializedRestBones.Count == serializedRestRotations.Count)
            {
                restLocalRotations.Clear();
                for (int i = 0; i < serializedRestBones.Count; i++)
                {
                    if (serializedRestBones[i] != null && !restLocalRotations.ContainsKey(serializedRestBones[i]))
                    {
                        restLocalRotations[serializedRestBones[i]] = serializedRestRotations[i];
                    }
                }
                hipsRestLocalPosition = serializedHipsRestPosition;
            }
            else
            {
                serializedRestBones.Clear();
                serializedRestRotations.Clear();
                CacheRestPose(hips);
                CacheRestPose(spine);
                CacheRestPose(chest);
                CacheRestPose(upperChest);
                CacheRestPose(neck);
                CacheRestPose(head);
                CacheRestPose(leftShoulder);
                CacheRestPose(leftUpperArm);
                CacheRestPose(leftLowerArm);
                CacheRestPose(leftHand);
                CacheRestPose(rightShoulder);
                CacheRestPose(rightUpperArm);
                CacheRestPose(rightLowerArm);
                CacheRestPose(rightHand);
                CacheRestPose(leftUpperLeg);
                CacheRestPose(leftLowerLeg);
                CacheRestPose(leftFoot);
                CacheRestPose(rightUpperLeg);
                CacheRestPose(rightLowerLeg);
                CacheRestPose(rightFoot);

                if (hips != null)
                {
                    hipsRestLocalPosition = hips.localPosition;
                    serializedHipsRestPosition = hipsRestLocalPosition;
                }

                serializedRestCaptured = restLocalRotations.Count > 0;
            }

            bonesCached = restLocalRotations.Count > 0;
        }

        private void CacheRestPose(Transform bone)
        {
            if (bone != null && !restLocalRotations.ContainsKey(bone))
            {
                restLocalRotations[bone] = bone.localRotation;
                serializedRestBones.Add(bone);
                serializedRestRotations.Add(bone.localRotation);
            }
        }

        // ---------------------------------------------------------------- Staff Mounting

        private void MountStaffPrefab(GameObject staffPrefab)
        {
            EnsureBonesCached();

            Transform mountParent = rightHand;
            if (mountParent == null)
            {
                mountParent = FindBoneByNames(rigRoot != null ? rigRoot : transform, "hand_r", "righthand", "weapon_r", "hand", "weapon");
                // If an inherited store weapon socket was disabled (to hide swords), mount to its active parent hand!
                if (mountParent != null && !mountParent.gameObject.activeInHierarchy && mountParent.parent != null)
                {
                    mountParent = mountParent.parent;
                }
            }
            if (mountParent == null)
            {
                mountParent = transform;
            }

            // Clean any previous mounted staff instance (idempotent across repeated Bind calls)
            Transform existingSocket = mountParent.Find("ResonanceStaffMount");
            if (existingSocket != null)
            {
                SafeDestroy(existingSocket.gameObject);
            }
            if (mountedStaffInstance != null)
            {
                SafeDestroy(mountedStaffInstance);
                mountedStaffInstance = null;
            }

            var socketGo = new GameObject("ResonanceStaffMount");
            Transform socket = socketGo.transform;
            socket.SetParent(mountParent, false);

            // Reuse authored right-hand weapon socket transform if present (keeping our own active socket)
            Transform refWeaponSocket = mountParent.Find("weapon_r");
            if (refWeaponSocket != null)
            {
                socket.localPosition = refWeaponSocket.localPosition;
                socket.localRotation = refWeaponSocket.localRotation;
            }
            else
            {
                socket.localPosition = fallbackHandOffset;
                socket.localRotation = Quaternion.Euler(fallbackHandEuler);
            }

            // Compensate character scaling so a ~1.55m staff maintains consistent proportions
            Vector3 parentScale = mountParent.lossyScale;
            float avgScale = (Mathf.Abs(parentScale.x) + Mathf.Abs(parentScale.y) + Mathf.Abs(parentScale.z)) / 3f;
            if (avgScale > 0.05f)
            {
                float inv = Mathf.Clamp(1f / avgScale, 0.55f, 1.8f);
                socket.localScale = Vector3.one * inv;
            }

            mountedStaffInstance = Instantiate(staffPrefab, socket, false);
            mountedStaffInstance.name = staffPrefab.name;
            mountedStaffInstance.transform.localPosition = Vector3.zero;
            mountedStaffInstance.transform.localRotation = Quaternion.identity;

            // Remove/disable colliders on staff so it never fights CharacterController or camera
            foreach (Collider col in mountedStaffInstance.GetComponentsInChildren<Collider>(true))
            {
                col.enabled = false;
            }

            // Locate or create StaffTipAnchor at crystal center (~0.97m on SM_ResonanceStaff, ~91.5% of local +Y height)
            Transform tip = FindBoneByNames(mountedStaffInstance.transform, "stafftipanchor", "crystaltip", "stafftip", "tip");
            if (tip == null)
            {
                float tipY = defaultStaffTipLocalY;
                MeshFilter staffMf = mountedStaffInstance.GetComponentInChildren<MeshFilter>(true);
                if (staffMf != null && staffMf.sharedMesh != null)
                {
                    float meshTop = staffMf.sharedMesh.bounds.max.y;
                    if (meshTop > 0.4f && meshTop < 2.2f)
                    {
                        tipY = meshTop * 0.915f;
                    }
                }

                var tipGo = new GameObject("StaffTipAnchor");
                tip = tipGo.transform;
                tip.SetParent(mountedStaffInstance.transform, false);
                tip.localPosition = new Vector3(0f, tipY, 0f);
                tip.localRotation = Quaternion.identity;
            }

            StaffTipAnchor = tip;
        }

        private void ResolveOrCreateFallbackTipAnchor()
        {
            Transform existing = FindBoneByNames(transform, "stafftipanchor");
            if (existing != null)
            {
                StaffTipAnchor = existing;
                return;
            }

            Transform anchorParent = rightHand != null ? rightHand : transform;
            var tipGo = new GameObject("StaffTipAnchor");
            tipGo.transform.SetParent(anchorParent, false);
            tipGo.transform.localPosition = rightHand != null
                ? new Vector3(0.08f, 0.0f, 0.45f)
                : new Vector3(0.35f, 1.35f, 0.35f);
            StaffTipAnchor = tipGo.transform;
        }

        // ---------------------------------------------------------------- Rig-Independent Procedural Poses

        private void ApplyProceduralPoseByName(string poseName, float previewStridePhase)
        {
            EnsureBonesCached();
            if (!bonesCached) return;

            if (string.Equals(poseName, "Run", StringComparison.OrdinalIgnoreCase))
            {
                ApplyRunPose(previewStridePhase, 0.92f, 0f);
            }
            else if (string.Equals(poseName, "Glide", StringComparison.OrdinalIgnoreCase))
            {
                ApplyGlidePose(0.5f, 0f, 0f);
            }
            else if (string.Equals(poseName, "Cast", StringComparison.OrdinalIgnoreCase))
            {
                ApplyCastPose(0.5f, 1.0f);
            }
            else
            {
                ApplyIdlePose(0.35f);
            }
        }

        private void ResetTrackedBonesToRest()
        {
            foreach (KeyValuePair<Transform, Quaternion> kv in restLocalRotations)
            {
                if (kv.Key != null)
                {
                    kv.Key.localRotation = kv.Value;
                }
            }
            if (hips != null)
            {
                hips.localPosition = hipsRestLocalPosition;
            }
        }

        private void ApplyIdlePose(float t)
        {
            ResetTrackedBonesToRest();

            float breath = Mathf.Sin(t * 2.1f);
            ApplyCharDelta(spine, new Vector3(breath * 1.4f, 0f, 0f));
            ApplyCharDelta(chest, new Vector3(breath * 1.8f, 0f, 0f));
            ApplyCharDelta(head, new Vector3(-breath * 1.5f, Mathf.Sin(t * 0.7f) * 3.0f, 0f));

            // Tightly adducted relaxed arms out of T-pose: left arm cleanly at side, right arm cradling Resonance Staff upright
            ApplyCharDelta(leftShoulder, new Vector3(0f, 0f, 6f));
            ApplyCharDelta(leftUpperArm, new Vector3(6f + breath * 1.4f, 8f, 68f));
            ApplyCharDelta(leftLowerArm, new Vector3(-22f, 6f, 8f));
            ApplyCharDelta(leftHand, new Vector3(0f, 0f, 4f));

            ApplyCharDelta(rightShoulder, new Vector3(0f, 0f, -5f));
            ApplyCharDelta(rightUpperArm, new Vector3(-10f + breath * 1.2f, -6f, -64f));
            ApplyCharDelta(rightLowerArm, new Vector3(-46f, -4f, -4f));
            ApplyCharDelta(rightHand, new Vector3(-14f, 0f, -24f));

            // Natural relaxed stance
            ApplyCharDelta(leftUpperLeg, new Vector3(-3f, -4f, 3f));
            ApplyCharDelta(leftLowerLeg, new Vector3(5f, 0f, 0f));
            ApplyCharDelta(rightUpperLeg, new Vector3(4f, 5f, -3f));
            ApplyCharDelta(rightLowerLeg, new Vector3(6f, 0f, 0f));
        }

        private void ApplyRunPose(float phase, float speed01, float bankAngleDeg)
        {
            ResetTrackedBonesToRest();

            float s = Mathf.Sin(phase);
            float c = Mathf.Cos(phase);
            float amp = Mathf.Lerp(0.42f, 1.0f, Mathf.Clamp01(speed01));
            float bank = Mathf.Clamp(bankAngleDeg, -maxRunBankDegrees, maxRunBankDegrees) * Mathf.Clamp01(speed01 * 1.4f);

            // Subtle natural vertical bounce coupled to foot-plant cycle (scale- and axis-safe)
            OffsetHipsWorldUp(Mathf.Abs(s) * 0.032f * amp);

            // Lean smoothly INTO turns (-bank on Z tilts +Y toward +X for positive right bank)
            ApplyCharDelta(hips, new Vector3(0f, -s * 5f * amp, s * 2.0f * amp - bank * 0.65f));
            ApplyCharDelta(spine, new Vector3(10f * amp, s * 4f * amp, -bank * 0.35f));
            ApplyCharDelta(chest, new Vector3(5f * amp, s * 4f * amp, 0f));
            ApplyCharDelta(head, new Vector3(-10f * amp, -s * 4f * amp + bank * 0.25f, bank * 0.45f));

            // Tightly adducted natural running arms (zero horizontal T-pose flare; staff held cleanly forward-right)
            ApplyCharDelta(leftShoulder, new Vector3(0f, 0f, 6f));
            ApplyCharDelta(leftUpperArm, new Vector3(20f * s * amp + 4f, 8f, 70f));
            ApplyCharDelta(leftLowerArm, new Vector3(-34f * amp - 14f, 8f, 8f));
            ApplyCharDelta(leftHand, new Vector3(0f, 0f, 6f));

            ApplyCharDelta(rightShoulder, new Vector3(0f, 0f, -5f));
            ApplyCharDelta(rightUpperArm, new Vector3(-12f * s * amp - 10f, -6f, -64f));
            ApplyCharDelta(rightLowerArm, new Vector3(-48f, -4f, -6f));
            ApplyCharDelta(rightHand, new Vector3(-14f, 0f, -26f));

            // Dynamic leg stride coupled to velocity-integrated stridePhase
            float leftHipPitch = -34f * s * amp;
            float rightHipPitch = 34f * s * amp;
            float leftKneeBend = Mathf.Max(6f, (30f + 30f * (-s + 0.35f * c)) * amp);
            float rightKneeBend = Mathf.Max(6f, (30f + 30f * (s - 0.35f * c)) * amp);

            ApplyCharDelta(leftUpperLeg, new Vector3(leftHipPitch, 0f, 2f));
            ApplyCharDelta(leftLowerLeg, new Vector3(leftKneeBend, 0f, 0f));
            ApplyCharDelta(leftFoot, new Vector3(-leftKneeBend * 0.35f, 0f, 0f));

            ApplyCharDelta(rightUpperLeg, new Vector3(rightHipPitch, 0f, -2f));
            ApplyCharDelta(rightLowerLeg, new Vector3(rightKneeBend, 0f, 0f));
            ApplyCharDelta(rightFoot, new Vector3(-rightKneeBend * 0.35f, 0f, 0f));
        }

        private void ApplyGlidePose(float t, float bankAngleDeg, float verticalVel)
        {
            ResetTrackedBonesToRest();

            float sway = Mathf.Sin(t * 2.4f);
            float bank = Mathf.Clamp(bankAngleDeg, -24f, 24f);
            // Pitch tilts nose-up smoothly on updraft climb and aerodynamic forward on descent
            float pitchOffset = Mathf.Clamp(-verticalVel * 3.2f, -14f, 10f);

            ApplyCharDelta(hips, new Vector3(12f + pitchOffset * 0.65f, 0f, sway * 2.4f - bank * 0.72f));
            ApplyCharDelta(spine, new Vector3(8f + pitchOffset * 0.35f, 0f, -bank * 0.28f));
            ApplyCharDelta(chest, new Vector3(5f, 0f, 0f));
            ApplyCharDelta(head, new Vector3(-16f - pitchOffset * 0.55f, bank * 0.35f, -sway * 1.6f + bank * 0.42f));

            // Graceful soaring arm spread reacting smoothly to turn banking and vertical climb/dive
            float wingRollAccent = bank * 0.26f;
            float wingPitchAccent = pitchOffset * 0.45f;
            ApplyCharDelta(leftShoulder, new Vector3(0f, -6f, -4f));
            ApplyCharDelta(leftUpperArm, new Vector3(-10f - wingPitchAccent, -20f, 32f + sway * 3f - wingRollAccent));
            ApplyCharDelta(leftLowerArm, new Vector3(-18f, -10f, 12f));

            ApplyCharDelta(rightShoulder, new Vector3(0f, 6f, 4f));
            ApplyCharDelta(rightUpperArm, new Vector3(-10f - wingPitchAccent, 20f, -32f - sway * 3f - wingRollAccent));
            ApplyCharDelta(rightLowerArm, new Vector3(-22f, 8f, -12f));
            ApplyCharDelta(rightHand, new Vector3(-18f, 0f, -20f));

            // Trailing relaxed aerodynamic legs
            ApplyCharDelta(leftUpperLeg, new Vector3(14f + pitchOffset * 0.35f, 0f, 5f));
            ApplyCharDelta(leftLowerLeg, new Vector3(28f, 0f, 0f));
            ApplyCharDelta(leftFoot, new Vector3(18f, 0f, 0f));

            ApplyCharDelta(rightUpperLeg, new Vector3(24f + pitchOffset * 0.35f, 0f, -5f));
            ApplyCharDelta(rightLowerLeg, new Vector3(44f, 0f, 0f));
            ApplyCharDelta(rightFoot, new Vector3(22f, 0f, 0f));
        }

        private void ApplyCastPose(float t, float weight)
        {
            ResetTrackedBonesToRest();

            float pulse = Mathf.Sin(t * 3.2f) * 1.8f;
            float w = Mathf.Clamp01(weight);

            ApplyCharDelta(spine, new Vector3(-2f * w, 4f * w, 0f));
            ApplyCharDelta(chest, new Vector3(-3f * w, 6f * w, 0f));
            ApplyCharDelta(head, new Vector3(-3f * w, -8f * w, 0f));

            // Left arm tucked naturally at waist-front for serene balance (never sticking sideways!)
            ApplyCharDelta(leftShoulder, new Vector3(0f, 0f, 6f));
            ApplyCharDelta(leftUpperArm, Vector3.Lerp(new Vector3(6f, 8f, 68f), new Vector3(-10f, 12f, 70f), w));
            ApplyCharDelta(leftLowerArm, Vector3.Lerp(new Vector3(-22f, 6f, 8f), new Vector3(-42f, 16f, 10f), w));
            ApplyCharDelta(leftHand, new Vector3(0f, 0f, 6f));

            // Right elbow comfortably lowered beside torso, forearm & staff presented cleanly upright-right away from head!
            ApplyCharDelta(rightShoulder, new Vector3(0f, 0f, Mathf.Lerp(-5f, -4f, w)));
            ApplyCharDelta(rightUpperArm, Vector3.Lerp(new Vector3(-10f, -6f, -64f), new Vector3(-22f + pulse, -4f, -56f), w));
            ApplyCharDelta(rightLowerArm, Vector3.Lerp(new Vector3(-46f, -4f, -4f), new Vector3(-78f, 8f, 34f), w));
            ApplyCharDelta(rightHand, Vector3.Lerp(new Vector3(-14f, 0f, -24f), new Vector3(14f, 10f, -24f), w));

            // Grounded calm stance
            ApplyCharDelta(leftUpperLeg, new Vector3(-8f * w, -5f * w, 4f));
            ApplyCharDelta(leftLowerLeg, new Vector3(10f * w, 0f, 0f));
            ApplyCharDelta(rightUpperLeg, new Vector3(10f * w, 6f * w, -4f));
            ApplyCharDelta(rightLowerLeg, new Vector3(8f * w, 0f, 0f));
        }

        private void ApplyAirbornePose(float t, float verticalVel, float takeoffStretch01)
        {
            ResetTrackedBonesToRest();

            float subtle = Mathf.Sin(t * 3f) * 2f;
            float rise01 = Mathf.Clamp01((verticalVel + 0.5f) / 6.5f);
            float fall01 = Mathf.Clamp01((-verticalVel - 0.5f) / 7.5f);
            float stretch = Mathf.Clamp01(Mathf.Max(takeoffStretch01, rise01 * 0.85f));

            // Subtle upward launch stretch right after jump takeoff
            OffsetHipsWorldUp(0.032f * stretch);

            float spinePitch = Mathf.Lerp(6f, -4f, stretch) + fall01 * 5f;
            ApplyCharDelta(hips, new Vector3(-3f * stretch + fall01 * 4f, 0f, -Mathf.Clamp(smoothedBankDeg, -8f, 8f) * 0.45f));
            ApplyCharDelta(spine, new Vector3(spinePitch, 0f, 0f));
            ApplyCharDelta(head, new Vector3(-spinePitch * 0.55f, 0f, 0f));

            ApplyCharDelta(leftUpperArm, new Vector3(-18f - 10f * stretch, 12f, 42f - 12f * fall01 + subtle));
            ApplyCharDelta(leftLowerArm, new Vector3(-32f + 10f * stretch, 0f, 6f));
            ApplyCharDelta(rightUpperArm, new Vector3(-22f - 8f * stretch, -12f, -40f + 10f * fall01 - subtle));
            ApplyCharDelta(rightLowerArm, new Vector3(-42f + 8f * stretch, -8f, -6f));

            // Lead knee tucks crisply on takeoff, trailing leg stretches down, then both open gracefully for touchdown
            ApplyCharDelta(leftUpperLeg, new Vector3(-18f - 14f * stretch + 10f * fall01, 0f, 4f));
            ApplyCharDelta(leftLowerLeg, new Vector3(38f + 18f * stretch - 12f * fall01, 0f, 0f));
            ApplyCharDelta(leftFoot, new Vector3(12f * stretch - 6f * fall01, 0f, 0f));

            ApplyCharDelta(rightUpperLeg, new Vector3(10f + 8f * stretch - 16f * fall01, 0f, -4f));
            ApplyCharDelta(rightLowerLeg, new Vector3(24f - 12f * stretch + 8f * fall01, 0f, 0f));
            ApplyCharDelta(rightFoot, new Vector3(16f * stretch, 0f, 0f));
        }

        private void ApplyLandingRecoilOverlay()
        {
            if (landingRecoilTimer <= 0.0001f || landingRecoilStrength <= 0.001f) return;

            float duration = Mathf.Max(0.05f, landingRecoilDuration);
            float u = 1f - Mathf.Clamp01(landingRecoilTimer / duration);
            // Fast impact compression peaking around ~0.055s, followed by smooth spring rebound over remaining 0.125s
            float recoil = Mathf.Sin(Mathf.Pow(u, 0.7f) * Mathf.PI) * landingRecoilStrength;
            if (recoil <= 0.001f) return;

            OffsetHipsWorldUp(-0.095f * recoil);
            AddCharDelta(spine, new Vector3(9f * recoil, 0f, 0f));
            AddCharDelta(chest, new Vector3(5f * recoil, 0f, 0f));
            AddCharDelta(head, new Vector3(-8f * recoil, 0f, 0f));

            AddCharDelta(leftUpperLeg, new Vector3(-18f * recoil, 0f, 2f * recoil));
            AddCharDelta(leftLowerLeg, new Vector3(34f * recoil, 0f, 0f));
            AddCharDelta(leftFoot, new Vector3(-12f * recoil, 0f, 0f));

            AddCharDelta(rightUpperLeg, new Vector3(-18f * recoil, 0f, -2f * recoil));
            AddCharDelta(rightLowerLeg, new Vector3(34f * recoil, 0f, 0f));
            AddCharDelta(rightFoot, new Vector3(-12f * recoil, 0f, 0f));

            AddCharDelta(leftUpperArm, new Vector3(6f * recoil, 0f, -6f * recoil));
            AddCharDelta(rightUpperArm, new Vector3(4f * recoil, 0f, 5f * recoil));
        }

        private void OffsetHipsWorldUp(float worldMeters)
        {
            if (hips == null || Mathf.Abs(worldMeters) < 1e-5f) return;
            Transform rootRef = rigRoot != null ? rigRoot : transform;
            Vector3 worldDelta = rootRef.up * worldMeters;
            if (hips.parent != null)
            {
                hips.localPosition += hips.parent.InverseTransformVector(worldDelta);
            }
            else
            {
                hips.localPosition += worldDelta;
            }
        }

        private void AddCharDelta(Transform bone, Vector3 charEulerDeg)
        {
            if (bone == null || charEulerDeg.sqrMagnitude < 1e-6f) return;
            Transform rootRef = rigRoot != null ? rigRoot : transform;
            Quaternion deltaWorld = rootRef.rotation * Quaternion.Euler(charEulerDeg) * Quaternion.Inverse(rootRef.rotation);
            bone.rotation = deltaWorld * bone.rotation;
        }

        private void BlendAdditiveCastArmAccent(float weight)
        {
            if (weight <= 0.001f) return;
            Transform rootRef = rigRoot != null ? rigRoot : transform;
            if (rightUpperArm != null)
            {
                Quaternion delta = rootRef.rotation * Quaternion.Euler(-38f * weight, -12f * weight, 16f * weight) * Quaternion.Inverse(rootRef.rotation);
                rightUpperArm.rotation = delta * rightUpperArm.rotation;
            }
            if (rightLowerArm != null)
            {
                Quaternion delta = rootRef.rotation * Quaternion.Euler(-16f * weight, 0f, 0f) * Quaternion.Inverse(rootRef.rotation);
                rightLowerArm.rotation = delta * rightLowerArm.rotation;
            }
        }

        private void ApplyCharDelta(Transform bone, Vector3 charEulerDeg)
        {
            if (bone == null || !restLocalRotations.TryGetValue(bone, out Quaternion restLocal)) return;
            bone.localRotation = restLocal;
            if (charEulerDeg.sqrMagnitude < 1e-6f) return;

            Transform rootRef = rigRoot != null ? rigRoot : transform;
            Quaternion deltaWorld = rootRef.rotation * Quaternion.Euler(charEulerDeg) * Quaternion.Inverse(rootRef.rotation);
            bone.rotation = deltaWorld * bone.rotation;
        }

        private static Transform FindBoneByNames(Transform root, params string[] candidates)
        {
            if (root == null) return null;
            Transform[] all = root.GetComponentsInChildren<Transform>(true);

            // Exact case-insensitive match first
            for (int c = 0; c < candidates.Length; c++)
            {
                string want = candidates[c];
                for (int i = 0; i < all.Length; i++)
                {
                    if (string.Equals(all[i].name, want, StringComparison.OrdinalIgnoreCase))
                    {
                        return all[i];
                    }
                }
            }

            // Substring match fallback
            for (int c = 0; c < candidates.Length; c++)
            {
                string want = candidates[c];
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i].name.IndexOf(want, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return all[i];
                    }
                }
            }

            return null;
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
