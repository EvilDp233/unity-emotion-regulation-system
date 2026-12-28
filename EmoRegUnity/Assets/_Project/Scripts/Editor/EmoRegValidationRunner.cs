using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EmoReg.EditorTools
{
    /// <summary>
    /// Explicit manual/batchmode automated QA & regression runner.
    /// Preserves all 16 legacy thesis verification assertions and adds M1/M2/M3 Small Magic Open-World checks.
    /// Produces thesis-ready verification report in BuildLogs/emoreguni_validation_report.txt.
    /// </summary>
    public static class EmoRegValidationRunner
    {
        private const string ReportPath = "BuildLogs/emoreguni_validation_report.txt";
        private const string OpenWorldScenePath = "Assets/_Project/Scenes/OpenWorld/05_OpenWorld_SylvaRealm.unity";
        private const string M1MaterialsDir = "Assets/_Project/Art/Generated/M1_SmallMagic/Materials";
        private const string BiomeProfilePath = "Assets/_Project/Art/Generated/S2_Atmosphere/S2_OpenWorldBiomeProfile.asset";

        [MenuItem("EmoReg/2. 检查资产绑定与场景健康")]
        public static void RunHealthAuditMenu()
        {
            RunChecks(false);
        }

        [MenuItem("EmoReg/3. 运行全流程自动化回归测试")]
        public static void RunFullRegressionMenu()
        {
            RunChecks(true);
        }

        public static void RunAllChecksBatchmode()
        {
            ProjectScaffoldBuilder.BuildAll();
            Q2QuestUiCaptureBuilder.ConfigureAnimeSylvaSprites();
            Q2QuestUiCaptureBuilder.UpdateRouteConfigDurations();
            EnsureOpenWorldRegisteredInBuildSettings();
            bool passed = RunChecks(true);
            EditorApplication.Exit(passed ? 0 : 1);
        }

        private static void EnsureOpenWorldRegisteredInBuildSettings()
        {
            if (!File.Exists(OpenWorldScenePath)) return;

            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            bool alreadyPresent = false;
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i].path, OpenWorldScenePath, StringComparison.OrdinalIgnoreCase))
                {
                    list[i].enabled = true;
                    alreadyPresent = true;
                    break;
                }
            }
            if (!alreadyPresent)
            {
                list.Add(new EditorBuildSettingsScene(OpenWorldScenePath, true));
            }
            EditorBuildSettings.scenes = list.ToArray();
        }

        private static bool RunChecks(bool includeEndToEndSimulation)
        {
            var report = new StringBuilder();
            int failures = 0;
            int passes = 0;

            void Pass(string msg) { passes++; report.AppendLine("[PASS] " + msg); }
            void Fail(string msg) { failures++; report.AppendLine("[FAIL] " + msg); }

            report.AppendLine("=== EmoRegUnity v3.0 (Small Magic M1-M3) 自动化体检与全流程回归验证报告 ===");
            report.AppendLine("Unity 版本：" + Application.unityVersion);
            report.AppendLine("生成时间 (UTC)：" + DateTime.UtcNow.ToString("o"));
            report.AppendLine();

            // 1. Registry & Font & PANAS Config
            report.AppendLine("--- 1. 核心配置、字体、开放世界偏好与 PANAS 20 题校验 ---");
            var registry = AssetDatabase.LoadAssetAtPath<AppConfigRegistry>("Assets/Resources/EmoReg/AppConfigRegistry.asset");
            if (registry == null)
            {
                Fail("缺少 Assets/Resources/EmoReg/AppConfigRegistry.asset，请先执行 Scaffold Builder。");
            }
            else
            {
                Pass("AppConfigRegistry 加载成功。");

                if (registry.preferOpenWorldScene && string.Equals(registry.openWorldSceneName, "05_OpenWorld_SylvaRealm", StringComparison.Ordinal))
                {
                    Pass($"开放世界优先模式校验通过（preferOpenWorldScene=true, openWorldSceneName={registry.openWorldSceneName}）。");
                }
                else
                {
                    Fail($"开放世界优先模式异常（preferOpenWorldScene={registry.preferOpenWorldScene}, openWorldSceneName={registry.openWorldSceneName}）。");
                }

                if (registry.chineseFont != null)
                {
                    string sampleChars = "情绪交互调控虚拟场景系统林间花精灵晨曦花谷暮色湖畔雨雾深林萤火幽谷感兴趣心烦精神活跃心神不宁劲头足内疚恐惧敌意热情自豪易怒警觉害羞受鼓舞紧张意志坚定专注坐立不安有活力害怕微光呼吸清风翼施放共鸣结界";
                    bool hasAll = registry.chineseFont.TryAddCharacters(sampleChars, out string missingStr)
                        || registry.chineseFont.HasCharacters(sampleChars, out List<char> _);
                    if (hasAll)
                    {
                        Pass($"中文字体 {registry.chineseFont.name} 动态字形校验通过（覆盖核心 UI、情绪轮盘与 PANAS 20 题全部 {sampleChars.Length} 字）。");
                    }
                    else if (registry.chineseFont.atlasPopulationMode == AtlasPopulationMode.Dynamic && registry.chineseFont.sourceFontFile != null)
                    {
                        var ttfMissing = new List<char>();
                        foreach (char ch in sampleChars)
                        {
                            if (!registry.chineseFont.sourceFontFile.HasCharacter(ch))
                            {
                                ttfMissing.Add(ch);
                            }
                        }

                        if (ttfMissing.Count == 0)
                        {
                            Pass($"中文字体 {registry.chineseFont.name}（Dynamic 模式，源字体 {registry.chineseFont.sourceFontFile.name}）TTF 字形表全量覆盖核心 UI、情绪轮盘与 PANAS 20 题字符。");
                        }
                        else
                        {
                            Fail($"中文字体源 TTF 缺少 {ttfMissing.Count} 个字符。");
                        }
                    }
                    else
                    {
                        int missCount = string.IsNullOrEmpty(missingStr) ? 0 : missingStr.Length;
                        Fail($"中文字体缺少 {missCount} 个字符。");
                    }
                }
                else
                {
                    Fail("AppConfigRegistry.chineseFont 未绑定。");
                }

                if (registry.panasConfig != null)
                {
                    registry.panasConfig.EnsureValid();
                    int pa = 0, na = 0;
                    foreach (var it in registry.panasConfig.items)
                    {
                        if (it.isPositive) pa++; else na++;
                    }
                    if (pa == 10 && na == 10) Pass("PANAS 量表结构正确：20 题（PA 10 题 + NA 10 题）。");
                    else Fail($"PANAS 维度数量异常：PA={pa}, NA={na}。");
                }
                else
                {
                    Fail("PanasScaleConfig 未绑定。");
                }

                if (registry.routes != null && registry.routes.Length >= 5)
                {
                    Pass($"已配置 {registry.routes.Length} 条路线资产（H1/H2/S1/S2/Control）。");
                }
                else
                {
                    Fail("RegulationRouteConfig 数量不足 5 条。");
                }

                report.AppendLine(ArtSlotResolver.BuildAuditReport(registry.artCatalog));
            }

            // 2. Scenes & Build Settings Health (5 legacy + 1 open world = 6 scenes)
            report.AppendLine();
            report.AppendLine("--- 2. 6 个标准与开放世界场景及 BuildSettings 健康检查 ---");
            string[] expectedScenes =
            {
                "Assets/_Project/Scenes/00_Bootstrap_Menu.unity",
                "Assets/_Project/Scenes/01_Happy_DawnValley.unity",
                "Assets/_Project/Scenes/02_Happy_DuskLake.unity",
                "Assets/_Project/Scenes/03_Sad_RainForest.unity",
                "Assets/_Project/Scenes/04_Sad_FireflyGorge.unity",
                OpenWorldScenePath
            };

            if (EditorBuildSettings.scenes.Length == expectedScenes.Length)
            {
                Pass($"EditorBuildSettings 已注册全部 {expectedScenes.Length} 个场景（含 05_OpenWorld_SylvaRealm）。");
            }
            else
            {
                Fail($"EditorBuildSettings 场景数为 {EditorBuildSettings.scenes.Length}，预期 {expectedScenes.Length}。");
            }

            foreach (string scenePath in expectedScenes)
            {
                if (!File.Exists(scenePath))
                {
                    Fail("场景文件不存在：" + scenePath);
                    continue;
                }

                Scene s = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                int missingScripts = CountMissingScripts(s);
                bool hasCamera = UnityEngine.Object.FindFirstObjectByType<Camera>() != null;
                bool hasLight = UnityEngine.Object.FindFirstObjectByType<Light>() != null;
                bool isMenu = scenePath.EndsWith("00_Bootstrap_Menu.unity", StringComparison.OrdinalIgnoreCase);
                bool isOpenWorld = string.Equals(scenePath, OpenWorldScenePath, StringComparison.OrdinalIgnoreCase);
                bool hasController = isMenu
                    ? UnityEngine.Object.FindFirstObjectByType<AppFlowController>() != null
                    : UnityEngine.Object.FindFirstObjectByType<RegulationStageController>() != null;

                if (missingScripts == 0 && hasCamera && hasLight && hasController)
                {
                    Pass($"场景体检通过：{scenePath}（Camera/Light/Controller 齐全，0 Missing Scripts）。");
                }
                else
                {
                    Fail($"场景体检异常：{scenePath}（missing={missingScripts}, cam={hasCamera}, light={hasLight}, ctrl={hasController}）。");
                }

                if (isOpenWorld)
                {
                    AuditOpenWorldScene(s, Pass, Fail);
                }
            }

            // Reload registry after OpenScene(..., Single) in case Unity unloaded unreferenced ScriptableObjects.
            registry = AssetDatabase.LoadAssetAtPath<AppConfigRegistry>("Assets/Resources/EmoReg/AppConfigRegistry.asset");

            // 3. M1/M2 Asset, Material & Emotion Magic Unit Audits
            report.AppendLine();
            report.AppendLine("--- 3. M1/M2 美术材质、碰撞与情绪共鸣魔法系统专项审计 ---");
            AuditM1MaterialsFolder(Pass, Fail);
            AuditOpenWorldBiomeSkyboxes(Pass, Fail);

            if (registry != null && registry.artCatalog != null)
            {
                AuditArtCatalogBindings(registry.artCatalog, Pass, Fail);
            }

            if (registry != null)
            {
                AuditEmotionMagicAndWheelUI(registry.chineseFont, Pass, Fail);
                AuditOpenWorldStageLifecycleAndFairy(registry, Pass, Fail);
                registry = AssetDatabase.LoadAssetAtPath<AppConfigRegistry>("Assets/Resources/EmoReg/AppConfigRegistry.asset");
            }

            // 4. Recognizer, PANAS scoring, anomaly detection, and 3-CSV end-to-end simulation
            if (includeEndToEndSimulation && registry != null && registry.panasConfig != null)
            {
                report.AppendLine();
                report.AppendLine("--- 4. 情绪识别接口、PANAS 计分与三表 CSV 回归验证 ---");

                // Recognizers
                var sim = EmotionRecognizerFactory.Create(RecognitionMode.Simulated);
                var r1 = sim.Recognize("P_TEST_01");
                var r2 = sim.Recognize("P_TEST_01");
                if (r1.emotion == r2.emotion && Mathf.Approximately(r1.confidence, r2.confidence))
                {
                    Pass($"SimulatedEmotionRecognizer 确定性复现通过（P_TEST_01 -> {r1.EmotionDisplayName}, conf={r1.confidence:F2}）。");
                }
                else
                {
                    Fail("SimulatedEmotionRecognizer 两次判定结果不一致。");
                }

                var stub = EmotionRecognizerFactory.Create(RecognitionMode.WebcamFace);
                if (!stub.IsAvailable && stub.Recognize("P01", EmotionCategory.Sad).emotion == EmotionCategory.Sad)
                {
                    Pass("WebcamFaceRecognizerStub 接口桩与安全回退校验通过。");
                }
                else
                {
                    Fail("WebcamFaceRecognizerStub 行为异常。");
                }

                // Missing items & anomaly flags
                var testSub = new PanasSubmission { durationSeconds = 5.5f };
                if (testSub.FindMissingIndicesForPage(0).Count == 5) Pass("PANAS 漏答检测正确拦截第 1 页 5 项漏答。");
                else Fail("PANAS 漏答检测失败。");

                for (int i = 0; i < 20; i++) testSub.answers[i] = 3;
                if (testSub.IsStraightLine && testSub.IsFastResponse)
                {
                    Pass("PANAS 质量校验正确识别直线作答（straight_line）与过快作答（fast_survey）。");
                }
                else
                {
                    Fail("PANAS 异常标记未按预期触发。");
                }

                // End-to-end 5-path formal CSV + Demo isolation check
                string tempDir = Path.Combine(Path.GetFullPath("Temp"), "EmoRegValidation_" + DateTime.UtcNow.ToString("yyyyMMddHHmmss"));
                Directory.CreateDirectory(tempDir);

                RegulationPathId[] allPaths =
                {
                    RegulationPathId.Happy_Maintain,
                    RegulationPathId.Happy_CalmDown,
                    RegulationPathId.Sad_ToCalm,
                    RegulationPathId.Sad_ToPositive,
                    RegulationPathId.Control_FreeRoam
                };

                for (int i = 0; i < allPaths.Length; i++)
                {
                    var pid = allPaths[i];
                    var route = registry.GetRoute(pid);
                    var ctx = new SessionContext();
                    ctx.Reset(RunMode.Formal);
                    ctx.participantId = "QA_" + (i + 1).ToString("00");
                    ctx.consentAccepted = true;
                    ctx.studyGroup = pid == RegulationPathId.Control_FreeRoam ? StudyGroup.Control : StudyGroup.Experimental;
                    ctx.recognitionMode = i % 2 == 0 ? RecognitionMode.Preset : RecognitionMode.Simulated;
                    ctx.recognitionResult = EmotionRecognizerFactory.Create(ctx.recognitionMode).Recognize(ctx.participantId, route.primaryEmotion);
                    ctx.selectedPathId = pid;
                    ctx.activeRoute = route;
                    ctx.startUtc = DateTime.UtcNow.AddMinutes(-3).ToString("o");
                    ctx.endUtc = DateTime.UtcNow.ToString("o");
                    ctx.experienceElapsedSeconds = 180f;

                    for (int q = 0; q < 20; q++)
                    {
                        bool isPa = registry.panasConfig.items[q].isPositive;
                        ctx.preSurvey.answers[q] = isPa ? (route.primaryEmotion == EmotionCategory.Happy ? 4 : 2) : (route.primaryEmotion == EmotionCategory.Sad ? 4 : 2);
                        ctx.postSurvey.answers[q] = isPa ? 4 : 2;
                    }
                    ctx.preSurvey.durationSeconds = 32f;
                    ctx.postSurvey.durationSeconds = 28f;
                    ctx.tasksTotal = route.targetTaskCount;
                    ctx.tasksCompleted = route.targetTaskCount;
                    ctx.LogEvent("scene_enter", route.sceneName, pid.ToString(), false);
                    ctx.LogEvent("kernel_interaction", route.kernelType.ToString(), "simulated_step", true);
                    ctx.LogEvent("scene_exit", route.sceneName, "timer_reached", false);

                    bool ok = StudyDataRepository.SaveFormalSession(ctx, registry.panasConfig, tempDir);
                    if (!ok) Fail("路径写入失败：" + pid);
                }

                // Verify Demo mode does NOT write to formal directory
                var demoCtx = new SessionContext();
                demoCtx.Reset(RunMode.Demo);
                demoCtx.activeRoute = registry.GetRoute(RegulationPathId.Happy_Maintain);
                StudyDataRepository.SaveFormalSession(demoCtx, registry.panasConfig, tempDir);

                string sessionsCsv = Path.Combine(tempDir, StudyDataRepository.SessionsFileName);
                string itemsCsv = Path.Combine(tempDir, StudyDataRepository.ItemsFileName);
                string eventsCsv = Path.Combine(tempDir, StudyDataRepository.EventsFileName);

                int sessionLines = File.Exists(sessionsCsv) ? File.ReadAllLines(sessionsCsv).Length : 0;
                int itemLines = File.Exists(itemsCsv) ? File.ReadAllLines(itemsCsv).Length : 0;
                int eventLines = File.Exists(eventsCsv) ? File.ReadAllLines(eventsCsv).Length : 0;
                int headerCols = File.Exists(sessionsCsv) ? File.ReadAllLines(sessionsCsv)[0].Split(',').Length : 0;
                var loadedSummaries = StudyDataRepository.LoadSessionSummaries(tempDir);

                if (sessionLines == 6 && headerCols == 27 && itemLines == 201 && eventLines >= 16 && loadedSummaries.Count == 5)
                {
                    Pass($"三表 CSV 校验与 Demo 数据隔离全部通过：sessions={sessionLines - 1} 行 ({headerCols} 列)，panas_items={itemLines - 1} 行，events={eventLines - 1} 行，只读解析={loadedSummaries.Count} 条。");
                }
                else
                {
                    Fail($"三表 CSV 校验异常：sessionsLines={sessionLines}, cols={headerCols}, itemLines={itemLines}, eventLines={eventLines}, parsed={loadedSummaries.Count}");
                }

                // Verify FlowerFairy binds Blender prefab with Wing_L and Wing_R properly
                var fairyHost = new GameObject("TempFairyTest");
                var fairy = fairyHost.AddComponent<FlowerFairyController>();
                fairy.Initialize(registry.artCatalog, Vector3.zero, FairyBehaviorMode.BreathGuidance);
                bool wingsOk = fairy.ActiveAssetTier == ArtResolutionTier.BoundPrefab &&
                               fairy.LeftWing != null && fairy.RightWing != null &&
                               fairy.LeftWing.name == "Wing_L" && fairy.RightWing.name == "Wing_R";
                UnityEngine.Object.DestroyImmediate(fairyHost);
                if (wingsOk) Pass("林间花精灵控制器 BoundPrefab 与 Wing_L / Wing_R 骨骼契约校验通过。");
                else Fail($"林间花精灵 Wing_L / Wing_R 或 BoundPrefab 绑定失败（tier={fairy.ActiveAssetTier}）。");

                // Restore Menu scene as open scene
                EditorSceneManager.OpenScene("Assets/_Project/Scenes/00_Bootstrap_Menu.unity", OpenSceneMode.Single);
            }

            // 5. Q1-Q3 Main Quest, 2D Anime UI, Embodied MiniGames & Extended Telemetry Audits (10 checks -> 39+ total!)
            if (registry != null)
            {
                report.AppendLine();
                report.AppendLine("--- 5. Q1–Q3 主线任务链、2D 动漫化 UI、具身微游玩与扩展事件遥测专项审计 ---");
                if (File.Exists(OpenWorldScenePath))
                {
                    EditorSceneManager.OpenScene(OpenWorldScenePath, OpenSceneMode.Single);
                }
                registry = AssetDatabase.LoadAssetAtPath<AppConfigRegistry>("Assets/Resources/EmoReg/AppConfigRegistry.asset");

                AuditAnimeSylvaSprites(Pass, Fail);
                AuditMainQuestCatalogContract(Pass, Fail);
                AuditRouteConfigDurations(registry, Pass, Fail);
                AuditMainQuestDirectorAndDualTrackPacing(registry, Pass, Fail);
                AuditControlFreeRoamIsolation(registry, Pass, Fail);
                AuditWorldWayfindingGuide(Pass, Fail);
                AuditAllFiveEmbodiedMiniGames(registry, Pass, Fail);
                AuditAnimeQuestHudDialogueAndJournal(registry, Pass, Fail);
                AuditMagicSynergyAndFairyLead(registry, Pass, Fail);
                AuditTenNewEventsCsvTelemetry(registry, Pass, Fail);
                AuditV4TenOfTenArtCatalogAndHero(registry, Pass, Fail);
                AuditV4ControlDemoAndGroupComparison(registry, Pass, Fail);
                AuditV4NewUiSimHeiGlyphs(registry, Pass, Fail);

                // Restore Menu scene cleanly after Open World tests
                EditorSceneManager.OpenScene("Assets/_Project/Scenes/00_Bootstrap_Menu.unity", OpenSceneMode.Single);
            }

            report.AppendLine();
            report.AppendLine($"统计：PASS={passes}, FAIL={failures}");
            report.AppendLine(failures == 0
                ? "=== 最终结论：ALL CHECKS PASSED (0 failures) ==="
                : $"=== 最终结论：FAILED ({failures} failures) ===");

            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            File.WriteAllText(ReportPath, report.ToString(), new UTF8Encoding(true));
            Debug.Log(report.ToString());
            return failures == 0;
        }

        private static void AuditOpenWorldScene(Scene s, Action<string> pass, Action<string> fail)
        {
            bool hasTerrain = UnityEngine.Object.FindFirstObjectByType<Terrain>() != null;
            bool hasAtmo = UnityEngine.Object.FindFirstObjectByType<OpenWorldAtmosphereController>() != null;
            bool hasFoliageBridge = UnityEngine.Object.FindFirstObjectByType<FoliageInteractionBridge>() != null;
            bool hasHeroMotor = UnityEngine.Object.FindFirstObjectByType<ThirdPersonMotor>() != null;
            bool hasHeroAnim = UnityEngine.Object.FindFirstObjectByType<HeroAnimatorDriver>() != null;
            bool hasOrbitCam = UnityEngine.Object.FindFirstObjectByType<OrbitCameraController>() != null;
            int swayingLanterns = UnityEngine.Object.FindObjectsByType<SwayingLanternPhysics>(FindObjectsSortMode.None).Length;
            int floatLanterns = UnityEngine.Object.FindObjectsByType<LakeFloatingLantern>(FindObjectsSortMode.None).Length;
            int updrafts = UnityEngine.Object.FindObjectsByType<UpdraftZone>(FindObjectsSortMode.None).Length;

            if (hasTerrain && hasAtmo && hasFoliageBridge && hasHeroMotor && hasHeroAnim && hasOrbitCam)
            {
                pass($"开放世界核心组件完整：Terrain/OpenWorldAtmosphere/FoliageInteractionBridge/ThirdPersonMotor/HeroAnimatorDriver/OrbitCameraController 齐全。");
            }
            else
            {
                fail($"开放世界核心组件缺失：terrain={hasTerrain}, atmo={hasAtmo}, foliage={hasFoliageBridge}, motor={hasHeroMotor}, anim={hasHeroAnim}, cam={hasOrbitCam}。");
            }

            if (swayingLanterns >= 8 && floatLanterns >= 12 && updrafts >= 2)
            {
                pass($"开放世界第三层物理实体齐全：挂灯={swayingLanterns}，湖面浮力水灯={floatLanterns}，上升气流区={updrafts}。");
            }
            else
            {
                fail($"开放世界第三层物理实体不足：挂灯={swayingLanterns} (>=8)，水灯={floatLanterns} (>=12)，气流区={updrafts} (>=2)。");
            }

            // WorldColliderAuditor check (must report > 50 tree trunk colliders and > 30 rock/prop colliders)
            string auditSummary = WorldColliderAuditor.AuditAndAttachSceneColliders(out int treeCols, out int rockCols, out int missingRemoved);
            if (treeCols > 50 && rockCols > 30 && missingRemoved == 0)
            {
                pass($"开放世界碰撞体审计通过：treeColliders={treeCols} (>50)，rockAndPropColliders={rockCols} (>30)，missingRemoved={missingRemoved}。");
            }
            else
            {
                fail($"开放世界碰撞体审计异常：{auditSummary}");
            }

            // Scene renderer shader/material audit (0 pink/broken shaders!)
            int brokenRenderers = 0;
            var brokenSamples = new List<string>();
            foreach (GameObject root in s.GetRootGameObjects())
            {
                foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = r.sharedMaterials;
                    if (mats == null || mats.Length == 0) continue;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        Material m = mats[i];
                        if (m == null || IsBrokenShader(m.shader))
                        {
                            brokenRenderers++;
                            if (brokenSamples.Count < 5)
                                brokenSamples.Add($"{r.gameObject.name}[{i}]={(m == null ? "NULL_MAT" : (m.shader == null ? "NULL_SHADER" : m.shader.name))}");
                        }
                    }
                }
            }
            if (brokenRenderers == 0)
            {
                pass("开放世界场景全部 Renderer 材质与着色器健康（0 粉红/缺失 Shader）。");
            }
            else
            {
                fail($"开放世界场景发现 {brokenRenderers} 处异常/粉红材质：{string.Join(", ", brokenSamples)}。");
            }
        }

        private static void AuditM1MaterialsFolder(Action<string> pass, Action<string> fail)
        {
            if (!AssetDatabase.IsValidFolder(M1MaterialsDir))
            {
                fail("缺少 M1 材质目录：" + M1MaterialsDir);
                return;
            }

            string[] guids = AssetDatabase.FindAssets("t:Material", new[] { M1MaterialsDir });
            int broken = 0;
            var brokenList = new List<string>();
            foreach (string g in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null || IsBrokenShader(m.shader))
                {
                    broken++;
                    brokenList.Add(Path.GetFileName(path));
                }
            }

            if (guids.Length >= 15 && broken == 0)
            {
                pass($"M1_SmallMagic 材质库审计通过：共 {guids.Length} 个 URP 17 材质，0 粉红/报错着色器。");
            }
            else
            {
                fail($"M1_SmallMagic 材质库异常：总数={guids.Length}，损坏={broken} ({string.Join(", ", brokenList)})。");
            }
        }

        private static void AuditOpenWorldBiomeSkyboxes(Action<string> pass, Action<string> fail)
        {
            var profile = AssetDatabase.LoadAssetAtPath<OpenWorldBiomeProfile>(BiomeProfilePath);
            if (profile == null || profile.zones == null || profile.zones.Length == 0)
            {
                fail("缺少开放世界氛围配置：" + BiomeProfilePath);
                return;
            }

            OpenWorldBiomeZone gorge = profile.FindByPath(RegulationPathId.Sad_ToPositive);
            if (gorge == null || gorge.startSkybox == null || gorge.startSkybox.shader == null)
            {
                fail("FireflyGorge.startSkybox 未绑定或缺少着色器。");
                return;
            }

            string shName = gorge.startSkybox.shader.name ?? "";
            bool isLegacyMobile = shName.IndexOf("Mobile/Skybox", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!isLegacyMobile && !IsBrokenShader(gorge.startSkybox.shader))
            {
                pass($"FireflyGorge.startSkybox 校验通过：{gorge.startSkybox.name}（Shader={shName}，非旧版 Mobile/Skybox）。");
            }
            else
            {
                fail($"FireflyGorge.startSkybox 仍使用旧版或异常着色器：{gorge.startSkybox.name}（Shader={shName}）。");
            }
        }

        private static void AuditOpenWorldStageLifecycleAndFairy(AppConfigRegistry registry, Action<string> pass, Action<string> fail)
        {
            if (!File.Exists(OpenWorldScenePath))
            {
                fail("开放世界场景缺失，跳过生命周期校验。");
                return;
            }

            try
            {
                // Open 05_OpenWorld_SylvaRealm without saving so real scene wiring is verified end-to-end
                EditorSceneManager.OpenScene(OpenWorldScenePath, OpenSceneMode.Single);
                var stage = UnityEngine.Object.FindFirstObjectByType<RegulationStageController>();
                if (stage == null)
                {
                    fail("开放世界场景缺少 RegulationStageController，无法校验阶段生命周期。");
                    return;
                }

                var route = registry.GetRoute(RegulationPathId.Happy_CalmDown) ?? registry.GetRoute(RegulationPathId.Control_FreeRoam);
                var ctx = new SessionContext();
                ctx.Reset(RunMode.Demo);
                ctx.selectedPathId = route != null ? route.pathId : RegulationPathId.Control_FreeRoam;
                ctx.activeRoute = route;

                bool finishedFired = false;
                stage.StartStage(ctx, route, registry, _ => { }, (_, __, ___) => { }, () => finishedFired = true);

                var fairy = stage.FlowerFairy;
                bool fairyOk = fairy != null && fairy.IsInitialized &&
                               fairy.ActiveAssetTier == ArtResolutionTier.BoundPrefab &&
                               fairy.LeftWing != null && fairy.LeftWing.name == "Wing_L" &&
                               fairy.RightWing != null && fairy.RightWing.name == "Wing_R" &&
                               fairy.HaloRing != null && fairy.SparkleSystem != null;
                if (fairyOk)
                {
                    pass("开放世界预置 FlowerFairyCompanion 实景初始化校验通过（BoundPrefab、Wing_L/Wing_R、HaloRing、SparkleSystem 全量就绪）。");
                }
                else
                {
                    fail($"开放世界 FlowerFairyCompanion 实景初始化异常：fairy={fairy != null}, init={fairy?.IsInitialized}, tier={fairy?.ActiveAssetTier}, wingL={fairy?.LeftWing?.name}, wingR={fairy?.RightWing?.name}, halo={fairy?.HaloRing != null}, sparkle={fairy?.SparkleSystem != null}。");
                }

                bool activeUnlocked = stage.IsRunning &&
                                      stage.PlayerMotor != null && !stage.PlayerMotor.InputBlocked &&
                                      stage.OrbitCamera != null && !stage.OrbitCamera.InputBlocked;
                stage.CompleteStage("qa_lifecycle_check");
                bool postLocked = !stage.IsRunning && finishedFired &&
                                  stage.PlayerMotor != null && stage.PlayerMotor.InputBlocked &&
                                  stage.OrbitCamera != null && stage.OrbitCamera.InputBlocked &&
                                  stage.WheelUI == null;

                if (activeUnlocked && postLocked)
                {
                    pass("RegulationStageController.CompleteStage 生命周期锁控通过（体验中解锁，结束后立即锁定 PlayerMotor/OrbitCamera 并清理轮盘 UI）。");
                }
                else
                {
                    fail($"RegulationStageController.CompleteStage 锁控异常：activeUnlocked={activeUnlocked}, postLocked={postLocked}, motorBlocked={stage.PlayerMotor?.InputBlocked}, camBlocked={stage.OrbitCamera?.InputBlocked}, wheelNull={stage.WheelUI == null}。");
                }
            }
            catch (Exception ex)
            {
                fail("开放世界阶段生命周期与花精灵实景校验异常：" + ex.Message);
            }
            finally
            {
                // Discard unsaved QA test state by reloading Menu scene cleanly
                EditorSceneManager.OpenScene("Assets/_Project/Scenes/00_Bootstrap_Menu.unity", OpenSceneMode.Single);
            }
        }

        private static void AuditArtCatalogBindings(ArtCatalog catalog, Action<string> pass, Action<string> fail)
        {
            var tempRoot = new GameObject("TempArtCatalogAudit");
            try
            {
                GameObject fairyObj = ArtSlotResolver.InstantiateSlot(catalog, ArtSlotIds.CompanionFlowerFairy, tempRoot.transform, Vector3.zero, Quaternion.identity, null, out ArtResolutionTier fairyTier);
                bool hasWingL = FindChildExact(fairyObj.transform, "Wing_L") != null;
                bool hasWingR = FindChildExact(fairyObj.transform, "Wing_R") != null;
                if (fairyTier == ArtResolutionTier.BoundPrefab && hasWingL && hasWingR)
                {
                    pass($"ArtCatalog.CompanionFlowerFairy 绑定为 BoundPrefab（{fairyObj.name}），含 Wing_L 与 Wing_R 节点。");
                }
                else
                {
                    fail($"ArtCatalog.CompanionFlowerFairy 绑定异常：tier={fairyTier}, Wing_L={hasWingL}, Wing_R={hasWingR}。");
                }

                GameObject heroObj = ArtSlotResolver.InstantiateSlot(catalog, ArtSlotIds.CharacterPlayer, tempRoot.transform, Vector3.zero, Quaternion.identity, null, out ArtResolutionTier heroTier);
                bool hasDriver = heroObj.GetComponentInChildren<HeroAnimatorDriver>(true) != null;
                if (heroTier == ArtResolutionTier.BoundPrefab && hasDriver)
                {
                    pass($"ArtCatalog.CharacterPlayer 绑定为 BoundPrefab（{heroObj.name}），含 HeroAnimatorDriver。");
                }
                else
                {
                    fail($"ArtCatalog.CharacterPlayer 绑定异常：tier={heroTier}, HeroAnimatorDriver={hasDriver}。");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempRoot);
            }
        }

        private static void AuditEmotionMagicAndWheelUI(TMP_FontAsset chineseFont, Action<string> pass, Action<string> fail)
        {
            var host = new GameObject("TempEmotionMagicAudit");
            try
            {
                var rig = host.AddComponent<EmotionResonanceVfxRig>();
                rig.Initialize(host.transform, null);

                var magic = host.AddComponent<EmotionMagicController>();
                magic.Initialize(host.transform, null, null, rig, null, null, null, null, RegulationPathId.Control_FreeRoam);

                var wheel = host.AddComponent<EmotionResonanceWheelUI>();
                wheel.Initialize(chineseFont, magic);

                for (int slot = 0; slot < EmotionMagicController.SlotCount; slot++)
                {
                    magic.CastSlot(slot);
                    wheel.SetShowcaseHighlight(slot, slot == (int)EmotionMagicSlot.BreathSanctuary);
                }

                bool canvasOk = wheel.WheelCanvas != null;
                magic.ShutdownEffects();
                if (canvasOk)
                {
                    pass("治愈系情绪共鸣魔法 4 槽位（1 微光 / 2 呼吸 / 3 清风 / 4 风翼）与 EmotionResonanceWheelUI 实例化及触发零异常通过。");
                }
                else
                {
                    fail("EmotionResonanceWheelUI Canvas 未成功初始化。");
                }
            }
            catch (Exception ex)
            {
                fail("情绪共鸣魔法与轮盘 UI 校验异常：" + ex.Message);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        private static void AuditAnimeSylvaSprites(Action<string> pass, Action<string> fail)
        {
            string[] expectedResources =
            {
                "EmoReg/AnimeSylva/Portraits/Fairy_Smile",
                "EmoReg/AnimeSylva/Portraits/Fairy_Calm",
                "EmoReg/AnimeSylva/Portraits/Fairy_Empathy",
                "EmoReg/AnimeSylva/Portraits/Fairy_Celebrate",
                "EmoReg/AnimeSylva/Frames/Frame_ParchmentCard",
                "EmoReg/AnimeSylva/Frames/Frame_EmeraldGlass",
                "EmoReg/AnimeSylva/Frames/Frame_ChapterBanner",
                "EmoReg/AnimeSylva/Frames/Frame_InteractPill",
                "EmoReg/AnimeSylva/Frames/Frame_DialogueBox",
                "EmoReg/AnimeSylva/Frames/Frame_BreathArc",
                "EmoReg/AnimeSylva/Icons/Icon_WaypointDiamond",
                "EmoReg/AnimeSylva/Icons/Icon_QuestNodeDone",
                "EmoReg/AnimeSylva/Icons/Icon_QuestNodeActive",
                "EmoReg/AnimeSylva/Icons/Icon_QuestNodePending",
                "EmoReg/AnimeSylva/Icons/Icon_CompassTick",
                "EmoReg/AnimeSylva/Icons/Icon_SealDawn",
                "EmoReg/AnimeSylva/Icons/Icon_SealDusk",
                "EmoReg/AnimeSylva/Icons/Icon_SealRain",
                "EmoReg/AnimeSylva/Icons/Icon_SealFirefly"
            };

            string[] slicedFramePaths =
            {
                "EmoReg/AnimeSylva/Frames/Frame_ParchmentCard",
                "EmoReg/AnimeSylva/Frames/Frame_EmeraldGlass",
                "EmoReg/AnimeSylva/Frames/Frame_InteractPill",
                "EmoReg/AnimeSylva/Frames/Frame_DialogueBox"
            };

            var missing = new List<string>();
            var badSlice = new List<string>();

            foreach (string resPath in expectedResources)
            {
                string diskPath = Path.GetFullPath("Assets/_Project/Resources/" + resPath + ".png");
                Sprite sp = Resources.Load<Sprite>(resPath);
                if (!File.Exists(diskPath) || sp == null)
                {
                    missing.Add(resPath);
                }
            }

            foreach (string framePath in slicedFramePaths)
            {
                Sprite sp = Resources.Load<Sprite>(framePath);
                if (sp == null || sp.border == Vector4.zero)
                {
                    badSlice.Add(framePath);
                }
            }

            bool themeLoadsReal =
                SylvaAnimeTheme.GetFairyPortrait(FairyMood.Smile) != null &&
                SylvaAnimeTheme.GetFairyPortrait(FairyMood.Calm) != null &&
                SylvaAnimeTheme.GetFairyPortrait(FairyMood.Empathy) != null &&
                SylvaAnimeTheme.GetFairyPortrait(FairyMood.Celebrate) != null &&
                SylvaAnimeTheme.GetPathSeal(RegulationPathId.Happy_Maintain) != null &&
                SylvaAnimeTheme.GetFrame("Frame_ParchmentCard") != null;

            if (missing.Count == 0 && badSlice.Count == 0 && themeLoadsReal)
            {
                pass($"AnimeSylva 全部 19 张 2D 美术贴图（4 立绘 + 6 描金框 + 9 图标）存在且成功以 Unity Sprite 加载，4 项 9-Slice 边框完整生效。");
            }
            else
            {
                fail($"AnimeSylva 贴图校验失败：missing={missing.Count} ({string.Join(", ", missing)}), badSlice={badSlice.Count} ({string.Join(", ", badSlice)}), themeOk={themeLoadsReal}。");
            }
        }

        private static void AuditMainQuestCatalogContract(Action<string> pass, Action<string> fail)
        {
            RegulationPathId[] guided =
            {
                RegulationPathId.Happy_Maintain,
                RegulationPathId.Happy_CalmDown,
                RegulationPathId.Sad_ToCalm,
                RegulationPathId.Sad_ToPositive
            };

            var issues = new List<string>();
            foreach (var path in guided)
            {
                QuestActDefinition[] acts = MainQuestCatalog.GetActsForPath(path);
                if (acts == null || acts.Length != 4)
                {
                    issues.Add($"{path}:acts={acts?.Length ?? 0}");
                    continue;
                }
                for (int i = 0; i < acts.Length; i++)
                {
                    var a = acts[i];
                    if (string.IsNullOrWhiteSpace(a.actTitle) ||
                        string.IsNullOrWhiteSpace(a.grossStageTag) ||
                        string.IsNullOrWhiteSpace(a.introDialogue) ||
                        string.IsNullOrWhiteSpace(a.completeDialogue))
                    {
                        issues.Add($"{path}_Act{i + 1}:empty_fields");
                    }
                }
            }

            QuestActDefinition[] ctrlActs = MainQuestCatalog.GetActsForPath(RegulationPathId.Control_FreeRoam);
            if (ctrlActs == null || ctrlActs.Length != 0)
            {
                issues.Add($"Control_FreeRoam:acts={ctrlActs?.Length ?? -1}");
            }

            if (issues.Count == 0)
            {
                pass("MainQuestCatalog 4+1 契约校验通过：4 条引导路径均精确包含 4 幕（Gross 标签与花精灵对白完整），Control_FreeRoam 严格为 0 幕。");
            }
            else
            {
                fail("MainQuestCatalog 校验失败：" + string.Join("; ", issues));
            }
        }

        private static void AuditRouteConfigDurations(AppConfigRegistry registry, Action<string> pass, Action<string> fail)
        {
            if (registry == null || registry.routes == null || registry.routes.Length < 5)
            {
                fail("RouteConfig 时长校验失败：routes 资产缺失。");
                return;
            }

            var bad = new List<string>();
            foreach (var r in registry.routes)
            {
                if (r == null) continue;
                if (r.formalDurationSeconds < 300f || Mathf.Abs(r.formalDurationSeconds - 360f) > 0.5f ||
                    Mathf.Abs(r.demoDurationSeconds - 120f) > 0.5f)
                {
                    bad.Add($"{r.pathId}(formal={r.formalDurationSeconds},demo={r.demoDurationSeconds})");
                }
            }

            if (bad.Count == 0)
            {
                pass($"全部 {registry.routes.Length} 条 RouteConfig 资产时长升级校验通过（formalDurationSeconds=360s, demoDurationSeconds=120s）。");
            }
            else
            {
                fail("RouteConfig 时长未更新：" + string.Join(", ", bad));
            }
        }

        private static void AuditMainQuestDirectorAndDualTrackPacing(AppConfigRegistry registry, Action<string> pass, Action<string> fail)
        {
            var host = new GameObject("TempQuestDirectorAudit");
            try
            {
                Terrain terrain = UnityEngine.Object.FindFirstObjectByType<Terrain>();
                var director = host.AddComponent<MainQuestDirector>();

                int actStartedCount = 0;
                int actCompletedCount = 0;
                int bannerCount = 0;
                int dialogueCount = 0;
                int inviteReadyCount = 0;

                director.OnActStarted += _ => actStartedCount++;
                director.OnActCompleted += _ => actCompletedCount++;
                director.OnChapterBanner += (_, __, ___) => bannerCount++;
                director.OnFairyDialogue += (_, __, ___) => dialogueCount++;
                director.OnPostTestInviteReady += () => inviteReadyCount++;

                // 1. Formal mode progression & dual-track pacing
                var formalSession = new SessionContext();
                formalSession.Reset(RunMode.Formal);
                formalSession.studyGroup = StudyGroup.Experimental;
                formalSession.selectedPathId = RegulationPathId.Happy_Maintain;
                var route = registry.GetRoute(RegulationPathId.Happy_Maintain);
                formalSession.activeRoute = route;

                var ctx = new RegulationContext
                {
                    session = formalSession,
                    route = route,
                    artCatalog = registry.artCatalog,
                    stageRoot = host.transform,
                    playerTransform = host.transform,
                    openWorldTerrain = terrain,
                    ShowFairyMessage = _ => { },
                    ShowReflectionModal = (_, __, cb) => cb?.Invoke(0),
                    LogInteraction = (t, id, d) => formalSession.LogEvent(t, id, d, true),
                    PlaySoftChime = () => { }
                };

                director.Initialize(ctx);

                int guard = 0;
                while (!director.AllActsCompleted && guard < 40)
                {
                    director.ForceAdvanceStepForTest();
                    guard++;
                }

                // Elapsed = 100s -> even though all 4 acts done, Formal min 180s NOT reached yet!
                director.Tick(100f, false, null);
                bool readyAt100 = director.IsReadyForPostTestInvite;
                bool hardMaxAt100 = director.HasReachedHardMaxDuration;

                // Elapsed = 185s -> >= 180s, post-test invite MUST trigger!
                director.Tick(85f, false, null);
                bool readyAt185 = director.IsReadyForPostTestInvite;
                bool hardMaxAt185 = director.HasReachedHardMaxDuration;

                // Elapsed = 485s -> >= 480s, hard max MUST trigger!
                director.Tick(300f, false, null);
                bool hardMaxAt485 = director.HasReachedHardMaxDuration;

                // 2. Demo mode immediate post-test readiness
                var demoSession = new SessionContext();
                demoSession.Reset(RunMode.Demo);
                demoSession.activeRoute = route;
                ctx.session = demoSession;
                director.Initialize(ctx);
                bool demoReadyImmediately = director.IsReadyForPostTestInvite;

                director.Cleanup();

                bool ok = actStartedCount >= 4 &&
                          actCompletedCount == 4 &&
                          bannerCount >= 4 &&
                          dialogueCount >= 4 &&
                          !readyAt100 && !hardMaxAt100 &&
                          readyAt185 && !hardMaxAt185 && inviteReadyCount == 1 &&
                          hardMaxAt485 &&
                          demoReadyImmediately;

                if (ok)
                {
                    pass($"MainQuestDirector 4 幕推进、事件派发与双轨时长控制通过（acts=4/4, banners={bannerCount}, dialogues={dialogueCount}, 100s未邀/185s邀测/485s上限收官, Demo即刻可后测）。");
                }
                else
                {
                    fail($"MainQuestDirector 校验异常：started={actStartedCount}, completed={actCompletedCount}, banners={bannerCount}, dialogues={dialogueCount}, r100={readyAt100}, r185={readyAt185}, inviteEv={inviteReadyCount}, max485={hardMaxAt485}, demoReady={demoReadyImmediately}。");
                }
            }
            catch (Exception ex)
            {
                fail("MainQuestDirector 校验异常：" + ex.Message);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        private static void AuditControlFreeRoamIsolation(AppConfigRegistry registry, Action<string> pass, Action<string> fail)
        {
            var host = new GameObject("TempControlIsolationAudit");
            try
            {
                var director = host.AddComponent<MainQuestDirector>();
                int pulseEvents = 0;
                int bannerEvents = 0;
                int dialogueEvents = 0;
                director.OnWayfindingPulse += (_, __) => pulseEvents++;
                director.OnChapterBanner += (_, __, ___) => bannerEvents++;
                director.OnFairyDialogue += (_, __, ___) => dialogueEvents++;

                var ctrlSession = new SessionContext();
                ctrlSession.Reset(RunMode.Formal);
                ctrlSession.studyGroup = StudyGroup.Control;
                ctrlSession.selectedPathId = RegulationPathId.Control_FreeRoam;
                var ctrlRoute = registry.GetRoute(RegulationPathId.Control_FreeRoam);
                ctrlSession.activeRoute = ctrlRoute;

                director.Initialize(new RegulationContext
                {
                    session = ctrlSession,
                    route = ctrlRoute,
                    stageRoot = host.transform,
                    playerTransform = host.transform,
                    ShowFairyMessage = _ => { },
                    LogInteraction = (_, __, ___) => { },
                    PlaySoftChime = () => { }
                });

                director.TriggerWayfindingPulse();

                bool directorIsolated = director.IsControlMode &&
                                        (director.Acts == null || director.Acts.Length == 0) &&
                                        !director.HasActiveTarget &&
                                        !director.IsMiniGameActive &&
                                        !director.WayfindingActive &&
                                        pulseEvents == 0 && bannerEvents == 0 && dialogueEvents == 0;

                director.Cleanup();

                // Also verify live RegulationStageController.StartStage in 05_OpenWorld_SylvaRealm keeps WheelUI & MagicController strictly isolated!
                bool stageIsolated = true;
                string stageDetail = "stage=not_found";
                var stage = UnityEngine.Object.FindFirstObjectByType<RegulationStageController>();
                if (stage != null)
                {
                    var stageCtrlSession = new SessionContext();
                    stageCtrlSession.Reset(RunMode.Formal);
                    stageCtrlSession.studyGroup = StudyGroup.Control;
                    stageCtrlSession.selectedPathId = RegulationPathId.Control_FreeRoam;
                    stageCtrlSession.activeRoute = ctrlRoute;

                    stage.StartStage(stageCtrlSession, ctrlRoute, registry, _ => { }, (_, __, ___) => { }, () => { });
                    stage.QuestHud?.ToggleJournal(); // Must remain closed in Control_FreeRoam!
                    bool wheelIsolated = stage.WheelUI == null;
                    bool magicIsolated = stage.MagicController == null || stage.MagicController.InputBlocked;
                    bool journalBlocked = stage.QuestHud == null || !stage.QuestHud.IsJournalOpen;
                    bool qdCtrl = stage.QuestDirector != null && stage.QuestDirector.IsControlMode && stage.QuestDirector.Acts.Length == 0;
                    stageIsolated = wheelIsolated && magicIsolated && journalBlocked && qdCtrl;
                    stageDetail = $"wheelNull={wheelIsolated}, magicIso={magicIsolated}, journalBlocked={journalBlocked}, qdCtrl={qdCtrl}";
                    stage.CompleteStage("qa_control_isolation_check");
                }

                if (directorIsolated && stageIsolated)
                {
                    pass($"Control_FreeRoam 对照组严格隔离校验通过（IsControlMode=true, Acts=0, HasActiveTarget=false, 0 寻路/横幅/对白污染；实景 Stage: {stageDetail}）。");
                }
                else
                {
                    fail($"Control_FreeRoam 隔离失败：dirIso={directorIsolated}, stageIso={stageIsolated} ({stageDetail}), acts={director.Acts?.Length}, wf={director.WayfindingActive}, ev={pulseEvents}/{bannerEvents}/{dialogueEvents}。");
                }
            }
            catch (Exception ex)
            {
                fail("Control_FreeRoam 隔离校验异常：" + ex.Message);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        private static void AuditWorldWayfindingGuide(Action<string> pass, Action<string> fail)
        {
            var host = new GameObject("TempWayfindingGuideAudit");
            try
            {
                Terrain terrain = UnityEngine.Object.FindFirstObjectByType<Terrain>();
                var guide = host.AddComponent<WorldWayfindingGuide>();
                host.transform.position = new Vector3(198f, 15f, 118f);
                guide.Initialize(terrain, host.transform);

                bool inactiveInitially = !guide.IsActive;
                guide.PulsePathTo(new Vector3(196f, 16f, 92f), 6f);
                bool activeAfterPulse = guide.IsActive;

                LineRenderer[] lines = host.GetComponentsInChildren<LineRenderer>(false);
                bool hasNonEmptyCurve = lines.Length >= 2 && lines[0].positionCount >= 16 &&
                                        Vector3.Distance(lines[0].GetPosition(0), lines[0].GetPosition(lines[0].positionCount - 1)) > 5f;

                guide.HideImmediate();
                bool inactiveAfterHide = !guide.IsActive;

                if (inactiveInitially && activeAfterPulse && hasNonEmptyCurve && inactiveAfterHide)
                {
                    pass($"WorldWayfindingGuide 贴地流光轨迹校验通过（LineRenderers={lines.Length}, segments={lines[0].positionCount}, 启停与清理零异常）。");
                }
                else
                {
                    fail($"WorldWayfindingGuide 异常：init={inactiveInitially}, active={activeAfterPulse}, curve={hasNonEmptyCurve}, hide={inactiveAfterHide}。");
                }
            }
            catch (Exception ex)
            {
                fail("WorldWayfindingGuide 校验异常：" + ex.Message);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        private static void AuditAllFiveEmbodiedMiniGames(AppConfigRegistry registry, Action<string> pass, Action<string> fail)
        {
            var host = new GameObject("TempFiveMiniGamesAudit");
            try
            {
                Terrain terrain = UnityEngine.Object.FindFirstObjectByType<Terrain>();
                var loggedTypes = new HashSet<string>(StringComparer.Ordinal);
                var ctx = new RegulationContext
                {
                    artCatalog = registry.artCatalog,
                    stageRoot = host.transform,
                    playerTransform = host.transform,
                    openWorldTerrain = terrain,
                    ShowFairyMessage = _ => { },
                    LogInteraction = (evType, _, __) => loggedTypes.Add(evType),
                    PlaySoftChime = () => { }
                };

                // 1. SavoringViewpointMiniGame
                var mg1 = host.AddComponent<SavoringViewpointMiniGame>();
                mg1.Initialize(ctx, new Vector3(196f, 16f, 92f));
                mg1.ApplyShowcaseState(true);
                for (int i = 0; i < 6 && !mg1.IsCompleted; i++) mg1.ForceAdvanceStepForTest();
                bool ok1 = mg1.IsCompleted;
                mg1.Cleanup();

                // 2. LakeLanternReleaseMiniGame
                var mg2 = host.AddComponent<LakeLanternReleaseMiniGame>();
                mg2.Initialize(ctx, new Vector3(124f, 13.3f, 200f));
                mg2.ApplyShowcaseState(true);
                for (int i = 0; i < 6 && !mg2.IsCompleted; i++) mg2.ForceAdvanceStepForTest();
                bool ok2 = mg2.IsCompleted;
                mg2.Cleanup();

                // 3. PacedBreathSyncMiniGame
                var mg3 = host.AddComponent<PacedBreathSyncMiniGame>();
                mg3.Initialize(ctx, new Vector3(116f, 13.3f, 200f), 4);
                mg3.ApplyShowcaseState(true);
                for (int i = 0; i < 8 && !mg3.IsCompleted; i++) mg3.ForceAdvanceStepForTest();
                bool ok3 = mg3.IsCompleted;
                mg3.Cleanup();

                // 4. SensoryGroundingMiniGame
                var mg4 = host.AddComponent<SensoryGroundingMiniGame>();
                mg4.Initialize(ctx, new Vector3(198f, 16f, 318f));
                mg4.ApplyShowcaseState(true);
                for (int i = 0; i < 6 && !mg4.IsCompleted; i++) mg4.ForceAdvanceStepForTest();
                bool ok4 = mg4.IsCompleted;
                mg4.Cleanup();

                // 5. EchoSequenceMiniGame
                var mg5 = host.AddComponent<EchoSequenceMiniGame>();
                mg5.Initialize(ctx, new Vector3(312f, 16f, 204f));
                mg5.ApplyShowcaseState(true);
                for (int i = 0; i < 6 && !mg5.IsCompleted; i++) mg5.ForceAdvanceStepForTest();
                bool ok5 = mg5.IsCompleted;
                mg5.Cleanup();

                bool allEvents = loggedTypes.Contains("minigame_savor_pick") &&
                                 loggedTypes.Contains("minigame_lantern_release") &&
                                 loggedTypes.Contains("minigame_breath_sync") &&
                                 loggedTypes.Contains("minigame_grounding_focus") &&
                                 loggedTypes.Contains("minigame_echo_sequence");

                if (ok1 && ok2 && ok3 && ok4 && ok5 && allEvents)
                {
                    pass("全部 5 套具身微游玩组件（美好定格 / 轻放祈愿灯 / 节律呼吸共鸣 / 感官着陆 / 回声灯序）实例化、零失败通关、遥测与清理全部通过。");
                }
                else
                {
                    fail($"具身微游玩审计失败：savor={ok1}, lantern={ok2}, breath={ok3}, ground={ok4}, echo={ok5}, events={loggedTypes.Count}/5。");
                }
            }
            catch (Exception ex)
            {
                fail("具身微游玩专项校验异常：" + ex.Message);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        private static void AuditAnimeQuestHudDialogueAndJournal(AppConfigRegistry registry, Action<string> pass, Action<string> fail)
        {
            var host = new GameObject("TempAnimeQuestHudAudit");
            try
            {
                var director = host.AddComponent<MainQuestDirector>();
                var session = new SessionContext();
                session.Reset(RunMode.Formal);
                session.studyGroup = StudyGroup.Experimental;
                session.activeRoute = registry.GetRoute(RegulationPathId.Happy_Maintain);

                director.Initialize(new RegulationContext
                {
                    session = session,
                    route = session.activeRoute,
                    stageRoot = host.transform,
                    playerTransform = host.transform,
                    ShowFairyMessage = _ => { },
                    LogInteraction = (t, id, d) => session.LogEvent(t, id, d, true),
                    PlaySoftChime = () => { }
                });

                var hud = host.AddComponent<AnimeQuestHudController>();
                hud.Initialize(registry.chineseFont, director, Camera.main, session, () => { }, () => { });
                hud.SetShowcaseBannerAndHud("II", "坡地远眺 · 定格美好", "注意分配 · 积极品尝", true, "美好定格", "轻点光圈定格此刻美好", 0.5f, 0.72f, true, "[E] 定格美好");
                hud.DialoguePanel.SetShowcaseDialogue(FairyMood.Celebrate, "林间花精灵 · 晨曦引路者", "把这一刻的小确幸存进眼底吧！");

                bool opened = false;
                bool closed = false;
                hud.ToggleJournal();
                opened = hud.IsJournalOpen;

                // Verify all TMP texts under HUD Canvas use SimHei SDF font and contain zero missing glyphs (no tofu □)!
                var tmps = hud.HudCanvas != null ? hud.HudCanvas.GetComponentsInChildren<TextMeshProUGUI>(true) : Array.Empty<TextMeshProUGUI>();
                int missingFontCount = 0;
                var missingGlyphs = new HashSet<char>();
                Font srcTtf = registry.chineseFont != null ? registry.chineseFont.sourceFontFile : null;
                foreach (var t in tmps)
                {
                    if (t.font == null) missingFontCount++;
                    if (srcTtf != null && !string.IsNullOrEmpty(t.text))
                    {
                        foreach (char ch in t.text)
                        {
                            if (char.IsWhiteSpace(ch) || ch == '\r' || ch == '\n') continue;
                            if (!srcTtf.HasCharacter(ch)) missingGlyphs.Add(ch);
                        }
                    }
                }

                hud.ToggleJournal();
                closed = !hud.IsJournalOpen;

                bool ok = hud.HudCanvas != null &&
                          hud.DialoguePanel != null && hud.DialoguePanel.IsVisible &&
                          hud.JournalModal != null &&
                          opened && closed &&
                          tmps.Length >= 15 && missingFontCount == 0 && missingGlyphs.Count == 0;

                director.Cleanup();

                if (ok)
                {
                    pass($"AnimeQuestHudController + FairyDialoguePanel + JourneyJournalModal 实例化、开关手记与 SimHei SDF 字体绑定校验通过（TMP 组件={tmps.Length}，0 缺字豆腐块）。");
                }
                else
                {
                    fail($"AnimeQuestHudController 校验失败：canvas={hud.HudCanvas != null}, dlgVis={hud.DialoguePanel?.IsVisible}, open={opened}, close={closed}, tmps={tmps.Length}, missingFont={missingFontCount}, missingGlyphs={missingGlyphs.Count}。");
                }
            }
            catch (Exception ex)
            {
                fail("AnimeQuestHudController 校验异常：" + ex.Message);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        private static void AuditMagicSynergyAndFairyLead(AppConfigRegistry registry, Action<string> pass, Action<string> fail)
        {
            var host = new GameObject("TempMagicSynergyAudit");
            try
            {
                // 1. Verify EmotionMagicController freed Q & Tab in source and binds SetMainQuestDirector
                string magicSrcPath = Path.GetFullPath("Assets/_Project/Scripts/Interaction/EmotionMagicController.cs");
                string magicSrc = File.Exists(magicSrcPath) ? File.ReadAllText(magicSrcPath) : "";
                bool freedQAndTab = !magicSrc.Contains("kb.qKey") && !magicSrc.Contains("kb.tabKey");

                var director = host.AddComponent<MainQuestDirector>();
                var rig = host.AddComponent<EmotionResonanceVfxRig>();
                rig.Initialize(host.transform, null);

                var fairy = host.AddComponent<FlowerFairyController>();
                fairy.Initialize(registry.artCatalog, Vector3.zero, FairyBehaviorMode.FollowPlayer);
                fairy.LeadTowardBriefly(new Vector3(0f, 0f, 18f), 4.5f);
                bool fairyLeadOk = fairy.Mode == FairyBehaviorMode.LeadWayfinding;

                var magic = host.AddComponent<EmotionMagicController>();
                magic.Initialize(host.transform, null, null, rig, fairy, director, null, null, RegulationPathId.Happy_Maintain);
                magic.SetMainQuestDirector(director);
                magic.CastSlot((int)EmotionMagicSlot.LuminaDraw);
                magic.ShutdownEffects();

                if (freedQAndTab && fairyLeadOk)
                {
                    pass("EmotionMagicController 已释放 Q/Tab 键位并成功绑定 MainQuestDirector 协同，FlowerFairyController.LeadTowardBriefly 切换至 LeadWayfinding 模式通过。");
                }
                else
                {
                    fail($"魔法协同/花精灵领飞校验异常：freedQAndTab={freedQAndTab}, fairyLeadMode={fairy.Mode}。");
                }
            }
            catch (Exception ex)
            {
                fail("魔法协同与花精灵领飞校验异常：" + ex.Message);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        private static void AuditTenNewEventsCsvTelemetry(AppConfigRegistry registry, Action<string> pass, Action<string> fail)
        {
            string[] tenNewEventTypes =
            {
                "quest_act_start",
                "quest_act_complete",
                "wayfinding_pulse",
                "minigame_savor_pick",
                "minigame_lantern_release",
                "minigame_breath_sync",
                "minigame_grounding_focus",
                "minigame_echo_sequence",
                "fairy_dialogue",
                "journal_toggle"
            };

            string tempDir = Path.Combine(Path.GetFullPath("Temp"), "EmoRegValidation_QEvents_" + DateTime.UtcNow.ToString("yyyyMMddHHmmss"));
            try
            {
                Directory.CreateDirectory(tempDir);
                registry.panasConfig.EnsureValid();
                var route = registry.GetRoute(RegulationPathId.Happy_CalmDown);

                var formalCtx = new SessionContext();
                formalCtx.Reset(RunMode.Formal);
                formalCtx.participantId = "QA_Q_EVT";
                formalCtx.consentAccepted = true;
                formalCtx.studyGroup = StudyGroup.Experimental;
                formalCtx.selectedPathId = RegulationPathId.Happy_CalmDown;
                formalCtx.activeRoute = route;
                formalCtx.startUtc = DateTime.UtcNow.AddMinutes(-6).ToString("o");
                formalCtx.endUtc = DateTime.UtcNow.ToString("o");
                formalCtx.experienceElapsedSeconds = 360f;
                for (int q = 0; q < 20; q++)
                {
                    formalCtx.preSurvey.answers[q] = (q % 2 == 0) ? 4 : 2;
                    formalCtx.postSurvey.answers[q] = (q % 2 == 0) ? 3 : 1;
                }
                formalCtx.preSurvey.durationSeconds = 30f;
                formalCtx.postSurvey.durationSeconds = 26f;
                formalCtx.tasksTotal = 4;
                formalCtx.tasksCompleted = 4;

                foreach (string evType in tenNewEventTypes)
                {
                    formalCtx.LogEvent(evType, "qa_" + evType, "verified=1", true);
                }

                bool savedFormal = StudyDataRepository.SaveFormalSession(formalCtx, registry.panasConfig, tempDir);

                // Attempt Demo write with same 10 events to verify strict Demo zero-write isolation!
                var demoCtx = new SessionContext();
                demoCtx.Reset(RunMode.Demo);
                demoCtx.activeRoute = route;
                foreach (string evType in tenNewEventTypes)
                {
                    demoCtx.LogEvent(evType, "demo_" + evType, "should_not_write", true);
                }
                StudyDataRepository.SaveFormalSession(demoCtx, registry.panasConfig, tempDir);

                string sessionsCsv = Path.Combine(tempDir, StudyDataRepository.SessionsFileName);
                string eventsCsv = Path.Combine(tempDir, StudyDataRepository.EventsFileName);

                string[] sessionLines = File.Exists(sessionsCsv) ? File.ReadAllLines(sessionsCsv, Encoding.UTF8) : Array.Empty<string>();
                int sessionCols = sessionLines.Length > 0 ? sessionLines[0].Split(',').Length : 0;
                string eventsText = File.Exists(eventsCsv) ? File.ReadAllText(eventsCsv, Encoding.UTF8) : "";
                string[] eventLines = File.Exists(eventsCsv) ? File.ReadAllLines(eventsCsv, Encoding.UTF8) : Array.Empty<string>();

                int matchedTypes = 0;
                foreach (string evType in tenNewEventTypes)
                {
                    if (eventsText.Contains("\"" + evType + "\"")) matchedTypes++;
                }

                bool demoIsolated = sessionLines.Length == 2 && eventLines.Length == 11 && !eventsText.Contains("should_not_write");

                if (savedFormal && sessionCols == 27 && matchedTypes == tenNewEventTypes.Length && demoIsolated)
                {
                    pass($"10 类新增主线/微游玩 events.csv 遥测全量落盘校验通过（10/10 命中，sessions.csv 严格保持 27 列，Demo 零写入隔离 100% 有效）。");
                }
                else
                {
                    fail($"新事件遥测校验异常：saved={savedFormal}, cols={sessionCols}, matched={matchedTypes}/10, sessionLines={sessionLines.Length}, eventLines={eventLines.Length}, demoIso={demoIsolated}。");
                }
            }
            catch (Exception ex)
            {
                fail("新事件遥测 CSV 校验异常：" + ex.Message);
            }
            finally
            {
                if (Directory.Exists(tempDir))
                {
                    try { Directory.Delete(tempDir, true); } catch { }
                }
            }
        }

        private static void AuditV4TenOfTenArtCatalogAndHero(AppConfigRegistry registry, Action<string> pass, Action<string> fail)
        {
            if (registry == null || registry.artCatalog == null)
            {
                fail("AT-17: AppConfigRegistry 或 ArtCatalog 缺失。");
                return;
            }

            ArtCatalog cat = registry.artCatalog;
            int bound = 0;
            var missingSlots = new List<string>();
            foreach (string slotId in ArtSlotIds.AllStandardSlots)
            {
                if (cat.TryGetBinding(slotId, out ArtSlotBinding b) && b.prefab != null)
                {
                    bound++;
                }
                else
                {
                    missingSlots.Add(slotId);
                }
            }

            var tmp = new GameObject("TempV4HeroAudit");
            bool heroOk = false;
            string heroDetail = "";
            try
            {
                GameObject hero = ArtSlotResolver.InstantiateSlot(cat, ArtSlotIds.CharacterPlayer, tmp.transform, Vector3.zero, Quaternion.identity, null, out ArtResolutionTier hTier);
                HeroAnimatorDriver drv = hero.GetComponentInChildren<HeroAnimatorDriver>(true);
                if (drv != null)
                {
                    drv.Bind(null, null);
                    drv.SetPreviewPose("Idle");
                }
                Transform staffMount = FindChildExact(hero.transform, "ResonanceStaffMount");
                Transform tip = drv != null ? drv.StaffTipAnchor : FindChildExact(hero.transform, "StaffTipAnchor");
                bool staffUp = staffMount != null && tip != null && (tip.position.y > staffMount.position.y + 0.35f);
                bool zeroBrokenMat = true;
                foreach (Renderer r in hero.GetComponentsInChildren<Renderer>(true))
                {
                    foreach (Material m in r.sharedMaterials)
                    {
                        if (m == null || IsBrokenShader(m.shader)) zeroBrokenMat = false;
                    }
                }
                heroOk = hTier == ArtResolutionTier.BoundPrefab && drv != null && staffUp && zeroBrokenMat;
                heroDetail = $"tier={hTier}, driver={drv != null}, staffUp={staffUp}" + (staffMount != null && tip != null ? $" (dy={tip.position.y - staffMount.position.y:F2}m)" : "") + $", zeroBrokenMat={zeroBrokenMat}";
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tmp);
            }

            if (bound == ArtSlotIds.AllStandardSlots.Length && heroOk)
            {
                pass($"AT-17: ArtCatalog 达成 10/10 BoundPrefab（0 程序占位），原创 Blender 旅人法杖朝上且零破损材质（{heroDetail}）。");
            }
            else
            {
                fail($"AT-17: ArtCatalog 绑定={bound}/{ArtSlotIds.AllStandardSlots.Length} (missing={string.Join(",", missingSlots)}), heroOk={heroOk} ({heroDetail})。");
            }
        }

        private static void AuditV4ControlDemoAndGroupComparison(AppConfigRegistry registry, Action<string> pass, Action<string> fail)
        {
            if (registry == null || registry.panasConfig == null)
            {
                fail("AT-18/19: registry 或 panasConfig 缺失。");
                return;
            }

            // AT-18: Demo Control direct-launch stays isolated and never writes formal CSV
            string tmpDir = Path.Combine(Path.GetTempPath(), "EmoRegV4Ctrl_" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(tmpDir);
                var ctx = new SessionContext();
                ctx.Reset(RunMode.Demo);
                ctx.studyGroup = StudyGroup.Control;
                ctx.selectedPathId = RegulationPathId.Control_FreeRoam;
                ctx.activeRoute = registry.GetRoute(RegulationPathId.Control_FreeRoam);
                for (int i = 0; i < PanasScaleConfig.ItemCount; i++) { ctx.preSurvey.answers[i] = 3; ctx.postSurvey.answers[i] = 3; }
                bool okSave = StudyDataRepository.SaveFormalSession(ctx, registry.panasConfig, tmpDir);
                bool noFile = !File.Exists(Path.Combine(tmpDir, StudyDataRepository.SessionsFileName));
                var ctrlActs = MainQuestCatalog.GetActsForPath(RegulationPathId.Control_FreeRoam);

                if (okSave && noFile && ctx.studyGroup == StudyGroup.Control && ctrlActs.Length == 0)
                {
                    pass("AT-18: DemoSetup 对照组快捷路径校验通过（RunMode.Demo + Control_FreeRoam 零任务 + 零写入正式 CSV）。");
                }
                else
                {
                    fail($"AT-18: okSave={okSave}, noFile={noFile}, group={ctx.studyGroup}, acts={ctrlActs.Length}。");
                }
            }
            finally
            {
                if (Directory.Exists(tmpDir)) { try { Directory.Delete(tmpDir, true); } catch { } }
            }

            // AT-19: Group comparison aggregation math
            var sample = new List<SavedSessionSummary>
            {
                new SavedSessionSummary { group = "Experimental", regulationPath = "Happy_Maintain", deltaPa = "6", deltaNa = "-2" },
                new SavedSessionSummary { group = "Experimental", regulationPath = "Sad_ToCalm", deltaPa = "2", deltaNa = "-6" },
                new SavedSessionSummary { group = "Control", regulationPath = "Control_FreeRoam", deltaPa = "1", deltaNa = "-1" },
                new SavedSessionSummary { group = "Control", regulationPath = "Control_FreeRoam", deltaPa = "-1", deltaNa = "1" }
            };
            GroupComparisonStats stats = StudyDataRepository.ComputeGroupComparison(sample);
            bool mathOk = stats.expCount == 2 && stats.ctrlCount == 2 &&
                          Mathf.Approximately(stats.expMeanDeltaPa, 4f) &&
                          Mathf.Approximately(stats.expMeanDeltaNa, -4f) &&
                          Mathf.Approximately(stats.ctrlMeanDeltaPa, 0f) &&
                          Mathf.Approximately(stats.ctrlMeanDeltaNa, 0f) &&
                          stats.happyMaintainCount == 1 && stats.sadCalmCount == 1;
            if (mathOk)
            {
                pass("AT-19: StudyDataRepository.ComputeGroupComparison 分组均值聚合校验通过（Exp n=2 ΔPA=+4.00/ΔNA=-4.00, Ctrl n=2 ΔPA=0.00/ΔNA=0.00）。");
            }
            else
            {
                fail($"AT-19: 分组聚合异常 exp=({stats.expCount},{stats.expMeanDeltaPa},{stats.expMeanDeltaNa}) ctrl=({stats.ctrlCount},{stats.ctrlMeanDeltaPa},{stats.ctrlMeanDeltaNa})。");
            }
        }

        private static void AuditV4NewUiSimHeiGlyphs(AppConfigRegistry registry, Action<string> pass, Action<string> fail)
        {
            TMP_FontAsset font = registry != null ? registry.chineseFont : null;
            if (font == null)
            {
                fail("AT-20: SimHei SDF 字体缺失。");
                return;
            }
            const string newUiSample = "◆自由探索对照组一键直达实验组平均暂无正式会话完成后自动统计答辩现场与直观对比";
            font.TryAddCharacters(newUiSample, out string missingTry);
            bool hasAll = string.IsNullOrEmpty(missingTry);
            if (!hasAll && font.sourceFontFile != null)
            {
                var stillMissing = new List<char>();
                foreach (char c in missingTry)
                {
                    if (!font.sourceFontFile.HasCharacter(c)) stillMissing.Add(c);
                }
                hasAll = stillMissing.Count == 0;
                missingTry = new string(stillMissing.ToArray());
            }
            if (hasAll)
            {
                pass("AT-20: v4 新增 DemoSetup/Records UI 字符 SimHei 字形全覆盖（0 缺字豆腐块）。");
            }
            else
            {
                fail("AT-20: v4 新增 UI 存在缺字：" + missingTry);
            }
        }

        private static bool IsBrokenShader(Shader shader)
        {
            if (shader == null) return true;
            string n = shader.name ?? "";
            if (n.IndexOf("InternalErrorShader", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (!shader.isSupported) return true;
            return false;
        }

        private static Transform FindChildExact(Transform root, string exactName)
        {
            if (root == null) return null;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (string.Equals(t.name, exactName, StringComparison.Ordinal)) return t;
            }
            return null;
        }

        private static int CountMissingScripts(Scene scene)
        {
            int count = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    count += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                }
            }
            return count;
        }
    }
}
