using System.Collections.Generic;
using UnityEngine;

namespace EmoReg
{
    /// <summary>
    /// Buoyancy height, wave-slope tilt, and spring-tethered drift physics for Dusk Lake floating wish lanterns.
    /// SampleWaterHeight(...) matches EmoReg_StylizedWater.shader's Hash21/ValueNoise swell & ripple drift
    /// so lanterns ride the visible stylized water surface organically and respond to Zephyr pulses or player wading.
    /// </summary>
    public sealed class LakeFloatingLantern : MonoBehaviour
    {
        private static readonly List<LakeFloatingLantern> ActiveLanterns = new List<LakeFloatingLantern>(24);

        [Header("Water Surface & Buoyancy")]
        public float waterLevel = 12.6f;
        public float floatHeightOffset = 0.0f;
        public float verticalStiffness = 22f;
        public float verticalDamping = 4.2f;
        public float waveTiltStrength = 2.6f;
        public float maxTiltDegrees = 16f;

        [Header("Soft Tether & Drift")]
        public float tetherStiffness = 1.45f;
        public float horizontalDamping = 1.9f;
        public float maxDriftRadius = 2.4f;
        public float yawDriftSpeed = 7.5f;

        [Header("Player Wading Wake")]
        public float wadeWakeRadius = 2.8f;
        public float wadeWakeImpulse = 1.4f;

        private Vector2 homeXZ;
        private bool homeInitialized;
        private Vector2 currentXZ;
        private Vector2 horizontalVelocity;
        private float currentY;
        private float verticalVelocity;
        private float baseYaw;
        private float yawPhase;

        private ThirdPersonMotor cachedPlayer;
        private float playerScanTimer;

        /// <summary>
        /// Samples stylized water surface height matching EmoReg_StylizedWater.shader's vertex swell
        /// (_WaveSpeed = 0.45, posWS.xz * 0.09 + (t*0.3, t*0.2)) plus gentle surface ripple bobbing.
        /// </summary>
        public static float SampleWaterHeight(float x, float z, float time, float baseWaterLevel = 12.6f)
        {
            const float waveSpeed = 0.45f;
            const float waveScale = 0.16f;
            float t = time * waveSpeed;

            // Matches vertex shader: (ValueNoise(posWS.xz * 0.09 + float2(t * 0.3, t * 0.2)) - 0.5) * 0.06
            float swell = (ValueNoise(x * 0.09f + t * 0.3f, z * 0.09f + t * 0.2f) - 0.5f) * 0.06f;

            // Matching fragment ripple drift layers (uv1 & uv2) for gentle buoyant bob & tilt response
            float r1 = ValueNoise(x * waveScale + t * 0.36f, z * waveScale + t * 0.22f) - 0.5f;
            float r2 = ValueNoise(x * (waveScale * 1.48f) - t * 0.28f + 41.2f, z * (waveScale * 1.48f) + t * 0.31f + 17.8f) - 0.5f;
            float ripple = (r1 + r2) * 0.036f;

            return baseWaterLevel + swell + ripple;
        }

        /// <summary>
        /// Broadcasts a water-surface impulse (e.g., Zephyr Bloom wind wave or shore ripple) to floating wish lanterns.
        /// Lanterns glide outward with a gentle bob and softly spring back toward their homeXZ tether.
        /// </summary>
        public static void NotifyWaterPulse(Vector3 origin, float radius, float impulse)
        {
            if (radius <= 0.01f || Mathf.Abs(impulse) < 0.0001f) return;

            for (int i = ActiveLanterns.Count - 1; i >= 0; i--)
            {
                LakeFloatingLantern lantern = ActiveLanterns[i];
                if (lantern == null)
                {
                    ActiveLanterns.RemoveAt(i);
                    continue;
                }
                if (!lantern.isActiveAndEnabled) continue;

                lantern.EnsureInitialized();
                Vector2 delta = lantern.currentXZ - new Vector2(origin.x, origin.z);
                float dist = delta.magnitude;
                if (dist > radius) continue;

                float falloff = 1f - (dist / radius);
                falloff *= falloff;
                Vector2 pushDir = dist > 0.01f ? (delta / dist) : new Vector2(1f, 0f);
                float strength = Mathf.Clamp(impulse * falloff, -5f, 5f);

                lantern.horizontalVelocity += pushDir * (strength * 1.65f);
                lantern.verticalVelocity += Mathf.Abs(strength) * 0.38f;
            }
        }

        public void SetHomePosition(Vector2 xz)
        {
            homeXZ = xz;
            currentXZ = xz;
            homeInitialized = true;
        }

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnEnable()
        {
            EnsureInitialized();
            if (!ActiveLanterns.Contains(this))
            {
                ActiveLanterns.Add(this);
            }
        }

        private void OnDisable()
        {
            ActiveLanterns.Remove(this);
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            EnsureInitialized();

            float dt = Mathf.Min(Time.deltaTime, 0.04f);
            if (dt <= 0f) return;

            float time = Time.time;

            // 1. Subtle player wading wake when player walks nearby in Dusk Lake
            ApplyPlayerWakeIfNearby(dt);

            // 2. Soft horizontal spring tether back to homeXZ (never drifts into shore or pier posts)
            Vector2 driftOffset = currentXZ - homeXZ;
            Vector2 gentleCurrent = new Vector2(
                Mathf.Sin(time * 0.31f + yawPhase) * 0.14f,
                Mathf.Cos(time * 0.27f + yawPhase * 1.3f) * 0.14f);

            Vector2 horizAccel = -driftOffset * tetherStiffness - horizontalVelocity * horizontalDamping + gentleCurrent;
            horizontalVelocity += horizAccel * dt;
            currentXZ += horizontalVelocity * dt;

            Vector2 clampedOffset = currentXZ - homeXZ;
            if (clampedOffset.magnitude > maxDriftRadius)
            {
                currentXZ = homeXZ + clampedOffset.normalized * maxDriftRadius;
                horizontalVelocity *= 0.6f;
            }

            // 3. Buoyant vertical spring tracking SampleWaterHeight
            float targetY = SampleWaterHeight(currentXZ.x, currentXZ.y, time, waterLevel) + floatHeightOffset;
            float vertAccel = (targetY - currentY) * verticalStiffness - verticalVelocity * verticalDamping;
            verticalVelocity += vertAccel * dt;
            currentY += verticalVelocity * dt;

            transform.position = new Vector3(currentXZ.x, currentY, currentXZ.y);

            // 4. Wave-slope tilt normal via finite differences + slow serene yaw rotation
            const float eps = 0.45f;
            float hX = SampleWaterHeight(currentXZ.x + eps, currentXZ.y, time, waterLevel);
            float hZ = SampleWaterHeight(currentXZ.x, currentXZ.y + eps, time, waterLevel);
            float dX = (hX - (targetY - floatHeightOffset)) / eps;
            float dZ = (hZ - (targetY - floatHeightOffset)) / eps;

            // Add subtle lean from horizontal push velocity
            float tiltX = Mathf.Clamp((dZ * waveTiltStrength - horizontalVelocity.y * 0.08f) * Mathf.Rad2Deg, -maxTiltDegrees, maxTiltDegrees);
            float tiltZ = Mathf.Clamp((-dX * waveTiltStrength + horizontalVelocity.x * 0.08f) * Mathf.Rad2Deg, -maxTiltDegrees, maxTiltDegrees);

            baseYaw += yawDriftSpeed * dt;
            Quaternion targetRot = Quaternion.Euler(tiltX, baseYaw, tiltZ);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 1f - Mathf.Exp(-6f * dt));
        }

        private void ApplyPlayerWakeIfNearby(float dt)
        {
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

            if (!cachedPlayer.IsWading) return;
            float speed = cachedPlayer.HorizontalVelocity.magnitude;
            if (speed < 0.25f) return;

            Vector2 playerXZ = new Vector2(cachedPlayer.transform.position.x, cachedPlayer.transform.position.z);
            Vector2 delta = currentXZ - playerXZ;
            float dist = delta.magnitude;
            if (dist > wadeWakeRadius || dist < 0.01f) return;

            float falloff = 1f - (dist / wadeWakeRadius);
            horizontalVelocity += (delta / dist) * (wadeWakeImpulse * falloff * Mathf.Clamp01(speed / 3.2f) * dt * 4.5f);
        }

        private void EnsureInitialized()
        {
            if (homeInitialized) return;
            Vector3 pos = transform.position;
            homeXZ = new Vector2(pos.x, pos.z);
            currentXZ = homeXZ;
            currentY = SampleWaterHeight(pos.x, pos.z, Application.isPlaying ? Time.time : 0f, waterLevel) + floatHeightOffset;
            baseYaw = transform.eulerAngles.y;
            yawPhase = pos.x * 0.23f + pos.z * 0.17f;
            homeInitialized = true;
        }

        // Exact CPU mirror of EmoReg_StylizedWater.shader Hash21 & ValueNoise
        private static float Frac(float v) => v - Mathf.Floor(v);

        private static float Hash21(float px, float py)
        {
            px = Frac(px * 123.34f);
            py = Frac(py * 456.21f);
            float d = px * (px + 45.32f) + py * (py + 45.32f);
            px += d;
            py += d;
            return Frac(px * py);
        }

        private static float ValueNoise(float px, float py)
        {
            float ix = Mathf.Floor(px);
            float iy = Mathf.Floor(py);
            float fx = px - ix;
            float fy = py - iy;
            float ux = fx * fx * (3.0f - 2.0f * fx);
            float uy = fy * fy * (3.0f - 2.0f * fy);

            float a = Hash21(ix, iy);
            float b = Hash21(ix + 1.0f, iy);
            float c = Hash21(ix, iy + 1.0f);
            float d = Hash21(ix + 1.0f, iy + 1.0f);

            float ab = a + (b - a) * ux;
            float cd = c + (d - c) * ux;
            return ab + (cd - ab) * uy;
        }
    }
}
