using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace EmoReg
{
    public static class StoragePathProvider
    {
        public static string GetFormalRecordsDirectory(string overrideRoot = null)
        {
            if (!string.IsNullOrWhiteSpace(overrideRoot))
            {
                return overrideRoot;
            }

            string envRoot = Environment.GetEnvironmentVariable("UNIEMOREG_DATA_ROOT");
            if (!string.IsNullOrWhiteSpace(envRoot))
            {
                return Path.Combine(envRoot, "StudyRecords", "Formal");
            }

            return Path.Combine(Application.persistentDataPath, "StudyRecords", "Formal");
        }
    }

    [Serializable]
    public struct SavedSessionSummary
    {
        public string sessionId;
        public string participantId;
        public string group;
        public string emotion;
        public string regulationPath;
        public string startUtc;
        public string prePa;
        public string postPa;
        public string deltaPa;
        public string preNa;
        public string postNa;
        public string deltaNa;
        public string anomalyFlags;
    }

    [Serializable]
    public struct GroupComparisonStats
    {
        public int expCount;
        public float expMeanDeltaPa;
        public float expMeanDeltaNa;
        public int ctrlCount;
        public float ctrlMeanDeltaPa;
        public float ctrlMeanDeltaNa;
        public int happyMaintainCount;
        public int happyCalmCount;
        public int sadCalmCount;
        public int sadPositiveCount;
    }

    public static class StudyDataRepository
    {
        private static readonly UTF8Encoding Utf8Bom = new UTF8Encoding(true);

        public const string SessionsFileName = "sessions.csv";
        public const string ItemsFileName = "panas_items.csv";
        public const string EventsFileName = "events.csv";

        public static bool SaveFormalSession(SessionContext ctx, PanasScaleConfig panasConfig, string overrideDir = null)
        {
            if (ctx == null || panasConfig == null)
            {
                return false;
            }

            if (ctx.runMode != RunMode.Formal)
            {
                ctx.savedToDisk = false;
                ctx.saveStatusMessage = "答辩快捷演示模式不写入正式研究数据目录。";
                return true;
            }

            panasConfig.EnsureValid();
            string directory = StoragePathProvider.GetFormalRecordsDirectory(overrideDir);

            try
            {
                Directory.CreateDirectory(directory);

                int prePa = PanasScorer.ComputePositiveScore(ctx.preSurvey.answers, panasConfig);
                int preNa = PanasScorer.ComputeNegativeScore(ctx.preSurvey.answers, panasConfig);
                int postPa = PanasScorer.ComputePositiveScore(ctx.postSurvey.answers, panasConfig);
                int postNa = PanasScorer.ComputeNegativeScore(ctx.postSurvey.answers, panasConfig);
                string match = ctx.EvaluateEmotionPanasMatch(panasConfig);
                string anomaly = ctx.BuildAnomalyFlags();

                WriteSessionRow(directory, ctx, prePa, preNa, postPa, postNa, match, anomaly);
                WritePanasItems(directory, ctx, panasConfig);
                WriteEvents(directory, ctx);

                ctx.savedOutputDirectory = directory;
                ctx.savedToDisk = true;
                ctx.saveStatusMessage = "三表 CSV 已保存至：" + directory;
                return true;
            }
            catch (Exception ex)
            {
                ctx.savedToDisk = false;
                ctx.saveStatusMessage = "数据保存失败：" + ex.Message;
                Debug.LogError("[EmoReg.Data] Failed to save study records: " + ex);
                return false;
            }
        }

        private static void WriteSessionRow(
            string directory,
            SessionContext ctx,
            int prePa,
            int preNa,
            int postPa,
            int postNa,
            string emotionMatch,
            string anomalyFlags)
        {
            string path = Path.Combine(directory, SessionsFileName);
            bool isNew = !File.Exists(path);
            using var writer = new StreamWriter(path, true, Utf8Bom);
            if (isNew)
            {
                writer.WriteLine(
                    "session_id,participant_id,group,run_mode,recognition_mode,input_emotion,recognition_confidence," +
                    "regulation_path,scene_id,start_utc,end_utc,duration_sec,interaction_count,task_completed_count," +
                    "task_total_count,task_completion_rate,pre_pa,pre_na,post_pa,post_na,delta_pa,delta_na," +
                    "pre_survey_sec,post_survey_sec,emotion_panas_match,anomaly_flags,app_version");
            }

            string sceneId = ctx.activeRoute != null ? ctx.activeRoute.sceneName : "";
            var sb = new StringBuilder();
            AppendCsv(sb, ctx.sessionId, true);
            AppendCsv(sb, ctx.participantId);
            AppendCsv(sb, EmoRegLabels.GroupCode(ctx.studyGroup));
            AppendCsv(sb, EmoRegLabels.RunModeCode(ctx.runMode));
            AppendCsv(sb, EmoRegLabels.RecognitionModeCode(ctx.recognitionResult.mode));
            AppendCsv(sb, ctx.recognitionResult.EmotionCode);
            AppendRaw(sb, ctx.recognitionResult.confidence.ToString("F2", CultureInfo.InvariantCulture));
            AppendCsv(sb, ctx.selectedPathId.ToString());
            AppendCsv(sb, sceneId);
            AppendCsv(sb, ctx.startUtc);
            AppendCsv(sb, ctx.endUtc);
            AppendRaw(sb, ctx.experienceElapsedSeconds.ToString("F2", CultureInfo.InvariantCulture));
            AppendRaw(sb, ctx.interactionCount.ToString(CultureInfo.InvariantCulture));
            AppendRaw(sb, ctx.tasksCompleted.ToString(CultureInfo.InvariantCulture));
            AppendRaw(sb, ctx.tasksTotal.ToString(CultureInfo.InvariantCulture));
            AppendRaw(sb, ctx.TaskCompletionRate.ToString("F3", CultureInfo.InvariantCulture));
            AppendRaw(sb, prePa.ToString(CultureInfo.InvariantCulture));
            AppendRaw(sb, preNa.ToString(CultureInfo.InvariantCulture));
            AppendRaw(sb, postPa.ToString(CultureInfo.InvariantCulture));
            AppendRaw(sb, postNa.ToString(CultureInfo.InvariantCulture));
            AppendRaw(sb, (postPa - prePa).ToString(CultureInfo.InvariantCulture));
            AppendRaw(sb, (postNa - preNa).ToString(CultureInfo.InvariantCulture));
            AppendRaw(sb, ctx.preSurvey.durationSeconds.ToString("F2", CultureInfo.InvariantCulture));
            AppendRaw(sb, ctx.postSurvey.durationSeconds.ToString("F2", CultureInfo.InvariantCulture));
            AppendCsv(sb, emotionMatch);
            AppendCsv(sb, anomalyFlags);
            AppendCsv(sb, Application.version);
            writer.WriteLine(sb.ToString());
        }

        private static void WritePanasItems(string directory, SessionContext ctx, PanasScaleConfig config)
        {
            string path = Path.Combine(directory, ItemsFileName);
            bool isNew = !File.Exists(path);
            using var writer = new StreamWriter(path, true, Utf8Bom);
            if (isNew)
            {
                writer.WriteLine("session_id,participant_id,stage,item_index,item_label,dimension,score");
            }

            WriteStageItems(writer, ctx.sessionId, ctx.participantId, "pre", ctx.preSurvey.answers, config);
            WriteStageItems(writer, ctx.sessionId, ctx.participantId, "post", ctx.postSurvey.answers, config);
        }

        private static void WriteStageItems(
            StreamWriter writer,
            string sessionId,
            string participantId,
            string stage,
            int[] answers,
            PanasScaleConfig config)
        {
            for (int i = 0; i < PanasScaleConfig.ItemCount; i++)
            {
                var item = config.items[i];
                var sb = new StringBuilder();
                AppendCsv(sb, sessionId, true);
                AppendCsv(sb, participantId);
                AppendCsv(sb, stage);
                AppendRaw(sb, item.index.ToString(CultureInfo.InvariantCulture));
                AppendCsv(sb, item.label);
                AppendCsv(sb, item.isPositive ? "PA" : "NA");
                AppendRaw(sb, answers[i].ToString(CultureInfo.InvariantCulture));
                writer.WriteLine(sb.ToString());
            }
        }

        private static void WriteEvents(string directory, SessionContext ctx)
        {
            string path = Path.Combine(directory, EventsFileName);
            bool isNew = !File.Exists(path);
            using var writer = new StreamWriter(path, true, Utf8Bom);
            if (isNew)
            {
                writer.WriteLine("session_id,participant_id,event_utc,elapsed_sec,event_type,target_id,detail");
            }

            for (int i = 0; i < ctx.events.Count; i++)
            {
                var ev = ctx.events[i];
                var sb = new StringBuilder();
                AppendCsv(sb, ctx.sessionId, true);
                AppendCsv(sb, ctx.participantId);
                AppendCsv(sb, ev.eventUtc);
                AppendRaw(sb, ev.elapsedSec.ToString("F2", CultureInfo.InvariantCulture));
                AppendCsv(sb, ev.eventType);
                AppendCsv(sb, ev.targetId);
                AppendCsv(sb, ev.detail);
                writer.WriteLine(sb.ToString());
            }
        }

        public static List<SavedSessionSummary> LoadSessionSummaries(string overrideDir = null)
        {
            var list = new List<SavedSessionSummary>();
            string path = Path.Combine(StoragePathProvider.GetFormalRecordsDirectory(overrideDir), SessionsFileName);
            if (!File.Exists(path)) return list;

            try
            {
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                for (int i = 1; i < lines.Length; i++)
                {
                    if (string.IsNullOrWhiteSpace(lines[i])) continue;
                    List<string> cols = ParseCsvLine(lines[i]);
                    if (cols.Count < 26) continue;
                    list.Add(new SavedSessionSummary
                    {
                        sessionId = cols[0],
                        participantId = cols[1],
                        group = cols[2],
                        emotion = cols[5],
                        regulationPath = cols[7],
                        startUtc = cols[9],
                        prePa = cols[16],
                        preNa = cols[17],
                        postPa = cols[18],
                        postNa = cols[19],
                        deltaPa = cols[20],
                        deltaNa = cols[21],
                        anomalyFlags = cols[25]
                    });
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[EmoReg.Data] Failed reading sessions.csv: " + ex.Message);
            }

            return list;
        }

        public static GroupComparisonStats ComputeGroupComparison(List<SavedSessionSummary> summaries)
        {
            var stats = new GroupComparisonStats();
            if (summaries == null || summaries.Count == 0) return stats;

            float expDpaSum = 0f, expDnaSum = 0f;
            float ctrlDpaSum = 0f, ctrlDnaSum = 0f;

            for (int i = 0; i < summaries.Count; i++)
            {
                SavedSessionSummary s = summaries[i];
                float.TryParse(s.deltaPa, NumberStyles.Float, CultureInfo.InvariantCulture, out float dpa);
                float.TryParse(s.deltaNa, NumberStyles.Float, CultureInfo.InvariantCulture, out float dna);

                if (string.Equals(s.group, "Control", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(s.regulationPath, "Control_FreeRoam", StringComparison.OrdinalIgnoreCase))
                {
                    stats.ctrlCount++;
                    ctrlDpaSum += dpa;
                    ctrlDnaSum += dna;
                }
                else
                {
                    stats.expCount++;
                    expDpaSum += dpa;
                    expDnaSum += dna;
                    if (s.regulationPath == "Happy_Maintain") stats.happyMaintainCount++;
                    else if (s.regulationPath == "Happy_CalmDown") stats.happyCalmCount++;
                    else if (s.regulationPath == "Sad_ToCalm") stats.sadCalmCount++;
                    else if (s.regulationPath == "Sad_ToPositive") stats.sadPositiveCount++;
                }
            }

            if (stats.expCount > 0)
            {
                stats.expMeanDeltaPa = expDpaSum / stats.expCount;
                stats.expMeanDeltaNa = expDnaSum / stats.expCount;
            }
            if (stats.ctrlCount > 0)
            {
                stats.ctrlMeanDeltaPa = ctrlDpaSum / stats.ctrlCount;
                stats.ctrlMeanDeltaNa = ctrlDnaSum / stats.ctrlCount;
            }
            return stats;
        }

        private static void AppendCsv(StringBuilder sb, string value, bool first = false)
        {
            if (!first) sb.Append(',');
            sb.Append('"').Append((value ?? "").Replace("\"", "\"\"")).Append('"');
        }

        private static void AppendRaw(StringBuilder sb, string raw)
        {
            sb.Append(',').Append(raw);
        }

        private static List<string> ParseCsvLine(string line)
        {
            var result = new List<string>();
            var current = new StringBuilder();
            bool inQuotes = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (inQuotes)
                {
                    if (c == '"' && i + 1 < line.Length && line[i + 1] == '"')
                    {
                        current.Append('"');
                        i++;
                    }
                    else if (c == '"')
                    {
                        inQuotes = false;
                    }
                    else
                    {
                        current.Append(c);
                    }
                }
                else
                {
                    if (c == '"') inQuotes = true;
                    else if (c == ',') { result.Add(current.ToString()); current.Clear(); }
                    else current.Append(c);
                }
            }
            result.Add(current.ToString());
            return result;
        }
    }
}
