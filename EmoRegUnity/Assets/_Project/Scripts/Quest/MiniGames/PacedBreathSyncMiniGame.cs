using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace EmoReg
{
    /// <summary>
    /// Happy_CalmDown Act III Embodied MiniGame: "节律呼吸共鸣" (Paced Breath Sync).
    /// Guides 4 calm cycles of 4s Inhale / 2s Hold / 4s Exhale (~6 breaths/min).
    /// Synchronizes EmotionResonanceVfxRig's hexagonal cyan dome and FlowerFairyController's breathing wings.
    /// Optional [Space] or Left-Mouse hold during inhale/hold produces golden sync ripples;
    /// auto-advances smoothly with ZERO failure even without holding any key.
    /// Logs telemetry event `minigame_breath_sync`.
    /// </summary>
    public sealed class PacedBreathSyncMiniGame : MonoBehaviour
    {
        public const float InhaleSeconds = 4f;
        public const float HoldSeconds = 2f;
        public const float ExhaleSeconds = 4f;
        public const float CycleSeconds = InhaleSeconds + HoldSeconds + ExhaleSeconds;
        public const int DefaultTotalCycles = 4;

        public bool IsActive => isActive;
        public bool IsCompleted => isCompleted;
        public bool IsBlockingMovement => isActive;
        public int CompletedCycles => completedCycles;
        public int TotalCycles => totalCycles;
        public int CurrentCycleDisplay => Mathf.Clamp(completedCycles + 1, 1, totalCycles);
        public float BreathPhase01 => breathPhase01;
        public string BreathPhaseLabel => breathPhaseLabel;
        public float Progress01 => totalCycles > 0
            ? Mathf.Clamp01(breathClock / (totalCycles * CycleSeconds))
            : 1f;
        public string Title => "栈道息语 · 节律呼吸共鸣";
        public string Instruction => isActive
            ? $"{breathPhaseLabel} · 第 {CurrentCycleDisplay}/{totalCycles} 轮（可按住 [Space]/左键跟随吸气，松开呼气）"
            : "走上木栈道尽头灯台，按 [E] 开启 4 轮 4-2-4 节律呼吸";
        public string ContextPrompt { get; private set; } = "";
        public Vector3 StationWorldPos => stationWorldPos;

        private RegulationContext ctx;
        private Vector3 stationWorldPos;
        private Action<int, int, float> onCycleCompleted;
        private Action onCompleted;

        private GameObject miniGameRoot;
        private GameObject stationObj;
        private LineRenderer syncHaloRing;
        private Material syncHaloMat;
        private readonly List<Material> ownedMaterials = new List<Material>();

        private int totalCycles = DefaultTotalCycles;
        private int completedCycles;
        private bool isInitialized;
        private bool isActive;
        private bool isCompleted;
        private float breathClock;
        private float breathPhase01;
        private string breathPhaseLabel = "吸气 · 舒展";
        private float cycleInhaleHoldSeconds;
        private float rippleCooldown;

        private static readonly Color CyanColor = new Color(0.35f, 0.94f, 0.98f, 1f);
        private static readonly Color GoldSyncColor = new Color(1.00f, 0.86f, 0.48f, 1f);

        public void Initialize(
            RegulationContext context,
            Vector3 pierStationWorldPos,
            int cycles = DefaultTotalCycles,
            Action<int, int, float> cycleCompletedCallback = null,
            Action completedCallback = null)
        {
            Cleanup();
            ctx = context;
            stationWorldPos = pierStationWorldPos;
            if (ctx != null && ctx.IsOpenWorld)
            {
                // Clamp strictly to Dusk Lake wooden pier deck elevation so overhead lantern posts never pull the ring upward
                stationWorldPos.y = Mathf.Min(stationWorldPos.y, 12.6f + 0.85f);
            }
            totalCycles = Mathf.Max(2, cycles);
            onCycleCompleted = cycleCompletedCallback;
            onCompleted = completedCallback;

            completedCycles = 0;
            breathClock = 0f;
            breathPhase01 = 0f;
            breathPhaseLabel = "吸气 · 舒展";
            cycleInhaleHoldSeconds = 0f;
            rippleCooldown = 0f;
            isActive = false;
            isCompleted = false;

            BuildStationProps();
            isInitialized = true;
            ContextPrompt = "前往木栈道尽头呼吸灯台";
        }

        public void BeginBreathing()
        {
            if (!isInitialized || isCompleted || isActive) return;

            isActive = true;
            breathClock = completedCycles * CycleSeconds;
            cycleInhaleHoldSeconds = 0f;
            rippleCooldown = 0f;

            Vector3 fairySpot = stationWorldPos + Vector3.up * 1.95f;
            ctx?.flowerFairy?.BeginBreathGuidance(fairySpot, ctx.playerTransform);
            ctx?.vfxRig?.SetBreathSanctuaryActive(true, 0.1f);
            ctx?.PlaySoftChime?.Invoke();

            if (syncHaloRing != null) syncHaloRing.gameObject.SetActive(true);
            ContextPrompt = $"吸气 · 舒展 · 第 {CurrentCycleDisplay}/{totalCycles} 轮 · [E] 暂歇";
        }

        public void PauseBreathing()
        {
            if (!isActive) return;
            isActive = false;
            breathPhase01 = 0f;
            ctx?.flowerFairy?.EndBreathGuidance(ctx.playerTransform);
            ctx?.vfxRig?.SetBreathSanctuaryActive(false, 0f);
            ctx?.cameraController?.ClearCameraOverride();
            if (syncHaloRing != null) syncHaloRing.gameObject.SetActive(false);
        }

        public void Tick(float deltaTime, bool interactPressed, GameObject clickedObject)
        {
            if (!isInitialized || isCompleted) return;

            if (!isActive)
            {
                bool clickedStation = clickedObject != null && stationObj != null &&
                                      (clickedObject == stationObj || clickedObject.transform.IsChildOf(stationObj.transform));
                float dist = ctx != null && ctx.playerTransform != null
                    ? Vector3.Distance(ctx.playerTransform.position, stationWorldPos)
                    : 0f;

                if (clickedStation || (dist < 4.4f && interactPressed))
                {
                    BeginBreathing();
                }
                else if (dist < 4.4f)
                {
                    ContextPrompt = "[E] 呼吸灯台 · 开启 4-2-4 节律呼吸共鸣";
                }
                else
                {
                    ContextPrompt = $"走上木栈道尽头呼吸灯台 · 距离 {Mathf.CeilToInt(dist)} m";
                }
                return;
            }

            if (interactPressed)
            {
                PauseBreathing();
                ContextPrompt = "[E] 继续完成剩余呼吸节律";
                return;
            }

            breathClock += deltaTime;
            float cycleTime = breathClock % CycleSeconds;
            bool isInhaleOrHold;

            if (cycleTime < InhaleSeconds)
            {
                breathPhase01 = Mathf.SmoothStep(0f, 1f, cycleTime / InhaleSeconds);
                breathPhaseLabel = "吸气 · 舒展";
                isInhaleOrHold = true;
            }
            else if (cycleTime < InhaleSeconds + HoldSeconds)
            {
                breathPhase01 = 1f;
                breathPhaseLabel = "停顿 · 安稳";
                isInhaleOrHold = true;
            }
            else
            {
                float exT = (cycleTime - InhaleSeconds - HoldSeconds) / ExhaleSeconds;
                breathPhase01 = 1f - Mathf.SmoothStep(0f, 1f, exT);
                breathPhaseLabel = "呼气 · 沉静";
                isInhaleOrHold = false;
            }

            // Optional Space or Left-Click follow (purely positive feedback, zero penalty if unpressed)
            bool pointerOverUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            bool holdingFollow = (Keyboard.current != null && Keyboard.current.spaceKey.isPressed) ||
                                 (!pointerOverUi && Mouse.current != null && Mouse.current.leftButton.isPressed);

            if (isInhaleOrHold && holdingFollow)
            {
                cycleInhaleHoldSeconds += deltaTime;
                rippleCooldown -= deltaTime;
                if (rippleCooldown <= 0f)
                {
                    rippleCooldown = 1.25f;
                    Vector3 center = ctx != null && ctx.playerTransform != null ? ctx.playerTransform.position : stationWorldPos;
                    FoliageInteractionBridge.Instance?.TriggerMagicPulse(center, 7.5f, 1.3f, 0.55f);
                    LakeFloatingLantern.NotifyWaterPulse(center, 14f, 0.45f);
                }
            }

            // Sync Hex Dome + Flower Fairy wings + golden sync halo ring
            ctx?.vfxRig?.UpdateBreathPhase(breathPhase01);
            ctx?.flowerFairy?.SetBreathState(breathPhase01);
            UpdateSyncHaloVisual(holdingFollow && isInhaleOrHold);
            UpdateSereneCamera();

            int doneNow = Mathf.Min(totalCycles, Mathf.FloorToInt(breathClock / CycleSeconds));
            while (completedCycles < doneNow)
            {
                completedCycles++;
                float holdRatio = Mathf.Clamp01(cycleInhaleHoldSeconds / (InhaleSeconds + HoldSeconds));
                cycleInhaleHoldSeconds = 0f;

                ctx?.PlaySoftChime?.Invoke();
                Vector3 center = ctx != null && ctx.playerTransform != null ? ctx.playerTransform.position : stationWorldPos;
                FoliageInteractionBridge.Instance?.TriggerMagicPulse(center, 9.5f, 1.5f, 0.65f);
                ctx?.LogInteraction?.Invoke("minigame_breath_sync", $"cycle_{completedCycles}", $"hold_ratio={holdRatio:F2}");
                onCycleCompleted?.Invoke(completedCycles, totalCycles, holdRatio);
            }

            ContextPrompt = $"{breathPhaseLabel} · 第 {CurrentCycleDisplay}/{totalCycles} 轮 · 可按住 [Space] 跟随 · [E] 暂歇";

            if (completedCycles >= totalCycles)
            {
                FinishBreathing();
            }
        }

        public void ForceAdvanceStepForTest()
        {
            if (!isInitialized || isCompleted) return;
            if (!isActive) BeginBreathing();

            completedCycles++;
            breathClock = completedCycles * CycleSeconds;
            breathPhase01 = 0.5f;
            float syntheticRatio = 0.80f;
            ctx?.LogInteraction?.Invoke("minigame_breath_sync", $"cycle_{completedCycles}", $"hold_ratio={syntheticRatio:F2}");
            onCycleCompleted?.Invoke(completedCycles, totalCycles, syntheticRatio);

            if (completedCycles >= totalCycles)
            {
                FinishBreathing();
            }
        }

        public void ApplyShowcaseState(bool active)
        {
            if (!isInitialized) return;
            isActive = active;
            breathPhase01 = active ? 0.72f : 0f;
            breathPhaseLabel = "吸气 · 舒展";
            completedCycles = active ? 1 : 0;
            breathClock = active ? CycleSeconds + 2.8f : 0f;

            if (active)
            {
                ctx?.vfxRig?.SetBreathSanctuaryActive(true, breathPhase01);
                ctx?.flowerFairy?.BeginBreathGuidance(stationWorldPos + Vector3.up * 1.95f, ctx.playerTransform);
                ctx?.flowerFairy?.SetBreathState(breathPhase01);
                if (syncHaloRing != null)
                {
                    syncHaloRing.gameObject.SetActive(true);
                    UpdateSyncHaloVisual(true);
                }
            }
            else
            {
                ctx?.vfxRig?.SetBreathSanctuaryActive(false, 0f);
                if (syncHaloRing != null) syncHaloRing.gameObject.SetActive(false);
            }
        }

        private void FinishBreathing()
        {
            if (isCompleted) return;
            isActive = false;
            isCompleted = true;
            breathPhase01 = 0f;

            ctx?.flowerFairy?.EndBreathGuidance(ctx.playerTransform);
            ctx?.flowerFairy?.Celebrate();
            ctx?.vfxRig?.SetBreathSanctuaryActive(false, 0f);
            ctx?.cameraController?.ClearCameraOverride();
            ctx?.PlaySoftChime?.Invoke();
            if (syncHaloRing != null) syncHaloRing.gameObject.SetActive(false);

            ContextPrompt = "四轮 4-2-4 节律呼吸已完成 · 静享暮色湖面";
            onCompleted?.Invoke();
        }

        private void UpdateSereneCamera()
        {
            if (ctx == null || ctx.cameraController == null) return;
            Vector3 anchor = ctx.flowerFairy != null ? ctx.flowerFairy.transform.position : (stationWorldPos + Vector3.up * 1.9f);
            Vector3 backDir = ctx.stageRoot != null ? -ctx.stageRoot.forward : Vector3.right;
            backDir.y = 0f;
            if (backDir.sqrMagnitude < 0.01f) backDir = Vector3.right;
            backDir.Normalize();

            Vector3 camPos = anchor + backDir * 3.8f + Vector3.up * 0.45f;
            Quaternion camRot = Quaternion.LookRotation((anchor + Vector3.up * 0.05f - camPos).normalized);
            ctx.cameraController.SetCameraOverride(camPos, camRot, 50f);
        }

        private void UpdateSyncHaloVisual(bool goldSync)
        {
            if (syncHaloRing == null) return;
            float scale = Mathf.Lerp(0.85f, 1.48f, breathPhase01);
            syncHaloRing.transform.localScale = new Vector3(scale, 1f, scale);
            if (syncHaloMat != null)
            {
                Color baseCol = Color.Lerp(CyanColor, GoldSyncColor, goldSync ? 0.68f : 0.28f);
                float intensity = Mathf.Lerp(0.75f, 0.95f, breathPhase01);
                Color c = new Color(baseCol.r * intensity, baseCol.g * intensity, baseCol.b * intensity, Mathf.Lerp(0.42f, 0.72f, breathPhase01));
                if (syncHaloMat.HasProperty("_BaseColor")) syncHaloMat.SetColor("_BaseColor", c);
                if (syncHaloMat.HasProperty("_Color")) syncHaloMat.SetColor("_Color", c);
            }
        }

        private void BuildStationProps()
        {
            miniGameRoot = new GameObject("MiniGame_PacedBreathSync");
            if (ctx != null && ctx.stageRoot != null)
            {
                miniGameRoot.transform.SetParent(ctx.stageRoot, true);
            }
            miniGameRoot.transform.position = Vector3.zero;
            miniGameRoot.transform.rotation = Quaternion.identity;

            stationObj = new GameObject("BreathSyncPedestal");
            stationObj.transform.SetParent(miniGameRoot.transform, true);
            stationObj.transform.position = stationWorldPos;
            var col = stationObj.AddComponent<SphereCollider>();
            col.radius = 2.0f;
            col.isTrigger = true;

            syncHaloMat = CreateSoftHaloMaterial("M_BreathSyncHalo", new Color(CyanColor.r * 0.95f, CyanColor.g * 0.95f, CyanColor.b * 0.95f, 0.65f));
            var ringGo = new GameObject("BreathSyncRing");
            ringGo.transform.SetParent(stationObj.transform, false);
            ringGo.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            syncHaloRing = ringGo.AddComponent<LineRenderer>();
            syncHaloRing.useWorldSpace = false;
            syncHaloRing.loop = true;
            syncHaloRing.positionCount = 48;
            syncHaloRing.widthMultiplier = 0.045f;
            syncHaloRing.sharedMaterial = syncHaloMat;
            syncHaloRing.shadowCastingMode = ShadowCastingMode.Off;
            for (int i = 0; i < 48; i++)
            {
                float a = i * Mathf.PI * 2f / 48f;
                syncHaloRing.SetPosition(i, new Vector3(Mathf.Cos(a) * 1.9f, 0f, Mathf.Sin(a) * 1.9f));
            }
            ringGo.SetActive(false);
        }

        private Material CreateSoftHaloMaterial(string matName, Color color)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            var mat = new Material(shader) { name = matName };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            mat.renderQueue = 3100;
            ownedMaterials.Add(mat);
            return mat;
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        public void Cleanup()
        {
            if (isActive)
            {
                PauseBreathing();
            }
            if (miniGameRoot != null)
            {
                SafeDestroy(miniGameRoot);
                miniGameRoot = null;
            }
            for (int i = 0; i < ownedMaterials.Count; i++)
            {
                SafeDestroy(ownedMaterials[i]);
            }
            ownedMaterials.Clear();
            stationObj = null;
            syncHaloRing = null;
            isInitialized = false;
            isActive = false;
        }

        private void OnDestroy() => Cleanup();
    }
}
