# 01 — Emotion Flow, PANAS 20-Item QA & 3-Table CSV

Users enter EmoRegUnity from the main hub in Formal Study, Defense Demo, or Records Overview mode, complete emotion recognition (`Preset`, deterministic `Simulated`, or reserved `WebcamFace` stub), answer a 20-item Chinese PANAS questionnaire before and after regulation with automated careless-response quality control, and persist anonymized Formal records into three UTF-8 BOM CSV tables while strictly preventing Demo runs from writing to disk.

## Sub-features

- `flow-modes` separates `Formal` (anonymous ID + consent required, 180s default, writes CSV), `Demo` (no ID/consent, 60s + early-finish button, zero disk write), and `Records` (read-only summary viewer).
- `emotion-recognizer` runs `PresetEmotionRecognizer`, deterministic FNV-1a `SimulatedEmotionRecognizer` (`P_TEST_01` -> Happy, `0.86`), and safe-fallback `WebcamFaceRecognizerStub`.
- `panas-qa` enforces 20 items (10 PA + 10 NA across 4 pages x 5 items), blocks missing answers per page with alert highlights, and flags `straight_line`, `fast_survey` (`< 12s`), and `emotion_panas_match` (`consistent` / `mismatch`).
- `csv-three-tables` persists `sessions.csv` (27 columns), `panas_items.csv` (40 rows per session), and `events.csv` in UTF-8 with BOM under `StudyRecords/Formal/` or `UNIEMOREG_DATA_ROOT`.
- `demo-zero-write` guarantees `RunMode.Demo` sessions never create or append rows in the Formal study directory.

## How to get to it (user POV)

- Launch `00_Bootstrap_Menu.unity` in Unity PlayMode and click `进入正式研究`, `进入快捷演示`, or `查看实验记录`.
- Run Unity Editor menu `EmoReg/3. 运行全流程自动化回归测试`.
- Run headless batchmode verification via `verify_emoreg.ps1 -Action drive -RunId <id>`.

## Driving it with verify_emoreg.ps1

Preconditions:

- `verify_emoreg.ps1 -Action doctor -RunId <id>` reports `status=PASS` (`no_competing_unity_process` passed and `PanasScaleConfig.asset` / `AppConfigRegistry.asset` present).
- `UNIEMOREG_DATA_ROOT` (if testing interactive PlayMode) points to a disposable folder under `E:\Uni-Emo-Reg_Sys\`.

- **Run preflight doctor.** Run `powershell -ExecutionPolicy Bypass -File "E:\Uni-Emo-Reg_Sys\.agents\skills\verify-emoreg\scripts\verify_emoreg.ps1" -Action doctor -RunId "f01_check"`. Output reports `[DOCTOR] status=PASS`.
- **Drive end-to-end recognizer, PANAS QA & 3-CSV suite.** Run `powershell -ExecutionPolicy Bypass -File "E:\Uni-Emo-Reg_Sys\.agents\skills\verify-emoreg\scripts\verify_emoreg.ps1" -Action drive -RunId "f01_check"`. Exit code is `0` and `[DRIVE] validation_exit=0 report_passed=True blocking_log_errors=0`.
- **Inspect real report assertions.** Read `E:\Uni-Emo-Reg_Sys\EmoRegUnity\BuildLogs\verify_emoreg_evidence\f01_check\emoreguni_validation_report.txt`. Confirm `[PASS]` lines for:
  - SimHei SDF font covering all core UI + wheel + PANAS 20-item Chinese glyphs;
  - `PANAS 量表结构正确：20 题（PA 10 题 + NA 10 题）`;
  - `SimulatedEmotionRecognizer` deterministic `P_TEST_01 -> 高兴, conf=0.86`;
  - `WebcamFaceRecognizerStub` safe fallback;
  - Missing-item blocking (5 items on page 1) and `straight_line` + `fast_survey` flags;
  - 5-path 3-CSV export (`sessions=5 行 (27 列)`, `panas_items=200 行`, `events=15 行`, `只读解析=5 条`) with Demo zero-write isolation.
- **Inspect log forensics.** Read `E:\Uni-Emo-Reg_Sys\EmoRegUnity\BuildLogs\verify_emoreg_evidence\f01_check\log_forensics.txt`. Confirm `BlockingMatchCount: 0`.
- **Clean up scratch CSV directories.** Run `powershell -ExecutionPolicy Bypass -File "E:\Uni-Emo-Reg_Sys\.agents\skills\verify-emoreg\scripts\verify_emoreg.ps1" -Action cleanup -RunId "f01_check"`. Disposable `Temp\EmoRegValidation_*` folders are removed while `BuildLogs\verify_emoreg_evidence\f01_check\` survives intact.

## Gotchas

- `PanasSubmission.IsFastResponse` triggers strictly when `0 < durationSeconds < 12f`; quick demo clicks during manual PlayMode will legitimately flag `fast_survey_pre` / `fast_survey_post`.
- `StudyDataRepository.LoadSessionSummaries` parses `sessions.csv` in UTF-8; do not open/re-save CSV files in ANSI editors during verification or Chinese labels will break.
- Formal mode does not persist until `PanasPost` is submitted (`CompletePanasPost`); exiting early from the `Esc` pause menu intentionally discards incomplete formal records.
