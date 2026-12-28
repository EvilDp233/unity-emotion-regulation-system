# -*- coding: utf-8 -*-
"""Generate 3 publication-grade 300-DPI Chapter 4 academic diagrams for EmoRegUnity thesis.

Uses Pillow (2x supersampling + LANCZOS downsampling) with Windows Microsoft YaHei fonts
to guarantee crisp anti-aliased Chinese typography, zero clipping, and clean academic styling.

Outputs (in docs/thesis/figures/):
  - fig_4_1_system_architecture.png   (三层解耦总体架构图)
  - fig_4_2_flow_state_machine.png    (10状态有限状态机与4+1实验对照闭环流程图)
  - fig_4_3_telemetry_er_schema.png   (本地三表UTF-8 BOM CSV数据存储E-R图)
"""

import os
import math
from PIL import Image, ImageDraw, ImageFont

OUT_DIR = r"E:\Uni-Emo-Reg_Sys\docs\thesis\figures"
FONT_REG = r"C:\Windows\Fonts\msyh.ttc"
FONT_BOLD = r"C:\Windows\Fonts\msyhbd.ttc"

# 2x supersampling scale factor for razor-sharp anti-aliased output
S = 2

# Cohesive academic color palette
C_BG = "#FFFFFF"
C_NAVY = "#1B365D"
C_NAVY_LIGHT = "#EBF2FA"
C_TEAL = "#136F78"
C_TEAL_LIGHT = "#E6F4F5"
C_GREEN = "#256D43"
C_GREEN_LIGHT = "#E9F5EE"
C_AMBER = "#9A5B00"
C_AMBER_LIGHT = "#FFF6E5"
C_PURPLE = "#5B3B8C"
C_PURPLE_LIGHT = "#F2ECFA"
C_SLATE = "#334155"
C_MUTED = "#64748B"
C_BORDER = "#CBD5E1"
C_SHADOW = "#E2E8F0"
C_RED_BORDER = "#B45309"


def fnt(size, bold=False):
    path = FONT_BOLD if bold else FONT_REG
    return ImageFont.truetype(path, int(size * S))


def sc(v):
    return int(round(v * S))


def draw_shadow_round_rect(draw, box, r=12, fill="#FFFFFF", outline="#94A3B8", width=2, shadow=True):
    x1, y1, x2, y2 = [sc(v) for v in box]
    rad = sc(r)
    w = max(1, sc(width))
    if shadow:
        off = sc(4)
        draw.rounded_rectangle([x1 + off, y1 + off, x2 + off, y2 + off], radius=rad, fill=C_SHADOW)
    draw.rounded_rectangle([x1, y1, x2, y2], radius=rad, fill=fill, outline=outline, width=w)


def draw_header_card(draw, box, header_text, lines, header_fill, body_fill, outline,
                     header_h=34, title_size=15, body_size=12.5, r=10, bullet="· "):
    x1, y1, x2, y2 = box
    draw_shadow_round_rect(draw, box, r=r, fill=body_fill, outline=outline, width=1.8, shadow=True)
    # Header bar (top rounded + bottom square overlap)
    hx1, hy1, hx2, hy2 = sc(x1), sc(y1), sc(x2), sc(y1 + header_h)
    rad = sc(r)
    draw.rounded_rectangle([hx1, hy1, hx2, hy2], radius=rad, fill=header_fill)
    draw.rectangle([hx1, hy2 - rad, hx2, hy2], fill=header_fill)
    # Re-draw crisp outer border
    draw.rounded_rectangle([sc(x1), sc(y1), sc(x2), sc(y2)], radius=rad, outline=outline, width=max(1, sc(1.8)))
    # Header text centered
    tf = fnt(title_size, bold=True)
    tb = draw.textbbox((0, 0), header_text, font=tf)
    tw, th = tb[2] - tb[0], tb[3] - tb[1]
    tx = hx1 + (hx2 - hx1 - tw) // 2
    ty = hy1 + (hy2 - hy1 - th) // 2 - sc(2)
    draw.text((tx, ty), header_text, font=tf, fill="#FFFFFF")

    # Body text lines
    bf = fnt(body_size, bold=False)
    cur_y = sc(y1 + header_h + 10)
    pad_x = sc(12)
    max_w = sc(x2 - x1 - 24)
    line_step = sc(body_size * 1.48)
    for item in lines:
        txt = (bullet + item) if bullet else item
        wrapped = wrap_text(draw, txt, bf, max_w)
        for wl in wrapped:
            draw.text((sc(x1) + pad_x, cur_y), wl, font=bf, fill="#1E293B")
            cur_y += line_step


def wrap_text(draw, text, font, max_w):
    """Token-aware wrapper: never splits an ASCII word or number across lines."""
    import re
    if draw.textlength(text, font=font) <= max_w:
        return [text]
    tokens = re.findall(r'[A-Za-z0-9_./:+≥≤\-]+|.', text)
    out = []
    cur = ""
    for tok in tokens:
        cand = cur + tok
        if draw.textlength(cand, font=font) > max_w and cur:
            out.append(cur.rstrip())
            cur = ("  " + tok.lstrip()) if tok.strip() else ""
        else:
            cur = cand
    if cur.strip():
        out.append(cur.rstrip())
    return out


def draw_centered_text(draw, box, text, size=14, bold=False, fill="#1E293B", line_gap=1.35):
    x1, y1, x2, y2 = [sc(v) for v in box]
    font = fnt(size, bold=bold)
    lines = text.split("\n")
    heights = []
    widths = []
    for ln in lines:
        bb = draw.textbbox((0, 0), ln, font=font)
        widths.append(bb[2] - bb[0])
        heights.append(bb[3] - bb[1])
    step = int(max(heights) * line_gap) if heights else 0
    total_h = sum(heights) + int((len(lines) - 1) * (max(heights) * (line_gap - 1.0)))
    y = y1 + (y2 - y1 - total_h) // 2 - sc(2)
    for ln, w, h in zip(lines, widths, heights):
        x = x1 + (x2 - x1 - w) // 2
        draw.text((x, y), ln, font=font, fill=fill)
        y += step


def draw_arrow(draw, p1, p2, color=C_SLATE, width=2.4, head=10, dashed=False):
    x1, y1 = sc(p1[0]), sc(p1[1])
    x2, y2 = sc(p2[0]), sc(p2[1])
    w = max(1, sc(width))
    ang = math.atan2(y2 - y1, x2 - x1)
    hs = sc(head)
    # Shorten line so tip hits p2 cleanly
    lx2 = x2 - int(hs * 0.75 * math.cos(ang))
    ly2 = y2 - int(hs * 0.75 * math.sin(ang))
    if not dashed:
        draw.line([(x1, y1), (lx2, ly2)], fill=color, width=w)
    else:
        dist = math.hypot(lx2 - x1, ly2 - y1)
        dash_len = sc(8)
        gap_len = sc(5)
        d = 0.0
        while d < dist:
            seg_end = min(dist, d + dash_len)
            sx = x1 + (lx2 - x1) * (d / dist)
            sy = y1 + (ly2 - y1) * (d / dist)
            ex = x1 + (lx2 - x1) * (seg_end / dist)
            ey = y1 + (ly2 - y1) * (seg_end / dist)
            draw.line([(sx, sy), (ex, ey)], fill=color, width=w)
            d += dash_len + gap_len
    # Arrowhead triangle
    left_ang = ang + math.radians(150)
    right_ang = ang - math.radians(150)
    pts = [
        (x2, y2),
        (x2 + hs * math.cos(left_ang), y2 + hs * math.sin(left_ang)),
        (x2 + hs * math.cos(right_ang), y2 + hs * math.sin(right_ang)),
    ]
    draw.polygon(pts, fill=color)


def draw_poly_arrow(draw, pts, color=C_SLATE, width=2.4, head=10, dashed=False):
    for i in range(len(pts) - 2):
        x1, y1 = sc(pts[i][0]), sc(pts[i][1])
        x2, y2 = sc(pts[i + 1][0]), sc(pts[i + 1][1])
        w = max(1, sc(width))
        if not dashed:
            draw.line([(x1, y1), (x2, y2)], fill=color, width=w)
        else:
            dist = math.hypot(x2 - x1, y2 - y1)
            dash_len, gap_len = sc(8), sc(5)
            d = 0.0
            while d < dist:
                seg_end = min(dist, d + dash_len)
                sx = x1 + (x2 - x1) * (d / dist)
                sy = y1 + (y2 - y1) * (d / dist)
                ex = x1 + (x2 - x1) * (seg_end / dist)
                ey = y1 + (y2 - y1) * (seg_end / dist)
                draw.line([(sx, sy), (ex, ey)], fill=color, width=w)
                d += dash_len + gap_len
    draw_arrow(draw, pts[-2], pts[-1], color=color, width=width, head=head, dashed=dashed)


def save_hi_res(img, filename):
    w, h = img.size
    final = img.resize((w // S, h // S), Image.Resampling.LANCZOS)
    out_path = os.path.join(OUT_DIR, filename)
    final.save(out_path, format="PNG", dpi=(300, 300), optimize=True)
    print(f"Saved {out_path} ({final.size[0]}x{final.size[1]}, {os.path.getsize(out_path)//1024} KB)")


# ==============================================================================
# Figure 4-1: System Three-Layer Decoupled Architecture Diagram
# ==============================================================================
def build_fig_4_1():
    W, H = 1600, 1020
    img = Image.new("RGB", (sc(W), sc(H)), C_BG)
    draw = ImageDraw.Draw(img)

    # Top title band
    draw_centered_text(draw, (40, 16, W - 40, 58),
                       "EmoRegUnity 情绪交互调控系统三层解耦总体架构（Unity 6000.3.23f1 / URP 17）",
                       size=21, bold=True, fill=C_NAVY)

    # Layer containers (leave right column x=1365..1565 for cross-cutting constraints)
    L_X1, L_X2 = 36, 1345

    layers = [
        {
            "y1": 74, "y2": 344,
            "tag": "表现与交互层\nPresentation &\nInteraction",
            "bg": "#F4F8FC", "border": C_NAVY, "tag_bg": C_NAVY,
            "cards": [
                ("2D 动漫花灵界面与 HUD", C_NAVY, C_NAVY_LIGHT, [
                    "AnimeSylva 羊皮纸主题与 19 项 2D 资产",
                    "四幕主线追踪栏、顶部指南针与 Tab 手记",
                    "1–4/R 情绪共鸣轮盘、Q 流光寻路提示",
                    "全流程自由光标与 Esc 无压暂停界面",
                ]),
                ("无缝箱庭 3D 场景与地标", C_NAVY, C_NAVY_LIGHT, [
                    "05_OpenWorld_SylvaRealm统一无缝箱庭",
                    "五区地标：大草原/晨曦花谷/暮色湖畔/雨雾深林/萤火幽谷",
                    "兼容01–04独立场景与双入口零破坏路由",
                    "434棵树干与129处岩崖/栈道/石阵碰撞体",
                ]),
                ("URP 17 渲染与三层轻量物理", C_NAVY, C_NAVY_LIGHT, [
                    "9套自定义URP17着色器与37项材质",
                    "草叶分拨与风灵波动（SRP Batcher兼容）",
                    "14盏摆动挂灯、12盏浮力水灯与2处上升气流",
                    "花精灵环飞伴随与无伤轻滑翔运动手感",
                ]),
                ("5 套具身微游玩与多通道声景", C_NAVY, C_NAVY_LIGHT, [
                    "美好定格、祈愿放灯与4-2-4节律呼吸共鸣",
                    "此刻感官着陆（3色光球）与回声灯序唤醒",
                    "1微光/2呼吸/3清风/4风翼情绪共鸣轮盘",
                    "零战斗、零血条、零跌落/溺水失败惩罚",
                ]),
            ],
        },
        {
            "y1": 392, "y2": 662,
            "tag": "核心业务调度层\nCore Domain &\nOrchestration",
            "bg": "#F2FAFA", "border": C_TEAL, "tag_bg": C_TEAL,
            "cards": [
                ("10 状态流程有限状态机", C_TEAL, C_TEAL_LIGHT, [
                    "AppFlowController驱动全链路状态迁移",
                    "Formal/Demo双轨节奏与硬封顶时间管理",
                    "Formal: ≥180s+4幕解锁 / 360s目标 / 480s上限",
                    "异常中断保护与会话状态幂等清理机制",
                ]),
                ("4+1 路径映射与对照组硬隔离", C_TEAL, C_TEAL_LIGHT, [
                    "高兴维持/平复、悲伤归静/转正四条引导路径",
                    "Control_FreeRoam对照组硬隔离门控",
                    "对照组屏蔽主线、指南针、光轨、轮盘与小游戏",
                    "确保“是否启用结构化引导”为唯一实验自变量",
                ]),
                ("四幕主线与流光寻路引擎", C_TEAL, C_TEAL_LIGHT, [
                    "MainQuestManager管理四幕情绪叙事推进",
                    "WindTrailGuide响应Q键唤出动态流光轨迹",
                    "地标触发器与10类主线/微游玩遥测事件发射",
                    "55个模块化C#脚本分14域低耦合组织",
                ]),
                ("内嵌中文 PANAS 与作答质控", C_TEAL, C_TEAL_LIGHT, [
                    "20题中文PANAS体验前后内嵌施测（零切出）",
                    "自动实时计算PA/NA总分及ΔPA、ΔNA差值",
                    "内置时长过短与直线作答异常标记（QA）",
                    "支持被试自选/主试设定与确定性测试桩",
                ]),
            ],
        },
        {
            "y1": 710, "y2": 970,
            "tag": "数据与资产持久层\nData, Assets &\nVerification",
            "bg": "#F4FAF6", "border": C_GREEN, "tag_bg": C_GREEN,
            "cards": [
                ("配置化资产与内容管线", C_GREEN, C_GREEN_LIGHT, [
                    "ScriptableObject 驱动路径、量表与环境参数",
                    "17 项 Blender 5.3.1 风格化 FBX 与 4 组贴图",
                    "SimHei 字体缺字零容忍与资产白盒审计清单",
                    "支持新路径与场景参数热扩展而不改主状态机",
                ]),
                ("三表 UTF-8 BOM 双目录存储", C_GREEN, C_GREEN_LIGHT, [
                    "sessions.csv 严格冻结 27 列汇总指标字段",
                    "panas_items.csv（40 行/次）与 events.csv 同源关联",
                    "EmoRegData/Formal 与 Demo 物理目录严格隔离",
                    "零 PII 脱敏设计，直接兼容 Excel/SPSS/Python 检验",
                ]),
                ("自动化批处理回归与取证管线", C_GREEN, C_GREEN_LIGHT, [
                    "Unity 批处理 39 项全自动校验（PASS=39, FAIL=0）",
                    "覆盖 4+1 路径、对照组隔离、物理碰撞与 CSV 字段",
                    "1080p 自动截图取证与 60 FPS 性能基线监测",
                    "可选多模态识别扩展边界（后续对接 BCI/面部模块）",
                ]),
            ],
        },
    ]

    for layer in layers:
        y1, y2 = layer["y1"], layer["y2"]
        draw_shadow_round_rect(draw, (L_X1, y1, L_X2, y2), r=14, fill=layer["bg"],
                               outline=layer["border"], width=2.2, shadow=False)
        # Left vertical layer badge
        tag_w = 136
        draw.rounded_rectangle([sc(L_X1 + 10), sc(y1 + 12), sc(L_X1 + 10 + tag_w), sc(y2 - 12)],
                               radius=sc(10), fill=layer["tag_bg"])
        draw_centered_text(draw, (L_X1 + 12, y1 + 12, L_X1 + 8 + tag_w, y2 - 12),
                           layer["tag"], size=15, bold=True, fill="#FFFFFF", line_gap=1.45)

        cards = layer["cards"]
        n = len(cards)
        inner_x1 = L_X1 + tag_w + 24
        inner_x2 = L_X2 - 16
        gap = 14
        cw = (inner_x2 - inner_x1 - gap * (n - 1)) / n
        for idx, (ctitle, hcol, bcol, clines) in enumerate(cards):
            cx1 = inner_x1 + idx * (cw + gap)
            cx2 = cx1 + cw
            draw_header_card(draw, (cx1, y1 + 14, cx2, y2 - 14), ctitle, clines,
                             header_fill=hcol, body_fill="#FFFFFF", outline=hcol,
                             header_h=34, title_size=14, body_size=12.0, r=9)

    # Inter-layer bidirectional / unidirectional arrows
    for ax in [340, 690, 1040]:
        draw_arrow(draw, (ax, 346), (ax, 390), color=C_NAVY, width=2.5, head=9)
        draw_arrow(draw, (ax + 24, 390), (ax + 24, 346), color=C_TEAL, width=2.5, head=9)
        draw_arrow(draw, (ax, 664), (ax, 708), color=C_TEAL, width=2.5, head=9)
        draw_arrow(draw, (ax + 24, 708), (ax + 24, 664), color=C_GREEN, width=2.5, head=9)

    # Labels between layers
    bf_lbl = fnt(12, bold=True)
    draw.text((sc(420), sc(358)), "交互输入 / 场景事件回调", font=bf_lbl, fill=C_NAVY)
    draw.text((sc(770), sc(358)), "状态驱动 / 视听与 UI 门控指令", font=bf_lbl, fill=C_TEAL)
    draw.text((sc(420), sc(676)), "会话快照 / 遥测落盘请求", font=bf_lbl, fill=C_TEAL)
    draw.text((sc(770), sc(676)), "配置读取 / 资产与量表加载", font=bf_lbl, fill=C_GREEN)

    # Right sidebar: Cross-cutting architectural invariants
    rx1, rx2 = 1368, 1566
    draw_shadow_round_rect(draw, (rx1, 74, rx2, 970), r=14, fill=C_AMBER_LIGHT,
                           outline=C_AMBER, width=2.2, shadow=True)
    draw.rounded_rectangle([sc(rx1), sc(74), sc(rx2), sc(126)], radius=sc(14), fill=C_AMBER)
    draw.rectangle([sc(rx1), sc(112), sc(rx2), sc(126)], fill=C_AMBER)
    draw.rounded_rectangle([sc(rx1), sc(74), sc(rx2), sc(970)], radius=sc(14), outline=C_AMBER, width=max(1, sc(2.2)))
    draw_centered_text(draw, (rx1, 76, rx2, 126), "横向工程约束与伦理红线", size=14.5, bold=True, fill="#FFFFFF")

    pillars = [
        ("无压可访问原则", "全程自由光标（None+Visible），零战斗与零失败惩罚，Esc随时暂停或安全退出。"),
        ("对照组纯净隔离", "Control_FreeRoam与实验组共享场景、时长与声景，代码级屏蔽全部引导要素。"),
        ("零 PII 与非医疗", "仅存匿名participant_id，不采姓名/学号或人脸；首屏显式标注非医疗辅助声明。"),
        ("单向分层解耦", "表现层不直写磁盘，数据层不反向依赖UI，便于测试与后续扩展多模态识别。"),
        ("高帧率性能约束", "URP17+SRP Batcher兼容，RTX4060笔记本1080p稳定运行≥60FPS。"),
    ]
    py = 142
    for ptitle, pdesc in pillars:
        draw_shadow_round_rect(draw, (rx1 + 12, py, rx2 - 12, py + 152), r=10,
                               fill="#FFFFFF", outline="#D97706", width=1.4, shadow=False)
        draw_centered_text(draw, (rx1 + 16, py + 6, rx2 - 16, py + 34), ptitle, size=13.5, bold=True, fill=C_AMBER)
        draw.line([(sc(rx1 + 24), sc(py + 36)), (sc(rx2 - 24), sc(py + 36))], fill="#FDE68A", width=sc(1.5))
        bf = fnt(12, bold=False)
        wrapped = wrap_text(draw, pdesc, bf, sc(rx2 - rx1 - 44))
        ty = sc(py + 44)
        for wl in wrapped:
            draw.text((sc(rx1 + 22), ty), wl, font=bf, fill="#334155")
            ty += sc(19)
        py += 164

    # Footer note
    draw_centered_text(draw, (40, 982, W - 40, 1010),
                       "注：系统核心源码共 55 个 C# 模块，分属 Core / Audio / Data / Emotion / Interaction / Quest / Scene / UI / Verification 等领域目录。",
                       size=12, bold=False, fill=C_MUTED)

    save_hi_res(img, "fig_4_1_system_architecture.png")


# ==============================================================================
# Figure 4-2: 10-State Finite State Machine & 4+1 Controlled Loop Diagram
# ==============================================================================
def build_fig_4_2():
    W, H = 1600, 980
    img = Image.new("RGB", (sc(W), sc(H)), C_BG)
    draw = ImageDraw.Draw(img)

    draw_centered_text(draw, (40, 16, W - 40, 56),
                       "AppFlowController 10 状态有限状态机与 4+1 实验/对照闭环流程",
                       size=21, bold=True, fill=C_NAVY)

    def state_box(x, y, w, h, code, title, sub, fill, border, title_col):
        draw_shadow_round_rect(draw, (x, y, x + w, y + h), r=11, fill=fill, outline=border, width=2.0, shadow=True)
        # Badge pill at top-left
        draw.rounded_rectangle([sc(x + 8), sc(y + 7), sc(x + w - 8), sc(y + 30)], radius=sc(6), fill=border)
        draw_centered_text(draw, (x + 8, y + 6, x + w - 8, y + 30), code, size=12.5, bold=True, fill="#FFFFFF")
        draw_centered_text(draw, (x + 8, y + 34, x + w - 8, y + 60), title, size=14.5, bold=True, fill=title_col)
        draw_centered_text(draw, (x + 8, y + 62, x + w - 8, y + h - 6), sub, size=11.5, bold=False, fill="#334155", line_gap=1.28)

    # Row 1: Initialization & Setup -> Emotion Input -> Pre-PANAS -> Route Selection
    # State 0: MainHub
    state_box(40, 92, 210, 128, "S0  MainHub", "主界面与声明", "非医疗知情声明\n入口选择与模式切换", C_NAVY_LIGHT, C_NAVY, C_NAVY)

    # State 1 & 2 stacked: FormalSetup / DemoSetup
    state_box(305, 76, 225, 96, "S1  FormalSetup", "正式实验配置", "匿名ID · 分组 · Formal目录", C_TEAL_LIGHT, C_TEAL, C_TEAL)
    state_box(305, 188, 225, 96, "S2  DemoSetup", "演示/试测配置", "快速体验 · Demo独立目录", "#EEF2FF", "#4338CA", "#3730A3")

    # State 3: Recognition (Emotion Baseline Input)
    state_box(590, 92, 245, 134, "S3  Recognition", "情绪基线输入", "被试自选/主试设定高兴或悲伤\n（含确定性测试桩与扩展口）", C_NAVY_LIGHT, C_NAVY, C_NAVY)

    # State 4: PanasPre
    state_box(895, 92, 260, 134, "S4  PanasPre", "前测中文 PANAS", "20 题 5 点计分内嵌施测\n自动记录 pre_pa / pre_na 与时长", C_PURPLE_LIGHT, C_PURPLE, C_PURPLE)

    # State 5: RouteSelection
    state_box(1215, 92, 340, 134, "S5  RouteSelection", "4+1 路径与实验组别路由", "依据情绪基线与实验分组锁定路径\n分离“有引导实验组”与“无引导对照组”", C_AMBER_LIGHT, C_AMBER, C_AMBER)

    # Row 1 arrows
    draw_poly_arrow(draw, [(250, 136), (278, 136), (278, 124), (305, 124)], color=C_TEAL)
    draw_poly_arrow(draw, [(250, 176), (278, 176), (278, 236), (305, 236)], color="#4338CA")
    draw_poly_arrow(draw, [(530, 124), (560, 124), (560, 145), (590, 145)], color=C_TEAL)
    draw_poly_arrow(draw, [(530, 236), (560, 236), (560, 175), (590, 175)], color="#4338CA")
    draw_arrow(draw, (835, 159), (895, 159), color=C_NAVY)
    draw_arrow(draw, (1155, 159), (1215, 159), color=C_PURPLE)

    # Row 2: State 6 RegulationPlay (Expanded Split Box showing Experimental 4 Paths vs Control Hard Isolation)
    reg_x1, reg_y1, reg_x2, reg_y2 = 40, 326, 1555, 650
    draw_shadow_round_rect(draw, (reg_x1, reg_y1, reg_x2, reg_y2), r=14, fill="#F8FAFC", outline=C_TEAL, width=2.4, shadow=True)
    # Header strip of S6
    draw.rounded_rectangle([sc(reg_x1), sc(reg_y1), sc(reg_x2), sc(reg_y1 + 42)], radius=sc(14), fill=C_TEAL)
    draw.rectangle([sc(reg_x1), sc(reg_y1 + 28), sc(reg_x2), sc(reg_y1 + 42)], fill=C_TEAL)
    draw.rounded_rectangle([sc(reg_x1), sc(reg_y1), sc(reg_x2), sc(reg_y2)], radius=sc(14), outline=C_TEAL, width=max(1, sc(2.4)))
    draw_centered_text(draw, (reg_x1, reg_y1 + 2, reg_x2, reg_y1 + 42),
                       "S6  RegulationPlay — 沉浸式箱庭调控主阶段（Formal 双轨：≥180 s 且 4 幕完成解锁后测 / 360 s 目标 / 480 s 硬封顶；Demo：120 s）",
                       size=14.5, bold=True, fill="#FFFFFF")

    # Arrow from S5 down into S6
    draw_poly_arrow(draw, [(1385, 226), (1385, 276), (798, 276), (798, 326)], color=C_AMBER, width=2.8)
    draw.text((sc(816), sc(282)), "唯一自变量门控：是否启用结构化交互引导（其余场景、音乐、时长与量表完全一致）",
              font=fnt(12.5, bold=True), fill=C_AMBER)

    # Left sub-container: Experimental Group (4 Paths)
    exp_x1, exp_y1, exp_x2, exp_y2 = 62, 384, 1068, 632
    draw_shadow_round_rect(draw, (exp_x1, exp_y1, exp_x2, exp_y2), r=11, fill="#F0F9FF", outline=C_NAVY, width=1.8, shadow=False)
    draw_centered_text(draw, (exp_x1, exp_y1 + 6, exp_x2, exp_y1 + 34),
                       "实验组（Experimental）：4 条 Gross 过程模型引导路径 + 4 幕主线 + 5 套微游玩 + 指南针/Q 光轨/情绪轮盘/Tab 手记",
                       size=13.5, bold=True, fill=C_NAVY)

    paths = [
        ("高兴 → 维持积极\nHappy_Maintain", "南·晨曦花谷（DawnMeadow）\n策略：情境修正+注意分配\n交互：拾光、美好定格、记忆花灯\n目标：维持高位PA", "#E0F2FE", "#0369A1"),
        ("高兴 → 逐步平复\nHappy_CalmDown", "西·暮色湖畔（DuskLake）\n策略：反应调整\n交互：轻放3盏祈愿灯、4-2-4呼吸共鸣\n目标：PA适度回落、保持平稳", "#E0F7FA", "#0F766E"),
        ("悲伤 → 回归平静\nSad_ToCalm", "北·雨雾深林（RainForest）\n策略：情境修正+感官着陆\n交互：驱散6团柔雾、3色光球着陆\n目标：显著降低NA", "#ECFDF5", "#047857"),
        ("悲伤 → 转向积极\nSad_ToPositive", "东·萤火幽谷（FireflyGorge）\n策略：认知重评+意义建构\n交互：回声灯序唤醒、拾萤与破晓行动\n目标：NA下降且PA回升", "#FEF3C7", "#B45309"),
    ]
    px = exp_x1 + 14
    pw = (exp_x2 - exp_x1 - 14 * 2 - 12 * 3) / 4
    for pt, pd, pbg, pbd in paths:
        draw_shadow_round_rect(draw, (px, exp_y1 + 42, px + pw, exp_y2 - 14), r=9, fill=pbg, outline=pbd, width=1.6, shadow=False)
        draw_centered_text(draw, (px + 4, exp_y1 + 48, px + pw - 4, exp_y1 + 92), pt, size=12.5, bold=True, fill=pbd)
        draw.line([(sc(px + 12), sc(exp_y1 + 94)), (sc(px + pw - 12), sc(exp_y1 + 94))], fill=pbd, width=sc(1.2))
        draw_centered_text(draw, (px + 6, exp_y1 + 100, px + pw - 6, exp_y2 - 18), pd, size=11.5, bold=False, fill="#1E293B", line_gap=1.35)
        px += pw + 12

    # Right sub-container: Control Group (Hard Isolation)
    ctl_x1, ctl_y1, ctl_x2, ctl_y2 = 1092, 384, 1534, 632
    draw_shadow_round_rect(draw, (ctl_x1, ctl_y1, ctl_x2, ctl_y2), r=11, fill="#FEF2F2", outline="#B91C1C", width=1.8, shadow=False)
    draw_centered_text(draw, (ctl_x1 + 8, ctl_y1 + 6, ctl_x2 - 8, ctl_y1 + 36),
                       "对照组（Control）：Control_FreeRoam 硬隔离",
                       size=13.5, bold=True, fill="#991B1B")
    ctl_lines = [
        "共享一致条件：同一无缝箱庭、同一光照声景、",
        "相同停留时长与相同前后测 PANAS 施测流程。",
        "代码级强制屏蔽（0 泄露）：",
        "× 隐藏主线追踪栏与四幕剧情弹窗",
        "× 隐藏顶部指南针、3D 路标与 Q 键流光寻路",
        "× 禁用 5 套微游玩机关、情绪轮盘与 Tab 手记",
        "研究作用：剥离画面新奇度，检验引导净效应。",
    ]
    bf_c = fnt(12, bold=False)
    cy = sc(ctl_y1 + 46)
    for idx, cl in enumerate(ctl_lines):
        col = "#991B1B" if cl.startswith("×") or cl.startswith("代码级") else "#1E293B"
        f_use = fnt(12, bold=(idx == 2)) if idx in (2, 6) else bf_c
        draw.text((sc(ctl_x1 + 16), cy), cl, font=f_use, fill=col)
        cy += sc(25)

    # Row 3: Post-PANAS -> Result -> Records / Loop back to MainHub + Global Esc Pause Banner
    state_box(1135, 720, 290, 128, "S7  PanasPost", "后测中文 PANAS", "体验结束自动触发 20 题后测\n实时校验时长与直线作答标记", C_PURPLE_LIGHT, C_PURPLE, C_PURPLE)
    state_box(760, 720, 310, 128, "S8  Result", "会话总结与三表落盘", "计算 ΔPA / ΔNA 并展示中性摘要\n按 Formal/Demo 分目录写入 3 表 CSV", C_GREEN_LIGHT, C_GREEN, C_GREEN)
    state_box(390, 720, 300, 128, "S9  Records", "历史记录与日志查阅", "脱敏查看本地会话列表与质控标记\n支持一键打开 CSV 目录供 SPSS/Python 分析", C_NAVY_LIGHT, C_NAVY, C_NAVY)

    # Esc Safe Pause Callout Box (bottom-left)
    draw_shadow_round_rect(draw, (40, 720, 320, 848), r=11, fill="#FFFBEB", outline=C_RED_BORDER, width=2.0, shadow=False)
    draw_centered_text(draw, (48, 728, 312, 760), "全局无压暂停叠加态（Esc 键）", size=13.5, bold=True, fill=C_RED_BORDER)
    draw_centered_text(draw, (48, 762, 312, 842), "体验期间随时挂起计时与场景运动\n支持“继续体验”或“安全退出并记录中止”\n零失败惩罚 · 全程保持可见自由光标", size=11.5, bold=False, fill="#334155", line_gap=1.32)

    # Arrows connecting S6 -> S7 -> S8 -> S9 -> S0 and S8 -> S0
    draw_poly_arrow(draw, [(1280, 650), (1280, 720)], color=C_PURPLE, width=2.6)
    draw.text((sc(1292), sc(672)), "解锁后测 / 到达时限", font=fnt(12, bold=True), fill=C_PURPLE)
    draw_arrow(draw, (1135, 784), (1070, 784), color=C_GREEN, width=2.6)
    draw_arrow(draw, (760, 784), (690, 784), color=C_NAVY, width=2.4)
    # Dashed bidirectional arrow between S6 and Esc Pause
    draw_arrow(draw, (180, 650), (180, 720), color=C_RED_BORDER, width=2.2, dashed=True)
    draw_arrow(draw, (200, 720), (200, 650), color=C_RED_BORDER, width=2.2, dashed=True)
    draw.text((sc(210), sc(672)), "Esc 挂起/恢复", font=fnt(11.5, bold=True), fill=C_RED_BORDER)

    # Return loop from S8 / S9 back to S0 MainHub (clean bottom-left rail)
    draw_poly_arrow(draw, [(915, 848), (915, 898), (18, 898), (18, 156), (40, 156)], color=C_MUTED, width=2.0, dashed=True)
    draw.line([(sc(540), sc(848)), (sc(540), sc(898))], fill=C_MUTED, width=sc(2.0))
    draw.text((sc(420), sc(906)), "完成会话或查阅记录后返回主界面（S0 MainHub），支持连续多轮正式实验或演示",
              font=fnt(12.5, bold=False), fill=C_MUTED)

    save_hi_res(img, "fig_4_2_flow_state_machine.png")


# ==============================================================================
# Figure 4-3: Three-Table UTF-8 BOM CSV Telemetry E-R Schema Diagram
# ==============================================================================
def build_fig_4_3():
    W, H = 1600, 960
    img = Image.new("RGB", (sc(W), sc(H)), C_BG)
    draw = ImageDraw.Draw(img)

    draw_centered_text(draw, (40, 16, W - 40, 56),
                       "本地三表 UTF-8 BOM CSV 实验数据实体关联（E-R）与双目录隔离架构",
                       size=21, bold=True, fill=C_NAVY)

    def draw_er_table(x, y, w, title, subtitle, groups, header_col, border_col):
        # Calculate height dynamically
        row_h = 26
        grp_h = 24
        hdr_h = 54
        total_h = hdr_h + 10
        for gname, rows in groups:
            if gname:
                total_h += grp_h
            total_h += len(rows) * row_h
        total_h += 12

        draw_shadow_round_rect(draw, (x, y, x + w, y + total_h), r=11, fill="#FFFFFF", outline=border_col, width=2.2, shadow=True)
        draw.rounded_rectangle([sc(x), sc(y), sc(x + w), sc(y + hdr_h)], radius=sc(11), fill=header_col)
        draw.rectangle([sc(x), sc(y + hdr_h - 14), sc(x + w), sc(y + hdr_h)], fill=header_col)
        draw.rounded_rectangle([sc(x), sc(y), sc(x + w), sc(y + total_h)], radius=sc(11), outline=border_col, width=max(1, sc(2.2)))

        draw_centered_text(draw, (x + 10, y + 4, x + w - 10, y + 30), title, size=15, bold=True, fill="#FFFFFF")
        draw_centered_text(draw, (x + 10, y + 29, x + w - 10, y + 51), subtitle, size=11.5, bold=False, fill="#E2E8F0")

        cy = y + hdr_h + 6
        f_grp = fnt(11.5, bold=True)
        f_col = fnt(12, bold=True)
        f_desc = fnt(11.5, bold=False)

        for gname, rows in groups:
            if gname:
                draw.rectangle([sc(x + 2), sc(cy), sc(x + w - 2), sc(cy + grp_h - 2)], fill="#F1F5F9")
                draw.text((sc(x + 12), sc(cy + 3)), gname, font=f_grp, fill=header_col)
                cy += grp_h
            for col_name, col_type, col_note in rows:
                is_key = col_type in ("PK", "FK")
                if is_key:
                    draw.rectangle([sc(x + 2), sc(cy), sc(x + w - 2), sc(cy + row_h - 2)], fill="#FFFBEB")
                # Key badge or bullet
                badge_col = "#B45309" if col_type == "PK" else ("#1D4ED8" if col_type == "FK" else "#64748B")
                draw.text((sc(x + 12), sc(cy + 4)), col_type, font=fnt(10.5, bold=True), fill=badge_col)
                draw.text((sc(x + 56), sc(cy + 3)), col_name, font=f_col if is_key else fnt(11.5, bold=False), fill="#0F172A")
                draw.text((sc(x + w * 0.54), sc(cy + 3)), col_note, font=f_desc, fill="#475569")
                draw.line([(sc(x + 10), sc(cy + row_h - 1)), (sc(x + w - 10), sc(cy + row_h - 1))], fill="#E2E8F0", width=sc(1))
                cy += row_h
        return total_h

    # Left Entity: sessions.csv (all 27 exact columns, cleanly grouped!)
    sess_groups = [
        ("① 主键与实验分组元数据（7 列）", [
            ("session_id", "PK", "全局唯一会话编号（UUID）"),
            ("participant_id", "STR", "脱敏匿名被试编号（零 PII）"),
            ("group / run_mode", "ENUM", "Exp|Control / Formal|Demo"),
            ("recognition_mode", "ENUM", "Preset|Simulated|WebcamFace"),
            ("input_emotion / confidence", "STR/F", "初始情绪（Happy|Sad）与置信度"),
        ]),
        ("② 路径路由与交互统计（9 列）", [
            ("regulation_path / scene_id", "STR", "4+1 路径 ID 与目标场景名"),
            ("start_utc / end_utc", "ISO", "UTC 起止时间戳"),
            ("duration_sec", "FLOAT", "有效场景体验时长（秒）"),
            ("interaction_count", "INT", "交互触发总次数"),
            ("task_completed / total / rate", "INT/F", "完成任务数、总数与完成率"),
        ]),
        ("③ PANAS 前后测汇总与质控（11 列）", [
            ("pre_pa / pre_na", "INT", "前测积极/消极情感分（10–50）"),
            ("post_pa / post_na", "INT", "后测积极/消极情感分（10–50）"),
            ("delta_pa / delta_na", "INT", "前后测净差值（post − pre）"),
            ("pre_survey_sec / post_survey_sec", "FLOAT", "前后测作答耗时（秒）"),
            ("emotion_panas_match", "STR", "初始情绪与前测 PA/NA 一致性"),
            ("anomaly_flags / app_version", "STR", "敷衍作答质控标记与版本号"),
        ]),
    ]
    h_sess = draw_er_table(46, 86, 680,
                           "sessions.csv（主会话汇总表 · 严格冻结 27 列）",
                           "每完成一次完整体验追加 1 行，直接用于 SPSS / Python 配对 t 检验与 Wilcoxon 检验",
                           sess_groups, C_NAVY, C_NAVY)

    # Top-Right Entity: panas_items.csv (exact 7 columns)
    items_groups = [
        ("主外键与量表逐题字段（7 列 · 每次会话固定写入 40 行）", [
            ("session_id", "FK", "关联 sessions.session_id"),
            ("participant_id", "STR", "脱敏匿名被试编号"),
            ("stage", "ENUM", "施测阶段：pre（前测）| post（后测）"),
            ("item_index", "INT", "条目序号 1–20（邱林中文修订版）"),
            ("item_label", "STR", "情绪形容词条目（如“感兴趣的”）"),
            ("dimension", "ENUM", "所属维度：PA（积极）| NA（消极）"),
            ("score", "INT", "Likert 5 点评分（1–5 整数）"),
        ]),
    ]
    draw_er_table(874, 86, 680,
                  "panas_items.csv（PANAS 逐题明细表 · 7 列）",
                  "支持 Cronbach's α 内部一致性信度复算与单题级作答质量审查",
                  items_groups, C_PURPLE, C_PURPLE)

    # Bottom-Right Entity: events.csv (exact 7 columns)
    ev_groups = [
        ("主外键与交互遥测时序字段（7 列 · 每次会话写入 N 行）", [
            ("session_id", "FK", "关联 sessions.session_id"),
            ("participant_id", "STR", "脱敏匿名被试编号"),
            ("event_utc", "ISO", "事件触发 UTC 时间戳"),
            ("elapsed_sec", "FLOAT", "相对会话起点的单调经过秒数"),
            ("event_type", "STR", "事件类型（含 10 类主线/微游玩事件）"),
            ("target_id", "STR", "触发对象 ID（地标/小游戏/路标）"),
            ("detail", "STR", "结构化附加负载（节奏/完成态等）"),
        ]),
    ]
    draw_er_table(874, 434, 680,
                  "events.csv（交互与主线遥测事件表 · 7 列）",
                  "记录呼吸周期、微游玩完成、光轨唤出、对照组隔离校验等全链路行为轨迹",
                  ev_groups, C_TEAL, C_TEAL)

    # E-R Relationship connectors (1 : 40 and 1 : N)
    # sessions -> panas_items
    draw_poly_arrow(draw, [(726, 200), (800, 200), (800, 178), (874, 178)], color=C_PURPLE, width=2.8)
    # Draw cardinality badges
    draw_shadow_round_rect(draw, (744, 152, 856, 186), r=8, fill=C_PURPLE_LIGHT, outline=C_PURPLE, width=1.6, shadow=False)
    draw_centered_text(draw, (744, 152, 856, 186), "1  :  40 行", size=13, bold=True, fill=C_PURPLE)
    draw.text((sc(754), sc(208)), "session_id 关联", font=fnt(11.5, bold=False), fill=C_PURPLE)

    # sessions -> events
    draw_poly_arrow(draw, [(726, 480), (800, 480), (800, 526), (874, 526)], color=C_TEAL, width=2.8)
    draw_shadow_round_rect(draw, (744, 496, 856, 530), r=8, fill=C_TEAL_LIGHT, outline=C_TEAL, width=1.6, shadow=False)
    draw_centered_text(draw, (744, 496, 856, 530), "1  :  N 行", size=13, bold=True, fill=C_TEAL)
    draw.text((sc(754), sc(456)), "session_id 关联", font=fnt(11.5, bold=False), fill=C_TEAL)

    # Bottom Physical Storage Isolation Strip
    by1, by2 = 776, 932
    draw_shadow_round_rect(draw, (46, by1, 1554, by2), r=12, fill="#F8FAFC", outline=C_GREEN, width=2.0, shadow=False)
    draw.rounded_rectangle([sc(46), sc(by1), sc(286), sc(by2)], radius=sc(12), fill=C_GREEN)
    draw.rectangle([sc(270), sc(by1), sc(286), sc(by2)], fill=C_GREEN)
    draw_centered_text(draw, (52, by1 + 10, 280, by2 - 10),
                       "双目录物理隔离\n与数据合规保障", size=15, bold=True, fill="#FFFFFF", line_gap=1.4)

    iso_boxes = [
        ("Formal 正式实验目录", "persistentDataPath/EmoRegData/Formal/\n仅写入正式对照实验会话；严禁演示或调试脚本污染。", C_GREEN_LIGHT, C_GREEN),
        ("Demo 演示与试测目录", "persistentDataPath/EmoRegData/Demo/\n独立存放答辩演示与预试测记录，支持随时清空重置。", "#EEF2FF", "#4338CA"),
        ("UTF-8 BOM 与零 PII 红线", "统一采用 UTF-8 with BOM 编码（Excel 直开零乱码）；\n全程不采集姓名、手机号、学号或面部图像，严守隐私伦理。", C_AMBER_LIGHT, C_AMBER),
    ]
    ix = 304
    iw = (1536 - 304 - 16 * 2) / 3
    for ititle, idesc, ibg, ibd in iso_boxes:
        draw_shadow_round_rect(draw, (ix, by1 + 14, ix + iw, by2 - 14), r=9, fill=ibg, outline=ibd, width=1.6, shadow=False)
        draw_centered_text(draw, (ix + 8, by1 + 22, ix + iw - 8, by1 + 52), ititle, size=13.5, bold=True, fill=ibd)
        draw_centered_text(draw, (ix + 10, by1 + 56, ix + iw - 10, by2 - 22), idesc, size=11.5, bold=False, fill="#1E293B", line_gap=1.35)
        ix += iw + 16

    save_hi_res(img, "fig_4_3_telemetry_er_schema.png")


if __name__ == "__main__":
    os.makedirs(OUT_DIR, exist_ok=True)
    build_fig_4_1()
    build_fig_4_2()
    build_fig_4_3()
    print("ALL 3 CHAPTER 4 DIAGRAMS GENERATED SUCCESSFULLY.")
