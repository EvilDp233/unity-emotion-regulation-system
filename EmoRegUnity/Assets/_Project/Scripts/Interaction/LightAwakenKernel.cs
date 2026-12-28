using System.Collections.Generic;
using UnityEngine;

namespace EmoReg
{
    /// <summary>
    /// S2 (Sad -> Shift to Positive): Awaken 3 echo pillars in sequence + collect trail motes + pick a gentle micro-action.
    /// Smoothly shifts starry night valley toward warm amber dawn as lights awaken.
    /// </summary>
    public sealed class LightAwakenKernel : MonoBehaviour, IRegulationKernel
    {
        private RegulationContext ctx;
        private readonly List<Transform> pillars = new List<Transform>();
        private readonly List<Light> pillarLights = new List<Light>();
        private readonly List<Renderer> pillarOrbs = new List<Renderer>();
        private readonly List<GameObject> motes = new List<GameObject>();
        private readonly List<Material> ownedMaterials = new List<Material>();
        private int litPillars;
        private int collectedMotes;
        private bool reflectionOpened;
        private bool reflectionDone;
        private int totalSteps;

        public string ObjectiveTitle => IsCompleted
            ? "萤火幽谷 · 破晓微光已亮"
            : (litPillars < pillars.Count ? $"唤醒回声灯柱（{litPillars}/{pillars.Count}）"
                : (collectedMotes < motes.Count ? $"收集萤火微光（{collectedMotes}/{motes.Count}）" : "选择一个温柔的小行动"));

        public string ObjectiveDetail => IsCompleted
            ? "山谷已迎来柔和晨曦，你可以继续散步，准备进入后测。"
            : (litPillars < pillars.Count
                ? "沿萤火小径依次靠近发光灯柱并按 E 点亮，看夜色慢慢回暖。"
                : (collectedMotes < motes.Count
                    ? "收集沿途浮现的温暖微光，积累一点点向前走的能量。"
                    : "靠近最终微光灯台，为今天的自己选一句温柔提醒。"));

        public string ContextPrompt { get; private set; } = "";
        public float Progress => totalSteps > 0 ? Mathf.Clamp01((float)CompletedCount / totalSteps) : 1f;
        public int CompletedCount => litPillars + collectedMotes + (reflectionDone ? 1 : 0);
        public int TotalCount => totalSteps;
        public bool IsCompleted => litPillars >= pillars.Count && collectedMotes >= motes.Count && (!ctx.route.includeReflectionChoice || reflectionDone);
        public bool IsBlockingMovement => reflectionOpened;
        public Transform ActiveWaypoint => FindNextTarget();

        public void Initialize(RegulationContext context)
        {
            ctx = context;
            int pillarCount = 3;
            int moteCount = Mathf.Max(2, ctx.route.targetTaskCount - pillarCount);
            totalSteps = pillarCount + moteCount + (ctx.route.includeReflectionChoice ? 1 : 0);
            litPillars = 0;
            collectedMotes = 0;
            reflectionDone = false;
            reflectionOpened = false;

            Vector3[] pillarPositions =
            {
                new Vector3(-4.2f, 0f, 6.5f),
                new Vector3(4.2f, 0f, 12.0f),
                new Vector3(0f, 0f, 18.0f)
            };

            for (int i = 0; i < pillarPositions.Length; i++)
            {
                Vector3 pillarPos = ctx.ResolveSpawnLocalPosition(pillarPositions[i], 0f);
                GameObject pillar = ArtSlotResolver.InstantiateSlot(
                    ctx.artCatalog,
                    ArtSlotIds.PropEchoPillar,
                    ctx.stageRoot,
                    pillarPos,
                    Quaternion.identity,
                    parent => BuildFallbackEchoPillar(parent, i),
                    out _);
                pillar.name = "EchoPillar_" + (i + 1);
                pillars.Add(pillar.transform);

                Light l = pillar.GetComponentInChildren<Light>();
                if (l == null)
                {
                    var lightGo = new GameObject("PillarGlow");
                    lightGo.transform.SetParent(pillar.transform, false);
                    lightGo.transform.localPosition = new Vector3(0f, 2.3f, 0f);
                    l = lightGo.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.color = ctx.route.accentColor;
                    l.range = 10f;
                }
                l.intensity = 0.25f;
                pillarLights.Add(l);

                Renderer orb = pillar.GetComponentInChildren<Renderer>();
                pillarOrbs.Add(orb);
            }

            for (int i = 0; i < moteCount; i++)
            {
                float x = (i % 2 == 0 ? -2.4f : 2.4f);
                float z = 8.0f + i * 2.8f;
                Vector3 motePos = ctx.ResolveSpawnLocalPosition(new Vector3(x, 1.15f, z), 1.15f);
                GameObject mote = ArtSlotResolver.InstantiateSlot(
                    ctx.artCatalog,
                    ArtSlotIds.PropGlowMote,
                    ctx.stageRoot,
                    motePos,
                    Quaternion.identity,
                    parent => BuildFallbackMote(parent, ctx.route.accentColor),
                    out _);
                mote.name = "FireflyMote_" + (i + 1);
                if (mote.GetComponentInChildren<Collider>() == null)
                {
                    var sc = mote.AddComponent<SphereCollider>();
                    sc.radius = 0.75f;
                    sc.isTrigger = true;
                }
                motes.Add(mote);
            }

            ctx.ShowFairyMessage?.Invoke(ctx.route.entryGuideLine);
        }

        public void Tick(float deltaTime, bool interactPressed, GameObject clickedObject)
        {
            for (int i = 0; i < motes.Count; i++)
            {
                if (motes[i] != null && motes[i].activeSelf)
                {
                    motes[i].transform.Rotate(0f, deltaTime * 50f, 0f);
                }
            }

            if (reflectionOpened)
            {
                ContextPrompt = "选择一句愿意带给自己的温柔微行动";
                return;
            }

            if (clickedObject != null && litPillars >= pillars.Count)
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

            if (litPillars < pillars.Count)
            {
                Transform nextPillar = pillars[litPillars];
                float d = Vector3.Distance(ctx.playerTransform.position, nextPillar.position);
                if (d < 3.4f)
                {
                    ContextPrompt = $"[ E ] 点亮第 {litPillars + 1} 座回声灯柱";
                    if (interactPressed) AwakenNextPillar();
                }
                else
                {
                    ContextPrompt = $"前往第 {litPillars + 1} 座回声灯柱 · 距离 {Mathf.CeilToInt(d)} m";
                }
                return;
            }

            if (collectedMotes < motes.Count)
            {
                int idx = FindNearestMote(out float d);
                if (idx >= 0 && d < 3.0f)
                {
                    ContextPrompt = $"[ E ] 收集萤火微光（{collectedMotes}/{motes.Count}）";
                    if (interactPressed) CollectMote(idx);
                }
                else
                {
                    ContextPrompt = $"沿亮起小径收集萤火微光 · 进度 {collectedMotes}/{motes.Count}";
                }
                return;
            }

            if (ctx.route.includeReflectionChoice && !reflectionDone)
            {
                Transform lastPillar = pillars[pillars.Count - 1];
                float d = Vector3.Distance(ctx.playerTransform.position, lastPillar.position);
                if (d < 4.2f)
                {
                    ContextPrompt = "[ E ] 留下一句温柔微行动";
                    if (interactPressed) OpenReflection();
                }
                else
                {
                    ContextPrompt = $"回到前方破晓灯柱 · 距离 {Mathf.CeilToInt(d)} m";
                }
                return;
            }

            ContextPrompt = "幽谷破晓已至 · 温暖萤火正伴你同行";
        }

        public void ForceAdvanceStepForTest()
        {
            if (litPillars < pillars.Count)
            {
                AwakenNextPillar();
                return;
            }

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

        public bool TryAwakenOrPullNearest(Vector3 fromPos, float maxRange, out Vector3 targetPos)
        {
            if (litPillars < pillars.Count)
            {
                Transform nextPillar = pillars[litPillars];
                if (nextPillar != null && Vector3.Distance(fromPos, nextPillar.position) <= maxRange)
                {
                    targetPos = nextPillar.position + Vector3.up * 2.2f;
                    AwakenNextPillar();
                    return true;
                }
            }

            int bestMote = -1;
            float bestDist = maxRange;
            for (int i = 0; i < motes.Count; i++)
            {
                if (motes[i] == null || !motes[i].activeSelf) continue;
                float d = Vector3.Distance(fromPos, motes[i].transform.position);
                if (d <= bestDist)
                {
                    bestDist = d;
                    bestMote = i;
                }
            }

            if (bestMote >= 0)
            {
                targetPos = motes[bestMote].transform.position;
                CollectMote(bestMote);
                return true;
            }

            targetPos = Vector3.zero;
            return false;
        }

        private void AwakenNextPillar()
        {
            int idx = litPillars;
            litPillars++;
            if (idx < pillarLights.Count && pillarLights[idx] != null)
            {
                pillarLights[idx].intensity = 3.2f;
            }
            if (idx < pillarOrbs.Count && pillarOrbs[idx] != null)
            {
                Material warm = ArtSlotResolver.CreateUrpLitMaterial(ctx.route.accentColor, 0.25f, ctx.route.accentColor * 2.1f);
                ownedMaterials.Add(warm);
                pillarOrbs[idx].sharedMaterial = warm;
            }

            ctx.PlaySoftChime?.Invoke();
            ctx.flowerFairy?.Celebrate();
            ctx.SetAtmosphereProgress(Progress);
            ctx.LogInteraction?.Invoke("lamp_lit", "pillar_" + (idx + 1), $"{litPillars}/{pillars.Count}");

            if (ctx.route.progressGuideLines != null && idx < ctx.route.progressGuideLines.Length)
            {
                ctx.ShowFairyMessage?.Invoke(ctx.route.progressGuideLines[idx]);
            }
        }

        private void CollectMote(int index)
        {
            if (index < 0 || index >= motes.Count || motes[index] == null || !motes[index].activeSelf) return;
            motes[index].SetActive(false);
            collectedMotes++;
            ctx.PlaySoftChime?.Invoke();
            ctx.flowerFairy?.Celebrate();
            ctx.SetAtmosphereProgress(Progress);
            ctx.LogInteraction?.Invoke("mote_collect", "firefly_mote_" + (index + 1), $"{collectedMotes}/{motes.Count}");
        }

        private void OpenReflection()
        {
            reflectionOpened = true;
            ctx.LogInteraction?.Invoke("reflection_open", "echo_pillar_final", ctx.route.pathId.ToString());
            ctx.ShowReflectionModal?.Invoke(ctx.route.reflectionPrompt, ctx.route.reflectionChoices, CompleteReflection);
        }

        private void CompleteReflection(int choiceIndex)
        {
            reflectionOpened = false;
            reflectionDone = true;
            string picked = (ctx.route.reflectionChoices != null && choiceIndex >= 0 && choiceIndex < ctx.route.reflectionChoices.Length)
                ? ctx.route.reflectionChoices[choiceIndex]
                : "choice_" + choiceIndex;
            ctx.LogInteraction?.Invoke("reflection_pick", "echo_pillar_final", picked);
            ctx.PlaySoftChime?.Invoke();
            ctx.flowerFairy?.Celebrate();
            ctx.SetAtmosphereProgress(1f);
            ctx.ShowFairyMessage?.Invoke(ctx.route.completeGuideLine);
        }

        private int FindNearestMote(out float dist)
        {
            int best = -1;
            dist = float.MaxValue;
            for (int i = 0; i < motes.Count; i++)
            {
                if (motes[i] == null || !motes[i].activeSelf) continue;
                float d = Vector3.Distance(ctx.playerTransform.position, motes[i].transform.position);
                if (d < dist) { dist = d; best = i; }
            }
            return best;
        }

        private Transform FindNextTarget()
        {
            if (litPillars < pillars.Count) return pillars[litPillars];
            int moteIdx = FindNearestMote(out _);
            if (moteIdx >= 0) return motes[moteIdx].transform;
            if (ctx.route.includeReflectionChoice && !reflectionDone && pillars.Count > 0) return pillars[pillars.Count - 1];
            return null;
        }

        private GameObject BuildFallbackEchoPillar(Transform parent, int idx)
        {
            var root = new GameObject("EchoPillar_Fallback_" + idx);
            root.transform.SetParent(parent, false);
            Material stone = ArtSlotResolver.CreateUrpLitMaterial(new Color(0.24f, 0.29f, 0.38f), 0.12f);
            Material dimCore = ArtSlotResolver.CreateUrpLitMaterial(new Color(0.45f, 0.56f, 0.72f), 0.2f, new Color(0.35f, 0.50f, 0.75f) * 0.6f);
            ownedMaterials.Add(stone);
            ownedMaterials.Add(dimCore);

            var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            core.transform.SetParent(root.transform, false);
            core.transform.localPosition = new Vector3(0f, 2.3f, 0f);
            core.transform.localScale = Vector3.one * 0.52f;
            core.GetComponent<Renderer>().sharedMaterial = dimCore;

            var shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            shaft.transform.SetParent(root.transform, false);
            shaft.transform.localPosition = new Vector3(0f, 1.0f, 0f);
            shaft.transform.localScale = new Vector3(0.55f, 1.0f, 0.55f);
            shaft.GetComponent<Renderer>().sharedMaterial = stone;
            return root;
        }

        private GameObject BuildFallbackMote(Transform parent, Color accent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * 0.38f;
            Material mat = ArtSlotResolver.CreateUrpLitMaterial(accent, 0.25f, accent * 1.6f);
            ownedMaterials.Add(mat);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        public void Cleanup()
        {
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
