# 02 — Open World Biomes, 4+1 Gross Paths & Healing Magic

Entering any of the 4+1 Gross emotion regulation paths (`Happy_Maintain`, `Happy_CalmDown`, `Sad_ToCalm`, `Sad_ToPositive`, `Control_FreeRoam`) loads `05_OpenWorld_SylvaRealm` (falling back gracefully to legacy scenes `01..04` if disabled), teleports the hero and Flower Fairy to the corresponding biome region, grounds interactive kernel props on terrain or the Dusk Lake pier deck, evolves lighting/fog/sky/particles from `0 -> 1`, and enables 4 non-combat healing abilities (`1 微光`, `2 呼吸`, `3 清风`, `4 风翼`) via keys `1–4` / `R` / `X` or the bottom-right forest-glass radial wheel UI (strictly disabled in `Control_FreeRoam`; `Q` is reserved for wayfinding and `Tab` for Journey Journal).

## Sub-features

- `openworld-routing` maps all 5 `RegulationPathId` routes into `05_OpenWorld_SylvaRealm` regions (`DawnValley`, `DuskLake`, `RainForest`, `FireflyGorge`, `CentralMeadow`) with `preferOpenWorldScene=true` and 6 scenes in `EditorBuildSettings`.
- `atmosphere-progress-sync` binds `OpenWorldAtmosphereController` to the active path and updates lighting, skybox, particles, and foliage aerial haze as kernel progress advances from `0` to `1`.
- `healing-magic-four-slots` casts Lumina Draw (`1 微光`), toggles 4-2-4 Breath Sanctuary hex dome + spiral ribbons + botanical ground rune ring (`2 呼吸`), pulses Zephyr Bloom grass wave + fog clear (`3 清风`), and toggles Sylva Glide light-wings (`4 风翼`) with zero combat, zero HP/damage, and zero punishing cooldowns.
- `wheel-ui-lifecycle` renders crisp Chinese SimHei SDF labels in bottom-right forest-glass radial layout without overlapping HUD bars, and hides/destroys cleanly on pause, reflection modal, stage completion, and `PanasPost`.
- `stage-exit-lock` blocks hero movement, camera orbiting, and magic input cleanly once `CompleteStage` transitions into `PanasPost` and `Result`.

## How to get to it (user POV)

- From `00_Bootstrap_Menu.unity`, pick any path in `答辩快捷演示` (`Quick_*`) or complete `正式研究` -> `Recognition` -> `PanasPre` -> `RouteSelection`.
- In `05_OpenWorld_SylvaRealm` (guided experimental paths), press `1`, `2`, `3`, `4`, `R`, `X`, or click any medallion / center orb on the bottom-right wheel UI; press `Esc` at any time to pause/exit.
- Run automated validation and visual capture via `verify_emoreg.ps1`.

## Driving it with verify_emoreg.ps1

Preconditions:

- `verify_emoreg.ps1 -Action doctor -RunId <id>` reports `status=PASS`.
- No `Unity.exe` process is running on `EmoRegUnity`.

- **Drive open-world routing, 6-scene health & 4-slot magic tests.** Run `powershell -ExecutionPolicy Bypass -File "E:\Uni-Emo-Reg_Sys\.agents\skills\verify-emoreg\scripts\verify_emoreg.ps1" -Action drive -RunId "f02_check"`. Exit code is `0` and `emoreguni_validation_report.txt` passes `preferOpenWorldScene=true`, all 6 scenes with `0 Missing Scripts`, `OpenWorldAtmosphereController`, and 4-slot `EmotionMagicController` + `EmotionResonanceWheelUI` instantiation & casting.
- **Re-capture GPU screenshots when shaders/VFX/lighting change.** Run `powershell -ExecutionPolicy Bypass -File "E:\Uni-Emo-Reg_Sys\.agents\skills\verify-emoreg\scripts\verify_emoreg.ps1" -Action drive -RunId "f02_cap" -IncludeCapture` (never pass `-nographics`).
- **Build screenshot proof manifest.** Run `powershell -ExecutionPolicy Bypass -File "E:\Uni-Emo-Reg_Sys\.agents\skills\verify-emoreg\scripts\verify_emoreg.ps1" -Action evidence -RunId "f02_check"`. Confirm `total_shots=30` (16 M1/M2 + 14 Q) and `bad_shots=0` in `screenshot_manifest.json`.
- **Visually inspect flagship & biome frames directly.** Open these real PNGs with `read_file`:
  - `E:\Uni-Emo-Reg_Sys\docs\visual\screenshots\M1\M1_01_smallmagic_hero_sanctuary.png` (cyan hex dome + flowing white ribbons + visible botanical ground rune ring + Flower Fairy + waist-high grass + starry blue/red/white wildflowers + periwinkle haze);
  - `E:\Uni-Emo-Reg_Sys\docs\visual\screenshots\M2\M2_03_breath_sanctuary_wheel_ui.png` (same sanctuary + crisp bottom-right Chinese wheel UI `1 微光` / `2 呼吸` / `3 清风` / `4 风翼`, zero tofu/overlap);
  - `E:\Uni-Emo-Reg_Sys\docs\visual\screenshots\M1\M1_02_central_meadow_greattree.png`, `M1_03_dawn_valley_grass_flowers.png`, `M1_04_dusk_lake_pier_lanterns.png`, `M1_05_rain_forest_conifers_sunbeams.png`, `M1_06_firefly_gorge_twilight_sunrise.png` (confirm starry deep-blue night sky, NOT pitch-black void), `M2_04_zephyr_bloom_grass_wave.png`, `M2_06_lumina_draw_ribbon.png`, `M2_08_openworld_overview_upgraded.png`.
- **Clean up scratch.** Run `powershell -ExecutionPolicy Bypass -File "E:\Uni-Emo-Reg_Sys\.agents\skills\verify-emoreg\scripts\verify_emoreg.ps1" -Action cleanup -RunId "f02_check"`.

## Gotchas

- Never run `M1SmallMagicUpgradeBuilder.BuildAndCaptureBatch` with `-nographics`: URP `Camera.Render()` produces solid black images without a GPU device.
- Offline `Camera.Render()` omits `ScreenSpaceOverlay` canvases; `M2_03` uses `EmotionResonanceWheelUI.AttachToCameraForCapture(cam)` and must call `DetachFromCameraToOverlay()` in a `finally` block so the saved scene stays clean.
- Running `EmoReg/1. 一键生成正式配置与场景` (`ProjectScaffoldBuilder.BuildAll`) must preserve `05_OpenWorld_SylvaRealm.unity` in `EditorBuildSettings.scenes` or `Application.CanStreamedLevelBeLoaded` will silently fall back to legacy scenes `01..04`.
- `05_OpenWorld_SylvaRealm` saves `FlowerFairyCompanion` in the scene; PlayMode must initialize its `Wing_L`/`Wing_R`, breathing halo, and celebration sparkles rather than leaving private references null.
