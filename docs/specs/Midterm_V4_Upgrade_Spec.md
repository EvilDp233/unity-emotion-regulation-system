# Midterm v4.0 工程升级规格书（Midterm_V4_Upgrade_Spec）

> **状态**：已获用户确认放行（2026-12-28） ｜ **基准标签**：`v3.1-q3-verified`（`PASS=39, FAIL=0`，叠加论文基线 `5bbd96f`）  
> **目录硬隔离**：本文档仅约束工程侧（`EmoRegUnity/`、`assets_src/`、`tools/`、`docs/specs/`、`docs/visual/`、`docs/HANDOFF.md`、`AGENTS.md`、`.agents/`）；**严禁触碰 `docs/thesis/` 与 `docs/refs/`**。

---

## 1. 目标与范围（零新增冗余玩法，高 ROI 纵深收口）

1. **彻底摆脱外部 `StoreImported` 主角依赖 + 消除亮洋红低模观感**：用 Blender 5.3.1 原创暖森系旅人 `SK_SylvaTraveler.fbx` 替换 `PF_M2_HeroPlayer` 原引用的 `RPG Tiny Hero Duo`。
2. **补齐全部 8 个剩余 `ArtCatalog` 槽位 + 1 座中央广场石阵**：将 `ArtCatalog.asset` 实模绑定率从 `2/10` 推至 **`10/10 BoundPrefab`（`0` 程序占位）**。
3. **地形远景收边与草原配色润色**：在 `400×400 m` 开放世界四周增加远山轮廓裙边与外围针叶林幕，消除鸟瞰四角悬空切边；柔化高频野花饱和度并补充路缘碎石过渡。
4. **实验组 vs 对照组答辩展示增强**：在 `DemoSetup` 增加一键直达 `Control_FreeRoam` 对照组入口；在 `Records` 增加只读“实验组 vs 对照组”分组均值对比摘要。
5. **离线一键统计分析与出图管线 `tools/analyze_study_csv.py`**：严格对齐论文第 6.4 节定稿的**设计 B（个体内 AB/BA 交叉平衡对照，目标 $N = 10\text{–}12$）**统计链，并兼容**设计 A（组间独立对照）**。

---

## 2. Blender 5.3.1 原创资产与 `ArtCatalog 10/10` 契约

导出目录：`E:\Uni-Emo-Reg_Sys\EmoRegUnity\Assets\_Project\Art\Models\StylizedWorld\`  
统一导出规范：`Metric 1.0`、`-Z Forward, Y Up`、`apply_unit_scale`、`FBX_SCALE_ALL`、`bake_space_transform`、`add_leaf_bones=False`、Smooth Shading + 自定义加权法线 + `POINT` 域 RGBA 顶点色。

| 资产文件名 | `ArtCatalog` 槽位 ID | 尺寸与枢轴 | 三角面预算 | 核心材质槽 / 骨骼契约 |
|---|---|---|---|---|
| `SK_SylvaTraveler.fbx` | `character.player` | 高 `~1.68 m`，脚底中心 `(0,0,0)`，朝向 Unity `+Z` | `3,500–9,500` | 60-30-10 暖森系配色：`M_Hero_Skin`, `M_Hero_Hair`, `M_Hero_Tunic`, `M_Hero_Cloak`, `M_Hero_Leather`, `M_Hero_GoldTrim`；标准 T-Pose 骨骼匹配 `HeroAnimatorDriver`（`hips`, `spine`, `chest`, `neck`, `head`, `shoulder_l/r`, `upperarm_l/r`, `lowerarm_l/r`, `hand_l/r`, `thigh_l/r`, `calf_l/r`, `foot_l/r`）+ `CloakBone01..03` + `weapon_r` |
| `SM_FlowerFairy.fbx`（v2） | `companion.flower_fairy` | 高 `~0.70 m`，质心原点 | `1,800–6,000` | 呼应 2D `Fairy_Smile`（淡紫珍珠卷发+花冠+薄荷米白叠层花瓣裙+叶脉透翼）；**严格保留 `Wing_L` / `Wing_R` 子节点枢轴** |
| `SM_GlowMote.fbx` | `prop.glow_mote` | 直径 `~0.40 m`，中心原点 | `300–1,400` | 水晶莲苞 + 环绕金瓣；`M_GlowMote_Core`, `M_GlowMote_Gold` |
| `SM_MemoryLantern.fbx` | `prop.memory_lantern` | 高 `~2.05 m`，底面中心 | `800–2,500` | 木石灯柱 + 镂空花灯 + 暖芯；`M_Lantern_Stone`, `M_Lantern_Wood`, `M_Lantern_Emissive` |
| `SM_EchoPillar.fbx` | `prop.echo_pillar` | 高 `~2.45 m`，底面中心 | `800–2,500` | 东方符文石碑 + 顶悬浮晶球；`M_Echo_Stone`, `M_Echo_Crystal` |
| `SM_ScenicStone.fbx` | `prop.scenic_stone` | 宽 `~2.3 m` × 高 `~0.72 m`，底面中心 | `500–2,200` | 苔藓雕纹冥想石台 + 螺旋刻环与小花；`M_Scenic_Stone`, `M_Scenic_Moss`, `M_Scenic_Gold` |
| `SM_DawnValleyArch.fbx` | `landmark.dawn_valley` | 宽 `~6.0 m` × 高 `~4.8 m`，底面中心 | `1,800–7,500` | 晨曦花谷石座拱门 + 繁花藤蔓 + 暖阳纹饰 |
| `SM_DuskLakePavilionPier.fbx` | `landmark.dusk_lake` | 宽 `~5.4 m` × 高 `~4.4 m`，底面中心 | `2,000–8,000` | 暮色湖畔敞轩木灯亭（飞檐、四角挂灯），不遮挡栈道末端呼吸蜂巢结界 |
| `SM_RainForestShrine.fbx` | `landmark.rain_forest` | 宽 `~4.4 m` × 高 `~3.8 m`，底面中心 | `1,800–7,500` | 雨雾深林苔藓石阶庇雨古灯龛（暖光灯芯） |
| `SM_FireflyGorgeGate.fbx` | `landmark.firefly_gorge` | 宽 `~5.6 m` × 高 `~5.0 m`，底面中心 | `1,800–7,500` | 萤火幽谷古藤青金水晶门廊 |
| `SM_CentralPlazaRing.fbx` | 开放世界锚点（附加） | 直径 `~13.0 m` 环形石台 | `1,200–5,500` | 围绕中央英雄大树 `SM_GreatTree_Hero` 的四向铺石广场与路引碑 |

### 开放世界落位锚点（严禁阻挡 `MainQuestDirector`、`Q` 光轨与微游玩）
- **中央广场**：`PF_SM_CentralPlazaRing` @ `(200, y, 208)`
- **南·晨曦花谷**：`PF_SM_DawnValleyArch` @ `(198, y, 130)`；`PF_SM_ScenicStone` 辅助装饰 @ `(196, y, 92)` 观景石旁（偏移不穿模）
- **西·暮色湖畔**：`PF_SM_DuskLakePavilionPier` @ `(143, y, 200)`（位于木栈道岸口侧，保留 `116, y, 200` 栈道末端呼吸结界 100% 开阔）
- **北·雨雾深林**：`PF_SM_RainForestShrine` @ `(198, y, 326)`（置于苔藓石阵后方，确保三色感官着陆球体完全无遮挡）
- **东·萤火幽谷**：`PF_SM_FireflyGorgeGate` @ `(274, y, 204)`（幽谷入口门廊，确保回声灯柱清晰敞露）
- **外围远山林幕**：围绕 `(200, 200)` 半径 `205–325 m` 生成起伏远山裙边与外围针叶林幕，衔接淡紫罗兰大气远雾。

---

## 3. 实验组/对照组 UI 增强规格

1. **`AppFlowController.StartDirectDemoControlScene()`**：
   - 以 `RunMode.Demo` + `StudyGroup.Control` + `RegulationPathId.Control_FreeRoam` 直入 `05_OpenWorld_SylvaRealm`；
   - 保持严格隔离（0 任务、无指南针、无路标、无 `Q` 光轨、无微游玩、无魔法/轮盘、禁用手记）且**零写入正式 CSV 目录**。
2. **`AppUiManager.DrawDemoSetup`**：
   - 在 4 条引导路径直选卡片下方新增「自由探索对照组（Control）」快捷入口，答辩现场 3 分钟可一键对比实验组与对照组。
3. **`StudyDataRepository.ComputeGroupComparison` + `AppUiManager.DrawRecords`**：
   - 只读聚合正式记录中 `Experimental` vs `Control` 的样本数 `n`、平均 `ΔPA`、`ΔNA` 及四条调节路径计数；无记录时显示友好空态提示，绝不填充虚构均值。
4. **字体安全**：新增 UI 字符串严禁出现 `✦`/`‹`/`›`，统一使用 `◆`/`←`/`→` 并经 `EmoRegValidationRunner` 复检 `0 缺字豆腐块`。

---

## 4. `tools/analyze_study_csv.py` 统计与出图规格（对齐论文 6.4 节）

- **纯标准库统计引擎**（兼容 `Python 3.9` 与 `Python 3.11` 零依赖运行），**Pillow 300 DPI 中文出版级出图**（`msyh.ttc` 2× 超采样，无 Pillow 时自动优雅降级为纯报告模式）。
- **输入校验**：读取 UTF-8 BOM `sessions.csv`（严校 27 列）、`panas_items.csv`（7 列）、`events.csv`（7 列）。
- **质控筛选**：按 `anomaly_flags`（`straight_line_*` / `fast_survey_*`）与 `emotion_panas_match` 汇报剔除/保留明细（默认剔除明显敷衍样本，`--include-flagged` 可覆盖）。
- **信度（式 6-2）**：计算 `pre_PA`、`pre_NA`、`post_PA`、`post_NA` 的 **Cronbach's α**（$K=10$）。
- **主方案（设计 B：个体内 AB/BA 交叉平衡对照，目标 $N=10\text{–}12$）**：
  - 配对同 `participant_id` 的 `Experimental` 与 `Control` 会话，检查 AB/BA 顺序平衡与洗脱间隔（`< 24 h` 告警）；
  - 计算 $D_i = \Delta Y_{i,\text{Exp}} - \Delta Y_{i,\text{Ctrl}}$（$Y \in \{\text{PA}, \text{NA}\}$）；
  - **Shapiro-Wilk 正态性检验**（Royston 算法，$3 \le N \le 50$，$\alpha = 0.05$）；
  - 正态（$p > 0.05$）：**配对 $t$ 检验**（$t, df=N-1, p$）+ **Cohen's $d_z$** + **95% CI**；
  - 非正态（$p \le 0.05$，同时并列透明报告）：**Wilcoxon 符号秩检验**（$W, Z, p$）+ **$r = |Z|/\sqrt{N}$** + **95% CI**。
- **兼容模式（设计 A：组间独立对照）**：`--design between` 或无配对时自动切换为独立/Welch $t$ 检验（Hedges' $g$）与 Mann-Whitney $U$ 检验（$r = |Z|/\sqrt{N}$）+ 95% CI。
- **输出产物**：
  - `analysis_report.md`（含质控摘要、信度、平衡性检查、假设检验汇总与可直贴论文的**表 6-3 Markdown**）
  - `analysis_summary.json`
  - `fig_6_1_pre_post_pa_na.png`、`fig_6_2_exp_vs_control_delta.png`、`fig_6_3_telemetry_engagement.png`
- **合成自测水印红线**：`--synthetic-self-test` 仅用于验证脚本链路，所有报告与图表强制加注 **`【工程管线自测合成数据 · 严禁用于论文实证】`**，绝不写入 `docs/thesis/`。

---

## 5. Git 里程碑与回滚标签规划

- `v3.1-q3-verified`：工程 M1–M3 + Q1–Q3 稳定基线（`PASS=39, FAIL=0`，基于 `5bbd96f`）
- `v4.0-plan-specs`：本规格书、提示词、`/learn` 跨对话规则与薄版 `HANDOFF.md`
- `v4.1-visual-10of10`：Blender 原创旅人 + 花精灵 v2 + `ArtCatalog 10/10` + 远山收边 + 30 张 1080p 新图
- `v4.2-control-analytics`：Demo 一键对照组 + Records 分组对比 + `tools/analyze_study_csv.py` + `PASS>=42, FAIL=0`
