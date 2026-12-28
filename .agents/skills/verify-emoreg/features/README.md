# EmoRegUnity verification map

This directory is the maintained source for verifying the user-facing behavior of **EmoRegUnity** (`E:\Uni-Emo-Reg_Sys\EmoRegUnity`). Read this index before driving the project, then follow the matching feature file as the literal verification recipe.

## Baseline preconditions

- Unity **6000.3.23f1** is installed at `E:\unity\6000.3.23f1\Editor\Unity.exe`.
- Zero competing `Unity.exe` instances are open on `E:\Uni-Emo-Reg_Sys\EmoRegUnity`.
- Pure E-drive rule: all logs, evidence, scratch CSV outputs (`UNIEMOREG_DATA_ROOT`), and screenshots live strictly under `E:\Uni-Emo-Reg_Sys\`.
- Run `verify_emoreg.ps1 -Action doctor -RunId <id>` and require `status=PASS` before driving.
- Never kill a user-opened `Unity.exe` process and never pass `-nographics` when rendering screenshots.

## Driving conventions

- Start every verification run with a unique `-RunId` so proof artifacts do not collide.
- Execute the real Unity 6000.3.23f1 batchmode harness via `E:\Uni-Emo-Reg_Sys\.agents\skills\verify-emoreg\scripts\verify_emoreg.ps1`.
- Treat every command, asset path, and assertion string as literal.
- After any visual rebuild (`-IncludeCapture`), open rendered PNGs directly with `read_file` rather than trusting file timestamps or exit codes alone.
- Run `-Action cleanup -RunId <id>` after every run (including failed runs); cleanup removes disposable `Temp\EmoRegValidation_*` and scratch directories while preserving `BuildLogs\verify_emoreg_evidence\<RunId>\`.

## Proof and skip reporting

- Capture the command, exit code, full Unity log, forensic error scan, updated `emoreguni_validation_report.txt`, and screenshot manifest (dimensions + SHA-256).
- Visual features require direct inspection of the actual rendered PNG frames (`M1_01..08`, `M2_01..08`, `Q_01..14`).
- Side-effect proofs (3-table CSV schema, Demo zero-write isolation, ArtCatalog BoundPrefab resolution, WorldColliderAuditor counts) must inspect the real output rather than self-reports.
- Record the feature ID and exact entry point used with every artifact.
- Report any unreachable path or unmet precondition honestly; never weaken a check to make it pass.

## Feature entry contract

Each feature file starts with an H1 title and one paragraph describing the user-visible behavior, followed by exactly four H2 sections in this order:

1. `Sub-features` — short IDs with one line per user-facing behavior.
2. `How to get to it (user POV)` — every user or harness entry point.
3. `Driving it with verify_emoreg.ps1` — starts with `Preconditions:` and uses labeled bullets pairing each action with an exact command and observable result.
4. `Gotchas` — traps that can waste or invalidate a verification run.

## Features

- [01 — Emotion Flow, PANAS 20-Item QA & 3-Table CSV](./01_emotion_flow_panas_csv.md) covers Formal/Demo modes, `IEmotionRecognizer` strategies, 20-item PANAS missing/straight-line/fast/consistency QA, and UTF-8 BOM 3-table CSV with Demo zero-write isolation.
- [02 — Open World Biomes, 4+1 Gross Paths & Healing Magic](./02_open_world_biomes_and_magic.md) covers `05_OpenWorld_SylvaRealm` 5-region teleport & atmosphere sync, 4 healing resonance abilities (`1 微光`, `2 呼吸`, `3 清风`, `4 风翼`), forest-glass radial Wheel UI, and zero-combat redlines.
- [03 — 3-Layer Physics, World Colliders & Anti-Clipping Camera](./03_physics_colliders_and_camera.md) covers trunk/rock colliders (`WorldColliderAuditor`), Dusk Lake wading/buoyancy, Sylva Glide + `UpdraftZone`, GPU grass parting & Zephyr wave, swaying/floating lanterns, cloak spring sway, `OrbitCameraController` SphereCast, and unlocked cursor invariant.
- [04 — Blender 5.3.1 Assets, ArtCatalog & Zero Pink Shaders](./04_blender_assets_and_art_catalog.md) covers the 17 Blender FBXs (custom spherical/conical normals & vertex colors), `ArtCatalog` `BoundPrefab` resolution (`SM_FlowerFairy` `Wing_L`/`Wing_R` & `PF_M2_HeroPlayer`), and zero broken/pink URP 17 shaders.
- [05 — Main Quest 4-Act Chain, 5 Embodied MiniGames & 2D Anime UI](./05_main_quest_minigames_and_anime_ui.md) covers the 4-act Procedural Rhetoric quest state machine (`MainQuestDirector`), dual-track Formal/Demo pacing (`180s/360s/480s`), strict `Control_FreeRoam` experimental isolation (HUD, wayfinding, journal & magic/wheel), `[Q]` terrain-hugging golden wayfinding ribbon + Flower Fairy leading, all 5 zero-failure embodied mini-games, 19 `AnimeSylva` 2D sprites (4 fairy portraits + 6 ornate frames + 9 icons), full-pipeline 10-screen UI restyling, `Tab` Journey Journal, Pause-over-Reflection modal safety, and 10 new `events.csv` telemetry hooks.
