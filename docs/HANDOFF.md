# EmoRegUnity 项目活体交接单（HANDOFF）

> 最后更新：`2026-12-28` | 当前基线：**M1–M3 + Q1–Q3 + pstack 对抗验证全部收口（`PASS=39, FAIL=0`，`ZERO PROVEN DEFECTS`）**  
> 适用范围：仅在需要快速对齐工程全貌或定位具体模块时按需阅读。

---

## 一、已验证工程基线快照

| 指标 | 当前状态 | 关键证据路径 |
|---|---|---|
| C# 脚本（`namespace EmoReg`） | `55` 个（零编译错误/零警告） | `EmoRegUnity/Assets/_Project/Scripts/` |
| URP 17 着色器 | `9` 个（`0` Shader 错误、`0` 粉红材质） | `EmoRegUnity/Assets/_Project/Art/Shaders/` |
| Blender 5.3.1 风格化资产 | `17` 套 FBX + `4` 张贴图（保留自定义球面/锥面法线与顶点色） | `assets_src/blender/asset_audit.json`（`all_pass=true`） |
| 2D 动漫 UI 素材（`AnimeSylva`） | `19` 张透明 RGBA PNG（`4` 张 `512×512` 花精灵立绘 + `6` 描金框体 + `9` 图标/四区印章） | `EmoRegUnity/Assets/_Project/Resources/EmoReg/AnimeSylva/` |
| Unity 注册场景 | `6` 个（`00_Bootstrap_Menu`–`04_Sad_FireflyGorge` + `05_OpenWorld_SylvaRealm`） | `EmoRegUnity/ProjectSettings/EditorBuildSettings.asset` |
| 自动化回归验证 | **`PASS=39, FAIL=0`**（`ALL CHECKS PASSED`） | `EmoRegUnity/BuildLogs/emoreguni_validation_report.txt` |
| 1920×1080 GPU 实机截图 | `30` 张（`16` M1/M2 + `14` Q） | `docs/visual/screenshots/{M1,M2,Q}/` |
| 项目一键验证技能 | `verify-emoreg` 已端到端实跑证明 | `.agents/skills/verify-emoreg/SKILL.md` & `BuildLogs/verify_emoreg_evidence/q3_pstack_proof/` |
| 中期论文与插图 | `18` 张精选 1080p 图 + `33` 篇 GB/T 7714—2025 文献 `1..33` 审计 0 错误（完成度建议填报 **82%**） | `docs/thesis/中期论文初稿参考_基于Unity的情绪交互调控场景设计与实现.docx`（119.1 KB） |

---

## 二、开放世界架构与关键参数速查

### 1. 五区坐标锚点（`05_OpenWorld_SylvaRealm.unity`，`WaterLevel = 12.6m`）
| 路径 / 区域 | 出生点 / 锚点 | 核心地标 | 对应 4 幕主线 & 微游玩 |
|---|---|---|---|
| `Control_FreeRoam`（中央大草原） | `(200, y, 190)` → `(200, y, 208)` | 英雄大树 `SM_GreatTree_Hero` | **严格隔离**：无主线、无指南针、无路标、无 `Q` 光轨、无微游玩、无轮盘 |
| `Happy_Maintain`（南·晨曦花谷） | `(198, y, 118)` | 观景石 `(196, y, 92)`、滑翔坡 `(196, y, 70)` | 拾光 → 美好定格（15s 光圈）→ 暖金花浪 → 记忆花灯 |
| `Happy_CalmDown`（西·暮色湖畔） | `(134, y, 200)` → `(116, y, 200)` | 木栈道尽头灯台、12 盏浮力水灯 | 听水 → 轻放 3 盏祈愿灯 → 4-2-4 节律呼吸共鸣 → 静夜安驻 |
| `Sad_ToCalm`（北·雨雾深林） | `(198, y, 286)` → `(198, y, 318)` | 苔藓石阵祭坛、丁达尔光束 | 接纳点灯 → 驱散 6 团柔雾 → 此刻感官着陆（3 色光球）→ 晴光安放 |
| `Sad_ToPositive`（东·萤火幽谷） | `(284, y, 204)` → `(344, y, 204)` | 3 座回声灯柱、日出观景崖 | 星夜伴飞 → 回声灯序唤醒 → 循光拾萤（配上升气流）→ 破晓微行动 |

### 2. 核心运行规则
- **双轨无压时长**：`Formal` 模式目标 `360s`（4 幕完成且满 `180s` 后花精灵温柔邀请进后测，`480s` 上限平稳自动收官）；`Demo` 模式默认 `120s` 且随时可提前进后测。
- **10 类新增 `events.csv` 埋点**（不改 `sessions.csv` 27 列结构）：`quest_act_start`, `quest_act_complete`, `wayfinding_pulse`, `minigame_savor_pick`, `minigame_lantern_release`, `minigame_breath_sync`, `minigame_grounding_focus`, `minigame_echo_sequence`, `fairy_dialogue`, `journal_toggle`。
- **UI 安全区避让（1920×1080）**：
  - 右下角：`EmotionResonanceWheelUI`（`1 微光 / 2 呼吸 / 3 清风 / 4 风翼`）
  - 底部居中偏左：`FairyDialoguePanel`（`960×156`，带 PlayMode FIFO 队列防覆盖，不撞轮盘）
  - 右上计时器下方：`EmbodiedMiniGameCard`（不遮挡中央主角、六边形光罩与灯柱）
  - `Esc` 暂停独立使用 `pauseLayer`，不会销毁或软锁第 IV 幕 `reflectionLayer`。
- **已验证物理统计**：`434` 树干 `CapsuleCollider`、`129` 岩崖/栈道/石阵碰撞体、`14` 摆动挂灯、`12` 湖面浮力水灯、`2` 螺旋上升气流区。
- **Asset 绑定**：`ArtCatalog.asset` 已将 `CompanionFlowerFairy` 绑定为 `PF_SM_FlowerFairy`（`Wing_L`/`Wing_R`）、`CharacterPlayer` 绑定为 `PF_M2_HeroPlayer`（无武器 + 持 `SM_ResonanceStaff` + `Hero_EmoReg.controller`）。

---

## 三、中期提交前待办（目标窗口：`2027-01-04` – `2027-01-11`）
1. **人工实机走查**：在 Unity 打开 `00_Bootstrap_Menu.unity` 点击 Play，完整体验一轮 Demo 闭环，补齐论文表 6-2 人工黑盒实测记录。
2. **自主降 AIGC 与排版**：对照 `docs/thesis/中期检查进展自评与核查简表.md`，亲自改写正文与**英文 Abstract**（防范 2026-11 升级的英文 AIGC 检测）；在 Word 中将 `docs/thesis/figures/` 下精选实机图插入第 5 章图位并刷新自动目录。
3. **后续 Phase 3**：按计划开展小范围真人前后测 PANAS 评估（严禁在未实测前填入虚构数据）。
4. **格子达上传**：补录过程指导记录、确认电子签名后于截止前上传。

---

## 四、关键验证报告与历史回溯指针
- M1 报告：`docs/visual/M1_SmallMagic美术与光效确认.md`
- M2 报告：`docs/visual/M2_完整物理与情绪魔法确认.md`
- M3 报告：`docs/visual/M3_主流程闭环与pstack验证报告.md`
- Q1–Q3 总验收：`docs/visual/Q1_Q3_主线任务与唯美UI验收报告.md`
- 一键自检命令：
  `powershell -ExecutionPolicy Bypass -File "E:\Uni-Emo-Reg_Sys\.agents\skills\verify-emoreg\scripts\verify_emoreg.ps1" -Action all -RunId "manual_check"`
- **深层历史会话 ID（仅在文档未覆盖细节时按需检索 transcript）**：`bb25abd5-75ed-47f3-bbb5-045c6b39aabc`
