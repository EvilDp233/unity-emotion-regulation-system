using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EmoReg
{
    public enum EmotionChartMode
    {
        IndividualPrePost = 0,
        SessionTrend = 1,
        GroupComparison = 2
    }

    /// <summary>
    /// Pure-Unity 2x supersampled software-rasterized PANAS emotion chart presenter in warm AnimeSylva style.
    /// Zero external dependencies (Texture2D + RawImage + TextMeshProUGUI), SimHei-safe glyphs only,
    /// and safe for both PlayMode UI presentation and standalone EditMode validation tests.
    /// </summary>
    public sealed class EmotionChartView : MonoBehaviour
    {
        public Texture2D CurrentTexture => chartTexture;
        public EmotionChartMode CurrentMode => lastMode;

        // Backing texture dimensions (2x supersampled for crisp downsampling in RawImage)
        private int texWidth = 1200;
        private int texHeight = 600;
        private Texture2D chartTexture;
        private Color32[] pixelBuffer;
        private EmotionChartMode lastMode = EmotionChartMode.IndividualPrePost;

        // Visual hierarchy (created lazily so standalone AddComponent<EmotionChartView>() never fails)
        private RectTransform visualHost;
        private RawImage chartImage;
        private RectTransform labelLayer;
        private string customTitleOverride;

        // AnimeSylva chart palette
        private static readonly Color CardBgTop = new Color(0.980f, 0.966f, 0.918f, 1f);         // #FAF6EA
        private static readonly Color CardBgBottom = new Color(0.948f, 0.927f, 0.858f, 1f);      // #F2ECDB
        private static readonly Color PlotBgTint = new Color(0.965f, 0.945f, 0.886f, 1f);        // #F6F1E2
        private static readonly Color PositiveZoneWash = new Color(0.89f, 0.77f, 0.49f, 0.065f);
        private static readonly Color NegativeZoneWash = new Color(0.165f, 0.478f, 0.388f, 0.055f);
        private static readonly Color GoldBorder = new Color(0.890f, 0.769f, 0.490f, 0.85f);     // CelestialGold
        private static readonly Color GoldAccentSoft = new Color(0.890f, 0.769f, 0.490f, 0.10f);
        private static readonly Color EmeraldAccentSoft = new Color(0.165f, 0.478f, 0.388f, 0.08f);
        private static readonly Color GridLineColor = new Color(0.73f, 0.70f, 0.61f, 0.46f);
        private static readonly Color AxisLineColor = new Color(0.32f, 0.43f, 0.40f, 0.68f);
        private static readonly Color ZeroBaselineColor = new Color(0.18f, 0.31f, 0.29f, 0.78f);

        // PA (warm gold/amber)
        private static readonly Color PaPreTop = new Color(0.875f, 0.776f, 0.553f, 1f);
        private static readonly Color PaPreBottom = new Color(0.765f, 0.635f, 0.384f, 1f);
        private static readonly Color PaPreBorder = new Color(0.635f, 0.498f, 0.243f, 1f);
        private static readonly Color PaPostTop = new Color(0.796f, 0.584f, 0.212f, 1f);
        private static readonly Color PaPostBottom = new Color(0.616f, 0.420f, 0.133f, 1f);
        private static readonly Color PaPostBorder = new Color(0.478f, 0.318f, 0.086f, 1f);
        private static readonly Color PaLineColor = new Color(0.725f, 0.494f, 0.145f, 1f);
        private static readonly Color PaHaloColor = new Color(0.890f, 0.769f, 0.490f, 0.42f);
        private static readonly Color PaBadgeFill = new Color(0.976f, 0.937f, 0.835f, 0.96f);
        private static readonly Color PaInk = new Color(0.545f, 0.369f, 0.114f, 1f);

        // NA (meadow emerald)
        private static readonly Color NaPreTop = new Color(0.553f, 0.737f, 0.675f, 1f);
        private static readonly Color NaPreBottom = new Color(0.416f, 0.616f, 0.549f, 1f);
        private static readonly Color NaPreBorder = new Color(0.282f, 0.475f, 0.416f, 1f);
        private static readonly Color NaPostTop = new Color(0.192f, 0.525f, 0.431f, 1f);
        private static readonly Color NaPostBottom = new Color(0.125f, 0.380f, 0.306f, 1f);
        private static readonly Color NaPostBorder = new Color(0.086f, 0.282f, 0.227f, 1f);
        private static readonly Color NaLineColor = new Color(0.165f, 0.478f, 0.388f, 1f);
        private static readonly Color NaHaloColor = new Color(0.165f, 0.478f, 0.388f, 0.30f);
        private static readonly Color NaBadgeFill = new Color(0.875f, 0.941f, 0.918f, 0.96f);
        private static readonly Color NaInk = new Color(0.110f, 0.345f, 0.278f, 1f);

        // Placeholders & highlights
        private static readonly Color PlaceholderFill = new Color(0.890f, 0.875f, 0.820f, 0.42f);
        private static readonly Color PlaceholderStroke = new Color(0.580f, 0.545f, 0.445f, 0.68f);
        private static readonly Color SelectedRingColor = new Color(0.950f, 0.815f, 0.455f, 0.95f);
        private static readonly Color ArrowGoldColor = new Color(0.640f, 0.430f, 0.140f, 0.92f);
        private static readonly Color ArrowEmeraldColor = new Color(0.145f, 0.440f, 0.355f, 0.92f);

        /// <summary>
        /// Configures the backing texture pixel dimensions (default 1200x600 for 2x supersampling).
        /// </summary>
        public void ConfigureResolution(int width, int height)
        {
            texWidth = Mathf.Clamp(width, 600, 1600);
            texHeight = Mathf.Clamp(height, 300, 960);
        }

        /// <summary>
        /// Renders the specified chart mode into a 2x supersampled Texture2D and updates paired TMP labels.
        /// Safe in both PlayMode and EditMode tests, including standalone GameObjects without pre-built UI children.
        /// </summary>
        public Texture2D RenderChart(
            EmotionChartMode mode,
            IReadOnlyList<SavedSessionSummary> sessions,
            int selectedIndex,
            TMP_FontAsset font)
        {
            lastMode = mode;
            font = ResolveFont(font);

            EnsureVisualHierarchy();
            EnsureTextureAndBuffer();
            ClearLabels();

            DrawCardBackdrop();

            int count = sessions != null ? sessions.Count : 0;
            int clampedIndex = count > 0 ? Mathf.Clamp(selectedIndex, 0, count - 1) : -1;

            switch (mode)
            {
                case EmotionChartMode.IndividualPrePost:
                    RenderIndividualPrePost(sessions, clampedIndex, font);
                    break;
                case EmotionChartMode.SessionTrend:
                    RenderSessionTrend(sessions, clampedIndex, font);
                    break;
                case EmotionChartMode.GroupComparison:
                    RenderGroupComparison(sessions, font);
                    break;
                default:
                    RenderIndividualPrePost(sessions, clampedIndex, font);
                    break;
            }

            chartTexture.SetPixels32(pixelBuffer);
            chartTexture.Apply(false, false);

            if (chartImage != null)
            {
                chartImage.texture = chartTexture;
                chartImage.color = Color.white;
            }

            return chartTexture;
        }

        /// <summary>
        /// Compact helper for DrawResult(): renders a single completed session's Pre vs Post PA & NA bar chart.
        /// </summary>
        public Texture2D RenderSingleSessionPrePost(
            int prePa,
            int postPa,
            int preNa,
            int postNa,
            string title,
            TMP_FontAsset font)
        {
            var single = new[]
            {
                new SavedSessionSummary
                {
                    participantId = "当前体验",
                    group = "experimental",
                    regulationPath = "",
                    prePa = prePa.ToString(CultureInfo.InvariantCulture),
                    postPa = postPa.ToString(CultureInfo.InvariantCulture),
                    deltaPa = (postPa - prePa).ToString(CultureInfo.InvariantCulture),
                    preNa = preNa.ToString(CultureInfo.InvariantCulture),
                    postNa = postNa.ToString(CultureInfo.InvariantCulture),
                    deltaNa = (postNa - preNa).ToString(CultureInfo.InvariantCulture),
                    anomalyFlags = "none"
                }
            };

            customTitleOverride = title;
            try
            {
                return RenderChart(EmotionChartMode.IndividualPrePost, single, 0, font);
            }
            finally
            {
                customTitleOverride = null;
            }
        }

        private void OnDestroy()
        {
            if (chartTexture != null)
            {
                SafeDestroy(chartTexture);
                chartTexture = null;
            }
            pixelBuffer = null;
        }

        // -------------------------------------------------------------------
        // Mode 1: IndividualPrePost (10-50 scale paired Pre/Post PA & NA bars)
        // -------------------------------------------------------------------

        private void RenderIndividualPrePost(
            IReadOnlyList<SavedSessionSummary> sessions,
            int selectedIndex,
            TMP_FontAsset font)
        {
            const float plotL = 0.105f;
            const float plotR = 0.955f;
            const float plotB = 0.175f;
            const float plotT = 0.700f;

            // Plot inset panel
            FillRoundedRectNorm(plotL, plotB, plotR, plotT, 12f, PlotBgTint, PlotBgTint, 1.5f, new Color(0.82f, 0.78f, 0.67f, 0.7f));

            // 10..50 gridlines & Y ticks
            for (int tick = 10; tick <= 50; tick += 10)
            {
                float tv = Mathf.Lerp(plotB, plotT, (tick - 10f) / 40f);
                bool isBase = tick == 10;
                if (isBase)
                {
                    DrawLineAANorm(plotL, tv, plotR, tv, 2.4f, AxisLineColor);
                }
                else
                {
                    DrawDashedLineAANorm(plotL + 0.005f, tv, plotR - 0.005f, tv, 1.8f, 10f, 8f, GridLineColor);
                }

                CreateLabel(
                    font,
                    tick.ToString(CultureInfo.InvariantCulture),
                    0.025f, tv - 0.032f, plotL - 0.014f, tv + 0.032f,
                    15f, SylvaAnimeTheme.MutedInk, TextAlignmentOptions.MidlineRight, false);
            }

            // Y axis vertical line & caption
            DrawLineAANorm(plotL, plotB, plotL, plotT, 2.2f, AxisLineColor);
            CreateLabel(font, "分值", 0.018f, plotT + 0.008f, plotL + 0.015f, plotT + 0.058f, 14f, SylvaAnimeTheme.MutedInk, TextAlignmentOptions.MidlineLeft, false);

            // Empty state (n == 0)
            if (sessions == null || sessions.Count == 0 || selectedIndex < 0)
            {
                CreateLabel(
                    font,
                    "◆ 个人 PANAS 前后测对比（10–50 分）",
                    0.035f, 0.865f, 0.65f, 0.955f,
                    19f, SylvaAnimeTheme.Ink, TextAlignmentOptions.MidlineLeft, true, FontStyles.Bold);

                DrawLegendPair(font, "前测", PaPreTop, "后测", PaPostTop);

                // Subtle dashed placeholder bars so empty card looks intentional and textured
                DrawDashedRoundedRectNorm(0.215f, plotB + 0.012f, 0.305f, 0.44f, 8f, 2.2f, 10f, 8f, PlaceholderFill, PlaceholderStroke);
                DrawDashedRoundedRectNorm(0.355f, plotB + 0.012f, 0.445f, 0.54f, 8f, 2.2f, 10f, 8f, PlaceholderFill, PlaceholderStroke);
                DrawDashedRoundedRectNorm(0.625f, plotB + 0.012f, 0.715f, 0.49f, 8f, 2.2f, 10f, 8f, PlaceholderFill, PlaceholderStroke);
                DrawDashedRoundedRectNorm(0.765f, plotB + 0.012f, 0.855f, 0.36f, 8f, 2.2f, 10f, 8f, PlaceholderFill, PlaceholderStroke);

                // Soft centered callout card
                FillRoundedRectNorm(0.24f, 0.35f, 0.82f, 0.58f, 14f, CardBgTop, CardBgBottom, 2.2f, GoldBorder);
                CreateLabel(
                    font,
                    "◆ 暂无正式实验会话\n完成一次「正式研究体验」后，此处将自动呈现 PA / NA 前后测柱状图与变化量。",
                    0.26f, 0.36f, 0.80f, 0.57f,
                    17f, SylvaAnimeTheme.MutedInk, TextAlignmentOptions.Center, false, FontStyles.Normal, wrap: true);

                CreateLabel(font, "积极情感 PA（10–50）", 0.16f, 0.035f, 0.50f, 0.11f, 16f, PaInk, TextAlignmentOptions.Center, false);
                CreateLabel(font, "消极情感 NA（10–50）", 0.57f, 0.035f, 0.91f, 0.11f, 16f, NaInk, TextAlignmentOptions.Center, false);
                return;
            }

            SavedSessionSummary s = sessions[selectedIndex];
            StudyDataRepository.ResolveSessionScores(s, out int prePa, out int postPa, out int deltaPa, out int preNa, out int postNa, out int deltaNa);

            string pid = string.IsNullOrWhiteSpace(s.participantId) ? $"#{selectedIndex + 1}" : s.participantId.Trim();
            string grpZh = StudyDataRepository.FormatShortGroupLabel(s);
            string pathZh = StudyDataRepository.FormatShortPathLabel(s.regulationPath);
            string titleText = !string.IsNullOrWhiteSpace(customTitleOverride)
                ? customTitleOverride
                : $"◆ 个人前后测 · {pid}（{grpZh} · {pathZh}）";

            CreateLabel(
                font,
                titleText,
                0.035f, 0.865f, 0.665f, 0.958f,
                19f, SylvaAnimeTheme.Ink, TextAlignmentOptions.MidlineLeft, true, FontStyles.Bold);

            // Header legend: Pre (light) vs Post (rich) for both series
            DrawLegendFourCompact(font);

            // Subtle tinted cluster halos behind PA (left) and NA (right)
            FillRoundedRectNorm(0.145f, plotB + 0.008f, 0.515f, plotT - 0.008f, 10f, GoldAccentSoft, GoldAccentSoft, 0f, Color.clear);
            FillRoundedRectNorm(0.555f, plotB + 0.008f, 0.925f, plotT - 0.008f, 10f, EmeraldAccentSoft, EmeraldAccentSoft, 0f, Color.clear);

            // Draw PA paired bars
            DrawPrePostCluster(
                font,
                clusterCenterU: 0.330f,
                preCenterU: 0.258f,
                postCenterU: 0.402f,
                barWidthU: 0.092f,
                plotB: plotB,
                plotT: plotT,
                preVal: prePa,
                postVal: postPa,
                deltaVal: deltaPa,
                preTop: PaPreTop,
                preBot: PaPreBottom,
                preBorder: PaPreBorder,
                postTop: PaPostTop,
                postBot: PaPostBottom,
                postBorder: PaPostBorder,
                arrowCol: ArrowGoldColor,
                badgeFill: PaBadgeFill,
                badgeBorder: PaPostBorder,
                badgeInk: PaInk,
                badgePrefix: "PA 变化",
                axisTitle: "积极情感 PA（10–50）");

            // Draw NA paired bars
            DrawPrePostCluster(
                font,
                clusterCenterU: 0.740f,
                preCenterU: 0.668f,
                postCenterU: 0.812f,
                barWidthU: 0.092f,
                plotB: plotB,
                plotT: plotT,
                preVal: preNa,
                postVal: postNa,
                deltaVal: deltaNa,
                preTop: NaPreTop,
                preBot: NaPreBottom,
                preBorder: NaPreBorder,
                postTop: NaPostTop,
                postBot: NaPostBottom,
                postBorder: NaPostBorder,
                arrowCol: ArrowEmeraldColor,
                badgeFill: NaBadgeFill,
                badgeBorder: NaPostBorder,
                badgeInk: NaInk,
                badgePrefix: "NA 变化",
                axisTitle: "消极情感 NA（10–50）");
        }

        private void DrawPrePostCluster(
            TMP_FontAsset font,
            float clusterCenterU,
            float preCenterU,
            float postCenterU,
            float barWidthU,
            float plotB,
            float plotT,
            int preVal,
            int postVal,
            int deltaVal,
            Color preTop,
            Color preBot,
            Color preBorder,
            Color postTop,
            Color postBot,
            Color postBorder,
            Color arrowCol,
            Color badgeFill,
            Color badgeBorder,
            Color badgeInk,
            string badgePrefix,
            string axisTitle)
        {
            float clampedPre = Mathf.Clamp(preVal, 10, 50);
            float clampedPost = Mathf.Clamp(postVal, 10, 50);
            float minVisV = 12f / texHeight;

            float preTopV = Mathf.Max(plotB + minVisV, Mathf.Lerp(plotB, plotT, (clampedPre - 10f) / 40f));
            float postTopV = Mathf.Max(plotB + minVisV, Mathf.Lerp(plotB, plotT, (clampedPost - 10f) / 40f));

            float halfW = barWidthU * 0.5f;
            FillTopRoundedBarNorm(preCenterU - halfW, plotB, preCenterU + halfW, preTopV, 10f, preTop, preBot, preBorder, upward: true);
            FillTopRoundedBarNorm(postCenterU - halfW, plotB, postCenterU + halfW, postTopV, 10f, postTop, postBot, postBorder, upward: true);

            // Directional change arrow cleanly positioned in the gap between Pre and Post bars
            float arrowX0 = preCenterU + halfW + 0.008f;
            float arrowX1 = postCenterU - halfW - 0.008f;
            float arrowY0 = Mathf.Clamp(preTopV - 0.025f, plotB + 0.055f, plotT - 0.045f);
            float arrowY1 = Mathf.Clamp(postTopV - 0.025f, plotB + 0.055f, plotT - 0.045f);
            DrawArrowNorm(arrowX0, arrowY0, arrowX1, arrowY1, 3.6f, 12f, arrowCol);

            // Numeric bar labels directly above each bar (guaranteed below delta badge band [0.784..0.850])
            CreateLabel(
                font,
                preVal.ToString(CultureInfo.InvariantCulture),
                preCenterU - 0.055f, preTopV + 0.006f, preCenterU + 0.055f, preTopV + 0.060f,
                18f, SylvaAnimeTheme.Ink, TextAlignmentOptions.Center, true, FontStyles.Bold);

            CreateLabel(
                font,
                postVal.ToString(CultureInfo.InvariantCulture),
                postCenterU - 0.055f, postTopV + 0.006f, postCenterU + 0.055f, postTopV + 0.060f,
                18f, badgeInk, TextAlignmentOptions.Center, true, FontStyles.Bold);

            // Delta callout pill cleanly centered in top callout band [0.784..0.852]
            float badgeL = clusterCenterU - 0.132f;
            float badgeR = clusterCenterU + 0.132f;
            FillRoundedRectNorm(badgeL, 0.784f, badgeR, 0.850f, 16f, badgeFill, badgeFill, 2.0f, badgeBorder);

            string dirGlyph = deltaVal > 0 ? "↑" : (deltaVal < 0 ? "↓" : "→");
            string deltaStr = StudyDataRepository.FormatSignedInt(deltaVal);
            CreateLabel(
                font,
                $"{badgePrefix}  {deltaStr} {dirGlyph}",
                badgeL + 0.006f, 0.784f, badgeR - 0.006f, 0.850f,
                16.5f, badgeInk, TextAlignmentOptions.Center, true, FontStyles.Bold);

            // X sub-labels & group caption
            CreateLabel(font, "前测", preCenterU - 0.055f, 0.106f, preCenterU + 0.055f, 0.166f, 15.5f, SylvaAnimeTheme.MutedInk, TextAlignmentOptions.Center, false);
            CreateLabel(font, "后测", postCenterU - 0.055f, 0.106f, postCenterU + 0.055f, 0.166f, 15.5f, badgeInk, TextAlignmentOptions.Center, false, FontStyles.Bold);
            CreateLabel(font, axisTitle, clusterCenterU - 0.175f, 0.032f, clusterCenterU + 0.175f, 0.102f, 16.5f, SylvaAnimeTheme.Ink, TextAlignmentOptions.Center, true, FontStyles.Bold);
        }

        // -------------------------------------------------------------------
        // Mode 2: SessionTrend (Chronological ΔPA & ΔNA line chart)
        // -------------------------------------------------------------------

        private void RenderSessionTrend(
            IReadOnlyList<SavedSessionSummary> sessions,
            int selectedIndex,
            TMP_FontAsset font)
        {
            const float plotL = 0.110f;
            const float plotR = 0.950f;
            const float plotB = 0.185f;
            const float plotT = 0.795f;
            float zeroV = (plotB + plotT) * 0.5f;

            int n = sessions != null ? sessions.Count : 0;

            CreateLabel(
                font,
                n > 0 ? $"◆ 历次会话情绪变化趋势（共 {n} 次正式会话）" : "◆ 历次会话情绪变化趋势（ΔPA / ΔNA）",
                0.035f, 0.865f, 0.65f, 0.958f,
                19f, SylvaAnimeTheme.Ink, TextAlignmentOptions.MidlineLeft, true, FontStyles.Bold);

            DrawLegendPair(font, "ΔPA 积极变化", PaLineColor, "ΔNA 消极变化", NaLineColor);

            // Plot background + subtle positive/negative washes
            FillRoundedRectNorm(plotL, plotB, plotR, plotT, 12f, PlotBgTint, PlotBgTint, 1.5f, new Color(0.82f, 0.78f, 0.67f, 0.7f));
            FillRectNorm(plotL + 0.004f, zeroV, plotR - 0.004f, plotT - 0.004f, PositiveZoneWash);
            FillRectNorm(plotL + 0.004f, plotB + 0.004f, plotR - 0.004f, zeroV, NegativeZoneWash);

            // Compute symmetric Y range
            float maxAbs = 0f;
            var dpaVals = new float[n];
            var dnaVals = new float[n];
            for (int i = 0; i < n; i++)
            {
                dpaVals[i] = StudyDataRepository.ParseFloatMetric(sessions[i].deltaPa, 0f);
                dnaVals[i] = StudyDataRepository.ParseFloatMetric(sessions[i].deltaNa, 0f);
                maxAbs = Mathf.Max(maxAbs, Mathf.Max(Mathf.Abs(dpaVals[i]), Mathf.Abs(dnaVals[i])));
            }

            ComputeSymmetricAxis(maxAbs, out float yMax, out float yStep);
            DrawSymmetricYAxis(font, plotL, plotR, plotB, plotT, yMax, yStep, "Δ 分值");

            // Empty state (n == 0)
            if (n == 0)
            {
                // Faint illustrative wave across zero baseline so texture is non-uniform and visually balanced
                DrawDashedLineAANorm(plotL + 0.06f, zeroV + 0.06f, plotR - 0.06f, zeroV + 0.14f, 2.2f, 12f, 10f, new Color(PaLineColor.r, PaLineColor.g, PaLineColor.b, 0.25f));
                DrawDashedLineAANorm(plotL + 0.06f, zeroV - 0.04f, plotR - 0.06f, zeroV - 0.13f, 2.2f, 12f, 10f, new Color(NaLineColor.r, NaLineColor.g, NaLineColor.b, 0.25f));

                FillRoundedRectNorm(0.24f, 0.36f, 0.82f, 0.60f, 14f, CardBgTop, CardBgBottom, 2.2f, GoldBorder);
                CreateLabel(
                    font,
                    "◆ 暂无历次趋势数据\n累计完成正式研究会话后，将按时间顺序自动绘制 ΔPA 与 ΔNA 变化曲线。",
                    0.26f, 0.37f, 0.80f, 0.59f,
                    17f, SylvaAnimeTheme.MutedInk, TextAlignmentOptions.Center, false, FontStyles.Normal, wrap: true);
                return;
            }

            // Single-point graceful centered callout (n == 1)
            if (n == 1)
            {
                float cx = (plotL + plotR) * 0.5f;
                float paV = MapSymmetricY(dpaVals[0], yMax, plotB, plotT);
                float naV = MapSymmetricY(dnaVals[0], yMax, plotB, plotT);

                // Subtle vertical guide & horizontal projection lines
                DrawDashedLineAANorm(cx, plotB + 0.01f, cx, plotT - 0.01f, 1.8f, 8f, 8f, GridLineColor);
                DrawDashedLineAANorm(plotL + 0.01f, paV, cx, paV, 1.6f, 8f, 8f, new Color(PaLineColor.r, PaLineColor.g, PaLineColor.b, 0.45f));
                DrawDashedLineAANorm(plotL + 0.01f, naV, cx, naV, 1.6f, 8f, 8f, new Color(NaLineColor.r, NaLineColor.g, NaLineColor.b, 0.45f));

                // Draw two crisp markers with halo rings (slight horizontal split only if identical)
                float paX = Mathf.Abs(paV - naV) < 0.045f ? cx - 0.022f : cx;
                float naX = Mathf.Abs(paV - naV) < 0.045f ? cx + 0.022f : cx;

                DrawCircleMarkerNorm(paX, paV, 11f, PaLineColor, Color.white, PaHaloColor);
                DrawCircleMarkerNorm(naX, naV, 11f, NaLineColor, Color.white, NaHaloColor);

                // Left callout pill for ΔPA, right callout pill for ΔNA (zero overlap guaranteed!)
                float pillH = 0.088f;
                float paPillMidV = Mathf.Clamp(paV, plotB + 0.06f, plotT - 0.06f);
                float naPillMidV = Mathf.Clamp(naV, plotB + 0.06f, plotT - 0.06f);

                DrawLineAANorm(paX - 0.014f, paV, cx - 0.085f, paPillMidV, 2.0f, PaLineColor);
                FillRoundedRectNorm(cx - 0.305f, paPillMidV - pillH * 0.5f, cx - 0.085f, paPillMidV + pillH * 0.5f, 14f, PaBadgeFill, PaBadgeFill, 2.0f, PaPostBorder);
                CreateLabel(
                    font,
                    $"ΔPA = {StudyDataRepository.FormatSignedFloat(dpaVals[0], "0.#")}",
                    cx - 0.298f, paPillMidV - pillH * 0.5f, cx - 0.092f, paPillMidV + pillH * 0.5f,
                    16.5f, PaInk, TextAlignmentOptions.Center, true, FontStyles.Bold);

                DrawLineAANorm(naX + 0.014f, naV, cx + 0.085f, naPillMidV, 2.0f, NaLineColor);
                FillRoundedRectNorm(cx + 0.085f, naPillMidV - pillH * 0.5f, cx + 0.305f, naPillMidV + pillH * 0.5f, 14f, NaBadgeFill, NaBadgeFill, 2.0f, NaPostBorder);
                CreateLabel(
                    font,
                    $"ΔNA = {StudyDataRepository.FormatSignedFloat(dnaVals[0], "0.#")}",
                    cx + 0.092f, naPillMidV - pillH * 0.5f, cx + 0.298f, naPillMidV + pillH * 0.5f,
                    16.5f, NaInk, TextAlignmentOptions.Center, true, FontStyles.Bold);

                string pLabel = string.IsNullOrWhiteSpace(sessions[0].participantId) ? "#1" : sessions[0].participantId.Trim();
                CreateLabel(font, $"#1 {pLabel}", cx - 0.14f, 0.105f, cx + 0.14f, 0.172f, 16f, SylvaAnimeTheme.Ink, TextAlignmentOptions.Center, true, FontStyles.Bold);
                CreateLabel(font, "当前已记录 1 条正式会话（累计 2 条及以上后自动连接趋势折线）", 0.14f, 0.028f, 0.92f, 0.098f, 14.5f, SylvaAnimeTheme.MutedInk, TextAlignmentOptions.Center, true);
                return;
            }

            // Multi-session polyline (n >= 2)
            float padX = 0.042f;
            float usableL = plotL + padX;
            float usableR = plotR - padX;
            var xs = new float[n];
            var paYs = new float[n];
            var naYs = new float[n];

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / (n - 1);
                xs[i] = Mathf.Lerp(usableL, usableR, t);
                paYs[i] = MapSymmetricY(dpaVals[i], yMax, plotB, plotT);
                naYs[i] = MapSymmetricY(dnaVals[i], yMax, plotB, plotT);
            }

            // Subtle vertical tick markers on plot bottom & selected column highlight
            if (selectedIndex >= 0 && selectedIndex < n)
            {
                DrawDashedLineAANorm(xs[selectedIndex], plotB + 0.008f, xs[selectedIndex], plotT - 0.008f, 2.0f, 8f, 8f, GoldBorder);
            }

            // Draw smooth anti-aliased polylines (NA first, then PA on top)
            float lineThick = n > 20 ? 3.4f : 4.4f;
            for (int i = 0; i < n - 1; i++)
            {
                DrawLineAANorm(xs[i], naYs[i], xs[i + 1], naYs[i + 1], lineThick, NaLineColor);
                DrawLineAANorm(xs[i], paYs[i], xs[i + 1], paYs[i + 1], lineThick, PaLineColor);
            }

            // Draw circular markers with halo rings
            float markerR = n <= 10 ? 8.8f : (n <= 20 ? 7.2f : 5.6f);
            for (int i = 0; i < n; i++)
            {
                bool isSel = i == selectedIndex;
                if (isSel)
                {
                    DrawCircleMarkerNorm(xs[i], naYs[i], markerR + 3.2f, NaLineColor, SelectedRingColor, NaHaloColor);
                    DrawCircleMarkerNorm(xs[i], paYs[i], markerR + 3.2f, PaLineColor, SelectedRingColor, PaHaloColor);
                }
                else
                {
                    DrawCircleMarkerNorm(xs[i], naYs[i], markerR, NaLineColor, Color.white, NaHaloColor);
                    DrawCircleMarkerNorm(xs[i], paYs[i], markerR, PaLineColor, Color.white, PaHaloColor);
                }
            }

            // Clean numeric value labels only when n <= 6 (with anti-overlap offset), else show selected session callout in bottom caption
            if (n <= 6)
            {
                for (int i = 0; i < n; i++)
                {
                    float paOff = 0.030f;
                    float naOff = -0.056f;
                    if (Mathf.Abs(paYs[i] - naYs[i]) < 0.065f)
                    {
                        if (paYs[i] >= naYs[i]) { paOff = 0.032f; naOff = -0.062f; }
                        else { paOff = -0.062f; naOff = 0.032f; }
                    }
                    else
                    {
                        paOff = paYs[i] > plotT - 0.075f ? -0.058f : 0.024f;
                        naOff = naYs[i] < plotB + 0.075f ? 0.024f : -0.058f;
                    }

                    float paLblB = Mathf.Clamp(paYs[i] + paOff, plotB + 0.008f, plotT - 0.052f);
                    float naLblB = Mathf.Clamp(naYs[i] + naOff, plotB + 0.008f, plotT - 0.052f);

                    CreateLabel(font, StudyDataRepository.FormatSignedFloat(dpaVals[i], "0.#"),
                        xs[i] - 0.045f, paLblB, xs[i] + 0.045f, paLblB + 0.048f,
                        13.5f, PaInk, TextAlignmentOptions.Center, false, FontStyles.Bold);
                    CreateLabel(font, StudyDataRepository.FormatSignedFloat(dnaVals[i], "0.#"),
                        xs[i] - 0.045f, naLblB, xs[i] + 0.045f, naLblB + 0.048f,
                        13.5f, NaInk, TextAlignmentOptions.Center, false, FontStyles.Bold);
                }
            }

            // X-axis tick decimation: max 12 ticks, strictly non-overlapping
            const int maxTicks = 12;
            int stride = n <= maxTicks ? 1 : Mathf.CeilToInt((float)(n - 1) / (maxTicks - 1));
            var tickIndices = new List<int>(maxTicks + 1);
            for (int i = 0; i < n; i += stride)
            {
                tickIndices.Add(i);
            }
            if (tickIndices[tickIndices.Count - 1] != n - 1)
            {
                int lastIdx = tickIndices[tickIndices.Count - 1];
                if (n - 1 - lastIdx < Mathf.Max(1, stride / 2) && tickIndices.Count > 1)
                {
                    tickIndices[tickIndices.Count - 1] = n - 1;
                }
                else
                {
                    tickIndices.Add(n - 1);
                }
            }

            float halfTickW = tickIndices.Count <= 8 ? 0.054f : 0.036f;
            for (int k = 0; k < tickIndices.Count; k++)
            {
                int idx = tickIndices[k];
                float tx = xs[idx];
                DrawLineAANorm(tx, plotB - 0.012f, tx, plotB + 0.004f, 2.0f, AxisLineColor);

                string rawId = sessions[idx].participantId;
                string tickText;
                if (n <= 8 && !string.IsNullOrWhiteSpace(rawId))
                {
                    string trimmed = rawId.Trim();
                    tickText = trimmed.Length > 6 ? trimmed.Substring(0, 6) : trimmed;
                }
                else
                {
                    tickText = "#" + (idx + 1).ToString(CultureInfo.InvariantCulture);
                }

                bool isSel = idx == selectedIndex;
                CreateLabel(
                    font,
                    tickText,
                    Mathf.Max(0.02f, tx - halfTickW), 0.104f, Mathf.Min(0.98f, tx + halfTickW), 0.168f,
                    tickIndices.Count <= 8 ? 14.5f : 13.5f,
                    isSel ? PaInk : SylvaAnimeTheme.MutedInk,
                    TextAlignmentOptions.Center,
                    true,
                    isSel ? FontStyles.Bold : FontStyles.Normal);
            }

            string footText;
            if (selectedIndex >= 0 && selectedIndex < n)
            {
                var sel = sessions[selectedIndex];
                string spid = string.IsNullOrWhiteSpace(sel.participantId) ? $"#{selectedIndex + 1}" : sel.participantId.Trim();
                footText = $"按时间顺序展示（左早 → 右晚）  ·  当前高亮 #{selectedIndex + 1} {spid}：ΔPA {StudyDataRepository.FormatSignedFloat(dpaVals[selectedIndex], "0.#")} / ΔNA {StudyDataRepository.FormatSignedFloat(dnaVals[selectedIndex], "0.#")}";
            }
            else
            {
                footText = "按时间顺序展示历次正式会话（左早 → 右晚）";
            }
            CreateLabel(font, footText, 0.10f, 0.026f, 0.96f, 0.092f, 14f, SylvaAnimeTheme.MutedInk, TextAlignmentOptions.Center, true);
        }

        // -------------------------------------------------------------------
        // Mode 3: GroupComparison (Experimental vs Control mean ΔPA & ΔNA)
        // -------------------------------------------------------------------

        private void RenderGroupComparison(
            IReadOnlyList<SavedSessionSummary> sessions,
            TMP_FontAsset font)
        {
            const float plotL = 0.110f;
            const float plotR = 0.950f;
            const float plotB = 0.185f;
            const float plotT = 0.795f;
            float zeroV = (plotB + plotT) * 0.5f;

            GroupComparisonStats stats = StudyDataRepository.ComputeGroupComparison(sessions);

            CreateLabel(
                font,
                "◆ 实验组 vs 对照组 · 均值情绪变化对比（ΔPA / ΔNA）",
                0.035f, 0.865f, 0.665f, 0.958f,
                19f, SylvaAnimeTheme.Ink, TextAlignmentOptions.MidlineLeft, true, FontStyles.Bold);

            DrawLegendPair(font, "均值 ΔPA", PaPostTop, "均值 ΔNA", NaPostTop);

            // Plot background + subtle directional zone washes
            FillRoundedRectNorm(plotL, plotB, plotR, plotT, 12f, PlotBgTint, PlotBgTint, 1.5f, new Color(0.82f, 0.78f, 0.67f, 0.7f));
            FillRectNorm(plotL + 0.004f, zeroV, plotR - 0.004f, plotT - 0.004f, PositiveZoneWash);
            FillRectNorm(plotL + 0.004f, plotB + 0.004f, plotR - 0.004f, zeroV, NegativeZoneWash);

            // Compute symmetric Y range
            float maxAbs = 0f;
            if (stats.expCount > 0)
            {
                maxAbs = Mathf.Max(maxAbs, Mathf.Max(Mathf.Abs(stats.expMeanDeltaPa), Mathf.Abs(stats.expMeanDeltaNa)));
            }
            if (stats.ctrlCount > 0)
            {
                maxAbs = Mathf.Max(maxAbs, Mathf.Max(Mathf.Abs(stats.ctrlMeanDeltaPa), Mathf.Abs(stats.ctrlMeanDeltaNa)));
            }

            ComputeSymmetricAxis(maxAbs, out float yMax, out float yStep);
            DrawSymmetricYAxis(font, plotL, plotR, plotB, plotT, yMax, yStep, "均值 Δ");

            // Subtle group card backdrops
            FillRoundedRectNorm(0.145f, plotB + 0.010f, 0.515f, plotT - 0.010f, 10f, EmeraldAccentSoft, EmeraldAccentSoft, 0f, Color.clear);
            FillRoundedRectNorm(0.555f, plotB + 0.010f, 0.925f, plotT - 0.010f, 10f, GoldAccentSoft, GoldAccentSoft, 0f, Color.clear);

            // Left Group: Experimental
            DrawGroupBarCluster(
                font,
                clusterCenterU: 0.330f,
                paCenterU: 0.262f,
                naCenterU: 0.398f,
                barWidthU: 0.092f,
                plotB: plotB,
                plotT: plotT,
                zeroV: zeroV,
                yMax: yMax,
                count: stats.expCount,
                meanDpa: stats.expMeanDeltaPa,
                meanDna: stats.expMeanDeltaNa,
                groupTitle: $"实验组（引导调节 · n={stats.expCount}）",
                emptyMessage: "实验组暂无正式会话\n（完成后自动对照）");

            // Right Group: Control
            DrawGroupBarCluster(
                font,
                clusterCenterU: 0.740f,
                paCenterU: 0.672f,
                naCenterU: 0.808f,
                barWidthU: 0.092f,
                plotB: plotB,
                plotT: plotT,
                zeroV: zeroV,
                yMax: yMax,
                count: stats.ctrlCount,
                meanDpa: stats.ctrlMeanDeltaPa,
                meanDna: stats.ctrlMeanDeltaNa,
                groupTitle: $"对照组（自由探索 · n={stats.ctrlCount}）",
                emptyMessage: "对照组暂无正式会话（完成后自动对照）");
        }

        private void DrawGroupBarCluster(
            TMP_FontAsset font,
            float clusterCenterU,
            float paCenterU,
            float naCenterU,
            float barWidthU,
            float plotB,
            float plotT,
            float zeroV,
            float yMax,
            int count,
            float meanDpa,
            float meanDna,
            string groupTitle,
            string emptyMessage)
        {
            float halfW = barWidthU * 0.5f;

            if (count <= 0)
            {
                // Clean subtle dashed placeholder bars + descriptive text label
                DrawDashedRoundedRectNorm(paCenterU - halfW, zeroV + 0.014f, paCenterU + halfW, zeroV + 0.165f, 9f, 2.2f, 10f, 8f, PlaceholderFill, PlaceholderStroke);
                DrawDashedRoundedRectNorm(naCenterU - halfW, zeroV - 0.165f, naCenterU + halfW, zeroV - 0.014f, 9f, 2.2f, 10f, 8f, PlaceholderFill, PlaceholderStroke);

                // Clean translucent card pill across the placeholder so the label is crisp and readable
                FillRoundedRectNorm(clusterCenterU - 0.165f, zeroV - 0.095f, clusterCenterU + 0.165f, zeroV + 0.095f, 12f, CardBgTop, CardBgBottom, 1.8f, PlaceholderStroke);
                CreateLabel(
                    font,
                    emptyMessage,
                    clusterCenterU - 0.156f, zeroV - 0.088f, clusterCenterU + 0.156f, zeroV + 0.088f,
                    15.5f, SylvaAnimeTheme.MutedInk, TextAlignmentOptions.Center, true, FontStyles.Normal, wrap: true);

                CreateLabel(font, groupTitle, clusterCenterU - 0.185f, 0.036f, clusterCenterU + 0.185f, 0.112f, 16f, SylvaAnimeTheme.MutedInk, TextAlignmentOptions.Center, true, FontStyles.Bold);
                return;
            }

            // Draw mean ΔPA bar (warm amber-gold)
            DrawSignedDeltaBar(font, paCenterU, halfW, zeroV, plotB, plotT, yMax, meanDpa, PaPostTop, PaPostBottom, PaPostBorder, PaInk, "ΔPA");

            // Draw mean ΔNA bar (meadow emerald)
            DrawSignedDeltaBar(font, naCenterU, halfW, zeroV, plotB, plotT, yMax, meanDna, NaPostTop, NaPostBottom, NaPostBorder, NaInk, "ΔNA");

            CreateLabel(font, groupTitle, clusterCenterU - 0.185f, 0.036f, clusterCenterU + 0.185f, 0.112f, 16f, SylvaAnimeTheme.Ink, TextAlignmentOptions.Center, true, FontStyles.Bold);
        }

        private void DrawSignedDeltaBar(
            TMP_FontAsset font,
            float centerU,
            float halfW,
            float zeroV,
            float plotB,
            float plotT,
            float yMax,
            float val,
            Color topCol,
            Color botCol,
            Color borderCol,
            Color inkCol,
            string subLabel)
        {
            float targetV = MapSymmetricY(val, yMax, plotB, plotT);
            float minCapV = 8f / texHeight;
            float labelB;
            bool insideTallBar = false;

            if (Mathf.Abs(val) < 0.05f)
            {
                // Render a crisp centered cap bar directly on zero baseline
                FillRoundedRectNorm(centerU - halfW, zeroV - minCapV * 0.6f, centerU + halfW, zeroV + minCapV * 0.6f, 4f, topCol, botCol, 1.5f, borderCol);
                labelB = zeroV + 0.018f;
            }
            else if (val > 0f)
            {
                float barTop = Mathf.Max(zeroV + minCapV, targetV);
                FillTopRoundedBarNorm(centerU - halfW, zeroV, centerU + halfW, barTop, 9f, topCol, botCol, borderCol, upward: true);
                if (barTop > plotT - 0.068f)
                {
                    labelB = barTop - 0.064f;
                    insideTallBar = true;
                }
                else
                {
                    labelB = Mathf.Min(plotT - 0.055f, barTop + 0.010f);
                }
            }
            else
            {
                float barBot = Mathf.Min(zeroV - minCapV, targetV);
                FillTopRoundedBarNorm(centerU - halfW, barBot, centerU + halfW, zeroV, 9f, topCol, botCol, borderCol, upward: false);
                if (barBot < plotB + 0.068f)
                {
                    labelB = barBot + 0.010f;
                    insideTallBar = true;
                }
                else
                {
                    labelB = Mathf.Max(plotB + 0.008f, barBot - 0.062f);
                }
            }

            Color valColor = insideTallBar ? SylvaAnimeTheme.IvoryText : inkCol;

            CreateLabel(
                font,
                StudyDataRepository.FormatSignedFloat(val, "0.00"),
                centerU - 0.072f, labelB, centerU + 0.072f, labelB + 0.056f,
                16f, valColor, TextAlignmentOptions.Center, true, FontStyles.Bold);

            CreateLabel(font, subLabel, centerU - 0.055f, 0.114f, centerU + 0.055f, 0.172f, 15f, inkCol, TextAlignmentOptions.Center, false, FontStyles.Bold);
        }

        // -------------------------------------------------------------------
        // Shared Axis, Legend & Card Backdrop Helpers
        // -------------------------------------------------------------------

        private void DrawCardBackdrop()
        {
            ClearVerticalGradient(CardBgTop, CardBgBottom);

            // Outer celestial gold border + inner fine gold hairline
            DrawRoundedRectStroke(6f, 6f, texWidth - 6f, texHeight - 6f, 22f, 3.0f, GoldBorder);
            DrawRoundedRectStroke(13f, 13f, texWidth - 13f, texHeight - 13f, 17f, 1.2f, new Color(GoldBorder.r, GoldBorder.g, GoldBorder.b, 0.42f));

            // Header divider line
            float divY = texHeight * 0.858f;
            DrawLineAA(texWidth * 0.032f, divY, texWidth * 0.968f, divY, 1.8f, new Color(GoldBorder.r, GoldBorder.g, GoldBorder.b, 0.58f));
        }

        private void DrawLegendPair(TMP_FontAsset font, string labelA, Color colA, string labelB, Color colB)
        {
            float swY0 = 0.896f;
            float swY1 = 0.928f;

            // Series A swatch + label
            FillRoundedRectNorm(0.665f, swY0, 0.688f, swY1, 4f, colA, colA, 1.2f, SylvaAnimeTheme.Ink);
            CreateLabel(font, labelA, 0.694f, 0.870f, 0.818f, 0.954f, 15f, SylvaAnimeTheme.Ink, TextAlignmentOptions.MidlineLeft, true);

            // Series B swatch + label
            FillRoundedRectNorm(0.822f, swY0, 0.845f, swY1, 4f, colB, colB, 1.2f, SylvaAnimeTheme.Ink);
            CreateLabel(font, labelB, 0.851f, 0.870f, 0.968f, 0.954f, 15f, SylvaAnimeTheme.Ink, TextAlignmentOptions.MidlineLeft, true);
        }

        private void DrawLegendFourCompact(TMP_FontAsset font)
        {
            float swY0 = 0.896f;
            float swY1 = 0.928f;

            // Pre swatch (split gold/emerald light) + label
            FillRoundedRectNorm(0.682f, swY0, 0.696f, swY1, 3f, PaPreTop, PaPreBottom, 1.0f, PaPreBorder);
            FillRoundedRectNorm(0.698f, swY0, 0.712f, swY1, 3f, NaPreTop, NaPreBottom, 1.0f, NaPreBorder);
            CreateLabel(font, "前测", 0.718f, 0.870f, 0.810f, 0.954f, 15f, SylvaAnimeTheme.MutedInk, TextAlignmentOptions.MidlineLeft, false);

            // Post swatch (split gold/emerald rich) + label
            FillRoundedRectNorm(0.818f, swY0, 0.832f, swY1, 3f, PaPostTop, PaPostBottom, 1.0f, PaPostBorder);
            FillRoundedRectNorm(0.834f, swY0, 0.848f, swY1, 3f, NaPostTop, NaPostBottom, 1.0f, NaPostBorder);
            CreateLabel(font, "后测", 0.854f, 0.870f, 0.962f, 0.954f, 15f, SylvaAnimeTheme.Ink, TextAlignmentOptions.MidlineLeft, false, FontStyles.Bold);
        }

        private static void ComputeSymmetricAxis(float maxAbs, out float yMax, out float yStep)
        {
            if (maxAbs <= 4f) { yMax = 6f; yStep = 3f; return; }
            if (maxAbs <= 6f) { yMax = 8f; yStep = 4f; return; }
            if (maxAbs <= 9f) { yMax = 10f; yStep = 5f; return; }
            if (maxAbs <= 14f) { yMax = 15f; yStep = 5f; return; }
            if (maxAbs <= 18f) { yMax = 20f; yStep = 10f; return; }
            if (maxAbs <= 28f) { yMax = 30f; yStep = 10f; return; }
            yMax = 40f;
            yStep = 20f;
        }

        private static float MapSymmetricY(float val, float yMax, float plotB, float plotT)
        {
            float t = Mathf.Clamp01((val + yMax) / (2f * yMax));
            return Mathf.Lerp(plotB, plotT, t);
        }

        private void DrawSymmetricYAxis(
            TMP_FontAsset font,
            float plotL,
            float plotR,
            float plotB,
            float plotT,
            float yMax,
            float yStep,
            string axisCaption)
        {
            DrawLineAANorm(plotL, plotB, plotL, plotT, 2.2f, AxisLineColor);
            CreateLabel(font, axisCaption, 0.018f, plotT + 0.005f, plotL + 0.025f, plotT + 0.055f, 14f, SylvaAnimeTheme.MutedInk, TextAlignmentOptions.MidlineLeft, false);

            int steps = Mathf.Max(1, Mathf.RoundToInt(yMax / yStep));
            for (int s = -steps; s <= steps; s++)
            {
                float val = s * yStep;
                float tv = MapSymmetricY(val, yMax, plotB, plotT);
                if (s == 0)
                {
                    DrawDashedLineAANorm(plotL, tv, plotR, tv, 2.8f, 14f, 8f, ZeroBaselineColor);
                }
                else
                {
                    DrawDashedLineAANorm(plotL + 0.005f, tv, plotR - 0.005f, tv, 1.6f, 8f, 8f, GridLineColor);
                }

                string lbl = s == 0 ? "0" : StudyDataRepository.FormatSignedInt(Mathf.RoundToInt(val));
                CreateLabel(
                    font,
                    lbl,
                    0.020f, tv - 0.032f, plotL - 0.014f, tv + 0.032f,
                    14.5f,
                    s == 0 ? SylvaAnimeTheme.Ink : SylvaAnimeTheme.MutedInk,
                    TextAlignmentOptions.MidlineRight,
                    false,
                    s == 0 ? FontStyles.Bold : FontStyles.Normal);
            }
        }

        // -------------------------------------------------------------------
        // UI Hierarchy & TMP Overlay Label Management
        // -------------------------------------------------------------------

        private void EnsureVisualHierarchy()
        {
            if (visualHost == null)
            {
                RectTransform ownRt = GetComponent<RectTransform>();
                if (ownRt != null)
                {
                    visualHost = ownRt;
                }
                else
                {
                    // Standalone EditMode/PlayMode test host (e.g., new GameObject().AddComponent<EmotionChartView>())
                    var hostGo = new GameObject("ChartVisualHost", typeof(RectTransform));
                    hostGo.transform.SetParent(transform, false);
                    visualHost = hostGo.GetComponent<RectTransform>();
                    visualHost.sizeDelta = new Vector2(texWidth * 0.5f, texHeight * 0.5f);
                }
            }

            if (chartImage == null)
            {
                var imgGo = new GameObject("ChartCanvasImage", typeof(RectTransform), typeof(RawImage));
                imgGo.transform.SetParent(visualHost, false);
                var imgRt = imgGo.GetComponent<RectTransform>();
                SylvaTheme.Stretch(imgRt);
                chartImage = imgGo.GetComponent<RawImage>();
                chartImage.raycastTarget = false;
                chartImage.uvRect = new Rect(0f, 0f, 1f, 1f);
            }

            if (labelLayer == null)
            {
                var lblGo = new GameObject("ChartLabelOverlay", typeof(RectTransform));
                lblGo.transform.SetParent(visualHost, false);
                labelLayer = lblGo.GetComponent<RectTransform>();
                SylvaTheme.Stretch(labelLayer);
            }
        }

        private void EnsureTextureAndBuffer()
        {
            if (chartTexture == null || chartTexture.width != texWidth || chartTexture.height != texHeight)
            {
                if (chartTexture != null)
                {
                    SafeDestroy(chartTexture);
                }

                chartTexture = new Texture2D(texWidth, texHeight, TextureFormat.RGBA32, false)
                {
                    name = $"EmotionChartTex_{texWidth}x{texHeight}",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    anisoLevel = 1,
                    hideFlags = HideFlags.DontSave
                };
            }

            int needed = texWidth * texHeight;
            if (pixelBuffer == null || pixelBuffer.Length != needed)
            {
                pixelBuffer = new Color32[needed];
            }
        }

        private void ClearLabels()
        {
            if (labelLayer == null) return;
            for (int i = labelLayer.childCount - 1; i >= 0; i--)
            {
                SafeDestroy(labelLayer.GetChild(i).gameObject);
            }
        }

        private TextMeshProUGUI CreateLabel(
            TMP_FontAsset font,
            string text,
            float uMin,
            float vMin,
            float uMax,
            float vMax,
            float fontSize,
            Color color,
            TextAlignmentOptions align,
            bool autoSize,
            FontStyles style = FontStyles.Normal,
            bool wrap = false)
        {
            if (labelLayer == null) return null;

            var go = new GameObject("ChartLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(labelLayer, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(Mathf.Clamp01(uMin), Mathf.Clamp01(vMin));
            rt.anchorMax = new Vector2(Mathf.Clamp01(uMax), Mathf.Clamp01(vMax));
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text ?? "";
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = align;
            tmp.fontStyle = style;
            tmp.raycastTarget = false;
            tmp.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            tmp.overflowMode = wrap ? TextOverflowModes.Overflow : TextOverflowModes.Ellipsis;

            if (autoSize || !wrap)
            {
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = Mathf.Max(10f, fontSize * 0.58f);
                tmp.fontSizeMax = fontSize;
            }

            return tmp;
        }

        private static TMP_FontAsset ResolveFont(TMP_FontAsset font)
        {
            if (font != null) return font;
            var reg = Resources.Load<AppConfigRegistry>("EmoReg/AppConfigRegistry");
            return reg != null ? reg.chineseFont : null;
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        // -------------------------------------------------------------------
        // 2x Supersampled Analytic Anti-Aliased Software Rasterizer
        // -------------------------------------------------------------------

        private void ClearVerticalGradient(Color topCol, Color bottomCol)
        {
            for (int y = 0; y < texHeight; y++)
            {
                float t = (float)y / Mathf.Max(1, texHeight - 1);
                Color c = Color.Lerp(bottomCol, topCol, t);
                Color32 c32 = (Color32)c;
                int rowStart = y * texWidth;
                for (int x = 0; x < texWidth; x++)
                {
                    pixelBuffer[rowStart + x] = c32;
                }
            }
        }

        private void FillRectNorm(float u0, float v0, float u1, float v1, Color col)
        {
            if (col.a <= 0.001f) return;
            int x0 = Mathf.Clamp(Mathf.FloorToInt(u0 * texWidth), 0, texWidth - 1);
            int x1 = Mathf.Clamp(Mathf.CeilToInt(u1 * texWidth), 0, texWidth - 1);
            int y0 = Mathf.Clamp(Mathf.FloorToInt(v0 * texHeight), 0, texHeight - 1);
            int y1 = Mathf.Clamp(Mathf.CeilToInt(v1 * texHeight), 0, texHeight - 1);
            for (int y = y0; y <= y1; y++)
            {
                int row = y * texWidth;
                for (int x = x0; x <= x1; x++)
                {
                    BlendPixel(row + x, col, col.a);
                }
            }
        }

        private void FillRoundedRectNorm(
            float u0, float v0, float u1, float v1,
            float radiusPx, Color topCol, Color botCol, float borderPx, Color borderCol)
        {
            FillRoundedRect(u0 * texWidth, v0 * texHeight, u1 * texWidth, v1 * texHeight, radiusPx, topCol, botCol, borderPx, borderCol);
        }

        private void FillRoundedRect(
            float x0, float y0, float x1, float y1,
            float radiusPx, Color topCol, Color botCol, float borderPx, Color borderCol)
        {
            if (x1 <= x0 || y1 <= y0) return;
            float cx = (x0 + x1) * 0.5f;
            float cy = (y0 + y1) * 0.5f;
            float hw = (x1 - x0) * 0.5f;
            float hh = (y1 - y0) * 0.5f;
            float r = Mathf.Min(radiusPx, Mathf.Min(hw, hh));
            float invH = 1f / Mathf.Max(1f, y1 - y0);

            int minX = Mathf.Clamp(Mathf.FloorToInt(x0 - 2f), 0, texWidth - 1);
            int maxX = Mathf.Clamp(Mathf.CeilToInt(x1 + 2f), 0, texWidth - 1);
            int minY = Mathf.Clamp(Mathf.FloorToInt(y0 - 2f), 0, texHeight - 1);
            int maxY = Mathf.Clamp(Mathf.CeilToInt(y1 + 2f), 0, texHeight - 1);

            for (int y = minY; y <= maxY; y++)
            {
                float py = y + 0.5f;
                float gradT = Mathf.Clamp01((py - y0) * invH);
                Color fill = Color.Lerp(botCol, topCol, gradT);
                int row = y * texWidth;

                for (int x = minX; x <= maxX; x++)
                {
                    float px = x + 0.5f;
                    float d = SdRoundedBox(px - cx, py - cy, hw, hh, r);
                    float fillCov = Mathf.Clamp01(0.5f - d / 1.35f);
                    if (fillCov > 0.001f && fill.a > 0.001f)
                    {
                        BlendPixel(row + x, fill, fill.a * fillCov);
                    }

                    if (borderPx > 0.01f && borderCol.a > 0.001f)
                    {
                        float strokeCov = Mathf.Clamp01(0.5f - (Mathf.Abs(d + borderPx * 0.5f) - borderPx * 0.5f) / 1.25f);
                        if (strokeCov > 0.001f)
                        {
                            BlendPixel(row + x, borderCol, borderCol.a * strokeCov);
                        }
                    }
                }
            }
        }

        private void FillTopRoundedBarNorm(
            float u0, float v0, float u1, float v1,
            float radiusPx, Color topCol, Color botCol, Color borderCol, bool upward)
        {
            float x0 = u0 * texWidth;
            float y0 = v0 * texHeight;
            float x1 = u1 * texWidth;
            float y1 = v1 * texHeight;
            if (x1 <= x0 || y1 <= y0) return;

            float cx = (x0 + x1) * 0.5f;
            float cy = (y0 + y1) * 0.5f;
            float hw = (x1 - x0) * 0.5f;
            float hh = (y1 - y0) * 0.5f;
            float r = Mathf.Min(radiusPx, Mathf.Min(hw, hh));
            float invH = 1f / Mathf.Max(1f, y1 - y0);

            int minX = Mathf.Clamp(Mathf.FloorToInt(x0 - 2f), 0, texWidth - 1);
            int maxX = Mathf.Clamp(Mathf.CeilToInt(x1 + 2f), 0, texWidth - 1);
            int minY = Mathf.Clamp(Mathf.FloorToInt(y0 - 2f), 0, texHeight - 1);
            int maxY = Mathf.Clamp(Mathf.CeilToInt(y1 + 2f), 0, texHeight - 1);

            for (int y = minY; y <= maxY; y++)
            {
                float py = y + 0.5f;
                float gradT = Mathf.Clamp01((py - y0) * invH);
                Color fill = upward ? Color.Lerp(botCol, topCol, gradT) : Color.Lerp(topCol, botCol, gradT);
                int row = y * texWidth;

                for (int x = minX; x <= maxX; x++)
                {
                    float px = x + 0.5f;
                    bool roundThisSide = upward ? (py > cy) : (py < cy);
                    float localR = roundThisSide ? r : 0f;
                    float d = SdRoundedBox(px - cx, py - cy, hw, hh, localR);

                    float fillCov = Mathf.Clamp01(0.5f - d / 1.35f);
                    if (fillCov > 0.001f)
                    {
                        // Subtle bright vertical sheen on left third for painterly anime craft
                        float sheen = Mathf.Clamp01(1f - Mathf.Abs((px - (x0 + hw * 0.55f)) / Mathf.Max(4f, hw * 0.65f))) * 0.07f;
                        Color c = new Color(
                            Mathf.Clamp01(fill.r + sheen),
                            Mathf.Clamp01(fill.g + sheen),
                            Mathf.Clamp01(fill.b + sheen * 0.8f),
                            1f);
                        BlendPixel(row + x, c, fill.a * fillCov);
                    }

                    float strokeCov = Mathf.Clamp01(0.5f - (Mathf.Abs(d + 0.85f) - 0.85f) / 1.25f);
                    if (strokeCov > 0.001f && borderCol.a > 0.001f)
                    {
                        BlendPixel(row + x, borderCol, borderCol.a * strokeCov);
                    }
                }
            }
        }

        private void DrawRoundedRectStroke(float x0, float y0, float x1, float y1, float radiusPx, float thickness, Color col)
        {
            float cx = (x0 + x1) * 0.5f;
            float cy = (y0 + y1) * 0.5f;
            float hw = (x1 - x0) * 0.5f;
            float hh = (y1 - y0) * 0.5f;
            float r = Mathf.Min(radiusPx, Mathf.Min(hw, hh));
            float halfT = thickness * 0.5f;

            int minX = Mathf.Clamp(Mathf.FloorToInt(x0 - thickness - 2f), 0, texWidth - 1);
            int maxX = Mathf.Clamp(Mathf.CeilToInt(x1 + thickness + 2f), 0, texWidth - 1);
            int minY = Mathf.Clamp(Mathf.FloorToInt(y0 - thickness - 2f), 0, texHeight - 1);
            int maxY = Mathf.Clamp(Mathf.CeilToInt(y1 + thickness + 2f), 0, texHeight - 1);

            for (int y = minY; y <= maxY; y++)
            {
                float py = y + 0.5f;
                int row = y * texWidth;
                for (int x = minX; x <= maxX; x++)
                {
                    float px = x + 0.5f;
                    // Fast reject deep interior pixels
                    if (Mathf.Abs(px - cx) < hw - r - thickness - 3f && Mathf.Abs(py - cy) < hh - r - thickness - 3f)
                    {
                        continue;
                    }
                    float d = SdRoundedBox(px - cx, py - cy, hw, hh, r);
                    float cov = Mathf.Clamp01(0.5f - (Mathf.Abs(d) - halfT) / 1.25f);
                    if (cov > 0.001f)
                    {
                        BlendPixel(row + x, col, col.a * cov);
                    }
                }
            }
        }

        private void DrawDashedRoundedRectNorm(
            float u0, float v0, float u1, float v1,
            float radiusPx, float thickness, float dashLen, float gapLen, Color fillTint, Color strokeCol)
        {
            float x0 = u0 * texWidth;
            float y0 = v0 * texHeight;
            float x1 = u1 * texWidth;
            float y1 = v1 * texHeight;

            FillRoundedRect(x0, y0, x1, y1, radiusPx, fillTint, fillTint, 0f, Color.clear);

            DrawDashedLineAA(x0, y0, x1, y0, thickness, dashLen, gapLen, strokeCol);
            DrawDashedLineAA(x0, y1, x1, y1, thickness, dashLen, gapLen, strokeCol);
            DrawDashedLineAA(x0, y0, x0, y1, thickness, dashLen, gapLen, strokeCol);
            DrawDashedLineAA(x1, y0, x1, y1, thickness, dashLen, gapLen, strokeCol);
        }

        private void DrawLineAANorm(float u0, float v0, float u1, float v1, float thickness, Color col)
        {
            DrawLineAA(u0 * texWidth, v0 * texHeight, u1 * texWidth, v1 * texHeight, thickness, col);
        }

        private void DrawLineAA(float x0, float y0, float x1, float y1, float thickness, Color col)
        {
            float halfT = thickness * 0.5f;
            float pad = halfT + 2.5f;
            int minX = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(x0, x1) - pad), 0, texWidth - 1);
            int maxX = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(x0, x1) + pad), 0, texWidth - 1);
            int minY = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(y0, y1) - pad), 0, texHeight - 1);
            int maxY = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(y0, y1) + pad), 0, texHeight - 1);

            float dx = x1 - x0;
            float dy = y1 - y0;
            float lenSq = dx * dx + dy * dy;

            for (int y = minY; y <= maxY; y++)
            {
                float py = y + 0.5f;
                int row = y * texWidth;
                for (int x = minX; x <= maxX; x++)
                {
                    float px = x + 0.5f;
                    float t = lenSq > 0.0001f ? Mathf.Clamp01(((px - x0) * dx + (py - y0) * dy) / lenSq) : 0f;
                    float projX = x0 + t * dx;
                    float projY = y0 + t * dy;
                    float dist = Mathf.Sqrt((px - projX) * (px - projX) + (py - projY) * (py - projY));
                    float cov = Mathf.Clamp01(0.5f - (dist - halfT) / 1.25f);
                    if (cov > 0.001f)
                    {
                        BlendPixel(row + x, col, col.a * cov);
                    }
                }
            }
        }

        private void DrawDashedLineAANorm(float u0, float v0, float u1, float v1, float thickness, float dashLen, float gapLen, Color col)
        {
            DrawDashedLineAA(u0 * texWidth, v0 * texHeight, u1 * texWidth, v1 * texHeight, thickness, dashLen, gapLen, col);
        }

        private void DrawDashedLineAA(float x0, float y0, float x1, float y1, float thickness, float dashLen, float gapLen, Color col)
        {
            float dx = x1 - x0;
            float dy = y1 - y0;
            float totalLen = Mathf.Sqrt(dx * dx + dy * dy);
            if (totalLen < 0.5f) return;

            float ux = dx / totalLen;
            float uy = dy / totalLen;
            float period = Mathf.Max(2f, dashLen + gapLen);

            for (float pos = 0f; pos < totalLen; pos += period)
            {
                float segEnd = Mathf.Min(totalLen, pos + dashLen);
                DrawLineAA(x0 + ux * pos, y0 + uy * pos, x0 + ux * segEnd, y0 + uy * segEnd, thickness, col);
            }
        }

        private void DrawCircleMarkerNorm(float u, float v, float radiusPx, Color coreCol, Color ringCol, Color haloCol)
        {
            float cx = u * texWidth;
            float cy = v * texHeight;
            float haloR = radiusPx + 6.5f;
            float ringR = radiusPx + 2.4f;
            float pad = haloR + 2f;

            int minX = Mathf.Clamp(Mathf.FloorToInt(cx - pad), 0, texWidth - 1);
            int maxX = Mathf.Clamp(Mathf.CeilToInt(cx + pad), 0, texWidth - 1);
            int minY = Mathf.Clamp(Mathf.FloorToInt(cy - pad), 0, texHeight - 1);
            int maxY = Mathf.Clamp(Mathf.CeilToInt(cy + pad), 0, texHeight - 1);

            for (int y = minY; y <= maxY; y++)
            {
                float py = y + 0.5f - cy;
                int row = y * texWidth;
                for (int x = minX; x <= maxX; x++)
                {
                    float px = x + 0.5f - cx;
                    float dist = Mathf.Sqrt(px * px + py * py);
                    if (dist > haloR + 1.5f) continue;

                    // Soft outer halo glow
                    float haloFade = Mathf.Clamp01(1f - Mathf.Max(0f, dist - ringR) / Mathf.Max(1f, haloR - ringR));
                    float haloCov = haloFade * haloFade;
                    if (haloCov > 0.001f && haloCol.a > 0.001f)
                    {
                        BlendPixel(row + x, haloCol, haloCol.a * haloCov);
                    }

                    // Crisp white/gold halo ring
                    float ringCov = Mathf.Clamp01(0.5f - (dist - ringR) / 1.25f);
                    if (ringCov > 0.001f)
                    {
                        BlendPixel(row + x, ringCol, ringCol.a * ringCov);
                    }

                    // Solid core
                    float coreCov = Mathf.Clamp01(0.5f - (dist - radiusPx) / 1.25f);
                    if (coreCov > 0.001f)
                    {
                        BlendPixel(row + x, coreCol, coreCol.a * coreCov);
                    }
                }
            }
        }

        private void DrawArrowNorm(float u0, float v0, float u1, float v1, float thickness, float headSizePx, Color col)
        {
            float x0 = u0 * texWidth;
            float y0 = v0 * texHeight;
            float x1 = u1 * texWidth;
            float y1 = v1 * texHeight;

            float dx = x1 - x0;
            float dy = y1 - y0;
            float len = Mathf.Sqrt(dx * dx + dy * dy);
            if (len < 4f) return;

            float ux = dx / len;
            float uy = dy / len;
            float px = -uy;
            float py = ux;

            float shaftEndX = x1 - ux * (headSizePx * 0.72f);
            float shaftEndY = y1 - uy * (headSizePx * 0.72f);
            DrawLineAA(x0, y0, shaftEndX, shaftEndY, thickness, col);

            float wingBackX = x1 - ux * headSizePx;
            float wingBackY = y1 - uy * headSizePx;
            float wingHalf = headSizePx * 0.52f;

            DrawLineAA(x1, y1, wingBackX + px * wingHalf, wingBackY + py * wingHalf, thickness * 0.92f, col);
            DrawLineAA(x1, y1, wingBackX - px * wingHalf, wingBackY - py * wingHalf, thickness * 0.92f, col);
        }

        private static float SdRoundedBox(float px, float py, float hw, float hh, float r)
        {
            float qx = Mathf.Abs(px) - hw + r;
            float qy = Mathf.Abs(py) - hh + r;
            float ox = Mathf.Max(qx, 0f);
            float oy = Mathf.Max(qy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        private void BlendPixel(int idx, Color src, float alpha)
        {
            if (alpha <= 0.001f) return;
            Color32 dst = pixelBuffer[idx];
            if (alpha >= 0.999f)
            {
                pixelBuffer[idx] = new Color32(
                    (byte)Mathf.RoundToInt(Mathf.Clamp01(src.r) * 255f),
                    (byte)Mathf.RoundToInt(Mathf.Clamp01(src.g) * 255f),
                    (byte)Mathf.RoundToInt(Mathf.Clamp01(src.b) * 255f),
                    255);
                return;
            }

            float invA = 1f - alpha;
            float r = src.r * alpha + (dst.r / 255f) * invA;
            float g = src.g * alpha + (dst.g / 255f) * invA;
            float b = src.b * alpha + (dst.b / 255f) * invA;
            pixelBuffer[idx] = new Color32(
                (byte)Mathf.RoundToInt(Mathf.Clamp01(r) * 255f),
                (byte)Mathf.RoundToInt(Mathf.Clamp01(g) * 255f),
                (byte)Mathf.RoundToInt(Mathf.Clamp01(b) * 255f),
                255);
        }
    }
}
