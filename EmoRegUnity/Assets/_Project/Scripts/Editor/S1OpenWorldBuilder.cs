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
    /// S1 Open World Builder (r2 Polished): 400m x 400m continuous 5-region stylized open world (Sylva Realm).
    /// Regions:
    ///   - Center (200, 200): Central Meadow & Great Tree (Control_FreeRoam)
    ///   - South  (196, 108): Dawn Valley flower slope & glide ridge (Happy_Maintain)
    ///   - West   ( 96, 200): Dusk Lake basin, stylized fBM water, islets & wooden breathing pier (Happy_CalmDown)
    ///   - North  (198, 304): Rain Forest deep pine/deciduous valley & mossy stone shrine clearing (Sad_ToCalm)
    ///   - East   (304, 204): Firefly Gorge cliff canyon, glowing fireflies, echo pillar trail & sunrise overlook (Sad_ToPositive)
    /// Does NOT alter the 5 legacy research scenes. Saves to Assets/_Project/Scenes/OpenWorld/05_OpenWorld_SylvaRealm.unity
    /// and writes 8 1920x1080 review screenshots to E:\Uni-Emo-Reg_Sys\docs\visual\screenshots\S1\.
    /// </summary>
    public static class S1OpenWorldBuilder
    {
        private const string WorldSceneDir = "Assets/_Project/Scenes/OpenWorld";
        private const string ScenePath = WorldSceneDir + "/05_OpenWorld_SylvaRealm.unity";
        private const string GenDir = "Assets/_Project/Art/Generated/S1_World";
        private const string MatDir = GenDir + "/Materials";
        private const string PrefabDir = GenDir + "/Prefabs";
        private const string LayerDir = GenDir + "/TerrainLayers";
        private const string Store = "Assets/StoreImported";
        private const string QRoot = Store + "/Quaternius_StylizedNature";
        private const string QFbx = QRoot + "/FBX (Unity)";
        private const string QTex = QRoot + "/Textures";
        private const string TF = Store + "/TriForge Assets/Fantasy Worlds - DEMO Content";
        private const string ShotDirDefault = @"E:\Uni-Emo-Reg_Sys\docs\visual\screenshots\S1";

        private const float Size = 400f;
        private const float MaxH = 105f;
        private const float WaterLevel = 12.6f;

        // 5-Region Core Coordinates (XZ)
        private static readonly Vector2 CenterPos = new Vector2(200f, 200f);
        private static readonly Vector2 GreatTreePos = new Vector2(200f, 208f);
        private static readonly Vector2 DawnValleyCenter = new Vector2(196f, 108f);
        private static readonly Vector2 DawnGlideRidge = new Vector2(196f, 70f);
        private static readonly Vector2 DuskLakeCenter = new Vector2(96f, 200f);
        private static readonly Vector2 DuskPierStart = new Vector2(138f, 200f);
        private static readonly Vector2 DuskPierEnd = new Vector2(116f, 200f);
        private static readonly Vector2 RainForestCenter = new Vector2(198f, 304f);
        private static readonly Vector2 RainShrinePos = new Vector2(198f, 318f);
        private static readonly Vector2 FireflyGorgeCenter = new Vector2(304f, 204f);
        private static readonly Vector2 FireflyOverlook = new Vector2(344f, 204f);

        private sealed class MatPack
        {
            public Material Grass;
            public Material LeavesNormal;
            public Material LeavesBush;
            public Material LeavesPine;
            public Material LeavesGolden;
            public Material LeavesPlant;
            public Material Flowers;
            public Material BarkNormal;
            public Material BarkTwisted;
            public Material Rocks;
            public Material CliffRocks;
            public Material PathRocks;
            public Material Mushrooms;
            public Material Water;
            public Material PierWood;
            public Material WarmGlow;
            public Material FireflyGold;
            public Material FireflyCyan;
        }

        [MenuItem("EmoReg/Sandbox/S1 构建五区开放世界并截图")]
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
                Debug.LogError("[S1] FAILED: " + ex);
                EditorApplication.Exit(1);
            }
        }

        private static void BuildAndCapture(string shotDir)
        {
            EnsureFolder(WorldSceneDir);
            EnsureFolder(GenDir);
            EnsureFolder(MatDir);
            EnsureFolder(PrefabDir);
            EnsureFolder(LayerDir);

            FixNormalMapImporters();
            UpgradeLegacyMaterialsInFolder(Store + "/RPG Tiny Hero Duo/Material");
            UpgradeLegacyMaterialsInFolder(Store + "/Supercyan Character Pack Free Sample/Materials/High Quality");
            MatPack mats = BuildMaterials();
            AssetDatabase.SaveAssets();

            var rng = new System.Random(20261227);
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            TunePipeline();

            Terrain terrain = BuildTerrain();
            TerrainData td = terrain.terrainData;

            Light sun = ApplyDayMood(null, mats);
            BuildPostFx();

            // Build stylized URP prefabs from Quaternius MegaKit
            var qCommon = BuildQuaterniusSet(mats, new[] { "CommonTree_1", "CommonTree_2", "CommonTree_3", "CommonTree_4", "CommonTree_5" });
            var qPines = BuildQuaterniusSet(mats, new[] { "Pine_1", "Pine_2", "Pine_3", "Pine_4", "Pine_5" });
            var qTwisted = BuildQuaterniusSet(mats, new[] { "TwistedTree_1", "TwistedTree_2", "TwistedTree_3", "TwistedTree_4", "TwistedTree_5" });
            var qBushes = BuildQuaterniusSet(mats, new[] { "Bush_Common", "Bush_Common_Flowers" });
            var qRocks = BuildQuaterniusSet(mats, new[] { "Rock_Medium_1", "Rock_Medium_2", "Rock_Medium_3" });
            var qCliffRocks = BuildCliffRockSet(mats);
            var qPathStones = BuildQuaterniusSet(mats, new[] { "RockPath_Round_Wide", "RockPath_Round_Thin", "RockPath_Round_Small_1", "RockPath_Round_Small_2" });
            var qMushrooms = BuildQuaterniusSet(mats, new[] { "Mushroom_Common", "Mushroom_Laetiporus" });

            BuildDuskLakeWaterAndPier(terrain, mats);
            BuildRegionAnchorsAndLandmarks(terrain, mats, qCommon, qTwisted, qBushes, qRocks, rng);
            BuildFireflyGorgeAmbient(terrain, mats, rng);
            ScatterRegionForests(terrain, rng, qCommon, qPines, qTwisted, qBushes, qMushrooms);
            ScatterCliffsRocksAndPathStones(terrain, rng, qRocks, qCliffRocks, qPathStones);
            PaintMeadowGrassAndFlowers(td, rng, mats);
            terrain.Flush();
            GameObject hero = PlaceHeroOnCentralRoad(terrain);

            var camGo = new GameObject("Main Camera");
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 2600f;
            cam.fieldOfView = 52f;
            cam.allowHDR = true;
            camGo.tag = "MainCamera";
            var acd = camGo.AddComponent<UniversalAdditionalCameraData>();
            acd.renderPostProcessing = true;
            acd.requiresDepthTexture = true;
            acd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            acd.antialiasingQuality = AntialiasingQuality.High;

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();

            Directory.CreateDirectory(shotDir);
            bool prevAsync = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            try
            {
                Vector3 greatTree = OnGround(terrain, GreatTreePos);
                Vector3 heroPos = hero.transform.position;

                // 1. Elevated 5-region overview map (lighter aerial fog for crisp color readability)
                RenderSettings.fogDensity = 0.00075f;
                Shoot(cam, new Vector3(200f, 188f, -35f), new Vector3(200f, 16f, 205f), 55f, Path.Combine(shotDir, "S1_01_overview_map.png"));
                RenderSettings.fogDensity = 0.0021f;

                // 2. Central Meadow wide vista (SE hill looking NW across Central Meadow, Great Tree, Lake edge & Rain Forest)
                Vector3 centralCam = OnGround(terrain, new Vector2(236f, 152f)) + Vector3.up * 8.5f;
                Shoot(cam, centralCam, greatTree + Vector3.up * 7f, 52f, Path.Combine(shotDir, "S1_02_central_meadow.png"));

                // 3. South Dawn Valley glide ridge vista (flower slope overlooking the whole valley & Great Tree)
                Vector3 dawnCam = OnGround(terrain, new Vector2(196f, 74f)) + Vector3.up * 4.5f;
                Shoot(cam, dawnCam, greatTree + Vector3.up * 5f, 54f, Path.Combine(shotDir, "S1_03_south_dawn_valley.png"));

                // 4. West Dusk Lake (daytime clear view of wooden pier, stylized fBM water & lake islets)
                Vector3 lakeCam = OnGround(terrain, new Vector2(150f, 184f)) + Vector3.up * 5.4f;
                Vector3 lakeTarget = new Vector3(92f, WaterLevel + 2.2f, 202f);
                Shoot(cam, lakeCam, lakeTarget, 52f, Path.Combine(shotDir, "S1_04_west_dusk_lake_day.png"));

                // 5. West Dusk Lake (Sunset / CalmDown mood with vibrant dusk sky & golden reflection)
                ApplyDuskSunsetMood(sun, mats);
                Shoot(cam, lakeCam, lakeTarget, 52f, Path.Combine(shotDir, "S1_05_west_dusk_lake_sunset.png"));

                // 6. North Rain Forest (misty calm mood: camera placed cleanly ON the winding stone path looking toward shrine)
                ApplyRainMistMood(sun, mats);
                Vector2 rainCamXZ = new Vector2(NorthRoadCenterX(272f), 272f);
                Vector3 rainCam = OnGround(terrain, rainCamXZ) + Vector3.up * 2.5f;
                Vector3 rainTarget = OnGround(terrain, RainShrinePos) + Vector3.up * 2.2f;
                Shoot(cam, rainCam, rainTarget, 54f, Path.Combine(shotDir, "S1_06_north_rain_forest.png"));

                // 7. East Firefly Gorge (clear elevated canyon vista with glowing fireflies, echo lantern trail & sunrise overlook)
                ApplyFireflyNightMood(sun, mats);
                Vector2 gorgeCamXZ = new Vector2(252f, EastRoadCenterZ(252f) + 1.2f);
                Vector3 gorgeCam = OnGround(terrain, gorgeCamXZ) + Vector3.up * 5.8f;
                Vector3 gorgeTarget = OnGround(terrain, FireflyOverlook) + Vector3.up * 3.8f;
                Shoot(cam, gorgeCam, gorgeTarget, 54f, Path.Combine(shotDir, "S1_07_east_firefly_gorge.png"));

                // 8. Third-person hero walking on the central meadow stone road (sunny day)
                ApplyDayMood(sun, mats);
                Vector3 behindHero = heroPos - hero.transform.forward * 4.6f + Vector3.up * 2.1f + hero.transform.right * 0.7f;
                Shoot(cam, behindHero, heroPos + hero.transform.forward * 28f + Vector3.up * 3.8f, 54f, Path.Combine(shotDir, "S1_08_hero_meadow_road.png"));
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = prevAsync;
            }

            // Leave scene saved in clean sunlit daytime state
            ApplyDayMood(sun, mats);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("[S1] Built " + ScenePath + " and captured 8 screenshots to " + shotDir);
        }

        // ---------------------------------------------------------------- Heightfield & Road Math

        private static float Perlin(float x, float y) => Mathf.PerlinNoise(x, y);

        private static float Fbm(float x, float y, int oct)
        {
            float a = 0.5f, f = 1f, s = 0f, n = 0f;
            for (int i = 0; i < oct; i++)
            {
                s += a * Perlin(x * f + 17.3f * i, y * f + 11.7f * i);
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

            // Central ring around Great Tree
            float ringDist = Mathf.Abs(Vector2.Distance(new Vector2(wx, wz), GreatTreePos) - 14.5f);
            minD = Mathf.Min(minD, ringDist);

            // South branch: Dawn Valley (z: 74..198)
            if (wz >= 72f && wz <= 198f)
                minD = Mathf.Min(minD, Mathf.Abs(wx - SouthRoadCenterX(wz)));
            // West branch: Dusk Lake pier approach (x: 134..190)
            if (wx >= 134f && wx <= 190f)
                minD = Mathf.Min(minD, Mathf.Abs(wz - WestRoadCenterZ(wx)));
            // North branch: Rain Forest trail (z: 218..320)
            if (wz >= 218f && wz <= 320f)
                minD = Mathf.Min(minD, Mathf.Abs(wx - NorthRoadCenterX(wz)));
            // East branch: Firefly Gorge canyon path (x: 210..344)
            if (wx >= 210f && wx <= 346f)
                minD = Mathf.Min(minD, Mathf.Abs(wz - EastRoadCenterZ(wx)));

            return minD;
        }

        private static float HeightMeters(float wx, float wz)
        {
            float u = wx / Size, v = wz / Size;
            float dx = (wx - 200f) / 200f, dz = (wz - 200f) / 200f;
            float radial = Mathf.Sqrt(dx * dx + dz * dz);

            // 1. Base rolling green plain (15.2m .. 21m)
            float h = 15.2f + 5.6f * Fbm(u * 3.0f, v * 3.0f, 4);

            // 2. Central Great Tree gentle knoll & SE viewing knoll
            h += 3.6f * Gaussian(wx, wz, GreatTreePos, 24f, 24f);
            h += 4.2f * Gaussian(wx, wz, new Vector2(236f, 152f), 20f, 20f);

            // 3. SOUTH — Dawn Valley: gentle bowl leading up to sunlit glide ridge at south
            h -= 2.0f * Gaussian(wx, wz, DawnValleyCenter, 36f, 28f);
            h += 15.8f * Gaussian(wx, wz, DawnGlideRidge, 46f, 22f);

            // 4. WEST — Dusk Lake: natural oval basin below WaterLevel (12.6m) + two charming islets
            float lakeBasin = Gaussian(wx, wz, DuskLakeCenter, 36f, 46f);
            h -= 11.4f * lakeBasin;
            h += 6.2f * Gaussian(wx, wz, new Vector2(76f, 218f), 8.5f, 8.5f);
            h += 5.2f * Gaussian(wx, wz, new Vector2(82f, 178f), 6.2f, 6.2f);

            // 5. NORTH — Rain Forest: sheltered elevated woodland valley & flat shrine clearing
            h += 5.2f * Gaussian(wx, wz, RainForestCenter, 54f, 34f);
            h -= 1.6f * Gaussian(wx, wz, RainShrinePos, 15f, 15f);

            // 6. EAST — Firefly Gorge: clean wide canyon corridor flanked by twin high canyon walls + sunrise overlook terrace
            float gorgeFloor = Gaussian(wx, wz, new Vector2(298f, 204f), 36f, 16f);
            h -= 3.8f * gorgeFloor;
            h += 25.0f * Gaussian(wx, wz, new Vector2(304f, 248f), 40f, 18f);
            h += 23.0f * Gaussian(wx, wz, new Vector2(304f, 158f), 40f, 18f);
            h += 14.5f * Gaussian(wx, wz, FireflyOverlook, 20f, 18f);

            // 7. Outer 360-degree sculpted alpine horizon ring (graceful Mondstadt/Hyrule ridges, not sheer walls)
            float ring = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.68f, 1.05f, radial));
            float ridgeNoise = 1f - Mathf.Abs(Fbm(u * 5.2f + 2.3f, v * 5.2f + 7.1f, 4) * 2f - 1f);
            float peakDetail = Fbm(u * 10f + 4.1f, v * 10f + 1.9f, 3);
            float mountain = ring * (28f + 36f * ridgeNoise + 7f * peakDetail);
            // Open a wide scenic valley saddle behind West Dusk Lake so sunset sky & clouds dominate the horizon!
            float westSaddle = Gaussian(wx, wz, new Vector2(18f, 200f), 58f, 76f);
            mountain *= (1f - 0.80f * westSaddle);
            h += mountain;

            // Gentle road groove so walking paths feel natural & walkable
            float roadD = DistToRoadNetwork(wx, wz);
            if (roadD < 5f && h > WaterLevel + 0.8f)
                h -= 0.32f * Mathf.Clamp01(1f - roadD / 5f);

            return Mathf.Clamp(h, 2f, MaxH - 1f);
        }

        private static Terrain BuildTerrain()
        {
            string tdPath = GenDir + "/S1_WorldTerrainData.asset";
            AssetDatabase.DeleteAsset(tdPath);

            // Create and register TerrainData asset FIRST so Unity 6 properly creates & persists SplatAlpha sub-assets!
            var td = new TerrainData();
            AssetDatabase.CreateAsset(td, tdPath);

            td.heightmapResolution = 513;
            td.size = new Vector3(Size, MaxH, Size);

            int hr = td.heightmapResolution;
            var heights = new float[hr, hr];
            for (int y = 0; y < hr; y++)
                for (int x = 0; x < hr; x++)
                    heights[y, x] = HeightMeters(x / (float)(hr - 1) * Size, y / (float)(hr - 1) * Size) / MaxH;
            td.SetHeights(0, 0, heights);

            string L = TF + "/Textures/Terrain/";
            var srcGrass = AssetDatabase.LoadAssetAtPath<TerrainLayer>(L + "TL_fwOF_Grass_01 1.terrainlayer");
            var srcMoss = AssetDatabase.LoadAssetAtPath<TerrainLayer>(L + "TL_fwOF_TerrainMoss_01.terrainlayer");
            var srcSoil = AssetDatabase.LoadAssetAtPath<TerrainLayer>(L + "TL_fwOF_Soil_01.terrainlayer");
            var srcRock = AssetDatabase.LoadAssetAtPath<TerrainLayer>(L + "TL_fwOF_RockSurf_02.terrainlayer");

            // 4 rich painterly TerrainLayers:
            //   0: Hyrule Sunlit Meadow Grass (deeper emerald matching 3D grass roots)
            //   1: Rain Forest & Alpine Pine-Slope Moss (lush deep green foothills)
            //   2: Warm Golden-Ochre Sandy Footpath & Lakeshore
            //   3: Warm Earthy-Slate Cliff Granite (natural stylized mountain rock, NO zebra stripes!)
            var layers = new[]
            {
                MakeStylizedTerrainLayer("S1_TL_MeadowGrass", srcGrass, new Color(0.35f, 0.59f, 0.25f), 16f, 0.22f, false),
                MakeStylizedTerrainLayer("S1_TL_ForestMoss",  srcMoss,  new Color(0.24f, 0.45f, 0.28f), 20f, 0.28f, false),
                MakeStylizedTerrainLayer("S1_TL_WarmSandPath",srcSoil,  new Color(0.76f, 0.64f, 0.44f), 9f,  0.22f, false),
                MakeStylizedTerrainLayer("S1_TL_Limestone",   srcRock,  new Color(0.42f, 0.44f, 0.43f), 24f, 0.36f, false),
            };
            AssetDatabase.SaveAssets();

            td.terrainLayers = layers;
            td.alphamapResolution = 512;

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
                    float breakNoise = (Fbm(nx * 12f + 3.1f, nz * 12f + 5.7f, 3) - 0.5f) * 9f;

                    // Natural Mondstadt/Hyrule cliffs: rock ONLY on genuinely steep faces (>28 deg) & very high peaks (>56m),
                    // leaving alpine foothills lush emerald-pine green instead of a sharp snowy ring!
                    float cliffSlope = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(28f, 41f, slope + breakNoise));
                    float cliffHigh = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(52f, 74f, hgt + breakNoise * 1.2f)) * 0.55f;
                    float cliff = Mathf.Clamp01(Mathf.Max(cliffSlope, cliffHigh));

                    // Warm sandy lakeshore & clear unmistakable radial sandy footpath
                    float shore = 0f;
                    if (Vector2.Distance(new Vector2(wx, wz), DuskLakeCenter) < 62f)
                    {
                        shore = Mathf.Clamp01(1f - Mathf.Abs(hgt - WaterLevel) / 2.6f);
                        if (hgt < WaterLevel) shore = 0.96f;
                    }
                    float roadNoise = (Perlin(wx * 0.24f, wz * 0.24f) - 0.5f) * 1.1f;
                    float roadD = DistToRoadNetwork(wx, wz) + roadNoise;
                    float road = (hgt > WaterLevel + 0.4f) ? Mathf.Clamp01(1f - (roadD - 1.55f) / 1.45f) : 0f;
                    float shrinePad = Gaussian(wx, wz, RainShrinePos, 6.5f, 6.5f) * 0.72f;
                    float sandPath = Mathf.Clamp01(Mathf.Max(Mathf.Max(shore, road), shrinePad));

                    // Deeper cool forest moss in North Rain Forest + lush darker green on higher mountain foothills
                    float forestMask = Gaussian(wx, wz, RainForestCenter, 68f, 48f);
                    float alpineGreen = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(24f, 46f, hgt)) * 0.78f;
                    float moss = Mathf.Clamp01(Mathf.Max(forestMask * 0.92f, alpineGreen) + Fbm(nx * 10f, nz * 10f, 3) * 0.45f - 0.24f);

                    cliff *= (1f - road * 0.85f);
                    sandPath *= (1f - cliff * 0.85f);
                    moss *= (1f - cliff) * (1f - sandPath);
                    float grass = Mathf.Clamp01(1f - cliff - sandPath - moss * 0.82f);

                    float sum = grass + moss + sandPath + cliff + 1e-5f;
                    alpha[y, x, 0] = grass / sum;
                    alpha[y, x, 1] = moss / sum;
                    alpha[y, x, 2] = sandPath / sum;
                    alpha[y, x, 3] = cliff / sum;
                }
            }

            td.SetAlphamaps(0, 0, alpha);
            td.SetBaseMapDirty();
            EditorUtility.SetDirty(td);
            AssetDatabase.SaveAssets();

            // Runtime diagnostic log proving multi-layer splatmap is active!
            float[,,] roadCheck = td.GetAlphamaps(Mathf.RoundToInt(SouthRoadCenterX(150f) / Size * (ar - 1)), Mathf.RoundToInt(150f / Size * (ar - 1)), 1, 1);
            float[,,] mtnCheck = td.GetAlphamaps(Mathf.RoundToInt(200f / Size * (ar - 1)), Mathf.RoundToInt(380f / Size * (ar - 1)), 1, 1);
            Debug.Log($"[S1] Splatmap verify: layers={td.alphamapLayers}, road=({roadCheck[0,0,0]:F2},{roadCheck[0,0,1]:F2},{roadCheck[0,0,2]:F2},{roadCheck[0,0,3]:F2}), mtn=({mtnCheck[0,0,0]:F2},{mtnCheck[0,0,1]:F2},{mtnCheck[0,0,2]:F2},{mtnCheck[0,0,3]:F2})");

            GameObject tgo = Terrain.CreateTerrainGameObject(td);
            tgo.name = "World_Terrain";
            var t = tgo.GetComponent<Terrain>();
            t.drawInstanced = true;
            t.heightmapPixelError = 3.2f;
            t.basemapDistance = 900f;
            t.detailObjectDistance = 170f;
            t.detailObjectDensity = 1f;
            t.treeDistance = 2000f;
            t.Flush();
            return t;
        }

        private static TerrainLayer MakeStylizedTerrainLayer(string name, TerrainLayer src, Color baseCol, float tileSize, float normalScale, bool rockStrata)
        {
            string p = LayerDir + "/" + name + ".terrainlayer";
            AssetDatabase.DeleteAsset(p);
            string texPath = LayerDir + "/" + name + "_Albedo.png";
            const int res = 256;
            var tex = new Texture2D(res, res, TextureFormat.RGB24, true);
            for (int y = 0; y < res; y++)
            {
                for (int x = 0; x < res; x++)
                {
                    float u = x / (float)res, v = y / (float)res;
                    float n1 = Mathf.Sin(u * Mathf.PI * 2f) * Mathf.Cos(v * Mathf.PI * 2f) * 0.035f;
                    float n2 = (Perlin(u * 7f + name.Length * 1.7f, v * 7f) - 0.5f) * 0.12f;
                    float n3 = (Perlin(u * 22f, v * 22f) - 0.5f) * 0.06f;
                    float strata = rockStrata ? Mathf.Sin((v * 8f + Perlin(u * 4f, v * 4f) * 1.4f) * Mathf.PI * 2f) * 0.065f : 0f;
                    float delta = n1 + n2 + n3 + strata;
                    tex.SetPixel(x, y, new Color(
                        Mathf.Clamp01(baseCol.r + delta * 0.95f),
                        Mathf.Clamp01(baseCol.g + delta * 1.00f),
                        Mathf.Clamp01(baseCol.b + delta * 0.90f)));
                }
            }
            tex.Apply();
            File.WriteAllBytes(Path.GetFullPath(texPath), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);

            var tl = new TerrainLayer
            {
                diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath),
                normalMapTexture = src != null ? src.normalMapTexture : null,
                normalScale = normalScale,
                smoothness = 0.05f,
                metallic = 0f,
                tileSize = new Vector2(tileSize, tileSize),
            };
            AssetDatabase.CreateAsset(tl, p);
            return tl;
        }

        private static Vector3 OnGround(Terrain t, Vector2 xz)
        {
            float y = t.SampleHeight(new Vector3(xz.x, 0f, xz.y)) + t.transform.position.y;
            return new Vector3(xz.x, y, xz.y);
        }

        // ---------------------------------------------------------------- Water, Wooden Pier & Region Anchors

        private static void BuildDuskLakeWaterAndPier(Terrain t, MatPack mats)
        {
            var waterGo = new GameObject("World_Water_DuskLake");
            waterGo.transform.position = new Vector3(DuskLakeCenter.x, WaterLevel, DuskLakeCenter.y);
            var mf = waterGo.AddComponent<MeshFilter>();
            var mr = waterGo.AddComponent<MeshRenderer>();
            mf.sharedMesh = BuildSubdividedPlaneMesh(122f, 140f, 56, 56);
            mr.sharedMaterial = mats.Water;
            mr.shadowCastingMode = ShadowCastingMode.Off;

            var pierRoot = new GameObject("World_DuskLake_Pier").transform;
            float deckY = WaterLevel + 0.65f;
            Vector3 start = new Vector3(DuskPierStart.x, deckY, DuskPierStart.y);
            Vector3 end = new Vector3(DuskPierEnd.x, deckY, DuskPierEnd.y);
            float length = Vector3.Distance(start, end);

            int planks = 26;
            for (int i = 0; i <= planks; i++)
            {
                float frac = i / (float)planks;
                Vector3 pos = Vector3.Lerp(start, end, frac);
                var plank = GameObject.CreatePrimitive(PrimitiveType.Cube);
                plank.name = "PierPlank_" + i;
                plank.transform.SetParent(pierRoot, false);
                plank.transform.position = pos;
                plank.transform.localScale = new Vector3(0.72f, 0.14f, 3.3f);
                plank.GetComponent<Renderer>().sharedMaterial = mats.PierWood;
            }
            for (int s = -1; s <= 1; s += 2)
            {
                var beam = GameObject.CreatePrimitive(PrimitiveType.Cube);
                beam.name = s < 0 ? "Beam_S" : "Beam_N";
                beam.transform.SetParent(pierRoot, false);
                beam.transform.position = (start + end) * 0.5f + new Vector3(0f, -0.14f, s * 1.45f);
                beam.transform.localScale = new Vector3(length + 1f, 0.22f, 0.22f);
                beam.GetComponent<Renderer>().sharedMaterial = mats.PierWood;

                for (int p = 0; p <= 4; p++)
                {
                    Vector3 postPos = Vector3.Lerp(start, end, p / 4f) + new Vector3(0f, 0f, s * 1.55f);
                    float groundY = t.SampleHeight(postPos);
                    float postH = (deckY + 0.95f) - (groundY - 0.8f);
                    var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    post.name = $"PierPost_{s}_{p}";
                    post.transform.SetParent(pierRoot, false);
                    post.transform.position = new Vector3(postPos.x, groundY - 0.8f + postH * 0.5f, postPos.z);
                    post.transform.localScale = new Vector3(0.24f, postH * 0.5f, 0.24f);
                    post.GetComponent<Renderer>().sharedMaterial = mats.PierWood;
                }
            }

            var deck = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            deck.name = "BreathMeditationDeck";
            deck.transform.SetParent(pierRoot, false);
            deck.transform.position = end + new Vector3(-2.6f, -0.04f, 0f);
            deck.transform.localScale = new Vector3(6.2f, 0.14f, 6.2f);
            deck.GetComponent<Renderer>().sharedMaterial = mats.PierWood;

            // Warm breathing lantern at deck end + welcoming lantern at pier shore entrance
            CreateLanternMarker("DuskBreathLantern", end + new Vector3(-4.4f, 0.08f, 0f), mats.PierWood, mats.WarmGlow, pierRoot, 4.2f, 16f);
            CreateLanternMarker("DuskShoreLantern", OnGround(t, DuskPierStart + new Vector2(1.2f, -2.5f)), mats.PierWood, mats.WarmGlow, pierRoot, 3.0f, 12f);
        }

        private static Mesh BuildSubdividedPlaneMesh(float width, float length, int segX, int segZ)
        {
            var mesh = new Mesh { name = "LakeWaterMesh" };
            int vx = segX + 1, vz = segZ + 1;
            var verts = new Vector3[vx * vz];
            var uvs = new Vector2[vx * vz];
            var norms = new Vector3[vx * vz];
            for (int z = 0; z < vz; z++)
            {
                for (int x = 0; x < vx; x++)
                {
                    int idx = z * vx + x;
                    float u = x / (float)segX, v = z / (float)segZ;
                    verts[idx] = new Vector3((u - 0.5f) * width, 0f, (v - 0.5f) * length);
                    uvs[idx] = new Vector2(u, v);
                    norms[idx] = Vector3.up;
                }
            }
            var tris = new int[segX * segZ * 6];
            int ti = 0;
            for (int z = 0; z < segZ; z++)
            {
                for (int x = 0; x < segX; x++)
                {
                    int a = z * vx + x;
                    int b = a + 1;
                    int c = a + vx;
                    int d = c + 1;
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                }
            }
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.normals = norms;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            string meshPath = GenDir + "/DuskLakeWaterMesh.asset";
            AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.CreateAsset(mesh, meshPath);
            return mesh;
        }

        private static void CreateLanternMarker(string name, Vector3 groundPos, Material woodMat, Material glowMat, Transform parent, float intensity = 4.2f, float range = 18f)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.position = groundPos;

            var basePed = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            basePed.transform.SetParent(root, false);
            basePed.transform.localPosition = new Vector3(0f, 0.2f, 0f);
            basePed.transform.localScale = new Vector3(0.55f, 0.2f, 0.55f);
            basePed.GetComponent<Renderer>().sharedMaterial = woodMat;

            var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.transform.SetParent(root, false);
            pole.transform.localPosition = new Vector3(0f, 1.35f, 0f);
            pole.transform.localScale = new Vector3(0.18f, 1.25f, 0.18f);
            pole.GetComponent<Renderer>().sharedMaterial = woodMat;

            var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            orb.transform.SetParent(root, false);
            orb.transform.localPosition = new Vector3(0f, 2.75f, 0f);
            orb.transform.localScale = Vector3.one * 0.56f;
            orb.GetComponent<Renderer>().sharedMaterial = glowMat;

            var pt = new GameObject("LanternLight");
            pt.transform.SetParent(root, false);
            pt.transform.localPosition = new Vector3(0f, 2.85f, 0f);
            var l = pt.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1.0f, 0.80f, 0.44f);
            l.range = range;
            l.intensity = intensity;
        }

        private static void BuildRegionAnchorsAndLandmarks(Terrain t, MatPack mats,
            List<GameObject> qCommon, List<GameObject> qTwisted, List<GameObject> qBushes, List<GameObject> qRocks, System.Random rng)
        {
            var anchorRoot = new GameObject("RegionAnchors").transform;
            CreateAnchor("Anchor_CentralMeadow_Control", OnGround(t, CenterPos), anchorRoot);
            CreateAnchor("Anchor_South_DawnValley", OnGround(t, DawnValleyCenter), anchorRoot);
            CreateAnchor("GlidePoint_DawnValley", OnGround(t, DawnGlideRidge), anchorRoot);
            CreateAnchor("Anchor_West_DuskLake", OnGround(t, DuskPierStart), anchorRoot);
            CreateAnchor("BreathPier_DuskLake", new Vector3(DuskPierEnd.x - 2.6f, WaterLevel + 0.7f, DuskPierEnd.y), anchorRoot);
            CreateAnchor("Anchor_North_RainForest", OnGround(t, RainForestCenter), anchorRoot);
            CreateAnchor("ShrineClearing_RainForest", OnGround(t, RainShrinePos), anchorRoot);
            CreateAnchor("Anchor_East_FireflyGorge", OnGround(t, FireflyGorgeCenter), anchorRoot);
            CreateAnchor("SunriseOverlook_FireflyGorge", OnGround(t, FireflyOverlook), anchorRoot);

            var lmRoot = new GameObject("World_Landmarks").transform;

            // 1. Central Windrise-style Great Tree (24m lush oak + emerald/flower bushes + grounded mossy boulders)
            GameObject mainTree = qCommon.Count >= 3 ? qCommon[2] : qCommon[0];
            var treeGo = SpawnGrounded(mainTree, t, GreatTreePos, 24f, 32f, 0.45f, lmRoot);
            if (treeGo != null) treeGo.name = "Landmark_GreatTree";

            for (int i = 0; i < 12; i++)
            {
                float a = i / 12f * Mathf.PI * 2f;
                float r = 7.0f + (float)rng.NextDouble() * 3.0f;
                Vector2 p = GreatTreePos + new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
                if (qBushes.Count > 0)
                    SpawnGrounded(qBushes[i % qBushes.Count], t, p, 1.4f + (float)rng.NextDouble() * 0.8f, (float)rng.NextDouble() * 360f, 0.15f, lmRoot);
                if (i % 2 == 0 && qRocks.Count > 0)
                    SpawnGrounded(qRocks[i % qRocks.Count], t, p + new Vector2(1.4f, 0.8f), 1.1f + (float)rng.NextDouble() * 0.7f, (float)rng.NextDouble() * 360f, 0.35f, lmRoot);
            }

            // 2. South Dawn Valley: sunlit memory lantern + welcoming trail lantern further down the valley slope
            CreateLanternMarker("DawnValley_MemoryLantern", OnGround(t, DawnValleyCenter + new Vector2(6f, 0f)), mats.PierWood, mats.WarmGlow, lmRoot, 3.8f, 16f);
            CreateLanternMarker("DawnGlideRidge_Lantern", OnGround(t, new Vector2(SouthRoadCenterX(96f) + 3.8f, 96f)), mats.PierWood, mats.WarmGlow, lmRoot, 3.5f, 15f);

            // 3. North Rain Forest: peaceful mossy stone circle shrine clearing + warm guiding sanctuary lantern
            CreateLanternMarker("RainForest_ShrineLantern", OnGround(t, RainShrinePos), mats.Rocks, mats.WarmGlow, lmRoot, 5.5f, 20f);
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f + 0.3f;
                Vector2 sp = RainShrinePos + new Vector2(Mathf.Cos(a) * 6.5f, Mathf.Sin(a) * 6.5f);
                if (qRocks.Count > 0)
                    SpawnGrounded(qRocks[i % qRocks.Count], t, sp, 1.8f + (float)rng.NextDouble() * 1.1f, a * Mathf.Rad2Deg, 0.45f, lmRoot);
            }

            // 4. East Firefly Gorge: 4 ascending echo-pillar lantern stations + golden guardian tree at Sunrise Overlook
            float[] stationXs = { 280f, 300f, 320f, 338f };
            for (int i = 0; i < stationXs.Length; i++)
            {
                float sx = stationXs[i];
                float sz = EastRoadCenterZ(sx) + (i % 2 == 0 ? 3.2f : -3.2f);
                CreateLanternMarker($"FireflyGorge_EchoPillar_{i + 1}", OnGround(t, new Vector2(sx, sz)), mats.Rocks, mats.WarmGlow, lmRoot, 8.0f, 24f);
            }
            if (qTwisted.Count > 0)
                SpawnGrounded(qTwisted[2 % qTwisted.Count], t, FireflyOverlook + new Vector2(5f, 5f), 14.5f, 120f, 0.35f, lmRoot);
            CreateLanternMarker("FireflyGorge_OverlookBeacon", OnGround(t, FireflyOverlook + new Vector2(0f, -2f)), mats.Rocks, mats.WarmGlow, lmRoot, 11.5f, 32f);
        }

        private static void BuildFireflyGorgeAmbient(Terrain t, MatPack mats, System.Random rng)
        {
            var ffRoot = new GameObject("World_FireflyGorge_Fireflies").transform;
            // 95 delicate glowing firefly motes (HDR Unlit bloom cores!) dancing above the Firefly Gorge canyon meadow
            for (int i = 0; i < 95; i++)
            {
                float x = 264f + (float)rng.NextDouble() * 82f;
                float zCenter = EastRoadCenterZ(x);
                float z = zCenter + ((float)rng.NextDouble() - 0.5f) * 32f;
                Vector3 g = OnGround(t, new Vector2(x, z));
                float hoverH = 0.6f + (float)rng.NextDouble() * 5.2f;

                var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                orb.name = "FireflyMote_" + i;
                orb.transform.SetParent(ffRoot, false);
                orb.transform.position = g + Vector3.up * hoverH;
                float s = 0.08f + (float)rng.NextDouble() * 0.11f;
                orb.transform.localScale = Vector3.one * s;
                Object.DestroyImmediate(orb.GetComponent<Collider>());
                bool isCyan = (i % 4 == 0);
                var r = orb.GetComponent<Renderer>();
                r.sharedMaterial = isCyan ? mats.FireflyCyan : mats.FireflyGold;
                r.shadowCastingMode = ShadowCastingMode.Off;

                if (i % 10 == 0)
                {
                    var plGo = new GameObject("FireflyGlow_" + i);
                    plGo.transform.SetParent(ffRoot, false);
                    plGo.transform.position = g + Vector3.up * (hoverH + 0.5f);
                    var l = plGo.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.color = isCyan ? new Color(0.45f, 0.96f, 0.92f) : new Color(1.0f, 0.84f, 0.38f);
                    l.range = 17f;
                    l.intensity = 4.2f;
                }
            }
        }

        private static void CreateAnchor(string name, Vector3 pos, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
        }

        // ---------------------------------------------------------------- Grounded Placement Helpers (Zero Floating!)

        /// <summary>Scales prefab to targetHeight and snaps its world bounds bottom to terrain height minus sinkMeters.</summary>
        private static GameObject SpawnGrounded(GameObject src, Terrain t, Vector2 xz, float targetHeight, float yaw, float sinkMeters, Transform parent)
        {
            if (src == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src, parent);
            Vector3 g = OnGround(t, xz);
            go.transform.position = g;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            var rends = go.GetComponentsInChildren<Renderer>();
            if (rends.Length > 0)
            {
                Bounds b = GetCombinedBounds(rends);
                float h = Mathf.Max(0.01f, b.size.y);
                go.transform.localScale *= targetHeight / h;
                // Recompute world bounds after scaling and snap bottom cleanly into the terrain!
                b = GetCombinedBounds(rends);
                go.transform.position += Vector3.up * ((g.y - sinkMeters) - b.min.y);
            }
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic);
            return go;
        }

        /// <summary>Places a cliff/boulder using the MINIMUM terrain height across its 4 footprint edges so it can NEVER overhang in mid-air.</summary>
        private static GameObject SpawnCliffGrounded(GameObject src, Terrain t, Vector2 xz, float targetHeight, Vector3 stretch, float yaw, float sinkFraction, Transform parent)
        {
            if (src == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src, parent);
            Vector3 g = OnGround(t, xz);
            go.transform.position = g;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            var rends = go.GetComponentsInChildren<Renderer>();
            if (rends.Length > 0)
            {
                Bounds b = GetCombinedBounds(rends);
                float h = Mathf.Max(0.01f, b.size.y);
                go.transform.localScale *= targetHeight / h;
                go.transform.localScale = Vector3.Scale(go.transform.localScale, stretch);

                b = GetCombinedBounds(rends);
                float rx = b.extents.x * 0.72f;
                float rz = b.extents.z * 0.72f;
                float minGround = g.y;
                minGround = Mathf.Min(minGround, t.SampleHeight(new Vector3(Mathf.Clamp(xz.x + rx, 2f, Size - 2f), 0f, xz.y)));
                minGround = Mathf.Min(minGround, t.SampleHeight(new Vector3(Mathf.Clamp(xz.x - rx, 2f, Size - 2f), 0f, xz.y)));
                minGround = Mathf.Min(minGround, t.SampleHeight(new Vector3(xz.x, 0f, Mathf.Clamp(xz.y + rz, 2f, Size - 2f))));
                minGround = Mathf.Min(minGround, t.SampleHeight(new Vector3(xz.x, 0f, Mathf.Clamp(xz.y - rz, 2f, Size - 2f))));

                float desiredMinY = minGround - b.size.y * sinkFraction;
                go.transform.position += Vector3.up * (desiredMinY - b.min.y);
            }
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic);
            return go;
        }

        private static Bounds GetCombinedBounds(Renderer[] rends)
        {
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
            return b;
        }

        // ---------------------------------------------------------------- Forests, Cliffs & Foliage

        private static void ScatterRegionForests(Terrain t, System.Random rng,
            List<GameObject> qCommon, List<GameObject> qPines, List<GameObject> qTwisted,
            List<GameObject> qBushes, List<GameObject> qMushrooms)
        {
            var root = new GameObject("World_Forests").transform;

            // 1. NORTH — Dense Rain Forest (tall pines + deciduous + emerald bushes + woodland mushrooms)
            for (int i = 0; i < 275; i++)
            {
                float x = 110f + (float)rng.NextDouble() * 180f;
                float z = 248f + (float)rng.NextDouble() * 112f;
                Vector3 p = OnGround(t, new Vector2(x, z));
                if (p.y < WaterLevel + 1f || p.y > 38f || DistToRoadNetwork(x, z) < 5.6f) continue;
                if (Vector2.Distance(new Vector2(x, z), RainShrinePos) < 11f) continue;
                if (t.terrainData.GetSteepness(x / Size, z / Size) > 25f) continue;

                float r = (float)rng.NextDouble();
                GameObject pf; float h;
                if (r < 0.58f) { pf = qPines[rng.Next(qPines.Count)]; h = 11.5f + (float)rng.NextDouble() * 8.5f; }
                else if (r < 0.85f) { pf = qCommon[rng.Next(qCommon.Count)]; h = 9.5f + (float)rng.NextDouble() * 5.5f; }
                else if (r < 0.94f) { pf = qBushes[0]; h = 1.3f + (float)rng.NextDouble() * 0.9f; }
                else { pf = qMushrooms[rng.Next(qMushrooms.Count)]; h = 0.45f + (float)rng.NextDouble() * 0.35f; }
                SpawnGrounded(pf, t, new Vector2(x, z), h, (float)rng.NextDouble() * 360f, 0.25f, root);
            }

            // 2. WEST — Dusk Lake shoreline groves, golden-autumn lakeside trees & scenic islets
            for (int i = 0; i < 95; i++)
            {
                double a = rng.NextDouble() * Math.PI * 2;
                float rx = 44f + (float)rng.NextDouble() * 25f;
                float rz = 54f + (float)rng.NextDouble() * 25f;
                float x = DuskLakeCenter.x + (float)Math.Cos(a) * rx;
                float z = DuskLakeCenter.y + (float)Math.Sin(a) * rz;
                if (x < 12 || z < 12 || x > Size - 12 || z > Size - 12) continue;
                Vector3 p = OnGround(t, new Vector2(x, z));
                if (p.y < WaterLevel + 0.9f || p.y > 32f || DistToRoadNetwork(x, z) < 5f) continue;
                if (t.terrainData.GetSteepness(x / Size, z / Size) > 23f) continue;
                float r = (float)rng.NextDouble();
                GameObject pf = r < 0.48f ? qCommon[rng.Next(qCommon.Count)] : (r < 0.78f ? qPines[rng.Next(qPines.Count)] : qTwisted[rng.Next(qTwisted.Count)]);
                SpawnGrounded(pf, t, new Vector2(x, z), 8.5f + (float)rng.NextDouble() * 5.5f, (float)rng.NextDouble() * 360f, 0.25f, root);
            }
            // Iconic golden twisted tree & flowering bushes on the West Lake islets!
            SpawnGrounded(qTwisted[0], t, new Vector2(76f, 218f), 11.5f, 45f, 0.30f, root);
            SpawnGrounded(qBushes[1], t, new Vector2(79f, 215f), 1.6f, 15f, 0.15f, root);
            SpawnGrounded(qBushes[0], t, new Vector2(82f, 178f), 1.5f, 80f, 0.15f, root);

            // 3. SOUTH — Dawn Valley sunlit flowering groves flanking the wildflower meadow
            for (int i = 0; i < 82; i++)
            {
                float side = rng.NextDouble() < 0.5 ? -1f : 1f;
                float x = DawnValleyCenter.x + side * (24f + (float)rng.NextDouble() * 56f);
                float z = 60f + (float)rng.NextDouble() * 98f;
                Vector3 p = OnGround(t, new Vector2(x, z));
                if (p.y < WaterLevel + 1f || DistToRoadNetwork(x, z) < 6f) continue;
                if (t.terrainData.GetSteepness(x / Size, z / Size) > 29f) continue;
                bool bush = rng.NextDouble() < 0.35;
                GameObject pf = bush ? qBushes[1] : (rng.NextDouble() < 0.74 ? qCommon[rng.Next(qCommon.Count)] : qTwisted[rng.Next(qTwisted.Count)]);
                SpawnGrounded(pf, t, new Vector2(x, z), bush ? 1.4f + (float)rng.NextDouble() * 0.8f : 7.8f + (float)rng.NextDouble() * 4.5f, (float)rng.NextDouble() * 360f, 0.22f, root);
            }

            // 4. EAST — Firefly Gorge framing trees along canyon rims (clear of canyon floor vista!)
            for (int i = 0; i < 90; i++)
            {
                float x = 258f + (float)rng.NextDouble() * 102f;
                float z = 142f + (float)rng.NextDouble() * 124f;
                if (Mathf.Abs(z - EastRoadCenterZ(x)) < 11f) continue;
                if (t.terrainData.GetSteepness(x / Size, z / Size) > 33f) continue;
                float r = (float)rng.NextDouble();
                GameObject pf = r < 0.50f ? qPines[rng.Next(qPines.Count)] : (r < 0.80f ? qTwisted[rng.Next(qTwisted.Count)] : qCommon[rng.Next(qCommon.Count)]);
                SpawnGrounded(pf, t, new Vector2(x, z), 8.5f + (float)rng.NextDouble() * 6.0f, (float)rng.NextDouble() * 360f, 0.28f, root);
            }

            // 5. Outer 360° lush alpine foothill treeline (strictly on walkable green foothills <=24 deg, no lone cliff trees!)
            for (int i = 0; i < 480; i++)
            {
                double a = rng.NextDouble() * Math.PI * 2;
                float rr = 128f + (float)rng.NextDouble() * 48f;
                float x = 200f + (float)Math.Cos(a) * rr;
                float z = 200f + (float)Math.Sin(a) * rr;
                if (x < 10 || z < 10 || x > Size - 10 || z > Size - 10) continue;
                Vector3 p = OnGround(t, new Vector2(x, z));
                if (p.y < WaterLevel + 1.2f || p.y > 36f || DistToRoadNetwork(x, z) < 5.5f) continue;
                if (t.terrainData.GetSteepness(x / Size, z / Size) > 23f) continue;
                GameObject pf = rng.NextDouble() < 0.76 ? qPines[rng.Next(qPines.Count)] : qCommon[rng.Next(qCommon.Count)];
                SpawnGrounded(pf, t, new Vector2(x, z), 10f + (float)rng.NextDouble() * 7.5f, (float)rng.NextDouble() * 360f, 0.35f, root);
            }
        }

        private static void ScatterCliffsRocksAndPathStones(Terrain t, System.Random rng,
            List<GameObject> qRocks, List<GameObject> qCliffs, List<GameObject> qPathStones)
        {
            var root = new GameObject("World_RocksAndCliffs").transform;

            // 1. Grounded canyon wall cliff faces along East Firefly Gorge ONLY (kept >= 22m clear of canyon trail & camera!)
            if (qCliffs.Count > 0)
            {
                for (int i = 0; i < 24; i++)
                {
                    float side = i % 2 == 0 ? 1f : -1f;
                    float x = 272f + (i / 2) * 6.2f + ((float)rng.NextDouble() - 0.5f) * 3f;
                    float z = EastRoadCenterZ(x) + side * (24f + (float)rng.NextDouble() * 14f);
                    float h = 8.5f + (float)rng.NextDouble() * 7.5f;
                    SpawnCliffGrounded(qCliffs[rng.Next(qCliffs.Count)], t, new Vector2(x, z), h, new Vector3(1.1f, 1.0f, 1.05f), (float)rng.NextDouble() * 360f, 0.30f, root);
                }

                // Scenic grounded rocky outcrops nestled into lakeshore banks (adds painterly framing to Dusk Lake)
                Vector2[] lakeOutcrops =
                {
                    new Vector2(62f, 224f), new Vector2(58f, 186f), new Vector2(86f, 248f),
                    new Vector2(118f, 244f), new Vector2(106f, 154f), new Vector2(78f, 166f)
                };
                foreach (var lo in lakeOutcrops)
                {
                    float h = 3.2f + (float)rng.NextDouble() * 2.8f;
                    SpawnCliffGrounded(qCliffs[rng.Next(qCliffs.Count)], t, lo, h, new Vector3(1.15f, 0.85f, 1.1f), (float)rng.NextDouble() * 360f, 0.32f, root);
                }
            }

            // 2. Grounded field & mossy forest boulders (STRICT slope <= 24 deg so NO pebbles ever perch on distant mountain peaks!)
            for (int i = 0; i < 72; i++)
            {
                float x = 52f + (float)rng.NextDouble() * 296f;
                float z = 52f + (float)rng.NextDouble() * 296f;
                if (DistToRoadNetwork(x, z) < 4.0f) continue;
                if (t.terrainData.GetSteepness(x / Size, z / Size) > 24f) continue;
                Vector3 p = OnGround(t, new Vector2(x, z));
                if (p.y < WaterLevel - 0.2f || p.y > 38f) continue;
                float h = 0.85f + (float)rng.NextDouble() * 1.9f;
                SpawnCliffGrounded(qRocks[rng.Next(qRocks.Count)], t, new Vector2(x, z), h, Vector3.one, (float)rng.NextDouble() * 360f, 0.28f, root);
            }

            // 3. Stepping stones along all 4 radial footpaths
            var pathRoot = new GameObject("World_PathStones").transform;
            if (qPathStones.Count > 0)
            {
                for (float z = 78f; z <= 190f; z += 4.4f)
                    PlacePathStone(t, new Vector2(SouthRoadCenterX(z), z), qPathStones, rng, pathRoot);
                for (float x = 140f; x <= 186f; x += 4.2f)
                    PlacePathStone(t, new Vector2(x, WestRoadCenterZ(x)), qPathStones, rng, pathRoot);
                for (float z = 224f; z <= 314f; z += 4.4f)
                    PlacePathStone(t, new Vector2(NorthRoadCenterX(z), z), qPathStones, rng, pathRoot);
                for (float x = 216f; x <= 338f; x += 4.6f)
                    PlacePathStone(t, new Vector2(x, EastRoadCenterZ(x)), qPathStones, rng, pathRoot);
            }
        }

        private static void PlacePathStone(Terrain t, Vector2 center, List<GameObject> stones, System.Random rng, Transform parent)
        {
            Vector2 p = center + new Vector2(((float)rng.NextDouble() - 0.5f) * 1.1f, ((float)rng.NextDouble() - 0.5f) * 1.1f);
            Vector3 g = OnGround(t, p);
            if (g.y < WaterLevel + 0.5f) return;
            SpawnGrounded(stones[rng.Next(stones.Count)], t, p, 0.14f + (float)rng.NextDouble() * 0.06f, (float)rng.NextDouble() * 360f, 0.04f, parent);
        }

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

        private static void PaintMeadowGrassAndFlowers(TerrainData td, System.Random rng, MatPack mats)
        {
            var qGrassShort = BuildSingleQuaterniusPrefab(mats, "Grass_Common_Short");
            var qGrassTall = BuildSingleQuaterniusPrefab(mats, "Grass_Common_Tall");
            var qGrassWispy = BuildSingleQuaterniusPrefab(mats, "Grass_Wispy_Tall");
            var qFlower3 = BuildSingleQuaterniusPrefab(mats, "Flower_3_Group");
            var qFlower4 = BuildSingleQuaterniusPrefab(mats, "Flower_4_Group");
            var qFern = BuildSingleQuaterniusPrefab(mats, "Fern_1");
            var qClover = BuildSingleQuaterniusPrefab(mats, "Clover_1");

            var defs = new List<(GameObject src, string name, float minH, float maxH, float wide)>
            {
                (qGrassShort, "DT_S1_GrassShort", 0.34f, 0.56f, 1.15f),
                (qGrassTall,  "DT_S1_GrassTall",  0.50f, 0.85f, 1.10f),
                (qGrassWispy, "DT_S1_GrassWispy", 0.48f, 0.80f, 1.15f),
                (qFlower3,    "DT_S1_Flower3",    0.40f, 0.68f, 1.18f),
                (qFlower4,    "DT_S1_Flower4",    0.40f, 0.66f, 1.18f),
                (qFern,       "DT_S1_Fern",       0.48f, 0.84f, 1.18f),
                (qClover,     "DT_S1_Clover",     0.22f, 0.36f, 1.20f),
            };

            var protos = new List<DetailPrototype>();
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
                    dryColor = new Color(0.95f, 0.98f, 0.85f),
                });
            }
            td.detailPrototypes = protos.ToArray();
            td.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
            const int dr = 1024;
            td.SetDetailResolution(dr, 32);

            for (int p = 0; p < protos.Count; p++)
            {
                var map = new int[dr, dr];
                for (int y = 0; y < dr; y++)
                {
                    for (int x = 0; x < dr; x++)
                    {
                        float nx = x / (float)(dr - 1), nz = y / (float)(dr - 1);
                        float wx = nx * Size, wz = nz * Size;
                        float hgt = td.GetInterpolatedHeight(nx, nz);
                        if (hgt < WaterLevel + 0.55f || hgt > 44f) continue;
                        if (td.GetSteepness(nx, nz) > 27f) continue;
                        float roadD = DistToRoadNetwork(wx, wz);
                        if (roadD < 1.85f) continue;

                        float n = Fbm(wx * 0.032f, wz * 0.032f, 3);
                        float flowerPatch = Fbm(wx * 0.052f + 29f, wz * 0.052f + 13f, 2);
                        float dawnMask = Gaussian(wx, wz, DawnValleyCenter, 60f, 46f);
                        float rainMask = Gaussian(wx, wz, RainForestCenter, 64f, 48f);
                        float nearShore = (hgt < WaterLevel + 1.8f && Vector2.Distance(new Vector2(wx, wz), DuskLakeCenter) < 62f) ? 1f : 0f;
                        float r = (float)rng.NextDouble();
                        int c = 0;
                        switch (p)
                        {
                            case 0: c = r < 0.90f ? (n > 0.45f ? 3 : 2) : 0; break;
                            case 1: c = ((n > 0.50f && r < 0.62f) || (nearShore > 0.5f && r < 0.55f)) ? 2 : 0; break;
                            case 2: c = ((n > 0.40f && r < 0.42f) || (nearShore > 0.5f && r < 0.65f)) ? 1 : 0; break;
                            case 3: // Abundant wildflower fields in South Dawn Valley!
                                c = ((dawnMask > 0.22f && r < 0.78f) || (flowerPatch > 0.53f && r < 0.45f)) ? (dawnMask > 0.42f ? 2 : 1) : 0;
                                break;
                            case 4:
                                c = ((dawnMask > 0.22f && r < 0.62f) || (flowerPatch > 0.56f && r < 0.35f)) ? 1 : 0;
                                break;
                            case 5: // Lush woodland ferns in North Rain Forest!
                                c = (rainMask > 0.24f && r < 0.68f) ? 1 : 0;
                                break;
                            case 6: c = (n < 0.50f && r < 0.30f) ? 1 : 0; break;
                        }
                        if (roadD < 3.1f) c = Mathf.Min(c, 1);
                        map[y, x] = c;
                    }
                }
                td.SetDetailLayer(0, 0, p, map);
            }
        }

        private static GameObject PlaceHeroOnCentralRoad(Terrain t)
        {
            string rpgPath = Store + "/RPG Tiny Hero Duo/Prefab/FemaleCharacterPolyart.prefab";
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(rpgPath);
            Vector2 heroXZ = new Vector2(SouthRoadCenterX(162f), 162f);
            var go = SpawnGrounded(src, t, heroXZ, 1.55f, 0f, 0f, null);
            if (go != null)
            {
                foreach (Transform child in go.GetComponentsInChildren<Transform>(true))
                {
                    string n = child.name.ToLowerInvariant();
                    if (n.Contains("sword") || n.Contains("shield") || n.Contains("weapon"))
                        child.gameObject.SetActive(false);
                }
                go.name = "Hero_Placeholder";
                Vector3 look = OnGround(t, GreatTreePos) - go.transform.position; look.y = 0f;
                go.transform.rotation = Quaternion.LookRotation(look.normalized);
                GameObjectUtility.SetStaticEditorFlags(go, 0);
            }
            return go;
        }

        // ---------------------------------------------------------------- Lighting Moods (4 Emotion Themes)

        private static void TunePipeline()
        {
            foreach (var rp in new[] { GraphicsSettings.defaultRenderPipeline, QualitySettings.renderPipeline })
            {
                if (rp is UniversalRenderPipelineAsset urp)
                {
                    urp.shadowDistance = 260f;
                    urp.shadowCascadeCount = 4;
                    urp.supportsHDR = true;
                    urp.supportsCameraDepthTexture = true;
                    urp.msaaSampleCount = 4;
                    EditorUtility.SetDirty(urp);
                }
            }
        }

        private static Light ApplyDayMood(Light existing, MatPack mats = null)
        {
            Light sun = EnsureSun(existing);
            sun.color = new Color(1.0f, 0.97f, 0.90f);
            sun.intensity = 1.25f;
            sun.shadowStrength = 0.62f;
            sun.transform.rotation = Quaternion.Euler(38f, 204f, 0f);
            SetSky(Store + "/AllSkyFree/Epic_BlueSunset/Epic_BlueSunset.mat");
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.58f, 0.76f, 0.95f);
            RenderSettings.ambientEquatorColor = new Color(0.68f, 0.78f, 0.74f);
            RenderSettings.ambientGroundColor = new Color(0.32f, 0.44f, 0.30f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.75f, 0.87f, 0.97f);
            RenderSettings.fogDensity = 0.0021f;
            if (mats != null && mats.Water != null)
            {
                mats.Water.SetColor("_ShallowColor", new Color(0.20f, 0.74f, 0.76f, 0.84f));
                mats.Water.SetColor("_DeepColor", new Color(0.08f, 0.32f, 0.56f, 0.96f));
                mats.Water.SetColor("_SkyReflectColor", new Color(0.74f, 0.88f, 0.99f, 1.0f));
                mats.Water.SetColor("_CausticColor", new Color(0.68f, 0.96f, 0.96f, 1.0f));
            }
            DynamicGI.UpdateEnvironment();
            return sun;
        }

        private static void ApplyDuskSunsetMood(Light sun, MatPack mats)
        {
            sun.color = new Color(1.0f, 0.65f, 0.44f);
            sun.intensity = 1.48f;
            sun.shadowStrength = 0.56f;
            sun.transform.rotation = Quaternion.Euler(11f, 266f, 0f);
            SetSky(Store + "/AllSkyFree/Epic_GloriousPink/Epic_GloriousPink.mat");
            RenderSettings.ambientSkyColor = new Color(0.64f, 0.50f, 0.74f);
            RenderSettings.ambientEquatorColor = new Color(0.95f, 0.64f, 0.54f);
            RenderSettings.ambientGroundColor = new Color(0.28f, 0.26f, 0.34f);
            RenderSettings.fogColor = new Color(0.90f, 0.64f, 0.60f);
            RenderSettings.fogDensity = 0.0026f;
            if (mats != null && mats.Water != null)
            {
                mats.Water.SetColor("_ShallowColor", new Color(0.46f, 0.50f, 0.64f, 0.86f));
                mats.Water.SetColor("_DeepColor", new Color(0.14f, 0.20f, 0.40f, 0.96f));
                mats.Water.SetColor("_SkyReflectColor", new Color(0.98f, 0.68f, 0.56f, 1.0f));
                mats.Water.SetColor("_CausticColor", new Color(0.96f, 0.78f, 0.62f, 1.0f));
            }
            DynamicGI.UpdateEnvironment();
        }

        private static void ApplyRainMistMood(Light sun, MatPack mats)
        {
            sun.color = new Color(0.76f, 0.87f, 0.96f);
            sun.intensity = 0.92f;
            sun.shadowStrength = 0.38f;
            sun.transform.rotation = Quaternion.Euler(48f, 180f, 0f);
            SetSky(Store + "/AllSkyFree/Overcast Low/AllSky_Overcast4_Low.mat");
            RenderSettings.ambientSkyColor = new Color(0.56f, 0.68f, 0.78f);
            RenderSettings.ambientEquatorColor = new Color(0.64f, 0.74f, 0.78f);
            RenderSettings.ambientGroundColor = new Color(0.26f, 0.36f, 0.34f);
            RenderSettings.fogColor = new Color(0.68f, 0.78f, 0.86f);
            RenderSettings.fogDensity = 0.0052f;
            DynamicGI.UpdateEnvironment();
        }

        private static void ApplyFireflyNightMood(Light sun, MatPack mats)
        {
            // Dreamy moonlit twilight (readable landscape silhouette + warm firefly/lantern contrast)
            sun.color = new Color(0.58f, 0.74f, 1.0f);
            sun.intensity = 0.98f;
            sun.shadowStrength = 0.42f;
            sun.transform.rotation = Quaternion.Euler(28f, 68f, 0f);
            SetSky(Store + "/AllSkyFree/Night MoonBurst/Night Moon Burst.mat");
            RenderSettings.ambientSkyColor = new Color(0.26f, 0.38f, 0.62f);
            RenderSettings.ambientEquatorColor = new Color(0.32f, 0.42f, 0.56f);
            RenderSettings.ambientGroundColor = new Color(0.16f, 0.22f, 0.30f);
            RenderSettings.fogColor = new Color(0.16f, 0.25f, 0.42f);
            RenderSettings.fogDensity = 0.0032f;
            DynamicGI.UpdateEnvironment();
        }

        private static Light EnsureSun(Light existing)
        {
            if (existing != null) return existing;
            var go = new GameObject("Sun");
            var sun = go.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            go.AddComponent<UniversalAdditionalLightData>();
            RenderSettings.sun = sun;
            return sun;
        }

        private static void SetSky(string matPath)
        {
            var sky = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (sky != null) RenderSettings.skybox = sky;
        }

        private static void BuildPostFx()
        {
            string path = GenDir + "/S1_PostFX.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null) { profile = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(profile, path); }
            foreach (var c in profile.components.ToList()) { profile.Remove(c.GetType()); Object.DestroyImmediate(c, true); }

            var tone = profile.Add<Tonemapping>(true); tone.mode.Override(TonemappingMode.ACES);
            var bloom = profile.Add<Bloom>(true); bloom.threshold.Override(1.05f); bloom.intensity.Override(0.42f); bloom.scatter.Override(0.72f); bloom.tint.Override(new Color(1f, 0.95f, 0.86f));
            var ca = profile.Add<ColorAdjustments>(true); ca.postExposure.Override(0.06f); ca.contrast.Override(7f); ca.saturation.Override(11f);
            var wb = profile.Add<WhiteBalance>(true); wb.temperature.Override(4f); wb.tint.Override(1f);
            var vig = profile.Add<Vignette>(true); vig.intensity.Override(0.12f); vig.smoothness.Override(0.55f);
            foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            var vgo = new GameObject("Global PostFX");
            var vol = vgo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;
        }

        // ---------------------------------------------------------------- Materials & Quaternius Prefab Builder

        private static void FixNormalMapImporters()
        {
            foreach (string path in new[] { QTex + "/Bark_NormalTree_Normal.png", QTex + "/Bark_TwistedTree_Normal.png" })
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
            foreach (string g in AssetDatabase.FindAssets("t:Material", new[] { matFolder }))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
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

        private static MatPack BuildMaterials()
        {
            Shader foliage = Shader.Find("EmoReg/StylizedFoliageURP");
            Shader water = Shader.Find("EmoReg/StylizedWaterURP");
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (foliage == null) throw new Exception("Missing shader EmoReg/StylizedFoliageURP");
            if (water == null) throw new Exception("Missing shader EmoReg/StylizedWaterURP");

            var waterMat = MakeSimpleMat("M_S1_DuskLakeWater", water);
            var pierMat = MakeLitMat("M_S1_PierWood", urpLit, QTex + "/Bark_NormalTree.png", QTex + "/Bark_NormalTree_Normal.png", new Color(0.76f, 0.62f, 0.46f), 0.12f);

            // HDR Unlit glow materials trigger crisp, luminous URP Bloom halos on lanterns & fireflies!
            var glowMat = MakeHdrUnlitMat("M_S1_WarmGlow", urpUnlit != null ? urpUnlit : urpLit, new Color(1.0f, 0.88f, 0.52f) * 3.2f);
            var ffGold = MakeHdrUnlitMat("M_S1_FireflyGold", urpUnlit != null ? urpUnlit : urpLit, new Color(1.0f, 0.88f, 0.36f) * 5.6f);
            var ffCyan = MakeHdrUnlitMat("M_S1_FireflyCyan", urpUnlit != null ? urpUnlit : urpLit, new Color(0.45f, 1.0f, 0.94f) * 5.2f);

            return new MatPack
            {
                Grass = MakeFoliageMat("M_S1_Grass", foliage, QTex + "/Grass.png",
                    new Color(0.28f, 0.56f, 0.34f), new Color(0.66f, 0.88f, 0.46f), 0.90f,
                    new Color(0.26f, 0.48f, 0.50f), 0.85f, 0.34f, 0.15f, 0.85f, 0.36f),
                LeavesNormal = MakeFoliageMat("M_S1_LeavesNormal", foliage, QTex + "/Leaves_NormalTree_C.png",
                    new Color(0.46f, 0.68f, 0.44f), new Color(0.76f, 0.92f, 0.56f), 4.5f,
                    new Color(0.32f, 0.52f, 0.58f), 0.52f, 0.32f, 0.09f, 3.5f, 0.45f),
                LeavesBush = MakeFoliageMat("M_S1_LeavesBush", foliage, QTex + "/Leaves_NormalTree_C.png",
                    new Color(0.34f, 0.58f, 0.38f), new Color(0.62f, 0.84f, 0.48f), 1.8f,
                    new Color(0.24f, 0.44f, 0.48f), 0.65f, 0.30f, 0.10f, 1.4f, 0.42f),
                LeavesPine = MakeFoliageMat("M_S1_LeavesPine", foliage, QTex + "/Leaf_Pine_C.png",
                    new Color(0.38f, 0.60f, 0.52f), new Color(0.62f, 0.80f, 0.62f), 6.0f,
                    new Color(0.24f, 0.42f, 0.52f), 0.48f, 0.28f, 0.08f, 5.0f, 0.45f),
                // Pure-white mask Leaves_TwistedTree.png tinted Mondstadt Golden-Apricot Autumn!
                LeavesGolden = MakeFoliageMat("M_S1_LeavesGolden", foliage, QTex + "/Leaves_TwistedTree.png",
                    new Color(0.84f, 0.48f, 0.18f), new Color(1.02f, 0.82f, 0.36f), 5.0f,
                    new Color(0.48f, 0.36f, 0.46f), 0.56f, 0.38f, 0.10f, 4.0f, 0.42f),
                LeavesPlant = MakeFoliageMat("M_S1_LeavesPlant", foliage, QTex + "/Leaves.png",
                    new Color(0.34f, 0.60f, 0.36f), new Color(0.68f, 0.88f, 0.50f), 0.7f,
                    new Color(0.26f, 0.48f, 0.50f), 0.75f, 0.32f, 0.11f, 0.7f, 0.40f),
                Flowers = MakeFoliageMat("M_S1_Flowers", foliage, QTex + "/Flowers.png",
                    new Color(0.92f, 0.92f, 0.94f), new Color(1.06f, 1.05f, 1.00f), 0.6f,
                    new Color(0.56f, 0.62f, 0.72f), 0.80f, 0.35f, 0.12f, 0.6f, 0.40f),
                BarkNormal = MakeLitMat("M_S1_BarkNormal", urpLit, QTex + "/Bark_NormalTree.png", QTex + "/Bark_NormalTree_Normal.png", new Color(0.95f, 0.90f, 0.84f), 0.08f),
                BarkTwisted = MakeLitMat("M_S1_BarkTwisted", urpLit, QTex + "/Bark_TwistedTree.png", QTex + "/Bark_TwistedTree_Normal.png", new Color(0.96f, 0.92f, 0.85f), 0.08f),
                Rocks = MakeLitMat("M_S1_Rocks", urpLit, QTex + "/Rocks_Diffuse.png", null, new Color(0.92f, 0.94f, 0.96f), 0.12f),
                CliffRocks = MakeLitMat("M_S1_CliffRocks", urpLit, QTex + "/Rocks_Diffuse.png", null, new Color(0.84f, 0.88f, 0.92f), 0.10f),
                PathRocks = MakeLitMat("M_S1_PathRocks", urpLit, QTex + "/PathRocks_Diffuse.png", null, new Color(0.98f, 0.94f, 0.86f), 0.12f),
                Mushrooms = MakeLitMat("M_S1_Mushrooms", urpLit, QTex + "/Mushrooms.png", null, Color.white, 0.18f),
                Water = waterMat,
                PierWood = pierMat,
                WarmGlow = glowMat,
                FireflyGold = ffGold,
                FireflyCyan = ffCyan,
            };
        }

        private static Material MakeHdrUnlitMat(string name, Shader sh, Color hdrCol)
        {
            var m = MakeSimpleMat(name, sh);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", hdrCol);
            if (m.HasProperty("_Color")) m.SetColor("_Color", hdrCol);
            if (m.HasProperty("_EmissionColor")) { m.SetColor("_EmissionColor", hdrCol); m.EnableKeyword("_EMISSION"); }
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material MakeSimpleMat(string name, Shader sh)
        {
            string p = MatDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); }
            else m.shader = sh;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material MakeFoliageMat(string name, Shader sh, string texPath,
            Color rootCol, Color tipCol, float gradH, Color shadowTint,
            float upBlend, float rimStr, float windStr, float windH, float cutoff)
        {
            var m = MakeSimpleMat(name, sh);
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            m.SetFloat("_Cutoff", cutoff);
            m.SetColor("_RootColor", rootCol);
            m.SetColor("_TipColor", tipCol);
            m.SetFloat("_GradHeight", gradH);
            m.SetColor("_ShadowTint", shadowTint);
            m.SetFloat("_UpNormalBlend", upBlend);
            m.SetColor("_RimColor", new Color(0.96f, 1.0f, 0.72f));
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
            var m = MakeSimpleMat(name, sh);
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Smoothness", smooth);
            if (!string.IsNullOrEmpty(normalPath))
            {
                var n = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
                if (n != null) { m.SetTexture("_BumpMap", n); m.EnableKeyword("_NORMALMAP"); }
            }
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static List<GameObject> BuildQuaterniusSet(MatPack mats, string[] names) =>
            names.Select(n => BuildSingleQuaterniusPrefab(mats, n)).Where(p => p != null).ToList();

        private static List<GameObject> BuildCliffRockSet(MatPack mats)
        {
            var list = new List<GameObject>();
            foreach (string baseName in new[] { "Rock_Medium_1", "Rock_Medium_2", "Rock_Medium_3" })
            {
                var src = AssetDatabase.LoadAssetAtPath<GameObject>(QFbx + "/" + baseName + ".fbx");
                if (src == null) continue;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
                inst.name = "PF_S1_Cliff_" + baseName;
                PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true))
                    r.sharedMaterials = Enumerable.Repeat(mats.CliffRocks, r.sharedMaterials.Length).ToArray();
                var pf = PrefabUtility.SaveAsPrefabAsset(inst, PrefabDir + "/PF_S1_Cliff_" + baseName + ".prefab");
                Object.DestroyImmediate(inst);
                list.Add(pf);
            }
            return list;
        }

        private static GameObject BuildSingleQuaterniusPrefab(MatPack mats, string baseName)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(QFbx + "/" + baseName + ".fbx");
            if (src == null) return null;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
            inst.name = "PF_S1_" + baseName;
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            bool isTwisted = baseName.StartsWith("TwistedTree", StringComparison.OrdinalIgnoreCase);
            bool isPine = baseName.StartsWith("Pine", StringComparison.OrdinalIgnoreCase);
            bool isGrass = baseName.StartsWith("Grass", StringComparison.OrdinalIgnoreCase);
            bool isFlower = baseName.StartsWith("Flower", StringComparison.OrdinalIgnoreCase);
            bool isBush = baseName.StartsWith("Bush", StringComparison.OrdinalIgnoreCase);
            bool isRockPath = baseName.StartsWith("RockPath", StringComparison.OrdinalIgnoreCase);
            bool isRock = baseName.StartsWith("Rock", StringComparison.OrdinalIgnoreCase);
            bool isPlant = baseName.StartsWith("Fern", StringComparison.OrdinalIgnoreCase) || baseName.StartsWith("Clover", StringComparison.OrdinalIgnoreCase);
            bool isMushroom = baseName.StartsWith("Mushroom", StringComparison.OrdinalIgnoreCase);

            foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true))
            {
                var orig = r.sharedMaterials;
                var mapped = new Material[orig.Length];
                for (int i = 0; i < orig.Length; i++)
                {
                    string mn = orig[i] != null ? orig[i].name.ToLowerInvariant() : "";
                    string tn = (orig[i] != null && orig[i].HasProperty("_MainTex") && orig[i].GetTexture("_MainTex") != null)
                        ? orig[i].GetTexture("_MainTex").name.ToLowerInvariant() : "";
                    string key = mn + " " + tn;

                    // Explicit Bush rule FIRST so Bush_Common NEVER accidentally maps to autumn/twisted foliage!
                    if (isBush)
                    {
                        mapped[i] = (key.Contains("flower") || key.Contains("petal") || i > 0) ? mats.Flowers : mats.LeavesBush;
                    }
                    else if (key.Contains("bark") || key.Contains("trunk")) mapped[i] = isTwisted ? mats.BarkTwisted : mats.BarkNormal;
                    else if (key.Contains("flower") || key.Contains("petal")) mapped[i] = mats.Flowers;
                    else if (key.Contains("pine")) mapped[i] = mats.LeavesPine;
                    else if (isTwisted || key.Contains("twisted")) mapped[i] = mats.LeavesGolden;
                    else if (key.Contains("grass")) mapped[i] = mats.Grass;
                    else if (key.Contains("pathrock")) mapped[i] = mats.PathRocks;
                    else if (key.Contains("rock")) mapped[i] = mats.Rocks;
                    else if (key.Contains("mushroom")) mapped[i] = mats.Mushrooms;
                    else if (key.Contains("leaf") || key.Contains("leaves"))
                        mapped[i] = isPine ? mats.LeavesPine : ((isFlower || isPlant) ? mats.LeavesPlant : mats.LeavesNormal);
                    else
                    {
                        if (isGrass) mapped[i] = mats.Grass;
                        else if (isFlower) mapped[i] = (i == 0 ? mats.LeavesPlant : mats.Flowers);
                        else if (isPlant) mapped[i] = mats.LeavesPlant;
                        else if (isRockPath) mapped[i] = mats.PathRocks;
                        else if (isRock) mapped[i] = mats.Rocks;
                        else if (isMushroom) mapped[i] = mats.Mushrooms;
                        else if (isPine) mapped[i] = (i == 0 ? mats.BarkNormal : mats.LeavesPine);
                        else mapped[i] = (i == 0 ? mats.BarkNormal : mats.LeavesNormal);
                    }
                }
                r.sharedMaterials = mapped;
            }

            var pf = PrefabUtility.SaveAsPrefabAsset(inst, PrefabDir + "/PF_S1_" + baseName + ".prefab");
            Object.DestroyImmediate(inst);
            return pf;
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
            Debug.Log("[S1] Shot " + file);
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
