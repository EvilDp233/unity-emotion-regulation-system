using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace EmoReg.EditorTools
{
    /// <summary>
    /// S0 visual vertical slice: Zelda/Genshin-inspired stylized open meadow & forest
    /// built with Quaternius Stylized Nature MegaKit (CC0) + TriForge URP + AllSkyFree + Supercyan hero.
    /// Sandbox only: does NOT modify any of the 5 research scenes.
    /// </summary>
    public static class S0MeadowSliceBuilder
    {
        private const string SandboxDir = "Assets/_Project/Scenes/Sandbox";
        private const string ScenePath = SandboxDir + "/S0_MeadowSlice.unity";
        private const string GenDir = "Assets/_Project/Art/Generated/S0";
        private const string MatDir = GenDir + "/Materials";
        private const string PrefabDir = GenDir + "/Prefabs";
        private const string LayerDir = GenDir + "/TerrainLayers";
        private const string Store = "Assets/StoreImported";
        private const string QRoot = Store + "/Quaternius_StylizedNature";
        private const string QFbx = QRoot + "/FBX (Unity)";
        private const string QTex = QRoot + "/Textures";
        private const string TF = Store + "/TriForge Assets/Fantasy Worlds - DEMO Content";
        private const string ShotDirDefault = @"E:\Uni-Emo-Reg_Sys\docs\visual\screenshots\S0";

        private const float Size = 400f;
        private const float MaxH = 95f;
        private static readonly Vector3 Spawn = new Vector3(198f, 0f, 168f);
        private static readonly Vector3 Landmark = new Vector3(204f, 0f, 246f);

        private sealed class MatPack
        {
            public Material Grass;
            public Material LeavesNormal;
            public Material LeavesPine;
            public Material LeavesTwisted;
            public Material LeavesPlant;
            public Material Flowers;
            public Material BarkNormal;
            public Material BarkTwisted;
            public Material Rocks;
            public Material PathRocks;
            public Material Mushrooms;
        }

        [MenuItem("EmoReg/Sandbox/S0 构建草原样例并截图")]
        public static void BuildAndCaptureMenu() => BuildAndCapture(ShotDirDefault);

        public static void BuildAndCaptureBatch()
        {
            try
            {
                BuildAndCapture(ShotDirDefault);
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError("[S0] FAILED: " + ex);
                EditorApplication.Exit(1);
            }
        }

        private static void BuildAndCapture(string shotDir)
        {
            EnsureFolder(SandboxDir);
            EnsureFolder(GenDir);
            EnsureFolder(MatDir);
            EnsureFolder(PrefabDir);
            EnsureFolder(LayerDir);

            FixNormalMapImporters();
            UpgradeLegacyMaterialsInFolder(Store + "/Supercyan Character Pack Free Sample/Materials/High Quality");
            UpgradeLegacyMaterialsInFolder(Store + "/RPG Tiny Hero Duo/Material");
            MatPack mats = BuildQuaterniusMaterials();
            AssetDatabase.SaveAssets();

            var rng = new System.Random(20261227);
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            TunePipeline();

            Terrain terrain = BuildTerrain();
            TerrainData td = terrain.terrainData;

            Light sun = BuildSunAndSky();
            BuildPostFx();

            var windGo = new GameObject("TF_Wind");
            var windType = Type.GetType("TF_FW_WindController, Assembly-CSharp");
            if (windType != null) windGo.AddComponent(windType);

            // Build clean URP prefabs from Quaternius FBXs
            var qCommonTrees = BuildQuaterniusPrefabSet(mats, new[] { "CommonTree_1", "CommonTree_2", "CommonTree_3", "CommonTree_4", "CommonTree_5" });
            var qPineTrees = BuildQuaterniusPrefabSet(mats, new[] { "Pine_1", "Pine_2", "Pine_3", "Pine_4", "Pine_5" });
            var qTwistedTrees = BuildQuaterniusPrefabSet(mats, new[] { "TwistedTree_1", "TwistedTree_2", "TwistedTree_3", "TwistedTree_4", "TwistedTree_5" });
            var qBushes = BuildQuaterniusPrefabSet(mats, new[] { "Bush_Common", "Bush_Common_Flowers" });
            var qRocks = BuildQuaterniusPrefabSet(mats, new[] { "Rock_Medium_1", "Rock_Medium_2", "Rock_Medium_3" });
            var qPathStones = BuildQuaterniusPrefabSet(mats, new[] { "RockPath_Round_Wide", "RockPath_Round_Thin", "RockPath_Round_Small_1", "RockPath_Round_Small_2" });

            ScatterForests(terrain, rng, qCommonTrees, qPineTrees, qTwistedTrees, qBushes);
            ScatterRocksAndPathStones(terrain, rng, qRocks, qPathStones);
            PaintGrassAndFlowers(td, rng, mats);
            PlaceLandmarkTree(terrain, qCommonTrees, qTwistedTrees, qBushes, qRocks, rng);
            GameObject hero = PlaceHero(terrain);

            var camGo = new GameObject("S0_Camera");
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 2500f;
            cam.fieldOfView = 50f;
            cam.allowHDR = true;
            camGo.tag = "MainCamera";
            var acd = camGo.AddComponent<UniversalAdditionalCameraData>();
            acd.renderPostProcessing = true;
            acd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            acd.antialiasingQuality = AntialiasingQuality.High;

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();

            Directory.CreateDirectory(shotDir);
            bool prevAsync = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            try
            {
                Vector3 heroPos = hero.transform.position;
                Vector3 lm = OnGround(terrain, Landmark);

                // 1. Wide vista from southern ridge looking across the sweeping meadow to the Great Tree, forests & misty mountains
                Vector3 vistaPos = OnGround(terrain, new Vector3(154f, 0f, 94f)) + Vector3.up * 12f;
                Shoot(cam, vistaPos, lm + Vector3.up * 6f, 50f, Path.Combine(shotDir, "S0_01_vista.png"));

                // 2. Third-person over-the-shoulder gameplay view
                Vector3 behind = heroPos - hero.transform.forward * 4.4f + Vector3.up * 2.0f + hero.transform.right * 0.75f;
                Shoot(cam, behind, heroPos + hero.transform.forward * 28f + Vector3.up * 3.8f, 54f, Path.Combine(shotDir, "S0_02_third_person.png"));

                // 3. Low grass & wildflower backlit shot
                Vector3 low = OnGround(terrain, new Vector3(224f, 0f, 198f)) + Vector3.up * 0.65f;
                Vector3 toSun = -sun.transform.forward; toSun.y = 0f; toSun.Normalize();
                Shoot(cam, low, low + toSun * 28f + Vector3.up * 4.2f, 54f, Path.Combine(shotDir, "S0_03_grass_backlit.png"));

                // 4. Forest edge sunlit dappled shade shot
                Vector3 forestView = OnGround(terrain, new Vector3(172f, 0f, 266f)) + Vector3.up * 2.2f;
                Shoot(cam, forestView, OnGround(terrain, new Vector3(204f, 0f, 305f)) + Vector3.up * 5.5f, 52f, Path.Combine(shotDir, "S0_04_forest_edge.png"));

                // 5. Golden-hour vista variant
                ApplyGoldenHour(sun);
                Shoot(cam, vistaPos, lm + Vector3.up * 6f, 50f, Path.Combine(shotDir, "S0_05_golden_hour.png"));

                // 6. Elevated overview of the 400m x 400m slice
                BuildSunAndSky(sun);
                Vector3 over = new Vector3(200f, 168f, -25f);
                Shoot(cam, over, new Vector3(200f, 18f, 225f), 54f, Path.Combine(shotDir, "S0_06_overview.png"));
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = prevAsync;
            }

            BuildSunAndSky(sun);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("[S0] Completed scene & 6 screenshots at " + shotDir);
        }

        // ---------------------------------------------------------------- Material & URP setup

        private static void FixNormalMapImporters()
        {
            string[] normals =
            {
                QTex + "/Bark_NormalTree_Normal.png",
                QTex + "/Bark_TwistedTree_Normal.png",
                QTex + "/Bark_DeadTree_Normal.png"
            };
            foreach (string path in normals)
            {
                if (AssetImporter.GetAtPath(path) is TextureImporter ti && ti.textureType != TextureImporterType.NormalMap)
                {
                    ti.textureType = TextureImporterType.NormalMap;
                    ti.SaveAndReimport();
                }
            }
        }

        private static void UpgradeLegacyMaterialsInFolder(string matFolder)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null || !AssetDatabase.IsValidFolder(matFolder)) return;
            string[] guids = AssetDatabase.FindAssets("t:Material", new[] { matFolder });
            foreach (string g in guids)
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                var m = AssetDatabase.LoadAssetAtPath<Material>(p);
                if (m == null || m.shader == urpLit || m.name.Contains("Skybox")) continue;
                Texture mainTex = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
                Color col = m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
                m.shader = urpLit;
                if (mainTex != null && m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", mainTex);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.14f);
                EditorUtility.SetDirty(m);
            }
        }

        private static MatPack BuildQuaterniusMaterials()
        {
            Shader foliage = Shader.Find("EmoReg/StylizedFoliageURP");
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (foliage == null) throw new Exception("Missing shader EmoReg/StylizedFoliageURP");
            if (urpLit == null) throw new Exception("Missing shader Universal Render Pipeline/Lit");

            var pack = new MatPack
            {
                // Lush Zelda BotW / Genshin Mondstadt emerald-spring meadow grass (balanced blue channel -> no yellow blowout)
                Grass = MakeFoliageMat("M_Q_Grass", foliage, QTex + "/Grass.png",
                    rootCol: new Color(0.28f, 0.56f, 0.34f),
                    tipCol: new Color(0.66f, 0.88f, 0.46f),
                    gradH: 0.90f,
                    shadowTint: new Color(0.26f, 0.48f, 0.50f),
                    upBlend: 0.85f,
                    rimStr: 0.34f,
                    windStr: 0.15f, windH: 0.85f, cutoff: 0.36f),

                LeavesNormal = MakeFoliageMat("M_Q_LeavesNormal", foliage, QTex + "/Leaves_NormalTree_C.png",
                    rootCol: new Color(0.46f, 0.68f, 0.44f),
                    tipCol: new Color(0.76f, 0.92f, 0.56f),
                    gradH: 4.5f,
                    shadowTint: new Color(0.32f, 0.52f, 0.58f),
                    upBlend: 0.52f,
                    rimStr: 0.32f,
                    windStr: 0.09f, windH: 3.5f, cutoff: 0.45f),

                LeavesPine = MakeFoliageMat("M_Q_LeavesPine", foliage, QTex + "/Leaf_Pine_C.png",
                    rootCol: new Color(0.40f, 0.62f, 0.54f),
                    tipCol: new Color(0.64f, 0.82f, 0.64f),
                    gradH: 6.0f,
                    shadowTint: new Color(0.26f, 0.44f, 0.54f),
                    upBlend: 0.48f,
                    rimStr: 0.28f,
                    windStr: 0.08f, windH: 5.0f, cutoff: 0.45f),

                // Soft sunlit golden-apricot autumn accent instead of harsh neon crimson
                LeavesTwisted = MakeFoliageMat("M_Q_LeavesTwisted", foliage, QTex + "/Leaves_TwistedTree_C.png",
                    rootCol: new Color(0.78f, 0.64f, 0.44f),
                    tipCol: new Color(1.02f, 0.86f, 0.56f),
                    gradH: 5.0f,
                    shadowTint: new Color(0.46f, 0.44f, 0.52f),
                    upBlend: 0.55f,
                    rimStr: 0.36f,
                    windStr: 0.10f, windH: 4.0f, cutoff: 0.42f),

                LeavesPlant = MakeFoliageMat("M_Q_LeavesPlant", foliage, QTex + "/Leaves.png",
                    rootCol: new Color(0.38f, 0.64f, 0.40f),
                    tipCol: new Color(0.72f, 0.90f, 0.54f),
                    gradH: 0.7f,
                    shadowTint: new Color(0.30f, 0.50f, 0.52f),
                    upBlend: 0.75f,
                    rimStr: 0.32f,
                    windStr: 0.11f, windH: 0.7f, cutoff: 0.40f),

                Flowers = MakeFoliageMat("M_Q_Flowers", foliage, QTex + "/Flowers.png",
                    rootCol: new Color(0.92f, 0.92f, 0.94f),
                    tipCol: new Color(1.05f, 1.04f, 1.00f),
                    gradH: 0.6f,
                    shadowTint: new Color(0.56f, 0.62f, 0.72f),
                    upBlend: 0.80f,
                    rimStr: 0.35f,
                    windStr: 0.12f, windH: 0.6f, cutoff: 0.40f),

                BarkNormal = MakeLitMat("M_Q_BarkNormal", urpLit, QTex + "/Bark_NormalTree.png", QTex + "/Bark_NormalTree_Normal.png", new Color(0.96f, 0.92f, 0.86f), 0.08f),
                BarkTwisted = MakeLitMat("M_Q_BarkTwisted", urpLit, QTex + "/Bark_TwistedTree.png", QTex + "/Bark_TwistedTree_Normal.png", new Color(0.98f, 0.93f, 0.86f), 0.08f),
                Rocks = MakeLitMat("M_Q_Rocks", urpLit, QTex + "/Rocks_Diffuse.png", null, new Color(0.96f, 0.98f, 1.00f), 0.12f),
                PathRocks = MakeLitMat("M_Q_PathRocks", urpLit, QTex + "/PathRocks_Diffuse.png", null, new Color(0.98f, 0.95f, 0.88f), 0.12f),
                Mushrooms = MakeLitMat("M_Q_Mushrooms", urpLit, QTex + "/Mushrooms.png", null, Color.white, 0.18f),
            };
            return pack;
        }

        private static Material MakeFoliageMat(string name, Shader sh, string texPath,
            Color rootCol, Color tipCol, float gradH, Color shadowTint,
            float upBlend, float rimStr, float windStr, float windH, float cutoff)
        {
            string p = MatDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); }
            else m.shader = sh;

            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            m.SetTexture("_BaseMap", tex);
            m.SetFloat("_Cutoff", cutoff);
            m.SetColor("_RootColor", rootCol);
            m.SetColor("_TipColor", tipCol);
            m.SetFloat("_GradHeight", gradH);
            m.SetColor("_ShadowTint", shadowTint);
            m.SetFloat("_UpNormalBlend", upBlend);
            m.SetColor("_RimColor", new Color(1.0f, 0.96f, 0.58f));
            m.SetFloat("_RimStrength", rimStr);
            m.SetFloat("_WindStrength", windStr);
            m.SetFloat("_WindSpeed", 1.85f);
            m.SetFloat("_WindScale", 0.10f);
            m.SetFloat("_WindHeight", windH);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material MakeLitMat(string name, Shader sh, string texPath, string normalPath, Color tint, float smooth)
        {
            string p = MatDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); }
            else m.shader = sh;

            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Smoothness", smooth);
            if (!string.IsNullOrEmpty(normalPath))
            {
                var n = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
                if (n != null)
                {
                    m.SetTexture("_BumpMap", n);
                    m.EnableKeyword("_NORMALMAP");
                }
            }
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static List<GameObject> BuildQuaterniusPrefabSet(MatPack mats, string[] fbxNames)
        {
            var result = new List<GameObject>();
            foreach (string baseName in fbxNames)
            {
                GameObject pf = BuildSingleQuaterniusPrefab(mats, baseName);
                if (pf != null) result.Add(pf);
            }
            return result;
        }

        private static GameObject BuildSingleQuaterniusPrefab(MatPack mats, string baseName)
        {
            string fbxPath = QFbx + "/" + baseName + ".fbx";
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (src == null)
            {
                Debug.LogWarning("[S0] Missing Quaternius FBX: " + fbxPath);
                return null;
            }

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
            inst.name = "PF_Q_" + baseName;
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            bool isTwisted = baseName.StartsWith("TwistedTree", StringComparison.OrdinalIgnoreCase);
            bool isPine = baseName.StartsWith("Pine", StringComparison.OrdinalIgnoreCase);
            bool isGrass = baseName.StartsWith("Grass", StringComparison.OrdinalIgnoreCase);
            bool isFlower = baseName.StartsWith("Flower", StringComparison.OrdinalIgnoreCase);
            bool isBush = baseName.StartsWith("Bush", StringComparison.OrdinalIgnoreCase);
            bool isRockPath = baseName.StartsWith("RockPath", StringComparison.OrdinalIgnoreCase);
            bool isRock = baseName.StartsWith("Rock", StringComparison.OrdinalIgnoreCase) || baseName.StartsWith("Pebble", StringComparison.OrdinalIgnoreCase);
            bool isPlant = baseName.StartsWith("Fern", StringComparison.OrdinalIgnoreCase) || baseName.StartsWith("Clover", StringComparison.OrdinalIgnoreCase) || baseName.StartsWith("Plant", StringComparison.OrdinalIgnoreCase);
            bool isMushroom = baseName.StartsWith("Mushroom", StringComparison.OrdinalIgnoreCase);

            foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true))
            {
                var orig = r.sharedMaterials;
                var mapped = new Material[orig.Length];
                for (int i = 0; i < orig.Length; i++)
                {
                    string mn = orig[i] != null ? orig[i].name.ToLowerInvariant() : "";
                    string tn = (orig[i] != null && orig[i].HasProperty("_MainTex") && orig[i].GetTexture("_MainTex") != null)
                        ? orig[i].GetTexture("_MainTex").name.ToLowerInvariant()
                        : ((orig[i] != null && orig[i].HasProperty("_BaseMap") && orig[i].GetTexture("_BaseMap") != null)
                            ? orig[i].GetTexture("_BaseMap").name.ToLowerInvariant()
                            : "");
                    string key = mn + " " + tn;

                    if (key.Contains("bark") || key.Contains("trunk") || key.Contains("wood"))
                        mapped[i] = isTwisted ? mats.BarkTwisted : mats.BarkNormal;
                    else if (key.Contains("flower") || key.Contains("petal"))
                        mapped[i] = mats.Flowers;
                    else if (key.Contains("pine"))
                        mapped[i] = mats.LeavesPine;
                    else if (key.Contains("twisted"))
                        mapped[i] = mats.LeavesTwisted;
                    else if (key.Contains("grass"))
                        mapped[i] = mats.Grass;
                    else if (key.Contains("pathrock"))
                        mapped[i] = mats.PathRocks;
                    else if (key.Contains("rock"))
                        mapped[i] = mats.Rocks;
                    else if (key.Contains("mushroom"))
                        mapped[i] = mats.Mushrooms;
                    else if (key.Contains("leaf") || key.Contains("leaves"))
                        mapped[i] = isPine ? mats.LeavesPine : (isTwisted ? mats.LeavesTwisted : ((isFlower || isPlant) ? mats.LeavesPlant : mats.LeavesNormal));
                    else
                    {
                        // Deterministic fallback by FBX type
                        if (isGrass) mapped[i] = mats.Grass;
                        else if (isFlower) mapped[i] = (i == 0 ? mats.LeavesPlant : mats.Flowers);
                        else if (isBush) mapped[i] = (i == 0 ? mats.LeavesNormal : mats.Flowers);
                        else if (isPlant) mapped[i] = mats.LeavesPlant;
                        else if (isRockPath) mapped[i] = mats.PathRocks;
                        else if (isRock) mapped[i] = mats.Rocks;
                        else if (isMushroom) mapped[i] = mats.Mushrooms;
                        else if (isPine) mapped[i] = (i == 0 ? mats.BarkNormal : mats.LeavesPine);
                        else if (isTwisted) mapped[i] = (i == 0 ? mats.BarkTwisted : mats.LeavesTwisted);
                        else mapped[i] = (i == 0 ? mats.BarkNormal : mats.LeavesNormal);
                    }
                }
                r.sharedMaterials = mapped;
            }

            string outPath = PrefabDir + "/PF_Q_" + baseName + ".prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(inst, outPath);
            Object.DestroyImmediate(inst);
            return prefab;
        }

        // ---------------------------------------------------------------- Pipeline / sky / post

        private static void TunePipeline()
        {
            foreach (var rp in new[] { GraphicsSettings.defaultRenderPipeline, QualitySettings.renderPipeline })
            {
                if (rp is UniversalRenderPipelineAsset urp)
                {
                    urp.shadowDistance = 240f;
                    urp.shadowCascadeCount = 4;
                    urp.supportsHDR = true;
                    urp.msaaSampleCount = 4;
                    EditorUtility.SetDirty(urp);
                }
            }
        }

        private static Light BuildSunAndSky(Light existing = null)
        {
            Light sun = existing;
            if (sun == null)
            {
                var go = new GameObject("Sun");
                sun = go.AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = 0.62f;
                go.AddComponent<UniversalAdditionalLightData>();
            }
            sun.color = new Color(1.0f, 0.97f, 0.90f);
            sun.intensity = 1.25f;
            sun.transform.rotation = Quaternion.Euler(38f, 204f, 0f);
            RenderSettings.sun = sun;

            // Fluffy sunlit Ghibli clouds in vibrant azure blue sky
            var sky = AssetDatabase.LoadAssetAtPath<Material>(Store + "/AllSkyFree/Epic_BlueSunset/Epic_BlueSunset.mat");
            if (sky != null) RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.60f, 0.78f, 0.95f);
            RenderSettings.ambientEquatorColor = new Color(0.68f, 0.80f, 0.76f);
            RenderSettings.ambientGroundColor = new Color(0.36f, 0.52f, 0.36f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            // Dreamy Zelda/Mondstadt pastel sky-blue aerial perspective haze
            RenderSettings.fogColor = new Color(0.75f, 0.87f, 0.97f);
            RenderSettings.fogDensity = 0.0026f;
            DynamicGI.UpdateEnvironment();
            return sun;
        }

        private static void ApplyGoldenHour(Light sun)
        {
            sun.color = new Color(1.0f, 0.74f, 0.46f);
            sun.intensity = 1.45f;
            sun.transform.rotation = Quaternion.Euler(11f, 206f, 0f);
            var sky = AssetDatabase.LoadAssetAtPath<Material>(Store + "/AllSkyFree/Cold Sunset/Cold Sunset.mat");
            if (sky == null) sky = AssetDatabase.LoadAssetAtPath<Material>(Store + "/AllSkyFree/Epic_GloriousPink/Epic_GloriousPink.mat");
            if (sky != null) RenderSettings.skybox = sky;
            RenderSettings.ambientSkyColor = new Color(0.78f, 0.64f, 0.70f);
            RenderSettings.ambientEquatorColor = new Color(0.92f, 0.72f, 0.56f);
            RenderSettings.ambientGroundColor = new Color(0.38f, 0.36f, 0.32f);
            RenderSettings.fogColor = new Color(0.94f, 0.76f, 0.62f);
            RenderSettings.fogDensity = 0.0031f;
            DynamicGI.UpdateEnvironment();
        }

        private static void BuildPostFx()
        {
            string path = GenDir + "/S0_PostFX.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }
            foreach (var c in profile.components.ToList()) { profile.Remove(c.GetType()); Object.DestroyImmediate(c, true); }

            var tone = profile.Add<Tonemapping>(true); tone.mode.Override(TonemappingMode.ACES);
            var bloom = profile.Add<Bloom>(true); bloom.threshold.Override(1.12f); bloom.intensity.Override(0.28f); bloom.scatter.Override(0.65f); bloom.tint.Override(new Color(1f, 0.96f, 0.88f));
            var ca = profile.Add<ColorAdjustments>(true); ca.postExposure.Override(0.06f); ca.contrast.Override(6f); ca.saturation.Override(10f);
            var wb = profile.Add<WhiteBalance>(true); wb.temperature.Override(4f); wb.tint.Override(1f);
            var lgg = profile.Add<LiftGammaGain>(true); lgg.lift.Override(new Vector4(0.98f, 1.00f, 1.03f, 0.02f)); lgg.gain.Override(new Vector4(1.02f, 1.01f, 0.97f, 0.01f));
            var vig = profile.Add<Vignette>(true); vig.intensity.Override(0.12f); vig.smoothness.Override(0.55f);
            foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            var vgo = new GameObject("Global PostFX");
            var vol = vgo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;
        }

        // ---------------------------------------------------------------- Terrain

        private static float Perlin(float x, float y) => Mathf.PerlinNoise(x, y);

        private static float Fbm(float x, float y, int oct)
        {
            float a = 0.5f, f = 1f, s = 0f, n = 0f;
            for (int i = 0; i < oct; i++) { s += a * Perlin(x * f + 13.1f * i, y * f + 7.7f * i); n += a; a *= 0.5f; f *= 2.03f; }
            return s / n;
        }

        private static float PathCenterX(float z) => 200f + 22f * Mathf.Sin(z / 38f) + 7f * Mathf.Sin(z / 13f);

        private static float Height01(float wx, float wz)
        {
            float u = wx / Size, v = wz / Size;
            float dx = (wx - 200f) / 200f, dz = (wz - 200f) / 200f;
            float d = Mathf.Sqrt(dx * dx + dz * dz);

            float meadow = 0.032f + 0.048f * Fbm(u * 3.0f, v * 3.0f, 4);
            // Southern viewing hill
            float hill = 0.11f * Mathf.Exp(-(((wx - 154f) * (wx - 154f)) + ((wz - 92f) * (wz - 92f))) / (2f * 40f * 40f));
            // Landmark Windrise-like knoll
            float mound = 0.035f * Mathf.Exp(-(((wx - Landmark.x) * (wx - Landmark.x)) + ((wz - Landmark.z) * (wz - Landmark.z))) / (2f * 20f * 20f));
            // Outer mountain ring for expansive horizon
            float ring = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 1.04f, d));
            float peaks = ring * (0.42f + 0.58f * Fbm(u * 5.2f + 3f, v * 5.2f + 9f, 5));
            float h = meadow + hill + mound + peaks * 0.88f;

            if (wz < 236f)
            {
                float pd = Mathf.Abs(wx - PathCenterX(wz));
                h -= 0.004f * Mathf.Clamp01(1f - pd / 6f);
            }
            return Mathf.Clamp01(h);
        }

        private static Terrain BuildTerrain()
        {
            string tdPath = GenDir + "/S0_TerrainData.asset";
            AssetDatabase.DeleteAsset(tdPath);
            var td = new TerrainData { heightmapResolution = 513, alphamapResolution = 512 };
            td.size = new Vector3(Size, MaxH, Size);

            int hr = td.heightmapResolution;
            var heights = new float[hr, hr];
            for (int y = 0; y < hr; y++)
                for (int x = 0; x < hr; x++)
                    heights[y, x] = Height01(x / (float)(hr - 1) * Size, y / (float)(hr - 1) * Size);
            td.SetHeights(0, 0, heights);

            // Create clean bright painterly TerrainLayer copies so distant hills & paths feel luminous like Hyrule/Mondstadt
            string L = TF + "/Textures/Terrain/";
            var srcGrass = AssetDatabase.LoadAssetAtPath<TerrainLayer>(L + "TL_fwOF_Grass_01 1.terrainlayer");
            var srcMoss  = AssetDatabase.LoadAssetAtPath<TerrainLayer>(L + "TL_fwOF_TerrainMoss_01.terrainlayer");
            var srcSoil  = AssetDatabase.LoadAssetAtPath<TerrainLayer>(L + "TL_fwOF_Soil_01.terrainlayer");
            var srcRock  = AssetDatabase.LoadAssetAtPath<TerrainLayer>(L + "TL_fwOF_RockSurf_02.terrainlayer");
            if (srcGrass == null || srcMoss == null || srcSoil == null || srcRock == null)
                throw new Exception("TriForge terrain layers missing.");

            var layers = new[]
            {
                MakeStylizedTerrainLayer("S0_TL_Grass", srcGrass, new Color(0.56f, 0.78f, 0.40f), 14f),
                MakeStylizedTerrainLayer("S0_TL_Moss",  srcMoss,  new Color(0.48f, 0.72f, 0.44f), 18f),
                MakeStylizedTerrainLayer("S0_TL_Path",  srcSoil,  new Color(0.90f, 0.80f, 0.60f), 10f),
                MakeStylizedTerrainLayer("S0_TL_Cliff", srcRock,  new Color(0.68f, 0.74f, 0.80f), 22f),
            };
            td.terrainLayers = layers;

            int ar = td.alphamapResolution;
            var alpha = new float[ar, ar, 4];
            for (int y = 0; y < ar; y++)
            {
                for (int x = 0; x < ar; x++)
                {
                    float nx = x / (float)(ar - 1), nz = y / (float)(ar - 1);
                    float wx = nx * Size, wz = nz * Size;
                    float slope = td.GetSteepness(nx, nz);
                    float hgt = td.GetInterpolatedHeight(nx, nz);
                    float rock = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(23f, 36f, slope)) + Mathf.Clamp01((hgt - 48f) / 22f) * 0.55f;
                    float moss = Mathf.Clamp01(Fbm(nx * 8.5f, nz * 8.5f, 3) * 1.75f - 0.72f);
                    float soil = 0f;
                    if (wz < 242f)
                    {
                        float pd = Mathf.Abs(wx - PathCenterX(wz)) + (Perlin(wx * 0.25f, wz * 0.25f) - 0.5f) * 1.6f;
                        soil = Mathf.Clamp01(1f - (pd - 1.3f) / 1.7f);
                    }
                    float grass = 1f;
                    rock = Mathf.Clamp01(rock); soil *= 1f - rock;
                    grass = Mathf.Clamp01(grass - rock - soil - moss * 0.55f);
                    moss *= Mathf.Clamp01(1f - rock - soil);
                    float sum = grass + moss + soil + rock + 1e-5f;
                    alpha[y, x, 0] = grass / sum; alpha[y, x, 1] = moss / sum; alpha[y, x, 2] = soil / sum; alpha[y, x, 3] = rock / sum;
                }
            }
            td.SetAlphamaps(0, 0, alpha);
            AssetDatabase.CreateAsset(td, tdPath);

            GameObject tgo = Terrain.CreateTerrainGameObject(td);
            tgo.name = "S0_Terrain";
            var t = tgo.GetComponent<Terrain>();
            t.drawInstanced = true;
            t.heightmapPixelError = 4f;
            t.basemapDistance = 650f;
            t.detailObjectDistance = 160f;
            t.detailObjectDensity = 1f;
            t.treeDistance = 2000f;
            return t;
        }

        private static TerrainLayer MakeStylizedTerrainLayer(string name, TerrainLayer src, Color brightTint, float tileSize)
        {
            string p = LayerDir + "/" + name + ".terrainlayer";
            AssetDatabase.DeleteAsset(p);
            // Generate a subtle painterly noise-modulated albedo texture so distant hills are bright and cohesive (not dark realistic dirt)
            string texPath = LayerDir + "/" + name + "_Albedo.png";
            var tex = new Texture2D(128, 128, TextureFormat.RGB24, true);
            for (int y = 0; y < 128; y++)
            {
                for (int x = 0; x < 128; x++)
                {
                    float n = Mathf.PerlinNoise(x * 0.09f + name.Length * 3.1f, y * 0.09f) * 0.14f - 0.07f;
                    Color c = new Color(
                        Mathf.Clamp01(brightTint.r + n),
                        Mathf.Clamp01(brightTint.g + n * 1.1f),
                        Mathf.Clamp01(brightTint.b + n * 0.7f));
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            File.WriteAllBytes(Path.GetFullPath(texPath), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);
            var importedTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);

            var tl = new TerrainLayer
            {
                diffuseTexture = importedTex,
                normalMapTexture = src != null ? src.normalMapTexture : null,
                normalScale = 0.25f,
                smoothness = 0.06f,
                metallic = 0f,
                tileSize = new Vector2(tileSize, tileSize),
            };
            AssetDatabase.CreateAsset(tl, p);
            return tl;
        }

        private static Vector3 OnGround(Terrain t, Vector3 p)
        {
            p.y = t.SampleHeight(new Vector3(p.x, 0f, p.z)) + t.transform.position.y;
            return p;
        }

        private static bool InPlayArea(float x, float z) =>
            Mathf.Sqrt((x - 200f) * (x - 200f) + (z - 200f) * (z - 200f)) < 152f;

        private static float DistToPath(float x, float z) => z < 242f ? Mathf.Abs(x - PathCenterX(z)) : 999f;

        // ---------------------------------------------------------------- Grass & Flowers (GPU Instanced Terrain Details)

        private static GameObject MakeDetailPrefabFromSingleMesh(GameObject src, string name, out float meshHeight)
        {
            meshHeight = 1f;
            if (src == null) return null;
            var mf = src.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(m => m.sharedMesh != null);
            var mr = mf != null ? mf.GetComponent<MeshRenderer>() : null;
            if (mf == null || mr == null) return null;
            meshHeight = Mathf.Max(0.01f, mf.sharedMesh.bounds.size.y * mf.transform.lossyScale.y);
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mr.sharedMaterials;
            string path = GenDir + "/" + name + ".prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        private static void PaintGrassAndFlowers(TerrainData td, System.Random rng, MatPack mats)
        {
            var qGrassShort = BuildSingleQuaterniusPrefab(mats, "Grass_Common_Short");
            var qGrassTall = BuildSingleQuaterniusPrefab(mats, "Grass_Common_Tall");
            var qGrassWispy = BuildSingleQuaterniusPrefab(mats, "Grass_Wispy_Tall");
            var qFlower3 = BuildSingleQuaterniusPrefab(mats, "Flower_3_Group");
            var qFlower4 = BuildSingleQuaterniusPrefab(mats, "Flower_4_Group");
            var qClover = BuildSingleQuaterniusPrefab(mats, "Clover_1");
            var tfGrass = AssetDatabase.LoadAssetAtPath<GameObject>(TF + "/Prefabs/P_fwOF_Grass_M_1.prefab");

            var defs = new List<(GameObject src, string name, float minH, float maxH, float wide)>
            {
                (qGrassShort, "DT_Q_GrassShort", 0.34f, 0.56f, 1.15f),
                (qGrassTall,  "DT_Q_GrassTall",  0.50f, 0.85f, 1.10f),
                (qGrassWispy, "DT_Q_GrassWispy", 0.45f, 0.76f, 1.15f),
                (qFlower3,    "DT_Q_Flower3",    0.38f, 0.65f, 1.12f),
                (qFlower4,    "DT_Q_Flower4",    0.38f, 0.62f, 1.12f),
                (qClover,     "DT_Q_Clover",     0.22f, 0.34f, 1.20f),
            };

            var protos = new List<DetailPrototype>();
            var kinds = new List<int>();
            for (int i = 0; i < defs.Count; i++)
            {
                var d = defs[i];
                var pf = MakeDetailPrefabFromSingleMesh(d.src, d.name, out float mh);
                if (pf == null) continue;
                float sMin = d.minH / mh, sMax = d.maxH / mh;
                protos.Add(new DetailPrototype
                {
                    prototype = pf,
                    usePrototypeMesh = true,
                    useInstancing = true,
                    renderMode = DetailRenderMode.VertexLit,
                    minHeight = sMin, maxHeight = sMax,
                    minWidth = sMin * d.wide, maxWidth = sMax * d.wide,
                    noiseSpread = 0.35f,
                    alignToGround = 0.45f,
                    positionJitter = 0.95f,
                    density = 1f,
                    healthyColor = Color.white,
                    dryColor = new Color(0.95f, 0.98f, 0.84f),
                });
                kinds.Add(i);
            }
            td.detailPrototypes = protos.ToArray();
            td.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
            const int dr = 1024;
            td.SetDetailResolution(dr, 32);

            for (int p = 0; p < protos.Count; p++)
            {
                var map = new int[dr, dr];
                int kind = kinds[p];
                for (int y = 0; y < dr; y++)
                {
                    for (int x = 0; x < dr; x++)
                    {
                        float nx = x / (float)(dr - 1), nz = y / (float)(dr - 1);
                        float wx = nx * Size, wz = nz * Size;
                        if (td.GetSteepness(nx, nz) > 30f) continue;
                        if (td.GetInterpolatedHeight(nx, nz) > 45f) continue;
                        float pathD = DistToPath(wx, wz);
                        if (pathD < 1.55f) continue;

                        float n = Fbm(wx * 0.032f, wz * 0.032f, 3);
                        float flowerPatch = Fbm(wx * 0.055f + 31f, wz * 0.055f + 17f, 2);
                        float r = (float)rng.NextDouble();
                        int c = 0;
                        switch (kind)
                        {
                            case 0: c = r < 0.90f ? (n > 0.45f ? 3 : 2) : 0; break;           // lush emerald grass carpet
                            case 1: c = (n > 0.52f && r < 0.62f) ? 2 : 0; break;              // gentle tall grass swells
                            case 2: c = (n > 0.42f && r < 0.42f) ? 1 : 0; break;              // wispy highlights
                            case 3: c = (flowerPatch > 0.52f && r < 0.48f) ? 1 : 0; break;    // wildflower meadows
                            case 4: c = (flowerPatch > 0.56f && r < 0.38f) ? 1 : 0; break;    // secondary wildflower
                            case 5: c = (n < 0.48f && r < 0.32f) ? 1 : 0; break;              // clover filler
                        }
                        if (pathD < 3.0f) c = Mathf.Min(c, 1);
                        map[y, x] = c;
                    }
                }
                td.SetDetailLayer(0, 0, p, map);
            }
        }

        // ---------------------------------------------------------------- Forests, Rocks & Landmarks

        private static GameObject SpawnScaled(GameObject src, Vector3 pos, float targetHeight, float yaw, Transform parent)
        {
            if (src == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src, parent);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            var rends = go.GetComponentsInChildren<Renderer>();
            if (rends.Length > 0)
            {
                var lod = go.GetComponent<LODGroup>();
                Renderer[] use = rends;
                if (lod != null && lod.GetLODs().Length > 0) use = lod.GetLODs()[0].renderers.Where(r => r != null).ToArray();
                if (use.Length == 0) use = rends;
                Bounds b = use[0].bounds; foreach (var r in use) b.Encapsulate(r.bounds);
                float h = Mathf.Max(0.01f, b.size.y);
                go.transform.localScale *= targetHeight / h;
            }
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic);
            return go;
        }

        private static void ScatterForests(Terrain t, System.Random rng,
            List<GameObject> qCommon, List<GameObject> qPine, List<GameObject> qTwisted, List<GameObject> qBushes)
        {
            var root = new GameObject("Forests").transform;
            var tfTree = AssetDatabase.LoadAssetAtPath<GameObject>(TF + "/Prefabs/P_fwOF_Tree_M_2.prefab");
            var tfSap = AssetDatabase.LoadAssetAtPath<GameObject>(TF + "/Prefabs/P_fwOF_TreeSapling_02B.prefab");

            var masses = new (Vector2 c, float r, int n)[]
            {
                (new Vector2(200f, 316f), 74f, 190),  // northern deep forest behind the Great Tree
                (new Vector2(318f, 228f), 48f, 88),   // eastern grove
                (new Vector2(78f,  248f), 54f, 98),   // western grove
                (new Vector2(302f, 112f), 38f, 46),   // south-east copse
                (new Vector2(90f,  118f), 34f, 36),   // south-west copse
            };

            foreach (var m in masses)
            {
                for (int i = 0; i < m.n; i++)
                {
                    double a = rng.NextDouble() * Math.PI * 2;
                    double rr = Math.Sqrt(rng.NextDouble()) * m.r;
                    float x = m.c.x + (float)(Math.Cos(a) * rr);
                    float z = m.c.y + (float)(Math.Sin(a) * rr);
                    if (x < 8 || z < 8 || x > Size - 8 || z > Size - 8) continue;
                    if (DistToPath(x, z) < 5.5f) continue;
                    if (Vector2.Distance(new Vector2(x, z), new Vector2(Landmark.x, Landmark.z)) < 24f) continue;
                    if (Vector2.Distance(new Vector2(x, z), new Vector2(Spawn.x, Spawn.z)) < 32f) continue;

                    float pick = (float)rng.NextDouble();
                    GameObject pf; float h;
                    // Pure cohesive Quaternius stylized forest (fresh green deciduous + alpine pines + rare warm golden accent)
                    if (pick < 0.48f && qCommon.Count > 0) { pf = qCommon[rng.Next(qCommon.Count)]; h = 9.0f + (float)rng.NextDouble() * 5.5f; }
                    else if (pick < 0.82f && qPine.Count > 0) { pf = qPine[rng.Next(qPine.Count)]; h = 11.0f + (float)rng.NextDouble() * 6.5f; }
                    else if (pick < 0.89f && qTwisted.Count > 0) { pf = qTwisted[rng.Next(qTwisted.Count)]; h = 8.0f + (float)rng.NextDouble() * 3.5f; }
                    else if (qBushes.Count > 0) { pf = qBushes[rng.Next(qBushes.Count)]; h = 1.4f + (float)rng.NextDouble() * 1.1f; }
                    else { pf = tfTree; h = 10f; }

                    SpawnScaled(pf, OnGround(t, new Vector3(x, 0, z)) - Vector3.up * 0.18f, h, (float)rng.NextDouble() * 360f, root);
                }
            }

            // Picturesque scattered meadow trees & flowering bushes
            for (int i = 0; i < 32; i++)
            {
                float x = 45f + (float)rng.NextDouble() * 310f;
                float z = 50f + (float)rng.NextDouble() * 215f;
                if (!InPlayArea(x, z) || DistToPath(x, z) < 9f) continue;
                if (Vector2.Distance(new Vector2(x, z), new Vector2(Spawn.x, Spawn.z)) < 34f) continue;
                if (Vector2.Distance(new Vector2(x, z), new Vector2(Landmark.x, Landmark.z)) < 26f) continue;

                bool isBush = rng.NextDouble() < 0.45 && qBushes.Count > 0;
                GameObject pf = isBush
                    ? qBushes[rng.Next(qBushes.Count)]
                    : (qCommon.Count > 0 ? qCommon[rng.Next(qCommon.Count)] : tfTree);
                float h = isBush ? 1.3f + (float)rng.NextDouble() * 0.9f : 7.5f + (float)rng.NextDouble() * 4.5f;
                SpawnScaled(pf, OnGround(t, new Vector3(x, 0, z)) - Vector3.up * 0.15f, h, (float)rng.NextDouble() * 360f, root);
            }

            // Distant pine treeline along the surrounding mountain slopes
            for (int i = 0; i < 280; i++)
            {
                double a = rng.NextDouble() * Math.PI * 2;
                float rr = 148f + (float)rng.NextDouble() * 38f;
                float x = 200f + (float)(Math.Cos(a) * rr);
                float z = 200f + (float)(Math.Sin(a) * rr);
                if (x < 6 || z < 6 || x > Size - 6 || z > Size - 6) continue;
                if (t.terrainData.GetSteepness(x / Size, z / Size) > 34f) continue;
                GameObject pf = qPine.Count > 0 ? qPine[rng.Next(qPine.Count)] : tfTree;
                SpawnScaled(pf, OnGround(t, new Vector3(x, 0, z)) - Vector3.up * 0.2f, 9.5f + (float)rng.NextDouble() * 6.5f, (float)rng.NextDouble() * 360f, root);
            }
        }

        private static void ScatterRocksAndPathStones(Terrain t, System.Random rng,
            List<GameObject> qRocks, List<GameObject> qPathStones)
        {
            var root = new GameObject("Rocks").transform;
            var tfRock = AssetDatabase.LoadAssetAtPath<GameObject>(TF + "/Prefabs/P_fwOF_Rock_01.prefab");
            var tfStone = AssetDatabase.LoadAssetAtPath<GameObject>(TF + "/Prefabs/P_fwOF_Stone_01.prefab");

            for (int i = 0; i < 65; i++)
            {
                float x = 35f + (float)rng.NextDouble() * 330f;
                float z = 35f + (float)rng.NextDouble() * 330f;
                if (!InPlayArea(x, z) || DistToPath(x, z) < 3.5f) continue;
                if (Vector2.Distance(new Vector2(x, z), new Vector2(Spawn.x, Spawn.z)) < 12f) continue;
                bool useQ = rng.NextDouble() < 0.70 && qRocks.Count > 0;
                GameObject pf = useQ ? qRocks[rng.Next(qRocks.Count)] : (rng.NextDouble() < 0.5 ? tfRock : tfStone);
                float h = 0.8f + (float)rng.NextDouble() * 2.2f;
                var go = SpawnScaled(pf, OnGround(t, new Vector3(x, 0, z)) - Vector3.up * (h * 0.25f), h, (float)rng.NextDouble() * 360f, root);
                if (go != null) go.transform.rotation *= Quaternion.Euler((float)rng.NextDouble() * 10f - 5f, 0f, (float)rng.NextDouble() * 10f - 5f);
            }

            // Natural stepping stones along the meadow dirt path
            if (qPathStones.Count > 0)
            {
                for (float z = 105f; z < 236f; z += 4.2f)
                {
                    float px = PathCenterX(z) + ((float)rng.NextDouble() - 0.5f) * 1.1f;
                    var pf = qPathStones[rng.Next(qPathStones.Count)];
                    SpawnScaled(pf, OnGround(t, new Vector3(px, 0, z)) - Vector3.up * 0.04f, 0.14f + (float)rng.NextDouble() * 0.08f, (float)rng.NextDouble() * 360f, root);
                }
            }
        }

        private static void PlaceLandmarkTree(Terrain t, List<GameObject> qCommon, List<GameObject> qTwisted, List<GameObject> qBushes, List<GameObject> qRocks, System.Random rng)
        {
            // Lush emerald Windrise-style Great Oak landmark (with golden sunlit bush ring)
            GameObject mainTree = qCommon.Count >= 3 ? qCommon[2] : (qTwisted.Count > 0 ? qTwisted[0] : null);
            Vector3 center = OnGround(t, Landmark);
            var go = SpawnScaled(mainTree, center - Vector3.up * 0.45f, 23f, 28f, null);
            if (go != null) go.name = "Landmark_GreatTree";

            var ringRoot = new GameObject("Landmark_GroveRing").transform;
            // Ring of flowering bushes & mossy rocks around the Windrise-style Great Tree
            for (int i = 0; i < 9; i++)
            {
                float a = i / 9f * Mathf.PI * 2f + 0.3f;
                float r = 6.5f + (float)rng.NextDouble() * 3.5f;
                Vector3 pos = new Vector3(Landmark.x + Mathf.Cos(a) * r, 0f, Landmark.z + Mathf.Sin(a) * r);
                if (qBushes.Count > 0)
                    SpawnScaled(qBushes[i % qBushes.Count], OnGround(t, pos) - Vector3.up * 0.12f, 1.4f + (float)rng.NextDouble() * 0.8f, (float)rng.NextDouble() * 360f, ringRoot);
                if (i % 2 == 0 && qRocks.Count > 0)
                {
                    Vector3 rp = new Vector3(Landmark.x + Mathf.Cos(a + 0.25f) * (r + 1.4f), 0f, Landmark.z + Mathf.Sin(a + 0.25f) * (r + 1.4f));
                    SpawnScaled(qRocks[i % qRocks.Count], OnGround(t, rp) - Vector3.up * 0.3f, 1.2f + (float)rng.NextDouble() * 0.9f, (float)rng.NextDouble() * 360f, ringRoot);
                }
            }
        }

        private static GameObject PlaceHero(Terrain t)
        {
            // Stylized fantasy explorer (RPG Tiny Hero Duo Polyart, peaceful explorer with weapons hidden)
            string rpgPath = Store + "/RPG Tiny Hero Duo/Prefab/FemaleCharacterPolyart.prefab";
            string fallbackPath = Store + "/Supercyan Character Pack Free Sample/Prefabs/Base/High Quality/FreeSample_male_1.prefab";
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(rpgPath) ?? AssetDatabase.LoadAssetAtPath<GameObject>(fallbackPath);
            // Place near the sandy path edge so character reads clearly above lush grass
            Vector3 heroSpawn = new Vector3(PathCenterX(166f) + 0.6f, 0f, 166f);
            var go = SpawnScaled(src, OnGround(t, heroSpawn), 1.55f, 0f, null);
            if (go == null)
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                go.transform.position = OnGround(t, heroSpawn) + Vector3.up;
            }
            // Hide any sword/shield meshes for peaceful emotion-regulation explorer look
            foreach (Transform child in go.GetComponentsInChildren<Transform>(true))
            {
                string n = child.name.ToLowerInvariant();
                if (n.Contains("sword") || n.Contains("shield") || n.Contains("weapon"))
                    child.gameObject.SetActive(false);
            }
            go.name = "Hero_Placeholder";
            Vector3 look = OnGround(t, Landmark) - go.transform.position; look.y = 0f;
            go.transform.rotation = Quaternion.LookRotation(look.normalized);
            GameObjectUtility.SetStaticEditorFlags(go, 0);
            return go;
        }

        // ---------------------------------------------------------------- Capture

        private static void Shoot(Camera cam, Vector3 pos, Vector3 target, float fov, string file)
        {
            const int W = 1920, H = 1080;
            cam.transform.position = pos;
            cam.transform.rotation = Quaternion.LookRotation(target - pos);
            cam.fieldOfView = fov;
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            cam.targetTexture = rt;
            for (int i = 0; i < 4; i++) cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            File.WriteAllBytes(file, tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(tex);
            rt.Release(); Object.DestroyImmediate(rt);
            Debug.Log("[S0] Shot " + file);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
