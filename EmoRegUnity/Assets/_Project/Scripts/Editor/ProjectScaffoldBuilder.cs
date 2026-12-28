using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EmoReg.EditorTools
{
    /// <summary>
    /// Explicit manual/batchmode scaffold builder. Contains NO [InitializeOnLoad] hooks and never mutates environment settings.
    /// </summary>
    public static class ProjectScaffoldBuilder
    {
        private const string ConfigRoot = "Assets/_Project/Config";
        private const string ScenesRoot = "Assets/_Project/Scenes";
        private const string ResourcesRoot = "Assets/Resources/EmoReg";
        private const string FontPath = "Assets/_Project/Art/Fonts/SimHei SDF.asset";
        private const string ScenicAudioPath = "Assets/_Project/Art/Audio/ForestReverie18.wav";

        [MenuItem("EmoReg/1. 一键生成正式配置与场景")]
        public static void BuildAllFromMenu()
        {
            BuildAll();
        }

        public static void BuildAll()
        {
            try
            {
                EnsureFolder(ConfigRoot + "/Assessment");
                EnsureFolder(ConfigRoot + "/Atmospheres");
                EnsureFolder(ConfigRoot + "/Catalog");
                EnsureFolder(ConfigRoot + "/Routes");
                EnsureFolder(ScenesRoot);
                EnsureFolder(ResourcesRoot);

                PanasScaleConfig panas = CreateOrUpdatePanas();
                ArtCatalog catalog = CreateOrUpdateArtCatalog();

                AtmosphereProfile atmoH1 = CreateOrUpdateAtmoH1();
                AtmosphereProfile atmoH2 = CreateOrUpdateAtmoH2();
                AtmosphereProfile atmoS1 = CreateOrUpdateAtmoS1();
                AtmosphereProfile atmoS2 = CreateOrUpdateAtmoS2();

                RegulationRouteConfig rH1 = CreateOrUpdateRouteH1(atmoH1);
                RegulationRouteConfig rH2 = CreateOrUpdateRouteH2(atmoH2);
                RegulationRouteConfig rS1 = CreateOrUpdateRouteS1(atmoS1);
                RegulationRouteConfig rS2 = CreateOrUpdateRouteS2(atmoS2);
                RegulationRouteConfig rC0 = CreateOrUpdateRouteControl(atmoH1);

                AppConfigRegistry registry = CreateOrUpdateRegistry(panas, catalog, new[] { rH1, rH2, rS1, rS2, rC0 });

                string s0 = BuildMenuScene(registry);
                string s1 = BuildRegulationScene("01_Happy_DawnValley", RegulationPathId.Happy_Maintain, atmoH1);
                string s2 = BuildRegulationScene("02_Happy_DuskLake", RegulationPathId.Happy_CalmDown, atmoH2);
                string s3 = BuildRegulationScene("03_Sad_RainForest", RegulationPathId.Sad_ToCalm, atmoS1);
                string s4 = BuildRegulationScene("04_Sad_FireflyGorge", RegulationPathId.Sad_ToPositive, atmoS2);

                var buildScenes = new List<EditorBuildSettingsScene>
                {
                    new EditorBuildSettingsScene(s0, true),
                    new EditorBuildSettingsScene(s1, true),
                    new EditorBuildSettingsScene(s2, true),
                    new EditorBuildSettingsScene(s3, true),
                    new EditorBuildSettingsScene(s4, true)
                };
                const string openWorldScene = ScenesRoot + "/OpenWorld/05_OpenWorld_SylvaRealm.unity";
                if (File.Exists(Path.GetFullPath(openWorldScene)))
                {
                    buildScenes.Add(new EditorBuildSettingsScene(openWorldScene, true));
                }
                EditorBuildSettings.scenes = buildScenes.ToArray();

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("[EmoReg.Scaffold] Successfully built all ScriptableObject configs, ArtCatalog, and 5 scenes.");
            }
            catch (Exception ex)
            {
                Debug.LogError("[EmoReg.Scaffold] Build failed: " + ex);
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        private static PanasScaleConfig CreateOrUpdatePanas()
        {
            string path = ConfigRoot + "/Assessment/PanasScaleConfig.asset";
            var asset = LoadOrCreate<PanasScaleConfig>(path);
            asset.PopulateStandardItems();
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static ArtCatalog CreateOrUpdateArtCatalog()
        {
            string path = ConfigRoot + "/Catalog/ArtCatalog.asset";
            var asset = LoadOrCreate<ArtCatalog>(path);
            asset.EnsureDefaultSlots();
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static AtmosphereProfile CreateOrUpdateAtmoH1()
        {
            var a = LoadOrCreate<AtmosphereProfile>(ConfigRoot + "/Atmospheres/Atmo_H1_DawnValley.asset");
            a.profileName = "H1_DawnValley";
            a.audioMood = AmbientAudioMood.DawnMeadow;
            a.startSunColor = new Color(1.0f, 0.93f, 0.78f);
            a.endSunColor = new Color(1.0f, 0.97f, 0.86f);
            a.startSunIntensity = 1.45f;
            a.endSunIntensity = 1.85f;
            a.startSunEuler = new Vector3(36f, 130f, 0f);
            a.endSunEuler = new Vector3(48f, 152f, 0f);
            a.startBackgroundColor = new Color(0.65f, 0.84f, 0.91f);
            a.endBackgroundColor = new Color(0.75f, 0.90f, 0.96f);
            a.startFogColor = new Color(0.76f, 0.86f, 0.85f);
            a.endFogColor = new Color(0.82f, 0.90f, 0.88f);
            a.startFogDensity = 0.007f;
            a.endFogDensity = 0.0035f;
            a.groundColor = new Color(0.32f, 0.52f, 0.31f);
            a.pathColor = new Color(0.74f, 0.67f, 0.53f);
            a.foliagePrimaryColor = new Color(0.26f, 0.56f, 0.34f);
            a.foliageSecondaryColor = new Color(0.45f, 0.68f, 0.36f);
            a.accentGlowColor = new Color(0.98f, 0.78f, 0.32f);
            a.includeWaterPlane = false;
            a.enablePetals = true;
            a.enableRain = false;
            a.enableFireflies = false;
            a.particleColor = new Color(1.0f, 0.82f, 0.88f, 0.85f);
            EditorUtility.SetDirty(a);
            return a;
        }

        private static AtmosphereProfile CreateOrUpdateAtmoH2()
        {
            var a = LoadOrCreate<AtmosphereProfile>(ConfigRoot + "/Atmospheres/Atmo_H2_DuskLake.asset");
            a.profileName = "H2_DuskLake";
            a.audioMood = AmbientAudioMood.DuskLake;
            a.startSunColor = new Color(1.0f, 0.66f, 0.42f);
            a.endSunColor = new Color(0.64f, 0.74f, 0.96f);
            a.startSunIntensity = 1.45f;
            a.endSunIntensity = 0.85f;
            a.startSunEuler = new Vector3(22f, 165f, 0f);
            a.endSunEuler = new Vector3(12f, 195f, 0f);
            a.startSkyAmbient = new Color(0.82f, 0.64f, 0.66f);
            a.endSkyAmbient = new Color(0.38f, 0.48f, 0.68f);
            a.startBackgroundColor = new Color(0.84f, 0.60f, 0.52f);
            a.endBackgroundColor = new Color(0.22f, 0.30f, 0.48f);
            a.startFogColor = new Color(0.76f, 0.58f, 0.54f);
            a.endFogColor = new Color(0.25f, 0.34f, 0.50f);
            a.startFogDensity = 0.008f;
            a.endFogDensity = 0.006f;
            a.groundColor = new Color(0.24f, 0.36f, 0.32f);
            a.pathColor = new Color(0.50f, 0.41f, 0.34f);
            a.foliagePrimaryColor = new Color(0.20f, 0.38f, 0.34f);
            a.foliageSecondaryColor = new Color(0.30f, 0.44f, 0.42f);
            a.accentGlowColor = new Color(0.95f, 0.74f, 0.46f);
            a.includeWaterPlane = true;
            a.waterShallowColor = new Color(0.22f, 0.44f, 0.58f);
            a.waterDeepColor = new Color(0.08f, 0.14f, 0.28f);
            a.enablePetals = false;
            a.enableRain = false;
            a.enableFireflies = true;
            a.particleColor = new Color(0.98f, 0.84f, 0.56f, 0.75f);
            EditorUtility.SetDirty(a);
            return a;
        }

        private static AtmosphereProfile CreateOrUpdateAtmoS1()
        {
            var a = LoadOrCreate<AtmosphereProfile>(ConfigRoot + "/Atmospheres/Atmo_S1_RainForest.asset");
            a.profileName = "S1_RainForest";
            a.audioMood = AmbientAudioMood.RainForest;
            a.startSunColor = new Color(0.68f, 0.78f, 0.88f);
            a.endSunColor = new Color(0.88f, 0.93f, 0.90f);
            a.startSunIntensity = 0.78f;
            a.endSunIntensity = 1.32f;
            a.startSunEuler = new Vector3(28f, 140f, 0f);
            a.endSunEuler = new Vector3(44f, 155f, 0f);
            a.startSkyAmbient = new Color(0.46f, 0.55f, 0.64f);
            a.endSkyAmbient = new Color(0.72f, 0.83f, 0.84f);
            a.startBackgroundColor = new Color(0.42f, 0.52f, 0.60f);
            a.endBackgroundColor = new Color(0.66f, 0.79f, 0.80f);
            a.startFogColor = new Color(0.48f, 0.57f, 0.64f);
            a.endFogColor = new Color(0.69f, 0.80f, 0.80f);
            a.startFogDensity = 0.024f;
            a.endFogDensity = 0.0045f;
            a.groundColor = new Color(0.21f, 0.34f, 0.31f);
            a.pathColor = new Color(0.48f, 0.51f, 0.50f);
            a.foliagePrimaryColor = new Color(0.18f, 0.36f, 0.34f);
            a.foliageSecondaryColor = new Color(0.26f, 0.44f, 0.40f);
            a.accentGlowColor = new Color(0.56f, 0.84f, 0.82f);
            a.includeWaterPlane = false;
            a.enablePetals = false;
            a.enableRain = true;
            a.enableFireflies = false;
            a.particleColor = new Color(0.76f, 0.88f, 0.94f, 0.68f);
            EditorUtility.SetDirty(a);
            return a;
        }

        private static AtmosphereProfile CreateOrUpdateAtmoS2()
        {
            var a = LoadOrCreate<AtmosphereProfile>(ConfigRoot + "/Atmospheres/Atmo_S2_FireflyGorge.asset");
            a.profileName = "S2_FireflyGorge";
            a.audioMood = AmbientAudioMood.FireflyGorge;
            a.startSunColor = new Color(0.46f, 0.56f, 0.84f);
            a.endSunColor = new Color(1.0f, 0.82f, 0.56f);
            a.startSunIntensity = 0.55f;
            a.endSunIntensity = 1.55f;
            a.startSunEuler = new Vector3(14f, 120f, 0f);
            a.endSunEuler = new Vector3(36f, 145f, 0f);
            a.startSkyAmbient = new Color(0.24f, 0.30f, 0.48f);
            a.endSkyAmbient = new Color(0.84f, 0.78f, 0.68f);
            a.startBackgroundColor = new Color(0.12f, 0.16f, 0.30f);
            a.endBackgroundColor = new Color(0.76f, 0.66f, 0.56f);
            a.startFogColor = new Color(0.16f, 0.21f, 0.36f);
            a.endFogColor = new Color(0.78f, 0.70f, 0.58f);
            a.startFogDensity = 0.015f;
            a.endFogDensity = 0.005f;
            a.groundColor = new Color(0.22f, 0.31f, 0.28f);
            a.pathColor = new Color(0.55f, 0.50f, 0.44f);
            a.foliagePrimaryColor = new Color(0.18f, 0.34f, 0.30f);
            a.foliageSecondaryColor = new Color(0.32f, 0.46f, 0.34f);
            a.accentGlowColor = new Color(0.98f, 0.76f, 0.34f);
            a.includeWaterPlane = false;
            a.enablePetals = false;
            a.enableRain = false;
            a.enableFireflies = true;
            a.particleColor = new Color(1.0f, 0.86f, 0.44f, 0.90f);
            EditorUtility.SetDirty(a);
            return a;
        }

        private static RegulationRouteConfig CreateOrUpdateRouteH1(AtmosphereProfile atmo)
        {
            var r = LoadOrCreate<RegulationRouteConfig>(ConfigRoot + "/Routes/Route_H1_HappyMaintain.asset");
            r.pathId = RegulationPathId.Happy_Maintain;
            r.displayName = "晨曦花谷";
            r.regulationGoalLabel = "维持积极情绪";
            r.shortDescription = "在暖金晨光与繁花草甸间收集 6 枚微光，并在记忆花灯留下正向锚点。";
            r.primaryEmotion = EmotionCategory.Happy;
            r.kernelType = RegulationKernelType.CollectibleMote;
            r.sceneName = "01_Happy_DawnValley";
            r.landmarkSlotId = ArtSlotIds.LandmarkDawnValley;
            r.accentColor = new Color(0.78f, 0.56f, 0.22f);
            r.formalDurationSeconds = 180f;
            r.demoDurationSeconds = 60f;
            r.targetTaskCount = 6;
            r.enableScenicOrbitOption = true;
            r.atmosphere = atmo;
            r.entryGuideLine = "你好，我是林间花精灵。慢慢走走，把晨曦里的 6 枚暖光收进手记吧。";
            r.completeGuideLine = "晨曦微光已经全部留存！愿这份轻盈的愉悦陪伴你继续前行。";
            r.progressGuideLines = new[]
            {
                "阳光落在花瓣上，不妨多留意此刻轻松的感觉。",
                "每拾起一束暖光，都是在帮记忆留住当下的好心情。",
                "很棒，前方还有最后几枚微光与记忆花灯在等你。"
            };
            r.includeReflectionChoice = true;
            r.reflectionPrompt = "此刻，你想把哪一份美好记忆带出晨曦花谷？";
            r.reflectionChoices = new[] { "记住今天让我感到顺利与开心的小事", "带着这份好奇与轻盈走向下一段时光" };
            r.resultFocusTitle = "关注指标：积极情感（PA）高位维持";
            r.resultFocusHint = "本路径面向高兴状态下的积极情绪巩固，重点观察 PA 前后测是否维持稳定或延续。";
            EditorUtility.SetDirty(r);
            return r;
        }

        private static RegulationRouteConfig CreateOrUpdateRouteH2(AtmosphereProfile atmo)
        {
            var r = LoadOrCreate<RegulationRouteConfig>(ConfigRoot + "/Routes/Route_H2_HappyCalmDown.asset");
            r.pathId = RegulationPathId.Happy_CalmDown;
            r.displayName = "暮色湖畔";
            r.regulationGoalLabel = "逐步平复情绪";
            r.shortDescription = "在暖橙晚霞过渡至宁静暮蓝的湖畔，与花精灵同步完成 4 轮 4-2-4 节律呼吸。";
            r.primaryEmotion = EmotionCategory.Happy;
            r.kernelType = RegulationKernelType.FairyBreath;
            r.sceneName = "02_Happy_DuskLake";
            r.landmarkSlotId = ArtSlotIds.LandmarkDuskLake;
            r.accentColor = new Color(0.32f, 0.45f, 0.64f);
            r.formalDurationSeconds = 180f;
            r.demoDurationSeconds = 60f;
            r.targetTaskCount = 4;
            r.enableScenicOrbitOption = false;
            r.atmosphere = atmo;
            r.entryGuideLine = "晚风渐渐柔和了。沿着栈道走到湖畔灯台，和我一起做四轮深呼吸吧。";
            r.completeGuideLine = "四轮节律呼吸已完成，晚霞已化作宁静的靛蓝暮色，祝你内心平和安稳。";
            r.includeReflectionChoice = false;
            r.resultFocusTitle = "关注指标：积极高唤醒（PA）适度平稳回落";
            r.resultFocusHint = "本路径旨在帮助高兴奋状态温和沉静，重点观察 PA 是否从高位适度回落至平稳区间。";
            EditorUtility.SetDirty(r);
            return r;
        }

        private static RegulationRouteConfig CreateOrUpdateRouteS1(AtmosphereProfile atmo)
        {
            var r = LoadOrCreate<RegulationRouteConfig>(ConfigRoot + "/Routes/Route_S1_SadToCalm.asset");
            r.pathId = RegulationPathId.Sad_ToCalm;
            r.displayName = "雨雾深林";
            r.regulationGoalLabel = "回归平静状态";
            r.shortDescription = "在细雨蒙蒙的静谧林间温和驱散 6 团柔雾，感受雨势渐歇、视野重归清朗。";
            r.primaryEmotion = EmotionCategory.Sad;
            r.kernelType = RegulationKernelType.FogClear;
            r.sceneName = "03_Sad_RainForest";
            r.landmarkSlotId = ArtSlotIds.LandmarkRainForest;
            r.accentColor = new Color(0.18f, 0.48f, 0.46f);
            r.formalDurationSeconds = 180f;
            r.demoDurationSeconds = 60f;
            r.targetTaskCount = 6;
            r.enableScenicOrbitOption = false;
            r.atmosphere = atmo;
            r.entryGuideLine = "不用急着赶路。如果愿意的话，可以轻轻拨开眼前的几团林间柔雾。";
            r.completeGuideLine = "雾气散开了，雨声也温柔了许多。允许自己在这里安静休息一会儿吧。";
            r.progressGuideLines = new[]
            {
                "每驱散一团雾，林子都会清朗一点点，呼吸也可以慢下来。",
                "此刻不必强迫自己立刻开心，先让心慢慢安静下来就好。",
                "你做得很好，风声和树影正在陪着你。"
            };
            r.includeReflectionChoice = false;
            r.resultFocusTitle = "关注指标：消极情感（NA）显著下降";
            r.resultFocusHint = "本路径面向悲伤状态下的舒缓回归，重点观察体验后 NA 得分是否呈现下降趋势。";
            EditorUtility.SetDirty(r);
            return r;
        }

        private static RegulationRouteConfig CreateOrUpdateRouteS2(AtmosphereProfile atmo)
        {
            var r = LoadOrCreate<RegulationRouteConfig>(ConfigRoot + "/Routes/Route_S2_SadToPositive.asset");
            r.pathId = RegulationPathId.Sad_ToPositive;
            r.displayName = "萤火幽谷";
            r.regulationGoalLabel = "转向积极愉悦";
            r.shortDescription = "依次唤醒 3 座回声灯柱并拾取萤火微光，看星夜幽谷缓缓迎来暖金破晓。";
            r.primaryEmotion = EmotionCategory.Sad;
            r.kernelType = RegulationKernelType.LightAwaken;
            r.sceneName = "04_Sad_FireflyGorge";
            r.landmarkSlotId = ArtSlotIds.LandmarkFireflyGorge;
            r.accentColor = new Color(0.68f, 0.48f, 0.24f);
            r.formalDurationSeconds = 180f;
            r.demoDurationSeconds = 60f;
            r.targetTaskCount = 6;
            r.enableScenicOrbitOption = false;
            r.atmosphere = atmo;
            r.entryGuideLine = "夜谷里有三座沉睡的回声灯。我们一起依次点亮它们，等待破晓的暖光吧。";
            r.completeGuideLine = "山谷已经迎来了破晓微光，小小的一步也是向前走的力量。";
            r.progressGuideLines = new[]
            {
                "第一盏回声灯亮起来了，萤火正在向你靠近。",
                "天边透出了一丝暖意，再往前一步看看下一盏灯吧。",
                "三座回声灯已全部唤醒，收集沿途的暖光并留给自己一句鼓励吧。"
            };
            r.includeReflectionChoice = true;
            r.reflectionPrompt = "离开萤火幽谷前，选择一句愿意送给自己的温柔微行动：";
            r.reflectionChoices = new[] { "我可以慢慢来，今天先照顾好自己", "尝试迈出一个很小的积极行动，或联系信任的人" };
            r.resultFocusTitle = "关注指标：消极情感（NA）下降 + 积极情感（PA）提升";
            r.resultFocusHint = "本路径面向悲伤向积极愉悦的渐进转换，重点观察 NA 是否下降以及 PA 是否同步回升。";
            EditorUtility.SetDirty(r);
            return r;
        }

        private static RegulationRouteConfig CreateOrUpdateRouteControl(AtmosphereProfile atmo)
        {
            var r = LoadOrCreate<RegulationRouteConfig>(ConfigRoot + "/Routes/Route_C0_ControlFreeRoam.asset");
            r.pathId = RegulationPathId.Control_FreeRoam;
            r.displayName = "自然漫游（对照组）";
            r.regulationGoalLabel = "自由探索对照";
            r.shortDescription = "无结构化调节引导的自然环境自由探索，用于实验对照分析。";
            r.primaryEmotion = EmotionCategory.Happy;
            r.kernelType = RegulationKernelType.FreeRoam;
            r.sceneName = "01_Happy_DawnValley";
            r.landmarkSlotId = ArtSlotIds.LandmarkDawnValley;
            r.accentColor = new Color(0.24f, 0.44f, 0.38f);
            r.formalDurationSeconds = 180f;
            r.demoDurationSeconds = 60f;
            r.targetTaskCount = 0;
            r.enableScenicOrbitOption = false;
            r.atmosphere = atmo;
            r.includeReflectionChoice = false;
            r.resultFocusTitle = "关注指标：对照组基线参照（ΔPA / ΔNA）";
            r.resultFocusHint = "本记录属于自由探索对照组，用于与实验组四条引导路径进行配对统计对比。";
            EditorUtility.SetDirty(r);
            return r;
        }

        private static AppConfigRegistry CreateOrUpdateRegistry(
            PanasScaleConfig panas,
            ArtCatalog catalog,
            RegulationRouteConfig[] routes)
        {
            string path = ResourcesRoot + "/AppConfigRegistry.asset";
            var reg = LoadOrCreate<AppConfigRegistry>(path);
            reg.chineseFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            reg.panasConfig = panas;
            reg.artCatalog = catalog;
            reg.scenicMusic = AssetDatabase.LoadAssetAtPath<AudioClip>(ScenicAudioPath);
            reg.routes = routes;
            EditorUtility.SetDirty(reg);
            return reg;
        }

        private static string BuildMenuScene(AppConfigRegistry registry)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateMainCamera(new Vector3(0f, 2.2f, -6.5f), Quaternion.Euler(8f, 0f, 0f), false);
            CreateDirectionalLight(new Color(1.0f, 0.95f, 0.86f), 1.4f, new Vector3(40f, 140f, 0f));

            var bootstrap = new GameObject("AppBootstrap");
            var flow = bootstrap.AddComponent<AppFlowController>();
            flow.configRegistry = registry;

            var backdrop = new GameObject("MenuBackdrop");
            var mb = backdrop.AddComponent<MenuBackdropController>();
            mb.configRegistry = registry;

            string path = ScenesRoot + "/00_Bootstrap_Menu.unity";
            EditorSceneManager.SaveScene(scene, path);
            return path;
        }

        private static string BuildRegulationScene(string sceneName, RegulationPathId pathId, AtmosphereProfile atmo)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateMainCamera(new Vector3(0f, 2.8f, -5.2f), Quaternion.Euler(14f, 0f, 0f), true);
            CreateDirectionalLight(
                atmo != null ? atmo.startSunColor : Color.white,
                atmo != null ? atmo.startSunIntensity : 1.3f,
                atmo != null ? atmo.startSunEuler : new Vector3(40f, 140f, 0f));

            var stageGo = new GameObject("RegulationStageController");
            var stage = stageGo.AddComponent<RegulationStageController>();
            stage.defaultScenePath = pathId;

            string path = ScenesRoot + "/" + sceneName + ".unity";
            EditorSceneManager.SaveScene(scene, path);
            return path;
        }

        private static void CreateMainCamera(Vector3 pos, Quaternion rot, bool addOrbit)
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetPositionAndRotation(pos, rot);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.66f, 0.82f, 0.86f);
            camGo.AddComponent<AudioListener>();
            if (addOrbit) camGo.AddComponent<OrbitCameraController>();
        }

        private static void CreateDirectionalLight(Color color, float intensity, Vector3 euler)
        {
            var lightGo = new GameObject("Directional Light");
            lightGo.transform.rotation = Quaternion.Euler(euler);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = LightShadows.Soft;
        }

        private static T LoadOrCreate<T>(string assetPath) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(assetPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, assetPath);
            }
            return asset;
        }

        private static void EnsureFolder(string assetFolderPath)
        {
            if (AssetDatabase.IsValidFolder(assetFolderPath)) return;
            string parent = Path.GetDirectoryName(assetFolderPath).Replace('\\', '/');
            string leaf = Path.GetFileName(assetFolderPath);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
