using UnityEngine;

namespace EmoReg
{
    [CreateAssetMenu(fileName = "AtmosphereProfile", menuName = "EmoReg/Atmosphere Profile")]
    public sealed class AtmosphereProfile : ScriptableObject
    {
        public string profileName = "DawnValley";
        public AmbientAudioMood audioMood = AmbientAudioMood.DawnMeadow;

        [Header("Directional Sun")]
        public Color startSunColor = new Color(1.0f, 0.94f, 0.80f);
        public Color endSunColor = new Color(1.0f, 0.96f, 0.86f);
        public float startSunIntensity = 1.4f;
        public float endSunIntensity = 1.75f;
        public Vector3 startSunEuler = new Vector3(38f, 135f, 0f);
        public Vector3 endSunEuler = new Vector3(48f, 150f, 0f);

        [Header("Trilight Ambient")]
        public Color startSkyAmbient = new Color(0.75f, 0.86f, 0.95f);
        public Color endSkyAmbient = new Color(0.84f, 0.92f, 0.98f);
        public Color startEquatorAmbient = new Color(0.78f, 0.84f, 0.74f);
        public Color endEquatorAmbient = new Color(0.86f, 0.90f, 0.78f);
        public Color startGroundAmbient = new Color(0.36f, 0.44f, 0.34f);
        public Color endGroundAmbient = new Color(0.42f, 0.50f, 0.38f);

        [Header("Sky & Fog")]
        public Color startBackgroundColor = new Color(0.66f, 0.83f, 0.90f);
        public Color endBackgroundColor = new Color(0.74f, 0.89f, 0.94f);
        public bool enableFog = true;
        public Color startFogColor = new Color(0.74f, 0.84f, 0.86f);
        public Color endFogColor = new Color(0.78f, 0.88f, 0.90f);
        public float startFogDensity = 0.008f;
        public float endFogDensity = 0.004f;

        [Header("Ground & Accent Palette")]
        public Color groundColor = new Color(0.30f, 0.48f, 0.31f);
        public Color pathColor = new Color(0.68f, 0.63f, 0.52f);
        public Color foliagePrimaryColor = new Color(0.24f, 0.52f, 0.34f);
        public Color foliageSecondaryColor = new Color(0.38f, 0.62f, 0.36f);
        public Color accentGlowColor = new Color(0.96f, 0.80f, 0.36f);
        public bool includeWaterPlane;
        public Color waterShallowColor = new Color(0.18f, 0.46f, 0.58f);
        public Color waterDeepColor = new Color(0.06f, 0.16f, 0.32f);

        [Header("Atmospheric Particles")]
        public bool enablePetals;
        public bool enableRain;
        public bool enableFireflies;
        public Color particleColor = new Color(1.0f, 0.88f, 0.74f, 0.8f);
    }
}
