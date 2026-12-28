using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EmoReg
{
    /// <summary>
    /// Full-pipeline AnimeSylva 2D anime UI presenter for all 10 screens and modals in EmoRegUnity.
    /// Preserves 100% of PANAS 20-item scoring, 4x5 pagination, missing-item red/rose blocking highlights,
    /// all AppFlowController callbacks, and 3-CSV Formal/Demo isolation.
    /// Automatically defers in-game HUD to AnimeQuestHudController in Open World mode while preserving
    /// legacy 01-04 scene HUD compatibility.
    /// </summary>
    public sealed class AppUiManager : MonoBehaviour
    {
        public Canvas UiCanvas => canvas;

        private AppFlowController flow;
        private TMP_FontAsset font;
        private Canvas canvas;
        private RectTransform screenRoot;
        private RectTransform modalRoot;
        private RectTransform reflectionLayer;
        private RectTransform pauseLayer;

        // Legacy scene (01-04) HUD references — automatically hidden when OpenWorld AnimeQuestHudController is active
        private GameObject legacyHudGroup;
        private TextMeshProUGUI hudSceneTitle;
        private TextMeshProUGUI hudTimer;
        private TextMeshProUGUI hudObjectiveTitle;
        private TextMeshProUGUI hudObjectiveDetail;
        private TextMeshProUGUI hudContextPrompt;
        private TextMeshProUGUI hudFairyBubble;
        private RectTransform hudProgressFill;
        private GameObject hudFairyBubbleCard;
        private float fairyBubbleHideTime;

        // Survey state
        private int currentPanasPage;
        private readonly HashSet<int> highlightedMissingItems = new HashSet<int>();
        private float surveyStartRealtime;
        private string currentNotice = "";

        // Records interactive chart & session list state
        private EmotionChartMode recordsChartMode = EmotionChartMode.IndividualPrePost;
        private int recordsSelectedIndex = -1;
        private int recordsListPage;
        private bool recordsExplicitSelectionPending;
        private IReadOnlyList<SavedSessionSummary> recordsPreviewOverride;
        private EmotionChartView recordsChartView;
        private List<SavedSessionSummary> activeRecordsSummaries;
        private TextMeshProUGUI recordsInsightLabel;
        private RectTransform recordsListContainer;
        private TextMeshProUGUI recordsPageLabel;
        private Button recordsPrevPageBtn;
        private Button recordsNextPageBtn;
        private readonly Dictionary<EmotionChartMode, Button> recordsTabButtons = new Dictionary<EmotionChartMode, Button>();
        private const int RecordsRowsPerPage = 6;

        public void Initialize(AppFlowController owner, TMP_FontAsset chineseFont)
        {
            flow = owner;
            font = chineseFont;
            if (font == null)
            {
                var reg = Resources.Load<AppConfigRegistry>("EmoReg/AppConfigRegistry");
                if (reg != null) font = reg.chineseFont;
            }

            if (canvas != null)
            {
                return;
            }

            var canvasGo = new GameObject(
                "EmoRegUiCanvas",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            screenRoot = SylvaTheme.Panel(canvas.transform, "ScreenRoot", Color.clear);
            SylvaTheme.Stretch(screenRoot);

            modalRoot = SylvaTheme.Panel(canvas.transform, "ModalRoot", Color.clear);
            SylvaTheme.Stretch(modalRoot);
            var modalCanvas = modalRoot.gameObject.AddComponent<Canvas>();
            modalCanvas.overrideSorting = true;
            modalCanvas.sortingOrder = 40;
            modalRoot.gameObject.AddComponent<GraphicRaycaster>();

            reflectionLayer = SylvaTheme.Panel(modalRoot, "ReflectionModalLayer", Color.clear);
            SylvaTheme.Stretch(reflectionLayer);
            reflectionLayer.gameObject.SetActive(false);

            pauseLayer = SylvaTheme.Panel(modalRoot, "PauseModalLayer", Color.clear);
            SylvaTheme.Stretch(pauseLayer);
            pauseLayer.gameObject.SetActive(false);

            modalRoot.gameObject.SetActive(false);

            EnsureEventSystem();
        }

        /// <summary>
        /// Switches UI canvas to ScreenSpaceCamera so offline 1920x1080 Camera.Render() capture includes crisp 2D UI.
        /// </summary>
        public void AttachToCameraForCapture(Camera cam, float planeDistance = 1.0f)
        {
            if (canvas == null || cam == null) return;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = Mathf.Max(cam.nearClipPlane + 0.06f, Mathf.Min(planeDistance, 0.42f));
            canvas.sortingOrder = 20;
            Canvas.ForceUpdateCanvases();
        }

        public void DetachFromCameraToOverlay()
        {
            if (canvas == null) return;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.worldCamera = null;
            canvas.sortingOrder = 20;
            Canvas.ForceUpdateCanvases();
        }

        /// <summary>
        /// Deterministic helper for QA/capture scripts to preview a specific PANAS page and soft-rose missing highlights.
        /// </summary>
        public void SetPanasPreviewStateForCapture(int pageIndex, int[] missingIndices, string noticeText = "")
        {
            currentPanasPage = Mathf.Clamp(pageIndex, 0, PanasScaleConfig.PageCount - 1);
            highlightedMissingItems.Clear();
            if (missingIndices != null)
            {
                for (int i = 0; i < missingIndices.Length; i++)
                {
                    highlightedMissingItems.Add(missingIndices[i]);
                }
            }
            currentNotice = noticeText ?? "";
        }

        /// <summary>
        /// Deterministic helper for QA/capture scripts to preview the Records screen in a specific chart tab
        /// and optional sample dataset (pass null overrideSummaries to restore live disk reading).
        /// </summary>
        public void SetRecordsPreviewStateForCapture(
            EmotionChartMode mode,
            int selectedIndex = -1,
            IReadOnlyList<SavedSessionSummary> overrideSummaries = null)
        {
            recordsChartMode = mode;
            recordsSelectedIndex = selectedIndex;
            recordsListPage = 0;
            recordsExplicitSelectionPending = selectedIndex >= 0;
            recordsPreviewOverride = overrideSummaries;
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

        private void ClearScreen()
        {
            if (screenRoot != null)
            {
                for (int i = screenRoot.childCount - 1; i >= 0; i--)
                {
                    SafeDestroy(screenRoot.GetChild(i).gameObject);
                }
            }
            legacyHudGroup = null;
            hudSceneTitle = null;
            hudTimer = null;
            hudObjectiveTitle = null;
            hudObjectiveDetail = null;
            hudContextPrompt = null;
            hudFairyBubble = null;
            hudProgressFill = null;
            hudFairyBubbleCard = null;
            recordsChartView = null;
            recordsInsightLabel = null;
            recordsListContainer = null;
            recordsPageLabel = null;
            recordsPrevPageBtn = null;
            recordsNextPageBtn = null;
            recordsTabButtons.Clear();
        }

        /// <summary>
        /// Closes the topmost modal safely: if Pause is open over an active Act IV Reflection Modal,
        /// closes ONLY Pause and restores Reflection so pressing Esc->Esc or Esc->Resume never soft-locks.
        /// </summary>
        public void CloseModal()
        {
            if (modalRoot == null) return;

            if (pauseLayer != null && pauseLayer.childCount > 0)
            {
                ClearLayer(pauseLayer);
                pauseLayer.gameObject.SetActive(false);

                if (reflectionLayer != null && reflectionLayer.childCount > 0)
                {
                    reflectionLayer.gameObject.SetActive(true);
                    modalRoot.gameObject.SetActive(true);
                    return;
                }

                modalRoot.gameObject.SetActive(false);
                return;
            }

            CloseAllModals();
        }

        public void CloseAllModals()
        {
            if (modalRoot == null) return;
            ClearLayer(pauseLayer);
            ClearLayer(reflectionLayer);
            if (pauseLayer != null) pauseLayer.gameObject.SetActive(false);
            if (reflectionLayer != null) reflectionLayer.gameObject.SetActive(false);
            modalRoot.gameObject.SetActive(false);
        }

        private void CloseReflectionLayerOnly()
        {
            ClearLayer(reflectionLayer);
            if (reflectionLayer != null) reflectionLayer.gameObject.SetActive(false);
            bool pauseOpen = pauseLayer != null && pauseLayer.childCount > 0;
            if (modalRoot != null) modalRoot.gameObject.SetActive(pauseOpen);
        }

        private static void ClearLayer(RectTransform layer)
        {
            if (layer == null) return;
            for (int i = layer.childCount - 1; i >= 0; i--)
            {
                SafeDestroy(layer.GetChild(i).gameObject);
            }
        }

        public void RenderState(AppState state, SessionContext session, AppConfigRegistry registry)
        {
            if (canvas == null)
            {
                Initialize(flow, registry != null ? registry.chineseFont : font);
            }

            CloseAllModals();
            ClearScreen();

            switch (state)
            {
                case AppState.MainHub:
                    DrawMainHub();
                    break;
                case AppState.FormalSetup:
                    DrawFormalSetup(session);
                    break;
                case AppState.DemoSetup:
                    DrawDemoSetup(session, registry);
                    break;
                case AppState.Recognition:
                    DrawRecognition(session);
                    break;
                case AppState.PanasPre:
                    DrawPanas(session, registry.panasConfig, true);
                    break;
                case AppState.RouteSelection:
                    DrawRouteSelection(session, registry);
                    break;
                case AppState.RegulationPlay:
                    DrawRegulationHud(session);
                    break;
                case AppState.PanasPost:
                    DrawPanas(session, registry.panasConfig, false);
                    break;
                case AppState.Result:
                    DrawResult(session, registry);
                    break;
                case AppState.Records:
                    DrawRecords();
                    break;
            }

            Canvas.ForceUpdateCanvases();
        }

        public void BeginSurveyTimer()
        {
            currentPanasPage = 0;
            highlightedMissingItems.Clear();
            currentNotice = "";
            surveyStartRealtime = Time.realtimeSinceStartup;
        }

        public void ShowFairyBubble(string message)
        {
            if (legacyHudGroup != null && !legacyHudGroup.activeSelf) return;
            if (hudFairyBubble == null || hudFairyBubbleCard == null) return;
            hudFairyBubble.text = "林间花精灵：「" + message + "」";
            hudFairyBubbleCard.SetActive(true);
            fairyBubbleHideTime = Time.unscaledTime + 7f;
        }

        public void UpdateRegulationHud(RegulationStageController stage)
        {
            if (stage == null) return;

            // Open World mode hands off all in-game HUD cleanly to AnimeQuestHudController (zero duplication!)
            if (stage.IsOpenWorldMode && stage.QuestHud != null)
            {
                if (legacyHudGroup != null && legacyHudGroup.activeSelf)
                {
                    legacyHudGroup.SetActive(false);
                }
                return;
            }

            if (legacyHudGroup != null && !legacyHudGroup.activeSelf)
            {
                legacyHudGroup.SetActive(true);
            }

            if (stage.ActiveKernel == null || hudTimer == null) return;

            int rem = Mathf.Max(0, Mathf.CeilToInt(stage.TargetDurationSeconds - stage.ElapsedSeconds));
            hudTimer.text = $"剩余时间  {rem / 60:00}:{rem % 60:00}";
            hudObjectiveTitle.text = stage.ActiveKernel.ObjectiveTitle;
            hudObjectiveDetail.text = stage.ActiveKernel.ObjectiveDetail;
            hudContextPrompt.text = stage.ActiveKernel.ContextPrompt;

            if (hudProgressFill != null)
            {
                hudProgressFill.anchorMax = new Vector2(Mathf.Clamp01(stage.ActiveKernel.Progress), 1f);
            }

            if (hudFairyBubbleCard != null && hudFairyBubbleCard.activeSelf && Time.unscaledTime > fairyBubbleHideTime)
            {
                hudFairyBubbleCard.SetActive(false);
            }
        }

        // ---------------------------------------------------------------- Modals

        public void ShowReflectionModal(string prompt, string[] choices, Action<int> onPick)
        {
            if (reflectionLayer == null) return;
            ClearLayer(reflectionLayer);
            modalRoot.gameObject.SetActive(true);
            bool pauseOpen = pauseLayer != null && pauseLayer.childCount > 0;
            reflectionLayer.gameObject.SetActive(!pauseOpen);

            var veil = SylvaTheme.Panel(reflectionLayer, "ReflectionVeil", new Color(0.05f, 0.11f, 0.10f, 0.62f));
            SylvaTheme.Stretch(veil);
            veil.GetComponent<Image>().raycastTarget = true;

            string[] options = (choices != null && choices.Length > 0)
                ? choices
                : new[] { "记住此刻这份柔和的感受", "允许自己一步一步慢慢来" };

            float cardHeight = options.Length > 2 ? 490f : 440f;
            RectTransform card = CreateParchmentCard(veil, "ReflectionCard", 1020f, cardHeight);
            SylvaTheme.VStack(card.gameObject, 18f, 54, 38);

            // Header with cute fairy celebrate badge
            var headerRow = SylvaTheme.Panel(card, "ReflectionHeader", Color.clear);
            SylvaTheme.HStack(headerRow.gameObject, 16f);
            SylvaTheme.SetLayout(headerRow, -1, 88);

            var portraitSlot = CreatePortraitBadge(headerRow, FairyMood.Celebrate, 84f);
            SylvaTheme.SetLayout(portraitSlot, 84f, 84f);

            var titleCol = SylvaTheme.Panel(headerRow, "ReflectionTitleCol", Color.clear);
            SylvaTheme.VStack(titleCol.gameObject, 4f, 0, 8);
            SylvaTheme.SetLayout(titleCol, -1, 84f, 1f);
            SylvaTheme.SetLayout(SylvaTheme.Label(titleCol, font, "◆  花精灵旅途手记 · 温暖锚点", 20f, WarmGoldInk, TextAlignmentOptions.MidlineLeft), -1, 28);
            SylvaTheme.SetLayout(SylvaTheme.Label(titleCol, font, prompt, 30f, SylvaAnimeTheme.Ink, TextAlignmentOptions.MidlineLeft), -1, 46);

            CreateGoldDivider(card);

            var choicesContainer = SylvaTheme.Panel(card, "ChoicesContainer", Color.clear);
            if (options.Length <= 2)
            {
                SylvaTheme.HStack(choicesContainer.gameObject, 22f);
                SylvaTheme.SetLayout(choicesContainer, -1, 96);
            }
            else
            {
                SylvaTheme.VStack(choicesContainer.gameObject, 12f, 0, 0);
                SylvaTheme.SetLayout(choicesContainer, -1, options.Length * 68f + (options.Length - 1) * 12f);
            }

            for (int i = 0; i < options.Length; i++)
            {
                int idx = i;
                Color btnCol = i % 2 == 0 ? SylvaAnimeTheme.MeadowEmerald : WarmBrassAccent;
                var btn = SylvaAnimeTheme.CreateAnimeButton(
                    choicesContainer,
                    font,
                    "Choice_" + i,
                    options[i],
                    btnCol,
                    IvoryText,
                    22f,
                    () =>
                    {
                        CloseReflectionLayerOnly();
                        onPick?.Invoke(idx);
                    },
                    goldBorder: true);
                SylvaTheme.SetLayout(btn, -1, options.Length <= 2 ? 86f : 62f, options.Length <= 2 ? 1f : -1f);
            }

            SylvaTheme.SetLayout(
                SylvaTheme.Label(card, font, "没有标准答案，请跟随此刻最贴近内心的感觉轻点选择。", 18f, SylvaAnimeTheme.MutedInk, TextAlignmentOptions.Center),
                -1,
                28);
        }

        public void ShowPauseModal(bool isFormal, Action onResume, Action onFinishEarly, Action onExitToMenu)
        {
            if (pauseLayer == null) return;
            ClearLayer(pauseLayer);
            // Temporarily hide active Reflection layer without destroying it so Resume restores it cleanly!
            if (reflectionLayer != null)
            {
                reflectionLayer.gameObject.SetActive(false);
            }
            pauseLayer.gameObject.SetActive(true);
            modalRoot.gameObject.SetActive(true);

            var veil = SylvaTheme.Panel(pauseLayer, "PauseVeil", new Color(0.05f, 0.11f, 0.10f, 0.64f));
            SylvaTheme.Stretch(veil);
            veil.GetComponent<Image>().raycastTarget = true;

            RectTransform card = CreateParchmentCard(veil, "PauseCard", 920f, 430f);
            SylvaTheme.VStack(card.gameObject, 18f, 48, 38);

            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, "◆  体验暂停", 20f, WarmGoldInk, TextAlignmentOptions.Center), -1, 28);
            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, "已暂停当前情绪调节旅程", 36f, SylvaAnimeTheme.Ink, TextAlignmentOptions.Center), -1, 52);
            CreateGoldDivider(card);

            string tip = isFormal
                ? "正式研究模式提示：直接返回主菜单将丢弃本次未完成记录，不会写入正式实验 CSV。"
                : "答辩演示模式提示：你可以继续体验，或直接结束本阶段进入后测展示完整闭环。";
            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, tip, 22f, SylvaAnimeTheme.MutedInk, TextAlignmentOptions.Center), -1, 68);

            var row = SylvaTheme.Panel(card, "PauseActions", Color.clear);
            SylvaTheme.HStack(row.gameObject, 18f);
            SylvaTheme.SetLayout(row, -1, 68);

            SylvaTheme.SetLayout(SylvaAnimeTheme.CreateAnimeButton(row, font, "Resume", "继续体验", SylvaAnimeTheme.MeadowEmerald, IvoryText, 23f, () =>
            {
                CloseModal(); // Closes pauseLayer only and restores reflectionLayer if active
                onResume?.Invoke();
            }), -1, 64, 1f);

            if (onFinishEarly != null)
            {
                SylvaTheme.SetLayout(SylvaAnimeTheme.CreateAnimeButton(row, font, "FinishNow", "提前进入后测", WarmBrassAccent, IvoryText, 23f, () =>
                {
                    CloseAllModals();
                    onFinishEarly?.Invoke();
                }), -1, 64, 1f);
            }

            SylvaTheme.SetLayout(SylvaAnimeTheme.CreateAnimeButton(row, font, "ExitMenu", "返回主菜单", MutedSlateBtn, IvoryText, 23f, () =>
            {
                CloseAllModals();
                onExitToMenu?.Invoke();
            }), -1, 64, 1f);
        }

        // ---------------------------------------------------------------- Screen 1: MainHub

        private void DrawMainHub()
        {
            var veil = SylvaTheme.Panel(screenRoot, "HubVeil", new Color(0.045f, 0.105f, 0.095f, 0.36f));
            SylvaTheme.Stretch(veil);

            RectTransform card = CreateParchmentCard(screenRoot, "MainHubCard", 1260f, 740f);
            SylvaTheme.VStack(card.gameObject, 18f, 56, 42);

            // Hero Header: Left 2D Anime Flower Fairy portrait + Right ornate title emblem
            var heroRow = SylvaTheme.Panel(card, "HubHeroRow", Color.clear);
            SylvaTheme.HStack(heroRow.gameObject, 28f, 12, 0);
            SylvaTheme.SetLayout(heroRow, -1, 184);

            var fairyPortrait = CreatePortraitBadge(heroRow, FairyMood.Smile, 176f);
            SylvaTheme.SetLayout(fairyPortrait, 176f, 176f);

            var titleCol = SylvaTheme.Panel(heroRow, "HubTitleCol", Color.clear);
            SylvaTheme.VStack(titleCol.gameObject, 8f, 0, 12);
            SylvaTheme.SetLayout(titleCol, -1, 176f, 1f);

            // Gold ribbon eyebrow
            var badgePill = SylvaTheme.Panel(titleCol, "VersionPill", new Color(SylvaAnimeTheme.DeepGlass.r, SylvaAnimeTheme.DeepGlass.g, SylvaAnimeTheme.DeepGlass.b, 0.90f));
            SylvaTheme.SetLayout(badgePill, -1, 34);
            var badgeLbl = SylvaTheme.Label(badgePill, font, "◆  EMO-REG UNITY  ·  本科毕业设计原型系统 v3.0 · 开放世界四幕主线版", 17.5f, SylvaAnimeTheme.CelestialGold, TextAlignmentOptions.MidlineLeft);
            SylvaTheme.Stretch(badgeLbl.rectTransform, 14f);

            SylvaTheme.SetLayout(SylvaTheme.Label(titleCol, font, "情绪交互调控虚拟场景系统", 50f, SylvaAnimeTheme.Ink, TextAlignmentOptions.MidlineLeft), -1, 68);
            SylvaTheme.SetLayout(SylvaTheme.Label(titleCol, font, "高兴 / 悲伤两类情绪 × 四幕情感主线 × 具身微游玩 × PANAS 20 题前后测 × 林间花精灵陪伴", 18.5f, SylvaAnimeTheme.MutedInk, TextAlignmentOptions.MidlineLeft), -1, 42);

            CreateGoldDivider(card);

            // Three Mode Cards
            var modesRow = SylvaTheme.Panel(card, "ModesRow", Color.clear);
            SylvaTheme.HStack(modesRow.gameObject, 24f);
            SylvaTheme.SetLayout(modesRow, -1, 290);

            BuildHubModeCard(
                modesRow,
                RegulationPathId.Happy_Maintain,
                "正式研究体验",
                "知情同意与匿名编号 · 预设/模拟识别\nPANAS 20 题前后测 · 完整三表 CSV 留存",
                "进入正式研究",
                SylvaAnimeTheme.MeadowEmerald,
                () => flow.StartFormalSetup());

            BuildHubModeCard(
                modesRow,
                RegulationPathId.Sad_ToPositive,
                "答辩快捷演示",
                "直选任意情绪、识别方式与四条主线路径\n精简节奏 · 绝不污染正式实验数据",
                "进入快捷演示",
                WarmBrassAccent,
                () => flow.StartDemoSetup());

            BuildHubModeCard(
                modesRow,
                RegulationPathId.Happy_CalmDown,
                "实验记录与导出",
                "查看本地正式会话总数与 PA/NA 变化\n一键打开三表 CSV 所在文件夹",
                "查看实验记录",
                SylvaAnimeTheme.Ink,
                () => flow.OpenRecords());

            // Ethics banner
            var ethicsBar = SylvaTheme.Panel(card, "EthicsBar", SylvaAnimeTheme.ParchmentInset);
            SylvaTheme.SetLayout(ethicsBar, -1, 48);
            var ethicsLbl = SylvaTheme.Label(
                ethicsBar,
                font,
                "◆ 伦理与研究边界声明：本系统用于情绪觉察与交互调节场景研究，不收集姓名或学号，不构成医学诊断或专业心理治疗建议。",
                18f,
                SylvaAnimeTheme.MutedInk,
                TextAlignmentOptions.Center);
            SylvaTheme.Stretch(ethicsLbl.rectTransform, 8f);

            if (!Application.isEditor)
            {
                var quitRow = SylvaTheme.Panel(card, "QuitRow", Color.clear);
                SylvaTheme.HStack(quitRow.gameObject, 12f, 420, 0);
                SylvaTheme.SetLayout(quitRow, -1, 48);
                SylvaTheme.SetLayout(SylvaAnimeTheme.CreateAnimeButton(quitRow, font, "Quit", "退出程序", MutedSlateBtn, IvoryText, 21f, Application.Quit), -1, 46, 1f);
            }
        }

        private void BuildHubModeCard(
            Transform parent,
            RegulationPathId emblemPath,
            string title,
            string desc,
            string btnText,
            Color accent,
            Action action)
        {
            var box = SylvaTheme.Panel(parent, title + "_Card", SylvaAnimeTheme.ParchmentInset);
            var outline = box.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(SylvaAnimeTheme.CelestialGold.r, SylvaAnimeTheme.CelestialGold.g, SylvaAnimeTheme.CelestialGold.b, 0.72f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            SylvaTheme.VStack(box.gameObject, 12f, 24, 22);
            SylvaTheme.SetLayout(box, -1, 284, 1f);

            // Top emblem row
            var iconRow = SylvaTheme.Panel(box, "IconRow", Color.clear);
            SylvaTheme.HStack(iconRow.gameObject, 0f, 130, 0);
            SylvaTheme.SetLayout(iconRow, -1, 56);
            var seal = CreateSealBadge(iconRow, emblemPath, 54f);
            SylvaTheme.SetLayout(seal, 54f, 54f);

            SylvaTheme.SetLayout(SylvaTheme.Label(box, font, title, 28f, SylvaAnimeTheme.Ink, TextAlignmentOptions.Center), -1, 40);
            SylvaTheme.SetLayout(SylvaTheme.Label(box, font, desc, 16.5f, SylvaAnimeTheme.MutedInk, TextAlignmentOptions.Center), -1, 78);
            SylvaTheme.SetLayout(SylvaAnimeTheme.CreateAnimeButton(box, font, title + "_Btn", btnText, accent, IvoryText, 22f, action), -1, 54);
        }

        // ---------------------------------------------------------------- Screen 2: FormalSetup

        private void DrawFormalSetup(SessionContext session)
        {
            var veil = SylvaTheme.Panel(screenRoot, "FormalVeil", new Color(0.045f, 0.105f, 0.095f, 0.36f));
            SylvaTheme.Stretch(veil);

            RectTransform card = CreateParchmentCard(screenRoot, "FormalSetupCard", 1160f, 790f);
            SylvaTheme.VStack(card.gameObject, 15f, 54, 38);

            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, "◆  正式研究体验 · 实验准备", 19f, WarmGoldInk), -1, 26);
            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, "实验参数配置与知情同意", 38f, SylvaAnimeTheme.Ink), -1, 52);
            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, "仅使用匿名编号记录本次会话（sessions / panas_items / events 三表本地留存，不收集姓名或学号）。", 20f, SylvaAnimeTheme.MutedInk), -1, 34);

            CreateGoldDivider(card);

            // Participant ID input
            var idRow = SylvaTheme.Panel(card, "IdRow", Color.clear);
            SylvaTheme.HStack(idRow.gameObject, 16f);
            SylvaTheme.SetLayout(idRow, -1, 58);
            SylvaTheme.SetLayout(SylvaTheme.Label(idRow, font, "匿名被试编号：", 23f, SylvaAnimeTheme.Ink), 220f, 54);

            var inputBg = SylvaTheme.Panel(idRow, "ParticipantInput", new Color(0.99f, 0.985f, 0.955f, 1f));
            inputBg.GetComponent<Image>().raycastTarget = true;
            var inOutline = inputBg.gameObject.AddComponent<Outline>();
            inOutline.effectColor = SylvaAnimeTheme.CelestialGold;
            inOutline.effectDistance = new Vector2(1.5f, -1.5f);
            SylvaTheme.SetLayout(inputBg, -1, 54, 1f);

            var inputField = inputBg.gameObject.AddComponent<TMP_InputField>();
            var textArea = SylvaTheme.Panel(inputBg, "TextArea", Color.clear);
            SylvaTheme.Stretch(textArea, 12f);
            var valText = SylvaTheme.Label(textArea, font, session.participantId, 24f, SylvaAnimeTheme.Ink);
            SylvaTheme.Stretch(valText.rectTransform);
            var phText = SylvaTheme.Label(textArea, font, "例如 P001（由主试分配）", 21f, SylvaAnimeTheme.MutedInk);
            SylvaTheme.Stretch(phText.rectTransform);
            inputField.textViewport = textArea;
            inputField.textComponent = valText;
            inputField.placeholder = phText;
            inputField.text = session.participantId;
            inputField.onValueChanged.AddListener(v => session.participantId = v);

            // Study Group
            var grpRow = SylvaTheme.Panel(card, "GroupRow", Color.clear);
            SylvaTheme.HStack(grpRow.gameObject, 16f);
            SylvaTheme.SetLayout(grpRow, -1, 58);
            SylvaTheme.SetLayout(SylvaTheme.Label(grpRow, font, "实验分组：", 23f, SylvaAnimeTheme.Ink), 220f, 54);
            SylvaTheme.SetLayout(SylvaAnimeTheme.CreateAnimeButton(grpRow, font, "ExpBtn", "实验组（四路径四幕引导）",
                session.studyGroup == StudyGroup.Experimental ? SylvaAnimeTheme.MeadowEmerald : InactiveOptionBg,
                session.studyGroup == StudyGroup.Experimental ? IvoryText : SylvaAnimeTheme.Ink, 21f,
                () => { session.studyGroup = StudyGroup.Experimental; flow.RefreshCurrentView(); }), -1, 54, 1f);
            SylvaTheme.SetLayout(SylvaAnimeTheme.CreateAnimeButton(grpRow, font, "CtrlBtn", "对照组（纯粹自由探索）",
                session.studyGroup == StudyGroup.Control ? WarmBrassAccent : InactiveOptionBg,
                session.studyGroup == StudyGroup.Control ? IvoryText : SylvaAnimeTheme.Ink, 21f,
                () => { session.studyGroup = StudyGroup.Control; flow.RefreshCurrentView(); }), -1, 54, 1f);

            // Recognition Mode
            var recRow = SylvaTheme.Panel(card, "RecRow", Color.clear);
            SylvaTheme.HStack(recRow.gameObject, 14f);
            SylvaTheme.SetLayout(recRow, -1, 58);
            SylvaTheme.SetLayout(SylvaTheme.Label(recRow, font, "情绪判定方式：", 23f, SylvaAnimeTheme.Ink), 220f, 54);
            SylvaTheme.SetLayout(SylvaAnimeTheme.CreateAnimeButton(recRow, font, "RecPreset", "预设输入",
                session.recognitionMode == RecognitionMode.Preset ? SylvaAnimeTheme.MeadowEmerald : InactiveOptionBg,
                session.recognitionMode == RecognitionMode.Preset ? IvoryText : SylvaAnimeTheme.Ink, 21f,
                () => { session.recognitionMode = RecognitionMode.Preset; flow.RefreshCurrentView(); }), -1, 54, 1f);
            SylvaTheme.SetLayout(SylvaAnimeTheme.CreateAnimeButton(recRow, font, "RecSim", "模拟识别（按编号复现）",
                session.recognitionMode == RecognitionMode.Simulated ? WarmBrassAccent : InactiveOptionBg,
                session.recognitionMode == RecognitionMode.Simulated ? IvoryText : SylvaAnimeTheme.Ink, 20f,
                () => { session.recognitionMode = RecognitionMode.Simulated; flow.RefreshCurrentView(); }), -1, 54, 1f);
            SylvaTheme.SetLayout(SylvaAnimeTheme.CreateAnimeButton(recRow, font, "RecFace", "人脸接口（预留）",
                session.recognitionMode == RecognitionMode.WebcamFace ? SylvaAnimeTheme.Ink : InactiveOptionBg,
                session.recognitionMode == RecognitionMode.WebcamFace ? IvoryText : SylvaAnimeTheme.Ink, 20f,
                () => { session.recognitionMode = RecognitionMode.WebcamFace; flow.RefreshCurrentView(); }), -1, 54, 1f);

            // Consent toggle card
            string consentCaption = (session.consentAccepted ? "◆ [已勾选同意]  " : "○ [点击勾选同意]  ") +
                                    "我已知晓本次研究目的、匿名本地记录方式及随时退出权利，且理解本系统不提供医疗诊断。";
            SylvaTheme.SetLayout(SylvaAnimeTheme.CreateAnimeButton(card, font, "ConsentBtn", consentCaption,
                session.consentAccepted ? SylvaAnimeTheme.MeadowEmerald : SylvaAnimeTheme.ParchmentInset,
                session.consentAccepted ? IvoryText : SylvaAnimeTheme.Ink, 20.5f,
                () => { session.consentAccepted = !session.consentAccepted; currentNotice = ""; flow.RefreshCurrentView(); }), -1, 74);

            if (!string.IsNullOrEmpty(currentNotice))
            {
                var alertBox = SylvaTheme.Panel(card, "NoticeBox", SylvaAnimeTheme.SoftRoseBg);
                SylvaTheme.SetLayout(alertBox, -1, 42);
                var alertLbl = SylvaTheme.Label(alertBox, font, currentNotice, 20f, SylvaAnimeTheme.SoftRoseText, TextAlignmentOptions.Center);
                SylvaTheme.Stretch(alertLbl.rectTransform, 6f);
            }

            var footer = SylvaTheme.Panel(card, "Footer", Color.clear);
            SylvaTheme.HStack(footer.gameObject, 20f);
            SylvaTheme.SetLayout(footer, -1, 66);
            SylvaTheme.SetLayout(SylvaAnimeTheme.CreateAnimeButton(footer, font, "BackHub", "返回主菜单", MutedSlateBtn, IvoryText, 23f, () => flow.ReturnToMainHub()), -1, 62, 0.65f);
            SylvaTheme.SetLayout(SylvaAnimeTheme.CreateAnimeButton(footer, font, "NextRec", "下一步 · 情绪判定", WarmBrassAccent, IvoryText, 24f, () =>
            {
                if (string.IsNullOrWhiteSpace(session.participantId) || !session.consentAccepted)
                {
                    currentNotice = "请填写匿名被试编号并勾选知情同意后再继续。";
                    flow.RefreshCurrentView();
                    return;
                }
                currentNotice = "";
                flow.EnterRecognitionStep();
            }), -1, 62, 1.35f);
        }

        // ---------------------------------------------------------------- Screen 3: DemoSetup

        private void DrawDemoSetup(SessionContext session, AppConfigRegistry registry)
        {
            var veil = SylvaTheme.Panel(screenRoot, "DemoVeil", new Color(0.045f, 0.105f, 0.095f, 0.36f));
            SylvaTheme.Stretch(veil);

            RectTransform card = CreateParchmentCard(screenRoot, "DemoSetupCard", 1180f, 850f);
            SylvaTheme.VStack(card.gameObject, 13f, 52, 32);

            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, "◆  答辩快捷演示模式 · 严格隔离正式数据", 19f, WarmGoldInk), -1, 26);
            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, "快速体验四幕主线与完整情绪调节闭环", 36f, SylvaAnimeTheme.Ink), -1, 50);
            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, "可自由选择模拟识别或直接进入四条调节路径之一，答辩模式支持随时进入后测，绝不写入正式实验 CSV。", 20f, SylvaAnimeTheme.MutedInk), -1, 36);

            CreateGoldDivider(card);

            var recRow = SylvaTheme.Panel(card, "DemoRecRow", Color.clear);
            SylvaTheme.HStack(recRow.gameObject, 16f);
            SylvaTheme.SetLayout(recRow, -1, 56);
            SylvaTheme.SetLayout(SylvaTheme.Label(recRow, font, "演示识别方式：", 22f, SylvaAnimeTheme.Ink), 210f, 52);
            SylvaTheme.SetLayout(SylvaAnimeTheme.CreateAnimeButton(recRow, font, "DemoPreset", "预设输入",
                session.recognitionMode == RecognitionMode.Preset ? SylvaAnimeTheme.MeadowEmerald : InactiveOptionBg,
                session.recognitionMode == RecognitionMode.Preset ? IvoryText : SylvaAnimeTheme.Ink, 21f,
                () => { session.recognitionMode = RecognitionMode.Preset; flow.RefreshCurrentView(); }), -1, 52, 1f);
            SylvaTheme.SetLayout(SylvaAnimeTheme.CreateAnimeButton(recRow, font, "DemoSim", "模拟识别动效",
                session.recognitionMode == RecognitionMode.Simulated ? WarmBrassAccent : InactiveOptionBg,
                session.recognitionMode == RecognitionMode.Simulated ? IvoryText : SylvaAnimeTheme.Ink, 21f,
                () => { session.recognitionMode = RecognitionMode.Simulated; flow.RefreshCurrentView(); }), -1, 52, 1f);

            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, "直达任意开放世界四幕主线（或点击下方按钮走完整闭环）：", 21f, SylvaAnimeTheme.Ink), -1, 32);

            var grid = SylvaTheme.Panel(card, "QuickPathRow", Color.clear);
            SylvaTheme.HStack(grid.gameObject, 16f);
            SylvaTheme.SetLayout(grid, -1, 240);

            RegulationPathId[] quickIds =
            {
                RegulationPathId.Happy_Maintain,
                RegulationPathId.Happy_CalmDown,
                RegulationPathId.Sad_ToCalm,
                RegulationPathId.Sad_ToPositive
            };

            for (int i = 0; i < quickIds.Length; i++)
            {
                RegulationRouteConfig route = registry != null ? registry.GetRoute(quickIds[i]) : null;
                if (route == null) continue;
                RegulationRouteConfig captured = route;

                var qBox = SylvaTheme.Panel(grid, "QuickCard_" + route.pathId, SylvaAnimeTheme.ParchmentInset);
                var qOut = qBox.gameObject.AddComponent<Outline>();
                qOut.effectColor = new Color(SylvaAnimeTheme.CelestialGold.r, SylvaAnimeTheme.CelestialGold.g, SylvaAnimeTheme.CelestialGold.b, 0.72f);
                qOut.effectDistance = new Vector2(1.5f, -1.5f);
                SylvaTheme.VStack(qBox.gameObject, 8f, 16, 16);
                SylvaTheme.SetLayout(qBox, -1, 232, 1f);

                var sealWrap = SylvaTheme.Panel(qBox, "SealWrap", Color.clear);
                SylvaTheme.HStack(sealWrap.gameObject, 0f, 84, 0);
                SylvaTheme.SetLayout(sealWrap, -1, 52);
                SylvaTheme.SetLayout(CreateSealBadge(sealWrap, route.pathId, 50f), 50f, 50f);

                SylvaTheme.SetLayout(SylvaTheme.Label(qBox, font, route.displayName, 24f, SylvaAnimeTheme.Ink, TextAlignmentOptions.Center), -1, 34);
                SylvaTheme.SetLayout(SylvaTheme.Label(qBox, font, $"{EmoRegLabels.EmotionZh(route.primaryEmotion)} → {route.regulationGoalLabel}", 17.5f, WarmGoldInk, TextAlignmentOptions.Center), -1, 32);

                SylvaTheme.SetLayout(SylvaAnimeTheme.CreateAnimeButton(
                    qBox, font, "Quick_" + route.pathId, "立即进入", route.accentColor, IvoryText, 20f,
                    () => flow.StartDirectDemoScene(captured)), -1, 48);
            }

            // Control group direct-launch bar for instant 3-minute defense comparison
            var ctrlBar = SylvaTheme.Panel(card, "DemoControlRow", SylvaAnimeTheme.ParchmentInset);
            var ctrlOut = ctrlBar.gameObject.AddComponent<Outline>();
            ctrlOut.effectColor = new Color(SylvaAnimeTheme.CelestialGold.r, SylvaAnimeTheme.CelestialGold.g, SylvaAnimeTheme.CelestialGold.b, 0.72f);
            ctrlOut.effectDistance = new Vector2(1.4f, -1.4f);
            SylvaTheme.HStack(ctrlBar.gameObject, 18f, 22, 10);
            SylvaTheme.SetLayout(ctrlBar, -1, 68);
            SylvaTheme.SetLayout(SylvaTheme.Label(ctrlBar, font, "◆  自由探索对照组（Control）：纯净零引导同景漫游 · 答辩现场与实验组直观对比", 19.5f, SylvaAnimeTheme.Ink), -1, 48, 1.8f);
            SylvaTheme.SetLayout(SylvaAnimeTheme.CreateAnimeButton(
                ctrlBar, font, "Quick_Control_FreeRoam", "一键直达对照组", MutedSlateBtn, IvoryText, 19.5f,
                () => flow.StartDirectDemoControlScene()), 240f, 46);

            var footer = SylvaTheme.Panel(card, "DemoFooter", Color.clear);
            SylvaTheme.HStack(footer.gameObject, 20f);
            SylvaTheme.SetLayout(footer, -1, 64);
            SylvaTheme.SetLayout(SylvaAnimeTheme.CreateAnimeButton(footer, font, "DemoBack", "返回主菜单", MutedSlateBtn, IvoryText, 22f, () => flow.ReturnToMainHub()), -1, 60, 0.65f);
            SylvaTheme.SetLayout(SylvaAnimeTheme.CreateAnimeButton(footer, font, "DemoFullFlow", "按完整闭环演示（识别 → 前测 → 场景 → 后测）", SylvaAnimeTheme.MeadowEmerald, IvoryText, 22f, () => flow.EnterRecognitionStep()), -1, 60, 1.45f);
        }

        // ---------------------------------------------------------------- Screen 4: Recognition

        private void DrawRecognition(SessionContext session)
        {
            var veil = SylvaTheme.Panel(screenRoot, "RecVeil", new Color(0.045f, 0.105f, 0.095f, 0.36f));
            SylvaTheme.Stretch(veil);

            RectTransform card = CreateParchmentCard(screenRoot, "RecognitionCard", 1160f, 760f);
            SylvaTheme.VStack(card.gameObject, 16f, 52, 38);

            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, "◆  步骤 1 / 4  ·  情绪状态输入与识别模块（IEmotionRecognizer）", 19.5f, WarmGoldInk), -1, 28);
            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, "此刻的心情是怎样的呢？", 38f, SylvaAnimeTheme.Ink), -1, 52);

            CreateGoldDivider(card);

            // Split body: Left 2D Anime Flower Fairy迎宾 portrait + Right recognition interaction
            var bodyRow = SylvaTheme.Panel(card, "RecBodyRow", Color.clear);
            SylvaTheme.HStack(bodyRow.gameObject, 30f);
            SylvaTheme.SetLayout(bodyRow, -1, 440);

            bool hasResult = !string.IsNullOrEmpty(session.recognitionResult.providerId);
            FairyMood displayMood = hasResult
                ? (session.recognitionResult.emotion == EmotionCategory.Sad ? FairyMood.Empathy : FairyMood.Celebrate)
                : (session.manualEmotionHint == EmotionCategory.Sad ? FairyMood.Empathy : FairyMood.Smile);

            var leftCol = SylvaTheme.Panel(bodyRow, "FairyWelcomeCol", SylvaAnimeTheme.ParchmentInset);
            var leftOut = leftCol.gameObject.AddComponent<Outline>();
            leftOut.effectColor = new Color(SylvaAnimeTheme.CelestialGold.r, SylvaAnimeTheme.CelestialGold.g, SylvaAnimeTheme.CelestialGold.b, 0.68f);
            leftOut.effectDistance = new Vector2(1.5f, -1.5f);
            SylvaTheme.VStack(leftCol.gameObject, 12f, 18, 22);
            SylvaTheme.SetLayout(leftCol, 340f, 430f);

            var fairyWrap = SylvaTheme.Panel(leftCol, "FairyPortraitWrap", Color.clear);
            SylvaTheme.HStack(fairyWrap.gameObject, 0f, 42, 0);
            SylvaTheme.SetLayout(fairyWrap, -1, 228);
            SylvaTheme.SetLayout(CreatePortraitBadge(fairyWrap, displayMood, 218f), 218f, 218f);

            var welcomeSpeaker = SylvaTheme.Label(leftCol, font, "林间花精灵 · 晨曦引路者", 17f, WarmGoldInk, TextAlignmentOptions.Center);
            welcomeSpeaker.textWrappingMode = TextWrappingModes.NoWrap;
            SylvaTheme.SetLayout(welcomeSpeaker, -1, 30);
            string welcomeQuote = hasResult
                ? (session.recognitionResult.emotion == EmotionCategory.Sad
                    ? "「感受到你此刻有些低落，没关系，我会一直在林间陪着你慢慢走。」"
                    : "「感受到明朗的暖意啦！我们一起去林间留住或轻缓安放这份心情吧。」")
                : "「无论此刻是轻松愉悦，还是有些沉重疲惫，都可以如实告诉我哦。」";
            SylvaTheme.SetLayout(SylvaTheme.Label(leftCol, font, welcomeQuote, 18.5f, SylvaAnimeTheme.MutedInk, TextAlignmentOptions.Center), -1, 110);

            // Right column
            var rightCol = SylvaTheme.Panel(bodyRow, "RecActionCol", Color.clear);
            SylvaTheme.VStack(rightCol.gameObject, 16f, 4, 4);
            SylvaTheme.SetLayout(rightCol, -1, 430f, 1f);

            SylvaTheme.SetLayout(SylvaTheme.Label(rightCol, font, "当前识别模式：" + EmoRegLabels.RecognitionModeZh(session.recognitionMode), 21f, WarmGoldInk), -1, 32);

            if (session.recognitionMode == RecognitionMode.Preset)
            {
                SylvaTheme.SetLayout(SylvaTheme.Label(rightCol, font, "请选择当前核心情绪状态，系统将在 PANAS 前测后自动匹配对应的两条调节路径：", 20.5f, SylvaAnimeTheme.MutedInk), -1, 50);
                var row = SylvaTheme.Panel(rightCol, "EmotionRow", Color.clear);
                SylvaTheme.HStack(row.gameObject, 20f);
                SylvaTheme.SetLayout(row, -1, 134);

                SylvaTheme.SetLayout(SylvaAnimeTheme.CreateAnimeButton(row, font, "PickHappy", "高兴（Happy）\n匹配：维持积极 / 逐步平复",
                    session.manualEmotionHint == EmotionCategory.Happy ? WarmBrassAccent : InactiveOptionBg,
                    session.manualEmotionHint == EmotionCategory.Happy ? IvoryText : SylvaAnimeTheme.Ink, 23f,
                    () => { session.manualEmotionHint = EmotionCategory.Happy; flow.RunRecognitionNow(); }), -1, 126, 1f);

                SylvaTheme.SetLayout(SylvaAnimeTheme.CreateAnimeButton(row, font, "PickSad", "悲伤（Sad）\n匹配：回归平静 / 转向积极",
                    session.manualEmotionHint == EmotionCategory.Sad ? SylvaAnimeTheme.MeadowEmerald : InactiveOptionBg,
                    session.manualEmotionHint == EmotionCategory.Sad ? IvoryText : SylvaAnimeTheme.Ink, 23f,
                    () => { session.manualEmotionHint = EmotionCategory.Sad; flow.RunRecognitionNow(); }), -1, 126, 1f);
            }
            else if (session.recognitionMode == RecognitionMode.Simulated)
            {
                SylvaTheme.SetLayout(SylvaTheme.Label(rightCol, font,
                    $"点击下方按钮运行模拟情绪判定（基于匿名编号「{session.participantId}」确定性生成，可复现演示，非真实人脸识别）：",
                    20.5f, SylvaAnimeTheme.MutedInk), -1, 62);
                SylvaTheme.SetLayout(SylvaAnimeTheme.CreateAnimeButton(rightCol, font, "RunSimBtn", "◆  运行模拟情绪识别", WarmBrassAccent, IvoryText, 24f,
                    () => flow.RunRecognitionNow()), -1, 76);
            }
            else
            {
                SylvaTheme.SetLayout(SylvaTheme.Label(rightCol, font,
                    "当前为预留的 WebcamFaceRecognizerStub 扩展接口。尚未接入实时摄像头权重模型，点击下方将展示安全回退契约并继续流程。",
                    20f, SylvaAnimeTheme.SoftRoseText), -1, 72);
                SylvaTheme.SetLayout(SylvaAnimeTheme.CreateAnimeButton(rightCol, font, "RunStubBtn", "测试接口桩并安全回退", SylvaAnimeTheme.Ink, IvoryText, 22f,
                    () => flow.RunRecognitionNow()), -1, 68);
            }

            if (hasResult)
            {
                var box = SylvaAnimeTheme.CreateOrnatePanel(rightCol, "RecResultBox", parchment: false);
                SylvaTheme.VStack(box.gameObject, 8f, 24, 18);
                SylvaTheme.SetLayout(box, -1, 148);

                string summary = $"◆ 判定结果：{session.recognitionResult.EmotionDisplayName}（置信度 {session.recognitionResult.confidence:P0} · Provider: {session.recognitionResult.providerId}）";
                SylvaTheme.SetLayout(SylvaTheme.Label(box, font, summary, 19.5f, SylvaAnimeTheme.CelestialGold), -1, 36);
                SylvaTheme.SetLayout(SylvaTheme.Label(box, font, session.recognitionResult.diagnosticNote, 18.5f, IvoryText), -1, 56);
            }

            var footer = SylvaTheme.Panel(card, "RecFooter", Color.clear);
            SylvaTheme.HStack(footer.gameObject, 20f);
            SylvaTheme.SetLayout(footer, -1, 64);
            SylvaTheme.SetLayout(SylvaAnimeTheme.CreateAnimeButton(footer, font, "RecBack", "返回主菜单", MutedSlateBtn, IvoryText, 22f, () => flow.ReturnToMainHub()), -1, 60, 0.65f);
            var nextBtn = SylvaAnimeTheme.CreateAnimeButton(footer, font, "RecNext", "进入 PANAS 体验前自评（20 题）", SylvaAnimeTheme.MeadowEmerald, IvoryText, 23f,
                () => flow.ProceedFromRecognitionToPanasPre());
            nextBtn.interactable = hasResult;
            SylvaTheme.SetLayout(nextBtn, -1, 60, 1.45f);
        }

        // ---------------------------------------------------------------- Screen 5 & 8: PANAS Pre / Post (Academic Clarity First!)

        private void DrawPanas(SessionContext session, PanasScaleConfig config, bool isPre)
        {
            config.EnsureValid();
            PanasSubmission submission = isPre ? session.preSurvey : session.postSurvey;

            var veil = SylvaTheme.Panel(screenRoot, "PanasVeil", new Color(0.045f, 0.105f, 0.095f, 0.42f));
            SylvaTheme.Stretch(veil);

            RectTransform card = CreateParchmentCard(screenRoot, "PanasCard", 1280f, 900f);
            SylvaTheme.VStack(card.gameObject, 11f, 48, 30);

            string stageTitle = isPre ? "PANAS 情绪量表 · 体验前自评（前测）" : "PANAS 情绪量表 · 体验后自评（后测）";
            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, stageTitle, 34f, SylvaAnimeTheme.Ink, TextAlignmentOptions.Center), -1, 46);
            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, config.instructionText, 19.5f, SylvaAnimeTheme.MutedInk, TextAlignmentOptions.Center), -1, 32);

            // Golden 4-page star-rail progress bar (zero distracting animation)
            BuildPanasStarProgressBar(card, currentPanasPage, PanasScaleConfig.PageCount);

            // 5 items on current page
            int startIndex = currentPanasPage * PanasScaleConfig.ItemsPerPage;
            for (int rowIdx = 0; rowIdx < PanasScaleConfig.ItemsPerPage; rowIdx++)
            {
                int itemIdx = startIndex + rowIdx;
                PanasItemDefinition item = config.items[itemIdx];
                bool isMissingHighlighted = highlightedMissingItems.Contains(itemIdx);

                Color rowColor = isMissingHighlighted
                    ? SylvaAnimeTheme.SoftRoseBg
                    : (rowIdx % 2 == 0 ? SylvaAnimeTheme.ParchmentInset : new Color(0.985f, 0.980f, 0.945f, 1f));

                var row = SylvaTheme.Panel(card, "PanasRow_" + item.index, rowColor);
                var rowOutline = row.gameObject.AddComponent<Outline>();
                rowOutline.effectColor = isMissingHighlighted
                    ? SylvaAnimeTheme.SoftRoseText
                    : new Color(SylvaAnimeTheme.CelestialGold.r, SylvaAnimeTheme.CelestialGold.g, SylvaAnimeTheme.CelestialGold.b, 0.45f);
                rowOutline.effectDistance = new Vector2(1.2f, -1.2f);

                SylvaTheme.HStack(row.gameObject, 12f, 20, 10);
                SylvaTheme.SetLayout(row, -1, 90);

                string itemText = isMissingHighlighted
                    ? $"! {item.index:00}. {item.label}"
                    : $"{item.index:00}. {item.label}";
                SylvaTheme.SetLayout(
                    SylvaTheme.Label(row, font, itemText, 25f, isMissingHighlighted ? SylvaAnimeTheme.SoftRoseText : SylvaAnimeTheme.Ink),
                    245f,
                    68);

                for (int score = 1; score <= 5; score++)
                {
                    int capturedScore = score;
                    bool selected = submission.answers[itemIdx] == score;
                    string caption = $"{score}\n{(score == 1 ? "几乎没有" : score == 2 ? "较少" : score == 3 ? "中等" : score == 4 ? "较强" : "非常强烈")}";

                    Color btnBg = selected
                        ? SylvaAnimeTheme.MeadowEmerald
                        : new Color(0.995f, 0.990f, 0.965f, 1f);
                    Color btnText = selected ? IvoryText : SylvaAnimeTheme.Ink;

                    var scoreBtn = SylvaAnimeTheme.CreateAnimeButton(
                        row,
                        font,
                        $"Item_{item.index}_Score_{score}",
                        caption,
                        btnBg,
                        btnText,
                        18f,
                        () =>
                        {
                            submission.answers[itemIdx] = capturedScore;
                            highlightedMissingItems.Remove(itemIdx);
                            currentNotice = "";
                            flow.RefreshCurrentView();
                        },
                        goldBorder: selected);

                    if (!selected)
                    {
                        var subtleOutline = scoreBtn.gameObject.GetComponent<Outline>();
                        if (subtleOutline == null) subtleOutline = scoreBtn.gameObject.AddComponent<Outline>();
                        subtleOutline.effectColor = isMissingHighlighted
                            ? new Color(SylvaAnimeTheme.SoftRoseText.r, SylvaAnimeTheme.SoftRoseText.g, SylvaAnimeTheme.SoftRoseText.b, 0.55f)
                            : new Color(0.72f, 0.70f, 0.58f, 0.65f);
                        subtleOutline.effectDistance = new Vector2(1.2f, -1.2f);
                    }

                    SylvaTheme.SetLayout(scoreBtn, -1, 68, 1f);
                }
            }

            if (!string.IsNullOrEmpty(currentNotice))
            {
                var alertPill = SylvaTheme.Panel(card, "PanasAlertPill", SylvaAnimeTheme.SoftRoseBg);
                var aOut = alertPill.gameObject.AddComponent<Outline>();
                aOut.effectColor = SylvaAnimeTheme.SoftRoseText;
                aOut.effectDistance = new Vector2(1.2f, -1.2f);
                SylvaTheme.SetLayout(alertPill, -1, 40);
                var alertLbl = SylvaTheme.Label(alertPill, font, currentNotice, 20f, SylvaAnimeTheme.SoftRoseText, TextAlignmentOptions.Center);
                SylvaTheme.Stretch(alertLbl.rectTransform, 6f);
            }

            // Navigation row
            var nav = SylvaTheme.Panel(card, "PanasNav", Color.clear);
            SylvaTheme.HStack(nav.gameObject, 16f);
            SylvaTheme.SetLayout(nav, -1, 64);

            SylvaTheme.SetLayout(SylvaAnimeTheme.CreateAnimeButton(nav, font, "SurveyExit", "退出本次体验", MutedSlateBtn, IvoryText, 21f,
                () => flow.ReturnToMainHub()), -1, 58, 0.7f);

            var prevBtn = SylvaAnimeTheme.CreateAnimeButton(nav, font, "PrevPage", "上一页", SylvaAnimeTheme.Ink, IvoryText, 22f, () =>
            {
                if (currentPanasPage > 0)
                {
                    currentPanasPage--;
                    highlightedMissingItems.Clear();
                    currentNotice = "";
                    flow.RefreshCurrentView();
                }
            });
            prevBtn.interactable = currentPanasPage > 0;
            SylvaTheme.SetLayout(prevBtn, -1, 58, 0.8f);

            bool lastPage = currentPanasPage >= PanasScaleConfig.PageCount - 1;
            SylvaTheme.SetLayout(SylvaAnimeTheme.CreateAnimeButton(nav, font, "NextOrSubmit", lastPage ? "提交量表" : "下一页", WarmBrassAccent, IvoryText, 23f, () =>
            {
                List<int> missing = submission.FindMissingIndicesForPage(currentPanasPage);
                if (missing.Count > 0)
                {
                    highlightedMissingItems.Clear();
                    foreach (int m in missing) highlightedMissingItems.Add(m);
                    currentNotice = $"本页尚有 {missing.Count} 题未作答（已柔红标出），请全部完成后继续。";
                    flow.RefreshCurrentView();
                    return;
                }

                highlightedMissingItems.Clear();
                currentNotice = "";
                if (!lastPage)
                {
                    currentPanasPage++;
                    flow.RefreshCurrentView();
                    return;
                }

                submission.durationSeconds = Mathf.Max(0.1f, Time.realtimeSinceStartup - surveyStartRealtime);
                if (isPre) flow.CompletePanasPre();
                else flow.CompletePanasPost();
            }), -1, 58, 1.2f);
        }

        private void BuildPanasStarProgressBar(Transform parent, int pageIndex, int totalPages)
        {
            var bar = SylvaTheme.Panel(parent, "PanasStarBar", SylvaAnimeTheme.ParchmentInset);
            SylvaTheme.SetLayout(bar, -1, 44);
            SylvaTheme.HStack(bar.gameObject, 12f, 24, 6);

            SylvaTheme.SetLayout(SylvaTheme.Label(bar, font, $"量表进度  第 {pageIndex + 1} / {totalPages} 页", 18.5f, SylvaAnimeTheme.Ink, TextAlignmentOptions.MidlineLeft), 220f, 32);

            var railRow = SylvaTheme.Panel(bar, "StarRail", Color.clear);
            SylvaTheme.HStack(railRow.gameObject, 8f, 0, 2);
            SylvaTheme.SetLayout(railRow, -1, 32, 1f);

            Sprite doneSp = SylvaAnimeTheme.GetIcon("Icon_QuestNodeDone");
            Sprite activeSp = SylvaAnimeTheme.GetIcon("Icon_QuestNodeActive");
            Sprite pendSp = SylvaAnimeTheme.GetIcon("Icon_QuestNodePending");

            for (int p = 0; p < totalPages; p++)
            {
                var nodeGo = new GameObject($"PageStar_{p + 1}", typeof(RectTransform), typeof(Image));
                nodeGo.transform.SetParent(railRow, false);
                var img = nodeGo.GetComponent<Image>();
                img.preserveAspect = true;
                img.raycastTarget = false;
                if (p < pageIndex)
                {
                    img.sprite = doneSp;
                    img.color = Color.white;
                }
                else if (p == pageIndex)
                {
                    img.sprite = activeSp;
                    img.color = Color.white;
                }
                else
                {
                    img.sprite = pendSp;
                    img.color = new Color(0.65f, 0.62f, 0.50f, 0.72f);
                }
                SylvaTheme.SetLayout(nodeGo.GetComponent<RectTransform>(), 26f, 26f);

                if (p < totalPages - 1)
                {
                    var lineWrap = SylvaTheme.Panel(railRow, "StarLineWrap_" + p, Color.clear);
                    SylvaTheme.SetLayout(lineWrap, -1, 26f, 1f);
                    var line = SylvaTheme.Panel(lineWrap, "StarLine", p < pageIndex ? SylvaAnimeTheme.CelestialGold : new Color(0.76f, 0.74f, 0.64f, 0.6f));
                    line.anchorMin = new Vector2(0f, 0.5f);
                    line.anchorMax = new Vector2(1f, 0.5f);
                    line.sizeDelta = new Vector2(0f, 3f);
                }
            }

            int answeredCount = (pageIndex + 1) * PanasScaleConfig.ItemsPerPage;
            SylvaTheme.SetLayout(SylvaTheme.Label(bar, font, $"当前题号 {pageIndex * 5 + 1}–{answeredCount} / 20", 17.5f, SylvaAnimeTheme.MutedInk, TextAlignmentOptions.MidlineRight), 190f, 32);
        }

        // ---------------------------------------------------------------- Screen 6: RouteSelection

        private void DrawRouteSelection(SessionContext session, AppConfigRegistry registry)
        {
            var veil = SylvaTheme.Panel(screenRoot, "RouteVeil", new Color(0.045f, 0.105f, 0.095f, 0.36f));
            SylvaTheme.Stretch(veil);

            RectTransform card = CreateParchmentCard(screenRoot, "RouteSelectCard", 1220f, 750f);
            SylvaTheme.VStack(card.gameObject, 16f, 52, 38);

            string emoZh = session.recognitionResult.EmotionDisplayName;
            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, $"◆  步骤 3 / 4  ·  匹配专属四幕调节主线（当前识别情绪：{emoZh}）", 19.5f, WarmGoldInk), -1, 28);
            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, "选择你的林间情绪调控旅程", 38f, SylvaAnimeTheme.Ink), -1, 52);
            CreateGoldDivider(card);

            if (session.studyGroup == StudyGroup.Control)
            {
                var ctrlBox = SylvaTheme.Panel(card, "ControlInfoCard", SylvaAnimeTheme.ParchmentInset);
                SylvaTheme.VStack(ctrlBox.gameObject, 16f, 32, 28);
                SylvaTheme.SetLayout(ctrlBox, -1, 300);

                SylvaTheme.SetLayout(SylvaTheme.Label(ctrlBox, font, "自由探索对照组（无主线干预）", 30f, SylvaAnimeTheme.Ink, TextAlignmentOptions.Center), -1, 44);
                SylvaTheme.SetLayout(SylvaTheme.Label(ctrlBox, font, "当前分组为「自由探索对照组」，系统将进入中央自然场景进行纯粹自由漫游，不显示主线任务、寻路光轨或微游玩机关，以保障对照实验效度。", 22f, SylvaAnimeTheme.MutedInk, TextAlignmentOptions.Center), -1, 100);

                RegulationRouteConfig ctrlRoute = registry.GetControlRouteForEmotion(session.recognitionResult.emotion);
                SylvaTheme.SetLayout(SylvaAnimeTheme.CreateAnimeButton(ctrlBox, font, "EnterControl", "进入自由探索对照场景", SylvaAnimeTheme.MeadowEmerald, IvoryText, 25f,
                    () => flow.LaunchRegulationScene(ctrlRoute)), -1, 78);
                return;
            }

            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, $"系统已根据「{emoZh}」状态自动匹配以下两条 Gross 过程模型差异化调节方向，请选择进入：", 21f, SylvaAnimeTheme.MutedInk), -1, 36);

            List<RegulationRouteConfig> matched = registry.GetRoutesForEmotion(session.recognitionResult.emotion);
            var row = SylvaTheme.Panel(card, "MatchedRoutesRow", Color.clear);
            SylvaTheme.HStack(row.gameObject, 26f);
            SylvaTheme.SetLayout(row, -1, 440);

            for (int i = 0; i < matched.Count; i++)
            {
                RegulationRouteConfig r = matched[i];
                var box = SylvaTheme.Panel(row, "RouteCard_" + r.pathId, SylvaAnimeTheme.ParchmentInset);
                var boxOut = box.gameObject.AddComponent<Outline>();
                boxOut.effectColor = new Color(SylvaAnimeTheme.CelestialGold.r, SylvaAnimeTheme.CelestialGold.g, SylvaAnimeTheme.CelestialGold.b, 0.85f);
                boxOut.effectDistance = new Vector2(2f, -2f);
                SylvaTheme.VStack(box.gameObject, 12f, 28, 24);
                SylvaTheme.SetLayout(box, -1, 430, 1f);

                // Top biome accent strip
                var strip = SylvaTheme.Panel(box, "BiomeAccentBar", r.accentColor);
                SylvaTheme.SetLayout(strip, -1, 6);

                // Seal + Goal Tag Header
                var headRow = SylvaTheme.Panel(box, "RouteHeader", Color.clear);
                SylvaTheme.HStack(headRow.gameObject, 16f);
                SylvaTheme.SetLayout(headRow, -1, 76);

                SylvaTheme.SetLayout(CreateSealBadge(headRow, r.pathId, 70f), 70f, 70f);

                var metaCol = SylvaTheme.Panel(headRow, "RouteMeta", Color.clear);
                SylvaTheme.VStack(metaCol.gameObject, 4f, 0, 4);
                SylvaTheme.SetLayout(metaCol, -1, 72, 1f);
                SylvaTheme.SetLayout(SylvaTheme.Label(metaCol, font, $"{emoZh} → {r.regulationGoalLabel}", 20f, WarmGoldInk), -1, 28);
                SylvaTheme.SetLayout(SylvaTheme.Label(metaCol, font, r.displayName, 34f, SylvaAnimeTheme.Ink), -1, 42);

                // Duration & 4-Act pill
                var infoPill = SylvaTheme.Panel(box, "DurationPill", new Color(SylvaAnimeTheme.DeepGlass.r, SylvaAnimeTheme.DeepGlass.g, SylvaAnimeTheme.DeepGlass.b, 0.88f));
                SylvaTheme.SetLayout(infoPill, -1, 36);
                var pillLbl = SylvaTheme.Label(infoPill, font, "◆ 4 幕情感主线 · 约 5–7 分钟 · 按 E 微游玩", 15.5f, SylvaAnimeTheme.CelestialGold, TextAlignmentOptions.Center);
                SylvaTheme.Stretch(pillLbl.rectTransform, 6f);

                SylvaTheme.SetLayout(SylvaTheme.Label(box, font, r.shortDescription + "\n\n" + r.resultFocusTitle, 19.5f, SylvaAnimeTheme.MutedInk), -1, 152);

                SylvaTheme.SetLayout(SylvaAnimeTheme.CreateAnimeButton(box, font, "Enter_" + r.pathId, "进入此调节场景", r.accentColor, IvoryText, 23f,
                    () => flow.LaunchRegulationScene(r)), -1, 60);
            }
        }

        // ---------------------------------------------------------------- Screen 7: RegulationPlay (Legacy 01-04 HUD)

        private void DrawRegulationHud(SessionContext session)
        {
            var groupRect = SylvaTheme.Panel(screenRoot, "LegacyRegulationHudGroup", Color.clear);
            SylvaTheme.Stretch(groupRect);
            legacyHudGroup = groupRect.gameObject;

            // Top-left chapter + timer (upgraded with EmeraldGlass frame)
            var topLeft = SylvaAnimeTheme.CreateOrnatePanel(groupRect, "HudTopLeft", parchment: false);
            topLeft.anchorMin = new Vector2(0f, 1f);
            topLeft.anchorMax = new Vector2(0f, 1f);
            topLeft.pivot = new Vector2(0f, 1f);
            topLeft.anchoredPosition = new Vector2(28f, -24f);
            topLeft.sizeDelta = new Vector2(400f, 118f);
            SylvaTheme.VStack(topLeft.gameObject, 6f, 20, 14);

            string sceneTitle = session.activeRoute != null
                ? $"{session.activeRoute.displayName} · {session.activeRoute.regulationGoalLabel}"
                : "情绪调节场景";
            hudSceneTitle = SylvaTheme.Label(topLeft, font, sceneTitle, 23f, SylvaAnimeTheme.CelestialGold);
            SylvaTheme.SetLayout(hudSceneTitle, -1, 36);
            hudTimer = SylvaTheme.Label(topLeft, font, "剩余时间  03:00", 21f, IvoryText);
            SylvaTheme.SetLayout(hudTimer, -1, 32);

            // Top-right objective panel
            var topRight = SylvaAnimeTheme.CreateOrnatePanel(groupRect, "HudTopRight", parchment: false);
            topRight.anchorMin = new Vector2(1f, 1f);
            topRight.anchorMax = new Vector2(1f, 1f);
            topRight.pivot = new Vector2(1f, 1f);
            topRight.anchoredPosition = new Vector2(-28f, -24f);
            topRight.sizeDelta = new Vector2(440f, 185f);
            SylvaTheme.VStack(topRight.gameObject, 8f, 20, 16);

            hudObjectiveTitle = SylvaTheme.Label(topRight, font, "当前调节引导", 25f, SylvaAnimeTheme.CelestialGold);
            SylvaTheme.SetLayout(hudObjectiveTitle, -1, 36);
            hudObjectiveDetail = SylvaTheme.Label(topRight, font, "跟随林间花精灵探索当前场景。", 19f, SoftGlassText);
            SylvaTheme.SetLayout(hudObjectiveDetail, -1, 74);

            var progBg = SylvaTheme.Panel(topRight, "HudProgBg", new Color(1f, 1f, 1f, 0.16f));
            SylvaTheme.SetLayout(progBg, -1, 10);
            hudProgressFill = SylvaTheme.Panel(progBg, "HudProgFill", SylvaAnimeTheme.CelestialGold);
            hudProgressFill.anchorMin = Vector2.zero;
            hudProgressFill.anchorMax = new Vector2(0f, 1f);
            hudProgressFill.offsetMin = Vector2.zero;
            hudProgressFill.offsetMax = Vector2.zero;

            // Fairy bubble (upper center for legacy 01-04)
            var bubble = SylvaAnimeTheme.CreateOrnatePanel(groupRect, "FairyBubble", parchment: true);
            bubble.anchorMin = new Vector2(0.5f, 1f);
            bubble.anchorMax = new Vector2(0.5f, 1f);
            bubble.pivot = new Vector2(0.5f, 1f);
            bubble.anchoredPosition = new Vector2(0f, -24f);
            bubble.sizeDelta = new Vector2(760f, 78f);
            hudFairyBubble = SylvaTheme.Label(bubble, font, "", 20.5f, SylvaAnimeTheme.Ink, TextAlignmentOptions.Center);
            SylvaTheme.Stretch(hudFairyBubble.rectTransform, 14f);
            hudFairyBubbleCard = bubble.gameObject;
            hudFairyBubbleCard.SetActive(false);

            // Bottom context bar
            var bottom = SylvaAnimeTheme.CreateOrnatePanel(groupRect, "HudBottom", parchment: false);
            bottom.anchorMin = new Vector2(0.5f, 0f);
            bottom.anchorMax = new Vector2(0.5f, 0f);
            bottom.pivot = new Vector2(0.5f, 0f);
            bottom.anchoredPosition = new Vector2(0f, 24f);
            bottom.sizeDelta = new Vector2(960f, 96f);
            SylvaTheme.VStack(bottom.gameObject, 6f, 22, 12);

            hudContextPrompt = SylvaTheme.Label(bottom, font, "WASD 移动 · 右键拖动环视 · E 互动", 22f, IvoryText, TextAlignmentOptions.Center);
            SylvaTheme.SetLayout(hudContextPrompt, -1, 36);
            SylvaTheme.SetLayout(SylvaTheme.Label(bottom, font, "WASD 移动  ·  Shift 跑步  ·  Space 跳跃  ·  右键拖动环视  ·  E / 鼠标左键互动  ·  Esc 暂停",
                17f, SoftGlassText, TextAlignmentOptions.Center), -1, 26);

            // Demo-mode quick finish shortcut button (legacy scenes only; OpenWorld uses AnimeQuestHudController top-right invite)
            if (session.runMode == RunMode.Demo)
            {
                var finishBtn = SylvaAnimeTheme.CreateAnimeButton(groupRect, font, "DemoFinishBtn", "完成演示 → 进入后测", WarmBrassAccent, IvoryText, 19.5f,
                    () => flow.FinishActiveStageEarly());
                var rt = finishBtn.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(1f, 0f);
                rt.anchorMax = new Vector2(1f, 0f);
                rt.pivot = new Vector2(1f, 0f);
                rt.anchoredPosition = new Vector2(-28f, 28f);
                rt.sizeDelta = new Vector2(240f, 52f);
            }

            // Immediately suppress legacy HUD if we are already inside 05_OpenWorld_SylvaRealm so there is never a 1-frame flash
            bool isOpenWorld = string.Equals(SceneManager.GetActiveScene().name, RegulationStageController.OpenWorldSceneName, StringComparison.OrdinalIgnoreCase)
                               || FindFirstObjectByType<OpenWorldAtmosphereController>() != null
                               || (flow != null && flow.ActiveStage != null && flow.ActiveStage.IsOpenWorldMode);
            if (isOpenWorld)
            {
                legacyHudGroup.SetActive(false);
            }
        }

        // ---------------------------------------------------------------- Screen 9: Result

        private void DrawResult(SessionContext session, AppConfigRegistry registry)
        {
            PanasScaleConfig config = registry.panasConfig;
            config.EnsureValid();
            int prePa = PanasScorer.ComputePositiveScore(session.preSurvey.answers, config);
            int preNa = PanasScorer.ComputeNegativeScore(session.preSurvey.answers, config);
            int postPa = PanasScorer.ComputePositiveScore(session.postSurvey.answers, config);
            int postNa = PanasScorer.ComputeNegativeScore(session.postSurvey.answers, config);
            int dPa = postPa - prePa;
            int dNa = postNa - preNa;
            string match = session.EvaluateEmotionPanasMatch(config);
            string interp = PanasScorer.BuildPathInterpretation(session.activeRoute, session.studyGroup, prePa, preNa, postPa, postNa, match);

            var veil = SylvaTheme.Panel(screenRoot, "ResultVeil", new Color(0.045f, 0.105f, 0.095f, 0.38f));
            SylvaTheme.Stretch(veil);

            RectTransform card = CreateParchmentCard(screenRoot, "ResultCard", 1280f, 890f);
            SylvaTheme.VStack(card.gameObject, 12f, 44, 28);

            // Header with Biome Seal + Title + Fairy Celebrate Portrait
            var headRow = SylvaTheme.Panel(card, "ResultHeaderRow", Color.clear);
            var headRowH = SylvaTheme.HStack(headRow.gameObject, 18f);
            headRowH.childForceExpandWidth = false;
            SylvaTheme.SetLayout(headRow, -1, 92f);

            RegulationPathId sealPath = session.activeRoute != null ? session.activeRoute.pathId : session.selectedPathId;
            SylvaTheme.SetLayout(CreateSealBadge(headRow, sealPath, 78f), 78f, 78f);

            var headMid = SylvaTheme.Panel(headRow, "ResultHeadMid", Color.clear);
            SylvaTheme.VStack(headMid.gameObject, 4f, 0, 6);
            SylvaTheme.SetLayout(headMid, -1, 88f, 1f);
            SylvaTheme.SetLayout(SylvaTheme.Label(headMid, font, "情绪调节体验反馈报告", 36f, SylvaAnimeTheme.Ink, TextAlignmentOptions.Center), -1, 46f);
            string pathDisplay = session.activeRoute != null
                ? session.activeRoute.displayName
                : StudyDataRepository.FormatShortPathLabel(session.selectedPathId.ToString());
            string meta = $"会话 {session.sessionId}  ·  匿名编号 {session.participantId}  ·  {EmoRegLabels.GroupZh(session.studyGroup)}  ·  路径：{pathDisplay}";
            var metaLbl = SylvaTheme.Label(headMid, font, meta, 17.5f, WarmGoldInk, TextAlignmentOptions.Center);
            metaLbl.textWrappingMode = TextWrappingModes.NoWrap;
            metaLbl.enableAutoSizing = true;
            metaLbl.fontSizeMin = 13.5f;
            metaLbl.fontSizeMax = 17.5f;
            SylvaTheme.SetLayout(metaLbl, -1, 28f);

            SylvaTheme.SetLayout(CreatePortraitBadge(headRow, FairyMood.Celebrate, 86f), 86f, 86f);

            CreateGoldDivider(card);

            // Middle visual showcase row: Compact embedded EmotionChartView (left) + Signed Delta Badges (right)
            var visualRow = SylvaTheme.Panel(card, "ResultVisualRow", Color.clear);
            var visualRowH = SylvaTheme.HStack(visualRow.gameObject, 18f);
            visualRowH.childForceExpandWidth = false;
            SylvaTheme.SetLayout(visualRow, -1, 322f);

            var chartHost = SylvaTheme.Panel(visualRow, "ResultChartHost", Color.clear);
            SylvaTheme.SetLayout(chartHost, 796f, 320f, 1.35f);
            var resultChart = chartHost.gameObject.AddComponent<EmotionChartView>();
            resultChart.ConfigureResolution(1200, 480);
            string chartTitle = $"◆ 本次 PANAS 前后测变化 · {pathDisplay}";
            resultChart.RenderSingleSessionPrePost(prePa, postPa, preNa, postNa, chartTitle, font);

            var badgesCol = SylvaTheme.Panel(visualRow, "ResultDeltaBadgesCol", Color.clear);
            SylvaTheme.VStack(badgesCol.gameObject, 14f, 0, 0);
            SylvaTheme.SetLayout(badgesCol, 378f, 320f, 0.65f);

            BuildResultDeltaBadgeCard(
                badgesCol,
                "ResultPaBadge",
                "◆ 积极情感 PA（10–50）",
                prePa,
                postPa,
                dPa,
                WarmBrassAccent,
                new Color(0.976f, 0.937f, 0.835f, 1f),
                WarmGoldInk,
                "PA");

            BuildResultDeltaBadgeCard(
                badgesCol,
                "ResultNaBadge",
                "◆ 消极情感 NA（10–50）",
                preNa,
                postNa,
                dNa,
                SylvaAnimeTheme.MeadowEmerald,
                new Color(0.875f, 0.941f, 0.918f, 1f),
                SylvaAnimeTheme.MeadowEmerald,
                "NA");

            // Path focus & interpretation box
            var box = SylvaTheme.Panel(card, "InterpretationBox", SylvaAnimeTheme.ParchmentInset);
            var boxOut = box.gameObject.AddComponent<Outline>();
            boxOut.effectColor = new Color(SylvaAnimeTheme.CelestialGold.r, SylvaAnimeTheme.CelestialGold.g, SylvaAnimeTheme.CelestialGold.b, 0.75f);
            boxOut.effectDistance = new Vector2(1.5f, -1.5f);
            SylvaTheme.VStack(box.gameObject, 6f, 24, 14);
            SylvaTheme.SetLayout(box, -1, 174f);
            if (session.activeRoute != null)
            {
                SylvaTheme.SetLayout(SylvaTheme.Label(box, font, "◆ " + session.activeRoute.resultFocusTitle, 20.5f, WarmGoldInk), -1, 30f);
            }
            var interpLbl = SylvaTheme.Label(box, font, interp, 18.5f, SylvaAnimeTheme.Ink);
            interpLbl.enableAutoSizing = true;
            interpLbl.fontSizeMin = 14.5f;
            interpLbl.fontSizeMax = 18.5f;
            SylvaTheme.SetLayout(interpLbl, -1, 114f);

            // Stats line
            string statsLine = $"有效时长：{session.experienceElapsedSeconds:F1} 秒  ·  互动次数：{session.interactionCount}  ·  任务完成：{session.tasksCompleted}/{session.tasksTotal}  ·  数据质量标记：{session.BuildAnomalyFlags()}";
            var statsLbl = SylvaTheme.Label(card, font, statsLine, 17.5f, SylvaAnimeTheme.MutedInk, TextAlignmentOptions.Center);
            statsLbl.textWrappingMode = TextWrappingModes.NoWrap;
            statsLbl.enableAutoSizing = true;
            statsLbl.fontSizeMin = 14f;
            statsLbl.fontSizeMax = 17.5f;
            SylvaTheme.SetLayout(statsLbl, -1, 26f);

            // Non-clinical & zero-PII save status pill
            var statusPill = SylvaTheme.Panel(card, "SaveStatusPill", new Color(SylvaAnimeTheme.DeepGlass.r, SylvaAnimeTheme.DeepGlass.g, SylvaAnimeTheme.DeepGlass.b, 0.90f));
            SylvaTheme.SetLayout(statusPill, -1, 40f);
            string statusMsg = string.IsNullOrEmpty(session.saveStatusMessage)
                ? "◆ 非临床研究自评报告 · 匿名编号留存（零 PII），不构成医学诊断或专业心理治疗建议"
                : $"◆ {session.saveStatusMessage}  ·  非临床研究匿名自评（零 PII，非医疗诊断）";
            var statusLbl = SylvaTheme.Label(
                statusPill,
                font,
                statusMsg,
                16.5f,
                session.savedToDisk ? SylvaAnimeTheme.DewCyan : SylvaAnimeTheme.CelestialGold,
                TextAlignmentOptions.Center);
            statusLbl.textWrappingMode = TextWrappingModes.NoWrap;
            statusLbl.enableAutoSizing = true;
            statusLbl.fontSizeMin = 13f;
            statusLbl.fontSizeMax = 16.5f;
            SylvaTheme.Stretch(statusLbl.rectTransform, 10f);

            var footer = SylvaTheme.Panel(card, "ResultFooter", Color.clear);
            SylvaTheme.HStack(footer.gameObject, 20f, 260, 0);
            SylvaTheme.SetLayout(footer, -1, 58f);
            SylvaTheme.SetLayout(SylvaAnimeTheme.CreateAnimeButton(footer, font, "BackToMain", "完成并返回主菜单", SylvaAnimeTheme.MeadowEmerald, IvoryText, 23f,
                () => flow?.ReturnToMainHub()), -1, 56f, 1f);
        }

        private void BuildResultDeltaBadgeCard(
            Transform parent,
            string name,
            string eyebrow,
            int pre,
            int post,
            int delta,
            Color accentColor,
            Color pillBg,
            Color pillInk,
            string metricCode)
        {
            var card = SylvaTheme.Panel(parent, name, SylvaAnimeTheme.ParchmentInset);
            var outline = card.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(accentColor.r, accentColor.g, accentColor.b, 0.72f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            SylvaTheme.VStack(card.gameObject, 7f, 18, 10);
            SylvaTheme.SetLayout(card, -1, 153f);

            var strip = SylvaTheme.Panel(card, "AccentStrip", accentColor);
            SylvaTheme.SetLayout(strip, -1, 5f);

            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, eyebrow, 17f, pillInk, TextAlignmentOptions.MidlineLeft), -1, 24f);

            var scoreLbl = SylvaTheme.Label(card, font, $"前测 {pre}  →  后测 {post}", 22f, SylvaAnimeTheme.Ink, TextAlignmentOptions.Center);
            scoreLbl.fontStyle = FontStyles.Bold;
            SylvaTheme.SetLayout(scoreLbl, -1, 32f);

            var deltaPill = SylvaTheme.Panel(card, "DeltaPill", pillBg);
            var pillOut = deltaPill.gameObject.AddComponent<Outline>();
            pillOut.effectColor = new Color(accentColor.r, accentColor.g, accentColor.b, 0.75f);
            pillOut.effectDistance = new Vector2(1.2f, -1.2f);
            SylvaTheme.SetLayout(deltaPill, -1, 46f);

            string arrow = delta > 0 ? "↑" : (delta < 0 ? "↓" : "→");
            var deltaLbl = SylvaTheme.Label(
                deltaPill,
                font,
                $"Δ{metricCode} = {PanasScorer.Signed(delta)}  {arrow}",
                23f,
                pillInk,
                TextAlignmentOptions.Center);
            deltaLbl.fontStyle = FontStyles.Bold;
            SylvaTheme.Stretch(deltaLbl.rectTransform, 6f);
        }

        // ---------------------------------------------------------------- Screen 10: Records

        private void DrawRecords()
        {
            string dir = StoragePathProvider.GetFormalRecordsDirectory();
            activeRecordsSummaries = recordsPreviewOverride != null
                ? new List<SavedSessionSummary>(recordsPreviewOverride)
                : StudyDataRepository.LoadSessionSummaries();

            if (activeRecordsSummaries.Count == 0)
            {
                recordsSelectedIndex = -1;
                recordsListPage = 0;
                recordsExplicitSelectionPending = false;
            }
            else
            {
                if (!recordsExplicitSelectionPending || recordsSelectedIndex < 0 || recordsSelectedIndex >= activeRecordsSummaries.Count)
                {
                    recordsSelectedIndex = activeRecordsSummaries.Count - 1;
                    recordsListPage = 0;
                }
                else
                {
                    int visualIdx = activeRecordsSummaries.Count - 1 - recordsSelectedIndex;
                    recordsListPage = visualIdx / RecordsRowsPerPage;
                }
                recordsExplicitSelectionPending = false;
                int totalPages = Mathf.Max(1, Mathf.CeilToInt((float)activeRecordsSummaries.Count / RecordsRowsPerPage));
                recordsListPage = Mathf.Clamp(recordsListPage, 0, totalPages - 1);
            }

            GroupComparisonStats cmp = StudyDataRepository.ComputeGroupComparison(activeRecordsSummaries);

            var veil = SylvaTheme.Panel(screenRoot, "RecordsVeil", new Color(0.045f, 0.105f, 0.095f, 0.38f));
            SylvaTheme.Stretch(veil);

            RectTransform card = CreateParchmentCard(screenRoot, "RecordsCard", 1380f, 820f);
            SylvaTheme.VStack(card.gameObject, 12f, 38, 26);

            // Compact top header
            var headerRow = SylvaTheme.Panel(card, "RecordsHeaderRow", Color.clear);
            var headerRowH = SylvaTheme.HStack(headerRow.gameObject, 18f);
            headerRowH.childForceExpandWidth = false;
            SylvaTheme.SetLayout(headerRow, -1, 56f);

            var titleCol = SylvaTheme.Panel(headerRow, "RecordsTitleCol", Color.clear);
            SylvaTheme.VStack(titleCol.gameObject, 2f, 0, 0);
            SylvaTheme.SetLayout(titleCol, -1, 56f, 1.3f);
            SylvaTheme.SetLayout(SylvaTheme.Label(titleCol, font, "◆  本地研究数据归档 · 只读可视化面板", 16.5f, WarmGoldInk), -1, 20f);
            SylvaTheme.SetLayout(SylvaTheme.Label(titleCol, font, "本地实验数据记录（三表 UTF-8 BOM）", 30f, SylvaAnimeTheme.Ink), -1, 34f);

            var countBadge = SylvaTheme.Panel(headerRow, "RecordsCountBadge", SylvaAnimeTheme.ParchmentInset);
            var cbOut = countBadge.gameObject.AddComponent<Outline>();
            cbOut.effectColor = new Color(SylvaAnimeTheme.CelestialGold.r, SylvaAnimeTheme.CelestialGold.g, SylvaAnimeTheme.CelestialGold.b, 0.72f);
            cbOut.effectDistance = new Vector2(1.2f, -1.2f);
            SylvaTheme.SetLayout(countBadge, 370f, 48f);
            var countLbl = SylvaTheme.Label(
                countBadge,
                font,
                $"◆ 已保存正式会话：{activeRecordsSummaries.Count} 条 · 零 PII 匿名编号",
                16.5f,
                SylvaAnimeTheme.Ink,
                TextAlignmentOptions.Center);
            countLbl.textWrappingMode = TextWrappingModes.NoWrap;
            countLbl.enableAutoSizing = true;
            countLbl.fontSizeMin = 13f;
            countLbl.fontSizeMax = 16.5f;
            SylvaTheme.Stretch(countLbl.rectTransform, 8f);

            CreateGoldDivider(card);

            // Two-column main workspace (~62% interactive chart panel | ~38% clickable session list)
            var bodyRow = SylvaTheme.Panel(card, "RecordsBodyRow", Color.clear);
            var bodyRowH = SylvaTheme.HStack(bodyRow.gameObject, 20f);
            bodyRowH.childForceExpandWidth = false;
            SylvaTheme.SetLayout(bodyRow, -1, 578f);

            // ---------------- Left Column: Interactive Chart Panel (~62%) ----------------
            var leftCol = SylvaTheme.Panel(bodyRow, "RecordsChartColumn", SylvaAnimeTheme.ParchmentInset);
            var leftOut = leftCol.gameObject.AddComponent<Outline>();
            leftOut.effectColor = new Color(SylvaAnimeTheme.CelestialGold.r, SylvaAnimeTheme.CelestialGold.g, SylvaAnimeTheme.CelestialGold.b, 0.78f);
            leftOut.effectDistance = new Vector2(1.5f, -1.5f);
            SylvaTheme.VStack(leftCol.gameObject, 10f, 18, 14);
            SylvaTheme.SetLayout(leftCol, 796f, 576f, 0.62f);

            // 3 Crisp Chart Tab Buttons
            var tabRow = SylvaTheme.Panel(leftCol, "RecordsChartTabs", Color.clear);
            SylvaTheme.HStack(tabRow.gameObject, 12f);
            SylvaTheme.SetLayout(tabRow, -1, 46f);

            recordsTabButtons.Clear();
            CreateRecordsTabButton(tabRow, EmotionChartMode.IndividualPrePost, "个人前后测");
            CreateRecordsTabButton(tabRow, EmotionChartMode.SessionTrend, "历次趋势");
            CreateRecordsTabButton(tabRow, EmotionChartMode.GroupComparison, "实验vs对照");

            // Live EmotionChartView Container (2:1 aspect matching 1200x600 2x supersampled backing)
            var chartHost = SylvaTheme.Panel(leftCol, "RecordsEmotionChartHost", Color.clear);
            SylvaTheme.SetLayout(chartHost, -1, 382f);
            recordsChartView = chartHost.gameObject.AddComponent<EmotionChartView>();
            recordsChartView.ConfigureResolution(1200, 600);

            // Compact Live Insight Strip
            var insightBar = SylvaTheme.Panel(leftCol, "RecordsInsightStrip", new Color(0.985f, 0.978f, 0.942f, 1f));
            var inOut = insightBar.gameObject.AddComponent<Outline>();
            inOut.effectColor = new Color(SylvaAnimeTheme.CelestialGold.r, SylvaAnimeTheme.CelestialGold.g, SylvaAnimeTheme.CelestialGold.b, 0.50f);
            inOut.effectDistance = new Vector2(1.0f, -1.0f);
            SylvaTheme.SetLayout(insightBar, -1, 36f);
            recordsInsightLabel = SylvaTheme.Label(insightBar, font, "", 15.5f, SylvaAnimeTheme.Ink, TextAlignmentOptions.MidlineLeft);
            recordsInsightLabel.textWrappingMode = TextWrappingModes.NoWrap;
            recordsInsightLabel.enableAutoSizing = true;
            recordsInsightLabel.fontSizeMin = 12.5f;
            recordsInsightLabel.fontSizeMax = 15.5f;
            SylvaTheme.Stretch(recordsInsightLabel.rectTransform, 10f);

            // Compact Non-Clinical Research & Zero-PII Disclaimer Strip
            var disclaimerStrip = SylvaTheme.Panel(leftCol, "RecordsDisclaimerStrip", new Color(SylvaAnimeTheme.DeepGlass.r, SylvaAnimeTheme.DeepGlass.g, SylvaAnimeTheme.DeepGlass.b, 0.90f));
            SylvaTheme.SetLayout(disclaimerStrip, -1, 38f);
            var discLbl = SylvaTheme.Label(
                disclaimerStrip,
                font,
                "◆ 非临床研究与零 PII 声明：仅汇总匿名编号与 PANAS 自评，不收集姓名/学号，不构成医学诊断或心理治疗建议。",
                14.5f,
                SylvaAnimeTheme.CelestialGold,
                TextAlignmentOptions.Center);
            discLbl.textWrappingMode = TextWrappingModes.NoWrap;
            discLbl.enableAutoSizing = true;
            discLbl.fontSizeMin = 11.5f;
            discLbl.fontSizeMax = 14.5f;
            SylvaTheme.Stretch(discLbl.rectTransform, 8f);

            // ---------------- Right Column: Clickable Session List (~38%) ----------------
            var rightCol = SylvaTheme.Panel(bodyRow, "RecordsListColumn", SylvaAnimeTheme.ParchmentInset);
            var rightOut = rightCol.gameObject.AddComponent<Outline>();
            rightOut.effectColor = new Color(SylvaAnimeTheme.CelestialGold.r, SylvaAnimeTheme.CelestialGold.g, SylvaAnimeTheme.CelestialGold.b, 0.78f);
            rightOut.effectDistance = new Vector2(1.5f, -1.5f);
            SylvaTheme.VStack(rightCol.gameObject, 8f, 14, 14);
            SylvaTheme.SetLayout(rightCol, 488f, 576f, 0.38f);

            // Group Summary Pill
            var groupPill = SylvaTheme.Panel(rightCol, "RecordsGroupSummaryPill", new Color(SylvaAnimeTheme.DeepGlass.r, SylvaAnimeTheme.DeepGlass.g, SylvaAnimeTheme.DeepGlass.b, 0.90f));
            SylvaTheme.SetLayout(groupPill, -1, 42f);
            var grpLbl = SylvaTheme.Label(
                groupPill,
                font,
                $"◆ 实验组 n={cmp.expCount}  |  对照组 n={cmp.ctrlCount}  |  合计 {activeRecordsSummaries.Count} 条",
                16.5f,
                SylvaAnimeTheme.CelestialGold,
                TextAlignmentOptions.Center);
            grpLbl.textWrappingMode = TextWrappingModes.NoWrap;
            grpLbl.enableAutoSizing = true;
            grpLbl.fontSizeMin = 13f;
            grpLbl.fontSizeMax = 16.5f;
            SylvaTheme.Stretch(grpLbl.rectTransform, 8f);

            var listHint = SylvaTheme.Label(rightCol, font, "点击任意会话行可立即联动切换左侧「个人前后测」图表：", 14.5f, SylvaAnimeTheme.MutedInk);
            listHint.textWrappingMode = TextWrappingModes.NoWrap;
            listHint.enableAutoSizing = true;
            listHint.fontSizeMin = 12f;
            listHint.fontSizeMax = 14.5f;
            SylvaTheme.SetLayout(listHint, -1, 22f);

            // Paginated clickable session rows container
            recordsListContainer = SylvaTheme.Panel(rightCol, "RecordsSessionRowsHost", Color.clear);
            SylvaTheme.VStack(recordsListContainer.gameObject, 7f, 0, 0);
            SylvaTheme.SetLayout(recordsListContainer, -1, 420f);

            // Pagination Bar
            var pageBar = SylvaTheme.Panel(rightCol, "RecordsPaginationBar", Color.clear);
            var pageBarH = SylvaTheme.HStack(pageBar.gameObject, 10f);
            pageBarH.childForceExpandWidth = false;
            SylvaTheme.SetLayout(pageBar, -1, 36f);

            recordsPrevPageBtn = SylvaAnimeTheme.CreateAnimeButton(
                pageBar, font, "RecordsPrevPage", "← 上一页", SylvaAnimeTheme.Ink, IvoryText, 15.5f,
                () =>
                {
                    if (recordsListPage > 0)
                    {
                        recordsListPage--;
                        RebuildRecordsSessionRows();
                    }
                },
                goldBorder: false);
            SylvaTheme.SetLayout(recordsPrevPageBtn, 114f, 34f);

            recordsPageLabel = SylvaTheme.Label(pageBar, font, "第 1 / 1 页", 15f, SylvaAnimeTheme.MutedInk, TextAlignmentOptions.Center);
            SylvaTheme.SetLayout(recordsPageLabel, -1, 34f, 1f);

            recordsNextPageBtn = SylvaAnimeTheme.CreateAnimeButton(
                pageBar, font, "RecordsNextPage", "下一页 →", SylvaAnimeTheme.Ink, IvoryText, 15.5f,
                () =>
                {
                    int totalPages = activeRecordsSummaries != null
                        ? Mathf.Max(1, Mathf.CeilToInt((float)activeRecordsSummaries.Count / RecordsRowsPerPage))
                        : 1;
                    if (recordsListPage < totalPages - 1)
                    {
                        recordsListPage++;
                        RebuildRecordsSessionRows();
                    }
                },
                goldBorder: false);
            SylvaTheme.SetLayout(recordsNextPageBtn, 114f, 34f);

            // ---------------- Footer ----------------
            var footer = SylvaTheme.Panel(card, "RecordsFooter", Color.clear);
            var footerH = SylvaTheme.HStack(footer.gameObject, 16f);
            footerH.childForceExpandWidth = false;
            SylvaTheme.SetLayout(footer, -1, 56f);

            SylvaTheme.SetLayout(SylvaAnimeTheme.CreateAnimeButton(footer, font, "OpenDir", "打开数据文件夹", WarmBrassAccent, IvoryText, 20f, () =>
            {
                System.IO.Directory.CreateDirectory(dir);
                Application.OpenURL("file://" + dir.Replace('\\', '/'));
            }), 210f, 52f);

            var footInfoCol = SylvaTheme.Panel(footer, "RecordsFooterMeta", Color.clear);
            SylvaTheme.VStack(footInfoCol.gameObject, 2f, 4, 2);
            SylvaTheme.SetLayout(footInfoCol, -1, 52f, 1f);

            var scriptTip = SylvaTheme.Label(
                footInfoCol,
                font,
                "◆ 离线 300 DPI 论文出图与假设检验（Cronbach's α / Shapiro-Wilk / t / Wilcoxon）：tools/analyze_study_csv.py",
                14.5f,
                WarmGoldInk,
                TextAlignmentOptions.Center);
            scriptTip.textWrappingMode = TextWrappingModes.NoWrap;
            scriptTip.enableAutoSizing = true;
            scriptTip.fontSizeMin = 11.5f;
            scriptTip.fontSizeMax = 14.5f;
            SylvaTheme.SetLayout(scriptTip, -1, 24f);

            var dirTip = SylvaTheme.Label(
                footInfoCol,
                font,
                $"正式三表目录（sessions / panas_items / events）：{dir}",
                13.5f,
                SylvaAnimeTheme.MutedInk,
                TextAlignmentOptions.Center);
            dirTip.textWrappingMode = TextWrappingModes.NoWrap;
            dirTip.enableAutoSizing = true;
            dirTip.fontSizeMin = 11f;
            dirTip.fontSizeMax = 13.5f;
            SylvaTheme.SetLayout(dirTip, -1, 22f);

            SylvaTheme.SetLayout(SylvaAnimeTheme.CreateAnimeButton(footer, font, "RecordsBack", "返回主菜单", SylvaAnimeTheme.MeadowEmerald, IvoryText, 20f,
                () => flow?.ReturnToMainHub()), 210f, 52f);

            // Initial synchronized render of tabs, clickable rows, and live chart
            RefreshRecordsInteractivePanels();
        }

        private void CreateRecordsTabButton(Transform parent, EmotionChartMode mode, string label)
        {
            var btn = SylvaAnimeTheme.CreateAnimeButton(
                parent,
                font,
                "RecordsTab_" + mode,
                label,
                InactiveOptionBg,
                SylvaAnimeTheme.Ink,
                19f,
                () =>
                {
                    recordsChartMode = mode;
                    RefreshRecordsInteractivePanels();
                },
                goldBorder: true);
            SylvaTheme.SetLayout(btn, -1, 44f, 1f);
            recordsTabButtons[mode] = btn;
        }

        private void RefreshRecordsInteractivePanels()
        {
            // 1. Update tab button active highlights
            foreach (var kv in recordsTabButtons)
            {
                if (kv.Value == null) continue;
                bool active = kv.Key == recordsChartMode;
                var img = kv.Value.GetComponent<Image>();
                if (img != null)
                {
                    img.color = active
                        ? (kv.Key == EmotionChartMode.GroupComparison ? WarmBrassAccent : SylvaAnimeTheme.MeadowEmerald)
                        : InactiveOptionBg;
                }
                var lbl = kv.Value.GetComponentInChildren<TextMeshProUGUI>();
                if (lbl != null)
                {
                    lbl.color = active ? IvoryText : SylvaAnimeTheme.Ink;
                    lbl.fontStyle = active ? FontStyles.Bold : FontStyles.Normal;
                }
                Transform rim = kv.Value.transform.Find("GoldRim");
                if (rim != null)
                {
                    rim.gameObject.SetActive(active);
                }
            }

            // 2. Re-render live EmotionChartView
            if (recordsChartView != null)
            {
                recordsChartView.RenderChart(recordsChartMode, activeRecordsSummaries, recordsSelectedIndex, font);
            }

            // 3. Update live insight strip
            if (recordsInsightLabel != null)
            {
                recordsInsightLabel.text = BuildRecordsInsightText();
            }

            // 4. Rebuild clickable session rows with updated selection highlight
            RebuildRecordsSessionRows();
            Canvas.ForceUpdateCanvases();
        }

        private string BuildRecordsInsightText()
        {
            if (activeRecordsSummaries == null || activeRecordsSummaries.Count == 0)
            {
                return "◆ 提示：完成一次「正式研究体验」后将自动落盘并在此实时展示图表与会话详情。";
            }

            if (recordsChartMode == EmotionChartMode.GroupComparison)
            {
                GroupComparisonStats cmp = StudyDataRepository.ComputeGroupComparison(activeRecordsSummaries);
                string expPart = cmp.expCount > 0
                    ? $"实验组(n={cmp.expCount}) 均值 ΔPA {StudyDataRepository.FormatSignedFloat(cmp.expMeanDeltaPa)} / ΔNA {StudyDataRepository.FormatSignedFloat(cmp.expMeanDeltaNa)}"
                    : "实验组(n=0) 暂无";
                string ctrlPart = cmp.ctrlCount > 0
                    ? $"对照组(n={cmp.ctrlCount}) 均值 ΔPA {StudyDataRepository.FormatSignedFloat(cmp.ctrlMeanDeltaPa)} / ΔNA {StudyDataRepository.FormatSignedFloat(cmp.ctrlMeanDeltaNa)}"
                    : "对照组(n=0) 暂无";
                return $"◆ {expPart}   |   {ctrlPart}";
            }

            int idx = Mathf.Clamp(recordsSelectedIndex, 0, activeRecordsSummaries.Count - 1);
            SavedSessionSummary s = activeRecordsSummaries[idx];
            StudyDataRepository.ResolveSessionScores(s, out int prePa, out int postPa, out int dPa, out int preNa, out int postNa, out int dNa);
            string pid = string.IsNullOrWhiteSpace(s.participantId) ? $"#{idx + 1}" : s.participantId.Trim();
            string grp = StudyDataRepository.FormatShortGroupLabel(s);
            string pathZh = StudyDataRepository.FormatShortPathLabel(s.regulationPath);
            string flags = string.IsNullOrWhiteSpace(s.anomalyFlags) ? "none" : s.anomalyFlags;
            return $"◆ 当前选中 #{idx + 1} {pid}（{grp} · {pathZh}）  |  PA {prePa}→{postPa} ({StudyDataRepository.FormatSignedInt(dPa)})  |  NA {preNa}→{postNa} ({StudyDataRepository.FormatSignedInt(dNa)})  |  标记: {flags}";
        }

        private void RebuildRecordsSessionRows()
        {
            if (recordsListContainer == null) return;
            for (int i = recordsListContainer.childCount - 1; i >= 0; i--)
            {
                SafeDestroy(recordsListContainer.GetChild(i).gameObject);
            }

            int totalCount = activeRecordsSummaries != null ? activeRecordsSummaries.Count : 0;
            int totalPages = Mathf.Max(1, Mathf.CeilToInt((float)totalCount / RecordsRowsPerPage));
            recordsListPage = Mathf.Clamp(recordsListPage, 0, totalPages - 1);

            if (recordsPageLabel != null)
            {
                recordsPageLabel.text = totalCount > 0
                    ? $"第 {recordsListPage + 1} / {totalPages} 页（共 {totalCount} 条）"
                    : "暂无正式记录";
            }
            if (recordsPrevPageBtn != null) recordsPrevPageBtn.interactable = recordsListPage > 0;
            if (recordsNextPageBtn != null) recordsNextPageBtn.interactable = recordsListPage < totalPages - 1;

            if (totalCount == 0)
            {
                var emptyCard = SylvaTheme.Panel(recordsListContainer, "RecordsEmptyState", new Color(0.985f, 0.980f, 0.945f, 1f));
                var eOut = emptyCard.gameObject.AddComponent<Outline>();
                eOut.effectColor = new Color(SylvaAnimeTheme.CelestialGold.r, SylvaAnimeTheme.CelestialGold.g, SylvaAnimeTheme.CelestialGold.b, 0.55f);
                eOut.effectDistance = new Vector2(1.2f, -1.2f);
                SylvaTheme.SetLayout(emptyCard, -1, 180f);
                var emptyLbl = SylvaTheme.Label(
                    emptyCard,
                    font,
                    "暂无正式研究记录。\n完成一次「正式研究体验」后将自动写入三表 CSV，\n并可在此点击任意会话查看图表对比。",
                    17.5f,
                    SylvaAnimeTheme.MutedInk,
                    TextAlignmentOptions.Center);
                SylvaTheme.Stretch(emptyLbl.rectTransform, 18f);
                return;
            }

            // Newest-first visual ordering while mapping each row directly back to its chronological index in activeRecordsSummaries
            int startVisual = recordsListPage * RecordsRowsPerPage;
            int endVisual = Mathf.Min(totalCount, startVisual + RecordsRowsPerPage);

            for (int v = startVisual; v < endVisual; v++)
            {
                int actualIdx = totalCount - 1 - v;
                SavedSessionSummary s = activeRecordsSummaries[actualIdx];
                bool isSelected = actualIdx == recordsSelectedIndex;
                bool isControl = StudyDataRepository.IsControlSession(s);

                Color rowBg = isSelected
                    ? new Color(0.845f, 0.922f, 0.892f, 1f)
                    : ((v - startVisual) % 2 == 0 ? new Color(0.988f, 0.980f, 0.945f, 1f) : new Color(0.955f, 0.943f, 0.898f, 1f));

                var rowRt = SylvaTheme.Panel(recordsListContainer, "RecSessionRow_" + actualIdx, rowBg);
                var rowImg = rowRt.GetComponent<Image>();
                rowImg.raycastTarget = true;

                var rowOutline = rowRt.gameObject.AddComponent<Outline>();
                rowOutline.effectColor = isSelected
                    ? SylvaAnimeTheme.MeadowEmerald
                    : new Color(SylvaAnimeTheme.CelestialGold.r, SylvaAnimeTheme.CelestialGold.g, SylvaAnimeTheme.CelestialGold.b, 0.45f);
                rowOutline.effectDistance = isSelected ? new Vector2(2.0f, -2.0f) : new Vector2(1.0f, -1.0f);

                var btn = rowRt.gameObject.AddComponent<Button>();
                btn.targetGraphic = rowImg;
                ColorBlock cb = btn.colors;
                cb.normalColor = Color.white;
                cb.highlightedColor = new Color(1.03f, 1.02f, 0.98f, 1f);
                cb.pressedColor = new Color(0.90f, 0.93f, 0.91f, 1f);
                cb.selectedColor = Color.white;
                cb.fadeDuration = 0.06f;
                btn.colors = cb;

                int capturedIdx = actualIdx;
                btn.onClick.AddListener(() =>
                {
                    recordsSelectedIndex = capturedIdx;
                    recordsChartMode = EmotionChartMode.IndividualPrePost;
                    RefreshRecordsInteractivePanels();
                });

                SylvaTheme.VStack(rowRt.gameObject, 2f, 12, 7);
                SylvaTheme.SetLayout(rowRt, -1, 63f);

                StudyDataRepository.ResolveSessionScores(s, out int prePa, out int postPa, out int dPa, out int preNa, out int postNa, out int dNa);
                string pid = string.IsNullOrWhiteSpace(s.participantId) ? $"#{actualIdx + 1}" : s.participantId.Trim();
                string grpZh = isControl ? "对照组" : "实验组";
                string pathZh = StudyDataRepository.FormatShortPathLabel(s.regulationPath);
                string timeStr = StudyDataRepository.FormatShortTimestamp(s.startUtc);
                string rightTag = string.IsNullOrEmpty(timeStr) ? $"#{actualIdx + 1}" : timeStr;

                // Top line: indicator + participant + group + path | timestamp
                var topLine = SylvaTheme.Panel(rowRt, "RowTop", Color.clear);
                var topLineH = SylvaTheme.HStack(topLine.gameObject, 8f);
                topLineH.childForceExpandWidth = false;
                SylvaTheme.SetLayout(topLine, -1, 24f);

                string prefix = isSelected ? "◆ " : "○ ";
                var topLeftLbl = SylvaTheme.Label(
                    topLine,
                    font,
                    $"{prefix}{pid}  ·  {grpZh}  ·  {pathZh}",
                    16f,
                    isSelected ? SylvaAnimeTheme.MeadowEmerald : SylvaAnimeTheme.Ink,
                    TextAlignmentOptions.MidlineLeft);
                topLeftLbl.fontStyle = isSelected ? FontStyles.Bold : FontStyles.Normal;
                topLeftLbl.textWrappingMode = TextWrappingModes.NoWrap;
                topLeftLbl.enableAutoSizing = true;
                topLeftLbl.fontSizeMin = 12.5f;
                topLeftLbl.fontSizeMax = 16f;
                SylvaTheme.SetLayout(topLeftLbl, -1, 24f, 1f);

                var topRightLbl = SylvaTheme.Label(topLine, font, rightTag, 13.5f, SylvaAnimeTheme.MutedInk, TextAlignmentOptions.MidlineRight);
                topRightLbl.textWrappingMode = TextWrappingModes.NoWrap;
                SylvaTheme.SetLayout(topRightLbl, 96f, 24f);

                // Bottom line: PA & NA pre->post (delta) + anomaly badge
                string flagSuffix = (!string.IsNullOrWhiteSpace(s.anomalyFlags) && !string.Equals(s.anomalyFlags.Trim(), "none", StringComparison.OrdinalIgnoreCase))
                    ? $"  ·  [{s.anomalyFlags.Trim()}]"
                    : "";
                string metricsText = $"PA {prePa}→{postPa} ({StudyDataRepository.FormatSignedInt(dPa)})   |   NA {preNa}→{postNa} ({StudyDataRepository.FormatSignedInt(dNa)}){flagSuffix}";
                var botLbl = SylvaTheme.Label(rowRt, font, metricsText, 14.5f, isSelected ? SylvaAnimeTheme.Ink : SylvaAnimeTheme.MutedInk, TextAlignmentOptions.MidlineLeft);
                botLbl.textWrappingMode = TextWrappingModes.NoWrap;
                botLbl.enableAutoSizing = true;
                botLbl.fontSizeMin = 11.5f;
                botLbl.fontSizeMax = 14.5f;
                SylvaTheme.SetLayout(botLbl, -1, 22f);
            }
        }

        // ---------------------------------------------------------------- AnimeSylva Visual Helpers

        private static readonly Color WarmGoldInk = new Color(0.58f, 0.43f, 0.17f, 1f);
        private static readonly Color WarmBrassAccent = new Color(0.62f, 0.45f, 0.21f, 1f);
        private static readonly Color MutedSlateBtn = new Color(0.32f, 0.40f, 0.37f, 1f);
        private static readonly Color InactiveOptionBg = new Color(0.92f, 0.91f, 0.85f, 1f);
        private static readonly Color IvoryText = new Color(0.98f, 0.97f, 0.93f, 1f);
        private static readonly Color SoftGlassText = new Color(0.84f, 0.90f, 0.86f, 1f);

        private static RectTransform CreateParchmentCard(Transform parent, string name, float width, float height)
        {
            RectTransform card = SylvaAnimeTheme.CreateOrnatePanel(parent, name, parchment: true);
            card.anchorMin = new Vector2(0.5f, 0.5f);
            card.anchorMax = new Vector2(0.5f, 0.5f);
            card.pivot = new Vector2(0.5f, 0.5f);
            card.anchoredPosition = Vector2.zero;
            card.sizeDelta = new Vector2(width, height);
            return card;
        }

        private static RectTransform CreateGoldDivider(Transform parent)
        {
            var wrap = SylvaTheme.Panel(parent, "GoldDivider", Color.clear);
            SylvaTheme.SetLayout(wrap, -1, 14f);

            var line = SylvaTheme.Panel(wrap, "Line", new Color(SylvaAnimeTheme.CelestialGold.r, SylvaAnimeTheme.CelestialGold.g, SylvaAnimeTheme.CelestialGold.b, 0.65f));
            line.anchorMin = new Vector2(0.04f, 0.5f);
            line.anchorMax = new Vector2(0.96f, 0.5f);
            line.sizeDelta = new Vector2(0f, 2f);

            Sprite diamond = SylvaAnimeTheme.GetIcon("Icon_WaypointDiamond");
            if (diamond != null)
            {
                var dGo = new GameObject("CenterDiamond", typeof(RectTransform), typeof(Image));
                dGo.transform.SetParent(wrap, false);
                var dRt = dGo.GetComponent<RectTransform>();
                dRt.anchorMin = new Vector2(0.5f, 0.5f);
                dRt.anchorMax = new Vector2(0.5f, 0.5f);
                dRt.sizeDelta = new Vector2(16f, 16f);
                var dImg = dGo.GetComponent<Image>();
                dImg.sprite = diamond;
                dImg.preserveAspect = true;
                dImg.color = SylvaAnimeTheme.CelestialGold;
                dImg.raycastTarget = false;
            }
            return wrap;
        }

        private static RectTransform CreatePortraitBadge(Transform parent, FairyMood mood, float size)
        {
            var holder = new GameObject("FairyPortraitBadge", typeof(RectTransform));
            holder.transform.SetParent(parent, false);
            var rt = holder.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(size, size);

            Sprite arc = SylvaAnimeTheme.GetFrame("Frame_BreathArc");
            if (arc != null)
            {
                var haloGo = new GameObject("Halo", typeof(RectTransform), typeof(Image));
                haloGo.transform.SetParent(rt, false);
                var hRt = haloGo.GetComponent<RectTransform>();
                SylvaTheme.Stretch(hRt);
                var hImg = haloGo.GetComponent<Image>();
                hImg.sprite = arc;
                hImg.preserveAspect = true;
                hImg.color = new Color(SylvaAnimeTheme.CelestialGold.r, SylvaAnimeTheme.CelestialGold.g, SylvaAnimeTheme.CelestialGold.b, 0.45f);
                hImg.raycastTarget = false;
            }

            var pGo = new GameObject("Portrait", typeof(RectTransform), typeof(Image));
            pGo.transform.SetParent(rt, false);
            var pRt = pGo.GetComponent<RectTransform>();
            SylvaTheme.Stretch(pRt, 4f);
            var pImg = pGo.GetComponent<Image>();
            Sprite portrait = SylvaAnimeTheme.GetFairyPortrait(mood);
            pImg.sprite = portrait;
            pImg.enabled = portrait != null;
            pImg.preserveAspect = true;
            pImg.raycastTarget = false;
            return rt;
        }

        private static RectTransform CreateSealBadge(Transform parent, RegulationPathId pathId, float size)
        {
            var go = new GameObject("BiomeSeal_" + pathId, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(size, size);
            var img = go.GetComponent<Image>();
            Sprite seal = SylvaAnimeTheme.GetPathSeal(pathId);
            img.sprite = seal;
            img.enabled = seal != null;
            img.preserveAspect = true;
            img.color = Color.white;
            img.raycastTarget = false;
            return rt;
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
