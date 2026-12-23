# 正式产品需求规格说明书（PRD v2.1 · Frozen）

> 课题名称：基于 Unity 的情绪交互调控场景设计与实现  
> 唯一验收基准：`docs/refs/论文原始要求-全文.txt`、`docs/refs/开题报告-全文.txt`  
> 冻结日期：2026-12-23

---

## 1. 冻结核心决策（FD-01 ~ FD-06）

- **FD-01 唯一正式工程**：以 `EmoRegUnity/`（Unity 6000.3.23f1 + URP 17 + Input System + UGUI/TMP）为唯一主工程，仅精选复用字体、定制 Shader 与音轨。
- **FD-02 仓库整洁化**：旧 Codex 原型归档至 `archive/UnityDemo_CodexPrototype/`，旧草稿归档至 `archive/AgentKnowledgeDraft_Old/`，新增 `docs/` 与 `blender_assets/`。
- **FD-03 4+1 独立场景架构**：`00_Bootstrap_Menu`（主流程与 UI） + 4 个独立情绪调节子场景（晨曦花谷 / 暮色湖畔 / 雨雾深林 / 萤火幽谷），对照组复用对应情绪场景的中性静态基态。
- **FD-04 统一引导伙伴**：全系统统一为 **「林间花精灵（Flower Fairy）」**，替代早期草案中的“饺子”与旧版球体占位模型，作为 Blender P0 核心资产制作。
- **FD-05 范围收束**：移除独立“情绪之境”Y=600 浮空岛长时冒险与风圈飞行系统，将四境美术构想聚焦融入四条核心调节路径。
- **FD-06 情绪识别分层**：抽象 `IEmotionRecognizer`，落地 `PresetEmotionRecognizer` + `SimulatedEmotionRecognizer` + 预留 `WebcamFaceRecognizerStub`。

---

## 2. 三大使用模式与数据隔离

1. **正式研究模式（Formal Study）**：知情同意与匿名编号 → 实验组/对照组 → 情绪识别（预设/模拟） → PANAS 前测（20题 4×5） → 调节路径体验（默认 180s） → PANAS 后测 → 按路径定制结果解读 → 写入 `StudyRecords/Formal/` 三表 CSV。
2. **答辩快捷演示模式（Quick Demo）**：免填编号与同意书，可直选任意识别方式与 4 条路径（默认 60s，支持随时点击“完成体验进入后测”快速演示闭环），**绝不写入正式目录**（隔离写入内存或 `StudyRecords/Demo/`）。
3. **本地实验记录查看（Records）**：只读展示 `StudyRecords/Formal/` 已保存会话数、各路径分布、最近记录及一键打开本地文件夹按钮。

---

## 3. 两类核心情绪 × 四条调节路径 × 对照组矩阵

| 路径 ID | 核心情绪 | 调节目标 | 场景名称 | 环境动态演化（Progress 0→1） | 核心交互内核 | 花精灵引导角色职责 | 结果页维度解读重点 |
|---|---|---|---|---|---|---|---|
| `Happy_Maintain` | 高兴 | 维持积极情绪 | `01_Happy_DawnValley`<br>**晨曦花谷** | 暖金晨光、繁花草甸、柔和花瓣雨；随拾光保持明媚暖阳 | `CollectibleMoteKernel`（拾取 6 枚晨光光种）+ `ReflectionChoiceKernel`（记忆花灯正向锚定）+ 可选 15s 观景环绕 | 伴飞鼓励、拾取撒落微光粒子与轻提示 | **PA 维持高位**（积极情绪延续性） |
| `Happy_CalmDown` | 高兴 | 逐步平复情绪 | `02_Happy_DuskLake`<br>**暮色湖畔** | 暖橙晚霞平滑沉静为靛蓝暮色、镜面静水、湖畔微光灯笼 | `FairyBreathKernel`（与花精灵完成 4 轮 4-2-4 节律呼吸，相机柔和聚焦） | **核心领衔**：双翼与光环随吸气展开、停顿悬停、呼气收拢 | **PA 从高唤醒适度平稳回落**（说明兴奋度温和沉静） |
| `Sad_ToCalm` | 悲伤 | 回归平静状态 | `03_Sad_RainForest`<br>**雨雾深林** | 灰蓝冷调细雨浓雾逐步减雾止雨，视野清朗柔和 | `FogClearKernel`（靠近或点击驱散 6 团柔雾）+ 静心石台感官观察 | 轻声陪伴与非评判邀请气泡 | **NA 显著下降**（消极感受缓和趋势） |
| `Sad_ToPositive` | 悲伤 | 转向积极愉悦 | `04_Sad_FireflyGorge`<br>**萤火幽谷** | 深蓝星夜起步，每唤醒一座回声灯天色向破晓暖阳渐变、萤火渐盛 | `LightAwakenKernel`（依次点亮 3 座回声灯 + 拾取 5 枚微光）+ `ReflectionChoiceKernel`（温柔微行动） | 提灯引路、点灯时触发绕飞光效 | **NA 下降 + PA 提升**（双向转换指标提示） |
| `Control_FreeRoam` | 高兴 / 悲伤 | 自由探索对照 | 复用对应情绪默认场景（高兴→晨曦花谷；悲伤→雨雾深林） | 静态温和自然基态（不触发调节演化） | 仅保留漫游与环视，关闭任务目标与引导内核 | 仅入口中性问候，不干预 | 标注为对照组，用于统计对照比较 |

**共通安全与交互准则**：无失败惩罚、无排名、无高压倒计时；`WASD` 移动、`Shift` 跑步、`Space` 跳跃、**按住鼠标右键环视**（绝不强锁光标）、`E` 互动、`Esc` 随时暂停/安全退出；明确声明非医疗诊断/非心理治疗工具。

---

## 4. 情绪识别模块规格（`IEmotionRecognizer`）

- `PresetEmotionRecognizer`：手动预设“高兴/悲伤”，`confidence = 1.0`。
- `SimulatedEmotionRecognizer`：根据 `participant_id` 做确定性可复现判定，附带 1.2s 花精灵光环模拟判定过渡动效与模拟置信度（0.76–0.94），判定后自动高亮对应情绪的两条调节路径。
- `WebcamFaceRecognizerStub`：预留接口桩（规划 `WebCamTexture` + 本地 ONNX / HTTP 识别扩展），当前返回未启用说明，不阻塞首版流程。

---

## 5. PANAS 20 题量表冻结清单（Watson 1988 + 黄丽等 2003 20 题中文通行版）

> 5 点计分：`1=几乎没有`、`2=较少`、`3=中等`、`4=较强`、`5=非常强烈`；4 页 × 5 题；顶部进度条；未答完禁止翻页并高亮漏答行；支持返回修改。

| 题号 | 分页 | 维度 | 中文条目 | 原词 |
|---|---|---|---|---|
| 1 | P1 | PA | 感兴趣的 | Interested |
| 2 | P1 | NA | 心烦的 | Distressed |
| 3 | P1 | PA | 精神活跃的 | Excited |
| 4 | P1 | NA | 心神不宁的 | Upset |
| 5 | P1 | PA | 劲头足的 | Strong |
| 6 | P2 | NA | 内疚的 | Guilty |
| 7 | P2 | NA | 恐惧的 | Scared |
| 8 | P2 | NA | 敌意的 | Hostile |
| 9 | P2 | PA | 热情的 | Enthusiastic |
| 10 | P2 | PA | 自豪的 | Proud |
| 11 | P3 | NA | 易怒的 | Irritable |
| 12 | P3 | PA | 警觉的 | Alert |
| 13 | P3 | NA | 害羞的 | Ashamed |
| 14 | P3 | PA | 受鼓舞的 | Inspired |
| 15 | P3 | NA | 紧张的 | Nervous |
| 16 | P4 | PA | 意志坚定的 | Determined |
| 17 | P4 | PA | 专注的 | Attentive |
| 18 | P4 | NA | 坐立不安的 | Jittery |
| 19 | P4 | PA | 有活力的 | Active |
| 20 | P4 | NA | 害怕的 | Afraid |

- **质量校验标记**：
  - `straight_line_pre` / `straight_line_post`：20 题全选相同分值（`min == max`）。
  - `fast_survey_pre` / `fast_survey_post`：单次 20 题用时 `< 12s`。
  - `emotion_panas_match`：前测与输入情绪一致性核对（`consistent` / `mismatch`）。

---

## 6. 三表 CSV 数据字典（UTF-8 with BOM）

默认存储路径：`Application.persistentDataPath/StudyRecords/Formal/`（支持 `UNIEMOREG_DATA_ROOT` 环境变量覆盖）。

1. **`sessions.csv`**：`session_id, participant_id, group, run_mode, recognition_mode, input_emotion, recognition_confidence, regulation_path, scene_id, start_utc, end_utc, duration_sec, interaction_count, task_completed_count, task_total_count, task_completion_rate, pre_pa, pre_na, post_pa, post_na, delta_pa, delta_na, pre_survey_sec, post_survey_sec, emotion_panas_match, anomaly_flags, app_version`
2. **`panas_items.csv`**：`session_id, participant_id, stage, item_index, item_label, dimension, score`
3. **`events.csv`**：`session_id, participant_id, event_utc, elapsed_sec, event_type, target_id, detail`
