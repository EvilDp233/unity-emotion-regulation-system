using System.Collections.Generic;
using UnityEngine;

namespace EmoReg
{
    /// <summary>
    /// H2 (Happy -> Calm Down): Lake pier breathing station with Flower Fairy 4-2-4 (inhale 4s / hold 2s / exhale 4s) guidance.
    /// Smoothly shifts warm sunset atmosphere toward tranquil dusk indigo over 4 cycles.
    /// </summary>
    public sealed class FairyBreathKernel : MonoBehaviour, IRegulationKernel
    {
        public const float InhaleSeconds = 4f;
        public const float HoldSeconds = 2f;
        public const float ExhaleSeconds = 4f;
        public const float CycleSeconds = InhaleSeconds + HoldSeconds + ExhaleSeconds;

        private RegulationContext ctx;
        private Transform stationAnchor;
        private readonly List<Material> ownedMaterials = new List<Material>();
        private int totalCycles = 4;
        private int completedCycles;
        private bool breathingActive;
        private float breathClock;

        public string ObjectiveTitle => IsCompleted
            ? "暮色湖畔 · 呼吸引导完成"
            : (breathingActive ? $"随花精灵节律呼吸（{Mathf.Min(completedCycles + 1, totalCycles)}/{totalCycles}）" : "前往湖畔灯台与花精灵呼吸");

        public string ObjectiveDetail => IsCompleted
            ? "晚霞已沉静为宁静暮色，可继续凭栏静坐，或等待进入后测。"
            : "走上木栈道靠近发光灯台后按 E，跟随花精灵羽翼与光环完成 4 轮 4-2-4 呼吸。";

        public string ContextPrompt { get; private set; } = "";
        public float Progress => totalCycles > 0 ? Mathf.Clamp01((float)completedCycles / totalCycles) : 1f;
        public int CompletedCount => completedCycles;
        public int TotalCount => totalCycles;
        public bool IsCompleted => completedCycles >= totalCycles;
        public bool IsBlockingMovement => breathingActive;
        public bool IsBreathingActive => breathingActive;
        public float CurrentBreathExpansion { get; private set; }
        public Transform ActiveWaypoint => IsCompleted ? null : stationAnchor;

        public void Initialize(RegulationContext context)
        {
            ctx = context;
            totalCycles = Mathf.Max(2, ctx.route.targetTaskCount);
            completedCycles = 0;
            breathingActive = false;
            breathClock = 0f;
            CurrentBreathExpansion = 0f;

            Vector3 rawStationPos = ctx.openWorldTerrain != null
                ? new Vector3(0f, 0f, 17.5f)
                : new Vector3(0f, 0f, 11.5f);
            Vector3 stationPos = ctx.ResolveSpawnLocalPosition(rawStationPos, 0f, preferWalkableDeck: true);
            GameObject lantern = ArtSlotResolver.InstantiateSlot(
                ctx.artCatalog,
                ArtSlotIds.PropMemoryLantern,
                ctx.stageRoot,
                stationPos,
                Quaternion.identity,
                parent => BuildBreathStation(parent, ctx.route.accentColor),
                out _);
            lantern.name = "DuskBreathStation";
            stationAnchor = lantern.transform;

            ctx.ShowFairyMessage?.Invoke(ctx.route.entryGuideLine);
        }

        public void Tick(float deltaTime, bool interactPressed, GameObject clickedObject)
        {
            if (breathingActive)
            {
                TickBreathing(deltaTime, interactPressed);
                return;
            }

            if (IsCompleted)
            {
                ContextPrompt = "四轮节律呼吸已完成 · 静享暮色湖面";
                return;
            }

            float dist = stationAnchor != null
                ? Vector3.Distance(ctx.playerTransform.position, stationAnchor.position)
                : 0f;
            if (dist < 3.8f)
            {
                ContextPrompt = "[ E ] 与花精灵开启 4-2-4 节律呼吸（吸气 4 秒 · 停顿 2 秒 · 呼气 4 秒）";
                if (interactPressed)
                {
                    StartBreathing();
                }
            }
            else
            {
                ContextPrompt = $"沿木栈道前往湖畔灯台 · 距离 {Mathf.CeilToInt(dist)} m";
            }
        }

        public void ForceAdvanceStepForTest()
        {
            if (IsCompleted) return;
            if (!breathingActive) StartBreathing();
            completedCycles++;
            breathClock = completedCycles * CycleSeconds;
            ctx.LogInteraction?.Invoke("breath_cycle", "flower_fairy", $"{completedCycles}/{totalCycles}");
            ctx.SetAtmosphereProgress(Progress);
            if (IsCompleted) FinishBreathing();
        }

        private void StartBreathing()
        {
            breathingActive = true;
            breathClock = completedCycles * CycleSeconds;
            Vector3 fairySpot = stationAnchor.position + Vector3.up * 1.85f;
            ctx.flowerFairy?.BeginBreathGuidance(fairySpot, ctx.playerTransform);
            ctx.LogInteraction?.Invoke("breath_begin", "flower_fairy", "4-2-4");
            ctx.ShowFairyMessage?.Invoke("跟着我的翅膀和光环：慢慢吸气、轻停片刻，再缓缓呼出。");
        }

        private void TickBreathing(float dt, bool cancelPressed)
        {
            if (cancelPressed)
            {
                breathingActive = false;
                CurrentBreathExpansion = 0f;
                ctx.flowerFairy?.EndBreathGuidance(ctx.playerTransform);
                ctx.cameraController?.ClearCameraOverride();
                ctx.LogInteraction?.Invoke("breath_pause", "flower_fairy", $"{completedCycles}/{totalCycles}");
                return;
            }

            breathClock += dt;
            float cycleTime = breathClock % CycleSeconds;
            float expansion;
            string phaseText;
            if (cycleTime < InhaleSeconds)
            {
                expansion = Mathf.SmoothStep(0f, 1f, cycleTime / InhaleSeconds);
                phaseText = "吸气 · 跟随花精灵舒展双翼";
            }
            else if (cycleTime < InhaleSeconds + HoldSeconds)
            {
                expansion = 1f;
                phaseText = "轻停 · 感受此刻的安稳";
            }
            else
            {
                expansion = 1f - Mathf.SmoothStep(0f, 1f, (cycleTime - InhaleSeconds - HoldSeconds) / ExhaleSeconds);
                phaseText = "呼气 · 随晚霞一起缓缓沉静";
            }

            CurrentBreathExpansion = expansion;
            ctx.flowerFairy?.SetBreathState(expansion);

            if (ctx.flowerFairy != null && ctx.cameraController != null)
            {
                Vector3 fairyPos = ctx.flowerFairy.transform.position;
                Vector3 backDir = ctx.stageRoot != null ? -ctx.stageRoot.forward : Vector3.back;
                backDir.y = 0f;
                if (backDir.sqrMagnitude < 0.001f) backDir = Vector3.back;
                backDir.Normalize();
                Vector3 camPos = fairyPos + backDir * 3.1f + Vector3.up * 0.25f;
                Quaternion camRot = Quaternion.LookRotation((fairyPos + Vector3.up * 0.1f) - camPos);
                ctx.cameraController.SetCameraOverride(camPos, camRot, 48f);
            }

            float continuousProgress = Mathf.Clamp01(breathClock / (totalCycles * CycleSeconds));
            ctx.SetAtmosphereProgress(continuousProgress);

            int doneNow = Mathf.Min(totalCycles, Mathf.FloorToInt(breathClock / CycleSeconds));
            while (completedCycles < doneNow)
            {
                completedCycles++;
                ctx.PlaySoftChime?.Invoke();
                ctx.LogInteraction?.Invoke("breath_cycle", "flower_fairy", $"{completedCycles}/{totalCycles}");
            }

            ContextPrompt = $"{phaseText}  ·  第 {Mathf.Min(completedCycles + 1, totalCycles)}/{totalCycles} 轮  ·  [ E ] 暂停";

            if (completedCycles >= totalCycles)
            {
                FinishBreathing();
            }
        }

        private void FinishBreathing()
        {
            breathingActive = false;
            CurrentBreathExpansion = 0f;
            ctx.flowerFairy?.EndBreathGuidance(ctx.playerTransform);
            ctx.flowerFairy?.Celebrate();
            ctx.cameraController?.ClearCameraOverride();
            ctx.SetAtmosphereProgress(1f);
            ctx.ShowFairyMessage?.Invoke(ctx.route.completeGuideLine);
        }

        private GameObject BuildBreathStation(Transform parent, Color accent)
        {
            var root = new GameObject("BreathStation_Fallback");
            root.transform.SetParent(parent, false);
            Material wood = ArtSlotResolver.CreateUrpLitMaterial(new Color(0.28f, 0.22f, 0.18f), 0.12f);
            Material glow = ArtSlotResolver.CreateUrpLitMaterial(accent, 0.2f, accent * 1.6f);
            ownedMaterials.Add(wood);
            ownedMaterials.Add(glow);

            var deck = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            deck.transform.SetParent(root.transform, false);
            deck.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            deck.transform.localScale = new Vector3(3.6f, 0.08f, 3.6f);
            deck.GetComponent<Renderer>().sharedMaterial = wood;

            var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            orb.transform.SetParent(root.transform, false);
            orb.transform.localPosition = new Vector3(0f, 1.35f, 0.8f);
            orb.transform.localScale = Vector3.one * 0.35f;
            orb.GetComponent<Renderer>().sharedMaterial = glow;
            return root;
        }

        public void Cleanup()
        {
            ctx?.cameraController?.ClearCameraOverride();
            foreach (Material m in ownedMaterials)
            {
                if (m == null) continue;
                if (Application.isPlaying) Destroy(m);
                else DestroyImmediate(m);
            }
            ownedMaterials.Clear();
        }

        private void OnDestroy() => Cleanup();
    }
}
