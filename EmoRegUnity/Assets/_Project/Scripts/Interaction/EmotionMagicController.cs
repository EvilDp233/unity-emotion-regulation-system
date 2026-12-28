using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EmoReg
{
    public enum EmotionMagicSlot
    {
        LuminaDraw = 0,
        BreathSanctuary = 1,
        ZephyrBloom = 2,
        SylvaGlide = 3
    }

    /// <summary>
    /// Peaceful healing Emotion Resonance Magic controller for 05_OpenWorld_SylvaRealm.
    /// Drives 4 non-combat abilities via keys 1-4, R quick-cast, X cycle, or bottom-right Wheel UI clicks
    /// (keeping Q strictly reserved for Wayfinding and Tab strictly reserved for Journey Journal):
    ///   1. Lumina Draw (微光牵引): pulls nearest mote / awakens echo pillar / ribbons to Flower Fairy.
    ///   2. Breath Sanctuary (呼吸共鸣结界): toggles 4-2-4 hexagonal cyan breathing dome synced with PacedBreathSync / FairyBreathKernel.
    ///   3. Zephyr Bloom (清风驱雾波): expanding emerald-cyan wind wave pulsing foliage, lanterns, water, blooming meadow, and clearing fog.
    ///   4. Sylva Glide (风之翼滑翔): toggles translucent light-wings glide on ThirdPersonMotor & VFX rig.
    /// Zero combat, zero HP/damage, zero punishing cooldowns, zero failure penalties.
    /// </summary>
    public sealed class EmotionMagicController : MonoBehaviour
    {
        public const int SlotCount = 4;

        public const float BreathInhaleSeconds = 4f;
        public const float BreathHoldSeconds = 2f;
        public const float BreathExhaleSeconds = 4f;
        public const float BreathCycleSeconds = BreathInhaleSeconds + BreathHoldSeconds + BreathExhaleSeconds;

        public static readonly string[] SlotShortLabels = { "1 微光", "2 呼吸", "3 清风", "4 风翼" };
        public static readonly string[] SlotFullNames = { "微光牵引", "呼吸共鸣结界", "清风驱雾波", "风之翼滑翔" };
        public static readonly string[] SlotSubtitles =
        {
            "牵引光种 · 唤醒灯柱",
            "4-2-4 节律呼吸光罩",
            "清风拂草 · 驱散柔雾",
            "展开光翼 · 轻盈滑翔"
        };

        public static readonly Color[] SlotAccentColors =
        {
            new Color(0.46f, 0.95f, 1.00f, 1f), // Lumina Draw: luminous aqua-starlight
            new Color(0.30f, 0.97f, 1.00f, 1f), // Breath Sanctuary: core cyan #4DF7FF
            new Color(0.40f, 0.97f, 0.91f, 1f), // Zephyr Bloom: emerald-cyan #67F8E8
            new Color(1.00f, 0.84f, 0.48f, 1f)  // Sylva Glide: warm dawn gold #FFD57A
        };

        public int SelectedSlotIndex { get; private set; }
        public bool IsBreathSanctuaryActive { get; private set; }
        public bool IsGlideWingsActive { get; private set; }
        public float CurrentBreathPhase { get; private set; }
        public bool InputBlocked { get; set; }

        public event Action<int> OnSlotSelected;
        public event Action<int> OnAbilityCast;

        private Transform playerTransform;
        private ThirdPersonMotor playerMotor;
        private HeroAnimatorDriver heroAnimator;
        private EmotionResonanceVfxRig vfxRig;
        private FlowerFairyController flowerFairy;
        private IRegulationKernel activeKernel;
        private MainQuestDirector mainQuestDirector;
        private MagicWorldInteractables worldInteractables;
        private Action<string, string, string> logEvent;
        private Action playSoftChime;

        private bool userBreathDomeEnabled;
        private bool wasKernelBreathingActive;
        private float breathClock;
        private int lastBreathInhaleCycle = -1;

        private bool glideRequested;
        private bool wasGlidingLastFrame;
        private bool lastVfxWingsActive;
        private float skimWakeTimer;

        private readonly float[] slotPulseRemaining = new float[SlotCount];
        private static readonly float[] SlotPulseDurations = { 0.60f, 0.75f, 0.85f, 0.60f };

        public void Initialize(
            Transform playerRoot,
            ThirdPersonMotor motor,
            HeroAnimatorDriver animDriver,
            EmotionResonanceVfxRig rig,
            FlowerFairyController fairy = null,
            IRegulationKernel kernel = null,
            Action<string, string, string> logCallback = null,
            Action softChimeCallback = null,
            RegulationPathId initialPath = RegulationPathId.Control_FreeRoam)
        {
            if (playerMotor != null)
            {
                playerMotor.OnLanded -= HandleMotorLanded;
            }

            playerTransform = playerRoot != null ? playerRoot : transform;
            playerMotor = motor;
            heroAnimator = animDriver;
            vfxRig = rig;
            flowerFairy = fairy;
            activeKernel = kernel;
            mainQuestDirector = kernel as MainQuestDirector;
            worldInteractables = mainQuestDirector != null ? mainQuestDirector.WorldInteractables : null;
            logEvent = logCallback;
            playSoftChime = softChimeCallback;

            SelectedSlotIndex = DefaultSlotForPath(initialPath);
            userBreathDomeEnabled = false;
            wasKernelBreathingActive = false;
            IsBreathSanctuaryActive = false;
            breathClock = 0f;
            lastBreathInhaleCycle = -1;
            CurrentBreathPhase = 0f;

            glideRequested = false;
            wasGlidingLastFrame = false;
            IsGlideWingsActive = false;
            lastVfxWingsActive = false;
            skimWakeTimer = 0f;

            for (int i = 0; i < SlotCount; i++)
            {
                slotPulseRemaining[i] = 0f;
            }

            if (playerMotor != null)
            {
                playerMotor.GlideEnabled = true;
                playerMotor.OnLanded += HandleMotorLanded;
            }
        }

        public void SetActiveKernel(IRegulationKernel kernel)
        {
            activeKernel = kernel;
            if (kernel is MainQuestDirector director)
            {
                mainQuestDirector = director;
                if (director.WorldInteractables != null)
                {
                    worldInteractables = director.WorldInteractables;
                }
            }
        }

        public void SetMainQuestDirector(MainQuestDirector director)
        {
            mainQuestDirector = director;
            if (director != null && director.WorldInteractables != null)
            {
                worldInteractables = director.WorldInteractables;
            }
        }

        public void SetWorldInteractables(MagicWorldInteractables interactables)
        {
            worldInteractables = interactables;
        }

        public float GetSlotPulse01(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= SlotCount) return 0f;
            float dur = SlotPulseDurations[slotIndex];
            return dur > 0.001f ? Mathf.Clamp01(slotPulseRemaining[slotIndex] / dur) : 0f;
        }

        public bool IsSlotToggleActive(int slotIndex)
        {
            return slotIndex switch
            {
                (int)EmotionMagicSlot.BreathSanctuary => IsBreathSanctuaryActive,
                (int)EmotionMagicSlot.SylvaGlide => IsGlideWingsActive,
                _ => false
            };
        }

        public void SelectSlot(int slotIndex)
        {
            int clamped = ((slotIndex % SlotCount) + SlotCount) % SlotCount;
            SelectedSlotIndex = clamped;
            OnSlotSelected?.Invoke(SelectedSlotIndex);
        }

        public void CastSlot(int slotIndex)
        {
            if (InputBlocked) return;
            int clamped = Mathf.Clamp(slotIndex, 0, SlotCount - 1);
            SelectedSlotIndex = clamped;
            slotPulseRemaining[clamped] = SlotPulseDurations[clamped];

            switch ((EmotionMagicSlot)clamped)
            {
                case EmotionMagicSlot.LuminaDraw:
                    CastLuminaDraw();
                    break;
                case EmotionMagicSlot.BreathSanctuary:
                    ToggleBreathSanctuary();
                    break;
                case EmotionMagicSlot.ZephyrBloom:
                    CastZephyrBloom();
                    break;
                case EmotionMagicSlot.SylvaGlide:
                    ToggleSylvaGlide();
                    break;
            }

            OnSlotSelected?.Invoke(SelectedSlotIndex);
            OnAbilityCast?.Invoke(SelectedSlotIndex);
        }

        public void CastSelectedSlot()
        {
            CastSlot(SelectedSlotIndex);
        }

        /// <summary>
        /// Deterministic EditMode/PlayMode helper for showcase verification screenshots.
        /// </summary>
        public void ApplyShowcaseState(int activeSlotIndex, bool domeActive, bool wingsActive = false, float breathPhase01 = 0.65f)
        {
            SelectedSlotIndex = Mathf.Clamp(activeSlotIndex, 0, SlotCount - 1);
            userBreathDomeEnabled = domeActive;
            IsBreathSanctuaryActive = domeActive;
            CurrentBreathPhase = Mathf.Clamp01(breathPhase01);
            glideRequested = wingsActive;
            IsGlideWingsActive = wingsActive;
            lastVfxWingsActive = wingsActive;

            if (vfxRig != null)
            {
                vfxRig.SetBreathSanctuaryActive(domeActive, CurrentBreathPhase);
                vfxRig.SetGlideWingsActive(wingsActive);
            }
        }

        public void ShutdownEffects()
        {
            userBreathDomeEnabled = false;
            IsBreathSanctuaryActive = false;
            wasKernelBreathingActive = false;
            glideRequested = false;
            IsGlideWingsActive = false;
            lastVfxWingsActive = false;

            if (playerMotor != null)
            {
                playerMotor.SetGlideRequested(false);
            }

            if (vfxRig != null)
            {
                vfxRig.SetBreathSanctuaryActive(false, 0f);
                vfxRig.SetGlideWingsActive(false);
                vfxRig.SetLowSkimmingVfxState(false, false, 0f);
                vfxRig.SetGlideBankAngle(0f);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < SlotCount; i++)
            {
                if (slotPulseRemaining[i] > 0f)
                {
                    slotPulseRemaining[i] = Mathf.Max(0f, slotPulseRemaining[i] - dt);
                }
            }

            PollKeyboardInput();
            UpdateBreathSanctuarySync(dt);
            SyncBreathWorldInteractables(dt);
            UpdateGlideWingsSync();
        }

        private void PollKeyboardInput()
        {
            if (InputBlocked) return;
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (kb.digit1Key.wasPressedThisFrame) CastSlot(0);
            else if (kb.digit2Key.wasPressedThisFrame) CastSlot(1);
            else if (kb.digit3Key.wasPressedThisFrame) CastSlot(2);
            else if (kb.digit4Key.wasPressedThisFrame) CastSlot(3);
            else if (kb.rKey.wasPressedThisFrame) CastSlot(SelectedSlotIndex);
            else if (kb.xKey.wasPressedThisFrame) SelectSlot(SelectedSlotIndex + 1);
        }

        private void CastLuminaDraw()
        {
            heroAnimator?.TriggerCastAnimation();

            Vector3 playerPos = GetPlayerPosition();
            Vector3 fromPos = ResolveStaffTipPosition();
            Vector3 targetPos;
            string targetKind;

            if (mainQuestDirector != null &&
                mainQuestDirector.TryHandleMagicCast(EmotionMagicSlot.LuminaDraw, playerPos, out Vector3 questTargetPos))
            {
                targetPos = questTargetPos;
                targetKind = "quest_lumina";
            }
            else if (activeKernel is CollectibleMoteKernel moteKernel &&
                moteKernel.TryPullNearestMote(playerPos, 18f, out Vector3 motePos))
            {
                targetPos = motePos;
                targetKind = "mote";
            }
            else if (activeKernel is LightAwakenKernel lightKernel &&
                     lightKernel.TryAwakenOrPullNearest(playerPos, 18f, out Vector3 lightPos))
            {
                targetPos = lightPos;
                targetKind = "echo_or_firefly";
            }
            else if (ResolveWorldInteractables() is MagicWorldInteractables worldItems &&
                     !worldItems.IsSuppressedForControl &&
                     worldItems.TryTriggerAt(EmotionMagicSlot.LuminaDraw, playerPos, 20f, out string worldStory, out Vector3 worldHitPos))
            {
                targetPos = worldHitPos;
                targetKind = "magic_world_crystal";
                DeliverWorldMicroStory(FairyMood.Smile, worldStory, "magic_world_lumina");
            }
            else if (flowerFairy != null)
            {
                targetPos = flowerFairy.transform.position + Vector3.up * 0.15f;
                targetKind = "flower_fairy";
            }
            else
            {
                Vector3 fwd = playerTransform != null ? playerTransform.forward : Vector3.forward;
                targetPos = fromPos + fwd * 8.5f + Vector3.up * 1.1f;
                targetKind = "ambient_glimmer";
            }

            vfxRig?.PlayLuminaDraw(fromPos, targetPos);
            FoliageInteractionBridge.Instance?.RecordWakeSample(targetPos, 2.4f, 0.72f);
            flowerFairy?.Celebrate();
            playSoftChime?.Invoke();
            logEvent?.Invoke("magic_lumina_draw", targetKind, $"dist={Vector3.Distance(fromPos, targetPos):F1}");
        }

        private void ToggleBreathSanctuary()
        {
            userBreathDomeEnabled = !userBreathDomeEnabled;
            bool kernelBreathing = (activeKernel is FairyBreathKernel breathKernel && breathKernel.IsBreathingActive) ||
                                   (mainQuestDirector != null && mainQuestDirector.IsBreathMiniGameActive);
            IsBreathSanctuaryActive = userBreathDomeEnabled || kernelBreathing;

            if (IsBreathSanctuaryActive)
            {
                if (!kernelBreathing)
                {
                    breathClock = 0f;
                    lastBreathInhaleCycle = -1;
                    CurrentBreathPhase = 0.25f;
                }
                heroAnimator?.TriggerCastAnimation();
                vfxRig?.SetBreathSanctuaryActive(true, CurrentBreathPhase);
                FoliageInteractionBridge.Instance?.TriggerMagicPulse(GetPlayerPosition(), 8.5f, 1.4f, 0.72f);
                playSoftChime?.Invoke();
            }
            else
            {
                CurrentBreathPhase = 0f;
                vfxRig?.SetBreathSanctuaryActive(false, 0f);
            }

            logEvent?.Invoke("magic_breath_sanctuary", IsBreathSanctuaryActive ? "on" : "off", $"phase={CurrentBreathPhase:F2}");
        }

        private void CastZephyrBloom()
        {
            heroAnimator?.TriggerCastAnimation();
            Vector3 origin = GetPlayerPosition();

            vfxRig?.PlayZephyrBloom(origin, 14f);
            FoliageInteractionBridge.Instance?.TriggerMagicPulse(origin, 16f, 1.8f, 1f);
            SwayingLanternPhysics.NotifyWindPulse(origin, 18f, 1.4f);
            LakeFloatingLantern.NotifyWaterPulse(origin, 18f, 1.2f);

            int clearedFog = 0;
            bool questHandled = mainQuestDirector != null &&
                                mainQuestDirector.TryHandleMagicCast(EmotionMagicSlot.ZephyrBloom, origin, out _);
            if (questHandled)
            {
                clearedFog = 1;
            }
            else if (activeKernel is FogClearKernel fogKernel)
            {
                clearedFog = fogKernel.ClearFogWithinRadius(origin, 12f);
            }

            MagicWorldInteractables worldItems = ResolveWorldInteractables();
            if (worldItems != null && !worldItems.IsSuppressedForControl &&
                worldItems.TryTriggerAt(EmotionMagicSlot.ZephyrBloom, origin, 18f, out string zephyrStory, out Vector3 zephyrHitPos))
            {
                DeliverWorldMicroStory(FairyMood.Smile, zephyrStory, "magic_world_zephyr");
                FoliageInteractionBridge.Instance?.RecordWakeSample(zephyrHitPos, 3.0f, 0.85f);
            }

            flowerFairy?.Celebrate();
            playSoftChime?.Invoke();
            logEvent?.Invoke("magic_zephyr_bloom", "wind_wave", $"cleared_fog={clearedFog}");
        }

        private void ToggleSylvaGlide()
        {
            glideRequested = !glideRequested;
            if (playerMotor != null)
            {
                playerMotor.GlideEnabled = true;
                playerMotor.SetGlideRequested(glideRequested);
            }

            IsGlideWingsActive = glideRequested || (playerMotor != null && playerMotor.IsGliding);
            lastVfxWingsActive = IsGlideWingsActive;
            vfxRig?.SetGlideWingsActive(IsGlideWingsActive);

            if (glideRequested)
            {
                playSoftChime?.Invoke();
            }

            string stateDetail = playerMotor != null && !playerMotor.IsGrounded ? "airborne" : "grounded";
            logEvent?.Invoke("magic_sylva_glide", glideRequested ? "on" : "off", stateDetail);
        }

        private void UpdateBreathSanctuarySync(float dt)
        {
            bool questBreathing = mainQuestDirector != null && mainQuestDirector.IsBreathMiniGameActive;
            bool legacyBreathing = activeKernel is FairyBreathKernel breathKernel && breathKernel.IsBreathingActive;
            if (questBreathing || legacyBreathing)
            {
                CurrentBreathPhase = questBreathing
                    ? mainQuestDirector.CurrentBreathPhase01
                    : ((FairyBreathKernel)activeKernel).CurrentBreathExpansion;

                if (!wasKernelBreathingActive)
                {
                    wasKernelBreathingActive = true;
                    IsBreathSanctuaryActive = true;
                    vfxRig?.SetBreathSanctuaryActive(true, CurrentBreathPhase);
                    FoliageInteractionBridge.Instance?.TriggerMagicPulse(GetPlayerPosition(), 8.0f, 1.4f, 0.65f);
                }
                else
                {
                    vfxRig?.UpdateBreathPhase(CurrentBreathPhase);
                }
                return;
            }

            if (wasKernelBreathingActive)
            {
                wasKernelBreathingActive = false;
                IsBreathSanctuaryActive = userBreathDomeEnabled;
                if (!IsBreathSanctuaryActive)
                {
                    CurrentBreathPhase = 0f;
                    vfxRig?.SetBreathSanctuaryActive(false, 0f);
                }
            }

            if (!IsBreathSanctuaryActive) return;

            breathClock += dt;
            float cycleTime = breathClock % BreathCycleSeconds;
            if (cycleTime < BreathInhaleSeconds)
            {
                CurrentBreathPhase = Mathf.SmoothStep(0f, 1f, cycleTime / BreathInhaleSeconds);
            }
            else if (cycleTime < BreathInhaleSeconds + BreathHoldSeconds)
            {
                CurrentBreathPhase = 1f;
                int cycleIdx = Mathf.FloorToInt(breathClock / BreathCycleSeconds);
                if (cycleIdx != lastBreathInhaleCycle)
                {
                    lastBreathInhaleCycle = cycleIdx;
                    FoliageInteractionBridge.Instance?.TriggerMagicPulse(GetPlayerPosition(), 6.5f, 1.3f, 0.40f);
                }
            }
            else
            {
                float exhaleT = (cycleTime - BreathInhaleSeconds - BreathHoldSeconds) / BreathExhaleSeconds;
                CurrentBreathPhase = 1f - Mathf.SmoothStep(0f, 1f, exhaleT);
            }

            vfxRig?.UpdateBreathPhase(CurrentBreathPhase);
        }

        private void SyncBreathWorldInteractables(float dt)
        {
            MagicWorldInteractables worldItems = ResolveWorldInteractables();
            if (worldItems != null && !worldItems.IsSuppressedForControl)
            {
                worldItems.TickBreathResonance(IsBreathSanctuaryActive, GetPlayerPosition(), CurrentBreathPhase, dt);
            }
        }

        private void UpdateGlideWingsSync()
        {
            if (playerMotor == null)
            {
                vfxRig?.SetLowSkimmingVfxState(false, false, 0f);
                vfxRig?.SetGlideBankAngle(0f);
                return;
            }

            bool motorGliding = playerMotor.IsGliding;
            if (wasGlidingLastFrame && !motorGliding && playerMotor.IsGrounded)
            {
                // Softly fold glide wings upon completing a glide touchdown + gentle landing meadow ripple.
                if (glideRequested)
                {
                    glideRequested = false;
                    playerMotor.SetGlideRequested(false);
                }
                FoliageInteractionBridge.Instance?.TriggerMagicPulse(GetPlayerPosition(), 5.8f, 0.95f, 0.48f);
            }

            wasGlidingLastFrame = motorGliding;
            bool shouldShowWings = glideRequested || motorGliding;
            IsGlideWingsActive = shouldShowWings;

            if (shouldShowWings != lastVfxWingsActive)
            {
                lastVfxWingsActive = shouldShowWings;
                vfxRig?.SetGlideWingsActive(shouldShowWings);
            }

            // Sync wing bank roll, low-skimming petal/mist VFX, and grass wake while gliding low
            bool isLowSkim = motorGliding && playerMotor.IsLowSkimming;
            float speed01 = Mathf.Clamp01(playerMotor.HorizontalVelocity.magnitude / Mathf.Max(0.5f, playerMotor.glideSpeed));
            Vector3 pPos = GetPlayerPosition();
            bool overWater = isLowSkim && IsOverDuskLakeWater(pPos, playerMotor.waterLevel);

            vfxRig?.SetGlideBankAngle(motorGliding ? playerMotor.CurrentBankAngle : 0f);
            vfxRig?.SetLowSkimmingVfxState(isLowSkim, overWater, speed01);

            if (isLowSkim)
            {
                skimWakeTimer -= Time.deltaTime;
                if (skimWakeTimer <= 0f)
                {
                    skimWakeTimer = 0.08f;
                    FoliageInteractionBridge.Instance?.RecordWakeSample(pPos, 2.8f, Mathf.Lerp(0.65f, 1.15f, speed01));
                }
            }
            else
            {
                skimWakeTimer = 0f;
            }
        }

        private MagicWorldInteractables ResolveWorldInteractables()
        {
            if (worldInteractables != null) return worldInteractables;
            if (mainQuestDirector != null && mainQuestDirector.WorldInteractables != null)
            {
                worldInteractables = mainQuestDirector.WorldInteractables;
            }
            return worldInteractables;
        }

        private void DeliverWorldMicroStory(FairyMood mood, string storyLine, string tag)
        {
            if (string.IsNullOrWhiteSpace(storyLine)) return;
            mainQuestDirector?.DeliverMagicWorldMicroStory(mood, storyLine, tag);
        }

        private static bool IsOverDuskLakeWater(Vector3 pos, float waterLevel)
        {
            if (pos.x <= 25f || pos.x >= 158f || pos.z <= 130f || pos.z >= 270f) return false;
            Terrain activeTerrain = Terrain.activeTerrain;
            if (activeTerrain == null || activeTerrain.terrainData == null) return false;
            float terrainY = activeTerrain.SampleHeight(pos) + activeTerrain.transform.position.y;
            return terrainY < waterLevel + 0.15f;
        }

        private Vector3 GetPlayerPosition()
        {
            return playerTransform != null ? playerTransform.position : transform.position;
        }

        private Vector3 ResolveStaffTipPosition()
        {
            if (heroAnimator != null && heroAnimator.StaffTipAnchor != null)
            {
                return heroAnimator.StaffTipAnchor.position;
            }

            Transform t = playerTransform != null ? playerTransform : transform;
            return t.position + Vector3.up * 1.48f + t.right * 0.32f + t.forward * 0.36f;
        }

        private static int DefaultSlotForPath(RegulationPathId pathId) => pathId switch
        {
            RegulationPathId.Happy_Maintain => (int)EmotionMagicSlot.LuminaDraw,
            RegulationPathId.Happy_CalmDown => (int)EmotionMagicSlot.BreathSanctuary,
            RegulationPathId.Sad_ToCalm => (int)EmotionMagicSlot.ZephyrBloom,
            RegulationPathId.Sad_ToPositive => (int)EmotionMagicSlot.LuminaDraw,
            _ => (int)EmotionMagicSlot.SylvaGlide
        };

        private void HandleMotorLanded(float impactSpeed)
        {
            float strength = Mathf.Clamp(impactSpeed / 12f, 0.25f, 0.65f);
            float radius = Mathf.Lerp(3.2f, 6.2f, strength);
            FoliageInteractionBridge.Instance?.TriggerMagicPulse(GetPlayerPosition(), radius, 0.85f, strength);
        }

        private void OnDestroy()
        {
            if (playerMotor != null)
            {
                playerMotor.OnLanded -= HandleMotorLanded;
            }
            ShutdownEffects();
        }
    }
}
