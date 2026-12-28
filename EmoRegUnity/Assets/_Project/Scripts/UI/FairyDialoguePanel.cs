using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EmoReg
{
    /// <summary>
    /// Genshin / visual-novel inspired 2D anime Flower Fairy dialogue panel.
    /// Anchored bottom-center-left (width 960px, height 156px) so the bottom-right EmotionResonanceWheelUI
    /// avoidance zone (x: 1560..1920, y: 0..380) always remains completely clear.
    /// Supports gentle typewriter reveal, click-to-finish/advance, 4 anime expressions via SylvaAnimeTheme,
    /// and deterministic instant display for 1080p capture verification.
    /// </summary>
    public sealed class FairyDialoguePanel : MonoBehaviour
    {
        public const float PanelWidth = 960f;
        public const float PanelHeight = 156f;
        private const float CharactersPerSecond = 34f;

        public bool IsVisible => rootObj != null && rootObj.activeSelf && (canvasGroup == null || canvasGroup.alpha > 0.02f);
        public RectTransform RootRect => rootRect;

        private TMP_FontAsset font;
        private GameObject rootObj;
        private RectTransform rootRect;
        private CanvasGroup canvasGroup;
        private Image frameImage;
        private Image portraitImage;
        private RectTransform portraitRect;
        private Image portraitAuraImage;
        private TextMeshProUGUI speakerLabel;
        private TextMeshProUGUI bodyLabel;
        private TextMeshProUGUI continueHintLabel;
        private Image moodBadgeIcon;

        private struct QueuedDialogue
        {
            public FairyMood mood;
            public string speaker;
            public string line;
            public float autoHideSeconds;
        }

        private readonly Queue<QueuedDialogue> pendingQueue = new Queue<QueuedDialogue>();

        private bool isBuilt;
        private bool showcaseMode;
        private string fullText = "";
        private float revealChars;
        private float hideAtUnscaledTime = -1f;
        private float targetAlpha;
        private Vector2 portraitBasePos;
        private float showClock;

        public void Initialize(Transform parentCanvasRoot, TMP_FontAsset chineseFont)
        {
            if (isBuilt)
            {
                if (chineseFont != null && chineseFont != font)
                {
                    font = chineseFont;
                    ApplyFont();
                }
                return;
            }

            font = chineseFont;
            if (font == null)
            {
                var reg = Resources.Load<AppConfigRegistry>("EmoReg/AppConfigRegistry");
                if (reg != null) font = reg.chineseFont;
            }

            BuildVisualHierarchy(parentCanvasRoot != null ? parentCanvasRoot : transform);
            isBuilt = true;
            Hide();
        }

        public void ShowDialogue(FairyMood mood, string speaker, string line, float autoHideSeconds = 8f)
        {
            if (!isBuilt)
            {
                Initialize(transform, font);
            }

            string normalizedLine = line ?? "";
            // Deduplicate identical consecutive lines triggered on the same frame (e.g. OnWayfindingPulse + OnFairyDialogue)
            if (rootObj != null && rootObj.activeSelf && !showcaseMode &&
                string.Equals(normalizedLine, fullText, StringComparison.Ordinal) &&
                showClock < 0.25f)
            {
                return;
            }

            // PlayMode FIFO queue: prevent Act N completeDialogue from being overwritten on the same frame by Act N+1 introDialogue
            if (Application.isPlaying && !showcaseMode &&
                rootObj != null && rootObj.activeSelf &&
                targetAlpha > 0.5f && showClock < 0.45f)
            {
                if (pendingQueue.Count < 4)
                {
                    pendingQueue.Enqueue(new QueuedDialogue
                    {
                        mood = mood,
                        speaker = speaker,
                        line = normalizedLine,
                        autoHideSeconds = autoHideSeconds
                    });
                }

                // Gently cap the current line's auto-advance window so queued dialogue follows smoothly
                float currentRevealDur = string.IsNullOrEmpty(fullText) ? 0f : fullText.Length / CharactersPerSecond;
                float smoothDeadline = Time.unscaledTime + Mathf.Max(3.6f, currentRevealDur + 1.8f);
                if (hideAtUnscaledTime < 0f || hideAtUnscaledTime > smoothDeadline)
                {
                    hideAtUnscaledTime = smoothDeadline;
                }
                return;
            }

            pendingQueue.Clear();
            PresentDialogueNow(mood, speaker, normalizedLine, autoHideSeconds);
        }

        private void PresentDialogueNow(FairyMood mood, string speaker, string line, float autoHideSeconds)
        {
            showcaseMode = false;
            ApplyDialogueContent(mood, speaker, line, instant: !Application.isPlaying);

            rootObj.SetActive(true);
            targetAlpha = 1f;
            if (!Application.isPlaying && canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
            }

            if (autoHideSeconds > 0f)
            {
                float revealDuration = string.IsNullOrEmpty(fullText) ? 0f : fullText.Length / CharactersPerSecond;
                hideAtUnscaledTime = Time.unscaledTime + Mathf.Max(autoHideSeconds, revealDuration + 3.2f);
            }
            else
            {
                hideAtUnscaledTime = -1f;
            }
        }

        /// <summary>
        /// Deterministic full-text display with zero typewriter delay for EditMode/PlayMode 1080p screenshots.
        /// </summary>
        public void SetShowcaseDialogue(FairyMood mood, string speaker, string line)
        {
            if (!isBuilt)
            {
                Initialize(transform, font);
            }

            pendingQueue.Clear();
            showcaseMode = true;
            hideAtUnscaledTime = -1f;
            ApplyDialogueContent(mood, speaker, line, instant: true);

            rootObj.SetActive(true);
            targetAlpha = 1f;
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
                canvasGroup.interactable = true;
                canvasGroup.blocksRaycasts = true;
            }
            if (portraitRect != null)
            {
                portraitRect.anchoredPosition = portraitBasePos;
            }
            Canvas.ForceUpdateCanvases();
        }

        public void Hide()
        {
            pendingQueue.Clear();
            showcaseMode = false;
            targetAlpha = 0f;
            hideAtUnscaledTime = -1f;
            if (rootObj != null)
            {
                if (!Application.isPlaying)
                {
                    if (canvasGroup != null) canvasGroup.alpha = 0f;
                    rootObj.SetActive(false);
                }
            }
        }

        public void HideImmediate()
        {
            pendingQueue.Clear();
            showcaseMode = false;
            targetAlpha = 0f;
            hideAtUnscaledTime = -1f;
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
                canvasGroup.interactable = false;
                canvasGroup.blocksRaycasts = false;
            }
            if (rootObj != null)
            {
                rootObj.SetActive(false);
            }
        }

        private void ApplyDialogueContent(FairyMood mood, string speaker, string line, bool instant)
        {
            string resolvedSpeaker = string.IsNullOrWhiteSpace(speaker) ? "林间花精灵 · 晨曦引路者" : speaker;
            string resolvedLine = line ?? "";

            if (speakerLabel != null)
            {
                speakerLabel.text = resolvedSpeaker;
            }

            if (portraitImage != null)
            {
                Sprite portrait = SylvaAnimeTheme.GetFairyPortrait(mood);
                portraitImage.sprite = portrait;
                portraitImage.enabled = portrait != null;
                portraitImage.preserveAspect = true;
            }

            if (portraitAuraImage != null)
            {
                portraitAuraImage.color = GetMoodAuraColor(mood);
            }

            fullText = resolvedLine;
            if (instant)
            {
                revealChars = fullText.Length;
                if (bodyLabel != null) bodyLabel.text = fullText;
                if (continueHintLabel != null) continueHintLabel.text = "点击轻收 ◆";
            }
            else
            {
                revealChars = 0f;
                if (bodyLabel != null) bodyLabel.text = "";
                if (continueHintLabel != null) continueHintLabel.text = "点击显示全文 ···";
            }
            showClock = 0f;
        }

        private void OnPanelClicked()
        {
            if (showcaseMode) return;

            if (revealChars < fullText.Length)
            {
                revealChars = fullText.Length;
                if (bodyLabel != null) bodyLabel.text = fullText;
                if (continueHintLabel != null) continueHintLabel.text = pendingQueue.Count > 0 ? "点击下一句 ◆" : "点击轻收 ◆";
                return;
            }

            if (pendingQueue.Count > 0)
            {
                QueuedDialogue next = pendingQueue.Dequeue();
                PresentDialogueNow(next.mood, next.speaker, next.line, next.autoHideSeconds);
                return;
            }

            Hide();
        }

        private void Update()
        {
            if (!isBuilt || rootObj == null || !rootObj.activeSelf) return;

            float dt = Time.unscaledDeltaTime;
            showClock += dt;

            if (!showcaseMode && hideAtUnscaledTime > 0f && Time.unscaledTime >= hideAtUnscaledTime)
            {
                if (pendingQueue.Count > 0)
                {
                    QueuedDialogue next = pendingQueue.Dequeue();
                    PresentDialogueNow(next.mood, next.speaker, next.line, next.autoHideSeconds);
                    return;
                }
                targetAlpha = 0f;
                hideAtUnscaledTime = -1f;
            }

            if (canvasGroup != null)
            {
                float speed = targetAlpha > canvasGroup.alpha ? 7.5f : 5.0f;
                canvasGroup.alpha = Mathf.MoveTowards(canvasGroup.alpha, targetAlpha, dt * speed);
                bool interactive = canvasGroup.alpha > 0.35f;
                canvasGroup.interactable = interactive;
                canvasGroup.blocksRaycasts = interactive;

                if (targetAlpha <= 0.001f && canvasGroup.alpha <= 0.01f)
                {
                    rootObj.SetActive(false);
                    return;
                }
            }

            if (!showcaseMode && revealChars < fullText.Length)
            {
                revealChars = Mathf.Min(fullText.Length, revealChars + dt * CharactersPerSecond);
                int count = Mathf.Clamp(Mathf.FloorToInt(revealChars), 0, fullText.Length);
                if (bodyLabel != null)
                {
                    bodyLabel.text = fullText.Substring(0, count);
                }
                if (count >= fullText.Length && continueHintLabel != null)
                {
                    continueHintLabel.text = pendingQueue.Count > 0 ? "点击下一句 ◆" : "点击轻收 ◆";
                }
            }

            if (!showcaseMode && portraitRect != null)
            {
                float bob = Mathf.Sin(showClock * 2.1f) * 3.0f;
                portraitRect.anchoredPosition = portraitBasePos + new Vector2(0f, bob);
            }

            if (!showcaseMode && continueHintLabel != null)
            {
                Color c = SylvaAnimeTheme.CelestialGold;
                c.a = 0.55f + 0.35f * Mathf.Sin(showClock * 3.2f);
                continueHintLabel.color = c;
            }
        }

        private void BuildVisualHierarchy(Transform parent)
        {
            rootObj = new GameObject("FairyDialoguePanelRoot", typeof(RectTransform), typeof(CanvasGroup));
            rootObj.transform.SetParent(parent, false);
            rootRect = rootObj.GetComponent<RectTransform>();
            rootRect.anchorMin = new Vector2(0.5f, 0f);
            rootRect.anchorMax = new Vector2(0.5f, 0f);
            rootRect.pivot = new Vector2(0.5f, 0f);
            // Center-left placement: spans x = [370 .. 1330] on 1920px canvas, keeping bottom-right [1560..1920] 100% clear.
            rootRect.sizeDelta = new Vector2(PanelWidth, PanelHeight);
            rootRect.anchoredPosition = new Vector2(-110f, 22f);

            canvasGroup = rootObj.GetComponent<CanvasGroup>();
            canvasGroup.alpha = 0f;

            // Main dialogue frame
            var frameGo = new GameObject("DialogueFrame", typeof(RectTransform), typeof(Image), typeof(Button));
            frameGo.transform.SetParent(rootRect, false);
            var frameRt = frameGo.GetComponent<RectTransform>();
            SylvaTheme.Stretch(frameRt);

            frameImage = frameGo.GetComponent<Image>();
            Sprite frameSprite = SylvaAnimeTheme.GetFrame("Frame_DialogueBox");
            if (frameSprite != null)
            {
                frameImage.sprite = frameSprite;
                frameImage.type = frameSprite.border.sqrMagnitude > 0.1f ? Image.Type.Sliced : Image.Type.Simple;
                frameImage.color = Color.white;
            }
            else
            {
                frameImage.color = SylvaAnimeTheme.DeepGlass;
                var outline = frameGo.AddComponent<Outline>();
                outline.effectColor = SylvaAnimeTheme.CelestialGold;
                outline.effectDistance = new Vector2(1.5f, -1.5f);
            }
            frameImage.raycastTarget = true;

            var btn = frameGo.GetComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(OnPanelClicked);

            // Subtle warm inner top-gold rim hairline
            var topLine = SylvaTheme.Panel(frameRt, "TopGoldFlourish", new Color(SylvaAnimeTheme.CelestialGold.r, SylvaAnimeTheme.CelestialGold.g, SylvaAnimeTheme.CelestialGold.b, 0.45f));
            topLine.anchorMin = new Vector2(0f, 1f);
            topLine.anchorMax = new Vector2(1f, 1f);
            topLine.pivot = new Vector2(0.5f, 1f);
            topLine.offsetMin = new Vector2(210f, -52f);
            topLine.offsetMax = new Vector2(-34f, -50.5f);

            // Soft portrait aura backdrop
            var auraGo = new GameObject("PortraitAura", typeof(RectTransform), typeof(Image));
            auraGo.transform.SetParent(rootRect, false);
            var auraRt = auraGo.GetComponent<RectTransform>();
            auraRt.anchorMin = new Vector2(0f, 0f);
            auraRt.anchorMax = new Vector2(0f, 0f);
            auraRt.pivot = new Vector2(0.5f, 0f);
            auraRt.sizeDelta = new Vector2(190f, 190f);
            auraRt.anchoredPosition = new Vector2(104f, 6f);
            portraitAuraImage = auraGo.GetComponent<Image>();
            Sprite breathArc = SylvaAnimeTheme.GetFrame("Frame_BreathArc");
            if (breathArc != null)
            {
                portraitAuraImage.sprite = breathArc;
                portraitAuraImage.preserveAspect = true;
            }
            portraitAuraImage.color = new Color(SylvaAnimeTheme.CelestialGold.r, SylvaAnimeTheme.CelestialGold.g, SylvaAnimeTheme.CelestialGold.b, 0.24f);
            portraitAuraImage.raycastTarget = false;

            // 2D Anime Fairy Half-Body Portrait popping gracefully over the left frame edge
            var portraitGo = new GameObject("FairyAnimePortrait", typeof(RectTransform), typeof(Image));
            portraitGo.transform.SetParent(rootRect, false);
            portraitRect = portraitGo.GetComponent<RectTransform>();
            portraitRect.anchorMin = new Vector2(0f, 0f);
            portraitRect.anchorMax = new Vector2(0f, 0f);
            portraitRect.pivot = new Vector2(0.5f, 0f);
            portraitRect.sizeDelta = new Vector2(216f, 216f);
            portraitBasePos = new Vector2(106f, 4f);
            portraitRect.anchoredPosition = portraitBasePos;

            portraitImage = portraitGo.GetComponent<Image>();
            portraitImage.preserveAspect = true;
            portraitImage.raycastTarget = false;

            // Nameplate badge icon + gold speaker title
            var badgeGo = new GameObject("SpeakerDiamond", typeof(RectTransform), typeof(Image));
            badgeGo.transform.SetParent(frameRt, false);
            var badgeRt = badgeGo.GetComponent<RectTransform>();
            badgeRt.anchorMin = new Vector2(0f, 1f);
            badgeRt.anchorMax = new Vector2(0f, 1f);
            badgeRt.pivot = new Vector2(0f, 0.5f);
            badgeRt.sizeDelta = new Vector2(20f, 20f);
            badgeRt.anchoredPosition = new Vector2(214f, -31f);
            moodBadgeIcon = badgeGo.GetComponent<Image>();
            Sprite diamond = SylvaAnimeTheme.GetIcon("Icon_WaypointDiamond");
            if (diamond != null)
            {
                moodBadgeIcon.sprite = diamond;
                moodBadgeIcon.preserveAspect = true;
            }
            moodBadgeIcon.color = Color.white;
            moodBadgeIcon.raycastTarget = false;

            speakerLabel = SylvaTheme.Label(frameRt, font, "林间花精灵 · 晨曦引路者", 21f, SylvaAnimeTheme.CelestialGold, TextAlignmentOptions.MidlineLeft);
            var spRt = speakerLabel.rectTransform;
            spRt.anchorMin = new Vector2(0f, 1f);
            spRt.anchorMax = new Vector2(1f, 1f);
            spRt.pivot = new Vector2(0f, 1f);
            spRt.offsetMin = new Vector2(242f, -47f);
            spRt.offsetMax = new Vector2(-150f, -14f);

            // Body dialogue copy
            bodyLabel = SylvaTheme.Label(frameRt, font, "", 23f, new Color(0.98f, 0.97f, 0.93f, 1f), TextAlignmentOptions.TopLeft);
            bodyLabel.lineSpacing = 6f;
            var bodyRt = bodyLabel.rectTransform;
            bodyRt.anchorMin = Vector2.zero;
            bodyRt.anchorMax = Vector2.one;
            bodyRt.offsetMin = new Vector2(216f, 26f);
            bodyRt.offsetMax = new Vector2(-36f, -58f);

            // Subtle continue cue in bottom-right of dialogue frame
            continueHintLabel = SylvaTheme.Label(frameRt, font, "点击轻收 ◆", 14.5f, SylvaAnimeTheme.CelestialGold, TextAlignmentOptions.MidlineRight);
            var hintRt = continueHintLabel.rectTransform;
            hintRt.anchorMin = new Vector2(1f, 0f);
            hintRt.anchorMax = new Vector2(1f, 0f);
            hintRt.pivot = new Vector2(1f, 0f);
            hintRt.sizeDelta = new Vector2(160f, 24f);
            hintRt.anchoredPosition = new Vector2(-26f, 10f);
        }

        private void ApplyFont()
        {
            if (font == null) return;
            if (speakerLabel != null) speakerLabel.font = font;
            if (bodyLabel != null) bodyLabel.font = font;
            if (continueHintLabel != null) continueHintLabel.font = font;
        }

        private static Color GetMoodAuraColor(FairyMood mood)
        {
            return mood switch
            {
                FairyMood.Calm => new Color(SylvaAnimeTheme.DewCyan.r, SylvaAnimeTheme.DewCyan.g, SylvaAnimeTheme.DewCyan.b, 0.28f),
                FairyMood.Empathy => new Color(0.74f, 0.88f, 0.96f, 0.26f),
                FairyMood.Celebrate => new Color(1.0f, 0.86f, 0.50f, 0.34f),
                _ => new Color(SylvaAnimeTheme.CelestialGold.r, SylvaAnimeTheme.CelestialGold.g, SylvaAnimeTheme.CelestialGold.b, 0.26f)
            };
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        private void OnDestroy()
        {
            if (rootObj != null)
            {
                SafeDestroy(rootObj);
                rootObj = null;
            }
        }
    }
}
