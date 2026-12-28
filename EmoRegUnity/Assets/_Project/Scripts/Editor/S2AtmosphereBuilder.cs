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
    /// S2 Dynamic Atmosphere, Particle & Light-Shaft Builder for 05_OpenWorld_SylvaRealm.unity.
    /// Non-destructively upgrades the S1 open-world scene by attaching:
    ///   - OpenWorldBiomeProfile ScriptableObject (5 regions with Start -> End regulation arcs)
    ///   - OpenWorldAtmosphereController (spatial free-roam blending + guided regulation override + procedural audio)
    ///   - 6 stylized URP particle systems (Dawn Petals, Anime Wind Ribbons, Dusk Lake Motes, Rain Streaks, Forest Mist, Firefly Swarm)
    ///   - Volumetric Stylized God-Ray sunbeams (Rain Forest clearing, Great Tree, Dawn Valley, Sunrise Overlook)
    ///   - Extra foreground wildflowers & Firefly Gorge bioluminescent mushrooms
    /// Renders 8 deterministic 1920x1080 verification screenshots (including 0->1 regulation progression pairs)
    /// to E:\Uni-Emo-Reg_Sys\docs\visual\screenshots\S2\.
    /// </summary>
    public static class S2AtmosphereBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/OpenWorld/05_OpenWorld_SylvaRealm.unity";
        private const string S1GenDir = "Assets/_Project/Art/Generated/S1_World";
        private const string S2GenDir = "Assets/_Project/Art/Generated/S2_Atmosphere";
        private const string S2TexDir = S2GenDir + "/Textures";
        private const string S2MatDir = S2GenDir + "/Materials";
        private const string Store = "Assets/StoreImported";
        private const string SkyRoot = Store + "/AllSkyFree";
        private const string ShotDirDefault = @"E:\Uni-Emo-Reg_Sys\docs\visual\screenshots\S2";

        private const float WaterLevel = 12.6f;

        private static readonly Vector2 GreatTreePos = new Vector2(200f, 208f);
        private static readonly Vector2 DawnValleyCenter = new Vector2(196f, 108f);
        private static readonly Vector2 DuskLakeCenter = new Vector2(96f, 200f);
        private static readonly Vector2 RainForestCenter = new Vector2(198f, 304f);
        private static readonly Vector2 RainShrinePos = new Vector2(198f, 318f);
        private static readonly Vector2 FireflyGorgeCenter = new Vector2(304f, 204f);
        private static readonly Vector2 FireflyOverlook = new Vector2(344f, 204f);

        private static float SouthRoadCenterX(float wz) => 198f + 10f * Mathf.Sin((wz - 100f) / 28f);
        private static float NorthRoadCenterX(float wz) => 198f + 8f * Mathf.Sin((wz - 230f) / 26f);
        private static float EastRoadCenterZ(float wx) => 204f + 6f * Mathf.Sin((wx - 230f) / 28f);

        [MenuItem("EmoReg/Sandbox/S2 注入五区动态氛围与粒子并截图")]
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
                Debug.LogError("[S2] FAILED: " + ex);
                EditorApplication.Exit(1);
            }
        }

        private static void BuildAndCapture(string shotDir)
        {
            if (!File.Exists(Path.GetFullPath(ScenePath)))
                throw new Exception("S1 scene missing: " + ScenePath + ". Build S1 first.");

            EnsureFolder(S2GenDir);
            EnsureFolder(S2TexDir);
            EnsureFolder(S2MatDir);

            // CRITICAL: Open target scene FIRST before creating/loading assets, so OpenScene(Single)
            // never unloads newly created ScriptableObject/Material references from memory!
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Terrain terrain = Object.FindFirstObjectByType<Terrain>();
            if (terrain == null) throw new Exception("World_Terrain not found in " + ScenePath);

            // 1. Generate clean stylized particle textures & URP materials
            Texture2D texGlow = CreateSoftGlowTexture(S2TexDir + "/Tex_S2_SoftGlowOrb.png");
            Texture2D texPetal = CreatePetalTexture(S2TexDir + "/Tex_S2_SakuraPetal.png");
            Texture2D texRain = CreateRainStreakTexture(S2TexDir + "/Tex_S2_RainStreak.png");
            Texture2D texMist = CreateMistPuffTexture(S2TexDir + "/Tex_S2_MistPuff.png");
            Texture2D texWind = CreateWindRibbonTexture(S2TexDir + "/Tex_S2_WindRibbon.png");

            Material matPetal = MakeParticleMat("M_S2_DawnPetals", texPetal, additive: false, new Color(1.0f, 0.96f, 0.92f, 0.94f));
            Material matWind = MakeParticleMat("M_S2_WindRibbon", texWind, additive: false, new Color(0.97f, 1.0f, 1.0f, 0.72f));
            Material matDuskMote = MakeParticleMat("M_S2_DuskMote", texGlow, additive: true, new Color(2.4f, 1.90f, 1.25f, 0.95f));
            Material matRain = MakeParticleMat("M_S2_RainStreak", texRain, additive: false, new Color(0.86f, 0.94f, 1.0f, 0.66f));
            Material matMist = MakeParticleMat("M_S2_ForestMist", texMist, additive: false, new Color(0.84f, 0.92f, 0.96f, 0.24f));
            Material matFirefly = MakeParticleMat("M_S2_FireflyGlow", texGlow, additive: true, new Color(3.6f, 3.05f, 1.65f, 1.0f));
            Material matGodRay = MakeGodRayMat("M_S2_GodRay");
            Material matBioMushroom = MakeBioMushroomMat("M_S2_BioMushroom");

            // 2. Build 5-Zone OpenWorldBiomeProfile ScriptableObject
            OpenWorldBiomeProfile biomeProfile = BuildBiomeProfileAsset();
            AssetDatabase.SaveAssets();

            Light sun = FindDirectionalLight();
            Camera cam = Camera.main ?? Object.FindFirstObjectByType<Camera>();
            Volume postFx = Object.FindFirstObjectByType<Volume>();
            Material waterMat = AssetDatabase.LoadAssetAtPath<Material>(S1GenDir + "/Materials/M_S1_DuskLakeWater.mat");
            GameObject hero = GameObject.Find("Hero_Placeholder");

            // Clean any previous S2 root for 100% idempotency
            DestroyExistingByName("World_S2_Atmosphere");
            DestroyExistingByName("World_S2_ForegroundDetails");

            // Replace S1's static firefly solid spheres with subtle lights + true glowing PS_FireflySwarm particle halos!
            GameObject oldStaticFf = GameObject.Find("World_FireflyGorge_Fireflies");
            if (oldStaticFf != null)
            {
                foreach (Transform ch in oldStaticFf.transform.Cast<Transform>().ToList())
                {
                    if (ch.name.StartsWith("FireflyMote_")) Object.DestroyImmediate(ch.gameObject);
                }
            }

            // 4. Build World_S2_Atmosphere hierarchy & wire OpenWorldAtmosphereController
            var s2Root = new GameObject("World_S2_Atmosphere");
            var ctrl = s2Root.AddComponent<OpenWorldAtmosphereController>();
            ctrl.biomeProfile = biomeProfile;
            ctrl.followTarget = hero != null ? hero.transform : (cam != null ? cam.transform : null);
            ctrl.directionalSun = sun;
            ctrl.lakeWaterMaterial = waterMat;
            ctrl.globalPostFxVolume = postFx;
            ctrl.godRayMaterial = matGodRay;

            ctrl.dawnPetalsSystem = BuildDawnPetalsPS(s2Root.transform, terrain, matPetal);
            ctrl.meadowWindSystem = BuildMeadowWindPS(s2Root.transform, terrain, matWind);
            ctrl.duskMotesSystem = BuildDuskMotesPS(s2Root.transform, matDuskMote);
            ctrl.rainForestRainSystem = BuildRainForestRainPS(s2Root.transform, terrain, matRain);
            ctrl.rainForestMistSystem = BuildRainForestMistPS(s2Root.transform, terrain, matMist);
            ctrl.fireflySwarmSystem = BuildFireflySwarmPS(s2Root.transform, terrain, matFirefly);

            ctrl.petalsMaxRate = 85f;
            ctrl.windMaxRate = 24f;
            ctrl.duskMotesMaxRate = 48f;
            ctrl.rainMaxRate = 760f;
            ctrl.mistMaxRate = 32f;
            ctrl.firefliesMaxRate = 95f;

            // 5. Build Volumetric Stylized God-Ray shafts
            BuildVolumetricGodRays(s2Root.transform, terrain, matGodRay);

            // 6. Add foreground wildflowers & Firefly Gorge bioluminescent mushrooms
            BuildForegroundStoryDetails(terrain, matBioMushroom, new System.Random(20261228));

            // Set clean sunlit free-roam state as default saved state
            ctrl.ApplyPreviewImmediate(RegulationPathId.Control_FreeRoam, 0.5f, 0f);
            ctrl.ClearRegulationOverride();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();

            // 7. Capture 8 deterministic 1920x1080 S2 screenshots showcasing all 5 zones + Start->End emotional arcs!
            Directory.CreateDirectory(shotDir);
            bool prevAsync = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            try
            {
                Vector3 greatTree = OnGround(terrain, GreatTreePos);

                // Shot 1: Central Meadow — sunlit breeze wind ribbons, floating petals & Great Tree god rays
                ctrl.ApplyPreviewImmediate(RegulationPathId.Control_FreeRoam, 0.5f, 6.5f);
                LogState("S2_01", sun, matGodRay);
                Vector3 centralCam = OnGround(terrain, new Vector2(228f, 166f)) + Vector3.up * 5.2f;
                Shoot(cam, centralCam, greatTree + Vector3.up * 5.8f, 52f, Path.Combine(shotDir, "S2_01_central_meadow_wind.png"));

                // Shot 2: South Dawn Valley (Happy_Maintain, progress 0.75) — lush flower meadow, fluttering petals & wind ribbons
                ctrl.ApplyPreviewImmediate(RegulationPathId.Happy_Maintain, 0.75f, 7.0f);
                LogState("S2_02", sun, matGodRay);
                Vector3 dawnCam = OnGround(terrain, new Vector2(SouthRoadCenterX(92f) - 2.5f, 92f)) + Vector3.up * 2.8f;
                Vector3 dawnTarget = OnGround(terrain, new Vector2(SouthRoadCenterX(148f), 148f)) + Vector3.up * 3.5f;
                Shoot(cam, dawnCam, dawnTarget, 54f, Path.Combine(shotDir, "S2_02_dawn_valley_petals.png"));

                // Shot 3: West Dusk Lake Start (Happy_CalmDown, progress 0.0) — rosy sunset reflection & warm floating lake motes
                Vector3 lakeCam = OnGround(terrain, new Vector2(148f, 186f)) + Vector3.up * 4.6f;
                Vector3 lakeTarget = new Vector3(92f, WaterLevel + 2.2f, 202f);
                ctrl.ApplyPreviewImmediate(RegulationPathId.Happy_CalmDown, 0.0f, 6.5f);
                LogState("S2_03", sun, matGodRay);
                Shoot(cam, lakeCam, lakeTarget, 52f, Path.Combine(shotDir, "S2_03_dusk_lake_sunset_start.png"));

                // Shot 4: West Dusk Lake End (Happy_CalmDown, progress 1.0) — deep tranquil lavender-blue twilight calm & lantern glow
                ctrl.ApplyPreviewImmediate(RegulationPathId.Happy_CalmDown, 1.0f, 6.5f);
                LogState("S2_04", sun, matGodRay);
                Shoot(cam, lakeCam, lakeTarget, 52f, Path.Combine(shotDir, "S2_04_dusk_lake_twilight_end.png"));

                // Shot 5: North Rain Forest Start (Sad_ToCalm, progress 0.0) — misty rain shower, slanted rain streaks & woodland fog
                Vector2 rainCamXZ = new Vector2(NorthRoadCenterX(276f), 276f);
                Vector3 rainCam = OnGround(terrain, rainCamXZ) + Vector3.up * 2.5f;
                Vector3 rainTarget = OnGround(terrain, RainShrinePos) + Vector3.up * 3.0f;
                ctrl.ApplyPreviewImmediate(RegulationPathId.Sad_ToCalm, 0.0f, 4.0f);
                LogState("S2_05", sun, matGodRay);
                Shoot(cam, rainCam, rainTarget, 54f, Path.Combine(shotDir, "S2_05_rain_forest_shower_start.png"));

                // Shot 6: North Rain Forest End (Sad_ToCalm, progress 1.0) — rain lifts, warm golden Tyndall sunbeams pour onto mossy shrine!
                ctrl.ApplyPreviewImmediate(RegulationPathId.Sad_ToCalm, 1.0f, 4.0f);
                LogState("S2_06", sun, matGodRay);
                Shoot(cam, rainCam, rainTarget, 54f, Path.Combine(shotDir, "S2_06_rain_forest_sunbeams_end.png"));

                // Shot 7: East Firefly Gorge Start (Sad_ToPositive, progress 0.0) — starlit canyon glowing with dynamic firefly swarms & bio-mushrooms
                Vector2 gorgeCamXZ = new Vector2(256f, EastRoadCenterZ(256f) + 0.8f);
                Vector3 gorgeCam = OnGround(terrain, gorgeCamXZ) + Vector3.up * 5.0f;
                Vector3 gorgeTarget = OnGround(terrain, FireflyOverlook) + Vector3.up * 3.6f;
                ctrl.ApplyPreviewImmediate(RegulationPathId.Sad_ToPositive, 0.0f, 7.5f);
                LogState("S2_07", sun, matGodRay);
                Shoot(cam, gorgeCam, gorgeTarget, 54f, Path.Combine(shotDir, "S2_07_firefly_gorge_night_start.png"));

                // Shot 8: East Firefly Gorge End (Sad_ToPositive, progress 1.0) — hopeful rose-gold sunrise over the canyon & golden rays!
                ctrl.ApplyPreviewImmediate(RegulationPathId.Sad_ToPositive, 1.0f, 7.5f);
                LogState("S2_08", sun, matGodRay);
                Shoot(cam, gorgeCam, gorgeTarget, 54f, Path.Combine(shotDir, "S2_08_firefly_gorge_sunrise_end.png"));
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = prevAsync;
            }

            // Restore clean sunny daytime state and save final scene
            ctrl.ApplyPreviewImmediate(RegulationPathId.Control_FreeRoam, 0.5f, 0f);
            ctrl.ClearRegulationOverride();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[S2] Upgraded " + ScenePath + " with dynamic atmosphere/particles and captured 8 screenshots to " + shotDir);
        }

        // ---------------------------------------------------------------- Biome Profile Asset (5 Regions x Start/End Arcs)

        private static OpenWorldBiomeProfile BuildBiomeProfileAsset()
        {
            string path = S2GenDir + "/S2_OpenWorldBiomeProfile.asset";
            var profile = AssetDatabase.LoadAssetAtPath<OpenWorldBiomeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<OpenWorldBiomeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }

            Material skyBlue = AssetDatabase.LoadAssetAtPath<Material>(SkyRoot + "/Epic_BlueSunset/Epic_BlueSunset.mat");
            Material skyPink = AssetDatabase.LoadAssetAtPath<Material>(SkyRoot + "/Epic_GloriousPink/Epic_GloriousPink.mat");
            Material skyColdSunset = AssetDatabase.LoadAssetAtPath<Material>(SkyRoot + "/Cold Sunset/Cold Sunset.mat");
            Material skyOvercast = AssetDatabase.LoadAssetAtPath<Material>(SkyRoot + "/Overcast Low/AllSky_Overcast4_Low.mat");
            Material skyNight = AssetDatabase.LoadAssetAtPath<Material>(SkyRoot + "/Night MoonBurst/Night Moon Burst.mat");

            // Base clear sunlit state
            var meadowState = new OpenWorldMoodState
            {
                sunColor = new Color(1.0f, 0.97f, 0.90f),
                sunIntensity = 1.28f,
                sunEuler = new Vector3(38f, 204f, 0f),
                shadowStrength = 0.60f,
                skyAmbient = new Color(0.58f, 0.77f, 0.96f),
                equatorAmbient = new Color(0.68f, 0.80f, 0.76f),
                groundAmbient = new Color(0.32f, 0.45f, 0.30f),
                fogColor = new Color(0.75f, 0.87f, 0.97f),
                fogDensity = 0.0020f,
                waterShallow = new Color(0.20f, 0.75f, 0.78f, 0.84f),
                waterDeep = new Color(0.08f, 0.32f, 0.56f, 0.96f),
                waterSkyReflect = new Color(0.74f, 0.88f, 0.99f, 1.0f),
                waterCaustic = new Color(0.68f, 0.96f, 0.96f, 1.0f),
                waterSunSparkle = 1.05f,
                postExposure = 0.08f,
                contrast = 7f,
                saturation = 12f,
                temperature = 4f,
                tint = 1f,
                bloomThreshold = 1.05f,
                bloomIntensity = 0.40f,
                vignetteIntensity = 0.11f,
                petalsWeight = 0.35f,
                windWeight = 0.85f,
                duskMotesWeight = 0f,
                rainWeight = 0f,
                mistWeight = 0f,
                firefliesWeight = 0f,
                godRayAlpha = 0.65f,
                lanternIntensityMultiplier = 0.6f,
            };

            // Dawn Valley (Happy_Maintain): warm morning breeze -> golden flower radiance
            var dawnStart = meadowState;
            dawnStart.sunColor = new Color(1.0f, 0.94f, 0.82f);
            dawnStart.sunIntensity = 1.32f;
            dawnStart.sunEuler = new Vector3(32f, 185f, 0f);
            dawnStart.temperature = 8f;
            dawnStart.petalsWeight = 0.75f;
            dawnStart.windWeight = 0.90f;
            dawnStart.godRayAlpha = 0.75f;

            var dawnEnd = dawnStart;
            dawnEnd.sunColor = new Color(1.0f, 0.96f, 0.85f);
            dawnEnd.sunIntensity = 1.42f;
            dawnEnd.sunEuler = new Vector3(36f, 198f, 0f);
            dawnEnd.temperature = 10f;
            dawnEnd.saturation = 15f;
            dawnEnd.bloomIntensity = 0.48f;
            dawnEnd.petalsWeight = 1.0f;
            dawnEnd.windWeight = 1.0f;
            dawnEnd.godRayAlpha = 1.0f;

            // Dusk Lake (Happy_CalmDown): vibrant rose-gold sunset -> serene lavender twilight stillness
            var duskStart = new OpenWorldMoodState
            {
                sunColor = new Color(1.0f, 0.66f, 0.44f),
                sunIntensity = 1.48f,
                sunEuler = new Vector3(11f, 266f, 0f),
                shadowStrength = 0.56f,
                skyAmbient = new Color(0.64f, 0.50f, 0.74f),
                equatorAmbient = new Color(0.95f, 0.64f, 0.54f),
                groundAmbient = new Color(0.28f, 0.26f, 0.34f),
                fogColor = new Color(0.90f, 0.65f, 0.60f),
                fogDensity = 0.0025f,
                waterShallow = new Color(0.48f, 0.50f, 0.64f, 0.86f),
                waterDeep = new Color(0.14f, 0.20f, 0.40f, 0.96f),
                waterSkyReflect = new Color(0.98f, 0.68f, 0.56f, 1.0f),
                waterCaustic = new Color(0.96f, 0.78f, 0.62f, 1.0f),
                waterSunSparkle = 1.35f,
                postExposure = 0.10f,
                contrast = 8f,
                saturation = 13f,
                temperature = 12f,
                tint = 5f,
                bloomThreshold = 0.96f,
                bloomIntensity = 0.52f,
                vignetteIntensity = 0.15f,
                petalsWeight = 0f,
                windWeight = 0.20f,
                duskMotesWeight = 0.80f,
                rainWeight = 0f,
                mistWeight = 0f,
                firefliesWeight = 0f,
                godRayAlpha = 0.18f,
                lanternIntensityMultiplier = 1.15f,
            };

            var duskEnd = new OpenWorldMoodState
            {
                sunColor = new Color(0.84f, 0.66f, 0.88f),
                sunIntensity = 0.88f,
                sunEuler = new Vector3(7f, 272f, 0f),
                shadowStrength = 0.42f,
                skyAmbient = new Color(0.40f, 0.44f, 0.72f),
                equatorAmbient = new Color(0.60f, 0.52f, 0.74f),
                groundAmbient = new Color(0.20f, 0.22f, 0.32f),
                fogColor = new Color(0.46f, 0.46f, 0.68f),
                fogDensity = 0.0031f,
                waterShallow = new Color(0.32f, 0.44f, 0.68f, 0.88f),
                waterDeep = new Color(0.09f, 0.14f, 0.34f, 0.97f),
                waterSkyReflect = new Color(0.74f, 0.66f, 0.90f, 1.0f),
                waterCaustic = new Color(0.76f, 0.84f, 0.98f, 1.0f),
                waterSunSparkle = 0.85f,
                postExposure = 0.04f,
                contrast = 6f,
                saturation = 8f,
                temperature = -8f,
                tint = 7f,
                bloomThreshold = 0.92f,
                bloomIntensity = 0.56f,
                vignetteIntensity = 0.18f,
                petalsWeight = 0f,
                windWeight = 0f,
                duskMotesWeight = 1.0f,
                rainWeight = 0f,
                mistWeight = 0f,
                firefliesWeight = 0f,
                godRayAlpha = 0f,
                lanternIntensityMultiplier = 1.75f,
            };

            // Rain Forest (Sad_ToCalm): cool misty shower -> gentle clearing with golden canopy sunbeams!
            var rainStart = new OpenWorldMoodState
            {
                sunColor = new Color(0.74f, 0.86f, 0.96f),
                sunIntensity = 0.86f,
                sunEuler = new Vector3(50f, 178f, 0f),
                shadowStrength = 0.34f,
                skyAmbient = new Color(0.52f, 0.64f, 0.76f),
                equatorAmbient = new Color(0.60f, 0.70f, 0.76f),
                groundAmbient = new Color(0.24f, 0.34f, 0.32f),
                fogColor = new Color(0.64f, 0.76f, 0.84f),
                fogDensity = 0.0068f,
                waterShallow = new Color(0.24f, 0.56f, 0.64f, 0.86f),
                waterDeep = new Color(0.10f, 0.26f, 0.42f, 0.96f),
                waterSkyReflect = new Color(0.66f, 0.76f, 0.84f, 1.0f),
                waterCaustic = new Color(0.54f, 0.76f, 0.82f, 1.0f),
                waterSunSparkle = 0.35f,
                postExposure = 0.02f,
                contrast = 4f,
                saturation = 2f,
                temperature = -10f,
                tint = 2f,
                bloomThreshold = 1.05f,
                bloomIntensity = 0.36f,
                vignetteIntensity = 0.16f,
                petalsWeight = 0f,
                windWeight = 0f,
                duskMotesWeight = 0f,
                rainWeight = 1.0f,
                mistWeight = 1.0f,
                firefliesWeight = 0f,
                godRayAlpha = 0f,
                lanternIntensityMultiplier = 1.35f,
            };

            var rainEnd = new OpenWorldMoodState
            {
                sunColor = new Color(1.0f, 0.95f, 0.82f),
                sunIntensity = 1.30f,
                sunEuler = new Vector3(40f, 165f, 0f),
                shadowStrength = 0.54f,
                skyAmbient = new Color(0.60f, 0.78f, 0.92f),
                equatorAmbient = new Color(0.72f, 0.82f, 0.76f),
                groundAmbient = new Color(0.30f, 0.44f, 0.32f),
                fogColor = new Color(0.76f, 0.88f, 0.90f),
                fogDensity = 0.0032f,
                waterShallow = new Color(0.24f, 0.74f, 0.76f, 0.85f),
                waterDeep = new Color(0.09f, 0.32f, 0.54f, 0.96f),
                waterSkyReflect = new Color(0.76f, 0.88f, 0.96f, 1.0f),
                waterCaustic = new Color(0.72f, 0.96f, 0.94f, 1.0f),
                waterSunSparkle = 0.95f,
                postExposure = 0.10f,
                contrast = 7f,
                saturation = 11f,
                temperature = 7f,
                tint = 1f,
                bloomThreshold = 0.98f,
                bloomIntensity = 0.48f,
                vignetteIntensity = 0.12f,
                petalsWeight = 0.15f,
                windWeight = 0.25f,
                duskMotesWeight = 0f,
                rainWeight = 0.06f,
                mistWeight = 0.32f,
                firefliesWeight = 0f,
                godRayAlpha = 1.25f,
                lanternIntensityMultiplier = 1.15f,
            };

            // Firefly Gorge (Sad_ToPositive): enchanted moonlit firefly canyon -> hopeful golden sunrise over the overlook!
            var gorgeStart = new OpenWorldMoodState
            {
                sunColor = new Color(0.58f, 0.74f, 1.0f),
                sunIntensity = 0.94f,
                sunEuler = new Vector3(28f, 68f, 0f),
                shadowStrength = 0.42f,
                skyAmbient = new Color(0.26f, 0.38f, 0.62f),
                equatorAmbient = new Color(0.32f, 0.42f, 0.58f),
                groundAmbient = new Color(0.16f, 0.22f, 0.30f),
                fogColor = new Color(0.15f, 0.24f, 0.42f),
                fogDensity = 0.0030f,
                waterShallow = new Color(0.16f, 0.40f, 0.62f, 0.88f),
                waterDeep = new Color(0.06f, 0.12f, 0.28f, 0.97f),
                waterSkyReflect = new Color(0.42f, 0.58f, 0.84f, 1.0f),
                waterCaustic = new Color(0.42f, 0.80f, 0.86f, 1.0f),
                waterSunSparkle = 0.70f,
                postExposure = 0.10f,
                contrast = 9f,
                saturation = 12f,
                temperature = -12f,
                tint = 2f,
                bloomThreshold = 0.82f,
                bloomIntensity = 0.68f,
                vignetteIntensity = 0.18f,
                petalsWeight = 0f,
                windWeight = 0f,
                duskMotesWeight = 0f,
                rainWeight = 0f,
                mistWeight = 0f,
                firefliesWeight = 1.0f,
                godRayAlpha = 0f,
                lanternIntensityMultiplier = 1.55f,
            };

            var gorgeEnd = new OpenWorldMoodState
            {
                sunColor = new Color(1.0f, 0.78f, 0.52f),
                sunIntensity = 1.52f,
                sunEuler = new Vector3(14f, 268f, 0f), // Warm morning sunrise breaking from the East overlook!
                shadowStrength = 0.52f,
                skyAmbient = new Color(0.70f, 0.62f, 0.82f),
                equatorAmbient = new Color(0.96f, 0.72f, 0.56f),
                groundAmbient = new Color(0.34f, 0.36f, 0.34f),
                fogColor = new Color(0.92f, 0.74f, 0.62f),
                fogDensity = 0.0024f,
                waterShallow = new Color(0.48f, 0.64f, 0.72f, 0.86f),
                waterDeep = new Color(0.16f, 0.26f, 0.46f, 0.96f),
                waterSkyReflect = new Color(0.98f, 0.78f, 0.60f, 1.0f),
                waterCaustic = new Color(0.98f, 0.88f, 0.66f, 1.0f),
                waterSunSparkle = 1.40f,
                postExposure = 0.14f,
                contrast = 8f,
                saturation = 15f,
                temperature = 14f,
                tint = 4f,
                bloomThreshold = 0.88f,
                bloomIntensity = 0.62f,
                vignetteIntensity = 0.12f,
                petalsWeight = 0.25f,
                windWeight = 0.45f,
                duskMotesWeight = 0f,
                rainWeight = 0f,
                mistWeight = 0f,
                firefliesWeight = 0.82f,
                godRayAlpha = 1.15f,
                lanternIntensityMultiplier = 1.25f,
            };

            profile.zones = new[]
            {
                new OpenWorldBiomeZone
                {
                    zoneName = "CentralMeadow",
                    pathId = RegulationPathId.Control_FreeRoam,
                    audioMood = AmbientAudioMood.DawnMeadow,
                    centerXZ = new Vector2(200f, 200f),
                    influenceRadius = 68f,
                    startSkybox = skyBlue,
                    endSkybox = skyBlue,
                    startState = meadowState,
                    endState = meadowState,
                },
                new OpenWorldBiomeZone
                {
                    zoneName = "DawnValley",
                    pathId = RegulationPathId.Happy_Maintain,
                    audioMood = AmbientAudioMood.DawnMeadow,
                    centerXZ = DawnValleyCenter,
                    influenceRadius = 74f,
                    startSkybox = skyBlue,
                    endSkybox = skyBlue,
                    startState = dawnStart,
                    endState = dawnEnd,
                },
                new OpenWorldBiomeZone
                {
                    zoneName = "DuskLake",
                    pathId = RegulationPathId.Happy_CalmDown,
                    audioMood = AmbientAudioMood.DuskLake,
                    centerXZ = DuskLakeCenter,
                    influenceRadius = 82f,
                    startSkybox = skyPink,
                    endSkybox = skyColdSunset != null ? skyColdSunset : skyPink,
                    startState = duskStart,
                    endState = duskEnd,
                },
                new OpenWorldBiomeZone
                {
                    zoneName = "RainForest",
                    pathId = RegulationPathId.Sad_ToCalm,
                    audioMood = AmbientAudioMood.RainForest,
                    centerXZ = RainForestCenter,
                    influenceRadius = 78f,
                    startSkybox = skyOvercast,
                    endSkybox = skyBlue,
                    startState = rainStart,
                    endState = rainEnd,
                },
                new OpenWorldBiomeZone
                {
                    zoneName = "FireflyGorge",
                    pathId = RegulationPathId.Sad_ToPositive,
                    audioMood = AmbientAudioMood.FireflyGorge,
                    centerXZ = FireflyGorgeCenter,
                    influenceRadius = 82f,
                    startSkybox = skyNight,
                    endSkybox = skyPink,
                    startState = gorgeStart,
                    endState = gorgeEnd,
                },
            };

            EditorUtility.SetDirty(profile);
            return profile;
        }

        // ---------------------------------------------------------------- 6 Stylized Particle Systems

        private static ParticleSystem BuildDawnPetalsPS(Transform parent, Terrain t, Material mat)
        {
            var go = new GameObject("PS_DawnPetals");
            go.transform.SetParent(parent, false);
            go.transform.position = OnGround(t, new Vector2(198f, 148f)) + Vector3.up * 7.5f;
            var ps = go.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.duration = 10f;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6.5f, 10.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.32f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.maxParticles = 900;

            var petalGrad = new Gradient();
            petalGrad.SetKeys(
                new[] {
                    new GradientColorKey(new Color(1.0f, 0.78f, 0.85f), 0.0f),
                    new GradientColorKey(new Color(1.0f, 0.94f, 0.68f), 0.5f),
                    new GradientColorKey(new Color(1.0f, 0.98f, 0.92f), 1.0f)
                },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.95f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(petalGrad);

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(110f, 9f, 125f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(0.9f, 1.8f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.85f, -0.35f);
            vel.z = new ParticleSystem.MinMaxCurve(0.4f, 1.0f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.65f;
            noise.frequency = 0.35f;

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-1.4f, 1.4f);

            ApplySoftFadeOverLifetime(ps);
            ConfigureRenderer(ps, mat, ParticleSystemRenderMode.Billboard);
            return ps;
        }

        private static ParticleSystem BuildMeadowWindPS(Transform parent, Terrain t, Material mat)
        {
            // Signature Breath-of-the-Wild / Genshin sweeping translucent wind streaks!
            var go = new GameObject("PS_MeadowWindRibbons");
            go.transform.SetParent(parent, false);
            go.transform.position = OnGround(t, new Vector2(198f, 158f)) + Vector3.up * 4.5f;
            var ps = go.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(6.0f, 10.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.44f);
            main.startColor = new Color(0.98f, 1.0f, 0.95f, 0.72f);
            main.maxParticles = 220;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(115f, 7.5f, 125f);
            shape.rotation = new Vector3(0f, 68f, 0f); // Sweep gently diagonally across valley

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.55f;
            noise.frequency = 0.25f;

            ApplySoftFadeOverLifetime(ps, 0.25f, 0.72f);
            var r = ConfigureRenderer(ps, mat, ParticleSystemRenderMode.Stretch);
            r.lengthScale = 9.5f;
            r.velocityScale = 0.30f;
            return ps;
        }

        private static ParticleSystem BuildDuskMotesPS(Transform parent, Material mat)
        {
            var go = new GameObject("PS_DuskLakeMotes");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(DuskLakeCenter.x + 12f, WaterLevel + 3.2f, DuskLakeCenter.y);
            var ps = go.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5.5f, 9.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.56f);
            main.maxParticles = 280;

            var grad = new Gradient();
            grad.SetKeys(
                new[] {
                    new GradientColorKey(new Color(1.0f, 0.82f, 0.52f), 0f),
                    new GradientColorKey(new Color(0.98f, 0.72f, 0.88f), 0.6f),
                    new GradientColorKey(new Color(0.76f, 0.88f, 1.0f), 1f)
                },
                new[] { new GradientAlphaKey(0.90f, 0f), new GradientAlphaKey(0.90f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(grad);

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(95f, 6.0f, 105f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.y = new ParticleSystem.MinMaxCurve(0.12f, 0.32f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            noise.frequency = 0.22f;

            ApplySoftFadeOverLifetime(ps);
            ConfigureRenderer(ps, mat, ParticleSystemRenderMode.Billboard);
            return ps;
        }

        private static ParticleSystem BuildRainForestRainPS(Transform parent, Terrain t, Material mat)
        {
            var go = new GameObject("PS_RainForestRain");
            go.transform.SetParent(parent, false);
            go.transform.position = OnGround(t, new Vector2(198f, 298f)) + Vector3.up * 22f;
            var ps = go.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.0f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.20f);
            main.startColor = new Color(0.86f, 0.94f, 1.0f, 0.65f);
            main.maxParticles = 2400;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(68f, 4f, 72f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = -1.8f;
            vel.y = -15.5f;
            vel.z = 0.6f;

            var r = ConfigureRenderer(ps, mat, ParticleSystemRenderMode.Stretch);
            r.lengthScale = 5.6f;
            r.velocityScale = 0.08f;
            return ps;
        }

        private static ParticleSystem BuildRainForestMistPS(Transform parent, Terrain t, Material mat)
        {
            var go = new GameObject("PS_RainForestMist");
            go.transform.SetParent(parent, false);
            go.transform.position = OnGround(t, new Vector2(198f, 304f)) + Vector3.up * 2.8f;
            var ps = go.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(7f, 12f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
            main.startSize = new ParticleSystem.MinMaxCurve(7.5f, 14.0f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.84f, 0.92f, 0.96f, 0.22f);
            main.maxParticles = 180;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(88f, 3.5f, 92f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = 0.35f;
            vel.y = 0.08f;

            ApplySoftFadeOverLifetime(ps, 0.28f, 0.72f);
            ConfigureRenderer(ps, mat, ParticleSystemRenderMode.Billboard);
            return ps;
        }

        private static ParticleSystem BuildFireflySwarmPS(Transform parent, Terrain t, Material mat)
        {
            var go = new GameObject("PS_FireflySwarm");
            go.transform.SetParent(parent, false);
            go.transform.position = OnGround(t, FireflyGorgeCenter) + Vector3.up * 4.0f;
            var ps = go.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5.5f, 9.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.36f, 0.85f);
            main.maxParticles = 700;

            var grad = new Gradient();
            grad.SetKeys(
                new[] {
                    new GradientColorKey(new Color(1.0f, 0.88f, 0.30f), 0.0f),
                    new GradientColorKey(new Color(1.0f, 0.95f, 0.56f), 0.65f),
                    new GradientColorKey(new Color(0.42f, 0.98f, 0.92f), 1.0f)
                },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(grad);

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(88f, 7.0f, 36f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.75f;
            noise.frequency = 0.40f;

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var pulse = new Gradient();
            pulse.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, 0.20f),
                    new GradientAlphaKey(0.45f, 0.50f),
                    new GradientAlphaKey(1f, 0.78f),
                    new GradientAlphaKey(0f, 1f)
                });
            colLife.color = new ParticleSystem.MinMaxGradient(pulse);

            ConfigureRenderer(ps, mat, ParticleSystemRenderMode.Billboard);
            return ps;
        }

        private static void ApplySoftFadeOverLifetime(ParticleSystem ps, float fadeIn = 0.18f, float fadeOut = 0.80f)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, fadeIn),
                    new GradientAlphaKey(1f, fadeOut),
                    new GradientAlphaKey(0f, 1f)
                });
            col.color = new ParticleSystem.MinMaxGradient(g);
        }

        private static ParticleSystemRenderer ConfigureRenderer(ParticleSystem ps, Material mat, ParticleSystemRenderMode mode)
        {
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = mode;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        // ---------------------------------------------------------------- Volumetric God-Ray Sunbeams

        private static void BuildVolumetricGodRays(Transform parent, Terrain t, Material godRayMat)
        {
            var rayRoot = new GameObject("World_S2_GodRays").transform;
            rayRoot.SetParent(parent, false);
            Mesh shaftMesh = BuildGodRayShaftMesh();

            // 1. North Rain Forest mossy shrine clearing — dramatic clearing sunbeams through tall pine canopy!
            Vector2[] rainRays =
            {
                RainShrinePos + new Vector2(-3.5f, 2.0f),
                RainShrinePos + new Vector2(0.8f, -1.5f),
                RainShrinePos + new Vector2(4.2f, 3.2f),
                RainShrinePos + new Vector2(-1.8f, -9.5f),
                RainShrinePos + new Vector2(3.6f, -14.0f),
                RainShrinePos + new Vector2(-4.8f, -18.5f),
            };
            for (int i = 0; i < rainRays.Length; i++)
                SpawnGodRay(rayRoot, shaftMesh, godRayMat, OnGround(t, rainRays[i]), 3.2f + (i % 3) * 0.9f, 26f, Quaternion.Euler(24f, 155f, 12f), "GodRay_RainForest_" + i);

            // 2. Central Great Tree & South Dawn Valley — warm morning shafts
            Vector2[] meadowRays =
            {
                GreatTreePos + new Vector2(-7.5f, 4.0f),
                GreatTreePos + new Vector2(8.0f, -3.5f),
                new Vector2(SouthRoadCenterX(118f) - 6f, 118f),
                new Vector2(SouthRoadCenterX(132f) + 7f, 132f),
                new Vector2(SouthRoadCenterX(145f) - 4f, 145f),
            };
            for (int i = 0; i < meadowRays.Length; i++)
                SpawnGodRay(rayRoot, shaftMesh, godRayMat, OnGround(t, meadowRays[i]), 3.8f + (i % 2) * 1.2f, 28f, Quaternion.Euler(26f, 196f, -8f), "GodRay_Meadow_" + i);

            // 3. East Firefly Gorge Sunrise Overlook — graceful diagonal sunrise rays slicing across the eastern ridge!
            Vector2[] gorgeRays =
            {
                new Vector2(314f, EastRoadCenterZ(314f) + 7f),
                new Vector2(328f, EastRoadCenterZ(328f) - 7f),
                new Vector2(342f, EastRoadCenterZ(342f) + 6f),
                new Vector2(292f, EastRoadCenterZ(292f) - 5f),
            };
            for (int i = 0; i < gorgeRays.Length; i++)
                SpawnGodRay(rayRoot, shaftMesh, godRayMat, OnGround(t, gorgeRays[i]), 3.4f + (i % 2) * 0.9f, 28f, Quaternion.Euler(30f, 235f, 16f), "GodRay_Sunrise_" + i);
        }

        private static void SpawnGodRay(Transform parent, Mesh mesh, Material mat, Vector3 groundPos, float radius, float height, Quaternion tilt, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = groundPos - Vector3.up * 0.6f;
            go.transform.rotation = tilt;
            go.transform.localScale = new Vector3(radius, height, radius);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private static Mesh BuildGodRayShaftMesh()
        {
            const int segs = 24;
            var verts = new Vector3[(segs + 1) * 2];
            var norms = new Vector3[(segs + 1) * 2];
            var uvs = new Vector2[(segs + 1) * 2];
            var tris = new int[segs * 6];

            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float a = u * Mathf.PI * 2f;
                float cx = Mathf.Cos(a), sz = Mathf.Sin(a);
                // Slightly flared toward ground (radius 1.15 at base, 0.55 at canopy top)
                verts[i * 2] = new Vector3(cx * 1.15f, 0f, sz * 1.15f);
                verts[i * 2 + 1] = new Vector3(cx * 0.55f, 1f, sz * 0.55f);
                Vector3 n = new Vector3(cx, 0.15f, sz).normalized;
                norms[i * 2] = n;
                norms[i * 2 + 1] = n;
                uvs[i * 2] = new Vector2(u, 0f);
                uvs[i * 2 + 1] = new Vector2(u, 1f);
            }
            int ti = 0;
            for (int i = 0; i < segs; i++)
            {
                int b0 = i * 2, t0 = b0 + 1, b1 = b0 + 2, t1 = b0 + 3;
                tris[ti++] = b0; tris[ti++] = t0; tris[ti++] = b1;
                tris[ti++] = b1; tris[ti++] = t0; tris[ti++] = t1;
            }
            var m = new Mesh { name = "S2_GodRayShaftMesh", vertices = verts, normals = norms, uv = uvs, triangles = tris };
            m.RecalculateBounds();
            string meshPath = S2GenDir + "/S2_GodRayShaftMesh.asset";
            AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.CreateAsset(m, meshPath);
            return m;
        }

        // ---------------------------------------------------------------- Foreground Wildflowers & Bioluminescent Mushrooms

        private static void BuildForegroundStoryDetails(Terrain t, Material bioMushroomMat, System.Random rng)
        {
            var root = new GameObject("World_S2_ForegroundDetails").transform;
            var flower3 = AssetDatabase.LoadAssetAtPath<GameObject>(S1GenDir + "/Prefabs/PF_S1_Flower_3_Group.prefab");
            var flower4 = AssetDatabase.LoadAssetAtPath<GameObject>(S1GenDir + "/Prefabs/PF_S1_Flower_4_Group.prefab");
            var mushroom = AssetDatabase.LoadAssetAtPath<GameObject>(S1GenDir + "/Prefabs/PF_S1_Mushroom_Common.prefab");

            // 1. Hand-framed wildflower ribbons flanking the South Dawn Valley trail & Central Great Tree!
            if (flower3 != null && flower4 != null)
            {
                for (int i = 0; i < 110; i++)
                {
                    float z = 84f + (float)rng.NextDouble() * 102f;
                    float side = rng.NextDouble() < 0.5 ? -1f : 1f;
                    float x = SouthRoadCenterX(z) + side * (2.6f + (float)rng.NextDouble() * 14f);
                    Vector3 g = OnGround(t, new Vector2(x, z));
                    var src = rng.NextDouble() < 0.55 ? flower3 : flower4;
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(src, root);
                    go.transform.position = g - Vector3.up * 0.05f;
                    go.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                    float s = 0.38f + (float)rng.NextDouble() * 0.32f;
                    go.transform.localScale = Vector3.one * s;
                    GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
                }
            }

            // 2. Softly glowing bioluminescent mushroom clusters bordering the East Firefly Gorge canyon trail!
            if (mushroom != null)
            {
                for (int i = 0; i < 36; i++)
                {
                    float x = 264f + (float)rng.NextDouble() * 76f;
                    float side = i % 2 == 0 ? 1f : -1f;
                    float z = EastRoadCenterZ(x) + side * (2.4f + (float)rng.NextDouble() * 6.5f);
                    Vector3 g = OnGround(t, new Vector2(x, z));
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(mushroom, root);
                    go.name = "BioMushroom_" + i;
                    go.transform.position = g - Vector3.up * 0.04f;
                    go.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                    float s = 0.42f + (float)rng.NextDouble() * 0.42f;
                    go.transform.localScale = Vector3.one * s;
                    foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                        r.sharedMaterials = Enumerable.Repeat(bioMushroomMat, r.sharedMaterials.Length).ToArray();
                    GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
                }
            }
        }

        // ---------------------------------------------------------------- Procedural Soft Particle Textures & Materials

        private static Texture2D CreateSoftGlowTexture(string path)
        {
            const int N = 64;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
            for (int y = 0; y < N; y++)
            {
                for (int x = 0; x < N; x++)
                {
                    float dx = (x + 0.5f) / N * 2f - 1f;
                    float dy = (y + 0.5f) / N * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float core = Mathf.Pow(Mathf.Clamp01(1f - d * 1.45f), 2.2f);
                    float halo = Mathf.Pow(Mathf.Clamp01(1f - d), 3.0f) * 0.65f;
                    float a = Mathf.Clamp01(core + halo);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            return SaveAndImportSpriteTex(tex, path);
        }

        private static Texture2D CreatePetalTexture(string path)
        {
            const int N = 64;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
            for (int y = 0; y < N; y++)
            {
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N * 2f - 1f;
                    float v = (y + 0.5f) / N * 2f - 1f;
                    // Teardrop/blossom petal contour with subtle notch at tip (proper inverse-lerp alpha mask!)
                    float w = 0.56f * Mathf.Sqrt(Mathf.Clamp01(1f - v * v)) * (0.70f + 0.36f * (v * 0.5f + 0.5f));
                    float notch = v > 0.52f ? Mathf.Exp(-u * u * 18f) * 0.28f : 0f;
                    float dist = Mathf.Abs(u) / Mathf.Max(0.02f, w) + notch;
                    float edge = Mathf.InverseLerp(0.68f, 1.0f, dist);
                    float a = (v > -0.90f && v < 0.90f) ? (1f - edge * edge * (3f - 2f * edge)) : 0f;
                    float shade = Mathf.Lerp(0.86f, 1.0f, v * 0.5f + 0.5f);
                    tex.SetPixel(x, y, new Color(1f, shade, shade, a));
                }
            }
            return SaveAndImportSpriteTex(tex, path);
        }

        private static Texture2D CreateRainStreakTexture(string path)
        {
            const int W = 16, H = 64;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            for (int y = 0; y < H; y++)
            {
                float v = (y + 0.5f) / H; // 0 = bottom head, 1 = top tail
                float vFade = Mathf.Sin(v * Mathf.PI);
                for (int x = 0; x < W; x++)
                {
                    float u = Mathf.Abs((x + 0.5f) / W * 2f - 1f);
                    float hFade = Mathf.Pow(Mathf.Clamp01(1f - u), 2.0f);
                    float a = hFade * Mathf.Pow(vFade, 0.85f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            return SaveAndImportSpriteTex(tex, path);
        }

        private static Texture2D CreateMistPuffTexture(string path)
        {
            const int N = 64;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
            for (int y = 0; y < N; y++)
            {
                for (int x = 0; x < N; x++)
                {
                    float dx = (x + 0.5f) / N * 2f - 1f;
                    float dy = (y + 0.5f) / N * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float n = Mathf.PerlinNoise(x * 0.12f + 4.1f, y * 0.12f + 9.3f);
                    float a = Mathf.Pow(Mathf.Clamp01(1f - d), 2.4f) * Mathf.Lerp(0.65f, 1.0f, n);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            return SaveAndImportSpriteTex(tex, path);
        }

        private static Texture2D CreateWindRibbonTexture(string path)
        {
            const int W = 16, H = 64;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            for (int y = 0; y < H; y++)
            {
                float v = (y + 0.5f) / H;
                float env = Mathf.Sin(v * Mathf.PI);
                for (int x = 0; x < W; x++)
                {
                    float u = Mathf.Abs((x + 0.5f) / W * 2f - 1f);
                    float core = Mathf.Pow(Mathf.Clamp01(1f - u * 1.15f), 2.2f);
                    float a = core * Mathf.Pow(env, 1.15f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            return SaveAndImportSpriteTex(tex, path);
        }

        private static Texture2D SaveAndImportSpriteTex(Texture2D tex, string assetPath)
        {
            tex.Apply();
            File.WriteAllBytes(Path.GetFullPath(assetPath), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(assetPath) is TextureImporter ti)
            {
                ti.alphaIsTransparency = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.mipmapEnabled = true;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static Material MakeParticleMat(string name, Texture2D tex, bool additive, Color tint)
        {
            string p = S2MatDir + "/" + name + ".mat";
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); }
            else m.shader = sh;

            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", additive ? 2f : 0f);
            if (m.HasProperty("_ColorMode")) m.SetFloat("_ColorMode", 0f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (additive) m.EnableKeyword("_BLENDMODE_ADD"); else m.DisableKeyword("_BLENDMODE_ADD");
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material MakeGodRayMat(string name)
        {
            string p = S2MatDir + "/" + name + ".mat";
            Shader sh = Shader.Find("EmoReg/StylizedGodRayURP");
            if (sh == null) throw new Exception("Missing shader EmoReg/StylizedGodRayURP");
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); }
            else m.shader = sh;
            m.SetColor("_Color", new Color(1.0f, 0.94f, 0.74f, 0.17f));
            m.SetFloat("_FresnelPower", 2.5f);
            m.SetFloat("_TopFade", 0.22f);
            m.SetFloat("_BottomFade", 0.28f);
            m.SetFloat("_AlphaScale", 0.7f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void LogState(string tag, Light sun, Material godRayMat)
        {
            string skyName = RenderSettings.skybox != null ? RenderSettings.skybox.name : "null";
            float gr = godRayMat != null ? godRayMat.GetFloat("_AlphaScale") : -1f;
            Debug.Log($"[S2] {tag} state: sky={skyName}, sunInt={sun.intensity:F2}, fogDens={RenderSettings.fogDensity:F4}, godRay={gr:F2}");
        }

        private static Material MakeBioMushroomMat(string name)
        {
            string p = S2MatDir + "/" + name + ".mat";
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); }
            else m.shader = sh;
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Store + "/Quaternius_StylizedNature/Textures/Mushrooms.png");
            if (tex != null) m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", new Color(0.76f, 0.96f, 0.98f));
            m.SetColor("_EmissionColor", new Color(0.28f, 0.88f, 0.92f) * 1.65f);
            m.EnableKeyword("_EMISSION");
            m.SetFloat("_Smoothness", 0.25f);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---------------------------------------------------------------- Helpers

        private static Vector3 OnGround(Terrain t, Vector2 xz)
        {
            float y = t.SampleHeight(new Vector3(xz.x, 0f, xz.y)) + t.transform.position.y;
            return new Vector3(xz.x, y, xz.y);
        }

        private static Light FindDirectionalLight()
        {
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) return l;
            return null;
        }

        private static void DestroyExistingByName(string name)
        {
            GameObject existing = GameObject.Find(name);
            if (existing != null) Object.DestroyImmediate(existing);
        }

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
            Debug.Log("[S2] Shot " + file);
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
