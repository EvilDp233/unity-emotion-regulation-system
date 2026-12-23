using System;
using System.Collections.Generic;
using UnityEngine;

namespace EmoReg
{
    [Serializable]
    public struct PanasItemDefinition
    {
        public int index;
        public string label;
        public string englishTerm;
        public bool isPositive;
    }

    [CreateAssetMenu(fileName = "PanasScaleConfig", menuName = "EmoReg/PANAS Scale Config")]
    public sealed class PanasScaleConfig : ScriptableObject
    {
        public const int ItemCount = 20;
        public const int ItemsPerPage = 5;
        public const int PageCount = 4;

        public string scaleTitle = "正性负性情绪量表（PANAS）";
        public string instructionText = "请根据你此时此刻的真实感受，对以下 20 个情绪词逐项评分：1 几乎没有 · 2 较少 · 3 中等 · 4 较强 · 5 非常强烈";
        public string[] ratingLabels = { "1 几乎没有", "2 较少", "3 中等", "4 较强", "5 非常强烈" };
        public PanasItemDefinition[] items;

        public void PopulateStandardItems()
        {
            items = new[]
            {
                new PanasItemDefinition { index = 1,  label = "感兴趣的",   englishTerm = "Interested",   isPositive = true  },
                new PanasItemDefinition { index = 2,  label = "心烦的",     englishTerm = "Distressed",   isPositive = false },
                new PanasItemDefinition { index = 3,  label = "精神活跃的", englishTerm = "Excited",      isPositive = true  },
                new PanasItemDefinition { index = 4,  label = "心神不宁的", englishTerm = "Upset",        isPositive = false },
                new PanasItemDefinition { index = 5,  label = "劲头足的",   englishTerm = "Strong",       isPositive = true  },
                new PanasItemDefinition { index = 6,  label = "内疚的",     englishTerm = "Guilty",       isPositive = false },
                new PanasItemDefinition { index = 7,  label = "恐惧的",     englishTerm = "Scared",       isPositive = false },
                new PanasItemDefinition { index = 8,  label = "敌意的",     englishTerm = "Hostile",      isPositive = false },
                new PanasItemDefinition { index = 9,  label = "热情的",     englishTerm = "Enthusiastic", isPositive = true  },
                new PanasItemDefinition { index = 10, label = "自豪的",     englishTerm = "Proud",        isPositive = true  },
                new PanasItemDefinition { index = 11, label = "易怒的",     englishTerm = "Irritable",    isPositive = false },
                new PanasItemDefinition { index = 12, label = "警觉的",     englishTerm = "Alert",        isPositive = true  },
                new PanasItemDefinition { index = 13, label = "害羞的",     englishTerm = "Ashamed",      isPositive = false },
                new PanasItemDefinition { index = 14, label = "受鼓舞的",   englishTerm = "Inspired",     isPositive = true  },
                new PanasItemDefinition { index = 15, label = "紧张的",     englishTerm = "Nervous",      isPositive = false },
                new PanasItemDefinition { index = 16, label = "意志坚定的", englishTerm = "Determined",   isPositive = true  },
                new PanasItemDefinition { index = 17, label = "专注的",     englishTerm = "Attentive",    isPositive = true  },
                new PanasItemDefinition { index = 18, label = "坐立不安的", englishTerm = "Jittery",      isPositive = false },
                new PanasItemDefinition { index = 19, label = "有活力的",   englishTerm = "Active",       isPositive = true  },
                new PanasItemDefinition { index = 20, label = "害怕的",     englishTerm = "Afraid",       isPositive = false }
            };
        }

        public void EnsureValid()
        {
            if (items == null || items.Length != ItemCount)
            {
                PopulateStandardItems();
            }
        }
    }

    [Serializable]
    public sealed class PanasSubmission
    {
        public int[] answers = new int[PanasScaleConfig.ItemCount];
        public float durationSeconds;

        public bool IsComplete
        {
            get
            {
                if (answers == null || answers.Length != PanasScaleConfig.ItemCount) return false;
                for (int i = 0; i < answers.Length; i++)
                {
                    if (answers[i] < 1 || answers[i] > 5) return false;
                }
                return true;
            }
        }

        public bool IsStraightLine
        {
            get
            {
                if (!IsComplete) return false;
                int first = answers[0];
                for (int i = 1; i < answers.Length; i++)
                {
                    if (answers[i] != first) return false;
                }
                return true;
            }
        }

        public bool IsFastResponse => IsComplete && durationSeconds > 0f && durationSeconds < 12f;

        public List<int> FindMissingIndicesForPage(int pageIndex)
        {
            var missing = new List<int>();
            int start = Mathf.Clamp(pageIndex, 0, PanasScaleConfig.PageCount - 1) * PanasScaleConfig.ItemsPerPage;
            int end = Mathf.Min(PanasScaleConfig.ItemCount, start + PanasScaleConfig.ItemsPerPage);
            for (int i = start; i < end; i++)
            {
                if (answers[i] < 1 || answers[i] > 5)
                {
                    missing.Add(i);
                }
            }
            return missing;
        }
    }

    public static class PanasScorer
    {
        public static int ComputePositiveScore(int[] answers, PanasScaleConfig config)
        {
            config.EnsureValid();
            int total = 0;
            for (int i = 0; i < PanasScaleConfig.ItemCount; i++)
            {
                if (config.items[i].isPositive) total += Mathf.Clamp(answers[i], 0, 5);
            }
            return total;
        }

        public static int ComputeNegativeScore(int[] answers, PanasScaleConfig config)
        {
            config.EnsureValid();
            int total = 0;
            for (int i = 0; i < PanasScaleConfig.ItemCount; i++)
            {
                if (!config.items[i].isPositive) total += Mathf.Clamp(answers[i], 0, 5);
            }
            return total;
        }

        public static string BuildPathInterpretation(
            RegulationRouteConfig route,
            StudyGroup group,
            int prePa,
            int preNa,
            int postPa,
            int postNa,
            string emotionMatch)
        {
            int dPa = postPa - prePa;
            int dNa = postNa - preNa;
            string matchNote = emotionMatch == "mismatch"
                ? "\n提示：前测自评倾向与初始情绪标签存在差异，系统已保留原始作答供研究核对。"
                : "";

            if (group == StudyGroup.Control || route == null || route.pathId == RegulationPathId.Control_FreeRoam)
            {
                return $"本次属于自由探索对照组体验：PA 变化 {Signed(dPa)}，NA 变化 {Signed(dNa)}。可用于与结构化调节组进行前后测对照分析。{matchNote}";
            }

            string core = route.pathId switch
            {
                RegulationPathId.Happy_Maintain =>
                    dPa >= -2
                        ? $"本次「高兴 → 维持积极」体验中，积极情感 PA 由 {prePa} 变为 {postPa}（{Signed(dPa)}），整体维持在较为平稳或积极的水平。"
                        : $"本次「高兴 → 维持积极」体验中，积极情感 PA 由 {prePa} 变为 {postPa}（{Signed(dPa)}），出现小幅回落；体验过程与量表原始数据均已完整留存。",
                RegulationPathId.Happy_CalmDown =>
                    dPa <= 0
                        ? $"本次「高兴 → 逐步平复」体验中，积极唤醒 PA 由 {prePa} 温和回落至 {postPa}（{Signed(dPa)}），符合逐步沉静、回归平和的调节方向。"
                        : $"本次「高兴 → 逐步平复」体验中，PA 由 {prePa} 变为 {postPa}（{Signed(dPa)}），仍保持较高活跃度；可根据需要延长呼吸放缓节奏。",
                RegulationPathId.Sad_ToCalm =>
                    dNa < 0
                        ? $"本次「悲伤 → 回归平静」体验中，消极情感 NA 由 {preNa} 下降至 {postNa}（{Signed(dNa)}），呈现趋于平缓的变化趋势。"
                        : $"本次「悲伤 → 回归平静」体验中，消极情感 NA 由 {preNa} 变为 {postNa}（{Signed(dNa)}），变化较为平缓；允许情绪按自己的节奏慢慢过渡。",
                RegulationPathId.Sad_ToPositive =>
                    (dNa <= 0 && dPa >= 0)
                        ? $"本次「悲伤 → 转向积极」体验中，消极情感 NA 变化 {Signed(dNa)}、积极情感 PA 变化 {Signed(dPa)}，呈现向积极方向过渡的趋势。"
                        : $"本次「悲伤 → 转向积极」体验中，NA 变化 {Signed(dNa)}、PA 变化 {Signed(dPa)}；单次自评波动属于正常现象，完整记录已保存。",
                _ => $"PA 变化 {Signed(dPa)}，NA 变化 {Signed(dNa)}。"
            };

            return core + matchNote + "\n声明：本结果仅反映本次主观量表自评变化，不构成医疗诊断或专业心理治疗结论。";
        }

        public static string Signed(int value) => value > 0 ? "+" + value : value.ToString();
    }
}
