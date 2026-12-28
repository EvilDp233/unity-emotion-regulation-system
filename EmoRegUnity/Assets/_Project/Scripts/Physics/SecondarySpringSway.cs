using System;
using System.Collections.Generic;
using UnityEngine;

namespace EmoReg
{
    /// <summary>
    /// Lightweight damped-spring secondary-motion driver for cape, hair, ribbon, or staff tassel bones.
    /// Automatically discovers cloak/hair/tassel bone chains if none are explicitly assigned,
    /// and reacts smoothly in LateUpdate to horizontal velocity, turning yaw rate, jumping/falling, gliding, and breeze.
    /// </summary>
    public sealed class SecondarySpringSway : MonoBehaviour
    {
        [Header("Target Bones (Auto-Discovered If Empty)")]
        public Transform[] boneChain;

        [Header("Spring & Response Tuning")]
        public float stiffness = 36f;
        public float damping = 6.2f;
        public float maxAngleDegrees = 32f;
        public float velocityInfluence = 3.8f;
        public float turnInfluence = 0.085f;
        public float verticalInfluence = 2.6f;
        public float glideFlutterBonus = 18f;
        public float ambientBreezeStrength = 3.2f;

        public float MaxActiveSpringAngleDeg { get; private set; }
        public bool HasRestPoseCached { get; private set; }

        private ThirdPersonMotor motor;
        private Transform referenceRoot;
        private bool initialized;

        private Vector3 prevWorldPos;
        private float prevYaw;
        private float simClock;
        private Quaternion[] restLocalRotations;
        private Vector2[] springAnglesDeg;   // x = pitch backward/forward in root space, y = roll side sway in root space
        private Vector2[] springVelocities;

        private static readonly string[] AutoBoneKeywords =
        {
            "cloakbone", "cape", "cloak", "hairbone", "ponytail", "tassel", "ribbon", "scarf"
        };

        public void BindMotor(ThirdPersonMotor targetMotor)
        {
            motor = targetMotor;
            if (motor != null)
            {
                referenceRoot = motor.transform;
            }
        }

        public void ConfigureChain(Transform[] bones)
        {
            RestoreRestPose();
            boneChain = bones;
            initialized = false;
            HasRestPoseCached = false;
            InitializeChains();
        }

        private void Awake()
        {
            InitializeChains();
        }

        private void OnEnable()
        {
            if (!initialized || !HasRestPoseCached)
            {
                InitializeChains();
            }
            if (referenceRoot != null)
            {
                prevWorldPos = referenceRoot.position;
                prevYaw = referenceRoot.eulerAngles.y;
            }
        }

        private void OnDisable()
        {
            RestoreRestPose();
            MaxActiveSpringAngleDeg = 0f;
        }

        /// <summary>
        /// Advances the damped-spring simulation by a single fixed step and applies the pose cleanly
        /// from cached rest rotations. Safe in both PlayMode and deterministic EditMode verification/captures.
        /// </summary>
        public void SimulateStep(float dt, Vector3 linearVelocityWS, float yawRateDegPerSec, bool isGliding = false)
        {
            if (!initialized || (boneChain != null && boneChain.Length > 0
                && (!HasRestPoseCached || restLocalRotations == null || restLocalRotations.Length != boneChain.Length)))
            {
                InitializeChains();
            }

            if (boneChain == null || boneChain.Length == 0 || referenceRoot == null)
            {
                MaxActiveSpringAngleDeg = 0f;
                return;
            }

            StepSpringCore(dt, linearVelocityWS, yawRateDegPerSec, isGliding);
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying) return;
            if (!initialized) InitializeChains();
            if (boneChain == null || boneChain.Length == 0 || referenceRoot == null)
            {
                MaxActiveSpringAngleDeg = 0f;
                return;
            }

            float dt = Mathf.Min(Time.deltaTime, 0.04f);
            if (dt <= 0.0001f)
            {
                RestoreRestPose();
                ApplyCurrentSpringRotations();
                return;
            }

            // 1. Sample linear & angular motion (uses ThirdPersonMotor if available, with transform delta fallback)
            Vector3 worldPos = referenceRoot.position;
            Vector3 worldVel = (worldPos - prevWorldPos) / dt;
            if (motor != null)
            {
                worldVel.x = motor.HorizontalVelocity.x;
                worldVel.z = motor.HorizontalVelocity.z;
            }

            float currentYaw = referenceRoot.eulerAngles.y;
            float yawRate = Mathf.DeltaAngle(prevYaw, currentYaw) / dt;

            prevWorldPos = worldPos;
            prevYaw = currentYaw;

            bool isGliding = motor != null && motor.IsGliding;
            StepSpringCore(dt, worldVel, yawRate, isGliding);
        }

        private void StepSpringCore(float rawDt, Vector3 linearVelocityWS, float yawRateDegPerSec, bool isGliding)
        {
            // Reset every bone to its cached bind/rest localRotation BEFORE computing/applying damped spring rotation
            // so rotations NEVER accumulate frame-over-frame into sideways crumpling.
            RestoreRestPose();

            float dt = Mathf.Min(rawDt, 0.04f);
            if (dt <= 0.0001f)
            {
                ApplyCurrentSpringRotations();
                return;
            }

            simClock += dt;

            Vector3 localVel = referenceRoot.InverseTransformDirection(linearVelocityWS);

            // Compute desired character-space sway angles (pitch = trailing behind back, roll = centrifugal turn lag)
            float forwardSpeed = localVel.z;
            float sideSpeed = localVel.x;
            float vertSpeed = localVel.y;

            float baseBackLift = Mathf.Clamp(forwardSpeed * velocityInfluence, -4f, maxAngleDegrees * 0.85f);
            // Falling lifts the cape/hair gently backward-upward; jumping pulls it lightly toward rest without leg-clipping
            baseBackLift += Mathf.Clamp(-vertSpeed * verticalInfluence, -4f, 16f);
            if (isGliding)
            {
                baseBackLift = Mathf.Max(baseBackLift, glideFlutterBonus);
            }

            float maxRollDeg = maxAngleDegrees * 0.55f;
            float baseSideSwing = Mathf.Clamp(-sideSpeed * velocityInfluence * 0.55f - yawRateDegPerSec * turnInfluence, -maxRollDeg, maxRollDeg);

            float t = simClock;
            float flutterFreq = isGliding ? 8.5f : (forwardSpeed > 2.5f ? 6.2f : 2.1f);
            float flutterAmp = isGliding ? 5.2f : (forwardSpeed > 2.5f ? 3.2f : ambientBreezeStrength);

            Quaternion rootRot = referenceRoot.rotation;
            Quaternion invRootRot = Quaternion.Inverse(rootRot);
            float maxActiveAngle = 0f;

            for (int i = 0; i < boneChain.Length; i++)
            {
                Transform bone = boneChain[i];
                if (bone == null) continue;

                // Cascading parent-child bones use balanced progressive weights so tip curves smoothly without over-curling
                float chainWeight = boneChain.Length > 1
                    ? Mathf.Lerp(0.45f, 0.72f, i / (float)(boneChain.Length - 1))
                    : 1.0f;
                float phase = t * flutterFreq - i * 0.72f;

                float targetPitch = (baseBackLift + Mathf.Sin(phase) * flutterAmp) * chainWeight;
                float targetRoll = (baseSideSwing + Mathf.Cos(phase * 0.82f) * flutterAmp * 0.45f) * chainWeight;

                // Strictly clamp pitch backward-only ([-4, maxAngleDegrees]) so cloak never clips forward into torso/legs
                Vector2 targetAngle = new Vector2(
                    Mathf.Clamp(targetPitch, -4f, maxAngleDegrees),
                    Mathf.Clamp(targetRoll, -maxRollDeg, maxRollDeg));

                Vector2 accel = (targetAngle - springAnglesDeg[i]) * stiffness - springVelocities[i] * damping;
                springVelocities[i] += accel * dt;
                springAnglesDeg[i] += springVelocities[i] * dt;

                // Enforce backward-only pitch bounds and gentle roll bounds
                if (springAnglesDeg[i].x < -4f)
                {
                    springAnglesDeg[i].x = -4f;
                    if (springVelocities[i].x < 0f) springVelocities[i].x = 0f;
                }
                else if (springAnglesDeg[i].x > maxAngleDegrees)
                {
                    springAnglesDeg[i].x = maxAngleDegrees;
                    if (springVelocities[i].x > 0f) springVelocities[i].x = 0f;
                }

                if (springAnglesDeg[i].y < -maxRollDeg)
                {
                    springAnglesDeg[i].y = -maxRollDeg;
                    if (springVelocities[i].y < 0f) springVelocities[i].y = 0f;
                }
                else if (springAnglesDeg[i].y > maxRollDeg)
                {
                    springAnglesDeg[i].y = maxRollDeg;
                    if (springVelocities[i].y > 0f) springVelocities[i].y = 0f;
                }

                float mag = springAnglesDeg[i].magnitude;
                if (mag > maxAngleDegrees)
                {
                    springAnglesDeg[i] = springAnglesDeg[i].normalized * maxAngleDegrees;
                    springAnglesDeg[i].x = Mathf.Clamp(springAnglesDeg[i].x, -4f, maxAngleDegrees);
                    springVelocities[i] *= 0.5f;
                    mag = springAnglesDeg[i].magnitude;
                }

                if (mag > maxActiveAngle)
                {
                    maxActiveAngle = mag;
                }

                // Positive +X in character space swings a downward-hanging (-Y) cloak cleanly BACKWARD (-Z)
                Quaternion deltaWorld = rootRot * Quaternion.Euler(springAnglesDeg[i].x, 0f, springAnglesDeg[i].y) * invRootRot;
                bone.rotation = deltaWorld * bone.rotation;
            }

            MaxActiveSpringAngleDeg = maxActiveAngle;
        }

        private void RestoreRestPose()
        {
            if (boneChain == null || restLocalRotations == null) return;
            int n = Mathf.Min(boneChain.Length, restLocalRotations.Length);
            for (int i = 0; i < n; i++)
            {
                if (boneChain[i] != null)
                {
                    boneChain[i].localRotation = restLocalRotations[i];
                }
            }
        }

        private void ApplyCurrentSpringRotations()
        {
            if (boneChain == null || springAnglesDeg == null || referenceRoot == null) return;
            Quaternion rootRot = referenceRoot.rotation;
            Quaternion invRootRot = Quaternion.Inverse(rootRot);
            float maxActiveAngle = 0f;

            for (int i = 0; i < boneChain.Length; i++)
            {
                Transform bone = boneChain[i];
                if (bone == null || i >= springAnglesDeg.Length) continue;
                float mag = springAnglesDeg[i].magnitude;
                if (mag > maxActiveAngle) maxActiveAngle = mag;
                Quaternion deltaWorld = rootRot * Quaternion.Euler(springAnglesDeg[i].x, 0f, springAnglesDeg[i].y) * invRootRot;
                bone.rotation = deltaWorld * bone.rotation;
            }

            MaxActiveSpringAngleDeg = maxActiveAngle;
        }

        private void InitializeChains()
        {
            if (motor == null)
            {
                motor = GetComponentInParent<ThirdPersonMotor>();
            }
            referenceRoot = motor != null ? motor.transform : transform;

            if (boneChain == null || boneChain.Length == 0)
            {
                boneChain = AutoDiscoverBoneChain();
            }

            int count = boneChain != null ? boneChain.Length : 0;
            springAnglesDeg = new Vector2[count];
            springVelocities = new Vector2[count];
            restLocalRotations = new Quaternion[count];

            int validCount = 0;
            for (int i = 0; i < count; i++)
            {
                if (boneChain[i] != null)
                {
                    restLocalRotations[i] = boneChain[i].localRotation;
                    validCount++;
                }
                else
                {
                    restLocalRotations[i] = Quaternion.identity;
                }
            }

            HasRestPoseCached = validCount > 0;
            MaxActiveSpringAngleDeg = 0f;
            simClock = 0f;

            prevWorldPos = referenceRoot.position;
            prevYaw = referenceRoot.eulerAngles.y;
            initialized = true;
        }

        private Transform[] AutoDiscoverBoneChain()
        {
            var found = new List<Transform>(8);

            // Case 1: Attached directly to a secondary-motion bone (e.g., CloakBone01 -> CloakBone02 -> CloakBone03)
            if (MatchesKeyword(transform.name))
            {
                CollectLinearChain(transform, found);
                return found.ToArray();
            }

            // Case 2: Attached to character/staff root — search descendants for cloak/cape/hair/tassel bones
            Transform[] all = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (t == transform) continue;
                // Skip pure SkinnedMeshRenderer / MeshRenderer visual nodes (only animate skeleton joints)
                if (t.GetComponent<Renderer>() != null) continue;
                if (MatchesKeyword(t.name) && !found.Contains(t))
                {
                    found.Add(t);
                }
            }

            // Sort hierarchically (shallowest parent first) so top-down rotation feels smooth
            found.Sort((a, b) => GetDepth(a).CompareTo(GetDepth(b)));
            return found.ToArray();
        }

        private static void CollectLinearChain(Transform start, List<Transform> results)
        {
            Transform cur = start;
            int guard = 0;
            while (cur != null && guard++ < 12)
            {
                if (cur.GetComponent<Renderer>() == null)
                {
                    results.Add(cur);
                }
                Transform next = null;
                for (int i = 0; i < cur.childCount; i++)
                {
                    Transform ch = cur.GetChild(i);
                    if (ch.GetComponent<Renderer>() == null)
                    {
                        next = ch;
                        break;
                    }
                }
                cur = next;
            }
        }

        private static bool MatchesKeyword(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            for (int i = 0; i < AutoBoneKeywords.Length; i++)
            {
                if (name.IndexOf(AutoBoneKeywords[i], StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        private static int GetDepth(Transform t)
        {
            int d = 0;
            while (t != null && t.parent != null)
            {
                d++;
                t = t.parent;
            }
            return d;
        }
    }
}
