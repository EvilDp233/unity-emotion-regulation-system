# 05 — Main Quest 4-Act Chain, 5 Embodied MiniGames & 2D Anime UI

In `05_OpenWorld_SylvaRealm`, all four guided emotion regulation paths run a 4-act Procedural Rhetoric main quest mapped to Gross's Process Model (`MainQuestDirector`), backed by dual-track Formal/Demo pacing (`180s` min post-test invite / `360s` target / `480s` hard max), `[Q]` terrain-hugging golden wayfinding ribbon + Flower Fairy leading, five zero-failure `[E]`/mouse-clickable embodied mini-games, a 6-component Genshin×Zelda 2D anime HUD (`AnimeQuestHudController`, `FairyDialoguePanel` with 4 transparent anime fairy portraits & FIFO dialogue queue, `Tab` parchment `JourneyJournalModal`), full 10-screen `AnimeSylva` restyling in `AppUiManager`, strict `Control_FreeRoam` experimental isolation, and 10 fine-grained `events.csv` telemetry hooks while keeping `sessions.csv` strictly at 27 columns.

## Sub-features

- `main-quest-4-act-chain` advances all 4 guided paths (`Happy_Maintain`, `Happy_CalmDown`, `Sad_ToCalm`, `Sad_ToPositive`) through 4 Gross-mapped acts with chapter banners, queued fairy intro/completion dialogues, atmosphere progress mirroring, and Act IV reflection anchors (`MainQuestData`, `MainQuestDirector`).
- `dual-track-pacing` keeps Formal mode unpressured (`100s` after 4 acts does NOT show invite; `>=180s` + 4 acts enables gentle top-right post-test invite; `>=480s` smoothly auto-concludes; Demo mode allows immediate post-test entry; `RouteConfig` durations updated to `360s`/`120s`).
- `control-freeroam-isolation` enforces pure control-group validity in `Control_FreeRoam`: `Acts=0`, zero quest tracker/compass/3D diamond/`[Q]` ribbon/banners/dialogues/journal/minigames, AND `RegulationStageController` disables `EmotionMagicController` and suppresses `EmotionResonanceWheelUI` in PlayMode.
- `wayfinding-and-fairy-lead` triggers `[Q]` golden-cyan dual `LineRenderer` ribbon (`WorldWayfindingGuide`), dispatches Flower Fairy `LeadTowardBriefly` (`LeadWayfinding`), and displays the act's directional hint inside `FairyDialoguePanel`.
- `five-embodied-minigames` runs Savoring Viewpoint (`美好定格`), Dusk Lake Lotus Lantern Release (`轻放祈愿灯`), 4-2-4 Paced Breath Sync (`节律呼吸共鸣` synced with Hex Dome & `Frame_BreathArc`), Rain Forest Sensory Grounding (`此刻感官着陆`), and Firefly Gorge Echo Sequence (`回声灯序`) with zero failure penalties, `[E]`/mouse/magic synergy, and clean camera/input restoration.
- `anime-sylva-ui-and-modal-safety` loads all 19 `AnimeSylva` Sprites (4 portraits + 6 frames w/ 4 tuned 9-slice borders + 9 icons), renders crisp SimHei SDF Chinese with zero missing-glyph tofu (`□`), docks `EmbodiedMiniGameCard` Upper-Right clear of the 3D viewport and `EmotionResonanceWheelUI`, and isolates `PauseModalLayer` from `ReflectionModalLayer` so pressing `Esc` during Act IV Reflection never soft-locks.
- `quest-events-telemetry` logs all 10 new event types (`quest_act_start`, `quest_act_complete`, `wayfinding_pulse`, `minigame_savor_pick`, `minigame_lantern_release`, `minigame_breath_sync`, `minigame_grounding_focus`, `minigame_echo_sequence`, `fairy_dialogue`, `journal_toggle`) exclusively to `events.csv` while preserving 27-column `sessions.csv` and Demo zero-write isolation.

## How to get to it (user POV)

- Launch `00_Bootstrap_Menu.unity` and walk through `FormalSetup`/`DemoSetup` -> `Recognition` (with 2D fairy portrait) -> `PanasPre` (4×5 parchment) -> `RouteSelection` (with biome seals) -> `05_OpenWorld_SylvaRealm` -> `PanasPost` -> `Result`.
- Inside `05_OpenWorld_SylvaRealm` (guided paths): press `Q` (or click `[Q] 寻路光轨`) for wayfinding ribbon + fairy direction hint, `Tab` (or click `[Tab] 旅途手记`) to open/close the parchment Journey Journal, `E` or left-click for embodied mini-games, `1–4`/`R`/`X` for healing magic synergy, and `Esc` to pause/resume safely at any moment (including over Act IV Reflection).
- Inside `Control_FreeRoam`: verify only the minimal `自由探索对照组` badge, reference timer, and neutral `WASD / 右键拖动 / Esc` hint appear.
- Run automated validation (`PASS=39, FAIL=0`) and 14-shot GPU capture via `verify_emoreg.ps1`.

## Driving it with verify_emoreg.ps1

Preconditions:

- `verify_emoreg.ps1 -Action doctor -RunId <id>` reports `status=PASS` (verifying 19 `AnimeSylva` PNGs and all 30 GPU screenshots `M1/M2/Q`).
- No `Unity.exe` process is running on `EmoRegUnity`.

- **Run full 39-check batchmode regression (Features 01–05).** Run `powershell -ExecutionPolicy Bypass -File "E:\Uni-Emo-Reg_Sys\.agents\skills\verify-emoreg\scripts\verify_emoreg.ps1" -Action drive -RunId "f05_check"`. Exit code is `0`, `emoreguni_validation_report.txt` ends with `统计：PASS=39, FAIL=0` and `=== 最终结论：ALL CHECKS PASSED (0 failures) ===`, and `log_forensics.txt` reports `BlockingMatchCount: 0` (including zero real Missing Scripts).
- **Re-capture all 14 Q1–Q3 1920×1080 GPU screenshots after UI/Quest changes.** Run `powershell -ExecutionPolicy Bypass -File "E:\Uni-Emo-Reg_Sys\.agents\skills\verify-emoreg\scripts\verify_emoreg.ps1" -Action drive -RunId "f05_qcap" -IncludeQCapture` (never pass `-nographics`).
- **Run single-command end-to-end proof (Doctor -> Drive -> Evidence -> Cleanup).** Run `powershell -ExecutionPolicy Bypass -File "E:\Uni-Emo-Reg_Sys\.agents\skills\verify-emoreg\scripts\verify_emoreg.ps1" -Action all -RunId "f05_all"`. Confirm `screenshot_manifest.json` reports `total_shots=30` and `bad_shots=0`, scratch is removed, and `BuildLogs\verify_emoreg_evidence\f05_all\` survives.
- **Visually inspect all 14 Q frames directly via `read_file`.** Open `E:\Uni-Emo-Reg_Sys\docs\visual\screenshots\Q\Q_01`..`Q_14`:
  - `Q_01`..`Q_05`: parchment 9-slice crispness, single-line `林间花精灵 · 晨曦引路者`, soft-rose PANAS missing highlight, biome seals, Demo isolation label, zero tofu;
  - `Q_06`..`Q_07`: full 3D Hero + Staff above `FairyDialoguePanel`, golden-cyan `Q` wayfinding trail + 3D diamond below compass, `ChapterTransitionBanner` text inside dark emerald band, `WheelUI` 100% clear;
  - `Q_08`..`Q_12`: `EmbodiedMiniGameCard` docked Upper-Right (>300px above `WheelUI`) leaving center Hero, Hex Breath Dome + ground runes, Echo Pillars #1–#3, Savoring Focus Rings, and 3-color Rain Forest Sensory Grounding nodes (clear of boulders & lantern post) unobstructed; `OrnateInteractPill` text clear of gold corner diamonds;
  - `Q_13`: parchment `JourneyJournalModal` 4-act Gross timeline & psychology tip;
  - `Q_14`: strict `Control_FreeRoam` isolation (zero quest tracker, compass, diamond, `Q` trail, minigame props, dialogue, or wheel).

## Gotchas

- Never pass `-nographics` to `Q2QuestUiCaptureBuilder.ConfigureAndCaptureAll14Batch`: URP `Camera.Render()` outputs solid black images without a GPU device.
- `SimHei SDF` (`simhei.ttf`) lacks decorative Unicode symbols like `✦` (`U+2726`), `‹`, and `›`; always use verified SimHei glyphs (`◆`, `←`, `→`) and rely on `EmoRegValidationRunner`'s TTF cmap scan (`0 缺字豆腐块`) plus direct PNG inspection.
- `ProjectScaffoldBuilder.BuildAll()` resets `Route_*.asset` durations to legacy `180s/60s`, so `EmoRegValidationRunner.RunAllChecksBatchmode` immediately runs `Q2QuestUiCaptureBuilder.UpdateRouteConfigDurations()` afterwards to keep `360s/120s` intact.
- In `05_OpenWorld_SylvaRealm`, `ScreenSpaceCamera` UI capture must clamp `planeDistance` close to `nearClipPlane` (`0.26–0.42m`) so foreground grass or pine needles never clip in front of 2D HUD panels, and must always restore `ScreenSpaceOverlay` in `finally`.
- Never allow `ShowPauseModal` to clear the Reflection modal layer: pressing `Esc` during Act IV Reflection must preserve and restore the reflection card on Resume (`Esc` or Resume button) so `MainQuestDirector.reflectionModalOpen` can never soft-lock movement/camera.
