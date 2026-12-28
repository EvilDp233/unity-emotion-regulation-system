using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace EmoReg
{
    /// <summary>
    /// Sad_ToPositive Act II Embodied MiniGame: "回声灯序共鸣" (Echo Sequence).
    /// Places 3 Firefly Gorge echo pillars playing a gentle ascending pentatonic chime & glow pattern.
    /// Players awaken them in sequence via [E], mouse click, or [1 微光] Lumina Draw.
    /// Wrong order gently replays the sequence with ZERO penalty or progress loss.
    /// Each lit pillar shifts Firefly Gorge sky & lighting toward warm rose-gold dawn.
    /// Logs telemetry event `minigame_echo_sequence`.
    /// </summary>
    public sealed class EchoSequenceMiniGame : MonoBehaviour
    {
        private const float DemoStepDuration = 1.05f;

        private sealed class EchoPillar
        {
            public int index;
            public GameObject root;
            public Light glowLight;
            public Renderer orbRenderer;
            public LineRenderer groundHalo;
            public Material orbMat;
            public Material haloMat;
            public Vector3 worldPos;
            public bool lit;
        }

        public bool IsActive => isActive && !isCompleted;
        public bool IsCompleted => isCompleted;
        public bool IsBlockingMovement => false;
        public int LitCount => litCount;
        public int TotalPillars => pillars.Count > 0 ? pillars.Count : 3;
        public float Progress01 => TotalPillars > 0 ? Mathf.Clamp01((float)litCount / TotalPillars) : 1f;
        public string Title => "回声灯序 · 唤醒幽谷微光";
        public string Instruction => isDemonstrating
            ? "聆听三座回声灯柱的柔和音阶闪烁示范…"
            : (!string.IsNullOrEmpty(ContextPrompt)
                ? ContextPrompt
                : $"依次靠近亮起提示的回声灯柱，按 [E]、点击或 [1] 微光唤醒（{litCount}/{TotalPillars} · 零惩罚）");
        public string ContextPrompt { get; private set; } = "";
        public bool HasTarget => !isCompleted && litCount < pillars.Count;
        public Vector3 CurrentTargetWorldPos
        {
            get
            {
                if (litCount >= 0 && litCount < pillars.Count)
                {
                    return pillars[litCount].worldPos;
                }
                return regionCenterWorldPos;
            }
        }

        private RegulationContext ctx;
        private Vector3 regionCenterWorldPos;
        private Action<int, int> onPillarLit;
        private Action onCompleted;

        private GameObject miniGameRoot;
        private readonly List<EchoPillar> pillars = new List<EchoPillar>();
        private readonly List<Material> ownedMaterials = new List<Material>();
        private AudioSource chimeSource;
        private readonly AudioClip[] noteClips = new AudioClip[4]; // 0..2: C5, E5, G5; 3: soft replay hint D5

        private bool isInitialized;
        private bool isActive;
        private bool isCompleted;
        private int litCount;
        private int currentStepAttempts = 1;
        private bool isDemonstrating;
        private float demoElapsed;
        private int lastDemoNotePlayed = -1;
        private float encourageBannerTimer;
        private float animClock;

        private static readonly Color DimBlue = new Color(0.36f, 0.56f, 0.86f, 1f);
        private static readonly Color DemoCyan = new Color(0.42f, 0.96f, 1.00f, 1f);
        private static readonly Color DawnRoseGold = new Color(1.00f, 0.78f, 0.52f, 1f);

        public void Initialize(
            RegulationContext context,
            Vector3 centerWorldPos,
            Action<int, int> pillarLitCallback = null,
            Action completedCallback = null)
        {
            Cleanup();
            ctx = context;
            regionCenterWorldPos = centerWorldPos;
            onPillarLit = pillarLitCallback;
            onCompleted = completedCallback;
            isActive = false;
            isCompleted = false;
            litCount = 0;
            currentStepAttempts = 1;
            isDemonstrating = false;
            demoElapsed = 0f;
            lastDemoNotePlayed = -1;
            encourageBannerTimer = 0f;
            animClock = 0f;

            BuildAudioNotes();
            BuildPillars();
            isInitialized = true;
            SetPillarsVisible(false);
        }

        public void Activate()
        {
            if (!isInitialized) return;
            isActive = true;
            SetPillarsVisible(true);
            StartDemoPlayback();
            ContextPrompt = $"观察三座回声灯柱光韵，按顺序唤醒（{litCount}/{TotalPillars}）";
        }

        public void Tick(float deltaTime, bool interactPressed, GameObject clickedObject)
        {
            if (!isInitialized) return;
            animClock += deltaTime;
            if (encourageBannerTimer > 0f) encourageBannerTimer = Mathf.Max(0f, encourageBannerTimer - deltaTime);

            UpdateDemoPlayback(deltaTime);
            UpdatePillarVisuals();

            if (!isActive || isCompleted) return;

            // Mouse click support on any pillar
            if (clickedObject != null)
            {
                for (int i = 0; i < pillars.Count; i++)
                {
                    EchoPillar p = pillars[i];
                    if (p.root != null && (clickedObject == p.root || clickedObject.transform.IsChildOf(p.root.transform)))
                    {
                        TryInteractPillar(i);
                        return;
                    }
                }
            }

            int nearestIdx = FindNearestUnlitPillar(out float nearestDist);
            if (nearestIdx >= 0 && nearestDist < 4.4f)
            {
                if (encourageBannerTimer <= 0f)
                {
                    ContextPrompt = $"[E] 唤醒第 {nearestIdx + 1} 座回声灯柱（进度 {litCount}/{TotalPillars}）";
                }
                if (interactPressed)
                {
                    TryInteractPillar(nearestIdx);
                }
            }
            else if (litCount < pillars.Count && encourageBannerTimer <= 0f)
            {
                float d = ctx != null && ctx.playerTransform != null
                    ? Vector3.Distance(ctx.playerTransform.position, pillars[litCount].worldPos)
                    : 0f;
                ContextPrompt = $"前往第 {litCount + 1} 座回声灯柱 · 距离 {Mathf.CeilToInt(d)} m · 可用 [1] 微光牵引";
            }
        }

        public bool TryHandleLuminaCast(Vector3 fromPos, float maxRange, out Vector3 targetPos)
        {
            targetPos = Vector3.zero;
            if (!isInitialized || !isActive || isCompleted || litCount >= pillars.Count) return false;

            EchoPillar nextPillar = pillars[litCount];
            if (nextPillar == null || nextPillar.lit) return false;

            if (Vector3.Distance(fromPos, nextPillar.worldPos) <= maxRange)
            {
                targetPos = nextPillar.worldPos + Vector3.up * 2.2f;
                TryInteractPillar(litCount);
                return true;
            }
            return false;
        }

        public void ForceAdvanceStepForTest()
        {
            if (!isInitialized || isCompleted) return;
            if (!isActive) Activate();
            if (litCount < pillars.Count)
            {
                TryInteractPillar(litCount);
            }
        }

        public void ApplyShowcaseState(bool active)
        {
            if (!isInitialized) return;
            isActive = active;
            SetPillarsVisible(active);
            if (!active || pillars.Count == 0) return;

            litCount = 1;
            isDemonstrating = false;
            pillars[0].lit = true;
            for (int i = 1; i < pillars.Count; i++)
            {
                pillars[i].lit = false;
            }
            UpdatePillarVisuals();
        }

        private void StartDemoPlayback()
        {
            isDemonstrating = true;
            demoElapsed = 0f;
            lastDemoNotePlayed = -1;
        }

        private void UpdateDemoPlayback(float dt)
        {
            if (!isDemonstrating || !isActive || isCompleted) return;
            demoElapsed += dt;
            int step = Mathf.FloorToInt(demoElapsed / DemoStepDuration);
            int demoStartIndex = Mathf.Clamp(litCount, 0, pillars.Count - 1);
            int targetIdx = demoStartIndex + step;

            if (targetIdx < pillars.Count)
            {
                if (targetIdx != lastDemoNotePlayed)
                {
                    lastDemoNotePlayed = targetIdx;
                    PlayNote(targetIdx);
                }
            }
            else
            {
                isDemonstrating = false;
            }
        }

        private void TryInteractPillar(int pillarIndex)
        {
            if (pillarIndex < 0 || pillarIndex >= pillars.Count) return;
            if (pillars[pillarIndex].lit)
            {
                PlayNote(pillarIndex);
                return;
            }

            if (pillarIndex == litCount)
            {
                // Correct sequence pillar!
                pillars[pillarIndex].lit = true;
                litCount++;
                isDemonstrating = false;

                PlayNote(pillarIndex);
                ctx?.PlaySoftChime?.Invoke();
                ctx?.flowerFairy?.Celebrate();
                FoliageInteractionBridge.Instance?.TriggerMagicPulse(pillars[pillarIndex].worldPos, 12f, 1.45f, 0.85f);

                ctx?.LogInteraction?.Invoke("minigame_echo_sequence", $"echo_step_{litCount}", $"attempt={currentStepAttempts}");
                currentStepAttempts = 1;
                UpdatePillarVisuals();

                onPillarLit?.Invoke(litCount, TotalPillars);

                if (litCount >= pillars.Count)
                {
                    isCompleted = true;
                    ContextPrompt = "三座回声灯柱已共鸣唤醒 · 玫瑰金晨光正在升起";
                    onCompleted?.Invoke();
                }
            }
            else
            {
                // Zero-penalty gentle replay & warm encouragement
                currentStepAttempts++;
                PlayNote(3);
                StartDemoPlayback();
                encourageBannerTimer = 3.2f;
                ContextPrompt = $"没关系，先点亮第 {litCount + 1} 座闪着青光的灯柱吧（已有进度已保留）";
            }
        }

        private void UpdatePillarVisuals()
        {
            int demoHighlightIdx = -1;
            if (isDemonstrating && isActive && !isCompleted)
            {
                int step = Mathf.FloorToInt(demoElapsed / DemoStepDuration);
                int idx = litCount + step;
                if (idx >= 0 && idx < pillars.Count) demoHighlightIdx = idx;
            }

            for (int i = 0; i < pillars.Count; i++)
            {
                EchoPillar p = pillars[i];
                if (p == null) continue;

                bool isNextTarget = (!isCompleted && i == litCount);
                bool isDemoGlow = (i == demoHighlightIdx);

                Color col;
                float lightIntensity;
                float haloScale;

                if (p.lit)
                {
                    col = DawnRoseGold * 2.1f;
                    lightIntensity = 4.2f;
                    haloScale = 1.18f;
                }
                else if (isDemoGlow)
                {
                    col = DemoCyan * 2.4f;
                    lightIntensity = 3.6f;
                    haloScale = 1.32f;
                }
                else if (isNextTarget)
                {
                    float pulse = 0.72f + 0.28f * Mathf.Sin(animClock * 3.2f);
                    col = Color.Lerp(DimBlue, DemoCyan, pulse) * 1.65f;
                    lightIntensity = Mathf.Lerp(1.2f, 2.4f, pulse);
                    haloScale = 0.96f + 0.14f * pulse;
                }
                else
                {
                    col = DimBlue * 0.85f;
                    lightIntensity = 0.45f;
                    haloScale = 0.85f;
                }

                if (p.glowLight != null)
                {
                    p.glowLight.color = p.lit ? DawnRoseGold : DemoCyan;
                    p.glowLight.intensity = lightIntensity;
                }

                if (p.orbMat != null)
                {
                    if (p.orbMat.HasProperty("_BaseColor")) p.orbMat.SetColor("_BaseColor", col);
                    if (p.orbMat.HasProperty("_Color")) p.orbMat.SetColor("_Color", col);
                    if (p.orbMat.HasProperty("_EmissionColor"))
                    {
                        p.orbMat.EnableKeyword("_EMISSION");
                        p.orbMat.SetColor("_EmissionColor", col);
                    }
                }

                if (p.haloMat != null)
                {
                    if (p.haloMat.HasProperty("_BaseColor")) p.haloMat.SetColor("_BaseColor", col);
                    if (p.haloMat.HasProperty("_Color")) p.haloMat.SetColor("_Color", col);
                }

                if (p.groundHalo != null)
                {
                    p.groundHalo.transform.localScale = new Vector3(haloScale, 1f, haloScale);
                }
            }
        }

        private void BuildPillars()
        {
            miniGameRoot = new GameObject("MiniGame_EchoSequence");
            if (ctx != null && ctx.stageRoot != null)
            {
                miniGameRoot.transform.SetParent(ctx.stageRoot, true);
            }
            miniGameRoot.transform.position = Vector3.zero;
            miniGameRoot.transform.rotation = Quaternion.identity;

            pillars.Clear();
            Vector3[] worldPositions;

            if (ctx != null && ctx.IsOpenWorld)
            {
                // Aligned cleanly along Firefly Gorge east canyon trail (x = 302, 312, 322)
                worldPositions = new[]
                {
                    SnapToGround(new Vector3(302f, 0f, 206.5f)),
                    SnapToGround(new Vector3(312f, 0f, 202.0f)),
                    SnapToGround(new Vector3(322f, 0f, 205.0f))
                };
            }
            else
            {
                worldPositions = new[]
                {
                    regionCenterWorldPos + new Vector3(-3.8f, 0f, -5.0f),
                    regionCenterWorldPos + new Vector3(3.8f, 0f, 0.0f),
                    regionCenterWorldPos + new Vector3(-2.4f, 0f, 5.2f)
                };
            }

            for (int i = 0; i < worldPositions.Length; i++)
            {
                pillars.Add(CreatePillar(i, worldPositions[i]));
            }
        }

        private Vector3 SnapToGround(Vector3 xzPos)
        {
            float y = ctx != null ? ctx.SampleGroundHeight(xzPos, false) : regionCenterWorldPos.y;
            return new Vector3(xzPos.x, y, xzPos.z);
        }

        private EchoPillar CreatePillar(int index, Vector3 worldPos)
        {
            GameObject root = ArtSlotResolver.InstantiateSlot(
                ctx != null ? ctx.artCatalog : null,
                ArtSlotIds.PropEchoPillar,
                miniGameRoot.transform,
                Vector3.zero,
                Quaternion.identity,
                parent => BuildFallbackEchoPillar(parent, index),
                out _);
            root.name = $"QuestEchoPillar_{index + 1}";
            root.transform.position = worldPos;

            if (root.GetComponentInChildren<Collider>() == null)
            {
                var sc = root.AddComponent<SphereCollider>();
                sc.radius = 1.6f;
                sc.center = new Vector3(0f, 1.3f, 0f);
                sc.isTrigger = true;
            }

            Light glowLight = root.GetComponentInChildren<Light>();
            if (glowLight == null)
            {
                var lgo = new GameObject("EchoPillarLight");
                lgo.transform.SetParent(root.transform, false);
                lgo.transform.localPosition = new Vector3(0f, 2.35f, 0f);
                glowLight = lgo.AddComponent<Light>();
                glowLight.type = LightType.Point;
                glowLight.range = 14f;
                glowLight.intensity = 0.5f;
            }

            // Luminous echo crystal floating atop pillar
            Material orbMat = ArtSlotResolver.CreateUrpLitMaterial(DimBlue, 0.28f, DimBlue);
            ownedMaterials.Add(orbMat);
            var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            orb.name = "EchoCrystalCrown";
            orb.transform.SetParent(root.transform, false);
            orb.transform.localPosition = new Vector3(0f, 2.45f, 0f);
            orb.transform.localScale = Vector3.one * 0.58f;
            SafeDestroy(orb.GetComponent<Collider>());
            Renderer orbRend = orb.GetComponent<Renderer>();
            orbRend.sharedMaterial = orbMat;
            orbRend.shadowCastingMode = ShadowCastingMode.Off;

            Material haloMat = CreateAdditiveUnlit("M_EchoHalo_" + index, DemoCyan);
            var haloGo = new GameObject("EchoGroundHalo");
            haloGo.transform.SetParent(root.transform, false);
            haloGo.transform.localPosition = new Vector3(0f, 0.14f, 0f);
            var lr = haloGo.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = 36;
            lr.widthMultiplier = 0.065f;
            lr.sharedMaterial = haloMat;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            for (int k = 0; k < 36; k++)
            {
                float a = k * Mathf.PI * 2f / 36f;
                lr.SetPosition(k, new Vector3(Mathf.Cos(a) * 1.35f, 0f, Mathf.Sin(a) * 1.35f));
            }

            return new EchoPillar
            {
                index = index,
                root = root,
                glowLight = glowLight,
                orbRenderer = orbRend,
                groundHalo = lr,
                orbMat = orbMat,
                haloMat = haloMat,
                worldPos = worldPos,
                lit = false
            };
        }

        private GameObject BuildFallbackEchoPillar(Transform parent, int index)
        {
            var root = new GameObject("EchoPillarFallback_" + (index + 1));
            root.transform.SetParent(parent, false);
            Material stoneMat = ArtSlotResolver.CreateUrpLitMaterial(new Color(0.24f, 0.28f, 0.36f), 0.14f);
            ownedMaterials.Add(stoneMat);

            var basePlinth = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            basePlinth.transform.SetParent(root.transform, false);
            basePlinth.transform.localPosition = new Vector3(0f, 0.18f, 0f);
            basePlinth.transform.localScale = new Vector3(1.1f, 0.18f, 1.1f);
            basePlinth.GetComponent<Renderer>().sharedMaterial = stoneMat;

            var shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            shaft.transform.SetParent(root.transform, false);
            shaft.transform.localPosition = new Vector3(0f, 1.15f, 0f);
            shaft.transform.localScale = new Vector3(0.50f, 1.0f, 0.50f);
            shaft.GetComponent<Renderer>().sharedMaterial = stoneMat;
            return root;
        }

        private void SetPillarsVisible(bool visible)
        {
            for (int i = 0; i < pillars.Count; i++)
            {
                if (pillars[i].root != null) pillars[i].root.SetActive(visible);
            }
        }

        private int FindNearestUnlitPillar(out float bestDist)
        {
            int best = -1;
            bestDist = float.MaxValue;
            Vector3 pPos = ctx != null && ctx.playerTransform != null ? ctx.playerTransform.position : regionCenterWorldPos;
            for (int i = 0; i < pillars.Count; i++)
            {
                if (pillars[i].lit) continue;
                float d = Vector3.Distance(pPos, pillars[i].worldPos);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = i;
                }
            }
            return best;
        }

        private void BuildAudioNotes()
        {
            if (!Application.isPlaying) return;
            if (chimeSource == null)
            {
                chimeSource = gameObject.AddComponent<AudioSource>();
                chimeSource.spatialBlend = 0f;
                chimeSource.volume = 0.22f;
            }

            float[] freqs = { 523.25f, 659.25f, 783.99f, 587.33f }; // C5, E5, G5, soft D5
            for (int i = 0; i < freqs.Length; i++)
            {
                noteClips[i] = CreateHarmonicChimeClip("EchoChime_" + i, freqs[i]);
            }
        }

        private void PlayNote(int idx)
        {
            if (!Application.isPlaying || chimeSource == null) return;
            if (idx >= 0 && idx < noteClips.Length && noteClips[idx] != null)
            {
                chimeSource.PlayOneShot(noteClips[idx]);
            }
        }

        private static AudioClip CreateHarmonicChimeClip(string clipName, float freqHz)
        {
            const int sampleRate = 22050;
            const int samples = 13230; // ~0.6s
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sampleRate;
                float env = Mathf.Min(1f, t * 75f) * Mathf.Exp(-t * 5.8f);
                float tone = Mathf.Sin(2f * Mathf.PI * freqHz * t) * 0.65f
                           + Mathf.Sin(2f * Mathf.PI * freqHz * 2f * t) * 0.22f
                           + Mathf.Sin(2f * Mathf.PI * freqHz * 3f * t) * 0.08f;
                data[i] = tone * env * 0.30f;
            }
            AudioClip clip = AudioClip.Create(clipName, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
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
            if (chimeSource != null)
            {
                chimeSource.Stop();
                SafeDestroy(chimeSource);
                chimeSource = null;
            }
            for (int i = 0; i < noteClips.Length; i++)
            {
                SafeDestroy(noteClips[i]);
                noteClips[i] = null;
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
            pillars.Clear();
            isInitialized = false;
            isActive = false;
        }

        private void OnDestroy() => Cleanup();
    }
}
