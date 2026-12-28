#!/usr/bin/env python3
"""
Generate high-resolution, 2x-supersampled, analytically anti-aliased
Genshin x Zelda x Botanical Gold-Filigree 2D UI assets for EmoRegUnity.

Output directory:
  E:\\Uni-Emo-Reg_Sys\\EmoRegUnity\\Assets\\_Project\\Resources\\EmoReg\\AnimeSylva\\
    Frames/  (6 PNGs)
    Icons/   (9 PNGs)
"""

import math
import os
import numpy as np
from PIL import Image

OUT_ROOT = r"E:\Uni-Emo-Reg_Sys\EmoRegUnity\Assets\_Project\Resources\EmoReg\AnimeSylva"
FRAMES_DIR = os.path.join(OUT_ROOT, "Frames")
ICONS_DIR = os.path.join(OUT_ROOT, "Icons")

# ---------------------------------------------------------------------------
# Color Palette (0..1 float RGB)
# ---------------------------------------------------------------------------
def hex_rgb(h: str):
    h = h.lstrip("#")
    return np.array([int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16)], dtype=np.float32) / 255.0


DEEP_GLASS = hex_rgb("#122421")
DEEP_GLASS_TOP = hex_rgb("#1A3530")
DEEP_GLASS_BOT = hex_rgb("#0D1C19")
PARCHMENT = hex_rgb("#F6F4E8")
PARCHMENT_WARM = hex_rgb("#ECE7D1")
PARCHMENT_CENTER = hex_rgb("#FAF8F0")
CELESTIAL_GOLD = hex_rgb("#E3C47D")
GOLD_BRIGHT = hex_rgb("#FFF1C7")
GOLD_DEEP = hex_rgb("#B58E47")
GOLD_SHADOW = hex_rgb("#684E22")
DEW_CYAN = hex_rgb("#5AE6EE")
CYAN_BRIGHT = hex_rgb("#E3FDFF")
MEADOW_EMERALD = hex_rgb("#2A7A63")
INK = hex_rgb("#1B3635")
IVORY = hex_rgb("#FFFDF4")
DAWN_AMBER = hex_rgb("#F6C574")
DAWN_BLUSH = hex_rgb("#FBE6C2")
DUSK_BLUE = hex_rgb("#7CB8E8")
RAIN_MIST = hex_rgb("#7AD8CE")
FIREFLY_WARM = hex_rgb("#FFD58A")
FIREFLY_ROSE = hex_rgb("#F5A98C")


# ---------------------------------------------------------------------------
# Core Float32 RGBA Canvas & Analytical SDF Helpers
# ---------------------------------------------------------------------------
def new_canvas(w: int, h: int):
    return np.zeros((h, w, 4), dtype=np.float32)


def make_grid(w: int, h: int):
    """Centered pixel coordinate grid (px, py) with origin at canvas center."""
    xs = np.arange(w, dtype=np.float32) + 0.5 - w * 0.5
    ys = np.arange(h, dtype=np.float32) + 0.5 - h * 0.5
    return np.meshgrid(xs, ys)


def smoothstep(edge0, edge1, x):
    t = np.clip((x - edge0) / (edge1 - edge0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def aa_fill(sdf, aa=1.25):
    return np.clip(0.5 - sdf / aa, 0.0, 1.0)


def aa_stroke(sdf, half_width, aa=1.25):
    return np.clip(0.5 - (np.abs(sdf) - half_width) / aa, 0.0, 1.0)


def over(canvas, rgb, alpha):
    """Exact straight-alpha Porter-Duff 'src over dst' in float32."""
    a = np.clip(alpha, 0.0, 1.0)
    if np.ndim(rgb) == 1:
        src_r = np.broadcast_to(rgb[0], a.shape)
        src_g = np.broadcast_to(rgb[1], a.shape)
        src_b = np.broadcast_to(rgb[2], a.shape)
    else:
        src_r, src_g, src_b = rgb[..., 0], rgb[..., 1], rgb[..., 2]

    dst_a = canvas[..., 3]
    out_a = a + dst_a * (1.0 - a)
    safe_a = np.where(out_a > 1e-6, out_a, 1.0)

    canvas[..., 0] = (src_r * a + canvas[..., 0] * dst_a * (1.0 - a)) / safe_a
    canvas[..., 1] = (src_g * a + canvas[..., 1] * dst_a * (1.0 - a)) / safe_a
    canvas[..., 2] = (src_b * a + canvas[..., 2] * dst_a * (1.0 - a)) / safe_a
    canvas[..., 3] = out_a
    return canvas


def add_glow(canvas, rgb, alpha):
    """Soft luminous glow composited cleanly without dark edges."""
    return over(canvas, rgb, alpha)


def gold_luster(px, py, w, h):
    """Directional metallic Celestial Gold sheen across canvas."""
    t = np.clip(0.5 + (px / max(w, 1)) * 0.55 + (py / max(h, 1)) * 0.65, 0.0, 1.0)
    # Top-left bright champagne -> mid Celestial Gold -> bottom-right antique gold
    hi = smoothstep(0.55, 0.0, t)[..., None]
    lo = smoothstep(0.45, 1.0, t)[..., None]
    base = CELESTIAL_GOLD[None, None, :]
    col = base * (1.0 - hi * 0.55 - lo * 0.42) + GOLD_BRIGHT[None, None, :] * (hi * 0.55) + GOLD_DEEP[None, None, :] * (lo * 0.42)
    return np.clip(col, 0.0, 1.0)


def sd_rounded_box(px, py, hw, hh, r):
    qx = np.abs(px) - (hw - r)
    qy = np.abs(py) - (hh - r)
    outside = np.hypot(np.maximum(qx, 0.0), np.maximum(qy, 0.0))
    inside = np.minimum(np.maximum(qx, qy), 0.0)
    return outside + inside - r


def sd_chamfer_box(px, py, hw, hh, c):
    """Exact SDF of an axis-aligned rectangle with 45-degree chamfered corners."""
    ax = np.abs(px)
    ay = np.abs(py)
    dx = ax - hw
    dy = ay - hh
    d_diag = (ax - (hw - c) + ay - (hh - c) - c) * 0.70710678
    return np.maximum(np.maximum(dx, dy), d_diag)


def sd_diamond(px, py, rx, ry):
    # Normalized rhombus distance
    nx = np.abs(px) / max(rx, 1e-4)
    ny = np.abs(py) / max(ry, 1e-4)
    return (nx + ny - 1.0) / math.hypot(1.0 / max(rx, 1e-4), 1.0 / max(ry, 1e-4))


def sd_star4(px, py, radius, sharpness=0.58):
    """Concave 4-point celestial star (Genshin diamond-star)."""
    ax = np.abs(px) / max(radius, 1e-4)
    ay = np.abs(py) / max(radius, 1e-4)
    val = np.power(ax + 1e-6, sharpness) + np.power(ay + 1e-6, sharpness) - 1.0
    # Approximate Euclidean gradient scaling for consistent AA width
    grad = sharpness * np.hypot(np.power(ax + 1e-3, sharpness - 1.0), np.power(ay + 1e-3, sharpness - 1.0))
    return (val / np.maximum(grad, 0.35)) * radius


def sd_circle(px, py, r):
    return np.hypot(px, py) - r


def sd_segment(px, py, ax, ay, bx, by):
    pax = px - ax
    pay = py - ay
    bax = bx - ax
    bay = by - ay
    denom = bax * bax + bay * bay + 1e-8
    h = np.clip((pax * bax + pay * bay) / denom, 0.0, 1.0)
    return np.hypot(pax - bax * h, pay - bay * h)


def sd_arc(px, py, radius, ang_center, ang_half_span):
    """Distance to circular arc centered at origin."""
    ang = np.arctan2(py, px)
    diff = np.arctan2(np.sin(ang - ang_center), np.cos(ang - ang_center))
    clamped = np.clip(diff, -ang_half_span, ang_half_span)
    tx = radius * np.cos(ang_center + clamped)
    ty = radius * np.sin(ang_center + clamped)
    return np.hypot(px - tx, py - ty)


def sd_leaf(px, py, cx, cy, angle_rad, length, width):
    """Pointed botanical leaf (vesica piscis) centered at (cx, cy) pointing along angle_rad."""
    ca = math.cos(-angle_rad)
    sa = math.sin(-angle_rad)
    dx = px - cx
    dy = py - cy
    lx = dx * ca - dy * sa
    ly = dx * sa + dy * ca
    # Intersection of two circles forming an almond/leaf shape
    half_l = length * 0.5
    half_w = max(width * 0.5, 1.0)
    # Circle radius passing through (±half_l, 0) and (0, ±half_w)
    R = (half_l * half_l + half_w * half_w) / (2.0 * half_w)
    offset = R - half_w
    d1 = np.hypot(lx, ly + offset) - R
    d2 = np.hypot(lx, ly - offset) - R
    return np.maximum(d1, d2)


def sd_teardrop(px, py, cx, cy, scale):
    """Exact C1-smooth crystalline raindrop centered at (cx, cy), tip pointing upward (-y)."""
    # Exact tangent-matched teardrop (circle bulb + tangent cone to apex)
    x = np.abs((px - cx) / scale)
    y = (py - cy) / scale
    r = 0.52
    yc = 0.24
    ya = -0.86
    L = yc - ya  # 1.10
    # Tangent point on circle: sin(theta) = r / L
    sin_t = r / L
    cos_t = math.sqrt(max(1.0 - sin_t * sin_t, 1e-6))
    # Distance to tangent segment from apex (0, ya) to tangent point (r*cos_t, yc - r*sin_t)
    tx = r * cos_t
    ty = yc - r * sin_t
    # Signed distance in upper half vs lower bulb
    dx = x - 0.0
    dy = y - ya
    ux = tx
    uy = ty - ya
    seg_len = math.hypot(ux, uy)
    nx = uy / seg_len
    ny = -ux / seg_len  # outward normal
    proj = (dx * ux + dy * uy) / seg_len
    d_line = dx * nx + dy * ny
    d_apex = np.hypot(x, y - ya)
    d_bulb = np.hypot(x, y - yc) - r
    # Region select: above apex -> d_apex, tangent zone -> d_line, bulb zone -> d_bulb
    d_upper = np.where(proj <= 0.0, d_apex, d_line)
    # Tangent boundary plane passes through (0, yc) with angle along (tx, ty - yc)
    # Equivalent: below tangent line perpendicular to segment at tangent point -> bulb!
    d = np.where(proj >= seg_len, d_bulb, d_upper)
    return d * scale


def save_downsampled(canvas, out_path, target_w, target_h):
    rgba = np.clip(np.round(canvas * 255.0), 0, 255).astype(np.uint8)
    img = Image.fromarray(rgba, mode="RGBA")
    if img.size != (target_w, target_h):
        img = img.resize((target_w, target_h), Image.Resampling.LANCZOS)
    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    img.save(out_path, "PNG", optimize=True)
    print(f"  [OK] {os.path.relpath(out_path, OUT_ROOT)} ({target_w}x{target_h})")


# ---------------------------------------------------------------------------
# Reusable Botanical Gold Filigree Corner Helper
# ---------------------------------------------------------------------------
def draw_botanical_corners(canvas, px, py, hw, hh, inset, scale, gold_col, accent_cyan=False):
    """
    Draw 4 symmetrical Genshin x Botanical gold-filigree corner flourishes
    strictly inside the corner zones (safe for 9-slice!).
    Operates in mirrored first-quadrant coordinates (mx, my) near (hw, hh).
    """
    mx = np.abs(px)
    my = np.abs(py)

    # Local coordinates relative to corner anchor (cx, cy) pointing INWARD
    cx = hw - inset
    cy = hh - inset
    ux = cx - mx  # positive going inward from right edge
    uy = cy - my  # positive going inward from bottom edge

    # 1) Delicate notched inner corner L-bracket accent
    notch = 12.0 * scale
    arm = 36.0 * scale
    d_seg1 = sd_segment(ux, uy, notch, 0.0, arm, 0.0)
    d_seg2 = sd_segment(ux, uy, 0.0, notch, 0.0, arm)
    d_diag = sd_segment(ux, uy, notch, 0.0, 0.0, notch)
    d_bracket = np.minimum(np.minimum(d_seg1, d_seg2), d_diag)
    over(canvas, GOLD_SHADOW, aa_stroke(d_bracket, 2.0 * scale, 1.8) * 0.30)
    over(canvas, gold_col, aa_stroke(d_bracket, 1.25 * scale, 1.3) * 0.94)

    # 2) Corner 4-point celestial star diamond jewel nested in corner miter
    jx = 5.5 * scale
    jy = 5.5 * scale
    d_j_outer = sd_diamond(ux - jx, uy - jy, 8.5 * scale, 8.5 * scale)
    d_j_star = sd_star4(ux - jx, uy - jy, 10.5 * scale, 0.56)
    over(canvas, GOLD_SHADOW, aa_fill(d_j_outer - 1.5 * scale, 2.2) * 0.35)
    over(canvas, gold_col, aa_fill(d_j_star, 1.2) * 0.98)
    if accent_cyan:
        d_core = sd_diamond(ux - jx, uy - jy, 3.6 * scale, 3.6 * scale)
        over(canvas, DEW_CYAN, aa_fill(d_core, 1.3) * 0.92)
        over(canvas, CYAN_BRIGHT, aa_fill(sd_circle(ux - jx, uy - jy, 1.6 * scale), 1.0) * 0.95)
    else:
        d_core = sd_diamond(ux - jx, uy - jy, 3.4 * scale, 3.4 * scale)
        over(canvas, GOLD_BRIGHT, aa_fill(d_core, 1.2) * 0.95)

    # 3) Paired graceful botanical leaves unfurling along both inner rails
    leaf_h = sd_leaf(ux, uy, 27.0 * scale, 9.5 * scale, math.radians(-22), 18.0 * scale, 6.2 * scale)
    leaf_v = sd_leaf(ux, uy, 9.5 * scale, 27.0 * scale, math.radians(112), 18.0 * scale, 6.2 * scale)
    leaves = np.minimum(leaf_h, leaf_v)
    over(canvas, GOLD_SHADOW, aa_fill(leaves - 1.0 * scale, 1.8) * 0.25)
    over(canvas, gold_col, aa_fill(leaves, 1.2) * 0.88)
    # Delicate highlight vein inside each leaf
    vein_h = sd_segment(ux, uy, 20.0 * scale, 11.8 * scale, 33.5 * scale, 7.2 * scale)
    vein_v = sd_segment(ux, uy, 11.8 * scale, 20.0 * scale, 7.2 * scale, 33.5 * scale)
    over(canvas, GOLD_BRIGHT, aa_stroke(np.minimum(vein_h, vein_v), 0.7 * scale, 1.1) * 0.72)

    # 4) Tiny ornamental gold beads & finial dots
    b1 = sd_circle(ux - 42.5 * scale, uy - 0.0, 2.2 * scale)
    b2 = sd_circle(ux - 0.0, uy - 42.5 * scale, 2.2 * scale)
    b3 = sd_diamond(ux - 16.5 * scale, uy - 16.5 * scale, 3.2 * scale, 3.2 * scale)
    beads = np.minimum(np.minimum(b1, b2), b3)
    over(canvas, GOLD_BRIGHT, aa_fill(beads, 1.1) * 0.92)


# ---------------------------------------------------------------------------
# FRAMES (6)
# ---------------------------------------------------------------------------
def build_frame_parchment_card():
    """
    512x512 (2x -> 1024x1024), 9-slice safe border = 72px (144px at 2x).
    Warm ivory parchment #F6F4E8 alpha 0.97, subtle linen grain, double Celestial Gold
    hairline border, ornate botanical diamond corners, soft drop padding.
    """
    tw, th = 512, 512
    w, h = tw * 2, th * 2
    canvas = new_canvas(w, h)
    px, py = make_grid(w, h)
    gold = gold_luster(px, py, w, h)

    hw, hh = 478.0, 478.0  # 34px (17px at 1x) clean drop-shadow padding
    chamfer = 26.0         # 13px at 1x
    d_outer = sd_chamfer_box(px, py, hw, hh, chamfer)

    # Soft ambient warm-ink drop shadow
    shadow_a = np.exp(-np.maximum(d_outer, 0.0) / 14.0) * (d_outer > -4.0) * 0.24
    over(canvas, INK, shadow_a)

    # Base parchment card fill with subtle edge warmth & delicate woven linen texture
    fill_mask = aa_fill(d_outer, 1.6)
    # Distance inward from border (only subtly warms within 70px of border -> 9-slice seamless!)
    edge_warmth = smoothstep(-90.0, 0.0, d_outer)[..., None]
    base_rgb = PARCHMENT[None, None, :] * (1.0 - edge_warmth * 0.45) + PARCHMENT_WARM[None, None, :] * (edge_warmth * 0.45)

    # Subtle periodic linen weave (tileable period = 8px at 2x -> completely seamless under 9-slice!)
    weave_x = np.sin(px * (2.0 * math.pi / 12.0)) * 0.5 + 0.5
    weave_y = np.sin(py * (2.0 * math.pi / 12.0)) * 0.5 + 0.5
    linen = ((weave_x * 0.5 + weave_y * 0.5) - 0.5) * 0.018
    # Fine subtle organic paper fiber grain
    rng = np.random.default_rng(4201)
    grain = (rng.normal(0.0, 0.008, size=(h, w)).astype(np.float32))
    paper_rgb = np.clip(base_rgb + (linen + grain)[..., None], 0.0, 1.0)
    over(canvas, paper_rgb, fill_mask * 0.97)

    # Inner soft parchment bevel highlight along top & left
    inner_bevel = aa_stroke(d_outer + 5.0, 2.5, 2.0) * fill_mask
    over(canvas, PARCHMENT_CENTER, inner_bevel * 0.65)

    # Outer aged Celestial Gold hairline border with delicate bronze edge definition
    over(canvas, GOLD_SHADOW, aa_stroke(d_outer, 3.6, 1.8) * 0.36)
    over(canvas, gold, aa_stroke(d_outer, 2.4, 1.3) * 0.98)
    over(canvas, GOLD_BRIGHT, aa_stroke(d_outer + 1.4, 0.9, 1.1) * 0.65)

    # Second inner hairline border inset by 18px (9px at 1x)
    d_inner = sd_chamfer_box(px, py, hw - 18.0, hh - 18.0, chamfer - 6.0)
    over(canvas, GOLD_DEEP, aa_stroke(d_inner, 1.8, 1.4) * 0.45)
    over(canvas, gold, aa_stroke(d_inner, 1.2, 1.2) * 0.92)

    # Subtle inner recessed warm border band between outer & inner gold rails
    rail_band = aa_fill(d_outer + 2.0, 1.4) * (1.0 - aa_fill(d_inner - 1.0, 1.4))
    over(canvas, CELESTIAL_GOLD, rail_band * 0.09)

    # Ornate symmetrical botanical diamond corners (strictly inside 144px = 72px 1x corner zone!)
    draw_botanical_corners(canvas, px, py, hw, hh, inset=18.0, scale=1.75, gold_col=gold, accent_cyan=False)

    save_downsampled(canvas, os.path.join(FRAMES_DIR, "Frame_ParchmentCard.png"), tw, th)


def build_frame_emerald_glass():
    """
    256x256 (2x -> 512x512), 9-slice safe border = 40px (80px at 2x).
    Deep botanical glass #122421 alpha 0.84, crisp thin gold #E3C47D border
    with delicate chamfered/diamond corner inlays.
    """
    tw, th = 256, 256
    w, h = tw * 2, th * 2
    canvas = new_canvas(w, h)
    px, py = make_grid(w, h)
    gold = gold_luster(px, py, w, h)

    hw, hh = 240.0, 240.0  # 16px (8px at 1x) clean outer shadow pad
    chamfer = 24.0         # 12px at 1x
    d_outer = sd_chamfer_box(px, py, hw, hh, chamfer)

    # Soft dark ambient drop halo for contrast on bright sunlit grass
    shadow_a = np.exp(-np.maximum(d_outer, 0.0) / 9.0) * (d_outer > -2.0) * 0.34
    over(canvas, DEEP_GLASS_BOT, shadow_a)

    # Frosted deep botanical glass fill with gentle vertical gradient + fine frost grain
    fill_mask = aa_fill(d_outer, 1.5)
    vt = np.clip((py + hh) / (2.0 * hh), 0.0, 1.0)[..., None]
    glass_rgb = DEEP_GLASS_TOP[None, None, :] * (1.0 - vt) + DEEP_GLASS_BOT[None, None, :] * vt
    # Blend toward exact #122421 core
    glass_rgb = glass_rgb * 0.55 + DEEP_GLASS[None, None, :] * 0.45

    rng = np.random.default_rng(4202)
    frost = rng.normal(0.0, 0.009, size=(h, w)).astype(np.float32)
    glass_rgb = np.clip(glass_rgb + frost[..., None], 0.0, 1.0)
    over(canvas, glass_rgb, fill_mask * 0.84)

    # Subtle inner glass top-edge cyan-emerald catchlight
    inner_glow = aa_stroke(d_outer + 7.0, 5.0, 4.0) * fill_mask
    over(canvas, MEADOW_EMERALD, inner_glow * 0.24)
    top_catch = smoothstep(-hh + 26.0, -hh, py) * fill_mask
    over(canvas, DEW_CYAN, top_catch * 0.08)

    # Crisp thin outer Celestial Gold border
    over(canvas, GOLD_SHADOW, aa_stroke(d_outer, 3.0, 1.6) * 0.42)
    over(canvas, gold, aa_stroke(d_outer, 1.9, 1.2) * 0.98)
    over(canvas, GOLD_BRIGHT, aa_stroke(d_outer + 0.9, 0.7, 1.0) * 0.72)

    # Delicate inner hairline border
    d_inner = sd_chamfer_box(px, py, hw - 11.0, hh - 11.0, chamfer - 4.0)
    over(canvas, gold, aa_stroke(d_inner, 0.95, 1.2) * 0.44)

    # Delicate chamfered diamond corner inlays (strictly within 80px = 40px 1x corner zone!)
    mx = np.abs(px)
    my = np.abs(py)
    ux = (hw - 11.0) - mx
    uy = (hh - 11.0) - my

    # Corner beveled accent chevrons along the chamfer edge
    ch_seg = sd_segment(ux, uy, 14.0, 0.0, 0.0, 14.0)
    arm_h = sd_segment(ux, uy, 14.0, 0.0, 38.0, 0.0)
    arm_v = sd_segment(ux, uy, 0.0, 14.0, 0.0, 38.0)
    d_inlay = np.minimum(ch_seg, np.minimum(arm_h, arm_v))
    over(canvas, gold, aa_stroke(d_inlay, 1.5, 1.2) * 0.90)

    # Tiny gold-and-cyan diamond jewel nestled inside each chamfer corner
    d_dia = sd_diamond(ux - 14.5, uy - 14.5, 8.2, 8.2)
    over(canvas, GOLD_SHADOW, aa_fill(d_dia - 1.5, 1.8) * 0.40)
    over(canvas, gold, aa_fill(d_dia, 1.2) * 0.96)
    over(canvas, DEW_CYAN, aa_fill(sd_diamond(ux - 14.5, uy - 14.5, 3.6, 3.6), 1.1) * 0.85)
    over(canvas, CYAN_BRIGHT, aa_fill(sd_circle(ux - 14.5, uy - 14.5, 1.5), 1.0) * 0.95)

    # Subtle accent dots at end of corner arms
    d_dots = np.minimum(sd_circle(ux - 44.0, uy, 2.2), sd_circle(ux, uy - 44.0, 2.2))
    over(canvas, GOLD_BRIGHT, aa_fill(d_dots, 1.1) * 0.86)

    save_downsampled(canvas, os.path.join(FRAMES_DIR, "Frame_EmeraldGlass.png"), tw, th)


def build_frame_chapter_banner():
    """
    1024x160 (2x -> 2048x320), Simple sprite.
    Feathered translucent emerald-dark horizontal ribbon with tapering gold
    double lines & center lotus diamond ornament.
    """
    tw, th = 1024, 160
    w, h = tw * 2, th * 2
    canvas = new_canvas(w, h)
    px, py = make_grid(w, h)
    gold = gold_luster(px, py, w, h)

    ax = np.abs(px)
    ay = np.abs(py)

    # Horizontal feather profile (full in center, gracefully tapering to tips)
    x_norm = ax / (w * 0.5)
    horiz_fade = 1.0 - smoothstep(0.46, 0.96, x_norm)
    # Slight graceful vertical taper toward far ends
    ribbon_hh = 94.0 - 18.0 * smoothstep(0.45, 0.95, x_norm)
    vert_mask = 1.0 - smoothstep(ribbon_hh - 14.0, ribbon_hh + 10.0, ay)

    # Soft outer dark mist halo behind ribbon
    halo_a = (1.0 - smoothstep(ribbon_hh - 8.0, ribbon_hh + 34.0, ay)) * horiz_fade * 0.28
    over(canvas, DEEP_GLASS_BOT, halo_a)

    # Main emerald-dark translucent ribbon body
    center_sheen = np.exp(-((px / 480.0) ** 2 + (py / 85.0) ** 2))
    ribbon_rgb = (
        DEEP_GLASS[None, None, :] * (1.0 - center_sheen[..., None] * 0.30)
        + DEEP_GLASS_TOP[None, None, :] * (center_sheen[..., None] * 0.30)
    )
    over(canvas, ribbon_rgb, vert_mask * horiz_fade * 0.86)

    # Subtle luminous dew-cyan central breath behind banner title
    over(canvas, DEW_CYAN, np.exp(-((px / 340.0) ** 2 + (py / 64.0) ** 2)) * 0.08 * horiz_fade)

    # Tapering double Celestial Gold horizontal rules above and below
    line_fade = 1.0 - smoothstep(0.32, 0.92, x_norm)
    gap_center = smoothstep(32.0, 62.0, ax)  # gentle split for center lotus diamond
    y_main = 88.0
    y_sub = 98.0
    w_main = 2.6 * (0.35 + 0.65 * line_fade)
    w_sub = 1.25 * (0.35 + 0.65 * line_fade)

    d_main_line = np.abs(ay - y_main)
    d_sub_line = np.abs(ay - y_sub)
    # Glow along gold rules
    over(canvas, CELESTIAL_GOLD, np.exp(-d_main_line / 7.5) * line_fade * 0.24)
    # Crisp tapering double lines
    a_main = np.clip(0.5 - (d_main_line - w_main) / 1.4, 0.0, 1.0) * line_fade * (0.35 + 0.65 * gap_center)
    a_sub = np.clip(0.5 - (d_sub_line - w_sub) / 1.3, 0.0, 1.0) * (1.0 - smoothstep(0.24, 0.78, x_norm)) * gap_center
    over(canvas, gold, a_main * 0.96)
    over(canvas, GOLD_BRIGHT, np.clip(0.5 - (d_main_line - 0.8) / 1.1, 0.0, 1.0) * line_fade * 0.55)
    over(canvas, gold, a_sub * 0.76)

    # Terminal subtle diamonds along the horizontal wings
    for tx in (580.0, 740.0):
        d_td = sd_diamond(ax - tx, ay - y_main, 6.5, 4.2)
        over(canvas, GOLD_BRIGHT, aa_fill(d_td, 1.2) * line_fade * 0.85)

    # Symmetrical Center Lotus Diamond Ornament on BOTH top & bottom rails (y = ±y_main)
    # Local coords centered at (0, y_main) in mirrored quadrant (ax, ay)
    ly = ay - y_main
    # Outer dark backing behind lotus so it stands crisp
    d_lotus_dia = sd_diamond(ax, ly, 26.0, 22.0)
    over(canvas, DEEP_GLASS_BOT, aa_fill(d_lotus_dia - 3.0, 2.2) * 0.72)

    # Flanking symmetrical curved lotus petals fanning left & right from center diamond
    p1 = sd_leaf(ax, ly, 36.0, 0.0, math.radians(0), 42.0, 14.0)
    p2 = sd_leaf(ax, ly, 28.0, 10.5, math.radians(26), 34.0, 10.5)
    p3 = sd_leaf(ax, ly, 28.0, -10.5, math.radians(-26), 34.0, 10.5)
    petals = np.minimum(p1, np.minimum(p2, p3))
    over(canvas, GOLD_SHADOW, aa_fill(petals - 1.5, 1.8) * 0.35)
    over(canvas, gold, aa_fill(petals, 1.3) * 0.92)
    over(canvas, GOLD_BRIGHT, aa_stroke(petals + 2.2, 0.8, 1.2) * 0.55)

    # Central faceted gold lotus diamond + luminous dew-cyan star jewel
    over(canvas, gold, aa_fill(d_lotus_dia, 1.3) * 0.98)
    over(canvas, GOLD_SHADOW, aa_stroke(d_lotus_dia + 4.5, 1.1, 1.2) * 0.45)
    d_inner_star = sd_star4(ax, ly, 16.0, 0.54)
    over(canvas, DEW_CYAN, np.exp(-np.hypot(ax, ly) / 14.0) * 0.45)
    over(canvas, DEW_CYAN, aa_fill(d_inner_star, 1.2) * 0.92)
    over(canvas, CYAN_BRIGHT, aa_fill(sd_star4(ax, ly, 9.0, 0.54), 1.0) * 0.96)

    # Tiny flanking star beads at x = ±68
    d_bead = sd_diamond(ax - 68.0, ly, 5.5, 5.5)
    over(canvas, GOLD_BRIGHT, aa_fill(d_bead, 1.1) * 0.92)

    save_downsampled(canvas, os.path.join(FRAMES_DIR, "Frame_ChapterBanner.png"), tw, th)


def build_frame_interact_pill():
    """
    512x112 (2x -> 1024x224), 9-slice safe border = (64, 24, 64, 24) -> (128, 48) at 2x.
    Sleek Genshin-style dark emerald capsule with bright gold rim & soft inner glow.
    """
    tw, th = 512, 112
    w, h = tw * 2, th * 2
    canvas = new_canvas(w, h)
    px, py = make_grid(w, h)
    gold = gold_luster(px, py, w, h)

    # Sleek chamfered capsule (pointed-pill ends strictly inside x > 384 -> 128px border at 2x)
    hw, hh = 486.0, 84.0  # 26px H, 28px V outer glow padding
    chamfer = 50.0        # graceful Genshin pointed-capsule tips
    d_pill = sd_chamfer_box(px, py, hw, hh, chamfer)

    # Soft dark ambient glow + warm golden outer bloom
    over(canvas, DEEP_GLASS_BOT, np.exp(-np.maximum(d_pill, 0.0) / 12.0) * (d_pill > -2.0) * 0.45)
    over(canvas, CELESTIAL_GOLD, np.exp(-np.abs(d_pill) / 9.0) * 0.24)

    # Rich dark-emerald capsule body with frosted inner luminescence
    fill_mask = aa_fill(d_pill, 1.5)
    vt = np.clip((py + hh) / (2.0 * hh), 0.0, 1.0)[..., None]
    body_rgb = DEEP_GLASS_TOP[None, None, :] * (1.0 - vt) + DEEP_GLASS_BOT[None, None, :] * vt
    body_rgb = body_rgb * 0.55 + DEEP_GLASS[None, None, :] * 0.45
    over(canvas, body_rgb, fill_mask * 0.89)

    # Soft inner gold + dew-cyan perimeter glow
    inner_edge = np.exp(-np.maximum(-d_pill, 0.0) / 14.0) * fill_mask
    over(canvas, CELESTIAL_GOLD, inner_edge * 0.20)
    over(canvas, DEW_CYAN, np.exp(-np.maximum(-d_pill, 0.0) / 7.5) * fill_mask * 0.14)

    # Subtle top specular glass band
    top_band = smoothstep(-hh + 34.0, -hh + 4.0, py) * fill_mask
    over(canvas, GOLD_BRIGHT, top_band * 0.08)

    # Bright Celestial Gold outer rim + fine inner hairline
    over(canvas, GOLD_SHADOW, aa_stroke(d_pill, 4.2, 1.6) * 0.45)
    over(canvas, gold, aa_stroke(d_pill, 2.8, 1.3) * 0.99)
    over(canvas, GOLD_BRIGHT, aa_stroke(d_pill + 1.0, 1.0, 1.1) * 0.78)

    d_inner = sd_chamfer_box(px, py, hw - 11.0, hh - 10.0, chamfer - 6.0)
    over(canvas, gold, aa_stroke(d_inner, 1.0, 1.2) * 0.48)

    # Miniature gold-and-cyan diamond accents nestled at left & right capsule tips
    # Tip center at |x| = hw - 36 = 450 -> inside x > 384 (128px border at 2x -> 64px at 1x!)
    ax = np.abs(px)
    tip_x = hw - 36.0
    d_tip_dia = sd_diamond(ax - tip_x, py, 14.0, 14.0)
    over(canvas, GOLD_SHADOW, aa_fill(d_tip_dia - 2.0, 2.0) * 0.42)
    over(canvas, gold, aa_fill(d_tip_dia, 1.2) * 0.98)
    over(canvas, DEW_CYAN, aa_fill(sd_diamond(ax - tip_x, py, 6.2, 6.2), 1.1) * 0.88)
    over(canvas, CYAN_BRIGHT, aa_fill(sd_circle(ax - tip_x, py, 2.6), 1.0) * 0.96)

    # Tiny finial bar extending outward toward the capsule vertex
    d_fin = sd_segment(ax, py, tip_x + 15.0, 0.0, hw - 6.0, 0.0)
    over(canvas, GOLD_BRIGHT, aa_stroke(d_fin, 1.4, 1.1) * 0.85)

    save_downsampled(canvas, os.path.join(FRAMES_DIR, "Frame_InteractPill.png"), tw, th)


def build_frame_dialogue_box():
    """
    1024x256 (2x -> 2048x512), 9-slice safe border = (72, 56, 72, 56) -> (144, 112) at 2x.
    Frosted dark-emerald & warm gold corner-flourish anime dialogue frame with soft tapered sides.
    """
    tw, th = 1024, 256
    w, h = tw * 2, th * 2
    canvas = new_canvas(w, h)
    px, py = make_grid(w, h)
    gold = gold_luster(px, py, w, h)

    hw, hh = 996.0, 232.0  # 28px H, 24px V outer padding
    chamfer = 34.0         # graceful tapered chamfered corners
    d_outer = sd_chamfer_box(px, py, hw, hh, chamfer)

    # Soft dark ambient shadow
    over(canvas, DEEP_GLASS_BOT, np.exp(-np.maximum(d_outer, 0.0) / 14.0) * (d_outer > -4.0) * 0.42)

    # Frosted dark-emerald body with subtle tapered side luminosity & vertical reading clarity
    fill_mask = aa_fill(d_outer, 1.6)
    vt = np.clip((py + hh) / (2.0 * hh), 0.0, 1.0)[..., None]
    glass_rgb = DEEP_GLASS_TOP[None, None, :] * (1.0 - vt) + DEEP_GLASS_BOT[None, None, :] * vt
    glass_rgb = glass_rgb * 0.50 + DEEP_GLASS[None, None, :] * 0.50

    # Gentle horizontal soft feathering just near extreme outer 30px edges for dreamy anime feel
    side_alpha = 0.89 - 0.08 * smoothstep(hw - 90.0, hw, np.abs(px))
    rng = np.random.default_rng(4205)
    frost = rng.normal(0.0, 0.007, size=(h, w)).astype(np.float32)
    glass_rgb = np.clip(glass_rgb + frost[..., None], 0.0, 1.0)
    over(canvas, glass_rgb, fill_mask * side_alpha)

    # Subtle warm-gold top catchlight & inner rim mist
    top_sheen = smoothstep(-hh + 55.0, -hh + 6.0, py) * fill_mask
    over(canvas, CELESTIAL_GOLD, top_sheen * 0.07)
    inner_mist = np.exp(-np.maximum(-d_outer, 0.0) / 22.0) * fill_mask
    over(canvas, MEADOW_EMERALD, inner_mist * 0.16)

    # Outer Celestial Gold frame border
    over(canvas, GOLD_SHADOW, aa_stroke(d_outer, 4.0, 1.8) * 0.45)
    over(canvas, gold, aa_stroke(d_outer, 2.5, 1.3) * 0.98)
    over(canvas, GOLD_BRIGHT, aa_stroke(d_outer + 1.1, 0.9, 1.1) * 0.72)

    # Delicate inner gold hairline border inset by 14px (7px at 1x)
    d_inner = sd_chamfer_box(px, py, hw - 14.0, hh - 14.0, chamfer - 6.0)
    over(canvas, gold, aa_stroke(d_inner, 1.1, 1.2) * 0.56)

    # Subtle golden botanical corner flourishes (strictly inside 144x112 at 2x = 72x56 at 1x!)
    draw_botanical_corners(canvas, px, py, hw, hh, inset=14.0, scale=1.55, gold_col=gold, accent_cyan=True)

    save_downsampled(canvas, os.path.join(FRAMES_DIR, "Frame_DialogueBox.png"), tw, th)


def build_frame_breath_arc():
    """
    512x512 (2x -> 1024x1024), Simple sprite.
    Luminous cyan-gold concentric floral breathing cadence ring, clean alpha, airy open center.
    """
    tw, th = 512, 512
    w, h = tw * 2, th * 2
    canvas = new_canvas(w, h)
    px, py = make_grid(w, h)
    gold = gold_luster(px, py, w, h)

    r = np.hypot(px, py)
    ang = np.arctan2(py, px)

    r_inner = 304.0   # 152px at 1x
    r_mid = 366.0     # 183px at 1x
    r_outer = 422.0   # 211px at 1x

    # 1) Soft luminous cyan outer aura bloom (smoothly reaches 0 well inside 512px!)
    edge_guard = 1.0 - smoothstep(465.0, 505.0, r)
    aura_cyan = np.exp(-((r - r_mid) / 56.0) ** 2) * edge_guard * 0.34
    over(canvas, DEW_CYAN, aura_cyan)
    aura_gold = np.exp(-((r - r_outer) / 28.0) ** 2) * edge_guard * 0.18
    over(canvas, CELESTIAL_GOLD, aura_gold)

    # Very soft translucent breath veil ring between inner & outer rings
    veil_ring = smoothstep(r_inner - 14.0, r_inner + 12.0, r) * (1.0 - smoothstep(r_outer - 12.0, r_outer + 14.0, r))
    over(canvas, DEEP_GLASS, veil_ring * 0.22)

    # 2) 12-fold symmetrical floral petal wave filigree woven between r_inner and r_outer
    petal_wave1 = r_mid + 34.0 * np.cos(12.0 * ang)
    petal_wave2 = r_mid - 34.0 * np.cos(12.0 * ang)
    # Approximate Euclidean distance to radial wave curve
    d_pw1 = np.abs(r - petal_wave1) / np.hypot(1.0, (34.0 * 12.0 / np.maximum(r, 100.0)) * np.sin(12.0 * ang))
    d_pw2 = np.abs(r - petal_wave2) / np.hypot(1.0, (34.0 * 12.0 / np.maximum(r, 100.0)) * np.sin(12.0 * ang))
    over(canvas, DEW_CYAN, np.exp(-np.minimum(d_pw1, d_pw2) / 7.0) * 0.28)
    over(canvas, gold, aa_stroke(d_pw1, 2.2, 1.4) * 0.78)
    over(canvas, DEW_CYAN, aa_stroke(d_pw2, 1.8, 1.4) * 0.72)

    # 3) Delicate lotus-leaf petals radiating softly outward at 12 positions
    d_petals = np.full_like(r, 1e6)
    for k in range(12):
        a = k * (2.0 * math.pi / 12.0)
        cx = (r_outer + 18.0) * math.cos(a)
        cy = (r_outer + 18.0) * math.sin(a)
        plen = 40.0 if (k % 3 == 0) else 28.0
        pwid = 16.0 if (k % 3 == 0) else 11.0
        d_petals = np.minimum(d_petals, sd_leaf(px, py, cx, cy, a, plen, pwid))
    over(canvas, DEW_CYAN, aa_fill(d_petals - 3.0, 5.0) * 0.22)
    over(canvas, gold, aa_stroke(d_petals, 2.0, 1.4) * 0.88)
    over(canvas, CYAN_BRIGHT, aa_fill(d_petals + 3.5, 2.5) * 0.28)

    # 4) Three crisp concentric harmonic rings
    # Inner fine Celestial Gold ring
    over(canvas, gold, aa_stroke(r - r_inner, 2.6, 1.3) * 0.90)
    over(canvas, GOLD_BRIGHT, aa_stroke(r - (r_inner - 6.0), 0.9, 1.1) * 0.45)

    # Main radiant Dew Cyan cadence ring
    over(canvas, DEW_CYAN, np.exp(-np.abs(r - r_mid) / 10.0) * 0.50)
    over(canvas, DEW_CYAN, aa_stroke(r - r_mid, 4.4, 1.4) * 0.96)
    over(canvas, CYAN_BRIGHT, aa_stroke(r - r_mid, 1.7, 1.1) * 0.94)

    # Outer delicate Celestial Gold cadence ring
    over(canvas, GOLD_SHADOW, aa_stroke(r - r_outer, 4.0, 1.6) * 0.30)
    over(canvas, gold, aa_stroke(r - r_outer, 2.8, 1.3) * 0.95)
    over(canvas, GOLD_BRIGHT, aa_stroke(r - r_outer, 1.0, 1.1) * 0.70)

    # 5) 4 Cardinal radiant 4-point breath-phase stars + 8 intercardinal beads
    for k in range(12):
        a = k * (2.0 * math.pi / 12.0)
        if k % 3 == 0:
            sx = r_mid * math.cos(a)
            sy = r_mid * math.sin(a)
            d_st = sd_star4(px - sx, py - sy, 26.0, 0.54)
            over(canvas, DEW_CYAN, np.exp(-np.hypot(px - sx, py - sy) / 22.0) * 0.52)
            over(canvas, gold, aa_fill(d_st, 1.3) * 0.98)
            over(canvas, CYAN_BRIGHT, aa_fill(sd_star4(px - sx, py - sy, 14.0, 0.54), 1.1) * 0.98)
        else:
            bx = r_mid * math.cos(a)
            by = r_mid * math.sin(a)
            d_bd = sd_diamond(px - bx, py - by, 9.0, 9.0)
            over(canvas, GOLD_BRIGHT, aa_fill(d_bd, 1.2) * 0.92)
            over(canvas, CYAN_BRIGHT, aa_fill(sd_circle(px - bx, py - by, 3.2), 1.0) * 0.90)

    save_downsampled(canvas, os.path.join(FRAMES_DIR, "Frame_BreathArc.png"), tw, th)


# ---------------------------------------------------------------------------
# ICONS (9)
# ---------------------------------------------------------------------------
def build_icon_waypoint_diamond():
    """256x256 (2x -> 512x512): Luminous gold/cyan 4-point star diamond waypoint."""
    tw, th = 256, 256
    w, h = tw * 2, th * 2
    canvas = new_canvas(w, h)
    px, py = make_grid(w, h)
    gold = gold_luster(px, py, w, h)
    r = np.hypot(px, py)

    # Soft dew-cyan radial aura
    over(canvas, DEW_CYAN, np.exp(-(r / 150.0) ** 2) * 0.42 * (1.0 - smoothstep(210.0, 248.0, r)))

    # Outer delicate Celestial Gold diamond wireframe halo
    d_outer = sd_diamond(px, py, 198.0, 198.0)
    over(canvas, GOLD_SHADOW, aa_stroke(d_outer, 6.5, 2.2) * 0.35)
    over(canvas, gold, aa_stroke(d_outer, 4.2, 1.4) * 0.94)
    over(canvas, GOLD_BRIGHT, aa_stroke(d_outer, 1.6, 1.1) * 0.72)

    # 4 delicate outer spark diamonds at cardinal points
    for sx, sy in ((0, -218), (0, 218), (-218, 0), (218, 0)):
        over(canvas, GOLD_BRIGHT, aa_fill(sd_diamond(px - sx, py - sy, 14.0, 14.0), 1.3) * 0.94)

    # Inner dark-emerald faceted diamond backing for crisp legibility over bright sky
    d_inner = sd_diamond(px, py, 142.0, 142.0)
    over(canvas, DEEP_GLASS, aa_fill(d_inner, 1.5) * 0.82)
    over(canvas, gold, aa_stroke(d_inner, 5.8, 1.4) * 0.98)
    over(canvas, GOLD_BRIGHT, aa_stroke(d_inner + 3.0, 1.8, 1.2) * 0.78)

    # Radiant cyan-ivory 4-point celestial star core
    d_star_big = sd_star4(px, py, 118.0, 0.54)
    d_star_core = sd_star4(px, py, 74.0, 0.54)
    over(canvas, DEW_CYAN, np.exp(-(r / 92.0) ** 2) * 0.55)
    over(canvas, DEW_CYAN, aa_fill(d_star_big, 1.4) * 0.95)
    over(canvas, CYAN_BRIGHT, aa_fill(d_star_core, 1.2) * 0.98)
    over(canvas, IVORY, aa_fill(sd_circle(px, py, 20.0), 2.5) * 0.96)

    save_downsampled(canvas, os.path.join(ICONS_DIR, "Icon_WaypointDiamond.png"), tw, th)


def build_icon_quest_node_done():
    """256x256 (2x -> 512x512): Filled Celestial Gold 4-point star circle."""
    tw, th = 256, 256
    w, h = tw * 2, th * 2
    canvas = new_canvas(w, h)
    px, py = make_grid(w, h)
    gold = gold_luster(px, py, w, h)
    r = np.hypot(px, py)

    # Warm golden outer glow
    over(canvas, CELESTIAL_GOLD, np.exp(-(r / 172.0) ** 2) * 0.36 * (1.0 - smoothstep(215.0, 248.0, r)))

    # Filled beveled gold medallion
    d_circ = sd_circle(px, py, 178.0)
    over(canvas, GOLD_SHADOW, aa_fill(d_circ - 6.0, 4.0) * 0.44)
    over(canvas, gold, aa_fill(d_circ, 1.6) * 0.99)

    # Subtle inner dome highlight
    dome = np.exp(-(((px + 42.0) / 145.0) ** 2 + ((py + 48.0) / 145.0) ** 2)) * aa_fill(d_circ, 1.6)
    over(canvas, GOLD_BRIGHT, dome * 0.42)

    # Antique-brass outer rim + delicate inner hairline ring
    over(canvas, GOLD_DEEP, aa_stroke(d_circ + 4.0, 4.5, 1.5) * 0.85)
    over(canvas, GOLD_BRIGHT, aa_stroke(sd_circle(px, py, 148.0), 3.0, 1.3) * 0.86)

    # Crisp embossed ivory-champagne 4-point star in the center
    d_star = sd_star4(px, py, 118.0, 0.54)
    over(canvas, GOLD_SHADOW, aa_fill(sd_star4(px - 3.0, py - 4.0, 118.0, 0.54), 2.5) * 0.34)
    over(canvas, IVORY, aa_fill(d_star, 1.3) * 0.98)
    over(canvas, GOLD_BRIGHT, aa_stroke(d_star + 4.0, 2.2, 1.2) * 0.50)

    save_downsampled(canvas, os.path.join(ICONS_DIR, "Icon_QuestNodeDone.png"), tw, th)


def build_icon_quest_node_active():
    """256x256 (2x -> 512x512): Glowing cyan-gold ring + bright center star."""
    tw, th = 256, 256
    w, h = tw * 2, th * 2
    canvas = new_canvas(w, h)
    px, py = make_grid(w, h)
    gold = gold_luster(px, py, w, h)
    r = np.hypot(px, py)

    # Radiant Dew Cyan outer halo
    over(canvas, DEW_CYAN, np.exp(-((r - 148.0) / 62.0) ** 2) * 0.50 * (1.0 - smoothstep(212.0, 248.0, r)))
    over(canvas, DEW_CYAN, np.exp(-(r / 115.0) ** 2) * 0.36)

    # Dark frosted emerald core disc so active star pops on parchment AND glass!
    d_disc = sd_circle(px, py, 174.0)
    over(canvas, DEEP_GLASS, aa_fill(d_disc, 1.8) * 0.84)

    # Outer Celestial Gold ring
    over(canvas, GOLD_SHADOW, aa_stroke(r - 178.0, 8.0, 2.0) * 0.42)
    over(canvas, gold, aa_stroke(r - 178.0, 6.2, 1.4) * 0.98)
    over(canvas, GOLD_BRIGHT, aa_stroke(r - 178.0, 2.0, 1.1) * 0.78)

    # Inner glowing Dew Cyan ring
    over(canvas, DEW_CYAN, np.exp(-np.abs(r - 146.0) / 11.0) * 0.60)
    over(canvas, DEW_CYAN, aa_stroke(r - 146.0, 5.2, 1.3) * 0.98)
    over(canvas, CYAN_BRIGHT, aa_stroke(r - 146.0, 2.0, 1.1) * 0.95)

    # 4 cardinal gold spark diamonds perched on outer ring
    for sx, sy in ((0, -206), (0, 206), (-206, 0), (206, 0)):
        over(canvas, GOLD_BRIGHT, aa_fill(sd_diamond(px - sx, py - sy, 16.0, 16.0), 1.3) * 0.96)

    # Radiant ivory-cyan center star
    d_star = sd_star4(px, py, 108.0, 0.54)
    over(canvas, DEW_CYAN, aa_fill(d_star - 4.0, 4.0) * 0.62)
    over(canvas, CYAN_BRIGHT, aa_fill(d_star, 1.3) * 0.98)
    over(canvas, IVORY, aa_fill(sd_star4(px, py, 64.0, 0.55), 1.2) * 0.98)

    save_downsampled(canvas, os.path.join(ICONS_DIR, "Icon_QuestNodeActive.png"), tw, th)


def build_icon_quest_node_pending():
    """256x256 (2x -> 512x512): Subtle thin gold hollow circle."""
    tw, th = 256, 256
    w, h = tw * 2, th * 2
    canvas = new_canvas(w, h)
    px, py = make_grid(w, h)
    gold = gold_luster(px, py, w, h)
    r = np.hypot(px, py)

    # Subtle translucent dark emerald core so ring reads over light parchment & bright sky
    d_circ = sd_circle(px, py, 166.0)
    over(canvas, DEEP_GLASS, aa_fill(d_circ, 2.0) * 0.34)

    # Refined thin Celestial Gold hollow circle
    over(canvas, GOLD_SHADOW, aa_stroke(r - 166.0, 7.2, 2.0) * 0.36)
    over(canvas, gold, aa_stroke(r - 166.0, 5.2, 1.4) * 0.84)
    over(canvas, GOLD_BRIGHT, aa_stroke(r - 166.0, 1.6, 1.1) * 0.56)

    # Ultra-delicate inner hairline + tiny muted center diamond
    over(canvas, gold, aa_stroke(r - 140.0, 1.8, 1.3) * 0.34)
    over(canvas, gold, aa_fill(sd_diamond(px, py, 24.0, 24.0), 1.5) * 0.58)

    save_downsampled(canvas, os.path.join(ICONS_DIR, "Icon_QuestNodePending.png"), tw, th)


def build_icon_compass_tick():
    """128x128 (2x -> 256x256): Clean minimal vertical tapered compass tick."""
    tw, th = 128, 128
    w, h = tw * 2, th * 2
    canvas = new_canvas(w, h)
    px, py = make_grid(w, h)
    gold = gold_luster(px, py, w, h)

    # Pure sleek tapered vertical diamond-spindle tick
    d_tick = sd_diamond(px, py, 10.5, 96.0)

    # Subtle dark grounding shadow for contrast over bright sky
    over(canvas, DEEP_GLASS_BOT, aa_fill(d_tick - 4.5, 4.5) * 0.44)
    over(canvas, gold, aa_fill(d_tick, 1.4) * 0.98)
    over(canvas, IVORY, aa_fill(sd_diamond(px, py, 4.2, 66.0), 1.2) * 0.88)

    save_downsampled(canvas, os.path.join(ICONS_DIR, "Icon_CompassTick.png"), tw, th)


# ---------------------------------------------------------------------------
# Shared Medallion Base for the 4 Botanical Biome Seals
# ---------------------------------------------------------------------------
def build_seal_medallion_base(w, h, px, py, gold, accent_rgb):
    canvas = new_canvas(w, h)
    r = np.hypot(px, py)
    ang = np.arctan2(py, px)

    # Soft outer biome glow
    over(canvas, accent_rgb, np.exp(-(r / 188.0) ** 2) * 0.28 * (1.0 - smoothstep(222.0, 250.0, r)))

    # Deep emerald botanical medallion interior
    d_body = sd_circle(px, py, 206.0)
    over(canvas, DEEP_GLASS_BOT, aa_fill(d_body - 6.0, 4.5) * 0.42)
    # Radial emerald + biome tint inside medallion
    rad_t = np.clip(r / 206.0, 0.0, 1.0)[..., None]
    interior = (
        (DEEP_GLASS_TOP * 0.72 + accent_rgb * 0.28)[None, None, :] * (1.0 - rad_t * 0.65)
        + DEEP_GLASS_BOT[None, None, :] * (rad_t * 0.65)
    )
    over(canvas, interior, aa_fill(d_body, 1.6) * 0.93)

    # Subtle filigree inner wreath arc ring
    over(canvas, gold, aa_stroke(r - 178.0, 1.8, 1.3) * 0.56)

    # Double Celestial Gold outer seal rings
    over(canvas, GOLD_SHADOW, aa_stroke(r - 206.0, 7.8, 2.0) * 0.44)
    over(canvas, gold, aa_stroke(r - 206.0, 5.4, 1.4) * 0.98)
    over(canvas, GOLD_BRIGHT, aa_stroke(r - 206.0, 1.8, 1.1) * 0.76)

    over(canvas, gold, aa_stroke(r - 190.0, 2.0, 1.2) * 0.78)

    # 4 cardinal miniature gold diamond accents + 4 diagonal tiny dots on seal ring
    for k in range(8):
        a = k * (math.pi / 4.0)
        cx = 206.0 * math.cos(a)
        cy = 206.0 * math.sin(a)
        if k % 2 == 0:
            over(canvas, GOLD_SHADOW, aa_fill(sd_diamond(px - cx, py - cy, 17.0, 17.0), 2.0) * 0.40)
            over(canvas, gold, aa_fill(sd_diamond(px - cx, py - cy, 14.0, 14.0), 1.3) * 0.98)
            over(canvas, GOLD_BRIGHT, aa_fill(sd_diamond(px - cx, py - cy, 6.0, 6.0), 1.1) * 0.92)
        else:
            over(canvas, GOLD_BRIGHT, aa_fill(sd_circle(px - cx, py - cy, 5.5), 1.2) * 0.88)

    return canvas


def build_icon_seal_dawn():
    """256x256: Dawn Meadow Seal — rising sun-blossom & botanical leaves."""
    tw, th = 256, 256
    w, h = tw * 2, th * 2
    px, py = make_grid(w, h)
    gold = gold_luster(px, py, w, h)
    canvas = build_seal_medallion_base(w, h, px, py, gold, DAWN_AMBER)

    # Warm sunrise radiance behind blossom
    sun_r = np.hypot(px, py + 24.0)
    over(canvas, DAWN_AMBER, np.exp(-(sun_r / 118.0) ** 2) * 0.44 * aa_fill(sd_circle(px, py, 178.0), 2.0))

    # 7 delicate rising sunbeam rays fanning upward above horizon
    for k in range(-3, 4):
        a = -math.pi * 0.5 + k * math.radians(24)
        r0 = 64.0
        r1 = 144.0 if (k % 2 == 0) else 124.0
        d_ray = sd_segment(px, py, r0 * math.cos(a), -12.0 + r0 * math.sin(a), r1 * math.cos(a), -12.0 + r1 * math.sin(a))
        over(canvas, DAWN_AMBER, aa_stroke(d_ray, 3.0, 1.4) * 0.82)
        over(canvas, GOLD_BRIGHT, aa_stroke(d_ray, 1.2, 1.1) * 0.85)

    # Curved meadow hilltop arc below blossom + paired symmetrical leaves cradling the flower
    d_hor = sd_arc(px, py - 242.0, 160.0, -math.pi * 0.5, math.radians(42))
    over(canvas, gold, aa_stroke(d_hor, 3.0, 1.3) * 0.90)
    l_left = sd_leaf(px, py, -78.0, 72.0, math.radians(24), 88.0, 30.0)
    l_right = sd_leaf(px, py, 78.0, 72.0, math.radians(156), 88.0, 30.0)
    over(canvas, MEADOW_EMERALD, aa_fill(np.minimum(l_left, l_right), 1.4) * 0.90)
    over(canvas, gold, aa_stroke(np.minimum(l_left, l_right), 2.8, 1.3) * 0.95)

    # Symmetrical 5-petal unfolding dawn blossom
    cx, cy = 0.0, 8.0
    d_petals = np.full_like(px, 1e6)
    for k in range(5):
        a = -math.pi * 0.5 + k * (2.0 * math.pi / 5.0)
        pcx = cx + 52.0 * math.cos(a)
        pcy = cy + 52.0 * math.sin(a)
        d_petals = np.minimum(d_petals, sd_leaf(px, py, pcx, pcy, a, 86.0, 44.0))
    over(canvas, GOLD_SHADOW, aa_fill(d_petals - 3.0, 3.0) * 0.35)
    over(canvas, DAWN_BLUSH, aa_fill(d_petals, 1.4) * 0.96)
    over(canvas, gold, aa_stroke(d_petals, 3.2, 1.3) * 0.96)

    # Radiant sunrise golden star-core inside blossom
    over(canvas, DAWN_AMBER, aa_fill(sd_circle(px - cx, py - cy, 30.0), 1.4) * 0.98)
    over(canvas, IVORY, aa_fill(sd_star4(px - cx, py - cy, 26.0, 0.56), 1.2) * 0.96)

    save_downsampled(canvas, os.path.join(ICONS_DIR, "Icon_SealDawn.png"), tw, th)


def build_icon_seal_dusk():
    """256x256: Dusk Lake Seal — crescent moon, floating lotus wish-lantern & calm waves."""
    tw, th = 256, 256
    w, h = tw * 2, th * 2
    px, py = make_grid(w, h)
    gold = gold_luster(px, py, w, h)
    canvas = build_seal_medallion_base(w, h, px, py, gold, DUSK_BLUE)

    inner_clip = aa_fill(sd_circle(px, py, 178.0), 2.0)

    # Soft twilight moon & lantern glow
    over(canvas, DUSK_BLUE, np.exp(-((px + 34.0) ** 2 + (py + 52.0) ** 2) / (110.0 ** 2)) * 0.38 * inner_clip)
    over(canvas, DAWN_AMBER, np.exp(-((px - 10.0) ** 2 + (py - 20.0) ** 2) / (82.0 ** 2)) * 0.42 * inner_clip)

    # Graceful luminous crescent moon (upper-left arc)
    d_moon_a = sd_circle(px + 20.0, py + 48.0, 86.0)
    d_moon_b = sd_circle(px - 12.0, py + 66.0, 74.0)
    d_crescent = np.maximum(d_moon_a, -d_moon_b)
    over(canvas, GOLD_BRIGHT, aa_fill(d_crescent, 1.5) * 0.96)
    over(canvas, gold, aa_stroke(d_crescent, 2.4, 1.3) * 0.95)

    # Floating glowing lotus wish-lantern resting above calm water
    lx, ly = 14.0, 32.0
    # Lotus petals at lantern base
    lp_c = sd_leaf(px, py, lx, ly - 8.0, -math.pi * 0.5, 70.0, 40.0)
    lp_l = sd_leaf(px, py, lx - 34.0, ly + 8.0, math.radians(-128), 64.0, 28.0)
    lp_r = sd_leaf(px, py, lx + 34.0, ly + 8.0, math.radians(-52), 64.0, 28.0)
    d_lantern = np.minimum(lp_c, np.minimum(lp_l, lp_r))
    over(canvas, GOLD_SHADOW, aa_fill(d_lantern - 3.0, 3.0) * 0.35)
    over(canvas, DAWN_BLUSH, aa_fill(d_lantern, 1.4) * 0.96)
    over(canvas, gold, aa_stroke(d_lantern, 2.8, 1.3) * 0.96)
    # Warm inner lantern flame core
    over(canvas, DAWN_AMBER, aa_fill(sd_diamond(px - lx, py - (ly - 12.0), 16.0, 24.0), 1.3) * 0.96)
    over(canvas, IVORY, aa_fill(sd_circle(px - lx, py - (ly - 12.0), 8.0), 1.4) * 0.98)

    # Calm lakeside wave ripples below lantern
    for wy, amp, span, col in ((84.0, 7.0, 128.0, DEW_CYAN), (110.0, 6.0, 96.0, gold), (134.0, 4.5, 62.0, DEW_CYAN)):
        wave_y = wy + amp * np.sin((px / 32.0) * math.pi * 0.5)
        d_w = np.abs(py - wave_y)
        fade = (1.0 - smoothstep(span * 0.65, span, np.abs(px))) * inner_clip
        over(canvas, col, aa_stroke(d_w, 2.8, 1.4) * fade * 0.88)

    # Tiny twilight stars
    for sx, sy, sr in ((74.0, -76.0, 18.0), (104.0, -28.0, 11.0)):
        over(canvas, CYAN_BRIGHT, aa_fill(sd_star4(px - sx, py - sy, sr, 0.54), 1.2) * 0.94)

    save_downsampled(canvas, os.path.join(ICONS_DIR, "Icon_SealDusk.png"), tw, th)


def build_icon_seal_rain():
    """256x256: Rain Forest Seal — sheltering botanical leaf, crystalline raindrop & ripples."""
    tw, th = 256, 256
    w, h = tw * 2, th * 2
    px, py = make_grid(w, h)
    gold = gold_luster(px, py, w, h)
    canvas = build_seal_medallion_base(w, h, px, py, gold, RAIN_MIST)

    inner_clip = aa_fill(sd_circle(px, py, 178.0), 2.0)
    over(canvas, RAIN_MIST, np.exp(-(np.hypot(px, py - 10.0) / 118.0) ** 2) * 0.36 * inner_clip)

    # Graceful sheltering botanical forest leaf curving on the left-top
    d_leaf1 = sd_leaf(px, py, -46.0, -14.0, math.radians(-58), 192.0, 76.0)
    d_leaf2 = sd_leaf(px, py, 56.0, 26.0, math.radians(-128), 144.0, 56.0)
    over(canvas, MEADOW_EMERALD, aa_fill(d_leaf2, 1.5) * 0.84)
    over(canvas, gold, aa_stroke(d_leaf2, 2.8, 1.3) * 0.90)
    # Leaf 2 central vein strictly along -128 deg axis (dx = cos(-128)=-0.616, dy = sin(-128)=-0.788)
    vx2, vy2 = math.cos(math.radians(-128)) * 54.0, math.sin(math.radians(-128)) * 54.0
    over(canvas, GOLD_BRIGHT, aa_stroke(sd_segment(px, py, 56.0 - vx2, 26.0 - vy2, 56.0 + vx2, 26.0 + vy2), 1.5, 1.2) * 0.65)

    over(canvas, MEADOW_EMERALD, aa_fill(d_leaf1, 1.5) * 0.92)
    over(canvas, RAIN_MIST, aa_fill(d_leaf1 + 10.0, 5.0) * 0.25)
    over(canvas, gold, aa_stroke(d_leaf1, 3.2, 1.3) * 0.96)
    # Leaf 1 central vein strictly along -58 deg axis
    vx1, vy1 = math.cos(math.radians(-58)) * 78.0, math.sin(math.radians(-58)) * 78.0
    over(canvas, GOLD_BRIGHT, aa_stroke(sd_segment(px, py, -46.0 - vx1, -14.0 - vy1, -46.0 + vx1, -14.0 + vy1), 1.8, 1.2) * 0.72)

    # Luminous crystalline raindrop centered prominently in foreground
    d_drop = sd_teardrop(px, py, 16.0, 6.0, 88.0)
    over(canvas, DEW_CYAN, np.exp(-(np.hypot(px - 16.0, py - 24.0) / 76.0) ** 2) * 0.44)
    over(canvas, DEW_CYAN, aa_fill(d_drop, 1.5) * 0.92)
    over(canvas, CYAN_BRIGHT, aa_fill(sd_circle(px - 2.0, py - 18.0, 22.0), 4.5) * 0.68 * aa_fill(d_drop, 1.5))
    over(canvas, IVORY, aa_fill(sd_circle(px - 2.0, py - 12.0, 8.5), 1.6) * 0.95)
    over(canvas, gold, aa_stroke(d_drop, 3.4, 1.3) * 0.98)

    # Delicate concentric water ripples below the raindrop
    for rx, ry, col, a in ((78.0, 20.0, DEW_CYAN, 0.85), (118.0, 30.0, gold, 0.72)):
        ex = (px - 16.0) / rx
        ey = (py - 102.0) / ry
        d_el = (np.hypot(ex, ey) - 1.0) * (rx * ry / np.hypot(rx * ey + 1e-4, ry * ex + 1e-4))
        over(canvas, col, aa_stroke(d_el, 2.4, 1.4) * a * inner_clip)

    save_downsampled(canvas, os.path.join(ICONS_DIR, "Icon_SealRain.png"), tw, th)


def build_icon_seal_firefly():
    """256x256: Firefly Gorge Seal — radiant dawn-star firefly with swept wings & glowing motes."""
    tw, th = 256, 256
    w, h = tw * 2, th * 2
    px, py = make_grid(w, h)
    gold = gold_luster(px, py, w, h)
    canvas = build_seal_medallion_base(w, h, px, py, gold, FIREFLY_WARM)

    inner_clip = aa_fill(sd_circle(px, py, 178.0), 2.0)
    # Warm rose-gold & golden firefly core glow
    over(canvas, FIREFLY_ROSE, np.exp(-(np.hypot(px, py) / 138.0) ** 2) * 0.34 * inner_clip)
    over(canvas, FIREFLY_WARM, np.exp(-(np.hypot(px, py + 8.0) / 86.0) ** 2) * 0.48 * inner_clip)

    # Graceful curved flight trail of firefly sparkles rising from bottom-left to star
    trail_pts = [(-96.0, 92.0, 8.0), (-64.0, 74.0, 10.5), (-32.0, 48.0, 12.5), (78.0, -76.0, 15.0), (108.0, -36.0, 9.5)]
    for tx, ty, tr in trail_pts:
        over(canvas, FIREFLY_WARM, np.exp(-(np.hypot(px - tx, py - ty) / (tr * 2.1)) ** 2) * 0.55 * inner_clip)
        over(canvas, IVORY, aa_fill(sd_star4(px - tx, py - ty, tr, 0.56), 1.2) * 0.94)

    # Symmetrical swept translucent fairy/firefly wings fanning from the star core
    # Upper wings
    wu_l = sd_leaf(px, py, -66.0, -32.0, math.radians(-152), 132.0, 52.0)
    wu_r = sd_leaf(px, py, 66.0, -32.0, math.radians(-28), 132.0, 52.0)
    # Lower delicate wings
    wl_l = sd_leaf(px, py, -46.0, 36.0, math.radians(146), 96.0, 34.0)
    wl_r = sd_leaf(px, py, 46.0, 36.0, math.radians(34), 96.0, 34.0)
    wings = np.minimum(np.minimum(wu_l, wu_r), np.minimum(wl_l, wl_r))
    over(canvas, DEW_CYAN, aa_fill(wings, 1.6) * 0.38)
    over(canvas, FIREFLY_WARM, aa_fill(wings + 6.0, 4.0) * 0.34)
    over(canvas, gold, aa_stroke(wings, 3.0, 1.3) * 0.96)
    over(canvas, GOLD_BRIGHT, aa_stroke(wings + 2.0, 1.0, 1.1) * 0.65)

    # Radiant 4-point dawn-star firefly heart
    d_star_outer = sd_star4(px, py + 4.0, 88.0, 0.52)
    d_star_inner = sd_star4(px, py + 4.0, 52.0, 0.54)
    over(canvas, FIREFLY_WARM, aa_fill(d_star_outer, 1.4) * 0.96)
    over(canvas, GOLD_BRIGHT, aa_stroke(d_star_outer, 2.2, 1.2) * 0.92)
    over(canvas, IVORY, aa_fill(d_star_inner, 1.2) * 0.99)

    save_downsampled(canvas, os.path.join(ICONS_DIR, "Icon_SealFirefly.png"), tw, th)


def main():
    os.makedirs(FRAMES_DIR, exist_ok=True)
    os.makedirs(ICONS_DIR, exist_ok=True)
    print(f"Generating AnimeSylva 2D UI assets into: {OUT_ROOT}")

    print("--- Frames (6) ---")
    build_frame_parchment_card()
    build_frame_emerald_glass()
    build_frame_chapter_banner()
    build_frame_interact_pill()
    build_frame_dialogue_box()
    build_frame_breath_arc()

    print("--- Icons (9) ---")
    build_icon_waypoint_diamond()
    build_icon_quest_node_done()
    build_icon_quest_node_active()
    build_icon_quest_node_pending()
    build_icon_compass_tick()
    build_icon_seal_dawn()
    build_icon_seal_dusk()
    build_icon_seal_rain()
    build_icon_seal_firefly()

    print("All 15 AnimeSylva 2D UI assets generated cleanly.")


if __name__ == "__main__":
    main()
