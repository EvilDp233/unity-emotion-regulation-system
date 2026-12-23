using System;

namespace EmoReg
{
    public enum AppState
    {
        MainHub = 0,
        FormalSetup = 1,
        DemoSetup = 2,
        Recognition = 3,
        PanasPre = 4,
        RouteSelection = 5,
        RegulationPlay = 6,
        PanasPost = 7,
        Result = 8,
        Records = 9
    }

    public enum RunMode
    {
        Formal = 0,
        Demo = 1
    }

    public enum StudyGroup
    {
        Experimental = 0,
        Control = 1
    }

    public enum EmotionCategory
    {
        Happy = 0,
        Sad = 1
    }

    public enum RecognitionMode
    {
        Preset = 0,
        Simulated = 1,
        WebcamFace = 2
    }

    public enum RegulationPathId
    {
        Happy_Maintain = 0,
        Happy_CalmDown = 1,
        Sad_ToCalm = 2,
        Sad_ToPositive = 3,
        Control_FreeRoam = 4
    }

    public enum RegulationKernelType
    {
        CollectibleMote = 0,
        FairyBreath = 1,
        FogClear = 2,
        LightAwaken = 3,
        FreeRoam = 4
    }

    public enum AmbientAudioMood
    {
        DawnMeadow = 0,
        DuskLake = 1,
        RainForest = 2,
        FireflyGorge = 3
    }

    [Serializable]
    public struct EmotionRecognitionResult
    {
        public EmotionCategory emotion;
        public float confidence;
        public RecognitionMode mode;
        public string providerId;
        public string diagnosticNote;

        public string EmotionCode => emotion == EmotionCategory.Happy ? "happy" : "sad";
        public string EmotionDisplayName => emotion == EmotionCategory.Happy ? "高兴" : "悲伤";
    }

    [Serializable]
    public struct InteractionEventRecord
    {
        public string eventUtc;
        public float elapsedSec;
        public string eventType;
        public string targetId;
        public string detail;
    }

    public static class EmoRegLabels
    {
        public static string EmotionZh(EmotionCategory emotion) =>
            emotion == EmotionCategory.Happy ? "高兴" : "悲伤";

        public static string GroupZh(StudyGroup group) =>
            group == StudyGroup.Experimental ? "实验组（引导调节）" : "对照组（自由探索）";

        public static string GroupCode(StudyGroup group) =>
            group == StudyGroup.Experimental ? "experimental" : "control";

        public static string RecognitionModeZh(RecognitionMode mode) => mode switch
        {
            RecognitionMode.Preset => "预设输入",
            RecognitionMode.Simulated => "模拟情绪识别",
            _ => "人脸识别接口（预留）"
        };

        public static string RecognitionModeCode(RecognitionMode mode) => mode switch
        {
            RecognitionMode.Preset => "preset",
            RecognitionMode.Simulated => "simulated",
            _ => "webcam_face"
        };

        public static string RunModeCode(RunMode mode) =>
            mode == RunMode.Formal ? "formal" : "demo";
    }
}
