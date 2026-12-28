# EmoRegUnity 项目薄账本交接单（HANDOFF）

> 最后更新：`2026-12-28` ｜ **严格控长 ≤ 100 行**（跨对话只读 `AGENTS.md` + 本文件即可秒级对齐）  
> **目录硬隔离**：工程对话只操作 `EmoRegUnity/ assets_src/ tools/ docs/specs/ docs/visual/ docs/HANDOFF.md AGENTS.md .agents/`；**严禁触碰 `docs/thesis/` 与 `docs/refs/`**（论文已独立收口于 `5bbd96f`，含 45 篇 GB/T 7714—2025 文献与 3 幅第 4 章原理图）。

---

## 一、当前基线与 Git 回滚锚点

| 指标 | 当前值 | 证据 / 路径 |
|---|---|---|
| 最新 Git Tag | **`v4.0-plan-specs`**（工程稳定回滚基线 **`v3.1-q3-verified`** @ `ccd6525`） | `origin/main` |
| 论文基线 Commit | `5bbd96f`（45 篇核验文献 + 3 幅第 4 章原理图 + 设计 B 6.4 节） | `docs/thesis/`（只读勿动） |
| C# 脚本 / URP 17 Shader | `55` 个 / `9` 个（0 编译错、0 Shader 错） | `EmoRegUnity/Assets/_Project/` |
| Blender 5.3.1 资产 | `17` 套 FBX + `4` 贴图（`all_pass=true`） | `assets_src/blender/asset_audit.json` |
| `ArtCatalog` 实模绑定 | `2 / 10 BoundPrefab`（待 Wave 1 升至 **`10 / 10`**） | `EmoRegUnity/Assets/_Project/Config/Catalog/ArtCatalog.asset` |
| 2D UI 素材（`AnimeSylva`） | `19` 张透明 RGBA PNG（0 缺字豆腐块） | `EmoRegUnity/Assets/_Project/Resources/EmoReg/AnimeSylva/` |
| 注册场景 / 自动回归 | `6` 场景 / **`PASS=39, FAIL=0`**（`ZERO PROVEN DEFECTS`） | `EmoRegUnity/BuildLogs/emoreguni_validation_report.txt` |
| 1080p GPU 实机截图 | `30` 张（`16` M1/M2 + `14` Q） | `docs/visual/screenshots/{M1,M2,Q}/` |

---

## 二、开放世界五区坐标与核心规则速查（`05_OpenWorld_SylvaRealm.unity`, `WaterLevel=12.6m`）

| 路径 / 区域 | 出生点 / 锚点 | 核心地标 | 4 幕主线 / 隔离状态 |
|---|---|---|---|
| `Control_FreeRoam`（中央大草原） | `(200, y, 190)` → `(200, y, 208)` | `SM_GreatTree_Hero` | **严格隔离**：无任务/罗盘/路标/`Q`光轨/微游玩/魔法/轮盘/手记 |
| `Happy_Maintain`（南·晨曦花谷） | `(198, y, 118)` | 观景石 `(196, y, 92)` | 拾光 → 美好定格 → 暖金花浪 → 记忆花灯 |
| `Happy_CalmDown`（西·暮色湖畔） | `(134, y, 200)` → `(116, y, 200)` | 木栈道尽头灯台、12 水灯 | 听水 → 放 3 盏祈愿灯 → 4-2-4 呼吸共鸣 → 静夜安驻 |
| `Sad_ToCalm`（北·雨雾深林） | `(198, y, 286)` → `(198, y, 318)` | 苔藓石阵祭坛、丁达尔光束 | 接纳点灯 → 驱散 6 团柔雾 → 感官着陆（3 光球）→ 晴光安放 |
| `Sad_ToPositive`（东·萤火幽谷） | `(284, y, 204)` → `(344, y, 204)` | 3 回声灯柱、日出观景崖 | 星夜伴飞 → 回声灯序 → 循光拾萤 → 破晓微行动 |

- **时长与遥测**：`Formal` 目标 `360s`（满 `180s` 且 4 幕完可进后测，`480s` 上限收官）；`Demo` `120s` 随时进后测；`sessions.csv` **严守 27 列** UTF-8 BOM + `events.csv` 10 类主线/微游玩埋点。

---

## 三、v4.0 工程推进队列（进行中）

1. **Wave 1（下一步）**：Blender 原创暖森系旅人 `SK_SylvaTraveler.fbx`（移除 `StoreImported` 依赖）+ 花精灵 v2 + 补齐 8 剩余 `ArtCatalog` 资产与中央广场 → `ArtCatalog 10/10` + 四周远山林幕收边 + 复拍 30 张 1080p 图（打标 `v4.1-visual-10of10`）。
2. **Wave 2**：`DemoSetup` 一键对照组入口 + `Records` 实验组 vs 对照组均值汇总 + `tools/analyze_study_csv.py`（对齐论文 6.4 节**设计 B AB/BA 交叉平衡对照 $N=10\text{–}12$** + 兼容设计 A）→ 复跑 `verify-emoreg`（`PASS>=42, FAIL=0`，打标 `v4.2-control-analytics`）。

---

## 四、关键索引与常用命令
- v4.0 规格书：`docs/specs/Midterm_V4_Upgrade_Spec.md`
- v4.0 提示词：`docs/visual/V4_3D精修与数据分析_专业提示词.md`
- Q1–Q3 验收：`docs/visual/Q1_Q3_主线任务与唯美UI验收报告.md`
- 一键体检：`powershell -ExecutionPolicy Bypass -File "E:\Uni-Emo-Reg_Sys\.agents\skills\verify-emoreg\scripts\verify_emoreg.ps1" -Action all -RunId "manual_check"`
