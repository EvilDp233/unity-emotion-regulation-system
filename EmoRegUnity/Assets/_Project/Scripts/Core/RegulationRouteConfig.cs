using UnityEngine;

namespace EmoReg
{
    [CreateAssetMenu(fileName = "RouteConfig", menuName = "EmoReg/Regulation Route Config")]
    public sealed class RegulationRouteConfig : ScriptableObject
    {
        [Header("Identity")]
        public RegulationPathId pathId;
        public string displayName = "晨曦花谷";
        public string regulationGoalLabel = "维持积极情绪";
        [TextArea(2, 4)]
        public string shortDescription = "在暖金晨光与繁花草甸间收集微光，巩固当下愉悦体验。";
        public EmotionCategory primaryEmotion = EmotionCategory.Happy;
        public RegulationKernelType kernelType = RegulationKernelType.CollectibleMote;
        public string sceneName = "01_Happy_DawnValley";
        public string landmarkSlotId = "landmark.dawn_valley";
        public Color accentColor = new Color(0.84f, 0.65f, 0.30f, 1f);

        [Header("Timing & Task Target")]
        public float formalDurationSeconds = 360f;
        public float demoDurationSeconds = 120f;
        public int targetTaskCount = 6;
        public bool enableScenicOrbitOption = true;

        [Header("Environment Atmosphere")]
        public AtmosphereProfile atmosphere;

        [Header("Flower Fairy Dialogue Script")]
        [TextArea(2, 3)]
        public string entryGuideLine = "你好，我是林间花精灵。慢慢走走，把闪着暖光的小光种收进手记吧。";
        [TextArea(2, 3)]
        public string completeGuideLine = "这一程的微光已经收齐了，你可以继续欣赏风景，或准备好后进入后测。";
        public string[] progressGuideLines =
        {
            "留意阳光穿过枝叶的颜色，这份轻松值得多停留一会儿。",
            "每一次小小的收集，都是在帮记忆留住此刻的温暖。",
            "不急不赶，按自己最舒服的步伐前行就好。"
        };

        [Header("Optional Reflection Step")]
        public bool includeReflectionChoice = true;
        public string reflectionPrompt = "此刻，你想把哪一份温暖带出花谷？";
        public string[] reflectionChoices =
        {
            "记住今天让我嘴角上扬的小事",
            "把这份轻盈与好奇留给接下来的日子"
        };

        [Header("Result Page Interpretation")]
        public string resultFocusTitle = "关注指标：积极情感（PA）高位维持";
        [TextArea(2, 4)]
        public string resultFocusHint = "本路径面向高兴状态下的积极情绪延续，重点观察体验前后 PA 是否维持在较高或稳定水平。";

        public float GetDuration(RunMode mode) =>
            mode == RunMode.Demo ? Mathf.Max(20f, demoDurationSeconds) : Mathf.Max(30f, formalDurationSeconds);
    }
}
