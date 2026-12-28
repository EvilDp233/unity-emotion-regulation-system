using System.Collections.Generic;
using UnityEngine;

namespace EmoReg
{
    /// <summary>
    /// H1 (Happy -> Maintain Positive): Collect 6 warm dawn motes + optional 15s scenic sweep + memory lantern reflection.
    /// </summary>
    public sealed class CollectibleMoteKernel : MonoBehaviour, IRegulationKernel
    {
        private RegulationContext ctx;
        private readonly List<GameObject> motes = new List<GameObject>();
        private readonly List<Material> ownedMaterials = new List<Material>();
        private Transform lanternAnchor;
        private Transform scenicStoneAnchor;
        private int collectedCount;
        private bool reflectionOpened;
        private bool reflectionDone;
        private bool scenicActive;
        private float scenicElapsed;
        private AudioSource scenicAudio;
        private int totalSteps;

        public string ObjectiveTitle => IsCompleted
            ? "晨曦花谷 · 微光已收齐"
            : (collectedCount < motes.Count ? "拾回晨曦微光" : "在记忆花灯留住美好");

        public string ObjectiveDetail => IsCompleted
            ? "你可以继续在花谷漫步，或等待本阶段结束进入后测。"
            : (collectedCount < motes.Count
                ? $"沿花径收集 {motes.Count} 枚晨光微光（靠近按 E 或鼠标点击）。"
                : "前往发光的记忆花灯，按 E 选择一份想留住的愉悦感受。");

        public string ContextPrompt { get; private set; } = "";
        public float Progress => totalSteps > 0 ? Mathf.Clamp01((float)CompletedCount / totalSteps) : 1f;
        public int CompletedCount => collectedCount + (reflectionDone ? 1 : 0);
        public int TotalCount => totalSteps;
        public bool IsCompleted => collectedCount >= motes.Count && (!ctx.route.includeReflectionChoice || reflectionDone);
        public bool IsBlockingMovement => scenicActive || reflectionOpened;
        public Transform ActiveWaypoint => FindNextTarget();

        public void Initialize(RegulationContext context)
        {
            ctx = context;
            int moteCount = Mathf.Max(3, ctx.route.targetTaskCount);
            totalSteps = moteCount + (ctx.route.includeReflectionChoice ? 1 : 0);
            collectedCount = 0;
            reflectionDone = false;
            reflectionOpened = false;

            for (int i = 0; i < moteCount; i++)
            {
                float angle = (i + 0.5f) * Mathf.PI * 1.4f / moteCount - Mathf.PI * 0.7f;
                float radius = 7.5f + (i % 2) * 3.8f;
                Vector3 rawPos = new Vector3(Mathf.Sin(angle) * radius, 1.15f, Mathf.Cos(angle) * radius + 4.5f);
                Vector3 pos = ctx.ResolveSpawnLocalPosition(rawPos, 1.15f);

                GameObject mote = ArtSlotResolver.InstantiateSlot(
                    ctx.artCatalog,
                    ArtSlotIds.PropGlowMote,
                    ctx.stageRoot,
                    pos,
                    Quaternion.identity,
                    parent => BuildFallbackMote(parent, ctx.route.accentColor),
                    out _);
                mote.name = "GlowMote_" + (i + 1);
                EnsureClickableCollider(mote, 0.7f);
                motes.Add(mote);
            }

            Vector3 lanternPos = ctx.ResolveSpawnLocalPosition(new Vector3(0f, 0f, 15.5f), 0f);
            GameObject lantern = ArtSlotResolver.InstantiateSlot(
                ctx.artCatalog,
                ArtSlotIds.PropMemoryLantern,
                ctx.stageRoot,
                lanternPos,
                Quaternion.identity,
                parent => BuildFallbackLantern(parent, ctx.route.accentColor),
                out _);
            lantern.name = "MemoryLantern";
            lanternAnchor = lantern.transform;

            if (ctx.route.enableScenicOrbitOption)
            {
                Vector3 stonePos = ctx.ResolveSpawnLocalPosition(new Vector3(-6.8f, 0f, 9.5f), 0f);
                GameObject stone = ArtSlotResolver.InstantiateSlot(
                    ctx.artCatalog,
                    ArtSlotIds.PropScenicStone,
                    ctx.stageRoot,
                    stonePos,
                    Quaternion.identity,
                    BuildFallbackScenicStone,
                    out _);
                stone.name = "ScenicStone";
                scenicStoneAnchor = stone.transform;
            }

            ctx.ShowFairyMessage?.Invoke(ctx.route.entryGuideLine);
        }

        public void Tick(float deltaTime, bool interactPressed, GameObject clickedObject)
        {
            for (int i = 0; i < motes.Count; i++)
            {
                if (motes[i] != null && motes[i].activeSelf)
                {
                    motes[i].transform.Rotate(0f, deltaTime * 55f, 0f);
                }
            }

            if (scenicActive)
            {
                TickScenicOrbit(deltaTime, interactPressed);
                return;
            }

            if (reflectionOpened)
            {
                ContextPrompt = "请选择想留住的一份愉悦感受";
                return;
            }

            if (clickedObject != null)
            {
                for (int i = 0; i < motes.Count; i++)
                {
                    if (motes[i] != null && motes[i].activeSelf &&
                        (clickedObject == motes[i] || clickedObject.transform.IsChildOf(motes[i].transform)))
                    {
                        CollectMote(i);
                        return;
                    }
                }
            }

            if (scenicStoneAnchor != null &&
                Vector3.Distance(ctx.playerTransform.position, scenicStoneAnchor.position) < 3.0f)
            {
                ContextPrompt = "[ E ] 静心观景台 · 开启 15 秒晨光环景";
                if (interactPressed)
                {
                    BeginScenicOrbit();
                    return;
                }
            }

            if (collectedCount < motes.Count)
            {
                int nearestIdx = FindNearestActiveMote(out float dist);
                if (nearestIdx >= 0 && dist < 2.8f)
                {
                    ContextPrompt = $"[ E ] 拾取晨光微光（{collectedCount}/{motes.Count}）";
                    if (interactPressed) CollectMote(nearestIdx);
                }
                else
                {
                    ContextPrompt = $"靠近发光星粒按 E 或直接点击拾取 · 进度 {collectedCount}/{motes.Count}";
                }
                return;
            }

            if (ctx.route.includeReflectionChoice && !reflectionDone && lanternAnchor != null)
            {
                float d = Vector3.Distance(ctx.playerTransform.position, lanternAnchor.position);
                if (d < 3.4f)
                {
                    ContextPrompt = "[ E ] 在记忆花灯前留下一份愉悦锚点";
                    if (interactPressed) OpenReflection();
                }
                else
                {
                    ContextPrompt = $"前往前方记忆花灯 · 距离 {Mathf.CeilToInt(d)} m";
                }
                return;
            }

            ContextPrompt = "晨曦微光已全部收集 · 可自由漫步花谷";
        }

        public void ForceAdvanceStepForTest()
        {
            for (int i = 0; i < motes.Count; i++)
            {
                if (motes[i] != null && motes[i].activeSelf)
                {
                    CollectMote(i);
                    return;
                }
            }

            if (ctx.route.includeReflectionChoice && !reflectionDone)
            {
                CompleteReflection(0);
            }
        }

        public bool TryPullNearestMote(Vector3 fromPos, float maxRange, out Vector3 targetPos)
        {
            int best = -1;
            float bestDist = maxRange;
            for (int i = 0; i < motes.Count; i++)
            {
                if (motes[i] == null || !motes[i].activeSelf) continue;
                float d = Vector3.Distance(fromPos, motes[i].transform.position);
                if (d <= bestDist)
                {
                    bestDist = d;
                    best = i;
                }
            }

            if (best < 0)
            {
                targetPos = Vector3.zero;
                return false;
            }

            targetPos = motes[best].transform.position;
            CollectMote(best);
            return true;
        }

        private void CollectMote(int index)
        {
            if (index < 0 || index >= motes.Count || motes[index] == null || !motes[index].activeSelf) return;
            motes[index].SetActive(false);
            collectedCount++;
            ctx.PlaySoftChime?.Invoke();
            ctx.flowerFairy?.Celebrate();
            ctx.SetAtmosphereProgress(Progress);
            ctx.LogInteraction?.Invoke("mote_collect", "mote_" + (index + 1), $"{collectedCount}/{motes.Count}");

            if (ctx.route.progressGuideLines != null && ctx.route.progressGuideLines.Length > 0 && collectedCount % 2 == 0)
            {
                string line = ctx.route.progressGuideLines[(collectedCount / 2 - 1) % ctx.route.progressGuideLines.Length];
                ctx.ShowFairyMessage?.Invoke(line);
            }

            if (IsCompleted)
            {
                ctx.ShowFairyMessage?.Invoke(ctx.route.completeGuideLine);
            }
        }

        private void OpenReflection()
        {
            reflectionOpened = true;
            ctx.LogInteraction?.Invoke("reflection_open", "memory_lantern", ctx.route.pathId.ToString());
            ctx.ShowReflectionModal?.Invoke(ctx.route.reflectionPrompt, ctx.route.reflectionChoices, CompleteReflection);
        }

        private void CompleteReflection(int choiceIndex)
        {
            reflectionOpened = false;
            reflectionDone = true;
            string picked = (ctx.route.reflectionChoices != null && choiceIndex >= 0 && choiceIndex < ctx.route.reflectionChoices.Length)
                ? ctx.route.reflectionChoices[choiceIndex]
                : "choice_" + choiceIndex;
            ctx.LogInteraction?.Invoke("reflection_pick", "memory_lantern", picked);
            ctx.PlaySoftChime?.Invoke();
            ctx.flowerFairy?.Celebrate();
            ctx.SetAtmosphereProgress(1f);
            ctx.ShowFairyMessage?.Invoke(ctx.route.completeGuideLine);
        }

        private void BeginScenicOrbit()
        {
            scenicActive = true;
            scenicElapsed = 0f;
            ctx.LogInteraction?.Invoke("scenic_begin", "scenic_stone", "15s");
            if (ctx.scenicMusic != null)
            {
                if (scenicAudio == null)
                {
                    scenicAudio = gameObject.AddComponent<AudioSource>();
                    scenicAudio.spatialBlend = 0f;
                }
                scenicAudio.clip = ctx.scenicMusic;
                scenicAudio.volume = 0.35f;
                scenicAudio.Play();
            }
        }

        private void TickScenicOrbit(float dt, bool cancelPressed)
        {
            scenicElapsed += dt;
            float t = Mathf.Clamp01(scenicElapsed / 15f);
            float angle = t * Mathf.PI * 2f;
            Vector3 center = ctx.openWorldTerrain != null && ctx.stageRoot != null
                ? ctx.stageRoot.TransformPoint(new Vector3(0f, 0f, 10f))
                : new Vector3(0f, 2f, 10f);
            if (ctx.openWorldTerrain != null)
            {
                center.y = ctx.SampleGroundHeight(center, false) + 2.2f;
            }

            Vector3 camPos = center + new Vector3(Mathf.Sin(angle) * 20f, 10.5f, Mathf.Cos(angle) * 20f);
            if (ctx.openWorldTerrain != null)
            {
                float minCamY = ctx.SampleGroundHeight(camPos, false) + 3.0f;
                if (camPos.y < minCamY) camPos.y = minCamY;
            }
            Quaternion camRot = Quaternion.LookRotation(center - camPos);
            ctx.cameraController?.SetCameraOverride(camPos, camRot, 60f);
            ContextPrompt = $"晨光全景欣赏中 {Mathf.FloorToInt(scenicElapsed)} / 15 秒 · [ E ] 提前返回";

            if (scenicElapsed >= 15f || cancelPressed)
            {
                scenicActive = false;
                if (scenicAudio != null) scenicAudio.Stop();
                ctx.cameraController?.ClearCameraOverride();
                ctx.LogInteraction?.Invoke("scenic_end", "scenic_stone", scenicElapsed.ToString("F1"));
            }
        }

        private int FindNearestActiveMote(out float nearestDist)
        {
            int best = -1;
            nearestDist = float.MaxValue;
            for (int i = 0; i < motes.Count; i++)
            {
                if (motes[i] == null || !motes[i].activeSelf) continue;
                float d = Vector3.Distance(ctx.playerTransform.position, motes[i].transform.position);
                if (d < nearestDist) { nearestDist = d; best = i; }
            }
            return best;
        }

        private Transform FindNextTarget()
        {
            int idx = FindNearestActiveMote(out _);
            if (idx >= 0) return motes[idx].transform;
            if (ctx.route.includeReflectionChoice && !reflectionDone) return lanternAnchor;
            return null;
        }

        private GameObject BuildFallbackMote(Transform parent, Color accent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * 0.42f;
            Material mat = ArtSlotResolver.CreateUrpLitMaterial(accent, 0.25f, accent * 1.6f);
            ownedMaterials.Add(mat);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private GameObject BuildFallbackLantern(Transform parent, Color accent)
        {
            var root = new GameObject("MemoryLantern_Fallback");
            root.transform.SetParent(parent, false);
            Material wood = ArtSlotResolver.CreateUrpLitMaterial(new Color(0.34f, 0.26f, 0.19f), 0.12f);
            Material glow = ArtSlotResolver.CreateUrpLitMaterial(accent, 0.2f, accent * 1.8f);
            ownedMaterials.Add(wood);
            ownedMaterials.Add(glow);

            var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            post.transform.SetParent(root.transform, false);
            post.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            post.transform.localScale = new Vector3(0.22f, 0.9f, 0.22f);
            post.GetComponent<Renderer>().sharedMaterial = wood;

            var lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            lamp.transform.SetParent(root.transform, false);
            lamp.transform.localPosition = new Vector3(0f, 1.95f, 0f);
            lamp.transform.localScale = Vector3.one * 0.55f;
            lamp.GetComponent<Renderer>().sharedMaterial = glow;

            var point = lamp.AddComponent<Light>();
            point.type = LightType.Point;
            point.color = accent;
            point.range = 8f;
            point.intensity = 1.6f;
            return root;
        }

        private GameObject BuildFallbackScenicStone(Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            go.transform.localScale = new Vector3(2.2f, 0.35f, 2.2f);
            Material mat = ArtSlotResolver.CreateUrpLitMaterial(new Color(0.42f, 0.49f, 0.45f), 0.1f);
            ownedMaterials.Add(mat);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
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

        public void Cleanup()
        {
            if (scenicAudio != null)
            {
                scenicAudio.Stop();
                if (Application.isPlaying) Destroy(scenicAudio);
                else DestroyImmediate(scenicAudio);
                scenicAudio = null;
            }
            ctx?.cameraController?.ClearCameraOverride();
            foreach (Material m in ownedMaterials)
            {
                if (m == null) continue;
                if (Application.isPlaying) Destroy(m);
                else DestroyImmediate(m);
            }
            ownedMaterials.Clear();
        }

        private void OnDestroy() => Cleanup();
    }
}
