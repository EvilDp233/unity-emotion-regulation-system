using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EmoReg
{
    /// <summary>
    /// Tab-toggled ornate parchment Journey Journal (旅途手记).
    /// Displays the current biome seal, 4-act Gross emotion-regulation timeline with star status nodes,
    /// warm plain-Chinese Gross psychology explanations, Flower Fairy companion quotes, and path insight tip.
    /// Strictly disabled in Control_FreeRoam mode and logs journal_toggle telemetry cleanly.
    /// </summary>
    public sealed class JourneyJournalModal : MonoBehaviour
    {
        public bool IsOpen => isOpen;

        private TMP_FontAsset font;
        private MainQuestDirector director;
        private Action<bool> onOpenChanged;

        private GameObject rootObj;
        private RectTransform contentHost;
        private bool isBuilt;
        private bool isOpen;

        private static readonly Color WarmGoldInk = new Color(0.58f, 0.43f, 0.17f, 1f);
        private static readonly Color ActiveBorderColor = new Color(0.18f, 0.56f, 0.47f, 0.92f);

        public void Initialize(
            Transform parentCanvasRoot,
            TMP_FontAsset chineseFont,
            MainQuestDirector questDirector,
            Action<bool> openChangedCallback)
        {
            director = questDirector;
            onOpenChanged = openChangedCallback;
            font = chineseFont;
            if (font == null)
            {
                var reg = Resources.Load<AppConfigRegistry>("EmoReg/AppConfigRegistry");
                if (reg != null) font = reg.chineseFont;
            }

            if (!isBuilt)
            {
                BuildShell(parentCanvasRoot != null ? parentCanvasRoot : transform);
                isBuilt = true;
            }

            isOpen = false;
            if (rootObj != null) rootObj.SetActive(false);
        }

        public void Toggle()
        {
            SetOpen(!isOpen);
        }

        public void SetOpen(bool open)
        {
            if (open && director != null && director.IsControlMode)
            {
                return;
            }

            if (!isBuilt)
            {
                Initialize(transform, font, director, onOpenChanged);
            }

            bool changed = isOpen != open;
            isOpen = open;

            if (rootObj != null)
            {
                rootObj.SetActive(isOpen);
            }

            if (isOpen)
            {
                RefreshContent();
            }

            if (changed)
            {
                director?.RecordJournalToggle(isOpen);
                onOpenChanged?.Invoke(isOpen);
            }

            Canvas.ForceUpdateCanvases();
        }

        public void HideSilently()
        {
            isOpen = false;
            if (rootObj != null) rootObj.SetActive(false);
        }

        public void RefreshContent()
        {
            if (contentHost == null) return;

            for (int i = contentHost.childCount - 1; i >= 0; i--)
            {
                SafeDestroy(contentHost.GetChild(i).gameObject);
            }

            RegulationPathId pathId = director != null ? director.ActivePath : RegulationPathId.Happy_Maintain;
            QuestActDefinition[] acts = (director != null && director.Acts != null && director.Acts.Length > 0)
                ? director.Acts
                : MainQuestCatalog.GetActsForPath(pathId);

            int completedCount = director != null ? director.CompletedActCount : 0;
            int currentActIdx = director != null ? director.CurrentActIndex : 0;
            bool allDone = director != null && director.AllActsCompleted;

            // 1. Header Row: Biome Seal + Chapter Title + Fairy Portrait + Close Pill
            var headerRow = SylvaTheme.Panel(contentHost, "JournalHeader", Color.clear);
            SylvaTheme.HStack(headerRow.gameObject, 18f);
            SylvaTheme.SetLayout(headerRow, -1, 92f);

            var sealGo = new GameObject("BiomeSeal", typeof(RectTransform), typeof(Image));
            sealGo.transform.SetParent(headerRow, false);
            var sealImg = sealGo.GetComponent<Image>();
            sealImg.sprite = SylvaAnimeTheme.GetPathSeal(pathId);
            sealImg.preserveAspect = true;
            sealImg.color = Color.white;
            sealImg.raycastTarget = false;
            SylvaTheme.SetLayout(sealGo.GetComponent<RectTransform>(), 82f, 82f);

            var titleCol = SylvaTheme.Panel(headerRow, "HeaderTitleCol", Color.clear);
            SylvaTheme.VStack(titleCol.gameObject, 4f, 0, 4);
            SylvaTheme.SetLayout(titleCol, -1, 88f, 1f);

            string sealName = MainQuestCatalog.GetPathSealName(pathId);
            string chapterTitle = MainQuestCatalog.GetPathChapterTitle(pathId);
            string progressDesc = allDone
                ? $"◆ 全部 {acts.Length} 幕已完成 · 可随时在右上角进入后测"
                : $"当前进度：已完成 {completedCount} / {acts.Length} 幕  ·  按 [Tab] 随时收起";

            SylvaTheme.SetLayout(SylvaTheme.Label(titleCol, font, $"◆  林间旅途手记  ·  {sealName}", 18.5f, WarmGoldInk), -1, 24f);
            SylvaTheme.SetLayout(SylvaTheme.Label(titleCol, font, chapterTitle, 32f, SylvaAnimeTheme.Ink), -1, 40f);
            SylvaTheme.SetLayout(SylvaTheme.Label(titleCol, font, progressDesc, 17f, SylvaAnimeTheme.MutedInk), -1, 22f);

            // Companion mini portrait
            var portraitHolder = new GameObject("JournalFairyPortrait", typeof(RectTransform), typeof(Image));
            portraitHolder.transform.SetParent(headerRow, false);
            var pImg = portraitHolder.GetComponent<Image>();
            pImg.sprite = SylvaAnimeTheme.GetFairyPortrait(allDone ? FairyMood.Celebrate : FairyMood.Smile);
            pImg.preserveAspect = true;
            pImg.color = Color.white;
            pImg.raycastTarget = false;
            SylvaTheme.SetLayout(portraitHolder.GetComponent<RectTransform>(), 86f, 86f);

            var closeBtn = SylvaAnimeTheme.CreateAnimeButton(
                headerRow,
                font,
                "JournalCloseBtn",
                "收起 [Tab]",
                SylvaAnimeTheme.MeadowEmerald,
                SylvaAnimeTheme.IvoryText,
                18f,
                () => SetOpen(false));
            SylvaTheme.SetLayout(closeBtn, 128f, 48f);

            // Gold divider
            BuildGoldDivider(contentHost);

            // 2. 4-Act Timeline Cards
            Sprite doneSprite = SylvaAnimeTheme.GetIcon("Icon_QuestNodeDone");
            Sprite activeSprite = SylvaAnimeTheme.GetIcon("Icon_QuestNodeActive");
            Sprite pendingSprite = SylvaAnimeTheme.GetIcon("Icon_QuestNodePending");

            var timelineBox = SylvaTheme.Panel(contentHost, "ActTimelineList", Color.clear);
            SylvaTheme.VStack(timelineBox.gameObject, 10f, 0, 0);
            SylvaTheme.SetLayout(timelineBox, -1, 496f);

            for (int i = 0; i < acts.Length; i++)
            {
                QuestActDefinition act = acts[i];
                bool isDone = allDone || i < completedCount;
                bool isActive = !allDone && i == currentActIdx;

                Color cardBg = isActive
                    ? new Color(0.992f, 0.988f, 0.945f, 1f)
                    : (isDone ? SylvaAnimeTheme.ParchmentInset : new Color(0.935f, 0.928f, 0.885f, 0.82f));

                var row = SylvaTheme.Panel(timelineBox, $"ActCard_{i + 1}", cardBg);
                var outline = row.gameObject.AddComponent<Outline>();
                outline.effectColor = isActive
                    ? ActiveBorderColor
                    : (isDone
                        ? new Color(SylvaAnimeTheme.CelestialGold.r, SylvaAnimeTheme.CelestialGold.g, SylvaAnimeTheme.CelestialGold.b, 0.85f)
                        : new Color(0.66f, 0.65f, 0.58f, 0.45f));
                outline.effectDistance = isActive ? new Vector2(2f, -2f) : new Vector2(1.2f, -1.2f);
                SylvaTheme.HStack(row.gameObject, 16f, 18, 12);
                SylvaTheme.SetLayout(row, -1, 116f);

                // Left status column
                var statusCol = SylvaTheme.Panel(row, "StatusCol", Color.clear);
                SylvaTheme.VStack(statusCol.gameObject, 6f, 4, 8);
                SylvaTheme.SetLayout(statusCol, 74f, 92f);

                var nodeGo = new GameObject("NodeIcon", typeof(RectTransform), typeof(Image));
                nodeGo.transform.SetParent(statusCol, false);
                var nImg = nodeGo.GetComponent<Image>();
                nImg.sprite = isDone ? doneSprite : (isActive ? activeSprite : pendingSprite);
                nImg.preserveAspect = true;
                nImg.color = isDone || isActive ? Color.white : new Color(0.75f, 0.72f, 0.62f, 0.78f);
                nImg.raycastTarget = false;
                SylvaTheme.SetLayout(nodeGo.GetComponent<RectTransform>(), 34f, 34f);

                string stateTxt = isDone ? "已完成" : (isActive ? "进行中" : "待启程");
                Color stateCol = isDone ? WarmGoldInk : (isActive ? SylvaAnimeTheme.MeadowEmerald : SylvaAnimeTheme.MutedInk);
                SylvaTheme.SetLayout(SylvaTheme.Label(statusCol, font, stateTxt, 14.5f, stateCol, TextAlignmentOptions.Center), -1, 22f);

                // Right act details column
                var infoCol = SylvaTheme.Panel(row, "InfoCol", Color.clear);
                SylvaTheme.VStack(infoCol.gameObject, 4f, 0, 2);
                SylvaTheme.SetLayout(infoCol, -1, 92f, 1f);

                // Title + Gross Tag Pill row
                var topLine = SylvaTheme.Panel(infoCol, "ActTopLine", Color.clear);
                SylvaTheme.HStack(topLine.gameObject, 12f);
                SylvaTheme.SetLayout(topLine, -1, 30f);

                string titleText = $"第 {act.actRoman} 幕  ·  {act.actTitle}";
                SylvaTheme.SetLayout(SylvaTheme.Label(topLine, font, titleText, 21f, isDone || isActive ? SylvaAnimeTheme.Ink : SylvaAnimeTheme.MutedInk), -1, 28f, 1f);

                var grossPill = SylvaTheme.Panel(topLine, "GrossTagPill",
                    isActive ? SylvaAnimeTheme.MeadowEmerald : new Color(SylvaAnimeTheme.DeepGlass.r, SylvaAnimeTheme.DeepGlass.g, SylvaAnimeTheme.DeepGlass.b, isDone ? 0.90f : 0.62f));
                SylvaTheme.SetLayout(grossPill, 236f, 26f);
                var grossLbl = SylvaTheme.Label(grossPill, font, "Gross · " + act.grossStageTag, 14.5f, SylvaAnimeTheme.CelestialGold, TextAlignmentOptions.Center);
                SylvaTheme.Stretch(grossLbl.rectTransform, 4f);

                // Plain-Chinese Gross explanation
                string explain = string.IsNullOrEmpty(act.journalGrossExplain) ? act.shortObjective : act.journalGrossExplain;
                SylvaTheme.SetLayout(SylvaTheme.Label(infoCol, font, explain, 16.5f, SylvaAnimeTheme.MutedInk), -1, 26f);

                // Companion quote
                string quote = isDone
                    ? $"花精灵记录：「{act.completeDialogue}」"
                    : (isActive
                        ? $"花精灵低语：「{act.introDialogue}」"
                        : "花精灵留白：抵达这一幕时，我会把新的温暖感受记在这里。");
                Color quoteColor = isDone || isActive ? WarmGoldInk : new Color(0.55f, 0.58f, 0.54f, 0.85f);
                SylvaTheme.SetLayout(SylvaTheme.Label(infoCol, font, quote, 15.5f, quoteColor), -1, 24f);
            }

            // 3. Path Psychological Tip Card (Dark Emerald Glass for elegant contrast)
            var tipPanel = SylvaAnimeTheme.CreateOrnatePanel(contentHost, "GrossPsychologyTipCard", parchment: false);
            SylvaTheme.VStack(tipPanel.gameObject, 4f, 24, 14);
            SylvaTheme.SetLayout(tipPanel, -1, 108f);

            SylvaTheme.SetLayout(SylvaTheme.Label(tipPanel, font, "◆  Gross 情绪调节过程模型 · 心理小科普", 17f, SylvaAnimeTheme.CelestialGold), -1, 24f);
            SylvaTheme.SetLayout(SylvaTheme.Label(tipPanel, font, MainQuestCatalog.GetPathGrossTip(pathId), 17.5f, SylvaAnimeTheme.IvoryText), -1, 56f);

            Canvas.ForceUpdateCanvases();
        }

        private void BuildShell(Transform parent)
        {
            rootObj = new GameObject("JourneyJournalModalRoot", typeof(RectTransform));
            rootObj.transform.SetParent(parent, false);
            var rootRt = rootObj.GetComponent<RectTransform>();
            SylvaTheme.Stretch(rootRt);

            // Dim botanical veil (click backdrop to close)
            var veil = SylvaTheme.Panel(rootRt, "JournalVeil", new Color(0.04f, 0.09f, 0.085f, 0.68f));
            SylvaTheme.Stretch(veil);
            veil.GetComponent<Image>().raycastTarget = true;
            var bgBtn = veil.gameObject.AddComponent<Button>();
            bgBtn.transition = Selectable.Transition.None;
            bgBtn.onClick.AddListener(() => SetOpen(false));

            // Ornate Parchment Scroll Card
            RectTransform card = SylvaAnimeTheme.CreateOrnatePanel(rootRt, "JournalParchmentCard", parchment: true);
            card.anchorMin = new Vector2(0.5f, 0.5f);
            card.anchorMax = new Vector2(0.5f, 0.5f);
            card.pivot = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(1240f, 836f);
            card.anchoredPosition = Vector2.zero;
            card.GetComponent<Image>().raycastTarget = true; // Block click-through to veil

            contentHost = SylvaTheme.Panel(card, "JournalContentHost", Color.clear);
            SylvaTheme.Stretch(contentHost);
            SylvaTheme.VStack(contentHost.gameObject, 12f, 54, 40);
        }

        private static void BuildGoldDivider(Transform parent)
        {
            var wrap = SylvaTheme.Panel(parent, "GoldDivider", Color.clear);
            SylvaTheme.SetLayout(wrap, -1, 14f);

            var line = SylvaTheme.Panel(wrap, "Line", new Color(SylvaAnimeTheme.CelestialGold.r, SylvaAnimeTheme.CelestialGold.g, SylvaAnimeTheme.CelestialGold.b, 0.68f));
            line.anchorMin = new Vector2(0.02f, 0.5f);
            line.anchorMax = new Vector2(0.98f, 0.5f);
            line.sizeDelta = new Vector2(0f, 2f);

            Sprite dia = SylvaAnimeTheme.GetIcon("Icon_WaypointDiamond");
            if (dia != null)
            {
                var dGo = new GameObject("Diamond", typeof(RectTransform), typeof(Image));
                dGo.transform.SetParent(wrap, false);
                var dRt = dGo.GetComponent<RectTransform>();
                dRt.anchorMin = new Vector2(0.5f, 0.5f);
                dRt.anchorMax = new Vector2(0.5f, 0.5f);
                dRt.sizeDelta = new Vector2(16f, 16f);
                var dImg = dGo.GetComponent<Image>();
                dImg.sprite = dia;
                dImg.preserveAspect = true;
                dImg.color = Color.white;
                dImg.raycastTarget = false;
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
            if (rootObj != null)
            {
                SafeDestroy(rootObj);
                rootObj = null;
            }
        }
    }
}
