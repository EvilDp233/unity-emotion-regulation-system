# 基于 Unity 的情绪交互调控场景设计与实现

> **2027 届本科毕业设计（软件工程 · 人工智能学院）**  
> 引擎基线：**Unity 6000.3.23f1（URP 17.3 + New Input System + UGUI / TextMeshPro）** ｜ 3D 资产管线：**Blender → FBX → ArtCatalog 三级回退**  
> 当前里程碑：**Phase 0（仓库重构与规范冻结）✅ ＋ Phase 1（核心架构与 26 个模块化 C# 脚本，Roslyn 0 Error / 0 Warning）✅** ｜ 下一阶段：**Phase 2（Blender 资产制作与四场景实景精修）**

---

## 目录

1. [项目定位与设计理念](#1-项目定位与设计理念)
2. [系统总体架构与代码框架](#2-系统总体架构与代码框架)
3. [端到端业务与交互全流程](#3-端到端业务与交互全流程)
4. [两类情绪 × 四条调节路径 × 对照组设计](#4-两类情绪--四条调节路径--对照组设计)
5. [情绪识别、PANAS 量表与三表 CSV 数据流程](#5-情绪识别panas-量表与三表-csv-数据流程)
6. [Blender → Unity 美术资产协同管线](#6-blender--unity-美术资产协同管线)
7. [工程目录说明与快速上手流程](#7-工程目录说明与快速上手流程)
8. [开发阶段与后续路线图](#8-开发阶段与后续路线图)
9. [规范文档索引与伦理声明](#9-规范文档索引与伦理声明)

---

## 1. 项目定位与设计理念

传统情绪疏导往往依赖文字说明、静态问卷或单向讲解，沉浸感与过程量化脱节。本项目以 **Gross 情绪调节过程模型** 与 **PANAS（正性负性情绪量表）** 为理论与测量基础，构建一套纯离线、零硬件强制依赖的 PC 端 3D 情绪交互调控原型系统：

- **两类核心情绪 × 四条差异化调节路径**：围绕 **高兴（维持积极 / 逐步平复）** 与 **悲伤（回归平静 / 转向积极）** 打造 4 个视觉、听觉与交互机制截然不同的轻量化 3D 场景，并配备 **自由探索对照组（Control）** 支撑对照研究。
- **体验内同步量化闭环（In-Experience Measurement）**：将 20 题 PANAS 量表直接嵌入前测与后测节点，前测自动核对与输入情绪的一致性，后测按路径给出对应维度的非诊断化解读，同时输出可直接用于 Excel / SPSS / JASP 的 **三表结构化 CSV**。
- **统一引导伙伴「林间花精灵」**：贯穿主界面迎宾、四路径温和气泡引导与暮色湖畔 4-2-4 节律呼吸演出，预留标准 `Wing_L` / `Wing_R` 羽翼骨骼契约，待 Blender 模型导入即自动接管动画。
- **数据与美术完全解耦**：路线参数、环境氛围演变曲线、量表条目与 Blender 资产槽位全部 **ScriptableObject 数据驱动**，通过 `ArtCatalog` 三级回退机制保障代码逻辑与 3D 资产并行迭代、互不阻塞。

---

## 2. 系统总体架构与代码框架

### 2.1 分层架构图

```mermaid
flowchart TB
    subgraph Presentation["表现层（Presentation & Scenes）"]
        UI["AppUiManager + SylvaTheme\n主界面 / 实验设置 / 识别页 / PANAS 4×5\nHUD / 暂停确认 / 反思弹窗 / 路径结果 / 记录概览"]
        Scenes["4 + 1 独立场景\n00_Bootstrap_Menu\n01_DawnValley / 02_DuskLake\n03_RainForest / 04_FireflyGorge"]
    end

    subgraph Domain["业务与流程控制层（Core & Domain）"]
        Flow["AppFlowController (DontDestroyOnLoad)\n全局状态机 & 异步场景调度"]
        Rec["Emotion Module\nIEmotionRecognizer\nPreset / Simulated / WebcamFaceStub"]
        Panas["Assessment Module\nPanasScorer & 质量校验\n漏答拦截 / 直线作答 / 一致性核对"]
        Stage["RegulationStageController\n单场景生命周期与输入分发"]
        Kernels["IRegulationKernel（可复用交互内核）\nCollectibleMote / FairyBreath\nFogClear / LightAwaken / FreeRoam"]
        Atmos["AtmosphereBlender\n光照 / 雾效 / 粒子 / 程序环境音平滑插值"]
        Fairy["FlowerFairyController\n伴飞 / 4-2-4 羽翼呼吸动画 / 气泡话术"]
        Player["ThirdPersonMotor + OrbitCameraController\nWASD 移动 + 右键环视（永不强锁光标）"]
    end

    subgraph Data["配置与持久化层（ScriptableObjects & IO）"]
        SO["AppConfigRegistry\nRegulationRouteConfig × 5\nAtmosphereProfile × 4\nPanasScaleConfig (20题)\nArtCatalog (10 槽位)"]
        Repo["StudyDataRepository\nStoragePathProvider\nsessions.csv / panas_items.csv / events.csv"]
    end

    UI --> Flow
    Flow --> Rec
    Flow --> Panas
    Flow --> Repo
    Flow --> Scenes
    Scenes --> Stage
    Stage --> Kernels
    Stage --> Atmos
    Stage --> Fairy
    Stage --> Player
    Kernels --> Atmos
    Kernels --> Fairy
    Kernels --> Repo
    SO -.->|"数据驱动注入"| Flow
    SO -.->|"氛围曲线驱动"| Atmos
    SO -.->|"三级回退实例化"| Stage
```

### 2.2 核心模块职责一览（`EmoRegUnity/Assets/_Project/Scripts/`）

| 模块目录 | 核心脚本 | 职责说明 |
|---|---|---|
| `Core/` | `EmoRegTypes.cs`, `SessionContext.cs`, `RegulationRouteConfig.cs`, `AppConfigRegistry.cs`, `AppFlowController.cs` | 全局枚举、单次会话状态容器、ScriptableObject 路线配置与总控状态机 |
| `Emotion/` | `IEmotionRecognizer.cs` | `IEmotionRecognizer` 抽象接口、`PresetEmotionRecognizer`、基于编号确定性复现的 `SimulatedEmotionRecognizer` 与预留 `WebcamFaceRecognizerStub` |
| `Assessment/` | `PanasScaleConfig.cs` | 20 题中文字面配置（PA 10 + NA 10）、分页漏答检查、PA/NA/Δ 计分、异常标记与按路径定制解读 |
| `Environment/` | `AtmosphereProfile.cs`, `AtmosphereBlender.cs`, `ArtCatalog.cs` | 随交互进度 `0→1` 平滑演化太阳光/雾效/粒子/环境音；`ArtSlotResolver` 三级资产回退与绑定审计 |
| `Interaction/` | `IRegulationKernel.cs`, `CollectibleMoteKernel.cs`, `FairyBreathKernel.cs`, `FogClearKernel.cs`, `LightAwakenKernel.cs`, `FreeRoamControlKernel.cs`, `RegulationStageController.cs` | 统一交互内核契约、四条调节路径核心玩法、对照组漫游及场景级协调器 |
| `Companion/` | `FlowerFairyController.cs` | 「林间花精灵」控制器：自动绑定 Blender `Wing_L` / `Wing_R` 或程序低模回退、伴飞、4-2-4 呼吸引导与庆祝特效 |
| `Player/` | `ThirdPersonMotor.cs`, `OrbitCameraController.cs` | 第三人称移动（含土狼时间跳跃）与右键拖动轨道相机（支持聚焦呼吸/环景接管，永不隐藏锁定光标） |
| `Data/` | `StudyDataRepository.cs` | UTF-8 BOM 三表 CSV 原子写入、Demo 数据严格隔离、环境变量路径覆写与只读历史汇总读取 |
| `UI/` | `SylvaTheme.cs`, `AppUiManager.cs`, `MenuBackdropController.cs` | 纸墨/苔绿/黄铜 Sylva 视觉主题、LayoutGroup 自适应界面与主界面 3D 花精灵迎宾背景 |
| `Editor/` | `ProjectScaffoldBuilder.cs`, `EmoRegValidationRunner.cs` | 零副作用手动菜单与 Batchmode 入口：一键生成全部配置与 5 场景、场景与字形体检、5 路径与三表 CSV 自动回归测试 |

---

## 3. 端到端业务与交互全流程

### 3.1 系统运行状态机

```mermaid
stateDiagram-v2
    [*] --> MainHub: 启动 00_Bootstrap_Menu
    MainHub --> FormalSetup: 1. 正式研究体验
    MainHub --> DemoSetup: 2. 答辩快捷演示
    MainHub --> Records: 3. 实验记录概览

    FormalSetup --> Recognition: 填写匿名编号 + 分组 + 勾选知情同意
    DemoSetup --> Recognition: 按完整闭环演示
    DemoSetup --> RegulationPlay: 直选任意路径快速进入

    Recognition --> PanasPre: IEmotionRecognizer 判定（高兴 / 悲伤）
    PanasPre --> RouteSelection: 完成 20 题（4×5）前测\n漏答红框拦截 + 一致性参考

    RouteSelection --> RegulationPlay: 自动匹配对应情绪的 2 条调节路径\n（对照组进入自由探索基态）
    RegulationPlay --> PanasPost: 计时结束 / 演示快捷完成\n（Esc 可随时暂停或安全退出）

    PanasPost --> Result: 完成 20 题（4×5）后测\n自动计算 PA / NA / Δ 与质量标记
    Result --> MainHub: 正式模式落盘三表 CSV\n演示模式严格零写入正式目录
    Records --> MainHub: 只读统计与打开数据目录
```

### 3.2 三大使用模式与数据隔离机制

| 入口模式 | 面向场景 | 核心流程差异 | 数据存储策略 |
|---|---|---|---|
| **正式研究体验 (`Formal`)** | 毕业论文前后测试测与对照实验 | 必填匿名编号与知情同意；完整时长（默认 180s）；完整记录交互事件与前后测 | 写入 `StudyRecords/Formal/` 三表 CSV |
| **答辩快捷演示 (`Demo`)** | 导师检查与答辩 3 分钟现场展示 | 免编号与同意书；支持直选任一场景或走完整模拟识别闭环；精简时长（60s）并附“提前进入后测”快捷按钮 | **绝不写入正式目录**（防止测试数据污染实验结果） |
| **实验记录概览 (`Records`)** | 现场查验数据留存与导出 | 显示已保存正式会话总数、最近匿名摘要及“打开数据文件夹”按钮 | 只读解析 `StudyRecords/Formal/sessions.csv` |

---

## 4. 两类情绪 × 四条调节路径 × 对照组设计

| 路径 ID | 输入情绪 | 调节目标 | 独立场景 | 视听氛围动态演化（Progress `0 → 1`） | 核心交互内核 | 花精灵引导职责 | 结果页解读重点 |
|---|---|---|---|---|---|---|---|
| `Happy_Maintain` | 高兴 | 维持积极情绪 | `01_Happy_DawnValley`<br>**晨曦花谷** | 暖金晨光、繁花草甸、花瓣飘落；随拾光保持明媚暖阳 | `CollectibleMoteKernel`（拾取 6 枚晨光光种 + 可选 15s 观景环绕 + 记忆花灯正向锚定） | 伴飞鼓励、拾取触发旋转星尘 | **PA 高位维持**（积极体验延续性） |
| `Happy_CalmDown` | 高兴 | 逐步平复情绪 | `02_Happy_DuskLake`<br>**暮色湖畔** | 暖橙晚霞平滑沉静为靛蓝暮色、镜面静水与柔和萤火 | `FairyBreathKernel`（与花精灵同步完成 4 轮 **4s 吸气 - 2s 停顿 - 4s 呼气** 节律呼吸） | **核心领衔**：双翼与光环同步呼吸舒展/收拢 | **PA 适度平稳回落**（从高唤醒回归安宁） |
| `Sad_ToCalm` | 悲伤 | 回归平静状态 | `03_Sad_RainForest`<br>**雨雾深林** | 灰蓝冷调细雨浓雾逐级消散、雨势渐歇，视野恢复清朗 | `FogClearKernel`（靠近按 `E` 或鼠标点击驱散 6 团柔雾 + 静心石台停留） | 温和非评判邀请语陪伴 | **NA 显著下降**（消极感受缓和趋势） |
| `Sad_ToPositive` | 悲伤 | 转向积极愉悦 | `04_Sad_FireflyGorge`<br>**萤火幽谷** | 深蓝星夜起步，随点灯向破晓琥珀暖光渐变、萤火渐盛 | `LightAwakenKernel`（依次点亮 3 座回声灯柱 + 拾取沿途微光 + 选择温柔微行动） | 提灯引路、点灯庆祝绕飞 | **NA 下降 + PA 提升**（双向情绪转换） |
| `Control_FreeRoam` | 高兴/悲伤 | 自由探索对照 | 复用对应默认场景基态 | 保持静态温和自然基态 | `FreeRoamControlKernel`（无结构化任务引导的自由漫游） | 仅入口中性问候，不干预 | 对照组基线参照（ΔPA / ΔNA） |

> **共通无压交互设计**：无失败惩罚、无血量/排名、无高压倒计时；`WASD` 移动、`Shift` 轻跑、`Space` 跳跃、**按住鼠标右键环视**、`E` / 左键互动、`Esc` 随时暂停退出。

---

## 5. 情绪识别、PANAS 量表与三表 CSV 数据流程

### 5.1 情绪识别抽象流程（`IEmotionRecognizer`）

1. **`PresetEmotionRecognizer`（预设模式）**：主试/用户体验前选择高兴或悲伤（实验变量完全可控，`confidence = 1.0`）。
2. **`SimulatedEmotionRecognizer`（模拟识别模式）**：基于匿名编号 `participant_id` 做稳定 FNV-1a 哈希映射，实现可复现的高兴/悲伤判定与模拟置信度（`0.78–0.94`），演示“判定 → 自动推送对应调节路径”闭环。
3. **`WebcamFaceRecognizerStub`（预留扩展接口）**：遵循统一接口契约，预留后续接入 `WebCamTexture` + 本地 ONNX / Python 表情服务的扩展点，接入时**无需改动上层状态机与场景代码**。

### 5.2 PANAS 20 题量表与质量校验流程

- 采用 **Watson (1988) 20 题结构 + 黄丽等 (2003) 中文通行译法**（PA 10 题 + NA 10 题，1–5 点计分，各维度总分 10–50 分），**4 页 × 5 题**呈现，附顶部进度条与返回修改功能。
- **漏答保护**：本页存在未作答题时禁止翻页/提交，并自动**柔红高亮漏答行**。
- **自动质量标记**：
  - `straight_line_pre` / `straight_line_post`：20 题全部勾选相同分值；
  - `fast_survey_pre` / `fast_survey_post`：单次量表用时 `< 12 秒`；
  - `emotion_panas_match`：前测 PA/NA 倾向与输入情绪标签一致性核对（`consistent` / `mismatch`）。

### 5.3 本地三表 CSV 输出与统计对接

默认保存于 `Application.persistentDataPath/StudyRecords/Formal/`（可通过环境变量 `UNIEMOREG_DATA_ROOT` 自定义，无个人盘符硬编码），编码统一为 **UTF-8 with BOM**，以 `session_id` + `participant_id` 关联且零 PII：

- **`sessions.csv`**（27 列，每会话 1 行）：会话与匿名编号、分组、运行模式、识别模式与置信度、调节路径、场景名、起止时间与时长、互动次数、任务完成度、前后测 PA/NA 及 ΔPA/ΔNA、前后测答题耗时、一致性核对、异常标记、版本号。
- **`panas_items.csv`**（40 行/会话，标准长表）：`session_id, participant_id, stage(pre/post), item_index(1-20), item_label, dimension(PA/NA), score(1-5)`，可直接导入 SPSS / JASP 计算 Cronbach's α。
- **`events.csv`**（过程行为日志）：`session_id, participant_id, event_utc, elapsed_sec, event_type, target_id, detail`，支撑交互频次与轨迹分析。

---

## 6. Blender → Unity 美术资产协同管线

为保障后续接入 Blender 美术制作时不返工、不破坏代码，项目采用 **“显式槽位表 + 三级回退”** 协作管线：

```mermaid
flowchart LR
    B["Blender 建模与绑骨\nblender_assets/\nMetric 1.0 · Ctrl+A 归零\nPrincipled BSDF + 烘焙贴图"]
    E["标准化导出 FBX\n-Z Forward, Y Up\n不勾选 Add Leaf Bones"]
    U["Unity 导入与 Prefab\nAssets/_Project/Art/BlenderImported/\n映射 URP Lit / Emissive 材质"]
    C["ArtCatalog.asset 槽位绑定\n显式绑定 slotId -> Prefab\n拒绝脆弱的模糊名称匹配"]
    R["运行时三级回退解析\nL1: 绑定 Prefab\nL2: 程序低模占位\nL3: 安全空锚点日志"]

    B --> E --> U --> C --> R
```

### 核心制作优先级摘要（完整尺寸、面数与导出自检清单见 [Blender_Asset_Production_Sheet.md](docs/specs/Blender_Asset_Production_Sheet.md)）

- **P0 · 核心引导角色**：**林间花精灵** `SK_FlowerFairy.fbx`（槽位 `companion.flower_fairy`，总高 0.65–0.75m，强制保留 `Wing_L` / `Wing_R` 羽翼骨骼以无缝驱动呼吸引导动画）
- **P0 · 核心交互道具**：微光种子 `SM_GlowMote.fbx`、记忆花灯 `SM_MemoryLantern.fbx`、回声灯柱 `SM_EchoPillar.fbx`、静心观景石台 `SM_ScenicStone.fbx`
- **P1 · 四路径标志地标**：晨曦花谷拱门 `SM_DawnValleyArch.fbx`、暮色湖畔木栈道与灯台 `SM_DuskLakePier.fbx`、雨雾石阶古灯龛 `SM_RainForestShrine.fbx`、萤火幽谷微光拱门 `SM_FireflyGorgeGate.fbx`
- **P2 · 可选与复用**：统一风格旅人主角 `SK_Traveler.fbx`；远山、通用树林与天空盒按需复用合规 URP 免费素材包。

---

## 7. 工程目录说明与快速上手流程

### 7.1 仓库顶层结构

```text
unity-emotion-regulation-system/
├── README.md                          # 项目总览、架构与全流程说明（本文件）
├── .gitignore                         # 忽略 Unity 缓存、旧原型归档、Blender 备份与实验数据
├── docs/
│   ├── refs/                          # 导师任务要求、开题报告原件及纯文本存档
│   ├── specs/                         # 冻结版 PRD、Unity 架构规范、Blender 资产制作任务单
│   └── thesis/                        # 毕业论文各章与答辩材料目录（随开发同步更新）
├── blender_assets/                    # Blender 工程源文件目录（characters / props / landmarks / exports）
└── EmoRegUnity/                       # 【唯一正式版 Unity 6000.3.23f1 URP 工程】
    ├── Assets/_Project/               # 自研代码、配置、字体、Shader、场景与资产导入区
    ├── Assets/Settings/               # URP 17 渲染管线配置
    ├── Assets/TextMesh Pro/           # TMP 基础依赖
    ├── Docs/                          # 开发决策记录与素材接入约定
    ├── Packages/                      # manifest.json（URP 17 / Input System / UGUI / Test Framework）
    └── ProjectSettings/               # Unity 工程设置（已启用 New Input System）
```

> 本地开发时的历史原型（`archive/`）与实验记录（`StudyRecords/`）已通过 `.gitignore` 排除在版本库之外，避免引入第三方 Asset Store 受限资产或污染仓库体积。

### 7.2 本地运行与自动化验收流程

1. **环境准备**：安装 **Unity Hub** 与 **Unity `6000.3.23f1`**（确保 Unity Personal 许可证在 Unity Hub 中已激活）；3D 制作需 **Blender 4.x**。
2. **打开工程**：在 Unity Hub 中选择 `EmoRegUnity/` 打开，等待 UPM 自动解析 URP 17、Input System 与 UGUI。
3. **一键生成正式配置与 5 场景**：在 Unity 顶部菜单依次执行：
   - `EmoReg → 1. 一键生成正式配置与场景`（自动生成 5 份 `RegulationRouteConfig`、4 份 `AtmosphereProfile`、`PanasScaleConfig`、`ArtCatalog`、`AppConfigRegistry` 及 `00`–`04` 五个标准场景并写入 `BuildSettings`）
   - `EmoReg → 2. 检查资产绑定与场景健康`（审计全部 10 个 `ArtCatalog` 槽位与 5 场景零 Missing Script）
   - `EmoReg → 3. 运行全流程自动化回归测试`（验证中文字形、识别接口、PANAS 漏答与异常校验、5 路径三表 CSV 落盘与 Demo 隔离，结果输出至 `EmoRegUnity/BuildLogs/emoreguni_validation_report.txt`）
4. **命令行 Batchmode 验收（可选）**：
   ```powershell
   & "E:\unity\6000.3.23f1\Editor\Unity.exe" -batchmode -nographics `
     -projectPath ".\EmoRegUnity" `
     -executeMethod EmoReg.EditorTools.EmoRegValidationRunner.RunAllChecksBatchmode `
     -logFile ".\EmoRegUnity\BuildLogs\batchmode_verify.log"
   ```
5. **进入体验**：打开 `Assets/_Project/Scenes/00_Bootstrap_Menu.unity` 点击 Play 即可完整体验三大模式。

---

## 8. 开发阶段与后续路线图

- [x] **Phase 0 · 需求对齐、仓库重构与 `EmoRegUnity` URP 17 初始化**（冻结 PRD v2.1、架构规范与 Blender 制作任务单）
- [x] **Phase 1 · 核心模块化代码与程序占位闭环 MVP**（26 个 C# 脚本全部通过 Unity 6 Roslyn `/warn:4` 0 Error / 0 Warning 静态编译校验）
- [ ] **Phase 1.5 · Unity 实机生成 5 场景并跑通自动化回归验收报告**（待 Unity Hub 刷新许可证后一键触发）
- [ ] **Phase 2 · Blender 核心资产制作与四境实景落地**（按 P0 林间花精灵 & 交互件 → P1 四场景地标逐步接入 `ArtCatalog` 并打磨灯光音效）
- [ ] **Phase 3 · 打包回归、8–15 人小范围前后测试测与毕业论文定稿**（SPSS / JASP 统计分析、配对检验与答辩演示材料）

---

## 9. 规范文档索引与伦理声明

- 冻结产品需求规格：[docs/specs/PRD_v2.1_Frozen.md](docs/specs/PRD_v2.1_Frozen.md)
- Unity 工程架构契约：[docs/specs/Unity_Architecture_Spec.md](docs/specs/Unity_Architecture_Spec.md)
- Blender 资产制作任务单：[docs/specs/Blender_Asset_Production_Sheet.md](docs/specs/Blender_Asset_Production_Sheet.md)
- 决策记录与素材约定：[EmoRegUnity/Docs/决策记录.md](EmoRegUnity/Docs/决策记录.md) ｜ [EmoRegUnity/Docs/素材接入约定.md](EmoRegUnity/Docs/素材接入约定.md)

> **伦理与研究边界声明**：本系统仅作为软件工程毕业设计原型用于情绪觉察与交互调节场景研究，不收集姓名、学号等个人可识别信息，不提供医疗诊断或专业心理治疗建议；如体验者出现持续或严重情绪困扰，应寻求正规医疗或专业心理咨询机构支持。
