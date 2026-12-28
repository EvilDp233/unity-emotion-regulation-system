using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace EmoReg
{
    /// <summary>
    /// Genshin x Zelda inspired 2D anime in-game HUD & Wayfinding orchestrator for 05_OpenWorld_SylvaRealm.
    /// Integrates all 6 HUD components:
    ///   1. Top-Left Ornate Quest Tracker (4-act star chain + objective + clickable [Q]/[Tab] pills)
    ///   2. Top-Center Minimalist Landmark Compass Bar (N/NE/E/SE/S/SW/W/NW + drifting target diamond)
    ///   3. 3D World-Space Waypoint Diamond (projected distance readout + screen-edge clamping)
    ///   4. Lower-Center Ornate [E] Interact Pill + Embodied MiniGame Progress Card (luminous BreathArc or progress dots)
    ///   5. Upper-Center Chapter Transition Ribbon Banner
    ///   6. Top-Right Gentle Reference Timer + Post-Test Invite Button
    /// Owns & coordinates FairyDialoguePanel (bottom-center-left, safely avoiding EmotionResonanceWheelUI)
    /// and JourneyJournalModal. Strictly enforces Control_FreeRoam experimental isolation.
    /// Supports both ScreenSpaceOverlay (PlayMode) and ScreenSpaceCamera (EditMode deterministic capture).
    /// </summary>
    public sealed class AnimeQuestHudController : MonoBehaviour
    {
        private const float CompassWidth = 520f;
        private const float CompassPixelsPerDegree = 2.6f;

        public Canvas HudCanvas => canvas;
        public FairyDialoguePanel DialoguePanel => dialoguePanel;
        public JourneyJournalModal JournalModal => journalModal;
        public bool IsJournalOpen => journalModal != null && journalModal.IsOpen;

        private TMP_FontAsset font;
        private MainQuestDirector director;
        private Camera mainCamera;
        private SessionContext session;
        private Action onFinishEarly;
        private Action onToggleJournal;

        private GameObject canvasRootObj;
        private Canvas canvas;
        private RectTransform canvasRect;

        // Contextual HUD fade group (Quest Tracker + Compass + 3D Diamond)
        private CanvasGroup nonEssentialGroup;
        private GameObject guidedHudRoot;

        // Control_FreeRoam minimal isolation group
        private GameObject controlOnlyRoot;

        // 1. Top-Left Ornate Quest Tracker
        private Image trackerSealIcon;
        private TextMeshProUGUI trackerChapterLabel;
        private TextMeshProUGUI trackerActTagLabel;
        private TextMeshProUGUI trackerObjectiveLabel;
        private readonly Image[] starNodes = new Image[4];
        private readonly Image[] starConnectors = new Image[3];

        // 2. Top-Center Minimalist Landmark Compass Bar
        private RectTransform compassTrack;
        private readonly List<(RectTransform rt, float bearingDeg)> compassMarkers = new List<(RectTransform, float)>();
        private RectTransform compassTargetDiamond;
        private Image compassTargetDiamondImg;

        // 3. 3D World-Space Waypoint Diamond
        private GameObject waypointRootObj;
        private RectTransform waypointRect;
        private CanvasGroup waypointCanvasGroup;
        private Image waypointDiamondImg;
        private TextMeshProUGUI waypointDistanceLabel;
        private TextMeshProUGUI waypointEdgeArrowLabel;

        // 4. Lower-Center [E] Interact Pill + Embodied MiniGame Progress Card
        private GameObject interactPillObj;
        private TextMeshProUGUI interactPillLabel;

        private GameObject miniGameCardObj;
        private RectTransform miniGameCardRect;
        private TextMeshProUGUI miniGameTitleLabel;
        private TextMeshProUGUI miniGameInstructionLabel;
        private GameObject breathVisualRowObj;
        private RectTransform breathArcRect;
        private Image breathArcImg;
        private TextMeshProUGUI breathPhaseTextLabel;
        private GameObject stepProgressRowObj;
        private RectTransform stepProgressFillRect;
        private readonly Image[] stepDots = new Image[6];

        // 5. Upper-Center Chapter Transition Ribbon Banner
        private GameObject bannerObj;
        private CanvasGroup bannerCanvasGroup;
        private TextMeshProUGUI bannerRomanLabel;
        private TextMeshProUGUI bannerTitleLabel;
        private TextMeshProUGUI bannerSubtitleLabel;
        private float bannerElapsed = -1f;
        private const float BannerTotalDuration = 4.6f;

        // 6. Top-Right Gentle Reference Timer + Post-Test Invite Button
        private TextMeshProUGUI timerLabel;
        private GameObject postTestInviteBtnObj;
        private TextMeshProUGUI postTestInviteBtnLabel;

        // Owned Sub-Panels
        private FairyDialoguePanel dialoguePanel;
        private JourneyJournalModal journalModal;

        private bool isBuilt;
        private bool hudVisible = true;
        private bool minigameFocusedFade;
        private bool showcaseOverrideActive;
        private bool showcaseShowMiniGame;
        private string showcaseMiniGameTitle = "";
        private string showcaseMiniGameInstruction = "";
        private float showcaseProgress01;
        private float showcaseBreathPhase01 = -1f;
        private bool showcaseShowInteractPill;
        private string showcaseInteractPillText = "";
        private float liveBreathVisualClock;

        public void Initialize(
            TMP_FontAsset chineseFont,
            MainQuestDirector questDirector,
            Camera cam,
            SessionContext activeSession,
            Action finishEarlyCallback,
            Action toggleJournalCallback)
        {
            UnbindDirector();

            font = chineseFont;
            if (font == null)
            {
                var reg = Resources.Load<AppConfigRegistry>("EmoReg/AppConfigRegistry");
                if (reg != null) font = reg.chineseFont;
            }

            director = questDirector;
            mainCamera = cam != null ? cam : Camera.main;
            session = activeSession;
            onFinishEarly = finishEarlyCallback;
            onToggleJournal = toggleJournalCallback;

            if (!isBuilt)
            {
                BuildCanvasHierarchy();
                isBuilt = true;
            }

            // Initialize owned Dialogue & Journal sub-components on this HUD canvas
            if (dialoguePanel == null)
            {
                dialoguePanel = gameObject.AddComponent<FairyDialoguePanel>();
            }
            dialoguePanel.Initialize(canvasRootObj.transform, font);

            if (journalModal == null)
            {
                journalModal = gameObject.AddComponent<JourneyJournalModal>();
            }
            journalModal.Initialize(canvasRootObj.transform, font, director, HandleJournalOpenChanged);

            BindDirector();
            ApplyControlModeIsolation();
            RefreshTrackerAndStaticFields();
            UpdateCompassAndWaypoint();
            UpdateTimerAndInvite();
            Canvas.ForceUpdateCanvases();
        }

        public void SetContextualFade(bool minigameFocused)
        {
            minigameFocusedFade = minigameFocused;
            if (nonEssentialGroup != null && !Application.isPlaying)
            {
                nonEssentialGroup.alpha = ComputeTargetNonEssentialAlpha();
            }
        }

        public void SetHudVisible(bool visible)
        {
            hudVisible = visible;
            if (canvasRootObj != null && canvasRootObj.activeSelf != visible)
            {
                canvasRootObj.SetActive(visible);
            }
        }

        public void ToggleJournal()
        {
            if (director != null && director.IsControlMode) return;
            journalModal?.Toggle();
        }

        public void SetJournalOpen(bool open)
        {
            if (director != null && director.IsControlMode) return;
            journalModal?.SetOpen(open);
        }

        public void AttachToCameraForCapture(Camera cam, float planeDistance = 1.0f)
        {
            if (canvas == null || cam == null) return;
            mainCamera = cam;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = Mathf.Max(cam.nearClipPlane + 0.06f, Mathf.Min(planeDistance, 0.42f));
            canvas.sortingOrder = 24;
            ForceRefreshNow();
            Canvas.ForceUpdateCanvases();
        }

        public void DetachFromCameraToOverlay()
        {
            if (canvas == null) return;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.worldCamera = null;
            canvas.sortingOrder = 24;
            Canvas.ForceUpdateCanvases();
        }

        public void ShowChapterBanner(string roman, string title, string subtitle)
        {
            if (director != null && director.IsControlMode) return;
            if (bannerObj == null) return;

            if (bannerRomanLabel != null)
            {
                if (string.IsNullOrWhiteSpace(roman))
                {
                    bannerRomanLabel.text = "◆   主线章节   ◆";
                }
                else
                {
                    string trimmed = roman.Trim();
                    string formatted = trimmed.Contains("幕") ? trimmed : $"第 {trimmed} 幕";
                    bannerRomanLabel.text = $"◆   {formatted}   ◆";
                }
            }
            if (bannerTitleLabel != null) bannerTitleLabel.text = title ?? "";
            if (bannerSubtitleLabel != null) bannerSubtitleLabel.text = subtitle ?? "";

            bannerObj.SetActive(true);
            bannerElapsed = 0f;
            if (bannerCanvasGroup != null)
            {
                bannerCanvasGroup.alpha = Application.isPlaying ? 0f : 1f;
            }
        }

        /// <summary>
        /// Deterministic EditMode/PlayMode showcase helper for crisp 1920x1080 capture verification.
        /// </summary>
        public void SetShowcaseBannerAndHud(
            string bannerRoman,
            string bannerTitle,
            string bannerSubtitle,
            bool showMiniGameCard,
            string miniGameTitle,
            string miniGameInstruction,
            float progress01,
            float breathPhase01 = -1f,
            bool showInteractPill = false,
            string interactPillText = "")
        {
            if (!isBuilt)
            {
                Initialize(font, director, mainCamera, session, onFinishEarly, onToggleJournal);
            }

            showcaseOverrideActive = true;
            showcaseShowMiniGame = showMiniGameCard;
            showcaseMiniGameTitle = miniGameTitle ?? "";
            showcaseMiniGameInstruction = miniGameInstruction ?? "";
            showcaseProgress01 = Mathf.Clamp01(progress01);
            showcaseBreathPhase01 = breathPhase01;
            showcaseShowInteractPill = showInteractPill;
            showcaseInteractPillText = interactPillText ?? "";

            ApplyControlModeIsolation();

            if (director != null && director.IsControlMode)
            {
                if (bannerObj != null) bannerObj.SetActive(false);
                if (miniGameCardObj != null) miniGameCardObj.SetActive(false);
                if (interactPillObj != null) interactPillObj.SetActive(false);
                UpdateTimerAndInvite();
                Canvas.ForceUpdateCanvases();
                return;
            }

            if (!string.IsNullOrEmpty(bannerTitle))
            {
                ShowChapterBanner(bannerRoman, bannerTitle, bannerSubtitle);
                bannerElapsed = 1.2f; // Hold at peak crisp alpha
                if (bannerCanvasGroup != null) bannerCanvasGroup.alpha = 1f;
            }
            else if (bannerObj != null)
            {
                bannerObj.SetActive(false);
            }

            RefreshTrackerAndStaticFields();
            UpdateCompassAndWaypoint();
            UpdateInteractAndMiniGameVisuals();
            UpdateTimerAndInvite();

            if (nonEssentialGroup != null)
            {
                nonEssentialGroup.alpha = ComputeTargetNonEssentialAlpha();
            }

            Canvas.ForceUpdateCanvases();
        }

        public void ForceRefreshNow()
        {
            if (!isBuilt) return;
            ApplyControlModeIsolation();
            RefreshTrackerAndStaticFields();
            UpdateCompassAndWaypoint();
            UpdateInteractAndMiniGameVisuals();
            UpdateTimerAndInvite();
            Canvas.ForceUpdateCanvases();
        }

        // ---------------------------------------------------------------- Director Binding

        private void BindDirector()
        {
            if (director == null) return;
            director.OnActStarted += HandleActStarted;
            director.OnActCompleted += HandleActCompleted;
            director.OnFairyDialogue += HandleFairyDialogue;
            director.OnChapterBanner += HandleChapterBanner;
            director.OnWayfindingPulse += HandleWayfindingPulse;
            director.OnPostTestInviteReady += HandlePostTestInviteReady;
        }

        private void UnbindDirector()
        {
            if (director == null) return;
            director.OnActStarted -= HandleActStarted;
            director.OnActCompleted -= HandleActCompleted;
            director.OnFairyDialogue -= HandleFairyDialogue;
            director.OnChapterBanner -= HandleChapterBanner;
            director.OnWayfindingPulse -= HandleWayfindingPulse;
            director.OnPostTestInviteReady -= HandlePostTestInviteReady;
        }

        private void HandleActStarted(QuestActDefinition act)
        {
            showcaseOverrideActive = false;
            RefreshTrackerAndStaticFields();
        }

        private void HandleActCompleted(QuestActDefinition act)
        {
            RefreshTrackerAndStaticFields();
        }

        private void HandleFairyDialogue(FairyMood mood, string speaker, string line)
        {
            if (director != null && director.IsControlMode) return;
            dialoguePanel?.ShowDialogue(mood, speaker, line, 8.5f);
        }

        private void HandleChapterBanner(string roman, string title, string subtitle)
        {
            ShowChapterBanner(roman, title, subtitle);
        }

        private void HandleWayfindingPulse(Vector3 targetWorldPos, string hintLine)
        {
            if (director != null && director.IsControlMode) return;
            UpdateCompassAndWaypoint();
            if (!string.IsNullOrWhiteSpace(hintLine))
            {
                string speaker = MainQuestCatalog.GetFairySpeakerTitle(director != null ? director.ActivePath : RegulationPathId.Happy_Maintain);
                dialoguePanel?.ShowDialogue(FairyMood.Smile, speaker, hintLine, 6.5f);
            }
        }

        private void HandlePostTestInviteReady()
        {
            UpdateTimerAndInvite();
            if (director != null && !director.IsControlMode && session != null && session.runMode == RunMode.Formal)
            {
                string speaker = MainQuestCatalog.GetFairySpeakerTitle(director.ActivePath);
                dialoguePanel?.ShowDialogue(
                    FairyMood.Celebrate,
                    speaker,
                    "四幕旅程已经圆满走完啦！你可以继续在林间自由漫步，准备好后点击右上角按钮即可进入后测。",
                    9f);
            }
        }

        private void HandleJournalOpenChanged(bool open)
        {
            if (nonEssentialGroup != null && !Application.isPlaying)
            {
                nonEssentialGroup.alpha = ComputeTargetNonEssentialAlpha();
            }
            onToggleJournal?.Invoke();
        }

        // ---------------------------------------------------------------- Frame Update

        private void Update()
        {
            if (!isBuilt || !hudVisible) return;

            float dt = Time.unscaledDeltaTime;
            liveBreathVisualClock += dt;

            if (director != null && director.IsControlMode)
            {
                UpdateTimerAndInvite();
                return;
            }

            if (!showcaseOverrideActive)
            {
                RefreshTrackerAndStaticFields();
                SetContextualFade(director != null && director.IsMiniGameActive);
            }

            UpdateCompassAndWaypoint();
            UpdateInteractAndMiniGameVisuals();
            UpdateTimerAndInvite();
            UpdateBannerFade(dt);

            if (nonEssentialGroup != null)
            {
                float targetA = ComputeTargetNonEssentialAlpha();
                nonEssentialGroup.alpha = Mathf.MoveTowards(nonEssentialGroup.alpha, targetA, dt * 4.5f);
            }
        }

        private float ComputeTargetNonEssentialAlpha()
        {
            if (IsJournalOpen) return 0f;
            if (minigameFocusedFade) return 0.58f;
            return 1f;
        }

        private void ApplyControlModeIsolation()
        {
            bool isControl = director != null && director.IsControlMode;

            if (guidedHudRoot != null) guidedHudRoot.SetActive(!isControl);
            if (controlOnlyRoot != null) controlOnlyRoot.SetActive(isControl);

            if (isControl)
            {
                if (bannerObj != null) bannerObj.SetActive(false);
                if (interactPillObj != null) interactPillObj.SetActive(false);
                if (miniGameCardObj != null) miniGameCardObj.SetActive(false);
                if (waypointRootObj != null) waypointRootObj.SetActive(false);
                dialoguePanel?.HideImmediate();
                journalModal?.HideSilently();
            }
        }

        private void RefreshTrackerAndStaticFields()
        {
            if (director == null || director.IsControlMode) return;

            RegulationPathId pathId = director.ActivePath;
            if (trackerSealIcon != null)
            {
                trackerSealIcon.sprite = SylvaAnimeTheme.GetPathSeal(pathId);
            }
            if (trackerChapterLabel != null)
            {
                trackerChapterLabel.text = MainQuestCatalog.GetPathChapterTitle(pathId);
            }

            QuestActDefinition currentAct = director.CurrentAct;
            if (trackerActTagLabel != null)
            {
                trackerActTagLabel.text = director.AllActsCompleted
                    ? "◆ 全 4 幕完成"
                    : (currentAct != null ? $"第 {currentAct.actRoman} 幕" : "旅程进行中");
            }

            if (trackerObjectiveLabel != null)
            {
                if (director.AllActsCompleted)
                {
                    trackerObjectiveLabel.text = "四幕主线已圆满完成，可自由欣赏风景或随时点击右上角进入后测。";
                }
                else if (currentAct != null)
                {
                    trackerObjectiveLabel.text = currentAct.shortObjective;
                }
                else
                {
                    trackerObjectiveLabel.text = director.ObjectiveTitle;
                }
            }

            // Update 4-act star chain sprites & connecting gold bars
            Sprite doneSp = SylvaAnimeTheme.GetIcon("Icon_QuestNodeDone");
            Sprite activeSp = SylvaAnimeTheme.GetIcon("Icon_QuestNodeActive");
            Sprite pendSp = SylvaAnimeTheme.GetIcon("Icon_QuestNodePending");
            int doneCount = director.CompletedActCount;
            int activeIdx = director.CurrentActIndex;
            bool allDone = director.AllActsCompleted;

            for (int i = 0; i < starNodes.Length; i++)
            {
                if (starNodes[i] == null) continue;
                bool done = allDone || i < doneCount;
                bool active = !allDone && i == activeIdx;

                starNodes[i].sprite = done ? doneSp : (active ? activeSp : pendSp);
                starNodes[i].color = done || active
                    ? Color.white
                    : new Color(0.75f, 0.78f, 0.72f, 0.65f);
            }

            for (int i = 0; i < starConnectors.Length; i++)
            {
                if (starConnectors[i] == null) continue;
                bool lit = allDone || i < doneCount;
                starConnectors[i].color = lit
                    ? SylvaAnimeTheme.CelestialGold
                    : new Color(SylvaAnimeTheme.CelestialGold.r, SylvaAnimeTheme.CelestialGold.g, SylvaAnimeTheme.CelestialGold.b, 0.25f);
            }
        }

        private void UpdateCompassAndWaypoint()
        {
            if (director == null || director.IsControlMode) return;

            Camera cam = mainCamera != null ? mainCamera : Camera.main;
            if (cam == null) return;

            // 1. Update Top-Center Landmark Compass Bar
            float camYaw = cam.transform.eulerAngles.y;
            for (int i = 0; i < compassMarkers.Count; i++)
            {
                var entry = compassMarkers[i];
                float deltaDeg = Mathf.DeltaAngle(camYaw, entry.bearingDeg);
                float xPos = deltaDeg * CompassPixelsPerDegree;
                entry.rt.anchoredPosition = new Vector2(xPos, entry.rt.anchoredPosition.y);
            }

            bool hasTarget = director.HasActiveTarget;
            Vector3 targetWorld = director.CurrentTargetWorldPos;

            if (compassTargetDiamond != null)
            {
                compassTargetDiamond.gameObject.SetActive(hasTarget);
                if (hasTarget)
                {
                    Vector3 toTarget = targetWorld - cam.transform.position;
                    toTarget.y = 0f;
                    float targetYaw = toTarget.sqrMagnitude > 0.01f
                        ? Mathf.Atan2(toTarget.x, toTarget.z) * Mathf.Rad2Deg
                        : camYaw;
                    float deltaDeg = Mathf.DeltaAngle(camYaw, targetYaw);
                    float maxX = (CompassWidth * 0.5f) - 18f;
                    float clampedX = Mathf.Clamp(deltaDeg * CompassPixelsPerDegree, -maxX, maxX);
                    compassTargetDiamond.anchoredPosition = new Vector2(clampedX, -2f);
                    if (compassTargetDiamondImg != null)
                    {
                        compassTargetDiamondImg.color = director.WayfindingActive
                            ? SylvaAnimeTheme.DewCyan
                            : Color.white;
                    }
                }
            }

            // 2. Update 3D World-Space Waypoint Diamond Projection
            if (waypointRootObj == null || waypointRect == null) return;

            bool showWorldMarker = hasTarget && !(director.IsMiniGameActive && !showcaseOverrideActive);
            waypointRootObj.SetActive(showWorldMarker);
            if (!showWorldMarker) return;

            Vector3 markerWorld = targetWorld + Vector3.up * 1.65f;
            Vector3 vp = cam.WorldToViewportPoint(markerWorld);

            float distMeters = Vector3.Distance(
                new Vector3(cam.transform.position.x, 0f, cam.transform.position.z),
                new Vector3(targetWorld.x, 0f, targetWorld.z));

            bool isBehind = vp.z < 0.05f;
            if (isBehind)
            {
                vp.x = 1f - vp.x;
                vp.y = 1f - vp.y;
            }

            bool offScreen = isBehind || vp.x < 0.06f || vp.x > 0.94f || vp.y < 0.19f || vp.y > 0.87f;

            float canvasW = canvasRect != null && canvasRect.rect.width > 100f ? canvasRect.rect.width : 1920f;
            float canvasH = canvasRect != null && canvasRect.rect.height > 100f ? canvasRect.rect.height : 1080f;

            float sx = Mathf.Clamp(vp.x, 0.055f, 0.945f) * canvasW;
            float sy = Mathf.Clamp(vp.y, 0.21f, 0.85f) * canvasH;

            if (isBehind)
            {
                // Push cleanly to left or right screen edge rather than floating in center when behind player
                sx = vp.x < 0.5f ? canvasW * 0.055f : canvasW * 0.945f;
            }

            // Strictly avoid EmotionResonanceWheelUI bottom-right safe zone (x > 1520, y < 420)
            if (sx > canvasW - 390f && sy < 430f)
            {
                sy = 430f;
            }

            waypointRect.anchoredPosition = new Vector2(sx - canvasW * 0.5f, sy - canvasH * 0.5f);

            if (waypointDistanceLabel != null)
            {
                int roundedM = Mathf.Max(1, Mathf.RoundToInt(distMeters));
                waypointDistanceLabel.text = $"{roundedM}m";
            }

            if (waypointCanvasGroup != null)
            {
                waypointCanvasGroup.alpha = offScreen ? 0.78f : 1f;
            }

            if (waypointEdgeArrowLabel != null)
            {
                if (!offScreen)
                {
                    waypointEdgeArrowLabel.text = "";
                }
                else if (sx <= canvasW * 0.07f)
                {
                    waypointEdgeArrowLabel.text = "←";
                }
                else if (sx >= canvasW * 0.93f)
                {
                    waypointEdgeArrowLabel.text = "→";
                }
                else if (sy >= canvasH * 0.83f)
                {
                    waypointEdgeArrowLabel.text = "▲";
                }
                else
                {
                    waypointEdgeArrowLabel.text = "▼";
                }
            }
        }

        private void UpdateInteractAndMiniGameVisuals()
        {
            if (director != null && director.IsControlMode) return;

            // Interact Pill ([ E ] ...)
            bool showPill;
            string pillText;
            if (showcaseOverrideActive)
            {
                showPill = showcaseShowInteractPill && !string.IsNullOrWhiteSpace(showcaseInteractPillText);
                pillText = showcaseInteractPillText;
            }
            else
            {
                string prompt = director != null ? director.ContextPrompt : "";
                showPill = director != null && !director.IsMiniGameActive && !string.IsNullOrWhiteSpace(prompt)
                           && (prompt.Contains("[E]") || prompt.Contains("按 E") || prompt.Contains("互动") || prompt.Contains("轻触") || prompt.Contains("点亮") || prompt.Contains("开启") || prompt.Contains("收集"));
                pillText = prompt;
            }

            if (interactPillObj != null)
            {
                interactPillObj.SetActive(showPill);
                if (showPill && interactPillLabel != null)
                {
                    interactPillLabel.text = pillText;
                }
            }

            // Embodied MiniGame Progress Card
            bool showCard = showcaseOverrideActive
                ? showcaseShowMiniGame
                : (director != null && director.IsMiniGameActive);

            if (miniGameCardObj == null) return;
            miniGameCardObj.SetActive(showCard);
            if (!showCard) return;

            string mgTitle = showcaseOverrideActive
                ? showcaseMiniGameTitle
                : (director != null ? director.ActiveMiniGameTitle : "");
            string mgInstr = showcaseOverrideActive
                ? showcaseMiniGameInstruction
                : (director != null ? director.ActiveMiniGameInstruction : "");
            float mgProgress = showcaseOverrideActive
                ? showcaseProgress01
                : (director != null ? director.ActiveMiniGameProgress01 : 0f);

            bool isBreathMode = showcaseOverrideActive
                ? (showcaseBreathPhase01 >= 0f)
                : (director != null && director.IsBreathMiniGameActive);
            float breathPhase = showcaseOverrideActive
                ? Mathf.Clamp01(showcaseBreathPhase01)
                : (director != null ? director.CurrentBreathPhase01 : 0f);
            string breathPhaseLabel = showcaseOverrideActive
                ? (breathPhase > 0.85f ? "轻停 · 安稳" : (breathPhase > 0.35f ? "吸气 · 舒展" : "呼气 · 沉静"))
                : (director != null ? director.CurrentBreathPhaseLabel : "吸气 · 舒展");

            if (miniGameTitleLabel != null) miniGameTitleLabel.text = "◆  " + mgTitle;
            if (miniGameInstructionLabel != null) miniGameInstructionLabel.text = mgInstr;

            if (breathVisualRowObj != null) breathVisualRowObj.SetActive(isBreathMode);
            if (stepProgressRowObj != null) stepProgressRowObj.SetActive(!isBreathMode);

            if (miniGameCardRect != null)
            {
                // Dock cleanly at Upper-Right below TopRightTimerAndInvite so the entire center 3D vista stays unobstructed
                miniGameCardRect.sizeDelta = new Vector2(420f, isBreathMode ? 204f : 160f);
                miniGameCardRect.anchoredPosition = new Vector2(-28f, -152f);
            }

            if (isBreathMode)
            {
                if (breathArcRect != null)
                {
                    float scale = Mathf.Lerp(0.76f, 1.14f, breathPhase);
                    breathArcRect.localScale = Vector3.one * scale;
                    if (Application.isPlaying && !showcaseOverrideActive)
                    {
                        breathArcRect.localRotation = Quaternion.Euler(0f, 0f, -liveBreathVisualClock * 10f);
                    }
                    else
                    {
                        breathArcRect.localRotation = Quaternion.identity;
                    }
                }
                if (breathArcImg != null)
                {
                    breathArcImg.color = Color.Lerp(SylvaAnimeTheme.DewCyan, SylvaAnimeTheme.CelestialGold, breathPhase * 0.45f);
                }
                if (breathPhaseTextLabel != null)
                {
                    int pct = Mathf.RoundToInt(Mathf.Clamp01(mgProgress) * 100f);
                    breathPhaseTextLabel.text = $"{breathPhaseLabel}\n整体共鸣进度 {pct}%";
                }
            }
            else
            {
                if (stepProgressFillRect != null)
                {
                    stepProgressFillRect.anchorMax = new Vector2(Mathf.Clamp01(mgProgress), 1f);
                }

                int totalDots = director != null && director.CurrentAct != null
                    ? Mathf.Clamp(director.CurrentAct.targetCount, 3, stepDots.Length)
                    : 3;
                int filledDots = Mathf.RoundToInt(Mathf.Clamp01(mgProgress) * totalDots);

                Sprite doneSp = SylvaAnimeTheme.GetIcon("Icon_QuestNodeDone");
                Sprite pendSp = SylvaAnimeTheme.GetIcon("Icon_QuestNodePending");
                for (int i = 0; i < stepDots.Length; i++)
                {
                    if (stepDots[i] == null) continue;
                    bool activeDot = i < totalDots;
                    stepDots[i].gameObject.SetActive(activeDot);
                    if (activeDot)
                    {
                        bool filled = i < filledDots;
                        stepDots[i].sprite = filled ? doneSp : pendSp;
                        stepDots[i].color = filled ? Color.white : new Color(0.75f, 0.78f, 0.72f, 0.65f);
                    }
                }
            }
        }

        private void UpdateTimerAndInvite()
        {
            if (timerLabel != null)
            {
                float elapsed = session != null ? session.experienceElapsedSeconds : 0f;
                int secs = Mathf.Max(0, Mathf.FloorToInt(elapsed));
                string prefix = (director != null && director.IsControlMode) ? "自由探索" : "参考旅程";
                timerLabel.text = $"{prefix}  {secs / 60:00}:{secs % 60:00}";
            }

            if (postTestInviteBtnObj != null)
            {
                bool isDemo = session != null && session.runMode == RunMode.Demo;
                bool ready = director != null
                    ? director.IsReadyForPostTestInvite
                    : isDemo;
                // In Control_FreeRoam Formal mode, only invite once ready (e.g. >= 180s or director says ready)
                postTestInviteBtnObj.SetActive(ready);

                if (ready && postTestInviteBtnLabel != null)
                {
                    if (director != null && director.IsControlMode)
                    {
                        postTestInviteBtnLabel.text = isDemo ? "◆ 完成演示 · 进入后测" : "◆ 探索充分 · 进入后测";
                    }
                    else if (director != null && director.AllActsCompleted)
                    {
                        postTestInviteBtnLabel.text = "◆ 已完成 4 幕 · 进入后测";
                    }
                    else
                    {
                        postTestInviteBtnLabel.text = "◆ 快捷演示 · 进入后测";
                    }
                }
            }
        }

        private void UpdateBannerFade(float dt)
        {
            if (showcaseOverrideActive || bannerObj == null || !bannerObj.activeSelf || bannerElapsed < 0f) return;

            bannerElapsed += dt;
            if (bannerElapsed >= BannerTotalDuration)
            {
                bannerObj.SetActive(false);
                bannerElapsed = -1f;
                return;
            }

            float alpha;
            if (bannerElapsed < 0.45f)
            {
                alpha = Mathf.SmoothStep(0f, 1f, bannerElapsed / 0.45f);
            }
            else if (bannerElapsed > BannerTotalDuration - 0.85f)
            {
                alpha = Mathf.SmoothStep(1f, 0f, (bannerElapsed - (BannerTotalDuration - 0.85f)) / 0.85f);
            }
            else
            {
                alpha = 1f;
            }

            if (bannerCanvasGroup != null)
            {
                bannerCanvasGroup.alpha = alpha;
            }
        }

        // ---------------------------------------------------------------- Canvas & Hierarchy Construction

        private void BuildCanvasHierarchy()
        {
            canvasRootObj = new GameObject(
                "AnimeQuestHudCanvas",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            canvasRootObj.transform.SetParent(transform, false);

            canvas = canvasRootObj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 24; // Below EmotionResonanceWheelUI (25) and AppUiManager Modals (40)
            canvasRect = canvasRootObj.GetComponent<RectTransform>();

            var scaler = canvasRootObj.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            EnsureEventSystem();

            // Guided Quest Container (hidden cleanly in Control_FreeRoam!)
            var guidedRt = SylvaTheme.Panel(canvasRootObj.transform, "GuidedQuestHudRoot", Color.clear);
            SylvaTheme.Stretch(guidedRt);
            guidedHudRoot = guidedRt.gameObject;

            var nonEssGo = new GameObject("NonEssentialContextGroup", typeof(RectTransform), typeof(CanvasGroup));
            nonEssGo.transform.SetParent(guidedRt, false);
            var nonEssRt = nonEssGo.GetComponent<RectTransform>();
            SylvaTheme.Stretch(nonEssRt);
            nonEssentialGroup = nonEssGo.GetComponent<CanvasGroup>();

            BuildTopLeftQuestTracker(nonEssRt);
            BuildTopCenterCompassBar(nonEssRt);
            Build3DWaypointDiamond(nonEssRt);

            BuildChapterBanner(guidedRt);
            BuildInteractPillAndMiniGameCard(guidedRt);

            // Control_FreeRoam Minimalist Isolation Group
            BuildControlOnlyBadge(canvasRootObj.transform);

            // Top-Right Gentle Reference Timer + Post-Test Invite Button (shared cleanly across modes)
            BuildTopRightTimerAndInvite(canvasRootObj.transform);
        }

        private void BuildTopLeftQuestTracker(Transform parent)
        {
            RectTransform card = SylvaAnimeTheme.CreateOrnatePanel(parent, "TopLeftQuestTracker", parchment: false);
            card.anchorMin = new Vector2(0f, 1f);
            card.anchorMax = new Vector2(0f, 1f);
            card.pivot = new Vector2(0f, 1f);
            card.anchoredPosition = new Vector2(28f, -24f);
            card.sizeDelta = new Vector2(436f, 200f);
            SylvaTheme.VStack(card.gameObject, 8f, 20, 14);

            // Header row: Biome Seal + Chapter Title + Act Tag
            var headRow = SylvaTheme.Panel(card, "TrackerHeader", Color.clear);
            SylvaTheme.HStack(headRow.gameObject, 10f);
            SylvaTheme.SetLayout(headRow, -1, 32f);

            var sealGo = new GameObject("TrackerSeal", typeof(RectTransform), typeof(Image));
            sealGo.transform.SetParent(headRow, false);
            trackerSealIcon = sealGo.GetComponent<Image>();
            trackerSealIcon.preserveAspect = true;
            trackerSealIcon.color = Color.white;
            trackerSealIcon.raycastTarget = false;
            SylvaTheme.SetLayout(sealGo.GetComponent<RectTransform>(), 30f, 30f);

            trackerChapterLabel = SylvaTheme.Label(headRow, font, "晨曦花谷 · 留住暖光", 19.5f, SylvaAnimeTheme.CelestialGold, TextAlignmentOptions.MidlineLeft);
            SylvaTheme.SetLayout(trackerChapterLabel, -1, 30f, 1f);

            trackerActTagLabel = SylvaTheme.Label(headRow, font, "第 I 幕", 15.5f, SylvaAnimeTheme.DewCyan, TextAlignmentOptions.MidlineRight);
            SylvaTheme.SetLayout(trackerActTagLabel, 92f, 30f);

            // 4-Act Star Chain
            var starRow = SylvaTheme.Panel(card, "ActStarChain", Color.clear);
            SylvaTheme.HStack(starRow.gameObject, 6f, 6, 2);
            SylvaTheme.SetLayout(starRow, -1, 28f);

            for (int i = 0; i < 4; i++)
            {
                var nGo = new GameObject($"StarNode_{i + 1}", typeof(RectTransform), typeof(Image));
                nGo.transform.SetParent(starRow, false);
                var img = nGo.GetComponent<Image>();
                img.preserveAspect = true;
                img.raycastTarget = false;
                starNodes[i] = img;
                SylvaTheme.SetLayout(nGo.GetComponent<RectTransform>(), 24f, 24f);

                if (i < 3)
                {
                    var connWrap = SylvaTheme.Panel(starRow, $"StarConnWrap_{i}", Color.clear);
                    SylvaTheme.SetLayout(connWrap, -1, 24f, 1f);
                    var bar = SylvaTheme.Panel(connWrap, "Bar", SylvaAnimeTheme.CelestialGold);
                    bar.anchorMin = new Vector2(0f, 0.5f);
                    bar.anchorMax = new Vector2(1f, 0.5f);
                    bar.sizeDelta = new Vector2(0f, 2.5f);
                    starConnectors[i] = bar.GetComponent<Image>();
                }
            }

            // Current concise objective
            trackerObjectiveLabel = SylvaTheme.Label(card, font, "沿南区花径收集 5 枚晨光光种", 18.5f, SylvaAnimeTheme.IvoryText, TextAlignmentOptions.TopLeft);
            SylvaTheme.SetLayout(trackerObjectiveLabel, -1, 48f);

            // Clickable tiny pills: [Q] 寻路  [Tab] 手记
            var pillsRow = SylvaTheme.Panel(card, "TrackerPillsRow", Color.clear);
            SylvaTheme.HStack(pillsRow.gameObject, 10f);
            SylvaTheme.SetLayout(pillsRow, -1, 30f);

            var qBtn = SylvaAnimeTheme.CreateAnimeButton(
                pillsRow,
                font,
                "WayfindingPillBtn",
                "[Q] 寻路光轨",
                new Color(0.10f, 0.24f, 0.22f, 0.90f),
                SylvaAnimeTheme.DewCyan,
                14.5f,
                () => director?.TriggerWayfindingPulse(),
                goldBorder: true);
            SylvaTheme.SetLayout(qBtn, -1, 28f, 1f);

            var tabBtn = SylvaAnimeTheme.CreateAnimeButton(
                pillsRow,
                font,
                "JournalPillBtn",
                "[Tab] 旅途手记",
                new Color(0.10f, 0.24f, 0.22f, 0.90f),
                SylvaAnimeTheme.CelestialGold,
                14.5f,
                () => ToggleJournal(),
                goldBorder: true);
            SylvaTheme.SetLayout(tabBtn, -1, 28f, 1f);
        }

        private void BuildTopCenterCompassBar(Transform parent)
        {
            var compassRoot = SylvaTheme.Panel(parent, "TopCenterCompassBar", new Color(SylvaAnimeTheme.DeepGlass.r, SylvaAnimeTheme.DeepGlass.g, SylvaAnimeTheme.DeepGlass.b, 0.72f));
            compassRoot.anchorMin = new Vector2(0.5f, 1f);
            compassRoot.anchorMax = new Vector2(0.5f, 1f);
            compassRoot.pivot = new Vector2(0.5f, 1f);
            compassRoot.anchoredPosition = new Vector2(0f, -24f);
            compassRoot.sizeDelta = new Vector2(CompassWidth, 54f);

            // Delicate top & bottom Celestial Gold hairlines
            var topRim = SylvaTheme.Panel(compassRoot, "CompassTopRim", new Color(SylvaAnimeTheme.CelestialGold.r, SylvaAnimeTheme.CelestialGold.g, SylvaAnimeTheme.CelestialGold.b, 0.65f));
            topRim.anchorMin = new Vector2(0.06f, 1f);
            topRim.anchorMax = new Vector2(0.94f, 1f);
            topRim.sizeDelta = new Vector2(0f, 1.5f);

            var botRim = SylvaTheme.Panel(compassRoot, "CompassBotRim", new Color(SylvaAnimeTheme.CelestialGold.r, SylvaAnimeTheme.CelestialGold.g, SylvaAnimeTheme.CelestialGold.b, 0.48f));
            botRim.anchorMin = new Vector2(0.10f, 0f);
            botRim.anchorMax = new Vector2(0.90f, 0f);
            botRim.sizeDelta = new Vector2(0f, 1.5f);

            // Masked horizontal track
            var maskGo = new GameObject("CompassMask", typeof(RectTransform), typeof(RectMask2D));
            maskGo.transform.SetParent(compassRoot, false);
            compassTrack = maskGo.GetComponent<RectTransform>();
            SylvaTheme.Stretch(compassTrack, 6f);

            string[] cardinals = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
            Sprite tickSprite = SylvaAnimeTheme.GetIcon("Icon_CompassTick");

            compassMarkers.Clear();
            for (int deg = 0; deg < 360; deg += 15)
            {
                bool isMajor = (deg % 45) == 0;
                if (isMajor)
                {
                    int idx = deg / 45;
                    bool isPrimary = (deg % 90) == 0;
                    var lbl = SylvaTheme.Label(
                        compassTrack,
                        font,
                        cardinals[idx],
                        isPrimary ? 17.5f : 14f,
                        isPrimary ? SylvaAnimeTheme.CelestialGold : SylvaAnimeTheme.SoftGlassText,
                        TextAlignmentOptions.Center);
                    var rt = lbl.rectTransform;
                    rt.anchorMin = new Vector2(0.5f, 0.5f);
                    rt.anchorMax = new Vector2(0.5f, 0.5f);
                    rt.sizeDelta = new Vector2(44f, 26f);
                    rt.anchoredPosition = new Vector2(0f, 3f);
                    compassMarkers.Add((rt, deg));
                }
                else
                {
                    var tickGo = new GameObject("Tick_" + deg, typeof(RectTransform), typeof(Image));
                    tickGo.transform.SetParent(compassTrack, false);
                    var rt = tickGo.GetComponent<RectTransform>();
                    rt.anchorMin = new Vector2(0.5f, 0.5f);
                    rt.anchorMax = new Vector2(0.5f, 0.5f);
                    rt.sizeDelta = new Vector2(6f, 12f);
                    rt.anchoredPosition = new Vector2(0f, 2f);
                    var img = tickGo.GetComponent<Image>();
                    img.sprite = tickSprite;
                    img.preserveAspect = true;
                    img.color = new Color(SylvaAnimeTheme.CelestialGold.r, SylvaAnimeTheme.CelestialGold.g, SylvaAnimeTheme.CelestialGold.b, 0.45f);
                    img.raycastTarget = false;
                    compassMarkers.Add((rt, deg));
                }
            }

            // Drifting target waypoint diamond on compass
            var diaGo = new GameObject("CompassTargetDiamond", typeof(RectTransform), typeof(Image));
            diaGo.transform.SetParent(compassTrack, false);
            compassTargetDiamond = diaGo.GetComponent<RectTransform>();
            compassTargetDiamond.anchorMin = new Vector2(0.5f, 0.5f);
            compassTargetDiamond.anchorMax = new Vector2(0.5f, 0.5f);
            compassTargetDiamond.sizeDelta = new Vector2(22f, 22f);
            compassTargetDiamondImg = diaGo.GetComponent<Image>();
            compassTargetDiamondImg.sprite = SylvaAnimeTheme.GetIcon("Icon_WaypointDiamond");
            compassTargetDiamondImg.preserveAspect = true;
            compassTargetDiamondImg.color = Color.white;
            compassTargetDiamondImg.raycastTarget = false;

            // Center subtle needle chevron
            var centerNeedle = SylvaTheme.Label(compassRoot, font, "▼", 11f, SylvaAnimeTheme.DewCyan, TextAlignmentOptions.Center);
            var nRt = centerNeedle.rectTransform;
            nRt.anchorMin = new Vector2(0.5f, 1f);
            nRt.anchorMax = new Vector2(0.5f, 1f);
            nRt.sizeDelta = new Vector2(24f, 14f);
            nRt.anchoredPosition = new Vector2(0f, -6f);
        }

        private void Build3DWaypointDiamond(Transform parent)
        {
            waypointRootObj = new GameObject("WorldWaypointDiamond", typeof(RectTransform), typeof(CanvasGroup));
            waypointRootObj.transform.SetParent(parent, false);
            waypointRect = waypointRootObj.GetComponent<RectTransform>();
            waypointRect.anchorMin = new Vector2(0.5f, 0.5f);
            waypointRect.anchorMax = new Vector2(0.5f, 0.5f);
            waypointRect.pivot = new Vector2(0.5f, 0.5f);
            waypointRect.sizeDelta = new Vector2(92f, 64f);
            waypointCanvasGroup = waypointRootObj.GetComponent<CanvasGroup>();

            var diaGo = new GameObject("DiamondSprite", typeof(RectTransform), typeof(Image));
            diaGo.transform.SetParent(waypointRect, false);
            var dRt = diaGo.GetComponent<RectTransform>();
            dRt.anchorMin = new Vector2(0.5f, 1f);
            dRt.anchorMax = new Vector2(0.5f, 1f);
            dRt.pivot = new Vector2(0.5f, 1f);
            dRt.sizeDelta = new Vector2(34f, 34f);
            dRt.anchoredPosition = Vector2.zero;
            waypointDiamondImg = diaGo.GetComponent<Image>();
            waypointDiamondImg.sprite = SylvaAnimeTheme.GetIcon("Icon_WaypointDiamond");
            waypointDiamondImg.preserveAspect = true;
            waypointDiamondImg.color = Color.white;
            waypointDiamondImg.raycastTarget = false;

            var distBg = SylvaTheme.Panel(waypointRect, "DistancePill", new Color(SylvaAnimeTheme.DeepGlass.r, SylvaAnimeTheme.DeepGlass.g, SylvaAnimeTheme.DeepGlass.b, 0.80f));
            distBg.anchorMin = new Vector2(0.5f, 0f);
            distBg.anchorMax = new Vector2(0.5f, 0f);
            distBg.pivot = new Vector2(0.5f, 0f);
            distBg.sizeDelta = new Vector2(66f, 24f);
            distBg.anchoredPosition = new Vector2(0f, 2f);

            waypointDistanceLabel = SylvaTheme.Label(distBg, font, "24m", 15f, SylvaAnimeTheme.IvoryText, TextAlignmentOptions.Center);
            SylvaTheme.Stretch(waypointDistanceLabel.rectTransform, 2f);

            waypointEdgeArrowLabel = SylvaTheme.Label(waypointRect, font, "", 18f, SylvaAnimeTheme.DewCyan, TextAlignmentOptions.Center);
            var aRt = waypointEdgeArrowLabel.rectTransform;
            aRt.anchorMin = new Vector2(0.5f, 1f);
            aRt.anchorMax = new Vector2(0.5f, 1f);
            aRt.sizeDelta = new Vector2(36f, 22f);
            aRt.anchoredPosition = new Vector2(0f, 14f);

            waypointRootObj.SetActive(false);
        }

        private void BuildChapterBanner(Transform parent)
        {
            bannerObj = new GameObject("ChapterTransitionBanner", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            bannerObj.transform.SetParent(parent, false);
            var rt = bannerObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -86f);
            rt.sizeDelta = new Vector2(820f, 156f);

            bannerCanvasGroup = bannerObj.GetComponent<CanvasGroup>();
            var img = bannerObj.GetComponent<Image>();
            Sprite bannerSp = SylvaAnimeTheme.GetFrame("Frame_ChapterBanner");
            if (bannerSp != null)
            {
                img.sprite = bannerSp;
                img.type = Image.Type.Simple;
                img.color = Color.white;
            }
            else
            {
                img.color = SylvaAnimeTheme.DeepGlass;
            }
            img.raycastTarget = false;

            // Keep all 3 lines cleanly inside the dark emerald center band (below top lotus diamond & above bottom gold trim)
            SylvaTheme.VStack(bannerObj, 2f, 88, 36);

            bannerRomanLabel = SylvaTheme.Label(rt, font, "◆   第 I 幕   ◆", 14.5f, SylvaAnimeTheme.DewCyan, TextAlignmentOptions.Center);
            SylvaTheme.SetLayout(bannerRomanLabel, -1, 20f);

            bannerTitleLabel = SylvaTheme.Label(rt, font, "初入花谷 · 拾光", 28f, SylvaAnimeTheme.CelestialGold, TextAlignmentOptions.Center);
            SylvaTheme.SetLayout(bannerTitleLabel, -1, 38f);

            bannerSubtitleLabel = SylvaTheme.Label(rt, font, "情境选择 / 注意分配", 15.5f, SylvaAnimeTheme.IvoryText, TextAlignmentOptions.Center);
            SylvaTheme.SetLayout(bannerSubtitleLabel, -1, 22f);

            bannerObj.SetActive(false);
        }

        private void BuildInteractPillAndMiniGameCard(Transform parent)
        {
            // Ornate [ E ] Interact Pill — docked safely above DialoguePanel and left of EmotionResonanceWheelUI
            interactPillObj = new GameObject("OrnateInteractPill", typeof(RectTransform), typeof(Image));
            interactPillObj.transform.SetParent(parent, false);
            var pillRt = interactPillObj.GetComponent<RectTransform>();
            pillRt.anchorMin = new Vector2(0.5f, 0f);
            pillRt.anchorMax = new Vector2(0.5f, 0f);
            pillRt.pivot = new Vector2(0.5f, 0f);
            pillRt.anchoredPosition = new Vector2(-100f, 198f);
            pillRt.sizeDelta = new Vector2(520f, 54f);

            var pillImg = interactPillObj.GetComponent<Image>();
            Sprite pillSp = SylvaAnimeTheme.GetFrame("Frame_InteractPill");
            if (pillSp != null)
            {
                pillImg.sprite = pillSp;
                pillImg.type = pillSp.border.sqrMagnitude > 0.1f ? Image.Type.Sliced : Image.Type.Simple;
                pillImg.color = Color.white;
            }
            else
            {
                pillImg.color = SylvaAnimeTheme.DeepGlass;
            }
            pillImg.raycastTarget = false;

            interactPillLabel = SylvaTheme.Label(pillRt, font, "[ E ]  轻触互动", 19f, SylvaAnimeTheme.IvoryText, TextAlignmentOptions.Center);
            interactPillLabel.enableAutoSizing = true;
            interactPillLabel.fontSizeMin = 15f;
            interactPillLabel.fontSizeMax = 19.5f;
            interactPillLabel.textWrappingMode = TextWrappingModes.NoWrap;
            var pillLblRt = interactPillLabel.rectTransform;
            pillLblRt.anchorMin = Vector2.zero;
            pillLblRt.anchorMax = Vector2.one;
            pillLblRt.offsetMin = new Vector2(46f, 6f);
            pillLblRt.offsetMax = new Vector2(-46f, -6f);
            interactPillObj.SetActive(false);

            // Embodied MiniGame Progress Card — docked Upper-Right below TopRightTimerAndInvite (x: 1472..1892, y: 724..928),
            // leaving 320px above WheelUI, 150px right of ChapterBanner, and 100% open center 3D viewport!
            miniGameCardRect = SylvaAnimeTheme.CreateOrnatePanel(parent, "EmbodiedMiniGameCard", parchment: false);
            miniGameCardObj = miniGameCardRect.gameObject;
            miniGameCardRect.anchorMin = new Vector2(1f, 1f);
            miniGameCardRect.anchorMax = new Vector2(1f, 1f);
            miniGameCardRect.pivot = new Vector2(1f, 1f);
            miniGameCardRect.anchoredPosition = new Vector2(-28f, -152f);
            miniGameCardRect.sizeDelta = new Vector2(420f, 160f);
            SylvaTheme.VStack(miniGameCardObj, 6f, 22, 14);

            miniGameTitleLabel = SylvaTheme.Label(miniGameCardRect, font, "◆  具身情绪共鸣", 18.5f, SylvaAnimeTheme.CelestialGold, TextAlignmentOptions.Center);
            SylvaTheme.SetLayout(miniGameTitleLabel, -1, 26f);

            miniGameInstructionLabel = SylvaTheme.Label(miniGameCardRect, font, "随柔和节律轻点体验", 14.5f, SylvaAnimeTheme.IvoryText, TextAlignmentOptions.Center);
            miniGameInstructionLabel.lineSpacing = 2f;
            SylvaTheme.SetLayout(miniGameInstructionLabel, -1, 38f);

            // Breath Arc Cadence Mode (for PacedBreathSync)
            var breathRow = SylvaTheme.Panel(miniGameCardRect, "BreathCadenceRow", Color.clear);
            breathVisualRowObj = breathRow.gameObject;
            SylvaTheme.HStack(breathVisualRowObj, 16f, 16, 0);
            SylvaTheme.SetLayout(breathRow, -1, 90f);

            var arcWrap = SylvaTheme.Panel(breathRow, "BreathArcWrap", Color.clear);
            SylvaTheme.SetLayout(arcWrap, 84f, 84f);

            var arcGo = new GameObject("BreathArcRing", typeof(RectTransform), typeof(Image));
            arcGo.transform.SetParent(arcWrap, false);
            breathArcRect = arcGo.GetComponent<RectTransform>();
            breathArcRect.anchorMin = new Vector2(0.5f, 0.5f);
            breathArcRect.anchorMax = new Vector2(0.5f, 0.5f);
            breathArcRect.sizeDelta = new Vector2(78f, 78f);
            breathArcImg = arcGo.GetComponent<Image>();
            breathArcImg.sprite = SylvaAnimeTheme.GetFrame("Frame_BreathArc");
            breathArcImg.preserveAspect = true;
            breathArcImg.color = SylvaAnimeTheme.DewCyan;
            breathArcImg.raycastTarget = false;

            breathPhaseTextLabel = SylvaTheme.Label(breathRow, font, "吸气 · 舒展\n整体共鸣进度 25%", 17f, SylvaAnimeTheme.DewCyan, TextAlignmentOptions.MidlineLeft);
            SylvaTheme.SetLayout(breathPhaseTextLabel, -1, 82f, 1f);
            breathVisualRowObj.SetActive(false);

            // Standard Progress Bar + Star Dots Mode (Savoring / Lanterns / Grounding / Echo)
            var progCol = SylvaTheme.Panel(miniGameCardRect, "StepProgressCol", Color.clear);
            stepProgressRowObj = progCol.gameObject;
            SylvaTheme.VStack(stepProgressRowObj, 8f, 8, 2);
            SylvaTheme.SetLayout(progCol, -1, 48f);

            var trackBg = SylvaTheme.Panel(progCol, "MiniGameProgBg", new Color(1f, 1f, 1f, 0.14f));
            SylvaTheme.SetLayout(trackBg, -1, 10f);
            stepProgressFillRect = SylvaTheme.Panel(trackBg, "MiniGameProgFill", SylvaAnimeTheme.DewCyan);
            stepProgressFillRect.anchorMin = Vector2.zero;
            stepProgressFillRect.anchorMax = new Vector2(0f, 1f);
            stepProgressFillRect.offsetMin = Vector2.zero;
            stepProgressFillRect.offsetMax = Vector2.zero;

            var dotsRow = SylvaTheme.Panel(progCol, "StepDotsRow", Color.clear);
            var dotsLayout = SylvaTheme.HStack(dotsRow.gameObject, 12f, 0, 0);
            dotsLayout.childAlignment = TextAnchor.MiddleCenter;
            dotsLayout.childForceExpandWidth = false;
            SylvaTheme.SetLayout(dotsRow, -1, 24f);

            for (int i = 0; i < stepDots.Length; i++)
            {
                var dotGo = new GameObject($"StepDot_{i + 1}", typeof(RectTransform), typeof(Image));
                dotGo.transform.SetParent(dotsRow, false);
                var img = dotGo.GetComponent<Image>();
                img.preserveAspect = true;
                img.raycastTarget = false;
                stepDots[i] = img;
                SylvaTheme.SetLayout(dotGo.GetComponent<RectTransform>(), 20f, 20f);
            }

            miniGameCardObj.SetActive(false);
        }

        private void BuildControlOnlyBadge(Transform parent)
        {
            var ctrlRt = SylvaTheme.Panel(parent, "ControlFreeRoamHudGroup", Color.clear);
            SylvaTheme.Stretch(ctrlRt);
            controlOnlyRoot = ctrlRt.gameObject;

            // Subtle Top-Left Control Badge
            RectTransform badge = SylvaAnimeTheme.CreateOrnatePanel(ctrlRt, "ControlModeBadge", parchment: false);
            badge.anchorMin = new Vector2(0f, 1f);
            badge.anchorMax = new Vector2(0f, 1f);
            badge.pivot = new Vector2(0f, 1f);
            badge.anchoredPosition = new Vector2(28f, -24f);
            badge.sizeDelta = new Vector2(252f, 52f);

            var lbl = SylvaTheme.Label(badge, font, "◆  自由探索对照组", 18.5f, SylvaAnimeTheme.CelestialGold, TextAlignmentOptions.Center);
            SylvaTheme.Stretch(lbl.rectTransform, 10f);

            // Subtle neutral roam controls note (bottom-center-left, completely clear of EmotionResonanceWheelUI)
            RectTransform roamHint = SylvaAnimeTheme.CreateOrnatePanel(ctrlRt, "ControlRoamHint", parchment: false, tintOverride: new Color(1f, 1f, 1f, 0.78f));
            roamHint.anchorMin = new Vector2(0.5f, 0f);
            roamHint.anchorMax = new Vector2(0.5f, 0f);
            roamHint.pivot = new Vector2(0.5f, 0f);
            roamHint.anchoredPosition = new Vector2(-120f, 24f);
            roamHint.sizeDelta = new Vector2(640f, 44f);
            var hLbl = SylvaTheme.Label(roamHint, font, "WASD 自由漫步  ·  右键拖动环视自然风光  ·  Esc 暂停", 16.5f, SylvaAnimeTheme.SoftGlassText, TextAlignmentOptions.Center);
            SylvaTheme.Stretch(hLbl.rectTransform, 8f);

            controlOnlyRoot.SetActive(false);
        }

        private void BuildTopRightTimerAndInvite(Transform parent)
        {
            var topRightHolder = new GameObject("TopRightTimerAndInvite", typeof(RectTransform));
            topRightHolder.transform.SetParent(parent, false);
            var trRt = topRightHolder.GetComponent<RectTransform>();
            trRt.anchorMin = new Vector2(1f, 1f);
            trRt.anchorMax = new Vector2(1f, 1f);
            trRt.pivot = new Vector2(1f, 1f);
            trRt.anchoredPosition = new Vector2(-28f, -24f);
            trRt.sizeDelta = new Vector2(276f, 124f);
            SylvaTheme.VStack(topRightHolder, 10f, 0, 0);

            // Gentle reference timer glass pill
            RectTransform timerCard = SylvaAnimeTheme.CreateOrnatePanel(trRt, "ReferenceTimerCard", parchment: false);
            SylvaTheme.SetLayout(timerCard, -1, 52f);

            timerLabel = SylvaTheme.Label(timerCard, font, "参考旅程  00:00", 19f, SylvaAnimeTheme.IvoryText, TextAlignmentOptions.Center);
            SylvaTheme.Stretch(timerLabel.rectTransform, 10f);

            // Gentle Post-Test Invite Button (shown when director.IsReadyForPostTestInvite is true)
            var inviteBtn = SylvaAnimeTheme.CreateAnimeButton(
                trRt,
                font,
                "PostTestInviteBtn",
                "◆ 已完成 4 幕 · 进入后测",
                SylvaAnimeTheme.MeadowEmerald,
                SylvaAnimeTheme.IvoryText,
                18f,
                () => onFinishEarly?.Invoke(),
                goldBorder: true);
            SylvaTheme.SetLayout(inviteBtn, -1, 52f);
            postTestInviteBtnObj = inviteBtn.gameObject;
            postTestInviteBtnLabel = inviteBtn.GetComponentInChildren<TextMeshProUGUI>(true);
            postTestInviteBtnObj.SetActive(false);
        }

        private void EnsureEventSystem()
        {
            if (FindFirstObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            if (Application.isPlaying)
            {
                DontDestroyOnLoad(es);
            }
            else
            {
                es.transform.SetParent(transform, false);
            }
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        private void OnDestroy()
        {
            UnbindDirector();
            if (dialoguePanel != null)
            {
                SafeDestroy(dialoguePanel);
                dialoguePanel = null;
            }
            if (journalModal != null)
            {
                SafeDestroy(journalModal);
                journalModal = null;
            }
            if (canvasRootObj != null)
            {
                SafeDestroy(canvasRootObj);
                canvasRootObj = null;
            }
        }
    }
}
