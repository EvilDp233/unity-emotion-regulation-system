using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace EmoReg.EditorTools
{
    /// <summary>
    /// M1/M2/M3 Small Magic Scene Upgrade, Full Physics Integration & 16-Shot GPU Capture Builder
    /// for 05_OpenWorld_SylvaRealm.unity (Unity 6000.3.23f1 + URP 17.3.0).
    /// Idempotent and non-destructive to legacy scenes 00..04, PANAS 20-item, and 3-CSV telemetry.
    /// </summary>
    public static class M1SmallMagicUpgradeBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/OpenWorld/05_OpenWorld_SylvaRealm.unity";
        private const string LegacyMenuScene = "Assets/_Project/Scenes/00_Bootstrap_Menu.unity";
        private const string LegacyDawnScene = "Assets/_Project/Scenes/01_Happy_DawnValley.unity";
        private const string LegacyDuskScene = "Assets/_Project/Scenes/02_Happy_DuskLake.unity";
        private const string LegacyRainScene = "Assets/_Project/Scenes/03_Sad_RainForest.unity";
        private const string LegacyGorgeScene = "Assets/_Project/Scenes/04_Sad_FireflyGorge.unity";

        private const string ModelRoot = "Assets/_Project/Art/Models/StylizedWorld";
        private const string TexRoot = ModelRoot + "/Textures";
        private const string M1Root = "Assets/_Project/Art/Generated/M1_SmallMagic";
        private const string M1MatDir = M1Root + "/Materials";
        private const string M1TexDir = M1Root + "/Textures";
        private const string M1MeshDir = M1Root + "/Meshes";
        private const string M1PrefabDir = M1Root + "/Prefabs";
        private const string M1DetailDir = M1Root + "/Details";
        private const string M1LayerDir = M1Root + "/TerrainLayers";
        private const string M2HeroDir = "Assets/_Project/Art/Generated/M2_Hero";

        private const string S1GenDir = "Assets/_Project/Art/Generated/S1_World";
        private const string S2GenDir = "Assets/_Project/Art/Generated/S2_Atmosphere";
        private const string Store = "Assets/StoreImported";
        private const string KevinFemRoot = Store + "/Kevin Iglesias/Human Animations/Animations/Female";
        private const string RpgHeroRoot = Store + "/RPG Tiny Hero Duo";
        private const string ArtCatalogPath = "Assets/_Project/Config/Catalog/ArtCatalog.asset";
        private const string RegistryPath = "Assets/Resources/EmoReg/AppConfigRegistry.asset";
        private const string BiomeProfilePath = S2GenDir + "/S2_OpenWorldBiomeProfile.asset";

        private const string ShotDirM1 = @"E:\Uni-Emo-Reg_Sys\docs\visual\screenshots\M1";
        private const string ShotDirM2 = @"E:\Uni-Emo-Reg_Sys\docs\visual\screenshots\M2";

        private const float WorldSize = 400f;
        private const float WaterLevel = 12.6f;

        private static readonly Vector2 GreatTreePos = new Vector2(200f, 208f);
        private static readonly Vector2 DawnValleyCenter = new Vector2(196f, 108f);
        private static readonly Vector2 DuskLakeCenter = new Vector2(96f, 200f);
        private static readonly Vector2 DuskPierStart = new Vector2(138f, 200f);
        private static readonly Vector2 DuskPierEnd = new Vector2(116f, 200f);
        private static readonly Vector2 RainForestCenter = new Vector2(198f, 304f);
        private static readonly Vector2 RainShrinePos = new Vector2(198f, 318f);
        private static readonly Vector2 FireflyGorgeCenter = new Vector2(304f, 204f);
        private static readonly Vector2 FireflyOverlook = new Vector2(344f, 204f);

        // Dedicated open lush meadow clearing for flagship Small Magic sanctuary framing
        private static readonly Vector2 SmallMagicHeroXZ = new Vector2(184f, 146f);

        private static readonly Color PeriwinkleHazeColor = new Color(0.706f, 0.808f, 0.941f, 1f); // #B4CEF0

        private sealed class M1Materials
        {
            public Material BroadleafCanopy;
            public Material BroadleafGoldenCanopy;
            public Material ConiferCanopy;
            public Material Bark;
            public Material GrassTall;
            public Material GrassLush;
            public Material FlowerStem;
            public Material FlowerBlue;
            public Material FlowerRed;
            public Material FlowerWhite;
            public Material FlowerYellow;
            public Material FlowerCenter;
            public Material FlowerCenterDark;
            public Material DetailFlowerBlue;
            public Material DetailFlowerRed;
            public Material DetailFlowerWhite;
            public Material DetailFlowerYellow;
            public Material StaffWood;
            public Material StaffCrystal;
            public Material StaffGold;
            public Material FairySkin;
            public Material FairyHair;
            public Material FairyEye;
            public Material FairyDress;
            public Material FairyPetal;
            public Material FairyGlow;
            public Material FairyWing;
            public Material LanternWood;
            public Material LanternMetal;
            public Material LanternPaper;
            public Material LanternGlow;
            public Material LotusPetal;
            public Material LotusPad;
            public Material UpdraftWindParticle;
            public Material UpdraftRibbon;
            public Material BushLush;
        }

        private sealed class M1Prefabs
        {
            public List<GameObject> Broadleafs = new List<GameObject>();
            public GameObject BroadleafGolden;
            public GameObject GreatTreeHero;
            public List<GameObject> Conifers = new List<GameObject>();
            public GameObject GrassTall;
            public GameObject GrassLush;
            public GameObject FlowerBlue;
            public GameObject FlowerRed;
            public GameObject FlowerWhite;
            public GameObject FlowerYellow;
            public GameObject ResonanceStaff;
            public GameObject FlowerFairy;
            public GameObject HangingLantern;
            public GameObject LakeFloatLantern;
            public GameObject HeroPlayer;
            // v4 ArtCatalog 10/10 + Open World Landmark prefabs
            public GameObject GlowMote;
            public GameObject MemoryLantern;
            public GameObject EchoPillar;
            public GameObject ScenicStone;
            public GameObject DawnValleyArch;
            public GameObject DuskLakePavilionPier;
            public GameObject RainForestShrine;
            public GameObject FireflyGorgeGate;
            public GameObject CentralPlazaRing;
        }

        [MenuItem("EmoReg/Sandbox/M1-M3 升级 Small Magic 开放世界并拍摄 16 张图")]
        public static void BuildAndCaptureMenu() => BuildAndCapture();

        public static void BuildAndCaptureBatch()
        {
            try
            {
                BuildAndCapture();
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError("[M1] FAILED: " + ex);
                EditorApplication.Exit(1);
            }
        }

        [MenuItem("EmoReg/Sandbox/刷新草花互动弯曲参数 (v5.0)")]
        public static void RefreshFoliageBendStrengthsMenu()
        {
            RefreshFoliageBendStrengths();
        }

        public static void RefreshFoliageBendStrengthsBatch()
        {
            try
            {
                RefreshFoliageBendStrengths();
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError("[M1] RefreshFoliageBendStrengthsBatch FAILED: " + ex);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>
        /// Refreshes persisted M1 foliage material _PlayerBendStrength assets in-place:
        /// DetailFlower* and prefab Flower* -> 0.42f, GrassTall / GrassLush -> 0.78f.
        /// </summary>
        public static int RefreshFoliageBendStrengths()
        {
            var targets = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase)
            {
                { "M_SM_GrassTall", 0.78f },
                { "M_SM_GrassLush", 0.78f },
                { "M_SM_FlowerStem", 0.42f },
                { "M_SM_FlowerBlue", 0.42f },
                { "M_SM_FlowerRed", 0.42f },
                { "M_SM_FlowerWhite", 0.42f },
                { "M_SM_FlowerYellow", 0.42f },
                { "M_SM_FlowerCenter", 0.42f },
                { "M_SM_FlowerCenterDark", 0.42f },
                { "M_SM_DetailFlowerBlue", 0.42f },
                { "M_SM_DetailFlowerRed", 0.42f },
                { "M_SM_DetailFlowerWhite", 0.42f },
                { "M_SM_DetailFlowerYellow", 0.42f }
            };

            int updated = 0;
            foreach (var kv in targets)
            {
                string matPath = M1MatDir + "/" + kv.Key + ".mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null || !mat.HasProperty("_PlayerBendStrength")) continue;

                float cur = mat.GetFloat("_PlayerBendStrength");
                if (Mathf.Abs(cur - kv.Value) > 0.001f)
                {
                    mat.SetFloat("_PlayerBendStrength", kv.Value);
                    EditorUtility.SetDirty(mat);
                    updated++;
                }
            }

            if (updated > 0)
            {
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }

            Debug.Log($"[M1] RefreshFoliageBendStrengths complete: updated={updated} materials (DetailFlower*=0.42, GrassTall/Lush=0.78).");
            return updated;
        }

        private static void BuildAndCapture()
        {
            if (!File.Exists(Path.GetFullPath(ScenePath)))
                throw new Exception("Base open world scene missing: " + ScenePath);

            EnsureFolder(M1Root);
            EnsureFolder(M1MatDir);
            EnsureFolder(M1TexDir);
            EnsureFolder(M1MeshDir);
            EnsureFolder(M1PrefabDir);
            EnsureFolder(M1DetailDir);
            EnsureFolder(M1LayerDir);
            EnsureFolder(M2HeroDir);

            // Step A: Configure FBX & Texture importers FIRST (so meshes have custom normals + readable flag)
            ConfigureStylizedTextures();
            ConfigureStylizedFbxImporters();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // Step B: CRITICAL Unity 6 rule — Open target scene FIRST before creating/loading Materials or ScriptableObjects!
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Terrain terrain = Object.FindFirstObjectByType<Terrain>();
            if (terrain == null)
                throw new Exception("World_Terrain not found in " + ScenePath);

            // Step C: Build URP 17 materials, all 27 Blender prefabs, Original Hero prefab & ArtCatalog 10/10
            M1Materials mats = BuildM1Materials();
            M1Prefabs prefabs = BuildM1Prefabs(mats);
            BuildV4PropsAndLandmarks(prefabs);
            prefabs.HeroPlayer = BuildOriginalHeroPlayerPrefab(prefabs.ResonanceStaff);
            UpdateArtCatalog(prefabs);
            AssetDatabase.SaveAssets();

            // Step D: Upgrade Biome Profile & Terrain Layers for Pastel Periwinkle Aerial Perspective
            OpenWorldBiomeProfile biomeProfile = UpgradeBiomeProfilePeriwinkle();
            UpgradeTerrainLayersAndColor(terrain.terrainData);

            // Step E: Non-destructively upgrade scene foliage, landmarks, lanterns, updrafts, colliders, hero & controllers
            var rng = new System.Random(20261229);
            FixOverhangingCanyonRocks(terrain);
            UpgradeLandmarksAndLanterns(terrain, prefabs, rng);
            BuildOuterHorizonRim(terrain, prefabs, rng);
            RebuildForestsWithBlenderTrees(terrain, prefabs, mats, rng);
            BuildLakeFloatingLanterns(prefabs);
            BuildUpdraftZones(terrain, mats);
            RebuildTerrainGrassAndFlowers(terrain, prefabs, mats, rng);
            UpgradeForegroundDetails(terrain, prefabs, rng);

            // Step F: Wire Hero, Flower Fairy, FoliageInteractionBridge, VFX Rig, Magic Controller, OrbitCamera & StageController
            GameObject hero = WireHeroAndCompanion(terrain, prefabs, out HeroAnimatorDriver heroDriver,
                out ThirdPersonMotor heroMotor, out FlowerFairyController fairyCtrl, out GameObject fairyVisual,
                out EmotionResonanceVfxRig vfxRig, out EmotionMagicController magicCtrl, out FoliageInteractionBridge foliageBridge);

            Camera cam = ConfigureMainCamera(hero.transform, out OrbitCameraController orbitCam);
            heroMotor.BindCamera(orbitCam);
            WireStageController();

            // Refresh OpenWorldAtmosphereController references (especially newly placed hanging/floating lantern lights!)
            OpenWorldAtmosphereController atmoCtrl = Object.FindFirstObjectByType<OpenWorldAtmosphereController>();
            if (atmoCtrl != null)
            {
                atmoCtrl.biomeProfile = biomeProfile;
                atmoCtrl.followTarget = hero.transform;
                EditorUtility.SetDirty(atmoCtrl);
            }

            // Step G: Run WorldColliderAuditor across the upgraded scene
            string colliderAudit = WorldColliderAuditor.AuditAndAttachSceneColliders(
                out int treeCols, out int rockCols, out int missingRemoved);
            Debug.Log("[M1] " + colliderAudit);
            if (treeCols <= 50 || rockCols <= 30)
            {
                Debug.LogWarning($"[M1] Collider counts lower than expected: trees={treeCols}, rocks/props={rockCols}");
            }

            // Ensure scene is registered at index 5 in EditorBuildSettings (preserving 00..04 at 0..4)
            RegisterBuildSettingsWithOpenWorld();

            // Save clean daytime play-ready scene BEFORE captures (and again cleanly AFTER captures)
            ResetSceneToCleanPlayReadyState(terrain, atmoCtrl, hero, heroDriver, fairyCtrl, vfxRig, foliageBridge, cam);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();

            // Step H: Capture all 16 deterministic 1920x1080 GPU screenshots (M1: 8, M2: 8)
            CaptureAll16Screenshots(terrain, atmoCtrl, cam, hero, heroDriver, fairyCtrl, fairyVisual, vfxRig, magicCtrl, foliageBridge, prefabs);

            // Step I: Restore scene cleanly to play-ready daytime state and save
            ResetSceneToCleanPlayReadyState(terrain, atmoCtrl, hero, heroDriver, fairyCtrl, vfxRig, foliageBridge, cam);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();

            Debug.Log($"[M1] Upgrade complete! treeColliders={treeCols}, rockAndPropColliders={rockCols}, missingRemoved={missingRemoved}. Captured 16 screenshots to {ShotDirM1} and {ShotDirM2}.");
        }

        // =========================================================================
        // 1. Importer Configuration (Preserve Blender Custom Spherical Normals!)
        // =========================================================================

        private static void ConfigureStylizedTextures()
        {
            ConfigureTexture(TexRoot + "/Tex_SM_LeafCluster.png", alphaIsTransparency: true, TextureWrapMode.Clamp, sRGB: true);
            ConfigureTexture(TexRoot + "/Tex_SM_PineNeedle.png", alphaIsTransparency: true, TextureWrapMode.Clamp, sRGB: true);
            ConfigureTexture(TexRoot + "/Tex_SM_FairyWing.png", alphaIsTransparency: true, TextureWrapMode.Clamp, sRGB: true);
            ConfigureTexture(TexRoot + "/Tex_SM_Bark.png", alphaIsTransparency: false, TextureWrapMode.Repeat, sRGB: true);
        }

        private static void ConfigureTexture(string path, bool alphaIsTransparency, TextureWrapMode wrapMode, bool sRGB)
        {
            if (AssetImporter.GetAtPath(path) is TextureImporter ti)
            {
                bool changed = false;
                if (ti.textureType != TextureImporterType.Default) { ti.textureType = TextureImporterType.Default; changed = true; }
                if (ti.sRGBTexture != sRGB) { ti.sRGBTexture = sRGB; changed = true; }
                if (ti.alphaIsTransparency != alphaIsTransparency) { ti.alphaIsTransparency = alphaIsTransparency; changed = true; }
                if (ti.wrapMode != wrapMode) { ti.wrapMode = wrapMode; changed = true; }
                if (!ti.mipmapEnabled) { ti.mipmapEnabled = true; changed = true; }
                if (ti.mipMapsPreserveCoverage != alphaIsTransparency) { ti.mipMapsPreserveCoverage = alphaIsTransparency; changed = true; }
                if (alphaIsTransparency && Mathf.Abs(ti.alphaTestReferenceValue - 0.38f) > 0.01f) { ti.alphaTestReferenceValue = 0.38f; changed = true; }
                if (ti.filterMode != FilterMode.Trilinear) { ti.filterMode = FilterMode.Trilinear; changed = true; }
                if (ti.textureCompression != TextureImporterCompression.CompressedHQ) { ti.textureCompression = TextureImporterCompression.CompressedHQ; changed = true; }

                if (changed) ti.SaveAndReimport();
            }
        }

        private static void ConfigureStylizedFbxImporters()
        {
            string[] fbxFiles = Directory.GetFiles(Path.GetFullPath(ModelRoot), "*.fbx", SearchOption.TopDirectoryOnly);
            int reimported = 0;
            foreach (string fullPath in fbxFiles)
            {
                string assetPath = ModelRoot + "/" + Path.GetFileName(fullPath);
                if (AssetImporter.GetAtPath(assetPath) is ModelImporter mi)
                {
                    bool changed = false;
                    if (mi.importNormals != ModelImporterNormals.Import) { mi.importNormals = ModelImporterNormals.Import; changed = true; }
                    if (!mi.isReadable) { mi.isReadable = true; changed = true; }
                    if (mi.materialImportMode != ModelImporterMaterialImportMode.ImportViaMaterialDescription)
                    {
                        mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                        changed = true;
                    }
                    if (mi.importAnimation) { mi.importAnimation = false; changed = true; }
                    if (mi.importCameras) { mi.importCameras = false; changed = true; }
                    if (mi.importLights) { mi.importLights = false; changed = true; }

                    if (changed)
                    {
                        mi.SaveAndReimport();
                        reimported++;
                    }
                }
            }
            Debug.Log($"[M1] Audited {fbxFiles.Length} StylizedWorld FBXs (reimported={reimported}, ImportNormals=Import, isReadable=true).");
        }

        // =========================================================================
        // 2. URP 17 Stylized Materials
        // =========================================================================

        private static M1Materials BuildM1Materials()
        {
            Shader canopySh = Shader.Find("EmoReg/StylizedTreeCanopyURP") ?? throw new Exception("Missing shader EmoReg/StylizedTreeCanopyURP");
            Shader foliageSh = Shader.Find("EmoReg/StylizedFoliageURP") ?? throw new Exception("Missing shader EmoReg/StylizedFoliageURP");
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? throw new Exception("Missing Universal Render Pipeline/Lit");
            Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit") ?? urpLit;
            Shader urpParticles = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");

            Texture2D texLeaf = AssetDatabase.LoadAssetAtPath<Texture2D>(TexRoot + "/Tex_SM_LeafCluster.png");
            Texture2D texPine = AssetDatabase.LoadAssetAtPath<Texture2D>(TexRoot + "/Tex_SM_PineNeedle.png");
            Texture2D texBark = AssetDatabase.LoadAssetAtPath<Texture2D>(TexRoot + "/Tex_SM_Bark.png");
            Texture2D texWing = AssetDatabase.LoadAssetAtPath<Texture2D>(TexRoot + "/Tex_SM_FairyWing.png");

            var mats = new M1Materials();

            // Broadleaf Ghibli Canopy (Sunlit #C8E655 -> Mid #54A656 -> Cool Teal Shadow #2E5F6E)
            mats.BroadleafCanopy = CreateOrUpdateMat("M_SM_BroadleafCanopy", canopySh, m =>
            {
                m.SetTexture("_BaseMap", texLeaf);
                m.SetFloat("_Cutoff", 0.36f);
                m.SetColor("_SunTipColor", Hex("#C8E655"));
                m.SetColor("_MidColor", Hex("#54A656"));
                m.SetColor("_ShadowTint", Hex("#2E5F6E"));
                m.SetFloat("_ShadowSmoothMin", 0.24f);
                m.SetFloat("_ShadowSmoothMax", 0.72f);
                m.SetFloat("_VertexAOStrength", 0.68f);
                m.SetFloat("_HeightGradStrength", 0.36f);
                m.SetColor("_RimColor", new Color(0.95f, 1.0f, 0.64f, 1f));
                m.SetFloat("_RimStrength", 0.50f);
                m.SetFloat("_RimPower", 3.0f);
                m.SetFloat("_WindStrength", 0.12f);
                m.SetFloat("_WindSpeed", 1.55f);
                m.SetFloat("_WindScale", 0.10f);
                m.SetFloat("_LeafFlutter", 0.048f);
                m.SetFloat("_AerialHazeScale", 1.0f);
                m.enableInstancing = true;
            });

            // Golden Dawn Broadleaf Accent Canopy (for Dawn Valley / Dusk Lake Islet / Firefly Overlook)
            mats.BroadleafGoldenCanopy = CreateOrUpdateMat("M_SM_BroadleafCanopy_Golden", canopySh, m =>
            {
                m.SetTexture("_BaseMap", texLeaf);
                m.SetFloat("_Cutoff", 0.36f);
                m.SetColor("_SunTipColor", Hex("#FFE36E"));
                m.SetColor("_MidColor", Hex("#E89F38"));
                m.SetColor("_ShadowTint", Hex("#594769"));
                m.SetFloat("_ShadowSmoothMin", 0.24f);
                m.SetFloat("_ShadowSmoothMax", 0.74f);
                m.SetFloat("_VertexAOStrength", 0.64f);
                m.SetFloat("_HeightGradStrength", 0.34f);
                m.SetColor("_RimColor", new Color(1.0f, 0.92f, 0.56f, 1f));
                m.SetFloat("_RimStrength", 0.54f);
                m.SetFloat("_RimPower", 3.0f);
                m.SetFloat("_WindStrength", 0.12f);
                m.SetFloat("_WindSpeed", 1.55f);
                m.SetFloat("_LeafFlutter", 0.045f);
                m.SetFloat("_AerialHazeScale", 1.0f);
                m.enableInstancing = true;
            });

            // Conifer Canopy (Sunlit #86C75E -> Mid #3D8C66 -> Cool Shadow #234F63)
            mats.ConiferCanopy = CreateOrUpdateMat("M_SM_ConiferCanopy", canopySh, m =>
            {
                m.SetTexture("_BaseMap", texPine);
                m.SetFloat("_Cutoff", 0.34f);
                m.SetColor("_SunTipColor", Hex("#86C75E"));
                m.SetColor("_MidColor", Hex("#3D8C66"));
                m.SetColor("_ShadowTint", Hex("#234F63"));
                m.SetFloat("_ShadowSmoothMin", 0.25f);
                m.SetFloat("_ShadowSmoothMax", 0.72f);
                m.SetFloat("_VertexAOStrength", 0.65f);
                m.SetFloat("_HeightGradStrength", 0.30f);
                m.SetColor("_RimColor", new Color(0.76f, 0.96f, 0.68f, 1f));
                m.SetFloat("_RimStrength", 0.42f);
                m.SetFloat("_RimPower", 3.2f);
                m.SetFloat("_WindStrength", 0.08f);
                m.SetFloat("_WindSpeed", 1.45f);
                m.SetFloat("_WindScale", 0.10f);
                m.SetFloat("_LeafFlutter", 0.032f);
                m.SetFloat("_AerialHazeScale", 1.0f);
                m.enableInstancing = true;
            });

            // Stylized Matte Bark
            mats.Bark = CreateOrUpdateMat("M_SM_Bark", urpLit, m =>
            {
                m.SetTexture("_BaseMap", texBark);
                m.SetColor("_BaseColor", new Color(0.88f, 0.78f, 0.68f, 1f));
                m.SetFloat("_Smoothness", 0.08f);
                m.SetFloat("_Metallic", 0f);
                m.enableInstancing = true;
            });

            // Waist-High Lush Interactive Grass (Rich Small Magic Emerald #125238 -> Mid #2FA846 -> Fresh Spring Tip #64CE44)
            mats.GrassTall = MakeInteractiveFoliageMat("M_SM_GrassTall", foliageSh, null,
                rootCol: Hex("#12543A"), tipCol: Hex("#5EC842"), gradH: 1.15f,
                shadowTint: new Color(0.14f, 0.38f, 0.44f, 1f), upBlend: 0.84f, rimStr: 0.28f,
                windStr: 0.16f, windH: 1.05f, playerBend: 0.78f, pulseBend: 1.25f, gustStr: 0.22f, aoStr: 0.68f);
            mats.GrassTall.SetColor("_GustTintColor", new Color(0.84f, 1.04f, 0.62f, 1f));
            mats.GrassTall.SetColor("_RimColor", new Color(0.74f, 0.98f, 0.56f, 1f));
            EditorUtility.SetDirty(mats.GrassTall);

            mats.GrassLush = MakeInteractiveFoliageMat("M_SM_GrassLush", foliageSh, null,
                rootCol: Hex("#0F4A34"), tipCol: Hex("#50BA3E"), gradH: 0.92f,
                shadowTint: new Color(0.12f, 0.36f, 0.42f, 1f), upBlend: 0.84f, rimStr: 0.24f,
                windStr: 0.14f, windH: 0.84f, playerBend: 0.78f, pulseBend: 1.20f, gustStr: 0.20f, aoStr: 0.66f);
            mats.GrassLush.SetColor("_GustTintColor", new Color(0.82f, 1.02f, 0.60f, 1f));
            mats.GrassLush.SetColor("_RimColor", new Color(0.72f, 0.96f, 0.54f, 1f));
            EditorUtility.SetDirty(mats.GrassLush);

            // Starry Micro-Wildflower Materials (for prefabs)
            mats.FlowerStem = MakeInteractiveFoliageMat("M_SM_FlowerStem", foliageSh, null,
                rootCol: Hex("#1F6B4E"), tipCol: Hex("#54C45E"), gradH: 0.70f,
                shadowTint: new Color(0.24f, 0.48f, 0.52f, 1f), upBlend: 0.80f, rimStr: 0.30f,
                windStr: 0.14f, windH: 0.74f, playerBend: 0.42f, pulseBend: 1.15f, gustStr: 0.14f, aoStr: 0.45f);

            mats.FlowerBlue = MakeInteractiveFoliageMat("M_SM_FlowerBlue", foliageSh, null,
                rootCol: Hex("#2A68F0"), tipCol: Hex("#4D8EFF"), gradH: 0.85f,
                shadowTint: new Color(0.32f, 0.50f, 0.86f, 1f), upBlend: 0.82f, rimStr: 0.38f,
                windStr: 0.14f, windH: 0.74f, playerBend: 0.42f, pulseBend: 1.15f, gustStr: 0.08f, aoStr: 0.20f);

            mats.FlowerRed = MakeInteractiveFoliageMat("M_SM_FlowerRed", foliageSh, null,
                rootCol: Hex("#E44438"), tipCol: Hex("#FF685A"), gradH: 0.85f,
                shadowTint: new Color(0.68f, 0.30f, 0.34f, 1f), upBlend: 0.82f, rimStr: 0.38f,
                windStr: 0.14f, windH: 0.74f, playerBend: 0.42f, pulseBend: 1.15f, gustStr: 0.08f, aoStr: 0.20f);

            mats.FlowerWhite = MakeInteractiveFoliageMat("M_SM_FlowerWhite", foliageSh, null,
                rootCol: Hex("#E6EDF8"), tipCol: Hex("#FFFDF5"), gradH: 0.85f,
                shadowTint: new Color(0.64f, 0.74f, 0.86f, 1f), upBlend: 0.82f, rimStr: 0.34f,
                windStr: 0.14f, windH: 0.74f, playerBend: 0.42f, pulseBend: 1.15f, gustStr: 0.06f, aoStr: 0.15f);

            mats.FlowerYellow = MakeInteractiveFoliageMat("M_SM_FlowerYellow", foliageSh, null,
                rootCol: Hex("#F2BC30"), tipCol: Hex("#FFE368"), gradH: 0.85f,
                shadowTint: new Color(0.72f, 0.58f, 0.30f, 1f), upBlend: 0.82f, rimStr: 0.36f,
                windStr: 0.14f, windH: 0.74f, playerBend: 0.42f, pulseBend: 1.15f, gustStr: 0.08f, aoStr: 0.18f);

            mats.FlowerCenter = MakeInteractiveFoliageMat("M_SM_FlowerCenter", foliageSh, null,
                rootCol: Hex("#E6A420"), tipCol: Hex("#FFE066"), gradH: 0.85f,
                shadowTint: new Color(0.65f, 0.50f, 0.25f, 1f), upBlend: 0.82f, rimStr: 0.20f,
                windStr: 0.14f, windH: 0.74f, playerBend: 0.42f, pulseBend: 1.15f, gustStr: 0.04f, aoStr: 0.15f);

            mats.FlowerCenterDark = MakeInteractiveFoliageMat("M_SM_FlowerCenterDark", foliageSh, null,
                rootCol: Hex("#2E2028"), tipCol: Hex("#4A3440"), gradH: 0.85f,
                shadowTint: new Color(0.24f, 0.18f, 0.24f, 1f), upBlend: 0.80f, rimStr: 0.10f,
                windStr: 0.14f, windH: 0.74f, playerBend: 0.42f, pulseBend: 1.15f, gustStr: 0.02f, aoStr: 0.20f);

            // Harmonized Ghibli pastel micro-wildflower palettes (softer saturation, less confetti noise!)
            Texture2D palBlue = CreateFlowerPaletteTex("Tex_SM_FlowerPal_Blue", Hex("#349052"), Hex("#5A8CD8"), Hex("#F0CE6E"));
            Texture2D palRed = CreateFlowerPaletteTex("Tex_SM_FlowerPal_Red", Hex("#349052"), Hex("#DC7668"), Hex("#432E34"));
            Texture2D palWhite = CreateFlowerPaletteTex("Tex_SM_FlowerPal_White", Hex("#349052"), Hex("#F5F1E6"), Hex("#ECCB6A"));
            Texture2D palYellow = CreateFlowerPaletteTex("Tex_SM_FlowerPal_Yellow", Hex("#349052"), Hex("#EDCB68"), Hex("#C98E34"));

            mats.DetailFlowerBlue = MakeInteractiveFoliageMat("M_SM_DetailFlowerBlue", foliageSh, palBlue,
                new Color(0.92f, 0.94f, 0.98f, 1f), new Color(1.06f, 1.06f, 1.08f, 1f), 0.78f,
                new Color(0.42f, 0.56f, 0.78f, 1f), 0.82f, 0.34f, 0.14f, 0.74f, 0.42f, 1.15f, 0.08f, 0.22f);

            mats.DetailFlowerRed = MakeInteractiveFoliageMat("M_SM_DetailFlowerRed", foliageSh, palRed,
                new Color(0.95f, 0.93f, 0.93f, 1f), new Color(1.08f, 1.04f, 1.04f, 1f), 0.78f,
                new Color(0.56f, 0.44f, 0.48f, 1f), 0.82f, 0.34f, 0.14f, 0.74f, 0.42f, 1.15f, 0.08f, 0.22f);

            mats.DetailFlowerWhite = MakeInteractiveFoliageMat("M_SM_DetailFlowerWhite", foliageSh, palWhite,
                new Color(0.90f, 0.94f, 0.98f, 1f), new Color(1.06f, 1.06f, 1.04f, 1f), 0.78f,
                new Color(0.54f, 0.64f, 0.78f, 1f), 0.82f, 0.32f, 0.14f, 0.74f, 0.42f, 1.15f, 0.06f, 0.18f);

            mats.DetailFlowerYellow = MakeInteractiveFoliageMat("M_SM_DetailFlowerYellow", foliageSh, palYellow,
                new Color(0.95f, 0.94f, 0.88f, 1f), new Color(1.08f, 1.05f, 0.98f, 1f), 0.78f,
                new Color(0.58f, 0.56f, 0.42f, 1f), 0.82f, 0.34f, 0.14f, 0.74f, 0.42f, 1.15f, 0.08f, 0.20f);

            // Resonance Staff Materials
            mats.StaffWood = CreateOrUpdateMat("M_SM_StaffWood", urpLit, m =>
            {
                m.SetTexture("_BaseMap", texBark);
                m.SetColor("_BaseColor", new Color(0.76f, 0.56f, 0.38f, 1f));
                m.SetFloat("_Smoothness", 0.28f);
                m.enableInstancing = true;
            });
            mats.StaffCrystal = CreateOrUpdateMat("M_SM_StaffCrystal", urpLit, m =>
            {
                m.SetColor("_BaseColor", Hex("#66FAFF"));
                m.SetFloat("_Smoothness", 0.86f);
                m.SetColor("_EmissionColor", new Color(0.28f, 0.96f, 1.0f, 1f) * 3.4f);
                m.EnableKeyword("_EMISSION");
                m.enableInstancing = true;
            });
            mats.StaffGold = CreateOrUpdateMat("M_SM_StaffGold", urpLit, m =>
            {
                m.SetColor("_BaseColor", Hex("#F2D078"));
                m.SetFloat("_Metallic", 0.65f);
                m.SetFloat("_Smoothness", 0.64f);
                m.SetColor("_EmissionColor", new Color(0.95f, 0.78f, 0.38f, 1f) * 0.45f);
                m.EnableKeyword("_EMISSION");
                m.enableInstancing = true;
            });

            // Flower Fairy Companion Materials
            mats.FairySkin = MakeSimpleLit("M_SM_FairySkin", urpLit, new Color(1.0f, 0.91f, 0.86f, 1f), 0.18f, 0f, null);
            mats.FairyHair = MakeSimpleLit("M_SM_FairyHair", urpLit, new Color(0.80f, 0.64f, 0.90f, 1f), 0.24f, 0f, new Color(0.22f, 0.16f, 0.30f) * 0.35f);
            mats.FairyEye = MakeSimpleLit("M_SM_FairyEye", urpLit, new Color(0.18f, 0.48f, 0.78f, 1f), 0.82f, 0f, null);
            mats.FairyDress = MakeSimpleLit("M_SM_FairyDress", urpLit, new Color(0.46f, 0.86f, 0.74f, 1f), 0.22f, 0f, new Color(0.16f, 0.46f, 0.40f) * 0.35f);
            mats.FairyPetal = MakeSimpleLit("M_SM_FairyPetal", urpLit, new Color(0.98f, 0.84f, 0.94f, 1f), 0.20f, 0f, new Color(0.48f, 0.32f, 0.46f) * 0.40f);
            mats.FairyGlow = MakeSimpleLit("M_SM_FairyGlow", urpLit, new Color(0.88f, 1.0f, 0.98f, 1f), 0.45f, 0f, new Color(0.50f, 0.98f, 0.96f) * 2.5f);
            mats.FairyWing = CreateOrUpdateMat("M_SM_FairyWing", urpUnlit, m =>
            {
                m.SetTexture("_BaseMap", texWing);
                // URP/Unlit Transparent with crisp alpha-fade ensures alpha==0 pixels are 100% invisible (zero rectangular quad!)
                m.SetColor("_BaseColor", new Color(0.92f, 1.08f, 1.18f, 0.92f));
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.SetFloat("_Cull", (float)CullMode.Off);
                m.SetFloat("_AlphaClip", 0f);
                m.DisableKeyword("_EMISSION");
                m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)RenderQueue.Transparent + 5;
            });

            // Hanging & Lake Float Lantern Materials
            mats.LanternWood = CreateOrUpdateMat("M_SM_LanternWood", urpLit, m =>
            {
                m.SetTexture("_BaseMap", texBark);
                m.SetColor("_BaseColor", new Color(0.72f, 0.56f, 0.40f, 1f));
                m.SetFloat("_Smoothness", 0.14f);
                m.enableInstancing = true;
            });
            mats.LanternMetal = MakeSimpleLit("M_SM_LanternMetal", urpLit, new Color(0.34f, 0.32f, 0.28f, 1f), 0.52f, 0.60f, null);
            mats.LanternPaper = MakeSimpleLit("M_SM_LanternPaper", urpLit, new Color(1.0f, 0.95f, 0.82f, 1f), 0.12f, 0f, new Color(1.0f, 0.80f, 0.44f) * 1.45f);
            mats.LanternGlow = CreateOrUpdateMat("M_SM_LanternGlow", urpUnlit, m =>
            {
                Color hdr = new Color(1.0f, 0.86f, 0.48f, 1f) * 3.8f;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", hdr);
                if (m.HasProperty("_Color")) m.SetColor("_Color", hdr);
                m.enableInstancing = true;
            });
            mats.LotusPetal = MakeSimpleLit("M_SM_LotusPetal", urpLit, new Color(1.0f, 0.88f, 0.90f, 1f), 0.24f, 0f, new Color(1.0f, 0.74f, 0.66f) * 0.72f);
            mats.LotusPad = MakeSimpleLit("M_SM_LotusPad", urpLit, new Color(0.24f, 0.58f, 0.42f, 1f), 0.18f, 0f, null);

            // Updraft Spiral Wind Ring Particle Material (saved asset so zero missing/in-memory materials!)
            Texture2D updraftTex = AssetDatabase.LoadAssetAtPath<Texture2D>(S2GenDir + "/Textures/Tex_S2_WindRibbon.png");
            mats.UpdraftWindParticle = CreateOrUpdateMat("M_SM_UpdraftWindRing", urpParticles, m =>
            {
                if (updraftTex != null && m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", updraftTex);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.62f, 0.98f, 0.98f, 0.78f));
                if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
                if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 2f);
                if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)BlendMode.One);
                if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.EnableKeyword("_BLENDMODE_ADD");
                m.renderQueue = (int)RenderQueue.Transparent;
            });

            Shader ribbonSh = Shader.Find("EmoReg/EnergyRibbonURP") ?? urpUnlit;
            mats.UpdraftRibbon = CreateOrUpdateMat("M_SM_UpdraftHelixRibbon", ribbonSh, m =>
            {
                if (m.HasProperty("_Color")) m.SetColor("_Color", new Color(0.45f, 0.98f, 1.0f, 1f) * 1.15f);
                if (m.HasProperty("_CoreTint")) m.SetColor("_CoreTint", new Color(0.92f, 1.0f, 1.0f, 1f) * 1.35f);
                if (m.HasProperty("_FlowSpeed")) m.SetFloat("_FlowSpeed", 1.8f);
                if (m.HasProperty("_Opacity")) m.SetFloat("_Opacity", 0.78f);
                if (m.HasProperty("_EdgeSoftness")) m.SetFloat("_EdgeSoftness", 0.55f);
                if (m.HasProperty("_LoopUV")) m.SetFloat("_LoopUV", 0f);
            });

            // Lush Understory Bush Material harmonizing with Small Magic palette
            mats.BushLush = MakeInteractiveFoliageMat("M_SM_BushLush", foliageSh, texLeaf,
                rootCol: Hex("#236E52"), tipCol: Hex("#8FD850"), gradH: 1.6f,
                shadowTint: Hex("#295866"), upBlend: 0.70f, rimStr: 0.36f,
                windStr: 0.08f, windH: 1.4f, playerBend: 0.35f, pulseBend: 0.45f, gustStr: 0.16f, aoStr: 0.40f);
            mats.BushLush.SetFloat("_Cutoff", 0.38f);
            EditorUtility.SetDirty(mats.BushLush);

            return mats;
        }

        private static Material MakeInteractiveFoliageMat(string name, Shader sh, Texture2D map,
            Color rootCol, Color tipCol, float gradH, Color shadowTint,
            float upBlend, float rimStr, float windStr, float windH,
            float playerBend, float pulseBend, float gustStr, float aoStr)
        {
            return CreateOrUpdateMat(name, sh, m =>
            {
                m.SetTexture("_BaseMap", map);
                m.SetFloat("_Cutoff", 0.38f);
                m.SetColor("_RootColor", rootCol);
                m.SetColor("_TipColor", tipCol);
                m.SetFloat("_GradHeight", gradH);
                m.SetColor("_ShadowTint", shadowTint);
                m.SetFloat("_UpNormalBlend", upBlend);
                m.SetColor("_RimColor", new Color(0.95f, 1.0f, 0.68f, 1f));
                m.SetFloat("_RimStrength", rimStr);
                m.SetFloat("_WindStrength", windStr);
                m.SetFloat("_WindSpeed", 1.80f);
                m.SetFloat("_WindScale", 0.11f);
                m.SetFloat("_WindHeight", windH);
                m.SetFloat("_PlayerBendStrength", playerBend);
                m.SetFloat("_PulseBendStrength", pulseBend);
                m.SetColor("_PulseGlowColor", new Color(0.38f, 0.98f, 0.94f, 1f));
                m.SetColor("_GustTintColor", new Color(0.95f, 1.04f, 0.56f, 1f));
                m.SetFloat("_GustTintStrength", gustStr);
                m.SetFloat("_VertexAOStrength", aoStr);
                m.SetFloat("_AerialHazeScale", 0.95f);
                m.enableInstancing = true;
            });
        }

        private static Material MakeSimpleLit(string name, Shader urpLit, Color col, float smoothness, float metallic, Color? emission)
        {
            return CreateOrUpdateMat(name, urpLit, m =>
            {
                m.SetColor("_BaseColor", col);
                m.SetFloat("_Smoothness", smoothness);
                m.SetFloat("_Metallic", metallic);
                if (emission.HasValue)
                {
                    m.SetColor("_EmissionColor", emission.Value);
                    m.EnableKeyword("_EMISSION");
                }
                else
                {
                    m.DisableKeyword("_EMISSION");
                }
                m.enableInstancing = true;
            });
        }

        private static Texture2D CreateFlowerPaletteTex(string name, Color stemCol, Color petalCol, Color centerCol)
        {
            string assetPath = M1TexDir + "/" + name + ".png";
            const int W = 96, H = 8;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    Color c = x < 32 ? stemCol : (x < 64 ? petalCol : centerCol);
                    c.a = 1f;
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            File.WriteAllBytes(Path.GetFullPath(assetPath), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(assetPath) is TextureImporter ti)
            {
                ti.filterMode = FilterMode.Point;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.mipmapEnabled = false;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static Material CreateOrUpdateMat(string name, Shader sh, Action<Material> configure)
        {
            string path = M1MatDir + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(sh);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = sh;
            }
            configure?.Invoke(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // =========================================================================
        // 3. Build Real Prefabs for ALL 17 Blender FBXs
        // =========================================================================

        private static M1Prefabs BuildM1Prefabs(M1Materials mats)
        {
            var p = new M1Prefabs();

            p.Broadleafs.Add(BuildStylizedPrefab("SM_Broadleaf_A", "PF_SM_Broadleaf_A", mats, isConifer: false, goldenVariant: false));
            p.Broadleafs.Add(BuildStylizedPrefab("SM_Broadleaf_B", "PF_SM_Broadleaf_B", mats, isConifer: false, goldenVariant: false));
            p.Broadleafs.Add(BuildStylizedPrefab("SM_Broadleaf_C", "PF_SM_Broadleaf_C", mats, isConifer: false, goldenVariant: false));
            p.BroadleafGolden = BuildStylizedPrefab("SM_Broadleaf_B", "PF_SM_Broadleaf_B_Golden", mats, isConifer: false, goldenVariant: true);
            p.GreatTreeHero = BuildStylizedPrefab("SM_GreatTree_Hero", "PF_SM_GreatTree_Hero", mats, isConifer: false, goldenVariant: false);

            p.Conifers.Add(BuildStylizedPrefab("SM_Conifer_A", "PF_SM_Conifer_A", mats, isConifer: true, goldenVariant: false));
            p.Conifers.Add(BuildStylizedPrefab("SM_Conifer_B", "PF_SM_Conifer_B", mats, isConifer: true, goldenVariant: false));
            p.Conifers.Add(BuildStylizedPrefab("SM_Conifer_C", "PF_SM_Conifer_C", mats, isConifer: true, goldenVariant: false));

            p.GrassTall = BuildStylizedPrefab("SM_GrassClump_Tall", "PF_SM_GrassClump_Tall", mats, false, false, overrideGrassMat: mats.GrassTall);
            p.GrassLush = BuildStylizedPrefab("SM_GrassClump_Lush", "PF_SM_GrassClump_Lush", mats, false, false, overrideGrassMat: mats.GrassLush);

            p.FlowerBlue = BuildStylizedPrefab("SM_Flower_Blue", "PF_SM_Flower_Blue", mats, false, false);
            p.FlowerRed = BuildStylizedPrefab("SM_Flower_Red", "PF_SM_Flower_Red", mats, false, false);
            p.FlowerWhite = BuildStylizedPrefab("SM_Flower_White", "PF_SM_Flower_White", mats, false, false);
            p.FlowerYellow = BuildStylizedPrefab("SM_Flower_Yellow", "PF_SM_Flower_Yellow", mats, false, false);

            // Resonance Staff with explicit StaffTipAnchor at floating crystal center (0, 0.97, 0)
            p.ResonanceStaff = BuildStylizedPrefab("SM_ResonanceStaff", "PF_SM_ResonanceStaff", mats, false, false, postSetup: inst =>
            {
                var tip = new GameObject("StaffTipAnchor");
                tip.transform.SetParent(inst.transform, false);
                tip.transform.localPosition = new Vector3(0f, 0.97f, 0f);
                tip.transform.localRotation = Quaternion.identity;
            });

            // Flower Fairy (verify Wing_L & Wing_R exist!)
            p.FlowerFairy = BuildStylizedPrefab("SM_FlowerFairy", "PF_SM_FlowerFairy", mats, false, false, postSetup: inst =>
            {
                Transform wl = FindChildRecursive(inst.transform, "Wing_L");
                Transform wr = FindChildRecursive(inst.transform, "Wing_R");
                if (wl == null || wr == null)
                    throw new Exception("PF_SM_FlowerFairy missing Wing_L or Wing_R!");

                foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (mr.name == "Wing_L" || mr.name == "Wing_R")
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                }
            });

            // Hanging Lantern (with SwayingLanternPhysics + Point Light attached to LanternPivot)
            p.HangingLantern = BuildStylizedPrefab("SM_HangingLantern", "PF_SM_HangingLantern", mats, false, false, postSetup: inst =>
            {
                Transform pivot = FindChildRecursive(inst.transform, "LanternPivot");
                var sway = inst.AddComponent<SwayingLanternPhysics>();
                sway.lanternPivot = pivot != null ? pivot : inst.transform;

                Transform lightParent = pivot != null ? pivot : inst.transform;
                var lightGo = new GameObject("LanternLight");
                lightGo.transform.SetParent(lightParent, false);
                lightGo.transform.localPosition = new Vector3(0f, -0.36f, 0f);
                var pt = lightGo.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.color = new Color(1.0f, 0.80f, 0.44f);
                pt.range = 16f;
                pt.intensity = 4.0f;
            });

            // Lake Floating Wish Lantern (with LakeFloatingLantern + warm glow Point Light)
            p.LakeFloatLantern = BuildStylizedPrefab("SM_LakeFloatLantern", "PF_SM_LakeFloatLantern", mats, false, false, postSetup: inst =>
            {
                var fl = inst.AddComponent<LakeFloatingLantern>();
                fl.waterLevel = WaterLevel;
                fl.floatHeightOffset = 0.01f;

                var lightGo = new GameObject("FloatLanternLight");
                lightGo.transform.SetParent(inst.transform, false);
                lightGo.transform.localPosition = new Vector3(0f, 0.24f, 0f);
                var pt = lightGo.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.color = new Color(1.0f, 0.80f, 0.46f);
                pt.range = 9.5f;
                pt.intensity = 2.6f;
            });

            return p;
        }

        private static GameObject BuildStylizedPrefab(string fbxBaseName, string prefabName, M1Materials mats,
            bool isConifer, bool goldenVariant, Material overrideGrassMat = null, Action<GameObject> postSetup = null)
        {
            string fbxPath = ModelRoot + "/" + fbxBaseName + ".fbx";
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (src == null) throw new Exception("Missing Blender FBX: " + fbxPath);

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
            inst.name = prefabName;
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true))
            {
                var orig = r.sharedMaterials;
                var mapped = new Material[orig.Length];
                for (int i = 0; i < orig.Length; i++)
                {
                    string slot = orig[i] != null ? orig[i].name : "";
                    mapped[i] = MapStylizedMaterialSlot(slot, i, mats, isConifer, goldenVariant, overrideGrassMat);
                }
                r.sharedMaterials = mapped;
            }

            postSetup?.Invoke(inst);

            string outPath = M1PrefabDir + "/" + prefabName + ".prefab";
            var saved = PrefabUtility.SaveAsPrefabAsset(inst, outPath);
            Object.DestroyImmediate(inst);
            return saved;
        }

        private static Material MapStylizedMaterialSlot(string slotName, int slotIndex, M1Materials mats,
            bool isConifer, bool goldenVariant, Material overrideGrassMat)
        {
            string s = (slotName ?? "").ToLowerInvariant();
            if (overrideGrassMat != null && (s.Contains("grass") || s == "")) return overrideGrassMat;
            if (s.Contains("canopy")) return isConifer ? mats.ConiferCanopy : (goldenVariant ? mats.BroadleafGoldenCanopy : mats.BroadleafCanopy);
            if (s.Contains("bark")) return mats.Bark;
            if (s.Contains("grass")) return mats.GrassTall;
            if (s.Contains("flowerstem")) return mats.FlowerStem;
            if (s.Contains("petal_blue")) return mats.FlowerBlue;
            if (s.Contains("petal_red")) return mats.FlowerRed;
            if (s.Contains("petal_white")) return mats.FlowerWhite;
            if (s.Contains("petal_yellow")) return mats.FlowerYellow;
            if (s.Contains("flowercenter_dark")) return mats.FlowerCenterDark;
            if (s.Contains("flowercenter")) return mats.FlowerCenter;
            if (s.Contains("staffwood")) return mats.StaffWood;
            if (s.Contains("staffcrystal")) return mats.StaffCrystal;
            if (s.Contains("staffgold")) return mats.StaffGold;
            if (s.Contains("fairyskin")) return mats.FairySkin;
            if (s.Contains("fairyhair")) return mats.FairyHair;
            if (s.Contains("fairyeye")) return mats.FairyEye;
            if (s.Contains("fairydress")) return mats.FairyDress;
            if (s.Contains("fairypetal")) return mats.FairyPetal;
            if (s.Contains("fairyglow")) return mats.FairyGlow;
            if (s.Contains("fairywing")) return mats.FairyWing;
            if (s.Contains("lanternwood")) return mats.LanternWood;
            if (s.Contains("lanternmetal")) return mats.LanternMetal;
            if (s.Contains("lanternpaper")) return mats.LanternPaper;
            if (s.Contains("lanternglow")) return mats.LanternGlow;
            if (s.Contains("lotuspetal")) return mats.LotusPetal;
            if (s.Contains("lotuspad")) return mats.LotusPad;

            return slotIndex == 0 ? mats.Bark : (isConifer ? mats.ConiferCanopy : mats.BroadleafCanopy);
        }

        // =========================================================================
        // 4. Hero AnimatorController (Zero T-Pose, Non-Combat) & PF_M2_HeroPlayer
        // =========================================================================

        private static AnimatorController BuildHeroAnimatorController()
        {
            string ctrlPath = M2HeroDir + "/Hero_EmoReg.controller";
            AssetDatabase.DeleteAsset(ctrlPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);

            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("IsGrounded", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("IsGliding", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("IsWading", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Jump", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Cast", AnimatorControllerParameterType.Trigger);

            // Default IsGrounded = true so hero begins cleanly on Locomotion idle!
            var paramList = ctrl.parameters;
            for (int i = 0; i < paramList.Length; i++)
            {
                if (paramList[i].name == "IsGrounded") paramList[i].defaultBool = true;
            }
            ctrl.parameters = paramList;

            AnimationClip clipIdle = LoadFirstClip(
                KevinFemRoot + "/Idles/HumanF@Idle01.fbx",
                RpgHeroRoot + "/Animation/SwordAndShield/Idle_Normal_SwordAndShield.fbx");
            AnimationClip clipWalk = LoadFirstClip(
                KevinFemRoot + "/Movement/Walk/HumanF@Walk01_Forward.fbx",
                RpgHeroRoot + "/Animation/SwordAndShield/InPlace/MoveFWD_Normal_InPlace_SwordAndShield.fbx");
            AnimationClip clipRun = LoadFirstClip(
                KevinFemRoot + "/Movement/Run/HumanF@Run01_Forward.fbx",
                RpgHeroRoot + "/Animation/SwordAndShield/InPlace/MoveFWD_Normal_InPlace_SwordAndShield.fbx");
            AnimationClip clipSprint = LoadFirstClip(
                KevinFemRoot + "/Movement/Sprint/HumanF@Sprint01_Forward.fbx",
                RpgHeroRoot + "/Animation/SwordAndShield/InPlace/SprintFWD_Battle_InPlace_SwordAndShield.fbx");
            AnimationClip clipAir = LoadFirstClip(
                KevinFemRoot + "/Movement/Jump/HumanF@Fall01.fbx",
                RpgHeroRoot + "/Animation/SwordAndShield/InPlace/JumpAir_Normal_InPlace_SwordAndShield.fbx");
            AnimationClip clipJump = LoadFirstClip(
                KevinFemRoot + "/Movement/Jump/HumanF@Jump01.fbx",
                RpgHeroRoot + "/Animation/SwordAndShield/InPlace/JumpFull_Normal_InPlace_SwordAndShield.fbx");
            AnimationClip clipCast = LoadFirstClip(
                RpgHeroRoot + "/Animation/SwordAndShield/LevelUp_Battle_SwordAndShield.fbx",
                RpgHeroRoot + "/Animation/SwordAndShield/Victory_Battle_SwordAndShield.fbx",
                KevinFemRoot + "/Idles/HumanF@Idle02.fbx");

            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;

            // Locomotion 1D BlendTree driven by Speed
            var locoState = ctrl.CreateBlendTreeInController("Locomotion", out BlendTree locoTree, 0);
            locoTree.blendType = BlendTreeType.Simple1D;
            locoTree.blendParameter = "Speed";
            locoTree.useAutomaticThresholds = false;
            if (clipIdle != null) locoTree.AddChild(clipIdle, 0.0f);
            if (clipWalk != null) locoTree.AddChild(clipWalk, 0.35f);
            if (clipRun != null) locoTree.AddChild(clipRun, 0.72f);
            if (clipSprint != null) locoTree.AddChild(clipSprint, 1.0f);
            sm.defaultState = locoState;

            var jumpState = sm.AddState("JumpAir", new Vector3(320f, -60f, 0f));
            jumpState.motion = clipJump != null ? clipJump : clipAir;

            var glideState = sm.AddState("SylvaGlide", new Vector3(320f, 60f, 0f));
            glideState.motion = clipAir != null ? clipAir : clipIdle;
            glideState.speed = 0.55f;

            var castState = sm.AddState("CastResonance", new Vector3(320f, 180f, 0f));
            castState.motion = clipCast != null ? clipCast : clipIdle;

            // Transitions: Locomotion <-> JumpAir
            var tToJump = locoState.AddTransition(jumpState);
            tToJump.hasExitTime = false;
            tToJump.duration = 0.10f;
            tToJump.AddCondition(AnimatorConditionMode.If, 0f, "Jump");

            var tToAir = locoState.AddTransition(jumpState);
            tToAir.hasExitTime = false;
            tToAir.duration = 0.14f;
            tToAir.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsGrounded");
            tToAir.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsGliding");

            var tAirToLoco = jumpState.AddTransition(locoState);
            tAirToLoco.hasExitTime = false;
            tAirToLoco.duration = 0.14f;
            tAirToLoco.AddCondition(AnimatorConditionMode.If, 0f, "IsGrounded");

            // AnyState -> Gliding <-> Locomotion / JumpAir
            var tAnyToGlide = sm.AddAnyStateTransition(glideState);
            tAnyToGlide.hasExitTime = false;
            tAnyToGlide.canTransitionToSelf = false;
            tAnyToGlide.duration = 0.15f;
            tAnyToGlide.AddCondition(AnimatorConditionMode.If, 0f, "IsGliding");

            var tGlideToLoco = glideState.AddTransition(locoState);
            tGlideToLoco.hasExitTime = false;
            tGlideToLoco.duration = 0.15f;
            tGlideToLoco.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsGliding");
            tGlideToLoco.AddCondition(AnimatorConditionMode.If, 0f, "IsGrounded");

            var tGlideToAir = glideState.AddTransition(jumpState);
            tGlideToAir.hasExitTime = false;
            tGlideToAir.duration = 0.15f;
            tGlideToAir.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsGliding");
            tGlideToAir.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsGrounded");

            // AnyState -> CastResonance -> Locomotion
            var tAnyToCast = sm.AddAnyStateTransition(castState);
            tAnyToCast.hasExitTime = false;
            tAnyToCast.canTransitionToSelf = false;
            tAnyToCast.duration = 0.10f;
            tAnyToCast.AddCondition(AnimatorConditionMode.If, 0f, "Cast");

            var tCastToLoco = castState.AddTransition(locoState);
            tCastToLoco.hasExitTime = true;
            tCastToLoco.exitTime = 0.82f;
            tCastToLoco.duration = 0.16f;

            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
            Debug.Log($"[M1] Built {ctrlPath} (Idle={clipIdle?.name}, Walk={clipWalk?.name}, Run={clipRun?.name}, Sprint={clipSprint?.name}, Air={clipAir?.name}, Cast={clipCast?.name}).");
            return ctrl;
        }

        private static AnimationClip LoadFirstClip(params string[] fbxPaths)
        {
            foreach (string p in fbxPaths)
            {
                Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(p);
                if (subAssets == null) continue;
                foreach (Object obj in subAssets)
                {
                    if (obj is AnimationClip clip && !clip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
                    {
                        return clip;
                    }
                }
            }
            return null;
        }

        private static GameObject BuildHeroPlayerPrefab(AnimatorController heroController, GameObject staffPrefab)
        {
            string srcPath = RpgHeroRoot + "/Prefab/FemaleCharacterPolyart.prefab";
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(srcPath);
            if (src == null) throw new Exception("Missing hero source prefab: " + srcPath);

            // Upgrade hero materials to URP/Lit if any remain non-URP
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
            inst.name = "PF_M2_HeroPlayer";
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                var shared = r.sharedMaterials;
                for (int i = 0; i < shared.Length; i++)
                {
                    if (shared[i] != null && shared[i].shader != urpLit && urpLit != null)
                    {
                        Texture mainTex = shared[i].HasProperty("_MainTex") ? shared[i].GetTexture("_MainTex") : null;
                        Color col = shared[i].HasProperty("_Color") ? shared[i].GetColor("_Color") : Color.white;
                        shared[i].shader = urpLit;
                        if (mainTex != null && shared[i].HasProperty("_BaseMap")) shared[i].SetTexture("_BaseMap", mainTex);
                        if (shared[i].HasProperty("_BaseColor")) shared[i].SetColor("_BaseColor", col);
                        if (shared[i].HasProperty("_Smoothness")) shared[i].SetFloat("_Smoothness", 0.16f);
                        EditorUtility.SetDirty(shared[i]);
                    }
                }
            }

            // Hide all sword & shield weapon geometry cleanly (non-combat healing world!)
            foreach (Transform ch in inst.GetComponentsInChildren<Transform>(true))
            {
                string n = ch.name.ToLowerInvariant();
                if (n.Contains("sword") || n.Contains("shield") || n.Contains("ohs") || n == "weapon_l" || n == "weapon_r")
                {
                    ch.gameObject.SetActive(false);
                }
            }

            // Normalize visual scale cleanly to ~1.72m heroic anime height (so waist-high grass reaches true waist height!)
            var rends = inst.GetComponentsInChildren<Renderer>(false);
            if (rends.Length > 0)
            {
                Bounds b = GetCombinedBounds(rends);
                if (b.size.y > 0.1f)
                {
                    float scaleFactor = 1.72f / b.size.y;
                    inst.transform.localScale = Vector3.one * scaleFactor;
                }
            }

            // Assign Humanoid non-combat AnimatorController
            var anim = inst.GetComponentInChildren<Animator>(true);
            if (anim != null)
            {
                anim.runtimeAnimatorController = heroController;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            // Attach HeroAnimatorDriver & SecondarySpringSway and pre-mount SM_ResonanceStaff cleanly
            var driver = GetOrAdd<HeroAnimatorDriver>(inst);
            driver.Bind(null, staffPrefab);

            // Capture rest pose BEFORE setting default non-T-pose idle posture on prefab
            driver.SetPreviewPose("Idle");
            // Keep Animator enabled on the saved prefab for PlayMode (SetPreviewPose disables Animator in EditMode)
            if (anim != null) anim.enabled = true;

            if (inst.GetComponent<SecondarySpringSway>() == null)
            {
                var sway = inst.AddComponent<SecondarySpringSway>();
                Transform c1 = FindChildRecursive(inst.transform, "CloakBone01");
                Transform c2 = FindChildRecursive(inst.transform, "CloakBone02");
                Transform c3 = FindChildRecursive(inst.transform, "CloakBone03");
                var cloakList = new List<Transform>();
                if (c1 != null) cloakList.Add(c1);
                if (c2 != null) cloakList.Add(c2);
                if (c3 != null) cloakList.Add(c3);
                if (cloakList.Count > 0) sway.boneChain = cloakList.ToArray();
            }

            string outPath = M2HeroDir + "/PF_M2_HeroPlayer.prefab";
            var saved = PrefabUtility.SaveAsPrefabAsset(inst, outPath);
            Object.DestroyImmediate(inst);
            Debug.Log($"[M1] Built {outPath} with Hero_EmoReg.controller, SM_ResonanceStaff, HeroAnimatorDriver & SecondarySpringSway.");
            return saved;
        }

        private static void BuildV4PropsAndLandmarks(M1Prefabs prefabs)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? throw new Exception("Missing URP/Lit");
            var v4Mats = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase)
            {
                { "M_GlowMote_Core", MakeSimpleLit("M_V4_GlowMote_Core", urpLit, Hex("#FFF0A8"), 0.55f, 0.05f, new Color(1.0f, 0.86f, 0.44f) * 2.8f) },
                { "M_GlowMote_Gold", MakeSimpleLit("M_V4_GlowMote_Gold", urpLit, Hex("#E8C46B"), 0.62f, 0.55f, new Color(0.75f, 0.58f, 0.22f) * 0.45f) },
                { "M_Stone_Warm", MakeSimpleLit("M_V4_Stone_Warm", urpLit, Hex("#A8A397"), 0.14f, 0f, null) },
                { "M_Stone_Moss", MakeSimpleLit("M_V4_Stone_Moss", urpLit, Hex("#628C5C"), 0.18f, 0f, null) },
                { "M_Stone_Dark", MakeSimpleLit("M_V4_Stone_Dark", urpLit, Hex("#64696C"), 0.16f, 0f, null) },
                { "M_Wood_Cedar", MakeSimpleLit("M_V4_Wood_Cedar", urpLit, Hex("#754E31"), 0.20f, 0f, null) },
                { "M_Wood_Dark", MakeSimpleLit("M_V4_Wood_Dark", urpLit, Hex("#4C3424"), 0.18f, 0f, null) },
                { "M_Roof_Teal", MakeSimpleLit("M_V4_Roof_Teal", urpLit, Hex("#3C6268"), 0.28f, 0f, null) },
                { "M_Roof_Slate", MakeSimpleLit("M_V4_Roof_Slate", urpLit, Hex("#485860"), 0.24f, 0f, null) },
                { "M_Gold_Carved", MakeSimpleLit("M_V4_Gold_Carved", urpLit, Hex("#DCB35C"), 0.64f, 0.48f, new Color(0.78f, 0.62f, 0.28f) * 0.22f) },
                { "M_Lantern_Emissive", MakeSimpleLit("M_V4_Lantern_Emissive", urpLit, Hex("#FFDF94"), 0.25f, 0f, new Color(1.0f, 0.80f, 0.44f) * 2.4f) },
                { "M_Echo_Crystal", MakeSimpleLit("M_V4_Echo_Crystal", urpLit, Hex("#8EE6F0"), 0.78f, 0.1f, new Color(0.45f, 0.88f, 0.94f) * 2.5f) },
                { "M_Vine_Leaf", MakeSimpleLit("M_V4_Vine_Leaf", urpLit, Hex("#549650"), 0.22f, 0f, null) },
                { "M_Blossom_Warm", MakeSimpleLit("M_V4_Blossom_Warm", urpLit, Hex("#F8CFBA"), 0.22f, 0f, new Color(0.95f, 0.70f, 0.60f) * 0.25f) },
                { "M_Blossom_Gold", MakeSimpleLit("M_V4_Blossom_Gold", urpLit, Hex("#FCE084"), 0.22f, 0f, new Color(0.95f, 0.82f, 0.40f) * 0.25f) },
                { "M_Gorge_Root", MakeSimpleLit("M_V4_Gorge_Root", urpLit, Hex("#574338"), 0.14f, 0f, null) },
            };

            prefabs.GlowMote = BuildV4Prefab("SM_GlowMote", "PF_SM_GlowMote", v4Mats, addCollider: false, pointLightColor: new Color(1.0f, 0.88f, 0.50f), pointLightIntensity: 1.6f, pointLightRange: 5.5f);
            prefabs.MemoryLantern = BuildV4Prefab("SM_MemoryLantern", "PF_SM_MemoryLantern", v4Mats, addCollider: true, pointLightColor: new Color(1.0f, 0.80f, 0.44f), pointLightIntensity: 4.0f, pointLightRange: 14f, lightLocalPos: new Vector3(0f, 1.66f, 0.34f));
            prefabs.EchoPillar = BuildV4Prefab("SM_EchoPillar", "PF_SM_EchoPillar", v4Mats, addCollider: true, pointLightColor: new Color(0.48f, 0.90f, 0.95f), pointLightIntensity: 3.4f, pointLightRange: 12f, lightLocalPos: new Vector3(0f, 2.26f, 0f));
            prefabs.ScenicStone = BuildV4Prefab("SM_ScenicStone", "PF_SM_ScenicStone", v4Mats, addCollider: true);
            prefabs.DawnValleyArch = BuildV4Prefab("SM_DawnValleyArch", "PF_SM_DawnValleyArch", v4Mats, addCollider: false);
            prefabs.DuskLakePavilionPier = BuildV4Prefab("SM_DuskLakePavilionPier", "PF_SM_DuskLakePavilionPier", v4Mats, addCollider: false, pointLightColor: new Color(1.0f, 0.80f, 0.48f), pointLightIntensity: 4.5f, pointLightRange: 16f, lightLocalPos: new Vector3(0f, 2.55f, 0f));
            prefabs.RainForestShrine = BuildV4Prefab("SM_RainForestShrine", "PF_SM_RainForestShrine", v4Mats, addCollider: false, pointLightColor: new Color(1.0f, 0.82f, 0.50f), pointLightIntensity: 4.8f, pointLightRange: 16f, lightLocalPos: new Vector3(0f, 1.66f, -0.35f));
            prefabs.FireflyGorgeGate = BuildV4Prefab("SM_FireflyGorgeGate", "PF_SM_FireflyGorgeGate", v4Mats, addCollider: false, pointLightColor: new Color(0.45f, 0.86f, 0.92f), pointLightIntensity: 2.2f, pointLightRange: 14f, lightLocalPos: new Vector3(0f, 4.18f, 0f));
            prefabs.CentralPlazaRing = BuildV4Prefab("SM_CentralPlazaRing", "PF_SM_CentralPlazaRing", v4Mats, addCollider: false);
        }

        private static GameObject BuildV4Prefab(string fbxBaseName, string prefabName, Dictionary<string, Material> matMap,
            bool addCollider, Color? pointLightColor = null, float pointLightIntensity = 3.0f, float pointLightRange = 12f, Vector3? lightLocalPos = null)
        {
            string fbxPath = ModelRoot + "/" + fbxBaseName + ".fbx";
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (src == null) throw new Exception("Missing V4 Blender FBX: " + fbxPath);

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
            inst.name = prefabName;
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            Material fallbackStone = matMap["M_Stone_Warm"];
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                var orig = r.sharedMaterials;
                var mapped = new Material[orig.Length];
                for (int i = 0; i < orig.Length; i++)
                {
                    string slot = orig[i] != null ? orig[i].name : "";
                    Material found = null;
                    foreach (var kv in matMap)
                    {
                        if (slot.IndexOf(kv.Key, StringComparison.OrdinalIgnoreCase) >= 0) { found = kv.Value; break; }
                    }
                    mapped[i] = found != null ? found : fallbackStone;
                }
                r.sharedMaterials = mapped;
            }

            if (addCollider)
            {
                foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null || mf.GetComponent<Collider>() != null) continue;
                    var mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                }
            }

            if (pointLightColor.HasValue)
            {
                var lGo = new GameObject("V4AccentLight");
                lGo.transform.SetParent(inst.transform, false);
                lGo.transform.localPosition = lightLocalPos ?? new Vector3(0f, 1.5f, 0f);
                var pt = lGo.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.color = pointLightColor.Value;
                pt.intensity = pointLightIntensity;
                pt.range = pointLightRange;
            }

            string outPath = M1PrefabDir + "/" + prefabName + ".prefab";
            var saved = PrefabUtility.SaveAsPrefabAsset(inst, outPath);
            Object.DestroyImmediate(inst);
            Debug.Log($"[V4] Built {outPath}");
            return saved;
        }

        private static GameObject BuildOriginalHeroPlayerPrefab(GameObject staffPrefab)
        {
            string fbxPath = ModelRoot + "/SK_SylvaTraveler.fbx";
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (src == null) throw new Exception("Missing original Blender hero FBX: " + fbxPath);

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? throw new Exception("Missing URP/Lit");
            var heroMats = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase)
            {
                { "M_Hero_Skin", MakeSimpleLit("M_V4_Hero_Skin", urpLit, Hex("#F2D4BC"), 0.22f, 0f, null) },
                { "M_Hero_Hair", MakeSimpleLit("M_V4_Hero_Hair", urpLit, Hex("#5E3D29"), 0.28f, 0f, null) },
                { "M_Hero_Tunic", MakeSimpleLit("M_V4_Hero_Tunic", urpLit, Hex("#EFE9D8"), 0.16f, 0f, null) },
                { "M_Hero_CloakInner", MakeSimpleLit("M_V4_Hero_CloakInner", urpLit, Hex("#385E4C"), 0.16f, 0f, null) },
                { "M_Hero_Cloak", MakeSimpleLit("M_V4_Hero_Cloak", urpLit, Hex("#4A7A63"), 0.18f, 0f, null) },
                { "M_Hero_Leather", MakeSimpleLit("M_V4_Hero_Leather", urpLit, Hex("#4F3624"), 0.26f, 0f, null) },
                { "M_Hero_GoldTrim", MakeSimpleLit("M_V4_Hero_GoldTrim", urpLit, Hex("#D9B05B"), 0.62f, 0.55f, new Color(0.85f, 0.68f, 0.30f) * 0.22f) },
                { "M_Hero_Eye", MakeSimpleLit("M_V4_Hero_Eye", urpLit, Hex("#241C19"), 0.85f, 0f, null) },
                { "M_Hero_Glow", MakeSimpleLit("M_V4_Hero_Glow", urpLit, Hex("#FFF8E8"), 0.35f, 0f, new Color(1.0f, 0.94f, 0.80f) * 2.2f) },
            };

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
            inst.name = "PF_M2_HeroPlayer";
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                var orig = r.sharedMaterials;
                var mapped = new Material[orig.Length];
                for (int i = 0; i < orig.Length; i++)
                {
                    string slot = orig[i] != null ? orig[i].name : "";
                    Material found = null;
                    foreach (var kv in heroMats)
                    {
                        if (slot.IndexOf(kv.Key, StringComparison.OrdinalIgnoreCase) >= 0) { found = kv.Value; break; }
                    }
                    mapped[i] = found != null ? found : heroMats["M_Hero_Cloak"];
                }
                r.sharedMaterials = mapped;
            }

            // Normalize height to ~1.72m
            var rends = inst.GetComponentsInChildren<Renderer>(false);
            if (rends.Length > 0)
            {
                Bounds b = GetCombinedBounds(rends);
                if (b.size.y > 0.1f)
                {
                    inst.transform.localScale = Vector3.one * (1.72f / b.size.y);
                }
            }

            // Disable any empty Animator so HeroAnimatorDriver cleanly drives rig-independent smooth non-combat poses
            var anim = inst.GetComponentInChildren<Animator>(true);
            if (anim != null)
            {
                anim.runtimeAnimatorController = null;
                anim.applyRootMotion = false;
                anim.enabled = false;
            }

            var driver = GetOrAdd<HeroAnimatorDriver>(inst);
            driver.fallbackHandEuler = new Vector3(-115f, 15f, -15f);
            driver.Bind(null, staffPrefab);
            driver.SetPreviewPose("Idle");
            // Guarantee mathematically in Idle pose that the Resonance Staff crystal points gracefully UP above the hand!
            Transform staffMount = FindChildRecursive(inst.transform, "ResonanceStaffMount");
            if (staffMount != null && driver.StaffTipAnchor != null)
            {
                Vector3 handToTip = driver.StaffTipAnchor.position - staffMount.position;
                if (handToTip.sqrMagnitude > 0.01f)
                {
                    Vector3 desiredDir = (inst.transform.up * 0.92f + inst.transform.right * 0.22f + inst.transform.forward * 0.30f).normalized;
                    Quaternion fix = Quaternion.FromToRotation(handToTip.normalized, desiredDir);
                    staffMount.rotation = fix * staffMount.rotation;
                    driver.fallbackHandEuler = staffMount.localRotation.eulerAngles;
                    Transform refSock = FindChildRecursive(inst.transform, "weapon_r");
                    if (refSock != null) refSock.localRotation = staffMount.localRotation;
                }
            }

            if (inst.GetComponent<SecondarySpringSway>() == null)
            {
                var sway = inst.AddComponent<SecondarySpringSway>();
                Transform c1 = FindChildRecursive(inst.transform, "CloakBone01");
                Transform c2 = FindChildRecursive(inst.transform, "CloakBone02");
                Transform c3 = FindChildRecursive(inst.transform, "CloakBone03");
                var cloakList = new List<Transform>();
                if (c1 != null) cloakList.Add(c1);
                if (c2 != null) cloakList.Add(c2);
                if (c3 != null) cloakList.Add(c3);
                if (cloakList.Count > 0) sway.boneChain = cloakList.ToArray();
            }

            string outPath = M2HeroDir + "/PF_M2_HeroPlayer.prefab";
            var saved = PrefabUtility.SaveAsPrefabAsset(inst, outPath);
            Object.DestroyImmediate(inst);
            Debug.Log($"[V4] Built ORIGINAL Blender hero {outPath} (ZERO StoreImported dependency!).");
            return saved;
        }

        private static void UpdateArtCatalog(M1Prefabs prefabs)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ArtCatalog>(ArtCatalogPath);
            if (catalog == null) throw new Exception("Missing ArtCatalog at " + ArtCatalogPath);
            catalog.EnsureDefaultSlots();

            SetCatalogSlot(catalog, ArtSlotIds.CompanionFlowerFairy, prefabs.FlowerFairy, Vector3.one, Vector3.zero);
            SetCatalogSlot(catalog, ArtSlotIds.CharacterPlayer, prefabs.HeroPlayer, Vector3.one, Vector3.zero);
            SetCatalogSlot(catalog, ArtSlotIds.PropGlowMote, prefabs.GlowMote, Vector3.one, Vector3.zero);
            SetCatalogSlot(catalog, ArtSlotIds.PropMemoryLantern, prefabs.MemoryLantern, Vector3.one, Vector3.zero);
            SetCatalogSlot(catalog, ArtSlotIds.PropEchoPillar, prefabs.EchoPillar, Vector3.one, Vector3.zero);
            SetCatalogSlot(catalog, ArtSlotIds.PropScenicStone, prefabs.ScenicStone, Vector3.one, Vector3.zero);
            SetCatalogSlot(catalog, ArtSlotIds.LandmarkDawnValley, prefabs.DawnValleyArch, Vector3.one, Vector3.zero);
            SetCatalogSlot(catalog, ArtSlotIds.LandmarkDuskLake, prefabs.DuskLakePavilionPier, Vector3.one, Vector3.zero);
            SetCatalogSlot(catalog, ArtSlotIds.LandmarkRainForest, prefabs.RainForestShrine, Vector3.one, Vector3.zero);
            SetCatalogSlot(catalog, ArtSlotIds.LandmarkFireflyGorge, prefabs.FireflyGorgeGate, Vector3.one, Vector3.zero);

            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log("[V4] Updated ArtCatalog.asset: ALL 10 / 10 standard slots bound to real Blender BoundPrefabs!");
        }

        private static void SetCatalogSlot(ArtCatalog catalog, string slotId, GameObject prefab, Vector3 scale, Vector3 offset)
        {
            for (int i = 0; i < catalog.slots.Count; i++)
            {
                if (catalog.slots[i].slotId == slotId)
                {
                    var b = catalog.slots[i];
                    b.prefab = prefab;
                    b.scaleMultiplier = scale;
                    b.localOffset = offset;
                    catalog.slots[i] = b;
                    return;
                }
            }
            catalog.slots.Add(new ArtSlotBinding
            {
                slotId = slotId,
                description = slotId,
                prefab = prefab,
                scaleMultiplier = scale,
                localOffset = offset
            });
        }

        // =========================================================================
        // 5. Pastel Periwinkle Aerial Perspective & Soft Alpine Terrain Palette
        // =========================================================================

        private static OpenWorldBiomeProfile UpgradeBiomeProfilePeriwinkle()
        {
            var profile = AssetDatabase.LoadAssetAtPath<OpenWorldBiomeProfile>(BiomeProfilePath);
            if (profile == null || profile.zones == null) return profile;

            Material fireflySky = BuildFireflyNightSkyboxMat();

            for (int i = 0; i < profile.zones.Length; i++)
            {
                var z = profile.zones[i];
                if (z == null) continue;
                if (z.pathId == RegulationPathId.Control_FreeRoam || z.pathId == RegulationPathId.Happy_Maintain)
                {
                    z.startState.fogColor = PeriwinkleHazeColor;
                    z.startState.fogDensity = 0.0020f;
                    z.startState.skyAmbient = new Color(0.60f, 0.78f, 0.98f);
                    z.startState.equatorAmbient = new Color(0.72f, 0.84f, 0.88f);
                    z.startState.groundAmbient = new Color(0.28f, 0.46f, 0.34f);

                    z.endState.fogColor = PeriwinkleHazeColor;
                    z.endState.fogDensity = 0.0019f;
                    z.endState.skyAmbient = new Color(0.60f, 0.78f, 0.98f);
                    z.endState.equatorAmbient = new Color(0.74f, 0.86f, 0.88f);
                    z.endState.groundAmbient = new Color(0.30f, 0.48f, 0.34f);
                }
                else if (z.pathId == RegulationPathId.Sad_ToPositive && fireflySky != null)
                {
                    z.startSkybox = fireflySky;
                }
            }

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        private static Material BuildFireflyNightSkyboxMat()
        {
            const string srcPath = Store + "/AllSkyFree/Night MoonBurst/AllSky_Night_MoonBurst Equirect.mat";
            string dstPath = M1MatDir + "/M_SM_FireflyNightSky.mat";

            Material src = AssetDatabase.LoadAssetAtPath<Material>(srcPath);
            Shader cubeSky = Shader.Find("Skybox/Cubemap");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(dstPath);
            if (mat == null)
            {
                mat = src != null ? new Material(src) : new Material(cubeSky);
                AssetDatabase.CreateAsset(mat, dstPath);
            }
            else if (src != null)
            {
                mat.CopyPropertiesFromMaterial(src);
                mat.shader = src.shader != null ? src.shader : cubeSky;
            }
            else if (cubeSky != null)
            {
                mat.shader = cubeSky;
            }

            // Rich starlit indigo twilight sky with glowing moonburst clouds oriented cleanly toward East (+X) Firefly Gorge!
            if (mat.HasProperty("_Tint")) mat.SetColor("_Tint", new Color(0.58f, 0.68f, 0.92f, 1f));
            if (mat.HasProperty("_Exposure")) mat.SetFloat("_Exposure", 1.85f);
            if (mat.HasProperty("_Rotation")) mat.SetFloat("_Rotation", 90f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void UpgradeTerrainLayersAndColor(TerrainData td)
        {
            if (td == null || td.terrainLayers == null || td.terrainLayers.Length < 4) return;
            var layers = td.terrainLayers;

            // Soften distant alpine mountain cliff rock into airy misty periwinkle-slate (#667D9E) so close/mid/overview look dreamy, never snowy!
            layers[0] = MakeSmallMagicTerrainLayer("M1_TL_MeadowEmerald", layers[0], new Color(0.18f, 0.48f, 0.26f), 16f, 0.18f);
            layers[1] = MakeSmallMagicTerrainLayer("M1_TL_ForestPineMoss", layers[1], new Color(0.16f, 0.40f, 0.30f), 20f, 0.22f);
            layers[3] = MakeSmallMagicTerrainLayer("M1_TL_PeriwinkleAlpine", layers[3], new Color(0.38f, 0.48f, 0.64f), 28f, 0.20f);

            td.terrainLayers = layers;
            td.SetBaseMapDirty();
            EditorUtility.SetDirty(td);
        }

        private static TerrainLayer MakeSmallMagicTerrainLayer(string name, TerrainLayer src, Color baseCol, float tileSize, float normalScale)
        {
            string layerPath = M1LayerDir + "/" + name + ".terrainlayer";
            string texPath = M1LayerDir + "/" + name + "_Albedo.png";

            const int res = 256;
            var tex = new Texture2D(res, res, TextureFormat.RGB24, true);
            for (int y = 0; y < res; y++)
            {
                for (int x = 0; x < res; x++)
                {
                    float u = x / (float)res;
                    float v = y / (float)res;
                    float n1 = Mathf.Sin(u * Mathf.PI * 2f) * Mathf.Cos(v * Mathf.PI * 2f) * 0.025f;
                    float n2 = (Mathf.PerlinNoise(u * 6f + name.Length * 1.9f, v * 6f) - 0.5f) * 0.08f;
                    float n3 = (Mathf.PerlinNoise(u * 18f, v * 18f) - 0.5f) * 0.04f;
                    float d = n1 + n2 + n3;
                    tex.SetPixel(x, y, new Color(
                        Mathf.Clamp01(baseCol.r + d * 0.9f),
                        Mathf.Clamp01(baseCol.g + d * 0.95f),
                        Mathf.Clamp01(baseCol.b + d * 0.95f)));
                }
            }
            tex.Apply();
            File.WriteAllBytes(Path.GetFullPath(texPath), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);

            var tl = AssetDatabase.LoadAssetAtPath<TerrainLayer>(layerPath);
            if (tl == null)
            {
                tl = new TerrainLayer();
                AssetDatabase.CreateAsset(tl, layerPath);
            }
            tl.diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            tl.normalMapTexture = src != null ? src.normalMapTexture : null;
            tl.normalScale = normalScale;
            tl.smoothness = 0.04f;
            tl.metallic = 0f;
            tl.tileSize = new Vector2(tileSize, tileSize);
            EditorUtility.SetDirty(tl);
            return tl;
        }

        // =========================================================================
        // 6. Scene World Upgrades (Trees, Great Tree, Lanterns, Updrafts, Grass)
        // =========================================================================

        private static void FixOverhangingCanyonRocks(Terrain t)
        {
            GameObject rocksObj = GameObject.Find("World_RocksAndCliffs");
            if (rocksObj == null) return;

            foreach (Transform ch in rocksObj.transform)
            {
                var rends = ch.GetComponentsInChildren<Renderer>(true);
                if (rends == null || rends.Length == 0) continue;
                Bounds b = GetCombinedBounds(rends);
                // Sample terrain across 4 corners of rock bounds; sink cleanly below lowest corner so zero rock overhangs in mid-air!
                float rx = b.extents.x * 0.85f;
                float rz = b.extents.z * 0.85f;
                float cx = b.center.x;
                float cz = b.center.z;
                float minGround = t.SampleHeight(new Vector3(cx, 0f, cz)) + t.transform.position.y;
                Vector2[] offsets =
                {
                    new Vector2(rx, 0f), new Vector2(-rx, 0f), new Vector2(0f, rz), new Vector2(0f, -rz),
                    new Vector2(rx, rz), new Vector2(-rx, rz), new Vector2(rx, -rz), new Vector2(-rx, -rz)
                };
                foreach (var o in offsets)
                {
                    float sx = Mathf.Clamp(cx + o.x, 2f, WorldSize - 2f);
                    float sz = Mathf.Clamp(cz + o.y, 2f, WorldSize - 2f);
                    minGround = Mathf.Min(minGround, t.SampleHeight(new Vector3(sx, 0f, sz)) + t.transform.position.y);
                }
                float desiredMinY = minGround - Mathf.Max(0.8f, b.size.y * 0.35f);
                if (b.min.y > desiredMinY + 0.15f)
                {
                    ch.position += Vector3.up * (desiredMinY - b.min.y);
                }
            }
        }

        private static void UpgradeLandmarksAndLanterns(Terrain t, M1Prefabs prefabs, System.Random rng)
        {
            GameObject lmObj = GameObject.Find("World_Landmarks");
            if (lmObj == null) lmObj = new GameObject("World_Landmarks");
            Transform lmRoot = lmObj.transform;

            // Remove legacy Quaternius GreatTree, TwistedTree, and primitive cylinder lanterns
            var toRemove = new List<GameObject>();
            foreach (Transform ch in lmRoot)
            {
                string n = ch.name;
                if (n == "Landmark_GreatTree" || n.Contains("Lantern") || n.Contains("EchoPillar") || n.Contains("Beacon")
                    || n.Contains("TwistedTree") || n.Contains("CommonTree") || n.StartsWith("PF_SM_") || n.StartsWith("V4_"))
                {
                    toRemove.Add(ch.gameObject);
                }
            }
            foreach (var g in toRemove) Object.DestroyImmediate(g);

            // Also replace primitive pier lanterns on World_DuskLake_Pier
            GameObject pierObj = GameObject.Find("World_DuskLake_Pier");
            if (pierObj != null)
            {
                var pierRemove = new List<GameObject>();
                foreach (Transform ch in pierObj.transform)
                {
                    if (ch.name.Contains("Lantern")) pierRemove.Add(ch.gameObject);
                }
                foreach (var g in pierRemove) Object.DestroyImmediate(g);

                float deckY = WaterLevel + 0.65f;
                SpawnHangingLanternAtPoint(prefabs.HangingLantern, "DuskBreathLantern",
                    new Vector3(DuskPierEnd.x - 4.4f, deckY + 0.06f, DuskPierEnd.y), 90f, 1.05f, pierObj.transform, 4.8f, 18f);
                SpawnHangingLanternGrounded(prefabs.HangingLantern, "DuskShoreLantern", t,
                    DuskPierStart + new Vector2(1.2f, -2.6f), 210f, 1.0f, pierObj.transform, 3.6f, 15f);
            }

            // 1. Monumental Blender Great Tree Hero at (200, 208) + Central Stone Plaza Ring
            var greatTree = SpawnTreeGrounded(prefabs.GreatTreeHero, t, GreatTreePos, 23.0f, 34f, 0.95f, lmRoot);
            if (greatTree != null) greatTree.name = "Landmark_GreatTree";

            SpawnStaticLandmarkGrounded(prefabs.CentralPlazaRing, "V4_CentralPlazaRing", t, GreatTreePos, 0f, 1.0f, 0.26f, lmRoot);
            SpawnStaticLandmarkGrounded(prefabs.DawnValleyArch, "V4_DawnValleyArch", t, new Vector2(SouthRoadCenterX(130f), 130f), 0f, 1.05f, -0.08f, lmRoot);
            SpawnStaticLandmarkGrounded(prefabs.ScenicStone, "V4_DawnScenicStone", t, new Vector2(SouthRoadCenterX(92f) - 4.4f, 92f), 25f, 1.05f, -0.05f, lmRoot);
            SpawnStaticLandmarkGrounded(prefabs.MemoryLantern, "V4_DawnMemoryLantern", t, new Vector2(202.0f, 106.5f), 195f, 1.0f, -0.05f, lmRoot);
            SpawnStaticLandmarkGrounded(prefabs.DuskLakePavilionPier, "V4_DuskLakePavilion", t, new Vector2(142.5f, 200f), 90f, 1.0f, -0.10f, lmRoot);
            SpawnStaticLandmarkGrounded(prefabs.RainForestShrine, "V4_RainForestShrine", t, new Vector2(198f, 326f), 0f, 1.05f, -0.06f, lmRoot);
            SpawnStaticLandmarkGrounded(prefabs.FireflyGorgeGate, "V4_FireflyGorgeGate", t, new Vector2(274f, EastRoadCenterZ(274f)), 90f, 1.05f, -0.10f, lmRoot);

            // 2. Firefly Overlook Golden Guardian Broadleaf Tree
            var overlookTree = SpawnTreeGrounded(prefabs.BroadleafGolden, t, FireflyOverlook + new Vector2(5f, 5f), 14.5f, 125f, 0.55f, lmRoot);
            if (overlookTree != null) overlookTree.name = "Landmark_FireflyOverlookTree";

            // 3. Hanging Lanterns with SwayingLanternPhysics across all 5 regions
            SpawnHangingLanternGrounded(prefabs.HangingLantern, "CentralMeadow_Lantern_W", t,
                new Vector2(189.5f, 196.5f), 62f, 1.0f, lmRoot, 3.5f, 15f);
            SpawnHangingLanternGrounded(prefabs.HangingLantern, "CentralMeadow_Lantern_E", t,
                new Vector2(211.5f, 195.0f), 295f, 1.0f, lmRoot, 3.5f, 15f);
            SpawnHangingLanternGrounded(prefabs.HangingLantern, "CentralMeadow_RoadLantern", t,
                new Vector2(SouthRoadCenterX(170f) - 3.2f, 170f), 85f, 1.0f, lmRoot, 3.6f, 15f);

            SpawnHangingLanternGrounded(prefabs.HangingLantern, "DawnValley_MemoryLantern", t,
                DawnValleyCenter + new Vector2(5.5f, 0f), 260f, 1.05f, lmRoot, 4.0f, 17f);
            SpawnHangingLanternGrounded(prefabs.HangingLantern, "DawnGlideRidge_Lantern", t,
                new Vector2(SouthRoadCenterX(96f) + 3.6f, 96f), 240f, 1.0f, lmRoot, 3.8f, 16f);

            SpawnHangingLanternGrounded(prefabs.HangingLantern, "RainForest_ShrineLantern", t,
                RainShrinePos + new Vector2(0f, 2.2f), 180f, 1.12f, lmRoot, 5.5f, 20f);
            SpawnHangingLanternGrounded(prefabs.HangingLantern, "RainForest_TrailLantern", t,
                new Vector2(NorthRoadCenterX(286f) - 2.8f, 286f), 90f, 1.0f, lmRoot, 4.0f, 16f);

            float[] stationXs = { 280f, 300f, 320f, 338f };
            for (int i = 0; i < stationXs.Length; i++)
            {
                float sx = stationXs[i];
                float side = (i % 2 == 0) ? 1f : -1f;
                float sz = EastRoadCenterZ(sx) + side * 3.1f;
                float yaw = side > 0 ? 180f : 0f;
                SpawnHangingLanternGrounded(prefabs.HangingLantern, $"FireflyGorge_EchoPillar_{i + 1}", t,
                    new Vector2(sx, sz), yaw, 1.12f, lmRoot, 7.2f, 22f);
            }
            SpawnHangingLanternGrounded(prefabs.HangingLantern, "FireflyGorge_OverlookBeacon", t,
                FireflyOverlook + new Vector2(0f, -2.2f), 0f, 1.22f, lmRoot, 9.5f, 28f);
        }

        private static void SpawnStaticLandmarkGrounded(GameObject prefab, string name, Terrain t, Vector2 xz,
            float yaw, float scale, float sink, Transform parent)
        {
            if (prefab == null) return;
            Vector3 g = OnGround(t, xz);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            go.transform.position = new Vector3(g.x, g.y + sink, g.z);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
        }

        private static void BuildOuterHorizonRim(Terrain t, M1Prefabs prefabs, System.Random rng)
        {
            DestroyExistingByName("World_HorizonRim");
            var root = new GameObject("World_HorizonRim");

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material rimMat = CreateOrUpdateMat("M_V4_HorizonMountain", urpLit, m =>
            {
                m.SetColor("_BaseColor", Hex("#6A849E"));
                m.SetFloat("_Smoothness", 0.06f);
                m.SetFloat("_Metallic", 0f);
                m.enableInstancing = true;
            });

            // Sculpt a continuous stylized low-poly distant mountain skirt around (200, 200)
            // completely concealing the 400x400m terrain border corners in overview & ground views!
            const int segs = 96;
            const int rings = 4;
            float[] radii = { 178f, 228f, 305f, 460f };
            float[] baseH = { 2.0f, 34.0f, 64.0f, -35.0f };

            var verts = new List<Vector3>((segs + 1) * rings);
            var uvs = new List<Vector2>((segs + 1) * rings);
            var cols = new List<Color>((segs + 1) * rings);
            var tris = new List<int>(segs * (rings - 1) * 6);

            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s <= segs; s++)
                {
                    float u = s / (float)segs;
                    float ang = u * Mathf.PI * 2f;
                    float radJitter = r == 0 ? 0f : (Mathf.Sin(ang * 5f + 0.7f) * 14f + Mathf.Cos(ang * 9f) * 8f);
                    float rad = radii[r] + radJitter;
                    float wx = 200f + Mathf.Cos(ang) * rad;
                    float wz = 200f + Mathf.Sin(ang) * rad;
                    float peakNoise = (Mathf.Sin(ang * 7f + 0.4f) * 0.35f + Mathf.Cos(ang * 13f + 1.1f) * 0.25f + Mathf.Sin(ang * 3f) * 0.20f);
                    float wy = baseH[r] + (r == 0 ? 0f : peakNoise * baseH[r] * 0.65f);
                    if (r == 0)
                    {
                        float cx = Mathf.Clamp(wx, 1f, WorldSize - 1f);
                        float cz = Mathf.Clamp(wz, 1f, WorldSize - 1f);
                        wy = t.SampleHeight(new Vector3(cx, 0f, cz)) + t.transform.position.y - 3.5f;
                    }
                    verts.Add(new Vector3(wx, wy, wz));
                    uvs.Add(new Vector2(u * 6f, r / (float)(rings - 1)));
                    cols.Add(r == 0 ? new Color(0.55f, 0.72f, 0.62f) : (r == 2 ? new Color(0.76f, 0.84f, 0.94f) : new Color(0.62f, 0.74f, 0.86f)));
                }
            }

            int stride = segs + 1;
            for (int r = 0; r < rings - 1; r++)
            {
                for (int s = 0; s < segs; s++)
                {
                    int i0 = r * stride + s;
                    int i1 = i0 + 1;
                    int i2 = (r + 1) * stride + s;
                    int i3 = i2 + 1;
                    tris.Add(i0); tris.Add(i2); tris.Add(i1);
                    tris.Add(i1); tris.Add(i2); tris.Add(i3);
                }
            }

            string meshPath = M1MeshDir + "/M_V4_HorizonMountainSkirt.asset";
            var mesh = new Mesh { name = "HorizonMountainSkirt" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            if (AssetDatabase.LoadAssetAtPath<Mesh>(meshPath) != null) AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.CreateAsset(mesh, meshPath);

            var skirtGo = new GameObject("HorizonMountainSkirt");
            skirtGo.transform.SetParent(root.transform, false);
            skirtGo.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = skirtGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = rimMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;

            // Broad low valley-mist apron below y=6m in deep twilight slate so zero light slab shows outside mountains
            Material mistApronMat = CreateOrUpdateMat("M_V4_HorizonMistApron", urpLit, m =>
            {
                m.SetColor("_BaseColor", Hex("#2C3E56"));
                m.SetFloat("_Smoothness", 0.04f);
                m.SetFloat("_Metallic", 0f);
                m.enableInstancing = true;
            });
            var apron = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            apron.name = "HorizonValleyMistApron";
            apron.transform.SetParent(root.transform, false);
            apron.transform.position = new Vector3(200f, 5.2f, 200f);
            apron.transform.localScale = new Vector3(1300f, 0.35f, 1300f);
            var apronCol = apron.GetComponent<Collider>();
            if (apronCol != null) Object.DestroyImmediate(apronCol);
            var apronMr = apron.GetComponent<MeshRenderer>();
            apronMr.sharedMaterial = mistApronMat;
            apronMr.shadowCastingMode = ShadowCastingMode.Off;

            // Note: Keep outer mountain skirt clean (no steep-slope perimeter trees that appear floating against sky/mountains).
            Debug.Log("[V4] Built continuous World_HorizonRim mountain skirt + valley-mist apron (zero floating slope conifers).");
        }

        private static void SpawnHangingLanternGrounded(GameObject prefab, string name, Terrain t, Vector2 xz,
            float yaw, float scale, Transform parent, float lightIntensity, float lightRange)
        {
            Vector3 g = OnGround(t, xz);
            // SM_HangingLantern has post_root_sink = -0.4m already below pivot Y=0, so placing at g.y sinks post 0.4m cleanly!
            SpawnHangingLanternAtPoint(prefab, name, new Vector3(g.x, g.y - 0.05f, g.z), yaw, scale, parent, lightIntensity, lightRange);
        }

        private static void SpawnHangingLanternAtPoint(GameObject prefab, string name, Vector3 pos,
            float yaw, float scale, Transform parent, float lightIntensity, float lightRange)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
            var pt = go.GetComponentInChildren<Light>(true);
            if (pt != null)
            {
                pt.intensity = lightIntensity;
                pt.range = lightRange;
            }
        }

        private static void RebuildForestsWithBlenderTrees(Terrain t, M1Prefabs prefabs, M1Materials mats, System.Random rng)
        {
            DestroyExistingByName("World_Forests");
            var root = new GameObject("World_Forests").transform;

            GameObject qBush = AssetDatabase.LoadAssetAtPath<GameObject>(S1GenDir + "/Prefabs/PF_S1_Bush_Common.prefab");
            GameObject qMushroom = AssetDatabase.LoadAssetAtPath<GameObject>(S1GenDir + "/Prefabs/PF_S1_Mushroom_Common.prefab");

            // 0. Heroic Small Magic Scenic Framing Grove around Central-South Meadow (frames M1_01 / M2_03 like benchmark!)
            // Hero stands at (184, 146) looking NNW (~yaw -10 deg -> toward (178, 220)):
            // - Left foreground/midground: dramatic tall layered conifer + broadleaf framing left edge
            SpawnTreeGrounded(prefabs.Conifers[1], t, new Vector2(170.5f, 162.0f), 17.5f, 25f, 0.55f, root);
            SpawnTreeGrounded(prefabs.Conifers[0], t, new Vector2(163.5f, 169.0f), 13.8f, 140f, 0.55f, root);
            SpawnTreeGrounded(prefabs.Broadleafs[0], t, new Vector2(167.0f, 155.5f), 10.2f, 80f, 0.50f, root);
            // - Right midground rolling green ridge: staggered Ghibli fluffy broadleaf trees + conifers behind
            SpawnTreeGrounded(prefabs.Broadleafs[1], t, new Vector2(194.5f, 169.0f), 11.4f, 45f, 0.50f, root);
            SpawnTreeGrounded(prefabs.Broadleafs[2], t, new Vector2(204.0f, 174.5f), 9.6f, 210f, 0.50f, root);
            SpawnTreeGrounded(prefabs.Broadleafs[0], t, new Vector2(212.5f, 168.0f), 10.4f, 115f, 0.50f, root);
            SpawnTreeGrounded(prefabs.Conifers[1], t, new Vector2(189.0f, 180.5f), 16.5f, 65f, 0.55f, root);
            SpawnTreeGrounded(prefabs.Conifers[0], t, new Vector2(202.0f, 186.0f), 14.2f, 185f, 0.55f, root);
            SpawnTreeGrounded(prefabs.Conifers[2], t, new Vector2(175.0f, 182.0f), 11.0f, 300f, 0.50f, root);

            // 1. NORTH — Dense Rain Forest (layered jagged conifers + fluffy broadleafs + woodland understory)
            for (int i = 0; i < 245; i++)
            {
                float x = 108f + (float)rng.NextDouble() * 184f;
                float z = 248f + (float)rng.NextDouble() * 114f;
                Vector3 p = OnGround(t, new Vector2(x, z));
                if (p.y < WaterLevel + 1f || p.y > 40f || DistToRoadNetwork(x, z) < 5.6f) continue;
                if (Vector2.Distance(new Vector2(x, z), RainShrinePos) < 11.5f) continue;
                if (t.terrainData.GetSteepness(x / WorldSize, z / WorldSize) > 25f) continue;

                float r = (float)rng.NextDouble();
                if (r < 0.62f)
                {
                    var pf = prefabs.Conifers[rng.Next(prefabs.Conifers.Count)];
                    SpawnTreeGrounded(pf, t, new Vector2(x, z), 12.0f + (float)rng.NextDouble() * 8.5f, (float)rng.NextDouble() * 360f, 0.55f, root);
                }
                else if (r < 0.88f)
                {
                    var pf = prefabs.Broadleafs[rng.Next(prefabs.Broadleafs.Count)];
                    SpawnTreeGrounded(pf, t, new Vector2(x, z), 9.5f + (float)rng.NextDouble() * 5.0f, (float)rng.NextDouble() * 360f, 0.50f, root);
                }
                else if (r < 0.95f && qBush != null)
                {
                    var b = SpawnPropGrounded(qBush, t, new Vector2(x, z), 1.3f + (float)rng.NextDouble() * 0.7f, (float)rng.NextDouble() * 360f, 0.15f, root);
                    ApplyBushMat(b, mats.BushLush);
                }
                else if (qMushroom != null)
                {
                    SpawnPropGrounded(qMushroom, t, new Vector2(x, z), 0.45f + (float)rng.NextDouble() * 0.3f, (float)rng.NextDouble() * 360f, 0.05f, root);
                }
            }

            // 2. WEST — Dusk Lake shoreline groves & islets
            for (int i = 0; i < 88; i++)
            {
                double a = rng.NextDouble() * Math.PI * 2;
                float rx = 44f + (float)rng.NextDouble() * 26f;
                float rz = 54f + (float)rng.NextDouble() * 26f;
                float x = DuskLakeCenter.x + (float)Math.Cos(a) * rx;
                float z = DuskLakeCenter.y + (float)Math.Sin(a) * rz;
                if (x < 12 || z < 12 || x > WorldSize - 12 || z > WorldSize - 12) continue;
                // Keep Dusk Lake sunset shore viewpoint clear of foreground blocking trunks!
                if (Vector2.Distance(new Vector2(x, z), new Vector2(144f, 188f)) < 14f) continue;
                Vector3 p = OnGround(t, new Vector2(x, z));
                if (p.y < WaterLevel + 0.95f || p.y > 32f || DistToRoadNetwork(x, z) < 5.2f) continue;
                if (t.terrainData.GetSteepness(x / WorldSize, z / WorldSize) > 23f) continue;

                float r = (float)rng.NextDouble();
                GameObject pf = r < 0.45f ? prefabs.Broadleafs[rng.Next(prefabs.Broadleafs.Count)]
                    : (r < 0.78f ? prefabs.Conifers[rng.Next(prefabs.Conifers.Count)] : prefabs.BroadleafGolden);
                SpawnTreeGrounded(pf, t, new Vector2(x, z), 9.0f + (float)rng.NextDouble() * 5.8f, (float)rng.NextDouble() * 360f, 0.50f, root);
            }
            // Iconic golden broadleaf on West Dusk Lake islet
            SpawnTreeGrounded(prefabs.BroadleafGolden, t, new Vector2(76f, 218f), 11.8f, 45f, 0.55f, root);
            SpawnTreeGrounded(prefabs.Conifers[2], t, new Vector2(82f, 178f), 9.5f, 110f, 0.50f, root);

            // 3. SOUTH — Dawn Valley sunlit broadleaf & golden groves (keep center meadow & showcase vista open!)
            for (int i = 0; i < 78; i++)
            {
                float side = rng.NextDouble() < 0.5 ? -1f : 1f;
                float x = DawnValleyCenter.x + side * (26f + (float)rng.NextDouble() * 56f);
                float z = 58f + (float)rng.NextDouble() * 96f;
                if (Vector2.Distance(new Vector2(x, z), SmallMagicHeroXZ) < 22f) continue;
                Vector3 p = OnGround(t, new Vector2(x, z));
                if (p.y < WaterLevel + 1f || DistToRoadNetwork(x, z) < 6f) continue;
                if (t.terrainData.GetSteepness(x / WorldSize, z / WorldSize) > 28f) continue;

                float r = (float)rng.NextDouble();
                GameObject pf = r < 0.55f ? prefabs.Broadleafs[rng.Next(prefabs.Broadleafs.Count)]
                    : (r < 0.80f ? prefabs.Conifers[rng.Next(prefabs.Conifers.Count)] : prefabs.BroadleafGolden);
                SpawnTreeGrounded(pf, t, new Vector2(x, z), 8.5f + (float)rng.NextDouble() * 5.2f, (float)rng.NextDouble() * 360f, 0.50f, root);
            }

            // 4. EAST — Firefly Gorge canyon rim conifers & golden broadleafs
            for (int i = 0; i < 82; i++)
            {
                float x = 258f + (float)rng.NextDouble() * 102f;
                float z = 142f + (float)rng.NextDouble() * 124f;
                if (Mathf.Abs(z - EastRoadCenterZ(x)) < 11.5f) continue;
                if (t.terrainData.GetSteepness(x / WorldSize, z / WorldSize) > 32f) continue;
                float r = (float)rng.NextDouble();
                GameObject pf = r < 0.52f ? prefabs.Conifers[rng.Next(prefabs.Conifers.Count)]
                    : (r < 0.80f ? prefabs.BroadleafGolden : prefabs.Broadleafs[rng.Next(prefabs.Broadleafs.Count)]);
                SpawnTreeGrounded(pf, t, new Vector2(x, z), 9.0f + (float)rng.NextDouble() * 6.5f, (float)rng.NextDouble() * 360f, 0.55f, root);
            }

            // 5. Outer 360° lush alpine foothill treeline
            for (int i = 0; i < 360; i++)
            {
                double a = rng.NextDouble() * Math.PI * 2;
                float rr = 128f + (float)rng.NextDouble() * 48f;
                float x = 200f + (float)Math.Cos(a) * rr;
                float z = 200f + (float)Math.Sin(a) * rr;
                if (x < 10 || z < 10 || x > WorldSize - 10 || z > WorldSize - 10) continue;
                Vector3 p = OnGround(t, new Vector2(x, z));
                if (p.y < WaterLevel + 1.2f || p.y > 37f || DistToRoadNetwork(x, z) < 5.5f) continue;
                if (t.terrainData.GetSteepness(x / WorldSize, z / WorldSize) > 23f) continue;

                GameObject pf = rng.NextDouble() < 0.72
                    ? prefabs.Conifers[rng.Next(prefabs.Conifers.Count)]
                    : prefabs.Broadleafs[rng.Next(prefabs.Broadleafs.Count)];
                SpawnTreeGrounded(pf, t, new Vector2(x, z), 10.5f + (float)rng.NextDouble() * 7.8f, (float)rng.NextDouble() * 360f, 0.55f, root);
            }
        }

        private static void ApplyBushMat(GameObject go, Material bushMat)
        {
            if (go == null || bushMat == null) return;
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                r.sharedMaterials = Enumerable.Repeat(bushMat, r.sharedMaterials.Length).ToArray();
            }
        }

        private static void BuildLakeFloatingLanterns(M1Prefabs prefabs)
        {
            DestroyExistingByName("World_M1_LakeLanterns");
            var root = new GameObject("World_M1_LakeLanterns").transform;

            // 12 graceful wish lanterns floating across Dusk Lake around pier & shallow wading cove
            Vector2[] positions =
            {
                new Vector2(129.0f, 193.5f),
                new Vector2(125.5f, 190.2f),
                new Vector2(122.0f, 194.8f),
                new Vector2(117.5f, 192.4f),
                new Vector2(110.0f, 195.0f),
                new Vector2(104.5f, 199.5f),
                new Vector2(107.0f, 206.5f),
                new Vector2(114.5f, 207.2f),
                new Vector2(121.0f, 206.4f),
                new Vector2(127.5f, 208.5f),
                new Vector2(96.5f, 196.0f),
                new Vector2(98.5f, 209.0f),
            };

            for (int i = 0; i < positions.Length; i++)
            {
                Vector2 xz = positions[i];
                float waterY = LakeFloatingLantern.SampleWaterHeight(xz.x, xz.y, 0f, WaterLevel);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefabs.LakeFloatLantern, root);
                go.name = $"SM_LakeFloatLantern_{i + 1:00}";
                go.transform.position = new Vector3(xz.x, waterY + 0.01f, xz.y);
                go.transform.rotation = Quaternion.Euler(0f, i * 33f, 0f);
                go.transform.localScale = Vector3.one * (1.15f + (i % 3) * 0.14f);
                var fl = go.GetComponent<LakeFloatingLantern>();
                if (fl != null)
                {
                    fl.waterLevel = WaterLevel;
                    fl.SetHomePosition(xz);
                }
            }
        }

        private static void BuildUpdraftZones(Terrain t, M1Materials mats)
        {
            DestroyExistingByName("World_M2_Updrafts");
            var root = new GameObject("World_M2_Updrafts").transform;

            Mesh helixMesh = BuildAndSaveUpdraftHelixMesh();
            CreateUpdraftZone("Updraft_DawnValley_GlideSlope", OnGround(t, new Vector2(196f, 82f)), 4.4f, 18f, mats.UpdraftWindParticle, mats.UpdraftRibbon, helixMesh, root);
            CreateUpdraftZone("Updraft_FireflyGorge_Cliff", OnGround(t, new Vector2(322f, 204f)), 4.2f, 18f, mats.UpdraftWindParticle, mats.UpdraftRibbon, helixMesh, root);
        }

        private static Mesh BuildAndSaveUpdraftHelixMesh()
        {
            const int strands = 3;
            const int segs = 48;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var cols = new List<Color>();
            var tris = new List<int>();

            for (int s = 0; s < strands; s++)
            {
                float baseAngle = s * (Mathf.PI * 2f / strands);
                int baseIdx = verts.Count;
                for (int i = 0; i <= segs; i++)
                {
                    float u = i / (float)segs;
                    float y = 0.4f + u * 15.0f;
                    float rad = Mathf.Lerp(2.4f, 3.6f, u) + Mathf.Sin(u * Mathf.PI * 3f + s) * 0.28f;
                    float ang = baseAngle + u * Mathf.PI * 3.8f;
                    Vector3 pos = new Vector3(Mathf.Cos(ang) * rad, y, Mathf.Sin(ang) * rad);
                    float halfH = Mathf.Lerp(0.14f, 0.34f, Mathf.Sin(u * Mathf.PI));
                    verts.Add(pos - Vector3.up * halfH);
                    verts.Add(pos + Vector3.up * halfH);
                    uvs.Add(new Vector2(u, 0f));
                    uvs.Add(new Vector2(u, 1f));
                    Color c = Color.Lerp(new Color(0.56f, 0.98f, 0.96f, 0.85f), new Color(1.0f, 0.94f, 0.65f, 0.85f), u);
                    cols.Add(c);
                    cols.Add(c);
                }
                for (int i = 0; i < segs; i++)
                {
                    int i0 = baseIdx + i * 2;
                    int i1 = i0 + 1;
                    int i2 = i0 + 2;
                    int i3 = i0 + 3;
                    tris.Add(i0); tris.Add(i2); tris.Add(i1);
                    tris.Add(i1); tris.Add(i2); tris.Add(i3);
                }
            }

            var mesh = new Mesh { name = "M1_UpdraftHelixMesh" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            string meshPath = M1MeshDir + "/M1_UpdraftHelixMesh.asset";
            AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.CreateAsset(mesh, meshPath);
            return mesh;
        }

        private static void CreateUpdraftZone(string name, Vector3 groundPos, float radius, float height, Material windMat, Material ribbonMat, Mesh helixMesh, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = groundPos;

            var cap = go.AddComponent<CapsuleCollider>();
            cap.isTrigger = true;
            cap.radius = radius;
            cap.height = height;
            cap.center = new Vector3(0f, height * 0.5f, 0f);

            var updraft = go.AddComponent<UpdraftZone>();
            updraft.zoneRadius = radius;
            updraft.zoneHeight = height;
            updraft.maxUpdraftHeight = height + 2f;
            updraft.liftAcceleration = 15.0f;
            updraft.autoBuildWindParticles = false; // We attach saved-asset helix visual & particle system below!

            // Flowing helical updraft wind ribbon visual (visible cleanly in both PlayMode & GPU capture!)
            var helixGo = new GameObject("UpdraftHelixStream");
            helixGo.transform.SetParent(go.transform, false);
            helixGo.AddComponent<MeshFilter>().sharedMesh = helixMesh;
            var hmr = helixGo.AddComponent<MeshRenderer>();
            hmr.sharedMaterial = ribbonMat;
            hmr.shadowCastingMode = ShadowCastingMode.Off;
            hmr.receiveShadows = false;

            // Visual helical rising wind streaks (saved asset material -> zero unsaved memory leaks)
            var psGo = new GameObject("UpdraftWindRings");
            psGo.transform.SetParent(go.transform, false);
            psGo.transform.localPosition = Vector3.up * 0.35f;
            var ps = psGo.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.loop = true;
            main.duration = 4f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.4f, 3.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.26f, 0.44f);
            main.startColor = new Color(0.68f, 0.98f, 0.98f, 0.85f);
            main.maxParticles = 140;

            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = 32f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius * 0.72f;
            shape.radiusThickness = 0.25f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.y = new ParticleSystem.MinMaxCurve(3.6f, 5.4f);
            vel.orbitalY = new ParticleSystem.MinMaxCurve(2.2f, 3.2f);

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.55f, 0.98f, 0.96f), 0f),
                    new GradientColorKey(new Color(0.95f, 1.0f, 0.98f), 0.5f),
                    new GradientColorKey(new Color(1.0f, 0.90f, 0.58f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.85f, 0.18f),
                    new GradientAlphaKey(0.75f, 0.72f),
                    new GradientAlphaKey(0f, 1f)
                });
            colLife.color = new ParticleSystem.MinMaxGradient(grad);

            var pr = ps.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = windMat;
            pr.renderMode = ParticleSystemRenderMode.Stretch;
            pr.lengthScale = 5.2f;
            pr.velocityScale = 0.28f;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            pr.receiveShadows = false;
        }

        // =========================================================================
        // 7. Waist-High Interactive Grass Ocean & Starry Single-Blossom Wildflowers
        // =========================================================================

        private static void RebuildTerrainGrassAndFlowers(Terrain terrain, M1Prefabs prefabs, M1Materials mats, System.Random rng)
        {
            TerrainData td = terrain.terrainData;

            GameObject dtGrassTall = MakeSingleMeshDetailPrefab(prefabs.GrassTall, "DT_SM_GrassTall", mats.GrassTall, out float hGrassTall);
            GameObject dtGrassLush = MakeSingleMeshDetailPrefab(prefabs.GrassLush, "DT_SM_GrassLush", mats.GrassLush, out float hGrassLush);

            // Bake multi-material Blender flowers into single-submesh palette meshes so URP Terrain Detail GPU Instancing draws Stem + Jewel Petals + Center!
            GameObject dtFlowerBlue = MakeBakedSingleSubmeshFlowerDetail(prefabs.FlowerBlue, "DT_SM_FlowerBlue", mats.DetailFlowerBlue, out float hFlBlue);
            GameObject dtFlowerRed = MakeBakedSingleSubmeshFlowerDetail(prefabs.FlowerRed, "DT_SM_FlowerRed", mats.DetailFlowerRed, out float hFlRed);
            GameObject dtFlowerWhite = MakeBakedSingleSubmeshFlowerDetail(prefabs.FlowerWhite, "DT_SM_FlowerWhite", mats.DetailFlowerWhite, out float hFlWhite);
            GameObject dtFlowerYellow = MakeBakedSingleSubmeshFlowerDetail(prefabs.FlowerYellow, "DT_SM_FlowerYellow", mats.DetailFlowerYellow, out float hFlYellow);

            var protos = new[]
            {
                BuildDetailProto(dtGrassTall, hGrassTall, 0.72f, 1.04f, 1.38f),
                BuildDetailProto(dtGrassLush, hGrassLush, 0.54f, 0.80f, 1.42f),
                BuildDetailProto(dtFlowerBlue, hFlBlue, 0.78f, 1.04f, 1.65f),
                BuildDetailProto(dtFlowerRed, hFlRed, 0.76f, 1.02f, 1.65f),
                BuildDetailProto(dtFlowerWhite, hFlWhite, 0.74f, 0.98f, 1.60f),
                BuildDetailProto(dtFlowerYellow, hFlYellow, 0.72f, 0.94f, 1.58f),
            };

            td.detailPrototypes = protos;
            td.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
            const int dr = 1024;
            td.SetDetailResolution(dr, 32);

            for (int p = 0; p < protos.Length; p++)
            {
                var map = new int[dr, dr];
                for (int y = 0; y < dr; y++)
                {
                    for (int x = 0; x < dr; x++)
                    {
                        float nx = x / (float)(dr - 1);
                        float nz = y / (float)(dr - 1);
                        float wx = nx * WorldSize;
                        float wz = nz * WorldSize;

                        float hgt = td.GetInterpolatedHeight(nx, nz);
                        if (hgt < WaterLevel + 0.55f || hgt > 43f) continue;
                        if (td.GetSteepness(nx, nz) > 28f) continue;

                        float roadD = DistToRoadNetwork(wx, wz);
                        if (roadD < 1.80f) continue;

                        float n = Fbm(wx * 0.030f, wz * 0.030f, 3);
                        float flowerNoise = Fbm(wx * 0.065f + 19f, wz * 0.065f + 7f, 2);
                        float dawnMask = Gaussian(wx, wz, DawnValleyCenter, 68f, 54f);
                        float meadowMask = Gaussian(wx, wz, new Vector2(192f, 165f), 58f, 52f);
                        float rainMask = Gaussian(wx, wz, RainForestCenter, 60f, 44f);
                        float lushFactor = Mathf.Clamp01(Mathf.Max(dawnMask, meadowMask));
                        float r = (float)rng.NextDouble();

                        int count = 0;
                        switch (p)
                        {
                            case 0: // Waist-high GrassClump_Tall (dense lush Small Magic grass ocean!)
                                if (rainMask > 0.55f)
                                    count = r < 0.65f ? 2 : 1;
                                else
                                    count = r < 0.95f ? (n > 0.42f || lushFactor > 0.35f ? 4 : 3) : 2;
                                break;
                            case 1: // Dense lower fullness GrassClump_Lush
                                count = r < 0.90f ? (n > 0.45f || lushFactor > 0.30f ? 3 : 2) : 1;
                                break;
                            case 2: // Starry Cobalt Blue micro-wildflowers (vivid starry scatter in emerald grass!)
                                count = ((lushFactor > 0.14f && r < 0.42f) || (flowerNoise > 0.48f && r < 0.24f)) ? 1 : 0;
                                break;
                            case 3: // Starry Poppy Red micro-wildflowers
                                count = ((lushFactor > 0.14f && r < 0.30f) || (flowerNoise > 0.52f && r < 0.18f)) ? 1 : 0;
                                break;
                            case 4: // Starry Daisy White micro-wildflowers
                                count = ((lushFactor > 0.14f && r < 0.36f) || (flowerNoise > 0.48f && r < 0.20f)) ? 1 : 0;
                                break;
                            case 5: // Starry Buttercup Yellow micro-wildflowers (restrained sparkle!)
                                count = ((dawnMask > 0.22f && r < 0.22f) || (flowerNoise > 0.58f && r < 0.10f)) ? 1 : 0;
                                break;
                        }

                        if (roadD < 3.0f) count = Mathf.Min(count, p < 2 ? 1 : 0);
                        map[y, x] = count;
                    }
                }
                td.SetDetailLayer(0, 0, p, map);
            }

            terrain.detailObjectDistance = 140f;
            terrain.detailObjectDensity = 1.0f;
            terrain.Flush();
            EditorUtility.SetDirty(td);
            EditorUtility.SetDirty(terrain);
        }

        private static DetailPrototype BuildDetailProto(GameObject prefab, float meshHeight, float minH, float maxH, float widthFactor)
        {
            float safeH = Mathf.Max(0.05f, meshHeight);
            float sMin = minH / safeH;
            float sMax = maxH / safeH;
            return new DetailPrototype
            {
                prototype = prefab,
                usePrototypeMesh = true,
                useInstancing = true,
                renderMode = DetailRenderMode.VertexLit,
                minHeight = sMin,
                maxHeight = sMax,
                minWidth = sMin * widthFactor,
                maxWidth = sMax * widthFactor,
                noiseSpread = 0.30f,
                alignToGround = 0.50f,
                positionJitter = 0.92f,
                density = 1.0f,
                healthyColor = Color.white,
                dryColor = Color.white,
            };
        }

        private static GameObject MakeSingleMeshDetailPrefab(GameObject srcPrefab, string name, Material mat, out float meshHeight)
        {
            var mf = srcPrefab.GetComponentInChildren<MeshFilter>(true);
            if (mf == null || mf.sharedMesh == null) throw new Exception("Detail mesh missing on " + srcPrefab.name);
            Mesh mesh = mf.sharedMesh;
            meshHeight = Mathf.Max(0.1f, mesh.bounds.size.y);

            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;

            string path = M1DetailDir + "/" + name + ".prefab";
            var saved = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return saved;
        }

        /// <summary>
        /// Combines a 3-submesh Blender flower (Stem / Petal / Center) into a 1-submesh mesh with palette UVs
        /// while preserving exact vertex positions, custom normals, and vertex colors (R=AO, G=bend weight).
        /// Guarantees URP GPU Instanced Terrain Details render ALL 3 flower parts vividly!
        /// </summary>
        private static GameObject MakeBakedSingleSubmeshFlowerDetail(GameObject flowerPrefab, string name, Material paletteMat, out float meshHeight)
        {
            var mf = flowerPrefab.GetComponentInChildren<MeshFilter>(true);
            if (mf == null || mf.sharedMesh == null) throw new Exception("Flower mesh missing on " + flowerPrefab.name);
            Mesh src = mf.sharedMesh;
            meshHeight = Mathf.Max(0.1f, src.bounds.size.y);

            Vector3[] srcVerts = src.vertices;
            Vector3[] srcNorms = src.normals;
            Color[] srcCols = src.colors != null && src.colors.Length == srcVerts.Length
                ? src.colors
                : Enumerable.Repeat(Color.white, srcVerts.Length).ToArray();

            var newVerts = new List<Vector3>();
            var newNorms = new List<Vector3>();
            var newCols = new List<Color>();
            var newUvs = new List<Vector2>();
            var newTris = new List<int>();

            float[] uCenters = { 0.167f, 0.500f, 0.833f }; // Submesh 0=Stem, 1=Petal, 2=Center
            int subCount = src.subMeshCount;
            for (int sm = 0; sm < subCount; sm++)
            {
                int[] smTris = src.GetTriangles(sm);
                float uVal = uCenters[Mathf.Min(sm, uCenters.Length - 1)];
                var vertMap = new Dictionary<int, int>();

                for (int i = 0; i < smTris.Length; i++)
                {
                    int oldIdx = smTris[i];
                    if (!vertMap.TryGetValue(oldIdx, out int newIdx))
                    {
                        newIdx = newVerts.Count;
                        vertMap[oldIdx] = newIdx;
                        newVerts.Add(srcVerts[oldIdx]);
                        newNorms.Add(oldIdx < srcNorms.Length ? srcNorms[oldIdx] : Vector3.up);
                        newCols.Add(srcCols[oldIdx]);
                        newUvs.Add(new Vector2(uVal, 0.5f));
                    }
                    newTris.Add(newIdx);
                }
            }

            var baked = new Mesh { name = name + "_Mesh" };
            baked.SetVertices(newVerts);
            baked.SetNormals(newNorms);
            baked.SetColors(newCols);
            baked.SetUVs(0, newUvs);
            baked.SetTriangles(newTris, 0);
            baked.RecalculateBounds();

            string meshPath = M1MeshDir + "/" + name + "_Mesh.asset";
            AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.CreateAsset(baked, meshPath);

            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = baked;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = paletteMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;

            string prefabPath = M1DetailDir + "/" + name + ".prefab";
            var saved = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            Object.DestroyImmediate(go);
            return saved;
        }

        private static void UpgradeForegroundDetails(Terrain t, M1Prefabs prefabs, System.Random rng)
        {
            // Keep S2's bioluminescent Firefly Gorge mushrooms, replace S2's clunky Quaternius yellow flowers
            // with delicate scattered Blender single-blossom jewel flowers!
            GameObject fgObj = GameObject.Find("World_S2_ForegroundDetails");
            if (fgObj == null) fgObj = new GameObject("World_S2_ForegroundDetails");

            var toRemove = new List<GameObject>();
            foreach (Transform ch in fgObj.transform)
            {
                if (!ch.name.StartsWith("BioMushroom_", StringComparison.OrdinalIgnoreCase))
                    toRemove.Add(ch.gameObject);
            }
            foreach (var g in toRemove) Object.DestroyImmediate(g);

            GameObject[] jewelFlowers = { prefabs.FlowerBlue, prefabs.FlowerRed, prefabs.FlowerWhite, prefabs.FlowerYellow };
            // Delicate starry jewel blossoms embedded across the Small Magic showcase meadow & Dawn Valley!
            for (int i = 0; i < 120; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float r = 2.4f + (float)rng.NextDouble() * 18.0f;
                Vector2 xz = SmallMagicHeroXZ + new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
                if (DistToRoadNetwork(xz.x, xz.y) < 2.5f) continue;

                // Weighted toward Cobalt Blue, Poppy Red, Daisy White like Small Magic benchmark!
                int pick = i % 10 < 4 ? 0 : (i % 10 < 7 ? 1 : (i % 10 < 9 ? 2 : 3));
                var go = (GameObject)PrefabUtility.InstantiatePrefab(jewelFlowers[pick], fgObj.transform);
                go.name = "SM_MeadowJewelFlower_" + i;
                go.transform.position = OnGround(t, xz) - Vector3.up * 0.02f;
                go.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                go.transform.localScale = Vector3.one * (1.15f + (float)rng.NextDouble() * 0.35f);
            }
        }

        // =========================================================================
        // 8. Wire Hero, Flower Fairy, Foliage Bridge, Magic, Camera & StageController
        // =========================================================================

        private static GameObject WireHeroAndCompanion(
            Terrain t,
            M1Prefabs prefabs,
            out HeroAnimatorDriver heroDriver,
            out ThirdPersonMotor heroMotor,
            out FlowerFairyController fairyCtrl,
            out GameObject fairyVisual,
            out EmotionResonanceVfxRig vfxRig,
            out EmotionMagicController magicCtrl,
            out FoliageInteractionBridge foliageBridge)
        {
            DestroyExistingByName("Hero_Placeholder");
            DestroyExistingByName("FlowerFairyCompanion");
            DestroyExistingByName("World_M2_Systems");

            // Hero_Placeholder instantiated from PF_M2_HeroPlayer
            Vector3 heroPos = OnGround(t, new Vector2(200f, 190f));
            var hero = (GameObject)PrefabUtility.InstantiatePrefab(prefabs.HeroPlayer);
            hero.name = "Hero_Placeholder";
            hero.transform.position = heroPos;
            Vector3 toGreatTree = OnGround(t, GreatTreePos) - heroPos;
            toGreatTree.y = 0f;
            hero.transform.rotation = toGreatTree.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toGreatTree.normalized) : Quaternion.identity;

            var cc = GetOrAdd<CharacterController>(hero);
            float hs = Mathf.Max(0.25f, Mathf.Abs(hero.transform.localScale.y));
            cc.height = 1.65f / hs;
            cc.radius = 0.34f / hs;
            cc.center = new Vector3(0f, 0.84f / hs, 0f);
            cc.stepOffset = 0.45f;
            cc.slopeLimit = 45f;

            heroMotor = GetOrAdd<ThirdPersonMotor>(hero);
            heroMotor.enableOpenWorldPhysics = true;
            heroMotor.waterLevel = WaterLevel;
            heroMotor.GlideEnabled = true;

            heroDriver = GetOrAdd<HeroAnimatorDriver>(hero);
            heroDriver.Bind(heroMotor, null); // Uses pre-mounted SM_ResonanceStaff + StaffTipAnchor!

            GetOrAdd<SecondarySpringSway>(hero);

            vfxRig = GetOrAdd<EmotionResonanceVfxRig>(hero);
            vfxRig.Initialize(hero.transform, heroDriver.StaffTipAnchor);

            magicCtrl = GetOrAdd<EmotionMagicController>(hero);

            // FlowerFairyCompanion using Blender PF_SM_FlowerFairy (saved asset materials only!)
            var fairyGo = new GameObject("FlowerFairyCompanion");
            fairyGo.transform.position = heroPos + hero.transform.right * 1.15f + hero.transform.forward * 0.55f + Vector3.up * 1.68f;
            fairyGo.transform.rotation = hero.transform.rotation;
            fairyCtrl = fairyGo.AddComponent<FlowerFairyController>();

            fairyVisual = (GameObject)PrefabUtility.InstantiatePrefab(prefabs.FlowerFairy, fairyGo.transform);
            fairyVisual.name = "PF_SM_FlowerFairy";
            fairyVisual.transform.localPosition = Vector3.zero;
            fairyVisual.transform.localRotation = Quaternion.identity;
            SetFairyWingPose(fairyVisual, 26f);

            // FoliageInteractionBridge on dedicated World_M2_Systems root
            var sysGo = new GameObject("World_M2_Systems");
            foliageBridge = sysGo.AddComponent<FoliageInteractionBridge>();
            foliageBridge.playerTransform = hero.transform;
            foliageBridge.playerPushRadius = 1.60f;
            foliageBridge.defaultAerialHazeColor = PeriwinkleHazeColor;
            foliageBridge.defaultAerialHazeStrength = 0.62f;
            foliageBridge.aerialHazeStartDist = 65f;
            foliageBridge.aerialHazeEndDist = 335f;
            foliageBridge.SetAerialHaze(PeriwinkleHazeColor, 0.62f, 65f, 335f);

            magicCtrl.Initialize(hero.transform, heroMotor, heroDriver, vfxRig, fairyCtrl, null, null, null, RegulationPathId.Control_FreeRoam);

            return hero;
        }

        private static void SetFairyWingPose(GameObject fairyVisual, float wingAngleDeg)
        {
            if (fairyVisual == null) return;
            Transform wl = FindChildRecursive(fairyVisual.transform, "Wing_L");
            Transform wr = FindChildRecursive(fairyVisual.transform, "Wing_R");
            if (wl != null) wl.localRotation = Quaternion.Euler(0f, -wingAngleDeg, 0f);
            if (wr != null) wr.localRotation = Quaternion.Euler(0f, wingAngleDeg, 0f);
        }

        private static Camera ConfigureMainCamera(Transform heroTransform, out OrbitCameraController orbitCam)
        {
            Camera cam = Camera.main;
            if (cam == null) cam = Object.FindFirstObjectByType<Camera>();
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                cam = camGo.AddComponent<Camera>();
            }
            GetOrAdd<AudioListener>(cam.gameObject);
            var acd = GetOrAdd<UniversalAdditionalCameraData>(cam.gameObject);
            acd.renderPostProcessing = true;
            acd.requiresDepthTexture = true;
            acd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            acd.antialiasingQuality = AntialiasingQuality.High;

            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 2600f;
            cam.fieldOfView = 52f;
            cam.allowHDR = true;

            orbitCam = GetOrAdd<OrbitCameraController>(cam.gameObject);
            orbitCam.minPitch = -10f;
            orbitCam.maxPitch = 58f;
            orbitCam.minDistance = 3.2f;
            orbitCam.maxDistance = 8.5f;
            orbitCam.SetTarget(heroTransform, heroTransform != null ? heroTransform.eulerAngles.y : 0f);

            return cam;
        }

        private static void WireStageController()
        {
            DestroyExistingByName("OpenWorldStageRoot");
            var stageGo = new GameObject("OpenWorldStageRoot");
            var stage = stageGo.AddComponent<RegulationStageController>();
            stage.defaultScenePath = RegulationPathId.Control_FreeRoam;
        }

        private static void RegisterBuildSettingsWithOpenWorld()
        {
            var scenes = new[]
            {
                new EditorBuildSettingsScene(LegacyMenuScene, true),
                new EditorBuildSettingsScene(LegacyDawnScene, true),
                new EditorBuildSettingsScene(LegacyDuskScene, true),
                new EditorBuildSettingsScene(LegacyRainScene, true),
                new EditorBuildSettingsScene(LegacyGorgeScene, true),
                new EditorBuildSettingsScene(ScenePath, true),
            };
            EditorBuildSettings.scenes = scenes;
        }

        private static void ResetSceneToCleanPlayReadyState(
            Terrain terrain,
            OpenWorldAtmosphereController atmoCtrl,
            GameObject hero,
            HeroAnimatorDriver heroDriver,
            FlowerFairyController fairyCtrl,
            EmotionResonanceVfxRig vfxRig,
            FoliageInteractionBridge foliageBridge,
            Camera cam)
        {
            Vector3 defaultPos = OnGround(terrain, new Vector2(200f, 190f));
            Vector3 lookDir = OnGround(terrain, GreatTreePos) - defaultPos;
            lookDir.y = 0f;
            Quaternion defaultRot = lookDir.sqrMagnitude > 0.01f ? Quaternion.LookRotation(lookDir.normalized) : Quaternion.identity;

            PositionHero(hero, defaultPos, defaultRot);
            heroDriver.SetPreviewPose("Idle");
            var anim = hero.GetComponentInChildren<Animator>(true);
            if (anim != null) anim.enabled = true;

            // Reset cloak bones to rest
            ResetHeroCloakPreview(hero);

            if (fairyCtrl != null)
            {
                fairyCtrl.transform.position = defaultPos + defaultRot * new Vector3(1.15f, 1.68f, 0.55f);
                fairyCtrl.transform.rotation = defaultRot;
            }

            if (vfxRig != null)
            {
                vfxRig.ApplyShowcasePose(false, 0f, false, false);
            }

            if (foliageBridge != null)
            {
                foliageBridge.ClearPreviewState();
                foliageBridge.SetAerialHaze(PeriwinkleHazeColor, 0.62f, 65f, 335f);
            }

            if (atmoCtrl != null)
            {
                atmoCtrl.ApplyPreviewImmediate(RegulationPathId.Control_FreeRoam, 0.5f, 0f);
                atmoCtrl.ClearRegulationOverride();
            }

            if (cam != null)
            {
                cam.fieldOfView = 52f;
                cam.transform.position = defaultPos - defaultRot * Vector3.forward * 5.2f + Vector3.up * 2.2f;
                cam.transform.rotation = Quaternion.LookRotation((defaultPos + Vector3.up * 1.4f + defaultRot * Vector3.forward * 8f) - cam.transform.position);
            }
        }

        // =========================================================================
        // 9. Capture ALL 16 Deterministic 1920x1080 GPU Screenshots (M1: 8, M2: 8)
        // =========================================================================

        private static void CaptureAll16Screenshots(
            Terrain terrain,
            OpenWorldAtmosphereController atmoCtrl,
            Camera cam,
            GameObject hero,
            HeroAnimatorDriver heroDriver,
            FlowerFairyController fairyCtrl,
            GameObject fairyVisual,
            EmotionResonanceVfxRig vfxRig,
            EmotionMagicController magicCtrl,
            FoliageInteractionBridge foliageBridge,
            M1Prefabs prefabs)
        {
            Directory.CreateDirectory(ShotDirM1);
            Directory.CreateDirectory(ShotDirM2);

            bool prevAsync = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            try
            {
                Vector3 greatTree = OnGround(terrain, GreatTreePos);
                var registry = AssetDatabase.LoadAssetAtPath<AppConfigRegistry>(RegistryPath);
                TMP_FontAsset chineseFont = registry != null ? registry.chineseFont : null;

                // Setup flagship Small Magic hero clearing pose & facing
                Vector3 smHeroPos = OnGround(terrain, SmallMagicHeroXZ);
                Quaternion smHeroRot = Quaternion.Euler(0f, -8f, 0f);

                // ---------------- M1_01: Flagship Small Magic Hero Sanctuary ----------------
                ApplyDaylightHaze(atmoCtrl, foliageBridge, RegulationPathId.Control_FreeRoam, 0.5f, 6.0f);
                PositionHero(hero, smHeroPos, smHeroRot);
                heroDriver.SetPreviewPose("Cast");
                fairyCtrl.transform.position = smHeroPos + smHeroRot * new Vector3(1.18f, 1.78f, 0.52f);
                fairyCtrl.transform.rotation = Quaternion.LookRotation((smHeroPos + smHeroRot * Vector3.forward * 6f) - fairyCtrl.transform.position);
                SetFairyWingPose(fairyVisual, 18f);

                vfxRig.Initialize(hero.transform, heroDriver.StaffTipAnchor);
                vfxRig.ApplyShowcasePose(domeOn: true, breathPhase01: 0.72f, wingsOn: false, zephyrRingOn: false);
                foliageBridge.playerPushRadius = 2.55f; // Part waist-high grass cleanly to reveal glowing cyan GroundRuneRing!
                foliageBridge.ApplyPreviewState(smHeroPos, Vector3.zero, Vector3.zero, 0f, 0f);

                Vector3 m101Cam = smHeroPos - smHeroRot * Vector3.forward * 5.65f + Vector3.up * 2.35f + smHeroRot * Vector3.right * 0.40f;
                Vector3 m101Target = smHeroPos + smHeroRot * Vector3.forward * 5.2f + Vector3.up * 1.65f;
                Shoot(cam, m101Cam, m101Target, 52f, Path.Combine(ShotDirM1, "M1_01_smallmagic_hero_sanctuary.png"));

                // ---------------- M2_03: Breath Sanctuary + Forest-Glass Chinese Wheel UI (capture right here while sanctuary is active!) ----------------
                var wheelHost = new GameObject("TempCaptureWheelUI");
                var wheelUI = wheelHost.AddComponent<EmotionResonanceWheelUI>();
                try
                {
                    magicCtrl.ApplyShowcaseState((int)EmotionMagicSlot.BreathSanctuary, domeActive: true, wingsActive: false, breathPhase01: 0.72f);
                    wheelUI.Initialize(chineseFont, magicCtrl);
                    wheelUI.SetShowcaseHighlight((int)EmotionMagicSlot.BreathSanctuary, true);
                    wheelUI.AttachToCameraForCapture(cam, 0.55f);

                    // Frame hero slightly left-of-center so right side showcases lush emerald meadow & starry wildflowers behind the circular wheel UI
                    Vector3 m203Cam = smHeroPos - smHeroRot * Vector3.forward * 6.05f + Vector3.up * 2.45f + smHeroRot * Vector3.right * 1.15f;
                    Vector3 m203Target = smHeroPos + smHeroRot * Vector3.forward * 5.0f + smHeroRot * Vector3.right * 1.30f + Vector3.up * 1.55f;
                    Shoot(cam, m203Cam, m203Target, 52f, Path.Combine(ShotDirM2, "M2_03_breath_sanctuary_wheel_ui.png"));
                }
                finally
                {
                    wheelUI.DetachFromCameraToOverlay();
                    Object.DestroyImmediate(wheelHost);
                }

                // Turn off dome & restore parting radius for scenic landscape shots
                foliageBridge.playerPushRadius = 1.60f;
                vfxRig.ApplyShowcasePose(false, 0f, false, false);
                foliageBridge.ClearPreviewState();

                // ---------------- M1_02: Central Meadow & Monumental Great Tree ----------------
                ApplyDaylightHaze(atmoCtrl, foliageBridge, RegulationPathId.Control_FreeRoam, 0.5f, 6.0f);
                Vector3 m102Cam = OnGround(terrain, new Vector2(226f, 164f)) + Vector3.up * 5.2f;
                Shoot(cam, m102Cam, greatTree + Vector3.up * 5.8f, 52f, Path.Combine(ShotDirM1, "M1_02_central_meadow_greattree.png"));

                // ---------------- M1_03: Dawn Valley Waist-High Grass Ocean & Jewel Wildflowers ----------------
                ApplyDaylightHaze(atmoCtrl, foliageBridge, RegulationPathId.Happy_Maintain, 0.72f, 6.5f);
                // Move hero out of background frame for pure meadow & wildflower showcase
                PositionHero(hero, OnGround(terrain, new Vector2(200f, 190f)), Quaternion.identity);
                fairyCtrl.transform.position = OnGround(terrain, new Vector2(201f, 191f)) + Vector3.up * 1.7f;
                Vector3 m103Cam = OnGround(terrain, new Vector2(180f, 134f)) + Vector3.up * 1.48f;
                Vector3 m103Target = OnGround(terrain, new Vector2(189f, 162f)) + Vector3.up * 2.2f;
                Shoot(cam, m103Cam, m103Target, 50f, Path.Combine(ShotDirM1, "M1_03_dawn_valley_grass_flowers.png"));

                // ---------------- M1_04: West Dusk Lake Sunset + Pier + 12 Floating Wish Lanterns ----------------
                atmoCtrl.ApplyPreviewImmediate(RegulationPathId.Happy_CalmDown, 0.14f, 6.0f);
                foliageBridge.SetAerialHaze(new Color(0.86f, 0.66f, 0.68f, 1f), 0.42f, 75f, 340f);
                Vector3 m104Cam = OnGround(terrain, new Vector2(142.5f, 190.5f)) + Vector3.up * 3.8f;
                Vector3 m104Target = new Vector3(106f, WaterLevel + 1.1f, 201f);
                Shoot(cam, m104Cam, m104Target, 52f, Path.Combine(ShotDirM1, "M1_04_dusk_lake_pier_lanterns.png"));

                // ---------------- M1_05: North Rain Forest Layered Jagged Conifers + Shrine + Golden Sunbeams ----------------
                atmoCtrl.ApplyPreviewImmediate(RegulationPathId.Sad_ToCalm, 0.92f, 4.5f);
                foliageBridge.SetAerialHaze(new Color(0.74f, 0.86f, 0.90f, 1f), 0.50f, 55f, 260f);
                Vector3 m105Cam = OnGround(terrain, new Vector2(NorthRoadCenterX(276f), 276f)) + Vector3.up * 2.6f;
                Vector3 m105Target = OnGround(terrain, RainShrinePos) + Vector3.up * 3.4f;
                Shoot(cam, m105Cam, m105Target, 54f, Path.Combine(ShotDirM1, "M1_05_rain_forest_conifers_sunbeams.png"));

                // ---------------- M1_06: East Firefly Gorge Glowing Lanterns + Fireflies + Hopeful Dawn ----------------
                atmoCtrl.ApplyPreviewImmediate(RegulationPathId.Sad_ToPositive, 0.28f, 7.0f);
                foliageBridge.SetAerialHaze(new Color(0.56f, 0.50f, 0.68f, 1f), 0.42f, 65f, 320f);
                Vector3 m106Cam = OnGround(terrain, new Vector2(271f, EastRoadCenterZ(271f) + 0.3f)) + Vector3.up * 3.8f;
                Vector3 m106Target = OnGround(terrain, FireflyOverlook) + Vector3.up * 2.8f;
                Shoot(cam, m106Cam, m106Target, 54f, Path.Combine(ShotDirM1, "M1_06_firefly_gorge_twilight_sunrise.png"));

                // ---------------- M1_07: Spherical-Normal Broadleaf & Conifer Canopy Close-Up ----------------
                ApplyDaylightHaze(atmoCtrl, foliageBridge, RegulationPathId.Control_FreeRoam, 0.5f, 3.0f);
                Vector3 m107Cam = OnGround(terrain, new Vector2(182f, 155f)) + Vector3.up * 5.2f;
                Vector3 m107Target = OnGround(terrain, new Vector2(194.5f, 169f)) + Vector3.up * 7.6f;
                Shoot(cam, m107Cam, m107Target, 46f, Path.Combine(ShotDirM1, "M1_07_canopy_spherical_normals_closeup.png"));

                // ---------------- M1_08: Hero + SM_ResonanceStaff + SM_FlowerFairy + SM_HangingLantern Close-Up ----------------
                ApplyDaylightHaze(atmoCtrl, foliageBridge, RegulationPathId.Control_FreeRoam, 0.5f, 4.0f);
                Vector3 lanternSpot = OnGround(terrain, new Vector2(189.5f, 196.5f));
                Vector3 closeHeroPos = OnGround(terrain, new Vector2(191.0f, 196.2f));
                // Face toward sun (NNE) so hero's face, cyan crystal staff, Flower Fairy & hanging lantern are warmly sunlit!
                Quaternion closeHeroRot = Quaternion.Euler(0f, 22f, 0f);
                PositionHero(hero, closeHeroPos, closeHeroRot);
                heroDriver.SetPreviewPose("Cast");
                fairyCtrl.transform.position = closeHeroPos + closeHeroRot * new Vector3(0.82f, 1.62f, 0.42f);
                fairyCtrl.transform.rotation = closeHeroRot * Quaternion.Euler(0f, -22f, 0f);
                SetFairyWingPose(fairyVisual, 18f);
                foliageBridge.ApplyPreviewState(closeHeroPos, Vector3.zero, Vector3.zero, 0f, 0f);

                Vector3 m108Cam = closeHeroPos + closeHeroRot * new Vector3(-0.35f, 1.48f, 3.10f);
                Vector3 m108Target = closeHeroPos + closeHeroRot * new Vector3(0.05f, 1.32f, -0.15f);
                Shoot(cam, m108Cam, m108Target, 44f, Path.Combine(ShotDirM1, "M1_08_hero_staff_fairy_closeup.png"));

                // ---------------- M2_01: GPU Real-Time Grass Parting Close 3/4 View ----------------
                ApplyDaylightHaze(atmoCtrl, foliageBridge, RegulationPathId.Control_FreeRoam, 0.5f, 4.0f);
                Vector3 partHeroPos = OnGround(terrain, new Vector2(182f, 142f));
                Quaternion partHeroRot = Quaternion.Euler(0f, 22f, 0f);
                PositionHero(hero, partHeroPos, partHeroRot);
                heroDriver.SetPreviewPose("Run");
                fairyCtrl.transform.position = partHeroPos + partHeroRot * new Vector3(1.1f, 1.85f, 0.4f);
                foliageBridge.playerPushRadius = 2.15f; // Emphasize crystal-clear parted path in waist-high emerald grass!
                foliageBridge.ApplyPreviewState(partHeroPos, partHeroRot * Vector3.forward * 5.2f, Vector3.zero, 0f, 0f);

                Vector3 m201Cam = partHeroPos + partHeroRot * new Vector3(2.2f, 2.45f, -3.1f);
                Vector3 m201Target = partHeroPos + Vector3.up * 0.72f + partHeroRot * Vector3.forward * 0.35f;
                Shoot(cam, m201Cam, m201Target, 48f, Path.Combine(ShotDirM2, "M2_01_gpu_grass_parting.png"));
                foliageBridge.playerPushRadius = 1.60f;
                foliageBridge.ClearPreviewState();

                // ---------------- M2_02: Dusk Lake Wading Ripples & Bobbing Floating Lanterns ----------------
                atmoCtrl.ApplyPreviewImmediate(RegulationPathId.Happy_CalmDown, 0.18f, 4.0f);
                foliageBridge.SetAerialHaze(new Color(0.84f, 0.64f, 0.70f, 1f), 0.40f, 75f, 340f);
                Vector2 wadeXZ = FindShallowWadePoint(terrain, 0.30f);
                Vector3 wadePos = OnGround(terrain, wadeXZ);
                Quaternion wadeRot = Quaternion.LookRotation(new Vector3(114f - wadePos.x, 0f, 198f - wadePos.z).normalized);
                PositionHero(hero, wadePos, wadeRot);
                heroDriver.SetPreviewPose("Run");
                fairyCtrl.transform.position = wadePos + wadeRot * new Vector3(1.05f, 1.85f, 0.4f);

                var tempRipples = CreatePreviewWadeRipples(new Vector3(wadePos.x, WaterLevel + 0.045f, wadePos.z));
                try
                {
                    Vector3 m202Cam = wadePos + wadeRot * new Vector3(-2.5f, 2.2f, -3.6f);
                    Vector3 m202Target = new Vector3(wadePos.x, WaterLevel + 0.55f, wadePos.z) + wadeRot * Vector3.forward * 1.4f;
                    Shoot(cam, m202Cam, m202Target, 50f, Path.Combine(ShotDirM2, "M2_02_dusk_lake_wading_ripples.png"));
                }
                finally
                {
                    Object.DestroyImmediate(tempRipples);
                }

                // ---------------- M2_04: Zephyr Bloom Expanding 360-Degree Grass Wave ----------------
                ApplyDaylightHaze(atmoCtrl, foliageBridge, RegulationPathId.Control_FreeRoam, 0.5f, 5.0f);
                Vector3 zephHeroPos = OnGround(terrain, new Vector2(186f, 136f));
                Quaternion zephHeroRot = Quaternion.Euler(0f, -15f, 0f);
                PositionHero(hero, zephHeroPos, zephHeroRot);
                heroDriver.SetPreviewPose("Cast");
                fairyCtrl.transform.position = zephHeroPos + zephHeroRot * new Vector3(1.25f, 1.92f, 0.6f);

                vfxRig.Initialize(hero.transform, heroDriver.StaffTipAnchor);
                vfxRig.ApplyShowcasePose(domeOn: false, breathPhase01: 0.5f, wingsOn: false, zephyrRingOn: true);
                foliageBridge.pulseRingWidth = 1.95f;
                foliageBridge.pulseGlowStrength = 0.42f;
                foliageBridge.ApplyPreviewState(zephHeroPos, Vector3.zero, zephHeroPos, 4.8f, 0.78f);

                Vector3 m204Cam = zephHeroPos - zephHeroRot * Vector3.forward * 8.6f + Vector3.up * 4.4f + zephHeroRot * Vector3.right * 1.6f;
                Vector3 m204Target = zephHeroPos + Vector3.up * 0.9f + zephHeroRot * Vector3.forward * 1.2f;
                Shoot(cam, m204Cam, m204Target, 52f, Path.Combine(ShotDirM2, "M2_04_zephyr_bloom_grass_wave.png"));
                foliageBridge.pulseRingWidth = 2.8f;
                foliageBridge.pulseGlowStrength = 1.0f;
                vfxRig.ApplyShowcasePose(false, 0f, false, false);
                foliageBridge.ClearPreviewState();

                // ---------------- M2_05: Sylva Glide Over Dawn Valley UpdraftZone ----------------
                ApplyDaylightHaze(atmoCtrl, foliageBridge, RegulationPathId.Happy_Maintain, 0.78f, 5.0f);
                Vector3 updraftBase = OnGround(terrain, new Vector2(196f, 82f));
                Vector3 glideHeroPos = updraftBase + Vector3.up * 7.8f + new Vector3(0.2f, 0f, 0.4f);
                Quaternion glideHeroRot = Quaternion.Euler(10f, 6f, 0f);
                PositionHero(hero, glideHeroPos, glideHeroRot);
                heroDriver.SetPreviewPose("Glide");
                fairyCtrl.transform.position = glideHeroPos + new Vector3(1.65f, 0.55f, 0.85f);
                fairyCtrl.transform.rotation = glideHeroRot;

                vfxRig.Initialize(hero.transform, heroDriver.StaffTipAnchor);
                vfxRig.ApplyShowcasePose(domeOn: false, breathPhase01: 0.5f, wingsOn: true, zephyrRingOn: false);
                SimulateUpdraftParticles(3.8f);

                Vector3 m205Cam = glideHeroPos + new Vector3(-2.8f, 2.4f, -6.4f);
                Vector3 m205Target = glideHeroPos + new Vector3(0.1f, -1.6f, 3.8f);
                Shoot(cam, m205Cam, m205Target, 56f, Path.Combine(ShotDirM2, "M2_05_sylva_glide_updraft.png"));
                vfxRig.ApplyShowcasePose(false, 0f, false, false);
                foliageBridge.ClearPreviewState();

                // ---------------- M2_06: Lumina Draw Curved Glowing Ribbon from Staff Crystal to Mote ----------------
                ApplyDaylightHaze(atmoCtrl, foliageBridge, RegulationPathId.Happy_Maintain, 0.65f, 5.0f);
                Vector3 lumHeroPos = OnGround(terrain, new Vector2(192f, 128f));
                Quaternion lumHeroRot = Quaternion.Euler(0f, -24f, 0f);
                PositionHero(hero, lumHeroPos, lumHeroRot);
                heroDriver.SetPreviewPose("Cast");
                foliageBridge.ApplyPreviewState(lumHeroPos, Vector3.zero, Vector3.zero, 0f, 0f);

                Vector3 staffTip = heroDriver.StaffTipAnchor != null
                    ? heroDriver.StaffTipAnchor.position
                    : lumHeroPos + Vector3.up * 1.65f + lumHeroRot * Vector3.right * 0.35f;
                Vector3 motePos = lumHeroPos + lumHeroRot * new Vector3(1.2f, 2.05f, 6.2f);
                fairyCtrl.transform.position = lumHeroPos + lumHeroRot * new Vector3(-1.35f, 1.92f, 2.4f);
                fairyCtrl.transform.rotation = Quaternion.LookRotation((motePos - fairyCtrl.transform.position).normalized);

                var tempMote = CreatePreviewDawnMote(motePos);
                try
                {
                    vfxRig.Initialize(hero.transform, heroDriver.StaffTipAnchor);
                    vfxRig.PlayLuminaDraw(staffTip, motePos);
                    vfxRig.PlayLuminaDraw(staffTip, fairyCtrl.transform.position + Vector3.up * 0.15f);

                    Vector3 m206Cam = lumHeroPos + lumHeroRot * new Vector3(-2.6f, 2.05f, -3.4f);
                    Vector3 m206Target = Vector3.Lerp(lumHeroPos + Vector3.up * 1.30f + lumHeroRot * Vector3.right * 0.25f, motePos, 0.46f);
                    Shoot(cam, m206Cam, m206Target, 52f, Path.Combine(ShotDirM2, "M2_06_lumina_draw_ribbon.png"));
                }
                finally
                {
                    Object.DestroyImmediate(tempMote);
                    vfxRig.ApplyShowcasePose(false, 0f, false, false);
                    HideActiveLuminaArcs();
                    foliageBridge.ClearPreviewState();
                }

                // ---------------- M2_07: Mid-Swing Hanging Lantern + Running Hero Cloak Sway & Grounded Trunks ----------------
                ApplyDaylightHaze(atmoCtrl, foliageBridge, RegulationPathId.Control_FreeRoam, 0.5f, 4.0f);
                GameObject roadLantern = GameObject.Find("CentralMeadow_Lantern_W");
                Transform lanternPivot = roadLantern != null ? FindChildRecursive(roadLantern.transform, "LanternPivot") : null;
                Quaternion origPivotRot = lanternPivot != null ? lanternPivot.localRotation : Quaternion.identity;
                try
                {
                    if (lanternPivot != null) lanternPivot.localRotation = Quaternion.Euler(24f, 0f, -15f);

                    Vector3 swayHeroPos = OnGround(terrain, new Vector2(191.2f, 196.2f));
                    Quaternion swayHeroRot = Quaternion.Euler(0f, 55f, 0f);
                    PositionHero(hero, swayHeroPos, swayHeroRot);
                    heroDriver.SetPreviewPose("Run");
                    ApplyHeroCloakSprintPreview(hero);
                    fairyCtrl.transform.position = swayHeroPos + swayHeroRot * new Vector3(1.15f, 1.92f, 0.35f);
                    foliageBridge.ApplyPreviewState(swayHeroPos, swayHeroRot * Vector3.forward * 5.0f, Vector3.zero, 0f, 0f);

                    Vector3 m207Cam = swayHeroPos + new Vector3(3.0f, 1.95f, -3.3f);
                    Vector3 m207Target = Vector3.Lerp(swayHeroPos + Vector3.up * 1.25f, lanternSpot + Vector3.up * 1.9f, 0.42f);
                    Shoot(cam, m207Cam, m207Target, 48f, Path.Combine(ShotDirM2, "M2_07_lantern_sway_and_secondary_physics.png"));
                }
                finally
                {
                    if (lanternPivot != null) lanternPivot.localRotation = origPivotRot;
                    ResetHeroCloakPreview(hero);
                    foliageBridge.ClearPreviewState();
                }

                // ---------------- M2_08: Elevated 5-Region Overview Map of Upgraded 05_OpenWorld_SylvaRealm ----------------
                ApplyDaylightHaze(atmoCtrl, foliageBridge, RegulationPathId.Control_FreeRoam, 0.5f, 0f);
                RenderSettings.fogDensity = 0.00070f;
                foliageBridge.SetAerialHaze(PeriwinkleHazeColor, 0.34f, 140f, 440f);
                Shoot(cam, new Vector3(200f, 186f, -32f), new Vector3(200f, 16f, 206f), 55f, Path.Combine(ShotDirM2, "M2_08_openworld_overview_upgraded.png"));
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = prevAsync;
            }
        }

        private static void ApplyDaylightHaze(OpenWorldAtmosphereController atmoCtrl, FoliageInteractionBridge foliageBridge,
            RegulationPathId path, float progress, float prewarm)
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

        private static void ApplyHeroCloakSprintPreview(GameObject hero)
        {
            if (hero == null) return;
            string[] names = { "CloakBone01", "CloakBone02", "CloakBone03" };
            float[] pitchDeg = { -16f, -22f, -26f };
            for (int i = 0; i < names.Length; i++)
            {
                Transform b = FindChildRecursive(hero.transform, names[i]);
                if (b != null)
                {
                    Quaternion delta = hero.transform.rotation * Quaternion.Euler(pitchDeg[i], 0f, 6f) * Quaternion.Inverse(hero.transform.rotation);
                    b.rotation = delta * b.rotation;
                }
            }
        }

        private static void ResetHeroCloakPreview(GameObject hero)
        {
            if (hero == null) return;
            // Re-sync from prefab asset local rotations for cloak bones cleanly
            var pf = AssetDatabase.LoadAssetAtPath<GameObject>(M2HeroDir + "/PF_M2_HeroPlayer.prefab");
            if (pf == null) return;
            string[] names = { "CloakBone01", "CloakBone02", "CloakBone03" };
            foreach (string n in names)
            {
                Transform src = FindChildRecursive(pf.transform, n);
                Transform dst = FindChildRecursive(hero.transform, n);
                if (src != null && dst != null) dst.localRotation = src.localRotation;
            }
        }

        private static Vector2 FindShallowWadePoint(Terrain t, float targetDepth)
        {
            // Scan along Dusk Lake south-east shore near floating lanterns for ~0.42m water depth
            Vector2 best = new Vector2(131.5f, 191.5f);
            float bestErr = 999f;
            for (float x = 126f; x <= 139f; x += 0.5f)
            {
                for (float z = 186f; z <= 195f; z += 0.5f)
                {
                    float depth = WaterLevel - t.SampleHeight(new Vector3(x, 0f, z));
                    float err = Mathf.Abs(depth - targetDepth);
                    if (err < bestErr)
                    {
                        bestErr = err;
                        best = new Vector2(x, z);
                    }
                }
            }
            return best;
        }

        private static GameObject CreatePreviewWadeRipples(Vector3 center)
        {
            var root = new GameObject("TempWadeRipples");
            root.transform.position = center;
            // Use EmoReg/EnergyRibbonURP with _LoopUV=1 so rings are soft, feathered, luminous water ripples (never hard solid stripes!)
            Shader ribSh = Shader.Find("EmoReg/EnergyRibbonURP") ?? Shader.Find("Universal Render Pipeline/Unlit");

            float[] radii = { 0.56f, 1.08f, 1.66f };
            float[] widths = { 0.08f, 0.07f, 0.06f };
            float[] opacities = { 0.52f, 0.34f, 0.20f };
            for (int r = 0; r < radii.Length; r++)
            {
                var ringGo = new GameObject("Ripple_" + r);
                ringGo.transform.SetParent(root.transform, false);
                ringGo.transform.localPosition = new Vector3(0f, r * 0.004f, 0f);
                var mesh = BuildFlatRingMesh(radii[r] - widths[r], radii[r] + widths[r], 48);
                ringGo.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = ringGo.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                var mat = new Material(ribSh);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", new Color(0.75f, 0.96f, 1.0f, 1f));
                if (mat.HasProperty("_CoreTint")) mat.SetColor("_CoreTint", new Color(0.95f, 0.99f, 1.0f, 1f));
                if (mat.HasProperty("_FlowSpeed")) mat.SetFloat("_FlowSpeed", 0.3f);
                if (mat.HasProperty("_Opacity")) mat.SetFloat("_Opacity", opacities[r]);
                if (mat.HasProperty("_EdgeSoftness")) mat.SetFloat("_EdgeSoftness", 0.85f);
                if (mat.HasProperty("_LoopUV")) mat.SetFloat("_LoopUV", 1f);
                mr.sharedMaterial = mat;
            }
            return root;
        }

        private static Mesh BuildFlatRingMesh(float innerR, float outerR, int segs)
        {
            var verts = new Vector3[(segs + 1) * 2];
            var uvs = new Vector2[(segs + 1) * 2];
            var cols = new Color[(segs + 1) * 2];
            var tris = new int[segs * 6];
            for (int i = 0; i <= segs; i++)
            {
                float frac = i / (float)segs;
                float a = frac * Mathf.PI * 2f;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                verts[i * 2] = new Vector3(c * innerR, 0f, s * innerR);
                verts[i * 2 + 1] = new Vector3(c * outerR, 0f, s * outerR);
                uvs[i * 2] = new Vector2(frac, 0f);
                uvs[i * 2 + 1] = new Vector2(frac, 1f);
                cols[i * 2] = Color.white;
                cols[i * 2 + 1] = Color.white;
            }
            for (int i = 0; i < segs; i++)
            {
                int i0 = i * 2, i1 = i0 + 1, i2 = i0 + 2, i3 = i0 + 3;
                int ti = i * 6;
                tris[ti] = i0; tris[ti + 1] = i1; tris[ti + 2] = i3;
                tris[ti + 3] = i0; tris[ti + 4] = i3; tris[ti + 5] = i2;
            }
            var m = new Mesh { vertices = verts, uv = uvs, colors = cols, triangles = tris };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static GameObject CreatePreviewDawnMote(Vector3 worldPos)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "TempPreviewDawnMote";
            go.transform.position = worldPos;
            go.transform.localScale = Vector3.one * 0.42f;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var mat = new Material(unlit);
            Color hdr = new Color(1.0f, 0.88f, 0.45f, 1f) * 3.8f;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", hdr);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", hdr);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;

            var pt = go.AddComponent<Light>();
            pt.type = LightType.Point;
            pt.color = new Color(1.0f, 0.85f, 0.45f);
            pt.intensity = 6f;
            pt.range = 8f;
            return go;
        }

        private static void HideActiveLuminaArcs()
        {
            var worldVfx = GameObject.Find("Vfx_WorldResonanceEffects");
            if (worldVfx == null) return;
            foreach (Transform ch in worldVfx.transform)
            {
                if (ch.name.StartsWith("LuminaDrawArc_")) ch.gameObject.SetActive(false);
            }
        }

        private static void SimulateUpdraftParticles(float seconds)
        {
            foreach (var uz in Object.FindObjectsByType<UpdraftZone>(FindObjectsSortMode.None))
            {
                var ps = uz.GetComponentInChildren<ParticleSystem>(true);
                if (ps != null)
                {
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    ps.Simulate(seconds, true, true, true);
                }
            }
        }

        // =========================================================================
        // 10. Grounding, Road Math & Capture Utilities
        // =========================================================================

        private static GameObject SpawnTreeGrounded(GameObject prefab, Terrain t, Vector2 xz, float targetHeight, float yaw, float sinkMeters, Transform parent)
        {
            if (prefab == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            Vector3 g = OnGround(t, xz);
            go.transform.position = g;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            var rends = go.GetComponentsInChildren<Renderer>(true);
            if (rends.Length > 0)
            {
                Bounds b = GetCombinedBounds(rends);
                float h = Mathf.Max(0.1f, b.size.y);
                go.transform.localScale *= targetHeight / h;
                b = GetCombinedBounds(rends);
                // Blender trees already include flared root sink below local Y=0; align bottom cleanly below ground!
                go.transform.position += Vector3.up * ((g.y - sinkMeters) - b.min.y);
            }
            return go;
        }

        private static GameObject SpawnPropGrounded(GameObject prefab, Terrain t, Vector2 xz, float targetHeight, float yaw, float sinkMeters, Transform parent)
        {
            if (prefab == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            Vector3 g = OnGround(t, xz);
            go.transform.position = g;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            var rends = go.GetComponentsInChildren<Renderer>(true);
            if (rends.Length > 0)
            {
                Bounds b = GetCombinedBounds(rends);
                float h = Mathf.Max(0.05f, b.size.y);
                go.transform.localScale *= targetHeight / h;
                b = GetCombinedBounds(rends);
                go.transform.position += Vector3.up * ((g.y - sinkMeters) - b.min.y);
            }
            return go;
        }

        private static Bounds GetCombinedBounds(Renderer[] rends)
        {
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
            return b;
        }

        private static Vector3 OnGround(Terrain t, Vector2 xz)
        {
            float y = t.SampleHeight(new Vector3(xz.x, 0f, xz.y)) + t.transform.position.y;
            return new Vector3(xz.x, y, xz.y);
        }

        private static float Fbm(float x, float y, int oct)
        {
            float a = 0.5f, f = 1f, s = 0f, n = 0f;
            for (int i = 0; i < oct; i++)
            {
                s += a * Mathf.PerlinNoise(x * f + 17.3f * i, y * f + 11.7f * i);
                n += a;
                a *= 0.5f;
                f *= 2.02f;
            }
            return s / n;
        }

        private static float Gaussian(float x, float z, Vector2 c, float rx, float rz)
        {
            float dx = (x - c.x) / rx;
            float dz = (z - c.y) / rz;
            return Mathf.Exp(-0.5f * (dx * dx + dz * dz));
        }

        private static float EastRoadCenterZ(float wx) => 204f + 6f * Mathf.Sin((wx - 230f) / 28f);
        private static float SouthRoadCenterX(float wz) => 198f + 10f * Mathf.Sin((wz - 100f) / 28f);
        private static float WestRoadCenterZ(float wx) => 200f + 5f * Mathf.Sin((wx - 140f) / 20f);
        private static float NorthRoadCenterX(float wz) => 198f + 8f * Mathf.Sin((wz - 230f) / 26f);

        private static float DistToRoadNetwork(float wx, float wz)
        {
            float minD = 999f;
            float ringDist = Mathf.Abs(Vector2.Distance(new Vector2(wx, wz), GreatTreePos) - 14.5f);
            minD = Mathf.Min(minD, ringDist);
            if (wz >= 72f && wz <= 198f) minD = Mathf.Min(minD, Mathf.Abs(wx - SouthRoadCenterX(wz)));
            if (wx >= 134f && wx <= 190f) minD = Mathf.Min(minD, Mathf.Abs(wz - WestRoadCenterZ(wx)));
            if (wz >= 218f && wz <= 320f) minD = Mathf.Min(minD, Mathf.Abs(wx - NorthRoadCenterX(wz)));
            if (wx >= 210f && wx <= 346f) minD = Mathf.Min(minD, Mathf.Abs(wz - EastRoadCenterZ(wx)));
            return minD;
        }

        private static void Shoot(Camera cam, Vector3 pos, Vector3 target, float fov, string file)
        {
            const int W = 1920, H = 1080;
            cam.transform.position = pos;
            cam.transform.rotation = Quaternion.LookRotation((target - pos).normalized);
            cam.fieldOfView = fov;
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            cam.targetTexture = rt;
            Canvas.ForceUpdateCanvases();
            for (int i = 0; i < 4; i++) cam.Render();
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
            Debug.Log("[M1] Shot " + file);
        }

        private static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.white;
        }

        private static Transform FindChildRecursive(Transform root, string exactName)
        {
            if (root == null) return null;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (string.Equals(t.name, exactName, StringComparison.Ordinal)) return t;
            }
            return null;
        }

        private static void DestroyExistingByName(string name)
        {
            GameObject existing = GameObject.Find(name);
            if (existing != null) Object.DestroyImmediate(existing);
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            T existing = go.GetComponent<T>();
            return existing != null ? existing : go.AddComponent<T>();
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
