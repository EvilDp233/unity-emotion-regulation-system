# EmoRegUnity 离线统计分析与出图工具（`tools/`）

`analyze_study_csv.py` 严格对齐论文第 6.4 节定稿的**设计 B（个体内 AB/BA 交叉平衡对照，目标 $N = 10\text{–}12$）**统计链，并兼容**设计 A（组间独立对照）**。

## 核心特点
- **纯 Python 标准库统计内核**：零第三方统计依赖（同时兼容本机 Python 3.9 与 Python 3.11）。
- **自动审计与质控**：校验三表 CSV 列数（`sessions.csv` 27 列 / `panas_items.csv` 7 列 / `events.csv` 7 列），自动剔除 `straight_line_*` / `fast_survey_*`（< 12s）敷衍作答并报告剔除明细。
- **完整统计决策链**：Cronbach's α（式 6-2）→ AB/BA 平衡与洗脱期（< 24h）核查 → Shapiro-Wilk 正态性检验 → 配对 $t$ / Cohen's $d_z$ 或 Wilcoxon 符号秩 / $r = |Z|/\sqrt{N}$ + 95% CI（兼容独立 Welch $t$ / Hedges' $g$ 与 Mann-Whitney $U$）。
- **300 DPI 中文出版级图**：借助 Pillow + `msyh.ttc` 2× 超采样输出 `fig_6_1_pre_post_pa_na.png`、`fig_6_2_exp_vs_control_delta.png`、`fig_6_3_telemetry_engagement.png`。

## 常用命令
```powershell
# 1. Phase 3 真人实测完成后，一键出表 6-3 与 3 张高清中文统计图
& "C:\Users\hyr\AppData\Local\Programs\Python\Python39\python.exe" "E:\Uni-Emo-Reg_Sys\tools\analyze_study_csv.py" --data-dir "<正式研究目录>" --out-dir "E:\Uni-Emo-Reg_Sys\StudyRecords\AnalysisOut"

# 2. 管线自测（强制加注合成数据水印，绝不用于论文实证）
& "C:\Users\hyr\AppData\Local\Programs\Python\Python39\python.exe" "E:\Uni-Emo-Reg_Sys\tools\analyze_study_csv.py" --synthetic-self-test
```
