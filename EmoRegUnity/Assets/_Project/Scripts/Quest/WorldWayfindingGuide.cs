using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace EmoReg
{
    /// <summary>
    /// Diegetic Genshin/Zelda-inspired curved golden-cyan glowing ground wayfinding ribbon + floating trail motes.
    /// Summoned via [Q], hugs open-world terrain (and clears Dusk Lake water/pier deck cleanly),
    /// auto-fades gracefully after durationSeconds, and renders deterministically in EditMode showcase captures.
    /// </summary>
    public sealed class WorldWayfindingGuide : MonoBehaviour
    {
        private const int SegmentCount = 36;
        private const int MoteCount = 10;
        private const float WaterLevel = 12.6f;

        public bool IsActive => isActive;
        public Vector3 CurrentTargetWorldPos => targetWorldPos;

        private Terrain terrain;
        private Transform playerRoot;
        private bool isBuilt;
        private bool isActive;
        private Vector3 targetWorldPos;
        private float totalDuration = 6f;
        private float elapsed;

        private GameObject guideRoot;
        private LineRenderer outerRibbon;
        private LineRenderer innerCoreRibbon;
        private Material outerMat;
        private Material innerMat;
        private Material moteMat;
        private readonly List<Transform> trailMotes = new List<Transform>();
        private readonly Vector3[] curvePoints = new Vector3[SegmentCount];
        private readonly List<Material> ownedMaterials = new List<Material>();

        private static readonly Color GoldColor = new Color(1.00f, 0.74f, 0.16f, 0.94f);
        private static readonly Color CyanColor = new Color(0.24f, 0.88f, 0.92f, 0.92f);
        private static readonly Color CoreIvory = new Color(1.00f, 0.94f, 0.68f, 0.95f);

        public void Initialize(Terrain activeTerrain, Transform player)
        {
            terrain = activeTerrain;
            playerRoot = player;
            EnsureBuilt();
            HideImmediate();
        }

        public void PulsePathTo(Vector3 targetPos, float durationSeconds = 6f)
        {
            EnsureBuilt();
            targetWorldPos = targetPos;
            totalDuration = Mathf.Max(0.8f, durationSeconds);
            elapsed = 0f;
            isActive = true;

            if (guideRoot != null)
            {
                guideRoot.SetActive(true);
            }

            float initialAlpha = Application.isPlaying ? 0.35f : 1.0f;
            float phase = Application.isPlaying ? Time.time : 0.75f;
            RebuildCurveAndVisuals(initialAlpha, phase);
        }

        public void UpdateTarget(Vector3 targetPos)
        {
            targetWorldPos = targetPos;
            if (isActive && !Application.isPlaying)
            {
                RebuildCurveAndVisuals(1.0f, 0.75f);
            }
        }

        public void HideImmediate()
        {
            isActive = false;
            elapsed = 0f;
            if (guideRoot != null)
            {
                guideRoot.SetActive(false);
            }
        }

        private void Update()
        {
            if (!isActive || !Application.isPlaying) return;

            elapsed += Time.deltaTime;
            if (elapsed >= totalDuration)
            {
                HideImmediate();
                return;
            }

            float fadeIn = Mathf.Clamp01(elapsed / 0.35f);
            float fadeOut = Mathf.Clamp01((totalDuration - elapsed) / 1.25f);
            float alpha = Mathf.Min(fadeIn, fadeOut);
            RebuildCurveAndVisuals(alpha, Time.time);
        }

        private void EnsureBuilt()
        {
            if (isBuilt && guideRoot != null && outerRibbon != null && innerCoreRibbon != null)
            {
                return;
            }

            guideRoot = new GameObject("WorldWayfindingGuideRoot");
            guideRoot.transform.SetParent(transform, false);

            outerMat = CreateGlowUnlitMaterial("M_WayfindingRibbonOuter", Color.white, additive: false);
            innerMat = CreateGlowUnlitMaterial("M_WayfindingRibbonCore", CoreIvory, additive: true);
            moteMat = ArtSlotResolver.CreateUrpLitMaterial(
                new Color(1.00f, 0.78f, 0.22f, 1f),
                0.25f,
                new Color(1.00f, 0.76f, 0.18f, 1f) * 1.15f);
            ownedMaterials.Add(moteMat);

            outerRibbon = CreateRibbonObject("WayfindingOuterRibbon", outerMat, 0.36f, 0.10f);
            innerCoreRibbon = CreateRibbonObject("WayfindingInnerCore", innerMat, 0.14f, 0.04f);

            trailMotes.Clear();
            for (int i = 0; i < MoteCount; i++)
            {
                GameObject mote = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                mote.name = "WayfindingMote_" + i;
                mote.transform.SetParent(guideRoot.transform, false);
                mote.transform.localScale = Vector3.one * (0.14f + (i % 3) * 0.03f);
                Collider col = mote.GetComponent<Collider>();
                if (col != null) SafeDestroy(col);

                Renderer r = mote.GetComponent<Renderer>();
                r.sharedMaterial = moteMat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                trailMotes.Add(mote.transform);
            }

            isBuilt = true;
            guideRoot.SetActive(false);
        }

        private LineRenderer CreateRibbonObject(string objName, Material mat, float midWidth, float endWidth)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(guideRoot.transform, false);

            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.loop = false;
            lr.positionCount = SegmentCount;
            lr.sharedMaterial = mat;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.numCapVertices = 4;
            lr.numCornerVertices = 4;
            lr.alignment = LineAlignment.View;

            AnimationCurve widthCurve = new AnimationCurve(
                new Keyframe(0.00f, endWidth),
                new Keyframe(0.18f, midWidth),
                new Keyframe(0.80f, midWidth * 0.92f),
                new Keyframe(1.00f, endWidth));
            lr.widthCurve = widthCurve;
            lr.widthMultiplier = 1f;
            return lr;
        }

        private void RebuildCurveAndVisuals(float alpha, float phaseTime)
        {
            if (outerRibbon == null || innerCoreRibbon == null) return;

            Vector3 startPos = playerRoot != null ? playerRoot.position : transform.position;
            Vector3 endPos = targetWorldPos;

            Vector3 planarDelta = endPos - startPos;
            planarDelta.y = 0f;
            float dist = planarDelta.magnitude;

            Vector3 forward = dist > 0.01f
                ? planarDelta / dist
                : (playerRoot != null ? playerRoot.forward : Vector3.forward);
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            if (right.sqrMagnitude < 0.001f) right = Vector3.right;
            else right.Normalize();

            // Gentle S-curve wind ribbon hugging terrain
            float swayAmplitude = Mathf.Clamp(dist * 0.045f, 0.22f, 1.15f);
            for (int i = 0; i < SegmentCount; i++)
            {
                float t = i / (float)(SegmentCount - 1);
                Vector3 basePos = Vector3.Lerp(startPos, endPos, t);

                float envelope = Mathf.Sin(t * Mathf.PI);
                float lateral = Mathf.Sin(t * Mathf.PI * 2.0f - phaseTime * 2.2f) * swayAmplitude * envelope;
                Vector3 p = basePos + right * lateral;

                float groundY = SampleGuideHeight(p, basePos.y);
                float hover = Mathf.Lerp(0.55f, 0.72f, envelope) + Mathf.Sin(t * Mathf.PI * 3f - phaseTime * 2.8f) * 0.10f * envelope;
                p.y = groundY + hover;

                curvePoints[i] = p;
            }

            outerRibbon.SetPositions(curvePoints);
            innerCoreRibbon.SetPositions(curvePoints);

            ApplyGradient(outerRibbon, GoldColor, CyanColor, alpha * 0.92f);
            ApplyGradient(innerCoreRibbon, CoreIvory, new Color(0.75f, 0.99f, 1.0f, 1f), alpha);

            // Flowing trail motes drifting forward from player toward target
            float flowOffset = Application.isPlaying ? (phaseTime * 0.28f) % 1f : 0.08f;
            for (int i = 0; i < trailMotes.Count; i++)
            {
                Transform mote = trailMotes[i];
                if (mote == null) continue;

                float u = ((i / (float)MoteCount) + flowOffset) % 1f;
                Vector3 pos = EvaluateCurve(u);
                float lift = 0.24f + Mathf.Sin(phaseTime * 3.1f + i * 1.1f) * 0.14f;
                float sideDrift = Mathf.Cos(phaseTime * 2.4f + i * 1.7f) * 0.22f;
                mote.position = pos + Vector3.up * lift + right * sideDrift;

                float edgeFade = Mathf.Sin(u * Mathf.PI);
                float scale = (0.11f + (i % 3) * 0.03f) * Mathf.Clamp01(edgeFade * 1.6f) * Mathf.Clamp01(alpha * 1.2f);
                mote.localScale = Vector3.one * Mathf.Max(0.001f, scale);
            }
        }

        private Vector3 EvaluateCurve(float t)
        {
            float scaled = Mathf.Clamp01(t) * (SegmentCount - 1);
            int idx0 = Mathf.Clamp(Mathf.FloorToInt(scaled), 0, SegmentCount - 1);
            int idx1 = Mathf.Clamp(idx0 + 1, 0, SegmentCount - 1);
            float frac = scaled - idx0;
            return Vector3.Lerp(curvePoints[idx0], curvePoints[idx1], frac);
        }

        private float SampleGuideHeight(Vector3 pos, float fallbackY)
        {
            float y = fallbackY;
            if (terrain != null)
            {
                y = terrain.SampleHeight(pos) + terrain.transform.position.y;
            }
            else if (Terrain.activeTerrain != null)
            {
                y = Terrain.activeTerrain.SampleHeight(pos) + Terrain.activeTerrain.transform.position.y;
            }

            // Keep ribbon smoothly elevated over Dusk Lake water and wooden pier deck
            if (pos.x >= 55f && pos.x <= 145f && pos.z >= 145f && pos.z <= 255f && y < WaterLevel + 0.72f)
            {
                y = WaterLevel + 0.72f;
            }
            return y;
        }

        private static void ApplyGradient(LineRenderer lr, Color startCol, Color endCol, float alpha)
        {
            float a = Mathf.Clamp01(alpha);
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(startCol, 0.0f),
                    new GradientColorKey(Color.Lerp(startCol, endCol, 0.45f), 0.52f),
                    new GradientColorKey(endCol, 1.0f)
                },
                new[]
                {
                    new GradientAlphaKey(0.08f * a, 0.0f),
                    new GradientAlphaKey(a, 0.14f),
                    new GradientAlphaKey(a, 0.86f),
                    new GradientAlphaKey(0.15f * a, 1.0f)
                });
            lr.colorGradient = grad;
        }

        private Material CreateGlowUnlitMaterial(string matName, Color color, bool additive)
        {
            Shader shader = additive
                ? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                : Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");

            var mat = new Material(shader) { name = matName };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (additive)
            {
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)BlendMode.One);
                mat.SetInt("_ZWrite", 0);
                mat.SetInt("_Cull", (int)CullMode.Off);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            mat.renderQueue = additive ? 3110 : 3090;
            ownedMaterials.Add(mat);
            return mat;
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        private void OnDestroy()
        {
            if (guideRoot != null)
            {
                SafeDestroy(guideRoot);
                guideRoot = null;
            }
            for (int i = 0; i < ownedMaterials.Count; i++)
            {
                SafeDestroy(ownedMaterials[i]);
            }
            ownedMaterials.Clear();
            trailMotes.Clear();
            isBuilt = false;
            isActive = false;
        }
    }
}
