using System;
using UnityEngine;

namespace EmoReg
{
    [Serializable]
    public struct OpenWorldMoodState
    {
        [Header("Directional Sun")]
        public Color sunColor;
        public float sunIntensity;
        public Vector3 sunEuler;
        public float shadowStrength;

        [Header("Trilight Ambient")]
        public Color skyAmbient;
        public Color equatorAmbient;
        public Color groundAmbient;

        [Header("Fog")]
        public Color fogColor;
        public float fogDensity;

        [Header("Stylized Water Palette")]
        public Color waterShallow;
        public Color waterDeep;
        public Color waterSkyReflect;
        public Color waterCaustic;
        public float waterSunSparkle;

        [Header("Post Processing")]
        public float postExposure;
        public float contrast;
        public float saturation;
        public float temperature;
        public float tint;
        public float bloomThreshold;
        public float bloomIntensity;
        public float vignetteIntensity;

        [Header("Atmospheric Effect Weights [0..1]")]
        public float petalsWeight;
        public float windWeight;
        public float duskMotesWeight;
        public float rainWeight;
        public float mistWeight;
        public float firefliesWeight;
        public float godRayAlpha;
        public float lanternIntensityMultiplier;

        public static OpenWorldMoodState Lerp(in OpenWorldMoodState a, in OpenWorldMoodState b, float t)
        {
            t = Mathf.Clamp01(t);
            return new OpenWorldMoodState
            {
                sunColor = Color.Lerp(a.sunColor, b.sunColor, t),
                sunIntensity = Mathf.Lerp(a.sunIntensity, b.sunIntensity, t),
                sunEuler = new Vector3(
                    Mathf.LerpAngle(a.sunEuler.x, b.sunEuler.x, t),
                    Mathf.LerpAngle(a.sunEuler.y, b.sunEuler.y, t),
                    Mathf.LerpAngle(a.sunEuler.z, b.sunEuler.z, t)),
                shadowStrength = Mathf.Lerp(a.shadowStrength, b.shadowStrength, t),

                skyAmbient = Color.Lerp(a.skyAmbient, b.skyAmbient, t),
                equatorAmbient = Color.Lerp(a.equatorAmbient, b.equatorAmbient, t),
                groundAmbient = Color.Lerp(a.groundAmbient, b.groundAmbient, t),

                fogColor = Color.Lerp(a.fogColor, b.fogColor, t),
                fogDensity = Mathf.Lerp(a.fogDensity, b.fogDensity, t),

                waterShallow = Color.Lerp(a.waterShallow, b.waterShallow, t),
                waterDeep = Color.Lerp(a.waterDeep, b.waterDeep, t),
                waterSkyReflect = Color.Lerp(a.waterSkyReflect, b.waterSkyReflect, t),
                waterCaustic = Color.Lerp(a.waterCaustic, b.waterCaustic, t),
                waterSunSparkle = Mathf.Lerp(a.waterSunSparkle, b.waterSunSparkle, t),

                postExposure = Mathf.Lerp(a.postExposure, b.postExposure, t),
                contrast = Mathf.Lerp(a.contrast, b.contrast, t),
                saturation = Mathf.Lerp(a.saturation, b.saturation, t),
                temperature = Mathf.Lerp(a.temperature, b.temperature, t),
                tint = Mathf.Lerp(a.tint, b.tint, t),
                bloomThreshold = Mathf.Lerp(a.bloomThreshold, b.bloomThreshold, t),
                bloomIntensity = Mathf.Lerp(a.bloomIntensity, b.bloomIntensity, t),
                vignetteIntensity = Mathf.Lerp(a.vignetteIntensity, b.vignetteIntensity, t),

                petalsWeight = Mathf.Lerp(a.petalsWeight, b.petalsWeight, t),
                windWeight = Mathf.Lerp(a.windWeight, b.windWeight, t),
                duskMotesWeight = Mathf.Lerp(a.duskMotesWeight, b.duskMotesWeight, t),
                rainWeight = Mathf.Lerp(a.rainWeight, b.rainWeight, t),
                mistWeight = Mathf.Lerp(a.mistWeight, b.mistWeight, t),
                firefliesWeight = Mathf.Lerp(a.firefliesWeight, b.firefliesWeight, t),
                godRayAlpha = Mathf.Lerp(a.godRayAlpha, b.godRayAlpha, t),
                lanternIntensityMultiplier = Mathf.Lerp(a.lanternIntensityMultiplier, b.lanternIntensityMultiplier, t),
            };
        }
    }

    [Serializable]
    public sealed class OpenWorldBiomeZone
    {
        public string zoneName = "CentralMeadow";
        public RegulationPathId pathId = RegulationPathId.Control_FreeRoam;
        public AmbientAudioMood audioMood = AmbientAudioMood.DawnMeadow;
        public Vector2 centerXZ = new Vector2(200f, 200f);
        public float influenceRadius = 72f;
        public Material startSkybox;
        public Material endSkybox;
        public OpenWorldMoodState startState;
        public OpenWorldMoodState endState;
    }

    [CreateAssetMenu(fileName = "OpenWorldBiomeSet", menuName = "EmoReg/Open World Biome Set")]
    public sealed class OpenWorldBiomeProfile : ScriptableObject
    {
        public OpenWorldBiomeZone[] zones = Array.Empty<OpenWorldBiomeZone>();

        public OpenWorldBiomeZone FindByPath(RegulationPathId pathId)
        {
            if (zones == null) return null;
            for (int i = 0; i < zones.Length; i++)
            {
                if (zones[i] != null && zones[i].pathId == pathId) return zones[i];
            }
            return zones.Length > 0 ? zones[0] : null;
        }
    }
}
