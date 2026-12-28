using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace EmoReg
{
    /// <summary>
    /// Minimalist bottom-right forest-glass radial wheel UI inspired by Small Magic, styled in SylvaTheme.
    /// Displays central selected orb + 4 healing resonance slots (1 微光, 2 呼吸, 3 清风, 4 风翼)
    /// + compact subtle key hint (1-4 / 点击施放) using crisp SimHei SDF Chinese font.
    /// Supports both ScreenSpaceOverlay (PlayMode) and ScreenSpaceCamera (EditMode capture verification).
    /// Zero combat icons, zero cluttered counters, zero cooldown anxiety.
    /// </summary>
    public sealed class EmotionResonanceWheelUI : MonoBehaviour
    {
        private static readonly Color GlassFill = new Color(0.065f, 0.125f, 0.115f, 0.80f);
        private static readonly Color GlassActiveFill = new Color(0.085f, 0.220f, 0.225f, 0.90f);
        private static readonly Color PillFill = new Color(0.055f, 0.105f, 0.098f, 0.78f);
        private static readonly Color CyanBorder = new Color(0.30f, 0.97f, 1.00f, 0.96f);
        private static readonly Color CyanGlow = new Color(0.13f, 0.83f, 0.93f, 0.58f);
        private static readonly Color GoldRing = new Color(0.89f, 0.77f, 0.49f, 0.86f);
        private static readonly Color IdleRing = new Color(0.76f, 0.84f, 0.78f, 0.38f);
        private static readonly Color TrackRingColor = new Color(0.89f, 0.77f, 0.49f, 0.30f);

        private sealed class SlotVisual
        {
            public RectTransform root;
            public Image glowImage;
            public Image bgImage;
            public Image borderImage;
            public Image iconImage;
            public TextMeshProUGUI labelText;
            public Button button;
        }

        public Canvas WheelCanvas => canvas;

        private Canvas canvas;
        private GameObject canvasRootObj;
        private RectTransform wheelContainer;
        private TMP_FontAsset font;
        private EmotionMagicController magicController;

        private Image centerAuraImage;
        private Image centerBgImage;
        private Image centerFrameImage;
        private Image centerIconImage;
        private TextMeshProUGUI topTitleLabel;
        private TextMeshProUGUI bottomHintLabel;
        private readonly SlotVisual[] slots = new SlotVisual[EmotionMagicController.SlotCount];

        private Sprite circleFillSprite;
        private Sprite thinRingSprite;
        private Sprite ornateRingSprite;
        private Sprite softGlowSprite;
        private Sprite roundedPillSprite;
        private readonly Sprite[] iconSprites = new Sprite[EmotionMagicController.SlotCount];

        private readonly List<Texture2D> ownedTextures = new List<Texture2D>();
        private readonly List<Sprite> ownedSprites = new List<Sprite>();

        private bool isBuilt;
        private bool showcaseOverrideActive;
        private int showcaseSlotIndex;
        private bool showcaseDomeActive;
        private int currentDisplayedSlot = -1;

        public void Initialize(TMP_FontAsset chineseFont, EmotionMagicController controller)
        {
            if (isBuilt)
            {
                UnbindController();
                BindController(controller);
                if (chineseFont != null && chineseFont != font)
                {
                    font = chineseFont;
                    ApplyFontToAllLabels();
                }
                RefreshVisuals(0f);
                return;
            }

            font = chineseFont;
            if (font == null)
            {
                var reg = Resources.Load<AppConfigRegistry>("EmoReg/AppConfigRegistry");
                if (reg != null) font = reg.chineseFont;
            }

            BuildProceduralSprites();
            BuildCanvasAndWheel();
            BindController(controller);
            isBuilt = true;
            RefreshVisuals(0f);
            Canvas.ForceUpdateCanvases();
        }

        public void SetVisible(bool visible)
        {
            if (wheelContainer != null && wheelContainer.gameObject.activeSelf != visible)
            {
                wheelContainer.gameObject.SetActive(visible);
            }
        }

        /// <summary>
        /// Deterministic highlight helper for M2 verification screenshots (works in EditMode or PlayMode
        /// under both ScreenSpaceOverlay and ScreenSpaceCamera).
        /// </summary>
        public void SetShowcaseHighlight(int activeSlotIndex, bool domeActive)
        {
            if (!isBuilt)
            {
                Initialize(font, magicController);
            }

            showcaseOverrideActive = true;
            showcaseSlotIndex = Mathf.Clamp(activeSlotIndex, 0, EmotionMagicController.SlotCount - 1);
            showcaseDomeActive = domeActive;
            SetVisible(true);
            RefreshVisuals(0f);
            Canvas.ForceUpdateCanvases();
        }

        /// <summary>
        /// Switches wheel canvas to ScreenSpaceCamera so offline Camera.Render() capture includes crisp UI.
        /// </summary>
        public void AttachToCameraForCapture(Camera targetCamera, float planeDistance = 1.0f)
        {
            if (canvas == null || targetCamera == null) return;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = targetCamera;
            canvas.planeDistance = Mathf.Max(targetCamera.nearClipPlane + 0.15f, planeDistance);
            canvas.sortingOrder = 25;
            Canvas.ForceUpdateCanvases();
        }

        public void DetachFromCameraToOverlay()
        {
            if (canvas == null) return;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.worldCamera = null;
            canvas.sortingOrder = 25;
            Canvas.ForceUpdateCanvases();
        }

        private void BindController(EmotionMagicController controller)
        {
            magicController = controller;
            if (magicController != null)
            {
                magicController.OnSlotSelected += HandleControllerChanged;
                magicController.OnAbilityCast += HandleControllerChanged;
            }
        }

        private void UnbindController()
        {
            if (magicController != null)
            {
                magicController.OnSlotSelected -= HandleControllerChanged;
                magicController.OnAbilityCast -= HandleControllerChanged;
                magicController = null;
            }
        }

        private void HandleControllerChanged(int _)
        {
            showcaseOverrideActive = false;
            RefreshVisuals(0f);
        }

        private void Update()
        {
            if (!isBuilt || wheelContainer == null || !wheelContainer.gameObject.activeSelf) return;
            RefreshVisuals(Time.unscaledDeltaTime);
        }

        private void BuildCanvasAndWheel()
        {
            canvasRootObj = new GameObject(
                "EmotionResonanceWheelCanvas",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            canvasRootObj.transform.SetParent(transform, false);

            canvas = canvasRootObj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 25;

            var scaler = canvasRootObj.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            EnsureEventSystem();

            // Positioned cleanly in bottom-right above DemoFinishBtn (y=28..80) and right of HudBottom (x<=1440)
            var containerGo = new GameObject("WheelContainer", typeof(RectTransform));
            containerGo.transform.SetParent(canvasRootObj.transform, false);
            wheelContainer = containerGo.GetComponent<RectTransform>();
            wheelContainer.anchorMin = new Vector2(1f, 0f);
            wheelContainer.anchorMax = new Vector2(1f, 0f);
            wheelContainer.pivot = new Vector2(1f, 0f);
            wheelContainer.sizeDelta = new Vector2(280f, 308f);
            wheelContainer.anchoredPosition = new Vector2(-34f, 94f);

            // Wheel center anchor inside container
            var hubGo = new GameObject("WheelHub", typeof(RectTransform));
            hubGo.transform.SetParent(wheelContainer, false);
            var hub = hubGo.GetComponent<RectTransform>();
            hub.anchorMin = new Vector2(0.5f, 0.5f);
            hub.anchorMax = new Vector2(0.5f, 0.5f);
            hub.pivot = new Vector2(0.5f, 0.5f);
            hub.sizeDelta = new Vector2(260f, 260f);
            hub.anchoredPosition = new Vector2(0f, -4f);

            // Top selected ability title pill (minimalist forest-glass)
            RectTransform titlePill = CreateSpriteImage(wheelContainer, "ActiveTitlePill", roundedPillSprite, PillFill, new Vector2(216f, 30f));
            titlePill.anchorMin = new Vector2(0.5f, 1f);
            titlePill.anchorMax = new Vector2(0.5f, 1f);
            titlePill.pivot = new Vector2(0.5f, 1f);
            titlePill.anchoredPosition = new Vector2(0f, -2f);
            topTitleLabel = CreateCrispLabel(titlePill, "ActiveTitleLabel", "微光牵引", 17f, SylvaTheme.Ivory);

            // Delicate outer orbital astrolabe track connecting the 4 radial slots
            CreateSpriteImage(hub, "OrbitalTrackRing", thinRingSprite, TrackRingColor, new Vector2(180f, 180f));

            // Central selected orb (clickable to quick-cast active ability)
            var centerRootGo = new GameObject("CenterOrb", typeof(RectTransform));
            centerRootGo.transform.SetParent(hub, false);
            var centerRt = centerRootGo.GetComponent<RectTransform>();
            centerRt.anchorMin = new Vector2(0.5f, 0.5f);
            centerRt.anchorMax = new Vector2(0.5f, 0.5f);
            centerRt.pivot = new Vector2(0.5f, 0.5f);
            centerRt.sizeDelta = new Vector2(96f, 96f);
            centerRt.anchoredPosition = Vector2.zero;

            centerAuraImage = CreateSpriteImage(centerRt, "CenterAura", softGlowSprite, CyanGlow, new Vector2(138f, 138f)).GetComponent<Image>();
            centerBgImage = CreateSpriteImage(centerRt, "CenterGlass", circleFillSprite, GlassActiveFill, new Vector2(88f, 88f)).GetComponent<Image>();
            centerBgImage.raycastTarget = true;
            centerFrameImage = CreateSpriteImage(centerRt, "CenterOrnateFrame", ornateRingSprite, GoldRing, new Vector2(96f, 96f)).GetComponent<Image>();
            centerIconImage = CreateSpriteImage(centerRt, "CenterEmblem", iconSprites[0], SylvaTheme.Ivory, new Vector2(46f, 46f)).GetComponent<Image>();

            var centerBtn = centerBgImage.gameObject.AddComponent<Button>();
            centerBtn.targetGraphic = centerBgImage;
            ConfigureButtonTint(centerBtn);
            centerBtn.onClick.AddListener(() =>
            {
                if (magicController != null)
                {
                    magicController.CastSelectedSlot();
                }
            });

            // 4 symmetrical diagonal radial slots: Top-Left (1), Top-Right (2), Bottom-Left (3), Bottom-Right (4)
            float[] slotAnglesDeg = { 135f, 45f, 225f, 315f };
            const float orbitRadius = 86f;

            for (int i = 0; i < EmotionMagicController.SlotCount; i++)
            {
                int capturedIdx = i;
                float rad = slotAnglesDeg[i] * Mathf.Deg2Rad;
                Vector2 pos = new Vector2(Mathf.Cos(rad) * orbitRadius, Mathf.Sin(rad) * orbitRadius);

                var slotGo = new GameObject($"MagicSlot_{i + 1}", typeof(RectTransform));
                slotGo.transform.SetParent(hub, false);
                var slotRt = slotGo.GetComponent<RectTransform>();
                slotRt.anchorMin = new Vector2(0.5f, 0.5f);
                slotRt.anchorMax = new Vector2(0.5f, 0.5f);
                slotRt.pivot = new Vector2(0.5f, 0.5f);
                slotRt.sizeDelta = new Vector2(68f, 68f);
                slotRt.anchoredPosition = pos;

                Image glowImg = CreateSpriteImage(slotRt, "SlotGlow", softGlowSprite, Color.clear, new Vector2(88f, 88f)).GetComponent<Image>();
                Image bgImg = CreateSpriteImage(slotRt, "SlotGlass", circleFillSprite, GlassFill, new Vector2(58f, 58f)).GetComponent<Image>();
                bgImg.raycastTarget = true;
                Image borderImg = CreateSpriteImage(slotRt, "SlotBorder", thinRingSprite, IdleRing, new Vector2(62f, 62f)).GetComponent<Image>();

                RectTransform iconRt = CreateSpriteImage(slotRt, "SlotIcon", iconSprites[i], SylvaTheme.Ivory, new Vector2(30f, 30f));
                iconRt.anchoredPosition = new Vector2(0f, 4f);
                Image iconImg = iconRt.GetComponent<Image>();

                // Compact glass label pill neatly docked at bottom edge of medallion
                RectTransform lblPill = CreateSpriteImage(slotRt, "LabelPill", roundedPillSprite, PillFill, new Vector2(66f, 21f));
                lblPill.anchoredPosition = new Vector2(0f, -26f);
                TextMeshProUGUI lbl = CreateCrispLabel(lblPill, "SlotLabel", EmotionMagicController.SlotShortLabels[i], 13.5f, SylvaTheme.Ivory);

                var btn = bgImg.gameObject.AddComponent<Button>();
                btn.targetGraphic = bgImg;
                ConfigureButtonTint(btn);
                btn.onClick.AddListener(() =>
                {
                    if (magicController != null)
                    {
                        magicController.CastSlot(capturedIdx);
                    }
                    else
                    {
                        SetShowcaseHighlight(capturedIdx, capturedIdx == (int)EmotionMagicSlot.BreathSanctuary && !showcaseDomeActive);
                    }
                });

                slots[i] = new SlotVisual
                {
                    root = slotRt,
                    glowImage = glowImg,
                    bgImage = bgImg,
                    borderImage = borderImg,
                    iconImage = iconImg,
                    labelText = lbl,
                    button = btn
                };
            }

            // Compact subtle key hint pill below wheel
            RectTransform hintPill = CreateSpriteImage(wheelContainer, "HintPill", roundedPillSprite, PillFill, new Vector2(166f, 24f));
            hintPill.anchorMin = new Vector2(0.5f, 0f);
            hintPill.anchorMax = new Vector2(0.5f, 0f);
            hintPill.pivot = new Vector2(0.5f, 0f);
            hintPill.anchoredPosition = new Vector2(0f, 0f);
            bottomHintLabel = CreateCrispLabel(hintPill, "HintLabel", "1-4 / 点击施放", 13f, SylvaTheme.SoftText);
        }

        private void RefreshVisuals(float dt)
        {
            if (!isBuilt) return;

            int activeSlot = showcaseOverrideActive
                ? showcaseSlotIndex
                : (magicController != null ? magicController.SelectedSlotIndex : 0);
            bool domeActive = showcaseOverrideActive
                ? showcaseDomeActive
                : (magicController != null && magicController.IsBreathSanctuaryActive);
            bool wingsActive = !showcaseOverrideActive && magicController != null && magicController.IsGlideWingsActive;
            float breathPhase = showcaseOverrideActive
                ? (domeActive ? 0.72f : 0f)
                : (magicController != null ? magicController.CurrentBreathPhase : 0f);

            Color activeAccent = EmotionMagicController.SlotAccentColors[activeSlot];

            // Top title label
            if (topTitleLabel != null)
            {
                string title = EmotionMagicController.SlotFullNames[activeSlot];
                if (activeSlot == (int)EmotionMagicSlot.BreathSanctuary && domeActive)
                {
                    title += " · 共鸣中";
                }
                else if (activeSlot == (int)EmotionMagicSlot.SylvaGlide && wingsActive)
                {
                    title += " · 展翼";
                }
                topTitleLabel.text = title;
                topTitleLabel.color = domeActive && activeSlot == (int)EmotionMagicSlot.BreathSanctuary
                    ? CyanBorder
                    : SylvaTheme.Ivory;
            }

            // Central orb visuals
            if (centerIconImage != null && currentDisplayedSlot != activeSlot)
            {
                currentDisplayedSlot = activeSlot;
                centerIconImage.sprite = iconSprites[activeSlot];
            }

            float activePulse = magicController != null ? magicController.GetSlotPulse01(activeSlot) : (showcaseOverrideActive ? 0.35f : 0f);
            if (centerAuraImage != null)
            {
                float auraAlpha = domeActive
                    ? Mathf.Lerp(0.32f, 0.78f, breathPhase)
                    : Mathf.Lerp(0.20f, 0.72f, activePulse);
                Color auraCol = domeActive ? CyanGlow : activeAccent;
                auraCol.a = auraAlpha;
                centerAuraImage.color = auraCol;
                float auraScale = domeActive
                    ? Mathf.Lerp(0.96f, 1.14f, breathPhase)
                    : 1f + activePulse * 0.14f;
                centerAuraImage.rectTransform.localScale = Vector3.one * auraScale;
            }

            if (centerFrameImage != null)
            {
                centerFrameImage.color = domeActive
                    ? Color.Lerp(GoldRing, CyanBorder, 0.55f)
                    : Color.Lerp(GoldRing, CyanBorder, activePulse * 0.6f);
            }

            if (centerIconImage != null)
            {
                centerIconImage.color = Color.Lerp(SylvaTheme.Ivory, activeAccent, 0.35f);
            }

            // 4 radial slots
            for (int i = 0; i < EmotionMagicController.SlotCount; i++)
            {
                SlotVisual sv = slots[i];
                if (sv == null) continue;

                bool isSelected = (i == activeSlot);
                bool isToggledOn = (i == (int)EmotionMagicSlot.BreathSanctuary && domeActive) ||
                                   (i == (int)EmotionMagicSlot.SylvaGlide && wingsActive);
                float pulse = magicController != null ? magicController.GetSlotPulse01(i) : (showcaseOverrideActive && isSelected ? 0.45f : 0f);
                Color accent = EmotionMagicController.SlotAccentColors[i];

                sv.bgImage.color = (isSelected || isToggledOn) ? GlassActiveFill : GlassFill;
                sv.borderImage.color = isToggledOn
                    ? CyanBorder
                    : (isSelected ? Color.Lerp(GoldRing, CyanBorder, 0.72f) : IdleRing);
                sv.iconImage.color = (isSelected || isToggledOn)
                    ? Color.Lerp(SylvaTheme.Ivory, accent, 0.55f)
                    : new Color(0.84f, 0.90f, 0.87f, 0.86f);
                sv.labelText.color = (isSelected || isToggledOn) ? SylvaTheme.Ivory : SylvaTheme.SoftText;

                Color gCol = isToggledOn ? CyanGlow : accent;
                gCol.a = isToggledOn
                    ? Mathf.Lerp(0.30f, 0.65f, 0.5f + 0.5f * breathPhase)
                    : (isSelected ? 0.24f + pulse * 0.42f : pulse * 0.45f);
                sv.glowImage.color = gCol;

                float targetScale = 1f + (isSelected ? 0.06f : 0f) + pulse * 0.08f;
                if (dt > 0f && Application.isPlaying)
                {
                    sv.root.localScale = Vector3.Lerp(sv.root.localScale, Vector3.one * targetScale, Mathf.Clamp01(dt * 12f));
                }
                else
                {
                    sv.root.localScale = Vector3.one * targetScale;
                }
            }
        }

        private void ApplyFontToAllLabels()
        {
            if (font == null) return;
            if (topTitleLabel != null) topTitleLabel.font = font;
            if (bottomHintLabel != null) bottomHintLabel.font = font;
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] != null && slots[i].labelText != null)
                {
                    slots[i].labelText.font = font;
                }
            }
        }

        private void EnsureEventSystem()
        {
            if (FindFirstObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            if (Application.isPlaying)
            {
                DontDestroyOnLoad(es);
            }
            else
            {
                es.transform.SetParent(transform, false);
            }
        }

        private RectTransform CreateSpriteImage(Transform parent, string objName, Sprite sprite, Color color, Vector2 size)
        {
            var go = new GameObject(objName, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = Vector2.zero;

            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            img.preserveAspect = false;
            return rt;
        }

        private TextMeshProUGUI CreateCrispLabel(Transform parent, string objName, string text, float fontSize, Color color)
        {
            var go = new GameObject(objName, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            SylvaTheme.Stretch(rt, 2f);

            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void ConfigureButtonTint(Button btn)
        {
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.12f, 1.15f, 1.15f, 1f);
            cb.pressedColor = new Color(0.86f, 0.94f, 0.94f, 1f);
            cb.selectedColor = Color.white;
            cb.fadeDuration = 0.08f;
            btn.colors = cb;
        }

        // ---------------------------------------------------------------- Procedural Crisp Vector Sprites

        private void BuildProceduralSprites()
        {
            circleFillSprite = CreateCircleGlassSprite(128);
            thinRingSprite = CreateRingSprite(192, 0.90f, 0.985f, false);
            ornateRingSprite = CreateRingSprite(256, 0.84f, 0.985f, true);
            softGlowSprite = CreateSoftGlowSprite(128);
            roundedPillSprite = CreateRoundedPillSprite(128, 40);

            iconSprites[0] = CreateLuminaStarSprite(96);
            iconSprites[1] = CreateBreathHexSprite(96);
            iconSprites[2] = CreateZephyrWaveSprite(96);
            iconSprites[3] = CreateSylvaWingsSprite(96);
        }

        private Sprite RegisterTextureAsSprite(Texture2D tex)
        {
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.Apply(false, false);
            ownedTextures.Add(tex);
            Sprite sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            ownedSprites.Add(sp);
            return sp;
        }

        private Sprite CreateCircleGlassSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = (size - 1) * 0.5f;
            float invHalf = 1f / half;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) * invHalf;
                    float dy = (y - half) * invHalf;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = SmoothStepEdge(1.0f, 0.94f, r);
                    // Subtle glass depth gradient: luminous upper-rim reflection + deeper center
                    float rimHighlight = Mathf.SmoothStep(0.55f, 0.96f, r) * 0.22f + Mathf.Clamp01(dy * 0.5f + 0.5f) * 0.14f;
                    float shade = Mathf.Clamp01(0.78f + rimHighlight);
                    tex.SetPixel(x, y, new Color(shade, shade, shade, alpha));
                }
            }
            return RegisterTextureAsSprite(tex);
        }

        private Sprite CreateRingSprite(int size, float innerRadius, float outerRadius, bool ornateDouble)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = (size - 1) * 0.5f;
            float invHalf = 1f / half;
            float aa = 2.2f * invHalf;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) * invHalf;
                    float dy = (y - half) * invHalf;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);

                    float a = 0f;
                    if (!ornateDouble)
                    {
                        float outer = SmoothStepEdge(outerRadius, outerRadius - aa, r);
                        float inner = SmoothStepEdge(innerRadius - aa, innerRadius, r);
                        a = outer * inner;
                    }
                    else
                    {
                        // Outer fine gold ring + inner hairline ring + 8 subtle compass diamond dots
                        float r1 = SmoothStepEdge(0.985f, 0.985f - aa, r) * SmoothStepEdge(0.935f - aa, 0.935f, r);
                        float r2 = SmoothStepEdge(0.875f, 0.875f - aa, r) * SmoothStepEdge(0.840f - aa, 0.840f, r);
                        float angle = Mathf.Atan2(dy, dx);
                        float sector = Mathf.Abs(Mathf.Sin(angle * 4f));
                        float tickBand = SmoothStepEdge(0.938f, 0.925f, r) * SmoothStepEdge(0.872f, 0.885f, r);
                        float ticks = tickBand * SmoothStepEdge(0.18f, 0.04f, sector) * 0.85f;
                        a = Mathf.Clamp01(Mathf.Max(r1, Mathf.Max(r2 * 0.78f, ticks)));
                    }

                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            return RegisterTextureAsSprite(tex);
        }

        private Sprite CreateSoftGlowSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = (size - 1) * 0.5f;
            float invHalf = 1f / half;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) * invHalf;
                    float dy = (y - half) * invHalf;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Pow(Mathf.Clamp01(1f - r), 2.35f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            return RegisterTextureAsSprite(tex);
        }

        private Sprite CreateRoundedPillSprite(int width, int height)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            float radius = (height - 2) * 0.5f;
            float leftCx = radius + 1f;
            float rightCx = width - 1f - radius;
            float cy = (height - 1) * 0.5f;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float clampedX = Mathf.Clamp(x, leftCx, rightCx);
                    float dist = Vector2.Distance(new Vector2(x, y), new Vector2(clampedX, cy));
                    float a = SmoothStepEdge(radius, radius - 1.5f, dist);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            return RegisterTextureAsSprite(tex);
        }

        private Sprite CreateLuminaStarSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x - half) / half;
                    float v = (y - half) / half;
                    float r = Mathf.Sqrt(u * u + v * v);

                    // 4-point serene starlight + soft glowing core + 2 small floating motes
                    float star = Mathf.Pow(Mathf.Abs(u), 0.55f) + Mathf.Pow(Mathf.Abs(v), 0.55f);
                    float starAlpha = SmoothStepEdge(0.76f, 0.58f, star);
                    float core = Mathf.Pow(Mathf.Clamp01(1f - r / 0.42f), 2.0f);
                    float mote1 = SmoothStepEdge(0.14f, 0.06f, Vector2.Distance(new Vector2(u, v), new Vector2(0.52f, 0.46f)));
                    float mote2 = SmoothStepEdge(0.11f, 0.04f, Vector2.Distance(new Vector2(u, v), new Vector2(-0.54f, -0.38f)));
                    float a = Mathf.Clamp01(Mathf.Max(starAlpha, Mathf.Max(core * 0.85f, Mathf.Max(mote1, mote2))));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            return RegisterTextureAsSprite(tex);
        }

        private Sprite CreateBreathHexSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x - half) / half;
                    float v = (y - half) / half;
                    float ax = Mathf.Abs(u);
                    float ay = Mathf.Abs(v);
                    // Regular hexagon SDF
                    float hexDist = Mathf.Max(ax * 0.8660254f + ay * 0.5f, ay);
                    float hexRing = SmoothStepEdge(0.085f, 0.025f, Mathf.Abs(hexDist - 0.64f));

                    float r = Mathf.Sqrt(u * u + v * v);
                    float innerRing = SmoothStepEdge(0.075f, 0.02f, Mathf.Abs(r - 0.30f));
                    float centerDot = SmoothStepEdge(0.12f, 0.04f, r);
                    float a = Mathf.Clamp01(Mathf.Max(hexRing, Mathf.Max(innerRing * 0.9f, centerDot * 0.85f)));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            return RegisterTextureAsSprite(tex);
        }

        private Sprite CreateZephyrWaveSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x - half) / half;
                    float v = (y - half) / half;

                    // Three gentle parallel flowing wind ribbons
                    float maskX = SmoothStepEdge(0.76f, 0.52f, Mathf.Abs(u));
                    float w1 = SmoothStepEdge(0.085f, 0.025f, Mathf.Abs(v - (0.34f + Mathf.Sin((u + 0.15f) * 4.2f) * 0.11f))) * maskX;
                    float w2 = SmoothStepEdge(0.095f, 0.025f, Mathf.Abs(v - (0.00f + Mathf.Sin((u - 0.10f) * 4.2f) * 0.13f))) * SmoothStepEdge(0.84f, 0.62f, Mathf.Abs(u));
                    float w3 = SmoothStepEdge(0.085f, 0.025f, Mathf.Abs(v - (-0.34f + Mathf.Sin((u + 0.35f) * 4.2f) * 0.11f))) * maskX;
                    float a = Mathf.Clamp01(Mathf.Max(w1, Mathf.Max(w2, w3)));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            return RegisterTextureAsSprite(tex);
        }

        private Sprite CreateSylvaWingsSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = Mathf.Abs((x - half) / half); // Mirrored symmetrical pair of wings
                    float v = (y - half) / half;

                    // Upper primary feather arc + lower secondary feather arc
                    float upperCurve = 0.08f + 0.58f * Mathf.Sin(Mathf.Clamp01((u - 0.05f) / 0.78f) * Mathf.PI * 0.72f);
                    float lowerCurve = -0.18f + 0.36f * Mathf.Sin(Mathf.Clamp01((u - 0.08f) / 0.65f) * Mathf.PI * 0.78f);

                    float inX = SmoothStepEdge(0.03f, 0.10f, u) * SmoothStepEdge(0.86f, 0.66f, u);
                    float upperFeather = SmoothStepEdge(0.14f, 0.04f, Mathf.Abs(v - upperCurve)) * inX;
                    float lowerFeather = SmoothStepEdge(0.11f, 0.03f, Mathf.Abs(v - lowerCurve)) * SmoothStepEdge(0.06f, 0.14f, u) * SmoothStepEdge(0.70f, 0.50f, u);
                    float centerGem = SmoothStepEdge(0.14f, 0.05f, Vector2.Distance(new Vector2(u, v), new Vector2(0f, -0.04f)));

                    float a = Mathf.Clamp01(Mathf.Max(upperFeather, Mathf.Max(lowerFeather * 0.85f, centerGem)));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            return RegisterTextureAsSprite(tex);
        }

        private static float SmoothStepEdge(float edge0, float edge1, float x)
        {
            if (Mathf.Approximately(edge0, edge1)) return x >= edge1 ? 1f : 0f;
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        private void OnDestroy()
        {
            UnbindController();

            if (canvasRootObj != null)
            {
                SafeDestroy(canvasRootObj);
                canvasRootObj = null;
            }

            for (int i = 0; i < ownedSprites.Count; i++) SafeDestroy(ownedSprites[i]);
            for (int i = 0; i < ownedTextures.Count; i++) SafeDestroy(ownedTextures[i]);
            ownedSprites.Clear();
            ownedTextures.Clear();
        }
    }
}
