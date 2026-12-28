using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace EmoReg
{
    /// <summary>
    /// Sad_ToCalm Act III Embodied MiniGame: "此刻感官着陆" (Sensory Grounding).
    /// Set inside the Rain Forest mossy stone shrine clearing (198, y, 318).
    /// Presents 3 glowing somatic/sensory nodes (听雨声渐止 / 看光束落叶 / 感脚下青苔) with gentle camera framing
    /// to softly interrupt rumination and ground attention in the present moment.
    /// Click or press [E]/[Space] to confirm each node with zero failure penalty.
    /// Logs telemetry event `minigame_grounding_focus`.
    /// </summary>
    public sealed class SensoryGroundingMiniGame : MonoBehaviour
    {
        private const float CompletionLingerSeconds = 0.85f;

        private sealed class GroundingNode
        {
            public string id;
            public string label;
            public string sensoryPrompt;
            public GameObject root;
            public LineRenderer ring;
            public Material orbMat;
            public Material ringMat;
            public Vector3 worldPos;
            public Color baseColor;
            public bool confirmed;
            public float confirmAnim;
        }

        public bool IsActive => isActive;
        public bool IsCompleted => isCompleted;
        public bool IsBlockingMovement => isActive;
        public int ConfirmedCount => confirmedCount;
        public int TotalNodes => nodes.Count > 0 ? nodes.Count : 3;
        public float Progress01 => TotalNodes > 0 ? Mathf.Clamp01((float)confirmedCount / TotalNodes) : 1f;
        public string Title => "苔藓石阵 · 此刻感官着陆";
        public string Instruction => isActive
            ? $"轻点发光节点或按 [E] 觉察当下感官（{confirmedCount}/{TotalNodes}）：{GetCurrentFocusPrompt()}"
            : "抵达北端苔藓石阵，按 [E] 开启「此刻感官着陆」";
        public string ContextPrompt { get; private set; } = "";
        public Vector3 ShrineWorldPos => shrineWorldPos;

        private RegulationContext ctx;
        private Vector3 shrineWorldPos;
        private Action<int, int, string> onNodeConfirmed;
        private Action onCompleted;

        private GameObject miniGameRoot;
        private GameObject shrineAltarObj;
        private readonly List<GroundingNode> nodes = new List<GroundingNode>();
        private readonly List<Material> ownedMaterials = new List<Material>();

        private bool isInitialized;
        private bool isActive;
        private bool isCompleted;
        private int confirmedCount;
        private float lingerTimer;
        private float animClock;

        private static readonly Color RainCyan = new Color(0.24f, 0.86f, 0.98f, 0.92f);
        private static readonly Color SunbeamGold = new Color(1.00f, 0.78f, 0.22f, 0.94f);
        private static readonly Color MossEmerald = new Color(0.26f, 0.90f, 0.56f, 0.92f);
        private static readonly Color ConfirmedWarm = new Color(1.00f, 0.82f, 0.30f, 0.96f);

        public void Initialize(
            RegulationContext context,
            Vector3 shrineCenterWorldPos,
            Action<int, int, string> nodeConfirmedCallback = null,
            Action completedCallback = null)
        {
            Cleanup();
            ctx = context;
            shrineWorldPos = shrineCenterWorldPos;
            onNodeConfirmed = nodeConfirmedCallback;
            onCompleted = completedCallback;
            isActive = false;
            isCompleted = false;
            confirmedCount = 0;
            lingerTimer = 0f;
            animClock = 0f;

            BuildShrineAndNodes();
            isInitialized = true;
            ContextPrompt = "前往雨林深处的静心苔藓石阵";
        }

        public void BeginGrounding()
        {
            if (!isInitialized || isCompleted || isActive) return;
            isActive = true;
            lingerTimer = 0f;
            SetNodesVisible(true);
            ctx?.PlaySoftChime?.Invoke();
            UpdateFocusCamera();
            ContextPrompt = $"[E] 或点击光环觉察「{GetCurrentFocusLabel()}」（{confirmedCount}/{TotalNodes}）";
        }

        public void Tick(float deltaTime, bool interactPressed, GameObject clickedObject)
        {
            if (!isInitialized || isCompleted) return;
            animClock += deltaTime;
            AnimateNodes(deltaTime);

            if (!isActive)
            {
                bool clickedShrine = clickedObject != null && shrineAltarObj != null &&
                                     (clickedObject == shrineAltarObj || clickedObject.transform.IsChildOf(shrineAltarObj.transform));
                float dist = ctx != null && ctx.playerTransform != null
                    ? Vector3.Distance(ctx.playerTransform.position, shrineWorldPos)
                    : 0f;

                if (clickedShrine || (dist < 4.8f && interactPressed))
                {
                    BeginGrounding();
                }
                else if (dist < 4.8f)
                {
                    ContextPrompt = "[E] 静心苔藓石阵 · 开启「此刻感官着陆」";
                }
                else
                {
                    ContextPrompt = $"前往北端苔藓石阵 · 距离 {Mathf.CeilToInt(dist)} m";
                }
                return;
            }

            UpdateFocusCamera();

            // 1. Direct raycast click on any sensory node
            if (clickedObject != null)
            {
                for (int i = 0; i < nodes.Count; i++)
                {
                    GroundingNode n = nodes[i];
                    if (!n.confirmed && n.root != null &&
                        (clickedObject == n.root || clickedObject.transform.IsChildOf(n.root.transform)))
                    {
                        ConfirmNode(i);
                        break;
                    }
                }
            }

            // 2. Generous screen-space pointer pick assist
            if (confirmedCount < nodes.Count &&
                Mouse.current != null &&
                Mouse.current.leftButton.wasPressedThisFrame &&
                (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()))
            {
                TryConfirmByPointer(Mouse.current.position.ReadValue());
            }

            // 3. Keyboard [E] / [Space] accessible confirmation
            bool spacePressed = Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
            if ((interactPressed || spacePressed) && confirmedCount < nodes.Count)
            {
                ConfirmNextUnconfirmedNode();
            }

            if (confirmedCount >= nodes.Count)
            {
                lingerTimer += deltaTime;
                ContextPrompt = "三处当下感官已稳稳着陆 · 呼吸渐归平和";
                if (lingerTimer >= CompletionLingerSeconds)
                {
                    FinishGrounding();
                }
                return;
            }

            ContextPrompt = $"[E] 或轻点光环觉察「{GetCurrentFocusLabel()}」（{confirmedCount}/{TotalNodes}）";
        }

        public void ForceAdvanceStepForTest()
        {
            if (!isInitialized || isCompleted) return;
            if (!isActive) BeginGrounding();

            if (!ConfirmNextUnconfirmedNode())
            {
                FinishGrounding();
            }
            else if (confirmedCount >= nodes.Count)
            {
                FinishGrounding();
            }
        }

        public void ApplyShowcaseState(bool active)
        {
            if (!isInitialized) return;
            isActive = active;
            SetNodesVisible(active);
            if (!active || nodes.Count == 0) return;

            // Showcase node 1 (SunbeamGold) confirmed so all 3 sensory colors (Cyan / Gold / Emerald) read distinctly
            int showcaseConfirmedIdx = nodes.Count > 1 ? 1 : 0;
            confirmedCount = 1;
            for (int i = 0; i < nodes.Count; i++)
            {
                bool isConf = i == showcaseConfirmedIdx;
                nodes[i].confirmed = isConf;
                nodes[i].confirmAnim = isConf ? 1f : 0f;
                ApplyNodeVisual(nodes[i], 0.5f);
            }
        }

        private void BuildShrineAndNodes()
        {
            miniGameRoot = new GameObject("MiniGame_SensoryGrounding");
            if (ctx != null && ctx.stageRoot != null)
            {
                miniGameRoot.transform.SetParent(ctx.stageRoot, true);
            }
            miniGameRoot.transform.position = Vector3.zero;
            miniGameRoot.transform.rotation = Quaternion.identity;

            // Grounded shrine stone focus marker
            shrineAltarObj = new GameObject("SensoryShrineCenter");
            shrineAltarObj.transform.SetParent(miniGameRoot.transform, true);
            shrineAltarObj.transform.position = shrineWorldPos;
            var shrineCol = shrineAltarObj.AddComponent<SphereCollider>();
            shrineCol.radius = 2.2f;
            shrineCol.isTrigger = true;

            Material ringMat = CreateTranslucentUnlit("M_ShrineCircleRing", new Color(MossEmerald.r, MossEmerald.g, MossEmerald.b, 0.55f));
            var baseRing = new GameObject("ShrineFloorHalo");
            baseRing.transform.SetParent(shrineAltarObj.transform, false);
            var blr = baseRing.AddComponent<LineRenderer>();
            blr.useWorldSpace = false;
            blr.loop = true;
            blr.positionCount = 48;
            blr.widthMultiplier = 0.06f;
            blr.sharedMaterial = ringMat;
            blr.shadowCastingMode = ShadowCastingMode.Off;
            for (int i = 0; i < 48; i++)
            {
                float a = i * Mathf.PI * 2f / 48f;
                blr.SetPosition(i, new Vector3(Mathf.Cos(a) * 2.5f, 0.14f, Mathf.Sin(a) * 2.5f));
            }

            // 3 sensory nodes placed cleanly in open mossy shrine clearing (100% clear of perimeter boulders, center lantern post & upper-right HUD)
            nodes.Clear();
            CreateSensoryNode(
                "ground_rain_sound",
                "听 · 雨声渐止",
                "静听松针上的雨滴慢慢稀疏，风声变得柔和",
                ComputeGroundedNodePos(new Vector3(-2.0f, 0f, 3.0f), 3.10f),
                RainCyan);

            CreateSensoryNode(
                "ground_light_leaves",
                "看 · 光束落叶",
                "注视暖金光束穿过松林与缓慢飘落的叶片",
                ComputeGroundedNodePos(new Vector3(2.8f, 0f, 4.0f), 2.45f),
                SunbeamGold);

            CreateSensoryNode(
                "ground_moss_feet",
                "感 · 脚下青苔",
                "感受双脚稳稳踏在青苔石地上的踏实支撑",
                ComputeGroundedNodePos(new Vector3(-1.15f, 0f, 1.60f), 0.95f),
                MossEmerald);

            SetNodesVisible(false);
        }

        private Vector3 ComputeGroundedNodePos(Vector3 offset, float heightAboveGround)
        {
            Vector3 probe = shrineWorldPos + offset;
            float gy = ctx != null ? ctx.SampleGroundHeight(probe, false) : shrineWorldPos.y;
            return new Vector3(probe.x, gy + heightAboveGround, probe.z);
        }

        private void CreateSensoryNode(string id, string label, string prompt, Vector3 worldPos, Color tint)
        {
            var root = new GameObject("GroundingNode_" + id);
            root.transform.SetParent(miniGameRoot.transform, true);
            root.transform.position = worldPos;

            var col = root.AddComponent<SphereCollider>();
            col.radius = 1.65f;
            col.isTrigger = true;

            Material orbMat = CreateTranslucentUnlit("M_GroundOrb_" + id, tint);
            Material ringMat = CreateTranslucentUnlit("M_GroundRing_" + id, tint);

            var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            orb.name = "SensoryCore";
            orb.transform.SetParent(root.transform, false);
            orb.transform.localScale = Vector3.one * 0.38f;
            SafeDestroy(orb.GetComponent<Collider>());
            Renderer orbRend = orb.GetComponent<Renderer>();
            orbRend.sharedMaterial = orbMat;
            orbRend.shadowCastingMode = ShadowCastingMode.Off;

            var ringGo = new GameObject("SensoryRing");
            ringGo.transform.SetParent(root.transform, false);
            var lr = ringGo.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = 40;
            lr.widthMultiplier = 0.085f;
            lr.sharedMaterial = ringMat;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            for (int i = 0; i < 40; i++)
            {
                float a = i * Mathf.PI * 2f / 40f;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * 0.78f, Mathf.Sin(a) * 0.78f, 0f));
            }

            nodes.Add(new GroundingNode
            {
                id = id,
                label = label,
                sensoryPrompt = prompt,
                root = root,
                ring = lr,
                orbMat = orbMat,
                ringMat = ringMat,
                worldPos = worldPos,
                baseColor = tint,
                confirmed = false,
                confirmAnim = 0f
            });
        }

        private void TryConfirmByPointer(Vector2 screenPos)
        {
            Camera cam = ctx != null ? ctx.mainCamera : Camera.main;
            if (cam == null) return;

            int best = -1;
            float bestPixels = 125f;
            for (int i = 0; i < nodes.Count; i++)
            {
                if (nodes[i].confirmed) continue;
                Vector3 sp = cam.WorldToScreenPoint(nodes[i].worldPos);
                if (sp.z <= 0f) continue;
                float d = Vector2.Distance(screenPos, new Vector2(sp.x, sp.y));
                if (d < bestPixels)
                {
                    bestPixels = d;
                    best = i;
                }
            }

            if (best >= 0) ConfirmNode(best);
        }

        private bool ConfirmNextUnconfirmedNode()
        {
            for (int i = 0; i < nodes.Count; i++)
            {
                if (!nodes[i].confirmed)
                {
                    ConfirmNode(i);
                    return true;
                }
            }
            return false;
        }

        private void ConfirmNode(int index)
        {
            if (index < 0 || index >= nodes.Count) return;
            GroundingNode n = nodes[index];
            if (n.confirmed) return;

            n.confirmed = true;
            n.confirmAnim = 0.01f;
            confirmedCount++;

            ApplyNodeVisual(n, animClock);

            Vector3 fromPos = ctx != null && ctx.playerTransform != null
                ? ctx.playerTransform.position + Vector3.up * 1.4f
                : shrineWorldPos + Vector3.up * 1.4f;
            ctx?.vfxRig?.PlayLuminaDraw(fromPos, n.worldPos);
            FoliageInteractionBridge.Instance?.TriggerMagicPulse(n.worldPos, 10f, 1.35f, 0.72f);
            ctx?.flowerFairy?.Celebrate();
            ctx?.PlaySoftChime?.Invoke();

            ctx?.LogInteraction?.Invoke("minigame_grounding_focus", n.id, $"{confirmedCount}/{TotalNodes}");
            onNodeConfirmed?.Invoke(confirmedCount, TotalNodes, n.label);
        }

        private void FinishGrounding()
        {
            if (isCompleted) return;
            isActive = false;
            isCompleted = true;
            ctx?.cameraController?.ClearCameraOverride();
            ctx?.flowerFairy?.Celebrate();
            ctx?.PlaySoftChime?.Invoke();
            SetNodesVisible(false);
            ContextPrompt = "此刻感官着陆已完成 · 林间已归清朗";
            onCompleted?.Invoke();
        }

        private void UpdateFocusCamera()
        {
            if (ctx == null || ctx.cameraController == null || nodes.Count == 0) return;

            int focusIdx = FindNextUnconfirmedIndex();
            Vector3 lookTarget = focusIdx >= 0
                ? Vector3.Lerp(shrineWorldPos + Vector3.up * 1.6f, nodes[focusIdx].worldPos, 0.58f)
                : shrineWorldPos + Vector3.up * 1.8f;

            Vector3 camPos = shrineWorldPos + new Vector3(0f, 2.75f, -5.6f);
            float minY = ctx.SampleGroundHeight(camPos, false) + 1.6f;
            if (camPos.y < minY) camPos.y = minY;

            Quaternion camRot = Quaternion.LookRotation((lookTarget - camPos).normalized);
            ctx.cameraController.SetCameraOverride(camPos, camRot, 54f);
        }

        private void AnimateNodes(float dt)
        {
            Camera cam = ctx != null ? ctx.mainCamera : Camera.main;
            for (int i = 0; i < nodes.Count; i++)
            {
                GroundingNode n = nodes[i];
                if (n.root == null || !n.root.activeSelf) continue;
                if (n.confirmed && n.confirmAnim < 1f)
                {
                    n.confirmAnim = Mathf.Min(1f, n.confirmAnim + dt * 1.7f);
                }

                float bob = Mathf.Sin(animClock * 1.8f + i * 1.5f) * 0.12f;
                n.root.transform.position = n.worldPos + Vector3.up * bob;

                if (n.ring != null && cam != null)
                {
                    n.ring.transform.rotation = cam.transform.rotation;
                    float scale = n.confirmed
                        ? Mathf.Lerp(1.0f, 1.38f, n.confirmAnim)
                        : 0.92f + 0.14f * Mathf.Sin(animClock * 2.6f + i);
                    n.ring.transform.localScale = Vector3.one * scale;
                }

                ApplyNodeVisual(n, animClock);
            }
        }

        private void ApplyNodeVisual(GroundingNode n, float clock)
        {
            Color col = n.confirmed ? ConfirmedWarm : n.baseColor;
            float pulse = n.confirmed ? 1.0f : (0.90f + 0.10f * Mathf.Sin(clock * 3.0f));
            if (n.orbMat != null)
            {
                Color c = new Color(col.r * pulse, col.g * pulse, col.b * pulse, 0.88f);
                if (n.orbMat.HasProperty("_BaseColor")) n.orbMat.SetColor("_BaseColor", c);
                if (n.orbMat.HasProperty("_Color")) n.orbMat.SetColor("_Color", c);
            }
            if (n.ringMat != null)
            {
                Color rc = new Color(col.r * pulse, col.g * pulse, col.b * pulse, 0.94f);
                if (n.ringMat.HasProperty("_BaseColor")) n.ringMat.SetColor("_BaseColor", rc);
                if (n.ringMat.HasProperty("_Color")) n.ringMat.SetColor("_Color", rc);
            }
        }

        private void SetNodesVisible(bool visible)
        {
            for (int i = 0; i < nodes.Count; i++)
            {
                if (nodes[i].root != null) nodes[i].root.SetActive(visible);
            }
        }

        private int FindNextUnconfirmedIndex()
        {
            for (int i = 0; i < nodes.Count; i++)
            {
                if (!nodes[i].confirmed) return i;
            }
            return -1;
        }

        private string GetCurrentFocusLabel()
        {
            int idx = FindNextUnconfirmedIndex();
            return idx >= 0 ? nodes[idx].label : "此刻宁静";
        }

        private string GetCurrentFocusPrompt()
        {
            int idx = FindNextUnconfirmedIndex();
            return idx >= 0 ? nodes[idx].sensoryPrompt : "三处感官已全部安稳着陆";
        }

        private Material CreateTranslucentUnlit(string matName, Color color)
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

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        public void Cleanup()
        {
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
            nodes.Clear();
            shrineAltarObj = null;
            isInitialized = false;
            isActive = false;
        }

        private void OnDestroy() => Cleanup();
    }
}
