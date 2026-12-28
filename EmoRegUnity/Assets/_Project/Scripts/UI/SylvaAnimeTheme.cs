using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EmoReg
{
    /// <summary>
    /// Genshin x Zelda x Botanical Gold-Filigree 2D Anime UI Theme & Sprite Loader.
    /// Loads assets from Resources/EmoReg/AnimeSylva/{Portraits,Frames,Icons} with
    /// resilient Texture2D->Sprite conversion, tuned 9-slice borders, and clean
    /// procedural fallbacks so UI never breaks even before asset reimport.
    /// </summary>
    public static class SylvaAnimeTheme
    {
        private const string ResourceRoot = "EmoReg/AnimeSylva/";

        // -------------------------------------------------------------------
        // Core AnimeSylva Color Palette (exact specification contract)
        // -------------------------------------------------------------------
        public static readonly Color DeepGlass = new Color(18f / 255f, 36f / 255f, 33f / 255f, 0.82f);       // #122421 a=0.82
        public static readonly Color Parchment = new Color(246f / 255f, 244f / 255f, 232f / 255f, 0.97f);    // #F6F4E8 a=0.97
        public static readonly Color ParchmentInset = new Color(237f / 255f, 234f / 255f, 220f / 255f, 1f);  // #EDEADC
        public static readonly Color CelestialGold = new Color(227f / 255f, 196f / 255f, 125f / 255f, 1f);   // #E3C47D
        public static readonly Color DewCyan = new Color(90f / 255f, 230f / 255f, 238f / 255f, 1f);          // #5AE6EE
        public static readonly Color MeadowEmerald = new Color(42f / 255f, 122f / 255f, 99f / 255f, 1f);     // #2A7A63
        public static readonly Color Ink = new Color(27f / 255f, 54f / 255f, 53f / 255f, 1f);                // #1B3635
        public static readonly Color MutedInk = new Color(81f / 255f, 102f / 255f, 92f / 255f, 1f);          // #51665C
        public static readonly Color SoftRoseBg = new Color(240f / 255f, 201f / 255f, 196f / 255f, 1f);      // #F0C9C4
        public static readonly Color SoftRoseText = new Color(168f / 255f, 59f / 255f, 53f / 255f, 1f);      // #A83B35

        // Complementary subtle UI accents
        public static readonly Color IvoryText = new Color(250f / 255f, 247f / 255f, 236f / 255f, 1f);
        public static readonly Color SoftGlassText = new Color(214f / 255f, 228f / 255f, 220f / 255f, 1f);
        public static readonly Color Veil = new Color(12f / 255f, 24f / 255f, 22f / 255f, 0.56f);

        private static readonly Dictionary<string, Sprite> SpriteCache = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        private static Sprite _buttonFillSprite;
        private static Sprite _buttonGoldBorderSprite;

        // -------------------------------------------------------------------
        // Public Sprite Accessors
        // -------------------------------------------------------------------

        /// <summary>
        /// Loads 2D anime flower fairy portrait from Resources/EmoReg/AnimeSylva/Portraits/Fairy_{mood}.
        /// Safely converts Texture2D->Sprite if Unity imported as Texture2D, with procedural fallback.
        /// </summary>
        public static Sprite GetFairyPortrait(FairyMood mood)
        {
            string key = $"Portraits/Fairy_{mood}";
            if (TryGetCached(key, out Sprite cached)) return cached;

            Sprite loaded = LoadSpriteOrTexture(ResourceRoot + key, 100f, Vector4.zero);
            if (loaded == null)
            {
                loaded = CreateProceduralFairyFallback(mood);
            }

            SpriteCache[key] = loaded;
            return loaded;
        }

        /// <summary>
        /// Loads a decorative AnimeSylva frame from Resources/EmoReg/AnimeSylva/Frames/{frameName}
        /// with tuned 9-slice borders and HiDPI PPU so corners remain crisp at any panel size.
        /// </summary>
        public static Sprite GetFrame(string frameName)
        {
            if (string.IsNullOrWhiteSpace(frameName))
            {
                frameName = "Frame_ParchmentCard";
            }

            string cleanName = StripExtension(frameName.Trim());
            string cacheKey = $"Frames/{cleanName}";
            if (TryGetCached(cacheKey, out Sprite cached)) return cached;

            GetFrameSliceMetrics(cleanName, out Vector4 desiredBorder, out float desiredPpu);

            Sprite loaded = LoadSpriteOrTexture(ResourceRoot + "Frames/" + cleanName, desiredPpu, desiredBorder);
            if (loaded == null && !cleanName.StartsWith("Frame_", StringComparison.OrdinalIgnoreCase))
            {
                string prefixed = "Frame_" + cleanName;
                GetFrameSliceMetrics(prefixed, out desiredBorder, out desiredPpu);
                loaded = LoadSpriteOrTexture(ResourceRoot + "Frames/" + prefixed, desiredPpu, desiredBorder);
            }

            if (loaded == null)
            {
                bool isParchment = cleanName.IndexOf("Parchment", StringComparison.OrdinalIgnoreCase) >= 0;
                loaded = CreateProceduralFrameFallback(isParchment);
            }

            SpriteCache[cacheKey] = loaded;
            return loaded;
        }

        /// <summary>
        /// Loads a crisp transparent 2D icon from Resources/EmoReg/AnimeSylva/Icons/{iconName}.
        /// </summary>
        public static Sprite GetIcon(string iconName)
        {
            if (string.IsNullOrWhiteSpace(iconName))
            {
                iconName = "Icon_WaypointDiamond";
            }

            string cleanName = StripExtension(iconName.Trim());
            string cacheKey = $"Icons/{cleanName}";
            if (TryGetCached(cacheKey, out Sprite cached)) return cached;

            Sprite loaded = LoadSpriteOrTexture(ResourceRoot + "Icons/" + cleanName, 100f, Vector4.zero);
            if (loaded == null && !cleanName.StartsWith("Icon_", StringComparison.OrdinalIgnoreCase))
            {
                loaded = LoadSpriteOrTexture(ResourceRoot + "Icons/Icon_" + cleanName, 100f, Vector4.zero);
            }

            if (loaded == null)
            {
                loaded = CreateProceduralIconFallback(cleanName);
            }

            SpriteCache[cacheKey] = loaded;
            return loaded;
        }

        /// <summary>
        /// Loads the botanical biome emblem seal for the given regulation path.
        /// </summary>
        public static Sprite GetPathSeal(RegulationPathId pathId)
        {
            switch (pathId)
            {
                case RegulationPathId.Happy_Maintain:
                    return GetIcon("Icon_SealDawn");
                case RegulationPathId.Happy_CalmDown:
                    return GetIcon("Icon_SealDusk");
                case RegulationPathId.Sad_ToCalm:
                    return GetIcon("Icon_SealRain");
                case RegulationPathId.Sad_ToPositive:
                    return GetIcon("Icon_SealFirefly");
                default:
                    return GetIcon("Icon_WaypointDiamond");
            }
        }

        /// <summary>
        /// Returns a subtle theme accent color harmonizing with each biome path.
        /// </summary>
        public static Color GetPathAccentColor(RegulationPathId pathId)
        {
            switch (pathId)
            {
                case RegulationPathId.Happy_Maintain:
                    return new Color(0.95f, 0.77f, 0.45f, 1f); // Dawn gold
                case RegulationPathId.Happy_CalmDown:
                    return new Color(0.49f, 0.72f, 0.91f, 1f); // Dusk twilight blue
                case RegulationPathId.Sad_ToCalm:
                    return new Color(0.45f, 0.84f, 0.78f, 1f); // Misty forest jade
                case RegulationPathId.Sad_ToPositive:
                    return new Color(0.96f, 0.74f, 0.55f, 1f); // Firefly rose-gold
                default:
                    return CelestialGold;
            }
        }

        // -------------------------------------------------------------------
        // Ornate UI Factory Builders
        // -------------------------------------------------------------------

        /// <summary>
        /// Creates a 9-sliced ornate Parchment or Deep Emerald Glass panel.
        /// When tintOverride is null, uses Color.white so the baked artwork colors stay pristine.
        /// </summary>
        public static RectTransform CreateOrnatePanel(
            Transform parent,
            string name,
            bool parchment,
            Color? tintOverride = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();

            Sprite frame = GetFrame(parchment ? "Frame_ParchmentCard" : "Frame_EmeraldGlass");
            img.sprite = frame;
            img.type = (frame != null && frame.border != Vector4.zero) ? Image.Type.Sliced : Image.Type.Simple;
            img.color = tintOverride ?? Color.white;
            img.raycastTarget = false;

            return go.GetComponent<RectTransform>();
        }

        /// <summary>
        /// Creates a sleek chamfered Genshin x Botanical anime button with true-color fill,
        /// optional Celestial Gold filigree border overlay, hover/press states, and centered TMP label.
        /// </summary>
        public static Button CreateAnimeButton(
            Transform parent,
            TMP_FontAsset font,
            string name,
            string caption,
            Color bgColor,
            Color textColor,
            float fontSize,
            Action onClick,
            bool goldBorder = true)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);

            var rt = go.GetComponent<RectTransform>();
            var img = go.GetComponent<Image>();
            Sprite fillSprite = GetButtonFillSprite();
            img.sprite = fillSprite;
            img.type = (fillSprite != null && fillSprite.border != Vector4.zero) ? Image.Type.Sliced : Image.Type.Simple;
            img.color = bgColor;
            img.raycastTarget = true;

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;

            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.09f, 1.07f, 1.01f, 1f);
            cb.pressedColor = new Color(0.84f, 0.88f, 0.86f, 1f);
            cb.selectedColor = new Color(1.04f, 1.03f, 0.98f, 1f);
            cb.disabledColor = new Color(0.66f, 0.68f, 0.66f, 0.65f);
            cb.fadeDuration = 0.08f;
            btn.colors = cb;

            if (goldBorder)
            {
                var rimGo = new GameObject("GoldRim", typeof(RectTransform), typeof(Image));
                rimGo.transform.SetParent(rt, false);
                var rimRt = rimGo.GetComponent<RectTransform>();
                SylvaTheme.Stretch(rimRt, 0f);
                var rimImg = rimGo.GetComponent<Image>();
                Sprite rimSprite = GetButtonGoldBorderSprite();
                rimImg.sprite = rimSprite;
                rimImg.type = (rimSprite != null && rimSprite.border != Vector4.zero) ? Image.Type.Sliced : Image.Type.Simple;
                rimImg.color = Color.white;
                rimImg.raycastTarget = false;
            }

            TextMeshProUGUI label = SylvaTheme.Label(rt, font, caption, fontSize, textColor, TextAlignmentOptions.Center);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(12f, 5f);
            label.rectTransform.offsetMax = new Vector2(-12f, -5f);

            if (onClick != null)
            {
                btn.onClick.AddListener(() => onClick());
            }

            return btn;
        }

        // -------------------------------------------------------------------
        // Internal Sprite Loading & 9-Slice Metrics
        // -------------------------------------------------------------------

        private static bool TryGetCached(string key, out Sprite sprite)
        {
            if (SpriteCache.TryGetValue(key, out sprite) && sprite != null)
            {
                return true;
            }
            sprite = null;
            return false;
        }

        private static string StripExtension(string name)
        {
            if (name.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            {
                return name.Substring(0, name.Length - 4);
            }
            return name;
        }

        private static void GetFrameSliceMetrics(string cleanName, out Vector4 border, out float ppu)
        {
            if (cleanName.IndexOf("ParchmentCard", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                // 512x512 -> 72px corner filigree rendered at ~45px screen corners
                border = new Vector4(72f, 72f, 72f, 72f);
                ppu = 160f;
            }
            else if (cleanName.IndexOf("EmeraldGlass", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                // 256x256 -> 40px chamfer corners rendered at ~22px screen corners
                border = new Vector4(40f, 40f, 40f, 40f);
                ppu = 180f;
            }
            else if (cleanName.IndexOf("InteractPill", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                // 512x112 -> 64px H / 24px V rendered at 32px H / 12px V (2x HiDPI)
                border = new Vector4(64f, 24f, 64f, 24f);
                ppu = 200f;
            }
            else if (cleanName.IndexOf("DialogueBox", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                // 1024x256 -> 72px H / 56px V rendered at 45px H / 35px V
                border = new Vector4(72f, 56f, 72f, 56f);
                ppu = 160f;
            }
            else
            {
                // Frame_ChapterBanner (centered lotus), Frame_BreathArc (concentric circle) -> Simple
                border = Vector4.zero;
                ppu = 100f;
            }
        }

        private static Sprite LoadSpriteOrTexture(string resourcePath, float desiredPpu, Vector4 desiredBorder)
        {
            Sprite sp = Resources.Load<Sprite>(resourcePath);
            if (sp != null)
            {
                // If imported as Sprite already carrying borders, honor it; otherwise wrap with tuned borders/PPU
                if (desiredBorder == Vector4.zero || sp.border != Vector4.zero)
                {
                    return sp;
                }

                Texture2D spTex = sp.texture;
                if (spTex != null)
                {
                    Vector4 safeBorder = ClampBorder(desiredBorder, Mathf.RoundToInt(sp.rect.width), Mathf.RoundToInt(sp.rect.height));
                    Sprite sliced = Sprite.Create(
                        spTex,
                        sp.rect,
                        new Vector2(0.5f, 0.5f),
                        desiredPpu,
                        0,
                        SpriteMeshType.FullRect,
                        safeBorder);
                    sliced.name = sp.name + "_Sliced";
                    sliced.hideFlags = HideFlags.HideAndDontSave;
                    return sliced;
                }

                return sp;
            }

            // Unity default TextureImporter imports new PNGs as Texture2D -> wrap cleanly as Sprite!
            Texture2D tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null)
            {
                return null;
            }

            Vector4 clampedBorder = ClampBorder(desiredBorder, tex.width, tex.height);
            Sprite created = Sprite.Create(
                tex,
                new Rect(0f, 0f, tex.width, tex.height),
                new Vector2(0.5f, 0.5f),
                desiredPpu,
                0,
                SpriteMeshType.FullRect,
                clampedBorder);
            created.name = tex.name + "_RuntimeSprite";
            created.hideFlags = HideFlags.HideAndDontSave;
            return created;
        }

        private static Vector4 ClampBorder(Vector4 border, int width, int height)
        {
            if (border == Vector4.zero || width < 8 || height < 8)
            {
                return Vector4.zero;
            }

            float maxX = Mathf.Max(0f, width * 0.45f);
            float maxY = Mathf.Max(0f, height * 0.45f);
            return new Vector4(
                Mathf.Min(border.x, maxX),
                Mathf.Min(border.y, maxY),
                Mathf.Min(border.z, maxX),
                Mathf.Min(border.w, maxY));
        }

        // -------------------------------------------------------------------
        // Procedural Crisp Chamfered Button Sprites (True-Color Fill + Gold Rim)
        // -------------------------------------------------------------------

        private static Sprite GetButtonFillSprite()
        {
            if (_buttonFillSprite != null) return _buttonFillSprite;

            const int size = 96;
            const float half = size * 0.5f;
            const float hw = 44f;
            const float chamfer = 12f;

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "AnimeButtonFill_Proc",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float py = (y + 0.5f) - half;
                float vertShade = Mathf.Lerp(0.93f, 1.05f, (y + 0.5f) / size);
                for (int x = 0; x < size; x++)
                {
                    float px = (x + 0.5f) - half;
                    float d = SdChamferBox(px, py, hw, hw, chamfer);
                    float a = Mathf.Clamp01(0.5f - d / 1.35f);
                    float v = Mathf.Clamp01(vertShade);
                    byte c = (byte)Mathf.RoundToInt(v * 255f);
                    pixels[y * size + x] = new Color32(c, c, c, (byte)Mathf.RoundToInt(a * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);

            _buttonFillSprite = Sprite.Create(
                tex,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                180f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(24f, 24f, 24f, 24f));
            _buttonFillSprite.name = "AnimeButtonFill_Sprite";
            _buttonFillSprite.hideFlags = HideFlags.HideAndDontSave;
            return _buttonFillSprite;
        }

        private static Sprite GetButtonGoldBorderSprite()
        {
            if (_buttonGoldBorderSprite != null) return _buttonGoldBorderSprite;

            const int size = 96;
            const float half = size * 0.5f;
            const float hw = 44f;
            const float chamfer = 12f;

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "AnimeButtonGoldRim_Proc",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };

            var pixels = new Color32[size * size];
            Color goldHi = new Color(1.0f, 0.945f, 0.78f, 1f);
            Color goldLo = new Color(0.73f, 0.58f, 0.30f, 1f);

            for (int y = 0; y < size; y++)
            {
                float py = (y + 0.5f) - half;
                for (int x = 0; x < size; x++)
                {
                    float px = (x + 0.5f) - half;
                    float dOuter = SdChamferBox(px, py, hw, hw, chamfer);
                    float dInner = SdChamferBox(px, py, hw - 5.5f, hw - 5.5f, chamfer - 2f);

                    float outerLine = Mathf.Clamp01(0.5f - (Mathf.Abs(dOuter) - 1.55f) / 1.2f);
                    float innerLine = Mathf.Clamp01(0.5f - (Mathf.Abs(dInner) - 0.65f) / 1.1f) * 0.42f;

                    // Subtle tiny diamond jewel on the 4 chamfered corners
                    float mx = Mathf.Abs(px) - (hw - 8.5f);
                    float my = Mathf.Abs(py) - (hw - 8.5f);
                    float cornerDia = Mathf.Clamp01(0.5f - ((Mathf.Abs(mx) + Mathf.Abs(my)) - 4.2f) / 1.2f) * 0.92f;

                    float a = Mathf.Clamp01(Mathf.Max(outerLine, Mathf.Max(innerLine, cornerDia)));
                    float grad = Mathf.Clamp01(0.5f + (px - py) / (size * 1.4f));
                    Color col = Color.Lerp(goldLo, goldHi, grad * 0.65f + 0.25f);
                    col = Color.Lerp(CelestialGold, col, 0.6f);

                    pixels[y * size + x] = new Color32(
                        (byte)Mathf.RoundToInt(col.r * 255f),
                        (byte)Mathf.RoundToInt(col.g * 255f),
                        (byte)Mathf.RoundToInt(col.b * 255f),
                        (byte)Mathf.RoundToInt(a * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);

            _buttonGoldBorderSprite = Sprite.Create(
                tex,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                180f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(24f, 24f, 24f, 24f));
            _buttonGoldBorderSprite.name = "AnimeButtonGoldRim_Sprite";
            _buttonGoldBorderSprite.hideFlags = HideFlags.HideAndDontSave;
            return _buttonGoldBorderSprite;
        }

        // -------------------------------------------------------------------
        // Safe Procedural Fallbacks (if Resources PNGs are temporarily missing)
        // -------------------------------------------------------------------

        private static Sprite CreateProceduralFrameFallback(bool parchment)
        {
            const int size = 96;
            const float half = size * 0.5f;
            const float hw = 44f;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = parchment ? "Fallback_Parchment" : "Fallback_EmeraldGlass",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };

            Color fill = parchment ? Parchment : DeepGlass;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float py = (y + 0.5f) - half;
                for (int x = 0; x < size; x++)
                {
                    float px = (x + 0.5f) - half;
                    float d = SdChamferBox(px, py, hw, hw, 10f);
                    float bodyA = Mathf.Clamp01(0.5f - d / 1.3f) * fill.a;
                    float rimA = Mathf.Clamp01(0.5f - (Mathf.Abs(d) - 1.5f) / 1.2f);
                    Color c = Color.Lerp(new Color(fill.r, fill.g, fill.b, bodyA), CelestialGold, rimA);
                    c.a = Mathf.Max(bodyA, rimA);
                    pixels[y * size + x] = (Color32)c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);

            var sp = Sprite.Create(
                tex,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                160f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(24f, 24f, 24f, 24f));
            sp.hideFlags = HideFlags.HideAndDontSave;
            return sp;
        }

        private static Sprite CreateProceduralIconFallback(string iconName)
        {
            const int size = 64;
            const float half = size * 0.5f;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Fallback_" + iconName,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };

            bool isPending = iconName.IndexOf("Pending", StringComparison.OrdinalIgnoreCase) >= 0;
            bool isActive = iconName.IndexOf("Active", StringComparison.OrdinalIgnoreCase) >= 0;
            bool isTick = iconName.IndexOf("Tick", StringComparison.OrdinalIgnoreCase) >= 0;
            var pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                float py = (y + 0.5f) - half;
                for (int x = 0; x < size; x++)
                {
                    float px = (x + 0.5f) - half;
                    Color c = Color.clear;
                    if (isTick)
                    {
                        float d = Mathf.Max(Mathf.Abs(px) - 2.5f, Mathf.Abs(py) - 22f);
                        float a = Mathf.Clamp01(0.5f - d / 1.2f);
                        c = new Color(CelestialGold.r, CelestialGold.g, CelestialGold.b, a);
                    }
                    else if (isPending)
                    {
                        float r = Mathf.Sqrt(px * px + py * py);
                        float a = Mathf.Clamp01(0.5f - (Mathf.Abs(r - 20f) - 2f) / 1.2f) * 0.8f;
                        c = new Color(CelestialGold.r, CelestialGold.g, CelestialGold.b, a);
                    }
                    else
                    {
                        float d = (Mathf.Abs(px) + Mathf.Abs(py)) - 22f;
                        float a = Mathf.Clamp01(0.5f - d / 1.5f);
                        Color tint = isActive ? DewCyan : CelestialGold;
                        c = new Color(tint.r, tint.g, tint.b, a);
                    }
                    pixels[y * size + x] = (Color32)c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);

            var sp = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
            sp.hideFlags = HideFlags.HideAndDontSave;
            return sp;
        }

        private static Sprite CreateProceduralFairyFallback(FairyMood mood)
        {
            const int size = 128;
            const float half = size * 0.5f;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = $"Fallback_Fairy_{mood}",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };

            Color aura = mood switch
            {
                FairyMood.Calm => DewCyan,
                FairyMood.Empathy => new Color(0.75f, 0.78f, 0.96f, 1f),
                FairyMood.Celebrate => CelestialGold,
                _ => new Color(0.95f, 0.78f, 0.86f, 1f)
            };

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float py = (y + 0.5f) - half;
                for (int x = 0; x < size; x++)
                {
                    float px = (x + 0.5f) - half;
                    float r = Mathf.Sqrt(px * px + py * py);
                    float discA = Mathf.Clamp01(0.5f - (r - 52f) / 1.8f);
                    float rimA = Mathf.Clamp01(0.5f - (Mathf.Abs(r - 52f) - 2.2f) / 1.4f);
                    float glow = Mathf.Exp(-(r * r) / (38f * 38f)) * 0.55f;
                    Color baseCol = Color.Lerp(DeepGlass, aura, glow);
                    baseCol.a = discA * 0.92f;
                    Color finalCol = Color.Lerp(baseCol, CelestialGold, rimA);
                    finalCol.a = Mathf.Max(baseCol.a, rimA);
                    pixels[y * size + x] = (Color32)finalCol;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);

            var sp = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
            sp.hideFlags = HideFlags.HideAndDontSave;
            return sp;
        }

        private static float SdChamferBox(float px, float py, float hw, float hh, float c)
        {
            float ax = Mathf.Abs(px);
            float ay = Mathf.Abs(py);
            float dx = ax - hw;
            float dy = ay - hh;
            float dDiag = (ax - (hw - c) + ay - (hh - c) - c) * 0.70710678f;
            return Mathf.Max(Mathf.Max(dx, dy), dDiag);
        }
    }
}
