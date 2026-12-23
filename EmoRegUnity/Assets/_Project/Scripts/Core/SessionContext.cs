using System;
using System.Collections.Generic;
using UnityEngine;

namespace EmoReg
{
    [Serializable]
    public sealed class SessionContext
    {
        public string sessionId = "";
        public string participantId = "";
        public bool consentAccepted;
        public RunMode runMode = RunMode.Formal;
        public StudyGroup studyGroup = StudyGroup.Experimental;
        public RecognitionMode recognitionMode = RecognitionMode.Preset;
        public EmotionCategory manualEmotionHint = EmotionCategory.Happy;
        public EmotionRecognitionResult recognitionResult;
        public RegulationPathId selectedPathId = RegulationPathId.Happy_Maintain;
        public RegulationRouteConfig activeRoute;

        public PanasSubmission preSurvey = new PanasSubmission();
        public PanasSubmission postSurvey = new PanasSubmission();

        public string startUtc = "";
        public string endUtc = "";
        public float experienceElapsedSeconds;
        public int interactionCount;
        public int tasksCompleted;
        public int tasksTotal;

        public readonly List<InteractionEventRecord> events = new List<InteractionEventRecord>();
        public string savedOutputDirectory = "";
        public string saveStatusMessage = "";
        public bool savedToDisk;

        public float TaskCompletionRate =>
            tasksTotal > 0 ? Mathf.Clamp01((float)tasksCompleted / tasksTotal) : 1f;

        public void Reset(RunMode mode)
        {
            runMode = mode;
            sessionId = GenerateSessionId();
            participantId = mode == RunMode.Demo ? "DEMO" : "";
            consentAccepted = mode == RunMode.Demo;
            studyGroup = StudyGroup.Experimental;
            recognitionMode = RecognitionMode.Preset;
            manualEmotionHint = EmotionCategory.Happy;
            recognitionResult = default;
            selectedPathId = RegulationPathId.Happy_Maintain;
            activeRoute = null;
            preSurvey = new PanasSubmission();
            postSurvey = new PanasSubmission();
            startUtc = "";
            endUtc = "";
            experienceElapsedSeconds = 0f;
            interactionCount = 0;
            tasksCompleted = 0;
            tasksTotal = 0;
            events.Clear();
            savedOutputDirectory = "";
            saveStatusMessage = "";
            savedToDisk = false;
        }

        public static string GenerateSessionId()
        {
            string stamp = DateTime.UtcNow.ToString("yyyyMMddHHmmss");
            string suffix = Guid.NewGuid().ToString("N").Substring(0, 4).ToUpperInvariant();
            return stamp + "_" + suffix;
        }

        public void LogEvent(string eventType, string targetId = "", string detail = "", bool countAsInteraction = true)
        {
            if (countAsInteraction)
            {
                interactionCount++;
            }

            events.Add(new InteractionEventRecord
            {
                eventUtc = DateTime.UtcNow.ToString("o"),
                elapsedSec = experienceElapsedSeconds,
                eventType = eventType ?? "",
                targetId = targetId ?? "",
                detail = detail ?? ""
            });
        }

        public string EvaluateEmotionPanasMatch(PanasScaleConfig config)
        {
            if (config == null || !preSurvey.IsComplete)
            {
                return "unknown";
            }

            int pa = PanasScorer.ComputePositiveScore(preSurvey.answers, config);
            int na = PanasScorer.ComputeNegativeScore(preSurvey.answers, config);
            if (recognitionResult.emotion == EmotionCategory.Happy)
            {
                return pa >= na ? "consistent" : "mismatch";
            }

            return (na >= pa || pa < 25) ? "consistent" : "mismatch";
        }

        public string BuildAnomalyFlags()
        {
            var flags = new List<string>();
            if (preSurvey.IsStraightLine) flags.Add("straight_line_pre");
            if (postSurvey.IsStraightLine) flags.Add("straight_line_post");
            if (preSurvey.IsFastResponse) flags.Add("fast_survey_pre");
            if (postSurvey.IsFastResponse) flags.Add("fast_survey_post");
            return flags.Count == 0 ? "none" : string.Join(";", flags);
        }
    }
}
