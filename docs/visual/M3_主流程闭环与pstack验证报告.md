# M3 阶段确认：开放世界 4+1 主流程闭环、29/29 自动化回归与 pstack 对抗验证报告

> **阶段定位**：M3（`05_OpenWorld_SylvaRealm` 无缝接入 Gross “4+1”情绪调节主流程 + 完整保留旧版 `00–04` 场景兼容回退 + `EmoRegValidationRunner` **`PASS=29, FAIL=0`** + Wave 3 `pstack` 对抗审计 7 项实锤缺陷清零 -> **`ZERO PROVEN DEFECTS`** + 项目级自动化验证技能 `verify-emoreg` 实机跑通与证据包留存）  
> **验证时间戳 (UTC)**：`2026-12-27T12:48:29Z`（`RunId: pstack_final_proof`）  
> **证据包目录**：`E:\Uni-Emo-Reg_Sys\EmoRegUnity\BuildLogs\verify_emoreg_evidence\pstack_final_proof\`

---

## 一、开放世界 4+1 主流程无缝集成与旧版兼容保护

系统在 `AppConfigRegistry.cs` 中新增 `preferOpenWorldScene = true` 与 `openWorldSceneName = "05_OpenWorld_SylvaRealm"`，并在 `EditorBuildSettings` 中同时注册全部 **6 个场景**（`00_Bootstrap_Menu`、`01_Happy_DawnValley`、`02_Happy_DuskLake`、`03_Sad_RainForest`、`04_Sad_FireflyGorge`、`05_OpenWorld_SylvaRealm`）。当 `AppFlowController` 进入 `RegulationPlay` 时优先加载一体式开放世界，按所选路径自动传送至对应生态区并同步驱动 `OpenWorldAtmosphereController` 进度演变；若开放世界未注册或切换回退配置，则自动无损回退至旧版 `01–04` 独立场景。

### 五条 Gross 情绪调节路径在开放世界中的空间映射

| 路径 ID | 初始情绪与目标 | 开放世界生态分区 | 出生点与朝向锚点（World XZ） | 核心内核与物理/魔法协同 |
|---|---|---|---|---|
| `Happy_Maintain` | 高兴 → 维持积极 | 南区·晨曦花谷 | `(198, 118)` | `CollectibleMoteKernel` 地形贴地微光 + 「1 微光」轻柔牵引 + 晨光花瓣氛围推进 |
| `Happy_CalmDown` | 高兴 → 逐步平复 | 西区·暮色湖畔 | `(134, 200) → (116, 200)`（栈道面 `y = 13.25`） | `FairyBreathKernel` 4-2-4 呼吸 + `PF_SM_FlowerFairy` 双翼领衔 + 「2 呼吸」蜂巢结界同步缩放 |
| `Sad_ToCalm` | 悲伤 → 回归平静 | 北区·雨雾深林 | `(198, 286) → (198, 318)` | `FogClearKernel` 地形贴地柔雾 + 「3 清风」范围驱雾与草浪 + 细雨转晴与丁达尔光束 |
| `Sad_ToPositive` | 悲伤 → 转向积极 | 东区·萤火幽谷 | `(284, 204) → (344, 204)` | `LightAwakenKernel` 回声灯柱唤醒 + 「1 微光」光带联动 + 深靛星夜（`M_SM_FireflyNightSky`）渐变为破晓 |
| `Control_FreeRoam` | 高兴/悲伤 → 自由探索对照 | 中央大草原 | `(200, 190) → (200, 208)` | `FreeRoamControlKernel` 静态温和基态漫游，无结构化干预，作对照实验基线 |

### 开题不偏离与伦理工程红线核验（全部通过）
- **PANAS 20 题量表与三类质控完好**：PA 10 题 + NA 10 题、4×5 分页、漏答拦截（检出第 1 页 5 项漏答）、直线作答（`straight_line`）、12 秒过快作答（`fast_survey`）及情绪-量表一致性核对全部保持原合约并通过回归。
- **三表 UTF-8 BOM CSV 与 Demo 严格隔离完好**：5 路径实机回归写入 `sessions.csv`（5 行 × 27 列）、`panas_items.csv`（200 行）、`events.csv`（15 行），只读解析 5 条，`RunMode.Demo` 严格零写入正式目录。
- **零战斗、零锁鼠标、纯 E 盘落盘**：源码全文扫描 `CursorLockMode.Locked` 与 `Cursor.visible = false` 均为 `0` 命中；`Esc` 暂停/安全退出完好；C 盘 `C:\Users\hyr\AppData\LocalLow\DefaultCompany\EmoRegUnity` 保持 `0` 文件，全部构建日志与验证产物严格位于 `E:\Uni-Emo-Reg_Sys\`。

---

## 二、`EmoRegValidationRunner` v3.0 自动化回归报告（`PASS = 29, FAIL = 0`）

最新批处理验证报告位于 `E:\Uni-Emo-Reg_Sys\EmoRegUnity\BuildLogs\emoreguni_validation_report.txt`（及证据包副本 `pstack_final_proof\emoreguni_validation_report.txt`），4 大验证分组共 **29 项断言 100% 通过（0 Failures）**：

| 验证分组 | 通过数 | 实机验证关键数据 |
|---|---:|---|
| 1. 核心配置、字体、开放世界偏好与 PANAS 20 题 | 5 / 5 | `AppConfigRegistry` 正常；`preferOpenWorldScene=true`；`SimHei SDF` 覆盖核心 UI、情绪轮盘与 PANAS 20 题全部 **98 字**；PA 10 + NA 10；5 路线齐全；`ArtCatalog` 已绑定 `2 / 10`（`PF_SM_FlowerFairy`、`PF_M2_HeroPlayer`），程序占位 `8 / 10` |
| 2. 6 个标准/开放世界场景与 BuildSettings 健康 | 11 / 11 | `EditorBuildSettings` 含全部 6 场景；6 场景全部 `0 Missing Scripts`、核心组件齐全；开放世界 `Terrain/OpenWorldAtmosphere/FoliageInteractionBridge/ThirdPersonMotor/HeroAnimatorDriver/OrbitCameraController` 齐全；第三层物理实体 `挂灯=14 / 水灯=12 / 上升气流=2`；碰撞体 `treeColliders=434 / rockAndPropColliders=129 / missingRemoved=0`；全场景 Renderer `0` 粉红着色器 |
| 3. M1/M2 美术材质、情绪共鸣魔法与生命周期回归 | 7 / 7 | `M1_SmallMagic` 材质库 **37 个 URP 17 材质** `0` 粉红/报错；`FireflyGorge.startSkybox = M_SM_FireflyNightSky (Skybox/Cubemap)`；`PF_SM_FlowerFairy`（`Wing_L`/`Wing_R`）与 `PF_M2_HeroPlayer` 均为 `BoundPrefab`；4 槽位情绪魔法与 `EmotionResonanceWheelUI` 实例化/触发零异常；开放世界预置 `FlowerFairyCompanion` 实景初始化通过；`RegulationStageController.CompleteStage()` 生命周期锁控与轮盘清理通过 |
| 4. 情绪识别、PANAS 质控与三表 CSV 回归 | 6 / 6 | `SimulatedEmotionRecognizer`（`P_TEST_01 -> 高兴, conf=0.86`）确定性复现；`WebcamFaceRecognizerStub` 安全回退；PANAS 漏答 5 项拦截 + `straight_line`/`fast_survey` 检出；三表 CSV（5/200/15 行）与 Demo 零写入通过；花精灵控制器 `BoundPrefab` 与双翼骨骼契约通过 |

---

## 三、Wave 3 `pstack` 对抗审计与 7 项实锤缺陷清零记录

Wave 3 独立验证节点（`pstack-verifier`）在未修改任何业务代码的前提下，对运行时源码、批处理日志与 16 张 Pass 2 截图开展了对抗性审计（`interrogate` + `prove-it-works`），首轮实锤揭露 **7 项运行时/视觉/工具链缺陷**（记录于看板 `#15`），由各模块作者并行修复并经 Pass 3 重建重采图及新增自动化断言守卫后，最终复核结论为 **`ZERO PROVEN DEFECTS`**（看板 `#21`）：

| 编号 | 严重级别 | 首轮暴露的实锤缺陷（`#15`） | Pass 3 修复措施与回归守卫（`#17–#20`） | 终审状态（`#21`） |
|---:|---|---|---|---|
| 1 | 严重（运行时） | 开放世界预置 `FlowerFairyCompanion` 未调用 `Initialize()`，导致 `Wing_L`/`Wing_R`/`HaloRing`/`SparkleSystem` 全为空 | 在 `FlowerFairyController` 新增 `EnsureInitialized()` / `BindExistingVisual()`，于 `SetupOpenWorldStage()` 调用，并在 `EmoRegValidationRunner` 新增实时初始化回归断言 | **已修复并实测通过** |
| 2 | 高（运行时） | `CompleteStage()` 后进入 `PanasPost`/`Result` 时未锁死 `ThirdPersonMotor` 与 `OrbitCameraController` | `SyncControlAndUiVisibility()` 补充 `!IsRunning` 条件、重置动态 FOV 并在 `CompleteStage()` 中触发轮盘销毁与输入锁定；新增生命周期锁控回归断言 | **已修复并实测通过** |
| 3 | 高（运行时） | `OpenWorldAtmosphereController.ApplyMoodState()` 未同步 `FoliageInteractionBridge.SetAerialHaze`，导致夜景/落日树冠发白 | 在 `ApplyMoodState()` 中实时将当前雾色与按雨/夜权重的薄雾强度同步至 `FoliageInteractionBridge` | **已修复并实测通过** |
| 4 | 中（运行时） | 旧版场景 `01–04` 中 `SpawnPlayerAndFairy()` 未调用 `HeroAnimatorDriver.Bind()` 导致主角滑步 | 在 `SpawnPlayerAndFairy()` 中自动解析子节点 `HeroAnimatorDriver` 并绑定 `PlayerMotor` | **已修复并实测通过** |
| 5 | 高（视觉） | `BotanicalGroundRuneRing` 置于 `groundY + 0.09 m`，在 `M1_01`/`M2_03` 中被齐腰草丛完全遮挡 | 升级 `EmoReg_GroundRuneRing.shader`（`_BandMode` 0/1），在 `EmotionResonanceVfxRig` 抬高悬浮符文盘（`+0.36..+0.64 m`）并增设直立 16 符文光环（`BotanicalRuneCollar`），Pass 3 截图清晰通透 | **已修复并视觉验收** |
| 6 | 中高（视觉） | `HeroAnimatorDriver` 预览姿态在 `M1_08`/`M2_01`/`M2_02`/`M2_06` 出现手臂 90° 平伸与法杖水晶穿头 | 依据 `FemaleCharacterPolyart` 骨骼 rest 姿态收紧 `Idle`/`Run`/`Cast`/`Glide` 肩臂内收角并自动贴合 `StaffTipAnchor`（`0.974 m`），Pass 3 截图自然端正 | **已修复并视觉验收** |
| 7 | 高（视觉+工具链） | `FireflyGorge.startSkybox` 使用旧版 `Mobile/Skybox` 呈纯黑空洞；`ProjectScaffoldBuilder` 会覆盖丢失第 6 个场景 | 替换为 `M_SM_FireflyNightSky.mat`（`Skybox/Cubemap`）并新增非 `Mobile/Skybox` 回归断言；`ProjectScaffoldBuilder.ConfigureBuildSettings()` 自动保留 `05_OpenWorld_SylvaRealm.unity` | **已修复并实测通过** |

---

## 四、项目级验证技能 `verify-emoreg` 与实机证据包

为保障后续迭代与毕业答辩前的一键可重复质量验收，已落地项目本地验证技能 **`verify-emoreg`**（共 7 个文件）：
- `E:\Uni-Emo-Reg_Sys\.agents\skills\verify-emoreg\SKILL.md`
- `E:\Uni-Emo-Reg_Sys\.agents\skills\verify-emoreg\scripts\verify_emoreg.ps1`
- `E:\Uni-Emo-Reg_Sys\.agents\skills\verify-emoreg\features\README.md`
- `E:\Uni-Emo-Reg_Sys\.agents\skills\verify-emoreg\features\01_emotion_flow_panas_csv.md`
- `E:\Uni-Emo-Reg_Sys\.agents\skills\verify-emoreg\features\02_open_world_biomes_and_magic.md`
- `E:\Uni-Emo-Reg_Sys\.agents\skills\verify-emoreg\features\03_physics_colliders_and_camera.md`
- `E:\Uni-Emo-Reg_Sys\.agents\skills\verify-emoreg\features\04_blender_assets_and_art_catalog.md`

### 实机全链路执行结果（`doctor → drive → evidence → cleanup`）
- **执行命令**：
  ```powershell
  powershell -ExecutionPolicy Bypass -File "E:\Uni-Emo-Reg_Sys\.agents\skills\verify-emoreg\scripts\verify_emoreg.ps1" -Action all -RunId "pstack_final_proof"
  ```
- **返回码与耗时**：`SCRIPT_EXIT = 0`（总耗时 `19 s`）
- **Doctor 预检**：`9 / 9 PASS`（Unity `6000.3.23f1`、0 冲突 Unity 进程、6/6 场景与 `EditorBuildSettings`、核心配置资产、17/17 FBX + 4/4 贴图、`asset_audit.json` `all_pass=True`、16/16 M1/M2 截图齐全）
- **日志取证（`log_forensics.txt`）**：`BlockingMatchCount: 0`（零 `error CS`、`Shader error`、`NullReferenceException`、`UnassignedReferenceException`、`Hidden/InternalErrorShader`、`Assertion failed`、`[FAIL]`）
- **临时目录清理**：`SCRATCH_EXISTS = False`，`TEMP_VALIDATION_DIRS = 0`
- **持久化证据包（6 份文件，位于 `E:\Uni-Emo-Reg_Sys\EmoRegUnity\BuildLogs\verify_emoreg_evidence\pstack_final_proof\`）**：
  1. `doctor.json`（2,121 B）
  2. `unity_batchmode.log`（完整 Unity 6000.3.23f1 批处理日志）
  3. `emoreguni_validation_report.txt`（5,086 B，`PASS=29, FAIL=0`）
  4. `log_forensics.txt`（323 B，`BlockingMatchCount: 0`）
  5. `screenshot_manifest.json`（16 张 1920×1080 截图尺寸与 SHA-256 校验清单，`bad_shots=0`）
  6. `summary.md`（719 B，总览摘要）
