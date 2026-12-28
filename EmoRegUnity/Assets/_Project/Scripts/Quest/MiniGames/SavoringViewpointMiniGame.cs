using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace EmoReg
{
    /// <summary>
    /// Happy_Maintain Act II Embodied MiniGame: "美好定格" (Savoring Viewpoint).
    /// Launches a gentle 15-second sunlit panoramic camera sweep from the Dawn Valley overlook stone,
    /// revealing 3 clickable glowing savoring anchors (阳光叶梢 / 盛开野花 / 远处大树).
    /// Supports both direct mouse clicks and [E]/[Space] keyboard confirmation with zero failure penalty.
    /// Logs telemetry event `minigame_savor_pick`.
    /// </summary>
    public sealed class SavoringViewpointMiniGame : MonoBehaviour
    {
        public const float SweepDurationSeconds = 15f;
        private const float CompletionLingerSeconds = 0.9f;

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

        private RegulationContext ctx;
        private Vector3 stoneWorldPos;
        private Vector3 vistaForward;
        private Vector3 vistaRight;
        private Action<int, int, string> onAnchorPicked;
        private Action onCompleted;

        private GameObject miniGameRoot;
        private GameObject scenicStoneObj;
        private readonly List<SavorAnchor> anchors = new List<SavorAnchor>();
        private readonly List<Material> ownedMaterials = new List<Material>();
        private AudioSource scenicAudio;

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

            BuildProps();
            isInitialized = true;
            ContextPrompt = "沿花坡前往观景石台";
        }

        public void BeginSavoring()
        {
            if (!isInitialized || isCompleted || isActive) return;
            isActive = true;
            sweepElapsed = 0f;
            lingerTimer = 0f;

            SetAnchorsVisible(true);
            StartScenicMusic();
            ctx?.PlaySoftChime?.Invoke();
            UpdateCameraSweep(0f);
            ContextPrompt = $"点击发光光圈或按 [E] 定格美好（{pickedCount}/{TotalAnchors}）";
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
                    ContextPrompt = "[E] 观景石台 · 开启「美好定格」15 秒慢环景";
                }
                else
                {
                    ContextPrompt = $"登上花坡观景石台 · 距离 {Mathf.CeilToInt(dist)} m";
                }
                return;
            }

            sweepElapsed += deltaTime;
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
            if (active && anchors.Count > 0)
            {
                // Highlight first anchor as picked gold, others pulsing cyan-gold for rich visual contrast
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

        private Vector3 ComputeAnchorWorldPos(Vector3 horizontalOffset, float heightAboveGround)
        {
            Vector3 probe = stoneWorldPos + new Vector3(horizontalOffset.x, 0f, horizontalOffset.z);
            float groundY = ctx != null ? ctx.SampleGroundHeight(probe, false) : stoneWorldPos.y;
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
            float bestPixels = 120f;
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
            StopScenicMusic();
            ctx?.cameraController?.ClearCameraOverride();
            ctx?.flowerFairy?.Celebrate();
            ctx?.PlaySoftChime?.Invoke();
            SetAnchorsVisible(false);
            ContextPrompt = "已定格花谷此刻的温暖光影";
            onCompleted?.Invoke();
        }

        private void UpdateCameraSweep(float elapsed)
        {
            if (ctx == null || ctx.cameraController == null) return;

            float t = Mathf.Clamp01(elapsed / SweepDurationSeconds);
            float sweepAngle = Mathf.Lerp(-16f, 16f, Mathf.SmoothStep(0f, 1f, t));
            Vector3 rotatedBack = Quaternion.Euler(0f, sweepAngle, 0f) * (-vistaForward * 4.5f);
            Vector3 camPos = stoneWorldPos + rotatedBack + Vector3.up * (3.1f + Mathf.Sin(t * Mathf.PI) * 1.2f);
            float minGroundY = ctx.SampleGroundHeight(camPos, false) + 1.8f;
            if (camPos.y < minGroundY) camPos.y = minGroundY;

            Vector3 focusTarget = stoneWorldPos + vistaForward * 14.5f + Vector3.up * 2.8f;
            Quaternion camRot = Quaternion.LookRotation((focusTarget - camPos).normalized);
            ctx.cameraController.SetCameraOverride(camPos, camRot, 56f);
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
            if (miniGameRoot != null)
            {
                SafeDestroy(miniGameRoot);
                miniGameRoot = null;
            }
            for (int i = 0; i < ownedMaterials.Count; i++)
            {
                SafeDestroy(ownedMaterials[i]);
            }
            ownedMaterials.Clear();
            anchors.Clear();
            scenicStoneObj = null;
            isInitialized = false;
            isActive = false;
        }

        private void OnDestroy() => Cleanup();
    }
}
