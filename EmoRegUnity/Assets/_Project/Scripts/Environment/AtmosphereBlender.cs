using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace EmoReg
{
    /// <summary>
    /// Smoothly blends lighting, fog, sky tint, atmospheric particles, and procedural ambient sound
    /// according to emotion regulation progress [0..1].
    /// </summary>
    public sealed class AtmosphereBlender : MonoBehaviour
    {
        private AtmosphereProfile profile;
        private Light directionalSun;
        private Camera targetCamera;
        private ParticleSystem activeParticles;
        private AudioSource ambientSource;
        private AudioClip generatedAmbientClip;
        private readonly List<Material> ownedMaterials = new List<Material>();
        private Texture2D softDotTexture;
        private float currentProgress;
        private float targetProgress;
        private bool initialized;

        public float CurrentProgress => currentProgress;

        public void Initialize(AtmosphereProfile atmosphereProfile, Camera viewCamera, Light sunLight)
        {
            CleanupOwned();
            profile = atmosphereProfile;
            targetCamera = viewCamera != null ? viewCamera : Camera.main;
            directionalSun = sunLight != null ? sunLight : FindDirectionalLight();
            currentProgress = 0f;
            targetProgress = 0f;
            initialized = profile != null;
            if (!initialized) return;

            SetupParticles();
            SetupAmbientAudio();
            ApplyImmediate(0f);
        }

        public void SetTargetProgress(float normalizedProgress)
        {
            targetProgress = Mathf.Clamp01(normalizedProgress);
        }

        public void ApplyImmediate(float normalizedProgress)
        {
            currentProgress = Mathf.Clamp01(normalizedProgress);
            targetProgress = currentProgress;
            ApplyVisuals(currentProgress);
        }

        private void Update()
        {
            if (!initialized) return;
            if (!Mathf.Approximately(currentProgress, targetProgress))
            {
                currentProgress = Mathf.MoveTowards(currentProgress, targetProgress, Time.deltaTime * 0.45f);
                ApplyVisuals(currentProgress);
            }
        }

        private void ApplyVisuals(float t)
        {
            if (profile == null) return;

            if (directionalSun != null)
            {
                directionalSun.color = Color.Lerp(profile.startSunColor, profile.endSunColor, t);
                directionalSun.intensity = Mathf.Lerp(profile.startSunIntensity, profile.endSunIntensity, t);
                directionalSun.transform.rotation = Quaternion.Euler(Vector3.Lerp(profile.startSunEuler, profile.endSunEuler, t));
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Color.Lerp(profile.startSkyAmbient, profile.endSkyAmbient, t);
            RenderSettings.ambientEquatorColor = Color.Lerp(profile.startEquatorAmbient, profile.endEquatorAmbient, t);
            RenderSettings.ambientGroundColor = Color.Lerp(profile.startGroundAmbient, profile.endGroundAmbient, t);

            RenderSettings.fog = profile.enableFog;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Color.Lerp(profile.startFogColor, profile.endFogColor, t);
            RenderSettings.fogDensity = Mathf.Lerp(profile.startFogDensity, profile.endFogDensity, t);

            if (targetCamera != null)
            {
                targetCamera.clearFlags = CameraClearFlags.SolidColor;
                targetCamera.backgroundColor = Color.Lerp(profile.startBackgroundColor, profile.endBackgroundColor, t);
            }

            if (activeParticles != null)
            {
                var emission = activeParticles.emission;
                if (profile.enableRain)
                {
                    emission.rateOverTime = Mathf.Lerp(140f, 12f, t);
                }
                else if (profile.enableFireflies)
                {
                    emission.rateOverTime = Mathf.Lerp(6f, 26f, t);
                }
                else if (profile.enablePetals)
                {
                    emission.rateOverTime = Mathf.Lerp(8f, 18f, t);
                }
            }

            if (ambientSource != null)
            {
                if (profile.audioMood == AmbientAudioMood.RainForest)
                {
                    ambientSource.volume = Mathf.Lerp(0.18f, 0.06f, t);
                }
                else
                {
                    ambientSource.volume = Mathf.Lerp(0.11f, 0.15f, t);
                }
            }
        }

        private void SetupParticles()
        {
            if (profile == null || (!profile.enablePetals && !profile.enableRain && !profile.enableFireflies))
            {
                return;
            }

            var go = new GameObject("AtmosphereParticles");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, profile.enableRain ? 12f : 4f, 8f);
            activeParticles = go.AddComponent<ParticleSystem>();

            var main = activeParticles.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = profile.particleColor;

            var shape = activeParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;

            var velocity = activeParticles.velocityOverLifetime;
            velocity.enabled = true;

            if (profile.enableRain)
            {
                main.startLifetime = 1.6f;
                main.startSpeed = 0f;
                main.startSize = 0.06f;
                main.maxParticles = 320;
                shape.scale = new Vector3(42f, 2f, 42f);
                velocity.y = -11f;
                velocity.x = -0.5f;
            }
            else if (profile.enableFireflies)
            {
                main.startLifetime = 7.5f;
                main.startSpeed = 0.15f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.12f);
                main.maxParticles = 120;
                shape.scale = new Vector3(32f, 4.5f, 36f);
                var noise = activeParticles.noise;
                noise.enabled = true;
                noise.strength = 0.35f;
                noise.frequency = 0.25f;
            }
            else
            {
                main.startLifetime = 10f;
                main.startSpeed = 0.2f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.15f);
                main.maxParticles = 120;
                shape.scale = new Vector3(36f, 8f, 36f);
                velocity.x = 0.35f;
                velocity.y = -0.45f;
                velocity.z = 0.15f;
            }

            Shader particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (particleShader == null) particleShader = Shader.Find("Sprites/Default");
            var mat = new Material(particleShader);
            ownedMaterials.Add(mat);

            softDotTexture = BuildSoftDotTexture();
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", softDotTexture);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            mat.renderQueue = 3000;
            activeParticles.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
        }

        private void SetupAmbientAudio()
        {
            if (profile == null) return;
            ambientSource = gameObject.AddComponent<AudioSource>();
            ambientSource.loop = true;
            ambientSource.spatialBlend = 0f;
            ambientSource.volume = 0.12f;
            generatedAmbientClip = SynthesizeAmbientLoop(profile.audioMood);
            ambientSource.clip = generatedAmbientClip;
            ambientSource.Play();
        }

        private static AudioClip SynthesizeAmbientLoop(AmbientAudioMood mood)
        {
            const int sampleRate = 22050;
            const int seconds = 4;
            int total = sampleRate * seconds;
            float[] data = new float[total];
            var rng = new System.Random((int)mood * 97 + 13);
            float lp = 0f;

            for (int i = 0; i < total; i++)
            {
                float t = (float)i / sampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float cutoff = mood == AmbientAudioMood.RainForest ? 0.18f : 0.045f;
                lp = Mathf.Lerp(lp, white, cutoff);

                float pad = mood switch
                {
                    AmbientAudioMood.DawnMeadow =>
                        0.09f * Mathf.Sin(2f * Mathf.PI * 261.63f * t) +
                        0.06f * Mathf.Sin(2f * Mathf.PI * 329.63f * t) +
                        0.05f * Mathf.Sin(2f * Mathf.PI * 392.00f * t),
                    AmbientAudioMood.DuskLake =>
                        0.10f * Mathf.Sin(2f * Mathf.PI * 196.00f * t) +
                        0.07f * Mathf.Sin(2f * Mathf.PI * 246.94f * t) +
                        0.05f * Mathf.Sin(2f * Mathf.PI * 293.66f * t),
                    AmbientAudioMood.RainForest =>
                        0.05f * Mathf.Sin(2f * Mathf.PI * 174.61f * t) + lp * 0.22f,
                    _ =>
                        0.08f * Mathf.Sin(2f * Mathf.PI * 220.00f * t) +
                        0.06f * Mathf.Sin(2f * Mathf.PI * 277.18f * t) +
                        0.04f * Mathf.Sin(2f * Mathf.PI * 329.63f * t)
                };

                float loopFade = Mathf.Clamp01(Mathf.Min(i / 600f, (total - 1 - i) / 600f));
                data[i] = (pad + lp * 0.08f) * loopFade;
            }

            AudioClip clip = AudioClip.Create("Ambient_" + mood, total, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static Texture2D BuildSoftDotTexture()
        {
            var tex = new Texture2D(32, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 32; y++)
            {
                for (int x = 0; x < 32; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(15.5f, 15.5f)) / 15.5f;
                    float a = Mathf.Pow(Mathf.Clamp01(1f - d), 2f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Light FindDirectionalLight()
        {
            foreach (Light light in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (light.type == LightType.Directional) return light;
            }
            return null;
        }

        private void CleanupOwned()
        {
            if (activeParticles != null) { Destroy(activeParticles.gameObject); activeParticles = null; }
            if (ambientSource != null) { Destroy(ambientSource); ambientSource = null; }
            if (generatedAmbientClip != null) { Destroy(generatedAmbientClip); generatedAmbientClip = null; }
            if (softDotTexture != null) { Destroy(softDotTexture); softDotTexture = null; }
            foreach (Material m in ownedMaterials) if (m != null) Destroy(m);
            ownedMaterials.Clear();
        }

        private void OnDestroy()
        {
            CleanupOwned();
        }
    }
}
