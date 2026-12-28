"""Procedural painterly textures for the Small-Magic stylized world (numpy only, no bpy).

All arrays are float RGBA in 0..1, row 0 = TOP of the image (PNG order).
Generated at 2x supersampling then box-downsampled for clean anti-aliased alpha.
"""
import math
import struct
import zlib

import numpy as np


# ----------------------------------------------------------------------------- io
def save_png(path, rgba):
    a = np.clip(rgba * 255.0 + 0.5, 0, 255).astype(np.uint8)
    h, w, _ = a.shape
    raw = b"".join(b"\x00" + a[y].tobytes() for y in range(h))

    def chunk(t, d):
        c = struct.pack(">I", len(d)) + t + d
        return c + struct.pack(">I", zlib.crc32(t + d) & 0xFFFFFFFF)

    png = (b"\x89PNG\r\n\x1a\n"
           + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0))
           + chunk(b"IDAT", zlib.compress(raw, 9))
           + chunk(b"IEND", b""))
    with open(path, "wb") as f:
        f.write(png)


# -------------------------------------------------------------------------- noise
def vnoise(h, w, cy, cx, rng):
    """Periodic (tileable) value noise with cy x cx cells over the image."""
    g = rng.random((cy, cx))
    ys = (np.arange(h) + 0.5) / h * cy
    xs = (np.arange(w) + 0.5) / w * cx
    y0 = np.floor(ys).astype(int)
    x0 = np.floor(xs).astype(int)
    fy = ys - y0
    fx = xs - x0
    fy = fy * fy * (3 - 2 * fy)
    fx = fx * fx * (3 - 2 * fx)
    y1 = (y0 + 1) % cy
    x1 = (x0 + 1) % cx
    y0 %= cy
    x0 %= cx
    a = g[y0][:, x0]
    b = g[y0][:, x1]
    c = g[y1][:, x0]
    d = g[y1][:, x1]
    fx = fx[None, :]
    fy = fy[:, None]
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy


def fbm(h, w, cy, cx, rng, octaves=4):
    s = 0.0
    amp = 1.0
    tot = 0.0
    for o in range(octaves):
        s = s + amp * vnoise(h, w, cy * 2 ** o, cx * 2 ** o, rng)
        tot += amp
        amp *= 0.5
    return s / tot


def box_blur(img, r):
    r = int(r)
    if r < 1:
        return img

    def blur1(a, axis):
        a = np.swapaxes(a, 0, axis)
        pad = np.concatenate([np.repeat(a[:1], r, 0), a, np.repeat(a[-1:], r, 0)], 0)
        c = np.cumsum(pad, 0, dtype=np.float64)
        c = np.concatenate([np.zeros_like(c[:1]), c], 0)
        out = (c[2 * r + 1:] - c[:-2 * r - 1]) / (2 * r + 1)
        return np.swapaxes(out, 0, axis)

    return blur1(blur1(img, 0), 1)


def down2(a):
    h, w = a.shape[:2]
    if a.ndim == 2:
        return a.reshape(h // 2, 2, w // 2, 2).mean(axis=(1, 3))
    return a.reshape(h // 2, 2, w // 2, 2, a.shape[2]).mean(axis=(1, 3))


def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def bleed(rgb, alpha):
    """Push opaque colours outward into transparent texels (prevents dark mip fringes)."""
    out = rgb.copy()
    w = (alpha > 0.5).astype(np.float64)
    filled = w.copy()
    acc = rgb * w[..., None]
    for r in (2, 4, 8, 16, 32, 64, 128):
        bw = box_blur(w, r)
        brgb = box_blur(acc, r)
        m = (filled < 0.5) & (bw > 1e-5)
        out[m] = brgb[m] / bw[m][:, None]
        filled[m] = 1.0
    return out


def ramp3(s, dark, mid, light, pivot=0.55):
    s = np.clip(s, 0.0, 1.25)[..., None]
    lo = dark + (mid - dark) * np.clip(s / pivot, 0, 1)
    hi = mid + (light - mid) * np.clip((s - pivot) / (1.0 - pivot), 0, 1.2)
    return np.where(s < pivot, lo, hi)


def finish(col_ss, a_ss):
    a = down2(a_ss)
    prem = down2(col_ss * a_ss[..., None])
    col = prem / np.maximum(a, 1e-6)[..., None]
    col = bleed(col, a)
    return np.concatenate([np.clip(col, 0, 1), a[..., None]], axis=2)


# ------------------------------------------------------------ 1. leaf cluster
def tex_leaf_cluster(S=1024, seed=11):
    rng = np.random.default_rng(seed)
    SS = S * 2
    ys = 1 - (np.arange(SS) + 0.5) / SS * 2
    xs = (np.arange(SS) + 0.5) / SS * 2 - 1
    X, Y = np.meshgrid(xs, ys)
    col = np.zeros((SS, SS, 3))
    A = np.zeros((SS, SS))
    dark = np.array([0.20, 0.42, 0.31])
    mid = np.array([0.46, 0.71, 0.35])
    light = np.array([0.80, 0.93, 0.50])
    Ld = np.array([-0.45, 0.66, 0.60])
    Ld /= np.linalg.norm(Ld)
    paint = fbm(SS, SS, 5, 5, rng, 5)
    strokes = fbm(SS, SS, 40, 9, rng, 3)

    lobes = []
    for k in range(5):
        a = math.radians(90 + 72 * k + rng.uniform(-9, 9))
        d = 0.40 + rng.uniform(-0.03, 0.03)
        lobes.append((math.cos(a) * d, math.sin(a) * d + 0.03, 0.31 + rng.uniform(-0.015, 0.03)))
    lobes.sort(key=lambda l: l[1])
    lobes.append((0.0, 0.04, 0.35))

    def to_px(x, y):
        return (x + 1) / 2 * SS, (1 - y) / 2 * SS

    for li, (cx, cy, R) in enumerate(lobes):
        dist = np.hypot(X - cx, Y - cy)
        ang = np.arctan2(Y - cy, X - cx)
        edge = R * (0.86 + 0.05 * np.sin(ang * 7 + li) + 0.06 * (paint - 0.5))
        mask = dist < edge
        fold = np.zeros((SS, SS))
        K = 12
        for k in range(K):
            a = 2 * math.pi * k / K + rng.uniform(-0.18, 0.18) + li
            dv = np.array([math.cos(a), math.sin(a)])
            pv = np.array([-dv[1], dv[0]])
            base = np.array([cx, cy]) + dv * R * 0.58
            Ll = R * rng.uniform(0.52, 0.62)
            hw = R * rng.uniform(0.21, 0.27)
            tip = base + dv * Ll
            xmin = min(base[0], tip[0]) - hw
            xmax = max(base[0], tip[0]) + hw
            ymin = min(base[1], tip[1]) - hw
            ymax = max(base[1], tip[1]) + hw
            c0, r1 = to_px(xmin, ymin)
            c1, r0 = to_px(xmax, ymax)
            c0 = max(0, int(c0) - 2); c1 = min(SS, int(c1) + 2)
            r0 = max(0, int(r0) - 2); r1 = min(SS, int(r1) + 2)
            if c1 <= c0 or r1 <= r0:
                continue
            sx = X[r0:r1, c0:c1] - base[0]
            sy = Y[r0:r1, c0:c1] - base[1]
            s = (sx * dv[0] + sy * dv[1]) / Ll
            q = sx * pv[0] + sy * pv[1]
            prof = np.sin(np.pi * np.clip(s, 0, 1)) ** 0.62 * (1 - 0.22 * np.clip(s, 0, 1))
            inside = (s > 0) & (s < 1) & (np.abs(q) < hw * prof)
            mask[r0:r1, c0:c1] |= inside
            side = math.copysign(1.0, pv[0] * Ld[0] + pv[1] * Ld[1])
            f = np.where(inside, 0.10 * side * np.sign(q) * np.clip(s * 1.6, 0, 1), 0.0)
            fold[r0:r1, c0:c1] = np.where(inside, f, fold[r0:r1, c0:c1])
        # sphere-ish shading of the lobe
        Rv = R * 1.22
        nx = (X - cx) / Rv
        ny = (Y - cy) / Rv
        nz = np.sqrt(np.clip(1 - nx * nx - ny * ny, 0.04, 1))
        nn = np.sqrt(nx * nx + ny * ny + nz * nz)
        lam = np.clip((nx * Ld[0] + ny * Ld[1] + nz * Ld[2]) / nn, 0, 1)
        shade = 0.30 + 0.78 * lam + fold + 0.26 * (paint - 0.5) + 0.10 * (strokes - 0.5)
        shade = shade * (0.55 + 0.45) + 0.0
        shade = shade * 0.5 + np.round(shade * 4) / 4 * 0.5  # painterly banding
        # contact shadow of this lobe onto what is already painted
        m = mask.astype(np.float64)
        sh = np.roll(np.roll(m, int(SS * 0.012), axis=1), int(SS * 0.014), axis=0)
        sh = box_blur(sh, int(SS * 0.010))
        col *= (1 - 0.38 * (sh * (1 - m)))[..., None]
        c = ramp3(shade, dark, mid, light)
        col = np.where(mask[..., None], c, col)
        A = np.where(mask, 1.0, A)
    # gentle inner AO toward cluster centre-bottom
    ao = 1 - 0.16 * np.clip(1 - np.hypot(X, Y + 0.25) / 0.7, 0, 1)
    col *= ao[..., None]
    return finish(col, A)


# ------------------------------------------------------------ 2. pine frond
def tex_pine_needle(W=512, H=1024, seed=23):
    rng = np.random.default_rng(seed)
    WS, HS = W * 2, H * 2
    xs = (np.arange(WS) + 0.5) / WS * 2 - 1
    v = 1 - (np.arange(HS) + 0.5) / HS
    X, V = np.meshgrid(xs, v)
    ax = np.abs(X)
    E = 0.97 * np.clip(V / 0.10, 0, 1) ** 0.5 * (1 - V) ** 0.62
    N = 7.0
    ph = (V - 0.34 * ax) * N + (X > 0) * 0.5
    f = ph - np.floor(ph)
    jag = fbm(HS, WS, 16, 4, rng, 3)
    edge = E * (0.56 + 0.44 * f ** 0.8) * (0.94 + 0.12 * jag)
    needles = (ax < edge) & (V > 0.07) & (ax < E * 0.98 + 0.02)
    spine_w = 0.032 * (1 - 0.7 * V)
    spine = (ax < spine_w) & (V < 0.985)
    mask = needles | spine
    layer = 0.38 + 0.62 * f ** 1.25
    across = 0.78 + 0.30 * np.clip(ax / np.maximum(E, 1e-3), 0, 1)
    streak = 0.5 + 0.5 * np.sin((V - 0.34 * ax) * N * 2 * np.pi * 6.0 + jag * 7.0)
    n2 = fbm(HS, WS, 6, 3, rng, 4)
    shade = layer * across + 0.13 * (streak - 0.5) + 0.22 * (n2 - 0.5) + 0.12 * V
    shade = shade * 0.6 + np.round(shade * 4) / 4 * 0.4
    dark = np.array([0.12, 0.26, 0.20])
    mid = np.array([0.25, 0.48, 0.30])
    light = np.array([0.47, 0.70, 0.37])
    col = ramp3(shade, dark, mid, light)
    spine_col = np.array([0.36, 0.31, 0.21])
    col = np.where((spine & (ax < spine_w * 0.8))[..., None], spine_col, col)
    return finish(col, mask.astype(np.float64))


# ------------------------------------------------------------ 3. bark
def tex_bark(S=1024, seed=37):
    rng = np.random.default_rng(seed)
    u = (np.arange(S) + 0.5) / S
    v = (np.arange(S) + 0.5) / S
    U, Vv = np.meshgrid(u, v[::-1])
    warp = fbm(S, S, 3, 4, rng, 4)
    grain = fbm(S, S, 3, 12, rng, 4)
    fine = fbm(S, S, 10, 48, rng, 3)
    g = U * 6 + (warp - 0.5) * 1.3 + (grain - 0.5) * 0.45
    pid = np.floor(g).astype(int) % 6
    gf = g - np.floor(g)
    plate_rand = rng.random(6)
    crev = smoothstep(0.0, 0.13, gf) * smoothstep(1.0, 0.86, gf)
    # horizontal plate breaks
    br = (Vv * 3 + plate_rand[pid] * 3.0)
    brf = br - np.floor(br)
    crev *= 1 - 0.85 * (smoothstep(0.0, 0.02, brf) * smoothstep(0.05, 0.03, brf))
    hl = smoothstep(0.10, 0.28, gf) * smoothstep(0.62, 0.30, gf)
    shade = 0.22 + 0.62 * crev + 0.22 * hl + 0.20 * (fine - 0.5) + 0.15 * (plate_rand[pid] - 0.5)
    shade = shade * 0.55 + np.round(shade * 5) / 5 * 0.45
    crev_c = np.array([0.22, 0.15, 0.12])
    mid = np.array([0.44, 0.31, 0.22])
    light = np.array([0.66, 0.51, 0.36])
    col = ramp3(shade, crev_c, mid, light, pivot=0.5)
    moss = fbm(S, S, 2, 3, rng, 3)
    mossw = np.clip((moss - 0.58) * 3.0, 0, 0.35)[..., None] * (1 - crev[..., None] * 0.3)
    col = col * (1 - mossw) + np.array([0.38, 0.46, 0.28]) * mossw
    col = box_blur(col, 1)
    return np.concatenate([np.clip(col, 0, 1), np.ones((S, S, 1))], axis=2)


# ------------------------------------------------------------ 4. fairy wing
WING_ROOT_UV = (0.04, 0.40)


def tex_fairy_wing(S=1024, seed=41):
    rng = np.random.default_rng(seed)
    u = (np.arange(S) + 0.5) / S
    v = 1 - (np.arange(S) + 0.5) / S
    U, Vv = np.meshgrid(u, v)
    px = U - WING_ROOT_UV[0]
    py = Vv - WING_ROOT_UV[1]

    def ell(cx, cy, rx, ry, rot):
        c, s = math.cos(rot), math.sin(rot)
        x = (px - cx) * c + (py - cy) * s
        y = -(px - cx) * s + (py - cy) * c
        return (np.sqrt((x / rx) ** 2 + (y / ry) ** 2) - 1.0) * min(rx, ry)

    fore = ell(0.47, 0.27, 0.46, 0.25, math.radians(28))
    hind = ell(0.33, -0.13, 0.31, 0.19, math.radians(-30))
    root = ell(0.03, 0.02, 0.07, 0.08, 0.0)
    k = 0.05
    def smin(a, b):
        h = np.clip(0.5 + 0.5 * (b - a) / k, 0, 1)
        return b * (1 - h) + a * h - k * h * (1 - h)
    sd = smin(smin(fore, hind), root)
    sd = sd + 0.006 * np.sin(np.arctan2(py, px) * 26)  # gentle scalloped edge
    edge_a = smoothstep(0.004, -0.022, sd)
    r = np.hypot(px, py)
    th = np.arctan2(py, px) - 0.18 * r
    veins = np.zeros_like(r)
    for ang in np.radians([-62, -44, -27, -10, 6, 20, 34, 48, 63]):
        d = r * np.abs(np.sin(th - ang))
        w = 0.0035 + 0.0045 * np.clip(1 - r, 0, 1)
        front = np.cos(th - ang) > 0
        veins = np.maximum(veins, np.exp(-(d / w) ** 2) * front * smoothstep(0.07, 0.16, r))
    for rr in (0.20, 0.38, 0.55):
        veins = np.maximum(veins, 0.55 * np.exp(-((r - rr) / 0.0035) ** 2))
    rim = smoothstep(-0.055, -0.004, sd)
    dots = np.zeros_like(r)
    for _ in range(9):
        a = math.radians(rng.uniform(-50, 55))
        rad = rng.uniform(0.42, 0.70)
        cx, cy = math.cos(a) * rad, math.sin(a) * rad
        dd = np.hypot(px - cx, py - cy)
        dots = np.maximum(dots, smoothstep(0.022, 0.010, dd))
    dots *= (sd < -0.02)
    t = np.clip(r / 0.85, 0, 1)[..., None]
    pink = np.array([1.00, 0.76, 0.89])
    lav = np.array([0.90, 0.88, 1.00])
    cyan = np.array([0.60, 0.95, 1.00])
    col = np.where(t < 0.5, pink + (lav - pink) * (t / 0.5), lav + (cyan - lav) * ((t - 0.5) / 0.5))
    shimmer = fbm(S, S, 6, 6, rng, 3)[..., None]
    col = col * (0.92 + 0.16 * shimmer)
    white = np.array([1.0, 1.0, 1.0])
    vmix = np.clip(veins + rim * 0.65 + dots, 0, 1)[..., None]
    col = col * (1 - vmix) + white * vmix
    alpha = (0.30 + 0.18 * (1 - t[..., 0]) + 0.10 * shimmer[..., 0] + 0.45 * veins + 0.42 * rim + 0.5 * dots)
    alpha = np.clip(alpha, 0, 1) * edge_a
    return np.concatenate([np.clip(col, 0, 1), alpha[..., None]], axis=2)


def generate_all(tex_dir):
    import os
    os.makedirs(tex_dir, exist_ok=True)
    out = {}
    for name, fn in (("Tex_SM_LeafCluster.png", tex_leaf_cluster),
                     ("Tex_SM_PineNeedle.png", tex_pine_needle),
                     ("Tex_SM_Bark.png", tex_bark),
                     ("Tex_SM_FairyWing.png", tex_fairy_wing)):
        img = fn()
        p = os.path.join(tex_dir, name)
        save_png(p, img)
        out[name] = {"path": p, "size": [int(img.shape[1]), int(img.shape[0])],
                     "alpha_coverage": round(float((img[..., 3] > 0.5).mean()), 4)}
    return out
