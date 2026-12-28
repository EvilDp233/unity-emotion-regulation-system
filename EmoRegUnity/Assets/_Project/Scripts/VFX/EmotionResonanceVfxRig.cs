using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace EmoReg
{
    /// <summary>
    /// Procedural healing Emotion Resonance Magic VFX rig (zero external asset dependencies):
    /// - Translucent cyan-teal hexagonal Breath Sanctuary dome (~2.8m radius, gentle 0.92..1.08x breath scale)
    /// - 6 curved 3D spiral white-cyan energy ribbon tendrils arcing upward around hero & dome
    /// - Botanical mandala ground rune ring hugging terrain beneath player
    /// - Expanding 360-degree Zephyr Bloom shockwave ring (linked to FoliageInteractionBridge)
    /// - Homing Lumina Draw curved luminous Bezier energy ribbon arc + traveling star-mote head
    /// - Graceful translucent cyan-gold stylized light-wings pair behind hero shoulders for Sylva Glide
    /// </summary>
    public sealed class EmotionResonanceVfxRig : MonoBehaviour
    {
        [Header("Sanctuary Dome Settings")]
        public float domeBaseRadius = 2.8f;
        public Vector3 domeLocalOffset = new Vector3(0f, 1.05f, 0f);
        public float runeRingRadius = 2.65f;
        public float ribbonOrbitSpinSpeed = 11f;

        [Header("Glide Wings Settings")]
        public Vector3 wingsLocalOffset = new Vector3(0f, 1.28f, -0.18f);

        private sealed class LuminaArcInstance
        {
            public GameObject Root;
            public Mesh RibbonMesh;
            public MeshFilter RibbonFilter;
            public MeshRenderer RibbonRenderer;
            public Material RibbonMaterial;
            public Transform HeadOrb;
            public Material HeadMaterial;
            public Vector3 P0;
            public Vector3 P1;
            public Vector3 P2;
            public float Elapsed;
            public float TravelDuration;
            public float TotalDuration;
            public bool Active;
        }

        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int CoreColorId = Shader.PropertyToID("_CoreColor");
        private static readonly int HexColorId = Shader.PropertyToID("_HexColor");
        private static readonly int FresnelPowerId = Shader.PropertyToID("_FresnelPower");
        private static readonly int HexScaleId = Shader.PropertyToID("_HexScale");
        private static readonly int BreathPhaseId = Shader.PropertyToID("_BreathPhase");
        private static readonly int OpacityId = Shader.PropertyToID("_Opacity");
        private static readonly int IntersectGlowId = Shader.PropertyToID("_IntersectGlow");
        private static readonly int FlowSpeedId = Shader.PropertyToID("_FlowSpeed");
        private static readonly int EdgeSoftnessId = Shader.PropertyToID("_EdgeSoftness");
        private static readonly int CoreTintId = Shader.PropertyToID("_CoreTint");
        private static readonly int LoopUvId = Shader.PropertyToID("_LoopUV");
        private static readonly int AccentColorId = Shader.PropertyToID("_AccentColor");
        private static readonly int SpinSpeedId = Shader.PropertyToID("_SpinSpeed");
        private static readonly int BandModeId = Shader.PropertyToID("_BandMode");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private readonly List<Mesh> ownedMeshes = new List<Mesh>();
        private readonly List<Material> ownedMaterials = new List<Material>();
        private readonly List<Texture2D> ownedTextures = new List<Texture2D>();
        private readonly List<GameObject> ownedObjects = new List<GameObject>();
        private readonly List<LuminaArcInstance> luminaArcs = new List<LuminaArcInstance>();

        private Transform followRoot;
        private Transform staffTipTransform;
        private bool built;

        // Sanctuary hierarchy
        private GameObject sanctuaryRoot;
        private Transform domeTransform;
        private Transform ribbonsPivot;
        private Transform runeDiscTransform;
        private Transform runeCollarTransform;
        private Material domeMaterial;
        private Material spiralRibbonMaterial;
        private Material runeRingMaterial;
        private Material runeCollarMaterial;

        // Glide wings hierarchy & twin wingtip wake trails
        private GameObject glideWingsRoot;
        private Transform leftWingPivot;
        private Transform rightWingPivot;
        private TrailRenderer leftWingTipTrail;
        private TrailRenderer rightWingTipTrail;
        private Material wingPrimaryMaterial;
        private Material wingAccentMaterial;
        private Material wingTrailMaterial;

        // Low-skimming flight VFX (meadow petal pickup + Dusk Lake mist spray)
        private GameObject lowSkimRoot;
        private ParticleSystem lowSkimPetalSystem;
        private ParticleSystem lowSkimLakeMistSystem;
        private bool lowSkimActive;
        private bool lowSkimOverWater;
        private float lowSkimSpeed01;
        private float glideBankAngleDeg;
        private Vector3 lastTrailAnchorPos;
        private bool hasLastTrailAnchorPos;

        // Zephyr Bloom hierarchy (world space)
        private GameObject zephyrRingRoot;
        private Material zephyrMainMaterial;
        private Material zephyrCrestMaterial;
        private bool zephyrPlaying;
        private bool zephyrShowcaseLocked;
        private float zephyrElapsed;
        private float zephyrDuration = 1.65f;
        private float zephyrMaxRadius = 14f;
        private Vector3 zephyrOrigin;

        // Lumina Draw shared head mesh & container
        private GameObject worldEffectsRoot;
        private Mesh starOrbMesh;

        // Runtime animation states
        private bool breathSanctuaryActive;
        private float breathPhase01 = 0.5f;
        private float domeCurrentOpacity;
        private bool glideWingsActive;
        private float wingsCurrentOpacity;

        public bool IsBreathSanctuaryActive => breathSanctuaryActive;
        public bool IsGlideWingsActive => glideWingsActive;
        public float CurrentBreathPhase => breathPhase01;
        public bool IsLowSkimmingVfxActive => lowSkimActive;
        public bool IsLowSkimmingOverWater => lowSkimOverWater;

        public void Initialize(Transform playerRoot, Transform staffTip = null)
        {
            followRoot = playerRoot != null ? playerRoot : transform;
            staffTipTransform = staffTip;

            EnsureBuilt();
            BindHierarchyParents();
            SyncRuneRingToGround();
        }

        public void SetBreathSanctuaryActive(bool active, float breathPhase01 = 0.5f)
        {
            EnsureBuilt();
            breathSanctuaryActive = active;
            this.breathPhase01 = Mathf.Clamp01(breathPhase01);

            if (!Application.isPlaying)
            {
                domeCurrentOpacity = active ? 1f : 0f;
                ApplySanctuaryVisuals();
            }
            else if (active && sanctuaryRoot != null)
            {
                sanctuaryRoot.SetActive(true);
                ApplySanctuaryVisuals();
            }
        }

        public void UpdateBreathPhase(float breathPhase01)
        {
            EnsureBuilt();
            this.breathPhase01 = Mathf.Clamp01(breathPhase01);
            ApplySanctuaryVisuals();
        }

        public void PlayLuminaDraw(Vector3 fromPos, Vector3 targetPos)
        {
            EnsureBuilt();

            Vector3 startPos = fromPos;
            if (startPos.sqrMagnitude < 0.0001f)
            {
                if (staffTipTransform != null)
                    startPos = staffTipTransform.position;
                else if (followRoot != null)
                    startPos = followRoot.position + Vector3.up * 1.45f;
            }

            Vector3 endPos = targetPos;
            if ((endPos - startPos).sqrMagnitude < 0.04f)
                endPos = startPos + (followRoot != null ? followRoot.forward : Vector3.forward) * 3.5f + Vector3.up * 0.6f;

            LuminaArcInstance arc = AcquireLuminaArc();
            Vector3 chord = endPos - startPos;
            float dist = chord.magnitude;
            Vector3 dir = chord / Mathf.Max(0.001f, dist);
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            if (side.sqrMagnitude < 0.001f)
                side = Vector3.right;
            else
                side.Normalize();

            float sideSign = (luminaArcs.IndexOf(arc) % 2 == 0) ? 1f : -1f;
            float archHeight = Mathf.Clamp(dist * 0.28f, 0.75f, 3.2f);
            float lateralSweep = Mathf.Clamp(dist * 0.14f, 0.35f, 1.8f) * sideSign;

            arc.P0 = startPos;
            arc.P2 = endPos;
            arc.P1 = (startPos + endPos) * 0.5f + Vector3.up * archHeight + side * lateralSweep;
            arc.TravelDuration = Mathf.Clamp(0.45f + dist * 0.032f, 0.55f, 1.05f);
            arc.TotalDuration = arc.TravelDuration + 0.50f;
            arc.Elapsed = Application.isPlaying ? 0f : arc.TravelDuration * 0.68f;
            arc.Active = true;

            RebuildBezierCrossRibbonMesh(arc.RibbonMesh, arc.P0, arc.P1, arc.P2, 24, 0.045f, 0.13f, 0.035f);
            arc.Root.SetActive(true);
            UpdateLuminaArcVisual(arc);
        }

        public void PlayZephyrBloom(Vector3 centerPos, float maxRadius = 14f)
        {
            EnsureBuilt();

            zephyrShowcaseLocked = false;
            zephyrOrigin = centerPos;
            zephyrMaxRadius = Mathf.Max(2f, maxRadius);
            zephyrDuration = 1.65f;
            zephyrElapsed = 0f;
            zephyrPlaying = true;

            if (zephyrRingRoot != null)
            {
                zephyrRingRoot.transform.position = centerPos + Vector3.up * 0.42f;
                zephyrRingRoot.transform.localScale = Vector3.one * 0.75f;
                zephyrRingRoot.SetActive(true);
            }

            if (FoliageInteractionBridge.Instance != null)
                FoliageInteractionBridge.Instance.TriggerMagicPulse(centerPos, zephyrMaxRadius, 1.8f, 1.0f);

            UpdateZephyrRingVisual(0f, 0f);
        }

        public void SetGlideWingsActive(bool active)
        {
            EnsureBuilt();
            glideWingsActive = active;

            if (!active)
            {
                SetLowSkimmingVfxState(false, false, 0f);
                SetWingtipTrailsEmitting(false, clear: true);
            }

            if (!Application.isPlaying)
            {
                wingsCurrentOpacity = active ? 1f : 0f;
                ApplyGlideWingsVisuals(0f);
            }
            else if (active && glideWingsRoot != null)
            {
                glideWingsRoot.SetActive(true);
                ApplyGlideWingsVisuals(Time.time);
            }
        }

        /// <summary>
        /// Drives meadow flower-petal pickup particles or Dusk Lake mist spray when low-skimming during Sylva Glide.
        /// </summary>
        public void SetLowSkimmingVfxState(bool active, bool overWater, float speed01)
        {
            EnsureBuilt();
            lowSkimActive = active;
            lowSkimOverWater = active && overWater;
            lowSkimSpeed01 = Mathf.Clamp01(speed01);
            ApplyLowSkimmingVisuals();
        }

        /// <summary>
        /// Gently tilts the light-wings rig to follow ThirdPersonMotor.CurrentBankAngle during sweeping turns.
        /// </summary>
        public void SetGlideBankAngle(float bankAngleDeg)
        {
            glideBankAngleDeg = Mathf.Clamp(bankAngleDeg, -32f, 32f);
        }

        /// <summary>
        /// Deterministically snaps dome, ribbons, rune ring, glide wings, and Zephyr Bloom ring
        /// for EditMode/PlayMode visual verification screenshots.
        /// </summary>
        public void ApplyShowcasePose(bool domeOn, float breathPhase01, bool wingsOn, bool zephyrRingOn)
        {
            EnsureBuilt();
            BindHierarchyParents();

            breathSanctuaryActive = domeOn;
            this.breathPhase01 = Mathf.Clamp01(breathPhase01);
            domeCurrentOpacity = domeOn ? 1f : 0f;
            if (ribbonsPivot != null)
                ribbonsPivot.localRotation = Quaternion.Euler(0f, 18f, 0f);
            ApplySanctuaryVisuals();
            SyncRuneRingToGround();

            glideWingsActive = wingsOn;
            wingsCurrentOpacity = wingsOn ? 1f : 0f;
            ApplyGlideWingsVisuals(0.65f);

            Vector3 heroPos = followRoot != null ? followRoot.position : transform.position;
            if (zephyrRingOn)
            {
                zephyrShowcaseLocked = true;
                zephyrPlaying = true;
                zephyrOrigin = heroPos;
                zephyrMaxRadius = 14f;
                const float showcaseRadius = 4.8f;

                if (zephyrRingRoot != null)
                {
                    zephyrRingRoot.SetActive(true);
                    zephyrRingRoot.transform.position = heroPos + Vector3.up * 0.42f;
                    zephyrRingRoot.transform.rotation = Quaternion.identity;
                    zephyrRingRoot.transform.localScale = new Vector3(showcaseRadius, 1.15f, showcaseRadius);
                }

                SetMaterialFloat(zephyrMainMaterial, OpacityId, 1.05f);
                SetMaterialFloat(zephyrCrestMaterial, OpacityId, 0.92f);

                if (FoliageInteractionBridge.Instance != null)
                    FoliageInteractionBridge.Instance.ApplyPreviewState(heroPos, Vector3.zero, heroPos, showcaseRadius, 0.95f);
            }
            else
            {
                zephyrShowcaseLocked = false;
                zephyrPlaying = false;
                if (zephyrRingRoot != null)
                    zephyrRingRoot.SetActive(false);
            }
        }

        private void LateUpdate()
        {
            if (!built || !Application.isPlaying)
                return;

            float dt = Time.deltaTime;
            float time = Time.time;

            // 1. Breath Sanctuary fade, breath scale, spiral ribbon orbit, and terrain-hugging rune disc
            float targetDomeOpacity = breathSanctuaryActive ? 1f : 0f;
            if (Mathf.Abs(domeCurrentOpacity - targetDomeOpacity) > 0.001f)
                domeCurrentOpacity = Mathf.MoveTowards(domeCurrentOpacity, targetDomeOpacity, dt * 2.8f);

            if (domeCurrentOpacity > 0.001f)
            {
                if (ribbonsPivot != null)
                    ribbonsPivot.Rotate(Vector3.up, ribbonOrbitSpinSpeed * dt, Space.Self);

                ApplySanctuaryVisuals();
                SyncRuneRingToGround();
            }
            else if (sanctuaryRoot != null && sanctuaryRoot.activeSelf)
            {
                sanctuaryRoot.SetActive(false);
            }

            // 2. Sylva Glide light-wings fade & serene flapping sway
            float targetWingsOpacity = glideWingsActive ? 1f : 0f;
            if (Mathf.Abs(wingsCurrentOpacity - targetWingsOpacity) > 0.001f)
                wingsCurrentOpacity = Mathf.MoveTowards(wingsCurrentOpacity, targetWingsOpacity, dt * 3.4f);

            if (wingsCurrentOpacity > 0.001f)
                ApplyGlideWingsVisuals(time);
            else if (glideWingsRoot != null && glideWingsRoot.activeSelf)
            {
                SetWingtipTrailsEmitting(false, clear: true);
                glideWingsRoot.SetActive(false);
            }

            // Guard twin wingtip trails against teleport leaps
            if (followRoot != null)
            {
                Vector3 curPos = followRoot.position;
                if (hasLastTrailAnchorPos && (curPos - lastTrailAnchorPos).sqrMagnitude > 25f)
                {
                    if (leftWingTipTrail != null) leftWingTipTrail.Clear();
                    if (rightWingTipTrail != null) rightWingTipTrail.Clear();
                }
                lastTrailAnchorPos = curPos;
                hasLastTrailAnchorPos = true;
            }

            // 3. Expanding Zephyr Bloom shockwave ring
            if (zephyrPlaying && !zephyrShowcaseLocked)
            {
                zephyrElapsed += dt;
                float t = Mathf.Clamp01(zephyrElapsed / Mathf.Max(0.1f, zephyrDuration));
                if (t >= 1f)
                {
                    zephyrPlaying = false;
                    if (zephyrRingRoot != null)
                        zephyrRingRoot.SetActive(false);
                }
                else
                {
                    UpdateZephyrRingVisual(t, dt);
                }
            }

            // 4. Homing Lumina Draw curved ribbons
            for (int i = 0; i < luminaArcs.Count; i++)
            {
                LuminaArcInstance arc = luminaArcs[i];
                if (!arc.Active)
                    continue;

                arc.Elapsed += dt;
                if (arc.Elapsed >= arc.TotalDuration)
                {
                    arc.Active = false;
                    if (arc.Root != null)
                        arc.Root.SetActive(false);
                    continue;
                }

                UpdateLuminaArcVisual(arc);
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < ownedObjects.Count; i++)
                SafeDestroy(ownedObjects[i]);
            ownedObjects.Clear();

            for (int i = 0; i < ownedMeshes.Count; i++)
                SafeDestroy(ownedMeshes[i]);
            ownedMeshes.Clear();

            for (int i = 0; i < ownedMaterials.Count; i++)
                SafeDestroy(ownedMaterials[i]);
            ownedMaterials.Clear();

            for (int i = 0; i < ownedTextures.Count; i++)
                SafeDestroy(ownedTextures[i]);
            ownedTextures.Clear();

            luminaArcs.Clear();
            built = false;
        }

        private void EnsureBuilt()
        {
            if (built && sanctuaryRoot != null && glideWingsRoot != null && zephyrRingRoot != null)
                return;

            if (followRoot == null)
                followRoot = transform;

            Shader domeShader = FindShaderSafe("EmoReg/EmotionBarrierDomeURP");
            Shader ribbonShader = FindShaderSafe("EmoReg/EnergyRibbonURP");
            Shader runeShader = FindShaderSafe("EmoReg/GroundRuneRingURP");
            Shader unlitShader = FindShaderSafe("Universal Render Pipeline/Unlit");

            BuildMaterials(domeShader, ribbonShader, runeShader);
            BuildSanctuaryRig();
            BuildGlideWingsRig();
            BuildLowSkimmingVfxRig();
            BuildWorldEffectsRig(ribbonShader, unlitShader);

            built = true;
            BindHierarchyParents();

            // Start hidden cleanly until activated
            sanctuaryRoot.SetActive(false);
            glideWingsRoot.SetActive(false);
            zephyrRingRoot.SetActive(false);
            ApplyLowSkimmingVisuals();
        }

        private void BindHierarchyParents()
        {
            Transform anchor = followRoot != null ? followRoot : transform;

            if (sanctuaryRoot != null)
            {
                sanctuaryRoot.transform.SetParent(anchor, false);
                sanctuaryRoot.transform.localPosition = Vector3.zero;
                sanctuaryRoot.transform.localRotation = Quaternion.identity;
                sanctuaryRoot.transform.localScale = Vector3.one;
            }

            if (glideWingsRoot != null)
            {
                glideWingsRoot.transform.SetParent(anchor, false);
                glideWingsRoot.transform.localPosition = wingsLocalOffset;
                glideWingsRoot.transform.localRotation = Quaternion.identity;
                glideWingsRoot.transform.localScale = Vector3.one;
            }

            if (lowSkimRoot != null)
            {
                lowSkimRoot.transform.SetParent(anchor, false);
                lowSkimRoot.transform.localPosition = Vector3.zero;
                lowSkimRoot.transform.localRotation = Quaternion.identity;
                lowSkimRoot.transform.localScale = Vector3.one;
            }
        }

        private void BuildMaterials(Shader domeShader, Shader ribbonShader, Shader runeShader)
        {
            domeMaterial = CreateOwnedMaterial(domeShader, "M_Vfx_EmotionBarrierDome");
            SetMaterialColor(domeMaterial, CoreColorId, new Color(0.08f, 0.74f, 0.92f, 0.34f));
            SetMaterialColor(domeMaterial, HexColorId, new Color(0.20f, 0.96f, 1.0f, 1.0f) * 1.48f);
            SetMaterialFloat(domeMaterial, FresnelPowerId, 2.50f);
            SetMaterialFloat(domeMaterial, HexScaleId, 8.5f);
            SetMaterialFloat(domeMaterial, BreathPhaseId, 0.5f);
            SetMaterialFloat(domeMaterial, OpacityId, 1.0f);
            SetMaterialFloat(domeMaterial, IntersectGlowId, 1.95f);

            spiralRibbonMaterial = CreateOwnedMaterial(ribbonShader, "M_Vfx_SpiralEnergyRibbons");
            SetMaterialColor(spiralRibbonMaterial, ColorId, new Color(0.42f, 0.98f, 1.0f, 1.0f) * 1.45f);
            SetMaterialColor(spiralRibbonMaterial, CoreTintId, new Color(0.95f, 1.0f, 1.0f, 1.0f) * 1.65f);
            SetMaterialFloat(spiralRibbonMaterial, FlowSpeedId, 1.25f);
            SetMaterialFloat(spiralRibbonMaterial, OpacityId, 1.10f);
            SetMaterialFloat(spiralRibbonMaterial, EdgeSoftnessId, 0.46f);
            SetMaterialFloat(spiralRibbonMaterial, LoopUvId, 0f);

            runeRingMaterial = CreateOwnedMaterial(runeShader, "M_Vfx_BotanicalGroundRune");
            SetMaterialColor(runeRingMaterial, ColorId, new Color(0.32f, 0.98f, 0.92f, 1.0f) * 1.85f);
            SetMaterialColor(runeRingMaterial, AccentColorId, new Color(1.0f, 0.86f, 0.48f, 1.0f) * 1.55f);
            SetMaterialFloat(runeRingMaterial, SpinSpeedId, 0.30f);
            SetMaterialFloat(runeRingMaterial, BreathPhaseId, 0.5f);
            SetMaterialFloat(runeRingMaterial, OpacityId, 1.25f);
            SetMaterialFloat(runeRingMaterial, BandModeId, 0f);

            runeCollarMaterial = CreateOwnedMaterial(runeShader, "M_Vfx_BotanicalRuneCollar");
            SetMaterialColor(runeCollarMaterial, ColorId, new Color(0.34f, 0.99f, 0.93f, 1.0f) * 2.05f);
            SetMaterialColor(runeCollarMaterial, AccentColorId, new Color(1.0f, 0.88f, 0.54f, 1.0f) * 1.55f);
            SetMaterialFloat(runeCollarMaterial, SpinSpeedId, 0.36f);
            SetMaterialFloat(runeCollarMaterial, BreathPhaseId, 0.5f);
            SetMaterialFloat(runeCollarMaterial, OpacityId, 1.30f);
            SetMaterialFloat(runeCollarMaterial, BandModeId, 1f);

            wingPrimaryMaterial = CreateOwnedMaterial(ribbonShader, "M_Vfx_GlideWingsCyan");
            SetMaterialColor(wingPrimaryMaterial, ColorId, new Color(0.35f, 0.96f, 1.0f, 1.0f) * 1.35f);
            SetMaterialColor(wingPrimaryMaterial, CoreTintId, new Color(0.94f, 1.0f, 1.0f, 1.0f) * 1.45f);
            SetMaterialFloat(wingPrimaryMaterial, FlowSpeedId, 0.95f);
            SetMaterialFloat(wingPrimaryMaterial, OpacityId, 0.95f);
            SetMaterialFloat(wingPrimaryMaterial, EdgeSoftnessId, 0.52f);
            SetMaterialFloat(wingPrimaryMaterial, LoopUvId, 0f);

            wingAccentMaterial = CreateOwnedMaterial(ribbonShader, "M_Vfx_GlideWingsGold");
            SetMaterialColor(wingAccentMaterial, ColorId, new Color(1.0f, 0.84f, 0.46f, 1.0f) * 1.30f);
            SetMaterialColor(wingAccentMaterial, CoreTintId, new Color(1.0f, 0.98f, 0.86f, 1.0f) * 1.40f);
            SetMaterialFloat(wingAccentMaterial, FlowSpeedId, 1.15f);
            SetMaterialFloat(wingAccentMaterial, OpacityId, 0.85f);
            SetMaterialFloat(wingAccentMaterial, EdgeSoftnessId, 0.48f);
            SetMaterialFloat(wingAccentMaterial, LoopUvId, 0f);

            zephyrMainMaterial = CreateOwnedMaterial(ribbonShader, "M_Vfx_ZephyrBloomMain");
            SetMaterialColor(zephyrMainMaterial, ColorId, new Color(0.16f, 0.96f, 0.82f, 1.0f) * 1.48f);
            SetMaterialColor(zephyrMainMaterial, CoreTintId, new Color(0.84f, 1.0f, 0.96f, 1.0f) * 1.55f);
            SetMaterialFloat(zephyrMainMaterial, FlowSpeedId, 2.2f);
            SetMaterialFloat(zephyrMainMaterial, OpacityId, 1.05f);
            SetMaterialFloat(zephyrMainMaterial, EdgeSoftnessId, 0.55f);
            SetMaterialFloat(zephyrMainMaterial, LoopUvId, 1f);

            zephyrCrestMaterial = CreateOwnedMaterial(ribbonShader, "M_Vfx_ZephyrBloomCrest");
            SetMaterialColor(zephyrCrestMaterial, ColorId, new Color(0.96f, 0.92f, 0.52f, 1.0f) * 1.35f);
            SetMaterialColor(zephyrCrestMaterial, CoreTintId, new Color(1.0f, 1.0f, 0.92f, 1.0f) * 1.45f);
            SetMaterialFloat(zephyrCrestMaterial, FlowSpeedId, -1.75f);
            SetMaterialFloat(zephyrCrestMaterial, OpacityId, 0.85f);
            SetMaterialFloat(zephyrCrestMaterial, EdgeSoftnessId, 0.50f);
            SetMaterialFloat(zephyrCrestMaterial, LoopUvId, 1f);
        }

        private void BuildSanctuaryRig()
        {
            sanctuaryRoot = CreateOwnedObject("Vfx_BreathSanctuaryRoot", followRoot);

            // 1. Translucent Cyan-Teal Hexagonal Breathing Dome
            GameObject domeGo = CreateOwnedObject("HexBarrierDome", sanctuaryRoot.transform);
            domeTransform = domeGo.transform;
            domeTransform.localPosition = domeLocalOffset;
            Mesh domeMesh = CreateSphereMesh("Procedural_BarrierDome", domeBaseRadius, 36, 48);
            AttachMeshRenderer(domeGo, domeMesh, domeMaterial);

            // 2. Six 3D Curved Spiral Energy Ribbons (Small Magic flowing tendrils)
            GameObject ribbonsGo = CreateOwnedObject("SpiralEnergyRibbons", sanctuaryRoot.transform);
            ribbonsPivot = ribbonsGo.transform;
            ribbonsPivot.localPosition = Vector3.zero;
            Mesh combinedRibbons = CreateSpiralRibbonsMesh("Procedural_SpiralEnergyRibbons", 6, domeBaseRadius);
            AttachMeshRenderer(ribbonsGo, combinedRibbons, spiralRibbonMaterial);

            // 3. Botanical Mandala Ground Rune Ring (gentle raised saucer hovering cleanly over parted grass roots)
            GameObject runeGo = CreateOwnedObject("BotanicalGroundRuneRing", sanctuaryRoot.transform);
            runeDiscTransform = runeGo.transform;
            runeDiscTransform.localPosition = new Vector3(0f, 0.36f, 0f);
            Mesh runeMesh = CreateGroundDiscMesh("Procedural_GroundRuneDisc", runeRingRadius, 36);
            AttachMeshRenderer(runeGo, runeMesh, runeRingMaterial);

            // 4. Upright Botanical Rune-Glyph Halo Collar (luminous cyan flora sigils rising crisply above waist-high grass)
            GameObject collarGo = CreateOwnedObject("BotanicalRuneCollar", sanctuaryRoot.transform);
            runeCollarTransform = collarGo.transform;
            runeCollarTransform.localPosition = new Vector3(0f, 0.36f, 0f);
            Mesh collarMesh = CreateVerticalRuneCollarMesh("Procedural_BotanicalRuneCollar", 1.24f, 0.68f, 0.14f, 48);
            AttachMeshRenderer(collarGo, collarMesh, runeCollarMaterial);
        }

        private void BuildGlideWingsRig()
        {
            glideWingsRoot = CreateOwnedObject("Vfx_SylvaGlideWingsRoot", followRoot);
            glideWingsRoot.transform.localPosition = wingsLocalOffset;

            GameObject leftGo = CreateOwnedObject("Wing_Left", glideWingsRoot.transform);
            leftWingPivot = leftGo.transform;
            leftWingPivot.localPosition = new Vector3(-0.12f, 0f, 0f);

            GameObject rightGo = CreateOwnedObject("Wing_Right", glideWingsRoot.transform);
            rightWingPivot = rightGo.transform;
            rightWingPivot.localPosition = new Vector3(0.12f, 0f, 0f);

            Mesh leftPrimaryMesh = CreateStylizedWingMesh("Procedural_GlideWingLeft_Primary", -1f, false);
            Mesh leftAccentMesh = CreateStylizedWingMesh("Procedural_GlideWingLeft_Accent", -1f, true);
            Mesh rightPrimaryMesh = CreateStylizedWingMesh("Procedural_GlideWingRight_Primary", 1f, false);
            Mesh rightAccentMesh = CreateStylizedWingMesh("Procedural_GlideWingRight_Accent", 1f, true);

            GameObject leftPrimaryGo = CreateOwnedObject("PrimaryPlumes", leftWingPivot);
            AttachMeshRenderer(leftPrimaryGo, leftPrimaryMesh, wingPrimaryMaterial);
            GameObject leftAccentGo = CreateOwnedObject("GoldFiligree", leftWingPivot);
            AttachMeshRenderer(leftAccentGo, leftAccentMesh, wingAccentMaterial);

            GameObject rightPrimaryGo = CreateOwnedObject("PrimaryPlumes", rightWingPivot);
            AttachMeshRenderer(rightPrimaryGo, rightPrimaryMesh, wingPrimaryMaterial);
            GameObject rightAccentGo = CreateOwnedObject("GoldFiligree", rightWingPivot);
            AttachMeshRenderer(rightAccentGo, rightAccentMesh, wingAccentMaterial);

            // Twin wingtip glowing wake trails (using EmoReg/EnergyRibbonURP for vertex-color + luminous core spine)
            Shader trailShader = FindShaderSafe("EmoReg/EnergyRibbonURP");
            wingTrailMaterial = CreateOwnedMaterial(trailShader, "M_Vfx_WingtipWakeTrail");
            SetMaterialColor(wingTrailMaterial, ColorId, new Color(0.55f, 0.98f, 1.00f, 1f) * 1.35f);
            SetMaterialColor(wingTrailMaterial, CoreTintId, new Color(0.96f, 1.00f, 0.94f, 1f) * 1.50f);
            SetMaterialFloat(wingTrailMaterial, FlowSpeedId, 1.65f);
            SetMaterialFloat(wingTrailMaterial, OpacityId, 1.25f);
            SetMaterialFloat(wingTrailMaterial, EdgeSoftnessId, 0.55f);
            SetMaterialFloat(wingTrailMaterial, LoopUvId, 1f);

            leftWingTipTrail = BuildWingtipTrail("WingTipTrail_Left", leftWingPivot, new Vector3(-1.46f, 0.72f, -0.48f));
            rightWingTipTrail = BuildWingtipTrail("WingTipTrail_Right", rightWingPivot, new Vector3(1.46f, 0.72f, -0.48f));
        }

        private TrailRenderer BuildWingtipTrail(string trailName, Transform parent, Vector3 tipLocalPos)
        {
            GameObject go = CreateOwnedObject(trailName, parent);
            go.transform.localPosition = tipLocalPos;

            TrailRenderer tr = go.AddComponent<TrailRenderer>();
            tr.time = 0.68f;
            tr.minVertexDistance = 0.08f;
            tr.autodestruct = false;
            tr.numCapVertices = 3;
            tr.numCornerVertices = 2;
            tr.textureMode = LineTextureMode.Stretch;
            tr.widthMultiplier = 0.24f;
            tr.widthCurve = new AnimationCurve(
                new Keyframe(0f, 1.0f),
                new Keyframe(0.45f, 0.52f),
                new Keyframe(1.0f, 0.02f));

            Gradient grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.48f, 0.98f, 1.00f), 0f),
                    new GradientColorKey(new Color(1.00f, 0.88f, 0.56f), 0.55f),
                    new GradientColorKey(new Color(0.68f, 0.96f, 1.00f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.84f, 0f),
                    new GradientAlphaKey(0.46f, 0.52f),
                    new GradientAlphaKey(0f, 1f)
                });
            tr.colorGradient = grad;
            tr.sharedMaterial = wingTrailMaterial;
            tr.shadowCastingMode = ShadowCastingMode.Off;
            tr.receiveShadows = false;
            tr.lightProbeUsage = LightProbeUsage.Off;
            tr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            tr.emitting = false;
            return tr;
        }

        private void BuildLowSkimmingVfxRig()
        {
            lowSkimRoot = CreateOwnedObject("Vfx_LowSkimEffectsRoot", followRoot);

            Shader psShader = FindShaderSafe("Universal Render Pipeline/Particles/Unlit");

            // 1. Low-skimming meadow flower petal pickup particles
            Texture2D petalTex = CreateProceduralPetalTexture(24);
            ownedTextures.Add(petalTex);
            Material petalMat = CreateOwnedMaterial(psShader, "M_Vfx_LowSkimPetals");
            if (petalMat.HasProperty("_BaseMap")) petalMat.SetTexture("_BaseMap", petalTex);
            SetMaterialColor(petalMat, BaseColorId, Color.white);
            if (petalMat.HasProperty("_Surface")) petalMat.SetFloat("_Surface", 1f);
            if (petalMat.HasProperty("_Blend")) petalMat.SetFloat("_Blend", 0f);
            if (petalMat.HasProperty("_SrcBlend")) petalMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (petalMat.HasProperty("_DstBlend")) petalMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (petalMat.HasProperty("_ZWrite")) petalMat.SetFloat("_ZWrite", 0f);
            petalMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            petalMat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            petalMat.SetOverrideTag("RenderType", "Transparent");
            petalMat.renderQueue = (int)RenderQueue.Transparent;

            GameObject petalGo = CreateOwnedObject("LowSkimPetalPickup", lowSkimRoot.transform);
            petalGo.transform.localPosition = new Vector3(0f, 0.28f, 0.05f);
            lowSkimPetalSystem = petalGo.AddComponent<ParticleSystem>();
            lowSkimPetalSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var pMain = lowSkimPetalSystem.main;
            pMain.simulationSpace = ParticleSystemSimulationSpace.World;
            pMain.loop = true;
            pMain.playOnAwake = false;
            pMain.startLifetime = new ParticleSystem.MinMaxCurve(1.05f, 1.65f);
            pMain.startSpeed = new ParticleSystem.MinMaxCurve(1.0f, 2.5f);
            pMain.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.18f);
            pMain.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.78f, 0.86f, 0.94f),
                new Color(1.00f, 0.90f, 0.56f, 0.92f));
            pMain.maxParticles = 96;

            var pEmission = lowSkimPetalSystem.emission;
            pEmission.enabled = false;
            pEmission.rateOverTime = 0f;

            var pShape = lowSkimPetalSystem.shape;
            pShape.shapeType = ParticleSystemShapeType.Circle;
            pShape.radius = 1.15f;
            pShape.rotation = new Vector3(-90f, 0f, 0f);

            var pVel = lowSkimPetalSystem.velocityOverLifetime;
            pVel.enabled = true;
            pVel.space = ParticleSystemSimulationSpace.Local;
            pVel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            pVel.y = new ParticleSystem.MinMaxCurve(0.8f, 2.0f);
            pVel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            pVel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
            pVel.orbitalY = new ParticleSystem.MinMaxCurve(1.6f, 3.0f);
            pVel.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);

            var pPr = lowSkimPetalSystem.GetComponent<ParticleSystemRenderer>();
            pPr.sharedMaterial = petalMat;
            pPr.shadowCastingMode = ShadowCastingMode.Off;
            pPr.receiveShadows = false;

            // 2. Low-skimming Dusk Lake mist spray
            Texture2D mistTex = CreateProceduralMistTexture(24);
            ownedTextures.Add(mistTex);
            Material mistMat = CreateOwnedMaterial(psShader, "M_Vfx_LowSkimLakeMist");
            if (mistMat.HasProperty("_BaseMap")) mistMat.SetTexture("_BaseMap", mistTex);
            SetMaterialColor(mistMat, BaseColorId, new Color(0.84f, 0.98f, 1.00f, 0.72f));
            if (mistMat.HasProperty("_Surface")) mistMat.SetFloat("_Surface", 1f);
            if (mistMat.HasProperty("_Blend")) mistMat.SetFloat("_Blend", 0f);
            if (mistMat.HasProperty("_SrcBlend")) mistMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mistMat.HasProperty("_DstBlend")) mistMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mistMat.HasProperty("_ZWrite")) mistMat.SetFloat("_ZWrite", 0f);
            mistMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mistMat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mistMat.SetOverrideTag("RenderType", "Transparent");
            mistMat.renderQueue = (int)RenderQueue.Transparent;

            GameObject mistGo = CreateOwnedObject("LowSkimLakeMist", lowSkimRoot.transform);
            mistGo.transform.localPosition = new Vector3(0f, 0.16f, -0.20f);
            lowSkimLakeMistSystem = mistGo.AddComponent<ParticleSystem>();
            lowSkimLakeMistSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var mMain = lowSkimLakeMistSystem.main;
            mMain.simulationSpace = ParticleSystemSimulationSpace.World;
            mMain.loop = true;
            mMain.playOnAwake = false;
            mMain.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 1.30f);
            mMain.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.1f);
            mMain.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.56f);
            mMain.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.78f, 0.97f, 1.00f, 0.65f),
                new Color(0.98f, 1.00f, 1.00f, 0.52f));
            mMain.maxParticles = 96;

            var mEmission = lowSkimLakeMistSystem.emission;
            mEmission.enabled = false;
            mEmission.rateOverTime = 0f;

            var mShape = lowSkimLakeMistSystem.shape;
            mShape.shapeType = ParticleSystemShapeType.Cone;
            mShape.angle = 36f;
            mShape.radius = 0.62f;
            mShape.rotation = new Vector3(-28f, 180f, 0f);

            var mSize = lowSkimLakeMistSystem.sizeOverLifetime;
            mSize.enabled = true;
            mSize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(1f, 1.45f)));

            var mCol = lowSkimLakeMistSystem.colorOverLifetime;
            mCol.enabled = true;
            Gradient mGrad = new Gradient();
            mGrad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.84f, 0.98f, 1f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.68f, 0.18f), new GradientAlphaKey(0f, 1f) });
            mCol.color = new ParticleSystem.MinMaxGradient(mGrad);

            var mPr = lowSkimLakeMistSystem.GetComponent<ParticleSystemRenderer>();
            mPr.sharedMaterial = mistMat;
            mPr.shadowCastingMode = ShadowCastingMode.Off;
            mPr.receiveShadows = false;
        }

        private void ApplyLowSkimmingVisuals()
        {
            if (lowSkimPetalSystem != null)
            {
                bool emitPetals = lowSkimActive && !lowSkimOverWater;
                var em = lowSkimPetalSystem.emission;
                em.enabled = emitPetals;
                em.rateOverTime = emitPetals ? Mathf.Lerp(14f, 40f, lowSkimSpeed01) : 0f;
                if (emitPetals && !lowSkimPetalSystem.isPlaying) lowSkimPetalSystem.Play();
                else if (!emitPetals && lowSkimPetalSystem.isPlaying) lowSkimPetalSystem.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }

            if (lowSkimLakeMistSystem != null)
            {
                bool emitMist = lowSkimActive && lowSkimOverWater;
                var em = lowSkimLakeMistSystem.emission;
                em.enabled = emitMist;
                em.rateOverTime = emitMist ? Mathf.Lerp(18f, 52f, lowSkimSpeed01) : 0f;
                if (emitMist && !lowSkimLakeMistSystem.isPlaying) lowSkimLakeMistSystem.Play();
                else if (!emitMist && lowSkimLakeMistSystem.isPlaying) lowSkimLakeMistSystem.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        private void SetWingtipTrailsEmitting(bool emit, bool clear)
        {
            if (leftWingTipTrail != null)
            {
                leftWingTipTrail.emitting = emit;
                if (clear) leftWingTipTrail.Clear();
            }
            if (rightWingTipTrail != null)
            {
                rightWingTipTrail.emitting = emit;
                if (clear) rightWingTipTrail.Clear();
            }
        }

        private static Texture2D CreateProceduralPetalTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                float ny = (y - half) / half;
                for (int x = 0; x < size; x++)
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
            return tex;
        }

        private static Texture2D CreateProceduralMistTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                float ny = (y - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - half) / half;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = Mathf.Pow(Mathf.Clamp01(1f - d), 1.85f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return tex;
        }

        private void BuildWorldEffectsRig(Shader ribbonShader, Shader unlitShader)
        {
            worldEffectsRoot = CreateOwnedObject("Vfx_WorldResonanceEffects", null);
            worldEffectsRoot.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            worldEffectsRoot.transform.localScale = Vector3.one;

            // Expanding Zephyr Bloom Shockwave Ring (flared emerald-cyan skirt + upper dawn-gold crest)
            zephyrRingRoot = CreateOwnedObject("ZephyrBloomRing", worldEffectsRoot.transform);
            Mesh mainRingMesh = CreateFlaredWindRingMesh("Procedural_ZephyrMainRing", 1.0f, 0.72f, 0.24f, 48, 3f);
            Mesh crestRingMesh = CreateFlaredWindRingMesh("Procedural_ZephyrCrestRing", 1.06f, 0.34f, 0.14f, 48, 2f);

            GameObject mainRingGo = CreateOwnedObject("MainWindBand", zephyrRingRoot.transform);
            AttachMeshRenderer(mainRingGo, mainRingMesh, zephyrMainMaterial);

            GameObject crestRingGo = CreateOwnedObject("UpperCrestBand", zephyrRingRoot.transform);
            crestRingGo.transform.localPosition = new Vector3(0f, 0.28f, 0f);
            AttachMeshRenderer(crestRingGo, crestRingMesh, zephyrCrestMaterial);

            // Lumina Draw homing ribbon pool (3 concurrent arcs)
            starOrbMesh = CreateSphereMesh("Procedural_LuminaStarHead", 0.11f, 10, 14);
            for (int i = 0; i < 3; i++)
            {
                GameObject arcRoot = CreateOwnedObject($"LuminaDrawArc_{i}", worldEffectsRoot.transform);
                Mesh arcMesh = new Mesh { name = $"Procedural_LuminaRibbon_{i}" };
                arcMesh.MarkDynamic();
                ownedMeshes.Add(arcMesh);

                Material arcMat = CreateOwnedMaterial(ribbonShader, $"M_Vfx_LuminaRibbon_{i}");
                SetMaterialColor(arcMat, ColorId, new Color(0.45f, 0.98f, 1.0f, 1.0f) * 1.60f);
                SetMaterialColor(arcMat, CoreTintId, new Color(1.0f, 0.94f, 0.74f, 1.0f) * 1.85f);
                SetMaterialFloat(arcMat, FlowSpeedId, 2.8f);
                SetMaterialFloat(arcMat, OpacityId, 1.15f);
                SetMaterialFloat(arcMat, EdgeSoftnessId, 0.42f);
                SetMaterialFloat(arcMat, LoopUvId, 0f);

                MeshFilter mf = arcRoot.AddComponent<MeshFilter>();
                mf.sharedMesh = arcMesh;
                MeshRenderer mr = arcRoot.AddComponent<MeshRenderer>();
                mr.sharedMaterial = arcMat;
                ConfigureVfxRenderer(mr);

                GameObject orbGo = CreateOwnedObject("StarHead", arcRoot.transform);
                Material orbMat = CreateOwnedMaterial(unlitShader, $"M_Vfx_LuminaHead_{i}");
                Color hdrHead = new Color(0.86f, 1.0f, 0.98f, 1.0f) * 2.4f;
                SetMaterialColor(orbMat, BaseColorId, hdrHead);
                SetMaterialColor(orbMat, ColorId, hdrHead);
                AttachMeshRenderer(orbGo, starOrbMesh, orbMat);

                arcRoot.SetActive(false);

                luminaArcs.Add(new LuminaArcInstance
                {
                    Root = arcRoot,
                    RibbonMesh = arcMesh,
                    RibbonFilter = mf,
                    RibbonRenderer = mr,
                    RibbonMaterial = arcMat,
                    HeadOrb = orbGo.transform,
                    HeadMaterial = orbMat,
                    Active = false
                });
            }
        }

        private void ApplySanctuaryVisuals()
        {
            if (sanctuaryRoot == null)
                return;

            bool visible = domeCurrentOpacity > 0.001f;
            if (sanctuaryRoot.activeSelf != visible)
                sanctuaryRoot.SetActive(visible);

            if (!visible)
                return;

            // Gentle breathing scale 0.92..1.08x
            float breathScale = Mathf.Lerp(0.92f, 1.08f, breathPhase01);
            if (domeTransform != null)
                domeTransform.localScale = Vector3.one * breathScale;

            if (ribbonsPivot != null)
                ribbonsPivot.localScale = Vector3.one * Mathf.Lerp(0.95f, 1.06f, breathPhase01);

            if (runeDiscTransform != null)
            {
                float runeScale = Mathf.Lerp(0.96f, 1.05f, breathPhase01);
                runeDiscTransform.localScale = new Vector3(runeScale, 1f, runeScale);
            }

            if (runeCollarTransform != null)
            {
                float collarScale = Mathf.Lerp(0.95f, 1.06f, breathPhase01);
                runeCollarTransform.localScale = new Vector3(collarScale, Mathf.Lerp(0.94f, 1.08f, breathPhase01), collarScale);
            }

            SetMaterialFloat(domeMaterial, BreathPhaseId, breathPhase01);
            SetMaterialFloat(domeMaterial, OpacityId, domeCurrentOpacity);

            SetMaterialFloat(spiralRibbonMaterial, OpacityId, domeCurrentOpacity * Mathf.Lerp(0.92f, 1.18f, breathPhase01));

            SetMaterialFloat(runeRingMaterial, BreathPhaseId, breathPhase01);
            SetMaterialFloat(runeRingMaterial, OpacityId, domeCurrentOpacity * Mathf.Lerp(1.05f, 1.32f, breathPhase01));

            SetMaterialFloat(runeCollarMaterial, BreathPhaseId, breathPhase01);
            SetMaterialFloat(runeCollarMaterial, OpacityId, domeCurrentOpacity * Mathf.Lerp(1.10f, 1.38f, breathPhase01));
        }

        private void SyncRuneRingToGround()
        {
            if (runeDiscTransform == null || followRoot == null)
                return;

            Vector3 footPos = followRoot.position;
            Vector3 targetNormal = Vector3.up;
            float groundY = footPos.y;

            Terrain terrain = Terrain.activeTerrain;
            if (terrain != null && terrain.terrainData != null)
            {
                Vector3 tPos = terrain.transform.position;
                Vector3 tSize = terrain.terrainData.size;
                if (tSize.x > 0.01f && tSize.z > 0.01f)
                {
                    float normX = (footPos.x - tPos.x) / tSize.x;
                    float normZ = (footPos.z - tPos.z) / tSize.z;
                    if (normX >= 0f && normX <= 1f && normZ >= 0f && normZ <= 1f)
                    {
                        float sampledY = terrain.SampleHeight(footPos) + tPos.y;
                        if (Mathf.Abs(sampledY - footPos.y) < 1.2f)
                        {
                            groundY = sampledY;
                            Vector3 rawNormal = terrain.terrainData.GetInterpolatedNormal(normX, normZ);
                            targetNormal = Vector3.Slerp(Vector3.up, rawNormal, 0.75f).normalized;
                        }
                    }
                }
            }

            // Hover cleanly above parted grass roots so botanical mandala & upright rune collar read crisply in waist-high meadow
            runeDiscTransform.position = new Vector3(footPos.x, groundY + 0.36f, footPos.z);
            runeDiscTransform.rotation = Quaternion.FromToRotation(Vector3.up, targetNormal);

            if (runeCollarTransform != null)
            {
                runeCollarTransform.position = new Vector3(footPos.x, groundY + 0.34f, footPos.z);
                runeCollarTransform.rotation = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, targetNormal, 0.5f));
            }
        }

        private void ApplyGlideWingsVisuals(float time)
        {
            if (glideWingsRoot == null)
                return;

            bool visible = wingsCurrentOpacity > 0.001f;
            if (glideWingsRoot.activeSelf != visible)
                glideWingsRoot.SetActive(visible);

            if (!visible)
                return;

            float flapAngle = Mathf.Sin(time * 2.6f) * 7.5f;
            float sweepAngle = 14f + Mathf.Cos(time * 1.7f) * 3.5f;
            float unfoldScale = Mathf.Lerp(0.55f, 1.0f, wingsCurrentOpacity);

            glideWingsRoot.transform.localRotation = Quaternion.Euler(0f, 0f, -glideBankAngleDeg * 0.65f);

            if (leftWingPivot != null)
            {
                leftWingPivot.localRotation = Quaternion.Euler(6f, sweepAngle, -flapAngle);
                leftWingPivot.localScale = Vector3.one * unfoldScale;
            }

            if (rightWingPivot != null)
            {
                rightWingPivot.localRotation = Quaternion.Euler(6f, -sweepAngle, flapAngle);
                rightWingPivot.localScale = Vector3.one * unfoldScale;
            }

            bool trailsOn = Application.isPlaying && glideWingsActive && wingsCurrentOpacity > 0.35f;
            SetWingtipTrailsEmitting(trailsOn, clear: false);
            if (trailsOn)
            {
                float trailTime = lowSkimActive ? Mathf.Lerp(0.72f, 0.92f, lowSkimSpeed01) : 0.64f;
                if (leftWingTipTrail != null) leftWingTipTrail.time = trailTime;
                if (rightWingTipTrail != null) rightWingTipTrail.time = trailTime;
            }

            SetMaterialFloat(wingPrimaryMaterial, OpacityId, wingsCurrentOpacity * 0.98f);
            SetMaterialFloat(wingAccentMaterial, OpacityId, wingsCurrentOpacity * 0.88f);
        }

        private void UpdateZephyrRingVisual(float t, float dt)
        {
            if (zephyrRingRoot == null)
                return;

            float easeOut = 1f - (1f - t) * (1f - t);
            float radius = Mathf.Lerp(0.75f, zephyrMaxRadius, easeOut);
            float heightScale = Mathf.Lerp(0.85f, 1.30f, Mathf.Sin(t * Mathf.PI));

            zephyrRingRoot.transform.position = zephyrOrigin + Vector3.up * Mathf.Lerp(0.32f, 0.58f, t);
            zephyrRingRoot.transform.localScale = new Vector3(radius, heightScale, radius);
            if (dt > 0f)
                zephyrRingRoot.transform.Rotate(Vector3.up, 28f * dt, Space.World);

            float fadeIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 6.5f));
            float fadeOut = Mathf.SmoothStep(1f, 0f, Mathf.Clamp01((t - 0.52f) / 0.48f));
            float opacity = fadeIn * fadeOut;

            SetMaterialFloat(zephyrMainMaterial, OpacityId, opacity * 1.15f);
            SetMaterialFloat(zephyrCrestMaterial, OpacityId, opacity * 0.95f);
        }

        private LuminaArcInstance AcquireLuminaArc()
        {
            LuminaArcInstance oldest = luminaArcs[0];
            for (int i = 0; i < luminaArcs.Count; i++)
            {
                if (!luminaArcs[i].Active)
                    return luminaArcs[i];

                if (luminaArcs[i].Elapsed > oldest.Elapsed)
                    oldest = luminaArcs[i];
            }
            return oldest;
        }

        private void UpdateLuminaArcVisual(LuminaArcInstance arc)
        {
            float travelT = Mathf.Clamp01(arc.Elapsed / Mathf.Max(0.1f, arc.TravelDuration));
            float headT = 1f - (1f - travelT) * (1f - travelT);

            Vector3 headPos = EvaluateQuadraticBezier(arc.P0, arc.P1, arc.P2, headT);
            if (arc.HeadOrb != null)
            {
                arc.HeadOrb.position = headPos;
                float headFade = travelT < 1f
                    ? Mathf.Lerp(0.7f, 1.35f, Mathf.Sin(travelT * Mathf.PI))
                    : Mathf.SmoothStep(1.1f, 0f, Mathf.Clamp01((arc.Elapsed - arc.TravelDuration) / 0.30f));
                arc.HeadOrb.localScale = Vector3.one * Mathf.Max(0.001f, headFade);
            }

            float fadeIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(arc.Elapsed * 7f));
            float fadeOut = Mathf.SmoothStep(1f, 0f, Mathf.Clamp01((arc.Elapsed - arc.TravelDuration * 0.72f) / Mathf.Max(0.15f, arc.TotalDuration - arc.TravelDuration * 0.72f)));
            SetMaterialFloat(arc.RibbonMaterial, OpacityId, fadeIn * fadeOut * 1.25f);
        }

        // =========================================================================
        // Procedural Mesh Builders (clean, watertight, zero external asset dependency)
        // =========================================================================

        private Mesh CreateSphereMesh(string meshName, float radius, int latSegments, int lonSegments)
        {
            Mesh mesh = new Mesh { name = meshName };
            int vertCount = (latSegments + 1) * (lonSegments + 1);
            Vector3[] verts = new Vector3[vertCount];
            Vector3[] norms = new Vector3[vertCount];
            Vector2[] uvs = new Vector2[vertCount];

            int idx = 0;
            for (int lat = 0; lat <= latSegments; lat++)
            {
                float v = (float)lat / latSegments;
                float phi = v * Mathf.PI;
                float sinPhi = Mathf.Sin(phi);
                float cosPhi = Mathf.Cos(phi);

                for (int lon = 0; lon <= lonSegments; lon++)
                {
                    float u = (float)lon / lonSegments;
                    float theta = u * Mathf.PI * 2f;
                    float sinTheta = Mathf.Sin(theta);
                    float cosTheta = Mathf.Cos(theta);

                    Vector3 normal = new Vector3(sinPhi * cosTheta, cosPhi, sinPhi * sinTheta);
                    norms[idx] = normal;
                    verts[idx] = normal * radius;
                    uvs[idx] = new Vector2(u, 1f - v);
                    idx++;
                }
            }

            int[] tris = new int[latSegments * lonSegments * 6];
            int t = 0;
            int stride = lonSegments + 1;
            for (int lat = 0; lat < latSegments; lat++)
            {
                for (int lon = 0; lon < lonSegments; lon++)
                {
                    int i0 = lat * stride + lon;
                    int i1 = i0 + 1;
                    int i2 = i0 + stride;
                    int i3 = i2 + 1;

                    tris[t++] = i0;
                    tris[t++] = i1;
                    tris[t++] = i2;

                    tris[t++] = i1;
                    tris[t++] = i3;
                    tris[t++] = i2;
                }
            }

            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            ownedMeshes.Add(mesh);
            return mesh;
        }

        private Mesh CreateSpiralRibbonsMesh(string meshName, int ribbonCount, float domeRadius)
        {
            Mesh mesh = new Mesh { name = meshName };
            List<Vector3> verts = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<Color> colors = new List<Color>();
            List<int> tris = new List<int>();

            const int segments = 30;
            Vector3 domeCenter = domeLocalOffset;

            for (int r = 0; r < ribbonCount; r++)
            {
                float baseAzimuth = (r / (float)ribbonCount) * Mathf.PI * 2f + 0.38f;
                float sweepSign = (r % 2 == 0) ? 1f : -1f;
                float swirlArc = Mathf.Lerp(1.05f, 1.55f, (r % 3) * 0.5f) * sweepSign;
                float maxHeight = domeCenter.y + domeRadius * Mathf.Lerp(0.74f, 0.94f, ((r * 7) % 5) / 4f);
                float startHeight = Mathf.Lerp(0.32f, 0.72f, (r % 3) * 0.5f);
                float waveFreq = 2.0f + (r % 3) * 0.45f;
                float wavePhase = r * 1.17f;

                // Evaluate 3D sinuous spine points arcing out from hero core along dome shell up to crest
                Vector3[] spine = new Vector3[segments + 1];
                for (int s = 0; s <= segments; s++)
                {
                    float u = s / (float)segments;
                    float radialCurve = Mathf.Sin(Mathf.Pow(u, 0.68f) * Mathf.PI * 0.76f);
                    float shellRadius = Mathf.Lerp(0.42f, domeRadius * 0.96f, radialCurve);
                    float y = Mathf.Lerp(startHeight, maxHeight, Mathf.Pow(u, 0.88f));

                    // Constrain smoothly inside dome spherical shell
                    float dy = y - domeCenter.y;
                    float maxSphericalR = Mathf.Sqrt(Mathf.Max(0.16f, domeRadius * domeRadius - dy * dy)) * 0.985f;
                    float clampedR = Mathf.Min(shellRadius, maxSphericalR);
                    float radiusWobble = Mathf.Sin(u * Mathf.PI * waveFreq + wavePhase) * 0.14f * Mathf.Sin(u * Mathf.PI);
                    float finalR = Mathf.Max(0.28f, clampedR + radiusWobble);

                    float azimuth = baseAzimuth + swirlArc * u + Mathf.Sin(u * Mathf.PI * 2.2f + wavePhase) * 0.24f;
                    spine[s] = new Vector3(Mathf.Cos(azimuth) * finalR, y, Mathf.Sin(azimuth) * finalR);
                }

                // Slightly vary per-ribbon color tint between pure white-cyan and luminous aqua
                Color ribbonTint = (r % 2 == 0)
                    ? new Color(0.92f, 1.0f, 1.0f, 1.0f)
                    : new Color(0.68f, 0.98f, 1.0f, 0.94f);

                // Cross-ribbon geometry (2 perpendicular strips) so tendrils read full & luminous from EVERY camera angle
                AppendCrossRibbonAlongSpine(spine, 0.025f, 0.125f, 0.012f, ribbonTint, verts, uvs, colors, tris);
            }

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            ownedMeshes.Add(mesh);
            return mesh;
        }

        private Mesh CreateGroundDiscMesh(string meshName, float radius, int radialSegments)
        {
            // Subtle floating saucer disc (center +0.0m -> outer rim +0.28m) so outer concentric rings peek brightly over tall grass
            const int rings = 4;
            Mesh mesh = new Mesh { name = meshName };
            int vertCount = 1 + rings * radialSegments;
            Vector3[] verts = new Vector3[vertCount];
            Vector3[] norms = new Vector3[vertCount];
            Vector2[] uvs = new Vector2[vertCount];
            Color[] colors = new Color[vertCount];

            verts[0] = Vector3.zero;
            norms[0] = Vector3.up;
            uvs[0] = new Vector2(0.5f, 0.5f);
            colors[0] = Color.white;

            for (int ring = 1; ring <= rings; ring++)
            {
                float rf = ring / (float)rings;
                float r = rf * radius;
                float liftY = rf * rf * 0.28f;
                int ringStart = 1 + (ring - 1) * radialSegments;

                for (int i = 0; i < radialSegments; i++)
                {
                    float angle = (i / (float)radialSegments) * Mathf.PI * 2f;
                    float c = Mathf.Cos(angle);
                    float s = Mathf.Sin(angle);
                    int vi = ringStart + i;
                    verts[vi] = new Vector3(c * r, liftY, s * r);
                    norms[vi] = Vector3.up;
                    uvs[vi] = new Vector2(0.5f + c * 0.5f * rf, 0.5f + s * 0.5f * rf);
                    colors[vi] = Color.white;
                }
            }

            List<int> tris = new List<int>(radialSegments * 3 + (rings - 1) * radialSegments * 6);
            // Center fan
            for (int i = 0; i < radialSegments; i++)
            {
                int next = (i + 1) % radialSegments;
                tris.Add(0);
                tris.Add(1 + next);
                tris.Add(1 + i);
            }
            // Concentric quad bands
            for (int ring = 1; ring < rings; ring++)
            {
                int innerStart = 1 + (ring - 1) * radialSegments;
                int outerStart = 1 + ring * radialSegments;
                for (int i = 0; i < radialSegments; i++)
                {
                    int next = (i + 1) % radialSegments;
                    int i0 = innerStart + i;
                    int i1 = innerStart + next;
                    int o0 = outerStart + i;
                    int o1 = outerStart + next;

                    tris.Add(i0);
                    tris.Add(i1);
                    tris.Add(o0);

                    tris.Add(i1);
                    tris.Add(o1);
                    tris.Add(o0);
                }
            }

            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.colors = colors;
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            ownedMeshes.Add(mesh);
            return mesh;
        }

        private Mesh CreateVerticalRuneCollarMesh(string meshName, float baseRadius, float height, float flareOut, int segments)
        {
            Mesh mesh = new Mesh { name = meshName };
            int vertCount = (segments + 1) * 2;
            Vector3[] verts = new Vector3[vertCount];
            Vector3[] norms = new Vector3[vertCount];
            Vector2[] uvs = new Vector2[vertCount];
            Color[] colors = new Color[vertCount];
            int[] tris = new int[segments * 6];

            for (int i = 0; i <= segments; i++)
            {
                float frac = i / (float)segments;
                float angle = frac * Mathf.PI * 2f;
                float c = Mathf.Cos(angle);
                float s = Mathf.Sin(angle);
                Vector3 radial = new Vector3(c, 0f, s);

                int vi = i * 2;
                verts[vi] = radial * baseRadius;
                verts[vi + 1] = radial * (baseRadius + flareOut) + Vector3.up * height;

                norms[vi] = radial;
                norms[vi + 1] = radial;

                uvs[vi] = new Vector2(frac, 0f);
                uvs[vi + 1] = new Vector2(frac, 1f);

                colors[vi] = Color.white;
                colors[vi + 1] = Color.white;
            }

            int t = 0;
            for (int i = 0; i < segments; i++)
            {
                int i0 = i * 2;
                int i1 = i0 + 1;
                int i2 = i0 + 2;
                int i3 = i0 + 3;

                tris[t++] = i0;
                tris[t++] = i1;
                tris[t++] = i2;

                tris[t++] = i1;
                tris[t++] = i3;
                tris[t++] = i2;
            }

            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.colors = colors;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            ownedMeshes.Add(mesh);
            return mesh;
        }

        private Mesh CreateFlaredWindRingMesh(string meshName, float radius, float height, float flareOut, int segments, float uvRepeatX)
        {
            Mesh mesh = new Mesh { name = meshName };
            int vertCount = (segments + 1) * 2;
            Vector3[] verts = new Vector3[vertCount];
            Vector3[] norms = new Vector3[vertCount];
            Vector2[] uvs = new Vector2[vertCount];
            Color[] colors = new Color[vertCount];
            int[] tris = new int[segments * 6];

            for (int i = 0; i <= segments; i++)
            {
                float frac = i / (float)segments;
                float angle = frac * Mathf.PI * 2f;
                float c = Mathf.Cos(angle);
                float s = Mathf.Sin(angle);
                float waveY = Mathf.Sin(angle * 4f) * 0.08f;

                Vector3 radial = new Vector3(c, 0f, s);
                int vi = i * 2;
                verts[vi] = radial * (radius - flareOut * 0.35f) + Vector3.up * (-height * 0.45f + waveY);
                verts[vi + 1] = radial * (radius + flareOut) + Vector3.up * (height * 0.55f + waveY);

                norms[vi] = radial;
                norms[vi + 1] = (radial + Vector3.up * 0.35f).normalized;

                uvs[vi] = new Vector2(frac * uvRepeatX, 0f);
                uvs[vi + 1] = new Vector2(frac * uvRepeatX, 1f);

                colors[vi] = Color.white;
                colors[vi + 1] = Color.white;
            }

            int t = 0;
            for (int i = 0; i < segments; i++)
            {
                int i0 = i * 2;
                int i1 = i0 + 1;
                int i2 = i0 + 2;
                int i3 = i0 + 3;

                tris[t++] = i0;
                tris[t++] = i1;
                tris[t++] = i2;

                tris[t++] = i1;
                tris[t++] = i3;
                tris[t++] = i2;
            }

            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.colors = colors;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            ownedMeshes.Add(mesh);
            return mesh;
        }

        private Mesh CreateStylizedWingMesh(string meshName, float sideSign, bool accentOnly)
        {
            Mesh mesh = new Mesh { name = meshName };
            List<Vector3> verts = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<Color> colors = new List<Color>();
            List<int> tris = new List<int>();

            // 4 graceful sweeping celestial feather-plumes per wing (3 upper primary + 1 delicate lower veil)
            int plumeCount = accentOnly ? 2 : 4;
            for (int p = 0; p < plumeCount; p++)
            {
                float length;
                float liftY;
                float sweepBackZ;
                float widthMax;
                float startY;

                if (accentOnly)
                {
                    length = (p == 0) ? 1.38f : 0.98f;
                    liftY = (p == 0) ? 0.58f : 0.14f;
                    sweepBackZ = (p == 0) ? -0.44f : -0.34f;
                    widthMax = (p == 0) ? 0.11f : 0.085f;
                    startY = (p == 0) ? 0.05f : -0.05f;
                }
                else
                {
                    switch (p)
                    {
                        case 0: // Upper soaring main feather
                            length = 1.48f; liftY = 0.68f; sweepBackZ = -0.48f; widthMax = 0.24f; startY = 0.08f; break;
                        case 1: // Mid sweeping main feather
                            length = 1.24f; liftY = 0.30f; sweepBackZ = -0.42f; widthMax = 0.22f; startY = 0.02f; break;
                        case 2: // Lower graceful plume
                            length = 0.96f; liftY = -0.08f; sweepBackZ = -0.34f; widthMax = 0.18f; startY = -0.04f; break;
                        default: // Delicate trailing lower petal streamer
                            length = 0.72f; liftY = -0.38f; sweepBackZ = -0.26f; widthMax = 0.14f; startY = -0.10f; break;
                    }
                }

                const int segs = 16;
                Vector3[] spine = new Vector3[segs + 1];
                for (int s = 0; s <= segs; s++)
                {
                    float u = s / (float)segs;
                    float x = sideSign * (0.04f + length * Mathf.Pow(u, 0.92f));
                    float arch = Mathf.Sin(u * Mathf.PI) * 0.18f;
                    float y = startY + liftY * Mathf.Pow(u, 1.12f) + arch;
                    float z = sweepBackZ * Mathf.Pow(u, 1.35f) - Mathf.Sin(u * Mathf.PI) * 0.10f;
                    spine[s] = new Vector3(x, y, z);
                }

                Color tint = accentOnly
                    ? new Color(1.0f, 0.92f, 0.65f, 0.95f)
                    : Color.Lerp(new Color(0.84f, 1.0f, 1.0f, 1.0f), new Color(0.56f, 0.96f, 1.0f, 0.92f), p / 3f);

                AppendFlatFeatherRibbon(spine, 0.03f, widthMax, 0.015f, tint, verts, uvs, colors, tris);
            }

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            ownedMeshes.Add(mesh);
            return mesh;
        }

        private static void RebuildBezierCrossRibbonMesh(
            Mesh mesh, Vector3 p0, Vector3 p1, Vector3 p2,
            int segments, float startWidth, float midWidth, float endWidth)
        {
            Vector3[] spine = new Vector3[segments + 1];
            for (int i = 0; i <= segments; i++)
            {
                float u = i / (float)segments;
                spine[i] = EvaluateQuadraticBezier(p0, p1, p2, u);
            }

            List<Vector3> verts = new List<Vector3>((segments + 1) * 4);
            List<Vector2> uvs = new List<Vector2>((segments + 1) * 4);
            List<Color> colors = new List<Color>((segments + 1) * 4);
            List<int> tris = new List<int>(segments * 12);

            AppendCrossRibbonAlongSpine(spine, startWidth, midWidth, endWidth, Color.white, verts, uvs, colors, tris);

            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        private static void AppendCrossRibbonAlongSpine(
            Vector3[] spine, float startWidth, float midWidth, float endWidth, Color tint,
            List<Vector3> verts, List<Vector2> uvs, List<Color> colors, List<int> tris)
        {
            int count = spine.Length;
            if (count < 2)
                return;

            for (int plane = 0; plane < 2; plane++)
            {
                int baseIndex = verts.Count;
                for (int i = 0; i < count; i++)
                {
                    float u = i / (float)(count - 1);
                    Vector3 tangent = i == 0
                        ? (spine[1] - spine[0])
                        : (i == count - 1 ? (spine[i] - spine[i - 1]) : (spine[i + 1] - spine[i - 1]));

                    if (tangent.sqrMagnitude < 0.00001f)
                        tangent = Vector3.up;
                    else
                        tangent.Normalize();

                    Vector3 refUp = Mathf.Abs(Vector3.Dot(tangent, Vector3.up)) > 0.92f ? Vector3.right : Vector3.up;
                    Vector3 sideA = Vector3.Cross(tangent, refUp).normalized;
                    Vector3 sideB = Vector3.Cross(tangent, sideA).normalized;
                    Vector3 offsetDir = (plane == 0) ? sideA : sideB;

                    float profile = Mathf.Sin(u * Mathf.PI);
                    float halfW = Mathf.Lerp(Mathf.Lerp(startWidth, endWidth, u), midWidth, profile) * 0.5f;

                    verts.Add(spine[i] - offsetDir * halfW);
                    verts.Add(spine[i] + offsetDir * halfW);
                    uvs.Add(new Vector2(u, 0f));
                    uvs.Add(new Vector2(u, 1f));
                    colors.Add(tint);
                    colors.Add(tint);
                }

                for (int i = 0; i < count - 1; i++)
                {
                    int i0 = baseIndex + i * 2;
                    int i1 = i0 + 1;
                    int i2 = i0 + 2;
                    int i3 = i0 + 3;

                    tris.Add(i0);
                    tris.Add(i2);
                    tris.Add(i1);

                    tris.Add(i1);
                    tris.Add(i2);
                    tris.Add(i3);
                }
            }
        }

        private static void AppendFlatFeatherRibbon(
            Vector3[] spine, float startWidth, float midWidth, float endWidth, Color tint,
            List<Vector3> verts, List<Vector2> uvs, List<Color> colors, List<int> tris)
        {
            int count = spine.Length;
            if (count < 2)
                return;

            int baseIndex = verts.Count;
            for (int i = 0; i < count; i++)
            {
                float u = i / (float)(count - 1);
                Vector3 tangent = i == 0
                    ? (spine[1] - spine[0])
                    : (i == count - 1 ? (spine[i] - spine[i - 1]) : (spine[i + 1] - spine[i - 1]));

                if (tangent.sqrMagnitude < 0.00001f)
                    tangent = Vector3.right;
                else
                    tangent.Normalize();

                // Orient feather blade broadly visible from rear 3rd-person camera and above
                Vector3 bladeDir = Vector3.Cross(tangent, Vector3.forward);
                if (bladeDir.sqrMagnitude < 0.001f)
                    bladeDir = Vector3.up;
                else
                    bladeDir.Normalize();

                float profile = Mathf.Sin(Mathf.Pow(u, 0.75f) * Mathf.PI);
                float halfW = Mathf.Lerp(Mathf.Lerp(startWidth, endWidth, u), midWidth, profile) * 0.5f;

                verts.Add(spine[i] - bladeDir * halfW);
                verts.Add(spine[i] + bladeDir * halfW);
                uvs.Add(new Vector2(u, 0f));
                uvs.Add(new Vector2(u, 1f));
                colors.Add(tint);
                colors.Add(tint);
            }

            for (int i = 0; i < count - 1; i++)
            {
                int i0 = baseIndex + i * 2;
                int i1 = i0 + 1;
                int i2 = i0 + 2;
                int i3 = i0 + 3;

                tris.Add(i0);
                tris.Add(i2);
                tris.Add(i1);

                tris.Add(i1);
                tris.Add(i2);
                tris.Add(i3);
            }
        }

        private static Vector3 EvaluateQuadraticBezier(Vector3 p0, Vector3 p1, Vector3 p2, float t)
        {
            float inv = 1f - t;
            return inv * inv * p0 + 2f * inv * t * p1 + t * t * p2;
        }

        private GameObject CreateOwnedObject(string objName, Transform parent)
        {
            GameObject go = new GameObject(objName);
            go.hideFlags = HideFlags.DontSaveInEditor;
            if (parent != null)
                go.transform.SetParent(parent, false);
            ownedObjects.Add(go);
            return go;
        }

        private Material CreateOwnedMaterial(Shader shader, string matName)
        {
            Shader safeShader = shader != null ? shader : Shader.Find("Sprites/Default");
            Material mat = new Material(safeShader)
            {
                name = matName,
                hideFlags = HideFlags.DontSaveInEditor
            };
            ownedMaterials.Add(mat);
            return mat;
        }

        private static void AttachMeshRenderer(GameObject target, Mesh mesh, Material material)
        {
            MeshFilter mf = target.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            MeshRenderer mr = target.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            ConfigureVfxRenderer(mr);
        }

        private static void ConfigureVfxRenderer(MeshRenderer mr)
        {
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        private static Shader FindShaderSafe(string shaderName)
        {
            Shader sh = Shader.Find(shaderName);
            if (sh != null)
                return sh;
            sh = Shader.Find("Universal Render Pipeline/Unlit");
            return sh != null ? sh : Shader.Find("Sprites/Default");
        }

        private static void SetMaterialFloat(Material mat, int propId, float value)
        {
            if (mat != null && mat.HasProperty(propId))
                mat.SetFloat(propId, value);
        }

        private static void SetMaterialColor(Material mat, int propId, Color value)
        {
            if (mat != null && mat.HasProperty(propId))
                mat.SetColor(propId, value);
        }

        private static void SafeDestroy(Object obj)
        {
            if (obj == null)
                return;
            if (Application.isPlaying)
                Destroy(obj);
            else
                DestroyImmediate(obj);
        }
    }
}
