using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace EmoReg.EditorTools
{
    /// <summary>
    /// Wave Q2 dedicated Editor Integrator, Sprite/Route Importer & 14-Shot 1920x1080 GPU Capture Builder.
    /// Configures all 19 AnimeSylva PNGs as crisp Uncompressed Single Sprites with tuned 9-slice borders & HiDPI PPU,
    /// updates all 5 RegulationRouteConfig assets to formal=360s / demo=120s, and renders 14 deterministic GPU
    /// screenshots (Q_01..Q_14) to E:\Uni-Emo-Reg_Sys\docs\visual\screenshots\Q\ without modifying 05_OpenWorld_SylvaRealm.unity.
    /// </summary>
    public static class Q2QuestUiCaptureBuilder
    {
        private const string OpenWorldScenePath = "Assets/_Project/Scenes/OpenWorld/05_OpenWorld_SylvaRealm.unity";
        private const string MenuScenePath = "Assets/_Project/Scenes/00_Bootstrap_Menu.unity";
        private const string RegistryPath = "Assets/Resources/EmoReg/AppConfigRegistry.asset";
        private const string RoutesFolder = "Assets/_Project/Config/Routes";
        private const string AnimeSylvaRoot = "Assets/_Project/Resources/EmoReg/AnimeSylva";
        private const string ShotDirQ = @"E:\Uni-Emo-Reg_Sys\docs\visual\screenshots\Q";
        private const string ShotDirV5 = @"E:\Uni-Emo-Reg_Sys\docs\visual\v5_proof";

        private const float WaterLevel = 12.6f;
        private static readonly Vector2 GreatTreePos = new Vector2(200f, 208f);
        private static readonly Color PeriwinkleHazeColor = new Color(0.706f, 0.808f, 0.941f, 1f);

        private struct SpriteImportSpec
        {
            public Vector4 Border;
            public float PixelsPerUnit;
        }

        private static readonly Dictionary<string, SpriteImportSpec> SlicedFrameSpecs =
            new Dictionary<string, SpriteImportSpec>(StringComparer.OrdinalIgnoreCase)
            {
                { "Frame_ParchmentCard.png", new SpriteImportSpec { Border = new Vector4(72f, 72f, 72f, 72f), PixelsPerUnit = 160f } },
                { "Frame_EmeraldGlass.png", new SpriteImportSpec { Border = new Vector4(40f, 40f, 40f, 40f), PixelsPerUnit = 180f } },
                { "Frame_InteractPill.png", new SpriteImportSpec { Border = new Vector4(64f, 24f, 64f, 24f), PixelsPerUnit = 200f } },
                { "Frame_DialogueBox.png", new SpriteImportSpec { Border = new Vector4(72f, 56f, 72f, 56f), PixelsPerUnit = 160f } }
            };

        [MenuItem("EmoReg/Q2/1. 配置 AnimeSylva 贴图与路线时长")]
        public static void ImportAndConfigureMenu()
        {
            ConfigureAnimeSylvaSprites();
            UpdateRouteConfigDurations();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        [MenuItem("EmoReg/Q2/2. 拍摄 Q1-Q2 全部 14 张 1080p 验收截图")]
        public static void ConfigureAndCaptureAll14Menu()
        {
            ConfigureAnimeSylvaSprites();
            UpdateRouteConfigDurations();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            CaptureAll14Screenshots();
        }

        [MenuItem("EmoReg/Q2/3. 拍摄 v5.0 全部 1080p 验证截图 (V5_01..V5_06)")]
        public static void CaptureV5ProofMenu()
        {
            ConfigureAnimeSylvaSprites();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            CaptureV5ProofScreenshots();
        }

        public static void CaptureV5ProofBatch()
        {
            try
            {
                ConfigureAnimeSylvaSprites();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                CaptureV5ProofScreenshots();
                Debug.Log("[Q2/V5] CaptureV5ProofBatch completed successfully.");
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError("[Q2/V5] CaptureV5ProofBatch FAILED: " + ex);
                EditorApplication.Exit(1);
            }
        }

        public static void ImportAndConfigureBatch()
        {
            try
            {
                ConfigureAnimeSylvaSprites();
                UpdateRouteConfigDurations();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("[Q2] ImportAndConfigureBatch completed successfully.");
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError("[Q2] ImportAndConfigureBatch FAILED: " + ex);
                EditorApplication.Exit(1);
            }
        }

        public static void ConfigureAndCaptureAll14Batch()
        {
            try
            {
                ConfigureAnimeSylvaSprites();
                UpdateRouteConfigDurations();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                CaptureAll14Screenshots();
                Debug.Log("[Q2] ConfigureAndCaptureAll14Batch completed successfully.");
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError("[Q2] ConfigureAndCaptureAll14Batch FAILED: " + ex);
                EditorApplication.Exit(1);
            }
        }

        // =========================================================================
        // 1. Sprite Import & 9-Slice Border Configuration (All 19 AnimeSylva PNGs)
        // =========================================================================

        public static int ConfigureAnimeSylvaSprites()
        {
            string fullRoot = Path.GetFullPath(AnimeSylvaRoot);
            if (!Directory.Exists(fullRoot))
            {
                throw new DirectoryNotFoundException("AnimeSylva folder missing: " + fullRoot);
            }

            string[] pngFiles = Directory.GetFiles(fullRoot, "*.png", SearchOption.AllDirectories);
            int reimported = 0;

            foreach (string fullPath in pngFiles)
            {
                string rel = fullPath.Substring(fullRoot.Length).TrimStart('\\', '/').Replace('\\', '/');
                string assetPath = AnimeSylvaRoot + "/" + rel;
                string fileName = Path.GetFileName(fullPath);

                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.Default);
                if (AssetImporter.GetAtPath(assetPath) is TextureImporter ti)
                {
                    Vector4 targetBorder = Vector4.zero;
                    float targetPpu = 100f;
                    if (SlicedFrameSpecs.TryGetValue(fileName, out SpriteImportSpec spec))
                    {
                        targetBorder = spec.Border;
                        targetPpu = spec.PixelsPerUnit;
                    }

                    bool changed = false;
                    if (ti.textureType != TextureImporterType.Sprite) { ti.textureType = TextureImporterType.Sprite; changed = true; }
                    if (ti.spriteImportMode != SpriteImportMode.Single) { ti.spriteImportMode = SpriteImportMode.Single; changed = true; }
                    if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; changed = true; }
                    if (!ti.sRGBTexture) { ti.sRGBTexture = true; changed = true; }
                    if (ti.mipmapEnabled) { ti.mipmapEnabled = false; changed = true; }
                    if (ti.filterMode != FilterMode.Bilinear) { ti.filterMode = FilterMode.Bilinear; changed = true; }
                    if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; changed = true; }
                    if (ti.textureCompression != TextureImporterCompression.Uncompressed) { ti.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }
                    if (ti.npotScale != TextureImporterNPOTScale.None) { ti.npotScale = TextureImporterNPOTScale.None; changed = true; }
                    if (ti.maxTextureSize < 2048) { ti.maxTextureSize = 2048; changed = true; }
                    if ((ti.spriteBorder - targetBorder).sqrMagnitude > 0.01f) { ti.spriteBorder = targetBorder; changed = true; }
                    if (Mathf.Abs(ti.spritePixelsPerUnit - targetPpu) > 0.01f) { ti.spritePixelsPerUnit = targetPpu; changed = true; }

                    var settings = new TextureImporterSettings();
                    ti.ReadTextureSettings(settings);
                    if (settings.spriteMeshType != SpriteMeshType.FullRect)
                    {
                        settings.spriteMeshType = SpriteMeshType.FullRect;
                        ti.SetTextureSettings(settings);
                        changed = true;
                    }

                    if (changed)
                    {
                        ti.SaveAndReimport();
                        reimported++;
                    }
                }
            }

            Debug.Log($"[Q2] Configured {pngFiles.Length} AnimeSylva PNG sprites (reimported={reimported}, Uncompressed Single Sprite + tuned 9-slice borders/PPU).");
            return pngFiles.Length;
        }

        // =========================================================================
        // 2. RouteConfig Duration Update (formal=360s, demo=120s for all 5 routes)
        // =========================================================================

        public static int UpdateRouteConfigDurations()
        {
            int updated = 0;
            string[] guids = AssetDatabase.FindAssets("t:RegulationRouteConfig", new[] { RoutesFolder });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var route = AssetDatabase.LoadAssetAtPath<RegulationRouteConfig>(path);
                if (route == null) continue;

                bool changed = false;
                if (Mathf.Abs(route.formalDurationSeconds - 360f) > 0.01f)
                {
                    route.formalDurationSeconds = 360f;
                    changed = true;
                }
                if (Mathf.Abs(route.demoDurationSeconds - 120f) > 0.01f)
                {
                    route.demoDurationSeconds = 120f;
                    changed = true;
                }

                if (changed)
                {
                    EditorUtility.SetDirty(route);
                    updated++;
                }
            }

            if (updated > 0)
            {
                AssetDatabase.SaveAssets();
            }

            Debug.Log($"[Q2] Audited {guids.Length} RouteConfig assets (updated={updated}, formal=360s, demo=120s).");
            return guids.Length;
        }

        // =========================================================================
        // 3. Deterministic 14-Shot 1920x1080 GPU Capture Pipeline (Q_01 .. Q_14)
        // =========================================================================

        private static void CaptureAll14Screenshots()
        {
            Directory.CreateDirectory(ShotDirQ);

            // CRITICAL Unity 6 rule: Open target scene FIRST before loading ScriptableObjects/Materials!
            Scene openWorld = EditorSceneManager.OpenScene(OpenWorldScenePath, OpenSceneMode.Single);
            if (!openWorld.IsValid())
            {
                throw new Exception("Failed to open scene: " + OpenWorldScenePath);
            }

            Terrain terrain = Object.FindFirstObjectByType<Terrain>()
                ?? throw new Exception("Terrain missing in " + OpenWorldScenePath);
            OpenWorldAtmosphereController atmoCtrl = Object.FindFirstObjectByType<OpenWorldAtmosphereController>();
            FoliageInteractionBridge foliageBridge = Object.FindFirstObjectByType<FoliageInteractionBridge>();
            Camera cam = Camera.main ?? Object.FindFirstObjectByType<Camera>()
                ?? throw new Exception("Main Camera missing in " + OpenWorldScenePath);
            GameObject hero = GameObject.Find("Hero_Placeholder")
                ?? throw new Exception("Hero_Placeholder missing in " + OpenWorldScenePath);
            HeroAnimatorDriver heroDriver = hero.GetComponent<HeroAnimatorDriver>()
                ?? hero.GetComponentInChildren<HeroAnimatorDriver>(true);
            FlowerFairyController fairyCtrl = Object.FindFirstObjectByType<FlowerFairyController>();
            EmotionResonanceVfxRig vfxRig = hero.GetComponent<EmotionResonanceVfxRig>()
                ?? Object.FindFirstObjectByType<EmotionResonanceVfxRig>();
            EmotionMagicController magicCtrl = hero.GetComponent<EmotionMagicController>()
                ?? Object.FindFirstObjectByType<EmotionMagicController>();
            if (magicCtrl == null) magicCtrl = hero.AddComponent<EmotionMagicController>();

            var registry = AssetDatabase.LoadAssetAtPath<AppConfigRegistry>(RegistryPath)
                ?? throw new Exception("AppConfigRegistry missing at " + RegistryPath);
            TMP_FontAsset chineseFont = registry.chineseFont;

            // Ensure VFX rig initialized cleanly on hero
            if (vfxRig != null)
            {
                vfxRig.Initialize(hero.transform, heroDriver != null ? heroDriver.StaffTipAnchor : null);
                vfxRig.ApplyShowcasePose(false, 0f, false, false);
            }

            bool prevAsync = ShaderUtil.allowAsyncCompilation;
            float prevNearClip = cam.nearClipPlane;
            ShaderUtil.allowAsyncCompilation = false;
            cam.nearClipPlane = 0.08f;

            try
            {
                // -----------------------------------------------------------------
                // PART A: Q_01 .. Q_05 (AppUiManager full-pipeline AnimeSylva screens)
                // Rendered over sunlit Central Meadow & Great Tree vista behind the translucent emerald veil!
                // -----------------------------------------------------------------
                ApplyDaylightHaze(atmoCtrl, foliageBridge, RegulationPathId.Control_FreeRoam, 0.5f, 6.0f);
                // Tuck hero off-frame so the vista behind parchment cards is pure sunlit Great Tree & meadow
                PositionHero(hero, OnGround(terrain, new Vector2(160f, 160f)), Quaternion.identity);
                if (fairyCtrl != null) fairyCtrl.transform.position = OnGround(terrain, new Vector2(161f, 160f)) + Vector3.up * 1.7f;

                Vector3 menuBackdropCamPos = OnGround(terrain, new Vector2(226f, 164f)) + Vector3.up * 5.2f;
                Vector3 menuBackdropTarget = OnGround(terrain, GreatTreePos) + Vector3.up * 5.8f;
                AimCamera(cam, menuBackdropCamPos, menuBackdropTarget, 52f);

                var uiHost = new GameObject("TempQ2AppUiHost");
                var appUi = uiHost.AddComponent<AppUiManager>();
                try
                {
                    appUi.Initialize(null, chineseFont);
                    appUi.AttachToCameraForCapture(cam, 0.30f);

                    // Q_01: MainHub Anime Entry Screen
                    var hubSession = new SessionContext();
                    hubSession.Reset(RunMode.Demo);
                    appUi.RenderState(AppState.MainHub, hubSession, registry);
                    ShootCurrentCamera(cam, Path.Combine(ShotDirQ, "Q_01_main_hub_anime.png"));

                    // Q_02: Recognition Screen (Fairy_Empathy + Simulated Recognition Result + Gold Glow Ring)
                    var recSession = new SessionContext();
                    recSession.Reset(RunMode.Demo);
                    recSession.participantId = "DEMO_S01";
                    recSession.recognitionMode = RecognitionMode.Simulated;
                    recSession.manualEmotionHint = EmotionCategory.Sad;
                    recSession.recognitionResult = new EmotionRecognitionResult
                    {
                        emotion = EmotionCategory.Sad,
                        confidence = 0.87f,
                        mode = RecognitionMode.Simulated,
                        providerId = "sim_deterministic_v1",
                        diagnosticNote = "模拟情绪识别结果（按匿名编号确定性复现，非真实医学/人脸诊断），将在 PANAS 前测后匹配悲伤舒缓与转向积极路径。"
                    };
                    appUi.RenderState(AppState.Recognition, recSession, registry);
                    ShootCurrentCamera(cam, Path.Combine(ShotDirQ, "Q_02_recognition_fairy.png"));

                    // Q_03: PANAS 4x5 Parchment Page 1 with 1 Missing Item Highlighted in Soft Rose
                    var panasSession = new SessionContext();
                    panasSession.Reset(RunMode.Formal);
                    panasSession.participantId = "P_QA_01";
                    panasSession.preSurvey.answers[0] = 4; // 01. 感兴趣
                    panasSession.preSurvey.answers[1] = 2; // 02. 心烦
                    panasSession.preSurvey.answers[2] = 0; // 03. 精神活跃 -> MISSING (highlighted soft rose!)
                    panasSession.preSurvey.answers[3] = 2; // 04. 心神不宁
                    panasSession.preSurvey.answers[4] = 4; // 05. 劲头足
                    appUi.SetPanasPreviewStateForCapture(
                        0,
                        new[] { 2 },
                        "本页尚有 1 题未作答（已柔红标出），请全部完成后继续。");
                    appUi.RenderState(AppState.PanasPre, panasSession, registry);
                    ShootCurrentCamera(cam, Path.Combine(ShotDirQ, "Q_03_panas_parchment_missing.png"));

                    // Q_04: Route Selection Screen with Biome Seals & 5-7 min Badges
                    var routeSession = new SessionContext();
                    routeSession.Reset(RunMode.Formal);
                    routeSession.studyGroup = StudyGroup.Experimental;
                    routeSession.recognitionResult = new EmotionRecognitionResult
                    {
                        emotion = EmotionCategory.Happy,
                        confidence = 0.91f,
                        mode = RecognitionMode.Simulated,
                        providerId = "sim_deterministic_v1"
                    };
                    appUi.RenderState(AppState.RouteSelection, routeSession, registry);
                    ShootCurrentCamera(cam, Path.Combine(ShotDirQ, "Q_04_route_selection_seals.png"));

                    // Q_05: Result Report Parchment (Demo Mode Clearly Labeled, Sample PA/NA Bars)
                    var resSession = new SessionContext();
                    resSession.Reset(RunMode.Demo);
                    resSession.participantId = "DEMO_01";
                    resSession.studyGroup = StudyGroup.Experimental;
                    resSession.selectedPathId = RegulationPathId.Happy_Maintain;
                    resSession.activeRoute = registry.GetRoute(RegulationPathId.Happy_Maintain);
                    resSession.recognitionResult = new EmotionRecognitionResult
                    {
                        emotion = EmotionCategory.Happy,
                        confidence = 0.92f,
                        mode = RecognitionMode.Preset,
                        providerId = "preset_demo"
                    };
                    registry.panasConfig.EnsureValid();
                    for (int i = 0; i < PanasScaleConfig.ItemCount; i++)
                    {
                        bool isPa = registry.panasConfig.items[i].isPositive;
                        resSession.preSurvey.answers[i] = isPa ? 3 : 2;  // Pre PA=30, NA=20
                        resSession.postSurvey.answers[i] = isPa ? 4 : 1; // Post PA=40 (+10), NA=10 (-10)
                    }
                    // Slight realistic variation so straight-line flag doesn't trigger
                    resSession.preSurvey.answers[0] = 4;
                    resSession.preSurvey.answers[1] = 1;
                    resSession.postSurvey.answers[0] = 5;
                    resSession.postSurvey.answers[1] = 2;
                    resSession.preSurvey.durationSeconds = 36f;
                    resSession.postSurvey.durationSeconds = 31f;
                    resSession.experienceElapsedSeconds = 342.5f;
                    resSession.interactionCount = 14;
                    resSession.tasksCompleted = 4;
                    resSession.tasksTotal = 4;
                    resSession.savedToDisk = false;
                    resSession.saveStatusMessage = "答辩快捷演示模式（Demo）示例报告 · 绝不写入正式实验 CSV 目录。";
                    appUi.RenderState(AppState.Result, resSession, registry);
                    ShootCurrentCamera(cam, Path.Combine(ShotDirQ, "Q_05_result_report_parchment.png"));
                }
                finally
                {
                    appUi.DetachFromCameraToOverlay();
                    Object.DestroyImmediate(uiHost);
                }

                // -----------------------------------------------------------------
                // PART B: Q_06 .. Q_14 (Open World Quest HUD, Wayfinding, MiniGames, Journal & Control Isolation)
                // -----------------------------------------------------------------

                // Q_06: Flagship Dawn Valley Quest HUD + Compass + 3D Diamond + Q Golden Trail + Dialogue + WheelUI (ZERO overlap!)
                CaptureOpenWorldShot(
                    terrain, atmoCtrl, foliageBridge, cam, hero, heroDriver, fairyCtrl, vfxRig, magicCtrl, registry,
                    RegulationPathId.Happy_Maintain, RunMode.Formal, StudyGroup.Experimental, elapsedSec: 112f,
                    outputFile: Path.Combine(ShotDirQ, "Q_06_dawn_quest_hud_wayfinding.png"),
                    setup: (director, hud, wheel, stageRoot) =>
                    {
                        ApplyDaylightHaze(atmoCtrl, foliageBridge, RegulationPathId.Happy_Maintain, 0.35f, 6.0f);
                        Vector3 heroPos = OnGround(terrain, new Vector2(198.2f, 117.5f));
                        Vector3 stonePos = OnGround(terrain, new Vector2(196f, 92f));
                        Quaternion heroRot = Quaternion.LookRotation(FlatDir(heroPos, stonePos));
                        PositionHero(hero, heroPos, heroRot);
                        heroDriver?.SetPreviewPose("Run");
                        foliageBridge?.ApplyPreviewState(heroPos, heroRot * Vector3.forward * 3.5f, Vector3.zero, 0f, 0f);

                        // Flower Fairy glides slightly ahead along the glowing wayfinding path!
                        if (fairyCtrl != null)
                        {
                            Vector3 leadPos = Vector3.Lerp(heroPos, stonePos, 0.18f) + heroRot * Vector3.right * 1.05f + Vector3.up * 2.05f;
                            fairyCtrl.transform.position = leadPos;
                            fairyCtrl.transform.rotation = heroRot;
                        }

                        // Build Act II (actIndex=1 => ●─◎─○─○) with Q wayfinding ribbon active!
                        director.SetShowcaseState(RegulationPathId.Happy_Maintain, actIndex: 1, miniGameActive: false, wayfindingActive: true);

                        // Frame FULL 3D hero + Staff cleanly ABOVE FairyDialoguePanel AND keep 3D Waypoint Diamond cleanly BELOW Top-Center Compass!
                        Vector3 camPos = heroPos - heroRot * Vector3.forward * 5.8f + Vector3.up * 2.28f + heroRot * Vector3.right * 1.05f;
                        float camGy = terrain.SampleHeight(camPos) + terrain.transform.position.y;
                        camPos.y = Mathf.Max(camPos.y, camGy + 1.95f);
                        Vector3 camTarget = heroPos + heroRot * Vector3.forward * 5.0f + Vector3.up * 1.48f;
                        AimCamera(cam, camPos, camTarget, 56f);

                        hud.SetContextualFade(false);
                        hud.SetShowcaseBannerAndHud(
                            bannerRoman: "",
                            bannerTitle: "",
                            bannerSubtitle: "",
                            showMiniGameCard: false,
                            miniGameTitle: "",
                            miniGameInstruction: "",
                            progress01: 0.25f,
                            breathPhase01: -1f,
                            showInteractPill: false);
                        hud.DialoguePanel.SetShowcaseDialogue(
                            FairyMood.Smile,
                            MainQuestCatalog.GetFairySpeakerTitle(RegulationPathId.Happy_Maintain),
                            "沿着金色风痕往南边花坡上走，就能看见暖阳照耀的观景石台啦，我们去把眼前的晨光定格下来吧！");

                        magicCtrl.ApplyShowcaseState((int)EmotionMagicSlot.LuminaDraw, domeActive: false, wingsActive: false);
                        wheel.SetShowcaseHighlight((int)EmotionMagicSlot.LuminaDraw, false);
                        wheel.SetVisible(true);
                    });

                // Q_07: Dawn Valley Act II Chapter Banner + Fairy_Celebrate Dialogue + 3D Hero
                CaptureOpenWorldShot(
                    terrain, atmoCtrl, foliageBridge, cam, hero, heroDriver, fairyCtrl, vfxRig, magicCtrl, registry,
                    RegulationPathId.Happy_Maintain, RunMode.Formal, StudyGroup.Experimental, elapsedSec: 94f,
                    outputFile: Path.Combine(ShotDirQ, "Q_07_chapter_banner_dialogue.png"),
                    setup: (director, hud, wheel, stageRoot) =>
                    {
                        ApplyDaylightHaze(atmoCtrl, foliageBridge, RegulationPathId.Happy_Maintain, 0.48f, 6.0f);
                        // Place hero cleanly on the open Dawn Valley flower trail facing sunlit Great Tree (zero tall-grass camera clip!)
                        Vector3 heroPos = OnGround(terrain, new Vector2(198.2f, 114.5f));
                        Vector3 lookAtTree = OnGround(terrain, GreatTreePos);
                        Quaternion heroRot = Quaternion.LookRotation(FlatDir(heroPos, lookAtTree));
                        PositionHero(hero, heroPos, heroRot);
                        heroDriver?.SetPreviewPose("Cast");
                        foliageBridge?.ApplyPreviewState(heroPos, Vector3.zero, Vector3.zero, 0f, 0f);

                        if (fairyCtrl != null)
                        {
                            fairyCtrl.transform.position = heroPos + heroRot * new Vector3(1.15f, 1.80f, 0.85f);
                            fairyCtrl.transform.rotation = Quaternion.LookRotation((heroPos + Vector3.up * 1.35f) - fairyCtrl.transform.position);
                        }

                        director.SetShowcaseState(RegulationPathId.Happy_Maintain, actIndex: 1, miniGameActive: false, wayfindingActive: false);

                        Vector3 camPos = heroPos - heroRot * Vector3.forward * 5.2f + Vector3.up * 2.75f + heroRot * Vector3.right * 0.45f;
                        // Ensure camera sits high above local ground so zero grass enters lens!
                        float camGroundY = terrain.SampleHeight(camPos) + terrain.transform.position.y;
                        camPos.y = Mathf.Max(camPos.y, camGroundY + 2.55f);
                        Vector3 camTarget = heroPos + heroRot * Vector3.forward * 5.5f + Vector3.up * 1.65f;
                        AimCamera(cam, camPos, camTarget, 53f);

                        hud.SetContextualFade(false);
                        hud.SetShowcaseBannerAndHud(
                            bannerRoman: "II",
                            bannerTitle: "坡地远眺 · 定格美好",
                            bannerSubtitle: "注意分配 · 积极品尝（Savoring）",
                            showMiniGameCard: false,
                            miniGameTitle: "",
                            miniGameInstruction: "",
                            progress01: 0.25f,
                            breathPhase01: -1f,
                            showInteractPill: false);
                        hud.DialoguePanel.SetShowcaseDialogue(
                            FairyMood.Celebrate,
                            MainQuestCatalog.GetFairySpeakerTitle(RegulationPathId.Happy_Maintain),
                            "五枚晨光光种都在指尖发亮了！前方的观景石台可以望见整片花谷和大树，把这一刻的小确幸存进眼底吧。");

                        magicCtrl.ApplyShowcaseState((int)EmotionMagicSlot.LuminaDraw, domeActive: false, wingsActive: false);
                        wheel.SetShowcaseHighlight((int)EmotionMagicSlot.LuminaDraw, false);
                        wheel.SetVisible(true);
                    });

                // Q_08: Savoring Viewpoint Mini-Game (Scenic Overlook + 3 Focus Glow Rings + Progress Card + Contextual HUD Fade)
                CaptureOpenWorldShot(
                    terrain, atmoCtrl, foliageBridge, cam, hero, heroDriver, fairyCtrl, vfxRig, magicCtrl, registry,
                    RegulationPathId.Happy_Maintain, RunMode.Formal, StudyGroup.Experimental, elapsedSec: 138f,
                    outputFile: Path.Combine(ShotDirQ, "Q_08_minigame_savoring_viewpoint.png"),
                    setup: (director, hud, wheel, stageRoot) =>
                    {
                        ApplyDaylightHaze(atmoCtrl, foliageBridge, RegulationPathId.Happy_Maintain, 0.58f, 6.0f);
                        director.SetShowcaseState(RegulationPathId.Happy_Maintain, actIndex: 1, miniGameActive: true, wayfindingActive: false);

                        Vector3 stonePos = director.CurrentTargetWorldPos;
                        Vector3 vistaForward = FlatDir(stonePos, OnGround(terrain, GreatTreePos));
                        Vector3 vistaRight = Vector3.Cross(Vector3.up, vistaForward).normalized;

                        // Frame hero clearly on the left scenic ridge above DialoguePanel gazing at all 3 glowing savoring rings & Great Tree!
                        Vector3 heroStandXZ = stonePos - vistaRight * 2.4f + vistaForward * 4.2f;
                        Vector3 heroPos = OnGround(terrain, new Vector2(heroStandXZ.x, heroStandXZ.z));
                        PositionHero(hero, heroPos, Quaternion.LookRotation(vistaForward));
                        heroDriver?.SetPreviewPose("Idle");
                        foliageBridge?.ApplyPreviewState(heroPos, Vector3.zero, Vector3.zero, 0f, 0f);
                        if (fairyCtrl != null)
                        {
                            fairyCtrl.transform.position = heroPos + vistaRight * 1.45f + Vector3.up * 1.90f;
                            fairyCtrl.transform.rotation = Quaternion.LookRotation(vistaForward);
                        }

                        // Elevated panoramic sweep showing hero, all 3 luminous focus rings & Great Tree cleanly (MiniGameCard now upper-right!)
                        Vector3 camPos = stonePos - vistaForward * 4.6f + Vector3.up * 4.15f;
                        float camGy = terrain.SampleHeight(camPos) + terrain.transform.position.y;
                        camPos.y = Mathf.Max(camPos.y, camGy + 3.0f);
                        Vector3 camTarget = stonePos + vistaForward * 14.5f + Vector3.up * 0.95f;
                        AimCamera(cam, camPos, camTarget, 58f);
                        OrientBillboardRingsToCamera(cam, "FocusRing");

                        hud.SetContextualFade(true); // Softly fade non-essential tracker/compass during focused savoring!
                        hud.SetShowcaseBannerAndHud(
                            bannerRoman: "",
                            bannerTitle: "",
                            bannerSubtitle: "",
                            showMiniGameCard: true,
                            miniGameTitle: "美好定格 · 坡地远眺",
                            miniGameInstruction: "轻点发光光圈或按 [E] 定格美好（1/3：阳光叶梢 / 盛开野花 / 远处大树）",
                            progress01: 0.34f,
                            breathPhase01: -1f,
                            showInteractPill: false);
                        hud.DialoguePanel.SetShowcaseDialogue(
                            FairyMood.Celebrate,
                            MainQuestCatalog.GetFairySpeakerTitle(RegulationPathId.Happy_Maintain),
                            "定格住「阳光叶梢」这一瞬暖光啦（1/3），再细细留意盛开的野花与远处的大树吧。");

                        wheel.SetVisible(false); // Contextual fade hides wheel during blocking scenic savoring
                    });

                // Q_09: Dusk Lake Sunset Act II Lake Lantern Release + Floating Wish Lanterns + Fairy_Calm + [E] Pill
                CaptureOpenWorldShot(
                    terrain, atmoCtrl, foliageBridge, cam, hero, heroDriver, fairyCtrl, vfxRig, magicCtrl, registry,
                    RegulationPathId.Happy_CalmDown, RunMode.Formal, StudyGroup.Experimental, elapsedSec: 164f,
                    outputFile: Path.Combine(ShotDirQ, "Q_09_minigame_lake_lanterns.png"),
                    setup: (director, hud, wheel, stageRoot) =>
                    {
                        atmoCtrl?.ApplyPreviewImmediate(RegulationPathId.Happy_CalmDown, 0.24f, 6.0f);
                        foliageBridge?.SetAerialHaze(new Color(0.86f, 0.65f, 0.68f, 1f), 0.40f, 75f, 340f);

                        float deckY = RegulationStageController.SampleOpenWorldGroundHeight(terrain, new Vector2(120.2f, 200.2f), true);
                        Vector3 heroPos = new Vector3(120.2f, deckY, 200.2f);
                        Quaternion heroRot = Quaternion.LookRotation(FlatDir(heroPos, new Vector3(114f, deckY, 204.5f)));
                        PositionHero(hero, heroPos, heroRot);
                        heroDriver?.SetPreviewPose("Idle");
                        if (fairyCtrl != null)
                        {
                            fairyCtrl.transform.position = heroPos + new Vector3(-0.7f, 1.80f, -1.0f);
                            fairyCtrl.transform.rotation = heroRot;
                        }

                        director.SetShowcaseState(RegulationPathId.Happy_CalmDown, actIndex: 1, miniGameActive: true, wayfindingActive: false);

                        Vector3 camPos = new Vector3(132.2f, deckY + 3.05f, 195.2f);
                        Vector3 camTarget = new Vector3(115.5f, WaterLevel + 0.85f, 202.2f);
                        AimCamera(cam, camPos, camTarget, 54f);

                        hud.SetContextualFade(false);
                        hud.SetShowcaseBannerAndHud(
                            bannerRoman: "",
                            bannerTitle: "",
                            bannerSubtitle: "",
                            showMiniGameCard: true,
                            miniGameTitle: "湖面浮灯 · 轻放祈愿灯",
                            miniGameInstruction: "沿着暮色湖畔木栈道轻推莲花水灯入湖，看暖光随波漂远（2/3）",
                            progress01: 0.67f,
                            breathPhase01: -1f,
                            showInteractPill: true,
                            interactPillText: "[ E ]  轻放祈愿灯");
                        hud.DialoguePanel.SetShowcaseDialogue(
                            FairyMood.Calm,
                            MainQuestCatalog.GetFairySpeakerTitle(RegulationPathId.Happy_CalmDown),
                            "第 2 盏莲花水灯已顺着涟漪飘远，晚霞也柔和下来了。让飞快跳动的念头随水灯缓缓漂远吧。");

                        magicCtrl.ApplyShowcaseState((int)EmotionMagicSlot.BreathSanctuary, domeActive: false, wingsActive: false);
                        wheel.SetShowcaseHighlight((int)EmotionMagicSlot.BreathSanctuary, false);
                        wheel.SetVisible(true);
                    });

                // Q_10: Flagship H2 Dusk Lake Pier Act III Paced Breath Sync (Hex Cyan Dome + Frame_BreathArc + Fairy_Calm + 4-2-4)
                CaptureOpenWorldShot(
                    terrain, atmoCtrl, foliageBridge, cam, hero, heroDriver, fairyCtrl, vfxRig, magicCtrl, registry,
                    RegulationPathId.Happy_CalmDown, RunMode.Formal, StudyGroup.Experimental, elapsedSec: 226f,
                    outputFile: Path.Combine(ShotDirQ, "Q_10_minigame_breath_sync_dome.png"),
                    setup: (director, hud, wheel, stageRoot) =>
                    {
                        atmoCtrl?.ApplyPreviewImmediate(RegulationPathId.Happy_CalmDown, 0.72f, 6.0f);
                        foliageBridge?.SetAerialHaze(new Color(0.46f, 0.54f, 0.74f, 1f), 0.42f, 70f, 320f);

                        float deckY = WaterLevel + 0.72f;
                        Vector3 heroPos = new Vector3(117.0f, deckY, 200.0f);
                        Quaternion heroRot = Quaternion.Euler(0f, -90f, 0f);
                        PositionHero(hero, heroPos, heroRot);
                        heroDriver?.SetPreviewPose("Cast");

                        if (fairyCtrl != null)
                        {
                            fairyCtrl.transform.position = new Vector3(114.8f, deckY + 1.88f, 200.0f);
                            fairyCtrl.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                        }

                        director.SetShowcaseState(RegulationPathId.Happy_CalmDown, actIndex: 2, miniGameActive: true, wayfindingActive: false);
                        vfxRig?.ApplyShowcasePose(domeOn: true, breathPhase01: 0.72f, wingsOn: false, zephyrRingOn: false);

                        // Frame hero + cyan hexagonal dome + 3D fairy in center viewport (MiniGameCard now cleanly upper-right!)
                        Vector3 camPos = new Vector3(124.4f, deckY + 2.65f, 195.8f);
                        Vector3 camTarget = new Vector3(115.6f, deckY + 1.25f, 200.2f);
                        AimCamera(cam, camPos, camTarget, 53f);

                        hud.SetContextualFade(true); // Focused breathing softly fades non-essential HUD!
                        hud.SetShowcaseBannerAndHud(
                            bannerRoman: "",
                            bannerTitle: "",
                            bannerSubtitle: "",
                            showMiniGameCard: true,
                            miniGameTitle: "栈道息语 · 节律呼吸共鸣",
                            miniGameInstruction: "4-2-4 节律呼吸 · 第 2/4 轮（Space/左键可跟随吸气）",
                            progress01: 0.42f,
                            breathPhase01: 0.72f,
                            showInteractPill: false);
                        hud.DialoguePanel.SetShowcaseDialogue(
                            FairyMood.Calm,
                            MainQuestCatalog.GetFairySpeakerTitle(RegulationPathId.Happy_CalmDown),
                            "跟着青蓝呼吸光罩与我的双翼节奏：4 秒缓缓吸气舒展、2 秒轻停安稳、4 秒柔和呼气沉静。");

                        wheel.SetVisible(false);
                    });

                // Q_11: Rain Forest Mossy Shrine Act III Sensory Grounding (3 Luminous Sensory Nodes + Golden Sunbeams + Fairy_Calm)
                CaptureOpenWorldShot(
                    terrain, atmoCtrl, foliageBridge, cam, hero, heroDriver, fairyCtrl, vfxRig, magicCtrl, registry,
                    RegulationPathId.Sad_ToCalm, RunMode.Formal, StudyGroup.Experimental, elapsedSec: 215f,
                    outputFile: Path.Combine(ShotDirQ, "Q_11_minigame_sensory_grounding.png"),
                    setup: (director, hud, wheel, stageRoot) =>
                    {
                        atmoCtrl?.ApplyPreviewImmediate(RegulationPathId.Sad_ToCalm, 0.90f, 5.0f);
                        foliageBridge?.SetAerialHaze(new Color(0.74f, 0.86f, 0.90f, 1f), 0.48f, 55f, 260f);

                        Vector3 shrinePos = OnGround(terrain, new Vector2(198f, 318f));
                        Vector3 heroPos = OnGround(terrain, new Vector2(197.4f, 317.2f));
                        Quaternion heroRot = Quaternion.Euler(0f, 6f, 0f);
                        PositionHero(hero, heroPos, heroRot);
                        heroDriver?.SetPreviewPose("Idle");
                        foliageBridge?.ApplyPreviewState(heroPos, Vector3.zero, Vector3.zero, 0f, 0f);

                        if (fairyCtrl != null)
                        {
                            fairyCtrl.transform.position = heroPos + new Vector3(1.15f, 1.85f, 0.75f);
                            fairyCtrl.transform.rotation = heroRot;
                        }

                        director.SetShowcaseState(RegulationPathId.Sad_ToCalm, actIndex: 2, miniGameActive: true, wayfindingActive: false);

                        // Clear of foreground boulders: frame FULL hero + fairy + 3 unobstructed sensory nodes & golden sunbeams!
                        Vector3 camPos = OnGround(terrain, new Vector2(196.4f, 312.6f)) + Vector3.up * 2.95f;
                        Vector3 camTarget = shrinePos + new Vector3(0.4f, 1.35f, 2.8f);
                        AimCamera(cam, camPos, camTarget, 58f);
                        OrientBillboardRingsToCamera(cam, "SensoryRing");

                        hud.SetContextualFade(true);
                        hud.SetShowcaseBannerAndHud(
                            bannerRoman: "",
                            bannerTitle: "",
                            bannerSubtitle: "",
                            showMiniGameCard: true,
                            miniGameTitle: "苔藓石阵 · 此刻感官着陆",
                            miniGameInstruction: "听雨声渐止 · 看光束落叶 · 感脚下青苔（已着陆 1/3 · 轻点或按 E 确认）",
                            progress01: 0.34f,
                            breathPhase01: -1f,
                            showInteractPill: false);
                        hud.DialoguePanel.SetShowcaseDialogue(
                            FairyMood.Calm,
                            MainQuestCatalog.GetFairySpeakerTitle(RegulationPathId.Sad_ToCalm),
                            "听松针上的雨声渐止，看暖金光束穿过落叶，再感受脚下踏实的青苔——思绪已稳稳回到此时此地。");

                        wheel.SetVisible(false);
                    });

                // Q_12: Firefly Gorge Starlit Act II Echo Sequence (3 Illuminated Echo Pillars + Glowing Chimes/Trail + Fairy_Celebrate + Starry Sky)
                CaptureOpenWorldShot(
                    terrain, atmoCtrl, foliageBridge, cam, hero, heroDriver, fairyCtrl, vfxRig, magicCtrl, registry,
                    RegulationPathId.Sad_ToPositive, RunMode.Formal, StudyGroup.Experimental, elapsedSec: 172f,
                    outputFile: Path.Combine(ShotDirQ, "Q_12_minigame_echo_sequence.png"),
                    setup: (director, hud, wheel, stageRoot) =>
                    {
                        atmoCtrl?.ApplyPreviewImmediate(RegulationPathId.Sad_ToPositive, 0.22f, 7.0f);
                        foliageBridge?.SetAerialHaze(new Color(0.46f, 0.44f, 0.66f, 1f), 0.38f, 65f, 320f);

                        Vector3 heroPos = OnGround(terrain, new Vector2(298.5f, 205.0f));
                        Vector3 nextPillarPos = OnGround(terrain, new Vector2(312f, 202.0f));
                        Quaternion heroRot = Quaternion.LookRotation(FlatDir(heroPos, nextPillarPos));
                        PositionHero(hero, heroPos, heroRot);
                        heroDriver?.SetPreviewPose("Cast");
                        foliageBridge?.ApplyPreviewState(heroPos, Vector3.zero, Vector3.zero, 0f, 0f);

                        if (fairyCtrl != null)
                        {
                            fairyCtrl.transform.position = heroPos + heroRot * new Vector3(1.35f, 1.90f, 1.25f);
                            fairyCtrl.transform.rotation = heroRot;
                        }

                        director.SetShowcaseState(RegulationPathId.Sad_ToPositive, actIndex: 1, miniGameActive: true, wayfindingActive: true);

                        // Arc a luminous Lumina Draw chime ribbon from staff crystal toward Pillar 2!
                        Vector3 staffTip = heroDriver != null && heroDriver.StaffTipAnchor != null
                            ? heroDriver.StaffTipAnchor.position
                            : heroPos + Vector3.up * 1.55f + heroRot * Vector3.right * 0.35f;
                        vfxRig?.PlayLuminaDraw(staffTip, nextPillarPos + Vector3.up * 2.4f);

                        // Elevated canyon overlook keeping hero + staff ribbon + all 3 echo pillars cleanly ABOVE the UI cards!
                        Vector3 camPos = OnGround(terrain, new Vector2(292.0f, 208.2f)) + Vector3.up * 3.75f;
                        Vector3 camTarget = OnGround(terrain, new Vector2(310.0f, 203.8f)) + Vector3.up * 1.55f;
                        AimCamera(cam, camPos, camTarget, 58f);

                        hud.SetContextualFade(false);
                        hud.SetShowcaseBannerAndHud(
                            bannerRoman: "",
                            bannerTitle: "",
                            bannerSubtitle: "",
                            showMiniGameCard: true,
                            miniGameTitle: "回声灯序 · 唤醒幽谷微光",
                            miniGameInstruction: "按柔和音阶顺序唤醒三座回声灯柱（1/3 · 可按 E 或 1 微光牵引 · 零惩罚）",
                            progress01: 0.34f,
                            breathPhase01: -1f,
                            showInteractPill: true,
                            interactPillText: "[ E ] 或 [ 1 微光 ]  唤醒第 2 座回声灯柱");
                        hud.DialoguePanel.SetShowcaseDialogue(
                            FairyMood.Celebrate,
                            MainQuestCatalog.GetFairySpeakerTitle(RegulationPathId.Sad_ToPositive),
                            "听见山谷清澈的回声了吗？第 1 座回声灯柱已亮起玫瑰金暖光，继续点亮下一座吧！");

                        magicCtrl.ApplyShowcaseState((int)EmotionMagicSlot.LuminaDraw, domeActive: false, wingsActive: false);
                        wheel.SetShowcaseHighlight((int)EmotionMagicSlot.LuminaDraw, false);
                        wheel.SetVisible(true);
                    });

                // Q_13: Tab Journey Journal Parchment Modal over Sunlit Dawn Valley
                CaptureOpenWorldShot(
                    terrain, atmoCtrl, foliageBridge, cam, hero, heroDriver, fairyCtrl, vfxRig, magicCtrl, registry,
                    RegulationPathId.Happy_Maintain, RunMode.Formal, StudyGroup.Experimental, elapsedSec: 156f,
                    outputFile: Path.Combine(ShotDirQ, "Q_13_journey_journal_modal.png"),
                    setup: (director, hud, wheel, stageRoot) =>
                    {
                        ApplyDaylightHaze(atmoCtrl, foliageBridge, RegulationPathId.Happy_Maintain, 0.60f, 6.0f);
                        Vector3 heroPos = OnGround(terrain, new Vector2(198f, 118f));
                        PositionHero(hero, heroPos, Quaternion.Euler(0f, 180f, 0f));
                        heroDriver?.SetPreviewPose("Idle");

                        director.SetShowcaseState(RegulationPathId.Happy_Maintain, actIndex: 1, miniGameActive: false, wayfindingActive: false);

                        Vector3 camPos = OnGround(terrain, new Vector2(184f, 134f)) + Vector3.up * 2.4f;
                        Vector3 camTarget = OnGround(terrain, new Vector2(196f, 102f)) + Vector3.up * 2.2f;
                        AimCamera(cam, camPos, camTarget, 52f);

                        hud.DialoguePanel.HideImmediate();
                        hud.SetJournalOpen(true);
                        wheel.SetVisible(false);
                    });

                // Q_14: Control_FreeRoam Experimental Isolation in Central Meadow (ZERO quest/compass/diamond/trail/minigames!)
                CaptureOpenWorldShot(
                    terrain, atmoCtrl, foliageBridge, cam, hero, heroDriver, fairyCtrl, vfxRig, magicCtrl, registry,
                    RegulationPathId.Control_FreeRoam, RunMode.Formal, StudyGroup.Control, elapsedSec: 128f,
                    outputFile: Path.Combine(ShotDirQ, "Q_14_control_freeroam_isolation.png"),
                    setup: (director, hud, wheel, stageRoot) =>
                    {
                        ApplyDaylightHaze(atmoCtrl, foliageBridge, RegulationPathId.Control_FreeRoam, 0.5f, 6.0f);
                        // Open sunlit Central Meadow clearing (clear of any pine trees behind lens!) facing monumental Great Tree!
                        Vector3 heroPos = OnGround(terrain, new Vector2(214f, 174f));
                        Vector3 greatTree = OnGround(terrain, GreatTreePos);
                        Quaternion heroRot = Quaternion.LookRotation(FlatDir(heroPos, greatTree));
                        PositionHero(hero, heroPos, heroRot);
                        heroDriver?.SetPreviewPose("Idle");
                        foliageBridge?.ApplyPreviewState(heroPos, Vector3.zero, Vector3.zero, 0f, 0f);

                        if (fairyCtrl != null)
                        {
                            fairyCtrl.transform.position = heroPos + heroRot * new Vector3(1.15f, 1.72f, 0.55f);
                            fairyCtrl.transform.rotation = heroRot;
                        }

                        director.SetShowcaseState(RegulationPathId.Control_FreeRoam, actIndex: 0, miniGameActive: false, wayfindingActive: false);

                        Vector3 camPos = heroPos - heroRot * Vector3.forward * 5.6f + Vector3.up * 2.65f + heroRot * Vector3.right * 0.65f;
                        float camGy = terrain.SampleHeight(camPos) + terrain.transform.position.y;
                        camPos.y = Mathf.Max(camPos.y, camGy + 2.4f);
                        Vector3 camTarget = Vector3.Lerp(heroPos + Vector3.up * 1.4f, greatTree + Vector3.up * 4.5f, 0.62f);
                        AimCamera(cam, camPos, camTarget, 52f);

                        hud.ForceRefreshNow();
                        wheel.SetVisible(false); // Pure natural free-roam isolation!
                    });
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = prevAsync;
                cam.nearClipPlane = prevNearClip;
                if (vfxRig != null) vfxRig.ApplyShowcasePose(false, 0f, false, false);
                HideActiveLuminaArcs();
                if (foliageBridge != null) foliageBridge.ClearPreviewState();

                // Close without saving test modifications to 05_OpenWorld_SylvaRealm.unity
                EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Single);
            }
        }

        // =========================================================================
        // 3B. Deterministic v5.0 1920x1080 Proof Captures (V5_01 .. V5_06 + V5_06b/c)
        // =========================================================================

        private static void CaptureV5ProofScreenshots()
        {
            Directory.CreateDirectory(ShotDirV5);

            // CRITICAL Unity 6 rule: Open target scene FIRST before loading ScriptableObjects/Materials!
            Scene openWorld = EditorSceneManager.OpenScene(OpenWorldScenePath, OpenSceneMode.Single);
            if (!openWorld.IsValid())
            {
                throw new Exception("Failed to open scene: " + OpenWorldScenePath);
            }

            Terrain terrain = Object.FindFirstObjectByType<Terrain>()
                ?? throw new Exception("Terrain missing in " + OpenWorldScenePath);
            OpenWorldAtmosphereController atmoCtrl = Object.FindFirstObjectByType<OpenWorldAtmosphereController>();
            FoliageInteractionBridge foliageBridge = Object.FindFirstObjectByType<FoliageInteractionBridge>();
            Camera cam = Camera.main ?? Object.FindFirstObjectByType<Camera>()
                ?? throw new Exception("Main Camera missing in " + OpenWorldScenePath);
            GameObject hero = GameObject.Find("Hero_Placeholder")
                ?? throw new Exception("Hero_Placeholder missing in " + OpenWorldScenePath);
            HeroAnimatorDriver heroDriver = hero.GetComponent<HeroAnimatorDriver>()
                ?? hero.GetComponentInChildren<HeroAnimatorDriver>(true);
            ThirdPersonMotor heroMotor = hero.GetComponent<ThirdPersonMotor>();
            SecondarySpringSway heroSway = hero.GetComponent<SecondarySpringSway>()
                ?? hero.GetComponentInChildren<SecondarySpringSway>(true);
            FlowerFairyController fairyCtrl = Object.FindFirstObjectByType<FlowerFairyController>();
            EmotionResonanceVfxRig vfxRig = hero.GetComponent<EmotionResonanceVfxRig>()
                ?? Object.FindFirstObjectByType<EmotionResonanceVfxRig>();

            var registry = AssetDatabase.LoadAssetAtPath<AppConfigRegistry>(RegistryPath)
                ?? throw new Exception("AppConfigRegistry missing at " + RegistryPath);
            TMP_FontAsset chineseFont = registry.chineseFont;

            if (vfxRig != null)
            {
                vfxRig.Initialize(hero.transform, heroDriver != null ? heroDriver.StaffTipAnchor : null);
                vfxRig.ApplyShowcasePose(false, 0f, false, false);
            }

            bool prevAsync = ShaderUtil.allowAsyncCompilation;
            float prevNearClip = cam.nearClipPlane;
            ShaderUtil.allowAsyncCompilation = false;
            cam.nearClipPlane = 0.08f;

            try
            {
                // -----------------------------------------------------------------
                // V5_01: Hero standing directly inside dense red/blue wildflower clump
                //        with FoliageInteractionBridge active -> ZERO pink pancake / tear!
                // -----------------------------------------------------------------
                ApplyDaylightHaze(atmoCtrl, foliageBridge, RegulationPathId.Happy_Maintain, 0.42f, 6.0f);
                Vector2 flowerClumpXZ = FindDensestDawnWildflowerPatch(terrain);
                Vector3 v1HeroPos = OnGround(terrain, flowerClumpXZ);
                Quaternion v1HeroRot = Quaternion.Euler(0f, 155f, 0f);
                PositionHero(hero, v1HeroPos, v1HeroRot);
                heroDriver?.SetPreviewPose("Idle");
                heroSway?.SimulateStep(1f / 60f, Vector3.zero, 0f, false);
                foliageBridge?.ApplyPreviewState(v1HeroPos, Vector3.zero, Vector3.zero, 0f, 0f);

                if (fairyCtrl != null)
                {
                    fairyCtrl.transform.position = v1HeroPos + v1HeroRot * new Vector3(0.95f, 1.25f, 0.45f);
                    fairyCtrl.transform.rotation = v1HeroRot;
                }

                // Close 3/4 waist-to-meadow angle clearly showing boots standing inside intact red/blue wildflowers!
                Vector3 v1CamPos = v1HeroPos + v1HeroRot * new Vector3(1.18f, 1.48f, 2.95f);
                float v1CamGy = terrain.SampleHeight(v1CamPos) + terrain.transform.position.y;
                v1CamPos.y = Mathf.Max(v1CamPos.y, v1CamGy + 1.15f);
                Vector3 v1CamTarget = v1HeroPos + Vector3.up * 0.68f;
                AimCamera(cam, v1CamPos, v1CamTarget, 48f);
                ShootCurrentCamera(cam, Path.Combine(ShotDirV5, "V5_01_flower_meadow_no_tear.png"));

                // -----------------------------------------------------------------
                // V5_02: Hero running/turning after 120 real simulated spring frames
                //        -> smooth cloak trailing behind back, ZERO sideways crumple!
                // -----------------------------------------------------------------
                ApplyDaylightHaze(atmoCtrl, foliageBridge, RegulationPathId.Control_FreeRoam, 0.50f, 6.0f);
                Vector3 v2HeroPos = OnGround(terrain, new Vector2(198.5f, 148.0f));
                Quaternion v2HeroRot = Quaternion.LookRotation(FlatDir(v2HeroPos, OnGround(terrain, GreatTreePos)));
                PositionHero(hero, v2HeroPos, v2HeroRot);
                heroDriver?.SetPreviewPose("Run");

                if (heroSway != null)
                {
                    const float dt = 1f / 60f;
                    for (int f = 0; f < 120; f++)
                    {
                        float yawRate = f < 40 ? 0f : (f < 80 ? (f % 20 < 10 ? 150f : -150f) : 72f);
                        Vector3 simVel = v2HeroRot * Vector3.forward * 5.4f;
                        heroSway.SimulateStep(dt, simVel, yawRate, isGliding: false);
                    }
                }

                // Feed running velocity + decaying Petalwake meadow trail behind hero
                foliageBridge?.ApplyPreviewState(v2HeroPos, v2HeroRot * Vector3.forward * 5.4f, Vector3.zero, 0f, 0f);
                for (int w = 1; w <= 5; w++)
                {
                    Vector3 wp = OnGround(terrain, new Vector2(v2HeroPos.x, v2HeroPos.z) - new Vector2((v2HeroRot * Vector3.forward).x, (v2HeroRot * Vector3.forward).z) * (w * 1.15f));
                    foliageBridge?.RecordWakeSample(wp, 2.1f, Mathf.Lerp(0.95f, 0.35f, (w - 1) / 4f));
                }

                if (fairyCtrl != null)
                {
                    fairyCtrl.transform.position = v2HeroPos + v2HeroRot * new Vector3(1.15f, 1.85f, 0.65f);
                    fairyCtrl.transform.rotation = v2HeroRot;
                }

                // Rear-3/4 camera clearly showcasing back silhouette, hooded cloak flow, staff & parted grass wake!
                Vector3 v2CamPos = v2HeroPos - v2HeroRot * Vector3.forward * 3.55f + v2HeroRot * Vector3.right * 1.55f + Vector3.up * 1.65f;
                float v2CamGy = terrain.SampleHeight(v2CamPos) + terrain.transform.position.y;
                v2CamPos.y = Mathf.Max(v2CamPos.y, v2CamGy + 1.45f);
                Vector3 v2CamTarget = v2HeroPos + Vector3.up * 1.05f + v2HeroRot * Vector3.forward * 0.45f;
                AimCamera(cam, v2CamPos, v2CamTarget, 48f);
                ShootCurrentCamera(cam, Path.Combine(ShotDirV5, "V5_02_cloak_run_turn_stable.png"));

                // -----------------------------------------------------------------
                // V5_03: Petalwake Low-Skimming Sylva Glide over meadow with wingtip
                //        wake trails, rising petal pickup & wide velocity chase camera!
                // -----------------------------------------------------------------
                ApplyDaylightHaze(atmoCtrl, foliageBridge, RegulationPathId.Happy_Maintain, 0.52f, 6.0f);
                Vector2 v3XZ = new Vector2(189.5f, 136.0f);
                Vector3 v3Ground = OnGround(terrain, v3XZ);
                Vector3 v3TargetTree = OnGround(terrain, GreatTreePos);
                Vector3 v3FlatFwd = FlatDir(v3Ground, v3TargetTree);
                Vector3 v3HeroPos = v3Ground + Vector3.up * 1.55f;
                Quaternion v3BaseRot = Quaternion.LookRotation(v3FlatFwd, Vector3.up);
                // Dynamic carving bank & forward skim pitch
                Quaternion v3HeroRot = v3BaseRot * Quaternion.Euler(9f, 0f, -15f);
                PositionHero(hero, v3HeroPos, v3HeroRot);
                heroDriver?.SetPreviewPose("Glide");

                if (heroSway != null)
                {
                    for (int f = 0; f < 60; f++)
                    {
                        heroSway.SimulateStep(1f / 60f, v3FlatFwd * 10.2f, 55f, isGliding: true);
                    }
                }

                if (vfxRig != null)
                {
                    vfxRig.SetGlideBankAngle(16f);
                    vfxRig.ApplyShowcasePose(domeOn: false, breathPhase01: 0f, wingsOn: true, zephyrRingOn: false);
                    vfxRig.SetLowSkimmingVfxState(active: true, overWater: false, speed01: 1.0f);
                    PopulateWingtipWakeTrailsForCapture(hero.transform, v3FlatFwd, v3BaseRot * Vector3.right);
                    SimulateChildParticleSystem(hero.transform, "LowSkimPetalPickup", emitCount: 42, simTime: 0.55f);
                }

                // Feed Petalwake low-skim meadow parting trail right beneath the gliding hero!
                foliageBridge?.ApplyPreviewState(v3Ground, v3FlatFwd * 10.2f, Vector3.zero, 0f, 0f);
                for (int w = 0; w < 8; w++)
                {
                    Vector3 sampleXZ = v3Ground - v3FlatFwd * (w * 1.35f);
                    Vector3 wp = OnGround(terrain, new Vector2(sampleXZ.x, sampleXZ.z));
                    foliageBridge?.RecordWakeSample(wp, 2.75f, Mathf.Lerp(1.0f, 0.28f, w / 7f));
                }

                if (fairyCtrl != null)
                {
                    fairyCtrl.transform.position = v3HeroPos + v3FlatFwd * 2.2f + (v3BaseRot * Vector3.right) * 1.65f + Vector3.up * 0.55f;
                    fairyCtrl.transform.rotation = v3BaseRot;
                }

                // Wide velocity chase camera (FOV 64 deg, pulled back & right to showcase wings + twin trails + meadow wake!)
                Vector3 v3CamPos = v3HeroPos - v3FlatFwd * 6.55f + (v3BaseRot * Vector3.right) * 1.85f + Vector3.up * 2.15f;
                float v3CamGy = terrain.SampleHeight(v3CamPos) + terrain.transform.position.y;
                v3CamPos.y = Mathf.Max(v3CamPos.y, v3CamGy + 2.0f);
                Vector3 v3CamTarget = v3HeroPos + v3FlatFwd * 3.8f + Vector3.up * 0.40f;
                AimCamera(cam, v3CamPos, v3CamTarget, 64f);
                ShootCurrentCamera(cam, Path.Combine(ShotDirV5, "V5_03_petalwake_low_skim_glide.png"));

                // Clean up glide wings & wake trails before next shot
                ClearChildWingtipTrails(hero.transform);
                vfxRig?.ApplyShowcasePose(false, 0f, false, false);
                vfxRig?.SetLowSkimmingVfxState(false, false, 0f);
                vfxRig?.SetGlideBankAngle(0f);

                // -----------------------------------------------------------------
                // V5_04: Savoring Viewpoint high aerial panoramic crane sweep (~t=0.5)
                //        with 2.35:1 soft letterbox & warm golden glow!
                // -----------------------------------------------------------------
                ApplyDaylightHaze(atmoCtrl, foliageBridge, RegulationPathId.Happy_Maintain, 0.60f, 6.0f);
                var savorHost = new GameObject("TempV5SavoringHost");
                try
                {
                    Vector3 stonePos = OnGround(terrain, new Vector2(196f, 92f));
                    Vector3 vistaFwd = FlatDir(stonePos, OnGround(terrain, GreatTreePos));
                    PositionHero(hero, stonePos + vistaFwd * 0.6f, Quaternion.LookRotation(vistaFwd));
                    heroDriver?.SetPreviewPose("Idle");
                    heroSway?.SimulateStep(1f / 60f, Vector3.zero, 0f, false);
                    foliageBridge?.ApplyPreviewState(hero.transform.position, Vector3.zero, Vector3.zero, 0f, 0f);
                    if (fairyCtrl != null)
                    {
                        fairyCtrl.transform.position = hero.transform.position + Vector3.Cross(Vector3.up, vistaFwd).normalized * 1.3f + Vector3.up * 1.9f;
                        fairyCtrl.transform.rotation = Quaternion.LookRotation(vistaFwd);
                    }

                    var savorSession = new SessionContext();
                    savorSession.Reset(RunMode.Formal);
                    savorSession.studyGroup = StudyGroup.Experimental;
                    savorSession.selectedPathId = RegulationPathId.Happy_Maintain;
                    savorSession.activeRoute = registry.GetRoute(RegulationPathId.Happy_Maintain);

                    var savorCtx = new RegulationContext
                    {
                        session = savorSession,
                        route = savorSession.activeRoute,
                        artCatalog = registry.artCatalog,
                        stageRoot = savorHost.transform,
                        playerTransform = hero.transform,
                        mainCamera = cam,
                        flowerFairy = fairyCtrl,
                        openWorldAtmosphere = atmoCtrl,
                        openWorldTerrain = terrain,
                        vfxRig = vfxRig,
                        ShowFairyMessage = _ => { },
                        LogInteraction = (_, __, ___) => { },
                        PlaySoftChime = () => { }
                    };

                    var savorMg = savorHost.AddComponent<SavoringViewpointMiniGame>();
                    savorMg.Initialize(savorCtx, stonePos);
                    savorMg.ApplyShowcaseState(true);

                    // Evaluate panoramic crane at t=0.50 (high aerial vista apex overlooking Dawn Valley, Great Tree & Dusk Lake!)
                    savorMg.EvaluateSweepPoseAtNormalizedTime(0f);
                    savorMg.EvaluateSweepPoseAtNormalizedTime(0.25f);
                    var cranePose = savorMg.EvaluateSweepPoseAtNormalizedTime(0.50f);
                    AimCamera(cam, cranePose.position, cranePose.position + cranePose.rotation * Vector3.forward * 25f, cranePose.fov);
                    cam.transform.rotation = cranePose.rotation;
                    OrientBillboardRingsToCamera(cam, "FocusRing");
                    SimulateChildParticleSystem(savorHost.transform, "SavorPetalSwirlBurst", emitCount: 36, simTime: 0.45f);

                    // Attach SavoringCinematicOverlayCanvas to camera so 2.35:1 soft letterbox & warm golden glow render cleanly!
                    Canvas letterboxCanvas = null;
                    foreach (Canvas c in savorHost.GetComponentsInChildren<Canvas>(true))
                    {
                        if (string.Equals(c.gameObject.name, "SavoringCinematicOverlayCanvas", StringComparison.Ordinal))
                        {
                            letterboxCanvas = c;
                            break;
                        }
                    }
                    if (letterboxCanvas != null)
                    {
                        letterboxCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                        letterboxCanvas.worldCamera = cam;
                        letterboxCanvas.planeDistance = 0.24f;
                        Transform bloomT = letterboxCanvas.transform.Find("ShutterGoldenBloom");
                        if (bloomT != null && bloomT.TryGetComponent<UnityEngine.UI.Image>(out var bloomImg))
                        {
                            bloomImg.color = new Color(1.00f, 0.90f, 0.62f, 0.16f);
                        }
                        Canvas.ForceUpdateCanvases();
                    }

                    ShootCurrentCamera(cam, Path.Combine(ShotDirV5, "V5_04_cinematic_savoring_panorama.png"));
                    savorMg.Cleanup();
                }
                finally
                {
                    Object.DestroyImmediate(savorHost);
                }

                // -----------------------------------------------------------------
                // V5_05: Magic World Interactables — awakened crystal + chained glowing
                //        flower lanterns + blooming breath garden + Zephyr updraft + sky wind rings!
                // -----------------------------------------------------------------
                ApplyDaylightHaze(atmoCtrl, foliageBridge, RegulationPathId.Happy_Maintain, 0.44f, 6.0f);
                var mwiHost = new GameObject("TempV5MagicWorldHost");
                try
                {
                    Vector3 v5HeroPos = OnGround(terrain, new Vector2(197.4f, 121.5f));
                    Quaternion v5HeroRot = Quaternion.Euler(0f, -6f, 0f);
                    PositionHero(hero, v5HeroPos, v5HeroRot);
                    heroDriver?.SetPreviewPose("Cast");
                    heroSway?.SimulateStep(1f / 60f, Vector3.zero, 0f, false);
                    foliageBridge?.ApplyPreviewState(v5HeroPos, Vector3.zero, v5HeroPos, 5.5f, 0.72f);

                    if (fairyCtrl != null)
                    {
                        fairyCtrl.transform.position = v5HeroPos + new Vector3(1.55f, 2.05f, 1.05f);
                        fairyCtrl.transform.rotation = v5HeroRot;
                    }

                    var mwi = mwiHost.AddComponent<MagicWorldInteractables>();
                    mwi.InitializeForOpenWorld(hero.transform, heroMotor, fairyCtrl, isControlGroup: false, (_, __, ___) => { }, () => { });

                    // 1. Awaken MemoryCrystal_dawn_south + chained flower lanterns + visible Lumina ribbon from staff!
                    Vector3 crystalProbe = OnGround(terrain, new Vector2(191.5f, 124.0f));
                    mwi.TryTriggerAt(EmotionMagicSlot.LuminaDraw, crystalProbe, 18f, out _, out Vector3 crystalHit);
                    Vector3 staffTip = heroDriver != null && heroDriver.StaffTipAnchor != null
                        ? heroDriver.StaffTipAnchor.position
                        : v5HeroPos + Vector3.up * 1.55f;
                    vfxRig?.PlayLuminaDraw(staffTip, crystalHit);

                    // 2. Fully bloom BreathFlowerGarden_dawn_clearing on the right
                    Vector3 gardenProbe = OnGround(terrain, new Vector2(203.0f, 124.0f));
                    mwi.TryTriggerAt(EmotionMagicSlot.BreathSanctuary, gardenProbe, 18f, out _, out _);
                    mwi.TickBreathResonance(true, gardenProbe, 0.96f, 1.0f);
                    mwi.TickBreathResonance(true, gardenProbe, 0.96f, 1.0f);

                    // 3. Cast ZephyrBloom to spawn temporary swirling flower-wind updraft 2.2m ahead & spin wind chimes!
                    mwi.TryTriggerAt(EmotionMagicSlot.ZephyrBloom, v5HeroPos, 28f, out _, out _);

                    // 4. Advance visuals 1.5s so chained lanterns reach full warm glow and updraft helix & petals bloom!
                    for (int step = 0; step < 30; step++)
                    {
                        mwi.StepVisualsForPreview(0.05f);
                    }

                    // Frame clear of SkyWindRing_1 behind lens: left awakened crystal + chained glowing flower lanterns,
                    // center casting hero + swirling Zephyr updraft column, right blooming Breath flower garden & Dawn Arch,
                    // upper sky gleaming SkyWindRing_2 & SkyWindRing_3!
                    Vector3 v5CamPos = OnGround(terrain, new Vector2(189.2f, 114.8f)) + Vector3.up * 3.85f;
                    Vector3 v5CamTarget = OnGround(terrain, new Vector2(197.8f, 132.0f)) + Vector3.up * 2.95f;
                    AimCamera(cam, v5CamPos, v5CamTarget, 60f);

                    ShootCurrentCamera(cam, Path.Combine(ShotDirV5, "V5_05_magic_world_interactables.png"));
                    mwi.Cleanup();
                }
                finally
                {
                    HideActiveLuminaArcs();
                    Object.DestroyImmediate(mwiHost);
                }

                // -----------------------------------------------------------------
                // V5_06 (+ V5_06b Result & V5_06c SessionTrend): Interactive EmotionChartView UI
                // -----------------------------------------------------------------
                ApplyDaylightHaze(atmoCtrl, foliageBridge, RegulationPathId.Control_FreeRoam, 0.5f, 6.0f);
                PositionHero(hero, OnGround(terrain, new Vector2(160f, 160f)), Quaternion.identity);
                if (fairyCtrl != null) fairyCtrl.transform.position = OnGround(terrain, new Vector2(161f, 160f)) + Vector3.up * 1.7f;
                AimCamera(cam, OnGround(terrain, new Vector2(226f, 164f)) + Vector3.up * 5.2f, OnGround(terrain, GreatTreePos) + Vector3.up * 5.8f, 52f);

                var uiHost = new GameObject("TempV5ChartUiHost");
                var appUi = uiHost.AddComponent<AppUiManager>();
                try
                {
                    appUi.Initialize(null, chineseFont);
                    appUi.AttachToCameraForCapture(cam, 0.30f);

                    var sampleRecords = new List<SavedSessionSummary>
                    {
                        new SavedSessionSummary { participantId = "P01", group = "Experimental", regulationPath = "Happy_Maintain", startUtc = "2026-12-28T09:15:00Z", prePa = "31", postPa = "40", deltaPa = "9", preNa = "18", postNa = "13", deltaNa = "-5", anomalyFlags = "none" },
                        new SavedSessionSummary { participantId = "C01", group = "Control", regulationPath = "Control_FreeRoam", startUtc = "2026-12-28T09:32:00Z", prePa = "27", postPa = "28", deltaPa = "1", preNa = "21", postNa = "20", deltaNa = "-1", anomalyFlags = "none" },
                        new SavedSessionSummary { participantId = "P02", group = "Experimental", regulationPath = "Happy_CalmDown", startUtc = "2026-12-28T09:50:00Z", prePa = "36", postPa = "35", deltaPa = "-1", preNa = "22", postNa = "14", deltaNa = "-8", anomalyFlags = "none" },
                        new SavedSessionSummary { participantId = "P03", group = "Experimental", regulationPath = "Sad_ToCalm", startUtc = "2026-12-28T10:12:00Z", prePa = "20", postPa = "27", deltaPa = "7", preNa = "34", postNa = "21", deltaNa = "-13", anomalyFlags = "none" },
                        new SavedSessionSummary { participantId = "C02", group = "Control", regulationPath = "Control_FreeRoam", startUtc = "2026-12-28T10:36:00Z", prePa = "25", postPa = "25", deltaPa = "0", preNa = "24", postNa = "23", deltaNa = "-1", anomalyFlags = "none" },
                        new SavedSessionSummary { participantId = "P04", group = "Experimental", regulationPath = "Sad_ToPositive", startUtc = "2026-12-28T11:02:00Z", prePa = "19", postPa = "31", deltaPa = "12", preNa = "33", postNa = "19", deltaNa = "-14", anomalyFlags = "none" }
                    };

                    var dummySession = new SessionContext();
                    dummySession.Reset(RunMode.Formal);

                    // V5_06: Records interactive dual-column chart UI (GroupComparison tab + clickable list!)
                    appUi.SetRecordsPreviewStateForCapture(EmotionChartMode.GroupComparison, selectedIndex: 5, overrideSummaries: sampleRecords);
                    appUi.RenderState(AppState.Records, dummySession, registry);
                    ShootCurrentCamera(cam, Path.Combine(ShotDirV5, "V5_06_records_and_result_charts.png"));

                    // V5_06c: Records SessionTrend tab (multi-session PA/NA trajectory!)
                    appUi.SetRecordsPreviewStateForCapture(EmotionChartMode.SessionTrend, selectedIndex: 5, overrideSummaries: sampleRecords);
                    appUi.RenderState(AppState.Records, dummySession, registry);
                    ShootCurrentCamera(cam, Path.Combine(ShotDirV5, "V5_06c_records_trend_chart.png"));

                    // V5_06b: Result screen with embedded IndividualPrePost EmotionChartView + delta cards!
                    var resSession = new SessionContext();
                    resSession.Reset(RunMode.Formal);
                    resSession.participantId = "P04";
                    resSession.studyGroup = StudyGroup.Experimental;
                    resSession.selectedPathId = RegulationPathId.Sad_ToPositive;
                    resSession.activeRoute = registry.GetRoute(RegulationPathId.Sad_ToPositive);
                    resSession.recognitionResult = new EmotionRecognitionResult
                    {
                        emotion = EmotionCategory.Sad,
                        confidence = 0.89f,
                        mode = RecognitionMode.Simulated,
                        providerId = "sim_deterministic_v1"
                    };
                    registry.panasConfig.EnsureValid();
                    int paIdx = 0, naIdx = 0;
                    for (int i = 0; i < PanasScaleConfig.ItemCount; i++)
                    {
                        if (registry.panasConfig.items[i].isPositive)
                        {
                            resSession.preSurvey.answers[i] = (paIdx++ < 9) ? 2 : 1;   // Pre PA = 19
                            resSession.postSurvey.answers[i] = (paIdx <= 1) ? 4 : 3;   // Post PA = 31 (+12)
                        }
                        else
                        {
                            resSession.preSurvey.answers[i] = (naIdx++ < 3) ? 4 : 3;   // Pre NA = 33
                            resSession.postSurvey.answers[i] = (naIdx <= 9) ? 2 : 1;   // Post NA = 19 (-14)
                        }
                    }
                    resSession.preSurvey.durationSeconds = 34f;
                    resSession.postSurvey.durationSeconds = 29f;
                    resSession.experienceElapsedSeconds = 362.0f;
                    resSession.interactionCount = 16;
                    resSession.tasksCompleted = 4;
                    resSession.tasksTotal = 4;
                    resSession.savedToDisk = true;
                    resSession.saveStatusMessage = "已安全写入本地正式研究三表 CSV（UTF-8 BOM）";

                    appUi.SetRecordsPreviewStateForCapture(EmotionChartMode.IndividualPrePost, -1, null);
                    appUi.RenderState(AppState.Result, resSession, registry);
                    ShootCurrentCamera(cam, Path.Combine(ShotDirV5, "V5_06b_result_chart.png"));
                }
                finally
                {
                    appUi.DetachFromCameraToOverlay();
                    Object.DestroyImmediate(uiHost);
                }
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = prevAsync;
                cam.nearClipPlane = prevNearClip;
                ClearChildWingtipTrails(hero.transform);
                if (vfxRig != null)
                {
                    vfxRig.ApplyShowcasePose(false, 0f, false, false);
                    vfxRig.SetLowSkimmingVfxState(false, false, 0f);
                    vfxRig.SetGlideBankAngle(0f);
                }
                HideActiveLuminaArcs();
                if (foliageBridge != null) foliageBridge.ClearPreviewState();

                // Close without saving test modifications to 05_OpenWorld_SylvaRealm.unity
                EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Single);
            }
        }

        private static Vector2 FindDensestDawnWildflowerPatch(Terrain terrain)
        {
            Vector2 fallback = new Vector2(196.5f, 110.5f);
            if (terrain == null || terrain.terrainData == null) return fallback;

            TerrainData td = terrain.terrainData;
            DetailPrototype[] protos = td.detailPrototypes;
            if (protos == null || protos.Length == 0) return fallback;

            var flowerLayers = new List<int>();
            for (int i = 0; i < protos.Length; i++)
            {
                string pname = protos[i].prototype != null ? protos[i].prototype.name : "";
                if (pname.IndexOf("FlowerRed", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    pname.IndexOf("FlowerBlue", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    flowerLayers.Add(i);
                }
            }
            if (flowerLayers.Count == 0) return fallback;

            int dw = td.detailWidth;
            int dh = td.detailHeight;
            Vector3 tPos = terrain.transform.position;
            Vector3 tSize = td.size;

            int xMin = Mathf.Clamp(Mathf.FloorToInt(((184f - tPos.x) / tSize.x) * dw), 0, dw - 1);
            int xMax = Mathf.Clamp(Mathf.CeilToInt(((212f - tPos.x) / tSize.x) * dw), 0, dw - 1);
            int zMin = Mathf.Clamp(Mathf.FloorToInt(((98f - tPos.z) / tSize.z) * dh), 0, dh - 1);
            int zMax = Mathf.Clamp(Mathf.CeilToInt(((132f - tPos.z) / tSize.z) * dh), 0, dh - 1);

            int width = Mathf.Max(1, xMax - xMin);
            int height = Mathf.Max(1, zMax - zMin);

            var maps = new List<int[,]>(flowerLayers.Count);
            foreach (int layer in flowerLayers)
            {
                maps.Add(td.GetDetailLayer(xMin, zMin, width, height, layer));
            }

            int bestScore = -1;
            Vector2 bestXZ = fallback;
            for (int dz = 2; dz < height - 2; dz += 2)
            {
                for (int dx = 2; dx < width - 2; dx += 2)
                {
                    int score = 0;
                    int nonZeroLayers = 0;
                    for (int m = 0; m < maps.Count; m++)
                    {
                        int localSum = 0;
                        for (int oy = -1; oy <= 1; oy++)
                            for (int ox = -1; ox <= 1; ox++)
                                localSum += maps[m][dz + oy, dx + ox];
                        score += localSum;
                        if (localSum > 0) nonZeroLayers++;
                    }

                    // Prefer mixed red+blue clumps
                    int weighted = score + nonZeroLayers * 12;
                    if (weighted > bestScore)
                    {
                        bestScore = weighted;
                        float wx = tPos.x + ((xMin + dx + 0.5f) / dw) * tSize.x;
                        float wz = tPos.z + ((zMin + dz + 0.5f) / dh) * tSize.z;
                        bestXZ = new Vector2(wx, wz);
                    }
                }
            }

            return bestXZ;
        }

        private static void PopulateWingtipWakeTrailsForCapture(Transform heroRoot, Vector3 forwardFlat, Vector3 rightFlat)
        {
            if (heroRoot == null) return;
            ClearChildWingtipTrails(heroRoot);

            foreach (TrailRenderer tr in heroRoot.GetComponentsInChildren<TrailRenderer>(true))
            {
                if (tr == null) continue;
                bool isLeft = tr.gameObject.name.IndexOf("Left", StringComparison.OrdinalIgnoreCase) >= 0;
                tr.Clear();
                tr.emitting = false;

                Vector3 tipPos = tr.transform.position;
                const int n = 26;
                var pts = new Vector3[n];
                // Newest tip point at index 0 -> oldest wake tail at index n-1 for LineRenderer width/color taper
                for (int i = 0; i < n; i++)
                {
                    float backT = i / (float)(n - 1); // 0 = wingtip, 1 = 8.2m behind
                    float distBack = backT * 8.2f;
                    float curveSide = Mathf.Sin(backT * Mathf.PI * 0.9f) * (isLeft ? -0.55f : 0.55f) - backT * backT * 1.05f;
                    float curveUp = -Mathf.Sin(backT * Mathf.PI * 0.65f) * 0.22f + backT * 0.25f;
                    pts[i] = tipPos - forwardFlat * distBack + rightFlat * curveSide + Vector3.up * curveUp;
                }

                // TrailRenderer does not tick its internal PlayerLoop mesh builder in batchmode EditMode Camera.Render(),
                // so mirror the exact TrailRenderer material/widthCurve/colorGradient via a capture-only LineRenderer.
                var previewGo = new GameObject("TempV5WingTrailPreview_" + (isLeft ? "L" : "R"));
                previewGo.transform.SetParent(heroRoot, true);
                var lr = previewGo.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
                lr.positionCount = n;
                lr.SetPositions(pts);
                lr.widthMultiplier = Mathf.Max(0.22f, tr.widthMultiplier);
                lr.widthCurve = tr.widthCurve;
                lr.colorGradient = tr.colorGradient;
                lr.textureMode = LineTextureMode.Stretch;
                lr.sharedMaterial = tr.sharedMaterial;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
            }
        }

        private static void ClearChildWingtipTrails(Transform heroRoot)
        {
            if (heroRoot == null) return;
            foreach (TrailRenderer tr in heroRoot.GetComponentsInChildren<TrailRenderer>(true))
            {
                if (tr != null)
                {
                    tr.emitting = false;
                    tr.Clear();
                }
            }
            var toRemove = new List<GameObject>();
            foreach (Transform t in heroRoot.GetComponentsInChildren<Transform>(true))
            {
                if (t != null && t.name.StartsWith("TempV5WingTrailPreview_", StringComparison.Ordinal))
                {
                    toRemove.Add(t.gameObject);
                }
            }
            for (int i = 0; i < toRemove.Count; i++)
            {
                Object.DestroyImmediate(toRemove[i]);
            }
        }

        private static void SimulateChildParticleSystem(Transform root, string exactName, int emitCount, float simTime)
        {
            if (root == null) return;
            foreach (ParticleSystem ps in root.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (ps != null && string.Equals(ps.gameObject.name, exactName, StringComparison.Ordinal))
                {
                    ps.Clear(true);
                    ps.Emit(emitCount);
                    ps.Simulate(simTime, true, false);
                }
            }
        }

        private static void CaptureOpenWorldShot(
            Terrain terrain,
            OpenWorldAtmosphereController atmoCtrl,
            FoliageInteractionBridge foliageBridge,
            Camera cam,
            GameObject hero,
            HeroAnimatorDriver heroDriver,
            FlowerFairyController fairyCtrl,
            EmotionResonanceVfxRig vfxRig,
            EmotionMagicController magicCtrl,
            AppConfigRegistry registry,
            RegulationPathId pathId,
            RunMode runMode,
            StudyGroup studyGroup,
            float elapsedSec,
            string outputFile,
            Action<MainQuestDirector, AnimeQuestHudController, EmotionResonanceWheelUI, Transform> setup)
        {
            var host = new GameObject("TempQ2ShotHost_" + pathId);
            var stageRootGo = new GameObject("TempQ2StageRoot_" + pathId);
            stageRootGo.transform.SetParent(host.transform, false);

            RegulationStageController.GetOpenWorldRegionSpawn(pathId, out Vector2 spawnXZ, out Vector2 lookXZ);
            bool preferDeck = pathId == RegulationPathId.Happy_CalmDown;
            float gy = RegulationStageController.SampleOpenWorldGroundHeight(terrain, spawnXZ, preferDeck);
            Vector2 delta = lookXZ - spawnXZ;
            float yaw = delta.sqrMagnitude > 0.001f ? Mathf.Atan2(delta.x, delta.y) * Mathf.Rad2Deg : 0f;
            stageRootGo.transform.SetPositionAndRotation(new Vector3(spawnXZ.x, gy, spawnXZ.y), Quaternion.Euler(0f, yaw, 0f));

            var director = host.AddComponent<MainQuestDirector>();
            var hud = host.AddComponent<AnimeQuestHudController>();
            var wheel = host.AddComponent<EmotionResonanceWheelUI>();

            try
            {
                var session = new SessionContext();
                session.Reset(runMode);
                session.studyGroup = studyGroup;
                session.selectedPathId = pathId;
                session.activeRoute = registry.GetRoute(pathId);
                session.experienceElapsedSeconds = elapsedSec;

                var ctx = new RegulationContext
                {
                    session = session,
                    route = session.activeRoute,
                    artCatalog = registry.artCatalog,
                    stageRoot = stageRootGo.transform,
                    playerTransform = hero.transform,
                    mainCamera = cam,
                    flowerFairy = fairyCtrl,
                    openWorldAtmosphere = atmoCtrl,
                    openWorldTerrain = terrain,
                    vfxRig = vfxRig,
                    ShowFairyMessage = _ => { },
                    ShowReflectionModal = (_, __, ___) => { },
                    LogInteraction = (_, __, ___) => { },
                    PlaySoftChime = () => { }
                };

                director.Initialize(ctx);
                hud.Initialize(registry.chineseFont, director, cam, session, () => { }, () => { });
                magicCtrl.Initialize(hero.transform, null, heroDriver, vfxRig, fairyCtrl, director, null, null, pathId);
                magicCtrl.SetMainQuestDirector(director);
                wheel.Initialize(registry.chineseFont, magicCtrl);

                // Attach both canvases at slightly offset planeDistances (close to nearClip=0.08 so foliage NEVER clips UI!)
                hud.AttachToCameraForCapture(cam, 0.30f);
                wheel.AttachToCameraForCapture(cam, 0.26f);

                setup(director, hud, wheel, stageRootGo.transform);

                // Refresh projections AFTER final camera pose is locked!
                hud.ForceRefreshNow();
                Canvas.ForceUpdateCanvases();

                ShootCurrentCamera(cam, outputFile);
            }
            finally
            {
                hud.DetachFromCameraToOverlay();
                wheel.DetachFromCameraToOverlay();
                director.Cleanup();
                if (vfxRig != null) vfxRig.ApplyShowcasePose(false, 0f, false, false);
                HideActiveLuminaArcs();
                Object.DestroyImmediate(host);
            }
        }

        // =========================================================================
        // 4. Camera, Grounding & Capture Helpers
        // =========================================================================

        private static void ApplyDaylightHaze(
            OpenWorldAtmosphereController atmoCtrl,
            FoliageInteractionBridge foliageBridge,
            RegulationPathId path,
            float progress,
            float prewarm)
        {
            if (atmoCtrl != null) atmoCtrl.ApplyPreviewImmediate(path, progress, prewarm);
            RenderSettings.fogColor = PeriwinkleHazeColor;
            RenderSettings.fogDensity = 0.0020f;
            if (foliageBridge != null) foliageBridge.SetAerialHaze(PeriwinkleHazeColor, 0.62f, 65f, 335f);
        }

        private static void PositionHero(GameObject hero, Vector3 pos, Quaternion rot)
        {
            if (hero == null) return;
            var cc = hero.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            hero.transform.SetPositionAndRotation(pos, rot);
            Physics.SyncTransforms();
            if (cc != null) cc.enabled = true;
        }

        private static void AimCamera(Camera cam, Vector3 pos, Vector3 target, float fov)
        {
            cam.transform.position = pos;
            cam.transform.rotation = Quaternion.LookRotation((target - pos).normalized);
            cam.fieldOfView = fov;
        }

        private static void OrientBillboardRingsToCamera(Camera cam, string exactName)
        {
            if (cam == null) return;
            foreach (var lr in Object.FindObjectsByType<LineRenderer>(FindObjectsSortMode.None))
            {
                if (lr != null && string.Equals(lr.gameObject.name, exactName, StringComparison.Ordinal))
                {
                    lr.transform.rotation = cam.transform.rotation;
                }
            }
        }

        private static void HideActiveLuminaArcs()
        {
            var worldVfx = GameObject.Find("Vfx_WorldResonanceEffects");
            if (worldVfx == null) return;
            foreach (Transform ch in worldVfx.transform)
            {
                if (ch.name.StartsWith("LuminaDrawArc_", StringComparison.Ordinal))
                {
                    ch.gameObject.SetActive(false);
                }
            }
        }

        private static Vector3 OnGround(Terrain t, Vector2 xz)
        {
            float y = t.SampleHeight(new Vector3(xz.x, 0f, xz.y)) + t.transform.position.y;
            return new Vector3(xz.x, y, xz.y);
        }

        private static Vector3 FlatDir(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            d.y = 0f;
            return d.sqrMagnitude > 0.001f ? d.normalized : Vector3.forward;
        }

        private static void ShootCurrentCamera(Camera cam, string file)
        {
            const int W = 1920, H = 1080;
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                antiAliasing = 4
            };
            cam.targetTexture = rt;
            Canvas.ForceUpdateCanvases();
            for (int i = 0; i < 4; i++)
            {
                cam.Render();
            }

            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            File.WriteAllBytes(file, tex.EncodeToPNG());

            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(tex);
            rt.Release();
            Object.DestroyImmediate(rt);
            Debug.Log("[Q2] Shot " + file);
        }
    }
}
