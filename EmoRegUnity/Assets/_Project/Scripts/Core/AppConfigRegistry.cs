using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace EmoReg
{
    [CreateAssetMenu(fileName = "AppConfigRegistry", menuName = "EmoReg/App Config Registry")]
    public sealed class AppConfigRegistry : ScriptableObject
    {
        public TMP_FontAsset chineseFont;
        public PanasScaleConfig panasConfig;
        public ArtCatalog artCatalog;
        public AudioClip scenicMusic;
        public RegulationRouteConfig[] routes;

        [Header("Open World Integration")]
        public bool preferOpenWorldScene = true;
        public string openWorldSceneName = "05_OpenWorld_SylvaRealm";

        public RegulationRouteConfig GetRoute(RegulationPathId pathId)
        {
            if (routes != null)
            {
                for (int i = 0; i < routes.Length; i++)
                {
                    if (routes[i] != null && routes[i].pathId == pathId)
                    {
                        return routes[i];
                    }
                }
            }

            return routes != null && routes.Length > 0 ? routes[0] : null;
        }

        public List<RegulationRouteConfig> GetRoutesForEmotion(EmotionCategory emotion)
        {
            var result = new List<RegulationRouteConfig>(2);
            if (routes == null) return result;
            for (int i = 0; i < routes.Length; i++)
            {
                var r = routes[i];
                if (r == null || r.pathId == RegulationPathId.Control_FreeRoam) continue;
                if (r.primaryEmotion == emotion) result.Add(r);
            }
            return result;
        }

        public RegulationRouteConfig GetControlRouteForEmotion(EmotionCategory emotion)
        {
            RegulationRouteConfig baseControl = GetRoute(RegulationPathId.Control_FreeRoam);
            if (baseControl != null)
            {
                return baseControl;
            }

            return emotion == EmotionCategory.Happy
                ? GetRoute(RegulationPathId.Happy_Maintain)
                : GetRoute(RegulationPathId.Sad_ToCalm);
        }
    }
}
