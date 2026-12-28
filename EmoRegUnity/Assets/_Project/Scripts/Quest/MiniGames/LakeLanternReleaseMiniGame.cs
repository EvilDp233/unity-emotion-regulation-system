using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace EmoReg
{
    /// <summary>
    /// Happy_CalmDown Act II Embodied MiniGame: "轻放祈愿灯" (Lake Lantern Release).
    /// Places 3 lakeside wooden release spots along Dusk Lake pier edges.
    /// Pressing [E] or clicking releases a glowing lotus wish lantern onto Dusk Lake at y=12.6m,
    /// seamlessly handing off buoyancy & wave tilt to LakeFloatingLantern with concentric water ripples.
    /// Logs telemetry event `minigame_lantern_release`.
    /// </summary>
    public sealed class LakeLanternReleaseMiniGame : MonoBehaviour
    {
        public const float DuskLakeWaterLevel = 12.6f;

        private sealed class ReleaseSpot
        {
            public int index;
            public GameObject spotRoot;
            public GameObject cradleRing;
            public GameObject lanternObj;
            public LakeFloatingLantern floatingComp;
            public GameObject rippleRing;
            public Material rippleMat;
            public Vector3 spotWorldPos;
            public Vector3 waterTargetWorldPos;
            public bool released;
            public bool settledOnWater;
            public float glideElapsed;
            public float rippleElapsed;
        }

        public bool IsActive => isActive && !isCompleted;
        public bool IsCompleted => isCompleted;
        public bool IsBlockingMovement => false;
        public int ReleasedCount => releasedCount;
        public int TotalLanterns => spots.Count > 0 ? spots.Count : 3;
        public float Progress01 => TotalLanterns > 0 ? Mathf.Clamp01((float)releasedCount / TotalLanterns) : 1f;
        public string Title => "湖面浮灯 · 轻放祈愿灯";
        public string Instruction => !string.IsNullOrEmpty(ContextPrompt)
            ? ContextPrompt
            : $"沿着暮色湖畔木栈道依次靠近放灯点，按 [E] 或点击将莲花水灯轻推入湖（{releasedCount}/{TotalLanterns}）";
        public string ContextPrompt { get; private set; } = "";
        public bool HasTarget => FindNextSpotIndex() >= 0;
        public Vector3 CurrentTargetWorldPos
        {
            get
            {
                int idx = FindNextSpotIndex();
                return idx >= 0 ? spots[idx].spotWorldPos : regionCenterWorldPos;
            }
        }

        private RegulationContext ctx;
        private Vector3 regionCenterWorldPos;
        private Action<int, int> onLanternReleased;
        private Action onCompleted;

        private GameObject miniGameRoot;
        private readonly List<ReleaseSpot> spots = new List<ReleaseSpot>();
        private readonly List<Material> ownedMaterials = new List<Material>();
        private bool isInitialized;
        private bool isActive;
        private bool isCompleted;
        private int releasedCount;
        private float animClock;

        private static readonly Color LotusPink = new Color(1.00f, 0.84f, 0.80f, 1f);
        private static readonly Color WarmCandle = new Color(1.00f, 0.82f, 0.44f, 1f);
        private static readonly Color RippleCyanGold = new Color(0.70f, 0.94f, 0.96f, 0.85f);

        public void Initialize(
            RegulationContext context,
            Vector3 centerWorldPos,
            Action<int, int> lanternReleasedCallback = null,
            Action completedCallback = null)
        {
            Cleanup();
            ctx = context;
            regionCenterWorldPos = centerWorldPos;
            onLanternReleased = lanternReleasedCallback;
            onCompleted = completedCallback;
            isActive = false;
            isCompleted = false;
            releasedCount = 0;
            animClock = 0f;

            BuildReleaseSpots();
            isInitialized = true;
            SetSpotsVisible(false);
        }

        public void Activate()
        {
            if (!isInitialized) return;
            isActive = true;
            SetSpotsVisible(true);
            ContextPrompt = $"沿木栈道走近放灯点，按 [E] 轻放祈愿水灯（{releasedCount}/{TotalLanterns}）";
        }

        public void Tick(float deltaTime, bool interactPressed, GameObject clickedObject)
        {
            if (!isInitialized) return;
            animClock += deltaTime;
            UpdateReleasedLanternGlides(deltaTime);

            if (!isActive || isCompleted) return;

            if (clickedObject != null)
            {
                for (int i = 0; i < spots.Count; i++)
                {
                    ReleaseSpot s = spots[i];
                    if (s.released) continue;
                    bool hitSpot = (s.spotRoot != null && (clickedObject == s.spotRoot || clickedObject.transform.IsChildOf(s.spotRoot.transform))) ||
                                   (s.lanternObj != null && (clickedObject == s.lanternObj || clickedObject.transform.IsChildOf(s.lanternObj.transform)));
                    if (hitSpot)
                    {
                        ReleaseSpotAt(i);
                        return;
                    }
                }
            }

            int nearestIdx = FindNearestUnreleasedSpot(out float nearestDist);
            if (nearestIdx >= 0 && nearestDist < 4.2f)
            {
                ContextPrompt = $"[E] 轻放第 {releasedCount + 1} 盏莲花祈愿水灯（{releasedCount}/{TotalLanterns}）";
                if (interactPressed)
                {
                    ReleaseSpotAt(nearestIdx);
                }
            }
            else if (nearestIdx >= 0)
            {
                ContextPrompt = $"沿木栈道前往放灯点 · 距离 {Mathf.CeilToInt(nearestDist)} m（{releasedCount}/{TotalLanterns}）";
            }
        }

        public void ForceAdvanceStepForTest()
        {
            if (!isInitialized || isCompleted) return;
            if (!isActive) Activate();
            int next = FindNextSpotIndex();
            if (next >= 0)
            {
                ReleaseSpotAt(next);
            }
        }

        public void ApplyShowcaseState(bool active)
        {
            if (!isInitialized) return;
            isActive = active;
            SetSpotsVisible(active);
            if (!active) return;

            // Place first 2 lotus lanterns gracefully floating on Dusk Lake water at y=12.6m, keep 3rd glowing on pier edge
            releasedCount = 0;
            for (int i = 0; i < spots.Count; i++)
            {
                ReleaseSpot s = spots[i];
                if (i < 2)
                {
                    s.released = true;
                    s.settledOnWater = true;
                    releasedCount++;
                    if (s.cradleRing != null) s.cradleRing.SetActive(false);
                    if (s.lanternObj != null)
                    {
                        s.lanternObj.transform.position = s.waterTargetWorldPos;
                    }
                    if (s.floatingComp != null)
                    {
                        s.floatingComp.waterLevel = ResolveWaterLevel();
                        s.floatingComp.SetHomePosition(new Vector2(s.waterTargetWorldPos.x, s.waterTargetWorldPos.z));
                        s.floatingComp.enabled = true;
                    }
                    if (s.rippleRing != null)
                    {
                        s.rippleRing.SetActive(true);
                        s.rippleRing.transform.position = s.waterTargetWorldPos + Vector3.up * 0.04f;
                        s.rippleRing.transform.localScale = Vector3.one * 2.2f;
                    }
                }
                else
                {
                    s.released = false;
                    s.settledOnWater = false;
                    if (s.cradleRing != null) s.cradleRing.SetActive(true);
                    if (s.lanternObj != null) s.lanternObj.transform.position = s.spotWorldPos + Vector3.up * 0.25f;
                }
            }
        }

        private void BuildReleaseSpots()
        {
            miniGameRoot = new GameObject("MiniGame_LakeLanternRelease");
            if (ctx != null && ctx.stageRoot != null)
            {
                miniGameRoot.transform.SetParent(ctx.stageRoot, true);
            }
            miniGameRoot.transform.position = Vector3.zero;
            miniGameRoot.transform.rotation = Quaternion.identity;

            spots.Clear();
            float waterY = ResolveWaterLevel();

            Vector3[] cradlePositions;
            Vector3[] waterTargets;

            if (ctx != null && ctx.IsOpenWorld)
            {
                // Exact Dusk Lake pier edge spots & open water destinations (Pier runs x=138..116, z=200, width 3.3m)
                cradlePositions = new[]
                {
                    SnapToDeck(new Vector3(127.5f, 0f, 201.35f)),
                    SnapToDeck(new Vector3(123.0f, 0f, 198.65f)),
                    SnapToDeck(new Vector3(118.8f, 0f, 201.35f))
                };
                waterTargets = new[]
                {
                    new Vector3(125.0f, waterY, 205.2f),
                    new Vector3(120.2f, waterY, 194.6f),
                    new Vector3(114.6f, waterY, 205.8f)
                };
            }
            else
            {
                cradlePositions = new[]
                {
                    regionCenterWorldPos + new Vector3(-2.6f, 0f, -2.0f),
                    regionCenterWorldPos + new Vector3(2.6f, 0f, 0.5f),
                    regionCenterWorldPos + new Vector3(-2.4f, 0f, 3.0f)
                };
                waterTargets = new[]
                {
                    regionCenterWorldPos + new Vector3(-5.8f, 0f, -2.5f),
                    regionCenterWorldPos + new Vector3(5.8f, 0f, 0.5f),
                    regionCenterWorldPos + new Vector3(-5.6f, 0f, 3.8f)
                };
            }

            for (int i = 0; i < cradlePositions.Length; i++)
            {
                spots.Add(CreateReleaseSpot(i, cradlePositions[i], waterTargets[i], waterY));
            }
        }

        private Vector3 SnapToDeck(Vector3 xzPos)
        {
            float y = ctx != null ? ctx.SampleGroundHeight(xzPos, preferWalkableDeck: true) : DuskLakeWaterLevel + 0.72f;
            return new Vector3(xzPos.x, y, xzPos.z);
        }

        private float ResolveWaterLevel()
        {
            return (ctx != null && ctx.IsOpenWorld) ? DuskLakeWaterLevel : regionCenterWorldPos.y;
        }

        private ReleaseSpot CreateReleaseSpot(int index, Vector3 spotPos, Vector3 waterPos, float waterY)
        {
            var spotRoot = new GameObject($"LanternReleaseSpot_{index + 1}");
            spotRoot.transform.SetParent(miniGameRoot.transform, true);
            spotRoot.transform.position = spotPos;

            var col = spotRoot.AddComponent<SphereCollider>();
            col.radius = 1.45f;
            col.isTrigger = true;

            // Wooden release pad + golden beckoning halo ring
            Material woodMat = ArtSlotResolver.CreateUrpLitMaterial(new Color(0.35f, 0.25f, 0.17f), 0.14f);
            Material ringMat = CreateAdditiveUnlit("M_LanternSpotRing_" + index, WarmCandle * 1.45f);
            ownedMaterials.Add(woodMat);

            var pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pad.name = "WoodenCradle";
            pad.transform.SetParent(spotRoot.transform, false);
            pad.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            pad.transform.localScale = new Vector3(0.95f, 0.05f, 0.95f);
            SafeDestroy(pad.GetComponent<Collider>());
            pad.GetComponent<Renderer>().sharedMaterial = woodMat;

            var ringGo = new GameObject("BeckonRing");
            ringGo.transform.SetParent(spotRoot.transform, false);
            var lr = ringGo.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = 32;
            lr.widthMultiplier = 0.055f;
            lr.sharedMaterial = ringMat;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            for (int k = 0; k < 32; k++)
            {
                float a = k * Mathf.PI * 2f / 32f;
                lr.SetPosition(k, new Vector3(Mathf.Cos(a) * 0.78f, 0.10f, Mathf.Sin(a) * 0.78f));
            }

            // Lotus wish lantern
            GameObject lantern = BuildLotusLantern($"WishLotusLantern_{index + 1}", spotPos + Vector3.up * 0.24f);
            var floatComp = lantern.AddComponent<LakeFloatingLantern>();
            floatComp.waterLevel = waterY;
            floatComp.floatHeightOffset = 0.04f;
            floatComp.maxDriftRadius = 2.6f;
            floatComp.enabled = false;

            // Expanding water ripple ring
            Material rippleMat = CreateAdditiveUnlit("M_WaterRipple_" + index, RippleCyanGold);
            var rippleGo = new GameObject($"WaterRipple_{index + 1}");
            rippleGo.transform.SetParent(miniGameRoot.transform, true);
            rippleGo.transform.position = waterPos + Vector3.up * 0.04f;
            var rlr = rippleGo.AddComponent<LineRenderer>();
            rlr.useWorldSpace = false;
            rlr.loop = true;
            rlr.positionCount = 36;
            rlr.widthMultiplier = 0.06f;
            rlr.sharedMaterial = rippleMat;
            rlr.shadowCastingMode = ShadowCastingMode.Off;
            for (int k = 0; k < 36; k++)
            {
                float a = k * Mathf.PI * 2f / 36f;
                rlr.SetPosition(k, new Vector3(Mathf.Cos(a) * 0.65f, 0f, Mathf.Sin(a) * 0.65f));
            }
            rippleGo.SetActive(false);

            return new ReleaseSpot
            {
                index = index,
                spotRoot = spotRoot,
                cradleRing = ringGo,
                lanternObj = lantern,
                floatingComp = floatComp,
                rippleRing = rippleGo,
                rippleMat = rippleMat,
                spotWorldPos = spotPos,
                waterTargetWorldPos = waterPos,
                released = false,
                settledOnWater = false
            };
        }

        private GameObject BuildLotusLantern(string name, Vector3 worldPos)
        {
            var root = new GameObject(name);
            root.transform.SetParent(miniGameRoot.transform, true);
            root.transform.position = worldPos;

            var col = root.AddComponent<SphereCollider>();
            col.radius = 0.75f;
            col.isTrigger = true;

            Material baseLeafMat = ArtSlotResolver.CreateUrpLitMaterial(new Color(0.22f, 0.44f, 0.30f), 0.16f);
            Material petalMat = ArtSlotResolver.CreateUrpLitMaterial(LotusPink, 0.20f, new Color(1.0f, 0.72f, 0.56f) * 0.65f);
            Material candleMat = ArtSlotResolver.CreateUrpLitMaterial(WarmCandle, 0.25f, WarmCandle * 2.4f);
            ownedMaterials.Add(baseLeafMat);
            ownedMaterials.Add(petalMat);
            ownedMaterials.Add(candleMat);

            var pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pad.transform.SetParent(root.transform, false);
            pad.transform.localPosition = Vector3.zero;
            pad.transform.localScale = new Vector3(0.68f, 0.04f, 0.68f);
            SafeDestroy(pad.GetComponent<Collider>());
            pad.GetComponent<Renderer>().sharedMaterial = baseLeafMat;

            for (int p = 0; p < 8; p++)
            {
                float a = p * Mathf.PI * 2f / 8f;
                var petal = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                petal.transform.SetParent(root.transform, false);
                petal.transform.localPosition = new Vector3(Mathf.Cos(a) * 0.21f, 0.14f, Mathf.Sin(a) * 0.21f);
                petal.transform.localRotation = Quaternion.Euler(Mathf.Sin(a) * 28f, -a * Mathf.Rad2Deg, -Mathf.Cos(a) * 28f);
                petal.transform.localScale = new Vector3(0.20f, 0.26f, 0.10f);
                SafeDestroy(petal.GetComponent<Collider>());
                Renderer r = petal.GetComponent<Renderer>();
                r.sharedMaterial = petalMat;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }

            var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            core.transform.SetParent(root.transform, false);
            core.transform.localPosition = new Vector3(0f, 0.18f, 0f);
            core.transform.localScale = Vector3.one * 0.22f;
            SafeDestroy(core.GetComponent<Collider>());
            Renderer coreRend = core.GetComponent<Renderer>();
            coreRend.sharedMaterial = candleMat;
            coreRend.shadowCastingMode = ShadowCastingMode.Off;

            var ptGo = new GameObject("LotusLight");
            ptGo.transform.SetParent(root.transform, false);
            ptGo.transform.localPosition = new Vector3(0f, 0.36f, 0f);
            var light = ptGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = WarmCandle;
            light.range = 8.5f;
            light.intensity = 2.4f;

            return root;
        }

        private void ReleaseSpotAt(int index)
        {
            if (index < 0 || index >= spots.Count) return;
            ReleaseSpot spot = spots[index];
            if (spot.released) return;

            spot.released = true;
            spot.settledOnWater = !Application.isPlaying;
            spot.glideElapsed = 0f;
            spot.rippleElapsed = 0f;
            releasedCount++;

            if (spot.cradleRing != null) spot.cradleRing.SetActive(false);

            if (!Application.isPlaying && spot.lanternObj != null)
            {
                spot.lanternObj.transform.position = spot.waterTargetWorldPos;
                ActivateFloatingBuoyancy(spot);
            }

            if (spot.rippleRing != null)
            {
                spot.rippleRing.SetActive(true);
                spot.rippleRing.transform.position = spot.waterTargetWorldPos + Vector3.up * 0.04f;
                spot.rippleRing.transform.localScale = Vector3.one * 0.6f;
            }

            ctx?.PlaySoftChime?.Invoke();
            ctx?.flowerFairy?.Celebrate();
            ctx?.LogInteraction?.Invoke("minigame_lantern_release", $"wish_lantern_{index + 1}", $"{releasedCount}/{TotalLanterns}");
            onLanternReleased?.Invoke(releasedCount, TotalLanterns);

            if (releasedCount >= spots.Count)
            {
                isCompleted = true;
                ContextPrompt = "三盏莲花祈愿灯已轻入暮色湖面";
                onCompleted?.Invoke();
            }
        }

        private void UpdateReleasedLanternGlides(float dt)
        {
            for (int i = 0; i < spots.Count; i++)
            {
                ReleaseSpot s = spots[i];
                if (!s.released)
                {
                    if (s.cradleRing != null && s.cradleRing.activeSelf)
                    {
                        float pulse = 0.94f + 0.10f * Mathf.Sin(animClock * 2.8f + i);
                        s.cradleRing.transform.localScale = Vector3.one * pulse;
                    }
                    continue;
                }

                if (!s.settledOnWater && s.lanternObj != null)
                {
                    s.glideElapsed += dt;
                    float t = Mathf.Clamp01(s.glideElapsed / 1.15f);
                    float smooth = Mathf.SmoothStep(0f, 1f, t);
                    Vector3 start = s.spotWorldPos + Vector3.up * 0.24f;
                    Vector3 pos = Vector3.Lerp(start, s.waterTargetWorldPos, smooth);
                    pos.y += Mathf.Sin(t * Mathf.PI) * 0.45f;
                    s.lanternObj.transform.position = pos;

                    if (t >= 1f)
                    {
                        s.settledOnWater = true;
                        ActivateFloatingBuoyancy(s);
                    }
                }

                if (s.rippleRing != null && s.rippleRing.activeSelf && s.settledOnWater)
                {
                    s.rippleElapsed += dt;
                    float rt = Mathf.Clamp01(s.rippleElapsed / 2.2f);
                    s.rippleRing.transform.localScale = Vector3.one * Mathf.Lerp(0.7f, 4.2f, rt);
                    if (s.rippleMat != null)
                    {
                        Color c = RippleCyanGold;
                        c.a = (1f - rt) * 0.85f;
                        if (s.rippleMat.HasProperty("_BaseColor")) s.rippleMat.SetColor("_BaseColor", c);
                        if (s.rippleMat.HasProperty("_Color")) s.rippleMat.SetColor("_Color", c);
                    }
                    if (rt >= 1f) s.rippleRing.SetActive(false);
                }
            }
        }

        private void ActivateFloatingBuoyancy(ReleaseSpot s)
        {
            if (s.floatingComp != null)
            {
                s.floatingComp.waterLevel = ResolveWaterLevel();
                s.floatingComp.SetHomePosition(new Vector2(s.waterTargetWorldPos.x, s.waterTargetWorldPos.z));
                s.floatingComp.enabled = true;
            }
            LakeFloatingLantern.NotifyWaterPulse(s.waterTargetWorldPos, 11f, 1.15f);
        }

        private void SetSpotsVisible(bool visible)
        {
            for (int i = 0; i < spots.Count; i++)
            {
                if (spots[i].spotRoot != null) spots[i].spotRoot.SetActive(visible);
                if (spots[i].lanternObj != null) spots[i].lanternObj.SetActive(visible || spots[i].released);
            }
        }

        private int FindNextSpotIndex()
        {
            for (int i = 0; i < spots.Count; i++)
            {
                if (!spots[i].released) return i;
            }
            return -1;
        }

        private int FindNearestUnreleasedSpot(out float bestDist)
        {
            int best = -1;
            bestDist = float.MaxValue;
            Vector3 pPos = ctx != null && ctx.playerTransform != null ? ctx.playerTransform.position : regionCenterWorldPos;
            for (int i = 0; i < spots.Count; i++)
            {
                if (spots[i].released) continue;
                float d = Vector3.Distance(pPos, spots[i].spotWorldPos);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = i;
                }
            }
            return best;
        }

        private Material CreateAdditiveUnlit(string matName, Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            var mat = new Material(shader) { name = matName };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.One);
            mat.SetInt("_ZWrite", 0);
            mat.SetInt("_Cull", (int)CullMode.Off);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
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
            spots.Clear();
            isInitialized = false;
            isActive = false;
        }

        private void OnDestroy() => Cleanup();
    }
}
