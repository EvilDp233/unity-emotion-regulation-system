using System;
using System.Collections.Generic;
using UnityEngine;

namespace EmoReg
{
    /// <summary>
    /// Damped harmonic pendulum physics for hanging wooden/stone lanterns.
    /// Automatically binds child transform named "LanternPivot" (or falls back to self) so the post stays solid
    /// while the suspended lantern sways organically with meadow wind, player proximity bumps, and magic wind pulses.
    /// </summary>
    public sealed class SwayingLanternPhysics : MonoBehaviour
    {
        private static readonly List<SwayingLanternPhysics> ActiveLanterns = new List<SwayingLanternPhysics>(32);

        [Header("Target Pivot")]
        public Transform lanternPivot;

        [Header("Pendulum Spring Parameters")]
        public float stiffness = 18.0f;
        public float damping = 2.4f;
        public float maxSwingAngle = 28f;

        [Header("Ambient Wind & Player Bump")]
        public float windTorqueStrength = 16f;
        public float windFrequency = 0.72f;
        public float playerBumpRadius = 1.35f;
        public float playerBumpImpulse = 34f;

        private Quaternion restLocalRotation = Quaternion.identity;
        private bool pivotInitialized;
        private Vector2 swingAnglesDeg;     // x = local X pitch, y = local Z roll
        private Vector2 swingVelocityDeg;
        private float windPhaseOffset;

        private ThirdPersonMotor cachedPlayer;
        private float playerScanTimer;
        private float bumpCooldown;

        /// <summary>
        /// Broadcasts a radial wind/magic impulse (e.g., Zephyr Bloom) to all active hanging lanterns within radius.
        /// </summary>
        public static void NotifyWindPulse(Vector3 origin, float radius, float impulse)
        {
            if (radius <= 0.01f || Mathf.Abs(impulse) < 0.0001f) return;

            for (int i = ActiveLanterns.Count - 1; i >= 0; i--)
            {
                SwayingLanternPhysics lantern = ActiveLanterns[i];
                if (lantern == null)
                {
                    ActiveLanterns.RemoveAt(i);
                    continue;
                }
                if (!lantern.isActiveAndEnabled) continue;

                lantern.EnsurePivotBound();
                Vector3 pivotPos = lantern.lanternPivot.position;
                Vector3 delta = pivotPos - origin;
                delta.y = 0f;
                float dist = delta.magnitude;
                if (dist > radius) continue;

                float falloff = 1f - (dist / radius);
                falloff *= falloff;
                Vector3 pushDir = dist > 0.01f ? (delta / dist) : lantern.transform.forward;
                lantern.ApplyImpulse(pushDir, impulse * falloff * 26f);
            }
        }

        private void Awake()
        {
            EnsurePivotBound();
        }

        private void OnEnable()
        {
            EnsurePivotBound();
            if (!ActiveLanterns.Contains(this))
            {
                ActiveLanterns.Add(this);
            }
        }

        private void OnDisable()
        {
            ActiveLanterns.Remove(this);
        }

        public void ApplyImpulse(Vector3 worldPushDirection, float angularImpulseDegPerSec)
        {
            EnsurePivotBound();
            if (lanternPivot == null) return;

            Transform spaceRef = lanternPivot.parent != null ? lanternPivot.parent : transform;
            Vector3 localPush = spaceRef.InverseTransformDirection(worldPushDirection);
            localPush.y = 0f;
            if (localPush.sqrMagnitude < 0.0001f) localPush = Vector3.forward;
            localPush.Normalize();

            // Pushing +Z swings lantern bottom forward (+X rotation); pushing +X swings lantern bottom right (-Z rotation)
            float clampedImpulse = Mathf.Clamp(angularImpulseDegPerSec, -140f, 140f);
            swingVelocityDeg.x += localPush.z * clampedImpulse;
            swingVelocityDeg.y -= localPush.x * clampedImpulse;
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            EnsurePivotBound();
            if (lanternPivot == null) return;

            float dt = Mathf.Min(Time.deltaTime, 0.04f);
            if (dt <= 0f) return;

            if (bumpCooldown > 0f)
            {
                bumpCooldown = Mathf.Max(0f, bumpCooldown - dt);
            }

            // 1. Ambient multi-frequency breeze torque (spatially phased across the world)
            float t = Time.time * windFrequency + windPhaseOffset;
            float gust = 0.65f + 0.35f * Mathf.Sin(t * 0.43f + 1.3f);
            Vector2 windTorque = new Vector2(
                (Mathf.Sin(t * 1.15f) * 0.72f + Mathf.Sin(t * 2.41f + 0.8f) * 0.28f) * windTorqueStrength * gust,
                (Mathf.Cos(t * 0.92f + 0.5f) * 0.68f + Mathf.Sin(t * 1.97f) * 0.32f) * windTorqueStrength * 0.75f * gust);

            // 2. Gentle player proximity bump reaction
            CheckPlayerBump(dt);

            // 3. Damped harmonic pendulum integration
            Vector2 accel = -stiffness * swingAnglesDeg - damping * swingVelocityDeg + windTorque;
            swingVelocityDeg += accel * dt;
            swingAnglesDeg += swingVelocityDeg * dt;

            float mag = swingAnglesDeg.magnitude;
            if (mag > maxSwingAngle)
            {
                swingAnglesDeg = (swingAnglesDeg / mag) * maxSwingAngle;
                swingVelocityDeg *= 0.55f;
            }

            lanternPivot.localRotation = restLocalRotation * Quaternion.Euler(swingAnglesDeg.x, 0f, swingAnglesDeg.y);
        }

        private void CheckPlayerBump(float dt)
        {
            if (bumpCooldown > 0f) return;

            if (cachedPlayer == null)
            {
                playerScanTimer -= dt;
                if (playerScanTimer <= 0f)
                {
                    playerScanTimer = 1.25f;
                    cachedPlayer = FindFirstObjectByType<ThirdPersonMotor>();
                }
                return;
            }

            Vector3 lanternWorld = lanternPivot.position;
            Vector3 playerCenter = cachedPlayer.transform.position + Vector3.up * 1.15f;
            Vector3 diff = lanternWorld - playerCenter;
            float distSq = diff.sqrMagnitude;
            if (distSq > playerBumpRadius * playerBumpRadius) return;

            float playerSpeed = cachedPlayer.HorizontalVelocity.magnitude;
            if (playerSpeed < 0.25f) return;

            float dist = Mathf.Sqrt(distSq);
            float proximity = 1f - (dist / Mathf.Max(0.1f, playerBumpRadius));
            Vector3 pushDir = (cachedPlayer.HorizontalVelocity.normalized * 0.65f + new Vector3(diff.x, 0f, diff.z).normalized * 0.35f).normalized;
            ApplyImpulse(pushDir, playerBumpImpulse * Mathf.Clamp01(playerSpeed / 4.5f) * Mathf.Clamp01(proximity + 0.3f));
            bumpCooldown = 0.36f;
        }

        private void EnsurePivotBound()
        {
            if (pivotInitialized && lanternPivot != null) return;

            if (lanternPivot == null)
            {
                lanternPivot = FindChildByName(transform, "LanternPivot");
                if (lanternPivot == null) lanternPivot = FindChildContains(transform, "lanternpivot");
                if (lanternPivot == null) lanternPivot = FindChildContains(transform, "lantern_pivot");
                if (lanternPivot == null) lanternPivot = transform;
            }

            restLocalRotation = lanternPivot.localRotation;
            Vector3 pos = transform.position;
            windPhaseOffset = pos.x * 0.13f + pos.z * 0.09f;
            pivotInitialized = true;
        }

        private static Transform FindChildByName(Transform root, string exactName)
        {
            Transform[] children = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < children.Length; i++)
            {
                if (string.Equals(children[i].name, exactName, StringComparison.Ordinal))
                {
                    return children[i];
                }
            }
            return null;
        }

        private static Transform FindChildContains(Transform root, string lowerSubstring)
        {
            Transform[] children = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < children.Length; i++)
            {
                if (children[i].name.IndexOf(lowerSubstring, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return children[i];
                }
            }
            return null;
        }
    }
}
