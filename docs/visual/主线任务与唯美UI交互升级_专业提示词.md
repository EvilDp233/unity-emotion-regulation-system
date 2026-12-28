# 《基于 Unity 的情绪交互调控场景设计与实现》
# 主线任务链 × 唯美 2D 动漫化 UI × 具身情绪微游玩 — 专业制作提示词与技术规格书

> **文档定位**：本规格书基于已完成并通过 `pstack` 独立验证（`PASS=29, FAIL=0`、`ZERO PROVEN DEFECTS`）的 `05_OpenWorld_SylvaRealm.unity` 开放世界工程，完整固化 `/reframe` 专家架构重构与 `/grill-me` 全部 4 大确认决策，作为接下来 **Q1 → Q2 → Q3** 三个冲刺的唯一技术执行蓝图与主控提示词。  
> **核心导向**：**学术性为主，游玩性为辅**——以程序修辞（Procedural Rhetoric）驱动 **5–8 分钟** 短时情绪微干预（Brief Micro-Intervention），严守华南师范大学软件工程毕设开题方向：**无战斗、无血量、无跌落死亡、无失败惩罚、光标常显、`Esc` 随时暂停退出**；不破坏既有 `00–04` 独立场景、PANAS 20 题前/后测、`sessions.csv`（27 列）/`panas_items.csv` 结构及 `Formal/Demo` 目录隔离；**全部新产出严格落盘 E 盘** `E:\Uni-Emo-Reg_Sys\`。

---

## 一、现状差距诊断与 4 大已锁定设计决策

| 维度 | 当前 M3 现状 | 对标《原神》×《塞尔达》× 旧 Codex 原型差距 | 本轮已锁定方案（`/grill-me` 决策结果） |
|---|---|---|---|
| **主线任务结构** | 单路径仅运行 1 个单一 `IRegulationKernel`，缺少起承转合的章节主线感 | 对比旧 Codex 原型 `ForestAdventureDirector.cs`，缺少多幕推进与情感弧线 | **分支 1（已锁定）**：每条调节路径专属 **4 幕情感递进主线**（约 5–7 分钟，逐幕映射 Gross 过程模型：情境进入 → 注意/感官介入 → 核心调节 → 温暖锚点收束 → PANAS 后测） |
| **按 `E` 具身微游玩** | 拾光/驱雾/呼吸/点灯交互偏单薄，缺乏沉浸式互动反馈 | 未充分体现“通过游戏过程本身改善情绪体验”（程序修辞） | **分支 2（已锁定）**：**轻量具身共鸣微游玩**（晨曦花谷「美好定格」、暮色湖畔「轻放祈愿灯 + 节律呼吸共鸣」、雨雾深林「驱雾 + 此刻感官着陆」、萤火幽谷「回声灯序唤醒 + 破晓微行动」；零失败惩罚，只给温和正反馈） |
| **UI 美术与寻路** | `AppUiManager.cs` 为纯色矩形框；缺少指南针、3D 路标、`Q` 光轨、`Tab` 手记与 2D 花精灵立绘 | 与“原神/塞尔达式唯美精致、偏 2D 动漫化任务 UI”差距明显 | **分支 3（已锁定）**：**全链路唯美 2D 动漫化统一升级**——局内 6 大任务/寻路/立绘对话 HUD + 专属 2D 动漫花精灵 4 表情半身立绘与描金纹饰贴图 + 同步美化主界面/识别/PANAS 4×5 量表/路线选择/结果报告/记录页 |
| **时长控制与对照隔离** | 固定计时器收尾；缺少每幕微游玩细粒度事件 | 易造成任务提前做完却干等，或对照组被主线 UI 污染 | **分支 4（已锁定）**：**双轨无压节奏**（正式模式目标 `360s`；4 幕完成且满 `180s` 后花精灵温柔邀请随时进后测；`480s` 上限平稳自动收官；答辩模式保留随时进后测）+ **严格对照组隔离**（隐藏主线、寻路光轨与微游玩）+ **`events.csv` 细粒度步骤遥测**（`sessions.csv` 27 列完全不变） |

---

## 二、总控专业提示词（Master Prompt — 可直接复用 / 驱动执行）

```markdown
[ROLE & GOAL]
你是资深游戏系统策划（Narrative & Quest Designer）、2D 动漫风格游戏 UI/UX 美术总监与 Unity 6 (URP 17) 交互工程架构师。
你的任务是在已通过验证的 Unity 6000.3.23f1 + URP 17.3.0 开放世界项目 `05_OpenWorld_SylvaRealm.unity`（400m×400m 五区连续开放世界）及全流程 `00_Bootstrap_Menu` 之上，构建一套**程序修辞驱动的 5–8 分钟短时情绪微干预主线任务系统 + 全链路《原神》/《塞尔达》融合唯美 2D 动漫化 UI 与空间寻路（Wayfinding）体系 + 按 E 触发的四路径专属轻量具身微游玩**。
项目定位为华南师范大学软件工程本科毕业设计——**学术性为主，游玩性为辅**；一切美学与交互设计必须服务于 Gross 情绪调节过程模型、生态瞬时评估（EMA / PANAS 20 题）与无压情绪改善体验，绝不引入战斗、血条、得分排名、失败惩罚或时间压迫。

[ACADEMIC & THEORETICAL ANCHORS]
1. Procedural Rhetoric（程序修辞）：用交互规则与世界回响本身传达心理调节机制，而非说教式长文字。
2. Process Model of Emotion Regulation（Gross 五阶段）：每条路径的 4 幕主线严格对应「情境进入 → 注意分配/情境修改 → 核心调节/反应调节 → 认知改变与正向锚定」。
3. Evidence-Inspired Micro-Interventions：
   - Happy_Maintain（晨曦花谷）↔ Savoring（积极情绪品尝与记忆编码）
   - Happy_CalmDown（暮色湖畔）↔ Embodied Paced Breathing（~6 次/分钟慢节奏 4-2-4 呼吸）
   - Sad_ToCalm（雨雾深林）↔ Sensory Grounding（感官着陆打断情绪反刍）
   - Sad_ToPositive（萤火幽谷）↔ Behavioral Activation & Cognitive Reappraisal（行为激活与温柔微行动）
4. Hybrid Wayfinding & UI Taxonomy：融合 Diegetic（花精灵领飞、地面流光风痕）、Spatial（3D 菱形距离路标）、以及低认知负荷的唯美 2D Non-Diegetic HUD（左上描金任务栏、正上地标指南针、底部 2D 动漫花精灵立绘对话框、`Tab` 羊皮卷旅途手记）。

[2D ANIME UI ART DIRECTION & PALETTE]
Style Keywords: Genshin Impact inspired ornate parchment-and-emerald UI, Zelda Breath of the Wild airy minimalist wayfinding, delicate botanical gold filigree, frosted sage-emerald translucent glass, warm ivory linen cards, luminous pale-gold & dew-cyan active highlights, soft pastel anime flower fairy half-body portrait (4 expressions), crisp SimHei SDF Chinese typography, Contextual HUD auto-fade, zero mobile-RPG clutter.
Core UI Palette:
- Deep Botanical Glass (HUD 背景): #122421 (alpha 0.78–0.86)
- Frosted Warm Parchment (量表/手记/对话纸底): #F6F4E8 (alpha 0.96)
- Aged Celestial Gold (描金边框/菱形印章/主线星标): #E3C47D
- Luminous Dew Cyan (激活/寻路光流/呼吸共鸣): #5AE6EE
- Meadow Emerald Accent (主按钮/正反馈进度): #2A7A63
- Ink Primary / Muted Ink: #1B3635 / #51665C
- Soft Rose Alert (漏答高亮，温和不刺眼): #F0C9C4 / #A83B35

[STRICT ENGINEERING & ACADEMIC REDLINES]
1. Zero Breaking Changes: 保持 `00_Bootstrap_Menu` ~ `04_Sad_FireflyGorge` 场景可用；保持 `sessions.csv`（27 列 UTF-8 BOM）、`panas_items.csv`、`events.csv` 字段头与 `Formal/Demo` 严格隔离；所有新增过程埋点仅写入 `events.csv` 的 `event_type/target_id/detail`。
2. Experimental Control Isolation: 当分组为 `Control_FreeRoam` 时，彻底隐藏主线任务栏、指南针、3D 路标、`Q` 光轨与微游玩机关，仅保留自由漫游与极简环境提示，保障论文第 6 章对照实验效度。
3. Zero-Stress Accessibility: 全程 `Cursor.lockState = CursorLockMode.None; Cursor.visible = true`；`Esc` 随时暂停/安全退出；所有 `E` 键微游玩均支持鼠标点击替代且零失败/零扣分；对话、呼吸与观景阶段自动柔和淡出非必要 HUD。
4. Pure E-Drive & Verification: 所有新增脚本、2D 立绘/纹饰贴图、配置资产、日志与截图严格落盘 `E:\Uni-Emo-Reg_Sys\`；每冲刺必须通过 Unity 6000.3.23f1 GPU 实机 1920×1080 多视角截图自检（0 编译错误、0 缺字豆腐块、0 HUD 与右下轮盘重叠）并通过 `verify-emoreg` / `pstack` 复核。
```

---

## 三、四路径专属 4 幕主线任务链 × Gross 映射 × 按 `E` 具身微游玩规格

> **开放世界坐标基准**（`05_OpenWorld_SylvaRealm.unity`，`WaterLevel = 12.6m`，所有机关生成必须通过 `terrain.SampleHeight` 或木栈道甲板高程贴合地表）：  
> 与现有 `1 微光 / 2 呼吸 / 3 清风 / 4 风翼` 情绪共鸣轮盘**深度协同**，玩家既可靠近按 `E` 互动，也可配合轮盘技能加速共鸣，但绝不强迫依赖复杂连招。

### 3.1 `Happy_Maintain` · 晨曦花谷（高兴 → 维持积极情绪 · *Savoring*）
- **起点锚点**：南区晨曦花谷花径 `(198, y, 118)`，面向中央大树与花谷坡地；
- **预期时长**：5–6.5 分钟；**PANAS 重点观测**：PA 高位维持。

| 幕次 | 章节标题 | 对应 Gross 阶段 | 空间目标与引导指令（`Q` 召唤光轨） | 按 `E` 具身微游玩与世界反馈 | 花精灵 2D 表情与对话锚点 |
|---|---|---|---|---|---|
| **I** | 初入花谷 · 拾光 | 情境选择 / 注意分配 | 沿南区花径收集 **5 枚晨光光种**（亦可用 `1 微光` 牵引） | 靠近按 `E` 收入，光种化作金粉环绕角色，微风花瓣粒子略增 | `Fairy_Smile`：温柔邀约留意花谷光影与清风 |
| **II** | 坡地远眺 · 定格美好 | 注意分配（*Savoring*） | 沿花径登上观景石台 `(196, y, 92)` | 按 `E` 启动 **「美好定格」**：15s 柔光慢环景中，画面浮现 3 个可点选光圈（阳光叶梢 / 盛开野花 / 远处大树），点选即定格一瞬金光涟漪并记录感官锚点（可选顺手体验 `4 风翼` 滑翔坡道） | `Fairy_Celebrate`：赞叹“把这一刻的小确幸存进眼底” |
| **III** | 轻风共鸣 · 绽放 | 情境修改（正向放大） | 前往中央草甸过渡花圃 `(198, y, 134)` | 按 `E`（或施放 `3 清风驱雾波`）唤起一阵 **360° 暖金花海草浪**，催开沿途星点野花并弹出柔和光瓣雨 | `Fairy_Smile`：鼓励感受身体跟着花浪轻盈起来 |
| **IV** | 记忆花灯 · 封存温暖 | 认知改变（正向锚定） | 前往记忆花灯 `(198, y, 148)` | 按 `E` 点亮花灯并弹出唯美羊皮卷反思卡（二选一/三选一：想把今天哪份美好带出花谷）；完成后温柔提示进入后测 | `Fairy_Celebrate`：微笑道别并轻声邀请记录此刻感受 |

### 3.2 `Happy_CalmDown` · 暮色湖畔（高兴 → 逐步平复情绪 · 反应调节）
- **起点锚点**：西区暮色湖畔东岸步道 `(134, y, 200)`，面向木栈道尽头 `(116, y, 200)`；
- **预期时长**：5.5–7 分钟；**PANAS 重点观测**：PA 从高唤醒适度平稳回落，情绪趋于宁静。

| 幕次 | 章节标题 | 对应 Gross 阶段 | 空间目标与引导指令 | 按 `E` 具身微游玩与世界反馈 | 花精灵 2D 表情与对话锚点 |
|---|---|---|---|---|---|
| **I** | 步入暮色 · 听水 | 情境选择 | 沿湖畔步道走近浅水岸边 `(128, y, 200)`（可涉水体验波纹与阻力） | 按 `E` 轻触湖畔风铃灯，晚霞略柔，水声渐清晰，提示“放慢脚步” | `Fairy_Calm`：“兴奋很棒，现在陪我慢慢把节奏放轻” |
| **II** | 湖面浮灯 · 轻放 | 情境修改 / 注意下沉 | 沿湖岸依次走向 **3 个放灯点** | 按 `E` **「轻放祈愿灯」**：亲手把暖光莲花水灯推入暮色湖面，触发物理波高浮力与水波纹涟漪，灯随柔风缓缓漂远（每放 1 盏晚霞向靛蓝过渡 +15%） | `Fairy_Calm`：温柔承接“让飞快跳动的念头随水灯飘远吧” |
| **III** | 栈道息语 · 共鸣呼吸 | 反应调节（*Paced Breathing*） | 走上木栈道尽头呼吸灯台 `(116, y, 200)` | 按 `E` 开启 **「节律呼吸共鸣」**（4 轮 **4s 吸—2s 停—4s 呼**）：同步触发六边形青蓝呼吸光罩（`2 呼吸`）+ 花精灵双翼开合 + 环形节奏光弧；支持长按 `Space`/左键跟随吸气、松开呼气（完全自动容错推进，不按也平滑引导，**零失败**！） | `Fairy_Calm`：实时轻声引导“吸气—舒展…停顿…呼气—沉静” |
| **IV** | 静夜回望 · 安驻 | 认知改变 / 收尾锚定 | 呼吸完成后在木栈道原地凝望靛蓝湖面 | 按 `E` 开启唯美静息收束卡（选一句此刻身体感到的安稳词，如“肩颈放松了 / 呼吸变深了”），氛围沉静至蓝紫暮色 `progress = 1.0` | `Fairy_Smile`：温柔提示已完成平复旅程，邀请进入后测 |

### 3.3 `Sad_ToCalm` · 雨雾深林（悲伤 → 回归平静 · 感官着陆）
- **起点锚点**：北区雨雾深林入口石阶 `(198, y, 286)`，面向北端苔藓石阵祭坛 `(198, y, 318)`；
- **预期时长**：5.5–7 分钟；**PANAS 重点观测**：NA 显著下降。

| 幕次 | 章节标题 | 对应 Gross 阶段 | 空间目标与引导指令 | 按 `E` 具身微游玩与世界反馈 | 花精灵 2D 表情与对话锚点 |
|---|---|---|---|---|---|
| **I** | 撑伞入林 · 接纳 | 情境选择（非评判接纳） | 沿石板路走近林间入口石灯 `(198, y, 294)` | 按 `E` 点亮微暖小灯，花精灵飞至身侧展开微光（表达陪伴而非催促振作） | `Fairy_Empathy`：“有点难过也没关系，不用急着好起来” |
| **II** | 清风散雾 · 开阔 | 情境修改 | 沿林道靠近 **6 团低垂柔雾**（分散在 `z=294..314` 两侧） | 按 `E` 或施放 **`3 清风驱雾波`** 轻吹散开柔雾；每散 1 团雨声渐轻、雾密度下降、暖金丁达尔光束逐渐穿透分层松林 | `Fairy_Calm`：“看，只要移开眼前这一小团雾，就能看清一点路” |
| **III** | 苔藓石阵 · 感官着陆 | 注意分配（*Grounding*） | 抵达静心石阵 `(198, y, 318)` | 按 `E` 开启 **「此刻感官着陆」**：镜头轻缓转向 3 个柔和光圈（**听雨声渐止 / 看光束落叶 / 感脚下青苔**），逐一轻点确认，打断负性情绪反刍 | `Fairy_Calm`：引导把注意力从脑海拉回当下五感 |
| **IV** | 晴光小憩 · 安放 | 认知改变（自我关怀） | 石阵中心出现温暖晴光石台 | 按 `E` 选择一句“允许此刻的自己”的温柔句子，雨止风清、氛围达到通透 `progress = 1.0` | `Fairy_Smile`：轻轻肯定你的每一次呼吸和停留，邀请后测 |

### 3.4 `Sad_ToPositive` · 萤火幽谷（悲伤 → 转向积极 · 行为激活与认知重评）
- **起点锚点**：东区萤火幽谷峡谷步道 `(284, y, 204)`，面向东端日出观景崖 `(344, y, 204)`；
- **预期时长**：5.5–7 分钟；**PANAS 重点观测**：NA 下降 + PA 提升（双向转换）。

| 幕次 | 章节标题 | 对应 Gross 阶段 | 空间目标与引导指令 | 按 `E` 具身微游玩与世界反馈 | 花精灵 2D 表情与对话锚点 |
|---|---|---|---|---|---|
| **I** | 星夜同行 · 微光 | 情境选择 | 峡谷起点迎向花精灵与第一座幽暗石灯 `(294, y, 204)` | 按 `E` 轻触启动萤火伴飞，身旁浮现少量温暖萤火虫，赋予“我在陪你走”的安全感 | `Fairy_Empathy`：“天黑时，我们先点亮脚下这一步就够了” |
| **II** | 回声灯序 · 唤醒 | 行为激活（温和挑战） | 沿着步道依次经过 3 座**回声灯柱** `(302..326)` | 按 `E` 开启 **「回声灯序共鸣」**：灯柱会以柔和音阶闪亮示范顺序，玩家依次靠近按 `E`（或用 `1 微光` 牵引）点亮；点错**零扣分**，只柔和重播示范并鼓励；每亮 1 座，深蓝星夜向玫瑰金破晓过渡 +28% | `Fairy_Celebrate`：“听见回声了吗？你亲手点亮了山谷的一角” |
| **III** | 循光拾萤 · 蓄能 | 情境修改 / 正向反馈 | 沿发光步道拾取 **4 枚破晓萤火**（靠近观景崖坡道） | 按 `E` 收拢（亦可用 `4 风翼` 借助峡谷 `UpdraftZone` 上升气流轻盈跃上观景坡），视野随高度豁然开朗 | `Fairy_Smile`：感受微光汇聚在手心与肩头的暖意 |
| **IV** | 破晓观景 · 微行动 | 认知重评 + 行动迁移 | 登上日出观景崖 `(344, y, 204)` | 按 `E` 放飞一盏破晓希望灯，玫瑰金晨光洒满全谷 (`progress = 1.0`)，并弹出羊皮卷选择“离开后愿意为自己做的一件小事”（如喝温水/散步/联系朋友） | `Fairy_Celebrate`：陪你迎向新光，温柔邀请进入后测 |

### 3.5 `Control_FreeRoam` · 自由探索对照组（学术严格隔离）
- **锚点**：中央大草原 `(200, y, 190)`（或对应情绪静态自然场景）；
- **隔离红线**：**不激活 `MainQuestDirector`、不显示左上主线追踪栏、不显示指南针、不渲染 3D 菱形路标、不响应 `Q` 寻路光轨、不刷出微游玩机关**；仅保留右上极简“自由探索中”微标与底部柔和操作提示，确保对照实验纯净有效。

---

## 四、全链路唯美 2D 动漫化 UI 与空间寻路（Wayfinding）规格

### 4.1 专属 2D 美术素材包（`Assets/_Project/Art/UI/AnimeSylva/`，全量落盘 E 盘）
- **2D 动漫风花精灵半身立绘（4 表情，透明 PNG，512×512 或 768×768）**：
  - `Fairy_Smile.png`（温柔微笑、轻歪头、柔和粉紫花冠与半透明荧光翼）
  - `Fairy_Calm.png`（轻闭眼或温和垂眸、双手合拢于胸前，引导呼吸引导与宁静）
  - `Fairy_Empathy.png`（共情倾听、柔和眼神、微微前倾安抚）
  - `Fairy_Celebrate.png`（明亮欣喜、光斑环绕、轻抬双翼庆祝完成）
  > *制作路径*：优先通过本机可用工具生成统一画风高清透明底 2D 动漫立绘（或精细矢量/分层渲染方案），经 `read_file` 逐张审查画风一致性、无水印、边缘干净透明抠图后再导入 Unity Sprite。
- **描金森系 9-Slice 纹饰与图标（`Assets/_Project/Art/UI/AnimeSylva/Frames/`）**：
  - 羊皮卷主卡片框、深森毛玻璃任务条背景、Celestial Gold 菱形角花装饰、主线星标圆点（未完成/进行中发光/已完成）、顶部指南针刻度条、章节题头飘带底纹、`[ E ]` 描金交互胶囊框、呼吸节律环形光弧。

### 4.2 局内 6 大 HUD & 空间寻路组件（1920×1080 安全区与防重叠布局）

```text
┌────────────────────────────────────────────────────────────────────────────┐
│ [左上] 主线任务追踪卡          [正上] 极简地标指南针条             [右上]    │
│  ✦ 晨曦花谷 · 第 II 幕          W · · ◇(32m) · · N · · E         时间 04:12 │
│  ●─◎─○─○  (4幕进度星链)                                          (温和参考) │
│  前往观景石定格美好               [展开式章节横幅 · 仅切幕时浮现]             │
│  [Q] 召唤风痕  [Tab] 手记                                                   │
│                                                                            │
│                           (画面中央 70%+ 全景留白)                          │
│                                ◇ 28m (3D路标)                              │
│                         ~~~~ 金色地面流光光轨 (Q) ~~~~                       │
│                                                                            │
│                          ┌─────────────────────┐                           │
│                          │ [E] 美好定格 · 观景石 │        [右下] 既有        │
│                          └─────────────────────┘        情绪共鸣轮盘 UI     │
│       ┌────────────────────────────────────────────────┐  (1/2/3/4 避让区) │
│       │ [2D花精灵立绘]  林间花精灵 · 晨曦引路者           │                   │
│       │  「留意阳光穿过树叶的颜色，试着停下来看一会儿吧。」 │                   │
│       └────────────────────────────────────────────────┘                   │
└────────────────────────────────────────────────────────────────────────────┘
```

- **避让与防遮挡硬指标**：
  - 右下角完整保留既有 `EmotionResonanceWheelUI`（`x: 1580..1900, y: 740..1060` 避让区），底部 2D 对话面板居中偏左放置（宽度 ≤ `1040px`），**绝不与右下角轮盘或 Demo“完成演示”按钮重叠**；
  - **情境显隐（Contextual HUD）**：进入「节律呼吸共鸣」「美好定格」「此刻感官着陆」或全屏手记时，自动柔和淡出指南针、任务栏与右下角轮盘，仅保留对应微游玩核心视觉与温和 `[E]/[Esc]` 退出提示。
- **3D 空间寻路与线路指令**：
  - 3D 菱形距离路标随目标世界坐标投影到屏幕，超出视野时贴合屏幕边缘优雅指示方向；
  - 按 **`Q`**（或点击任务栏小按钮）：召唤一条柔和金色粒子/流光 `LineRenderer` 面包屑轨迹沿地形蜿蜒指向当前目标（持续 6 秒自动柔和消散），同时林间花精灵主动朝目标方向轻盈领飞一小段并给出短句方向提示（如“往南边的花坡上走，就能看见观景石啦”）。

### 4.3 全链路外围页面唯美 2D 动漫化统一（`AppUiManager.cs` 升级）
- **保留全部交互 ID/逻辑与 SimHei SDF 字体**，统一换装 `AnimeSylva` 主题视觉：
  - **`MainHub`**：柔和森系透视遮罩 + 描金标题徽章 + 三张唯美羊皮卷模式卡（微光角标、悬浮高亮反馈）；
  - **`FormalSetup` / `DemoSetup`**：清爽分组卡片、优雅圆角勾选框与清晰知情同意阅读区；
  - **`Recognition`**：接入 2D 花精灵立绘迎宾 + 柔光模拟判定光环动画；
  - **`PanasPre` / `PanasPost`（学术清晰度最高优先）**：羊皮卷描金底框 + 唯美 4 页进度星轨 + 清晰的 1–5 点圆形选项按钮（漏答仍保留温和柔红高亮拦截提示），零多余动画干扰作答信度；
  - **`RouteSelection`**：四张专属区域氛围色卡片（配对应情绪主题微章与预计时长 `约 5–7 分钟`）；
  - **`Result` / `Records`**：唯美羊皮卷前后测 PA/NA 对比图表、非诊断声明徽章与简洁记录表。

---

## 五、软件架构扩展、遥测事件字典与不破坏契约清单

### 5.1 新增与升级模块清单（均位于 `namespace EmoReg`）
- **主线任务与数据层**（`Assets/_Project/Scripts/Quest/`）：
  - `MainQuestData.cs`（`ScriptableObject` / 数据结构：4 条路径 × 4 幕配置、Gross 标签、微游玩类型、坐标偏移、花精灵表情与台词、路线指引文案）；
  - `MainQuestDirector.cs`（独立于 HUD 的 4 幕状态机驱动器：管理当前幕次、目标坐标、双轨计时 `360s/180s/480s`、对照组隔离开关、与 `EmotionMagicController` 及 `OpenWorldAtmosphereController` 进度同步）；
  - `WorldWayfindingGuide.cs`（管理 `Q` 键贴地金色流光 `LineRenderer` 寻路轨迹、3D 菱形世界路标投影与花精灵领飞信号）。
- **轻量具身微游玩层**（`Assets/_Project/Scripts/Quest/MiniGames/`）：
  - `SavoringViewpointMiniGame.cs`（晨曦花谷「美好定格」15s 环景光圈点选）
  - `LakeLanternReleaseMiniGame.cs`（暮色湖畔「轻放 3 盏浮力祈愿灯」）
  - `PacedBreathSyncMiniGame.cs`（暮色湖畔「4-2-4 节律呼吸共鸣」联动 `EmotionResonanceVfxRig` 与 `FlowerFairyController`）
  - `SensoryGroundingMiniGame.cs`（雨雾深林「此刻感官着陆」3 感官节点觉察）
  - `EchoSequenceMiniGame.cs`（萤火幽谷「回声灯序唤醒」零失败重播 + 破晓希望灯）
- **唯美 2D 动漫 UI 层**（`Assets/_Project/Scripts/UI/`）：
  - `SylvaAnimeTheme.cs`（扩展加载 `AnimeSylva` 立绘、9-Slice 描金框、角标、圆角胶囊与统一色板）
  - `AnimeQuestHudController.cs`（左上主线星链追踪栏、正上指南针条、3D 路标 HUD、`[E]` 描金胶囊、章节题头横幅、情境显隐控制器）
  - `FairyDialoguePanel.cs`（2D 动漫花精灵 4 表情立绘 + 打字机对话面板，支持温柔点击加速）
  - `JourneyJournalModal.cs`（`Tab` 键唯美羊皮卷旅途手记：4 幕历程、已获情绪印记、Gross 调节小科普卡片）
  - 视觉升级 `AppUiManager.cs`（全流程 10 状态页面换装唯美 `AnimeSylva` 风格，**不改动任何 PANAS 计分、漏答拦截与 CSV 落盘逻辑**）。

### 5.2 `events.csv` 细粒度步骤遥测字典（`sessions.csv` 27 列完全不变）
| `event_type` | `target_id` 示例 | `detail` 示例 | 研究分析用途 |
|---|---|---|---|
| `quest_act_start` | `Happy_CalmDown_Act2` | `Gross:SituationMod` | 计算每幕真实停留耗时 |
| `quest_act_complete` | `Happy_CalmDown_Act2` | `elapsed=74.2s` | 验证 4 幕主线完成率 |
| `wayfinding_pulse` | `act_2_lantern_1` | `dist=18.4m` | 评估空间寻路辅助频次 |
| `minigame_savor_pick` | `savor_sunbeam_leaves` | `1/3` | 分析积极注意锚点偏好 |
| `minigame_lantern_release` | `wish_lantern_1` | `1/3` | 追踪湖畔平复动作节奏 |
| `minigame_breath_sync` | `cycle_2` | `hold_ratio=0.82` | 评估 4-2-4 节律跟随投入度 |
| `minigame_grounding_focus` | `ground_rain_sound` | `2/3` | 记录感官着陆完成序列 |
| `minigame_echo_sequence` | `echo_step_2` | `attempt=1` | 衡量行为激活交互过程 |
| `fairy_dialogue` | `act_3_intro` | `mood=Calm` | 对齐伴侣脚手架曝光时点 |
| `journal_toggle` | `open` / `close` | `act=2` | 评估手记查阅行为 |

---

## 六、确认后的 3 冲刺执行路线与验收标准（Q1 → Q2 → Q3）

1. **冲刺 Q1 — 2D 动漫美术资产 + 主线任务核心与 4 套微游玩框架**：
   - 制作并审查 **4 张 2D 动漫风花精灵立绘** + **描金/羊皮卷/指南针/菱形/胶囊 2D UI 装饰素材**（落盘 `E:\Uni-Emo-Reg_Sys\EmoRegUnity\Assets\_Project\Art\UI\AnimeSylva\`）；
   - 实现 `MainQuestData`、`MainQuestDirector`（含双轨时长 `360s/180s/480s` 与对照组隔离）、`WorldWayfindingGuide` 及全部 5 个轻量微游玩组件 + 细粒度 `events.csv` 埋点。
2. **冲刺 Q2 — 全链路唯美 2D 动漫 UI 改造与实机集成截图**：
   - 实现 `SylvaAnimeTheme`、`AnimeQuestHudController`、`FairyDialoguePanel`、`JourneyJournalModal`，并完成 `AppUiManager.cs` 全流程 10 状态页面统一换装；
   - 将主线任务系统无缝接入 `RegulationStageController`（保留 `00–04` 旧场景回退兼容性），确保右下角 `EmotionResonanceWheelUI` 零遮挡、SimHei SDF 零缺字；
   - 在 Unity 6000.3.23f1 GPU 批处理模式下捕获 **至少 12 张 1920×1080 实机验收截图**（落盘 `E:\Uni-Emo-Reg_Sys\docs\visual\screenshots\Q\`）：
     - 主菜单 `MainHub`、情绪识别页（含 2D 花精灵立绘）、`PANAS` 4×5 量表页（含漏答柔红提示）、路线选择页、结果报告页；
     - 开放世界主线 HUD（左上 4 幕星链 + 正上指南针 + 3D 菱形路标 + `Q` 金色流光轨迹 + 底部 2D 花精灵立绘对话 + 右下轮盘零重叠）；
     - 4 路径按 `E` 微游玩实机画面（美好定格 / 暮色放灯+呼吸共鸣弧 / 雨雾感官着陆 / 萤火回声灯序）；
     - `Tab` 羊皮卷旅途手记界面 + `Control_FreeRoam` 对照组干净隔离画面。
3. **冲刺 Q3 — `pstack` 独立对抗验证、`verify-emoreg` 技能扩展与论文同步**：
   - 升级 `EmoRegValidationRunner.cs`：新增主线 4 幕状态机推进、双轨时长收官规则、对照组完全隔离、微游玩零失败触发、2D 花精灵立绘与 UI 贴图加载、新 `events.csv` 埋点完整性校验（目标 **36+ PASS, 0 Failures**）；
   - 由独立验证员按 `pstack`（`interrogate` + `prove-it-works`）逐图复核 12+ 张实机图与全流程逻辑，清零全部 proven defects 后同步更新 `verify-emoreg` 验证技能与中期论文第 4/5/6 章（不虚构真人 PANAS 数据、不破坏 33 篇 GB/T 7714—2025 文献）。
