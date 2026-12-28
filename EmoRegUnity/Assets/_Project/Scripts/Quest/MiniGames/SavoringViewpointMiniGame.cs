using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace EmoReg
{
    /// <summary>
    /// Happy_Maintain Act II Embodied MiniGame: "美好定格" (Savoring Viewpoint).
    /// Launches a cinematic 15-second 270-degree Catmull-Rom aerial crane panoramic orbit from shoulder height (~3.2m)
    /// up to 18-26m panoramic vista overlooking Dawn Valley, Central Great Tree, Dusk Lake, and horizon mountains,
    /// with 2.35:1 soft letterbox bars, dynamic FOV breathing (58->45 deg), and 0.9s warm focus zoom + golden
    /// shutter-bloom + floating petal swirl bursts on clicking each of the 3 savoring anchors.
    /// Zero failure penalty; strictly maintains terrain clearance >= 2.5m.
    /// Logs telemetry event `minigame_savor_pick`.
    /// </summary>
    public sealed class SavoringViewpointMiniGame : MonoBehaviour
    {
        public const float SweepDurationSeconds = 15f;
        private const float CompletionLingerSeconds = 0.9f;
        private const float FocusZoomDuration = 0.9f;
        private const float MinTerrainSafetyClearance = 2.5f;
        private const float OpenWorldWaterLevel = 12.6f;

        public struct SweepCameraPose
        {
            public Vector3 position;
            public Quaternion rotation;
            public float fov;
            public float groundClearance;
            public float azimuthDeg;
        }

        private sealed class SavorAnchor
        {
            public string id;
            public string label;
            public GameObject root;
            public Transform coreOrb;
            public LineRenderer haloRing;
            public Renderer orbRenderer;
            public Renderer beamRenderer;
            public Material orbMat;
            public Material ringMat;
            public Vector3 worldPos;
            public bool picked;
            public float pickAnim;
        }

        public bool IsActive => isActive;
        public bool IsCompleted => isCompleted;
        public bool IsBlockingMovement => isActive;
        public int PickedCount => pickedCount;
        public int TotalAnchors => anchors.Count > 0 ? anchors.Count : 3;
        public float Progress01 => TotalAnchors > 0
            ? Mathf.Clamp01(Mathf.Max((float)pickedCount / TotalAnchors, isActive ? (sweepElapsed / SweepDurationSeconds) * 0.85f : 0f))
            : 1f;
        public string Title => "美好定格 · 坡地远眺";
        public string Instruction => isActive
            ? $"在柔光慢环景中轻点或按 [E] 定格眼前的温暖光圈（{pickedCount}/{TotalAnchors}）· 剩余 {Mathf.CeilToInt(Mathf.Max(0f, SweepDurationSeconds - sweepElapsed))} 秒"
            : "前往观景石台按 [E] 开启「美好定格」慢环景";
        public string ContextPrompt { get; private set; } = "";
        public Vector3 AnchorWorldPos => stoneWorldPos;

        // Frozen public validation metrics
        public float LastSweepAzimuthSpanDeg { get; private set; }
        public float MinSweepGroundClearance { get; private set; }

        private RegulationContext ctx;
        private Vector3 stoneWorldPos;
        private Vector3 vistaForward;
        private Vector3 vistaRight;
        private Vector3 craneOrbitCenter;
        private readonly Vector3[] craneControlPoints = new Vector3[7]; // P_{-1}, P0..P4, P5 for Catmull-Rom
        private Action<int, int, string> onAnchorPicked;
        private Action onCompleted;

        private GameObject miniGameRoot;
        private GameObject scenicStoneObj;
        private readonly List<SavorAnchor> anchors = new List<SavorAnchor>();
        private readonly List<Material> ownedMaterials = new List<Material>();
        private readonly List<Texture2D> ownedTextures = new List<Texture2D>();
        private readonly List<Sprite> ownedSprites = new List<Sprite>();
        private AudioSource scenicAudio;

        // Cinematic 2.35:1 soft letterbox + golden shutter-bloom overlay (zero raycast blocking)
        private GameObject cinematicCanvasObj;
        private CanvasGroup letterboxGroup;
        private Image shutterBloomImage;
        private float letterboxAlpha;
        private float focusZoomElapsed = -1f;
        private Vector3 focusZoomTargetPos;

        // Floating petal swirl burst particle system
        private ParticleSystem petalBurstSystem;

        // Sweep metric tracking
        private bool hasLastSweepSample;
        private float lastSampleT01 = -1f;
        private float lastSampleAzimuthDeg;
        private float cumulativeAzimuthSpanDeg;
        private float trackedMinGroundClearance = float.PositiveInfinity;

        private bool isInitialized;
        private bool isActive;
        private bool isCompleted;
        private int pickedCount;
        private float sweepElapsed;
        private float lingerTimer;
        private float animClock;

        private static readonly Color IdleCyanGold = new Color(0.20f, 0.88f, 0.96f, 0.94f);
        private static readonly Color PickedWarmGold = new Color(1.00f, 0.78f, 0.22f, 0.96f);

        public void Initialize(
            RegulationContext context,
            Vector3 overlookWorldPos,
            Action<int, int, string> anchorPickedCallback = null,
            Action completedCallback = null)
        {
            Cleanup();
            ctx = context;
            stoneWorldPos = overlookWorldPos;
            onAnchorPicked = anchorPickedCallback;
            onCompleted = completedCallback;
            isActive = false;
            isCompleted = false;
            pickedCount = 0;
            sweepElapsed = 0f;
            lingerTimer = 0f;
            animClock = 0f;
            focusZoomElapsed = -1f;
            letterboxAlpha = 0f;
            ResetSweepMetrics();

            // Orient vista gracefully toward Central Great Tree (200, 208) when in Open World
            if (ctx != null && ctx.IsOpenWorld)
            {
                Vector3 toGreatTree = new Vector3(200f - stoneWorldPos.x, 0f, 208f - stoneWorldPos.z);
                vistaForward = toGreatTree.sqrMagnitude > 1f ? toGreatTree.normalized : Vector3.forward;
            }
            else if (ctx != null && ctx.stageRoot != null)
            {
                vistaForward = ctx.stageRoot.forward;
                vistaForward.y = 0f;
                if (vistaForward.sqrMagnitude < 0.01f) vistaForward = Vector3.forward;
                vistaForward.Normalize();
            }
            else
            {
                vistaForward = Vector3.forward;
            }

            vistaRight = Vector3.Cross(Vector3.up, vistaForward).normalized;
            BuildCraneSplineControlPoints();
            BuildProps();
            BuildCinematicOverlay();
            BuildPetalSwirlBurst();
            isInitialized = true;
            ContextPrompt = "沿花坡前往观景石台";
        }

        public void BeginSavoring()
        {
            if (!isInitialized || isCompleted || isActive) return;
            isActive = true;
            sweepElapsed = 0f;
            lingerTimer = 0f;
            focusZoomElapsed = -1f;
            letterboxAlpha = 0f;
            ResetSweepMetrics();

            SetAnchorsVisible(true);
            SetCinematicOverlayVisible(true, 0f);
            StartScenicMusic();
            ctx?.PlaySoftChime?.Invoke();
            UpdateCameraSweep(0f);
            ContextPrompt = $"点击发光光圈或按 [E] 定格美好（{pickedCount}/{TotalAnchors}）";
        }

        /// <summary>
        /// Deterministic 5-point Catmull-Rom 270-degree aerial crane orbit evaluator at normalized time t01 (0..1).
        /// Enforces terrain safety clearance >= 2.5m on every sample and tracks LastSweepAzimuthSpanDeg & MinSweepGroundClearance.
        /// Safe to call directly in EditMode/PlayMode validation loops.
        /// </summary>
        public SweepCameraPose EvaluateSweepPoseAtNormalizedTime(float t01)
        {
            if (!isInitialized)
            {
                if (vistaForward.sqrMagnitude < 0.01f) vistaForward = Vector3.forward;
                if (vistaRight.sqrMagnitude < 0.01f) vistaRight = Vector3.Cross(Vector3.up, vistaForward).normalized;
                BuildCraneSplineControlPoints();
            }

            float t = Mathf.Clamp01(t01);
            if (!hasLastSweepSample || t <= 0.0001f || t < lastSampleT01 - 0.001f)
            {
                ResetSweepMetrics();
            }

            // Gentle ease-in/out pacing along the 4 spline spans (5 main points P0..P4)
            float easedT = Mathf.Lerp(t, Mathf.SmoothStep(0f, 1f, t), 0.42f);
            Vector3 camPos = EvaluateCatmullRom5Point(easedT);

            float groundY = SampleGroundHeightSafe(camPos);
            float minSafeY = groundY + MinTerrainSafetyClearance;
            if (camPos.y < minSafeY)
            {
                camPos.y = minSafeY;
            }
            float clearance = camPos.y - groundY;

            // Track cumulative wrapped azimuth span around craneOrbitCenter
            Vector2 relXZ = new Vector2(camPos.x - craneOrbitCenter.x, camPos.z - craneOrbitCenter.z);
            float azimuthDeg = Mathf.Atan2(relXZ.x, relXZ.y) * Mathf.Rad2Deg;
            if (hasLastSweepSample)
            {
                cumulativeAzimuthSpanDeg += Mathf.Abs(Mathf.DeltaAngle(lastSampleAzimuthDeg, azimuthDeg));
            }
            lastSampleAzimuthDeg = azimuthDeg;
            lastSampleT01 = t;
            hasLastSweepSample = true;

            LastSweepAzimuthSpanDeg = cumulativeAzimuthSpanDeg;
            trackedMinGroundClearance = Mathf.Min(trackedMinGroundClearance, clearance);
            MinSweepGroundClearance = trackedMinGroundClearance;

            // Scenic look target gracefully sweeps from the 3 Dawn Valley anchors -> Great Tree / Dusk Lake horizon -> valley vista
            Vector3 baseVistaTarget = stoneWorldPos + vistaForward * 14.5f + Vector3.up * 2.6f;
            Vector3 greatTreePanorama = (ctx != null && ctx.IsOpenWorld)
                ? new Vector3(190f, stoneWorldPos.y + 5.0f, 186f)
                : (stoneWorldPos + vistaForward * 24.0f + Vector3.up * 4.5f);
            float panoramaWeight = Mathf.Sin(t * Mathf.PI) * 0.48f;
            Vector3 focusTarget = Vector3.Lerp(baseVistaTarget, greatTreePanorama, panoramaWeight);

            // Dynamic FOV breathing (58 deg shoulder -> 45 deg panoramic crest -> gentle exhale)
            float crestCurve = Mathf.Sin(Mathf.Clamp01(t * 0.92f) * Mathf.PI);
            float breathingWave = Mathf.Sin(t * Mathf.PI * 3.0f) * 1.15f;
            float fov = Mathf.Lerp(58f, 45.5f, crestCurve) + breathingWave;

            // Apply 0.9s warm slow focus zoom when a savoring anchor was just clicked
            if (focusZoomElapsed >= 0f && focusZoomElapsed < FocusZoomDuration)
            {
                float z01 = focusZoomElapsed / FocusZoomDuration;
                float zoomBell = Mathf.Sin(z01 * Mathf.PI);
                zoomBell = zoomBell * zoomBell * (3f - 2f * zoomBell);
                focusTarget = Vector3.Lerp(focusTarget, focusZoomTargetPos, zoomBell * 0.58f);
                fov -= zoomBell * 5.2f;
            }
            fov = Mathf.Clamp(fov, 42f, 60f);

            Vector3 lookDir = focusTarget - camPos;
            if (lookDir.sqrMagnitude < 0.001f) lookDir = vistaForward;
            Quaternion camRot = Quaternion.LookRotation(lookDir.normalized, Vector3.up);

            return new SweepCameraPose
            {
                position = camPos,
                rotation = camRot,
                fov = fov,
                groundClearance = clearance,
                azimuthDeg = azimuthDeg
            };
        }

        public void Tick(float deltaTime, bool interactPressed, GameObject clickedObject)
        {
            if (!isInitialized || isCompleted) return;
            animClock += deltaTime;
            AnimateAnchors(deltaTime);

            if (!isActive)
            {
                bool clickedStone = clickedObject != null && scenicStoneObj != null &&
                                    (clickedObject == scenicStoneObj || clickedObject.transform.IsChildOf(scenicStoneObj.transform));
                float dist = ctx != null && ctx.playerTransform != null
                    ? Vector3.Distance(ctx.playerTransform.position, stoneWorldPos)
                    : 0f;

                if (clickedStone || (dist < 4.0f && interactPressed))
                {
                    BeginSavoring();
                }
                else if (dist < 4.0f)
                {
                    ContextPrompt = "[E] 观景石台 · 开启「美好定格」15 秒全景环视";
                }
                else
                {
                    ContextPrompt = $"登上花坡观景石台 · 距离 {Mathf.CeilToInt(dist)} m";
                }
                return;
            }

            sweepElapsed += deltaTime;
            TickCinematicOverlay(deltaTime);
            UpdateCameraSweep(sweepElapsed);

            // 1. Direct click hit via RegulationStageController raycast
            if (clickedObject != null)
            {
                for (int i = 0; i < anchors.Count; i++)
                {
                    SavorAnchor a = anchors[i];
                    if (!a.picked && a.root != null &&
                        (clickedObject == a.root || clickedObject.transform.IsChildOf(a.root.transform)))
                    {
                        PickAnchor(i);
                        break;
                    }
                }
            }

            // 2. Generous screen-proximity mouse click assist during sweep (never frustrating)
            if (pickedCount < anchors.Count &&
                Mouse.current != null &&
                Mouse.current.leftButton.wasPressedThisFrame &&
                (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()))
            {
                TryPickAnchorByPointer(Mouse.current.position.ReadValue());
            }

            // 3. Keyboard [E] or [Space] accessibility alternative
            bool spacePressed = Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
            if ((interactPressed || spacePressed) && pickedCount < anchors.Count)
            {
                PickNextUnpickedAnchor();
            }

            if (pickedCount >= anchors.Count)
            {
                lingerTimer += deltaTime;
                ContextPrompt = "三处美好光影已全部定格 · 暖意留存中";
                if (lingerTimer >= CompletionLingerSeconds)
                {
                    FinishSavoring();
                }
                return;
            }

            int remainSec = Mathf.CeilToInt(Mathf.Max(0f, SweepDurationSeconds - sweepElapsed));
            string nextLabel = GetNextUnpickedLabel();
            ContextPrompt = $"[E] 或点击光圈定格「{nextLabel}」（{pickedCount}/{TotalAnchors}）· 剩余 {remainSec} 秒";

            if (sweepElapsed >= SweepDurationSeconds)
            {
                // Zero-failure gentle finish when scenic sweep naturally concludes
                FinishSavoring();
            }
        }

        public void ForceAdvanceStepForTest()
        {
            if (!isInitialized || isCompleted) return;
            if (!isActive)
            {
                BeginSavoring();
            }

            if (!PickNextUnpickedAnchor())
            {
                FinishSavoring();
            }
            else if (pickedCount >= anchors.Count)
            {
                FinishSavoring();
            }
        }

        public void ApplyShowcaseState(bool active)
        {
            if (!isInitialized) return;
            isActive = active;
            sweepElapsed = active ? 4.5f : 0f;
            SetAnchorsVisible(active);
            SetCinematicOverlayVisible(active, active ? 1f : 0f);
            if (active && anchors.Count > 0)
            {
                anchors[0].picked = true;
                anchors[0].pickAnim = 1f;
                ApplyAnchorVisual(anchors[0], 0.5f);
                pickedCount = 1;
                for (int i = 1; i < anchors.Count; i++)
                {
                    anchors[i].picked = false;
                    anchors[i].pickAnim = 0f;
                    ApplyAnchorVisual(anchors[i], 0.5f);
                }
            }
        }

        // ------------------------------------------------------------------ 5-Point Catmull-Rom Panoramic Crane

        private void BuildCraneSplineControlPoints()
        {
            craneOrbitCenter = stoneWorldPos + vistaForward * 10.0f;

            // 5 main aerial crane waypoints + 2 smooth helical phantom endpoints for C1 Catmull-Rom tangency:
            // Sweeps ~275 deg from shoulder height (~3.2m) behind scenic stone up to 21.5..24.5m panoramic crest
            // overlooking Dawn Valley, Central Great Tree, Dusk Lake, and horizon mountains.
            craneControlPoints[0] = MakeCranePoint(-72f, 13.5f, 2.8f);   // Phantom P_{-1}
            craneControlPoints[1] = MakeCranePoint(-15f, 14.0f, 3.2f);   // P0 (t=0.00): Shoulder reveal
            craneControlPoints[2] = MakeCranePoint(55f, 22.0f, 11.8f);   // P1 (t=0.25): Rising east valley flank
            craneControlPoints[3] = MakeCranePoint(130f, 28.0f, 21.5f);  // P2 (t=0.50): Panoramic crane apex over Great Tree
            craneControlPoints[4] = MakeCranePoint(200f, 27.0f, 24.5f);  // P3 (t=0.75): High NW crest overlooking Dusk Lake
            craneControlPoints[5] = MakeCranePoint(260f, 18.5f, 13.8f);  // P4 (t=1.00): Descending west flower slope arc
            craneControlPoints[6] = MakeCranePoint(312f, 15.0f, 7.8f);   // Phantom P_5
        }

        private Vector3 MakeCranePoint(float angleDegFromBack, float radius, float heightAboveStone)
        {
            float rad = angleDegFromBack * Mathf.Deg2Rad;
            Vector3 radial = (-vistaForward * Mathf.Cos(rad) + vistaRight * Mathf.Sin(rad)) * radius;
            Vector3 pos = craneOrbitCenter + new Vector3(radial.x, 0f, radial.z);
            pos.y = stoneWorldPos.y + heightAboveStone;
            float safeY = SampleGroundHeightSafe(pos) + MinTerrainSafetyClearance;
            if (pos.y < safeY) pos.y = safeY;
            return pos;
        }

        private Vector3 EvaluateCatmullRom5Point(float t01)
        {
            // 4 curve spans across P0..P4 stored at indices 1..5 (with phantoms at 0 and 6)
            float scaled = Mathf.Clamp01(t01) * 4f;
            int seg = Mathf.Min(3, Mathf.FloorToInt(scaled));
            float u = scaled - seg;

            Vector3 p0 = craneControlPoints[seg];
            Vector3 p1 = craneControlPoints[seg + 1];
            Vector3 p2 = craneControlPoints[seg + 2];
            Vector3 p3 = craneControlPoints[seg + 3];
            return CatmullRom(p0, p1, p2, p3, u);
        }

        private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * (
                (2f * p1) +
                (-p0 + p2) * t +
                (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        private float SampleGroundHeightSafe(Vector3 worldPos)
        {
            float groundY;
            if (ctx != null && ctx.openWorldTerrain != null)
            {
                groundY = ctx.SampleGroundHeight(worldPos, false);
            }
            else
            {
                Terrain active = Terrain.activeTerrain;
                if (active != null && active.terrainData != null)
                {
                    groundY = active.SampleHeight(worldPos) + active.transform.position.y;
                }
                else
                {
                    groundY = stoneWorldPos.y;
                }
            }

            // Never dip near Dusk Lake water surface if over west lake basin
            if (ctx != null && ctx.IsOpenWorld &&
                worldPos.x > 28f && worldPos.x < 158f &&
                worldPos.z > 130f && worldPos.z < 270f)
            {
                groundY = Mathf.Max(groundY, OpenWorldWaterLevel);
            }

            return groundY;
        }

        private void ResetSweepMetrics()
        {
            hasLastSweepSample = false;
            lastSampleT01 = -1f;
            lastSampleAzimuthDeg = 0f;
            cumulativeAzimuthSpanDeg = 0f;
            trackedMinGroundClearance = float.PositiveInfinity;
            LastSweepAzimuthSpanDeg = 0f;
            MinSweepGroundClearance = 0f;
        }

        // ------------------------------------------------------------------ Props, Letterbox Overlay & Particles

        private void BuildProps()
        {
            miniGameRoot = new GameObject("MiniGame_SavoringViewpoint");
            if (ctx != null && ctx.stageRoot != null)
            {
                miniGameRoot.transform.SetParent(ctx.stageRoot, true);
            }
            miniGameRoot.transform.position = Vector3.zero;
            miniGameRoot.transform.rotation = Quaternion.identity;

            // Grounded Scenic Overlook Stone
            scenicStoneObj = ArtSlotResolver.InstantiateSlot(
                ctx != null ? ctx.artCatalog : null,
                ArtSlotIds.PropScenicStone,
                miniGameRoot.transform,
                Vector3.zero,
                Quaternion.identity,
                BuildFallbackScenicStone,
                out _);
            scenicStoneObj.name = "SavoringScenicStone";
            scenicStoneObj.transform.position = stoneWorldPos;
            EnsureClickableCollider(scenicStoneObj, 1.8f);

            // Build the 3 scenic savoring anchors in clear view along the Dawn Valley vista
            anchors.Clear();
            CreateSavorAnchor(
                "savor_sunbeam_leaves",
                "阳光叶梢",
                ComputeAnchorWorldPos(vistaForward * 13.0f - vistaRight * 6.0f, 3.2f));
            CreateSavorAnchor(
                "savor_wildflowers",
                "盛开野花",
                ComputeAnchorWorldPos(vistaForward * 10.5f + vistaRight * 5.2f, 1.25f));
            CreateSavorAnchor(
                "savor_great_tree",
                "远处大树",
                ComputeAnchorWorldPos(vistaForward * 19.5f + vistaRight * 0.4f, 4.4f));

            SetAnchorsVisible(false);
        }

        private void BuildCinematicOverlay()
        {
            cinematicCanvasObj = new GameObject("SavoringCinematicOverlayCanvas");
            cinematicCanvasObj.hideFlags = HideFlags.DontSaveInEditor;
            cinematicCanvasObj.transform.SetParent(miniGameRoot.transform, false);

            Canvas canvas = cinematicCanvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 18; // Cleanly below AnimeQuestHudController (24) so HUD cards & dialogue stay crisp

            CanvasScaler scaler = cinematicCanvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // Intentionally NO GraphicRaycaster -> zero pointer blocking!
            letterboxGroup = cinematicCanvasObj.AddComponent<CanvasGroup>();
            letterboxGroup.alpha = 0f;
            letterboxGroup.interactable = false;
            letterboxGroup.blocksRaycasts = false;

            Sprite topBarSprite = CreateSoftLetterboxSprite(fadeFromTop: true);
            Sprite botBarSprite = CreateSoftLetterboxSprite(fadeFromTop: false);
            Sprite bloomSprite = CreateGoldenShutterBloomSprite();

            // 2.35:1 soft letterbox bars (~12.2% top & bottom on 16:9)
            Color barTint = new Color(0.03f, 0.045f, 0.055f, 0.90f);
            CreateOverlayBar(cinematicCanvasObj.transform, "LetterboxTop", new Vector2(0f, 0.878f), new Vector2(1f, 1f), topBarSprite, barTint);
            CreateOverlayBar(cinematicCanvasObj.transform, "LetterboxBottom", new Vector2(0f, 0f), new Vector2(1f, 0.122f), botBarSprite, barTint);

            // Delicate warm-gold cinematic trim lines along the letterbox edge
            Color goldLine = new Color(0.95f, 0.82f, 0.48f, 0.28f);
            CreateOverlayBar(cinematicCanvasObj.transform, "TrimTop", new Vector2(0.08f, 0.878f), new Vector2(0.92f, 0.880f), null, goldLine);
            CreateOverlayBar(cinematicCanvasObj.transform, "TrimBottom", new Vector2(0.08f, 0.120f), new Vector2(0.92f, 0.122f), null, goldLine);

            // Full-screen warm golden shutter-bloom pulse image (alpha=0 at rest)
            GameObject bloomGo = new GameObject("ShutterGoldenBloom", typeof(RectTransform), typeof(Image));
            bloomGo.transform.SetParent(cinematicCanvasObj.transform, false);
            RectTransform brt = bloomGo.GetComponent<RectTransform>();
            brt.anchorMin = Vector2.zero;
            brt.anchorMax = Vector2.one;
            brt.offsetMin = Vector2.zero;
            brt.offsetMax = Vector2.zero;
            shutterBloomImage = bloomGo.GetComponent<Image>();
            shutterBloomImage.sprite = bloomSprite;
            shutterBloomImage.color = new Color(1.00f, 0.90f, 0.62f, 0f);
            shutterBloomImage.raycastTarget = false;

            cinematicCanvasObj.SetActive(false);
        }

        private void BuildPetalSwirlBurst()
        {
            GameObject psGo = new GameObject("SavorPetalSwirlBurst");
            psGo.transform.SetParent(miniGameRoot.transform, false);
            psGo.transform.position = stoneWorldPos + Vector3.up * 1.5f;

            petalBurstSystem = psGo.AddComponent<ParticleSystem>();
            petalBurstSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = petalBurstSystem.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 1.6f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.1f, 2.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.11f, 0.22f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.88f, 0.56f, 0.94f),
                new Color(1.00f, 0.80f, 0.88f, 0.92f));
            main.maxParticles = 96;

            var emission = petalBurstSystem.emission;
            emission.enabled = false;

            var shape = petalBurstSystem.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.85f;

            var vel = petalBurstSystem.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.y = new ParticleSystem.MinMaxCurve(0.7f, 1.8f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.orbitalY = new ParticleSystem.MinMaxCurve(2.4f, 3.8f);
            vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);

            var colOverLife = petalBurstSystem.colorOverLifetime;
            colOverLife.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.96f, 0.78f), 0f),
                    new GradientColorKey(new Color(1.00f, 0.82f, 0.86f), 0.6f),
                    new GradientColorKey(new Color(1.00f, 0.90f, 0.56f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.92f, 0.18f),
                    new GradientAlphaKey(0.75f, 0.72f),
                    new GradientAlphaKey(0f, 1f)
                });
            colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            Texture2D petalTex = CreateSoftPetalTexture();
            Shader psShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (psShader == null) psShader = Shader.Find("Sprites/Default");
            Material pMat = new Material(psShader) { name = "M_SavorPetalSwirl" };
            if (pMat.HasProperty("_BaseMap")) pMat.SetTexture("_BaseMap", petalTex);
            if (pMat.HasProperty("_BaseColor")) pMat.SetColor("_BaseColor", Color.white);
            if (pMat.HasProperty("_Surface")) pMat.SetFloat("_Surface", 1f);
            if (pMat.HasProperty("_Blend")) pMat.SetFloat("_Blend", 0f);
            if (pMat.HasProperty("_SrcBlend")) pMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (pMat.HasProperty("_DstBlend")) pMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (pMat.HasProperty("_ZWrite")) pMat.SetFloat("_ZWrite", 0f);
            pMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            pMat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            pMat.SetOverrideTag("RenderType", "Transparent");
            pMat.renderQueue = (int)RenderQueue.Transparent;
            ownedMaterials.Add(pMat);

            ParticleSystemRenderer pr = petalBurstSystem.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = pMat;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            pr.receiveShadows = false;
        }

        private void EmitPetalSwirlAt(Vector3 worldPos)
        {
            if (petalBurstSystem == null) return;
            petalBurstSystem.transform.position = worldPos;
            petalBurstSystem.Emit(28);
        }

        private void SetCinematicOverlayVisible(bool visible, float alpha)
        {
            if (cinematicCanvasObj == null) return;
            cinematicCanvasObj.SetActive(visible);
            letterboxAlpha = Mathf.Clamp01(alpha);
            if (letterboxGroup != null)
            {
                letterboxGroup.alpha = letterboxAlpha;
            }
            if (!visible && shutterBloomImage != null)
            {
                shutterBloomImage.color = new Color(1.00f, 0.90f, 0.62f, 0f);
            }
        }

        private void TickCinematicOverlay(float dt)
        {
            if (cinematicCanvasObj == null || !cinematicCanvasObj.activeSelf) return;

            float remain = Mathf.Max(0f, SweepDurationSeconds - sweepElapsed);
            float targetLetterbox = (remain < 0.7f) ? Mathf.Clamp01(remain / 0.7f) : 1f;
            letterboxAlpha = Mathf.MoveTowards(letterboxAlpha, targetLetterbox, dt * 1.65f);
            if (letterboxGroup != null)
            {
                letterboxGroup.alpha = letterboxAlpha;
            }

            if (focusZoomElapsed >= 0f)
            {
                focusZoomElapsed += dt;
                float z01 = Mathf.Clamp01(focusZoomElapsed / FocusZoomDuration);
                // Warm golden shutter-bloom flash peaks smoothly at ~22% then softens away gracefully
                float rise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(z01 / 0.22f));
                float decay = Mathf.SmoothStep(1f, 0f, Mathf.Clamp01((z01 - 0.18f) / 0.82f));
                float bloomAlpha = rise * decay * 0.34f;
                if (shutterBloomImage != null)
                {
                    shutterBloomImage.color = new Color(1.00f, 0.90f, 0.62f, bloomAlpha);
                }

                if (focusZoomElapsed >= FocusZoomDuration)
                {
                    focusZoomElapsed = -1f;
                    if (shutterBloomImage != null)
                    {
                        shutterBloomImage.color = new Color(1.00f, 0.90f, 0.62f, 0f);
                    }
                }
            }
        }

        private static void CreateOverlayBar(Transform parent, string barName, Vector2 anchorMin, Vector2 anchorMax, Sprite sprite, Color tint)
        {
            GameObject go = new GameObject(barName, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = tint;
            img.raycastTarget = false;
        }

        private Sprite CreateSoftLetterboxSprite(bool fadeFromTop)
        {
            const int h = 32;
            Texture2D tex = new Texture2D(2, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1);
                // Soft inner feather (~22% edge) while keeping outer letterbox solid
                float edge = fadeFromTop ? v : (1f - v);
                float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(edge / 0.24f));
                Color c = new Color(1f, 1f, 1f, a);
                tex.SetPixel(0, y, c);
                tex.SetPixel(1, y, c);
            }
            tex.Apply();
            ownedTextures.Add(tex);
            Sprite sp = Sprite.Create(tex, new Rect(0, 0, 2, h), new Vector2(0.5f, 0.5f));
            ownedSprites.Add(sp);
            return sp;
        }

        private Sprite CreateGoldenShutterBloomSprite()
        {
            const int sz = 48;
            Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            float half = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float nx = (x - half) / half;
                    float ny = (y - half) / half;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    // Warm sunlit center shimmer + gentle golden vignette glow
                    float centerGlow = Mathf.Pow(Mathf.Clamp01(1f - d * 0.72f), 1.6f) * 0.75f;
                    float rimWarmth = Mathf.SmoothStep(0.35f, 1.15f, d) * 0.45f;
                    float a = Mathf.Clamp01(centerGlow + rimWarmth);
                    tex.SetPixel(x, y, new Color(1f, 0.96f, 0.84f, a));
                }
            }
            tex.Apply();
            ownedTextures.Add(tex);
            Sprite sp = Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f));
            ownedSprites.Add(sp);
            return sp;
        }

        private Texture2D CreateSoftPetalTexture()
        {
            const int sz = 24;
            Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            float half = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                float ny = (y - half) / half;
                for (int x = 0; x < sz; x++)
                {
                    float nx = (x - half) / half;
                    float widthScale = Mathf.Lerp(0.55f, 1.05f, Mathf.Clamp01((ny + 1f) * 0.5f));
                    float ex = nx / Mathf.Max(0.25f, widthScale * 0.68f);
                    float d = Mathf.Sqrt(ex * ex + ny * ny);
                    float a = Mathf.SmoothStep(1f, 0.22f, d);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            ownedTextures.Add(tex);
            return tex;
        }

        private Vector3 ComputeAnchorWorldPos(Vector3 horizontalOffset, float heightAboveGround)
        {
            Vector3 probe = stoneWorldPos + new Vector3(horizontalOffset.x, 0f, horizontalOffset.z);
            float groundY = SampleGroundHeightSafe(probe);
            return new Vector3(probe.x, groundY + heightAboveGround, probe.z);
        }

        private void CreateSavorAnchor(string id, string label, Vector3 worldPos)
        {
            var root = new GameObject("SavorAnchor_" + id);
            root.transform.SetParent(miniGameRoot.transform, true);
            root.transform.position = worldPos;

            var col = root.AddComponent<SphereCollider>();
            col.radius = 2.0f;
            col.isTrigger = true;

            Material orbMat = CreateGlowMaterial("M_SavorOrb_" + id, IdleCyanGold);
            Material ringMat = CreateGlowMaterial("M_SavorRing_" + id, PickedWarmGold);
            Material beamMat = CreateGlowMaterial("M_SavorBeam_" + id, new Color(1.00f, 0.88f, 0.48f, 0.18f));

            var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            orb.name = "FocusOrb";
            orb.transform.SetParent(root.transform, false);
            orb.transform.localScale = Vector3.one * 0.42f;
            SafeDestroy(orb.GetComponent<Collider>());
            Renderer orbRend = orb.GetComponent<Renderer>();
            orbRend.sharedMaterial = orbMat;
            orbRend.shadowCastingMode = ShadowCastingMode.Off;

            var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beam.name = "LightShaft";
            beam.transform.SetParent(root.transform, false);
            beam.transform.localPosition = new Vector3(0f, 0.65f, 0f);
            beam.transform.localScale = new Vector3(0.10f, 1.4f, 0.10f);
            SafeDestroy(beam.GetComponent<Collider>());
            Renderer beamRend = beam.GetComponent<Renderer>();
            beamRend.sharedMaterial = beamMat;
            beamRend.shadowCastingMode = ShadowCastingMode.Off;

            var ringGo = new GameObject("FocusRing");
            ringGo.transform.SetParent(root.transform, false);
            var lr = ringGo.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = 40;
            lr.widthMultiplier = 0.10f;
            lr.sharedMaterial = ringMat;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            for (int i = 0; i < 40; i++)
            {
                float a = i * Mathf.PI * 2f / 40f;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * 1.15f, Mathf.Sin(a) * 1.15f, 0f));
            }

            anchors.Add(new SavorAnchor
            {
                id = id,
                label = label,
                root = root,
                coreOrb = orb.transform,
                haloRing = lr,
                orbRenderer = orbRend,
                beamRenderer = beamRend,
                orbMat = orbMat,
                ringMat = ringMat,
                worldPos = worldPos,
                picked = false,
                pickAnim = 0f
            });
        }

        private void SetAnchorsVisible(bool visible)
        {
            for (int i = 0; i < anchors.Count; i++)
            {
                if (anchors[i].root != null)
                {
                    anchors[i].root.SetActive(visible);
                }
            }
        }

        private void TryPickAnchorByPointer(Vector2 screenPos)
        {
            Camera cam = ctx != null ? ctx.mainCamera : Camera.main;
            if (cam == null) return;

            int bestIdx = -1;
            float bestPixels = 135f;
            for (int i = 0; i < anchors.Count; i++)
            {
                if (anchors[i].picked) continue;
                Vector3 sp = cam.WorldToScreenPoint(anchors[i].worldPos);
                if (sp.z <= 0f) continue;
                float d = Vector2.Distance(screenPos, new Vector2(sp.x, sp.y));
                if (d < bestPixels)
                {
                    bestPixels = d;
                    bestIdx = i;
                }
            }

            if (bestIdx >= 0)
            {
                PickAnchor(bestIdx);
            }
        }

        private bool PickNextUnpickedAnchor()
        {
            for (int i = 0; i < anchors.Count; i++)
            {
                if (!anchors[i].picked)
                {
                    PickAnchor(i);
                    return true;
                }
            }
            return false;
        }

        private void PickAnchor(int index)
        {
            if (index < 0 || index >= anchors.Count) return;
            SavorAnchor anchor = anchors[index];
            if (anchor.picked) return;

            anchor.picked = true;
            anchor.pickAnim = 0.01f;
            pickedCount++;

            // Trigger 0.9s warm slow focus zoom + golden shutter-bloom + petal swirl burst
            focusZoomElapsed = 0f;
            focusZoomTargetPos = anchor.worldPos;
            EmitPetalSwirlAt(anchor.worldPos);

            ApplyAnchorVisual(anchor, animClock);

            Vector3 fromPos = ctx != null && ctx.playerTransform != null
                ? ctx.playerTransform.position + Vector3.up * 1.45f
                : stoneWorldPos + Vector3.up * 1.45f;
            ctx?.vfxRig?.PlayLuminaDraw(fromPos, anchor.worldPos);
            FoliageInteractionBridge.Instance?.TriggerMagicPulse(anchor.worldPos, 11f, 1.35f, 0.85f);
            ctx?.flowerFairy?.Celebrate();
            ctx?.PlaySoftChime?.Invoke();

            ctx?.LogInteraction?.Invoke("minigame_savor_pick", anchor.id, $"{pickedCount}/{TotalAnchors}");
            onAnchorPicked?.Invoke(pickedCount, TotalAnchors, anchor.label);
        }

        private void FinishSavoring()
        {
            if (isCompleted) return;
            isActive = false;
            isCompleted = true;
            focusZoomElapsed = -1f;
            StopScenicMusic();
            SetCinematicOverlayVisible(false, 0f);
            ctx?.cameraController?.ClearCameraOverride();
            ctx?.flowerFairy?.Celebrate();
            ctx?.PlaySoftChime?.Invoke();
            SetAnchorsVisible(false);
            ContextPrompt = "已定格花谷此刻的温暖光影";
            onCompleted?.Invoke();
        }

        private void UpdateCameraSweep(float elapsed)
        {
            float t = Mathf.Clamp01(elapsed / SweepDurationSeconds);
            SweepCameraPose pose = EvaluateSweepPoseAtNormalizedTime(t);
            ctx?.cameraController?.SetCameraOverride(pose.position, pose.rotation, pose.fov);
        }

        private void AnimateAnchors(float dt)
        {
            Camera cam = ctx != null ? ctx.mainCamera : Camera.main;
            for (int i = 0; i < anchors.Count; i++)
            {
                SavorAnchor a = anchors[i];
                if (a.root == null || !a.root.activeSelf) continue;

                if (a.picked && a.pickAnim < 1f)
                {
                    a.pickAnim = Mathf.Min(1f, a.pickAnim + dt * 1.8f);
                }

                float bob = Mathf.Sin(animClock * 2.1f + i * 1.4f) * 0.16f;
                a.root.transform.position = a.worldPos + Vector3.up * bob;

                if (a.haloRing != null && cam != null)
                {
                    a.haloRing.transform.rotation = cam.transform.rotation;
                    float pulse = a.picked
                        ? Mathf.Lerp(1.0f, 1.42f, a.pickAnim)
                        : 0.94f + 0.12f * Mathf.Sin(animClock * 3.0f + i);
                    a.haloRing.transform.localScale = Vector3.one * pulse;
                }

                ApplyAnchorVisual(a, animClock);
            }
        }

        private void ApplyAnchorVisual(SavorAnchor a, float clock)
        {
            Color targetCol = a.picked ? PickedWarmGold : IdleCyanGold;
            float pulse = a.picked ? 1.0f : (0.90f + 0.10f * Mathf.Sin(clock * 3.4f));
            if (a.orbMat != null)
            {
                Color c = new Color(targetCol.r * pulse, targetCol.g * pulse, targetCol.b * pulse, 0.90f);
                if (a.orbMat.HasProperty("_BaseColor")) a.orbMat.SetColor("_BaseColor", c);
                if (a.orbMat.HasProperty("_Color")) a.orbMat.SetColor("_Color", c);
            }
            if (a.ringMat != null)
            {
                Color ringTint = a.picked ? PickedWarmGold : Color.Lerp(PickedWarmGold, IdleCyanGold, 0.62f);
                Color rc = new Color(ringTint.r * pulse, ringTint.g * pulse, ringTint.b * pulse, 0.95f);
                if (a.ringMat.HasProperty("_BaseColor")) a.ringMat.SetColor("_BaseColor", rc);
                if (a.ringMat.HasProperty("_Color")) a.ringMat.SetColor("_Color", rc);
            }
        }

        private string GetNextUnpickedLabel()
        {
            for (int i = 0; i < anchors.Count; i++)
            {
                if (!anchors[i].picked) return anchors[i].label;
            }
            return "此刻美好";
        }

        private void StartScenicMusic()
        {
            if (ctx == null || ctx.scenicMusic == null || !Application.isPlaying) return;
            if (scenicAudio == null)
            {
                scenicAudio = gameObject.AddComponent<AudioSource>();
                scenicAudio.spatialBlend = 0f;
            }
            scenicAudio.clip = ctx.scenicMusic;
            scenicAudio.volume = 0.30f;
            scenicAudio.Play();
        }

        private void StopScenicMusic()
        {
            if (scenicAudio != null)
            {
                scenicAudio.Stop();
            }
        }

        private GameObject BuildFallbackScenicStone(Transform parent)
        {
            var root = new GameObject("ScenicStone_Fallback");
            root.transform.SetParent(parent, false);
            Material stoneMat = ArtSlotResolver.CreateUrpLitMaterial(new Color(0.52f, 0.56f, 0.51f), 0.14f);
            Material goldTrim = ArtSlotResolver.CreateUrpLitMaterial(PickedWarmGold, 0.25f, PickedWarmGold * 1.4f);
            ownedMaterials.Add(stoneMat);
            ownedMaterials.Add(goldTrim);

            var slab = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            slab.transform.SetParent(root.transform, false);
            slab.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            slab.transform.localScale = new Vector3(2.4f, 0.25f, 2.4f);
            slab.GetComponent<Renderer>().sharedMaterial = stoneMat;

            var emblem = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            emblem.transform.SetParent(root.transform, false);
            emblem.transform.localPosition = new Vector3(0f, 0.51f, 0f);
            emblem.transform.localScale = new Vector3(1.1f, 0.03f, 1.1f);
            SafeDestroy(emblem.GetComponent<Collider>());
            emblem.GetComponent<Renderer>().sharedMaterial = goldTrim;
            return root;
        }

        private Material CreateGlowMaterial(string matName, Color color)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            var mat = new Material(shader) { name = matName };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            mat.renderQueue = 3100;
            ownedMaterials.Add(mat);
            return mat;
        }

        private static void EnsureClickableCollider(GameObject go, float radius)
        {
            if (go.GetComponentInChildren<Collider>() == null)
            {
                var sc = go.AddComponent<SphereCollider>();
                sc.radius = radius;
                sc.isTrigger = true;
            }
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        public void Cleanup()
        {
            StopScenicMusic();
            if (scenicAudio != null)
            {
                SafeDestroy(scenicAudio);
                scenicAudio = null;
            }
            if (isActive)
            {
                ctx?.cameraController?.ClearCameraOverride();
            }
            SetCinematicOverlayVisible(false, 0f);
            if (miniGameRoot != null)
            {
                SafeDestroy(miniGameRoot);
                miniGameRoot = null;
            }
            for (int i = 0; i < ownedSprites.Count; i++) SafeDestroy(ownedSprites[i]);
            ownedSprites.Clear();
            for (int i = 0; i < ownedTextures.Count; i++) SafeDestroy(ownedTextures[i]);
            ownedTextures.Clear();
            for (int i = 0; i < ownedMaterials.Count; i++) SafeDestroy(ownedMaterials[i]);
            ownedMaterials.Clear();

            anchors.Clear();
            scenicStoneObj = null;
            cinematicCanvasObj = null;
            letterboxGroup = null;
            shutterBloomImage = null;
            petalBurstSystem = null;
            focusZoomElapsed = -1f;
            isInitialized = false;
            isActive = false;
        }

        private void OnDestroy() => Cleanup();
    }
}
