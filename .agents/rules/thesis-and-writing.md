---
trigger: model_decision
description: Apply when editing, reviewing, formatting, or rebuilding the undergraduate thesis draft, midterm self-evaluation, references, figures, or Gezida submission materials under docs/thesis/.
---

# 论文撰写、引用合规与中期核查规范（按需加载）

- **时间与平台**：华南师范大学人工智能学院软件工程 2027 届本科毕业论文，格子达管理系统中期检查提交窗口为 **`2027-01-04` 至 `2027-01-11`**。
- **引用国标（GB/T 7714—2025）**：
  - 已于 `2026-07-01` 正式实施（替代 2015 版）；全文统一采用**顺序编码制**，正文首次出现序号必须严格从 `[1]` 单调递增至 `[33]`。
  - 保留已纠错文献 `[24]`（原开题 `[22]` 误标）：`LAU H M, SMIT J H, FLEMING T M, et al. Serious Games for Mental Health: Are They Accessible, Feasible, and Effective? A Systematic Review and Meta-Analysis[J]. Frontiers in Psychiatry, 2017, 7: 209.`
  - 禁止出现未引用文献、悬空编号或混用 APA/著者—出版年制；多语种姓名保留准确原文写法。
- **格子达 2026-11 AIGC 检测提示**：平台已重点升级**英文段落 AIGC 检测能力**。英文 `Abstract` 与正文参考段落必须提醒用户**结合个人理解自主重写**，保留修改草稿备查；严禁代为捏造“已人工改写完毕”结论。
- **学术诚信与写实红线**：
  - **严禁虚构**真人 PANAS 前后测统计结果、p 值、效应量或表 6-2 人工黑盒实测日志；未开展部分如实标注为 Phase 3 待补。
  - 所有工程数值（脚本数、Shader 数、FBX 数、Collider 数、`PASS=39, FAIL=0` 等）必须与仓库文件及 `EmoRegUnity/BuildLogs/emoreguni_validation_report.txt` 完全一致。
- **Word `.docx` 重构命令**：
  `& "C:\Users\hyr\AppData\Local\Programs\Python\Python311\python.exe" "E:\Uni-Emo-Reg_Sys\docs\thesis\build_scnu_docx.py"`
  - 执行后核对审计输出：`Reference count: 33`、`First-appearance sequence ok (1..33): True`、`Uncited: []`、`Dangling: []`、`Leftover $math$: 0`、`Leftover **bold**: 0`。
  - 若目标 `.docx` 被用户打开的 Word/WPS 占用，**严禁强杀用户进程**，允许脚本安全另存或提示用户关闭后重跑。
- **插图来源**：仅使用经实机验证的 `E:\Uni-Emo-Reg_Sys\docs\thesis\figures\` 下 `1920×1080` PNG（当前共 `18` 张 `fig_5_1`–`fig_5_18`）。
