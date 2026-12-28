using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace EmoReg
{
    /// <summary>
    /// 4-Act Main Quest Director for 05_OpenWorld_SylvaRealm implementing IRegulationKernel.
    /// Orchestrates Procedural Rhetoric act progression, WorldWayfindingGuide ([Q]), all 5 embodied mini-games,
    /// EmotionMagicController synergy, dual-track Formal/Demo pacing (180s min / 360s target / 480s hard max),
    /// strict Control_FreeRoam isolation, atmosphere mirroring, and all 10 fine-grained events.csv telemetry hooks.
    /// Completely independent of HUD GameObjects so EditMode/PlayMode validation drives identical logic.
    /// </summary>
    public sealed class MainQuestDirector : MonoBehaviour, IRegulationKernel
    {
        [Header("Dual-Track Formal Pacing (Seconds)")]
        public float minFormalCompleteSeconds = 180f;
        public float targetFormalSeconds = 360f;
        public float maxFormalSeconds = 480f;

        // ------------------------------------------------------------------ Public State & Properties

        public RegulationPathId ActivePath { get; private set; } = RegulationPathId.Control_FreeRoam;
        public QuestActDefinition[] Acts { get; private set; } = Array.Empty<QuestActDefinition>();
        public int CurrentActIndex { get; private set; }
        public QuestActDefinition CurrentAct =>
            (!IsControlMode && Acts != null && CurrentActIndex >= 0 && CurrentActIndex < Acts.Length)
                ? Acts[CurrentActIndex]
                : null;
        public int CompletedActCount { get; private set; }
        public bool AllActsCompleted => !IsControlMode && Acts != null && Acts.Length > 0 && CompletedActCount >= Acts.Length;
        public bool IsControlMode => ActivePath == RegulationPathId.Control_FreeRoam;
        public float ElapsedSeconds => elapsedSeconds;

        public bool IsMiniGameActive
        {
            get
            {
                if (IsControlMode) return false;
                if (showcaseOverrideActive) return showcaseMiniGameActive;
                if (savoringMiniGame != null && savoringMiniGame.IsActive) return true;
                if (lanternMiniGame != null && lanternMiniGame.IsActive) return true;
                if (breathMiniGame != null && breathMiniGame.IsActive) return true;
                if (groundingMiniGame != null && groundingMiniGame.IsActive) return true;
                if (echoMiniGame != null && echoMiniGame.IsActive) return true;
                return false;
            }
        }

        public bool IsBreathMiniGameActive
        {
            get
            {
                if (IsControlMode) return false;
                if (showcaseOverrideActive)
                {
                    return showcaseMiniGameActive && CurrentAct != null && CurrentAct.miniGameType == QuestMiniGameType.PacedBreathSync;
                }
                return breathMiniGame != null && breathMiniGame.IsActive;
            }
        }

        public float CurrentBreathPhase01 =>
            breathMiniGame != null ? breathMiniGame.BreathPhase01 : (IsBreathMiniGameActive ? 0.72f : 0f);

        public string CurrentBreathPhaseLabel =>
            breathMiniGame != null ? breathMiniGame.BreathPhaseLabel : "吸气 · 舒展";

        public string ActiveMiniGameTitle => ResolveMiniGameTitle();
        public string ActiveMiniGameInstruction => ResolveMiniGameInstruction();
        public float ActiveMiniGameProgress01 => ResolveCurrentActSubProgress01();

        public Vector3 CurrentTargetWorldPos { get; private set; }
        public string CurrentTargetLabel { get; private set; } = "";
        public bool HasActiveTarget { get; private set; }
        public bool WayfindingActive => wayfindingGuide != null && wayfindingGuide.IsActive;
        public MagicWorldInteractables WorldInteractables => worldInteractables;

        public bool IsReadyForPostTestInvite
        {
            get
            {
                if (ctx != null && ctx.session != null && ctx.session.runMode == RunMode.Demo)
                {
                    return true;
                }
                if (IsControlMode)
                {
                    return elapsedSeconds >= targetFormalSeconds;
                }
                return AllActsCompleted && elapsedSeconds >= minFormalCompleteSeconds;
            }
        }

        public bool HasReachedHardMaxDuration => elapsedSeconds >= maxFormalSeconds;

        // IRegulationKernel implementation
        public string ObjectiveTitle => ResolveObjectiveTitle();
        public string ObjectiveDetail => ResolveObjectiveDetail();
        public string ContextPrompt { get; private set; } = "";
        public float Progress => ComputeOverallProgress01();
        public int CompletedCount => CompletedActCount;
        public int TotalCount => IsControlMode ? 0 : (Acts != null ? Acts.Length : 0);
        public bool IsCompleted => AllActsCompleted;
        public bool IsBlockingMovement => ResolveBlockingMovement();
        public Transform ActiveWaypoint => HasActiveTarget ? waypointAnchor : null;

        // ------------------------------------------------------------------ Public Events

        public event Action<QuestActDefinition> OnActStarted;
        public event Action<QuestActDefinition> OnActCompleted;
        public event Action<FairyMood, string, string> OnFairyDialogue;
        public event Action<string, string, string> OnChapterBanner;
        public event Action<Vector3, string> OnWayfindingPulse;
        public event Action OnPostTestInviteReady;

        // ------------------------------------------------------------------ Internal Runtime State

        private RegulationContext ctx;
        private WorldWayfindingGuide wayfindingGuide;
        private GameObject worldInteractablesHost;
        private MagicWorldInteractables worldInteractables;
        private GameObject questWorldRoot;
        private Transform waypointAnchor;
        private readonly List<Material> ownedMaterials = new List<Material>();
        private readonly List<GameObject> activeActProps = new List<GameObject>();

        // Modular Embodied MiniGames
        private SavoringViewpointMiniGame savoringMiniGame;
        private LakeLanternReleaseMiniGame lanternMiniGame;
        private PacedBreathSyncMiniGame breathMiniGame;
        private SensoryGroundingMiniGame groundingMiniGame;
        private EchoSequenceMiniGame echoMiniGame;

        // Lightweight inline act props (Intro beacon, GatherMotes, MeadowBloom, FogClear, ReflectionAnchor, HopeLantern)
        private GameObject singleAnchorObj;
        private Vector3 singleAnchorPos;
        private readonly List<GameObject> gatherMotes = new List<GameObject>();
        private int gatherCollectedCount;
        private readonly List<GameObject> fogClusters = new List<GameObject>();
        private int fogClearedCount;
        private GameObject meadowBloomRoot;
        private readonly List<Transform> meadowFlowers = new List<Transform>();
        private bool meadowBloomTriggered;
        private bool reflectionModalOpen;
        private bool reflectionDone;
        private GameObject hopeLanternObj;
        private float hopeLanternRiseClock;

        private float elapsedSeconds;
        private float actStartElapsedSeconds;
        private bool postTestInviteEmitted;
        private bool showcaseOverrideActive;
        private bool showcaseMiniGameActive;
        private string lastWorldStoryLine = "";
        private float lastWorldStoryTime = -10f;

        // ------------------------------------------------------------------ Lifecycle

        public void Initialize(RegulationContext context)
        {
            Cleanup();
            ctx = context;
            elapsedSeconds = 0f;
            actStartElapsedSeconds = 0f;
            postTestInviteEmitted = false;
            showcaseOverrideActive = false;
            showcaseMiniGameActive = false;
            lastWorldStoryLine = "";
            lastWorldStoryTime = -10f;

            bool isControl = (ctx != null && ctx.session != null && ctx.session.studyGroup == StudyGroup.Control) ||
                             (ctx != null && ctx.route != null && ctx.route.pathId == RegulationPathId.Control_FreeRoam);

            ActivePath = isControl
                ? RegulationPathId.Control_FreeRoam
                : (ctx != null && ctx.route != null ? ctx.route.pathId : RegulationPathId.Happy_Maintain);

            Acts = MainQuestCatalog.GetActsForPath(ActivePath);
            CurrentActIndex = 0;
            CompletedActCount = 0;
            HasActiveTarget = false;
            CurrentTargetLabel = "";
            CurrentTargetWorldPos = ctx != null && ctx.playerTransform != null ? ctx.playerTransform.position : Vector3.zero;

            EnsureWorldInteractablesInitialized(isControl);

            if (IsControlMode)
            {
                // Strict experimental control isolation: spawn ZERO props, ZERO wayfinding, ZERO dialogues/banners,
                // and strictly suppress 100% of MagicWorldInteractables / wind rings / updraft columns.
                ContextPrompt = "沿着喜欢的方向自由漫游，感受森林光影与微风";
                ctx?.SetAtmosphereProgress(0.5f);
                return;
            }

            EnsureWorldRootAndGuide();
            ctx?.SetAtmosphereProgress(0f);

            if (Acts.Length > 0)
            {
                StartAct(0);
            }
        }

        public void Tick(float deltaTime, bool interactPressed, GameObject clickedObject)
        {
            float dt = Mathf.Max(0f, deltaTime);
            elapsedSeconds += dt;

            if (hopeLanternObj != null)
            {
                hopeLanternRiseClock += dt;
                hopeLanternObj.transform.position += new Vector3(Mathf.Sin(hopeLanternRiseClock * 0.9f) * 0.35f, 1.45f, Mathf.Cos(hopeLanternRiseClock * 0.7f) * 0.25f) * dt;
            }

            if (IsControlMode)
            {
                ContextPrompt = "自由漫步森境 · 按自己的节奏欣赏光影与微风";
                CheckPostTestInviteNotification();
                return;
            }

            if (AllActsCompleted)
            {
                HasActiveTarget = false;
                ContextPrompt = IsReadyForPostTestInvite
                    ? "四幕旅程已圆满完成 · 可随时点击右上角进入后测，或继续漫步森境"
                    : "四幕主线已完成 · 欢迎在森境再多停留片刻，静享余韵";
                CheckPostTestInviteNotification();
                return;
            }

            QuestActDefinition act = CurrentAct;
            if (act != null)
            {
                TickCurrentAct(act, dt, interactPressed, clickedObject);
                RefreshActiveTarget(act);
                if (wayfindingGuide != null && wayfindingGuide.IsActive && HasActiveTarget)
                {
                    wayfindingGuide.UpdateTarget(CurrentTargetWorldPos);
                }
            }

            CheckPostTestInviteNotification();
        }

        public void TriggerWayfindingPulse()
        {
            if (IsControlMode || !HasActiveTarget) return;

            EnsureWorldRootAndGuide();
            wayfindingGuide?.PulsePathTo(CurrentTargetWorldPos, 6f);
            ctx?.flowerFairy?.LeadTowardBriefly(CurrentTargetWorldPos, 4.5f);
            ctx?.PlaySoftChime?.Invoke();

            QuestActDefinition act = CurrentAct;
            string hint = act != null && !string.IsNullOrEmpty(act.wayfindingDirectionHint)
                ? act.wayfindingDirectionHint
                : $"沿着流光风痕前往「{CurrentTargetLabel}」吧。";

            Vector3 pPos = ctx != null && ctx.playerTransform != null ? ctx.playerTransform.position : Vector3.zero;
            float dist = Vector3.Distance(pPos, CurrentTargetWorldPos);
            string tag = $"act_{CurrentActIndex + 1}_{(act != null ? act.miniGameType.ToString().ToLowerInvariant() : "target")}";
            ctx?.LogInteraction?.Invoke("wayfinding_pulse", tag, $"dist={dist:F1}m");

            OnWayfindingPulse?.Invoke(CurrentTargetWorldPos, hint);
            ctx?.ShowFairyMessage?.Invoke(hint);
            ctx?.LogInteraction?.Invoke("fairy_dialogue", $"act_{CurrentActIndex + 1}_wayfinding", $"mood={FairyMood.Smile}");
        }

        public bool TryHandleMagicCast(EmotionMagicSlot slot, Vector3 origin, out Vector3 targetPos)
        {
            targetPos = Vector3.zero;
            if (IsControlMode || AllActsCompleted || CurrentAct == null) return false;

            QuestActDefinition act = CurrentAct;
            switch (slot)
            {
                case EmotionMagicSlot.LuminaDraw:
                    if (act.miniGameType == QuestMiniGameType.GatherMotes)
                    {
                        return TryPullNearestGatherMote(origin, 22f, out targetPos);
                    }
                    if (act.miniGameType == QuestMiniGameType.EchoSequence && echoMiniGame != null)
                    {
                        return echoMiniGame.TryHandleLuminaCast(origin, 24f, out targetPos);
                    }
                    return false;

                case EmotionMagicSlot.ZephyrBloom:
                    if (act.miniGameType == QuestMiniGameType.FogClear)
                    {
                        int cleared = ClearFogWithinRadius(origin, 14f, out Vector3 lastFogPos);
                        if (cleared > 0)
                        {
                            targetPos = lastFogPos;
                            return true;
                        }
                        return false;
                    }
                    if (act.miniGameType == QuestMiniGameType.MeadowBloom && !meadowBloomTriggered &&
                        Vector3.Distance(origin, singleAnchorPos) <= 16f)
                    {
                        targetPos = singleAnchorPos;
                        TriggerMeadowBloom();
                        return true;
                    }
                    return false;

                default:
                    return false;
            }
        }

        public void RecordJournalToggle(bool open)
        {
            int actNum = IsControlMode ? 0 : Mathf.Clamp(CurrentActIndex + 1, 1, Mathf.Max(1, TotalCount));
            ctx?.LogInteraction?.Invoke("journal_toggle", open ? "open" : "close", $"act={actNum}");
        }

        public void ForceAdvanceStepForTest()
        {
            if (IsControlMode || AllActsCompleted || CurrentAct == null) return;

            QuestActDefinition act = CurrentAct;
            switch (act.miniGameType)
            {
                case QuestMiniGameType.None:
                    CompleteCurrentAct();
                    break;
                case QuestMiniGameType.GatherMotes:
                    for (int i = 0; i < gatherMotes.Count; i++)
                    {
                        if (gatherMotes[i] != null && gatherMotes[i].activeSelf)
                        {
                            CollectGatherMote(i);
                            return;
                        }
                    }
                    CompleteCurrentAct();
                    break;
                case QuestMiniGameType.SavoringViewpoint:
                    if (savoringMiniGame != null) savoringMiniGame.ForceAdvanceStepForTest();
                    else CompleteCurrentAct();
                    break;
                case QuestMiniGameType.MeadowBloom:
                    TriggerMeadowBloom();
                    break;
                case QuestMiniGameType.LakeLanternRelease:
                    if (lanternMiniGame != null) lanternMiniGame.ForceAdvanceStepForTest();
                    else CompleteCurrentAct();
                    break;
                case QuestMiniGameType.PacedBreathSync:
                    if (breathMiniGame != null) breathMiniGame.ForceAdvanceStepForTest();
                    else CompleteCurrentAct();
                    break;
                case QuestMiniGameType.FogClear:
                    for (int i = 0; i < fogClusters.Count; i++)
                    {
                        if (fogClusters[i] != null && fogClusters[i].activeSelf)
                        {
                            ClearFogCluster(i);
                            return;
                        }
                    }
                    CompleteCurrentAct();
                    break;
                case QuestMiniGameType.SensoryGrounding:
                    if (groundingMiniGame != null) groundingMiniGame.ForceAdvanceStepForTest();
                    else CompleteCurrentAct();
                    break;
                case QuestMiniGameType.EchoSequence:
                    if (echoMiniGame != null) echoMiniGame.ForceAdvanceStepForTest();
                    else CompleteCurrentAct();
                    break;
                case QuestMiniGameType.ReflectionAnchor:
                    CompleteReflectionChoice(0);
                    break;
            }
        }

        /// <summary>
        /// Deterministic showcase setter for EditMode/PlayMode 1080p capture verification.
        /// Builds the requested path, act props, mini-game visuals, and optional wayfinding ribbon immediately.
        /// </summary>
        public void SetShowcaseState(RegulationPathId path, int actIndex, bool miniGameActive, bool wayfindingActive)
        {
            if (ctx == null)
            {
                ctx = BuildFallbackShowcaseContext(path);
            }

            ClearActiveActContent();
            wayfindingGuide?.HideImmediate();

            ActivePath = path;
            Acts = MainQuestCatalog.GetActsForPath(path);
            showcaseOverrideActive = true;
            showcaseMiniGameActive = miniGameActive && !IsControlMode;

            if (worldInteractables != null)
            {
                worldInteractables.SetControlSuppression(IsControlMode);
            }
            else if (ctx != null && ctx.IsOpenWorld)
            {
                EnsureWorldInteractablesInitialized(IsControlMode);
            }

            if (IsControlMode)
            {
                CurrentActIndex = 0;
                CompletedActCount = 0;
                HasActiveTarget = false;
                CurrentTargetLabel = "";
                ContextPrompt = "自由探索对照组 · 自由漫游森境";
                ctx?.SetAtmosphereProgress(0.5f);
                return;
            }

            EnsureWorldRootAndGuide();
            int clampedAct = Mathf.Clamp(actIndex, 0, Mathf.Max(0, Acts.Length - 1));
            CurrentActIndex = clampedAct;
            CompletedActCount = clampedAct;

            QuestActDefinition act = CurrentAct;
            if (act != null)
            {
                BuildActContent(act);
                ApplyShowcaseToMiniGame(act.miniGameType, miniGameActive);
                RefreshActiveTarget(act);
                ctx?.SetAtmosphereProgress(Progress);

                if (wayfindingActive && HasActiveTarget && wayfindingGuide != null)
                {
                    wayfindingGuide.PulsePathTo(CurrentTargetWorldPos, 6f);
                }

                ContextPrompt = $"[E] {act.actTitle}";
            }
        }

        // ------------------------------------------------------------------ Act State Machine

        private void StartAct(int index)
        {
            ClearActiveActContent();

            CurrentActIndex = index;
            actStartElapsedSeconds = elapsedSeconds;
            QuestActDefinition act = CurrentAct;
            if (act == null) return;

            BuildActContent(act);
            RefreshActiveTarget(act);
            ctx?.SetAtmosphereProgress(Progress);

            string actId = $"{ActivePath}_Act{act.actIndex + 1}";
            string grossTag = string.IsNullOrEmpty(act.grossStageCode) ? act.grossStageTag : act.grossStageCode;
            ctx?.LogInteraction?.Invoke("quest_act_start", actId, $"Gross:{grossTag}");

            OnActStarted?.Invoke(act);
            OnChapterBanner?.Invoke(act.actRoman, act.actTitle, act.grossStageTag);
            EmitFairyDialogue(act.introMood, act.introDialogue, $"act_{act.actIndex + 1}_intro");
        }

        private void CompleteCurrentAct()
        {
            QuestActDefinition finished = CurrentAct;
            if (finished == null) return;

            float actDuration = Mathf.Max(0f, elapsedSeconds - actStartElapsedSeconds);
            string actId = $"{ActivePath}_Act{finished.actIndex + 1}";
            ctx?.LogInteraction?.Invoke("quest_act_complete", actId, $"elapsed={actDuration:F1}s");

            CompletedActCount = Mathf.Min(Acts.Length, CurrentActIndex + 1);
            ctx?.SetAtmosphereProgress(Progress);
            ctx?.PlaySoftChime?.Invoke();
            ctx?.flowerFairy?.Celebrate();
            wayfindingGuide?.HideImmediate();

            OnActCompleted?.Invoke(finished);
            EmitFairyDialogue(finished.completeMood, finished.completeDialogue, $"act_{finished.actIndex + 1}_complete");

            int nextIdx = CurrentActIndex + 1;
            if (nextIdx < Acts.Length)
            {
                StartAct(nextIdx);
            }
            else
            {
                CurrentActIndex = Acts.Length;
                ClearActiveActContent();
                HasActiveTarget = false;
                CurrentTargetLabel = "";
                ctx?.SetAtmosphereProgress(1f);
                CheckPostTestInviteNotification();
            }
        }

        private void CheckPostTestInviteNotification()
        {
            if (postTestInviteEmitted || !IsReadyForPostTestInvite) return;
            postTestInviteEmitted = true;
            OnPostTestInviteReady?.Invoke();
            if (!IsControlMode && AllActsCompleted && ctx != null && ctx.session != null && ctx.session.runMode == RunMode.Formal)
            {
                ctx?.LogInteraction?.Invoke("fairy_dialogue", "post_test_invite", $"mood={FairyMood.Celebrate}");
                ctx?.ShowFairyMessage?.Invoke("四幕旅程已圆满收官，点击右上角即可随时进入后测记录此刻心情，也可以继续在森境里多逛一会儿哦。");
            }
        }

        /// <summary>
        /// Delivers a short healing micro-story from MagicWorldInteractables via the existing fairy dialogue bubble
        /// and telemetry stream without altering 4-act main quest completion gates. Strictly silent in Control_FreeRoam.
        /// </summary>
        public void DeliverMagicWorldMicroStory(FairyMood mood, string storyLine, string tag = "magic_world_story")
        {
            if (IsControlMode || string.IsNullOrWhiteSpace(storyLine)) return;

            if (Application.isPlaying &&
                string.Equals(storyLine, lastWorldStoryLine, StringComparison.Ordinal) &&
                (elapsedSeconds - lastWorldStoryTime) < 2.5f)
            {
                return;
            }

            lastWorldStoryLine = storyLine;
            lastWorldStoryTime = elapsedSeconds;
            EmitFairyDialogue(mood, storyLine, string.IsNullOrEmpty(tag) ? "magic_world_story" : tag);
        }

        private void EnsureWorldInteractablesInitialized(bool isControlGroup)
        {
            if (worldInteractables == null)
            {
                worldInteractablesHost = new GameObject("MagicWorldInteractables");
                if (ctx != null && ctx.stageRoot != null)
                {
                    worldInteractablesHost.transform.SetParent(ctx.stageRoot, true);
                }
                else
                {
                    worldInteractablesHost.transform.SetParent(transform, true);
                }
                worldInteractablesHost.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                worldInteractables = worldInteractablesHost.AddComponent<MagicWorldInteractables>();
                worldInteractables.OnMicroStoryTriggered += HandleWorldMicroStoryTriggered;
            }

            worldInteractables.InitializeForOpenWorld(
                ctx != null ? ctx.playerTransform : transform,
                ctx != null ? ctx.playerMotor : null,
                ctx != null ? ctx.flowerFairy : null,
                isControlGroup,
                ctx != null ? ctx.LogInteraction : null,
                ctx != null ? ctx.PlaySoftChime : null);
            worldInteractables.SetControlSuppression(isControlGroup);
        }

        private void HandleWorldMicroStoryTriggered(FairyMood mood, string storyLine, string tag)
        {
            DeliverMagicWorldMicroStory(mood, storyLine, tag);
        }

        private void EmitFairyDialogue(FairyMood mood, string line, string dialogueTag)
        {
            if (IsControlMode || string.IsNullOrWhiteSpace(line)) return;
            string speaker = MainQuestCatalog.GetFairySpeakerTitle(ActivePath);
            ctx?.LogInteraction?.Invoke("fairy_dialogue", dialogueTag, $"mood={mood}");
            ctx?.ShowFairyMessage?.Invoke(line);
            OnFairyDialogue?.Invoke(mood, speaker, line);
        }

        // ------------------------------------------------------------------ Act Builders & Ticks

        private void BuildActContent(QuestActDefinition act)
        {
            EnsureWorldRootAndGuide();
            bool preferDeck = ActivePath == RegulationPathId.Happy_CalmDown;
            Vector3 anchorWorld = ResolveActAnchorWorld(act.regionLocalOffset, 0f, preferDeck);

            switch (act.miniGameType)
            {
                case QuestMiniGameType.None:
                    singleAnchorPos = anchorWorld;
                    singleAnchorObj = SpawnGlowingBeacon(anchorWorld, "ActIntroLantern_" + act.actRoman, GetPathAccentColor());
                    break;

                case QuestMiniGameType.GatherMotes:
                    BuildGatherMotes(act, anchorWorld);
                    break;

                case QuestMiniGameType.SavoringViewpoint:
                    savoringMiniGame = gameObject.AddComponent<SavoringViewpointMiniGame>();
                    savoringMiniGame.Initialize(
                        ctx,
                        anchorWorld,
                        (picked, total, label) =>
                        {
                            ctx?.SetAtmosphereProgress(Progress);
                            EmitFairyDialogue(FairyMood.Smile, $"定格住「{label}」这一瞬暖光啦（{picked}/{total}）。", $"savor_pick_{picked}");
                        },
                        CompleteCurrentAct);
                    break;

                case QuestMiniGameType.MeadowBloom:
                    singleAnchorPos = anchorWorld;
                    BuildMeadowBloomFlowerbed(anchorWorld);
                    break;

                case QuestMiniGameType.LakeLanternRelease:
                    lanternMiniGame = gameObject.AddComponent<LakeLanternReleaseMiniGame>();
                    lanternMiniGame.Initialize(
                        ctx,
                        anchorWorld,
                        (released, total) =>
                        {
                            // Shift dusk sunset +15% per lantern toward tranquil indigo
                            ctx?.SetAtmosphereProgress(Mathf.Clamp01(0.20f + released * 0.15f));
                            EmitFairyDialogue(FairyMood.Calm, $"第 {released} 盏莲花水灯已顺着涟漪飘远，晚霞也柔和下来了。", $"lantern_release_{released}");
                        },
                        CompleteCurrentAct);
                    lanternMiniGame.Activate();
                    break;

                case QuestMiniGameType.PacedBreathSync:
                    breathMiniGame = gameObject.AddComponent<PacedBreathSyncMiniGame>();
                    breathMiniGame.Initialize(
                        ctx,
                        anchorWorld,
                        Mathf.Max(2, act.targetCount),
                        (cycle, total, ratio) =>
                        {
                            ctx?.SetAtmosphereProgress(Progress);
                        },
                        CompleteCurrentAct);
                    break;

                case QuestMiniGameType.FogClear:
                    BuildFogClusters(act);
                    break;

                case QuestMiniGameType.SensoryGrounding:
                    groundingMiniGame = gameObject.AddComponent<SensoryGroundingMiniGame>();
                    groundingMiniGame.Initialize(
                        ctx,
                        anchorWorld,
                        (confirmed, total, label) =>
                        {
                            ctx?.SetAtmosphereProgress(Progress);
                            EmitFairyDialogue(FairyMood.Calm, $"嗯，「{label}」的感觉已经稳稳落在心里了（{confirmed}/{total}）。", $"grounding_{confirmed}");
                        },
                        CompleteCurrentAct);
                    break;

                case QuestMiniGameType.EchoSequence:
                    echoMiniGame = gameObject.AddComponent<EchoSequenceMiniGame>();
                    echoMiniGame.Initialize(
                        ctx,
                        anchorWorld,
                        (lit, total) =>
                        {
                            // Shift starry night +28% per pillar toward rose-gold dawn
                            ctx?.SetAtmosphereProgress(Mathf.Clamp01(0.10f + lit * 0.28f));
                            EmitFairyDialogue(FairyMood.Celebrate, $"第 {lit} 座回声灯柱亮起来了，听见山谷清澈的回声了吗？", $"echo_pillar_{lit}");
                        },
                        CompleteCurrentAct);
                    echoMiniGame.Activate();
                    break;

                case QuestMiniGameType.ReflectionAnchor:
                    singleAnchorPos = anchorWorld;
                    reflectionModalOpen = false;
                    reflectionDone = false;
                    singleAnchorObj = SpawnGlowingBeacon(anchorWorld, "ReflectionLantern_" + act.actRoman, GetPathAccentColor());
                    break;
            }
        }

        private void TickCurrentAct(QuestActDefinition act, float dt, bool interactPressed, GameObject clickedObject)
        {
            switch (act.miniGameType)
            {
                case QuestMiniGameType.None:
                    TickSingleBeaconAct(act, interactPressed, clickedObject);
                    break;
                case QuestMiniGameType.GatherMotes:
                    TickGatherMotesAct(act, dt, interactPressed, clickedObject);
                    break;
                case QuestMiniGameType.SavoringViewpoint:
                    if (savoringMiniGame != null)
                    {
                        savoringMiniGame.Tick(dt, interactPressed, clickedObject);
                        ContextPrompt = savoringMiniGame.ContextPrompt;
                    }
                    break;
                case QuestMiniGameType.MeadowBloom:
                    TickMeadowBloomAct(interactPressed, clickedObject);
                    break;
                case QuestMiniGameType.LakeLanternRelease:
                    if (lanternMiniGame != null)
                    {
                        lanternMiniGame.Tick(dt, interactPressed, clickedObject);
                        ContextPrompt = lanternMiniGame.ContextPrompt;
                    }
                    break;
                case QuestMiniGameType.PacedBreathSync:
                    if (breathMiniGame != null)
                    {
                        breathMiniGame.Tick(dt, interactPressed, clickedObject);
                        ContextPrompt = breathMiniGame.ContextPrompt;
                        if (breathMiniGame.IsActive)
                        {
                            ctx?.SetAtmosphereProgress(Progress);
                        }
                    }
                    break;
                case QuestMiniGameType.FogClear:
                    TickFogClearAct(dt, interactPressed, clickedObject);
                    break;
                case QuestMiniGameType.SensoryGrounding:
                    if (groundingMiniGame != null)
                    {
                        groundingMiniGame.Tick(dt, interactPressed, clickedObject);
                        ContextPrompt = groundingMiniGame.ContextPrompt;
                    }
                    break;
                case QuestMiniGameType.EchoSequence:
                    if (echoMiniGame != null)
                    {
                        echoMiniGame.Tick(dt, interactPressed, clickedObject);
                        ContextPrompt = echoMiniGame.ContextPrompt;
                    }
                    break;
                case QuestMiniGameType.ReflectionAnchor:
                    TickReflectionAct(act, interactPressed, clickedObject);
                    break;
            }
        }

        private void TickSingleBeaconAct(QuestActDefinition act, bool interactPressed, GameObject clickedObject)
        {
            bool clicked = clickedObject != null && singleAnchorObj != null &&
                           (clickedObject == singleAnchorObj || clickedObject.transform.IsChildOf(singleAnchorObj.transform));
            float dist = DistanceFromPlayer(singleAnchorPos);

            if (clicked || (dist < 4.2f && interactPressed))
            {
                FoliageInteractionBridge.Instance?.TriggerMagicPulse(singleAnchorPos, 10f, 1.3f, 0.72f);
                CompleteCurrentAct();
                return;
            }

            ContextPrompt = dist < 4.2f
                ? $"[E] {act.actTitle}"
                : $"前往「{act.actTitle}」 · 距离 {Mathf.CeilToInt(dist)} m · [Q] 召唤风痕";
        }

        // ------------------------------------------------------------------ GatherMotes (Dawn Valley Act I / Firefly Gorge Act III)

        private void BuildGatherMotes(QuestActDefinition act, Vector3 anchorWorld)
        {
            gatherMotes.Clear();
            gatherCollectedCount = 0;
            int count = Mathf.Max(3, act.targetCount);
            Color tint = GetPathAccentColor();

            for (int i = 0; i < count; i++)
            {
                Vector3 localOff;
                if (ActivePath == RegulationPathId.Sad_ToPositive)
                {
                    // Ascending glowing trail toward Sunrise Overlook (local +Z from 40 to 56)
                    float z = 40f + i * 5.2f;
                    float x = (i % 2 == 0 ? -2.2f : 2.2f);
                    localOff = new Vector3(x, 0f, z);
                }
                else
                {
                    // Dawn Valley flower trail heading south (local +Z from 5 to 20)
                    float z = 5.5f + i * 3.6f;
                    float x = Mathf.Sin(i * 1.45f) * 4.2f;
                    localOff = new Vector3(x, 0f, z);
                }

                Vector3 worldPos = ResolveActAnchorWorld(localOff, 1.15f, preferDeck: false);
                GameObject mote = ArtSlotResolver.InstantiateSlot(
                    ctx != null ? ctx.artCatalog : null,
                    ArtSlotIds.PropGlowMote,
                    questWorldRoot.transform,
                    Vector3.zero,
                    Quaternion.identity,
                    parent => BuildFallbackMote(parent, tint),
                    out _);
                mote.name = $"QuestMote_{i + 1}";
                mote.transform.position = worldPos;
                EnsureTriggerCollider(mote, 0.85f);
                gatherMotes.Add(mote);
                activeActProps.Add(mote);
            }
        }

        private void TickGatherMotesAct(QuestActDefinition act, float dt, bool interactPressed, GameObject clickedObject)
        {
            for (int i = 0; i < gatherMotes.Count; i++)
            {
                if (gatherMotes[i] != null && gatherMotes[i].activeSelf)
                {
                    gatherMotes[i].transform.Rotate(0f, dt * 60f, 0f);
                }
            }

            if (clickedObject != null)
            {
                for (int i = 0; i < gatherMotes.Count; i++)
                {
                    if (gatherMotes[i] != null && gatherMotes[i].activeSelf &&
                        (clickedObject == gatherMotes[i] || clickedObject.transform.IsChildOf(gatherMotes[i].transform)))
                    {
                        CollectGatherMote(i);
                        return;
                    }
                }
            }

            int nearestIdx = FindNearestActiveInList(gatherMotes, out float dist);
            if (nearestIdx >= 0 && dist < 3.4f)
            {
                ContextPrompt = $"[E] 收集微光（{gatherCollectedCount}/{gatherMotes.Count}）";
                if (interactPressed) CollectGatherMote(nearestIdx);
            }
            else if (nearestIdx >= 0)
            {
                ContextPrompt = $"前往发光微光 · 距离 {Mathf.CeilToInt(dist)} m · 可用 [1] 微光牵引（{gatherCollectedCount}/{gatherMotes.Count}）";
            }
        }

        private bool TryPullNearestGatherMote(Vector3 origin, float maxRange, out Vector3 targetPos)
        {
            int best = -1;
            float bestDist = maxRange;
            for (int i = 0; i < gatherMotes.Count; i++)
            {
                if (gatherMotes[i] == null || !gatherMotes[i].activeSelf) continue;
                float d = Vector3.Distance(origin, gatherMotes[i].transform.position);
                if (d <= bestDist)
                {
                    bestDist = d;
                    best = i;
                }
            }

            if (best < 0)
            {
                targetPos = Vector3.zero;
                return false;
            }

            targetPos = gatherMotes[best].transform.position;
            CollectGatherMote(best);
            return true;
        }

        private void CollectGatherMote(int index)
        {
            if (index < 0 || index >= gatherMotes.Count || gatherMotes[index] == null || !gatherMotes[index].activeSelf) return;
            Vector3 pos = gatherMotes[index].transform.position;
            gatherMotes[index].SetActive(false);
            gatherCollectedCount++;

            FoliageInteractionBridge.Instance?.TriggerMagicPulse(pos, 7.5f, 1.1f, 0.65f);
            ctx?.PlaySoftChime?.Invoke();
            ctx?.flowerFairy?.Celebrate();
            ctx?.SetAtmosphereProgress(Progress);

            if (gatherCollectedCount >= gatherMotes.Count)
            {
                CompleteCurrentAct();
            }
        }

        // ------------------------------------------------------------------ MeadowBloom (Dawn Valley Act III)

        private void BuildMeadowBloomFlowerbed(Vector3 centerWorld)
        {
            meadowBloomTriggered = false;
            meadowFlowers.Clear();

            meadowBloomRoot = new GameObject("MeadowBloomFlowerbed");
            meadowBloomRoot.transform.SetParent(questWorldRoot.transform, true);
            meadowBloomRoot.transform.position = centerWorld;
            activeActProps.Add(meadowBloomRoot);

            var col = meadowBloomRoot.AddComponent<SphereCollider>();
            col.radius = 2.6f;
            col.isTrigger = true;

            Color gold = new Color(1.00f, 0.86f, 0.45f, 1f);
            Material ringMat = CreateAdditiveUnlit("M_MeadowBloomRing", gold * 1.45f);
            var ringGo = new GameObject("BloomAuraRing");
            ringGo.transform.SetParent(meadowBloomRoot.transform, false);
            var lr = ringGo.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = 48;
            lr.widthMultiplier = 0.075f;
            lr.sharedMaterial = ringMat;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            for (int i = 0; i < 48; i++)
            {
                float a = i * Mathf.PI * 2f / 48f;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * 2.4f, 0.18f, Mathf.Sin(a) * 2.4f));
            }

            Material blossomMat = ArtSlotResolver.CreateUrpLitMaterial(new Color(1.00f, 0.88f, 0.56f), 0.22f, gold * 1.35f);
            ownedMaterials.Add(blossomMat);

            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 2f / 8f;
                Vector3 probe = centerWorld + new Vector3(Mathf.Cos(a) * 2.1f, 0f, Mathf.Sin(a) * 2.1f);
                float gy = ctx != null ? ctx.SampleGroundHeight(probe, false) : centerWorld.y;

                var bud = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                bud.name = "MeadowBlossom_" + i;
                bud.transform.SetParent(meadowBloomRoot.transform, true);
                bud.transform.position = new Vector3(probe.x, gy + 0.32f, probe.z);
                bud.transform.localScale = Vector3.one * 0.34f;
                SafeDestroy(bud.GetComponent<Collider>());
                bud.GetComponent<Renderer>().sharedMaterial = blossomMat;
                meadowFlowers.Add(bud.transform);
            }
        }

        private void TickMeadowBloomAct(bool interactPressed, GameObject clickedObject)
        {
            if (meadowBloomTriggered) return;

            bool clicked = clickedObject != null && meadowBloomRoot != null &&
                           (clickedObject == meadowBloomRoot || clickedObject.transform.IsChildOf(meadowBloomRoot.transform));
            float dist = DistanceFromPlayer(singleAnchorPos);

            if (clicked || (dist < 4.8f && interactPressed))
            {
                TriggerMeadowBloom();
                return;
            }

            ContextPrompt = dist < 4.8f
                ? "[E] 或按 [3] 清风驱雾波 · 唤起 360° 暖金花浪"
                : $"前往中央草甸过渡花圃 · 距离 {Mathf.CeilToInt(dist)} m · [Q] 召唤风痕";
        }

        private void TriggerMeadowBloom()
        {
            if (meadowBloomTriggered) return;
            meadowBloomTriggered = true;

            for (int i = 0; i < meadowFlowers.Count; i++)
            {
                if (meadowFlowers[i] != null)
                {
                    meadowFlowers[i].localScale = Vector3.one * 0.72f;
                }
            }

            ctx?.vfxRig?.PlayZephyrBloom(singleAnchorPos, 16f);
            FoliageInteractionBridge.Instance?.TriggerMagicPulse(singleAnchorPos, 18f, 1.9f, 1.15f);
            SwayingLanternPhysics.NotifyWindPulse(singleAnchorPos, 20f, 1.5f);
            CompleteCurrentAct();
        }

        // ------------------------------------------------------------------ FogClear (Rain Forest Act II)

        private void BuildFogClusters(QuestActDefinition act)
        {
            fogClusters.Clear();
            fogClearedCount = 0;
            int count = Mathf.Max(3, act.targetCount);

            for (int i = 0; i < count; i++)
            {
                // Dispersed gently along z = 294..314 on both sides of the Rain Forest stone trail (local Z: 10..26)
                float x = (i % 2 == 0 ? -1f : 1f) * (2.2f + (i % 3) * 1.15f);
                float z = 10.5f + i * 3.1f;
                Vector3 worldPos = ResolveActAnchorWorld(new Vector3(x, 0f, z), 1.35f, preferDeck: false);
                GameObject cloud = BuildFogClusterProp(worldPos, i + 1);
                fogClusters.Add(cloud);
                activeActProps.Add(cloud);
            }
        }

        private void TickFogClearAct(float dt, bool interactPressed, GameObject clickedObject)
        {
            for (int i = 0; i < fogClusters.Count; i++)
            {
                if (fogClusters[i] != null && fogClusters[i].activeSelf)
                {
                    fogClusters[i].transform.Rotate(0f, dt * 15f, 0f);
                }
            }

            if (clickedObject != null)
            {
                for (int i = 0; i < fogClusters.Count; i++)
                {
                    if (fogClusters[i] != null && fogClusters[i].activeSelf &&
                        (clickedObject == fogClusters[i] || clickedObject.transform.IsChildOf(fogClusters[i].transform)))
                    {
                        ClearFogCluster(i);
                        return;
                    }
                }
            }

            int nearest = FindNearestActiveInList(fogClusters, out float dist);
            if (nearest >= 0 && dist < 4.2f)
            {
                ContextPrompt = $"[E] 或 [3] 清风轻吹散开柔雾（{fogClearedCount}/{fogClusters.Count}）";
                if (interactPressed) ClearFogCluster(nearest);
            }
            else if (nearest >= 0)
            {
                ContextPrompt = $"沿松林道靠近低垂柔雾 · 距离 {Mathf.CeilToInt(dist)} m · 可用 [3] 清风驱散（{fogClearedCount}/{fogClusters.Count}）";
            }
        }

        private int ClearFogWithinRadius(Vector3 center, float radius, out Vector3 lastPos)
        {
            int cleared = 0;
            lastPos = center;
            float sqrR = radius * radius;
            for (int i = 0; i < fogClusters.Count; i++)
            {
                if (fogClusters[i] == null || !fogClusters[i].activeSelf) continue;
                if ((fogClusters[i].transform.position - center).sqrMagnitude <= sqrR)
                {
                    lastPos = fogClusters[i].transform.position;
                    ClearFogCluster(i);
                    cleared++;
                    if (CurrentAct == null || CurrentAct.miniGameType != QuestMiniGameType.FogClear)
                    {
                        break;
                    }
                }
            }
            return cleared;
        }

        private void ClearFogCluster(int index)
        {
            if (index < 0 || index >= fogClusters.Count || fogClusters[index] == null || !fogClusters[index].activeSelf) return;
            Vector3 pos = fogClusters[index].transform.position;
            fogClusters[index].SetActive(false);
            fogClearedCount++;

            FoliageInteractionBridge.Instance?.TriggerMagicPulse(pos, 10f, 1.3f, 0.72f);
            ctx?.PlaySoftChime?.Invoke();
            ctx?.flowerFairy?.Celebrate();
            ctx?.SetAtmosphereProgress(Progress);

            if (fogClearedCount >= fogClusters.Count)
            {
                CompleteCurrentAct();
            }
        }

        // ------------------------------------------------------------------ ReflectionAnchor (Act IV across all 4 paths)

        private void TickReflectionAct(QuestActDefinition act, bool interactPressed, GameObject clickedObject)
        {
            if (reflectionModalOpen)
            {
                ContextPrompt = "在羊皮卷上轻选一句属于此刻的温暖话语";
                return;
            }

            if (reflectionDone) return;

            bool clicked = clickedObject != null && singleAnchorObj != null &&
                           (clickedObject == singleAnchorObj || clickedObject.transform.IsChildOf(singleAnchorObj.transform));
            float dist = DistanceFromPlayer(singleAnchorPos);

            if (clicked || (dist < 4.6f && interactPressed))
            {
                OpenReflectionModal(act);
                return;
            }

            ContextPrompt = dist < 4.6f
                ? $"[E] {act.actTitle}"
                : $"前往「{act.actTitle}」 · 距离 {Mathf.CeilToInt(dist)} m · [Q] 召唤风痕";
        }

        private void OpenReflectionModal(QuestActDefinition act)
        {
            reflectionModalOpen = true;
            string prompt = !string.IsNullOrEmpty(act.reflectionPrompt)
                ? act.reflectionPrompt
                : (ctx != null && ctx.route != null ? ctx.route.reflectionPrompt : "此刻，你想留住怎样的感受？");
            string[] choices = (act.reflectionChoices != null && act.reflectionChoices.Length > 0)
                ? act.reflectionChoices
                : (ctx != null && ctx.route != null && ctx.route.reflectionChoices != null && ctx.route.reflectionChoices.Length > 0
                    ? ctx.route.reflectionChoices
                    : new[] { "把此刻的安稳与暖意存进手记", "按自己的温柔节奏继续前行" });

            ctx?.LogInteraction?.Invoke("reflection_open", $"{ActivePath}_Act4", act.actTitle);
            if (ctx != null && ctx.ShowReflectionModal != null)
            {
                ctx.ShowReflectionModal.Invoke(prompt, choices, CompleteReflectionChoice);
            }
            else
            {
                CompleteReflectionChoice(0);
            }
        }

        private void CompleteReflectionChoice(int choiceIndex)
        {
            if (reflectionDone) return;
            reflectionModalOpen = false;
            reflectionDone = true;

            QuestActDefinition act = CurrentAct;
            string picked = "choice_" + choiceIndex;
            if (act != null && act.reflectionChoices != null && choiceIndex >= 0 && choiceIndex < act.reflectionChoices.Length)
            {
                picked = act.reflectionChoices[choiceIndex];
            }

            ctx?.LogInteraction?.Invoke("reflection_pick", $"{ActivePath}_Act4", picked);

            // Launch a rising Dawn Hope Lantern on Sad_ToPositive finale!
            if (ActivePath == RegulationPathId.Sad_ToPositive)
            {
                SpawnRisingHopeLantern(singleAnchorPos + Vector3.up * 1.8f);
            }

            FoliageInteractionBridge.Instance?.TriggerMagicPulse(singleAnchorPos, 16f, 1.8f, 1.0f);
            CompleteCurrentAct();
        }

        private void SpawnRisingHopeLantern(Vector3 startPos)
        {
            if (hopeLanternObj != null) SafeDestroy(hopeLanternObj);
            hopeLanternObj = new GameObject("DawnHopeLantern");
            hopeLanternObj.transform.SetParent(questWorldRoot.transform, true);
            hopeLanternObj.transform.position = startPos;
            hopeLanternRiseClock = 0f;

            Color roseGold = new Color(1.00f, 0.80f, 0.56f, 1f);
            Material mat = ArtSlotResolver.CreateUrpLitMaterial(roseGold, 0.25f, roseGold * 2.5f);
            ownedMaterials.Add(mat);

            var body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            body.transform.SetParent(hopeLanternObj.transform, false);
            body.transform.localScale = new Vector3(0.45f, 0.52f, 0.45f);
            SafeDestroy(body.GetComponent<Collider>());
            body.GetComponent<Renderer>().sharedMaterial = mat;

            var pt = hopeLanternObj.AddComponent<Light>();
            pt.type = LightType.Point;
            pt.color = roseGold;
            pt.range = 16f;
            pt.intensity = 4.0f;
        }

        // ------------------------------------------------------------------ Target & Progress Resolvers

        private void RefreshActiveTarget(QuestActDefinition act)
        {
            if (IsControlMode || act == null || AllActsCompleted)
            {
                HasActiveTarget = false;
                CurrentTargetLabel = "";
                return;
            }

            CurrentTargetLabel = act.actTitle;
            HasActiveTarget = true;

            switch (act.miniGameType)
            {
                case QuestMiniGameType.GatherMotes:
                    int moteIdx = FindNearestActiveInList(gatherMotes, out _);
                    if (moteIdx >= 0)
                    {
                        CurrentTargetWorldPos = gatherMotes[moteIdx].transform.position;
                    }
                    else
                    {
                        HasActiveTarget = false;
                    }
                    break;

                case QuestMiniGameType.SavoringViewpoint:
                    CurrentTargetWorldPos = savoringMiniGame != null ? savoringMiniGame.AnchorWorldPos : singleAnchorPos;
                    break;

                case QuestMiniGameType.LakeLanternRelease:
                    if (lanternMiniGame != null && lanternMiniGame.HasTarget)
                    {
                        CurrentTargetWorldPos = lanternMiniGame.CurrentTargetWorldPos;
                    }
                    else
                    {
                        HasActiveTarget = false;
                    }
                    break;

                case QuestMiniGameType.PacedBreathSync:
                    CurrentTargetWorldPos = breathMiniGame != null ? breathMiniGame.StationWorldPos : singleAnchorPos;
                    break;

                case QuestMiniGameType.FogClear:
                    int fogIdx = FindNearestActiveInList(fogClusters, out _);
                    if (fogIdx >= 0)
                    {
                        CurrentTargetWorldPos = fogClusters[fogIdx].transform.position;
                    }
                    else
                    {
                        HasActiveTarget = false;
                    }
                    break;

                case QuestMiniGameType.SensoryGrounding:
                    CurrentTargetWorldPos = groundingMiniGame != null ? groundingMiniGame.ShrineWorldPos : singleAnchorPos;
                    break;

                case QuestMiniGameType.EchoSequence:
                    if (echoMiniGame != null && echoMiniGame.HasTarget)
                    {
                        CurrentTargetWorldPos = echoMiniGame.CurrentTargetWorldPos;
                    }
                    else
                    {
                        HasActiveTarget = false;
                    }
                    break;

                default:
                    CurrentTargetWorldPos = singleAnchorPos;
                    break;
            }

            if (waypointAnchor != null && HasActiveTarget)
            {
                waypointAnchor.position = CurrentTargetWorldPos;
            }
        }

        private float ComputeOverallProgress01()
        {
            if (IsControlMode || Acts == null || Acts.Length == 0) return 0f;
            if (AllActsCompleted) return 1f;
            float sub = ResolveCurrentActSubProgress01();
            return Mathf.Clamp01((CompletedActCount + sub) / Acts.Length);
        }

        private float ResolveCurrentActSubProgress01()
        {
            QuestActDefinition act = CurrentAct;
            if (act == null) return 0f;

            switch (act.miniGameType)
            {
                case QuestMiniGameType.GatherMotes:
                    return gatherMotes.Count > 0 ? Mathf.Clamp01((float)gatherCollectedCount / gatherMotes.Count) : 0f;
                case QuestMiniGameType.SavoringViewpoint:
                    return savoringMiniGame != null ? savoringMiniGame.Progress01 : 0f;
                case QuestMiniGameType.MeadowBloom:
                    return meadowBloomTriggered ? 1f : 0f;
                case QuestMiniGameType.LakeLanternRelease:
                    return lanternMiniGame != null ? lanternMiniGame.Progress01 : 0f;
                case QuestMiniGameType.PacedBreathSync:
                    return breathMiniGame != null ? breathMiniGame.Progress01 : 0f;
                case QuestMiniGameType.FogClear:
                    return fogClusters.Count > 0 ? Mathf.Clamp01((float)fogClearedCount / fogClusters.Count) : 0f;
                case QuestMiniGameType.SensoryGrounding:
                    return groundingMiniGame != null ? groundingMiniGame.Progress01 : 0f;
                case QuestMiniGameType.EchoSequence:
                    return echoMiniGame != null ? echoMiniGame.Progress01 : 0f;
                case QuestMiniGameType.ReflectionAnchor:
                    return reflectionDone ? 1f : 0f;
                default:
                    return 0f;
            }
        }

        private string ResolveMiniGameTitle()
        {
            QuestActDefinition act = CurrentAct;
            if (act == null) return "";
            switch (act.miniGameType)
            {
                case QuestMiniGameType.SavoringViewpoint:
                    return savoringMiniGame != null ? savoringMiniGame.Title : "美好定格 · 坡地远眺";
                case QuestMiniGameType.LakeLanternRelease:
                    return lanternMiniGame != null ? lanternMiniGame.Title : "湖面浮灯 · 轻放祈愿灯";
                case QuestMiniGameType.PacedBreathSync:
                    return breathMiniGame != null ? breathMiniGame.Title : "栈道息语 · 节律呼吸共鸣";
                case QuestMiniGameType.SensoryGrounding:
                    return groundingMiniGame != null ? groundingMiniGame.Title : "苔藓石阵 · 此刻感官着陆";
                case QuestMiniGameType.EchoSequence:
                    return echoMiniGame != null ? echoMiniGame.Title : "回声灯序 · 唤醒幽谷微光";
                default:
                    return act.actTitle;
            }
        }

        private string ResolveMiniGameInstruction()
        {
            QuestActDefinition act = CurrentAct;
            if (act == null) return "";
            switch (act.miniGameType)
            {
                case QuestMiniGameType.SavoringViewpoint:
                    return savoringMiniGame != null ? savoringMiniGame.Instruction : act.guidanceHint;
                case QuestMiniGameType.LakeLanternRelease:
                    return lanternMiniGame != null ? lanternMiniGame.Instruction : act.guidanceHint;
                case QuestMiniGameType.PacedBreathSync:
                    return breathMiniGame != null ? breathMiniGame.Instruction : act.guidanceHint;
                case QuestMiniGameType.SensoryGrounding:
                    return groundingMiniGame != null ? groundingMiniGame.Instruction : act.guidanceHint;
                case QuestMiniGameType.EchoSequence:
                    return echoMiniGame != null ? echoMiniGame.Instruction : act.guidanceHint;
                default:
                    return act.guidanceHint;
            }
        }

        private string ResolveObjectiveTitle()
        {
            if (IsControlMode) return "自由探索对照环境";
            if (AllActsCompleted) return $"{MainQuestCatalog.GetPathChapterTitle(ActivePath)} · 已完成";
            QuestActDefinition act = CurrentAct;
            return act != null ? $"第 {act.actRoman} 幕 · {act.actTitle}" : MainQuestCatalog.GetPathChapterTitle(ActivePath);
        }

        private string ResolveObjectiveDetail()
        {
            if (IsControlMode) return "按自己的舒适节奏在森境自由漫游，随时欣赏光影与自然风光。";
            if (AllActsCompleted) return "四幕旅程已圆满收官，可以继续漫步森境，或在准备好后进入后测。";
            QuestActDefinition act = CurrentAct;
            return act != null ? act.shortObjective : "";
        }

        private bool ResolveBlockingMovement()
        {
            if (reflectionModalOpen) return true;
            if (savoringMiniGame != null && savoringMiniGame.IsBlockingMovement) return true;
            if (breathMiniGame != null && breathMiniGame.IsBlockingMovement) return true;
            if (groundingMiniGame != null && groundingMiniGame.IsBlockingMovement) return true;
            return false;
        }

        private void ApplyShowcaseToMiniGame(QuestMiniGameType type, bool active)
        {
            switch (type)
            {
                case QuestMiniGameType.SavoringViewpoint:
                    savoringMiniGame?.ApplyShowcaseState(active);
                    break;
                case QuestMiniGameType.LakeLanternRelease:
                    lanternMiniGame?.ApplyShowcaseState(active);
                    break;
                case QuestMiniGameType.PacedBreathSync:
                    breathMiniGame?.ApplyShowcaseState(active);
                    break;
                case QuestMiniGameType.SensoryGrounding:
                    groundingMiniGame?.ApplyShowcaseState(active);
                    break;
                case QuestMiniGameType.EchoSequence:
                    echoMiniGame?.ApplyShowcaseState(active);
                    break;
            }
        }

        // ------------------------------------------------------------------ Grounding & Prop Builders

        private Vector3 ResolveActAnchorWorld(Vector3 regionLocalOffset, float heightAboveGround, bool preferDeck)
        {
            if (ctx != null && ctx.stageRoot != null)
            {
                Vector3 worldGuess = ctx.stageRoot.TransformPoint(new Vector3(regionLocalOffset.x, 0f, regionLocalOffset.z));
                float groundY = ctx.SampleGroundHeight(worldGuess, preferDeck);
                return new Vector3(worldGuess.x, groundY + heightAboveGround, worldGuess.z);
            }

            Vector3 basePos = transform.position + regionLocalOffset;
            if (ctx != null)
            {
                basePos.y = ctx.SampleGroundHeight(basePos, preferDeck) + heightAboveGround;
            }
            return basePos;
        }

        private GameObject SpawnGlowingBeacon(Vector3 worldPos, string objName, Color accent)
        {
            GameObject lantern = ArtSlotResolver.InstantiateSlot(
                ctx != null ? ctx.artCatalog : null,
                ArtSlotIds.PropMemoryLantern,
                questWorldRoot.transform,
                Vector3.zero,
                Quaternion.identity,
                parent => BuildFallbackLantern(parent, accent),
                out _);
            lantern.name = objName;
            lantern.transform.position = worldPos;
            EnsureTriggerCollider(lantern, 1.5f);

            // Add luminous beckoning ground ring so target reads effortlessly
            Material ringMat = CreateAdditiveUnlit("M_BeaconRing_" + objName, accent * 1.45f);
            var ringGo = new GameObject("BeaconGroundHalo");
            ringGo.transform.SetParent(lantern.transform, false);
            var lr = ringGo.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = 36;
            lr.widthMultiplier = 0.06f;
            lr.sharedMaterial = ringMat;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            for (int i = 0; i < 36; i++)
            {
                float a = i * Mathf.PI * 2f / 36f;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * 1.35f, 0.14f, Mathf.Sin(a) * 1.35f));
            }

            activeActProps.Add(lantern);
            return lantern;
        }

        private GameObject BuildFallbackLantern(Transform parent, Color accent)
        {
            var root = new GameObject("QuestLantern_Fallback");
            root.transform.SetParent(parent, false);
            Material wood = ArtSlotResolver.CreateUrpLitMaterial(new Color(0.32f, 0.25f, 0.19f), 0.14f);
            Material glow = ArtSlotResolver.CreateUrpLitMaterial(accent, 0.22f, accent * 1.9f);
            ownedMaterials.Add(wood);
            ownedMaterials.Add(glow);

            var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            post.transform.SetParent(root.transform, false);
            post.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            post.transform.localScale = new Vector3(0.22f, 0.9f, 0.22f);
            post.GetComponent<Renderer>().sharedMaterial = wood;

            var lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            lamp.transform.SetParent(root.transform, false);
            lamp.transform.localPosition = new Vector3(0f, 1.95f, 0f);
            lamp.transform.localScale = Vector3.one * 0.56f;
            lamp.GetComponent<Renderer>().sharedMaterial = glow;

            var light = lamp.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = accent;
            light.range = 10f;
            light.intensity = 2.4f;
            return root;
        }

        private GameObject BuildFallbackMote(Transform parent, Color accent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * 0.44f;
            Material mat = ArtSlotResolver.CreateUrpLitMaterial(accent, 0.28f, accent * 1.95f);
            ownedMaterials.Add(mat);
            Renderer r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private GameObject BuildFogClusterProp(Vector3 worldPos, int number)
        {
            var root = new GameObject("QuestFogCluster_" + number);
            root.transform.SetParent(questWorldRoot.transform, true);
            root.transform.position = worldPos;

            var col = root.AddComponent<SphereCollider>();
            col.radius = 1.55f;
            col.isTrigger = true;

            Material mistMat = ArtSlotResolver.CreateUrpLitMaterial(new Color(0.80f, 0.87f, 0.92f, 0.54f), 0.05f);
            if (mistMat.HasProperty("_Surface")) mistMat.SetFloat("_Surface", 1f);
            if (mistMat.HasProperty("_Blend")) mistMat.SetFloat("_Blend", 0f);
            mistMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mistMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mistMat.SetInt("_ZWrite", 0);
            mistMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mistMat.renderQueue = 3000;
            ownedMaterials.Add(mistMat);

            Vector3[] offsets =
            {
                Vector3.zero,
                new Vector3(0.58f, 0.16f, 0.22f),
                new Vector3(-0.56f, -0.04f, 0.25f),
                new Vector3(0.12f, 0.36f, -0.34f)
            };
            float[] scales = { 1.42f, 1.05f, 1.08f, 0.96f };
            for (int i = 0; i < offsets.Length; i++)
            {
                var puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                puff.transform.SetParent(root.transform, false);
                puff.transform.localPosition = offsets[i];
                puff.transform.localScale = new Vector3(scales[i], scales[i] * 0.72f, scales[i]);
                SafeDestroy(puff.GetComponent<Collider>());
                Renderer r = puff.GetComponent<Renderer>();
                r.sharedMaterial = mistMat;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            return root;
        }

        private void EnsureWorldRootAndGuide()
        {
            if (questWorldRoot == null)
            {
                questWorldRoot = new GameObject("MainQuestWorldRoot");
                if (ctx != null && ctx.stageRoot != null)
                {
                    questWorldRoot.transform.SetParent(ctx.stageRoot, true);
                }
                questWorldRoot.transform.position = Vector3.zero;
                questWorldRoot.transform.rotation = Quaternion.identity;
            }

            if (waypointAnchor == null)
            {
                var wpGo = new GameObject("QuestActiveWaypoint");
                wpGo.transform.SetParent(questWorldRoot.transform, true);
                waypointAnchor = wpGo.transform;
            }

            if (wayfindingGuide == null)
            {
                var guideGo = new GameObject("WorldWayfindingGuide");
                guideGo.transform.SetParent(questWorldRoot.transform, true);
                wayfindingGuide = guideGo.AddComponent<WorldWayfindingGuide>();
                wayfindingGuide.Initialize(
                    ctx != null ? ctx.openWorldTerrain : Terrain.activeTerrain,
                    ctx != null ? ctx.playerTransform : transform);
            }
        }

        private RegulationContext BuildFallbackShowcaseContext(RegulationPathId path)
        {
            Terrain terrain = Terrain.activeTerrain != null ? Terrain.activeTerrain : FindFirstObjectByType<Terrain>();
            OpenWorldAtmosphereController owAtmo = FindFirstObjectByType<OpenWorldAtmosphereController>();
            FlowerFairyController fairy = FindFirstObjectByType<FlowerFairyController>();
            EmotionResonanceVfxRig vfx = FindFirstObjectByType<EmotionResonanceVfxRig>();
            GameObject hero = GameObject.Find("Hero_Placeholder");

            Transform root = transform;
            if (terrain != null)
            {
                RegulationStageController.GetOpenWorldRegionSpawn(path, out Vector2 spawnXZ, out Vector2 lookXZ);
                float gy = RegulationStageController.SampleOpenWorldGroundHeight(terrain, spawnXZ, path == RegulationPathId.Happy_CalmDown);
                Vector2 delta = lookXZ - spawnXZ;
                float yaw = delta.sqrMagnitude > 0.001f ? Mathf.Atan2(delta.x, delta.y) * Mathf.Rad2Deg : 0f;
                transform.SetPositionAndRotation(new Vector3(spawnXZ.x, gy, spawnXZ.y), Quaternion.Euler(0f, yaw, 0f));
            }

            return new RegulationContext
            {
                stageRoot = root,
                playerTransform = hero != null ? hero.transform : root,
                mainCamera = Camera.main,
                flowerFairy = fairy,
                openWorldAtmosphere = owAtmo,
                openWorldTerrain = terrain,
                vfxRig = vfx
            };
        }

        private Color GetPathAccentColor() => ActivePath switch
        {
            RegulationPathId.Happy_Maintain => new Color(0.96f, 0.80f, 0.42f, 1f),
            RegulationPathId.Happy_CalmDown => new Color(0.42f, 0.88f, 0.95f, 1f),
            RegulationPathId.Sad_ToCalm => new Color(0.46f, 0.88f, 0.72f, 1f),
            RegulationPathId.Sad_ToPositive => new Color(1.00f, 0.78f, 0.48f, 1f),
            _ => new Color(0.89f, 0.77f, 0.49f, 1f)
        };

        private float DistanceFromPlayer(Vector3 worldPos)
        {
            Vector3 pPos = ctx != null && ctx.playerTransform != null ? ctx.playerTransform.position : transform.position;
            return Vector3.Distance(pPos, worldPos);
        }

        private int FindNearestActiveInList(List<GameObject> list, out float bestDist)
        {
            int best = -1;
            bestDist = float.MaxValue;
            Vector3 pPos = ctx != null && ctx.playerTransform != null ? ctx.playerTransform.position : transform.position;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == null || !list[i].activeSelf) continue;
                float d = Vector3.Distance(pPos, list[i].transform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = i;
                }
            }
            return best;
        }

        private Material CreateAdditiveUnlit(string matName, Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            var mat = new Material(shader) { name = matName };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.One);
            mat.SetInt("_ZWrite", 0);
            mat.SetInt("_Cull", (int)CullMode.Off);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3100;
            ownedMaterials.Add(mat);
            return mat;
        }

        private static void EnsureTriggerCollider(GameObject go, float radius)
        {
            if (go.GetComponentInChildren<Collider>() == null)
            {
                var sc = go.AddComponent<SphereCollider>();
                sc.radius = radius;
                sc.isTrigger = true;
            }
        }

        private void ClearActiveActContent()
        {
            if (savoringMiniGame != null)
            {
                savoringMiniGame.Cleanup();
                SafeDestroy(savoringMiniGame);
                savoringMiniGame = null;
            }
            if (lanternMiniGame != null)
            {
                lanternMiniGame.Cleanup();
                SafeDestroy(lanternMiniGame);
                lanternMiniGame = null;
            }
            if (breathMiniGame != null)
            {
                breathMiniGame.Cleanup();
                SafeDestroy(breathMiniGame);
                breathMiniGame = null;
            }
            if (groundingMiniGame != null)
            {
                groundingMiniGame.Cleanup();
                SafeDestroy(groundingMiniGame);
                groundingMiniGame = null;
            }
            if (echoMiniGame != null)
            {
                echoMiniGame.Cleanup();
                SafeDestroy(echoMiniGame);
                echoMiniGame = null;
            }

            for (int i = 0; i < activeActProps.Count; i++)
            {
                SafeDestroy(activeActProps[i]);
            }
            activeActProps.Clear();

            gatherMotes.Clear();
            fogClusters.Clear();
            meadowFlowers.Clear();
            singleAnchorObj = null;
            meadowBloomRoot = null;
            meadowBloomTriggered = false;
            reflectionModalOpen = false;
            reflectionDone = false;
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        public void Cleanup()
        {
            ClearActiveActContent();

            if (hopeLanternObj != null)
            {
                SafeDestroy(hopeLanternObj);
                hopeLanternObj = null;
            }

            if (wayfindingGuide != null)
            {
                wayfindingGuide.HideImmediate();
                SafeDestroy(wayfindingGuide.gameObject);
                wayfindingGuide = null;
            }

            if (worldInteractables != null)
            {
                worldInteractables.OnMicroStoryTriggered -= HandleWorldMicroStoryTriggered;
                worldInteractables.Cleanup();
                worldInteractables = null;
            }

            if (worldInteractablesHost != null)
            {
                SafeDestroy(worldInteractablesHost);
                worldInteractablesHost = null;
            }

            if (questWorldRoot != null)
            {
                SafeDestroy(questWorldRoot);
                questWorldRoot = null;
            }
            waypointAnchor = null;

            for (int i = 0; i < ownedMaterials.Count; i++)
            {
                SafeDestroy(ownedMaterials[i]);
            }
            ownedMaterials.Clear();

            HasActiveTarget = false;
            showcaseOverrideActive = false;
            showcaseMiniGameActive = false;
        }

        private void OnDestroy() => Cleanup();
    }
}
