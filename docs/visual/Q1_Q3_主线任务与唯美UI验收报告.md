# Q1–Q3 阶段验收报告：四幕主线任务、五套具身微游玩与唯美 2D 动漫化 UI 交互升级

> **阶段定位**：Wave Q1–Q3（五区开放世界 `05_OpenWorld_SylvaRealm` Gross 四幕主线任务链 + 五套零惩罚 `[E]` 具身微游玩 + 19 张 `AnimeSylva` 2D 美术资产与 4 表情透明花精灵立绘 + 全 10 屏动漫化 UI 改造与 6 组件 Genshin × Zelda 风格 HUD + `Q` 键寻路流光轨与 `Tab` 键羊皮卷旅途手记 + 双轨无压时长与 10 类扩展事件遥测 + `Control_FreeRoam` 严格对照组隔离 + `EmoRegValidationRunner` **`PASS=39, FAIL=0`** + Wave Q3 `pstack` 对抗审计 8 项实锤缺陷清零 → **`ZERO PROVEN DEFECTS`**）  
> **验证时间戳 (UTC)**：`2026-12-27T14:15:22Z`（`RunId: q3_pstack_proof`）  
> **证据包目录**：`E:\Uni-Emo-Reg_Sys\EmoRegUnity\BuildLogs\verify_emoreg_evidence\q3_pstack_proof\`  
> **纯 E 盘合规**：全部源码、2D 美术资源、Unity 批处理日志、30 张 GPU 实机截图（16 张 M1/M2 + 14 张 Q）与证据包严格落盘于 `E:\Uni-Emo-Reg_Sys\`，C 盘零项目残留文件。

---

## 一、四幕 Gross 过程模型主线任务链与严格对照组隔离

在 `Scripts/Quest/MainQuestData.cs` 与 `Scripts/Quest/MainQuestDirector.cs`（实现 `IRegulationKernel`）中，系统围绕 Gross 情绪调节过程模型（情境选择 → 情境修改 → 注意分配 → 认知改变 / 反应调节）为 4 条引导路径固化了 **4×4 共 16 幕程序修辞主线脚本**（`MainQuestCatalog.GetActsForPath`），并在 `Control_FreeRoam` 返回严格空数组以保障对照实验效度。

### 1. 四条引导路径 × 四幕主线任务总览

| 路径 ID / 生态分区 / 章节标题 | 第 I 幕（起） | 第 II 幕（承） | 第 III 幕（转） | 第 IV 幕（合 / 反思锚定） |
|---|---|---|---|---|
| **`Happy_Maintain`**<br>南区·晨曦花谷<br>《晨曦花谷 · 留住暖光》 | **初入花谷 · 拾光**<br>情境选择 / 注意分配<br>沿南区花径收集 5 枚晨光光种（`GatherMotes`） | **坡地远眺 · 定格美好**<br>注意分配 · 积极品尝<br>观景石台「美好定格」（`SavoringViewpoint`，3 处光圈） | **轻风共鸣 · 绽放**<br>情境修改 · 正向放大<br>过渡花圃 `[E]` 或 `3 清风` 唤起 360° 暖金花浪（`MeadowBloom`） | **记忆花灯 · 封存温暖**<br>认知改变 · 正向锚定<br>羊皮卷 3 选 1 封存温暖记忆（`ReflectionAnchor`） |
| **`Happy_CalmDown`**<br>西区·暮色湖畔<br>《暮色湖畔 · 静水调息》 | **步入暮色 · 听水**<br>情境选择 · 减缓唤醒<br>轻触湖岸风铃灯，放慢步调听水声 | **湖面浮灯 · 轻放**<br>情境修改 · 注意下沉<br>木栈道 3 处放灯点轻放祈愿莲灯（`LakeLanternRelease`） | **栈道息语 · 共鸣呼吸**<br>反应调节 · 节律呼吸<br>栈道尽头完成 4 轮 `4-2-4` 节律呼吸（`PacedBreathSync`） | **静夜回望 · 安驻**<br>认知改变 · 静息锚定<br>羊皮卷 3 选 1 记录身体安稳信号（`ReflectionAnchor`） |
| **`Sad_ToCalm`**<br>北区·雨雾深林<br>《雨雾深林 · 渐归清朗》 | **撑伞入林 · 接纳**<br>情境选择 · 非评判接纳<br>点亮林口陪伴石灯，温和开启旅程 | **清风散雾 · 开阔**<br>情境修改 · 舒缓视野<br>沿林道 `[E]`/点击/`3 清风` 温和驱散 6 团柔雾（`FogClear`） | **苔藓石阵 · 感官着陆**<br>注意分配 · 感官着陆<br>静心石阵完成 3 处感官着陆节点（`SensoryGrounding`） | **晴光小憩 · 安放**<br>认知改变 · 自我关怀<br>羊皮卷 3 选 1 留下一句善待此刻自己的话（`ReflectionAnchor`） |
| **`Sad_ToPositive`**<br>东区·萤火幽谷<br>《萤火幽谷 · 循光破晓》 | **星夜同行 · 微光**<br>情境选择 · 温暖陪伴<br>点亮第一座幽暗石灯，唤起萤火伴飞 | **回声灯序 · 唤醒**<br>行为激活 · 温和挑战<br>零惩罚音阶示范唤醒 3 座回声灯柱（`EchoSequence`） | **循光拾萤 · 蓄能**<br>正向反馈 · 能量积聚<br>沿发光步道收集 4 枚破晓萤火（`GatherMotes`） | **破晓观景 · 微行动**<br>认知重评 · 行动迁移<br>日出观景崖放飞希望灯并选定离开后微行动（`ReflectionAnchor`） |

### 2. `Control_FreeRoam` 对照组严格实验隔离
- **任务与 UI 层隔离**：`MainQuestCatalog.GetActsForPath(Control_FreeRoam)` 严格返回 `0` 幕，`MainQuestDirector.IsControlMode == true`、`HasActiveTarget == false`，不生成任何任务道具、章节横幅、花精灵对白、3D 路标菱形、罗盘指针或 `[Q]` 寻路光轨；`JourneyJournalModal` 严格拒绝打开；HUD 仅展示极简 `自由探索对照组` 角标、参考计时与中性操作提示（`WASD / 右键拖动 / Esc`）。
- **魔法与轮盘层隔离（Q3 `pstack` 缺陷 #1 修复）**：`RegulationStageController.StartStage()` 在 `isControl == true` 时跳过 `BindOpenWorldMagicAndWheel`，强制保持 `EmotionResonanceWheelUI == null` 与 `EmotionMagicController` 隔离禁用，杜绝对照组被试误触「2 呼吸」结界污染实验对照基线；实时场景回归断言 `wheelNull=True, magicIso=True, journalBlocked=True, qdCtrl=True` 全部通过。

---

## 二、五套零惩罚 `[E]` 具身微游玩系统

全部 5 套具身微游玩位于 `EmoRegUnity\Assets\_Project\Scripts\Quest\MiniGames\`，严格遵循“**零失败惩罚、零焦虑倒计时、`[E]` 键与鼠标左键全兼容、无锁光标、退出平稳归还相机与移动控制**”原则，且支持与情绪共鸣魔法自然协同：

| 微游玩组件 | 归属路径与幕次 | 核心具身机制与场景联动 | 遥测事件类型 |
|---|---|---|---|
| `SavoringViewpointMiniGame.cs` | `Happy_Maintain` 第 II 幕（晨曦花谷） | 登上观景石台按 `[E]` 启动 15 s 温和环景，主动轻点 **3 处发光聚焦环**（阳光叶梢 / 盛开野花 / 远处大树）定格此刻美好，结束平稳恢复镜位 | `minigame_savor_pick` |
| `LakeLanternReleaseMiniGame.cs` | `Happy_CalmDown` 第 II 幕（暮色湖畔） | 沿木栈道两侧走近 **3 处放灯点**按 `[E]` 或点击，将 `LakeFloatingLantern` 莲花祈愿灯轻推入 `y = 12.6 m` 暮色湖面并触发扩散水波涟漪 | `minigame_lantern_release` |
| `PacedBreathSyncMiniGame.cs` | `Happy_CalmDown` 第 III 幕（暮色湖畔） | 完成 **4 轮 `4-2-4` 节律呼吸**（吸 4 s / 停 2 s / 呼 4 s），同步驱动 `EmotionResonanceVfxRig` 六边形蜂巢结界、`FlowerFairyController` 双翼开合与 `Frame_BreathArc` 呼吸节律环；支持按住 `Space`/左键触发柔和同步涟漪，不按亦温和领衔不判失败 | `minigame_breath_sync` |
| `SensoryGroundingMiniGame.cs` | `Sad_ToCalm` 第 III 幕（雨雾深林） | 抵达苔藓石阵后在无遮挡开阔空间依次轻点 **3 处三色感官着陆节点**（青蓝·听雨声渐止 / 暖金·看光束落叶 / 翠绿·感脚下青苔），温和打断负性反刍 | `minigame_grounding_focus` |
| `EchoSequenceMiniGame.cs` | `Sad_ToPositive` 第 II 幕（萤火幽谷） | 3 座回声灯柱以递增柔和音阶自动亮光示范，支持靠近按 `[E]`、鼠标点击或施放 `1 微光` 依次点亮；点错零惩罚仅温和重播示范，唤醒后加速深靛星夜向玫瑰金破晓渐变 | `minigame_echo_sequence` |

---

## 三、2D 动漫花精灵立绘与 19 张 `AnimeSylva` 描金美术资产

全部 19 张 2D 美术资产严格生成并存放于 `E:\Uni-Emo-Reg_Sys\EmoRegUnity\Assets\_Project\Resources\EmoReg\AnimeSylva\`，由 `assets_src/ui/generate_anime_ui_assets.py`（2× 超采样解析 SDF 与植物描金纹理生成器）与 `assets_src/ui/process_fairy_portraits.py`（四边漫水填充 + 线稿封闭空腔抠图 + 白边去晕染 + 统一半身裁切 + 预乘 LANCZOS 缩放）生成，并由 `Q2QuestUiCaptureBuilder.cs` 统一配置为无压缩 Single `Sprite`（`alphaIsTransparency=true`, `mipmapEnabled=false`, `FullRect`）与精细 9-Slice 边界。

| 目录与分类 | 数量 | 资产清单与规格参数 | 质检结论 |
|---|---:|---|---|
| **`Portraits/`**<br>4 表情 2D 动漫花精灵立绘 | 4 | `Fairy_Smile.png` (512×512, 294.1 KB)、`Fairy_Calm.png` (512×512, 302.5 KB)、`Fairy_Empathy.png` (512×512, 305.4 KB)、`Fairy_Celebrate.png` (512×512, 316.3 KB) | 内置图像生成 + 透明通道精抠；叠放 `#122421` 深翠玻璃底色零白边/零颈发残留背景，透明蝶翼与眼神光 100% 完整，4 表情构图严格对齐 |
| **`Frames/`**<br>Genshin × Zelda 描金画框 | 6 | `Frame_ParchmentCard.png` (512×512, 9-Slice `72/72/72/72` @ 160 PPU)、`Frame_EmeraldGlass.png` (256×256, 9-Slice `40/40/40/40` @ 180 PPU)、`Frame_ChapterBanner.png` (1024×160)、`Frame_InteractPill.png` (512×112, 9-Slice `64/24/64/24` @ 200 PPU)、`Frame_DialogueBox.png` (1024×256, 9-Slice `72/56/72/56` @ 160 PPU)、`Frame_BreathArc.png` (512×512) | 4 项 9-Slice 描金四角拉伸零畸变；羊皮卷 `#F6F4E8` 与深翠玻璃 `#122421` 色彩对比克制温润 |
| **`Icons/`**<br>任务节点与四区生态印记 | 9 | `Icon_WaypointDiamond`、`Icon_QuestNodeDone`、`Icon_QuestNodeActive`、`Icon_QuestNodePending`、`Icon_CompassTick`（5 枚导航/状态图标）+ `Icon_SealDawn`、`Icon_SealDusk`、`Icon_SealRain`、`Icon_SealFirefly`（4 枚生态区金色印记） | 全部 `256×256`（`Icon_CompassTick` 为 `128×128`）RGBA 透明 PNG，Unity Sprite 实机加载 19/19 通过 |

配套 C# 主题库 `Scripts/UI/SylvaAnimeTheme.cs` 统一提供色板常量（`DeepGlass`、`Parchment`、`ParchmentInset`、`CelestialGold`、`DewCyan`、`MeadowEmerald`、`Ink`、`MutedInk`、`SoftRoseBg`、`SoftRoseText`）及 `GetFairyPortrait`、`GetFrame`、`GetIcon`、`GetPathSeal`、`CreateOrnatePanel`、`CreateAnimeButton` 接口，并自带程序兜底容错。

---

## 四、六大局内 HUD/寻路组件、全 10 屏 `AnimeSylva` 改造与零豆腐块核验

### 1. 局内 6 组件 Genshin × Zelda 风格 HUD 与寻路手记体系
1. **左上角主线追踪卡（`AnimeQuestHudController`）**：`Frame_EmeraldGlass` 半透明深翠玻璃卡片 + 四幕星链进度点 + 当前 Gross 阶段标签 + 可直接点击的 `[Q] 寻路光轨` 与 `[Tab] 旅途手记` 胶囊按钮。
2. **顶部中央罗盘条**：`N / NE / E / SE / S / SW / W / NW` 刻度条随主相机偏航实时滑动，居中悬浮当前目标方向菱形图标（`Icon_WaypointDiamond`）。
3. **3D 世界空间路标菱形 + `[Q]` 键贴地流光寻路轨（`WorldWayfindingGuide`）+ 花精灵领航（`FlowerFairyController.LeadTowardBriefly`）**：3D 路标实时投影目标距离（如 `31 m`）并自动边缘钳制避开右下轮盘区；按下 `[Q]` 立即在地形与木栈道表面铺开双层金青流光 `LineRenderer`（36 采样段 + 10 颗流动星屑），同时触发花精灵切入 `LeadWayfinding` 模式飞至前方 3.5–5.0 m 轻舞引路，并在对话框显示方向提示。
4. **中下 `[E]` 交互胶囊 + 右上停靠微游玩进度卡**：`OrnateInteractPill`（`520×54`, 46 px 左右留白避开四角菱形）与 `EmbodiedMiniGameCard`（停靠右上计时区下方 `(-28, -152)`，高出右下 `EmotionResonanceWheelUI` 逾 300 px，100% 敞开中央 3D 主角/蜂巢结界/灯柱视野，呼吸模式内嵌 `Frame_BreathArc` 节律环）。
5. **中上章节过渡横幅（`ChapterTransitionBanner`）**：`820×156` 羽化深翠丝带横幅，幕次标题与 Gross 标签严格落于暗翠主带内（零顶莲花/亮天空碰撞）。
6. **右上角温柔参考计时与后测邀请按钮**：无压计时提示，待满足双轨条件后渐显可点击的「进入后测」柔和金框按钮。
- **独立对话与手记组件**：
  - `FairyDialoguePanel.cs`：位于中左下（`960×156`，`x: 370..1330`，与右下 `EmotionResonanceWheelUI` `x: 1560..1920` 严格零重叠），左侧探出 `216×216` 2D 动漫花精灵立绘，内置 PlayMode FIFO 对话队列防止第 I–III 幕结语被下一幕开场瞬间覆盖。
  - `JourneyJournalModal.cs`：`[Tab]` 键呼出精美羊皮卷手记（`Frame_ParchmentCard`），集成四区生态印记、四幕节点图标（Done/Active/Pending）、Gross 心理学通俗科普与花精灵陪伴语录，并同步记录 `journal_toggle` 遥测。

### 2. 全 10 屏 `AnimeSylva` 统一改造与 `SimHei SDF` 零豆腐块验证
- `AppUiManager.cs` 完成全部 10 个状态页面（`MainHub`、`FormalSetup`、`DemoSetup`、`Records`、`Recognition`、`PanasPre`、`RouteSelection`、`RegulationPlay`、`PanasPost`、`Result`）与独立分层弹窗（`PauseModalLayer` 与 `ReflectionModalLayer` 分离，彻底根治第 IV 幕反思期间按 `Esc` 导致的移动软锁）的 `AnimeSylva` 视觉统一：`MainHub`/`Recognition`/`Result` 嵌入对应表情 2D 花精灵立绘，`RouteSelection` 展示四区金色生态印记。
- **`PanasPre` / `PanasPost` 学术测量严谨性 100% 保留**：沿用 `4 页 × 5 题` 羊皮卷清晰排版、高对比 1–5 评分按钮、4 星分页进度轨及 `SoftRoseBg`/`SoftRoseText` 漏答拦截高亮，零多余花哨动画干扰被试作答。
- **`SimHei SDF` 零豆腐块验证**：在 Wave Q2 Pass 1 自检捕获 `simhei.ttf` 缺失 `✦`/`‹`/`›` 装饰符并统一替换为 `◆`/`←`/`→` 后，`EmoRegValidationRunner` 对全部 **56 个 TMP 组件**开展源 TTF 字形表全量扫描，结果 **`0 缺字豆腐块`**，且 14 张 1080p 截图经逐帧肉眼复核无一处方块乱码。

---

## 五、双轨无压时长、键位协同与 10 类新增 `events.csv` 遥测

- **双轨无压时长控制（`RouteConfig` + `MainQuestDirector` + `RegulationStageController`）**：
  - 全部 5 份 `Route_*.asset` 更新为 `formalDurationSeconds = 360 s`（原 `180 s`）、`demoDurationSeconds = 120 s`（原 `60 s`）。
  - **Formal 正式模式**：设定 **`180 s` 最低保障时长 / `360 s` 推荐目标时长 / `480 s` 硬上限**——即使在 `100 s` 时已完成全部 4 幕，也不弹出后测邀请，避免过早仓促离场；满 `180 s` 且 4 幕完成后解锁右上角温柔「进入后测」按钮，允许被试按自身舒适节奏停留至最晚 `480 s` 后平顺转入 `PanasPost`（严禁在 180 s 强行切屏）。
  - **Demo 答辩模式**：随时开放即刻进入后测，且严格维持零写入正式目录。
- **键位释放与魔法协同**：`EmotionMagicController` 释放 `Q` 与 `Tab` 键位专供主线寻路与旅途手记（保留 `1`–`4`、鼠标点选、`R` 快捷施法与 `X` 切换），通过 `SetMainQuestDirector` 实现 `1 微光` 牵引光种/灯柱、`2 呼吸` 同步蜂巢结界、`3 清风` 联动驱雾/绽放花浪。
- **10 类新增行为遥测（严守三表 CSV 架构不漂移）**：
  - `sessions.csv` 严格保持 **27 列 UTF-8 BOM** 零结构变更；`panas_items.csv` 保持每会话 40 行。
  - 新增 10 类细粒度主线与微游玩事件全部规范写入 `events.csv`：`quest_act_start`、`quest_act_complete`、`wayfinding_pulse`、`minigame_savor_pick`、`minigame_lantern_release`、`minigame_breath_sync`、`minigame_grounding_focus`、`minigame_echo_sequence`、`fairy_dialogue`、`journal_toggle`（自动化回归校验 10/10 全部命中，Demo 零写入隔离 100% 有效）。

---

## 六、14 张 `1920×1080` GPU 验收截图清单（总计 30 张 = 16 M1/M2 + 14 Q）

全部 14 张 Q1–Q3 实机截图均由 `Q2QuestUiCaptureBuilder.ConfigureAndCaptureAll14Batch` 在有 GPU 环境下经 `MSAA 4x + ScreenSpaceCamera` 渲染输出（未修改 `05_OpenWorld_SylvaRealm.unity` 原始场景），并已纳入 `verify-emoreg` 的 30 张全量清单校验（`total_shots=30, bad_shots=0`）：

| 编号 | 截图文件与链接（`1920×1080`） | 文件大小 | 核心验收画面与视觉要点 |
|---:|---|---:|---|
| Q_01 | [Q_01_main_hub_anime.png](./screenshots/Q/Q_01_main_hub_anime.png) | 2,533 KB | `MainHub` 唯美主界面：羊皮卷描金卡 + 2D `Fairy_Smile` 透明立绘 + 3D 晨曦背景 |
| Q_02 | [Q_02_recognition_fairy.png](./screenshots/Q/Q_02_recognition_fairy.png) | 2,660 KB | `Recognition` 情绪识别页：单行 `林间花精灵 · 晨曦引路者` + 透明立绘零白边 |
| Q_03 | [Q_03_panas_parchment_missing.png](./screenshots/Q/Q_03_panas_parchment_missing.png) | 2,069 KB | `PanasPre` 羊皮卷 4×5 量表页：`SoftRoseBg` 漏答拦截高亮清晰无干扰 |
| Q_04 | [Q_04_route_selection_seals.png](./screenshots/Q/Q_04_route_selection_seals.png) | 2,444 KB | `RouteSelection` 路径选择页：四区生态金色印记与推荐路径高亮、`360 s` 时长标示 |
| Q_05 | [Q_05_result_report_parchment.png](./screenshots/Q/Q_05_result_report_parchment.png) | 2,297 KB | `Result` 羊皮卷结果解读页：PA/NA 前后测对比、非诊断声明与 Demo 零落盘提示 |
| Q_06 | [Q_06_dawn_quest_hud_wayfinding.png](./screenshots/Q/Q_06_dawn_quest_hud_wayfinding.png) | 3,970 KB | 晨曦花谷局内完整 HUD：完整 3D 主角/法杖、金青 `[Q]` 寻路轨、花精灵、`31 m` 3D 菱形、对话框与右下轮盘零重叠 |
| Q_07 | [Q_07_chapter_banner_dialogue.png](./screenshots/Q/Q_07_chapter_banner_dialogue.png) | 3,729 KB | 章节过渡横幅（`820×156`）文字严落暗翠主带 + 花精灵 2D 对话框联动呈现 |
| Q_08 | [Q_08_minigame_savoring_viewpoint.png](./screenshots/Q/Q_08_minigame_savoring_viewpoint.png) | 4,128 KB | 微游玩 1「美好定格」：3 处发光聚焦环完整敞露，进度卡右上停靠无遮挡 |
| Q_09 | [Q_09_minigame_lake_lanterns.png](./screenshots/Q/Q_09_minigame_lake_lanterns.png) | 2,568 KB | 微游玩 2「轻放祈愿灯」：暮色湖畔木栈道莲花水灯轻放 + `[E]` 交互胶囊清晰可见 |
| Q_10 | [Q_10_minigame_breath_sync_dome.png](./screenshots/Q/Q_10_minigame_breath_sync_dome.png) | 2,788 KB | 微游玩 3「节律呼吸共鸣」：六边形蜂巢结界 + 地面符文阵 + 右上 `Frame_BreathArc` 呼吸环全貌无遮挡 |
| Q_11 | [Q_11_minigame_sensory_grounding.png](./screenshots/Q/Q_11_minigame_sensory_grounding.png) | 3,167 KB | 微游玩 4「此刻感官着陆」：雨雾深林青/金/翠三色感官节点避开岩石与木灯柱清晰悬停 |
| Q_12 | [Q_12_minigame_echo_sequence.png](./screenshots/Q/Q_12_minigame_echo_sequence.png) | 3,367 KB | 微游玩 5「回声灯序」：3 座回声灯柱完整呈现，`520×54` `[E]` 胶囊避开描金角菱形 |
| Q_13 | [Q_13_journey_journal_modal.png](./screenshots/Q/Q_13_journey_journal_modal.png) | 2,055 KB | `[Tab]` 羊皮卷「旅途手记」弹窗：四幕 Gross 阶段时间轴、印记与心理学科普 |
| Q_14 | [Q_14_control_freeroam_isolation.png](./screenshots/Q/Q_14_control_freeroam_isolation.png) | 3,614 KB | `Control_FreeRoam` 对照组纯洁度验真：仅保留极简角标与计时，零任务/零轮盘/零寻路/零对白 |

---

## 七、Wave Q3 `pstack` 对抗审计、39/39 回归与 `verify-emoreg` 证据包

Wave Q3 独立对抗验证节点（`quest-qa-verifier`）在**未修改任何业务代码**的前提下，对运行时 C# 源码流、Unity 批处理日志与全部 14 张截图执行了对抗审查（`interrogate` + `prove-it-works`），首轮精准揪出 **8 项实锤缺陷**（4 项运行时 Bug + 4 项视觉/布局/3D 穿模缺陷，记录于看板 `#41`）。各模块作者按归属并行修复并经 Pass 5 重采图与新增回归断言守卫后（`#42`–`#44`），终审复核结论为 **`ZERO PROVEN DEFECTS`**（`#45`）：

| 编号 | 缺陷类别 | 首轮实锤问题（`#41`） | 修复方案与回归守卫（`#42`–`#44`） | 终审结论（`#45`） |
|---:|---|---|---|---|
| 1 | 严重（运行时） | `Control_FreeRoam` 在 PlayMode 中仍绑定 `EmotionMagicController` 与 `EmotionResonanceWheelUI`，对照组可误开 4-2-4 呼吸结界 | `RegulationStageController` 在 `isControl` 时跳过魔法/轮盘绑定并强制隔离；`EmoRegValidationRunner` 新增实时 OpenWorld Control 舞台断言（`wheelNull=True, magicIso=True`） | **已修复并实测通过** |
| 2 | 严重（运行时） | 第 IV 幕反思弹窗开启时按 `Esc` 呼出暂停菜单会销毁反思卡且不回调 `onPick`，导致 `reflectionModalOpen` 永久锁死操控 | `AppUiManager` 拆分独立 `PauseModalLayer` 与 `ReflectionModalLayer`，暂停期间仅临时隐藏反思卡，恢复时原样还原 | **已修复并实测通过** |
| 3 | 中高（运行时） | 开放世界按 `[Q]` 触发寻路脉冲时方向引导语被 `AnimeQuestHudController.HandleWayfindingPulse` 静默丢弃 | 在 `HandleWayfindingPulse` 中将 `hintLine` 推送至 `FairyDialoguePanel.ShowDialogue` 显示 6.5 s | **已修复并实测通过** |
| 4 | 中（运行时） | 第 I–III 幕结语与下一幕开场同帧调用 `ShowDialogue`，PlayMode 下结语 0 ms 被覆盖 | `FairyDialoguePanel` 新增 PlayMode 轻量 FIFO 队列按序自动/点击推进，保持 EditMode 预览即时生效 | **已修复并实测通过** |
| 5 | 中高（视觉/布局） | `Q_07` 章节横幅 `680×114` 顶底文字与描金莲花/亮天空碰撞；`Q_02` 说话人标题尾字孤行换行 | 横幅扩至 `820×156` 并将三行文案严格居中收束于深翠丝带内；`FairyWelcomeCol` 加宽避免“者”字折行 | **已修复并视觉验收** |
| 6 | 高（视觉/布局） | `Q_08/10/11/12` 中下方 `EmbodiedMiniGameCard` 遮挡中央主角、蜂巢呼吸结界、回声灯柱 #1 与聚焦环；`Q_12` `[E]` 胶囊文本撞描金角 | `EmbodiedMiniGameCard` 迁至右上计时区下方 `(-28, -152)` 彻底敞开中央 3D 视口；`OrnateInteractPill` 扩至 `520×54`（46 px H-pad） | **已修复并视觉验收** |
| 7 | 中高（3D 穿模） | `Q_11` 雨雾深林 `SensoryGroundingMiniGame` 听雨节点穿插左岩石、青苔节点被木灯柱竖直劈穿 | 调整两节点坐标至开阔石阵空气中（`ground_rain_sound` 抬高至岩顶上方、`ground_moss_feet` 右移避开灯柱），三色球体清晰无穿模 | **已修复并视觉验收** |
| 8 | 中（构图+回归） | `Q_06` 主角被下方对话框遮挡大半且 32 m 远距误显 `[E]` 胶囊；缺 Control 实时舞台回归断言 | 优化 `Q_06` 机位使完整主角与法杖立于对话框上方并隐藏远距 `[E]` 胶囊；`EmoRegValidationRunner` 补齐 Control 实时舞台断言 | **已修复并实测通过** |

### 项目级技能 `verify-emoreg` 升级与 `q3_pstack_proof` 实机证据包
- **技能更新（8 文件）**：更新 `.agents/skills/verify-emoreg/SKILL.md`、`scripts/verify_emoreg.ps1`（新增 19 张 `AnimeSylva` PNG 检查、30 张全量 1080p 截图校验、`PASS>=39, FAIL=0` 断言、真实 Missing Script 取证及可选 `-IncludeQCapture` 开关）、`features/README.md`、`features/02_open_world_biomes_and_magic.md`，并新增 `features/05_main_quest_minigames_and_anime_ui.md`。
- **一键实机验真命令**：
  ```powershell
  powershell -ExecutionPolicy Bypass -File "E:\Uni-Emo-Reg_Sys\.agents\skills\verify-emoreg\scripts\verify_emoreg.ps1" -Action all -RunId "q3_pstack_proof"
  ```
- **实机验真结果**：返回码 `0`；Doctor 预检 **`11 / 11 PASS`**；Unity `6000.3.23f1` 批处理回归 **`PASS=39, FAIL=0`**（`=== 最终结论：ALL CHECKS PASSED (0 failures) ===`）；日志取证 `BlockingMatchCount = 0`；截图清单 `total_shots = 30`（16 M1/M2 + 14 Q），`bad_shots = 0`；临时目录清理干净（`SCRATCH_EXISTS = False`）；完整 6 份持久化证据文件保存于 `E:\Uni-Emo-Reg_Sys\EmoRegUnity\BuildLogs\verify_emoreg_evidence\q3_pstack_proof\`：
  1. `doctor.json`（2,540 B，11/11 PASS）
  2. `unity_batchmode.log`（62,028 B，完整 Unity 6000.3.23f1 批处理日志）
  3. `emoreguni_validation_report.txt`（6,901 B，`PASS=39, FAIL=0`）
  4. `log_forensics.txt`（367 B，`BlockingMatchCount: 0`）
  5. `screenshot_manifest.json`（19,307 B，30 张 1920×1080 截图尺寸与 SHA-256 校验清单）
  6. `summary.md`（817 B，验真总览摘要）
