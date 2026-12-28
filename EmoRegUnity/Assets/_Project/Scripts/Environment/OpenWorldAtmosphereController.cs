using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace EmoReg
{
    /// <summary>
    /// S2 Runtime Open-World Atmosphere & Particle Controller for 05_OpenWorld_SylvaRealm.
    /// Supports:
    ///   1. Free-roam spatial biome blending (smoothly interpolates lighting, fog, water, PostFX, particles & sound
    ///      as the player explores Central Meadow, Dawn Valley, Dusk Lake, Rain Forest, and Firefly Gorge).
    ///   2. Guided regulation mode override (locks to the assigned RegulationPathId and smoothly evolves from
    ///      progress=0 initial emotion mood to progress=1 target regulated mood).
    /// </summary>
    public sealed class OpenWorldAtmosphereController : MonoBehaviour
    {
        [Header("Data & Scene References")]
        public OpenWorldBiomeProfile biomeProfile;
        public Transform followTarget;
        public Light directionalSun;
        public Material lakeWaterMaterial;
        public Volume globalPostFxVolume;
        public Material godRayMaterial;

        [Header("Atmospheric Particle Systems")]
        public ParticleSystem dawnPetalsSystem;
        public ParticleSystem meadowWindSystem;
        public ParticleSystem duskMotesSystem;
        public ParticleSystem rainForestRainSystem;
        public ParticleSystem rainForestMistSystem;
        public ParticleSystem fireflySwarmSystem;

        [Header("Base Max Emission Rates")]
        public float petalsMaxRate = 28f;
        public float windMaxRate = 10f;
        public float duskMotesMaxRate = 22f;
        public float rainMaxRate = 260f;
        public float mistMaxRate = 18f;
        public float firefliesMaxRate = 38f;

        [Header("Transition & Runtime Mode")]
        public float blendSmoothSpeed = 1.6f;
        public bool regulationOverrideActive;
        public RegulationPathId overridePathId = RegulationPathId.Control_FreeRoam;
        [Range(0f, 1f)] public float regulationProgress;
        public bool enableProceduralAudio = true;

        private OpenWorldMoodState currentState;
        private bool hasState;
        private Material activeSkybox;
        private FoliageInteractionBridge cachedFoliageBridge;
        private readonly List<(Light light, float baseIntensity)> cachedLanternLights = new List<(Light, float)>();
        private readonly Dictionary<AmbientAudioMood, AudioSource> audioSources = new Dictionary<AmbientAudioMood, AudioSource>();
        private readonly List<AudioClip> ownedClips = new List<AudioClip>();

        public RegulationPathId ActiveDominantPath { get; private set; } = RegulationPathId.Control_FreeRoam;

        private void Start()
        {
            CacheSceneReferences();
            if (enableProceduralAudio && Application.isPlaying)
                SetupProceduralAudioLayers();
            EvaluateAndApply(immediate: true);
        }

        private void Update()
        {
            EvaluateAndApply(immediate: false);
            UpdateAudioCrossfade();
        }

        public void SetRegulationOverride(RegulationPathId pathId, float progress01)
        {
            regulationOverrideActive = true;
            overridePathId = pathId;
            regulationProgress = Mathf.Clamp01(progress01);
        }

        public void SetRegulationProgress(float progress01)
        {
            regulationProgress = Mathf.Clamp01(progress01);
        }

        public void ClearRegulationOverride()
        {
            regulationOverrideActive = false;
        }

        /// <summary>
        /// Immediately applies a specific biome + regulation progress state (used in Editor preview,
        /// stage teleport transitions, and deterministic screenshot verification).
        /// </summary>
        public void ApplyPreviewImmediate(RegulationPathId pathId, float progress01, float prewarmSeconds = 0f)
        {
            CacheSceneReferences();
            regulationOverrideActive = true;
            overridePathId = pathId;
            regulationProgress = Mathf.Clamp01(progress01);
            EvaluateAndApply(immediate: true);

            if (prewarmSeconds > 0f)
                PrewarmAllParticles(prewarmSeconds);
        }

        private void CacheSceneReferences()
        {
            if (directionalSun == null)
            {
                foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                {
                    if (l.type == LightType.Directional) { directionalSun = l; break; }
                }
            }
            if (globalPostFxVolume == null)
            {
                foreach (var v in FindObjectsByType<Volume>(FindObjectsSortMode.None))
                {
                    if (v.isGlobal) { globalPostFxVolume = v; break; }
                }
            }
            if (cachedFoliageBridge == null)
            {
                cachedFoliageBridge = FoliageInteractionBridge.Instance != null
                    ? FoliageInteractionBridge.Instance
                    : FindFirstObjectByType<FoliageInteractionBridge>();
            }
            if (cachedLanternLights.Count == 0)
            {
                foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                {
                    if (l.type == LightType.Point)
                        cachedLanternLights.Add((l, l.intensity));
                }
            }
        }

        private void EvaluateAndApply(bool immediate)
        {
            if (biomeProfile == null || biomeProfile.zones == null || biomeProfile.zones.Length == 0)
                return;

            OpenWorldMoodState targetState;
            Material desiredSky;

            if (regulationOverrideActive)
            {
                OpenWorldBiomeZone z = biomeProfile.FindByPath(overridePathId);
                targetState = OpenWorldMoodState.Lerp(z.startState, z.endState, regulationProgress);
                desiredSky = (regulationProgress >= 0.55f && z.endSkybox != null) ? z.endSkybox : z.startSkybox;
                ActiveDominantPath = z.pathId;
            }
            else
            {
                Vector3 pos = ResolveSamplePosition();
                Vector2 xz = new Vector2(pos.x, pos.z);
                float totalW = 0f;
                float bestW = -1f;
                OpenWorldBiomeZone dominant = biomeProfile.zones[0];
                var weights = new float[biomeProfile.zones.Length];

                for (int i = 0; i < biomeProfile.zones.Length; i++)
                {
                    var z = biomeProfile.zones[i];
                    if (z == null) continue;
                    float dist = Vector2.Distance(xz, z.centerXZ);
                    float r = Mathf.Max(15f, z.influenceRadius);
                    float w = Mathf.Exp(-0.5f * (dist / r) * (dist / r));
                    // Central meadow acts as gentle base floor when far from outer zones
                    if (z.pathId == RegulationPathId.Control_FreeRoam) w += 0.08f;
                    weights[i] = w;
                    totalW += w;
                    if (w > bestW) { bestW = w; dominant = z; }
                }

                targetState = BlendZones(weights, totalW);
                desiredSky = dominant.startSkybox;
                ActiveDominantPath = dominant.pathId;
            }

            if (immediate || !hasState)
            {
                currentState = targetState;
                hasState = true;
            }
            else
            {
                float k = 1f - Mathf.Exp(-blendSmoothSpeed * Time.deltaTime);
                currentState = OpenWorldMoodState.Lerp(currentState, targetState, k);
            }

            ApplyMoodState(currentState, desiredSky);
        }

        private Vector3 ResolveSamplePosition()
        {
            if (followTarget != null) return followTarget.position;
            if (Camera.main != null) return Camera.main.transform.position;
            return new Vector3(200f, 18f, 200f);
        }

        private OpenWorldMoodState BlendZones(float[] weights, float totalW)
        {
            var acc = new OpenWorldMoodState();
            if (totalW <= 1e-5f) return biomeProfile.zones[0].startState;

            Vector3 sunDirAcc = Vector3.zero;
            for (int i = 0; i < biomeProfile.zones.Length; i++)
            {
                float w = weights[i] / totalW;
                if (w <= 0.0001f) continue;
                OpenWorldMoodState s = biomeProfile.zones[i].startState;

                acc.sunColor += s.sunColor * w;
                acc.sunIntensity += s.sunIntensity * w;
                sunDirAcc += (Quaternion.Euler(s.sunEuler) * Vector3.forward) * w;
                acc.shadowStrength += s.shadowStrength * w;

                acc.skyAmbient += s.skyAmbient * w;
                acc.equatorAmbient += s.equatorAmbient * w;
                acc.groundAmbient += s.groundAmbient * w;

                acc.fogColor += s.fogColor * w;
                acc.fogDensity += s.fogDensity * w;

                acc.waterShallow += s.waterShallow * w;
                acc.waterDeep += s.waterDeep * w;
                acc.waterSkyReflect += s.waterSkyReflect * w;
                acc.waterCaustic += s.waterCaustic * w;
                acc.waterSunSparkle += s.waterSunSparkle * w;

                acc.postExposure += s.postExposure * w;
                acc.contrast += s.contrast * w;
                acc.saturation += s.saturation * w;
                acc.temperature += s.temperature * w;
                acc.tint += s.tint * w;
                acc.bloomThreshold += s.bloomThreshold * w;
                acc.bloomIntensity += s.bloomIntensity * w;
                acc.vignetteIntensity += s.vignetteIntensity * w;

                acc.petalsWeight += s.petalsWeight * w;
                acc.windWeight += s.windWeight * w;
                acc.duskMotesWeight += s.duskMotesWeight * w;
                acc.rainWeight += s.rainWeight * w;
                acc.mistWeight += s.mistWeight * w;
                acc.firefliesWeight += s.firefliesWeight * w;
                acc.godRayAlpha += s.godRayAlpha * w;
                acc.lanternIntensityMultiplier += s.lanternIntensityMultiplier * w;
            }
            if (sunDirAcc.sqrMagnitude > 1e-5f)
                acc.sunEuler = Quaternion.LookRotation(sunDirAcc.normalized).eulerAngles;
            return acc;
        }

        private void ApplyMoodState(in OpenWorldMoodState s, Material desiredSky)
        {
            if (directionalSun != null)
            {
                directionalSun.color = s.sunColor;
                directionalSun.intensity = s.sunIntensity;
                directionalSun.shadowStrength = s.shadowStrength;
                directionalSun.transform.rotation = Quaternion.Euler(s.sunEuler);
            }

            if (desiredSky != null && desiredSky != activeSkybox)
            {
                activeSkybox = desiredSky;
                RenderSettings.skybox = desiredSky;
                DynamicGI.UpdateEnvironment();
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = s.skyAmbient;
            RenderSettings.ambientEquatorColor = s.equatorAmbient;
            RenderSettings.ambientGroundColor = s.groundAmbient;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = s.fogColor;
            RenderSettings.fogDensity = s.fogDensity;

            FoliageInteractionBridge foliageBridge = FoliageInteractionBridge.Instance != null
                ? FoliageInteractionBridge.Instance
                : cachedFoliageBridge;
            if (foliageBridge != null)
            {
                cachedFoliageBridge = foliageBridge;
                float hazeStrength = s.firefliesWeight > 0.5f
                    ? 0.36f
                    : (s.rainWeight > 0.3f ? 0.50f : 0.60f);
                foliageBridge.SetAerialHaze(s.fogColor, hazeStrength, 65f, 335f);
            }

            if (lakeWaterMaterial != null)
            {
                lakeWaterMaterial.SetColor("_ShallowColor", s.waterShallow);
                lakeWaterMaterial.SetColor("_DeepColor", s.waterDeep);
                lakeWaterMaterial.SetColor("_SkyReflectColor", s.waterSkyReflect);
                lakeWaterMaterial.SetColor("_CausticColor", s.waterCaustic);
                lakeWaterMaterial.SetFloat("_SunSparkle", s.waterSunSparkle);
            }

            if (godRayMaterial != null)
            {
                godRayMaterial.SetFloat("_AlphaScale", s.godRayAlpha);
            }

            if (globalPostFxVolume != null && globalPostFxVolume.sharedProfile != null)
            {
                VolumeProfile prof = globalPostFxVolume.sharedProfile;
                if (prof.TryGet<ColorAdjustments>(out var ca))
                {
                    ca.postExposure.Override(s.postExposure);
                    ca.contrast.Override(s.contrast);
                    ca.saturation.Override(s.saturation);
                }
                if (prof.TryGet<WhiteBalance>(out var wb))
                {
                    wb.temperature.Override(s.temperature);
                    wb.tint.Override(s.tint);
                }
                if (prof.TryGet<Bloom>(out var bl))
                {
                    bl.threshold.Override(s.bloomThreshold);
                    bl.intensity.Override(s.bloomIntensity);
                }
                if (prof.TryGet<Vignette>(out var vig))
                {
                    vig.intensity.Override(s.vignetteIntensity);
                }
            }

            SetEmission(dawnPetalsSystem, petalsMaxRate * s.petalsWeight);
            SetEmission(meadowWindSystem, windMaxRate * s.windWeight);
            SetEmission(duskMotesSystem, duskMotesMaxRate * s.duskMotesWeight);
            SetEmission(rainForestRainSystem, rainMaxRate * s.rainWeight);
            SetEmission(rainForestMistSystem, mistMaxRate * s.mistWeight);
            SetEmission(fireflySwarmSystem, firefliesMaxRate * s.firefliesWeight);

            for (int i = 0; i < cachedLanternLights.Count; i++)
            {
                var (light, baseIntensity) = cachedLanternLights[i];
                if (light != null) light.intensity = baseIntensity * Mathf.Max(0.2f, s.lanternIntensityMultiplier);
            }
        }

        private static void SetEmission(ParticleSystem ps, float rate)
        {
            if (ps == null) return;
            var em = ps.emission;
            em.enabled = rate > 0.05f;
            em.rateOverTime = Mathf.Max(0f, rate);
        }

        private void PrewarmAllParticles(float seconds)
        {
            ParticleSystem[] list =
            {
                dawnPetalsSystem, meadowWindSystem, duskMotesSystem,
                rainForestRainSystem, rainForestMistSystem, fireflySwarmSystem
            };
            foreach (var ps in list)
            {
                if (ps == null) continue;
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                if (ps.emission.enabled && ps.emission.rateOverTime.constant > 0.05f)
                {
                    ps.Simulate(seconds, true, true, true);
                }
            }
        }

        // ---------------------------------------------------------------- Procedural Ambient Soundscape Crossfade

        private void SetupProceduralAudioLayers()
        {
            foreach (AmbientAudioMood mood in System.Enum.GetValues(typeof(AmbientAudioMood)))
            {
                var go = new GameObject("AmbientLayer_" + mood);
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                src.loop = true;
                src.spatialBlend = 0f;
                src.volume = 0f;
                AudioClip clip = SynthesizeAmbientLoop(mood);
                ownedClips.Add(clip);
                src.clip = clip;
                src.Play();
                audioSources[mood] = src;
            }
        }

        private void UpdateAudioCrossfade()
        {
            if (!Application.isPlaying || audioSources.Count == 0 || biomeProfile == null) return;
            OpenWorldBiomeZone active = biomeProfile.FindByPath(ActiveDominantPath);
            AmbientAudioMood targetMood = active != null ? active.audioMood : AmbientAudioMood.DawnMeadow;

            foreach (var kv in audioSources)
            {
                float targetVol = kv.Key == targetMood ? 0.14f : 0f;
                if (kv.Key == AmbientAudioMood.RainForest && kv.Key == targetMood)
                    targetVol = Mathf.Lerp(0.06f, 0.19f, currentState.rainWeight);
                kv.Value.volume = Mathf.MoveTowards(kv.Value.volume, targetVol, Time.deltaTime * 0.18f);
            }
        }

        private static AudioClip SynthesizeAmbientLoop(AmbientAudioMood mood)
        {
            const int sampleRate = 22050;
            const int seconds = 4;
            int total = sampleRate * seconds;
            float[] data = new float[total];
            var rng = new System.Random((int)mood * 131 + 29);
            float lp = 0f;

            for (int i = 0; i < total; i++)
            {
                float t = (float)i / sampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float cutoff = mood == AmbientAudioMood.RainForest ? 0.16f : 0.04f;
                lp = Mathf.Lerp(lp, white, cutoff);

                float pad = mood switch
                {
                    AmbientAudioMood.DawnMeadow =>
                        0.08f * Mathf.Sin(2f * Mathf.PI * 261.63f * t) +
                        0.055f * Mathf.Sin(2f * Mathf.PI * 329.63f * t) +
                        0.045f * Mathf.Sin(2f * Mathf.PI * 392.00f * t),
                    AmbientAudioMood.DuskLake =>
                        0.09f * Mathf.Sin(2f * Mathf.PI * 196.00f * t) +
                        0.06f * Mathf.Sin(2f * Mathf.PI * 246.94f * t) +
                        0.045f * Mathf.Sin(2f * Mathf.PI * 293.66f * t),
                    AmbientAudioMood.RainForest =>
                        0.045f * Mathf.Sin(2f * Mathf.PI * 174.61f * t) + lp * 0.22f,
                    _ =>
                        0.075f * Mathf.Sin(2f * Mathf.PI * 220.00f * t) +
                        0.055f * Mathf.Sin(2f * Mathf.PI * 277.18f * t) +
                        0.04f * Mathf.Sin(2f * Mathf.PI * 329.63f * t)
                };

                float loopFade = Mathf.Clamp01(Mathf.Min(i / 650f, (total - 1 - i) / 650f));
                data[i] = (pad + lp * 0.075f) * loopFade;
            }

            AudioClip clip = AudioClip.Create("OW_Ambient_" + mood, total, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void OnDestroy()
        {
            for (int i = 0; i < ownedClips.Count; i++)
                if (ownedClips[i] != null) Destroy(ownedClips[i]);
            ownedClips.Clear();
        }
    }
}
