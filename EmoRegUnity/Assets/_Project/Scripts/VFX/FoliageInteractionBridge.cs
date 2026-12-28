using UnityEngine;

namespace EmoReg
{
    /// <summary>
    /// Layer 2 GPU Foliage Interaction & Aerial Perspective Bridge.
    /// Synchronizes player feet position/velocity, up to 2 concurrent 360-degree magic shockwave pulses,
    /// and pastel periwinkle aerial perspective haze globals to StylizedFoliageURP & StylizedTreeCanopyURP.
    /// Safe in both PlayMode and EditMode showcase preview capture.
    /// </summary>
    [ExecuteAlways]
    public sealed class FoliageInteractionBridge : MonoBehaviour
    {
        public static FoliageInteractionBridge Instance { get; private set; }

        public const int MaxWakePoints = 12;

        [Header("Player Parting")]
        public Transform playerTransform;
        public float playerPushRadius = 1.55f;
        public float maxReferenceSpeed = 7.5f;

        [Header("Petalwake Decaying Trail")]
        public float defaultWakeRadius = 2.2f;
        public float wakeDecayDuration = 1.8f;
        public float wakeBendScale = 0.85f;
        public float autoWakeInterval = 0.12f;
        public float autoWakeMinSpeed = 3.4f;
        public float autoWakeMinDistance = 0.45f;

        [Header("Magic Shockwave Ripple")]
        public float pulseRingWidth = 2.8f;
        [Range(0f, 1.5f)] public float pulseGlowStrength = 1.0f;

        [Header("Pastel Periwinkle Aerial Perspective Haze")]
        public Color defaultAerialHazeColor = new Color(0.706f, 0.808f, 0.941f, 1f); // #B4CEF0
        [Range(0f, 1f)] public float defaultAerialHazeStrength = 0.62f;
        public float aerialHazeStartDist = 65f;
        public float aerialHazeEndDist = 340f;
        public float aerialHazeHeightFalloff = 0.015f;

        public int ActiveWakeCount { get; private set; }

        private struct PulseSlot
        {
            public bool Active;
            public Vector3 Origin;
            public float MaxRadius;
            public float Duration;
            public float Elapsed;
            public float Strength;
            public float CurrentRadius;
            public float CurrentIntensity;
        }

        private struct WakeSlot
        {
            public bool Active;
            public Vector3 WorldPos;
            public float Radius;
            public float InitialStrength;
            public float Elapsed;
            public float Duration;
            public float CurrentStrength;
        }

        private static readonly int PlayerPosId = Shader.PropertyToID("_EmoPlayerPos");
        private static readonly int PlayerVelId = Shader.PropertyToID("_EmoPlayerVel");
        private static readonly int Pulse0Id = Shader.PropertyToID("_EmoPulse0");
        private static readonly int Pulse1Id = Shader.PropertyToID("_EmoPulse1");
        private static readonly int PulseParamsId = Shader.PropertyToID("_EmoPulseParams");
        private static readonly int AerialHazeColorId = Shader.PropertyToID("_EmoAerialHazeColor");
        private static readonly int AerialHazeParamsId = Shader.PropertyToID("_EmoAerialHazeParams");
        private static readonly int WakePointsId = Shader.PropertyToID("_EmoWakePoints");
        private static readonly int WakeParamsId = Shader.PropertyToID("_EmoWakeParams");

        private readonly PulseSlot[] pulses = new PulseSlot[2];
        private readonly WakeSlot[] wakeSlots = new WakeSlot[MaxWakePoints];
        private readonly Vector4[] wakeShaderBuffer = new Vector4[MaxWakePoints];

        private Vector3 lastPlayerPos;
        private Vector3 smoothedHorizontalVel;
        private bool hasLastPlayerPos;
        private Transform cachedMotorOwner;
        private ThirdPersonMotor cachedPlayerMotor;

        private float autoWakeTimer;
        private Vector3 lastWakeSamplePos;
        private bool hasLastWakeSamplePos;

        private Color currentHazeColor;
        private float currentHazeStrength;
        private float currentHazeStart;
        private float currentHazeEnd;

        private bool previewOverrideActive;
        private Vector4 previewPlayerPos;
        private Vector4 previewPlayerVel;
        private Vector4 previewPulse0;
        private Vector4 previewPulseParams;

        private void OnEnable()
        {
            if (Instance == null || Instance == this || !Application.isPlaying)
                Instance = this;

            InitializeDefaults();
            PushLiveGlobals();
        }

        private void OnDisable()
        {
            if (Instance == this)
                Instance = null;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void InitializeDefaults()
        {
            currentHazeColor = defaultAerialHazeColor;
            currentHazeStrength = Mathf.Clamp01(defaultAerialHazeStrength);
            currentHazeStart = Mathf.Max(1f, aerialHazeStartDist);
            currentHazeEnd = Mathf.Max(currentHazeStart + 5f, aerialHazeEndDist);

            smoothedHorizontalVel = Vector3.zero;
            hasLastPlayerPos = playerTransform != null;
            if (playerTransform != null)
                lastPlayerPos = playerTransform.position;

            for (int i = 0; i < pulses.Length; i++)
                pulses[i] = default;

            for (int i = 0; i < wakeSlots.Length; i++)
            {
                wakeSlots[i] = default;
                wakeShaderBuffer[i] = Vector4.zero;
            }
            ActiveWakeCount = 0;
            autoWakeTimer = autoWakeInterval;
            hasLastWakeSamplePos = false;
            cachedMotorOwner = null;
            cachedPlayerMotor = null;

            previewOverrideActive = false;
        }

        /// <summary>
        /// Sets the global pastel periwinkle aerial perspective haze shared by StylizedTreeCanopyURP and StylizedFoliageURP.
        /// </summary>
        public void SetAerialHaze(Color color, float strength, float startDist = 65f, float endDist = 340f)
        {
            currentHazeColor = color;
            currentHazeStrength = Mathf.Clamp01(strength);
            currentHazeStart = Mathf.Max(1f, startDist);
            currentHazeEnd = Mathf.Max(currentHazeStart + 5f, endDist);

            PushHazeGlobals();
        }

        /// <summary>
        /// Triggers an expanding 360-degree magic shockwave ripple across grass and wildflowers (up to 2 concurrent).
        /// Coalesces near-simultaneous duplicate triggers from the same origin so both pulse slots remain available.
        /// </summary>
        public void TriggerMagicPulse(Vector3 origin, float maxRadius = 16f, float duration = 1.6f, float strength = 1.0f)
        {
            previewOverrideActive = false;

            float safeDuration = Mathf.Max(0.15f, duration);
            float safeRadius = Mathf.Max(0.5f, maxRadius);
            float safeStrength = Mathf.Max(0f, strength);

            // Coalesce same-origin pulses triggered within the same 80ms window (e.g. VfxRig + MagicController)
            for (int i = 0; i < pulses.Length; i++)
            {
                if (pulses[i].Active && pulses[i].Elapsed < 0.08f && (pulses[i].Origin - origin).sqrMagnitude < 1.0f)
                {
                    PulseSlot existing = pulses[i];
                    existing.MaxRadius = Mathf.Max(existing.MaxRadius, safeRadius);
                    existing.Duration = Mathf.Max(existing.Duration, safeDuration);
                    existing.Strength = Mathf.Max(existing.Strength, safeStrength);
                    existing.CurrentIntensity = Mathf.Max(existing.CurrentIntensity, safeStrength);
                    pulses[i] = existing;
                    PushLiveGlobals();
                    return;
                }
            }

            int slotIndex = SelectPulseSlot();
            pulses[slotIndex] = new PulseSlot
            {
                Active = true,
                Origin = origin,
                MaxRadius = safeRadius,
                Duration = safeDuration,
                Elapsed = 0f,
                Strength = safeStrength,
                CurrentRadius = 0.45f,
                CurrentIntensity = safeStrength
            };

            PushLiveGlobals();
        }

        /// <summary>
        /// Writes a decaying wake sample to the 12-slot GPU wake trail buffer (_EmoWakePoints[12]).
        /// Safe in both live PlayMode and deterministic EditMode/PlayMode preview captures.
        /// </summary>
        public void RecordWakeSample(Vector3 worldPos, float radius = 2.2f, float strength = 1.0f)
        {
            float safeStrength = Mathf.Clamp01(strength);
            if (safeStrength <= 0.001f)
                return;

            float safeRadius = Mathf.Clamp(radius, 0.4f, 6.5f);
            float safeDuration = Mathf.Max(0.25f, wakeDecayDuration);

            int slotIndex = SelectWakeSlot();
            wakeSlots[slotIndex] = new WakeSlot
            {
                Active = true,
                WorldPos = worldPos,
                Radius = safeRadius,
                InitialStrength = safeStrength,
                Elapsed = 0f,
                Duration = safeDuration,
                CurrentStrength = safeStrength
            };

            autoWakeTimer = 0f;
            lastWakeSamplePos = worldPos;
            hasLastWakeSamplePos = true;

            PushWakeGlobals();
        }

        /// <summary>
        /// Deterministically applies player parting and magic shockwave state for EditMode/PlayMode showcase captures.
        /// </summary>
        public void ApplyPreviewState(Vector3 playerPos, Vector3 playerVel, Vector3 pulseOrigin, float pulseRadius, float pulseStrength)
        {
            previewOverrideActive = true;

            Vector3 horizVel = new Vector3(playerVel.x, 0f, playerVel.z);
            float normSpeed = Mathf.Clamp01(horizVel.magnitude / Mathf.Max(0.5f, maxReferenceSpeed));

            previewPlayerPos = new Vector4(playerPos.x, playerPos.y, playerPos.z, Mathf.Max(0f, playerPushRadius));
            previewPlayerVel = new Vector4(horizVel.x, 0f, horizVel.z, normSpeed);

            float safeRadius = Mathf.Max(0f, pulseRadius);
            float safeStrength = Mathf.Max(0f, pulseStrength);
            previewPulse0 = new Vector4(pulseOrigin.x, pulseOrigin.y, pulseOrigin.z, safeRadius);
            previewPulseParams = new Vector4(
                Mathf.Max(0.5f, pulseRingWidth),
                safeRadius > 0.01f ? safeStrength : 0f,
                0f,
                Mathf.Clamp01(pulseGlowStrength));

            PushPreviewGlobals();
        }

        /// <summary>
        /// Clears deterministic preview lock and resumes live per-frame tracking.
        /// </summary>
        public void ClearPreviewState()
        {
            previewOverrideActive = false;
            hasLastPlayerPos = playerTransform != null;
            if (playerTransform != null)
                lastPlayerPos = playerTransform.position;
            smoothedHorizontalVel = Vector3.zero;
            PushLiveGlobals();
        }

        private void LateUpdate()
        {
            if (previewOverrideActive)
            {
                PushPreviewGlobals();
                return;
            }

            float dt = Application.isPlaying ? Time.deltaTime : 0f;
            UpdatePlayerMotion(dt);
            UpdatePulses(dt);
            UpdateWakeTrail(dt);
            PushLiveGlobals();
        }

        private void UpdatePlayerMotion(float dt)
        {
            if (playerTransform == null)
            {
                smoothedHorizontalVel = Vector3.zero;
                hasLastPlayerPos = false;
                return;
            }

            Vector3 curPos = playerTransform.position;
            if (Application.isPlaying && hasLastPlayerPos && dt > 0.0001f)
            {
                Vector3 delta = curPos - lastPlayerPos;
                // Ignore instant teleport jumps between open-world regions
                if (delta.sqrMagnitude > 25f)
                {
                    smoothedHorizontalVel = Vector3.zero;
                }
                else
                {
                    Vector3 rawHorizVel = new Vector3(delta.x / dt, 0f, delta.z / dt);
                    float smoothT = 1f - Mathf.Exp(-12f * dt);
                    smoothedHorizontalVel = Vector3.Lerp(smoothedHorizontalVel, rawHorizVel, smoothT);
                }
            }
            else if (!Application.isPlaying)
            {
                smoothedHorizontalVel = Vector3.zero;
            }

            lastPlayerPos = curPos;
            hasLastPlayerPos = true;
        }

        private void UpdatePulses(float dt)
        {
            for (int i = 0; i < pulses.Length; i++)
            {
                if (!pulses[i].Active)
                    continue;

                PulseSlot slot = pulses[i];
                slot.Elapsed += dt;

                if (slot.Elapsed >= slot.Duration)
                {
                    pulses[i] = default;
                    continue;
                }

                float t = Mathf.Clamp01(slot.Elapsed / Mathf.Max(0.05f, slot.Duration));
                float easeOut = 1f - (1f - t) * (1f - t);
                slot.CurrentRadius = Mathf.Lerp(0.45f, slot.MaxRadius, easeOut);

                float fadeIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 7f));
                float fadeOut = Mathf.SmoothStep(1f, 0f, Mathf.Clamp01((t - 0.52f) / 0.48f));
                slot.CurrentIntensity = slot.Strength * fadeIn * fadeOut;

                pulses[i] = slot;
            }
        }

        private int SelectPulseSlot()
        {
            for (int i = 0; i < pulses.Length; i++)
            {
                if (!pulses[i].Active)
                    return i;
            }

            float progress0 = pulses[0].Elapsed / Mathf.Max(0.05f, pulses[0].Duration);
            float progress1 = pulses[1].Elapsed / Mathf.Max(0.05f, pulses[1].Duration);
            return progress0 >= progress1 ? 0 : 1;
        }

        private int SelectWakeSlot()
        {
            for (int i = 0; i < wakeSlots.Length; i++)
            {
                if (!wakeSlots[i].Active)
                    return i;
            }

            int oldestIndex = 0;
            float highestProgress = -1f;
            for (int i = 0; i < wakeSlots.Length; i++)
            {
                float progress = wakeSlots[i].Elapsed / Mathf.Max(0.05f, wakeSlots[i].Duration);
                if (progress > highestProgress)
                {
                    highestProgress = progress;
                    oldestIndex = i;
                }
            }
            return oldestIndex;
        }

        private void UpdateWakeTrail(float dt)
        {
            for (int i = 0; i < wakeSlots.Length; i++)
            {
                if (!wakeSlots[i].Active)
                    continue;

                WakeSlot slot = wakeSlots[i];
                slot.Elapsed += dt;
                if (slot.Elapsed >= slot.Duration)
                {
                    wakeSlots[i] = default;
                    continue;
                }

                float remain = 1f - Mathf.Clamp01(slot.Elapsed / Mathf.Max(0.05f, slot.Duration));
                slot.CurrentStrength = slot.InitialStrength * remain * remain;
                wakeSlots[i] = slot;
            }

            if (!Application.isPlaying || playerTransform == null || dt <= 0.0001f)
                return;

            if (cachedMotorOwner != playerTransform)
            {
                cachedMotorOwner = playerTransform;
                cachedPlayerMotor = playerTransform.GetComponent<ThirdPersonMotor>();
            }

            bool isLowSkimming = cachedPlayerMotor != null && cachedPlayerMotor.IsLowSkimming;
            float speed = cachedPlayerMotor != null
                ? cachedPlayerMotor.HorizontalVelocity.magnitude
                : smoothedHorizontalVel.magnitude;
            bool movingFast = speed >= autoWakeMinSpeed;

            if (movingFast || isLowSkimming)
            {
                autoWakeTimer += dt;
                if (autoWakeTimer >= Mathf.Max(0.04f, autoWakeInterval))
                {
                    Vector3 samplePos = playerTransform.position;
                    float radius = defaultWakeRadius;
                    float strength;

                    if (isLowSkimming)
                    {
                        float clearance = cachedPlayerMotor.GroundClearance;
                        samplePos.y -= Mathf.Clamp(clearance, 0f, 4.2f);
                        float proximity01 = 1f - Mathf.Clamp01((clearance - 0.45f) / 3.75f);
                        radius = Mathf.Lerp(2.1f, 2.95f, proximity01);
                        strength = Mathf.Lerp(0.68f, 1.0f, proximity01);
                    }
                    else
                    {
                        float speedT = Mathf.Clamp01(Mathf.InverseLerp(autoWakeMinSpeed * 0.75f, Mathf.Max(autoWakeMinSpeed + 0.5f, maxReferenceSpeed), speed));
                        radius = Mathf.Lerp(defaultWakeRadius * 0.9f, defaultWakeRadius * 1.1f, speedT);
                        strength = Mathf.Lerp(0.58f, 0.95f, speedT);
                    }

                    float minDistSq = autoWakeMinDistance * autoWakeMinDistance;
                    if (!hasLastWakeSamplePos || (samplePos - lastWakeSamplePos).sqrMagnitude >= minDistSq)
                    {
                        RecordWakeSample(samplePos, radius, strength);
                    }
                    else
                    {
                        autoWakeTimer = 0f;
                    }
                }
            }
            else
            {
                autoWakeTimer = Mathf.Min(autoWakeTimer + dt, Mathf.Max(0.04f, autoWakeInterval));
            }
        }

        private void PushLiveGlobals()
        {
            if (playerTransform != null)
            {
                Vector3 p = playerTransform.position;
                float normSpeed = Mathf.Clamp01(smoothedHorizontalVel.magnitude / Mathf.Max(0.5f, maxReferenceSpeed));
                Shader.SetGlobalVector(PlayerPosId, new Vector4(p.x, p.y, p.z, Mathf.Max(0f, playerPushRadius)));
                Shader.SetGlobalVector(PlayerVelId, new Vector4(smoothedHorizontalVel.x, 0f, smoothedHorizontalVel.z, normSpeed));
            }
            else
            {
                Shader.SetGlobalVector(PlayerPosId, new Vector4(0f, -9999f, 0f, 0f));
                Shader.SetGlobalVector(PlayerVelId, Vector4.zero);
            }

            Vector4 p0 = pulses[0].Active
                ? new Vector4(pulses[0].Origin.x, pulses[0].Origin.y, pulses[0].Origin.z, pulses[0].CurrentRadius)
                : Vector4.zero;
            Vector4 p1 = pulses[1].Active
                ? new Vector4(pulses[1].Origin.x, pulses[1].Origin.y, pulses[1].Origin.z, pulses[1].CurrentRadius)
                : Vector4.zero;

            float i0 = pulses[0].Active ? pulses[0].CurrentIntensity : 0f;
            float i1 = pulses[1].Active ? pulses[1].CurrentIntensity : 0f;

            Shader.SetGlobalVector(Pulse0Id, p0);
            Shader.SetGlobalVector(Pulse1Id, p1);
            Shader.SetGlobalVector(PulseParamsId, new Vector4(
                Mathf.Max(0.5f, pulseRingWidth),
                i0,
                i1,
                Mathf.Clamp01(pulseGlowStrength)));

            PushWakeGlobals();
            PushHazeGlobals();
        }

        private void PushPreviewGlobals()
        {
            Shader.SetGlobalVector(PlayerPosId, previewPlayerPos);
            Shader.SetGlobalVector(PlayerVelId, previewPlayerVel);
            Shader.SetGlobalVector(Pulse0Id, previewPulse0);
            Shader.SetGlobalVector(Pulse1Id, Vector4.zero);
            Shader.SetGlobalVector(PulseParamsId, previewPulseParams);
            PushWakeGlobals();
            PushHazeGlobals();
        }

        private void PushWakeGlobals()
        {
            int activeCount = 0;
            float radiusAccum = 0f;
            float weightAccum = 0f;

            for (int i = 0; i < wakeSlots.Length; i++)
            {
                if (!wakeSlots[i].Active || wakeSlots[i].CurrentStrength <= 0.001f)
                    continue;

                Vector3 p = wakeSlots[i].WorldPos;
                float s = Mathf.Clamp01(wakeSlots[i].CurrentStrength);
                wakeShaderBuffer[activeCount] = new Vector4(p.x, p.y, p.z, s);
                radiusAccum += wakeSlots[i].Radius * s;
                weightAccum += s;
                activeCount++;
            }

            for (int i = activeCount; i < wakeShaderBuffer.Length; i++)
            {
                wakeShaderBuffer[i] = Vector4.zero;
            }

            ActiveWakeCount = activeCount;
            float effectiveRadius = weightAccum > 0.0001f
                ? (radiusAccum / weightAccum)
                : Mathf.Max(0.4f, defaultWakeRadius);

            Shader.SetGlobalVectorArray(WakePointsId, wakeShaderBuffer);
            Shader.SetGlobalVector(WakeParamsId, new Vector4(
                activeCount,
                effectiveRadius,
                Mathf.Max(0f, wakeBendScale),
                0f));
        }

        private void PushHazeGlobals()
        {
            Shader.SetGlobalVector(AerialHazeColorId, new Vector4(
                currentHazeColor.r,
                currentHazeColor.g,
                currentHazeColor.b,
                currentHazeStrength));

            Shader.SetGlobalVector(AerialHazeParamsId, new Vector4(
                currentHazeStart,
                currentHazeEnd,
                Mathf.Max(0f, aerialHazeHeightFalloff),
                0f));
        }
    }
}
