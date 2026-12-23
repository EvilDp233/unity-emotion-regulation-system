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
    /// Produces thesis-ready verification report in BuildLogs/emoreguni_validation_report.txt.
    /// </summary>
    public static class EmoRegValidationRunner
    {
        private const string ReportPath = "BuildLogs/emoreguni_validation_report.txt";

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
            bool passed = RunChecks(true);
            EditorApplication.Exit(passed ? 0 : 1);
        }

        private static bool RunChecks(bool includeEndToEndSimulation)
        {
            var report = new StringBuilder();
            int failures = 0;

            void Pass(string msg) => report.AppendLine("[PASS] " + msg);
            void Fail(string msg) { failures++; report.AppendLine("[FAIL] " + msg); }

            report.AppendLine("=== EmoRegUnity v2.1 自动化体检与全流程回归验证报告 ===");
            report.AppendLine("Unity 版本：" + Application.unityVersion);
            report.AppendLine("生成时间 (UTC)：" + DateTime.UtcNow.ToString("o"));
            report.AppendLine();

            // 1. Registry & Font & PANAS Config
            report.AppendLine("--- 1. 核心配置、字体与 PANAS 20 题校验 ---");
            var registry = AssetDatabase.LoadAssetAtPath<AppConfigRegistry>("Assets/Resources/EmoReg/AppConfigRegistry.asset");
            if (registry == null)
            {
                Fail("缺少 Assets/Resources/EmoReg/AppConfigRegistry.asset，请先执行 Scaffold Builder。");
            }
            else
            {
                Pass("AppConfigRegistry 加载成功。");

                if (registry.chineseFont != null)
                {
                    string sampleChars = "情绪交互调控虚拟场景系统林间花精灵晨曦花谷暮色湖畔雨雾深林萤火幽谷感兴趣心烦精神活跃心神不宁劲头足内疚恐惧敌意热情自豪易怒警觉害羞受鼓舞紧张意志坚定专注坐立不安有活力害怕";
                    bool hasAll = registry.chineseFont.HasCharacters(sampleChars, out List<char> missing);
                    if (hasAll) Pass($"中文字体 {registry.chineseFont.name} 字形校验通过（覆盖核心 UI 与 PANAS 20 题全字形）。");
                    else Fail($"中文字体缺少 {missing.Count} 个字符。");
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

            // 2. Scenes & Build Settings Health
            report.AppendLine();
            report.AppendLine("--- 2. 5 个标准场景与 BuildSettings 健康检查 ---");
            string[] expectedScenes =
            {
                "Assets/_Project/Scenes/00_Bootstrap_Menu.unity",
                "Assets/_Project/Scenes/01_Happy_DawnValley.unity",
                "Assets/_Project/Scenes/02_Happy_DuskLake.unity",
                "Assets/_Project/Scenes/03_Sad_RainForest.unity",
                "Assets/_Project/Scenes/04_Sad_FireflyGorge.unity"
            };

            if (EditorBuildSettings.scenes.Length == expectedScenes.Length)
            {
                Pass($"EditorBuildSettings 已注册全部 {expectedScenes.Length} 个场景。");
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
                bool isMenu = scenePath.EndsWith("00_Bootstrap_Menu.unity");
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
            }

            // 3. Recognizer, PANAS scoring, anomaly detection, and 3-CSV end-to-end simulation
            if (includeEndToEndSimulation && registry != null && registry.panasConfig != null)
            {
                report.AppendLine();
                report.AppendLine("--- 3. 情绪识别接口、PANAS 计分与三表 CSV 回归验证 ---");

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

                    // Fill distinct non-straight-line answers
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

                // Verify FlowerFairy placeholder builds Wing_L and Wing_R properly
                var fairyHost = new GameObject("TempFairyTest");
                var fairy = fairyHost.AddComponent<FlowerFairyController>();
                fairy.Initialize(registry.artCatalog, Vector3.zero, FairyBehaviorMode.BreathGuidance);
                bool wingsOk = fairy.LeftWing != null && fairy.RightWing != null &&
                               fairy.LeftWing.name == "Wing_L" && fairy.RightWing.name == "Wing_R";
                UnityEngine.Object.DestroyImmediate(fairyHost);
                if (wingsOk) Pass("林间花精灵控制器 Wing_L / Wing_R 骨骼契约与程序回退校验通过。");
                else Fail("林间花精灵 Wing_L / Wing_R 绑定失败。");

                // Restore Menu scene as open scene
                EditorSceneManager.OpenScene("Assets/_Project/Scenes/00_Bootstrap_Menu.unity", OpenSceneMode.Single);
            }

            report.AppendLine();
            report.AppendLine(failures == 0
                ? "=== 最终结论：ALL CHECKS PASSED (0 failures) ==="
                : $"=== 最终结论：FAILED ({failures} failures) ===");

            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            File.WriteAllText(ReportPath, report.ToString(), new UTF8Encoding(true));
            Debug.Log(report.ToString());
            return failures == 0;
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
