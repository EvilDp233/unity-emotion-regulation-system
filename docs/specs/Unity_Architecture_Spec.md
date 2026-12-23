# Unity 正式版工程架构规范（`EmoRegUnity`）

> 引擎版本：**Unity 6000.3.23f1** ｜ 渲染管线：**URP 17.3.0** ｜ 输入：**New Input System 1.20.0** ｜ UI：**UGUI 2.0 + TextMeshPro**

---

## 1. 目录结构规范（`EmoRegUnity/Assets/_Project/`）

```text
Assets/_Project/
├── Art/
│   ├── Audio/                # 环境音、观景音乐 ForestReverie18.wav、音效
│   ├── BlenderImported/      # Blender 导出 FBX（Characters / Props / Landmarks）
│   ├── Fonts/                # SimHei SDF.asset & simhei.ttf
│   ├── Materials/            # URP Lit / Unlit / Skybox 材质
│   ├── Shaders/              # ForestDayNight.shader / QuietWater.shader
│   └── StoreImported/        # 按需精选复用的免费 URP 环境资产
├── Config/
│   ├── Assessment/           # PanasScaleConfig.asset
│   ├── Atmospheres/          # 4 份 AtmosphereProfile.asset
│   ├── Catalog/              # ArtCatalog.asset（三级回退槽位唯一真相）
│   └── Routes/               # 5 份 RegulationRouteConfig.asset (H1/H2/S1/S2/Control)
├── Prefabs/
│   ├── Core/                 # AppBootstrap、PlayerRig、FlowerFairyCompanion
│   ├── Interactables/        # GlowMote、MemoryLantern、FogCloud、EchoPillar、ScenicStone
│   └── UI/                   # 标准化 UGUI Prefab（保留 Sylva 纸墨黄铜配色）
├── Scenes/
│   ├── 00_Bootstrap_Menu.unity
│   ├── 01_Happy_DawnValley.unity
│   ├── 02_Happy_DuskLake.unity
│   ├── 03_Sad_RainForest.unity
│   └── 04_Sad_FireflyGorge.unity
└── Scripts/
    ├── Core/                 # SessionContext、AppFlowController、AppState、RouteRegistry
    ├── Emotion/              # IEmotionRecognizer、Preset/Simulated/WebcamStub
    ├── Assessment/           # PanasScaleConfig、PanasScorer、PanasResult
    ├── Environment/          # AtmosphereProfile、AtmosphereBlender、ArtCatalog、ArtSlotBinder
    ├── Interaction/          # IRegulationKernel + 4 大交互内核 + Reflection + StageController
    ├── Companion/            # FlowerFairyController（伴飞、呼吸羽翼驱动、引导气泡）
    ├── Player/               # ThirdPersonMotor、OrbitCameraController
    ├── Data/                 # StudyDataRepository、StoragePathProvider、CsvWriter
    ├── UI/                   # SylvaTheme + 模块化界面 View/Presenter
    └── Editor/               # 手动菜单：工程配置生成、资产健康体检、全流程自动化回归
```

---

## 2. 核心设计约束

1. **禁止隐式 `[InitializeOnLoad]` 副作用钩子**：绝不在打开 Unity 时静默修改环境变量、全局 EditorUserSettings 或轮询外部硬盘路径。所有构建与验证工具均通过显式菜单 `EmoReg/...` 或 `-batchmode -executeMethod` 触发。
2. **数据与配置全部 ScriptableObject 化**：修改路径时长、氛围色板、花精灵话术、PANAS 条目、Blender 模型绑定均在 Inspector 资产中完成，零代码硬编码。
3. **三级资产回退契约（`ArtCatalog`）**：
   - Level 1：槽位绑定 Blender/精选 Prefab → 直接实例化
   - Level 2：槽位为空 → 自动生成干净低多边形程序占位模型/合成音效，确保 100% 可交互
   - Level 3：异常兜底日志，严禁抛出空引用中断体验
4. **可选接入 Unity MCP**：当在 Unity Editor 中启用 AI 场景协同编辑时，可通过 Package Manager → Add package from git URL 添加 `https://github.com/CoplayDev/unity-mcp.git?path=/MCPForUnity#main`。默认离线运行与批处理测试不依赖该包。

---

## 3. 自动化验收入口（Batchmode & Editor Menu）

- `EmoReg.EditorTools.ProjectScaffoldBuilder.BuildAll` — 一键重建 5 个 ScriptableObject 路线配置、4 套氛围配置、PANAS 20 题配置、`ArtCatalog`、基础材质及全部 5 个正式场景并写入 `EditorBuildSettings`。
- `EmoReg.EditorTools.EmoRegValidationRunner.RunSmokeAndFlowChecks` — 无界面自动检查 5 场景健康度、模拟 4 路径 + 对照组 + 模拟识别 + 异常标记（straight-lining / fast survey）+ 三表 CSV 落盘校验，并在 `BuildLogs/emoreguni_validation_report.txt` 输出可直接用于论文第 6 章的测试报告。
