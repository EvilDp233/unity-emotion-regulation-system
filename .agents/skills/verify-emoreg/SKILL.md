---
name: verify-emoreg
description: "Project-local verification skill for EmoRegUnity (Unity 6000.3.23f1 URP 17 PC 3D emotion interactive regulation system under E:\\Uni-Emo-Reg_Sys). Run doctor preflight, drive headless/GPU Unity batchmode checks (4+1 Gross paths, 4-act Main Quest & 5 Embodied MiniGames, 2D AnimeSylva UI & SimHei zero-tofu check, PANAS 20-item QA, 3-table UTF-8 BOM CSV + 10 quest events + Demo/Control isolation, 05_OpenWorld_SylvaRealm colliders/physics/magic/wheel UI, Blender 5.3.1 FBX & ArtCatalog audit), persist proof artifacts on E:, and clean up scratch without killing user-opened Unity."
---

# verify-emoreg

Verification skill for **EmoRegUnity** (`E:\Uni-Emo-Reg_Sys\EmoRegUnity`), a Windows PC offline 3D interactive emotion regulation prototype built on **Unity 6000.3.23f1 (URP 17.3.0, New Input System, UGUI/TextMeshPro)** with **Blender 5.3.1** stylized assets.

Read [`features/README.md`](./features/README.md) before driving a feature. Every command below uses Windows PowerShell 5.1 syntax and writes strictly under `E:\Uni-Emo-Reg_Sys\` (Pure E-drive rule).

## Surface & Isolation

- **Primary surface:** Windows 3D Desktop Unity application (`00_Bootstrap_Menu` -> 4+1 Gross regulation paths in `05_OpenWorld_SylvaRealm` with legacy fallback `01..04` -> PANAS 20-item Pre/Post -> 3-table CSV).
- **Secondary programmatic harness:** Unity 6000.3.23f1 Editor `-batchmode -quit -executeMethod` runners (`EmoRegValidationRunner.RunAllChecksBatchmode`, `M1SmallMagicUpgradeBuilder.BuildAndCaptureBatch`, and `Q2QuestUiCaptureBuilder.ConfigureAndCaptureAll14Batch`), Blender 5.3.1 audit JSON (`assets_src\blender\asset_audit.json`), and PowerShell log/artifact forensics.
- **Strict single-instance project lock:** Unity locks `E:\Uni-Emo-Reg_Sys\EmoRegUnity\Temp\UnityLockfile`. Two Unity Editor instances **cannot** open the same project simultaneously. Always check `Get-CimInstance Win32_Process -Filter "Name='Unity.exe'"` first. If ANY `Unity.exe` is already running on `EmoRegUnity`, **refuse to launch and report blocked** — NEVER kill a user-opened Unity process.
- **GPU rendering rule:** NEVER pass `-nographics` when executing `M1SmallMagicUpgradeBuilder.BuildAndCaptureBatch` or `Q2QuestUiCaptureBuilder.ConfigureAndCaptureAll14Batch` (`Camera.Render()` outputs solid black with `-nographics`).
- **CSV data isolation:** Formal CSV tests write to an isolated temp directory (`EmoRegUnity\Temp\EmoRegValidation_*`) or a disposable `UNIEMOREG_DATA_ROOT` directory on `E:\Uni-Emo-Reg_Sys\`, never polluting `StudyRecords\Formal\` or `C:\`.

## Launch

EmoRegUnity verification runs as short-lived deterministic Unity batchmode invocations (no long-lived daemon server to keep open). Launch through the shipped helper or directly via `Start-Process`:

```powershell
# Preflight lock check + launch full validation batchmode (does NOT open GUI)
powershell -ExecutionPolicy Bypass -File "E:\Uni-Emo-Reg_Sys\.agents\skills\verify-emoreg\scripts\verify_emoreg.ps1" -Action drive -RunId "verify_$(Get-Date -Format 'yyyyMMdd_HHmmss')"
```

Direct equivalent (what the helper executes):

```powershell
$p = Start-Process -FilePath "E:\unity\6000.3.23f1\Editor\Unity.exe" `
  -ArgumentList @(
    "-batchmode", "-quit",
    "-projectPath", "E:\Uni-Emo-Reg_Sys\EmoRegUnity",
    "-executeMethod", "EmoReg.EditorTools.EmoRegValidationRunner.RunAllChecksBatchmode",
    "-logFile", "E:\Uni-Emo-Reg_Sys\EmoRegUnity\BuildLogs\verify_emoreg_evidence\<RunId>\unity_batchmode.log"
  ) -PassThru
$ok = $p.WaitForExit(360000)
```

**Ready / pass signals:**
1. `$ok -eq $true` and `$p.ExitCode -eq 0`.
2. `E:\Uni-Emo-Reg_Sys\EmoRegUnity\BuildLogs\emoreguni_validation_report.txt` ends with `统计：PASS=39, FAIL=0` (at least 39 PASS, 0 FAIL) and `=== 最终结论：ALL CHECKS PASSED (0 failures) ===`.
3. Log forensics on `unity_batchmode.log` finds `0` matches for `error CS`, `Shader error`, `NullReferenceException`, `UnassignedReferenceException`, `Hidden/InternalErrorShader`, real `Missing Script` entries, or `[FAIL]`.

**Optional interactive PlayMode launch (human/manual UI inspection):** Open `E:\Uni-Emo-Reg_Sys\EmoRegUnity` in Unity 6000.3.23f1, open `Assets/_Project/Scenes/00_Bootstrap_Menu.unity`, press Play. Set `$env:UNIEMOREG_DATA_ROOT = "E:\Uni-Emo-Reg_Sys\EmoRegUnity\BuildLogs\verify_emoreg_evidence\<RunId>\study_data"` before launching Unity to isolate formal CSV writes.

## Doctor

Run one read-only check before driving anything:

```powershell
powershell -ExecutionPolicy Bypass -File "E:\Uni-Emo-Reg_Sys\.agents\skills\verify-emoreg\scripts\verify_emoreg.ps1" -Action doctor -RunId "doctor_check"
```

Doctor verifies (without modifying project files):
- Unity binary exists at `E:\unity\6000.3.23f1\Editor\Unity.exe` and `ProjectVersion.txt` matches `6000.3.23f1`.
- Zero competing `Unity.exe` processes hold `EmoRegUnity` open.
- All 6 scene files (`00_Bootstrap_Menu`..`04_Sad_FireflyGorge` + `OpenWorld\05_OpenWorld_SylvaRealm.unity`) and `EditorBuildSettings.asset` exist and register all 6 scenes.
- Core ScriptableObjects (`AppConfigRegistry.asset`, `ArtCatalog.asset`, `PanasScaleConfig.asset`, `S2_OpenWorldBiomeProfile.asset`) exist.
- All 17 Blender FBXs under `Assets\_Project\Art\Models\StylizedWorld\`, 4 textures under `Textures\`, and `assets_src\blender\asset_audit.json` (`all_pass == true`, `fbx_count == 17`) exist.
- All 19 `AnimeSylva` 2D UI RGBA PNGs (`Portraits/` 4 + `Frames/` 6 + `Icons/` 9) under `Assets\_Project\Resources\EmoReg\AnimeSylva\` exist.
- All 30 GPU screenshots (`M1_01..08`, `M2_01..08`, and `Q_01..14`) exist and are non-empty PNGs.

## Drive

Run the mapped verification recipes via `verify_emoreg.ps1`:

- **Full regression drive (Features 01, 02, 03, 04, 05 — 39 automated checks):**
  ```powershell
  powershell -ExecutionPolicy Bypass -File "E:\Uni-Emo-Reg_Sys\.agents\skills\verify-emoreg\scripts\verify_emoreg.ps1" -Action drive -RunId "<RunId>"
  ```
- **GPU scene rebuild + 16-shot M1/M2 capture + full regression drive (no `-nographics`!):**
  ```powershell
  powershell -ExecutionPolicy Bypass -File "E:\Uni-Emo-Reg_Sys\.agents\skills\verify-emoreg\scripts\verify_emoreg.ps1" -Action drive -RunId "<RunId>" -IncludeCapture
  ```
- **GPU 14-shot Q1–Q3 Anime UI & Quest capture + full regression drive (no `-nographics`!):**
  ```powershell
  powershell -ExecutionPolicy Bypass -File "E:\Uni-Emo-Reg_Sys\.agents\skills\verify-emoreg\scripts\verify_emoreg.ps1" -Action drive -RunId "<RunId>" -IncludeQCapture
  ```
- **Single-command end-to-end proof (Doctor -> Drive -> Evidence -> Cleanup -> Verify Evidence Survived):**
  ```powershell
  powershell -ExecutionPolicy Bypass -File "E:\Uni-Emo-Reg_Sys\.agents\skills\verify-emoreg\scripts\verify_emoreg.ps1" -Action all -RunId "<RunId>"
  ```

After driving, inspect the real visual artifacts (`M1_01..M1_08`, `M2_01..M2_08`, and `Q_01..Q_14`) with `read_file` directly — automated exit codes alone never replace visual inspection of rendered frames.

## Evidence

All proof artifacts are stored strictly on E-drive at:
`E:\Uni-Emo-Reg_Sys\EmoRegUnity\BuildLogs\verify_emoreg_evidence\<RunId>\`

Artifacts captured per run:
- `doctor.json` — preflight environment, lock, scene, asset, AnimeSylva 19-PNG, and FBX audit snapshot.
- `unity_batchmode.log` — verbatim Unity 6000.3.23f1 batchmode console log.
- `emoreguni_validation_report.txt` — timestamped copy of the full 39-check validation report (`PASS=39, FAIL=0`).
- `log_forensics.txt` — deterministic scan results for CS compile errors, shader errors, exceptions, real missing scripts, and pink shaders.
- `screenshot_manifest.json` — verified width/height/byte-size/SHA-256 of all 30 GPU screenshots (16 M1/M2 + 14 Q PNGs).
- `summary.md` — concise human/agent-readable pass/fail verdict linking every proof file.

**Proof standards:**
1. Exercise the real Unity 6000.3.23f1 runtime/validation path — never trust cached `emoreguni_validation_report.txt` or self-reports.
2. Verify both stdout/exit code AND side effects (report UTC timestamp updated, `PASS=48, FAIL=0`, 3-CSV row/column counts & 10 new quest event types verified, Demo zero-write & Control_FreeRoam stage isolation verified, 0 missing scripts/pink materials).
3. Visually inspect rendered PNGs via `read_file` against the Small Magic & Genshin×Zelda AnimeSylva benchmarks (check hex dome, ribbons, ground runes, zero tofu glyphs, crisp 2D fairy portrait alpha, unobstructed center hero/dome/pillars/sensory nodes with Upper-Right MiniGameCard, ChapterBanner margin, WheelUI separation, and pure Control_FreeRoam isolation).
4. Record every skipped or unreachable path honestly; never weaken an assertion to make it pass.
5. **PlayMode 多帧动态验证门禁**：凡修改交互 Shader、骨骼二次运动、角色移动/飞行或运镜脚本，不得仅依赖 EditMode 静态截图，必须跑 PlayMode/多帧步进验证（如站立花丛零拉伸 + 120 帧披风偏角收敛）。
6. **开源标杆先行对照原则**：涉及草地交互、飞行手感、镜头演出或交互图表前，先横向对标 2–3 个成熟开源参考（如 *Small Magic* / *Petalwake* / *Majo no Tabitabi*），明确“借鉴项 vs 放弃项”再动手。

## Cleanup

```powershell
powershell -ExecutionPolicy Bypass -File "E:\Uni-Emo-Reg_Sys\.agents\skills\verify-emoreg\scripts\verify_emoreg.ps1" -Action cleanup -RunId "<RunId>"
```

- Removes ONLY disposable scratch state created by verification runs:
  - `E:\Uni-Emo-Reg_Sys\EmoRegUnity\Temp\EmoRegValidation_*` (temp 3-CSV regression folders)
  - `E:\Uni-Emo-Reg_Sys\EmoRegUnity\BuildLogs\verify_emoreg_scratch\<RunId>\` (if created)
- If a child `Unity.exe` PID recorded in `run_pid.txt` by this run is still alive after timeout, stops **only that PID** — NEVER kills by process name (`Stop-Process -Name Unity` is forbidden).
- **Never deletes `BuildLogs\verify_emoreg_evidence\<RunId>\`** — proof artifacts always survive cleanup!

## Helpers

| Script | Invocation | Purpose |
| --- | --- | --- |
| [`scripts/verify_emoreg.ps1`](./scripts/verify_emoreg.ps1) | `powershell -ExecutionPolicy Bypass -File "E:\Uni-Emo-Reg_Sys\.agents\skills\verify-emoreg\scripts\verify_emoreg.ps1" -Action <doctor\|drive\|evidence\|cleanup\|all> -RunId <id> [-IncludeCapture] [-IncludeQCapture]` | Self-contained Windows PowerShell 5.1 verification driver implementing Doctor (incl. 19 AnimeSylva PNGs & 30 screenshots), Unity batchmode Drive (`PASS=39, FAIL=0`), Evidence bundling, and safe Cleanup. |

## Feature Map & Maintenance

- Feature map index: [`features/README.md`](./features/README.md)
  - [`01_emotion_flow_panas_csv.md`](./features/01_emotion_flow_panas_csv.md)
  - [`02_open_world_biomes_and_magic.md`](./features/02_open_world_biomes_and_magic.md)
  - [`03_physics_colliders_and_camera.md`](./features/03_physics_colliders_and_camera.md)
  - [`04_blender_assets_and_art_catalog.md`](./features/04_blender_assets_and_art_catalog.md)
  - [`05_main_quest_minigames_and_anime_ui.md`](./features/05_main_quest_minigames_and_anime_ui.md)
- Keep this verification map synchronized as scenes, shaders, or CSV schemas evolve by running `/maintain-verification-skill`.
