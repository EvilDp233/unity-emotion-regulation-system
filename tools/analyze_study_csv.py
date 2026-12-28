# -*- coding: utf-8 -*-
"""Offline statistical analysis & 300-DPI Chinese chart pipeline for EmoRegUnity.

Strictly aligned with Thesis Section 6.4:
  - Primary  : Design B (Within-subject AB/BA crossover, target N=10-12 pairs)
  - Fallback : Design A (Between-subject independent groups)

Pure Python stdlib statistical engine (works on BOTH Python 3.9 and 3.11 with zero pip deps):
  1. CSV schema audit (sessions.csv strictly 27 cols, panas_items.csv 7 cols, events.csv 7 cols)
  2. Careless-responding QC (straight_line_*, fast_survey_* < 12s, emotion_panas_match)
  3. Cronbach's alpha reliability (Eq. 6-2, K=10)
  4. AB/BA sequence balance & washout (< 24h) audit for Design B
  5. Shapiro-Wilk normality test (Royston AS R94, 3 <= N <= 50, alpha=0.05)
  6. Parametric: Paired t-test + Cohen's d_z + 95% CI (Design B) / Welch t + Hedges' g (Design A)
  7. Non-parametric: Wilcoxon signed-rank + r=|Z|/sqrt(N) + 95% CI (Design B)
                     / Mann-Whitney U + r=|Z|/sqrt(N) + 95% CI (Design A)
  8. 3 publication-grade 300-DPI Chinese PNG charts via Pillow (gracefully skipped if Pillow absent)

Usage:
  python tools/analyze_study_csv.py --data-dir <FormalDir> --out-dir <OutDir> [--design auto|within|between]
  python tools/analyze_study_csv.py --synthetic-self-test [--out-dir tools/_selftest_out]
"""
import argparse
import csv
import datetime as dt
import json
import math
import os
import random
import shutil
import statistics
import sys
import tempfile
from collections import Counter, defaultdict

EXPECTED_SESSIONS_COLS = 27
EXPECTED_ITEMS_COLS = 7
EXPECTED_EVENTS_COLS = 7

PATH_ORDER = [
    "Happy_Maintain",
    "Happy_CalmDown",
    "Sad_ToCalm",
    "Sad_ToPositive",
    "Control_FreeRoam",
]

PATH_ZH = {
    "Happy_Maintain": "高兴维持（晨曦花谷）",
    "Happy_CalmDown": "高兴平复（暮色湖畔）",
    "Sad_ToCalm": "悲伤归静（雨雾深林）",
    "Sad_ToPositive": "悲伤转正（萤火幽谷）",
    "Control_FreeRoam": "对照组（自由漫游）",
}

EVENT_ZH = {
    "quest_act_start": "主线幕开启",
    "quest_act_complete": "主线幕完成",
    "wayfinding_pulse": "Q键寻路",
    "minigame_savor_pick": "美好定格",
    "minigame_lantern_release": "轻放水灯",
    "minigame_breath_sync": "节律呼吸",
    "minigame_grounding_focus": "感官着陆",
    "minigame_echo_sequence": "回声灯序",
    "fairy_dialogue": "花精灵对白",
    "journal_toggle": "旅途手记",
}

SYNTHETIC_WATERMARK = "【工程管线自测合成数据 · 严禁用于论文实证】"


# =========================================================================
# 1. Pure-Stdlib Probability & Statistical Functions
# =========================================================================

def norm_cdf(x):
    return 0.5 * (1.0 + math.erf(x / math.sqrt(2.0)))


def norm_ppf(p):
    """Acklam's rational approximation for inverse standard normal CDF (accurate to ~1e-9)."""
    if p <= 0.0:
        return -1e9
    if p >= 1.0:
        return 1e9
    a = [-3.969683028665376e+01, 2.209460984245205e+02, -2.759285104469687e+02,
         1.383577518672690e+02, -3.066479806614716e+01, 2.506628277459239e+00]
    b = [-5.447609879822406e+01, 1.615858368580409e+02, -1.556989798598866e+02,
         6.680131188771972e+01, -1.328068155288572e+01]
    c = [-7.784894002430293e-03, -3.223964580411365e-01, -2.400758277161838e+00,
         -2.549732539343734e+00, 4.374664141464968e+00, 2.938163982698783e+00]
    d = [7.784695709041462e-03, 3.224671290700398e-01, 2.445134137142996e+00,
         3.754408661907416e+00]
    plow, phigh = 0.02425, 1.0 - 0.02425
    if p < plow:
        q = math.sqrt(-2.0 * math.log(p))
        return (((((c[0] * q + c[1]) * q + c[2]) * q + c[3]) * q + c[4]) * q + c[5]) / \
               ((((d[0] * q + d[1]) * q + d[2]) * q + d[3]) * q + 1.0)
    if p <= phigh:
        q = p - 0.5
        r = q * q
        return (((((a[0] * r + a[1]) * r + a[2]) * r + a[3]) * r + a[4]) * r + a[5]) * q / \
               (((((b[0] * r + b[1]) * r + b[2]) * r + b[3]) * r + b[4]) * r + 1.0)
    q = math.sqrt(-2.0 * math.log(1.0 - p))
    return -(((((c[0] * q + c[1]) * q + c[2]) * q + c[3]) * q + c[4]) * q + c[5]) / \
            ((((d[0] * q + d[1]) * q + d[2]) * q + d[3]) * q + 1.0)


def _betacf(a, b, x):
    """Continued fraction for incomplete beta function (Numerical Recipes Lentz)."""
    max_iter = 200
    eps = 3.0e-10
    fpmin = 1.0e-30
    qab = a + b
    qap = a + 1.0
    qam = a - 1.0
    c = 1.0
    d = 1.0 - qab * x / qap
    if abs(d) < fpmin:
        d = fpmin
    d = 1.0 / d
    h = d
    for m in range(1, max_iter + 1):
        m2 = 2 * m
        aa = m * (b - m) * x / ((qam + m2) * (a + m2))
        d = 1.0 + aa * d
        if abs(d) < fpmin:
            d = fpmin
        c = 1.0 + aa / c
        if abs(c) < fpmin:
            c = fpmin
        d = 1.0 / d
        h *= d * c
        aa = -(a + m) * (qab + m) * x / ((a + m2) * (qap + m2))
        d = 1.0 + aa * d
        if abs(d) < fpmin:
            d = fpmin
        c = 1.0 + aa / c
        if abs(c) < fpmin:
            c = fpmin
        d = 1.0 / d
        del_v = d * c
        h *= del_v
        if abs(del_v - 1.0) < eps:
            break
    return h


def betai(a, b, x):
    if x <= 0.0:
        return 0.0
    if x >= 1.0:
        return 1.0
    bt = math.exp(math.lgamma(a + b) - math.lgamma(a) - math.lgamma(b) + a * math.log(x) + b * math.log(1.0 - x))
    if x < (a + 1.0) / (a + b + 2.0):
        return bt * _betacf(a, b, x) / a
    return 1.0 - bt * _betacf(b, a, 1.0 - x) / b


def t_cdf(t_val, df):
    if df <= 0:
        return float("nan")
    x = df / (df + t_val * t_val)
    ib = betai(0.5 * df, 0.5, x)
    return 1.0 - 0.5 * ib if t_val >= 0.0 else 0.5 * ib


def t_ppf(p, df):
    """Bisection inverse Student's t CDF (accurate to ~1e-7)."""
    if p == 0.5:
        return 0.0
    if p < 0.5:
        return -t_ppf(1.0 - p, df)
    lo, hi = 0.0, 20.0
    while t_cdf(hi, df) < p and hi < 1e4:
        hi *= 2.0
    for _ in range(80):
        mid = 0.5 * (lo + hi)
        if t_cdf(mid, df) < p:
            lo = mid
        else:
            hi = mid
    return 0.5 * (lo + hi)


def poly(coefs, x):
    res = coefs[-1]
    for c in reversed(coefs[:-1]):
        res = res * x + c
    return res


def shapiro_wilk(vals):
    """Royston (1992/1995) AS R94 Shapiro-Wilk normality test for 3 <= n <= 50."""
    xs = sorted(vals)
    n = len(xs)
    if n < 3:
        return {"W": float("nan"), "p": float("nan"), "normal": None, "note": "n < 3"}
    rng = xs[-1] - xs[0]
    if rng == 0.0:
        return {"W": 1.0, "p": 1.0, "normal": True, "note": "zero variance"}

    m = [norm_ppf((i + 1 - 0.375) / (n + 0.25)) for i in range(n)]
    m_ss = sum(mi * mi for mi in m)
    u = 1.0 / math.sqrt(n)
    c1 = [0.0, 0.221157, -0.147981, -2.07119, 4.434685, -2.706056]
    c2 = [0.0, 0.042981, -0.293762, -1.752461, 5.682633, -3.582633]
    a = [0.0] * n
    a[-1] = m[-1] / math.sqrt(m_ss) + poly(c1, u)
    a[0] = -a[-1]
    if n > 5:
        a[-2] = m[-2] / math.sqrt(m_ss) + poly(c2, u)
        a[1] = -a[-2]
        phi = (m_ss - 2.0 * m[-1] ** 2 - 2.0 * m[-2] ** 2) / (1.0 - 2.0 * a[-1] ** 2 - 2.0 * a[-2] ** 2)
        k_start = 2
    else:
        phi = (m_ss - 2.0 * m[-1] ** 2) / (1.0 - 2.0 * a[-1] ** 2)
        k_start = 1
    if phi <= 0.0:
        phi = m_ss
    eps = math.sqrt(phi)
    for i in range(k_start, n - k_start):
        a[i] = m[i] / eps

    mean_x = sum(xs) / n
    ss = sum((x - mean_x) ** 2 for x in xs)
    b = sum(a[i] * xs[i] for i in range(n))
    w = min(1.0, max(0.0, (b * b) / ss))

    # P-value approximation (Royston 1995)
    if n == 3:
        pw = (6.0 / math.pi) * (math.asin(math.sqrt(w)) - math.asin(math.sqrt(0.75)))
        p = max(0.0, min(1.0, pw))
    elif n <= 11:
        y = -math.log(max(1e-12, 1.0 - w))
        gamma = 0.459 * n - 2.273
        if y >= gamma:
            p = 0.0
        else:
            y2 = -math.log(max(1e-12, gamma - y))
            mu = -0.0006714 * n ** 3 + 0.025054 * n ** 2 - 0.39978 * n + 0.5440
            sig = math.exp(-0.0020322 * n ** 3 + 0.062767 * n ** 2 - 0.77857 * n + 1.3822)
            p = 1.0 - norm_cdf((y2 - mu) / sig)
    else:
        y = math.log(max(1e-12, 1.0 - w))
        ln_n = math.log(n)
        mu = 0.0038915 * ln_n ** 3 - 0.083751 * ln_n ** 2 - 0.31082 * ln_n - 1.5861
        sig = math.exp(0.0030302 * ln_n ** 2 - 0.082676 * ln_n - 0.4803)
        p = 1.0 - norm_cdf((y - mu) / sig)

    p = max(0.0, min(1.0, p))
    return {"W": round(w, 4), "p": round(p, 4), "normal": bool(p > 0.05)}


def mean_sd(vals):
    n = len(vals)
    if n == 0:
        return (float("nan"), float("nan"))
    m = sum(vals) / n
    sd = math.sqrt(sum((v - m) ** 2 for v in vals) / (n - 1)) if n > 1 else 0.0
    return (m, sd)


def median_iqr(vals):
    if not vals:
        return (float("nan"), float("nan"))
    s = sorted(vals)
    def pct(q):
        pos = (len(s) - 1) * q
        lo = int(math.floor(pos))
        hi = min(len(s) - 1, lo + 1)
        return s[lo] + (s[hi] - s[lo]) * (pos - lo)
    return (pct(0.5), pct(0.75) - pct(0.25))


def cronbach_alpha(item_matrix):
    """Eq. 6-2: K/(K-1) * (1 - sum(var_k) / var_total). Rows=sessions, Cols=K items."""
    n = len(item_matrix)
    if n < 2:
        return float("nan")
    k = len(item_matrix[0])
    if k < 2:
        return float("nan")
    var_sum = 0.0
    for j in range(k):
        col = [row[j] for row in item_matrix]
        _, sd = mean_sd(col)
        var_sum += sd * sd
    totals = [sum(row) for row in item_matrix]
    _, sd_tot = mean_sd(totals)
    var_tot = sd_tot * sd_tot
    if var_tot <= 1e-12:
        return float("nan")
    return (k / (k - 1.0)) * (1.0 - var_sum / var_tot)


def _rank_average_ties(values):
    indexed = sorted(enumerate(values), key=lambda kv: kv[1])
    ranks = [0.0] * len(values)
    tie_counts = []
    i = 0
    while i < len(indexed):
        j = i
        while j + 1 < len(indexed) and indexed[j + 1][1] == indexed[i][1]:
            j += 1
        avg_r = 0.5 * (i + j) + 1.0
        for k in range(i, j + 1):
            ranks[indexed[k][0]] = avg_r
        t = j - i + 1
        if t > 1:
            tie_counts.append(t)
        i = j + 1
    return ranks, tie_counts


def bootstrap_ci_mean(vals, n_boot=2000, seed=2027):
    if len(vals) < 2:
        return (float("nan"), float("nan"))
    rng = random.Random(seed)
    n = len(vals)
    means = []
    for _ in range(n_boot):
        s = [vals[rng.randrange(n)] for _ in range(n)]
        means.append(sum(s) / n)
    means.sort()
    return (means[int(0.025 * n_boot)], means[int(0.975 * n_boot)])


def bootstrap_ci_median(vals, n_boot=2000, seed=2027):
    if len(vals) < 2:
        return (float("nan"), float("nan"))
    rng = random.Random(seed)
    n = len(vals)
    meds = []
    for _ in range(n_boot):
        s = sorted(vals[rng.randrange(n)] for _ in range(n))
        m = s[n // 2] if n % 2 == 1 else 0.5 * (s[n // 2 - 1] + s[n // 2])
        meds.append(m)
    meds.sort()
    return (meds[int(0.025 * n_boot)], meds[int(0.975 * n_boot)])


def paired_tests(diffs):
    """Thesis Section 6.4 Design B full paired suite on D_i = delta_Exp - delta_Ctrl."""
    n = len(diffs)
    if n < 2:
        return {"error": "insufficient pairs (n < 2)", "n": n}
    m, sd = mean_sd(diffs)
    med, iqr = median_iqr(diffs)
    sw = shapiro_wilk(diffs)

    # Parametric: paired t-test + Cohen's dz + 95% CI
    se = sd / math.sqrt(n)
    if se <= 1e-12:
        t_val = 0.0 if abs(m) <= 1e-12 else math.copysign(1e6, m)
        p_t = 1.0 if abs(m) <= 1e-12 else 0.0
        dz = 0.0
        ci_t = (m, m)
    else:
        t_val = m / se
        df = n - 1
        p_t = 2.0 * (1.0 - t_cdf(abs(t_val), df))
        dz = m / sd
        tcrit = t_ppf(0.975, df)
        ci_t = (m - tcrit * se, m + tcrit * se)

    # Non-parametric: Wilcoxon signed-rank (continuity & tie corrected) + r = |Z|/sqrt(N)
    nz = [d for d in diffs if abs(d) > 1e-12]
    m_nz = len(nz)
    if m_nz == 0:
        w_stat, z_w, p_w, r_w = 0.0, 0.0, 1.0, 0.0
    else:
        abs_nz = [abs(d) for d in nz]
        ranks, tie_counts = _rank_average_ties(abs_nz)
        w_pos = sum(ranks[i] for i in range(m_nz) if nz[i] > 0)
        w_neg = sum(ranks[i] for i in range(m_nz) if nz[i] < 0)
        w_stat = min(w_pos, w_neg)
        mu_w = m_nz * (m_nz + 1.0) / 4.0
        tie_corr = sum(t * (t * t - 1.0) for t in tie_counts) / 48.0
        var_w = m_nz * (m_nz + 1.0) * (2.0 * m_nz + 1.0) / 24.0 - tie_corr
        if var_w <= 1e-12:
            z_w, p_w, r_w = 0.0, 1.0, 0.0
        else:
            diff_w = w_pos - mu_w
            cc = 0.5 if abs(diff_w) > 0.5 else 0.0
            z_w = (abs(diff_w) - cc) / math.sqrt(var_w)
            z_signed = math.copysign(z_w, diff_w)
            p_w = 2.0 * (1.0 - norm_cdf(abs(z_signed)))
            r_w = abs(z_signed) / math.sqrt(n)
            z_w = z_signed
    ci_med = bootstrap_ci_median(diffs)

    use_param = bool(sw.get("normal") is True)
    return {
        "n": n,
        "mean": round(m, 3),
        "sd": round(sd, 3),
        "median": round(med, 3),
        "iqr": round(iqr, 3),
        "shapiro_wilk": sw,
        "recommended": "paired_t" if use_param else "wilcoxon",
        "paired_t": {
            "t": round(t_val, 3),
            "df": n - 1,
            "p": round(p_t, 4),
            "cohens_dz": round(dz, 3),
            "ci95": [round(ci_t[0], 3), round(ci_t[1], 3)],
        },
        "wilcoxon": {
            "W": round(w_stat, 2),
            "Z": round(z_w, 3),
            "p": round(p_w, 4),
            "r": round(r_w, 3),
            "ci95_median": [round(ci_med[0], 3), round(ci_med[1], 3)],
        },
    }


def independent_tests(exp_vals, ctrl_vals):
    """Design A compatibility: Welch t + Hedges' g & Mann-Whitney U + r + 95% CI."""
    n1, n2 = len(exp_vals), len(ctrl_vals)
    if n1 < 2 or n2 < 2:
        return {"error": "insufficient group size (need >=2 each)", "n_exp": n1, "n_ctrl": n2}
    m1, sd1 = mean_sd(exp_vals)
    m2, sd2 = mean_sd(ctrl_vals)
    sw1 = shapiro_wilk(exp_vals)
    sw2 = shapiro_wilk(ctrl_vals)

    # Welch t-test
    v1, v2 = sd1 * sd1 / n1, sd2 * sd2 / n2
    se = math.sqrt(v1 + v2)
    diff_m = m1 - m2
    if se <= 1e-12:
        t_val, df_w, p_t, ci_t = 0.0, float(n1 + n2 - 2), 1.0, (diff_m, diff_m)
    else:
        t_val = diff_m / se
        denom = (v1 * v1) / (n1 - 1) + (v2 * v2) / (n2 - 1)
        df_w = ((v1 + v2) ** 2) / denom if denom > 1e-12 else float(n1 + n2 - 2)
        p_t = 2.0 * (1.0 - t_cdf(abs(t_val), df_w))
        tcrit = t_ppf(0.975, df_w)
        ci_t = (diff_m - tcrit * se, diff_m + tcrit * se)

    # Hedges' g
    sp = math.sqrt(((n1 - 1) * sd1 * sd1 + (n2 - 1) * sd2 * sd2) / max(1, n1 + n2 - 2))
    cohen_d = diff_m / sp if sp > 1e-12 else 0.0
    j_corr = 1.0 - 3.0 / max(1.0, 4.0 * (n1 + n2 - 2) - 1.0)
    hedges_g = cohen_d * j_corr

    # Mann-Whitney U
    combined = exp_vals + ctrl_vals
    ranks, tie_counts = _rank_average_ties(combined)
    r1 = sum(ranks[:n1])
    u1 = r1 - n1 * (n1 + 1.0) / 2.0
    u2 = n1 * n2 - u1
    u_stat = min(u1, u2)
    mu_u = n1 * n2 / 2.0
    ntot = n1 + n2
    tie_term = sum(t ** 3 - t for t in tie_counts) / (ntot * (ntot - 1.0)) if ntot > 1 else 0.0
    var_u = (n1 * n2 / 12.0) * ((ntot + 1.0) - tie_term)
    if var_u <= 1e-12:
        z_u, p_u, r_u = 0.0, 1.0, 0.0
    else:
        z_raw = (u1 - mu_u) / math.sqrt(var_u)
        p_u = 2.0 * (1.0 - norm_cdf(abs(z_raw)))
        r_u = abs(z_raw) / math.sqrt(ntot)
        z_u = z_raw

    use_param = bool(sw1.get("normal") is True and sw2.get("normal") is True)
    return {
        "n_exp": n1,
        "n_ctrl": n2,
        "mean_exp": round(m1, 3),
        "sd_exp": round(sd1, 3),
        "mean_ctrl": round(m2, 3),
        "sd_ctrl": round(sd2, 3),
        "diff_mean": round(diff_m, 3),
        "shapiro_exp": sw1,
        "shapiro_ctrl": sw2,
        "recommended": "welch_t" if use_param else "mann_whitney_u",
        "welch_t": {
            "t": round(t_val, 3),
            "df": round(df_w, 2),
            "p": round(p_t, 4),
            "hedges_g": round(hedges_g, 3),
            "ci95": [round(ci_t[0], 3), round(ci_t[1], 3)],
        },
        "mann_whitney": {
            "U": round(u_stat, 2),
            "Z": round(z_u, 3),
            "p": round(p_u, 4),
            "r": round(r_u, 3),
        },
    }


# =========================================================================
# 2. CSV Loading & Audit
# =========================================================================

def read_csv_dicts(path, expected_cols):
    if not os.path.exists(path):
        raise FileNotFoundError("Missing CSV file: " + path)
    with open(path, "r", encoding="utf-8-sig", newline="") as f:
        reader = csv.DictReader(f)
        fields = reader.fieldnames or []
        if len(fields) != expected_cols:
            raise ValueError(f"{os.path.basename(path)} column count mismatch: expected {expected_cols}, got {len(fields)} ({fields})")
        rows = list(reader)
    return rows


def parse_iso_utc(s):
    if not s:
        return None
    s = s.strip().replace("Z", "+00:00")
    try:
        return dt.datetime.fromisoformat(s)
    except Exception:
        for fmt in ("%Y-%m-%dT%H:%M:%S", "%Y-%m-%d %H:%M:%S"):
            try:
                return dt.datetime.strptime(s[:19], fmt)
            except Exception:
                continue
    return None


def is_flagged_careless(row):
    af = (row.get("anomaly_flags") or "").strip().lower()
    if not af or af == "none":
        return False
    return ("straight_line" in af) or ("fast_survey" in af)


# =========================================================================
# 3. Core Analysis Pipeline
# =========================================================================

def analyze_directory(data_dir, design="auto", include_flagged=False, is_synthetic=False):
    sessions_raw = read_csv_dicts(os.path.join(data_dir, "sessions.csv"), EXPECTED_SESSIONS_COLS)
    items_raw = read_csv_dicts(os.path.join(data_dir, "panas_items.csv"), EXPECTED_ITEMS_COLS)
    events_raw = read_csv_dicts(os.path.join(data_dir, "events.csv"), EXPECTED_EVENTS_COLS)

    # QC screening
    kept = []
    excluded = []
    mismatch_count = 0
    flag_counter = Counter()
    for r in sessions_raw:
        if (r.get("emotion_panas_match") or "").strip().lower() == "mismatch":
            mismatch_count += 1
        af = (r.get("anomaly_flags") or "").strip()
        if af and af.lower() != "none":
            for tok in af.replace(";", ",").split(","):
                t = tok.strip()
                if t:
                    flag_counter[t] += 1
        if is_flagged_careless(r) and not include_flagged:
            excluded.append({"session_id": r["session_id"], "participant_id": r["participant_id"], "reason": af})
        else:
            kept.append(r)

    kept_sids = {r["session_id"] for r in kept}

    # Cronbach's alpha on kept sessions (Eq. 6-2)
    by_sid_stage_dim = defaultdict(dict)
    for ir in items_raw:
        if ir["session_id"] not in kept_sids:
            continue
        key = (ir["session_id"], ir["stage"].strip().lower(), ir["dimension"].strip().upper())
        by_sid_stage_dim[key][int(ir["item_index"])] = int(ir["score"])

    alpha_out = {}
    for stage in ("pre", "post"):
        for dim in ("PA", "NA"):
            mat = []
            for sid in kept_sids:
                dmap = by_sid_stage_dim.get((sid, stage, dim))
                if dmap and len(dmap) == 10:
                    mat.append([dmap[k] for k in sorted(dmap.keys())])
            a_val = cronbach_alpha(mat)
            alpha_out[f"{stage}_{dim}"] = None if math.isnan(a_val) else round(a_val, 3)

    # Per-path descriptives
    path_stats = {}
    for pid in PATH_ORDER:
        grp = [r for r in kept if r["regulation_path"] == pid]
        if not grp:
            continue
        pre_pa = [float(r["pre_pa"]) for r in grp]
        post_pa = [float(r["post_pa"]) for r in grp]
        d_pa = [float(r["delta_pa"]) for r in grp]
        pre_na = [float(r["pre_na"]) for r in grp]
        post_na = [float(r["post_na"]) for r in grp]
        d_na = [float(r["delta_na"]) for r in grp]
        durs = [float(r["duration_sec"]) for r in grp]
        path_stats[pid] = {
            "label": PATH_ZH.get(pid, pid),
            "n": len(grp),
            "pre_pa": [round(x, 2) for x in mean_sd(pre_pa)],
            "post_pa": [round(x, 2) for x in mean_sd(post_pa)],
            "delta_pa": [round(x, 2) for x in mean_sd(d_pa)],
            "delta_pa_med_iqr": [round(x, 2) for x in median_iqr(d_pa)],
            "pre_na": [round(x, 2) for x in mean_sd(pre_na)],
            "post_na": [round(x, 2) for x in mean_sd(post_na)],
            "delta_na": [round(x, 2) for x in mean_sd(d_na)],
            "delta_na_med_iqr": [round(x, 2) for x in median_iqr(d_na)],
            "duration_mean": round(sum(durs) / len(durs), 1),
        }

    # Pair detection for Design B (within-subject AB/BA)
    by_pid = defaultdict(list)
    for r in kept:
        by_pid[r["participant_id"]].append(r)

    pairs = []
    ab_count, ba_count, short_washout = 0, 0, []
    for pid, rows in sorted(by_pid.items()):
        exps = [r for r in rows if r["group"].strip().lower() == "experimental"]
        ctrls = [r for r in rows if r["group"].strip().lower() == "control"]
        if exps and ctrls:
            e = sorted(exps, key=lambda r: r["start_utc"])[0]
            c = sorted(ctrls, key=lambda r: r["start_utc"])[0]
            te, tc = parse_iso_utc(e["start_utc"]), parse_iso_utc(c["start_utc"])
            seq = "AB" if (te and tc and te <= tc) else "BA"
            if seq == "AB":
                ab_count += 1
            else:
                ba_count += 1
            wash_h = abs((te - tc).total_seconds()) / 3600.0 if (te and tc) else None
            if wash_h is not None and wash_h < 24.0:
                short_washout.append({"participant_id": pid, "hours": round(wash_h, 1)})
            pairs.append({
                "participant_id": pid,
                "sequence": seq,
                "washout_hours": round(wash_h, 1) if wash_h is not None else None,
                "exp_path": e["regulation_path"],
                "exp_d_pa": float(e["delta_pa"]),
                "ctrl_d_pa": float(c["delta_pa"]),
                "net_d_pa": float(e["delta_pa"]) - float(c["delta_pa"]),
                "exp_d_na": float(e["delta_na"]),
                "ctrl_d_na": float(c["delta_na"]),
                "net_d_na": float(e["delta_na"]) - float(c["delta_na"]),
            })

    chosen_design = design
    if design == "auto":
        chosen_design = "within" if len(pairs) >= 3 else "between"

    results = {
        "is_synthetic": is_synthetic,
        "watermark": SYNTHETIC_WATERMARK if is_synthetic else "",
        "generated_utc": dt.datetime.utcnow().strftime("%Y-%m-%dT%H:%M:%SZ"),
        "schema_ok": True,
        "design_used": chosen_design,
        "qc": {
            "total_sessions": len(sessions_raw),
            "kept_sessions": len(kept),
            "excluded_count": len(excluded),
            "excluded": excluded,
            "mismatch_count": mismatch_count,
            "anomaly_flag_counts": dict(flag_counter),
        },
        "cronbach_alpha": alpha_out,
        "path_stats": path_stats,
        "events_summary": dict(Counter(ev["event_type"] for ev in events_raw if ev["session_id"] in kept_sids)),
        "design_b_within": {
            "n_pairs": len(pairs),
            "ab_count": ab_count,
            "ba_count": ba_count,
            "short_washout_lt_24h": short_washout,
            "net_delta_pa": paired_tests([p["net_d_pa"] for p in pairs]) if len(pairs) >= 2 else None,
            "net_delta_na": paired_tests([p["net_d_na"] for p in pairs]) if len(pairs) >= 2 else None,
            "pairs": pairs,
        },
        "design_a_between": {
            "delta_pa": independent_tests(
                [float(r["delta_pa"]) for r in kept if r["group"].strip().lower() == "experimental"],
                [float(r["delta_pa"]) for r in kept if r["group"].strip().lower() == "control"],
            ),
            "delta_na": independent_tests(
                [float(r["delta_na"]) for r in kept if r["group"].strip().lower() == "experimental"],
                [float(r["delta_na"]) for r in kept if r["group"].strip().lower() == "control"],
            ),
        },
    }
    return results, kept


# =========================================================================
# 4. Markdown Report & Table 6-3 Generation
# =========================================================================

def _fmt_msd(pair):
    return f"{pair[0]:.2f} ± {pair[1]:.2f}" if pair and not math.isnan(pair[0]) else "—"


def _fmt_test_inline(res, is_within=True):
    if not res or "error" in res:
        return "样本不足"
    if is_within:
        sw = res["shapiro_wilk"]
        if res["recommended"] == "paired_t":
            pt = res["paired_t"]
            return f"t({pt['df']})={pt['t']:.3f}, p={pt['p']:.4f}, dz={pt['cohens_dz']:.3f}, 95%CI[{pt['ci95'][0]:.2f},{pt['ci95'][1]:.2f}] (SW p={sw['p']:.3f})"
        wx = res["wilcoxon"]
        return f"W={wx['W']:.1f}, Z={wx['Z']:.3f}, p={wx['p']:.4f}, r={wx['r']:.3f}, 95%CI[{wx['ci95_median'][0]:.2f},{wx['ci95_median'][1]:.2f}] (SW p={sw['p']:.3f})"
    if res["recommended"] == "welch_t":
        wt = res["welch_t"]
        return f"t({wt['df']:.1f})={wt['t']:.3f}, p={wt['p']:.4f}, g={wt['hedges_g']:.3f}, 95%CI[{wt['ci95'][0]:.2f},{wt['ci95'][1]:.2f}]"
    mw = res["mann_whitney"]
    return f"U={mw['U']:.1f}, Z={mw['Z']:.3f}, p={mw['p']:.4f}, r={mw['r']:.3f}"


def write_markdown_report(res, out_path):
    lines = []
    if res["is_synthetic"]:
        lines.append(f"> **{SYNTHETIC_WATERMARK}**")
        lines.append("> 本报告仅用于验证 `tools/analyze_study_csv.py` 统计链与出图管线工程正确性，严禁填入论文正文或当作真人实验结果。\n")

    lines.append("# EmoRegUnity 情绪交互调控实验统计分析报告")
    lines.append(f"- 生成时间 (UTC)：`{res['generated_utc']}`")
    lines.append(f"- 主分析设计：`{'设计 B（个体内 AB/BA 交叉平衡对照）' if res['design_used'] == 'within' else '设计 A（组间独立对照）'}`")
    lines.append(f"- CSV 结构校验：`sessions.csv` 27 列 / `panas_items.csv` 7 列 / `events.csv` 7 列 — **全部通过**\n")

    qc = res["qc"]
    lines.append("## 一、数据质控与信度检验（式 6-2）")
    lines.append(f"- 原始会话：`{qc['total_sessions']}` 条｜有效保留：`{qc['kept_sessions']}` 条｜质控剔除：`{qc['excluded_count']}` 条｜情绪-前测不一致标记：`{qc['mismatch_count']}` 条")
    if qc["excluded"]:
        lines.append("- 剔除明细：" + "；".join(f"`{e['participant_id']}` ({e['reason']})" for e in qc["excluded"]))
    ca = res["cronbach_alpha"]
    lines.append(f"- **Cronbach's α**：前测 PA = `{ca['pre_PA']}`，前测 NA = `{ca['pre_NA']}`，后测 PA = `{ca['post_PA']}`，后测 NA = `{ca['post_NA']}`\n")

    if res["design_used"] == "within":
        db = res["design_b_within"]
        lines.append("## 二、设计 B 交叉平衡与洗脱期核查")
        lines.append(f"- 有效配对数：**N = {db['n_pairs']} 对**（AB 序列 `{db['ab_count']}` 对，BA 序列 `{db['ba_count']}` 对）")
        lines.append(f"- 洗脱期 `< 24 h` 警示：`{len(db['short_washout_lt_24h'])}` 对" +
                     ("" if not db["short_washout_lt_24h"] else " -> " + str(db["short_washout_lt_24h"])))
        lines.append(f"- **净差值 D(ΔPA = Exp - Ctrl)**：{_fmt_test_inline(db['net_delta_pa'], True)}")
        lines.append(f"- **净差值 D(ΔNA = Exp - Ctrl)**：{_fmt_test_inline(db['net_delta_na'], True)}\n")

    da = res["design_a_between"]
    lines.append("## 三、兼容视图：设计 A（组间独立对照）")
    lines.append(f"- **ΔPA (Exp vs Ctrl)**：{_fmt_test_inline(da['delta_pa'], False)}")
    lines.append(f"- **ΔNA (Exp vs Ctrl)**：{_fmt_test_inline(da['delta_na'], False)}\n")

    lines.append("## 四、可直接复制的表 6-3 Markdown")
    lines.append("| 实验条件 / 调节路径 | 有效样本 n | 前测 PA (M±SD) | 后测 PA (M±SD) | ΔPA (M±SD) | 前测 NA (M±SD) | 后测 NA (M±SD) | ΔNA (M±SD) | 平均时长(s) |")
    lines.append("|---|---:|---|---|---|---|---|---|---:|")
    for pid in PATH_ORDER:
        ps = res["path_stats"].get(pid)
        if not ps:
            continue
        lines.append(f"| {ps['label']} | {ps['n']} | {_fmt_msd(ps['pre_pa'])} | {_fmt_msd(ps['post_pa'])} | {_fmt_msd(ps['delta_pa'])} | {_fmt_msd(ps['pre_na'])} | {_fmt_msd(ps['post_na'])} | {_fmt_msd(ps['delta_na'])} | {ps['duration_mean']:.1f} |")

    if res["design_used"] == "within":
        db = res["design_b_within"]
        lines.append(f"| 实验组 vs 对照组配对净差值 | {db['n_pairs']} | — | — | {_fmt_test_inline(db['net_delta_pa'], True)} | — | — | {_fmt_test_inline(db['net_delta_na'], True)} | — |")

    lines.append("\n## 五、审慎解释说明")
    lines.append("- 本分析结果仅反映小样本可行性预实验下的情绪自评变化趋势与工程遥测完整性，不构成临床诊断或治疗疗效推断。")

    with open(out_path, "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")


# =========================================================================
# 5. Publication-Grade 300-DPI Chinese Charts (Pillow 2x Supersampling)
# =========================================================================

def render_charts(res, out_dir):
    try:
        from PIL import Image, ImageDraw, ImageFont
    except ImportError:
        print("[WARN] Pillow not installed in this Python interpreter; skipping PNG chart rendering.")
        return []

    font_reg = r"C:\Windows\Fonts\msyh.ttc"
    font_bold = r"C:\Windows\Fonts\msyhbd.ttc"
    if not os.path.exists(font_reg):
        font_reg = r"C:\Windows\Fonts\simhei.ttf"
        font_bold = font_reg

    S = 2
    def fnt(sz, bold=False):
        return ImageFont.truetype(font_bold if bold and os.path.exists(font_bold) else font_reg, int(sz * S))

    def new_canvas(w, h, title, subtitle):
        img = Image.new("RGB", (w * S, h * S), "#FFFFFF")
        draw = ImageDraw.Draw(img)
        draw.rectangle([0, 0, w * S, 84 * S], fill="#1B365D")
        draw.text((34 * S, 16 * S), title, fill="#FFFFFF", font=fnt(22, True))
        draw.text((34 * S, 50 * S), subtitle, fill="#DCE6F2", font=fnt(13, False))
        if res["is_synthetic"]:
            draw.rectangle([0, 84 * S, w * S, 114 * S], fill="#B45309")
            draw.text((34 * S, 90 * S), SYNTHETIC_WATERMARK, fill="#FFFFFF", font=fnt(13, True))
        return img, draw

    def stamp_watermark(img):
        if not res["is_synthetic"]:
            return img
        ov = Image.new("RGBA", img.size, (0, 0, 0, 0))
        d = ImageDraw.Draw(ov)
        wm = fnt(28, True)
        w, h = img.size
        for y in range(int(h * 0.28), h, int(220 * S)):
            for x in range(int(w * 0.08), w, int(520 * S)):
                d.text((x, y), "合成自测数据 · 非真人结果", fill=(180, 83, 9, 44), font=wm)
        return Image.alpha_composite(img.convert("RGBA"), ov).convert("RGB")

    created = []
    y_top = (150 if res["is_synthetic"] else 120) * S

    # --- Chart 1: Pre/Post PA & NA grouped bars ---
    W, H = 1280, 720
    img, draw = new_canvas(W, H, "图 6-1  各实验条件与对照组 PANAS 前后测均值对比", "积极情感 (PA) 与消极情感 (NA) 均值 ± 标准差（10–50 分）")
    present = [pid for pid in PATH_ORDER if pid in res["path_stats"]]
    if present:
        plot_l, plot_r, plot_t, plot_b = 90 * S, (W - 40) * S, y_top + 24 * S, (H - 110) * S
        for yv in (10, 20, 30, 40, 50):
            yy = plot_b - (yv - 10) / 40.0 * (plot_b - plot_t)
            draw.line([plot_l, yy, plot_r, yy], fill="#E2E8F0", width=S)
            draw.text((48 * S, yy - 9 * S), str(yv), fill="#475569", font=fnt(12))
        draw.line([plot_l, plot_b, plot_r, plot_b], fill="#334155", width=2 * S)
        draw.line([plot_l, plot_t, plot_l, plot_b], fill="#334155", width=2 * S)

        cols = [("#60A5FA", "前测 PA"), ("#1D4ED8", "后测 PA"), ("#FCA5A5", "前测 NA"), ("#B91C1C", "后测 NA")]
        lx = plot_l + 20 * S
        for c, label in cols:
            draw.rectangle([lx, y_top - 10 * S, lx + 18 * S, y_top + 6 * S], fill=c)
            draw.text((lx + 24 * S, y_top - 12 * S), label, fill="#334155", font=fnt(12))
            lx += 110 * S

        gw = (plot_r - plot_l) / len(present)
        bw = gw * 0.16
        for gi, pid in enumerate(present):
            ps = res["path_stats"][pid]
            cx = plot_l + (gi + 0.5) * gw
            series = [ps["pre_pa"], ps["post_pa"], ps["pre_na"], ps["post_na"]]
            for si, (m, sd) in enumerate(series):
                bx = cx + (si - 1.5) * (bw + 4 * S)
                by = plot_b - (max(10, min(50, m)) - 10) / 40.0 * (plot_b - plot_t)
                draw.rectangle([bx - bw / 2, by, bx + bw / 2, plot_b], fill=cols[si][0])
                # error bar
                y_hi = plot_b - (max(10, min(50, m + sd)) - 10) / 40.0 * (plot_b - plot_t)
                y_lo = plot_b - (max(10, min(50, m - sd)) - 10) / 40.0 * (plot_b - plot_t)
                draw.line([bx, y_hi, bx, y_lo], fill="#0F172A", width=max(1, S))
                draw.text((bx - 14 * S, max(plot_t, y_hi - 18 * S)), f"{m:.1f}", fill="#1E293B", font=fnt(10, True))
            lbl = PATH_ZH[pid].split("（")[0] + f"\n(n={ps['n']})"
            draw.multiline_text((cx - 38 * S, plot_b + 12 * S), lbl, fill="#1E293B", font=fnt(12), align="center")

    p1 = os.path.join(out_dir, "fig_6_1_pre_post_pa_na.png")
    stamp_watermark(img).save(p1, dpi=(300, 300))
    created.append(p1)

    # --- Chart 2: Exp vs Control ΔPA / ΔNA & Design B paired net difference ---
    img2, draw2 = new_canvas(W, H, "图 6-2  实验组与对照组情绪净变化 (ΔPA / ΔNA) 对比", "左侧：各路径净变化均值  |  右侧：设计 B 个体内配对净差值 D = ΔExp - ΔCtrl")
    left_l, left_r, pt, pb = 80 * S, 640 * S, y_top + 48 * S, (H - 100) * S
    mid_y = 0.5 * (pt + pb)
    # Legend for Chart 2 left panel
    draw2.rectangle([left_l, y_top + 6 * S, left_l + 18 * S, y_top + 22 * S], fill="#136F78")
    draw2.text((left_l + 24 * S, y_top + 4 * S), "ΔPA（积极情感变化）", fill="#334155", font=fnt(12))
    draw2.rectangle([left_l + 190 * S, y_top + 6 * S, left_l + 208 * S, y_top + 22 * S], fill="#B45309")
    draw2.text((left_l + 214 * S, y_top + 4 * S), "ΔNA（消极情感变化）", fill="#334155", font=fnt(12))
    draw2.line([left_l, mid_y, left_r, mid_y], fill="#334155", width=2 * S)
    for dv in (-12, -6, 0, 6, 12):
        yy = mid_y - dv / 14.0 * (0.44 * (pb - pt))
        draw2.line([left_l, yy, left_r, yy], fill="#E2E8F0", width=S)
        draw2.text((38 * S, yy - 8 * S), f"{dv:+d}", fill="#475569", font=fnt(11))
    if present:
        gw = (left_r - left_l) / len(present)
        bw = gw * 0.28
        for gi, pid in enumerate(present):
            ps = res["path_stats"][pid]
            cx = left_l + (gi + 0.5) * gw
            for si, (m, _sd, col) in enumerate(((ps["delta_pa"][0], ps["delta_pa"][1], "#136F78"), (ps["delta_na"][0], ps["delta_na"][1], "#B45309"))):
                bx = cx + (si - 0.5) * (bw + 6 * S)
                by = mid_y - max(-14, min(14, m)) / 14.0 * (0.44 * (pb - pt))
                draw2.rectangle([bx - bw / 2, min(mid_y, by), bx + bw / 2, max(mid_y, by)], fill=col)
                draw2.text((bx - 16 * S, by - 18 * S if m >= 0 else by + 4 * S), f"{m:+.1f}", fill="#0F172A", font=fnt(10, True))
            draw2.text((cx - 32 * S, pb + 10 * S), PATH_ZH[pid].split("（")[0], fill="#1E293B", font=fnt(11))

    # Right panel: Design B paired dots
    rl, rr = 720 * S, (W - 50) * S
    draw2.line([rl, mid_y, rr, mid_y], fill="#334155", width=2 * S)
    draw2.line([rl, pt, rl, pb], fill="#334155", width=S)
    draw2.text((rl, y_top + 4 * S), "设计 B 配对净差值分布（点=单个被试）", fill="#1B365D", font=fnt(13, True))
    pairs = res["design_b_within"]["pairs"]
    for idx, (lbl, key, col) in enumerate((("D(ΔPA)", "net_d_pa", "#136F78"), ("D(ΔNA)", "net_d_na", "#B45309"))):
        cx = rl + (idx + 0.5) * (rr - rl) * 0.5
        vals = [p[key] for p in pairs]
        if vals:
            m, sd = mean_sd(vals)
            for k, v in enumerate(vals):
                jx = ((k % 5) - 2) * 14 * S
                yy = mid_y - max(-14, min(14, v)) / 14.0 * (0.44 * (pb - pt))
                draw2.ellipse([cx + jx - 6 * S, yy - 6 * S, cx + jx + 6 * S, yy + 6 * S], fill=col, outline="#FFFFFF", width=S)
            ym = mid_y - max(-14, min(14, m)) / 14.0 * (0.44 * (pb - pt))
            draw2.line([cx - 48 * S, ym, cx + 48 * S, ym], fill="#0F172A", width=3 * S)
            draw2.text((cx + 54 * S, ym - 9 * S), f"M={m:+.2f}", fill="#0F172A", font=fnt(11, True))
        draw2.text((cx - 28 * S, pb + 10 * S), lbl, fill="#1E293B", font=fnt(12, True))

    p2 = os.path.join(out_dir, "fig_6_2_exp_vs_control_delta.png")
    stamp_watermark(img2).save(p2, dpi=(300, 300))
    created.append(p2)

    # --- Chart 3: Telemetry event counts ---
    img3, draw3 = new_canvas(W, H, "图 6-3  系统行为遥测事件分布统计（events.csv）", "覆盖四幕主线、Q 键寻路、五套具身微游玩与旅途手记交互留痕")
    ev_items = sorted(res["events_summary"].items(), key=lambda kv: -kv[1])[:12]
    if ev_items:
        pl, pr, pt3, pb3 = 220 * S, (W - 70) * S, y_top + 26 * S, (H - 70) * S
        mx = max(v for _, v in ev_items)
        row_h = (pb3 - pt3) / len(ev_items)
        for i, (ek, cnt) in enumerate(ev_items):
            yy = pt3 + i * row_h + row_h * 0.2
            bh = row_h * 0.6
            bw = (cnt / max(1, mx)) * (pr - pl)
            draw3.text((34 * S, yy + bh * 0.15), EVENT_ZH.get(ek, ek), fill="#1E293B", font=fnt(12, True))
            draw3.rectangle([pl, yy, pl + bw, yy + bh], fill="#256D43" if "minigame" in ek else "#136F78")
            draw3.text((pl + bw + 10 * S, yy + bh * 0.15), str(cnt), fill="#0F172A", font=fnt(12, True))

    p3 = os.path.join(out_dir, "fig_6_3_telemetry_engagement.png")
    stamp_watermark(img3).save(p3, dpi=(300, 300))
    created.append(p3)
    return created


# =========================================================================
# 6. Synthetic Self-Test Generator (STRICTLY FOR PIPELINE VERIFICATION)
# =========================================================================

def generate_synthetic_dataset(out_dir):
    """Creates deterministic N=12 AB/BA crossover synthetic CSVs + 1 careless record for QC test."""
    os.makedirs(out_dir, exist_ok=True)
    rng = random.Random(202701)
    paths = ["Happy_Maintain", "Happy_CalmDown", "Sad_ToCalm", "Sad_ToPositive"]

    s_header = (
        "session_id,participant_id,group,run_mode,recognition_mode,input_emotion,recognition_confidence,"
        "regulation_path,scene_id,start_utc,end_utc,duration_sec,interaction_count,task_completed_count,"
        "task_total_count,task_completion_rate,pre_pa,pre_na,post_pa,post_na,delta_pa,delta_na,"
        "pre_survey_sec,post_survey_sec,emotion_panas_match,anomaly_flags,app_version"
    ).split(",")

    s_rows, i_rows, e_rows = [], [], []
    base_day = dt.datetime(2027, 1, 20, 14, 0, 0)

    def make_items(target_total, is_pa):
        avg = target_total / 10.0
        vals = [max(1, min(5, int(round(avg + rng.uniform(-0.9, 0.9))))) for _ in range(10)]
        return vals

    for idx in range(12):
        pid = f"SYN_P{idx + 1:02d}"
        seq = "AB" if idx % 2 == 0 else "BA"
        exp_path = paths[idx % 4]
        order = [("Experimental", exp_path), ("Control", "Control_FreeRoam")] if seq == "AB" else [("Control", "Control_FreeRoam"), ("Experimental", exp_path)]

        for s_ord, (grp, rpath) in enumerate(order):
            sid = f"{pid}_{grp[0]}"
            t0 = base_day + dt.timedelta(days=idx + s_ord * 2, hours=0)
            t1 = t0 + dt.timedelta(seconds=360)
            emo = "Happy" if rpath.startswith("Happy") else "Sad"

            pre_pa_i = make_items(24 + rng.randint(-3, 4), True)
            pre_na_i = make_items(24 + rng.randint(-3, 4), False)
            if grp == "Experimental":
                pa_shift = 5 if rpath in ("Happy_Maintain", "Sad_ToPositive") else 1
                na_shift = -7 if rpath in ("Sad_ToCalm", "Sad_ToPositive") else -3
            else:
                pa_shift = 1
                na_shift = -1
            post_pa_i = [max(1, min(5, v + (1 if rng.random() < max(0, pa_shift) / 10.0 else 0))) for v in pre_pa_i]
            post_na_i = [max(1, min(5, v - (1 if rng.random() < max(0, -na_shift) / 10.0 else 0))) for v in pre_na_i]
            # Guarantee slight signal
            if grp == "Experimental":
                post_pa_i = make_items(sum(pre_pa_i) + pa_shift + rng.randint(-1, 2), True)
                post_na_i = make_items(sum(pre_na_i) + na_shift + rng.randint(-1, 2), False)
            else:
                post_pa_i = make_items(sum(pre_pa_i) + rng.randint(-1, 2), True)
                post_na_i = make_items(sum(pre_na_i) + rng.randint(-2, 1), False)

            ppa, pna = sum(pre_pa_i), sum(pre_na_i)
            qpa, qna = sum(post_pa_i), sum(post_na_i)
            s_rows.append([
                sid, pid, grp, "Formal", "Preset", emo, "1.00", rpath, "05_OpenWorld_SylvaRealm",
                t0.strftime("%Y-%m-%dT%H:%M:%SZ"), t1.strftime("%Y-%m-%dT%H:%M:%SZ"),
                f"{350 + rng.randint(-15, 25):.2f}", "18" if grp == "Experimental" else "3",
                "4" if grp == "Experimental" else "0", "4" if grp == "Experimental" else "0",
                "1.000" if grp == "Experimental" else "0.000",
                str(ppa), str(pna), str(qpa), str(qna), str(qpa - ppa), str(qna - pna),
                "42.50", "38.20", "consistent", "none", "v4.2-syn"
            ])
            for stg, pa_v, na_v in (("pre", pre_pa_i, pre_na_i), ("post", post_pa_i, post_na_i)):
                for k in range(10):
                    i_rows.append([sid, pid, stg, str(k * 2 + 1), f"PA_{k+1}", "PA", str(pa_v[k])])
                    i_rows.append([sid, pid, stg, str(k * 2 + 2), f"NA_{k+1}", "NA", str(na_v[k])])
            if grp == "Experimental":
                for et in ("quest_act_start", "quest_act_complete", "wayfinding_pulse", "fairy_dialogue", "journal_toggle",
                           "minigame_savor_pick", "minigame_lantern_release", "minigame_breath_sync",
                           "minigame_grounding_focus", "minigame_echo_sequence"):
                    e_rows.append([sid, pid, t0.strftime("%Y-%m-%dT%H:%M:%SZ"), "45.00", et, "syn", "ok"])

    # Add 1 careless straight-line + fast_survey row to verify QC exclusion
    s_rows.append([
        "SYN_BAD", "SYN_P99", "Experimental", "Formal", "Preset", "Sad", "1.00", "Sad_ToCalm", "05_OpenWorld_SylvaRealm",
        "2027-01-25T10:00:00Z", "2027-01-25T10:04:00Z", "240.00", "1", "0", "4", "0.000",
        "30", "30", "30", "30", "0", "0", "4.20", "3.80", "mismatch", "straight_line_pre;fast_survey_pre", "v4.2-syn"
    ])

    with open(os.path.join(out_dir, "sessions.csv"), "w", encoding="utf-8-sig", newline="") as f:
        w = csv.writer(f); w.writerow(s_header); w.writerows(s_rows)
    with open(os.path.join(out_dir, "panas_items.csv"), "w", encoding="utf-8-sig", newline="") as f:
        w = csv.writer(f); w.writerow(["session_id", "participant_id", "stage", "item_index", "item_label", "dimension", "score"]); w.writerows(i_rows)
    with open(os.path.join(out_dir, "events.csv"), "w", encoding="utf-8-sig", newline="") as f:
        w = csv.writer(f); w.writerow(["session_id", "participant_id", "event_utc", "elapsed_sec", "event_type", "target_id", "detail"]); w.writerows(e_rows)


def main():
    ap = argparse.ArgumentParser(description="EmoRegUnity CSV Statistical Analyzer (Thesis 6.4 Design B + A)")
    ap.add_argument("--data-dir", default="", help="Directory containing sessions.csv, panas_items.csv, events.csv")
    ap.add_argument("--out-dir", default="", help="Output directory for report, JSON, and 300-DPI PNG charts")
    ap.add_argument("--design", choices=("auto", "within", "between"), default="auto")
    ap.add_argument("--include-flagged", action="store_true", help="Include careless-flagged sessions")
    ap.add_argument("--synthetic-self-test", action="store_true", help="Run watermarked synthetic N=12 AB/BA self-test")
    args = ap.parse_args()

    tmp_dir = None
    try:
        if args.synthetic_self_test:
            tmp_dir = tempfile.mkdtemp(prefix="emoreg_syn_")
            generate_synthetic_dataset(tmp_dir)
            data_dir = tmp_dir
            out_dir = args.out_dir or os.path.join(os.path.dirname(os.path.abspath(__file__)), "_selftest_out")
            is_syn = True
        else:
            if not args.data_dir:
                ap.error("Provide --data-dir <FormalDir> or --synthetic-self-test")
            data_dir = args.data_dir
            out_dir = args.out_dir or os.path.join(data_dir, "analysis_out")
            is_syn = False

        os.makedirs(out_dir, exist_ok=True)
        res, _ = analyze_directory(data_dir, design=args.design, include_flagged=args.include_flagged, is_synthetic=is_syn)

        md_path = os.path.join(out_dir, "analysis_report.md")
        js_path = os.path.join(out_dir, "analysis_summary.json")
        write_markdown_report(res, md_path)
        with open(js_path, "w", encoding="utf-8") as f:
            json.dump(res, f, indent=2, ensure_ascii=False)
        charts = render_charts(res, out_dir)

        print(f"[OK] Design={res['design_used']} | Total={res['qc']['total_sessions']} | Kept={res['qc']['kept_sessions']} | Excluded={res['qc']['excluded_count']}")
        print(f"[OK] Cronbach alpha={res['cronbach_alpha']}")
        if res["design_b_within"]["net_delta_pa"]:
            print(f"[OK] Design B n_pairs={res['design_b_within']['n_pairs']} | D(PA) rec={res['design_b_within']['net_delta_pa']['recommended']} | D(NA) rec={res['design_b_within']['net_delta_na']['recommended']}")
        print(f"[OK] Report: {md_path}")
        print(f"[OK] JSON  : {js_path}")
        print(f"[OK] Charts: {len(charts)} PNG(s)")
    finally:
        if tmp_dir and os.path.isdir(tmp_dir):
            shutil.rmtree(tmp_dir, ignore_errors=True)


if __name__ == "__main__":
    main()
