#!/usr/bin/env python3
"""
Process the 4 raw 2D anime Flower Fairy portraits into crisp 512x512 transparent RGBA PNGs
strictly on E: under Resources/EmoReg/AnimeSylva/Portraits/.

Pipeline:
1. 4-edge exterior flood-fill background removal (sealed cleanly by anime lineart, preserving
   iridescent white-cyan wings and bright eye catchlights).
2. Lineart-bounded enclosed background pocket removal (removes enclosed white triangles between
   hair/neck/shoulder/wings while mathematically rejecting wing speculars & eye catchlights).
3. Analytical white-fringe color decontamination (defringing) + soft edge anti-alias feathering
   so edges look razor-clean over both Deep Emerald Glass (#122421) and Warm Parchment (#F6F4E8).
4. Unified waist-up square crop across all 4 moods (zero position jump when switching expressions!)
   + premultiplied LANCZOS downsample to 512x512 RGBA PNG.
"""

from collections import deque
import os
import sys
import numpy as np
from PIL import Image

OUT_DIR = r"E:\Uni-Emo-Reg_Sys\EmoRegUnity\Assets\_Project\Resources\EmoReg\AnimeSylva\Portraits"

RAW_SOURCES = {
    "Fairy_Smile": r"C:\Users\hyr\.gemini\antigravity\brain\bb25abd5-75ed-47f3-bbb5-045c6b39aabc\fairy_smile_1798378165874.jpg",
    "Fairy_Calm": r"C:\Users\hyr\.gemini\antigravity\brain\bb25abd5-75ed-47f3-bbb5-045c6b39aabc\fairy_calm_1798378194426.jpg",
    "Fairy_Empathy": r"C:\Users\hyr\.gemini\antigravity\brain\bb25abd5-75ed-47f3-bbb5-045c6b39aabc\fairy_empathy_1798378259486.jpg",
    "Fairy_Celebrate": r"C:\Users\hyr\.gemini\antigravity\brain\bb25abd5-75ed-47f3-bbb5-045c6b39aabc\fairy_celebrate_1798378276428.jpg",
}

# Unified crop square on 1024x1024 raw images:
# All 4 portraits share bbox x:94..957, y:160..1023 -> crop 924x924 centered at x=524, flush bottom!
CROP_X0 = 62
CROP_Y0 = 100
CROP_SIZE = 924
TARGET_SIZE = 512


def dilate_bool(mask: np.ndarray, radius: int = 1) -> np.ndarray:
    """Fast pure-NumPy 2D binary dilation (Chebyshev radius)."""
    out = mask.copy()
    for _ in range(radius):
        padded = np.pad(out, 1, mode="edge")
        out = (
            padded[:-2, :-2] | padded[:-2, 1:-1] | padded[:-2, 2:]
            | padded[1:-1, :-2] | padded[1:-1, 1:-1] | padded[1:-1, 2:]
            | padded[2:, :-2] | padded[2:, 1:-1] | padded[2:, 2:]
        )
    return out


def erode_bool(mask: np.ndarray, radius: int = 1) -> np.ndarray:
    return ~dilate_bool(~mask, radius=radius)


def flood_fill_exterior(arr_u8: np.ndarray) -> np.ndarray:
    """4-connected flood-fill from all 4 image edges for near-white neutral background."""
    h, w, _ = arr_u8.shape
    arr = arr_u8.astype(np.int16)
    min_c = arr.min(axis=2)
    max_c = arr.max(axis=2)
    chroma = max_c - min_c
    # Pure white + mild JPEG ringing tolerance; stops cleanly at dark anime outlines
    cand = (min_c >= 238) & (chroma <= 13)

    bg = np.zeros((h, w), dtype=bool)
    q = deque()

    for x in range(w):
        if cand[0, x] and not bg[0, x]:
            bg[0, x] = True
            q.append((0, x))
        if cand[h - 1, x] and not bg[h - 1, x]:
            bg[h - 1, x] = True
            q.append((h - 1, x))
    for y in range(h):
        if cand[y, 0] and not bg[y, 0]:
            bg[y, 0] = True
            q.append((y, 0))
        if cand[y, w - 1] and not bg[y, w - 1]:
            bg[y, w - 1] = True
            q.append((y, w - 1))

    while q:
        cy, cx = q.popleft()
        if cy > 0 and not bg[cy - 1, cx] and cand[cy - 1, cx]:
            bg[cy - 1, cx] = True
            q.append((cy - 1, cx))
        if cy + 1 < h and not bg[cy + 1, cx] and cand[cy + 1, cx]:
            bg[cy + 1, cx] = True
            q.append((cy + 1, cx))
        if cx > 0 and not bg[cy, cx - 1] and cand[cy, cx - 1]:
            bg[cy, cx - 1] = True
            q.append((cy, cx - 1))
        if cx + 1 < w and not bg[cy, cx + 1] and cand[cy, cx + 1]:
            bg[cy, cx + 1] = True
            q.append((cy, cx + 1))

    return bg


def find_enclosed_bg_pockets(arr_u8: np.ndarray, ext_bg: np.ndarray) -> np.ndarray:
    """
    Detect true enclosed pure-white background pockets (e.g., triangles between neck/hair/shoulder/wing)
    strictly sealed by dark anime lineart, while rejecting wing specular highlights and eye catchlights.
    """
    h, w, _ = arr_u8.shape
    arr = arr_u8.astype(np.int16)
    min_c = arr.min(axis=2)
    max_c = arr.max(axis=2)
    chroma = max_c - min_c
    lum = (0.299 * arr[..., 0] + 0.587 * arr[..., 1] + 0.114 * arr[..., 2]).astype(np.float32)

    # Interior pure-white candidates (tighter than exterior to avoid pale pastel wing membrane)
    inter = (min_c >= 247) & (chroma <= 6) & (~ext_bg)
    vis = np.zeros((h, w), dtype=bool)
    pockets = np.zeros((h, w), dtype=bool)

    ys, xs = np.where(inter)
    removed_info = []

    for y0, x0 in zip(ys, xs):
        if vis[y0, x0]:
            continue
        vis[y0, x0] = True
        q = deque([(int(y0), int(x0))])
        pts = []
        while q:
            cy, cx = q.popleft()
            pts.append((cy, cx))
            for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
                if 0 <= ny < h and 0 <= nx < w and not vis[ny, nx] and inter[ny, nx]:
                    vis[ny, nx] = True
                    q.append((ny, nx))

        area = len(pts)
        if area < 35 or area > 9000:
            continue

        py_arr = np.array([p[0] for p in pts], dtype=np.int32)
        px_arr = np.array([p[1] for p in pts], dtype=np.int32)
        cx_mean = float(px_arr.mean())
        cy_mean = float(py_arr.mean())

        # Hard face/eye safety zone: never remove anything inside face/eyes/mouth
        if 375 <= cx_mean <= 635 and 300 <= cy_mean <= 495:
            continue

        # Build local bounding box mask to check boundary luminance (dark lineart vs bright wing)
        y_min = max(0, int(py_arr.min()) - 4)
        y_max = min(h, int(py_arr.max()) + 5)
        x_min = max(0, int(px_arr.min()) - 4)
        x_max = min(w, int(px_arr.max()) + 5)

        local_comp = np.zeros((y_max - y_min, x_max - x_min), dtype=bool)
        local_comp[py_arr - y_min, px_arr - x_min] = True
        ring = dilate_bool(local_comp, radius=3) & (~local_comp)
        ring_lum = lum[y_min:y_max, x_min:x_max][ring]

        if ring_lum.size == 0:
            continue

        mean_ring_lum = float(ring_lum.mean())
        dark_frac = float((ring_lum < 205.0).mean())

        # True enclosed background gap is bordered by crisp dark anime lineart;
        # a wing highlight is bordered by pale cyan/white membrane (mean lum > 235, dark_frac ~ 0).
        if mean_ring_lum < 218.0 and dark_frac >= 0.36:
            # Expand slightly into immediate near-white JPEG ring pixels inside this pocket
            local_cand = (min_c[y_min:y_max, x_min:x_max] >= 238) & (chroma[y_min:y_max, x_min:x_max] <= 12)
            expanded = dilate_bool(local_comp, radius=2) & local_cand
            pockets[y_min:y_max, x_min:x_max] |= (local_comp | expanded)
            removed_info.append((area, int(cx_mean), int(cy_mean), round(mean_ring_lum, 1)))

    return pockets, removed_info


def defringe_and_matte(arr_u8: np.ndarray, bg_mask: np.ndarray) -> np.ndarray:
    """
    Compute clean analytical alpha matte and decontaminate white background fringe along the
    1-3px silhouette boundary so edges look crisp on both dark (#122421) and light (#F6F4E8) UI.
    """
    h, w, _ = arr_u8.shape
    rgb = arr_u8.astype(np.float32) / 255.0
    fg = ~bg_mask

    # Identify 1px, 2px, and 3px boundary bands inside foreground
    band1 = fg & dilate_bool(bg_mask, radius=1)
    band2 = fg & dilate_bool(bg_mask, radius=2) & (~band1)
    edge_zone = band1 | band2
    solid_fg = fg & (~edge_zone)

    # Estimate local solid foreground color F_est for edge pixels via weighted neighbor average
    # (pure NumPy shifts across a 5x5 window using solid_fg pixels only)
    sum_rgb = np.zeros((h, w, 3), dtype=np.float32)
    sum_w = np.zeros((h, w), dtype=np.float32)

    solid_f = solid_fg.astype(np.float32)
    padded_rgb = np.pad(rgb * solid_f[..., None], ((2, 2), (2, 2), (0, 0)), mode="edge")
    padded_w = np.pad(solid_f, ((2, 2), (2, 2)), mode="edge")

    for dy in range(-2, 3):
        for dx in range(-2, 3):
            if dx == 0 and dy == 0:
                continue
            dist2 = dx * dx + dy * dy
            wt = 1.0 / (dist2 ** 0.75)
            ys = slice(2 + dy, 2 + dy + h)
            xs = slice(2 + dx, 2 + dx + w)
            sum_rgb += padded_rgb[ys, xs] * wt
            sum_w += padded_w[ys, xs] * wt

    has_solid = sum_w > 1e-4
    f_est = np.where(has_solid[..., None], sum_rgb / np.maximum(sum_w[..., None], 1e-4), rgb)

    # Analytical alpha solving against pure white W = (1, 1, 1):
    # Observed = alpha * F_est + (1 - alpha) * W  =>  W - Obs = alpha * (W - F_est)
    white = np.ones_like(rgb)
    d_obs = white - rgb
    d_fg = white - f_est
    denom = np.sum(d_fg * d_fg, axis=2)
    proj = np.sum(d_obs * d_fg, axis=2)

    # Default alpha: 1 inside fg, 0 inside bg
    alpha = fg.astype(np.float32)

    # Distance from white for observed pixel
    obs_dist_white = np.sqrt(np.sum(d_obs * d_obs, axis=2))

    # For band1 (outermost 1px touching white background):
    # Compute smooth analytical alpha, tapering near-white AA pixels smoothly to 0
    raw_a = np.where(denom > 0.015, proj / np.maximum(denom, 0.015), np.clip(obs_dist_white / 0.35, 0.0, 1.0))
    raw_a = np.clip(raw_a, 0.0, 1.0)
    # Slightly tighten outer AA curve to eliminate chalky white halo without nibbling dark outlines
    a_band1 = np.clip((raw_a - 0.14) / 0.74, 0.0, 1.0)
    # Keep dark outline pixels solid
    a_band1 = np.where(obs_dist_white > 0.42, np.maximum(a_band1, 0.90), a_band1)

    # For band2 (second pixel in): only soften if pixel is noticeably white-contaminated (> 0.86 lum)
    lum = 0.299 * rgb[..., 0] + 0.587 * rgb[..., 1] + 0.114 * rgb[..., 2]
    a_band2 = np.where(lum > 0.86, np.clip((raw_a - 0.06) / 0.80, 0.0, 1.0), 1.0)

    alpha = np.where(band1, a_band1, alpha)
    alpha = np.where(band2, np.minimum(alpha, a_band2), alpha)

    # Decontaminate white background spill in RGB along edge_zone!
    out_rgb = rgb.copy()
    decon_mask = edge_zone & (alpha > 0.01) & (alpha < 0.995)
    safe_a = np.maximum(alpha, 0.18)[..., None]
    unmixed = np.clip((rgb - (1.0 - alpha[..., None]) * 1.0) / safe_a, 0.0, 1.0)
    # Blend unmixed RGB smoothly toward solid neighbor F_est where alpha is low
    trust = np.clip((alpha - 0.15) / 0.65, 0.0, 1.0)[..., None]
    clean_edge_rgb = unmixed * trust + f_est * (1.0 - trust)

    # Also subtly decontaminate band1 high-alpha pixels that still picked up subtle white halo
    light_halo = band1 & (alpha >= 0.995) & (lum > 0.72)
    halo_rgb = np.clip(rgb * 0.65 + f_est * 0.35, 0.0, 1.0)

    out_rgb = np.where(decon_mask[..., None], clean_edge_rgb, out_rgb)
    out_rgb = np.where(light_halo[..., None], halo_rgb, out_rgb)
    # Zero RGB on fully transparent pixels for clean PNG compression & texture mip filtering
    out_rgb = np.where((alpha <= 0.005)[..., None], f_est, out_rgb)

    rgba = np.concatenate([np.clip(out_rgb, 0.0, 1.0), np.clip(alpha, 0.0, 1.0)[..., None]], axis=2)
    return rgba


def premul_lanczos_resize(rgba_f32: np.ndarray, target_size: int) -> Image.Image:
    """Resize float32 straight RGBA cleanly via premultiplied alpha to avoid dark/white fringe."""
    h, w, _ = rgba_f32.shape
    a = np.clip(rgba_f32[..., 3:4], 0.0, 1.0)
    premul = np.concatenate([rgba_f32[..., :3] * a, a], axis=2)
    premul_u8 = np.clip(np.round(premul * 255.0), 0, 255).astype(np.uint8)
    img_pm = Image.fromarray(premul_u8, mode="RGBA").resize((target_size, target_size), Image.Resampling.LANCZOS)

    out_pm = np.asarray(img_pm, dtype=np.float32) / 255.0
    out_a = out_pm[..., 3:4]
    safe_a = np.where(out_a > 1e-4, out_a, 1.0)
    out_rgb = np.where(out_a > 1e-4, np.clip(out_pm[..., :3] / safe_a, 0.0, 1.0), 0.0)
    # Kill ultra-faint alpha dust (< 2/255)
    out_a = np.where(out_a < (2.0 / 255.0), 0.0, out_a)
    out_rgba = np.concatenate([out_rgb, out_a], axis=2)
    out_u8 = np.clip(np.round(out_rgba * 255.0), 0, 255).astype(np.uint8)
    return Image.fromarray(out_u8, mode="RGBA")


def process_one(name: str, src_path: str) -> Image.Image:
    if not os.path.exists(src_path):
        raise FileNotFoundError(f"Missing raw portrait: {src_path}")

    im = Image.open(src_path).convert("RGB")
    arr = np.asarray(im, dtype=np.uint8)
    h, w, _ = arr.shape
    if (w, h) != (1024, 1024):
        im = im.resize((1024, 1024), Image.Resampling.LANCZOS)
        arr = np.asarray(im, dtype=np.uint8)

    ext_bg = flood_fill_exterior(arr)
    pockets, pocket_info = find_enclosed_bg_pockets(arr, ext_bg)
    bg_mask = ext_bg | pockets

    rgba_full = defringe_and_matte(arr, bg_mask)

    # Unified waist-up crop flush to bottom edge
    crop = rgba_full[CROP_Y0:CROP_Y0 + CROP_SIZE, CROP_X0:CROP_X0 + CROP_SIZE, :]
    out_img = premul_lanczos_resize(crop, TARGET_SIZE)

    os.makedirs(OUT_DIR, exist_ok=True)
    out_path = os.path.join(OUT_DIR, f"{name}.png")
    out_img.save(out_path, "PNG", optimize=True)

    # Stats
    out_arr = np.asarray(out_img)
    trans_pct = float((out_arr[..., 3] == 0).mean() * 100.0)
    semi_pct = float(((out_arr[..., 3] > 0) & (out_arr[..., 3] < 255)).mean() * 100.0)
    print(f"  [OK] {name}.png ({TARGET_SIZE}x{TARGET_SIZE}) | transparent={trans_pct:.1f}% semiAA={semi_pct:.2f}% | pockets={len(pocket_info)} {pocket_info}")
    return out_img


def main():
    print(f"Processing 4 Flower Fairy portraits into: {OUT_DIR}")
    results = {}
    for name, path in RAW_SOURCES.items():
        results[name] = process_one(name, path)

    # Optional QA preview sheet on Deep Emerald Glass (#122421) if requested via --qa-sheet <path>
    if len(sys.argv) >= 3 and sys.argv[1] == "--qa-sheet":
        qa_path = sys.argv[2]
        os.makedirs(os.path.dirname(qa_path), exist_ok=True)
        sheet = Image.new("RGBA", (TARGET_SIZE * 2, TARGET_SIZE * 2), (18, 36, 33, 255))
        order = ["Fairy_Smile", "Fairy_Calm", "Fairy_Empathy", "Fairy_Celebrate"]
        positions = [(0, 0), (TARGET_SIZE, 0), (0, TARGET_SIZE), (TARGET_SIZE, TARGET_SIZE)]
        for name, pos in zip(order, positions):
            sheet.alpha_composite(results[name], dest=pos)
        sheet.convert("RGB").save(qa_path, "PNG")
        print(f"  [QA] Saved dark-emerald matting inspection sheet: {qa_path}")

    print("All 4 Flower Fairy portraits processed cleanly.")


if __name__ == "__main__":
    main()
