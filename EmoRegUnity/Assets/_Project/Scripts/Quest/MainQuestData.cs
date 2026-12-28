using System;
using UnityEngine;

namespace EmoReg
{
    public enum FairyMood
    {
        Smile = 0,
        Calm = 1,
        Empathy = 2,
        Celebrate = 3
    }

    public enum QuestMiniGameType
    {
        None = 0,
        GatherMotes = 1,
        SavoringViewpoint = 2,
        MeadowBloom = 3,
        LakeLanternRelease = 4,
        PacedBreathSync = 5,
        FogClear = 6,
        SensoryGrounding = 7,
        EchoSequence = 8,
        ReflectionAnchor = 9
    }

    [Serializable]
    public sealed class QuestActDefinition
    {
        public int actIndex;
        public string actRoman = "I";
        public string actTitle = "";
        public string shortObjective = "";
        public string guidanceHint = "";
        public string wayfindingDirectionHint = "";
        public string grossStageTag = "";
        public string grossStageCode = "";
        public string journalGrossExplain = "";
        public QuestMiniGameType miniGameType = QuestMiniGameType.None;
        public int targetCount = 1;
        public FairyMood introMood = FairyMood.Smile;
        public string introDialogue = "";
        public FairyMood completeMood = FairyMood.Celebrate;
        public string completeDialogue = "";
        public Vector3 regionLocalOffset = Vector3.zero;
        public string reflectionPrompt = "";
        public string[] reflectionChoices = Array.Empty<string>();
    }

    /// <summary>
    /// Canonical 4-act Procedural Rhetoric main quest scripts for all 4 guided emotion regulation paths,
    /// strictly aligned with Gross's Process Model of Emotion Regulation and 05_OpenWorld_SylvaRealm geometry.
    /// Returns an empty array for Control_FreeRoam to guarantee strict experimental control isolation.
    /// </summary>
    public static class MainQuestCatalog
    {
        public static QuestActDefinition[] GetActsForPath(RegulationPathId pathId)
        {
            switch (pathId)
            {
                case RegulationPathId.Happy_Maintain:
                    return BuildHappyMaintainActs();
                case RegulationPathId.Happy_CalmDown:
                    return BuildHappyCalmDownActs();
                case RegulationPathId.Sad_ToCalm:
                    return BuildSadToCalmActs();
                case RegulationPathId.Sad_ToPositive:
                    return BuildSadToPositiveActs();
                default:
                    return Array.Empty<QuestActDefinition>();
            }
        }

        public static string GetPathChapterTitle(RegulationPathId pathId) => pathId switch
        {
            RegulationPathId.Happy_Maintain => "晨曦花谷 · 留住暖光",
            RegulationPathId.Happy_CalmDown => "暮色湖畔 · 静水调息",
            RegulationPathId.Sad_ToCalm => "雨雾深林 · 渐归清朗",
            RegulationPathId.Sad_ToPositive => "萤火幽谷 · 循光破晓",
            _ => "中央草原 · 自由漫游"
        };

        public static string GetPathSealName(RegulationPathId pathId) => pathId switch
        {
            RegulationPathId.Happy_Maintain => "晨光品尝印记",
            RegulationPathId.Happy_CalmDown => "静水呼吸印记",
            RegulationPathId.Sad_ToCalm => "晴林着陆印记",
            RegulationPathId.Sad_ToPositive => "破晓微光印记",
            _ => "林间漫步印记"
        };

        public static string GetFairySpeakerTitle(RegulationPathId pathId) => pathId switch
        {
            RegulationPathId.Happy_Maintain => "林间花精灵 · 晨曦引路者",
            RegulationPathId.Happy_CalmDown => "林间花精灵 · 暮色伴行者",
            RegulationPathId.Sad_ToCalm => "林间花精灵 · 雨林倾听者",
            RegulationPathId.Sad_ToPositive => "林间花精灵 · 萤火引路者",
            _ => "林间花精灵"
        };

        public static string GetPathGrossTip(RegulationPathId pathId) => pathId switch
        {
            RegulationPathId.Happy_Maintain =>
                "积极品尝（Savoring）小科普：当愉悦情绪出现时，刻意放慢脚步、用感官细细留意眼前光影与美好细节，有助于延长正向情绪体验并加深温暖记忆的编码。",
            RegulationPathId.Happy_CalmDown =>
                "反应调节（Paced Breathing）小科普：在兴奋或高唤醒状态后，每分钟约 6 次的慢节奏 4-2-4 呼吸与轻柔水波节律，能帮助副交感神经平稳接管，让身心自然沉静下来。",
            RegulationPathId.Sad_ToCalm =>
                "感官着陆（Sensory Grounding）小科普：情绪低落时思绪容易陷入反刍。把注意力温和地带回当下听见、看见与触碰到的真实感官细节，能帮助大脑安全回到此时此地。",
            RegulationPathId.Sad_ToPositive =>
                "行为激活与认知重评（Behavioral Activation）小科普：在低谷期不必强迫立刻振作，完成一个微小而具体的行动就能带来温和的正向回声，慢慢点亮重新出发的力量。",
            _ =>
                "自由漫游说明：本模式为对照体验环境，您可以按自己的舒适节奏在森境草原中自由欣赏光影与风声。"
        };

        // ------------------------------------------------------------------ 1. Happy_Maintain (晨曦花谷)
        // Spawn (198, y, 118) facing south toward (196, y, 96): +Z is South toward overlook ridge, -Z is North toward Great Tree.

        private static QuestActDefinition[] BuildHappyMaintainActs()
        {
            return new[]
            {
                new QuestActDefinition
                {
                    actIndex = 0,
                    actRoman = "I",
                    actTitle = "初入花谷 · 拾光",
                    shortObjective = "沿南区花径收集 5 枚晨光光种",
                    guidanceHint = "靠近发光的晨光光种按 [E] 收入，也可按 [1] 微光牵引或鼠标点击。",
                    wayfindingDirectionHint = "沿着南边的晨曦花径往前走，亮晶晶的光种就浮在花丛上方。",
                    grossStageTag = "情境选择 / 注意分配",
                    grossStageCode = "SituationSelection",
                    journalGrossExplain = "步入温暖明朗的晨曦花谷，用轻盈的拾光动作将注意力锚定在当下的细微美好上。",
                    miniGameType = QuestMiniGameType.GatherMotes,
                    targetCount = 5,
                    introMood = FairyMood.Smile,
                    introDialogue = "早安呀！晨风刚拂过花谷，陪我慢慢走走，留意阳光穿过花瓣的颜色，把闪着暖光的小光种收进手记吧。",
                    completeMood = FairyMood.Celebrate,
                    completeDialogue = "五枚晨光光种都在指尖发亮了，花瓣也跟着轻快地飘起来了呢。",
                    regionLocalOffset = new Vector3(0f, 0f, 10f)
                },
                new QuestActDefinition
                {
                    actIndex = 1,
                    actRoman = "II",
                    actTitle = "坡地远眺 · 定格美好",
                    shortObjective = "登上观景石台，完成「美好定格」",
                    guidanceHint = "走到花坡上的观景石台按 [E]，在 15 秒慢环景中轻点 3 处光圈定格此刻美好。",
                    wayfindingDirectionHint = "往南边高一点的花坡上走，就能看见暖阳照耀的观景石台啦。",
                    grossStageTag = "注意分配 · 积极品尝",
                    grossStageCode = "AttentionDeployment",
                    journalGrossExplain = "通过「美好定格」放慢目光，主动选取 3 个视觉小确幸，把愉悦体验从瞬间延展为清晰记忆。",
                    miniGameType = QuestMiniGameType.SavoringViewpoint,
                    targetCount = 3,
                    introMood = FairyMood.Smile,
                    introDialogue = "前方的观景石台可以望见整片花谷和大树，我们去那里停一停，把最让你舒心的风景定格进眼底吧。",
                    completeMood = FairyMood.Celebrate,
                    completeDialogue = "真好呀，把这一刻的小确幸好好存进眼底了。下坡时也可以顺手试试 [4] 风翼轻盈滑翔哦！",
                    regionLocalOffset = new Vector3(0f, 0f, 26f)
                },
                new QuestActDefinition
                {
                    actIndex = 2,
                    actRoman = "III",
                    actTitle = "轻风共鸣 · 绽放",
                    shortObjective = "前往中央过渡花圃，唤起暖金花浪",
                    guidanceHint = "抵达花圃光环处按 [E]（或施放 [3] 清风驱雾波），唤起 360° 暖金花海草浪。",
                    wayfindingDirectionHint = "转身往北边的中央大树方向走，温暖的花圃就在草甸坡下。",
                    grossStageTag = "情境修改 · 正向放大",
                    grossStageCode = "SituationModification",
                    journalGrossExplain = "主动触发清风与花海的正向回响，让身体感受与环境节律一起变得轻盈舒展。",
                    miniGameType = QuestMiniGameType.MeadowBloom,
                    targetCount = 1,
                    introMood = FairyMood.Smile,
                    introDialogue = "前面过渡花圃里的野花正等着一阵轻风呢，去唤起一阵暖金花浪，感受身心跟着草浪轻盈起来吧。",
                    completeMood = FairyMood.Celebrate,
                    completeDialogue = "看呀，整片花海都被你的轻风点亮了，连空气都带着淡淡的花香呢。",
                    regionLocalOffset = new Vector3(1.5f, 0f, -16f)
                },
                new QuestActDefinition
                {
                    actIndex = 3,
                    actRoman = "IV",
                    actTitle = "记忆花灯 · 封存温暖",
                    shortObjective = "点亮记忆花灯，封存今天的一份美好",
                    guidanceHint = "靠近发光的记忆花灯按 [E]，在羊皮卷上选一句想带出花谷的温暖记忆。",
                    wayfindingDirectionHint = "顺着花圃再往北走一小段，温暖的记忆花灯就在前方亮着。",
                    grossStageTag = "认知改变 · 正向锚定",
                    grossStageCode = "CognitiveChange",
                    journalGrossExplain = "用一句温润的心愿为愉悦体验命名封存，让积极情绪在离开场景后仍能持续回温。",
                    miniGameType = QuestMiniGameType.ReflectionAnchor,
                    targetCount = 1,
                    introMood = FairyMood.Smile,
                    introDialogue = "这一程的暖光都收进花谷啦，最后去点亮记忆花灯，挑一份最想带回日常的小美好封存起来吧。",
                    completeMood = FairyMood.Celebrate,
                    completeDialogue = "这份温暖已经悄悄存进手记里啦。你可以在花谷再多逛一会儿，准备好后随时进入后测记录此刻感受。",
                    regionLocalOffset = new Vector3(2.7f, 0f, -30f),
                    reflectionPrompt = "此刻，你想把哪一份美好带出晨曦花谷？",
                    reflectionChoices = new[]
                    {
                        "记住今天让我嘴角上扬的小事",
                        "把阳光与清风里的轻盈感留给接下来的日子",
                        "继续保持好奇，去留意生活里微小的温暖"
                    }
                }
            };
        }

        // ------------------------------------------------------------------ 2. Happy_CalmDown (暮色湖畔)
        // Spawn (134, y, 200) facing west toward (116, y, 200): +Z is West along pier toward BreathMeditationDeck.

        private static QuestActDefinition[] BuildHappyCalmDownActs()
        {
            return new[]
            {
                new QuestActDefinition
                {
                    actIndex = 0,
                    actRoman = "I",
                    actTitle = "步入暮色 · 听水",
                    shortObjective = "走近湖畔步道，轻触湖岸风铃灯",
                    guidanceHint = "沿湖畔木栈道向前走近风铃灯，按 [E] 或点击轻触，放慢脚步听听水声。",
                    wayfindingDirectionHint = "顺着正西方的木栈道往前走几步，湖畔风铃灯就在浅水岸边。",
                    grossStageTag = "情境选择 · 减缓唤醒",
                    grossStageCode = "SituationSelection",
                    journalGrossExplain = "从高唤醒的兴奋过渡到柔和晚霞与湖水节律，温和接纳愉悦并自然放慢节奏。",
                    miniGameType = QuestMiniGameType.None,
                    targetCount = 1,
                    introMood = FairyMood.Calm,
                    introDialogue = "兴奋的感觉很棒呀。现在傍晚的风吹过湖面了，陪我走近岸边，慢慢把脚步和节奏放轻一点吧。",
                    completeMood = FairyMood.Calm,
                    completeDialogue = "晚霞柔下来了，湖水轻轻拍打木桩的声音是不是很安心？",
                    regionLocalOffset = new Vector3(0f, 0f, 6f)
                },
                new QuestActDefinition
                {
                    actIndex = 1,
                    actRoman = "II",
                    actTitle = "湖面浮灯 · 轻放",
                    shortObjective = "依次在 3 处放灯点轻放祈愿水灯",
                    guidanceHint = "沿着木栈道两侧走近 3 处莲花水灯，按 [E] 或点击将它们轻轻推入暮色湖面。",
                    wayfindingDirectionHint = "沿着木栈道往湖心方向缓步前行，两侧共有三处泛着暖光的放灯点。",
                    grossStageTag = "情境修改 · 注意下沉",
                    grossStageCode = "SituationModification",
                    journalGrossExplain = "亲手将跃动的思绪托付给漂远的水灯，借由舒缓的水波涟漪引导高唤醒逐步下沉。",
                    miniGameType = QuestMiniGameType.LakeLanternRelease,
                    targetCount = 3,
                    introMood = FairyMood.Calm,
                    introDialogue = "木栈道边备好了三盏莲花祈愿灯，把飞快跳动的念头轻轻放进水灯里，看它们顺着湖面缓缓漂远吧。",
                    completeMood = FairyMood.Calm,
                    completeDialogue = "三盏暖灯在水面上轻轻摇曳，暮色也沉淀成温柔的靛蓝色了。",
                    regionLocalOffset = new Vector3(0f, 0f, 11f)
                },
                new QuestActDefinition
                {
                    actIndex = 2,
                    actRoman = "III",
                    actTitle = "栈道息语 · 共鸣呼吸",
                    shortObjective = "在木栈道尽头完成 4 轮 4-2-4 节律呼吸",
                    guidanceHint = "抵达栈道尽头灯台按 [E] 开启共鸣呼吸；可按住 [Space]/左键跟随吸气，松开呼气，不按也会温和引导。",
                    wayfindingDirectionHint = "一直走到正西方木栈道尽头的圆形观湖平台，呼吸灯台就在前方。",
                    grossStageTag = "反应调节 · 节律呼吸",
                    grossStageCode = "ResponseModulation",
                    journalGrossExplain = "通过 4 秒吸气—2 秒停顿—4 秒呼气的慢节律呼吸共鸣，让心率与情绪唤醒度柔和回落至宁静区间。",
                    miniGameType = QuestMiniGameType.PacedBreathSync,
                    targetCount = 4,
                    introMood = FairyMood.Calm,
                    introDialogue = "来木栈道尽头坐一会儿吧。跟着我的翅膀和青蓝光罩一起呼吸：吸气舒展、轻停安稳、呼气沉静。",
                    completeMood = FairyMood.Smile,
                    completeDialogue = "四轮呼吸走完啦，感觉肩膀和心口是不是比刚才更舒展沉静了呢？",
                    regionLocalOffset = new Vector3(0f, 0f, 17.2f)
                },
                new QuestActDefinition
                {
                    actIndex = 3,
                    actRoman = "IV",
                    actTitle = "静夜回望 · 安驻",
                    shortObjective = "在木栈道凝望静湖，记录此刻安稳感受",
                    guidanceHint = "在静谧湖畔灯台旁按 [E]，选一句最贴近此刻身体安稳状态的词句。",
                    wayfindingDirectionHint = "就在栈道尽头的呼吸灯台旁，回头轻触静息锚点即可收束旅程。",
                    grossStageTag = "认知改变 · 静息锚定",
                    grossStageCode = "CognitiveChange",
                    journalGrossExplain = "觉察并命名身体此刻的放松信号，巩固由热烈转入沉静的内在稳定感。",
                    miniGameType = QuestMiniGameType.ReflectionAnchor,
                    targetCount = 1,
                    introMood = FairyMood.Calm,
                    introDialogue = "靛蓝的暮色把湖面照得好静呀。轻轻感受一下现在的身体，挑一句最贴近这份安稳的话收进手记吧。",
                    completeMood = FairyMood.Smile,
                    completeDialogue = "你已经很温柔地完成了这次平复之旅。可以再听一会儿湖水，准备好后随时进入后测哦。",
                    regionLocalOffset = new Vector3(0f, 0f, 17.6f),
                    reflectionPrompt = "此刻在靛蓝暮色的湖畔，你感受到的安稳是怎样的？",
                    reflectionChoices = new[]
                    {
                        "肩颈慢慢放松了下来",
                        "呼吸变得更深、更平稳了",
                        "思绪像晚风后的湖面一样安静清澈"
                    }
                }
            };
        }

        // ------------------------------------------------------------------ 3. Sad_ToCalm (雨雾深林)
        // Spawn (198, y, 286) facing north toward (198, y, 318): +Z is North toward mossy stone shrine.

        private static QuestActDefinition[] BuildSadToCalmActs()
        {
            return new[]
            {
                new QuestActDefinition
                {
                    actIndex = 0,
                    actRoman = "I",
                    actTitle = "撑伞入林 · 接纳",
                    shortObjective = "走近林间入口石灯，点亮陪伴微光",
                    guidanceHint = "沿湿润石阶前行至林间入口石灯，按 [E] 或点击点亮微暖灯光。",
                    wayfindingDirectionHint = "顺着正北方的林间石阶走几步，入口处的微暖石灯正在等你。",
                    grossStageTag = "情境选择 · 非评判接纳",
                    grossStageCode = "SituationSelection",
                    journalGrossExplain = "允许悲伤与低落被温和看见，在不被催促振作的安全陪伴中开启情绪着陆。",
                    miniGameType = QuestMiniGameType.None,
                    targetCount = 1,
                    introMood = FairyMood.Empathy,
                    introDialogue = "有点难过也没关系，不用急着好起来。我先陪你在林口点亮一盏小小的暖灯，慢慢走就好。",
                    completeMood = FairyMood.Calm,
                    completeDialogue = "微暖的灯光亮起来了，无论雨声多大，我会一直飞在你身旁。",
                    regionLocalOffset = new Vector3(0f, 0f, 8f)
                },
                new QuestActDefinition
                {
                    actIndex = 1,
                    actRoman = "II",
                    actTitle = "清风散雾 · 开阔",
                    shortObjective = "沿林道温和驱散 6 团低垂柔雾",
                    guidanceHint = "靠近林道两侧的柔雾按 [E]、鼠标点击，或按 [3] 施放清风驱雾波轻柔散开。",
                    wayfindingDirectionHint = "沿着正北方的松林步道前行，六团低垂的柔雾就漂浮在石阶两侧。",
                    grossStageTag = "情境修改 · 舒缓视野",
                    grossStageCode = "SituationModification",
                    journalGrossExplain = "逐一移开眼前的一小团雾气，以可掌控的温和动作让模糊沉重的视野逐渐变得通透。",
                    miniGameType = QuestMiniGameType.FogClear,
                    targetCount = 6,
                    introMood = FairyMood.Calm,
                    introDialogue = "林道上飘着几团低低的柔雾。不用一口气看清远方，只要轻轻移开眼前这一小团雾，就能看清一点路。",
                    completeMood = FairyMood.Calm,
                    completeDialogue = "雨势轻了好多，暖暖的光束穿过松林落下来，前方的路也明朗了。",
                    regionLocalOffset = new Vector3(0f, 0f, 18f)
                },
                new QuestActDefinition
                {
                    actIndex = 2,
                    actRoman = "III",
                    actTitle = "苔藓石阵 · 感官着陆",
                    shortObjective = "抵达静心石阵，完成「此刻感官着陆」",
                    guidanceHint = "走进北端苔藓石阵按 [E]，依次轻点「听雨声 / 看光束 / 感青苔」3 处感官节点。",
                    wayfindingDirectionHint = "继续往北穿过开阔的林道，前方的苔藓石阵空地正透出暖光。",
                    grossStageTag = "注意分配 · 感官着陆",
                    grossStageCode = "AttentionDeployment",
                    journalGrossExplain = "借由听觉、视觉与躯体触觉的三点着陆练习，温和打断情绪反刍，将注意力安稳拉回当下。",
                    miniGameType = QuestMiniGameType.SensoryGrounding,
                    targetCount = 3,
                    introMood = FairyMood.Calm,
                    introDialogue = "前面就是静心苔藓石阵了。我们停下来听听雨声、看看落叶、感受脚下的青苔，让思绪稳稳落回此刻。",
                    completeMood = FairyMood.Smile,
                    completeDialogue = "你做得很棒，当注意力回到眼前的声音和微风，心也跟着慢慢安稳下来了。",
                    regionLocalOffset = new Vector3(0f, 0f, 32f)
                },
                new QuestActDefinition
                {
                    actIndex = 3,
                    actRoman = "IV",
                    actTitle = "晴光小憩 · 安放",
                    shortObjective = "在晴光石台选一句善待此刻自己的话",
                    guidanceHint = "轻触石阵中心的晴光石台按 [E]，挑选一句温和的自我关怀提醒。",
                    wayfindingDirectionHint = "就在苔藓石阵正中央，柔和的晴光石台已经为你亮起。",
                    grossStageTag = "认知改变 · 自我关怀",
                    grossStageCode = "CognitiveChange",
                    journalGrossExplain = "以非评判的自我关怀替代苛责，稳固雨过天晴般的平和与内在安全感。",
                    miniGameType = QuestMiniGameType.ReflectionAnchor,
                    targetCount = 1,
                    introMood = FairyMood.Empathy,
                    introDialogue = "雨停风清啦。在晴光石台留下一句允许此刻自己的温柔话语吧，每一次停留和呼吸都值得被肯定。",
                    completeMood = FairyMood.Smile,
                    completeDialogue = "谢谢你愿意温柔地照顾自己。你可以在晴朗的松林再歇一会儿，准备好后随时进入后测。",
                    regionLocalOffset = new Vector3(0f, 0f, 32f),
                    reflectionPrompt = "雨止风清，送给此刻的自己一句温柔的话：",
                    reflectionChoices = new[]
                    {
                        "我可以慢慢来，不需要急着立刻变好",
                        "难过只是经过的雨雾，我已经稳稳回到当下",
                        "谢谢自己愿意停下来倾听此刻的呼吸"
                    }
                }
            };
        }

        // ------------------------------------------------------------------ 4. Sad_ToPositive (萤火幽谷)
        // Spawn (284, y, 204) facing east toward (344, y, 204): +Z is East along gorge toward Sunrise Overlook.

        private static QuestActDefinition[] BuildSadToPositiveActs()
        {
            return new[]
            {
                new QuestActDefinition
                {
                    actIndex = 0,
                    actRoman = "I",
                    actTitle = "星夜同行 · 微光",
                    shortObjective = "迎向第一座石灯，唤起萤火伴飞",
                    guidanceHint = "沿峡谷步道走近第一座幽暗石灯按 [E] 或点击，唤起温暖萤火随行。",
                    wayfindingDirectionHint = "顺着正东方的峡谷小路向前走几步，第一座石灯就在路旁。",
                    grossStageTag = "情境选择 · 温暖陪伴",
                    grossStageCode = "SituationSelection",
                    journalGrossExplain = "在星夜低谷中不急于求大变，先点亮脚下第一步的微小光亮，建立继续前行的安全感。",
                    miniGameType = QuestMiniGameType.None,
                    targetCount = 1,
                    introMood = FairyMood.Empathy,
                    introDialogue = "天黑时不用一下子看清整条路，我们先一起点亮脚下这一步的微光就够了。",
                    completeMood = FairyMood.Smile,
                    completeDialogue = "看，几只温暖的萤火虫飞到你肩旁了，它们会陪着我们一起往东边走。",
                    regionLocalOffset = new Vector3(0f, 0f, 10f)
                },
                new QuestActDefinition
                {
                    actIndex = 1,
                    actRoman = "II",
                    actTitle = "回声灯序 · 唤醒",
                    shortObjective = "按柔和音阶顺序唤醒 3 座回声灯柱",
                    guidanceHint = "观察 3 座回声灯柱的微光示范顺序，依次靠近按 [E]、点击，或按 [1] 微光牵引点亮（零惩罚）。",
                    wayfindingDirectionHint = "继续向东沿着峡谷步道前行，三座回声灯柱依次排列在发光小径旁。",
                    grossStageTag = "行为激活 · 温和挑战",
                    grossStageCode = "SituationModification",
                    journalGrossExplain = "通过零惩罚的音乐灯序唤醒体验微小的掌控感与成就回声，逐步打破低落停滞。",
                    miniGameType = QuestMiniGameType.EchoSequence,
                    targetCount = 3,
                    introMood = FairyMood.Smile,
                    introDialogue = "前面有三座沉睡的回声灯柱，听听它们轻声哼唱的顺序，试着依次唤醒它们吧——点错了也没关系哦。",
                    completeMood = FairyMood.Celebrate,
                    completeDialogue = "听见山谷里的回声了吗？你亲手点亮了幽谷的一角，远方的天际已经泛起玫瑰金了！",
                    regionLocalOffset = new Vector3(0f, 0f, 24f)
                },
                new QuestActDefinition
                {
                    actIndex = 2,
                    actRoman = "III",
                    actTitle = "循光拾萤 · 蓄能",
                    shortObjective = "沿发光步道收集 4 枚破晓萤火",
                    guidanceHint = "靠近发光步道上的破晓萤火按 [E] 或 [1] 微光收拢，也可用 [4] 风翼轻盈跃上观景坡。",
                    wayfindingDirectionHint = "沿着东边微微上坡的发光步道走，四枚破晓萤火正指引着观景崖方向。",
                    grossStageTag = "正向反馈 · 能量积聚",
                    grossStageCode = "AttentionDeployment",
                    journalGrossExplain = "收集沿途越来越明亮的破晓萤火，切身感受行动带来的视野开阔与情绪回暖。",
                    miniGameType = QuestMiniGameType.GatherMotes,
                    targetCount = 4,
                    introMood = FairyMood.Smile,
                    introDialogue = "步道上亮起了四枚破晓萤火，顺着它们慢慢走向观景崖，感受微光汇在手心和肩头的暖意吧。",
                    completeMood = FairyMood.Celebrate,
                    completeDialogue = "满怀的萤火都在闪烁着微暖的光，前方的日出观景崖就在眼前了！",
                    regionLocalOffset = new Vector3(0f, 0f, 48f)
                },
                new QuestActDefinition
                {
                    actIndex = 3,
                    actRoman = "IV",
                    actTitle = "破晓观景 · 微行动",
                    shortObjective = "登上日出观景崖，放飞希望灯并选定微行动",
                    guidanceHint = "来到东端日出观景崖灯台按 [E]，放飞破晓希望灯并选一件离开后愿意为自己做的小事。",
                    wayfindingDirectionHint = "登上最东端的日出观景崖平台，破晓希望灯台就在视野最开阔的地方。",
                    grossStageTag = "认知重评 · 行动迁移",
                    grossStageCode = "CognitiveChange",
                    journalGrossExplain = "将山谷里点亮希望的体验迁移至真实生活，用一个具体可执行的小行动延续积极转向。",
                    miniGameType = QuestMiniGameType.ReflectionAnchor,
                    targetCount = 1,
                    introMood = FairyMood.Celebrate,
                    introDialogue = "玫瑰金的晨光洒满整个山谷啦！来放飞一盏破晓希望灯，选一件离开后愿意送给自己的小事吧。",
                    completeMood = FairyMood.Celebrate,
                    completeDialogue = "希望灯正飞向破晓的天空呢。我会一直记住你今天迈出的每一步，准备好后随时进入后测吧。",
                    regionLocalOffset = new Vector3(0f, 0f, 60f),
                    reflectionPrompt = "迎着破晓晨光，离开后愿意为自己做哪一件温暖的小事？",
                    reflectionChoices = new[]
                    {
                        "给自己倒一杯温水，轻轻舒展一下肩背",
                        "晚些时候出门散步十分钟，看看天空和微风",
                        "给一位信赖的朋友发一条轻松简单的问候"
                    }
                }
            };
        }
    }
}
