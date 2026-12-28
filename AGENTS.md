# AGENTS.md — EmoRegUnity 项目总纲（轻量常驻）

> 华南师范大学人工智能学院软件工程 2027 届本科毕业设计《基于Unity的情绪交互调控场景设计与实现》（学生：刘湘荣；指导教师：黎肯迪；中期窗口：`2027-01-04`–`01-11`）。  
> **技术栈**：Unity `6000.3.23f1` / URP `17.3.0` / New Input System `1.20.0` / UGUI+TMP / Blender `5.3.1`（RTX 4060 Laptop，1080p ≥ 60 FPS）。

## 1. 不可违反的核心红线
- **课题方向**：Gross 情绪调节过程模型 4+1 路径（`Happy_Maintain` / `Happy_CalmDown` / `Sad_ToCalm` / `Sad_ToPositive` / `Control_FreeRoam`）+ 20 题中文 PANAS 前后测 + 三表 UTF-8 BOM CSV（`sessions.csv` **严守 27 列**、`panas_items.csv`、`events.csv`）+ `Formal`/`Demo` 目录严格隔离 + 零 PII + 非医疗声明。
- **对照组纯净隔离**：`Control_FreeRoam` 必须隐藏主线追踪栏、指南针、3D 路标、`Q` 光轨、微游玩机关、情绪轮盘与 `Tab` 手记。
- **无压可访问**：零战斗、零血条、零跌落死亡/溺水/失败惩罚；全程保持 `Cursor.lockState = CursorLockMode.None; Cursor.visible = true`；`Esc` 随时暂停/安全退出；禁止破坏旧场景 `00_Bootstrap_Menu`–`04_Sad_FireflyGorge`。
- **纯 E 盘落盘**：一切新代码、模型、贴图、资产、日志、截图与文档必须写入 `E:\Uni-Emo-Reg_Sys\`（C 盘仅放核心 skill 与插件）。
- **默认 Git 协同与安全回滚**：除非用户明确要求不 push 到 GitHub，否则默认采用 `main` 线性里程碑提交；每次提交前先 `git pull --rebase origin main`，已验证里程碑自动 `git commit` + Annotated Tag + `git push origin main --tags`，方便随时按 Tag 回滚；严禁提交 `StudyRecords/`、`StoreImported/`、Unity 缓存或 `~$` 锁文件。
- **工程与论文跨对话目录硬隔离**：工程对话仅允许修改并显式 `git add` `EmoRegUnity/`、`assets_src/`、`tools/`、`docs/specs/`、`docs/visual/`、`docs/HANDOFF.md`、`AGENTS.md`、`.agents/`、`.gitignore`，**严禁越界修改或暂存 `docs/thesis/` 与 `docs/refs/`**（绝不用 `git add -A` / `git add .`）；论文对话仅操作 `docs/thesis/` 与 `docs/refs/`；跨对话交接统一通过 `docs/HANDOFF.md` 薄账本（严控 ≤ 100 行）同步基线数字、截图路径与最新 Git Tag。
- **考公友好 ROI 原则与导师导向**：工程重活由 AI 脚本全自动闭环，优先保障“场景精美与 10/10 实模、实验组/对照组严格隔离、自动化统计分析管线、稳定可复现回归”，不做低 ROI 玩法扩张。
- **Swarm 模型分工**：**仅 3D Blender 建模使用 `claude-opus-5-5-high`**；其余开发/Shader/物理/UI/验证/文档一律使用 **`gemini-4-neon-xhigh` / `gemini-4-neon-high`**；2D 动漫立绘用内置 `image-generator`。

## 2. 本机环境与高频防坑
- **Blender 5.3.1 无头调用**：直调 `WindowsApps\...\blender.exe` 会报 Access Denied（MSIX）；必须走 `"$env:LOCALAPPDATA\Microsoft\WindowsApps\blender-launcher.exe" --background --python <script.py>`，脚本 `finally:` 写 sentinel 文件并轮询等待 `blender` 进程退出。
- **Unity Batchmode**（`E:\unity\6000.3.23f1\Editor\Unity.exe`）：
  - 启动前先查 `Get-CimInstance Win32_Process -Filter "Name='Unity.exe'"`；严禁并发启动或强杀用户打开的 Unity/Word/WPS。
  - 截图渲染**严禁加 `-nographics`**（否则全黑）；用 `Start-Process ... -PassThru` + `$p.WaitForExit(360000)`。
  - `EditorSceneManager.OpenScene(..., Single)` 必须在创建/加载 ScriptableObject/Material **之前**执行。
- **字体与 Shader 坑**：`simhei.ttf` 缺少 `✦`/`‹`/`›`（会渲染为 `□`），统一用 `◆`/`←`/`→`；URP 17 全局变量（`_EmoPlayerPos` 等）必须写在 `CBUFFER_START(UnityPerMaterial)` **之外**以兼容 SRP Batcher。
- **按键分工**：`WASD`/`Shift`/`Space`/右键拖动+滚轮、`E`/左键互动与微游玩、`1–4`/`R` 情绪共鸣轮盘、`Q` 唤出流光寻路、`Tab` 旅途手记、`Esc` 暂停。
- **PlayMode 多帧动态验证门禁**：凡修改交互 Shader、骨骼二次运动、角色移动/飞行或运镜脚本，不得仅依赖 EditMode 静态截图，必须跑 PlayMode/多帧步进验证（如站立花丛零拉伸 + 120 帧披风偏角收敛）。
- **开源标杆先行对照原则**：涉及草地交互、飞行手感、镜头演出或交互图表前，先横向对标 2–3 个成熟开源参考（如 *Small Magic* / *Petalwake* / *Majo no Tabitabi*），明确“借鉴项 vs 放弃项”再动手。

## 3. 按需阅读索引（渐进式加载，勿全量通读）
| 要做什么 | 只读这一份 |
|---|---|
| 了解当前最新状态、坐标、文件清单与待办 | `docs/HANDOFF.md` |
| 核对冻结需求、PANAS 题项与 27 列 CSV 字典 | `docs/specs/PRD_v2.1_Frozen.md` |
| 查 v4.0 原创主角、`ArtCatalog 10/10`、对照组与统计规格 | `docs/specs/Midterm_V4_Upgrade_Spec.md` |
| 查 v4.0 分波次工程执行提示词 | `docs/visual/V4_3D精修与数据分析_专业提示词.md` |
| 跑设计 B（AB/BA）/ 设计 A 三表 CSV 统计与 300 DPI 出图 | `tools/analyze_study_csv.py` |
| 查 3D 场景、Blender 资产、Shader 与三层物理规范 | `docs/visual/SmallMagic风_场景精修与完整物理_专业提示词.md` |
| 查 4 幕主线、5 套微游玩、2D 动漫 UI 与寻路规格 | `docs/visual/主线任务与唯美UI交互升级_专业提示词.md` |
| 查 Q1–Q3 最新验收结论与 30 张 1080p 截图路径 | `docs/visual/Q1_Q3_主线任务与唯美UI验收报告.md` |
| 运行一键体检 / Unity 39 项回归 / 日志与截图取证 | 读取技能 `.agents/skills/verify-emoreg/SKILL.md` |
| 修改或重构毕业论文、参考文献、图表或 `.docx` | 自动按需触发 `.agents/rules/thesis-and-writing.md` |
