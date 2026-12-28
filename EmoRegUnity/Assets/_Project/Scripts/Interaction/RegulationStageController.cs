using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace EmoReg
{
    /// <summary>
    /// Scene-level coordinator supporting BOTH the 4 legacy scenes (01..04) AND the 5-region Open World
    /// (05_OpenWorld_SylvaRealm). Preserves 100% of legacy scene behavior while seamlessly orchestrating
    /// region spawning, OpenWorldAtmosphereController, full physics/animation, healing magic, and Wheel UI
    /// when running in Open World mode.
    /// </summary>
    public sealed class RegulationStageController : MonoBehaviour
    {
        public const string OpenWorldSceneName = "05_OpenWorld_SylvaRealm";
        public const float OpenWorldWaterLevel = 12.6f;

        public RegulationPathId defaultScenePath = RegulationPathId.Happy_Maintain;

        public IRegulationKernel ActiveKernel { get; private set; }
        public MainQuestDirector QuestDirector { get; private set; }
        public AnimeQuestHudController QuestHud { get; private set; }
        public FlowerFairyController FlowerFairy { get; private set; }
        public AtmosphereBlender Atmosphere { get; private set; }
        public OpenWorldAtmosphereController OpenWorldAtmosphere { get; private set; }
        public ThirdPersonMotor PlayerMotor { get; private set; }
        public OrbitCameraController OrbitCamera => orbitCam;
        public HeroAnimatorDriver HeroAnimator { get; private set; }
        public EmotionResonanceVfxRig VfxRig { get; private set; }
        public EmotionMagicController MagicController { get; private set; }
        public EmotionResonanceWheelUI WheelUI { get; private set; }
        public bool IsOpenWorldMode { get; private set; }
        public bool IsJournalOpen => QuestHud != null && QuestHud.IsJournalOpen;
        public float TargetDurationSeconds { get; private set; }
        public float ElapsedSeconds { get; private set; }
        public bool IsRunning { get; private set; }

        private bool isPaused;
        public bool IsPaused
        {
            get => isPaused;
            set
            {
                isPaused = value;
                SyncControlAndUiVisibility();
            }
        }

        private SessionContext session;
        private RegulationRouteConfig routeConfig;
        private ArtCatalog artCatalog;
        private Camera mainCam;
        private OrbitCameraController orbitCam;
        private AudioSource sfxSource;
        private AudioClip chimeClip;
        private GameObject openWorldKernelRoot;
        private readonly List<Material> ownedMaterials = new List<Material>();
        private Action onStageFinished;
        private Action<string> onFairyMessage;
        private Action<string, string[], Action<int>> onReflectionRequested;

        public void StartStage(
            SessionContext activeSession,
            RegulationRouteConfig route,
            AppConfigRegistry registry,
            Action<string> fairyMessageCallback,
            Action<string, string[], Action<int>> reflectionCallback,
            Action finishedCallback)
        {
            session = activeSession;
            routeConfig = route;
            artCatalog = registry != null ? registry.artCatalog : null;
            onFairyMessage = fairyMessageCallback;
            onReflectionRequested = reflectionCallback;
            onStageFinished = finishedCallback;

            ElapsedSeconds = 0f;
            TargetDurationSeconds = routeConfig != null ? routeConfig.GetDuration(session.runMode) : 180f;
            session.startUtc = DateTime.UtcNow.ToString("o");
            session.experienceElapsedSeconds = 0f;

            mainCam = Camera.main;
            if (mainCam == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                mainCam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }
            orbitCam = mainCam.GetComponent<OrbitCameraController>();
            if (orbitCam == null) orbitCam = mainCam.gameObject.AddComponent<OrbitCameraController>();

            BuildAudio();

            bool isControl = session.studyGroup == StudyGroup.Control ||
                             (routeConfig != null && routeConfig.pathId == RegulationPathId.Control_FreeRoam);
            RegulationPathId effectivePath = isControl
                ? RegulationPathId.Control_FreeRoam
                : (routeConfig != null ? routeConfig.pathId : defaultScenePath);

            Terrain activeTerrain = Terrain.activeTerrain != null ? Terrain.activeTerrain : FindFirstObjectByType<Terrain>();
            OpenWorldAtmosphereController owAtmosphere = FindFirstObjectByType<OpenWorldAtmosphereController>();
            string loadedSceneName = SceneManager.GetActiveScene().name;
            IsOpenWorldMode = (activeTerrain != null && owAtmosphere != null)
                              || string.Equals(loadedSceneName, OpenWorldSceneName, StringComparison.OrdinalIgnoreCase);

            Transform playerTransform;
            Transform kernelStageRoot;

            if (IsOpenWorldMode)
            {
                OpenWorldAtmosphere = owAtmosphere;
                playerTransform = SetupOpenWorldStage(activeTerrain, owAtmosphere, effectivePath, out kernelStageRoot);
            }
            else
            {
                OpenWorldAtmosphere = null;
                BuildBackdropAndLandmark();
                playerTransform = SpawnPlayerAndFairy();
                if (PlayerMotor != null)
                {
                    PlayerMotor.enableOpenWorldPhysics = false;
                    PlayerMotor.GlideEnabled = false;
                }

                Atmosphere = gameObject.AddComponent<AtmosphereBlender>();
                Atmosphere.Initialize(routeConfig != null ? routeConfig.atmosphere : null, mainCam, null);
                kernelStageRoot = transform;
            }

            if (IsOpenWorldMode)
            {
                CleanupQuestHud();
                if (QuestDirector != null)
                {
                    QuestDirector.Cleanup();
                    SafeDestroy(QuestDirector);
                    QuestDirector = null;
                }

                QuestDirector = gameObject.AddComponent<MainQuestDirector>();
                ActiveKernel = QuestDirector;
                // Attach HUD BEFORE QuestDirector.Initialize so Act I chapter banner & fairy intro dialogue are received cleanly
                BindOpenWorldQuestHud(registry);
            }
            else
            {
                QuestDirector = null;
                CleanupQuestHud();
                ActiveKernel = CreateKernel(isControl ? RegulationKernelType.FreeRoam : routeConfig.kernelType);
            }

            var context = new RegulationContext
            {
                session = session,
                route = routeConfig,
                artCatalog = artCatalog,
                stageRoot = kernelStageRoot,
                playerTransform = playerTransform,
                playerMotor = PlayerMotor,
                cameraController = orbitCam,
                mainCamera = mainCam,
                flowerFairy = FlowerFairy,
                atmosphere = Atmosphere,
                openWorldAtmosphere = IsOpenWorldMode ? OpenWorldAtmosphere : null,
                openWorldTerrain = IsOpenWorldMode ? activeTerrain : null,
                vfxRig = IsOpenWorldMode ? VfxRig : null,
                scenicMusic = registry != null ? registry.scenicMusic : null,
                ShowFairyMessage = IsOpenWorldMode
                    ? (Action<string>)(_ => { })
                    : (msg => onFairyMessage?.Invoke(msg)),
                ShowReflectionModal = (prompt, opts, cb) => onReflectionRequested?.Invoke(prompt, opts, cb),
                LogInteraction = (evType, targetId, detail) => session.LogEvent(evType, targetId, detail, true),
                PlaySoftChime = PlaySoftChime
            };

            ActiveKernel.Initialize(context);

            if (IsOpenWorldMode)
            {
                if (!isControl)
                {
                    BindOpenWorldMagicAndWheel(playerTransform, effectivePath, registry);
                }
                else
                {
                    CleanupMagicAndWheel();
                    var strayMagic = playerTransform.GetComponent<EmotionMagicController>();
                    if (strayMagic != null)
                    {
                        strayMagic.InputBlocked = true;
                        strayMagic.ShutdownEffects();
                    }
                    MagicController = null;
                }
                QuestHud?.ForceRefreshNow();
            }

            session.tasksTotal = ActiveKernel.TotalCount;
            session.tasksCompleted = ActiveKernel.CompletedCount;
            session.LogEvent("scene_enter", routeConfig != null ? routeConfig.sceneName : defaultScenePath.ToString(),
                session.selectedPathId.ToString(), false);

            IsRunning = true;
            SyncControlAndUiVisibility();
        }

        private void Update()
        {
            if (!IsRunning || ActiveKernel == null) return;

            SyncControlAndUiVisibility();
            if (isPaused) return;

            Keyboard kb = Keyboard.current;

            // Open-World exclusive shortcuts: [Tab] Journey Journal & [Q] Wayfinding Pulse (strictly disabled in Control_FreeRoam)
            if (IsOpenWorldMode && QuestDirector != null && !QuestDirector.IsControlMode && kb != null)
            {
                if (kb.tabKey.wasPressedThisFrame)
                {
                    if (IsJournalOpen || !QuestDirector.IsBlockingMovement)
                    {
                        QuestHud?.ToggleJournal();
                        SyncControlAndUiVisibility();
                    }
                }
                else if (kb.qKey.wasPressedThisFrame && !IsJournalOpen && !QuestDirector.IsBlockingMovement)
                {
                    QuestDirector.TriggerWayfindingPulse();
                }
            }

            if (IsJournalOpen)
            {
                return;
            }

            float dt = Time.deltaTime;
            ElapsedSeconds += dt;
            session.experienceElapsedSeconds = ElapsedSeconds;

            bool interactPressed = kb != null && kb.eKey.wasPressedThisFrame;
            GameObject clicked = DetectMouseClickTarget();

            ActiveKernel.Tick(dt, interactPressed, clicked);
            session.tasksCompleted = ActiveKernel.CompletedCount;
            session.tasksTotal = ActiveKernel.TotalCount;

            if (IsOpenWorldMode && QuestDirector != null)
            {
                // Dual-track pacing: NEVER auto-cut Formal mode at 180s; auto-conclude only at hard max duration (480s).
                // Once QuestDirector.IsReadyForPostTestInvite becomes true (4 acts + >=180s Formal, or anytime Demo),
                // the player can finish gracefully via the gentle top-right invite button.
                if (QuestDirector.HasReachedHardMaxDuration)
                {
                    CompleteStage("hard_max_reached");
                }
            }
            else if (ElapsedSeconds >= TargetDurationSeconds)
            {
                // Legacy 01-04 scenes retain exact original fixed timer behavior
                CompleteStage("timer_reached");
            }
        }

        public void CompleteStage(string reason = "user_finished")
        {
            if (!IsRunning) return;
            IsRunning = false;
            isPaused = false;
            session.endUtc = DateTime.UtcNow.ToString("o");
            session.experienceElapsedSeconds = ElapsedSeconds;
            if (ActiveKernel != null)
            {
                session.tasksCompleted = ActiveKernel.CompletedCount;
                session.tasksTotal = ActiveKernel.TotalCount;
            }
            session.LogEvent("scene_exit", routeConfig != null ? routeConfig.sceneName : "", reason, false);
            CleanupQuestHud();
            CleanupMagicAndWheel();
            SyncControlAndUiVisibility();
            ActiveKernel?.Cleanup();
            onStageFinished?.Invoke();
        }

        private GameObject DetectMouseClickTarget()
        {
            if (mainCam == null || Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame)
            {
                return null;
            }

            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                return null;
            }

            Ray ray = mainCam.ScreenPointToRay(Mouse.current.position.ReadValue());
            if (Physics.Raycast(ray, out RaycastHit hit, 45f, ~0, QueryTriggerInteraction.Collide))
            {
                return hit.collider != null ? hit.collider.gameObject : null;
            }
            return null;
        }

        private void SyncControlAndUiVisibility()
        {
            bool isControlMode = QuestDirector != null && QuestDirector.IsControlMode;
            bool kernelBlocked = ActiveKernel != null && ActiveKernel.IsBlockingMovement;
            bool journalBlocked = IsJournalOpen;
            bool blocked = !IsRunning || isPaused || kernelBlocked || journalBlocked;
            if (PlayerMotor != null) PlayerMotor.InputBlocked = blocked;
            if (orbitCam != null)
            {
                orbitCam.InputBlocked = blocked;
                if (blocked)
                {
                    orbitCam.SetDynamicFovBoost(0f);
                }
            }
            if (MagicController != null) MagicController.InputBlocked = blocked || isControlMode;
            if (WheelUI != null) WheelUI.SetVisible(IsRunning && !blocked && !isControlMode);
            if (QuestHud != null)
            {
                if (isPaused && IsJournalOpen)
                {
                    QuestHud.SetJournalOpen(false);
                }
                QuestHud.SetHudVisible(IsRunning && !isPaused);
            }
        }

        private Transform SetupOpenWorldStage(
            Terrain terrain,
            OpenWorldAtmosphereController owAtmosphere,
            RegulationPathId effectivePath,
            out Transform kernelStageRoot)
        {
            GetOpenWorldRegionSpawn(effectivePath, out Vector2 spawnXZ, out Vector2 lookTargetXZ);
            bool preferDeck = effectivePath == RegulationPathId.Happy_CalmDown;
            float groundY = SampleOpenWorldGroundHeight(terrain, spawnXZ, preferDeck);
            Vector3 spawnPos = new Vector3(spawnXZ.x, groundY, spawnXZ.y);

            Vector2 lookDelta = lookTargetXZ - spawnXZ;
            float facingYaw = lookDelta.sqrMagnitude > 0.001f
                ? Mathf.Atan2(lookDelta.x, lookDelta.y) * Mathf.Rad2Deg
                : 0f;
            Quaternion spawnRot = Quaternion.Euler(0f, facingYaw, 0f);

            openWorldKernelRoot = new GameObject("OpenWorldKernelAnchor_" + effectivePath);
            openWorldKernelRoot.transform.SetParent(transform, false);
            openWorldKernelRoot.transform.SetPositionAndRotation(spawnPos, spawnRot);
            kernelStageRoot = openWorldKernelRoot.transform;

            // Reuse existing Hero_Placeholder from 05_OpenWorld_SylvaRealm or spawn cleanly if absent
            GameObject playerGo = GameObject.Find("Hero_Placeholder");
            if (playerGo == null)
            {
                playerGo = new GameObject("PlayerRig");
                ArtSlotResolver.InstantiateSlot(
                    artCatalog,
                    ArtSlotIds.CharacterPlayer,
                    playerGo.transform,
                    Vector3.zero,
                    Quaternion.identity,
                    BuildMinimalTravelerFallback,
                    out _);
            }

            var cc = playerGo.GetComponent<CharacterController>();
            if (cc == null)
            {
                cc = playerGo.AddComponent<CharacterController>();
                cc.height = 1.65f;
                cc.radius = 0.34f;
                cc.center = new Vector3(0f, 0.84f, 0f);
                cc.stepOffset = 0.45f;
                cc.slopeLimit = 45f;
            }

            // Disable CharacterController around teleport so Unity does not revert position
            cc.enabled = false;
            playerGo.transform.SetPositionAndRotation(spawnPos + Vector3.up * 0.08f, spawnRot);
            Physics.SyncTransforms();
            cc.enabled = true;

            PlayerMotor = playerGo.GetComponent<ThirdPersonMotor>();
            if (PlayerMotor == null) PlayerMotor = playerGo.AddComponent<ThirdPersonMotor>();
            PlayerMotor.enableOpenWorldPhysics = true;
            PlayerMotor.waterLevel = OpenWorldWaterLevel;
            PlayerMotor.GlideEnabled = true;
            PlayerMotor.BindCamera(orbitCam);

            orbitCam.SetTarget(playerGo.transform, facingYaw);

            HeroAnimator = playerGo.GetComponent<HeroAnimatorDriver>();
            if (HeroAnimator == null) HeroAnimator = playerGo.GetComponentInChildren<HeroAnimatorDriver>(true);
            if (HeroAnimator == null) HeroAnimator = playerGo.AddComponent<HeroAnimatorDriver>();
            HeroAnimator.Bind(PlayerMotor, null);

            FlowerFairy = FindFirstObjectByType<FlowerFairyController>();
            Vector3 fairyStart = spawnPos + spawnRot * new Vector3(1.15f, 1.75f, 0.75f);
            if (FlowerFairy == null)
            {
                var fairyGo = new GameObject("FlowerFairyCompanion");
                FlowerFairy = fairyGo.AddComponent<FlowerFairyController>();
                FlowerFairy.Initialize(artCatalog, fairyStart, FairyBehaviorMode.FollowPlayer);
            }
            else
            {
                FlowerFairy.EnsureInitialized(artCatalog, fairyStart, FairyBehaviorMode.FollowPlayer);
            }
            FlowerFairy.SetFollowTarget(playerGo.transform);

            FoliageInteractionBridge foliageBridge = FoliageInteractionBridge.Instance != null
                ? FoliageInteractionBridge.Instance
                : FindFirstObjectByType<FoliageInteractionBridge>();
            if (foliageBridge == null)
            {
                foliageBridge = gameObject.AddComponent<FoliageInteractionBridge>();
            }
            foliageBridge.playerTransform = playerGo.transform;

            VfxRig = playerGo.GetComponent<EmotionResonanceVfxRig>();
            if (VfxRig == null) VfxRig = FindFirstObjectByType<EmotionResonanceVfxRig>();
            if (VfxRig == null) VfxRig = playerGo.AddComponent<EmotionResonanceVfxRig>();
            VfxRig.Initialize(playerGo.transform, HeroAnimator != null ? HeroAnimator.StaffTipAnchor : null);

            if (owAtmosphere != null)
            {
                owAtmosphere.followTarget = playerGo.transform;
                float startProgress = effectivePath == RegulationPathId.Control_FreeRoam ? 0.5f : 0f;
                owAtmosphere.SetRegulationOverride(effectivePath, startProgress);
            }

            return playerGo.transform;
        }

        private void BindOpenWorldQuestHud(AppConfigRegistry registry)
        {
            CleanupQuestHud();
            var hudGo = new GameObject("AnimeQuestHudController");
            hudGo.transform.SetParent(transform, false);
            QuestHud = hudGo.AddComponent<AnimeQuestHudController>();
            QuestHud.Initialize(
                registry != null ? registry.chineseFont : null,
                QuestDirector,
                mainCam,
                session,
                () => CompleteStage("ready_finish"),
                SyncControlAndUiVisibility);
        }

        private void CleanupQuestHud()
        {
            if (QuestHud != null)
            {
                QuestHud.SetHudVisible(false);
                SafeDestroy(QuestHud.gameObject);
                QuestHud = null;
            }
        }

        private void BindOpenWorldMagicAndWheel(Transform playerTransform, RegulationPathId effectivePath, AppConfigRegistry registry)
        {
            MagicController = playerTransform.GetComponent<EmotionMagicController>();
            if (MagicController == null) MagicController = gameObject.AddComponent<EmotionMagicController>();
            MagicController.Initialize(
                playerTransform,
                PlayerMotor,
                HeroAnimator,
                VfxRig,
                FlowerFairy,
                ActiveKernel,
                (evType, targetId, detail) => session.LogEvent(evType, targetId, detail, true),
                PlaySoftChime,
                effectivePath);
            if (QuestDirector != null)
            {
                MagicController.SetMainQuestDirector(QuestDirector);
            }

            CleanupWheelUI();
            var wheelGo = new GameObject("EmotionResonanceWheelUI");
            wheelGo.transform.SetParent(transform, false);
            WheelUI = wheelGo.AddComponent<EmotionResonanceWheelUI>();
            WheelUI.Initialize(registry != null ? registry.chineseFont : null, MagicController);
        }

        private void CleanupMagicAndWheel()
        {
            if (MagicController != null)
            {
                MagicController.InputBlocked = true;
                MagicController.ShutdownEffects();
            }
            CleanupWheelUI();
        }

        private void CleanupWheelUI()
        {
            if (WheelUI != null)
            {
                WheelUI.SetVisible(false);
                if (Application.isPlaying) Destroy(WheelUI.gameObject);
                else DestroyImmediate(WheelUI.gameObject);
                WheelUI = null;
            }
        }

        public static void GetOpenWorldRegionSpawn(RegulationPathId pathId, out Vector2 spawnXZ, out Vector2 lookTargetXZ)
        {
            switch (pathId)
            {
                case RegulationPathId.Happy_Maintain:
                    spawnXZ = new Vector2(198f, 118f);
                    lookTargetXZ = new Vector2(196f, 96f);
                    break;
                case RegulationPathId.Happy_CalmDown:
                    spawnXZ = new Vector2(134f, 200f);
                    lookTargetXZ = new Vector2(116f, 200f);
                    break;
                case RegulationPathId.Sad_ToCalm:
                    spawnXZ = new Vector2(198f, 286f);
                    lookTargetXZ = new Vector2(198f, 318f);
                    break;
                case RegulationPathId.Sad_ToPositive:
                    spawnXZ = new Vector2(284f, 204f);
                    lookTargetXZ = new Vector2(344f, 204f);
                    break;
                default:
                    spawnXZ = new Vector2(200f, 190f);
                    lookTargetXZ = new Vector2(200f, 208f);
                    break;
            }
        }

        public static float SampleOpenWorldGroundHeight(Terrain terrain, Vector2 xz, bool preferWalkableDeck = false)
        {
            float terrainY = terrain != null
                ? terrain.SampleHeight(new Vector3(xz.x, 0f, xz.y)) + terrain.transform.position.y
                : 0f;
            if (!preferWalkableDeck) return terrainY;

            float castStartY = Mathf.Max(terrainY, OpenWorldWaterLevel + 2.5f) + 4f;
            RaycastHit[] hits = Physics.RaycastAll(
                new Vector3(xz.x, castStartY, xz.y),
                Vector3.down,
                14f,
                ~0,
                QueryTriggerInteraction.Ignore);

            float bestY = terrainY;
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].collider == null) continue;
                if (hits[i].normal.y >= 0.7f && hits[i].point.y > bestY && hits[i].point.y <= OpenWorldWaterLevel + 3.0f)
                {
                    bestY = hits[i].point.y;
                }
            }

            if (bestY < OpenWorldWaterLevel + 0.45f &&
                xz.x >= 109f && xz.x <= 139f &&
                xz.y >= 196f && xz.y <= 204f)
            {
                bestY = OpenWorldWaterLevel + 0.72f;
            }

            return bestY;
        }

        private IRegulationKernel CreateKernel(RegulationKernelType kind) => kind switch
        {
            RegulationKernelType.CollectibleMote => gameObject.AddComponent<CollectibleMoteKernel>(),
            RegulationKernelType.FairyBreath => gameObject.AddComponent<FairyBreathKernel>(),
            RegulationKernelType.FogClear => gameObject.AddComponent<FogClearKernel>(),
            RegulationKernelType.LightAwaken => gameObject.AddComponent<LightAwakenKernel>(),
            _ => gameObject.AddComponent<FreeRoamControlKernel>()
        };

        private Transform SpawnPlayerAndFairy()
        {
            var playerGo = new GameObject("PlayerRig");
            playerGo.transform.position = new Vector3(0f, 0.1f, 0f);
            var cc = playerGo.AddComponent<CharacterController>();
            cc.height = 1.65f;
            cc.radius = 0.34f;
            cc.center = new Vector3(0f, 0.84f, 0f);

            ArtSlotResolver.InstantiateSlot(
                artCatalog,
                ArtSlotIds.CharacterPlayer,
                playerGo.transform,
                Vector3.zero,
                Quaternion.identity,
                BuildMinimalTravelerFallback,
                out _);

            PlayerMotor = playerGo.AddComponent<ThirdPersonMotor>();
            PlayerMotor.BindCamera(orbitCam);
            orbitCam.SetTarget(playerGo.transform, 0f);

            HeroAnimator = playerGo.GetComponentInChildren<HeroAnimatorDriver>(true);
            if (HeroAnimator != null)
            {
                HeroAnimator.Bind(PlayerMotor, null);
            }

            var fairyGo = new GameObject("FlowerFairyCompanion");
            FlowerFairy = fairyGo.AddComponent<FlowerFairyController>();
            FlowerFairy.Initialize(artCatalog, playerGo.transform.position + new Vector3(1.1f, 1.75f, 0.8f), FairyBehaviorMode.FollowPlayer);
            FlowerFairy.SetFollowTarget(playerGo.transform);

            return playerGo.transform;
        }

        private void BuildBackdropAndLandmark()
        {
            AtmosphereProfile atmo = routeConfig != null ? routeConfig.atmosphere : null;
            Color groundCol = atmo != null ? atmo.groundColor : new Color(0.28f, 0.45f, 0.30f);
            Color pathCol = atmo != null ? atmo.pathColor : new Color(0.65f, 0.60f, 0.48f);
            Color treeA = atmo != null ? atmo.foliagePrimaryColor : new Color(0.22f, 0.48f, 0.32f);
            Color treeB = atmo != null ? atmo.foliageSecondaryColor : new Color(0.32f, 0.56f, 0.34f);

            Material groundMat = OwnMat(groundCol, 0.08f);
            Material pathMat = OwnMat(pathCol, 0.12f);
            Material trunkMat = OwnMat(new Color(0.32f, 0.24f, 0.17f), 0.1f);
            Material leafMatA = OwnMat(treeA, 0.12f);
            Material leafMatB = OwnMat(treeB, 0.12f);

            var envRoot = new GameObject("StylizedEnvironmentBackdrop");
            envRoot.transform.SetParent(transform, false);

            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "GroundSurface";
            ground.transform.SetParent(envRoot.transform, false);
            ground.transform.localPosition = new Vector3(0f, -0.5f, 10f);
            ground.transform.localScale = new Vector3(90f, 1f, 90f);
            ground.GetComponent<Renderer>().sharedMaterial = groundMat;

            var walkway = GameObject.CreatePrimitive(PrimitiveType.Cube);
            walkway.name = "CentralWalkway";
            walkway.transform.SetParent(envRoot.transform, false);
            walkway.transform.localPosition = new Vector3(0f, 0.02f, 10f);
            walkway.transform.localScale = new Vector3(3.2f, 0.04f, 26f);
            Destroy(walkway.GetComponent<Collider>());
            walkway.GetComponent<Renderer>().sharedMaterial = pathMat;

            if (atmo != null && atmo.includeWaterPlane)
            {
                var water = GameObject.CreatePrimitive(PrimitiveType.Plane);
                water.name = "QuietLakeWater";
                water.transform.SetParent(envRoot.transform, false);
                water.transform.localPosition = new Vector3(0f, -0.05f, 26f);
                water.transform.localScale = new Vector3(9f, 1f, 5.5f);
                Destroy(water.GetComponent<Collider>());
                Shader waterShader = Shader.Find("UniEmoReg/QuietWater");
                Material waterMat = waterShader != null ? new Material(waterShader) : ArtSlotResolver.CreateUrpLitMaterial(atmo.waterShallowColor, 0.7f);
                if (waterMat.HasProperty("_Shallow")) waterMat.SetColor("_Shallow", atmo.waterShallowColor);
                if (waterMat.HasProperty("_Deep")) waterMat.SetColor("_Deep", atmo.waterDeepColor);
                ownedMaterials.Add(waterMat);
                water.GetComponent<Renderer>().sharedMaterial = waterMat;
            }

            var rng = new System.Random((int)(routeConfig != null ? routeConfig.pathId : defaultScenePath) * 313 + 77);
            for (int i = 0; i < 42; i++)
            {
                float angle = i * 2.39996f;
                float radius = 14f + (float)rng.NextDouble() * 20f;
                float x = Mathf.Cos(angle) * radius;
                float z = Mathf.Sin(angle) * radius + 10f;
                if (Mathf.Abs(x) < 4.5f && z > -2f && z < 22f) continue;
                if (atmo != null && atmo.includeWaterPlane && z > 15f) continue;

                float h = 3.2f + (float)rng.NextDouble() * 3.0f;
                var tree = new GameObject("StylizedTree_" + i);
                tree.transform.SetParent(envRoot.transform, false);
                tree.transform.localPosition = new Vector3(x, 0f, z);

                var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                trunk.transform.SetParent(tree.transform, false);
                trunk.transform.localPosition = new Vector3(0f, h * 0.45f, 0f);
                trunk.transform.localScale = new Vector3(0.42f, h * 0.45f, 0.42f);
                trunk.GetComponent<Renderer>().sharedMaterial = trunkMat;

                var canopy = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                canopy.transform.SetParent(tree.transform, false);
                canopy.transform.localPosition = new Vector3(0f, h * 0.95f, 0f);
                canopy.transform.localScale = new Vector3(2.8f, 2.4f, 2.8f);
                Destroy(canopy.GetComponent<Collider>());
                canopy.GetComponent<Renderer>().sharedMaterial = i % 2 == 0 ? leafMatA : leafMatB;
            }

            string landmarkSlot = routeConfig != null ? routeConfig.landmarkSlotId : ArtSlotIds.LandmarkDawnValley;
            ArtSlotResolver.InstantiateSlot(
                artCatalog,
                landmarkSlot,
                envRoot.transform,
                new Vector3(0f, 0f, 20.5f),
                Quaternion.identity,
                parent => BuildFallbackLandmark(parent, routeConfig != null ? routeConfig.accentColor : Color.white),
                out _);
        }

        private GameObject BuildFallbackLandmark(Transform parent, Color accent)
        {
            var root = new GameObject("HeroLandmark_ProceduralFallback");
            root.transform.SetParent(parent, false);
            Material stone = OwnMat(new Color(0.45f, 0.47f, 0.46f), 0.14f);
            Material glow = ArtSlotResolver.CreateUrpLitMaterial(accent, 0.2f, accent * 1.4f);
            ownedMaterials.Add(glow);

            var left = GameObject.CreatePrimitive(PrimitiveType.Cube);
            left.transform.SetParent(root.transform, false);
            left.transform.localPosition = new Vector3(-2.4f, 2.1f, 0f);
            left.transform.localScale = new Vector3(0.65f, 4.2f, 0.65f);
            left.GetComponent<Renderer>().sharedMaterial = stone;

            var right = GameObject.CreatePrimitive(PrimitiveType.Cube);
            right.transform.SetParent(root.transform, false);
            right.transform.localPosition = new Vector3(2.4f, 2.1f, 0f);
            right.transform.localScale = new Vector3(0.65f, 4.2f, 0.65f);
            right.GetComponent<Renderer>().sharedMaterial = stone;

            var arch = GameObject.CreatePrimitive(PrimitiveType.Cube);
            arch.transform.SetParent(root.transform, false);
            arch.transform.localPosition = new Vector3(0f, 4.35f, 0f);
            arch.transform.localScale = new Vector3(5.8f, 0.55f, 0.85f);
            arch.GetComponent<Renderer>().sharedMaterial = glow;
            return root;
        }

        private GameObject BuildMinimalTravelerFallback(Transform parent)
        {
            var root = new GameObject("Traveler_ProceduralFallback");
            root.transform.SetParent(parent, false);
            Material cloak = OwnMat(new Color(0.18f, 0.40f, 0.36f), 0.15f);
            Material skin = OwnMat(new Color(0.96f, 0.86f, 0.77f), 0.12f);

            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.68f, 0f);
            body.transform.localScale = new Vector3(0.48f, 0.52f, 0.42f);
            Destroy(body.GetComponent<Collider>());
            body.GetComponent<Renderer>().sharedMaterial = cloak;

            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.transform.SetParent(root.transform, false);
            head.transform.localPosition = new Vector3(0f, 1.38f, 0f);
            head.transform.localScale = Vector3.one * 0.34f;
            Destroy(head.GetComponent<Collider>());
            head.GetComponent<Renderer>().sharedMaterial = skin;
            return root;
        }

        private void BuildAudio()
        {
            if (sfxSource == null) sfxSource = GetComponent<AudioSource>();
            if (sfxSource == null) sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.spatialBlend = 0f;
            sfxSource.volume = 0.22f;

            if (chimeClip != null) return;
            const int samples = 11025;
            float[] wave = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / 44100f;
                wave[i] = (Mathf.Sin(2f * Mathf.PI * 660f * t) + 0.35f * Mathf.Sin(2f * Mathf.PI * 990f * t))
                          * 0.25f * Mathf.Exp(-t * 9f) * Mathf.Min(1f, t * 80f);
            }
            chimeClip = AudioClip.Create("SoftChime", samples, 1, 44100, false);
            chimeClip.SetData(wave, 0);
        }

        private void PlaySoftChime()
        {
            if (sfxSource != null && chimeClip != null) sfxSource.PlayOneShot(chimeClip);
        }

        private Material OwnMat(Color color, float smoothness)
        {
            Material m = ArtSlotResolver.CreateUrpLitMaterial(color, smoothness);
            ownedMaterials.Add(m);
            return m;
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        private void OnDestroy()
        {
            CleanupQuestHud();
            CleanupMagicAndWheel();
            if (QuestDirector != null)
            {
                QuestDirector.Cleanup();
                QuestDirector = null;
            }
            if (openWorldKernelRoot != null)
            {
                SafeDestroy(openWorldKernelRoot);
                openWorldKernelRoot = null;
            }
            SafeDestroy(chimeClip);
            chimeClip = null;
            foreach (Material m in ownedMaterials) SafeDestroy(m);
            ownedMaterials.Clear();
        }
    }
}
