using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace EmoReg
{
    /// <summary>
    /// S1 (Sad -> Return to Calm): Clear 6 gentle fog clusters in a misty rain forest;
    /// each cleared cluster lowers fog density and rain intensity toward peaceful clarity.
    /// </summary>
    public sealed class FogClearKernel : MonoBehaviour, IRegulationKernel
    {
        private RegulationContext ctx;
        private readonly List<GameObject> fogClusters = new List<GameObject>();
        private readonly List<Material> ownedMaterials = new List<Material>();
        private int clearedCount;
        private int totalFog = 6;

        public string ObjectiveTitle => IsCompleted ? "雨雾深林 · 雾气已渐散" : "温和驱散林间雾团";
        public string ObjectiveDetail => IsCompleted
            ? "雨势已轻，林间视野变得清朗平和。你可以停留片刻，准备进入后测。"
            : $"沿雨林石阶前行，靠近按 E 或鼠标点击驱散 {totalFog} 团柔雾，感受呼吸与视野慢慢明朗。";

        public string ContextPrompt { get; private set; } = "";
        public float Progress => totalFog > 0 ? Mathf.Clamp01((float)clearedCount / totalFog) : 1f;
        public int CompletedCount => clearedCount;
        public int TotalCount => totalFog;
        public bool IsCompleted => clearedCount >= totalFog;
        public bool IsBlockingMovement => false;
        public Transform ActiveWaypoint => FindNearestFog(out _);

        public void Initialize(RegulationContext context)
        {
            ctx = context;
            totalFog = Mathf.Max(3, ctx.route.targetTaskCount);
            clearedCount = 0;

            for (int i = 0; i < totalFog; i++)
            {
                float x = (i % 2 == 0 ? -1f : 1f) * (2.6f + (i % 3) * 1.4f);
                float z = 5.5f + i * 3.1f;
                Vector3 fogPos = ctx.ResolveSpawnLocalPosition(new Vector3(x, 1.35f, z), 1.35f);
                GameObject cloud = BuildFogCluster(ctx.stageRoot, fogPos, i + 1);
                fogClusters.Add(cloud);
            }

            Vector3 benchPos = ctx.ResolveSpawnLocalPosition(new Vector3(0f, 0f, 16.5f), 0f);
            ArtSlotResolver.InstantiateSlot(
                ctx.artCatalog,
                ArtSlotIds.PropScenicStone,
                ctx.stageRoot,
                benchPos,
                Quaternion.identity,
                BuildStoneBenchFallback,
                out _);

            ctx.ShowFairyMessage?.Invoke(ctx.route.entryGuideLine);
        }

        public void Tick(float deltaTime, bool interactPressed, GameObject clickedObject)
        {
            for (int i = 0; i < fogClusters.Count; i++)
            {
                if (fogClusters[i] != null && fogClusters[i].activeSelf)
                {
                    fogClusters[i].transform.Rotate(0f, deltaTime * 16f, 0f);
                }
            }

            if (clickedObject != null)
            {
                for (int i = 0; i < fogClusters.Count; i++)
                {
                    if (fogClusters[i] != null && fogClusters[i].activeSelf &&
                        (clickedObject == fogClusters[i] || clickedObject.transform.IsChildOf(fogClusters[i].transform)))
                    {
                        ClearFog(i);
                        return;
                    }
                }
            }

            if (IsCompleted)
            {
                ContextPrompt = "林间雾气已散开 · 静听微风与叶声";
                return;
            }

            int nearest = FindNearestFogIndex(out float dist);
            if (nearest >= 0 && dist < 3.6f)
            {
                ContextPrompt = $"[ E ] 轻触驱散这团林间柔雾（{clearedCount}/{totalFog}）";
                if (interactPressed) ClearFog(nearest);
            }
            else
            {
                ContextPrompt = $"靠近前方柔雾按 E 或点击驱散 · 进度 {clearedCount}/{totalFog}";
            }
        }

        public void ForceAdvanceStepForTest()
        {
            for (int i = 0; i < fogClusters.Count; i++)
            {
                if (fogClusters[i] != null && fogClusters[i].activeSelf)
                {
                    ClearFog(i);
                    return;
                }
            }
        }

        public int ClearFogWithinRadius(Vector3 center, float radius)
        {
            int clearedNow = 0;
            float sqrRadius = radius * radius;
            for (int i = 0; i < fogClusters.Count; i++)
            {
                if (fogClusters[i] == null || !fogClusters[i].activeSelf) continue;
                if ((fogClusters[i].transform.position - center).sqrMagnitude <= sqrRadius)
                {
                    ClearFog(i);
                    clearedNow++;
                }
            }
            return clearedNow;
        }

        private void ClearFog(int index)
        {
            if (index < 0 || index >= fogClusters.Count || fogClusters[index] == null || !fogClusters[index].activeSelf) return;
            fogClusters[index].SetActive(false);
            clearedCount++;
            ctx.PlaySoftChime?.Invoke();
            ctx.flowerFairy?.Celebrate();
            ctx.SetAtmosphereProgress(Progress);
            ctx.LogInteraction?.Invoke("fog_clear", "fog_" + (index + 1), $"{clearedCount}/{totalFog}");

            if (ctx.route.progressGuideLines != null && ctx.route.progressGuideLines.Length > 0 && clearedCount % 2 == 0)
            {
                string line = ctx.route.progressGuideLines[(clearedCount / 2 - 1) % ctx.route.progressGuideLines.Length];
                ctx.ShowFairyMessage?.Invoke(line);
            }

            if (IsCompleted)
            {
                ctx.ShowFairyMessage?.Invoke(ctx.route.completeGuideLine);
            }
        }

        private int FindNearestFogIndex(out float dist)
        {
            int best = -1;
            dist = float.MaxValue;
            for (int i = 0; i < fogClusters.Count; i++)
            {
                if (fogClusters[i] == null || !fogClusters[i].activeSelf) continue;
                float d = Vector3.Distance(ctx.playerTransform.position, fogClusters[i].transform.position);
                if (d < dist) { dist = d; best = i; }
            }
            return best;
        }

        private Transform FindNearestFog(out float dist)
        {
            int idx = FindNearestFogIndex(out dist);
            return idx >= 0 ? fogClusters[idx].transform : null;
        }

        private GameObject BuildFogCluster(Transform parent, Vector3 pos, int number)
        {
            var root = new GameObject("FogCluster_" + number);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = pos;

            var col = root.AddComponent<SphereCollider>();
            col.radius = 1.35f;
            col.isTrigger = true;

            Material mistMat = ArtSlotResolver.CreateUrpLitMaterial(new Color(0.78f, 0.85f, 0.90f, 0.55f), 0.05f);
            if (mistMat.HasProperty("_Surface")) mistMat.SetFloat("_Surface", 1f);
            if (mistMat.HasProperty("_Blend")) mistMat.SetFloat("_Blend", 0f);
            mistMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mistMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mistMat.SetInt("_ZWrite", 0);
            mistMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mistMat.renderQueue = 3000;
            ownedMaterials.Add(mistMat);

            Vector3[] puffs =
            {
                Vector3.zero,
                new Vector3(0.55f, 0.15f, 0.2f),
                new Vector3(-0.55f, -0.05f, 0.25f),
                new Vector3(0.1f, 0.35f, -0.35f)
            };
            float[] scales = { 1.35f, 1.0f, 1.05f, 0.95f };

            for (int i = 0; i < puffs.Length; i++)
            {
                var puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                puff.transform.SetParent(root.transform, false);
                puff.transform.localPosition = puffs[i];
                puff.transform.localScale = new Vector3(scales[i], scales[i] * 0.72f, scales[i]);
                var puffCol = puff.GetComponent<Collider>();
                if (puffCol != null)
                {
                    if (Application.isPlaying) Destroy(puffCol);
                    else DestroyImmediate(puffCol);
                }
                var r = puff.GetComponent<Renderer>();
                r.sharedMaterial = mistMat;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            return root;
        }

        private GameObject BuildStoneBenchFallback(Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            go.transform.localScale = new Vector3(2.4f, 0.35f, 2.4f);
            Material mat = ArtSlotResolver.CreateUrpLitMaterial(new Color(0.36f, 0.42f, 0.44f), 0.08f);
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
