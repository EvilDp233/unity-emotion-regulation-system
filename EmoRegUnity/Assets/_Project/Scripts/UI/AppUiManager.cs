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
    /// Clean, layout-group-driven UI presenter for all screens in EmoRegUnity.
    /// Zero hard-coded pixel positioning; uses SylvaTheme and persists across scenes on AppBootstrap.
    /// </summary>
    public sealed class AppUiManager : MonoBehaviour
    {
        private AppFlowController flow;
        private TMP_FontAsset font;
        private Canvas canvas;
        private RectTransform screenRoot;
        private RectTransform modalRoot;

        // Live HUD references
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

        public void Initialize(AppFlowController owner, TMP_FontAsset chineseFont)
        {
            flow = owner;
            font = chineseFont;

            var canvasGo = new GameObject("EmoRegUiCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            screenRoot = SylvaTheme.Panel(canvas.transform, "ScreenRoot", Color.clear);
            SylvaTheme.Stretch(screenRoot);

            modalRoot = SylvaTheme.Panel(canvas.transform, "ModalRoot", Color.clear);
            SylvaTheme.Stretch(modalRoot);
            modalRoot.gameObject.SetActive(false);

            EnsureEventSystem();
        }

        private void EnsureEventSystem()
        {
            if (FindFirstObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            DontDestroyOnLoad(es);
        }

        private void ClearScreen()
        {
            for (int i = screenRoot.childCount - 1; i >= 0; i--)
            {
                Destroy(screenRoot.GetChild(i).gameObject);
            }
            hudSceneTitle = null;
            hudTimer = null;
            hudObjectiveTitle = null;
            hudObjectiveDetail = null;
            hudContextPrompt = null;
            hudFairyBubble = null;
            hudProgressFill = null;
            hudFairyBubbleCard = null;
        }

        public void CloseModal()
        {
            for (int i = modalRoot.childCount - 1; i >= 0; i--)
            {
                Destroy(modalRoot.GetChild(i).gameObject);
            }
            modalRoot.gameObject.SetActive(false);
        }

        public void RenderState(AppState state, SessionContext session, AppConfigRegistry registry)
        {
            CloseModal();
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
            if (hudFairyBubble == null || hudFairyBubbleCard == null) return;
            hudFairyBubble.text = "林间花精灵：「" + message + "」";
            hudFairyBubbleCard.SetActive(true);
            fairyBubbleHideTime = Time.unscaledTime + 7f;
        }

        public void UpdateRegulationHud(RegulationStageController stage)
        {
            if (stage == null || stage.ActiveKernel == null || hudTimer == null) return;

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

        public void ShowReflectionModal(string prompt, string[] choices, Action<int> onPick)
        {
            CloseModal();
            modalRoot.gameObject.SetActive(true);
            var veil = SylvaTheme.Panel(modalRoot, "ReflectionVeil", SylvaTheme.Veil);
            SylvaTheme.Stretch(veil);
            veil.GetComponent<Image>().raycastTarget = true;

            RectTransform card = CreateCenteredCard(veil, "ReflectionCard", 960f, 430f);
            SylvaTheme.VStack(card.gameObject, 18f, 42, 34);

            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, "花精灵手记 · 温暖锚点", 20f, SylvaTheme.Brass, TextAlignmentOptions.Center), -1, 30);
            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, prompt, 34f, SylvaTheme.Ink, TextAlignmentOptions.Center), -1, 70);

            var row = SylvaTheme.Panel(card, "ChoicesRow", Color.clear);
            SylvaTheme.HStack(row.gameObject, 20f);
            SylvaTheme.SetLayout(row, -1, 86);

            string[] options = (choices != null && choices.Length > 0)
                ? choices
                : new[] { "记住此刻这份柔和的感受", "允许自己一步一步慢慢来" };

            for (int i = 0; i < options.Length; i++)
            {
                int idx = i;
                Color btnCol = i % 2 == 0 ? SylvaTheme.Moss : SylvaTheme.Brass;
                var btn = SylvaTheme.ActionButton(row, font, "Choice_" + i, options[i], btnCol, SylvaTheme.Ivory, 24f, () =>
                {
                    CloseModal();
                    onPick?.Invoke(idx);
                });
                SylvaTheme.SetLayout(btn, -1, 82, 1f);
            }
        }

        public void ShowPauseModal(bool isFormal, Action onResume, Action onFinishEarly, Action onExitToMenu)
        {
            CloseModal();
            modalRoot.gameObject.SetActive(true);
            var veil = SylvaTheme.Panel(modalRoot, "PauseVeil", SylvaTheme.Veil);
            SylvaTheme.Stretch(veil);
            veil.GetComponent<Image>().raycastTarget = true;

            RectTransform card = CreateCenteredCard(veil, "PauseCard", 880f, 430f);
            SylvaTheme.VStack(card.gameObject, 18f, 40, 34);

            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, "已暂停体验", 38f, SylvaTheme.Ink, TextAlignmentOptions.Center), -1, 56);
            string tip = isFormal
                ? "正式研究模式提示：直接返回主菜单将丢弃本次未完成记录，不会写入正式实验 CSV。"
                : "答辩演示模式提示：你可以继续体验，或直接结束本阶段进入后测展示完整闭环。";
            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, tip, 23f, SylvaTheme.MutedInk, TextAlignmentOptions.Center), -1, 72);

            var row = SylvaTheme.Panel(card, "PauseActions", Color.clear);
            SylvaTheme.HStack(row.gameObject, 16f);
            SylvaTheme.SetLayout(row, -1, 68);

            SylvaTheme.SetLayout(SylvaTheme.ActionButton(row, font, "Resume", "继续体验", SylvaTheme.Moss, SylvaTheme.Ivory, 24f, () =>
            {
                CloseModal();
                onResume?.Invoke();
            }), -1, 66, 1f);

            if (onFinishEarly != null)
            {
                SylvaTheme.SetLayout(SylvaTheme.ActionButton(row, font, "FinishNow", "提前进入后测", SylvaTheme.Brass, SylvaTheme.Ivory, 24f, () =>
                {
                    CloseModal();
                    onFinishEarly?.Invoke();
                }), -1, 66, 1f);
            }

            SylvaTheme.SetLayout(SylvaTheme.ActionButton(row, font, "ExitMenu", "返回主菜单", SylvaTheme.MutedInk, SylvaTheme.Ivory, 24f, () =>
            {
                CloseModal();
                onExitToMenu?.Invoke();
            }), -1, 66, 1f);
        }

        private void DrawMainHub()
        {
            var veil = SylvaTheme.Panel(screenRoot, "HubVeil", new Color(0.05f, 0.11f, 0.09f, 0.34f));
            SylvaTheme.Stretch(veil);

            RectTransform card = CreateCenteredCard(screenRoot, "MainHubCard", 1180f, 700f);
            SylvaTheme.VStack(card.gameObject, 20f, 52, 44);

            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, "EMO-REG UNITY  /  本科毕业设计原型系统 v2.1", 20f, SylvaTheme.Brass, TextAlignmentOptions.Center), -1, 30);
            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, "情绪交互调控虚拟场景系统", 54f, SylvaTheme.Ink, TextAlignmentOptions.Center), -1, 74);
            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, "高兴 / 悲伤两类情绪 × 四条差异化调节路径 × PANAS 内嵌前后测 × 林间花精灵引导", 24f, SylvaTheme.MutedInk, TextAlignmentOptions.Center), -1, 46);

            var modesRow = SylvaTheme.Panel(card, "ModesRow", Color.clear);
            SylvaTheme.HStack(modesRow.gameObject, 22f);
            SylvaTheme.SetLayout(modesRow, -1, 255);

            BuildHubModeCard(modesRow, "正式研究体验", "知情同意与匿名编号 · 预设/模拟识别\nPANAS 前后测 · 完整三表 CSV 留存", "进入正式研究", SylvaTheme.Moss, () => flow.StartFormalSetup());
            BuildHubModeCard(modesRow, "答辩快捷演示", "直选任意情绪、识别方式与四条路径\n精简时长 · 绝不污染正式实验数据", "进入快捷演示", SylvaTheme.Brass, () => flow.StartDemoSetup());
            BuildHubModeCard(modesRow, "实验记录与导出", "查看本地正式会话总数与路径分布\n一键打开三表 CSV 所在目录", "查看实验记录", SylvaTheme.Ink, () => flow.OpenRecords());

            SylvaTheme.SetLayout(SylvaTheme.Label(card, font,
                "伦理与研究边界声明：本系统用于情绪觉察与交互调节场景研究，不收集姓名或学号，不构成医学诊断或专业心理治疗建议。",
                19f, SylvaTheme.MutedInk, TextAlignmentOptions.Center), -1, 46);

            if (!Application.isEditor)
            {
                var quitRow = SylvaTheme.Panel(card, "QuitRow", Color.clear);
                SylvaTheme.HStack(quitRow.gameObject, 12f, 380, 0);
                SylvaTheme.SetLayout(quitRow, -1, 52);
                SylvaTheme.SetLayout(SylvaTheme.ActionButton(quitRow, font, "Quit", "退出程序", SylvaTheme.MutedInk, SylvaTheme.Ivory, 22f, Application.Quit), -1, 50, 1f);
            }
        }

        private void BuildHubModeCard(Transform parent, string title, string desc, string btnText, Color accent, Action action)
        {
            var box = SylvaTheme.Panel(parent, title + "_Card", SylvaTheme.PaperInset);
            SylvaTheme.VStack(box.gameObject, 14f, 24, 24);
            SylvaTheme.SetLayout(box, -1, 245, 1f);

            SylvaTheme.SetLayout(SylvaTheme.Label(box, font, title, 30f, SylvaTheme.Ink, TextAlignmentOptions.Center), -1, 44);
            SylvaTheme.SetLayout(SylvaTheme.Label(box, font, desc, 20f, SylvaTheme.MutedInk, TextAlignmentOptions.Center), -1, 96);
            SylvaTheme.SetLayout(SylvaTheme.ActionButton(box, font, title + "_Btn", btnText, accent, SylvaTheme.Ivory, 23f, action), -1, 56);
        }

        private void DrawFormalSetup(SessionContext session)
        {
            RectTransform card = CreateCenteredCard(screenRoot, "FormalSetupCard", 1120f, 780f);
            SylvaTheme.VStack(card.gameObject, 16f, 48, 36);

            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, "正式研究模式 · 实验准备与知情同意", 38f, SylvaTheme.Ink), -1, 54);
            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, "仅使用匿名编号记录本次会话（sessions / panas_items / events 三表本地留存，不收集姓名或学号）。", 21f, SylvaTheme.MutedInk), -1, 36);

            // Participant ID input
            var idRow = SylvaTheme.Panel(card, "IdRow", Color.clear);
            SylvaTheme.HStack(idRow.gameObject, 16f);
            SylvaTheme.SetLayout(idRow, -1, 56);
            SylvaTheme.SetLayout(SylvaTheme.Label(idRow, font, "匿名被试编号：", 24f, SylvaTheme.Ink), 220f, 52);

            var inputBg = SylvaTheme.Panel(idRow, "ParticipantInput", SylvaTheme.PaperInset);
            inputBg.GetComponent<Image>().raycastTarget = true;
            SylvaTheme.SetLayout(inputBg, -1, 52, 1f);
            var inputField = inputBg.gameObject.AddComponent<TMP_InputField>();
            var textArea = SylvaTheme.Panel(inputBg, "TextArea", Color.clear);
            SylvaTheme.Stretch(textArea, 10f);
            var valText = SylvaTheme.Label(textArea, font, session.participantId, 24f, SylvaTheme.Ink);
            SylvaTheme.Stretch(valText.rectTransform);
            var phText = SylvaTheme.Label(textArea, font, "例如 P001（由主试分配）", 22f, SylvaTheme.MutedInk);
            SylvaTheme.Stretch(phText.rectTransform);
            inputField.textViewport = textArea;
            inputField.textComponent = valText;
            inputField.placeholder = phText;
            inputField.text = session.participantId;
            inputField.onValueChanged.AddListener(v => session.participantId = v);

            // Study Group
            var grpRow = SylvaTheme.Panel(card, "GroupRow", Color.clear);
            SylvaTheme.HStack(grpRow.gameObject, 16f);
            SylvaTheme.SetLayout(grpRow, -1, 56);
            SylvaTheme.SetLayout(SylvaTheme.Label(grpRow, font, "实验分组：", 24f, SylvaTheme.Ink), 220f, 52);
            SylvaTheme.SetLayout(SylvaTheme.ActionButton(grpRow, font, "ExpBtn", "实验组（四路径引导）",
                session.studyGroup == StudyGroup.Experimental ? SylvaTheme.Moss : SylvaTheme.MutedInk, SylvaTheme.Ivory, 22f,
                () => { session.studyGroup = StudyGroup.Experimental; flow.RefreshCurrentView(); }), -1, 52, 1f);
            SylvaTheme.SetLayout(SylvaTheme.ActionButton(grpRow, font, "CtrlBtn", "对照组（自由探索）",
                session.studyGroup == StudyGroup.Control ? SylvaTheme.Brass : SylvaTheme.MutedInk, SylvaTheme.Ivory, 22f,
                () => { session.studyGroup = StudyGroup.Control; flow.RefreshCurrentView(); }), -1, 52, 1f);

            // Recognition Mode
            var recRow = SylvaTheme.Panel(card, "RecRow", Color.clear);
            SylvaTheme.HStack(recRow.gameObject, 14f);
            SylvaTheme.SetLayout(recRow, -1, 56);
            SylvaTheme.SetLayout(SylvaTheme.Label(recRow, font, "情绪判定方式：", 24f, SylvaTheme.Ink), 220f, 52);
            SylvaTheme.SetLayout(SylvaTheme.ActionButton(recRow, font, "RecPreset", "预设输入",
                session.recognitionMode == RecognitionMode.Preset ? SylvaTheme.Moss : SylvaTheme.MutedInk, SylvaTheme.Ivory, 22f,
                () => { session.recognitionMode = RecognitionMode.Preset; flow.RefreshCurrentView(); }), -1, 52, 1f);
            SylvaTheme.SetLayout(SylvaTheme.ActionButton(recRow, font, "RecSim", "模拟识别（按编号可复现）",
                session.recognitionMode == RecognitionMode.Simulated ? SylvaTheme.Brass : SylvaTheme.MutedInk, SylvaTheme.Ivory, 22f,
                () => { session.recognitionMode = RecognitionMode.Simulated; flow.RefreshCurrentView(); }), -1, 52, 1f);
            SylvaTheme.SetLayout(SylvaTheme.ActionButton(recRow, font, "RecFace", "人脸接口（预留）",
                session.recognitionMode == RecognitionMode.WebcamFace ? SylvaTheme.Ink : SylvaTheme.MutedInk, SylvaTheme.Ivory, 20f,
                () => { session.recognitionMode = RecognitionMode.WebcamFace; flow.RefreshCurrentView(); }), -1, 52, 1f);

            // Consent toggle
            string consentCaption = (session.consentAccepted ? "[已勾选同意] " : "[  ] ") +
                                    "我已知晓本次研究目的、匿名本地记录方式及随时退出权利，且理解本系统不提供医疗诊断。";
            SylvaTheme.SetLayout(SylvaTheme.ActionButton(card, font, "ConsentBtn", consentCaption,
                session.consentAccepted ? SylvaTheme.Moss : SylvaTheme.PaperInset,
                session.consentAccepted ? SylvaTheme.Ivory : SylvaTheme.Ink, 21f,
                () => { session.consentAccepted = !session.consentAccepted; currentNotice = ""; flow.RefreshCurrentView(); }), -1, 66);

            if (!string.IsNullOrEmpty(currentNotice))
            {
                SylvaTheme.SetLayout(SylvaTheme.Label(card, font, currentNotice, 22f, SylvaTheme.AlertText, TextAlignmentOptions.Center), -1, 34);
            }

            var footer = SylvaTheme.Panel(card, "Footer", Color.clear);
            SylvaTheme.HStack(footer.gameObject, 20f);
            SylvaTheme.SetLayout(footer, -1, 66);
            SylvaTheme.SetLayout(SylvaTheme.ActionButton(footer, font, "BackHub", "返回主菜单", SylvaTheme.MutedInk, SylvaTheme.Ivory, 24f, () => flow.ReturnToMainHub()), -1, 62, 0.6f);
            SylvaTheme.SetLayout(SylvaTheme.ActionButton(footer, font, "NextRec", "下一步 · 情绪判定", SylvaTheme.Brass, SylvaTheme.Ivory, 25f, () =>
            {
                if (string.IsNullOrWhiteSpace(session.participantId) || !session.consentAccepted)
                {
                    currentNotice = "请填写匿名被试编号并勾选知情同意后再继续。";
                    flow.RefreshCurrentView();
                    return;
                }
                currentNotice = "";
                flow.EnterRecognitionStep();
            }), -1, 62, 1.4f);
        }

        private void DrawDemoSetup(SessionContext session, AppConfigRegistry registry)
        {
            RectTransform card = CreateCenteredCard(screenRoot, "DemoSetupCard", 1120f, 760f);
            SylvaTheme.VStack(card.gameObject, 16f, 48, 36);

            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, "答辩快捷演示模式（不写入正式研究数据）", 36f, SylvaTheme.Ink), -1, 52);
            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, "可自由选择模拟识别或直接进入四条调节路径之一，默认体验时长精简为 60 秒且支持随时跳过至后测。", 21f, SylvaTheme.MutedInk), -1, 40);

            var recRow = SylvaTheme.Panel(card, "DemoRecRow", Color.clear);
            SylvaTheme.HStack(recRow.gameObject, 16f);
            SylvaTheme.SetLayout(recRow, -1, 56);
            SylvaTheme.SetLayout(SylvaTheme.Label(recRow, font, "演示识别方式：", 23f, SylvaTheme.Ink), 210f, 52);
            SylvaTheme.SetLayout(SylvaTheme.ActionButton(recRow, font, "DemoPreset", "预设输入",
                session.recognitionMode == RecognitionMode.Preset ? SylvaTheme.Moss : SylvaTheme.MutedInk, SylvaTheme.Ivory, 22f,
                () => { session.recognitionMode = RecognitionMode.Preset; flow.RefreshCurrentView(); }), -1, 52, 1f);
            SylvaTheme.SetLayout(SylvaTheme.ActionButton(recRow, font, "DemoSim", "模拟识别动效",
                session.recognitionMode == RecognitionMode.Simulated ? SylvaTheme.Brass : SylvaTheme.MutedInk, SylvaTheme.Ivory, 22f,
                () => { session.recognitionMode = RecognitionMode.Simulated; flow.RefreshCurrentView(); }), -1, 52, 1f);

            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, "或直接选择目标场景立即体验（也可点下方走完整流程）：", 22f, SylvaTheme.Ink), -1, 34);

            var grid = SylvaTheme.Panel(card, "QuickPathRow", Color.clear);
            SylvaTheme.HStack(grid.gameObject, 14f);
            SylvaTheme.SetLayout(grid, -1, 160);
            RegulationPathId[] quickIds =
            {
                RegulationPathId.Happy_Maintain,
                RegulationPathId.Happy_CalmDown,
                RegulationPathId.Sad_ToCalm,
                RegulationPathId.Sad_ToPositive
            };
            for (int i = 0; i < quickIds.Length; i++)
            {
                RegulationRouteConfig route = registry.GetRoute(quickIds[i]);
                if (route == null) continue;
                RegulationRouteConfig captured = route;
                string caption = $"{route.displayName}\n{EmoRegLabels.EmotionZh(route.primaryEmotion)} → {route.regulationGoalLabel}";
                SylvaTheme.SetLayout(SylvaTheme.ActionButton(grid, font, "Quick_" + route.pathId, caption, route.accentColor, SylvaTheme.Ivory, 20f,
                    () => flow.StartDirectDemoScene(captured)), -1, 150, 1f);
            }

            var footer = SylvaTheme.Panel(card, "DemoFooter", Color.clear);
            SylvaTheme.HStack(footer.gameObject, 20f);
            SylvaTheme.SetLayout(footer, -1, 64);
            SylvaTheme.SetLayout(SylvaTheme.ActionButton(footer, font, "DemoBack", "返回主菜单", SylvaTheme.MutedInk, SylvaTheme.Ivory, 23f, () => flow.ReturnToMainHub()), -1, 60, 0.7f);
            SylvaTheme.SetLayout(SylvaTheme.ActionButton(footer, font, "DemoFullFlow", "按完整闭环演示（识别 → 前测 → 场景 → 后测）", SylvaTheme.Moss, SylvaTheme.Ivory, 23f, () => flow.EnterRecognitionStep()), -1, 60, 1.5f);
        }

        private void DrawRecognition(SessionContext session)
        {
            RectTransform card = CreateCenteredCard(screenRoot, "RecognitionCard", 1040f, 680f);
            SylvaTheme.VStack(card.gameObject, 18f, 48, 38);

            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, "步骤 1 · 情绪状态输入与识别模块（IEmotionRecognizer）", 34f, SylvaTheme.Ink), -1, 50);
            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, "当前识别模式：" + EmoRegLabels.RecognitionModeZh(session.recognitionMode), 22f, SylvaTheme.Brass), -1, 34);

            if (session.recognitionMode == RecognitionMode.Preset)
            {
                SylvaTheme.SetLayout(SylvaTheme.Label(card, font, "请选择当前核心情绪状态，系统将在 PANAS 前测后自动匹配对应的两条调节路径：", 22f, SylvaTheme.MutedInk), -1, 40);
                var row = SylvaTheme.Panel(card, "EmotionRow", Color.clear);
                SylvaTheme.HStack(row.gameObject, 24f);
                SylvaTheme.SetLayout(row, -1, 130);

                SylvaTheme.SetLayout(SylvaTheme.ActionButton(row, font, "PickHappy", "高兴（Happy）\n匹配：维持积极 / 逐步平复",
                    session.manualEmotionHint == EmotionCategory.Happy ? SylvaTheme.Brass : SylvaTheme.MutedInk, SylvaTheme.Ivory, 25f,
                    () => { session.manualEmotionHint = EmotionCategory.Happy; flow.RunRecognitionNow(); }), -1, 120, 1f);
                SylvaTheme.SetLayout(SylvaTheme.ActionButton(row, font, "PickSad", "悲伤（Sad）\n匹配：回归平静 / 转向积极",
                    session.manualEmotionHint == EmotionCategory.Sad ? SylvaTheme.Moss : SylvaTheme.MutedInk, SylvaTheme.Ivory, 25f,
                    () => { session.manualEmotionHint = EmotionCategory.Sad; flow.RunRecognitionNow(); }), -1, 120, 1f);
            }
            else if (session.recognitionMode == RecognitionMode.Simulated)
            {
                SylvaTheme.SetLayout(SylvaTheme.Label(card, font,
                    $"点击下方按钮运行模拟情绪判定（基于匿名编号「{session.participantId}」确定性生成，可复现演示，非真实人脸识别）：",
                    22f, SylvaTheme.MutedInk), -1, 56);
                SylvaTheme.SetLayout(SylvaTheme.ActionButton(card, font, "RunSimBtn", "运行模拟情绪识别", SylvaTheme.Brass, SylvaTheme.Ivory, 26f,
                    () => flow.RunRecognitionNow()), -1, 74);
            }
            else
            {
                SylvaTheme.SetLayout(SylvaTheme.Label(card, font,
                    "当前为预留的 WebcamFaceRecognizerStub 扩展接口。尚未接入实时摄像头权重模型，点击下方将展示安全回退契约并继续流程。",
                    22f, SylvaTheme.AlertText), -1, 68);
                SylvaTheme.SetLayout(SylvaTheme.ActionButton(card, font, "RunStubBtn", "测试接口桩并安全回退", SylvaTheme.Ink, SylvaTheme.Ivory, 24f,
                    () => flow.RunRecognitionNow()), -1, 68);
            }

            if (!string.IsNullOrEmpty(session.recognitionResult.providerId))
            {
                var box = SylvaTheme.Panel(card, "RecResultBox", SylvaTheme.PaperInset);
                SylvaTheme.VStack(box.gameObject, 8f, 24, 18);
                SylvaTheme.SetLayout(box, -1, 128);
                string summary = $"判定结果：{session.recognitionResult.EmotionDisplayName}（置信度 {session.recognitionResult.confidence:P0} · Provider: {session.recognitionResult.providerId}）";
                SylvaTheme.SetLayout(SylvaTheme.Label(box, font, summary, 25f, SylvaTheme.Ink), -1, 40);
                SylvaTheme.SetLayout(SylvaTheme.Label(box, font, session.recognitionResult.diagnosticNote, 20f, SylvaTheme.MutedInk), -1, 44);
            }

            var footer = SylvaTheme.Panel(card, "RecFooter", Color.clear);
            SylvaTheme.HStack(footer.gameObject, 20f);
            SylvaTheme.SetLayout(footer, -1, 64);
            SylvaTheme.SetLayout(SylvaTheme.ActionButton(footer, font, "RecBack", "返回主菜单", SylvaTheme.MutedInk, SylvaTheme.Ivory, 23f, () => flow.ReturnToMainHub()), -1, 60, 0.7f);
            var nextBtn = SylvaTheme.ActionButton(footer, font, "RecNext", "进入 PANAS 体验前自评（20 题）", SylvaTheme.Moss, SylvaTheme.Ivory, 24f,
                () => flow.ProceedFromRecognitionToPanasPre());
            nextBtn.interactable = !string.IsNullOrEmpty(session.recognitionResult.providerId);
            SylvaTheme.SetLayout(nextBtn, -1, 60, 1.4f);
        }

        private void DrawPanas(SessionContext session, PanasScaleConfig config, bool isPre)
        {
            config.EnsureValid();
            PanasSubmission submission = isPre ? session.preSurvey : session.postSurvey;

            RectTransform card = CreateCenteredCard(screenRoot, "PanasCard", 1220f, 880f);
            SylvaTheme.VStack(card.gameObject, 12f, 44, 30);

            string stageTitle = isPre ? "PANAS 情绪量表 · 体验前自评（前测）" : "PANAS 情绪量表 · 体验后自评（后测）";
            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, stageTitle, 36f, SylvaTheme.Ink, TextAlignmentOptions.Center), -1, 48);
            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, config.instructionText, 20f, SylvaTheme.MutedInk, TextAlignmentOptions.Center), -1, 34);

            // Top progress bar
            var progressBg = SylvaTheme.Panel(card, "ProgressBg", SylvaTheme.PaperInset);
            SylvaTheme.SetLayout(progressBg, -1, 24);
            var progressFill = SylvaTheme.Panel(progressBg, "ProgressFill", SylvaTheme.Moss);
            progressFill.anchorMin = Vector2.zero;
            progressFill.anchorMax = new Vector2((currentPanasPage + 1f) / PanasScaleConfig.PageCount, 1f);
            progressFill.offsetMin = Vector2.zero;
            progressFill.offsetMax = Vector2.zero;
            var progLabel = SylvaTheme.Label(progressBg, font, $"第 {currentPanasPage + 1} / {PanasScaleConfig.PageCount} 页", 17f, SylvaTheme.Ink, TextAlignmentOptions.Center);
            SylvaTheme.Stretch(progLabel.rectTransform);

            // 5 items on current page
            int startIndex = currentPanasPage * PanasScaleConfig.ItemsPerPage;
            for (int rowIdx = 0; rowIdx < PanasScaleConfig.ItemsPerPage; rowIdx++)
            {
                int itemIdx = startIndex + rowIdx;
                PanasItemDefinition item = config.items[itemIdx];
                bool isMissingHighlighted = highlightedMissingItems.Contains(itemIdx);

                Color rowColor = isMissingHighlighted
                    ? SylvaTheme.AlertHighlight
                    : (rowIdx % 2 == 0 ? SylvaTheme.PaperInset : SylvaTheme.Paper);

                var row = SylvaTheme.Panel(card, "PanasRow_" + item.index, rowColor);
                SylvaTheme.HStack(row.gameObject, 12f, 18, 10);
                SylvaTheme.SetLayout(row, -1, 86);

                string itemText = $"{item.index:00}. {item.label}";
                SylvaTheme.SetLayout(SylvaTheme.Label(row, font, itemText, 26f, isMissingHighlighted ? SylvaTheme.AlertText : SylvaTheme.Ink), 250f, 64);

                for (int score = 1; score <= 5; score++)
                {
                    int capturedScore = score;
                    bool selected = submission.answers[itemIdx] == score;
                    string caption = $"{score}\n{(score == 1 ? "几乎没有" : score == 2 ? "较少" : score == 3 ? "中等" : score == 4 ? "较强" : "非常强烈")}";
                    var scoreBtn = SylvaTheme.ActionButton(
                        row,
                        font,
                        $"Item_{item.index}_Score_{score}",
                        caption,
                        selected ? SylvaTheme.Brass : SylvaTheme.Moss,
                        SylvaTheme.Ivory,
                        18f,
                        () =>
                        {
                            submission.answers[itemIdx] = capturedScore;
                            highlightedMissingItems.Remove(itemIdx);
                            currentNotice = "";
                            flow.RefreshCurrentView();
                        });
                    SylvaTheme.SetLayout(scoreBtn, -1, 64, 1f);
                }
            }

            if (!string.IsNullOrEmpty(currentNotice))
            {
                SylvaTheme.SetLayout(SylvaTheme.Label(card, font, currentNotice, 21f, SylvaTheme.AlertText, TextAlignmentOptions.Center), -1, 32);
            }

            // Navigation row
            var nav = SylvaTheme.Panel(card, "PanasNav", Color.clear);
            SylvaTheme.HStack(nav.gameObject, 16f);
            SylvaTheme.SetLayout(nav, -1, 64);

            SylvaTheme.SetLayout(SylvaTheme.ActionButton(nav, font, "SurveyExit", "退出本次体验", SylvaTheme.MutedInk, SylvaTheme.Ivory, 21f,
                () => flow.ReturnToMainHub()), -1, 58, 0.7f);

            var prevBtn = SylvaTheme.ActionButton(nav, font, "PrevPage", "上一页", SylvaTheme.Ink, SylvaTheme.Ivory, 23f, () =>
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
            SylvaTheme.SetLayout(SylvaTheme.ActionButton(nav, font, "NextOrSubmit", lastPage ? "提交量表" : "下一页", SylvaTheme.Brass, SylvaTheme.Ivory, 24f, () =>
            {
                List<int> missing = submission.FindMissingIndicesForPage(currentPanasPage);
                if (missing.Count > 0)
                {
                    highlightedMissingItems.Clear();
                    foreach (int m in missing) highlightedMissingItems.Add(m);
                    currentNotice = $"本页尚有 {missing.Count} 题未作答（已标红高亮），请全部完成后继续。";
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

        private void DrawRouteSelection(SessionContext session, AppConfigRegistry registry)
        {
            RectTransform card = CreateCenteredCard(screenRoot, "RouteSelectCard", 1180f, 680f);
            SylvaTheme.VStack(card.gameObject, 18f, 48, 38);

            string emoZh = session.recognitionResult.EmotionDisplayName;
            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, $"步骤 3 · 匹配调节路径（识别状态：{emoZh}）", 36f, SylvaTheme.Ink), -1, 52);

            if (session.studyGroup == StudyGroup.Control)
            {
                SylvaTheme.SetLayout(SylvaTheme.Label(card, font, "当前分组为「自由探索对照组」，系统将进入对应的中性自然场景进行无结构化引导漫游。", 23f, SylvaTheme.MutedInk), -1, 54);
                RegulationRouteConfig ctrlRoute = registry.GetControlRouteForEmotion(session.recognitionResult.emotion);
                SylvaTheme.SetLayout(SylvaTheme.ActionButton(card, font, "EnterControl", "进入自由探索对照场景", SylvaTheme.Moss, SylvaTheme.Ivory, 26f,
                    () => flow.LaunchRegulationScene(ctrlRoute)), -1, 86);
                return;
            }

            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, $"系统已根据「{emoZh}」状态自动匹配以下两条情绪调节方向，请选择进入：", 22f, SylvaTheme.MutedInk), -1, 38);

            List<RegulationRouteConfig> matched = registry.GetRoutesForEmotion(session.recognitionResult.emotion);
            var row = SylvaTheme.Panel(card, "MatchedRoutesRow", Color.clear);
            SylvaTheme.HStack(row.gameObject, 24f);
            SylvaTheme.SetLayout(row, -1, 340);

            for (int i = 0; i < matched.Count; i++)
            {
                RegulationRouteConfig r = matched[i];
                var box = SylvaTheme.Panel(row, "RouteCard_" + r.pathId, SylvaTheme.PaperInset);
                SylvaTheme.VStack(box.gameObject, 14f, 28, 26);
                SylvaTheme.SetLayout(box, -1, 330, 1f);

                SylvaTheme.SetLayout(SylvaTheme.Label(box, font, $"{emoZh} → {r.regulationGoalLabel}", 22f, SylvaTheme.Brass), -1, 32);
                SylvaTheme.SetLayout(SylvaTheme.Label(box, font, r.displayName, 36f, SylvaTheme.Ink), -1, 48);
                SylvaTheme.SetLayout(SylvaTheme.Label(box, font, r.shortDescription + "\n\n" + r.resultFocusTitle, 20f, SylvaTheme.MutedInk), -1, 132);
                SylvaTheme.SetLayout(SylvaTheme.ActionButton(box, font, "Enter_" + r.pathId, "进入此调节场景", r.accentColor, SylvaTheme.Ivory, 24f,
                    () => flow.LaunchRegulationScene(r)), -1, 58);
            }
        }

        private void DrawRegulationHud(SessionContext session)
        {
            // Top-left chapter + timer
            var topLeft = SylvaTheme.Panel(screenRoot, "HudTopLeft", SylvaTheme.Glass);
            topLeft.anchorMin = new Vector2(0f, 1f);
            topLeft.anchorMax = new Vector2(0f, 1f);
            topLeft.pivot = new Vector2(0f, 1f);
            topLeft.anchoredPosition = new Vector2(28f, -24f);
            topLeft.sizeDelta = new Vector2(400f, 118f);
            SylvaTheme.VStack(topLeft.gameObject, 6f, 20, 14);

            string sceneTitle = session.activeRoute != null
                ? $"{session.activeRoute.displayName} · {session.activeRoute.regulationGoalLabel}"
                : "情绪调节场景";
            hudSceneTitle = SylvaTheme.Label(topLeft, font, sceneTitle, 24f, SylvaTheme.Gold);
            SylvaTheme.SetLayout(hudSceneTitle, -1, 36);
            hudTimer = SylvaTheme.Label(topLeft, font, "剩余时间  03:00", 22f, SylvaTheme.Ivory);
            SylvaTheme.SetLayout(hudTimer, -1, 32);

            // Top-right objective panel
            var topRight = SylvaTheme.Panel(screenRoot, "HudTopRight", SylvaTheme.Glass);
            topRight.anchorMin = new Vector2(1f, 1f);
            topRight.anchorMax = new Vector2(1f, 1f);
            topRight.pivot = new Vector2(1f, 1f);
            topRight.anchoredPosition = new Vector2(-28f, -24f);
            topRight.sizeDelta = new Vector2(440f, 185f);
            SylvaTheme.VStack(topRight.gameObject, 8f, 20, 16);

            hudObjectiveTitle = SylvaTheme.Label(topRight, font, "当前调节引导", 26f, SylvaTheme.Gold);
            SylvaTheme.SetLayout(hudObjectiveTitle, -1, 36);
            hudObjectiveDetail = SylvaTheme.Label(topRight, font, "跟随林间花精灵探索当前场景。", 19f, SylvaTheme.SoftText);
            SylvaTheme.SetLayout(hudObjectiveDetail, -1, 74);

            var progBg = SylvaTheme.Panel(topRight, "HudProgBg", new Color(1f, 1f, 1f, 0.16f));
            SylvaTheme.SetLayout(progBg, -1, 10);
            hudProgressFill = SylvaTheme.Panel(progBg, "HudProgFill", SylvaTheme.Gold);
            hudProgressFill.anchorMin = Vector2.zero;
            hudProgressFill.anchorMax = new Vector2(0f, 1f);
            hudProgressFill.offsetMin = Vector2.zero;
            hudProgressFill.offsetMax = Vector2.zero;

            // Fairy bubble (upper center)
            var bubble = SylvaTheme.Panel(screenRoot, "FairyBubble", SylvaTheme.Paper);
            bubble.anchorMin = new Vector2(0.5f, 1f);
            bubble.anchorMax = new Vector2(0.5f, 1f);
            bubble.pivot = new Vector2(0.5f, 1f);
            bubble.anchoredPosition = new Vector2(0f, -24f);
            bubble.sizeDelta = new Vector2(760f, 78f);
            hudFairyBubble = SylvaTheme.Label(bubble, font, "", 21f, SylvaTheme.Ink, TextAlignmentOptions.Center);
            SylvaTheme.Stretch(hudFairyBubble.rectTransform, 14f);
            hudFairyBubbleCard = bubble.gameObject;
            hudFairyBubbleCard.SetActive(false);

            // Bottom context bar + quick controls
            var bottom = SylvaTheme.Panel(screenRoot, "HudBottom", SylvaTheme.Glass);
            bottom.anchorMin = new Vector2(0.5f, 0f);
            bottom.anchorMax = new Vector2(0.5f, 0f);
            bottom.pivot = new Vector2(0.5f, 0f);
            bottom.anchoredPosition = new Vector2(0f, 24f);
            bottom.sizeDelta = new Vector2(960f, 96f);
            SylvaTheme.VStack(bottom.gameObject, 6f, 22, 12);

            hudContextPrompt = SylvaTheme.Label(bottom, font, "WASD 移动 · 右键拖动环视 · E 互动", 23f, SylvaTheme.Ivory, TextAlignmentOptions.Center);
            SylvaTheme.SetLayout(hudContextPrompt, -1, 36);
            SylvaTheme.SetLayout(SylvaTheme.Label(bottom, font, "WASD 移动  ·  Shift 跑步  ·  Space 跳跃  ·  右键拖动环视  ·  E / 鼠标左键互动  ·  Esc 暂停",
                17f, SylvaTheme.SoftText, TextAlignmentOptions.Center), -1, 26);

            // Demo-mode quick finish shortcut button
            if (session.runMode == RunMode.Demo)
            {
                var finishBtn = SylvaTheme.ActionButton(screenRoot, font, "DemoFinishBtn", "完成演示 → 进入后测", SylvaTheme.Brass, SylvaTheme.Ivory, 20f,
                    () => flow.FinishActiveStageEarly());
                var rt = finishBtn.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(1f, 0f);
                rt.anchorMax = new Vector2(1f, 0f);
                rt.pivot = new Vector2(1f, 0f);
                rt.anchoredPosition = new Vector2(-28f, 28f);
                rt.sizeDelta = new Vector2(240f, 52f);
            }
        }

        private void DrawResult(SessionContext session, AppConfigRegistry registry)
        {
            PanasScaleConfig config = registry.panasConfig;
            config.EnsureValid();
            int prePa = PanasScorer.ComputePositiveScore(session.preSurvey.answers, config);
            int preNa = PanasScorer.ComputeNegativeScore(session.preSurvey.answers, config);
            int postPa = PanasScorer.ComputePositiveScore(session.postSurvey.answers, config);
            int postNa = PanasScorer.ComputeNegativeScore(session.postSurvey.answers, config);
            string match = session.EvaluateEmotionPanasMatch(config);
            string interp = PanasScorer.BuildPathInterpretation(session.activeRoute, session.studyGroup, prePa, preNa, postPa, postNa, match);

            RectTransform card = CreateCenteredCard(screenRoot, "ResultCard", 1180f, 820f);
            SylvaTheme.VStack(card.gameObject, 16f, 48, 36);

            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, "情绪调节体验反馈报告", 42f, SylvaTheme.Ink, TextAlignmentOptions.Center), -1, 56);
            string meta = $"会话编号 {session.sessionId}  ·  匿名编号 {session.participantId}  ·  {EmoRegLabels.GroupZh(session.studyGroup)}  ·  路径：{(session.activeRoute != null ? session.activeRoute.displayName : session.selectedPathId.ToString())}";
            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, meta, 20f, SylvaTheme.Brass, TextAlignmentOptions.Center), -1, 34);

            DrawScoreBarRow(card, "积极情感 PA（10–50）", prePa, postPa, SylvaTheme.Brass);
            DrawScoreBarRow(card, "消极情感 NA（10–50）", preNa, postNa, SylvaTheme.Moss);

            var box = SylvaTheme.Panel(card, "InterpretationBox", SylvaTheme.PaperInset);
            SylvaTheme.VStack(box.gameObject, 8f, 24, 18);
            SylvaTheme.SetLayout(box, -1, 180);
            if (session.activeRoute != null)
            {
                SylvaTheme.SetLayout(SylvaTheme.Label(box, font, session.activeRoute.resultFocusTitle, 23f, SylvaTheme.Brass), -1, 34);
            }
            SylvaTheme.SetLayout(SylvaTheme.Label(box, font, interp, 20f, SylvaTheme.Ink), -1, 118);

            string statsLine = $"有效时长：{session.experienceElapsedSeconds:F1} 秒  ·  互动次数：{session.interactionCount}  ·  任务完成：{session.tasksCompleted}/{session.tasksTotal}  ·  数据质量标记：{session.BuildAnomalyFlags()}";
            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, statsLine, 19f, SylvaTheme.MutedInk, TextAlignmentOptions.Center), -1, 30);
            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, session.saveStatusMessage, 19f, session.savedToDisk ? SylvaTheme.Moss : SylvaTheme.MutedInk, TextAlignmentOptions.Center), -1, 32);

            var footer = SylvaTheme.Panel(card, "ResultFooter", Color.clear);
            SylvaTheme.HStack(footer.gameObject, 20f, 180, 0);
            SylvaTheme.SetLayout(footer, -1, 64);
            SylvaTheme.SetLayout(SylvaTheme.ActionButton(footer, font, "BackToMain", "完成并返回主菜单", SylvaTheme.Moss, SylvaTheme.Ivory, 24f,
                () => flow.ReturnToMainHub()), -1, 60, 1f);
        }

        private void DrawScoreBarRow(Transform parent, string title, int pre, int post, Color accent)
        {
            var row = SylvaTheme.Panel(parent, title + "_Row", SylvaTheme.PaperInset);
            SylvaTheme.HStack(row.gameObject, 18f, 22, 14);
            SylvaTheme.SetLayout(row, -1, 86);

            SylvaTheme.SetLayout(SylvaTheme.Label(row, font, title, 23f, SylvaTheme.Ink), 250f, 56);

            var barsCol = SylvaTheme.Panel(row, "Bars", Color.clear);
            SylvaTheme.VStack(barsCol.gameObject, 10f, 0, 8);
            SylvaTheme.SetLayout(barsCol, -1, 56, 1f);

            BuildSingleBar(barsCol, pre / 50f, SylvaTheme.MutedInk);
            BuildSingleBar(barsCol, post / 50f, accent);

            int delta = post - pre;
            SylvaTheme.SetLayout(SylvaTheme.Label(row, font, $"前测 {pre} → 后测 {post}\nΔ = {PanasScorer.Signed(delta)}", 22f, SylvaTheme.Ink, TextAlignmentOptions.MidlineRight), 240f, 56);
        }

        private void BuildSingleBar(Transform parent, float ratio, Color fillCol)
        {
            var bg = SylvaTheme.Panel(parent, "BarTrack", new Color(0.80f, 0.84f, 0.80f, 1f));
            SylvaTheme.SetLayout(bg, -1, 14);
            var fill = SylvaTheme.Panel(bg, "BarFill", fillCol);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(Mathf.Clamp01(ratio), 1f);
            fill.offsetMin = Vector2.zero;
            fill.offsetMax = Vector2.zero;
        }

        private void DrawRecords()
        {
            string dir = StoragePathProvider.GetFormalRecordsDirectory();
            List<SavedSessionSummary> summaries = StudyDataRepository.LoadSessionSummaries();

            RectTransform card = CreateCenteredCard(screenRoot, "RecordsCard", 1180f, 780f);
            SylvaTheme.VStack(card.gameObject, 14f, 44, 34);

            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, "本地实验数据记录（只读概览）", 36f, SylvaTheme.Ink), -1, 48);
            SylvaTheme.SetLayout(SylvaTheme.Label(card, font, $"正式数据目录：{dir}\n已保存正式会话总数：{summaries.Count} 条（三表：sessions.csv / panas_items.csv / events.csv）", 20f, SylvaTheme.MutedInk), -1, 58);

            var listPanel = SylvaTheme.Panel(card, "RecordsList", SylvaTheme.PaperInset);
            SylvaTheme.VStack(listPanel.gameObject, 8f, 18, 14);
            SylvaTheme.SetLayout(listPanel, -1, 430);

            if (summaries.Count == 0)
            {
                SylvaTheme.SetLayout(SylvaTheme.Label(listPanel, font, "暂无正式研究记录。完成一次「正式研究体验」后将自动落盘并在此显示。", 22f, SylvaTheme.MutedInk, TextAlignmentOptions.Center), -1, 80);
            }
            else
            {
                int shown = 0;
                for (int i = summaries.Count - 1; i >= 0 && shown < 8; i--, shown++)
                {
                    var s = summaries[i];
                    string line = $"{s.participantId} | {s.group} | {s.regulationPath} | PA:{s.prePa}->{s.postPa}({s.deltaPa}) | NA:{s.preNa}->{s.postNa}({s.deltaNa}) | 标记:{s.anomalyFlags}";
                    SylvaTheme.SetLayout(SylvaTheme.Label(listPanel, font, line, 19f, SylvaTheme.Ink), -1, 42);
                }
            }

            var footer = SylvaTheme.Panel(card, "RecordsFooter", Color.clear);
            SylvaTheme.HStack(footer.gameObject, 18f);
            SylvaTheme.SetLayout(footer, -1, 62);
            SylvaTheme.SetLayout(SylvaTheme.ActionButton(footer, font, "OpenDir", "打开数据文件夹", SylvaTheme.Brass, SylvaTheme.Ivory, 23f, () =>
            {
                System.IO.Directory.CreateDirectory(dir);
                Application.OpenURL("file://" + dir.Replace('\\', '/'));
            }), -1, 58, 1f);
            SylvaTheme.SetLayout(SylvaTheme.ActionButton(footer, font, "RecordsBack", "返回主菜单", SylvaTheme.Moss, SylvaTheme.Ivory, 23f,
                () => flow.ReturnToMainHub()), -1, 58, 1f);
        }

        private RectTransform CreateCenteredCard(Transform parent, string name, float width, float height)
        {
            var card = SylvaTheme.Panel(parent, name, SylvaTheme.Paper);
            card.anchorMin = new Vector2(0.5f, 0.5f);
            card.anchorMax = new Vector2(0.5f, 0.5f);
            card.pivot = new Vector2(0.5f, 0.5f);
            card.anchoredPosition = Vector2.zero;
            card.sizeDelta = new Vector2(width, height);
            return card;
        }
    }
}
