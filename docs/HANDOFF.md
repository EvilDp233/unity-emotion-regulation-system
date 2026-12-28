# EmoRegUnity 项目薄账本交接单（HANDOFF）

> 最后更新：`2026-12-28` ｜ **严格控长 ≤ 100 行**（跨对话只读 `AGENTS.md` + 本文件即可秒级对齐）  
> **目录硬隔离**：工程对话只操作 `EmoRegUnity/ assets_src/ tools/ docs/specs/ docs/visual/ docs/HANDOFF.md AGENTS.md .agents/`；**严禁触碰 `docs/thesis/` 与 `docs/refs/`**（论文已独立收口于 `5bbd96f`，含 45 篇 GB/T 7714—2025 文献与 3 幅第 4 章原理图）。

---

## 一、当前基线与 Git 回滚锚点

| 指标 | 当前值 | 证据 / 路径 |
|---|---|---|
| 最新 Git Tag | **`v5.0-playtest-polish`**（回滚点：`v4.2-control-analytics` @ `5cf7ffb`、`v4.0-plan-specs` @ `52f7831`） | `origin/main` |
| 论文基线 Commit | `5bbd96f`（45 篇核验文献 + 3 幅第 4 章原理图 + 设计 B 6.4 节） | `docs/thesis/`（只读勿动） |
| C# 脚本 / URP 17 Shader | `57` 个 / `9` 个（0 编译错、0 Shader 错；新增 `MagicWorldInteractables` 与 `EmotionChartView`） | `EmoRegUnity/Assets/_Project/` |
| Blender 5.3.1 资产 | **`27` 套 FBX** + `4` 贴图（`all_pass=true`, `failed={}`；含原创 22 骨暖森系旅人、花精灵 v2 与四区标志地标） | `assets_src/blender/asset_audit.json` |
| `ArtCatalog` 实模绑定 | **`10 / 10 BoundPrefab`（0 程序占位）** | `EmoRegUnity/Assets/_Project/Config/Catalog/ArtCatalog.asset` |
| 2D UI 素材（`AnimeSylva`） | `19` 张透明 RGBA PNG（全工程、交互图表与 Result/Records UI 均 `0` 缺字豆腐块） | `EmoRegUnity/Assets/_Project/Resources/EmoReg/AnimeSylva/` |
| 注册场景 / 自动回归 | `6` 场景 / **`PASS=48, FAIL=0`**（新增 `AT-21`~`AT-25`：草花枢轴刚体弯曲、120 帧披风收敛、275° 航拍环镜、4 技能世界交互+对照组抑制、3 模式 PANAS 交互图表） | `EmoRegUnity/BuildLogs/verify_emoreg_evidence/v5_playtest_polish/` |
| 1080p GPU 实机截图 | **`38` 张全部通过**（`16` M1/M2 + `14` Q + **`8` v5_proof**，均已高分肉眼复核零拉伸/零歪折/零缺字） | `docs/visual/screenshots/{M1,M2,Q}/` 与 `docs/visual/v5_proof/` |
| 离线统计出图管线 | `tools/analyze_study_csv.py`（纯标准库设计 B AB/BA + 设计 A + Pillow 300 DPI 中文图，Python 3.9/3.11 双通） | `tools/README.md` |

---

## 二、v5.0 游玩体验精修亮点与开放世界五区速查（`05_OpenWorld_SylvaRealm.unity`, `WaterLevel=12.6m`）

- **v5.0 核心升级**：
  1. **零拉伸草花交互与尾流**：`StylizedFoliageURP` 改用实例枢轴刚体旋转（ForwardLit + ShadowCaster 同步）+ 12 点衰减尾流 `_EmoWakePoints[12]`；`DetailFlower*` `_PlayerBendStrength=0.42`、`GrassTall/Lush=0.78`，彻底消除花丛站立拉饼畸变。
  2. **披风收敛与 Petalwake 贴地滑翔**：`SecondarySpringSway` 每帧先归位 bind-pose 再施加阻尼弹簧（120 帧峰值 `24.1° ≤ 34°` 零歪折）；`ThirdPersonMotor`/`HeroAnimatorDriver`/`OrbitCameraController` 新增速度耦合步频、转弯倾侧、低空贴地加速滑翔、翼尖尾迹与动态拉远 FOV。
  3. **275° 美好定格航拍与 4 技能世界交互**：`SavoringViewpointMiniGame` 升级 5 点 Catmull-Rom 275° 航拍环镜（最小离地 `2.50m`）+ 2.35:1 柔光画幅；`MagicWorldInteractables` 部署 18 处无压交互（记忆晶簇连亮花灯、呼吸共鸣花圃、清风风车+临时上升气流风柱、5 道天空风环），对照组 `100%` 抑制隐藏。
  4. **应用内 2x 超采样 PANAS 交互图表**：`EmotionChartView` 驱动 `Records` 双栏三标签（个人前后测 / 历次趋势 / 实验vs对照 + 点击会话联动）与 `Result` 嵌入式前后测柱图，`0` 缺字且严守 `sessions.csv` 27 列。
- **五区锚点与隔离**：`Control_FreeRoam` `(200,190→208)` **严格零任务/零魔法/零世界交互/零手记**；`Happy_Maintain` `(198,118)`；`Happy_CalmDown` `(134,200→116,200)`；`Sad_ToCalm` `(198,286→318)`；`Sad_ToPositive` `(284,204→344,204)`。
- **v5.0 新增 1080p 验证截图**（`docs/visual/v5_proof/`，未触碰 `docs/thesis/`）：`V5_01_flower_meadow_no_tear.png`、`V5_02_cloak_run_turn_stable.png`、`V5_03_petalwake_low_skim_glide.png`、`V5_04_cinematic_savoring_panorama.png`、`V5_05_magic_world_interactables.png`、`V5_06_records_and_result_charts.png`、`V5_06b_result_chart.png`、`V5_06c_records_trend_chart.png`。

---

## 三、下一步待办（用户考公省时极简动作）
1. **中期前**：在 Unity 打开 `00_Bootstrap_Menu.unity` 点 Play 畅玩一轮 Demo（含贴地滑翔、4 技能世界交互、一键对照组与新版 Records 图表），补齐表 6-2 人工黑盒记录；按需让论文对话决定是否将新图同步至 `docs/thesis/figures/`。
2. **Phase 3（2027-01~02）**：完成 $N=10\text{–}12$ 对 AB/BA 交叉平衡对照采集后，运行下方命令一键出表 6-3 与 3 张 300 DPI 图。

---

## 四、关键命令速查
- **一键回归验真（含 v5 截图）**：`powershell -ExecutionPolicy Bypass -File "E:\Uni-Emo-Reg_Sys\.agents\skills\verify-emoreg\scripts\verify_emoreg.ps1" -Action all -RunId "manual_check" -IncludeV5Capture`
- **Phase 3 CSV 一键统计出图**：`& "C:\Users\hyr\AppData\Local\Programs\Python\Python39\python.exe" "E:\Uni-Emo-Reg_Sys\tools\analyze_study_csv.py" --data-dir "<正式研究目录>" --out-dir "E:\Uni-Emo-Reg_Sys\StudyRecords\AnalysisOut"`
