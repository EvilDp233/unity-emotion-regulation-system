using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace EmoReg
{
    public interface IMagicInteractable
    {
        bool TryReactToMagic(EmotionMagicSlot slot, Vector3 origin, out string storyLine, out Vector3 anchorPos);
    }

    /// <summary>
    /// Systemic non-combat 4-skill world interactivity & micro-stories for 05_OpenWorld_SylvaRealm:
    ///   1. LuminaDraw (微光): Dormant memory crystals & chained glowing flower lanterns along Dawn Valley / meadow paths.
    ///   2. BreathSanctuary (呼吸): Resonance flower gardens that bloom in sync with 4-2-4 breathPhase01, draw fireflies inward, and calm mist.
    ///   3. ZephyrBloom (清风): Physical spinning wind chimes/pinwheels + swirling 3D petal ribbons + spawnable 4.5s temporary flower-wind updraft column 2.2m ahead (3 -> updraft -> 4 glide combo).
    ///   4. SylvaGlide (风翼): 5 luminous sky wind-rings arching across Dawn Valley -> Central Great Tree -> Dusk Lake (gentle boost + soft chime chord, zero timers/penalties).
    /// Strictly suppressed (100% hidden & non-interactive) when Control_FreeRoam is active.
    /// </summary>
    public sealed class MagicWorldInteractables : MonoBehaviour
    {
        private const float OpenWorldWaterLevel = 12.6f;
        private const float TemporaryUpdraftDuration = 4.5f;
        private const float TemporaryUpdraftOffsetAhead = 2.2f;
        private const float TemporaryUpdraftRadius = 2.5f;
        private const float TemporaryUpdraftHeight = 8.5f;
        private const float TemporaryUpdraftUpwardSpeed = 8.2f;
        private const float TemporaryUpdraftLiftDuration = 1.35f;
        private const float WindRingBoostSpeed = 11.5f;
        private const float WindRingLiftSpeed = 2.4f;
        private const float WindRingTriggerRadius = 3.45f;

        public bool IsSuppressedForControl { get; private set; }
        public int TotalInteractablesCount => interactables.Count;
        public int ActiveUpdraftColumnsCount => activeUpdrafts.Count;
        public int SkyWindRingsCount => skyWindRings.Count;

        /// <summary>
        /// Fired when autonomous world resonance triggers a warm fairy micro-story
        /// (e.g., gliding through a sky wind-ring, blooming a breath garden, or riding a wind updraft).
        /// </summary>
        public event Action<FairyMood, string, string> OnMicroStoryTriggered;

        private Transform playerTransform;
        private ThirdPersonMotor playerMotor;
        private FlowerFairyController flowerFairy;
        private Action<string, string, string> logEvent;
        private Action playSoftChime;

        private GameObject worldRoot;
        private GameObject updraftsContainer;
        private AudioSource chimeChordAudio;
        private AudioClip windRingChordClip;
        private Texture2D softParticleTex;
        private Texture2D petalParticleTex;

        private readonly List<IMagicInteractable> interactables = new List<IMagicInteractable>(24);
        private readonly List<MemoryCrystalCluster> crystalClusters = new List<MemoryCrystalCluster>(6);
        private readonly List<BreathFlowerGarden> breathGardens = new List<BreathFlowerGarden>(6);
        private readonly List<WindChimePinwheel> windChimes = new List<WindChimePinwheel>(6);
        private readonly List<SkyWindRing> skyWindRings = new List<SkyWindRing>(6);
        private readonly List<TemporaryUpdraftColumn> activeUpdrafts = new List<TemporaryUpdraftColumn>(3);

        private readonly List<Material> ownedMaterials = new List<Material>();
        private readonly List<Mesh> ownedMeshes = new List<Mesh>();
        private readonly List<GameObject> ownedObjects = new List<GameObject>();

        private Mesh sharedCrystalMesh;
        private Mesh sharedPetalMesh;
        private Mesh sharedUpdraftHelixMesh;
        private Mesh sharedRingBandMesh;

        private bool initialized;
        private float animClock;
        private float breathStoryCooldown;
        private float updraftStoryCooldown;

        // ------------------------------------------------------------------ Inner Interactable Implementations

        private sealed class LanternNode
        {
            public Transform root;
            public Transform orb;
            public Material orbMat;
            public Light pointLight;
            public Vector3 worldPos;
            public float chainDelay;
            public float litProgress;
            public bool pendingChain;
            public bool pulseSent;
        }

        private sealed class MemoryCrystalCluster : IMagicInteractable
        {
            public MagicWorldInteractables owner;
            public string id;
            public string storyLine;
            public GameObject root;
            public Transform crystalCore;
            public Transform haloOrbit;
            public Material crystalMat;
            public Material haloMat;
            public Light pointLight;
            public Vector3 worldPos;
            public readonly List<LanternNode> lanterns = new List<LanternNode>(3);

            public bool awakened;
            public float awakenAnim;
            public float retriggerCooldown;

            public bool TryReactToMagic(EmotionMagicSlot slot, Vector3 origin, out string line, out Vector3 anchorPos)
            {
                line = "";
                anchorPos = worldPos;
                if (slot != EmotionMagicSlot.LuminaDraw) return false;

                awakened = true;
                if (retriggerCooldown <= 0f)
                {
                    retriggerCooldown = 3.2f;
                    awakenAnim = Mathf.Max(awakenAnim, 0.12f);
                    for (int i = 0; i < lanterns.Count; i++)
                    {
                        lanterns[i].pendingChain = true;
                        lanterns[i].pulseSent = false;
                        lanterns[i].chainDelay = 0.24f * (i + 1);
                    }
                    FoliageInteractionBridge.Instance?.TriggerMagicPulse(worldPos, 9.5f, 1.25f, 0.72f);
                    FoliageInteractionBridge.Instance?.RecordWakeSample(worldPos, 2.8f, 0.9f);
                    owner?.logEvent?.Invoke("magic_world_interact", "lumina_crystal_" + id, "chained_lanterns=" + lanterns.Count);
                    owner?.playSoftChime?.Invoke();
                    owner?.flowerFairy?.Celebrate();
                }

                line = storyLine;
                anchorPos = worldPos + Vector3.up * 1.15f;
                return true;
            }
        }

        private sealed class BreathFlowerUnit
        {
            public Transform root;
            public readonly List<Transform> petals = new List<Transform>(6);
            public Material petalMat;
            public Material coreMat;
            public float phaseOffset;
        }

        private sealed class BreathFlowerGarden : IMagicInteractable
        {
            public MagicWorldInteractables owner;
            public string id;
            public string storyLine;
            public GameObject root;
            public Vector3 worldPos;
            public readonly List<BreathFlowerUnit> flowers = new List<BreathFlowerUnit>(6);
            public readonly List<Transform> fireflyMotes = new List<Transform>(8);
            public readonly List<Transform> mistPuffs = new List<Transform>(4);
            public Material fireflyMat;
            public Material mistMat;

            public float currentBloom;
            public float calmFactor;
            public bool storyEmittedThisCycle;

            public bool TryReactToMagic(EmotionMagicSlot slot, Vector3 origin, out string line, out Vector3 anchorPos)
            {
                line = "";
                anchorPos = worldPos;
                if (slot != EmotionMagicSlot.BreathSanctuary) return false;

                currentBloom = Mathf.Max(currentBloom, 0.85f);
                calmFactor = Mathf.Max(calmFactor, 0.75f);
                owner?.logEvent?.Invoke("magic_world_interact", "breath_garden_" + id, "resonance_bloom");
                line = storyLine;
                anchorPos = worldPos + Vector3.up * 0.65f;
                return true;
            }
        }

        private sealed class WindChimePinwheel : IMagicInteractable
        {
            public MagicWorldInteractables owner;
            public string id;
            public string storyLine;
            public GameObject root;
            public Transform rotorPivot;
            public Transform chimesPivot;
            public ParticleSystem petalSwirlParticles;
            public Vector3 worldPos;

            public float spinVelocityDeg = 32f;
            public float swayEnergy;
            public float swayClock;

            public bool TryReactToMagic(EmotionMagicSlot slot, Vector3 origin, out string line, out Vector3 anchorPos)
            {
                line = "";
                anchorPos = worldPos;
                if (slot != EmotionMagicSlot.ZephyrBloom) return false;

                spinVelocityDeg = 540f;
                swayEnergy = 1.0f;
                if (petalSwirlParticles != null)
                {
                    petalSwirlParticles.Emit(24);
                }

                FoliageInteractionBridge.Instance?.TriggerMagicPulse(worldPos, 11f, 1.35f, 0.80f);
                owner?.logEvent?.Invoke("magic_world_interact", "zephyr_pinwheel_" + id, "petal_swirl");
                owner?.playSoftChime?.Invoke();
                line = storyLine;
                anchorPos = worldPos + Vector3.up * 1.85f;
                return true;
            }
        }

        private sealed class SkyWindRing : IMagicInteractable
        {
            public MagicWorldInteractables owner;
            public int index;
            public string storyLine;
            public GameObject root;
            public Transform innerSpinRing;
            public Transform outerRibbonRing;
            public Material outerMat;
            public Material innerMat;
            public Vector3 worldPos;
            public Vector3 forwardDir;

            public float boostPulse;
            public float triggerCooldown;
            public bool storyEmittedOnce;

            public bool TryReactToMagic(EmotionMagicSlot slot, Vector3 origin, out string line, out Vector3 anchorPos)
            {
                line = "";
                anchorPos = worldPos;
                if (slot != EmotionMagicSlot.SylvaGlide) return false;

                boostPulse = 1f;
                owner?.logEvent?.Invoke("magic_world_interact", "sky_wind_ring_" + index, "glide_resonance");
                line = storyLine;
                anchorPos = worldPos;
                return true;
            }
        }

        private sealed class TemporaryUpdraftColumn
        {
            public GameObject root;
            public Transform helixVisual;
            public Material helixMat;
            public Material ringMat;
            public ParticleSystem particles;
            public Vector3 worldPos;
            public float elapsed;
            public float duration;
            public float motorTriggerCooldown;
        }

        // ------------------------------------------------------------------ Public Frozen API

        public void InitializeForOpenWorld(
            Transform playerTransform,
            ThirdPersonMotor motor,
            FlowerFairyController fairy,
            bool isControlGroup,
            Action<string, string, string> logEvent,
            Action playSoftChime)
        {
            Cleanup();

            this.playerTransform = playerTransform;
            playerMotor = motor;
            flowerFairy = fairy;
            this.logEvent = logEvent;
            this.playSoftChime = playSoftChime;

            animClock = 0f;
            breathStoryCooldown = 0f;
            updraftStoryCooldown = 0f;

            EnsureSharedAssets();
            BuildAudioChord();

            worldRoot = CreateOwnedObject("MagicWorldInteractables_Root", transform);
            updraftsContainer = CreateOwnedObject("MagicWorld_TemporaryUpdrafts", transform);

            BuildMemoryCrystalsAndLanterns();
            BuildBreathFlowerGardens();
            BuildWindChimesAndPinwheels();
            BuildSkyWindRings();

            initialized = true;
            SetControlSuppression(isControlGroup);
        }

        public void SetControlSuppression(bool suppress)
        {
            IsSuppressedForControl = suppress;

            if (worldRoot != null)
            {
                worldRoot.SetActive(!suppress);
            }

            if (updraftsContainer != null)
            {
                updraftsContainer.SetActive(!suppress);
            }

            if (suppress)
            {
                ClearAllTemporaryUpdrafts();
            }
        }

        public bool TryTriggerAt(EmotionMagicSlot slot, Vector3 origin, float radius, out string storyLine, out Vector3 hitPos)
        {
            storyLine = "";
            hitPos = Vector3.zero;
            if (!initialized || IsSuppressedForControl) return false;

            float safeRadius = Mathf.Max(0.5f, radius);
            float sqrRadius = safeRadius * safeRadius;

            // Special systemic combo for Slot 3 (ZephyrBloom):
            // Spin any nearby wind chimes/pinwheels AND always spawn a visible 4.5s temporary flower-wind updraft 2.2m ahead!
            if (slot == EmotionMagicSlot.ZephyrBloom)
            {
                bool hitChime = false;
                float bestDistSq = sqrRadius;
                WindChimePinwheel nearestChime = null;

                for (int i = 0; i < windChimes.Count; i++)
                {
                    WindChimePinwheel wc = windChimes[i];
                    if (wc.root == null) continue;
                    float dSq = (wc.worldPos - origin).sqrMagnitude;
                    if (dSq <= bestDistSq)
                    {
                        bestDistSq = dSq;
                        nearestChime = wc;
                    }
                }

                // Spin all pinwheels gently within radius, taking micro-story from the closest one
                for (int i = 0; i < windChimes.Count; i++)
                {
                    WindChimePinwheel wc = windChimes[i];
                    if (wc.root == null) continue;
                    if ((wc.worldPos - origin).sqrMagnitude <= sqrRadius)
                    {
                        if (wc == nearestChime)
                        {
                            hitChime = wc.TryReactToMagic(slot, origin, out storyLine, out hitPos);
                        }
                        else
                        {
                            wc.TryReactToMagic(slot, origin, out _, out _);
                        }
                    }
                }

                Vector3 updraftPos = SpawnTemporaryUpdraftAhead(origin);
                if (!hitChime)
                {
                    hitPos = updraftPos;
                    storyLine = "一阵花风在前方聚成温柔的上升气流，走入风柱再展开 [4] 风翼就能乘风飞起啦！";
                }
                return true;
            }

            // General nearest-interactable dispatch for LuminaDraw, BreathSanctuary, SylvaGlide
            IMagicInteractable bestTarget = null;
            float closestSq = sqrRadius;

            if (slot == EmotionMagicSlot.LuminaDraw)
            {
                for (int i = 0; i < crystalClusters.Count; i++)
                {
                    float dSq = (crystalClusters[i].worldPos - origin).sqrMagnitude;
                    if (dSq <= closestSq)
                    {
                        closestSq = dSq;
                        bestTarget = crystalClusters[i];
                    }
                }
            }
            else if (slot == EmotionMagicSlot.BreathSanctuary)
            {
                for (int i = 0; i < breathGardens.Count; i++)
                {
                    float dSq = (breathGardens[i].worldPos - origin).sqrMagnitude;
                    if (dSq <= closestSq)
                    {
                        closestSq = dSq;
                        bestTarget = breathGardens[i];
                    }
                }
            }
            else if (slot == EmotionMagicSlot.SylvaGlide)
            {
                for (int i = 0; i < skyWindRings.Count; i++)
                {
                    float dSq = (skyWindRings[i].worldPos - origin).sqrMagnitude;
                    if (dSq <= closestSq)
                    {
                        closestSq = dSq;
                        bestTarget = skyWindRings[i];
                    }
                }
            }

            if (bestTarget != null)
            {
                return bestTarget.TryReactToMagic(slot, origin, out storyLine, out hitPos);
            }

            return false;
        }

        public void TickBreathResonance(bool active, Vector3 playerPos, float breathPhase01, float dt)
        {
            if (!initialized || IsSuppressedForControl) return;

            float clampedPhase = Mathf.Clamp01(breathPhase01);
            float safeDt = Mathf.Clamp(dt, 0f, 0.1f);
            if (breathStoryCooldown > 0f)
            {
                breathStoryCooldown = Mathf.Max(0f, breathStoryCooldown - safeDt);
            }

            const float resonanceRadius = 15f;
            float sqrRadius = resonanceRadius * resonanceRadius;

            for (int i = 0; i < breathGardens.Count; i++)
            {
                BreathFlowerGarden garden = breathGardens[i];
                if (garden.root == null) continue;

                float distSq = (garden.worldPos - playerPos).sqrMagnitude;
                bool inRange = active && distSq <= sqrRadius;
                float distWeight = inRange ? Mathf.Clamp01(1f - Mathf.Sqrt(distSq) / (resonanceRadius * 1.15f)) : 0f;

                float targetBloom = inRange ? Mathf.Lerp(0.28f, 1.0f, clampedPhase * (0.45f + 0.55f * distWeight)) : 0.08f;
                float targetCalm = inRange ? Mathf.Clamp01(0.35f + clampedPhase * 0.65f) : 0f;

                float k = safeDt > 0f ? (1f - Mathf.Exp(-3.6f * safeDt)) : 1f;
                garden.currentBloom = Mathf.Lerp(garden.currentBloom, targetBloom, k);
                garden.calmFactor = Mathf.Lerp(garden.calmFactor, targetCalm, k);

                ApplyBreathGardenVisuals(garden, clampedPhase);

                if (inRange && clampedPhase > 0.78f && !garden.storyEmittedThisCycle && breathStoryCooldown <= 0f)
                {
                    garden.storyEmittedThisCycle = true;
                    breathStoryCooldown = 14f;
                    logEvent?.Invoke("magic_world_interact", "breath_garden_" + garden.id, $"phase={clampedPhase:F2}");
                    OnMicroStoryTriggered?.Invoke(FairyMood.Calm, garden.storyLine, "breath_garden_" + garden.id);
                }
                else if (!active || clampedPhase < 0.18f)
                {
                    garden.storyEmittedThisCycle = false;
                }
            }
        }

        /// <summary>
        /// Deterministic visual preview stepper for EditMode showcase captures (advances crystal awakening,
        /// chained flower lanterns, spinning pinwheels, temporary updraft helix/particles, and sky wind-rings).
        /// </summary>
        public void StepVisualsForPreview(float dt)
        {
            if (!initialized || IsSuppressedForControl) return;
            float safeDt = Mathf.Max(0f, dt);
            animClock += safeDt;

            TickMemoryCrystals(safeDt);
            TickWindChimes(safeDt);
            TickTemporaryUpdrafts(safeDt, allowMotorTriggers: false);
            TickSkyWindRings(safeDt, allowMotorTriggers: false);

            if (!Application.isPlaying && safeDt > 0f)
            {
                for (int i = 0; i < windChimes.Count; i++)
                {
                    if (windChimes[i].petalSwirlParticles != null)
                    {
                        windChimes[i].petalSwirlParticles.Simulate(safeDt, true, false);
                    }
                }
                for (int i = 0; i < activeUpdrafts.Count; i++)
                {
                    if (activeUpdrafts[i].particles != null)
                    {
                        activeUpdrafts[i].particles.Simulate(safeDt, true, false);
                    }
                }
            }
        }

        // ------------------------------------------------------------------ Runtime Frame Loop

        private void Update()
        {
            if (!initialized || IsSuppressedForControl || !Application.isPlaying) return;

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            animClock += dt;
            if (updraftStoryCooldown > 0f) updraftStoryCooldown = Mathf.Max(0f, updraftStoryCooldown - dt);

            TickMemoryCrystals(dt);
            TickWindChimes(dt);
            TickTemporaryUpdrafts(dt, allowMotorTriggers: true);
            TickSkyWindRings(dt, allowMotorTriggers: true);
        }

        private void TickMemoryCrystals(float dt)
        {
            Color dormantCol = new Color(0.46f, 0.70f, 0.80f, 1f);
            Color awakeCol = new Color(0.50f, 0.96f, 1.00f, 1f);
            Color goldCol = new Color(1.00f, 0.84f, 0.44f, 1f);

            for (int i = 0; i < crystalClusters.Count; i++)
            {
                MemoryCrystalCluster c = crystalClusters[i];
                if (c.root == null) continue;

                if (c.retriggerCooldown > 0f) c.retriggerCooldown = Mathf.Max(0f, c.retriggerCooldown - dt);

                if (c.awakened && c.awakenAnim < 1f)
                {
                    c.awakenAnim = Mathf.Min(1f, c.awakenAnim + dt * 1.4f);
                }

                float pulse = 0.88f + 0.12f * Mathf.Sin(animClock * 2.4f + i * 1.3f);
                if (c.crystalCore != null)
                {
                    float hoverY = 0.95f + Mathf.Sin(animClock * 1.7f + i) * (c.awakened ? 0.18f : 0.07f);
                    c.crystalCore.localPosition = new Vector3(0f, hoverY, 0f);
                    c.crystalCore.Rotate(0f, dt * (c.awakened ? 52f : 14f), 0f, Space.Self);
                }

                if (c.haloOrbit != null)
                {
                    c.haloOrbit.Rotate(0f, -dt * (c.awakened ? 68f : 18f), dt * 12f, Space.Self);
                    float haloScale = Mathf.Lerp(0.82f, 1.24f, c.awakenAnim);
                    c.haloOrbit.localScale = Vector3.one * haloScale;
                }

                Color baseTint = Color.Lerp(dormantCol, awakeCol, c.awakenAnim);
                Color emissive = Color.Lerp(dormantCol * 0.25f, Color.Lerp(awakeCol, goldCol, 0.35f) * (1.85f * pulse), c.awakenAnim);
                SetLitColorAndEmission(c.crystalMat, baseTint, emissive);
                if (c.pointLight != null)
                {
                    c.pointLight.intensity = Mathf.Lerp(0.25f, 2.8f * pulse, c.awakenAnim);
                    c.pointLight.color = Color.Lerp(awakeCol, goldCol, 0.4f);
                }

                for (int j = 0; j < c.lanterns.Count; j++)
                {
                    LanternNode ln = c.lanterns[j];
                    if (ln.pendingChain)
                    {
                        ln.chainDelay -= dt;
                        if (ln.chainDelay <= 0f)
                        {
                            ln.pendingChain = false;
                            if (!ln.pulseSent)
                            {
                                ln.pulseSent = true;
                                FoliageInteractionBridge.Instance?.TriggerMagicPulse(ln.worldPos, 7.5f, 1.05f, 0.58f);
                            }
                        }
                    }

                    float targetLit = (c.awakened && !ln.pendingChain) ? 1f : 0f;
                    ln.litProgress = Mathf.MoveTowards(ln.litProgress, targetLit, dt * 2.2f);
                    if (ln.orb != null)
                    {
                        float s = Mathf.Lerp(0.22f, 0.34f, ln.litProgress) * (0.95f + 0.05f * Mathf.Sin(animClock * 3.1f + j));
                        ln.orb.localScale = Vector3.one * s;
                    }
                    SetLitColorAndEmission(
                        ln.orbMat,
                        Color.Lerp(new Color(0.60f, 0.66f, 0.68f, 1f), goldCol, ln.litProgress),
                        goldCol * (ln.litProgress * 2.1f * pulse));
                    if (ln.pointLight != null)
                    {
                        ln.pointLight.intensity = ln.litProgress * 1.9f * pulse;
                        ln.pointLight.enabled = ln.litProgress > 0.02f;
                    }
                }
            }
        }

        private void ApplyBreathGardenVisuals(BreathFlowerGarden garden, float breathPhase01)
        {
            float bloom = garden.currentBloom;
            float calm = garden.calmFactor;

            for (int f = 0; f < garden.flowers.Count; f++)
            {
                BreathFlowerUnit unit = garden.flowers[f];
                float openPitch = Mathf.Lerp(18f, 68f, bloom);
                float petalScale = Mathf.Lerp(0.76f, 1.16f, bloom);

                for (int p = 0; p < unit.petals.Count; p++)
                {
                    if (unit.petals[p] == null) continue;
                    float yaw = p * (360f / Mathf.Max(1, unit.petals.Count));
                    unit.petals[p].localRotation = Quaternion.Euler(openPitch, yaw, 0f);
                    unit.petals[p].localScale = new Vector3(0.35f * petalScale, 0.52f * petalScale, 0.14f * petalScale);
                }

                Color budTint = new Color(0.46f, 0.72f, 0.70f, 1f);
                Color bloomTint = new Color(0.56f, 0.96f, 0.94f, 1f);
                Color goldCore = new Color(1.00f, 0.88f, 0.54f, 1f);
                SetLitColorAndEmission(unit.petalMat, Color.Lerp(budTint, bloomTint, bloom), bloomTint * (bloom * 1.45f));
                SetLitColorAndEmission(unit.coreMat, goldCore, goldCore * (0.35f + bloom * 1.95f));
            }

            // Firefly motes draw gently inward during inhale/bloom and orbit serenely
            for (int m = 0; m < garden.fireflyMotes.Count; m++)
            {
                Transform mote = garden.fireflyMotes[m];
                if (mote == null) continue;
                float angle = animClock * (0.65f + (m % 3) * 0.22f) + m * (Mathf.PI * 2f / garden.fireflyMotes.Count);
                float baseRadius = 2.65f + (m % 2) * 0.55f;
                float radius = Mathf.Lerp(baseRadius, 0.72f + (m % 3) * 0.28f, bloom * Mathf.Lerp(0.45f, 1.0f, breathPhase01));
                float height = 1.05f + Mathf.Sin(animClock * 1.6f + m * 1.1f) * 0.28f + bloom * 0.35f;
                mote.localPosition = new Vector3(Mathf.Cos(angle) * radius, height, Mathf.Sin(angle) * radius);
                mote.localScale = Vector3.one * Mathf.Lerp(0.06f, 0.12f, bloom);
            }

            // Nearby mist puffs soften & disperse gently as calm rises
            for (int ms = 0; ms < garden.mistPuffs.Count; ms++)
            {
                Transform puff = garden.mistPuffs[ms];
                if (puff == null) continue;
                float s = Mathf.Lerp(1.0f, 0.22f, calm);
                puff.localScale = new Vector3(s * 1.35f, s * 0.55f, s * 1.35f);
                puff.gameObject.SetActive(s > 0.26f);
            }

            if (garden.mistMat != null)
            {
                Color mc = new Color(0.84f, 0.92f, 0.96f, Mathf.Lerp(0.32f, 0.04f, calm));
                SetColorSafe(garden.mistMat, mc);
            }
        }

        private void TickWindChimes(float dt)
        {
            for (int i = 0; i < windChimes.Count; i++)
            {
                WindChimePinwheel wc = windChimes[i];
                if (wc.root == null) continue;

                // Gentle ambient breeze rotation + smooth decay from ZephyrBloom spin burst
                wc.spinVelocityDeg = Mathf.Lerp(wc.spinVelocityDeg, 28f, 1f - Mathf.Exp(-1.15f * dt));
                wc.swayEnergy = Mathf.Max(0f, wc.swayEnergy - dt * 0.38f);
                wc.swayClock += dt * (2.6f + wc.swayEnergy * 4.5f);

                if (wc.rotorPivot != null)
                {
                    wc.rotorPivot.Rotate(0f, 0f, wc.spinVelocityDeg * dt, Space.Self);
                }

                if (wc.chimesPivot != null)
                {
                    float swayDeg = (3.5f + wc.swayEnergy * 19f) * Mathf.Sin(wc.swayClock + i);
                    float rollDeg = (2.0f + wc.swayEnergy * 12f) * Mathf.Cos(wc.swayClock * 0.8f + i);
                    wc.chimesPivot.localRotation = Quaternion.Euler(swayDeg, 0f, rollDeg);
                }
            }
        }

        private void TickTemporaryUpdrafts(float dt, bool allowMotorTriggers)
        {
            for (int i = activeUpdrafts.Count - 1; i >= 0; i--)
            {
                TemporaryUpdraftColumn col = activeUpdrafts[i];
                col.elapsed += dt;
                if (col.motorTriggerCooldown > 0f)
                {
                    col.motorTriggerCooldown = Mathf.Max(0f, col.motorTriggerCooldown - dt);
                }

                if (col.elapsed >= col.duration)
                {
                    DestroyTemporaryUpdraft(col);
                    activeUpdrafts.RemoveAt(i);
                    continue;
                }

                float t01 = Mathf.Clamp01(col.elapsed / Mathf.Max(0.1f, col.duration));
                float fadeIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(col.elapsed / 0.32f));
                float fadeOut = Mathf.SmoothStep(1f, 0f, Mathf.Clamp01((col.elapsed - (col.duration - 0.85f)) / 0.85f));
                float alpha = fadeIn * fadeOut;

                if (col.helixVisual != null)
                {
                    col.helixVisual.Rotate(0f, 155f * dt, 0f, Space.Self);
                    float scaleXZ = Mathf.Lerp(0.75f, 1.08f, fadeIn);
                    float scaleY = Mathf.Lerp(0.6f, 1.0f, fadeIn) * (1f + 0.04f * Mathf.Sin(col.elapsed * 5f));
                    col.helixVisual.localScale = new Vector3(scaleXZ, scaleY, scaleXZ);
                }

                SetFloatSafe(col.helixMat, "_Opacity", alpha * 0.95f);
                SetColorSafe(col.ringMat, new Color(0.55f, 0.98f, 0.90f, alpha * 0.78f));

                // Check if player walked or jumped into this temporary flower-wind updraft column
                if (allowMotorTriggers && playerTransform != null && playerMotor != null && col.motorTriggerCooldown <= 0f)
                {
                    Vector3 rel = playerTransform.position - col.worldPos;
                    float horizSq = rel.x * rel.x + rel.z * rel.z;
                    if (horizSq <= TemporaryUpdraftRadius * TemporaryUpdraftRadius &&
                        rel.y >= -0.75f && rel.y <= TemporaryUpdraftHeight)
                    {
                        col.motorTriggerCooldown = 0.95f;
                        playerMotor.TriggerTemporaryUpdraft(TemporaryUpdraftUpwardSpeed, TemporaryUpdraftLiftDuration);
                        FoliageInteractionBridge.Instance?.TriggerMagicPulse(col.worldPos, 9.5f, 1.1f, 0.72f);
                        playSoftChime?.Invoke();
                        flowerFairy?.Celebrate();
                        logEvent?.Invoke("magic_world_interact", "zephyr_updraft_launch", "combo=zephyr_to_glide");

                        if (updraftStoryCooldown <= 0f)
                        {
                            updraftStoryCooldown = 12f;
                            OnMicroStoryTriggered?.Invoke(
                                FairyMood.Celebrate,
                                "花风气流托起你啦！趁着上升势头按 [4] 展开风翼，就能轻盈滑向远方花海。",
                                "zephyr_updraft_launch");
                        }
                    }
                }
            }
        }

        private void TickSkyWindRings(float dt, bool allowMotorTriggers)
        {
            for (int i = 0; i < skyWindRings.Count; i++)
            {
                SkyWindRing ring = skyWindRings[i];
                if (ring.root == null) continue;

                if (ring.triggerCooldown > 0f) ring.triggerCooldown = Mathf.Max(0f, ring.triggerCooldown - dt);
                if (ring.boostPulse > 0f) ring.boostPulse = Mathf.Max(0f, ring.boostPulse - dt * 1.45f);

                if (ring.innerSpinRing != null)
                {
                    ring.innerSpinRing.Rotate(0f, 0f, (42f + ring.boostPulse * 240f) * dt, Space.Self);
                }
                if (ring.outerRibbonRing != null)
                {
                    ring.outerRibbonRing.Rotate(0f, 0f, -(24f + ring.boostPulse * 140f) * dt, Space.Self);
                }

                float scalePulse = 1f + ring.boostPulse * 0.22f + Mathf.Sin(animClock * 1.8f + i) * 0.025f;
                ring.root.transform.localScale = Vector3.one * scalePulse;

                float glowBoost = 1f + ring.boostPulse * 0.95f;
                SetFloatSafe(ring.outerMat, "_Opacity", 0.92f * glowBoost);
                SetFloatSafe(ring.innerMat, "_Opacity", 0.96f * glowBoost);

                if (allowMotorTriggers && playerTransform != null && playerMotor != null && ring.triggerCooldown <= 0f)
                {
                    float distSq = (playerTransform.position + Vector3.up * 0.9f - ring.worldPos).sqrMagnitude;
                    if (distSq <= WindRingTriggerRadius * WindRingTriggerRadius)
                    {
                        ring.triggerCooldown = 2.6f;
                        ring.boostPulse = 1f;
                        playerMotor.ApplyWindRingBoost(ring.forwardDir, WindRingBoostSpeed, WindRingLiftSpeed);
                        PlayWindRingChord();
                        playSoftChime?.Invoke();
                        flowerFairy?.Celebrate();
                        FoliageInteractionBridge.Instance?.RecordWakeSample(ring.worldPos, 4.5f, 1.0f);
                        logEvent?.Invoke("magic_world_interact", "sky_wind_ring_" + ring.index, "boost=11.5");

                        if (!ring.storyEmittedOnce)
                        {
                            ring.storyEmittedOnce = true;
                            OnMicroStoryTriggered?.Invoke(FairyMood.Celebrate, ring.storyLine, "sky_wind_ring_" + ring.index);
                        }
                    }
                }
            }
        }

        // ------------------------------------------------------------------ Procedural World Builders

        private void BuildMemoryCrystalsAndLanterns()
        {
            var specs = new[]
            {
                (id: "dawn_south", pos: new Vector2(191.5f, 124f),
                    lanterns: new[] { new Vector2(188.5f, 130f), new Vector2(193.5f, 136f) },
                    story: "记忆晶簇在微光中轻响：原来晨露映着花瓣的样子，风一直替我们记着呢。"),
                (id: "dawn_slope", pos: new Vector2(205.5f, 106f),
                    lanterns: new[] { new Vector2(208.0f, 112f), new Vector2(204.0f, 118f) },
                    story: "花灯顺着微光接连亮起，像把今天一路收集到的好心情串成了暖金色小路。"),
                (id: "meadow_tree", pos: new Vector2(189.0f, 168f),
                    lanterns: new[] { new Vector2(185.5f, 174f), new Vector2(191.5f, 180f) },
                    story: "大树下的微光晶石苏醒啦，微风说，慢下来看风景的每一步都算作礼物。"),
                (id: "lake_shore", pos: new Vector2(154.0f, 193f),
                    lanterns: new[] { new Vector2(148.0f, 191f), new Vector2(144.0f, 195f) },
                    story: "湖岸花灯跟着微光轻轻摇曳，水面把这份安静的亮色温柔地收进了倒影里。"),
                (id: "gorge_gate", pos: new Vector2(278.0f, 210f),
                    lanterns: new[] { new Vector2(284.5f, 211.5f), new Vector2(291.0f, 209.5f) },
                    story: "峡谷口的星光晶簇亮起来了，一盏接一盏，正好照亮脚下温和前行的方向。")
            };

            Material stoneBaseMat = CreateOwnedUrpLit("M_WorldCrystal_Base", new Color(0.45f, 0.50f, 0.48f), 0.14f);
            Material woodStemMat = CreateOwnedUrpLit("M_WorldLantern_Stem", new Color(0.32f, 0.25f, 0.18f), 0.12f);
            Material capMat = CreateOwnedUrpLit("M_WorldLantern_Cap", new Color(0.28f, 0.54f, 0.44f), 0.22f);

            for (int i = 0; i < specs.Length; i++)
            {
                var spec = specs[i];
                Vector3 pos = GroundedPos(spec.pos);

                GameObject root = CreateOwnedObject("MemoryCrystal_" + spec.id, worldRoot.transform);
                root.transform.position = pos;

                // Grounded stone plinth
                GameObject plinth = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                plinth.name = "StonePlinth";
                plinth.transform.SetParent(root.transform, false);
                plinth.transform.localPosition = new Vector3(0f, 0.16f, 0f);
                plinth.transform.localScale = new Vector3(0.76f, 0.16f, 0.76f);
                SafeDestroy(plinth.GetComponent<Collider>());
                plinth.GetComponent<Renderer>().sharedMaterial = stoneBaseMat;

                // Faceted floating memory crystal
                Material crystalMat = CreateOwnedUrpLit("M_CrystalCore_" + spec.id, new Color(0.46f, 0.70f, 0.80f), 0.65f, new Color(0.20f, 0.34f, 0.42f));
                GameObject core = CreateOwnedObject("CrystalCore", root.transform);
                core.transform.localPosition = new Vector3(0f, 0.95f, 0f);
                AttachMeshRenderer(core, sharedCrystalMesh, crystalMat);

                // Orbiting crystal halo ring
                Material haloMat = CreateOwnedAdditiveUnlit("M_CrystalHalo_" + spec.id, new Color(0.56f, 0.96f, 1.0f, 0.72f));
                GameObject haloGo = CreateOwnedObject("CrystalHalo", root.transform);
                haloGo.transform.localPosition = new Vector3(0f, 0.95f, 0f);
                LineRenderer lr = haloGo.AddComponent<LineRenderer>();
                lr.useWorldSpace = false;
                lr.loop = true;
                lr.positionCount = 24;
                lr.widthMultiplier = 0.045f;
                lr.sharedMaterial = haloMat;
                lr.shadowCastingMode = ShadowCastingMode.Off;
                for (int k = 0; k < 24; k++)
                {
                    float a = k * Mathf.PI * 2f / 24f;
                    lr.SetPosition(k, new Vector3(Mathf.Cos(a) * 0.56f, Mathf.Sin(a) * 0.14f, Mathf.Sin(a) * 0.56f));
                }

                Light pt = core.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.range = 7.5f;
                pt.intensity = 0.25f;
                pt.color = new Color(0.56f, 0.96f, 1.0f);

                var cluster = new MemoryCrystalCluster
                {
                    owner = this,
                    id = spec.id,
                    storyLine = spec.story,
                    root = root,
                    crystalCore = core.transform,
                    haloOrbit = haloGo.transform,
                    crystalMat = crystalMat,
                    haloMat = haloMat,
                    pointLight = pt,
                    worldPos = pos
                };

                // Build chained neighboring flower lanterns
                for (int j = 0; j < spec.lanterns.Length; j++)
                {
                    Vector3 lPos = GroundedPos(spec.lanterns[j]);
                    GameObject lRoot = CreateOwnedObject($"FlowerLantern_{spec.id}_{j + 1}", root.transform);
                    lRoot.transform.position = lPos;

                    GameObject stem = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    stem.name = "Stem";
                    stem.transform.SetParent(lRoot.transform, false);
                    stem.transform.localPosition = new Vector3(0f, 0.72f, 0f);
                    stem.transform.localScale = new Vector3(0.08f, 0.72f, 0.08f);
                    SafeDestroy(stem.GetComponent<Collider>());
                    stem.GetComponent<Renderer>().sharedMaterial = woodStemMat;

                    GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    cap.name = "PetalCap";
                    cap.transform.SetParent(lRoot.transform, false);
                    cap.transform.localPosition = new Vector3(0f, 1.50f, 0f);
                    cap.transform.localScale = new Vector3(0.46f, 0.18f, 0.46f);
                    SafeDestroy(cap.GetComponent<Collider>());
                    cap.GetComponent<Renderer>().sharedMaterial = capMat;

                    Material orbMat = CreateOwnedUrpLit($"M_FlowerLanternOrb_{spec.id}_{j}", new Color(0.62f, 0.68f, 0.70f), 0.35f);
                    GameObject orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    orb.name = "GlowBud";
                    orb.transform.SetParent(lRoot.transform, false);
                    orb.transform.localPosition = new Vector3(0f, 1.32f, 0f);
                    orb.transform.localScale = Vector3.one * 0.22f;
                    SafeDestroy(orb.GetComponent<Collider>());
                    Renderer orbR = orb.GetComponent<Renderer>();
                    orbR.sharedMaterial = orbMat;
                    orbR.shadowCastingMode = ShadowCastingMode.Off;

                    Light lPt = orb.AddComponent<Light>();
                    lPt.type = LightType.Point;
                    lPt.color = new Color(1.00f, 0.84f, 0.46f);
                    lPt.range = 6.0f;
                    lPt.intensity = 0f;
                    lPt.enabled = false;

                    cluster.lanterns.Add(new LanternNode
                    {
                        root = lRoot.transform,
                        orb = orb.transform,
                        orbMat = orbMat,
                        pointLight = lPt,
                        worldPos = lPos
                    });
                }

                crystalClusters.Add(cluster);
                interactables.Add(cluster);
            }
        }

        private void BuildBreathFlowerGardens()
        {
            var specs = new[]
            {
                (id: "dawn_clearing", pos: new Vector2(203.0f, 124f),
                    story: "花圃里的花苞正跟着你的呼吸慢慢舒展，连飞舞的萤火也安静地围拢过来了。"),
                (id: "dusk_shore", pos: new Vector2(142.0f, 209f),
                    story: "湖畔的共鸣花朵随吸气轻轻绽开，淡淡的水雾也跟着沉静散开了。"),
                (id: "rain_clearing", pos: new Vector2(191.5f, 294f),
                    story: "松林旁的青蓝花蕾回应了你的节律，呼气时，肩头的轻雾仿佛也一起落了下来。"),
                (id: "meadow_knoll", pos: new Vector2(214.0f, 186f),
                    story: "草原上的共振花丛听懂了你的呼吸节奏，花瓣一开一合，像在轻声陪你数拍子。")
            };

            Material stemMat = CreateOwnedUrpLit("M_BreathFlower_Stem", new Color(0.24f, 0.52f, 0.36f), 0.14f);

            for (int i = 0; i < specs.Length; i++)
            {
                var spec = specs[i];
                Vector3 centerPos = GroundedPos(spec.pos);
                GameObject root = CreateOwnedObject("BreathFlowerGarden_" + spec.id, worldRoot.transform);
                root.transform.position = centerPos;

                Material fireflyMat = CreateOwnedAdditiveUnlit("M_GardenFirefly_" + spec.id, new Color(0.88f, 1.00f, 0.72f, 0.92f));
                Material mistMat = CreateOwnedTransparentUnlit("M_GardenMist_" + spec.id, new Color(0.84f, 0.92f, 0.96f, 0.30f));

                var garden = new BreathFlowerGarden
                {
                    owner = this,
                    id = spec.id,
                    storyLine = spec.story,
                    root = root,
                    worldPos = centerPos,
                    fireflyMat = fireflyMat,
                    mistMat = mistMat,
                    currentBloom = 0.08f
                };

                // 6 articulated low-poly resonance blossoms
                for (int f = 0; f < 6; f++)
                {
                    float angle = f * Mathf.PI * 2f / 5f;
                    float dist = f == 0 ? 0f : 1.35f;
                    Vector3 fWorld = GroundedPos(new Vector2(centerPos.x + Mathf.Cos(angle) * dist, centerPos.z + Mathf.Sin(angle) * dist));

                    GameObject fRoot = CreateOwnedObject($"ResonanceFlower_{f}", root.transform);
                    fRoot.transform.position = fWorld;

                    GameObject stalk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    stalk.transform.SetParent(fRoot.transform, false);
                    stalk.transform.localPosition = new Vector3(0f, 0.45f, 0f);
                    stalk.transform.localScale = new Vector3(0.08f, 0.45f, 0.08f);
                    SafeDestroy(stalk.GetComponent<Collider>());
                    stalk.GetComponent<Renderer>().sharedMaterial = stemMat;

                    Material petalMat = CreateOwnedUrpLit($"M_BreathPetal_{spec.id}_{f}", new Color(0.46f, 0.72f, 0.70f), 0.28f);
                    Material coreMat = CreateOwnedUrpLit($"M_BreathCore_{spec.id}_{f}", new Color(1.00f, 0.88f, 0.54f), 0.30f, new Color(1.00f, 0.88f, 0.54f) * 0.45f);

                    GameObject coreSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    coreSphere.transform.SetParent(fRoot.transform, false);
                    coreSphere.transform.localPosition = new Vector3(0f, 0.90f, 0f);
                    coreSphere.transform.localScale = Vector3.one * 0.22f;
                    SafeDestroy(coreSphere.GetComponent<Collider>());
                    coreSphere.GetComponent<Renderer>().sharedMaterial = coreMat;

                    var unit = new BreathFlowerUnit
                    {
                        root = fRoot.transform,
                        petalMat = petalMat,
                        coreMat = coreMat,
                        phaseOffset = f * 0.4f
                    };

                    for (int p = 0; p < 5; p++)
                    {
                        GameObject petal = CreateOwnedObject($"Petal_{p}", fRoot.transform);
                        petal.transform.localPosition = new Vector3(0f, 0.88f, 0f);
                        AttachMeshRenderer(petal, sharedPetalMesh, petalMat);
                        unit.petals.Add(petal.transform);
                    }

                    garden.flowers.Add(unit);
                }

                // 6 soft firefly motes
                for (int m = 0; m < 6; m++)
                {
                    GameObject mote = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    mote.name = $"GardenFirefly_{m}";
                    mote.transform.SetParent(root.transform, false);
                    mote.transform.localScale = Vector3.one * 0.07f;
                    SafeDestroy(mote.GetComponent<Collider>());
                    Renderer mr = mote.GetComponent<Renderer>();
                    mr.sharedMaterial = fireflyMat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    garden.fireflyMotes.Add(mote.transform);
                }

                // 3 gentle ambient mist puffs
                for (int ms = 0; ms < 3; ms++)
                {
                    float a = ms * Mathf.PI * 2f / 3f + 0.5f;
                    GameObject puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    puff.name = $"GardenMist_{ms}";
                    puff.transform.SetParent(root.transform, false);
                    puff.transform.localPosition = new Vector3(Mathf.Cos(a) * 1.6f, 0.65f, Mathf.Sin(a) * 1.6f);
                    puff.transform.localScale = new Vector3(1.35f, 0.55f, 1.35f);
                    SafeDestroy(puff.GetComponent<Collider>());
                    Renderer r = puff.GetComponent<Renderer>();
                    r.sharedMaterial = mistMat;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    garden.mistPuffs.Add(puff.transform);
                }

                ApplyBreathGardenVisuals(garden, 0f);
                breathGardens.Add(garden);
                interactables.Add(garden);
            }
        }

        private void BuildWindChimesAndPinwheels()
        {
            var specs = new[]
            {
                (id: "dawn_ridge", pos: new Vector2(193.5f, 104f),
                    story: "花坡上的风车与风铃被清风吹响了，花瓣丝带正载着暖意旋转升空呢！"),
                (id: "dawn_mid", pos: new Vector2(203.5f, 142f),
                    story: "清风拂过转动的风车叶片，前方的花风气流也跟着聚成了一道轻盈风柱。"),
                (id: "rain_turn", pos: new Vector2(204.5f, 280f),
                    story: "林间风铃发出清脆轻响，松林里微微潮湿的空气也变得轻快通透起来。"),
                (id: "gorge_crest", pos: new Vector2(296.0f, 198f),
                    story: "山谷口的风车迎风转起暖色光圈，一阵柔和的清风沿着峡谷传向了远方。")
            };

            Material postMat = CreateOwnedUrpLit("M_WindChime_Post", new Color(0.38f, 0.28f, 0.20f), 0.16f);
            Material bladeMatA = CreateOwnedUrpLit("M_Pinwheel_Mint", new Color(0.46f, 0.90f, 0.78f), 0.28f, new Color(0.24f, 0.58f, 0.52f) * 0.6f);
            Material bladeMatB = CreateOwnedUrpLit("M_Pinwheel_Gold", new Color(1.00f, 0.88f, 0.54f), 0.28f, new Color(0.86f, 0.68f, 0.30f) * 0.6f);
            Material chimeMat = CreateOwnedUrpLit("M_WindChime_Brass", new Color(0.92f, 0.82f, 0.54f), 0.55f, new Color(0.48f, 0.86f, 0.88f) * 0.45f);

            for (int i = 0; i < specs.Length; i++)
            {
                var spec = specs[i];
                Vector3 pos = GroundedPos(spec.pos);
                GameObject root = CreateOwnedObject("WindChimePinwheel_" + spec.id, worldRoot.transform);
                root.transform.position = pos;

                // Slender wooden post
                GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                post.name = "Post";
                post.transform.SetParent(root.transform, false);
                post.transform.localPosition = new Vector3(0f, 1.15f, 0f);
                post.transform.localScale = new Vector3(0.11f, 1.15f, 0.11f);
                SafeDestroy(post.GetComponent<Collider>());
                post.GetComponent<Renderer>().sharedMaterial = postMat;

                // Crossbar for hanging chimes
                GameObject arm = GameObject.CreatePrimitive(PrimitiveType.Cube);
                arm.name = "ChimeCrossbar";
                arm.transform.SetParent(root.transform, false);
                arm.transform.localPosition = new Vector3(0.38f, 1.92f, 0f);
                arm.transform.localScale = new Vector3(0.76f, 0.06f, 0.06f);
                SafeDestroy(arm.GetComponent<Collider>());
                arm.GetComponent<Renderer>().sharedMaterial = postMat;

                // Pinwheel rotor pivot
                GameObject rotor = CreateOwnedObject("PinwheelRotor", root.transform);
                rotor.transform.localPosition = new Vector3(0f, 2.25f, 0.14f);

                GameObject hub = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                hub.transform.SetParent(rotor.transform, false);
                hub.transform.localScale = Vector3.one * 0.18f;
                SafeDestroy(hub.GetComponent<Collider>());
                hub.GetComponent<Renderer>().sharedMaterial = bladeMatB;

                for (int b = 0; b < 4; b++)
                {
                    GameObject bladeHolder = CreateOwnedObject($"Blade_{b}", rotor.transform);
                    bladeHolder.transform.localRotation = Quaternion.Euler(0f, 0f, b * 90f);
                    GameObject blade = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    blade.transform.SetParent(bladeHolder.transform, false);
                    blade.transform.localPosition = new Vector3(0.10f, 0.36f, 0f);
                    blade.transform.localRotation = Quaternion.Euler(0f, 22f, -12f);
                    blade.transform.localScale = new Vector3(0.24f, 0.56f, 0.03f);
                    SafeDestroy(blade.GetComponent<Collider>());
                    blade.GetComponent<Renderer>().sharedMaterial = (b % 2 == 0) ? bladeMatA : bladeMatB;
                }

                // Hanging wind chime tubes
                GameObject chimesPivot = CreateOwnedObject("ChimesPivot", root.transform);
                chimesPivot.transform.localPosition = new Vector3(0.56f, 1.90f, 0f);
                for (int t = 0; t < 3; t++)
                {
                    float len = 0.28f + t * 0.07f;
                    GameObject tube = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    tube.transform.SetParent(chimesPivot.transform, false);
                    tube.transform.localPosition = new Vector3((t - 1) * 0.12f, -len - 0.06f, 0f);
                    tube.transform.localScale = new Vector3(0.035f, len, 0.035f);
                    SafeDestroy(tube.GetComponent<Collider>());
                    tube.GetComponent<Renderer>().sharedMaterial = chimeMat;
                }

                // Swirling 3D petal ribbon particle burst
                ParticleSystem petals = BuildPetalSwirlParticles(root.transform, new Vector3(0f, 2.0f, 0f));

                var wc = new WindChimePinwheel
                {
                    owner = this,
                    id = spec.id,
                    storyLine = spec.story,
                    root = root,
                    rotorPivot = rotor.transform,
                    chimesPivot = chimesPivot.transform,
                    petalSwirlParticles = petals,
                    worldPos = pos
                };

                windChimes.Add(wc);
                interactables.Add(wc);
            }
        }

        private void BuildSkyWindRings()
        {
            // 5 luminous gentle sky wind-rings arching across Dawn Valley -> Central Great Tree -> Dusk Lake
            Vector2[] xzPoints =
            {
                new Vector2(196f, 114f),
                new Vector2(194f, 152f),
                new Vector2(182f, 190f),
                new Vector2(150f, 198f),
                new Vector2(116f, 206f)
            };

            float[] heightsAboveSurface = { 7.5f, 9.5f, 12.0f, 9.5f, 6.8f };
            string[] stories =
            {
                "穿过晨曦风环啦！暖风轻轻推着双翼滑向中央草原与大树。",
                "第二道天空风环在阳光里轻响，脚下的整片花海都在慢慢展开呢。",
                "绕过中央大树的绿荫风环，风声变得更开阔轻盈啦！",
                "顺着暮色风环向湖畔滑行，远处的湖面正闪着温柔的波光。",
                "五道天空风环的最后一段落向静湖上空，乘着晚风慢慢飞吧。"
            };

            Shader ribbonShader = FindShaderSafe("EmoReg/EnergyRibbonURP");

            for (int i = 0; i < xzPoints.Length; i++)
            {
                float surfaceY = Mathf.Max(SampleGroundHeight(xzPoints[i]), OpenWorldWaterLevel);
                Vector3 ringPos = new Vector3(xzPoints[i].x, surfaceY + heightsAboveSurface[i], xzPoints[i].y);

                Vector3 nextPos;
                if (i < xzPoints.Length - 1)
                {
                    float nextSurfaceY = Mathf.Max(SampleGroundHeight(xzPoints[i + 1]), OpenWorldWaterLevel);
                    nextPos = new Vector3(xzPoints[i + 1].x, nextSurfaceY + heightsAboveSurface[i + 1], xzPoints[i + 1].y);
                }
                else
                {
                    nextPos = ringPos + new Vector3(-28f, -1.5f, 4f);
                }

                Vector3 forwardDir = (nextPos - ringPos);
                forwardDir.y *= 0.35f;
                forwardDir = forwardDir.sqrMagnitude > 0.01f ? forwardDir.normalized : Vector3.forward;

                GameObject root = CreateOwnedObject($"SkyWindRing_{i + 1}", worldRoot.transform);
                root.transform.SetPositionAndRotation(ringPos, Quaternion.LookRotation(forwardDir, Vector3.up));

                Material outerMat = CreateOwnedMaterial(ribbonShader, $"M_SkyWindRing_Outer_{i + 1}");
                SetColorSafe(outerMat, new Color(1.00f, 0.86f, 0.48f, 1f) * 1.40f);
                SetColorPropertySafe(outerMat, "_CoreTint", new Color(1.00f, 0.98f, 0.86f, 1f) * 1.55f);
                SetFloatSafe(outerMat, "_FlowSpeed", 1.35f);
                SetFloatSafe(outerMat, "_Opacity", 0.92f);
                SetFloatSafe(outerMat, "_EdgeSoftness", 0.48f);
                SetFloatSafe(outerMat, "_LoopUV", 1f);

                Material innerMat = CreateOwnedMaterial(ribbonShader, $"M_SkyWindRing_Inner_{i + 1}");
                SetColorSafe(innerMat, new Color(0.38f, 0.96f, 1.00f, 1f) * 1.48f);
                SetColorPropertySafe(innerMat, "_CoreTint", new Color(0.92f, 1.00f, 1.00f, 1f) * 1.60f);
                SetFloatSafe(innerMat, "_FlowSpeed", -1.85f);
                SetFloatSafe(innerMat, "_Opacity", 0.96f);
                SetFloatSafe(innerMat, "_EdgeSoftness", 0.45f);
                SetFloatSafe(innerMat, "_LoopUV", 1f);

                GameObject outerGo = CreateOwnedObject("OuterGoldenHalo", root.transform);
                outerGo.transform.localScale = Vector3.one * 2.95f;
                AttachMeshRenderer(outerGo, sharedRingBandMesh, outerMat);

                GameObject innerGo = CreateOwnedObject("InnerWindStream", root.transform);
                innerGo.transform.localScale = Vector3.one * 2.48f;
                AttachMeshRenderer(innerGo, sharedRingBandMesh, innerMat);

                var ring = new SkyWindRing
                {
                    owner = this,
                    index = i + 1,
                    storyLine = stories[i],
                    root = root,
                    innerSpinRing = innerGo.transform,
                    outerRibbonRing = outerGo.transform,
                    outerMat = outerMat,
                    innerMat = innerMat,
                    worldPos = ringPos,
                    forwardDir = forwardDir
                };

                skyWindRings.Add(ring);
                interactables.Add(ring);
            }
        }

        private Vector3 SpawnTemporaryUpdraftAhead(Vector3 origin)
        {
            // Keep at most 2 temporary updraft columns active simultaneously
            if (activeUpdrafts.Count >= 2)
            {
                DestroyTemporaryUpdraft(activeUpdrafts[0]);
                activeUpdrafts.RemoveAt(0);
            }

            Vector3 flatForward = playerTransform != null ? playerTransform.forward : Vector3.forward;
            flatForward.y = 0f;
            if (flatForward.sqrMagnitude < 0.001f) flatForward = Vector3.forward;
            flatForward.Normalize();

            Vector3 spawnGuess = origin + flatForward * TemporaryUpdraftOffsetAhead;
            float groundY = SampleGroundHeight(new Vector2(spawnGuess.x, spawnGuess.z));
            // If player is on an elevated pier/bridge above terrain, anchor softly at player feet height
            float baseY = Mathf.Abs(origin.y - groundY) < 2.2f ? groundY : origin.y;
            Vector3 updraftPos = new Vector3(spawnGuess.x, baseY, spawnGuess.z);

            GameObject root = new GameObject("ZephyrTemporaryUpdraft");
            root.hideFlags = HideFlags.DontSaveInEditor;
            if (updraftsContainer != null) root.transform.SetParent(updraftsContainer.transform, false);
            root.transform.position = updraftPos;

            Shader ribbonShader = FindShaderSafe("EmoReg/EnergyRibbonURP");
            Material helixMat = new Material(ribbonShader) { name = "M_TempUpdraftHelix", hideFlags = HideFlags.DontSaveInEditor };
            SetColorSafe(helixMat, new Color(0.42f, 0.98f, 0.88f, 1f) * 1.48f);
            SetColorPropertySafe(helixMat, "_CoreTint", new Color(0.95f, 1.00f, 0.92f, 1f) * 1.60f);
            SetFloatSafe(helixMat, "_FlowSpeed", 2.4f);
            SetFloatSafe(helixMat, "_Opacity", 0.92f);
            SetFloatSafe(helixMat, "_EdgeSoftness", 0.48f);
            SetFloatSafe(helixMat, "_LoopUV", 0f);

            GameObject helixGo = new GameObject("UpdraftHelixMesh");
            helixGo.transform.SetParent(root.transform, false);
            AttachMeshRenderer(helixGo, sharedUpdraftHelixMesh, helixMat);

            Material ringMat = CreateTransientAdditiveUnlit("M_TempUpdraftRing", new Color(0.55f, 0.98f, 0.90f, 0.78f));
            GameObject ringGo = new GameObject("UpdraftBaseRing");
            ringGo.transform.SetParent(root.transform, false);
            LineRenderer lr = ringGo.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = 32;
            lr.widthMultiplier = 0.08f;
            lr.sharedMaterial = ringMat;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            for (int i = 0; i < 32; i++)
            {
                float a = i * Mathf.PI * 2f / 32f;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * 1.85f, 0.16f, Mathf.Sin(a) * 1.85f));
            }

            ParticleSystem ps = BuildUpdraftColumnParticles(root.transform);

            var col = new TemporaryUpdraftColumn
            {
                root = root,
                helixVisual = helixGo.transform,
                helixMat = helixMat,
                ringMat = ringMat,
                particles = ps,
                worldPos = updraftPos,
                elapsed = 0f,
                duration = TemporaryUpdraftDuration,
                motorTriggerCooldown = 0f
            };
            activeUpdrafts.Add(col);

            logEvent?.Invoke("magic_world_interact", "zephyr_updraft_spawn", $"pos=({updraftPos.x:F1},{updraftPos.z:F1})");
            return updraftPos;
        }

        private void ClearAllTemporaryUpdrafts()
        {
            for (int i = activeUpdrafts.Count - 1; i >= 0; i--)
            {
                DestroyTemporaryUpdraft(activeUpdrafts[i]);
            }
            activeUpdrafts.Clear();
        }

        private static void DestroyTemporaryUpdraft(TemporaryUpdraftColumn col)
        {
            if (col == null) return;
            if (col.particles != null)
            {
                ParticleSystemRenderer pr = col.particles.GetComponent<ParticleSystemRenderer>();
                if (pr != null && pr.sharedMaterial != null) SafeDestroy(pr.sharedMaterial);
            }
            SafeDestroy(col.helixMat);
            SafeDestroy(col.ringMat);
            SafeDestroy(col.root);
        }

        // ------------------------------------------------------------------ Procedural Meshes, Particles & Audio

        private void EnsureSharedAssets()
        {
            if (sharedCrystalMesh == null)
            {
                sharedCrystalMesh = BuildCrystalMesh();
                ownedMeshes.Add(sharedCrystalMesh);
            }
            if (sharedPetalMesh == null)
            {
                sharedPetalMesh = BuildPetalMesh();
                ownedMeshes.Add(sharedPetalMesh);
            }
            if (sharedUpdraftHelixMesh == null)
            {
                sharedUpdraftHelixMesh = BuildUpdraftHelixMesh();
                ownedMeshes.Add(sharedUpdraftHelixMesh);
            }
            if (sharedRingBandMesh == null)
            {
                sharedRingBandMesh = BuildSkyRingBandMesh();
                ownedMeshes.Add(sharedRingBandMesh);
            }
            if (softParticleTex == null)
            {
                softParticleTex = CreateRadialGlowTexture(24);
            }
            if (petalParticleTex == null)
            {
                petalParticleTex = CreatePetalTexture(24);
            }
        }

        private static Mesh BuildCrystalMesh()
        {
            Mesh mesh = new Mesh { name = "Procedural_MemoryCrystal" };
            const int sides = 6;
            const float radius = 0.28f;
            const float topY = 0.62f;
            const float midY = 0.08f;
            const float botY = -0.42f;

            var verts = new List<Vector3>(sides * 6);
            var tris = new List<int>(sides * 6);

            Vector3 top = new Vector3(0f, topY, 0f);
            Vector3 bot = new Vector3(0f, botY, 0f);

            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides;
                float a1 = (i + 1) * Mathf.PI * 2f / sides;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * radius, midY, Mathf.Sin(a0) * radius);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * radius, midY, Mathf.Sin(a1) * radius);

                int idx = verts.Count;
                verts.Add(top); verts.Add(p1); verts.Add(p0);
                tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);

                int idx2 = verts.Count;
                verts.Add(bot); verts.Add(p0); verts.Add(p1);
                tris.Add(idx2); tris.Add(idx2 + 1); tris.Add(idx2 + 2);
            }

            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildPetalMesh()
        {
            Mesh mesh = new Mesh { name = "Procedural_BreathFlowerPetal" };
            // 8 distinct vertices (4 front + 4 back) so RecalculateNormals() computes crisp outward unit normals on both faces
            Vector3[] verts =
            {
                // Front face (0..3)
                new Vector3(0f, 0f, 0.008f),
                new Vector3(-0.48f, 0.45f, 0.09f),
                new Vector3(0.48f, 0.45f, 0.09f),
                new Vector3(0f, 1.0f, 0.03f),
                // Back face (4..7)
                new Vector3(0f, 0f, -0.008f),
                new Vector3(-0.48f, 0.45f, 0.07f),
                new Vector3(0.48f, 0.45f, 0.07f),
                new Vector3(0f, 1.0f, 0.01f)
            };
            Vector2[] uvs =
            {
                new Vector2(0.5f, 0f), new Vector2(0f, 0.45f), new Vector2(1f, 0.45f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 0f), new Vector2(0f, 0.45f), new Vector2(1f, 0.45f), new Vector2(0.5f, 1f)
            };
            int[] tris =
            {
                // Front face
                0, 1, 2,
                1, 3, 2,
                // Back face (opposite winding)
                4, 6, 5,
                5, 6, 7
            };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildUpdraftHelixMesh()
        {
            Mesh mesh = new Mesh { name = "Procedural_UpdraftHelix" };
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var colors = new List<Color>();
            var tris = new List<int>();

            const int strands = 3;
            const int segs = 28;
            const float height = 7.4f;

            for (int s = 0; s < strands; s++)
            {
                float baseAngle = s * Mathf.PI * 2f / strands;
                int baseIdx = verts.Count;
                for (int i = 0; i <= segs; i++)
                {
                    float u = i / (float)segs;
                    float angle = baseAngle + u * Mathf.PI * 3.4f;
                    float r = Mathf.Lerp(1.35f, 2.05f, u) + Mathf.Sin(u * Mathf.PI * 2f) * 0.16f;
                    float y = 0.25f + u * height;
                    float halfH = Mathf.Lerp(0.14f, 0.30f, Mathf.Sin(u * Mathf.PI));

                    Vector3 c = new Vector3(Mathf.Cos(angle) * r, y, Mathf.Sin(angle) * r);
                    verts.Add(c - Vector3.up * halfH);
                    verts.Add(c + Vector3.up * halfH);
                    uvs.Add(new Vector2(u, 0f));
                    uvs.Add(new Vector2(u, 1f));
                    Color col = Color.Lerp(new Color(0.58f, 1.0f, 0.90f, 1f), new Color(1.0f, 0.95f, 0.72f, 1f), u * 0.5f);
                    colors.Add(col);
                    colors.Add(col);
                }

                for (int i = 0; i < segs; i++)
                {
                    int i0 = baseIdx + i * 2;
                    int i1 = i0 + 1;
                    int i2 = i0 + 2;
                    int i3 = i0 + 3;
                    tris.Add(i0); tris.Add(i2); tris.Add(i1);
                    tris.Add(i1); tris.Add(i2); tris.Add(i3);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildSkyRingBandMesh()
        {
            Mesh mesh = new Mesh { name = "Procedural_SkyWindRingBand" };
            const int segs = 40;
            const float halfDepth = 0.16f;
            const float innerR = 0.90f;
            const float outerR = 1.00f;

            var verts = new Vector3[(segs + 1) * 2];
            var uvs = new Vector2[(segs + 1) * 2];
            var colors = new Color[(segs + 1) * 2];
            var tris = new int[segs * 6];

            for (int i = 0; i <= segs; i++)
            {
                float frac = i / (float)segs;
                float a = frac * Mathf.PI * 2f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);

                int vi = i * 2;
                verts[vi] = new Vector3(c * innerR, s * innerR, -halfDepth);
                verts[vi + 1] = new Vector3(c * outerR, s * outerR, halfDepth);
                uvs[vi] = new Vector2(frac * 3f, 0f);
                uvs[vi + 1] = new Vector2(frac * 3f, 1f);
                colors[vi] = Color.white;
                colors[vi + 1] = Color.white;
            }

            int t = 0;
            for (int i = 0; i < segs; i++)
            {
                int i0 = i * 2;
                int i1 = i0 + 1;
                int i2 = i0 + 2;
                int i3 = i0 + 3;
                tris[t++] = i0; tris[t++] = i1; tris[t++] = i2;
                tris[t++] = i1; tris[t++] = i3; tris[t++] = i2;
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = colors;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private ParticleSystem BuildPetalSwirlParticles(Transform parent, Vector3 localPos)
        {
            GameObject go = CreateOwnedObject("PetalSwirlParticles", parent);
            go.transform.localPosition = localPos;
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.loop = true;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.18f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.78f, 0.86f, 0.92f),
                new Color(1.00f, 0.90f, 0.56f, 0.92f));
            main.maxParticles = 48;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 2.5f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.85f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.y = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.orbitalY = new ParticleSystem.MinMaxCurve(2.2f, 3.6f);
            vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);

            Material pMat = CreateOwnedParticleMaterial("M_PinwheelPetalSwirl", petalParticleTex, additive: false);
            var pr = ps.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = pMat;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            pr.receiveShadows = false;
            ps.Play();
            return ps;
        }

        private ParticleSystem BuildUpdraftColumnParticles(Transform parent)
        {
            GameObject go = new GameObject("UpdraftPetalWindParticles");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.up * 0.2f;
            ParticleSystem ps = go.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.loop = true;
            main.duration = 4.5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.26f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.68f, 0.99f, 0.92f, 0.85f),
                new Color(1.00f, 0.92f, 0.68f, 0.85f));
            main.maxParticles = 64;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 24f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 1.65f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.y = new ParticleSystem.MinMaxCurve(3.4f, 5.2f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.orbitalY = new ParticleSystem.MinMaxCurve(2.0f, 3.2f);
            vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);

            Shader psShader = FindShaderSafe("Universal Render Pipeline/Particles/Unlit");
            Material pMat = new Material(psShader) { name = "M_TempUpdraftParticles", hideFlags = HideFlags.DontSaveInEditor };
            if (pMat.HasProperty("_BaseMap")) pMat.SetTexture("_BaseMap", petalParticleTex);
            if (pMat.HasProperty("_BaseColor")) pMat.SetColor("_BaseColor", Color.white);
            if (pMat.HasProperty("_Surface")) pMat.SetFloat("_Surface", 1f);
            if (pMat.HasProperty("_Blend")) pMat.SetFloat("_Blend", 2f);
            if (pMat.HasProperty("_SrcBlend")) pMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (pMat.HasProperty("_DstBlend")) pMat.SetFloat("_DstBlend", (float)BlendMode.One);
            if (pMat.HasProperty("_ZWrite")) pMat.SetFloat("_ZWrite", 0f);
            pMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            pMat.EnableKeyword("_BLENDMODE_ADD");
            pMat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            pMat.SetOverrideTag("RenderType", "Transparent");
            pMat.renderQueue = (int)RenderQueue.Transparent;

            var pr = ps.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = pMat;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            pr.receiveShadows = false;
            return ps;
        }

        private void BuildAudioChord()
        {
            if (!Application.isPlaying) return;
            if (chimeChordAudio == null)
            {
                chimeChordAudio = gameObject.GetComponent<AudioSource>();
                if (chimeChordAudio == null) chimeChordAudio = gameObject.AddComponent<AudioSource>();
                chimeChordAudio.spatialBlend = 0f;
                chimeChordAudio.volume = 0.24f;
            }

            if (windRingChordClip == null)
            {
                const int sampleRate = 44100;
                const int samples = 26460; // 0.6s gentle pentatonic triad chord (C5-E5-G5-B5 shimmer)
                float[] data = new float[samples];
                for (int i = 0; i < samples; i++)
                {
                    float t = i / (float)sampleRate;
                    float env = Mathf.Exp(-t * 5.2f) * Mathf.Min(1f, t * 60f);
                    float w = Mathf.Sin(2f * Mathf.PI * 523.25f * t) * 0.40f
                            + Mathf.Sin(2f * Mathf.PI * 659.25f * t) * 0.30f
                            + Mathf.Sin(2f * Mathf.PI * 783.99f * t) * 0.22f
                            + Mathf.Sin(2f * Mathf.PI * 1046.50f * t) * 0.14f;
                    data[i] = w * env * 0.26f;
                }
                windRingChordClip = AudioClip.Create("SkyWindRingChord", samples, 1, sampleRate, false);
                windRingChordClip.SetData(data, 0);
            }
        }

        private void PlayWindRingChord()
        {
            if (Application.isPlaying && chimeChordAudio != null && windRingChordClip != null)
            {
                chimeChordAudio.PlayOneShot(windRingChordClip);
            }
        }

        // ------------------------------------------------------------------ Helpers

        private Vector3 GroundedPos(Vector2 xz)
        {
            float y = SampleGroundHeight(xz);
            return new Vector3(xz.x, y, xz.y);
        }

        private float SampleGroundHeight(Vector2 xz)
        {
            Terrain t = Terrain.activeTerrain;
            if (t != null && t.terrainData != null)
            {
                return t.SampleHeight(new Vector3(xz.x, 0f, xz.y)) + t.transform.position.y;
            }
            return playerTransform != null ? playerTransform.position.y : 0f;
        }

        private GameObject CreateOwnedObject(string objName, Transform parent)
        {
            GameObject go = new GameObject(objName);
            go.hideFlags = HideFlags.DontSaveInEditor;
            if (parent != null) go.transform.SetParent(parent, false);
            ownedObjects.Add(go);
            return go;
        }

        private Material CreateOwnedMaterial(Shader shader, string matName)
        {
            Shader safe = shader != null ? shader : Shader.Find("Sprites/Default");
            Material mat = new Material(safe) { name = matName, hideFlags = HideFlags.DontSaveInEditor };
            ownedMaterials.Add(mat);
            return mat;
        }

        private Material CreateOwnedUrpLit(string matName, Color color, float smoothness, Color? emission = null)
        {
            Material mat = ArtSlotResolver.CreateUrpLitMaterial(color, smoothness, emission);
            mat.name = matName;
            mat.hideFlags = HideFlags.DontSaveInEditor;
            ownedMaterials.Add(mat);
            return mat;
        }

        private Material CreateOwnedAdditiveUnlit(string matName, Color color)
        {
            Material mat = CreateTransientAdditiveUnlit(matName, color);
            ownedMaterials.Add(mat);
            return mat;
        }

        private Material CreateOwnedTransparentUnlit(string matName, Color color)
        {
            Shader sh = FindShaderSafe("Universal Render Pipeline/Unlit");
            Material mat = new Material(sh) { name = matName, hideFlags = HideFlags.DontSaveInEditor };
            SetColorSafe(mat, color);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            ownedMaterials.Add(mat);
            return mat;
        }

        private Material CreateOwnedParticleMaterial(string matName, Texture2D tex, bool additive)
        {
            Shader sh = FindShaderSafe("Universal Render Pipeline/Particles/Unlit");
            Material mat = new Material(sh) { name = matName, hideFlags = HideFlags.DontSaveInEditor };
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            if (additive) mat.EnableKeyword("_BLENDMODE_ADD");
            else mat.DisableKeyword("_BLENDMODE_ADD");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;
            ownedMaterials.Add(mat);
            return mat;
        }

        private static Material CreateTransientAdditiveUnlit(string matName, Color color)
        {
            Shader sh = FindShaderSafe("Universal Render Pipeline/Unlit");
            Material mat = new Material(sh) { name = matName, hideFlags = HideFlags.DontSaveInEditor };
            SetColorSafe(mat, color);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.One);
            mat.SetInt("_ZWrite", 0);
            mat.SetInt("_Cull", (int)CullMode.Off);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3100;
            return mat;
        }

        private static Texture2D CreateRadialGlowTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Pow(Mathf.Clamp01(1f - d), 2.1f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D CreatePetalTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                float ny = (y - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - half) / half;
                    // Soft teardrop petal silhouette
                    float widthScale = Mathf.Lerp(0.55f, 1.05f, Mathf.Clamp01((ny + 1f) * 0.5f));
                    float ex = nx / Mathf.Max(0.25f, widthScale * 0.68f);
                    float d = Mathf.Sqrt(ex * ex + ny * ny);
                    float a = Mathf.SmoothStep(1f, 0.25f, d);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return tex;
        }

        private static void AttachMeshRenderer(GameObject target, Mesh mesh, Material mat)
        {
            MeshFilter mf = target.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            MeshRenderer mr = target.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        private static Shader FindShaderSafe(string shaderName)
        {
            Shader sh = Shader.Find(shaderName);
            if (sh != null) return sh;
            sh = Shader.Find("Universal Render Pipeline/Unlit");
            return sh != null ? sh : Shader.Find("Sprites/Default");
        }

        private static void SetLitColorAndEmission(Material mat, Color baseColor, Color emissionColor)
        {
            if (mat == null) return;
            SetColorSafe(mat, baseColor);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emissionColor);
            }
        }

        private static void SetColorSafe(Material mat, Color color)
        {
            if (mat == null) return;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        }

        private static void SetColorPropertySafe(Material mat, string propName, Color color)
        {
            if (mat != null && mat.HasProperty(propName)) mat.SetColor(propName, color);
        }

        private static void SetFloatSafe(Material mat, string propName, float val)
        {
            if (mat != null && mat.HasProperty(propName)) mat.SetFloat(propName, val);
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        public bool TryGetNearestInteractablePosition(EmotionMagicSlot slot, Vector3 fromPos, out Vector3 worldPosition)
        {
            worldPosition = Vector3.zero;
            if (!initialized) return false;

            float bestSq = float.PositiveInfinity;
            bool found = false;

            switch (slot)
            {
                case EmotionMagicSlot.LuminaDraw:
                    for (int i = 0; i < crystalClusters.Count; i++)
                    {
                        float dSq = (crystalClusters[i].worldPos - fromPos).sqrMagnitude;
                        if (dSq < bestSq) { bestSq = dSq; worldPosition = crystalClusters[i].worldPos; found = true; }
                    }
                    break;
                case EmotionMagicSlot.BreathSanctuary:
                    for (int i = 0; i < breathGardens.Count; i++)
                    {
                        float dSq = (breathGardens[i].worldPos - fromPos).sqrMagnitude;
                        if (dSq < bestSq) { bestSq = dSq; worldPosition = breathGardens[i].worldPos; found = true; }
                    }
                    break;
                case EmotionMagicSlot.ZephyrBloom:
                    for (int i = 0; i < windChimes.Count; i++)
                    {
                        float dSq = (windChimes[i].worldPos - fromPos).sqrMagnitude;
                        if (dSq < bestSq) { bestSq = dSq; worldPosition = windChimes[i].worldPos; found = true; }
                    }
                    break;
                case EmotionMagicSlot.SylvaGlide:
                    for (int i = 0; i < skyWindRings.Count; i++)
                    {
                        float dSq = (skyWindRings[i].worldPos - fromPos).sqrMagnitude;
                        if (dSq < bestSq) { bestSq = dSq; worldPosition = skyWindRings[i].worldPos; found = true; }
                    }
                    break;
            }
            return found;
        }

        public void Cleanup()
        {
            if (chimeChordAudio != null)
            {
                chimeChordAudio.Stop();
            }
            ClearAllTemporaryUpdrafts();

            for (int i = 0; i < ownedObjects.Count; i++) SafeDestroy(ownedObjects[i]);
            ownedObjects.Clear();

            for (int i = 0; i < ownedMaterials.Count; i++) SafeDestroy(ownedMaterials[i]);
            ownedMaterials.Clear();

            for (int i = 0; i < ownedMeshes.Count; i++) SafeDestroy(ownedMeshes[i]);
            ownedMeshes.Clear();

            SafeDestroy(softParticleTex);
            softParticleTex = null;
            SafeDestroy(petalParticleTex);
            petalParticleTex = null;
            SafeDestroy(windRingChordClip);
            windRingChordClip = null;

            sharedCrystalMesh = null;
            sharedPetalMesh = null;
            sharedUpdraftHelixMesh = null;
            sharedRingBandMesh = null;

            worldRoot = null;
            updraftsContainer = null;
            interactables.Clear();
            crystalClusters.Clear();
            breathGardens.Clear();
            windChimes.Clear();
            skyWindRings.Clear();
            initialized = false;
        }

        private void OnDestroy() => Cleanup();
    }
}
