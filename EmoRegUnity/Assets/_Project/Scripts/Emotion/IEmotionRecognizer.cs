using System;

namespace EmoReg
{
    public interface IEmotionRecognizer
    {
        RecognitionMode Mode { get; }
        string DisplayName { get; }
        bool IsAvailable { get; }
        EmotionRecognitionResult Recognize(string participantId, EmotionCategory? manualHint = null);
    }

    public sealed class PresetEmotionRecognizer : IEmotionRecognizer
    {
        public RecognitionMode Mode => RecognitionMode.Preset;
        public string DisplayName => "预设情绪输入";
        public bool IsAvailable => true;

        public EmotionRecognitionResult Recognize(string participantId, EmotionCategory? manualHint = null)
        {
            EmotionCategory emotion = manualHint ?? EmotionCategory.Happy;
            return new EmotionRecognitionResult
            {
                emotion = emotion,
                confidence = 1.0f,
                mode = RecognitionMode.Preset,
                providerId = "preset_manual_v1",
                diagnosticNote = "由主试或体验者预设当前核心情绪状态。"
            };
        }
    }

    /// <summary>
    /// Deterministic simulated recognizer seeded by participant ID for reproducible demos and experiments.
    /// </summary>
    public sealed class SimulatedEmotionRecognizer : IEmotionRecognizer
    {
        public RecognitionMode Mode => RecognitionMode.Simulated;
        public string DisplayName => "模拟情绪识别（可复现）";
        public bool IsAvailable => true;

        public EmotionRecognitionResult Recognize(string participantId, EmotionCategory? manualHint = null)
        {
            string seedText = string.IsNullOrWhiteSpace(participantId) ? "DEMO_SEED" : participantId.Trim();
            uint hash = StableFnv1a(seedText);
            EmotionCategory emotion = (hash % 2 == 0) ? EmotionCategory.Happy : EmotionCategory.Sad;
            float confidence = 0.78f + (hash % 17) * 0.01f;

            return new EmotionRecognitionResult
            {
                emotion = emotion,
                confidence = confidence,
                mode = RecognitionMode.Simulated,
                providerId = "simulated_deterministic_v1",
                diagnosticNote = "模拟识别结果（按匿名编号可复现生成，非真实生物/人脸识别）。"
            };
        }

        private static uint StableFnv1a(string text)
        {
            unchecked
            {
                uint hash = 2166136261u;
                for (int i = 0; i < text.Length; i++)
                {
                    hash ^= text[i];
                    hash *= 16777619u;
                }
                return hash;
            }
        }
    }

    /// <summary>
    /// Reserved extension point for future WebCamTexture + local ONNX / Python face expression service.
    /// Does not require camera hardware in v2.1; falls back cleanly with explicit diagnostic message.
    /// </summary>
    public sealed class WebcamFaceRecognizerStub : IEmotionRecognizer
    {
        public RecognitionMode Mode => RecognitionMode.WebcamFace;
        public string DisplayName => "实时人脸情绪识别（预留扩展接口）";
        public bool IsAvailable => false;

        public EmotionRecognitionResult Recognize(string participantId, EmotionCategory? manualHint = null)
        {
            EmotionCategory fallback = manualHint ?? EmotionCategory.Happy;
            return new EmotionRecognitionResult
            {
                emotion = fallback,
                confidence = 0f,
                mode = RecognitionMode.WebcamFace,
                providerId = "webcam_face_stub_v1",
                diagnosticNote = "当前版本仅预留 IEmotionRecognizer 人脸接口桩，未接入实时摄像头模型，已安全回退。"
            };
        }
    }

    public static class EmotionRecognizerFactory
    {
        public static IEmotionRecognizer Create(RecognitionMode mode) => mode switch
        {
            RecognitionMode.Preset => new PresetEmotionRecognizer(),
            RecognitionMode.Simulated => new SimulatedEmotionRecognizer(),
            _ => new WebcamFaceRecognizerStub()
        };
    }
}
