# EmoRegUnity 项目薄账本交接单（HANDOFF）

> 最后更新：`2026-12-28` ｜ **严格控长 ≤ 100 行**（跨对话只读 `AGENTS.md` + 本文件即可秒级对齐）  
> **目录硬隔离**：工程对话只操作 `EmoRegUnity/ assets_src/ tools/ docs/specs/ docs/visual/ docs/HANDOFF.md AGENTS.md .agents/`；**严禁触碰 `docs/thesis/` 与 `docs/refs/`**（论文已独立收口于 `5bbd96f`，含 45 篇 GB/T 7714—2025 文献与 3 幅第 4 章原理图）。

---

## 一、当前基线与 Git 回滚锚点

| 指标 | 当前值 | 证据 / 路径 |
|---|---|---|
| 最新 Git Tag | **`v4.2-control-analytics`**（回滚点：`v4.0-plan-specs` @ `52f7831`、`v3.1-q3-verified` @ `ccd6525`） | `origin/main` |
| 论文基线 Commit | `5bbd96f`（45 篇核验文献 + 3 幅第 4 章原理图 + 设计 B 6.4 节） | `docs/thesis/`（只读勿动） |
| C# 脚本 / URP 17 Shader | `55` 个 / `9` 个（0 编译错、0 Shader 错；**主角已脱离 `StoreImported` 依赖**） | `EmoRegUnity/Assets/_Project/` |
| Blender 5.3.1 资产 | **`27` 套 FBX** + `4` 贴图（`all_pass=true`, `failed={}`；含原创 22 骨暖森系旅人、花精灵 v2 与四区标志地标） | `assets_src/blender/asset_audit.json` |
| `ArtCatalog` 实模绑定 | **`10 / 10 BoundPrefab`（0 程序占位）** | `EmoRegUnity/Assets/_Project/Config/Catalog/ArtCatalog.asset` |
| 2D UI 素材（`AnimeSylva`） | `19` 张透明 RGBA PNG（全工程与 v4 新增 UI 均 `0` 缺字豆腐块） | `EmoRegUnity/Assets/_Project/Resources/EmoReg/AnimeSylva/` |
| 注册场景 / 自动回归 | `6` 场景 / **`PASS=43, FAIL=0`**（`AT-17`~`AT-20` 含 10/10 实模、法杖朝上、Demo 对照组与分组聚合） | `EmoRegUnity/BuildLogs/verify_emoreg_evidence/v4_final_proof/` |
| 1080p GPU 实机截图 | **`30` 张全部刷新**（`16` M1/M2 + `14` Q，均已肉眼复核无品红主角/无漂浮树/无重复地标） | `docs/visual/screenshots/{M1,M2,Q}/` |
| 离线统计出图管线 | `tools/analyze_study_csv.py`（纯标准库设计 B AB/BA + 设计 A + Pillow 300 DPI 中文图，Python 3.9/3.11 双通） | `tools/README.md` |

---

## 二、开放世界五区坐标与核心规则速查（`05_OpenWorld_SylvaRealm.unity`, `WaterLevel=12.6m`）

| 路径 / 区域 | 出生点 / 锚点 | v4.0 标志地标（10/10 实模） | 4 幕主线 / 隔离状态 |
|---|---|---|---|
| `Control_FreeRoam`（中央大草原） | `(200, y, 190)` → `(200, y, 208)` | `SM_GreatTree_Hero` + `PF_SM_CentralPlazaRing` | **严格隔离**：无任务/罗盘/路标/`Q`光轨/微游玩/魔法/轮盘/手记 |
| `Happy_Maintain`（南·晨曦花谷） | `(198, y, 118)` | `PF_SM_DawnValleyArch`（路中 `z=130`）+ `PF_SM_ScenicStone` + `PF_SM_MemoryLantern` | 拾光 → 美好定格 → 暖金花浪 → 记忆花灯 |
| `Happy_CalmDown`（西·暮色湖畔） | `(134, y, 200)` → `(116, y, 200)` | `PF_SM_DuskLakePavilionPier`（岸口 `x=142.5`）+ 12 水灯 | 听水 → 放 3 盏祈愿灯 → 4-2-4 呼吸共鸣 → 静夜安驻 |
| `Sad_ToCalm`（北·雨雾深林） | `(198, y, 286)` → `(198, y, 318)` | `PF_SM_RainForestShrine`（祭坛后 `z=326`）+ 丁达尔光束 | 接纳点灯 → 驱散 6 团柔雾 → 感官着陆（3 光球）→ 晴光安放 |
| `Sad_ToPositive`（东·萤火幽谷） | `(284, y, 204)` → `(344, y, 204)` | `PF_SM_FireflyGorgeGate`（谷口 `x=274`）+ 3 回声灯柱 | 星夜伴飞 → 回声灯序 → 循光拾萤 → 破晓微行动 |

- **v4.0 新增实验/答辩能力**：`DemoSetup` 新增「一键直达对照组」按钮；`Records` 新增只读「实验组 vs 对照组 分组均值对比」摘要条；`Formal` `360s`（`180s` 最短/`480s` 上限）；`sessions.csv` **严守 27 列**。
- **可供论文对话按需同步的刷新截图**（已存 `docs/visual/screenshots/`，未改 `docs/thesis/`）：`M1/M1_08_hero_staff_fairy_closeup.png`、`M1/M1_06_firefly_gorge_twilight_sunrise.png`、`M2/M2_05_sylva_glide_updraft.png`、`M2/M2_08_openworld_overview_upgraded.png`、`Q/Q_06_dawn_quest_hud_wayfinding.png`、`Q/Q_10_minigame_breath_sync_dome.png`、`Q/Q_11_minigame_sensory_grounding.png`、`Q/Q_12_minigame_echo_sequence.png`、`Q/Q_14_control_freeroam_isolation.png`。

---

## 三、下一步待办（用户考公省时极简动作）
1. **中期前**：在 Unity 打开 `00_Bootstrap_Menu.unity` 点 Play 走查一轮 Demo（含一键对照组对比），补齐表 6-2 人工黑盒记录；按需让论文对话决定是否将新 1080p 截图同步至 `docs/thesis/figures/`。
2. **Phase 3（2027-01~02）**：完成 $N=10\text{–}12$ 对 AB/BA 交叉平衡对照采集后，运行下方命令一键出表 6-3 与 3 张 300 DPI 图。

---

## 四、关键命令速查
- **一键回归验真**：`powershell -ExecutionPolicy Bypass -File "E:\Uni-Emo-Reg_Sys\.agents\skills\verify-emoreg\scripts\verify_emoreg.ps1" -Action all -RunId "manual_check"`
- **Phase 3 CSV 一键统计出图**：`& "C:\Users\hyr\AppData\Local\Programs\Python\Python39\python.exe" "E:\Uni-Emo-Reg_Sys\tools\analyze_study_csv.py" --data-dir "<正式研究目录>" --out-dir "E:\Uni-Emo-Reg_Sys\StudyRecords\AnalysisOut"`
