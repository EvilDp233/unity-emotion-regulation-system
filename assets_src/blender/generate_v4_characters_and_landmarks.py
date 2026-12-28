"""V4 Original Character, Upgraded Fairy v2, 8 ArtCatalog Assets & Central Plaza Generator (Blender 5.3.1).

Exports cleanly to:
  E:/Uni-Emo-Reg_Sys/EmoRegUnity/Assets/_Project/Art/Models/StylizedWorld/

Reuses MB, tube, ellipsoid, blossom, strip_surface from generate_stylized_world.py without modifying the
existing 16 flora/lantern assets. Writes sentinel JSON v4_build_done.json in finally:.

Run:
  blender-launcher.exe --background --factory-startup --python generate_v4_characters_and_landmarks.py
"""
import bpy
import json
import math
import os
import random
import sys
import time
import traceback

import numpy as np
from mathutils import Euler, Matrix, Vector

ROOT = r"E:\Uni-Emo-Reg_Sys"
SRC = os.path.join(ROOT, "assets_src", "blender")
OUT = os.path.join(ROOT, "EmoRegUnity", "Assets", "_Project", "Art", "Models", "StylizedWorld")
TEX = os.path.join(OUT, "Textures")
SENTINEL = os.path.join(SRC, "v4_build_done.json")
BUILD_INFO = os.path.join(SRC, "v4_build_info.json")
BLEND_V4 = os.path.join(SRC, "v4_characters_landmarks.blend")

sys.path.insert(0, SRC)
import generate_stylized_world as gsw

MB = gsw.MB
UP = Vector((0, 0, 1))
WHITE = (1.0, 1.0, 1.0, 1.0)
LOG = []
V4_ASSETS = {}
V4_MATS = {}


def log(*a):
    s = " ".join(str(x) for x in a)
    LOG.append(s)
    print("[V4GEN]", s, flush=True)


def clamp(x, a=0.0, b=1.0):
    return a if x < a else (b if x > b else x)


def lerp(a, b, t):
    return a + (b - a) * t


def make_mat(name, color, image=None, use_alpha=False, emission=None, emission_strength=0.0, roughness=0.72, metallic=0.0):
    if name in V4_MATS:
        return V4_MATS[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (*color, 1.0)
        bsdf.inputs["Roughness"].default_value = roughness
        if "Metallic" in bsdf.inputs:
            bsdf.inputs["Metallic"].default_value = metallic
        if emission is not None and "Emission Color" in bsdf.inputs:
            bsdf.inputs["Emission Color"].default_value = (*emission, 1.0)
            bsdf.inputs["Emission Strength"].default_value = emission_strength
        if image is not None:
            tex = nt.nodes.new("ShaderNodeTexImage")
            tex.image = image
            nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
            if use_alpha:
                nt.links.new(tex.outputs["Alpha"], bsdf.inputs["Alpha"])
    m.diffuse_color = (*color, 1.0)
    V4_MATS[name] = m
    return m


def get_coll(name):
    c = bpy.data.collections.get(name)
    if c is None:
        c = bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(c)
    return c


def new_obj(name, me, coll, parent=None, loc=(0, 0, 0)):
    o = bpy.data.objects.new(name, me)
    coll.objects.link(o)
    o.location = loc
    if parent is not None:
        o.parent = parent
    return o


def box_geom(mb, center, half_extents, mat, color=WHITE, rot=None):
    """Axis-aligned or rotated beveled-look box added to MB with crisp face-averaged smooth normals."""
    cx, cy, cz = center
    hx, hy, hz = half_extents
    R = rot if rot is not None else Matrix.Identity(3)
    cvec = Vector((cx, cy, cz))
    faces = [
        # (corners, normal)
        ([(-hx, -hy, hz), (hx, -hy, hz), (hx, hy, hz), (-hx, hy, hz)], (0, 0, 1)),
        ([(-hx, hy, -hz), (hx, hy, -hz), (hx, -hy, -hz), (-hx, -hy, -hz)], (0, 0, -1)),
        ([(hx, -hy, -hz), (hx, hy, -hz), (hx, hy, hz), (hx, -hy, hz)], (1, 0, 0)),
        ([(-hx, hy, -hz), (-hx, -hy, -hz), (-hx, -hy, hz), (-hx, hy, hz)], (-1, 0, 0)),
        ([(hx, hy, -hz), (-hx, hy, -hz), (-hx, hy, hz), (hx, hy, hz)], (0, 1, 0)),
        ([(-hx, -hy, -hz), (hx, -hy, -hz), (hx, -hy, hz), (-hx, -hy, hz)], (0, -1, 0)),
    ]
    for corners, nrm in faces:
        rn = (R @ Vector(nrm)).normalized()
        idx = []
        for u, v, w in [(0, 0, 0), (1, 0, 0), (1, 1, 0), (0, 1, 0)]:
            pass
        uvs = [(0.0, 0.0), (1.0, 0.0), (1.0, 1.0), (0.0, 1.0)]
        for k, p in enumerate(corners):
            wp = cvec + (R @ Vector(p))
            idx.append(mb.add(wp, rn, color, uvs[k]))
        mb.quad(idx[0], idx[1], idx[2], idx[3], mat)


def prism_ring(mb, z0, z1, r_in0, r_out0, r_in1, r_out1, segs, mat, color=WHITE, a0=0.0, a1=2 * math.pi, closed=True):
    """Creates a carved ring/arc terrace segment between z0 and z1."""
    steps = segs if closed else segs
    for i in range(steps):
        t0 = i / segs
        t1 = (i + 1) / segs
        ang0 = lerp(a0, a1, t0)
        ang1 = lerp(a0, a1, t1)
        c0, s0 = math.cos(ang0), math.sin(ang0)
        c1, s1 = math.cos(ang1), math.sin(ang1)
        p_in_b0 = Vector((c0 * r_in0, s0 * r_in0, z0))
        p_out_b0 = Vector((c0 * r_out0, s0 * r_out0, z0))
        p_in_b1 = Vector((c1 * r_in0, s1 * r_in0, z0))
        p_out_b1 = Vector((c1 * r_out0, s1 * r_out0, z0))
        p_in_t0 = Vector((c0 * r_in1, s0 * r_in1, z1))
        p_out_t0 = Vector((c0 * r_out1, s0 * r_out1, z1))
        p_in_t1 = Vector((c1 * r_in1, s1 * r_in1, z1))
        p_out_t1 = Vector((c1 * r_out1, s1 * r_out1, z1))

        # top
        a = mb.add(p_in_t0, (0, 0, 1), color, (0, t0))
        b = mb.add(p_out_t0, (0, 0, 1), color, (1, t0))
        c = mb.add(p_out_t1, (0, 0, 1), color, (1, t1))
        d = mb.add(p_in_t1, (0, 0, 1), color, (0, t1))
        mb.quad(a, b, c, d, mat)

        # outer wall
        no0 = Vector((c0, s0, 0.12)).normalized()
        no1 = Vector((c1, s1, 0.12)).normalized()
        ao = mb.add(p_out_b0, no0, (color[0] * 0.85, color[1] * 0.85, color[2] * 0.85, 1.0), (0, t0))
        bo = mb.add(p_out_b1, no1, (color[0] * 0.85, color[1] * 0.85, color[2] * 0.85, 1.0), (0, t1))
        co = mb.add(p_out_t1, no1, color, (1, t1))
        do = mb.add(p_out_t0, no0, color, (1, t0))
        mb.quad(ao, bo, co, do, mat)

        # inner wall
        ni0 = Vector((-c0, -s0, 0.08)).normalized()
        ni1 = Vector((-c1, -s1, 0.08)).normalized()
        ai = mb.add(p_in_b1, ni1, (color[0] * 0.88, color[1] * 0.88, color[2] * 0.88, 1.0), (0, t1))
        bi = mb.add(p_in_b0, ni0, (color[0] * 0.88, color[1] * 0.88, color[2] * 0.88, 1.0), (0, t0))
        ci = mb.add(p_in_t0, ni0, color, (1, t0))
        di = mb.add(p_in_t1, ni1, color, (1, t1))
        mb.quad(ai, bi, ci, di, mat)

        # bottom
        ab = mb.add(p_out_b0, (0, 0, -1), color, (1, t0))
        bb = mb.add(p_in_b0, (0, 0, -1), color, (0, t0))
        cb = mb.add(p_in_b1, (0, 0, -1), color, (0, t1))
        db = mb.add(p_out_b1, (0, 0, -1), color, (1, t1))
        mb.quad(ab, bb, cb, db, mat)


def load_fairy_wing_tex():
    p = os.path.join(TEX, "Tex_SM_FairyWing.png")
    if os.path.exists(p):
        img = bpy.data.images.load(p, check_existing=True)
        return img
    return None


def build_v4_materials():
    # Hero 60-30-10 warm forest palette (NO neon magenta!)
    make_mat("M_Hero_Skin", (0.95, 0.83, 0.74), roughness=0.58)
    make_mat("M_Hero_Hair", (0.37, 0.24, 0.16), roughness=0.52)
    make_mat("M_Hero_HairHighlight", (0.48, 0.33, 0.22), roughness=0.48)
    make_mat("M_Hero_Tunic", (0.94, 0.91, 0.84), roughness=0.76)
    make_mat("M_Hero_Cloak", (0.29, 0.48, 0.39), roughness=0.80)
    make_mat("M_Hero_CloakInner", (0.22, 0.37, 0.30), roughness=0.82)
    make_mat("M_Hero_Leather", (0.31, 0.21, 0.14), roughness=0.62)
    make_mat("M_Hero_GoldTrim", (0.85, 0.69, 0.36), roughness=0.32, metallic=0.55)
    make_mat("M_Hero_Eye", (0.14, 0.11, 0.10), roughness=0.18)
    make_mat("M_Hero_Glow", (1.0, 0.98, 0.92), emission=(1.0, 0.96, 0.86), emission_strength=2.2, roughness=0.2)

    # Fairy v2 matching 2D Fairy_Smile portrait
    make_mat("M_FairySkin", (0.97, 0.88, 0.82), roughness=0.55)
    make_mat("M_FairyHair", (0.83, 0.76, 0.92), roughness=0.48)
    make_mat("M_FairyEye", (0.28, 0.34, 0.56), roughness=0.16)
    make_mat("M_FairyDress", (0.74, 0.90, 0.81), roughness=0.65)
    make_mat("M_FairyPetal", (0.97, 0.96, 0.92), roughness=0.58)
    make_mat("M_FairyGlow", (1.0, 0.94, 0.76), emission=(1.0, 0.92, 0.70), emission_strength=2.6, roughness=0.25)
    wing_img = load_fairy_wing_tex()
    make_mat("M_FairyWing", (0.88, 0.96, 1.0), image=wing_img, use_alpha=True,
             emission=(0.80, 0.95, 1.0), emission_strength=0.9, roughness=0.25)

    # Props & landmarks
    make_mat("M_GlowMote_Core", (1.0, 0.93, 0.66), emission=(1.0, 0.88, 0.48), emission_strength=3.2, roughness=0.20)
    make_mat("M_GlowMote_Gold", (0.91, 0.76, 0.42), emission=(0.75, 0.58, 0.22), emission_strength=0.6, roughness=0.32, metallic=0.5)

    make_mat("M_Stone_Warm", (0.64, 0.63, 0.58), roughness=0.88)
    make_mat("M_Stone_Moss", (0.39, 0.55, 0.37), roughness=0.85)
    make_mat("M_Stone_Dark", (0.40, 0.42, 0.43), roughness=0.88)
    make_mat("M_Wood_Cedar", (0.45, 0.30, 0.19), roughness=0.78)
    make_mat("M_Wood_Dark", (0.30, 0.20, 0.14), roughness=0.80)
    make_mat("M_Roof_Teal", (0.24, 0.39, 0.41), roughness=0.72)
    make_mat("M_Roof_Slate", (0.28, 0.35, 0.38), roughness=0.74)
    make_mat("M_Gold_Carved", (0.86, 0.70, 0.36), roughness=0.35, metallic=0.45)
    make_mat("M_Lantern_Emissive", (1.0, 0.87, 0.58), emission=(1.0, 0.82, 0.46), emission_strength=3.0, roughness=0.3)
    make_mat("M_Echo_Crystal", (0.56, 0.90, 0.94), emission=(0.45, 0.88, 0.92), emission_strength=2.8, roughness=0.18)
    make_mat("M_Vine_Leaf", (0.34, 0.59, 0.32), roughness=0.74)
    make_mat("M_Blossom_Warm", (0.98, 0.82, 0.72), roughness=0.60)
    make_mat("M_Blossom_Gold", (0.99, 0.88, 0.52), roughness=0.58)
    make_mat("M_Gorge_Root", (0.34, 0.26, 0.22), roughness=0.85)


# ============================================================== 1. SK_SylvaTraveler (Original Rigged Hero)
def build_sylva_traveler(x_offset=0.0):
    """Original smooth-shaded, warm forest stylized traveler rigged to match HeroAnimatorDriver.cs.

    T-Pose in Blender space: facing -Y (Unity +Z), +X = left, -X = right, +Z = up.
    Feet soles rest strictly at z = 0.0, crown height ~1.68 m.
    """
    name = "SK_SylvaTraveler"
    coll = get_coll(name)

    mat_names = [
        "M_Hero_Skin",          # 0
        "M_Hero_Hair",          # 1
        "M_Hero_Tunic",         # 2
        "M_Hero_Cloak",         # 3
        "M_Hero_Leather",       # 4
        "M_Hero_GoldTrim",      # 5
        "M_Hero_Eye",           # 6
        "M_Hero_Glow",          # 7
        "M_Hero_CloakInner",    # 8
    ]
    M_SKIN, M_HAIR, M_TUNIC, M_CLOAK, M_LEATH, M_GOLD, M_EYE, M_GLOW, M_CIN = range(9)

    mb = MB()
    # We record bone-weight tags per vertex in parallel list!
    # Each entry: dict {bone_name: weight}
    v_weights = []

    def sync_w(start_idx, wdict):
        total = sum(wdict.values())
        norm = {k: v / total for k, v in wdict.items()} if total > 0 else {"hips": 1.0}
        while len(v_weights) < len(mb.v):
            v_weights.append(norm)

    def add_part(fn, w_fn):
        s = len(mb.v)
        fn()
        for idx in range(s, len(mb.v)):
            p = Vector(mb.v[idx])
            wd = w_fn(p)
            total = sum(wd.values())
            norm = {k: v / total for k, v in wd.items()} if total > 0 else {"hips": 1.0}
            v_weights.append(norm)

    def w_const(b):
        return lambda p: {b: 1.0}

    def w_torso(p):
        z = p.z
        if z < 0.94:
            return {"hips": 1.0}
        if z < 1.08:
            t = clamp((z - 0.94) / 0.14)
            return {"hips": 1.0 - t, "spine": t}
        if z < 1.28:
            t = clamp((z - 1.08) / 0.20)
            return {"spine": 1.0 - t, "chest": t}
        return {"chest": 1.0}

    def w_leg(side):
        sfx = "l" if side > 0 else "r"
        return lambda p: (
            {f"foot_{sfx}": 1.0} if p.z < 0.13 else
            ({f"calf_{sfx}": 1.0} if p.z < 0.44 else
             ({f"calf_{sfx}": 0.5, f"thigh_{sfx}": 0.5} if p.z < 0.49 else
              ({f"thigh_{sfx}": 1.0} if p.z < 0.82 else
               {f"thigh_{sfx}": 0.55, "hips": 0.45})))
        )

    def w_arm(side):
        sfx = "l" if side > 0 else "r"
        return lambda p: (
            {f"hand_{sfx}": 1.0} if abs(p.x) > 0.58 else
            ({f"lowerarm_{sfx}": 1.0} if abs(p.x) > 0.40 else
             ({f"lowerarm_{sfx}": 0.45, f"upperarm_{sfx}": 0.55} if abs(p.x) > 0.35 else
              ({f"upperarm_{sfx}": 1.0} if abs(p.x) > 0.17 else
               {f"shoulder_{sfx}": 0.7, "chest": 0.3})))
        )

    def w_cloak(p):
        z = p.z
        if z > 1.18:
            return {"chest": 0.85, "CloakBone01": 0.15}
        if z > 0.98:
            t = clamp((1.18 - z) / 0.20)
            return {"chest": 0.65 * (1 - t), "CloakBone01": 0.35 + 0.65 * t}
        if z > 0.72:
            t = clamp((0.98 - z) / 0.26)
            return {"CloakBone01": 1.0 - t, "CloakBone02": t}
        t = clamp((0.72 - z) / 0.28)
        return {"CloakBone02": 1.0 - t, "CloakBone03": t}

    # --- Head & Neck (gentle anime stylized proportions ~1:5.5)
    add_part(lambda: gsw.ellipsoid(mb, (0, -0.005, 1.495), (0.145, 0.138, 0.155), M_SKIN, WHITE, segs=22, rings=14), w_const("head"))
    add_part(lambda: gsw.tube(mb, [Vector((0, 0, 1.30)), Vector((0, 0, 1.36)), Vector((0, 0, 1.41))],
                              [0.056, 0.048, 0.046], 12, M_SKIN, lambda p, t: WHITE, cap=False),
             lambda p: {"neck": 0.7, "chest": 0.3} if p.z < 1.34 else {"neck": 0.6, "head": 0.4})
    # Ears
    for s in (-1, 1):
        add_part(lambda s=s: gsw.ellipsoid(mb, (s * 0.142, 0.005, 1.485), (0.022, 0.028, 0.036), M_SKIN, WHITE, segs=10, rings=8), w_const("head"))
    # Soft small nose
    add_part(lambda: gsw.ellipsoid(mb, (0, -0.142, 1.468), (0.015, 0.014, 0.013), M_SKIN, WHITE, segs=8, rings=6), w_const("head"))
    # Expressive anime eyes + brows + highlights (facing -Y)
    for s in (-1, 1):
        add_part(lambda s=s: gsw.ellipsoid(mb, (s * 0.055, -0.128, 1.486), (0.026, 0.012, 0.032), M_EYE, WHITE, segs=12, rings=8), w_const("head"))
        add_part(lambda s=s: gsw.ellipsoid(mb, (s * 0.048, -0.139, 1.498), (0.008, 0.005, 0.009), M_GLOW, WHITE, segs=8, rings=5), w_const("head"))
        add_part(lambda s=s: gsw.ellipsoid(mb, (s * 0.056, -0.125, 1.530), (0.030, 0.008, 0.007), M_HAIR, WHITE, segs=8, rings=5,
                                           rot=Matrix.Rotation(s * -0.10, 3, 'Y')), w_const("head"))

    # --- Sculpted Smooth Chestnut Hair (layered cap + bangs + side locks + low braided/tied tail)
    add_part(lambda: gsw.ellipsoid(mb, (0, 0.016, 1.525), (0.162, 0.156, 0.155), M_HAIR, WHITE, segs=22, rings=14), w_const("head"))
    # Crown swirl crest
    add_part(lambda: gsw.ellipsoid(mb, (0, 0.010, 1.655), (0.115, 0.105, 0.052), M_HAIR, WHITE, segs=16, rings=10), w_const("head"))
    # Layered front bangs sweeping gracefully over forehead
    for i in range(7):
        off = (i - 3) * 0.034
        z_drop = 1.592 - abs(i - 3) * 0.010
        y_fwd = -0.118 + abs(i - 3) * 0.015
        rot = Matrix.Rotation(-0.22 * (i - 3), 3, 'Y') @ Matrix.Rotation(0.32, 3, 'X')
        add_part(lambda off=off, z_drop=z_drop, y_fwd=y_fwd, rot=rot:
                 gsw.ellipsoid(mb, (off, y_fwd, z_drop), (0.032, 0.028, 0.072), M_HAIR, WHITE, segs=10, rings=7, rot=rot),
                 w_const("head"))
    # Cheek framing side locks
    for s in (-1, 1):
        add_part(lambda s=s: gsw.tube(
            mb,
            [Vector((s * 0.130, -0.025, 1.54)), Vector((s * 0.145, -0.040, 1.44)), Vector((s * 0.125, -0.050, 1.33))],
            [0.040, 0.034, 0.016], 10, M_HAIR, lambda p, t: WHITE, cap=True), w_const("head"))
    # Full back hair volume + warm low ponytail tied with gold ribbon
    add_part(lambda: gsw.ellipsoid(mb, (0, 0.100, 1.455), (0.135, 0.088, 0.125), M_HAIR, WHITE, segs=16, rings=10), w_const("head"))
    add_part(lambda: gsw.ellipsoid(mb, (0, 0.168, 1.405), (0.038, 0.030, 0.026), M_GOLD, WHITE, segs=12, rings=8), w_const("head"))
    add_part(lambda: gsw.tube(
        mb,
        [Vector((0, 0.175, 1.395)), Vector((0, 0.215, 1.29)), Vector((0, 0.220, 1.15)), Vector((0, 0.195, 1.04))],
        [0.044, 0.056, 0.044, 0.014], 12, M_HAIR, lambda p, t: WHITE, cap=True),
             lambda p: {"head": 0.65, "neck": 0.35} if p.z > 1.30 else {"chest": 0.65, "CloakBone01": 0.35})

    # --- Torso: Warm Cream-Ivory Tunic + Layered Forest-Green Short Mantle / Tunic Skirt
    torso_pts = [Vector((0, 0, z)) for z in (0.80, 0.90, 1.00, 1.12, 1.24, 1.31)]
    torso_r = [0.132, 0.122, 0.114, 0.132, 0.145, 0.088]
    add_part(lambda: gsw.tube(mb, torso_pts, torso_r, 18, M_TUNIC, lambda p, t: WHITE, cap=True,
                              radial_mod=lambda p, t, a: 1.0 + 0.18 * (math.cos(a) ** 2)), w_torso)
    # Flared knee-length traveler tunic skirt
    skirt_pts = [Vector((0, 0, z)) for z in (0.58, 0.68, 0.78, 0.87)]
    skirt_r = [0.225, 0.195, 0.162, 0.134]
    add_part(lambda: gsw.tube(mb, skirt_pts, skirt_r, 20, M_TUNIC, lambda p, t: WHITE, cap=False,
                              radial_mod=lambda p, t, a: 1.0 + 0.10 * (math.cos(a) ** 2) + 0.03 * math.sin(6 * a)),
             lambda p: {"hips": 0.85, "thigh_l": 0.075, "thigh_r": 0.075} if p.z > 0.74 else {"hips": 0.45, "thigh_l": 0.275, "thigh_r": 0.275})
    # Gold hem trim on tunic skirt
    add_part(lambda: gsw.prism_ring(mb, 0.57, 0.605, 0.212, 0.236, 0.205, 0.228, 22, M_GOLD) if hasattr(gsw, 'prism_ring')
             else prism_ring(mb, 0.57, 0.605, 0.212, 0.236, 0.205, 0.228, 22, M_GOLD),
             lambda p: {"hips": 0.40, "thigh_l": 0.30, "thigh_r": 0.30})
    # Warm leather belt + gold buckle + small traveler satchel on left hip
    add_part(lambda: prism_ring(mb, 0.885, 0.945, 0.118, 0.145, 0.118, 0.144, 20, M_LEATH), w_const("hips"))
    add_part(lambda: box_geom(mb, (0, -0.146, 0.915), (0.034, 0.015, 0.032), M_GOLD), w_const("hips"))
    add_part(lambda: box_geom(mb, (0.165, 0.020, 0.84), (0.048, 0.072, 0.078), M_LEATH, rot=Matrix.Rotation(0.18, 3, 'Y')), w_const("hips"))
    add_part(lambda: box_geom(mb, (0.212, 0.020, 0.85), (0.008, 0.022, 0.020), M_GOLD), w_const("hips"))

    # --- Soft Sage-Green Shoulder Mantle & Flowing Traveler Cloak (driven by CloakBone01..03)
    # Rounded shawl/mantle over chest & shoulders
    add_part(lambda: gsw.tube(
        mb,
        [Vector((0, 0, 1.13)), Vector((0, 0, 1.22)), Vector((0, 0, 1.30)), Vector((0, 0, 1.345))],
        [0.196, 0.186, 0.154, 0.095], 20, M_CLOAK, lambda p, t: WHITE, cap=False,
        radial_mod=lambda p, t, a: 1.0 + 0.22 * (math.cos(a) ** 2)), w_const("chest"))
    # Cream scarf collar around neck + golden cloak clasp brooch
    add_part(lambda: prism_ring(mb, 1.285, 1.355, 0.068, 0.118, 0.066, 0.114, 18, M_TUNIC), w_const("chest"))
    add_part(lambda: gsw.ellipsoid(mb, (0, -0.150, 1.265), (0.034, 0.016, 0.038), M_GOLD, WHITE, segs=12, rings=8), w_const("chest"))
    add_part(lambda: gsw.ellipsoid(mb, (0, -0.163, 1.265), (0.016, 0.010, 0.020), M_GLOW, WHITE, segs=8, rings=6), w_const("chest"))

    # Flowing layered back cloak sheet (curved shell along +Y back)
    c_rows, c_norms, c_uvs = [], [], []
    ni, nj = 10, 9
    for i in range(ni + 1):
        v = i / ni  # 0 top shoulder -> 1 bottom hem
        z = lerp(1.30, 0.44, v)
        half_w = lerp(0.185, 0.365, v ** 0.78)
        y_center = lerp(0.110, 0.255, v ** 0.90)
        row, nr, uv = [], [], []
        for j in range(nj + 1):
            u = j / nj
            ang = lerp(-0.5 * math.pi, 0.5 * math.pi, u)
            x = math.sin(ang) * half_w
            curve_y = math.cos(ang) * (0.045 + 0.065 * v) + 0.012 * math.sin(u * math.pi * 4) * v
            p = Vector((x, y_center + curve_y, z))
            n = Vector((math.sin(ang) * 0.45, 0.92, -0.10)).normalized()
            row.append(p)
            nr.append(n)
            uv.append((u, v))
        c_rows.append(row)
        c_norms.append(nr)
        c_uvs.append(uv)
    add_part(lambda: gsw.strip_surface(mb, c_rows, c_norms, M_CLOAK, WHITE, c_uvs, double=True), w_cloak)
    # Soft gold trim ribbon near cloak bottom
    trim_pts = [Vector((lerp(-0.34, 0.34, k / 12), 0.255 + 0.095 * math.cos(lerp(-1.4, 1.4, k / 12)), 0.48)) for k in range(13)]
    add_part(lambda: gsw.tube(mb, trim_pts, [0.014] * len(trim_pts), 6, M_GOLD, lambda p, t: WHITE, cap=True), w_const("CloakBone03"))

    # --- Arms in clean horizontal T-Pose (along ±X, z = 1.27)
    for s in (-1, 1):
        # Upper arm + sleeve
        arm_pts = [Vector((s * 0.14, 0, 1.27)), Vector((s * 0.28, 0, 1.27)), Vector((s * 0.41, 0, 1.27))]
        add_part(lambda arm_pts=arm_pts: gsw.tube(mb, arm_pts, [0.056, 0.050, 0.046], 10, M_TUNIC, lambda p, t: WHITE, cap=True), w_arm(s))
        # Leather bracer / forearm cuff + hand
        fa_pts = [Vector((s * 0.41, 0, 1.27)), Vector((s * 0.54, 0, 1.27)), Vector((s * 0.62, 0, 1.27))]
        add_part(lambda fa_pts=fa_pts: gsw.tube(mb, fa_pts, [0.044, 0.038, 0.034], 10, M_LEATH, lambda p, t: WHITE, cap=True), w_arm(s))
        add_part(lambda s=s: gsw.ellipsoid(mb, (s * 0.665, -0.004, 1.270), (0.048, 0.032, 0.034), M_SKIN, WHITE, segs=10, rings=8), w_arm(s))
        # Gold wristband ring
        add_part(lambda s=s: gsw.tube(mb, [Vector((s * 0.585, 0, 1.27)), Vector((s * 0.610, 0, 1.27))],
                                      [0.039, 0.039], 10, M_GOLD, lambda p, t: WHITE, cap=True), w_arm(s))

    # --- Legs & Warm Umber Traveler Boots (soles strictly at z = 0.0)
    for s in (-1, 1):
        # Upper leg (tunic leggings)
        ul_pts = [Vector((s * 0.095, 0, 0.85)), Vector((s * 0.098, 0, 0.64)), Vector((s * 0.100, 0, 0.45))]
        add_part(lambda ul_pts=ul_pts: gsw.tube(mb, ul_pts, [0.072, 0.062, 0.052], 12, M_TUNIC, lambda p, t: WHITE, cap=True), w_leg(s))
        # Traveler leather boots (calf + cuff + rounded boot foot resting at z = 0)
        ll_pts = [Vector((s * 0.100, 0, 0.45)), Vector((s * 0.100, 0, 0.25)), Vector((s * 0.100, 0, 0.08))]
        add_part(lambda ll_pts=ll_pts: gsw.tube(mb, ll_pts, [0.058, 0.050, 0.046], 12, M_LEATH, lambda p, t: WHITE, cap=True), w_leg(s))
        add_part(lambda s=s: gsw.tube(mb, [Vector((s * 0.100, 0, 0.42)), Vector((s * 0.100, 0, 0.465))],
                                      [0.060, 0.064], 12, M_GOLD, lambda p, t: WHITE, cap=True), w_leg(s))
        add_part(lambda s=s: gsw.ellipsoid(mb, (s * 0.100, -0.058, 0.048), (0.054, 0.105, 0.048), M_LEATH, WHITE, segs=12, rings=8), w_leg(s))

    # Build mesh
    mats = [V4_MATS[m] for m in mat_names]
    me = mb.build("SylvaTraveler_Mesh", mats)
    mesh_obj = new_obj("SylvaTraveler_Mesh", me, coll)

    # Build Armature matching HeroAnimatorDriver exact bone search tokens
    arm_data = bpy.data.armatures.new("SylvaTraveler_Armature")
    arm_obj = bpy.data.objects.new(name, arm_data)
    coll.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode='EDIT')
    eb = arm_data.edit_bones

    def mk_bone(bname, head_pt, tail_pt, parent_name=None, roll=0.0):
        b = eb.new(bname)
        b.head = Vector(head_pt)
        b.tail = Vector(tail_pt)
        b.roll = roll
        if parent_name and parent_name in eb:
            b.parent = eb[parent_name]
        return b

    mk_bone("hips", (0, 0, 0.88), (0, 0, 0.99))
    mk_bone("spine", (0, 0, 0.99), (0, 0, 1.13), "hips")
    mk_bone("chest", (0, 0, 1.13), (0, 0, 1.31), "spine")
    mk_bone("neck", (0, 0, 1.31), (0, 0, 1.39), "chest")
    mk_bone("head", (0, 0, 1.39), (0, 0, 1.66), "neck")

    mk_bone("shoulder_l", (0.06, 0, 1.27), (0.18, 0, 1.27), "chest")
    mk_bone("upperarm_l", (0.18, 0, 1.27), (0.41, 0, 1.27), "shoulder_l")
    mk_bone("lowerarm_l", (0.41, 0, 1.27), (0.62, 0, 1.27), "upperarm_l")
    mk_bone("hand_l", (0.62, 0, 1.27), (0.72, 0, 1.27), "lowerarm_l")

    mk_bone("shoulder_r", (-0.06, 0, 1.27), (-0.18, 0, 1.27), "chest")
    mk_bone("upperarm_r", (-0.18, 0, 1.27), (-0.41, 0, 1.27), "shoulder_r")
    mk_bone("lowerarm_r", (-0.41, 0, 1.27), (-0.62, 0, 1.27), "upperarm_r")
    mk_bone("hand_r", (-0.62, 0, 1.27), (-0.72, 0, 1.27), "lowerarm_r")

    mk_bone("thigh_l", (0.095, 0, 0.86), (0.100, 0, 0.45), "hips")
    mk_bone("calf_l", (0.100, 0, 0.45), (0.100, 0, 0.08), "thigh_l")
    mk_bone("foot_l", (0.100, 0, 0.08), (0.100, -0.11, 0.03), "calf_l")

    mk_bone("thigh_r", (-0.095, 0, 0.86), (-0.100, 0, 0.45), "hips")
    mk_bone("calf_r", (-0.100, 0, 0.45), (-0.100, 0, 0.08), "thigh_r")
    mk_bone("foot_r", (-0.100, 0, 0.08), (-0.100, -0.11, 0.03), "calf_r")

    mk_bone("CloakBone01", (0, 0.115, 1.24), (0, 0.155, 0.94), "chest")
    mk_bone("CloakBone02", (0, 0.155, 0.94), (0, 0.215, 0.62), "CloakBone01")
    mk_bone("CloakBone03", (0, 0.215, 0.62), (0, 0.260, 0.42), "CloakBone02")

    bpy.ops.object.mode_set(mode='OBJECT')

    # Parent mesh to armature & assign exact vertex groups
    mesh_obj.parent = arm_obj
    mod = mesh_obj.modifiers.new("Armature", 'ARMATURE')
    mod.object = arm_obj
    vg_map = {}
    for bn in arm_data.bones.keys():
        vg_map[bn] = mesh_obj.vertex_groups.new(name=bn)
    for vi, wdict in enumerate(v_weights):
        for bn, wt in wdict.items():
            if bn in vg_map and wt > 0.001:
                vg_map[bn].add([vi], float(wt), 'REPLACE')

    # Add weapon_r socket Empty cleanly aligned under hand_r
    sock = bpy.data.objects.new("weapon_r", None)
    coll.objects.link(sock)
    sock.empty_display_size = 0.08
    sock.parent = arm_obj
    sock.parent_type = 'BONE'
    sock.parent_bone = "hand_r"
    sock.location = (0.0, 0.04, 0.0)
    sock.rotation_euler = Euler((0.0, 0.0, 0.0), 'XYZ')

    V4_ASSETS[name] = {
        "objects": [arm_obj, mesh_obj, sock],
        "is_armature": True,
        "x_offset": x_offset,
        "info": {"kind": "character_hero", "height": 1.68, "tris": len(mb.f), "bones": len(arm_data.bones)},
    }
    log(name, "tris", len(mb.f), "bones", len(arm_data.bones))
    return arm_obj


# ============================================================== 2. SM_FlowerFairy v2 (matches 2D Fairy_Smile)
def build_flower_fairy_v2(x_offset=0.0):
    name = "SM_FlowerFairy"
    mb = MB()
    M_SKIN, M_HAIR, M_EYE, M_DRESS, M_PETAL, M_GLOW = 0, 1, 2, 3, 4, 5
    W = WHITE
    # Refined anime-inspired head + lilac-pearl hair matching Fairy_Smile.png
    gsw.ellipsoid(mb, (0, -0.004, 0.285), (0.118, 0.110, 0.122), M_SKIN, W, segs=22, rings=14)
    gsw.ellipsoid(mb, (0, 0.024, 0.312), (0.130, 0.124, 0.122), M_HAIR, W, segs=22, rings=14)
    # Soft layered bangs sweeping delicately across forehead
    for i in range(7):
        x = (i - 3) * 0.029
        rot = Matrix.Rotation(-0.28 * (i - 3) * 0.65, 3, 'Y') @ Matrix.Rotation(0.45, 3, 'X')
        gsw.ellipsoid(mb, (x, -0.088 + abs(i - 3) * 0.010, 0.358 - abs(i - 3) * 0.011),
                      (0.027, 0.022, 0.052), M_HAIR, W, segs=10, rings=7, rot=rot)
    # Flowing lilac side curls + twin back volume puffs
    for s in (-1, 1):
        gsw.tube(mb,
                 [Vector((s * 0.110, 0.002, 0.300)), Vector((s * 0.128, -0.006, 0.215)), Vector((s * 0.105, -0.015, 0.140))],
                 [0.036, 0.032, 0.014], 10, M_HAIR, lambda p, t: W, cap=True)
        gsw.ellipsoid(mb, (s * 0.052, 0.105, 0.338), (0.052, 0.044, 0.056), M_HAIR, W, segs=12, rings=8)
    gsw.ellipsoid(mb, (0, 0.120, 0.332), (0.058, 0.048, 0.058), M_HAIR, W, segs=12, rings=8)
    # Gentle smiling eyes + twin sparkle highlights
    for s in (-1, 1):
        gsw.ellipsoid(mb, (s * 0.044, -0.101, 0.272), (0.023, 0.010, 0.031), M_EYE, W, segs=12, rings=8)
        gsw.ellipsoid(mb, (s * 0.038, -0.110, 0.285), (0.0075, 0.004, 0.0085), M_GLOW, W, segs=8, rings=5)
        gsw.ellipsoid(mb, (s * 0.048, -0.108, 0.260), (0.0045, 0.003, 0.0045), M_GLOW, W, segs=6, rings=4)
    # Neck + sculpted dew-mint bodice
    gsw.tube(mb, [Vector((0, 0, 0.150)), Vector((0, 0, 0.192))], [0.023, 0.021], 10, M_SKIN, lambda p, t: W, cap=False)
    bp = [Vector((0, 0, z)) for z in (-0.015, 0.04, 0.095, 0.135, 0.168)]
    gsw.tube(mb, bp, [0.050, 0.058, 0.052, 0.044, 0.027], 14, M_DRESS, lambda p, t: W, cap=True)
    # Golden waist sash ribbon
    prism_ring(mb, 0.032, 0.052, 0.054, 0.064, 0.052, 0.062, 16, M_GLOW)
    # Graceful arms + hands + puff petal sleeves
    for s in (-1, 1):
        ap = gsw.catmull([Vector((s * 0.042, 0, 0.152)), Vector((s * 0.088, -0.008, 0.098)),
                          Vector((s * 0.108, -0.036, 0.032))], 3)
        gsw.tube(mb, ap, [0.015] * len(ap), 8, M_SKIN, lambda p, t: W, cap=False)
        gsw.ellipsoid(mb, ap[-1] + Vector((0, -0.004, -0.012)), (0.016, 0.014, 0.019), M_SKIN, W, segs=8, rings=6)
        gsw.ellipsoid(mb, (s * 0.050, 0.0, 0.152), (0.029, 0.029, 0.022), M_PETAL, W, segs=10, rings=7)
    # Slender legs + petal slippers
    for s in (-1, 1):
        lp = [Vector((s * 0.024, 0, -0.03)), Vector((s * 0.028, 0, -0.14)), Vector((s * 0.030, -0.005, -0.235))]
        gsw.tube(mb, lp, [0.015, 0.012, 0.010], 8, M_SKIN, lambda p, t: W, cap=False)
        gsw.ellipsoid(mb, (s * 0.030, -0.014, -0.246), (0.017, 0.028, 0.014), M_PETAL, W, segs=8, rings=6)
    # 3-tier layered botanical petal dress (dew-mint + cream petals)
    for n, rtop, rbot, ztop, zbot, mat, ph0 in (
            (8, 0.048, 0.128, 0.036, -0.185, M_DRESS, 0.22),
            (7, 0.052, 0.158, 0.045, -0.148, M_PETAL, 0.0),
            (6, 0.054, 0.112, 0.048, -0.070, M_DRESS, 0.52)):
        for k in range(n):
            a = ph0 + 2 * math.pi * k / n
            d = Vector((math.cos(a), math.sin(a), 0))
            tg = Vector((-d.y, d.x, 0))
            rows, nr, uv = [], [], []
            for t, w in ((0.0, 0.022), (0.35, 0.054), (0.72, 0.066), (1.0, 0.028)):
                r = lerp(rtop, rbot, t ** 0.78)
                z = lerp(ztop, zbot, t)
                c = d * r + Vector((0, 0, z))
                outn = (d * 0.80 + UP * 0.36).normalized()
                rows.append([c - tg * w + d * 0.008, c, c + tg * w + d * 0.008])
                nr.append([outn, outn, outn])
                uv.append([(0, t), (0.5, t), (1, t)])
            gsw.strip_surface(mb, rows, nr, mat, W, uv, double=True)
    # 7-blossom fairy flower crown
    for k in range(7):
        a = math.radians(-90 + (k - 3) * 24)
        p = Vector((math.cos(a) * 0.095, math.sin(a) * 0.090 + 0.022, 0.382 - abs(k - 3) * 0.011))
        ax = (Vector((p.x, p.y - 0.02, 0)).normalized() * 0.55 + UP).normalized()
        gsw.blossom(mb, p, ax, 5, 0.026, 0.022, 0.35, M_PETAL, M_GLOW, lambda q: W, rot0=k)

    coll = get_coll(name)
    mats = [V4_MATS[m] for m in ("M_FairySkin", "M_FairyHair", "M_FairyEye", "M_FairyDress", "M_FairyPetal", "M_FairyGlow")]
    me = mb.build("FlowerFairy", mats)
    body = new_obj("FlowerFairy", me, coll)

    # Strictly preserve Wing_L / Wing_R child pivots!
    import sm_textures
    ru, rv = sm_textures.WING_ROOT_UV
    WW, WH = 0.52, 0.70
    wings = []
    for side, wname in ((1, "Wing_L"), (-1, "Wing_R")):
        wmb = MB()
        nu, nv = 6, 7
        grid_f, grid_b = [], []
        for i in range(nv + 1):
            v = i / nv
            rf, rb = [], []
            for j in range(nu + 1):
                u = j / nu
                x = (u - ru) * WW
                z = (v - rv) * WH
                y = 0.065 * (max(x, 0) / WW) ** 2 + 0.02 * (z / WH)
                p = Vector((side * x, y, z))
                nf = Vector((0, -1, 0.0))
                rf.append(wmb.add(p, nf, WHITE, (u, v)))
                rb.append(wmb.add(p, -nf, WHITE, (u, v)))
            grid_f.append(rf)
            grid_b.append(rb)
        for i in range(nv):
            for j in range(nu):
                a, b, c, d = grid_f[i][j], grid_f[i][j + 1], grid_f[i + 1][j + 1], grid_f[i + 1][j]
                A, B, C, D = grid_b[i][j], grid_b[i][j + 1], grid_b[i + 1][j + 1], grid_b[i + 1][j]
                pa, pb, pd = Vector(wmb.v[a]), Vector(wmb.v[b]), Vector(wmb.v[d])
                fwd = (pb - pa).cross(pd - pa).dot(Vector((0, -1, 0))) > 0
                if fwd:
                    wmb.quad(a, b, c, d, 0)
                    wmb.quad(A, D, C, B, 0)
                else:
                    wmb.quad(a, d, c, b, 0)
                    wmb.quad(A, B, C, D, 0)
        wme = wmb.build(wname, [V4_MATS["M_FairyWing"]])
        wo = new_obj(wname, wme, coll, parent=body, loc=(side * 0.052, 0.058, 0.158))
        wings.append(wo)

    V4_ASSETS[name] = {
        "objects": [body] + wings,
        "is_armature": False,
        "x_offset": x_offset,
        "info": {"kind": "companion_fairy_v2", "height": 0.70, "tris": len(mb.f)},
    }
    log(name, "tris body", len(mb.f))
    return body


# ============================================================== 3. Props (4 ArtCatalog P0 slots)
def build_glow_mote(x_offset=0.0):
    name = "SM_GlowMote"
    mb = MB()
    M_CORE, M_GOLD = 0, 1
    # Faceted soft glowing crystal lotus core
    gsw.ellipsoid(mb, (0, 0, 0), (0.11, 0.11, 0.16), M_CORE, WHITE, segs=10, rings=8)
    # 6 cupped botanical gold petals framing the luminous core
    for k in range(6):
        a = 2 * math.pi * k / 6
        rot = Matrix.Rotation(a, 3, 'Z') @ Matrix.Rotation(0.55, 3, 'X')
        p = Vector((math.sin(a) * 0.11, -math.cos(a) * 0.11, -0.02))
        gsw.ellipsoid(mb, p, (0.048, 0.016, 0.095), M_GOLD, WHITE, segs=8, rings=6, rot=rot)
    # Orbiting slanted golden ring
    ring_pts = []
    R_tilt = Matrix.Rotation(0.45, 3, 'X') @ Matrix.Rotation(0.28, 3, 'Y')
    for k in range(17):
        a = 2 * math.pi * k / 16
        ring_pts.append(R_tilt @ Vector((math.cos(a) * 0.21, math.sin(a) * 0.21, 0)))
    gsw.tube(mb, ring_pts, [0.012] * len(ring_pts), 6, M_GOLD, lambda p, t: WHITE, cap=False)

    coll = get_coll(name)
    me = mb.build("GlowMote", [V4_MATS["M_GlowMote_Core"], V4_MATS["M_GlowMote_Gold"]])
    obj = new_obj("GlowMote", me, coll)
    V4_ASSETS[name] = {"objects": [obj], "is_armature": False, "x_offset": x_offset, "info": {"tris": len(mb.f)}}
    log(name, "tris", len(mb.f))


def build_memory_lantern(x_offset=0.0):
    name = "SM_MemoryLantern"
    mb = MB()
    M_STONE, M_WOOD, M_EMIT, M_GOLD = 0, 1, 2, 3
    # Carved mossy stone base plinth (pivot at bottom z=0)
    gsw.tube(mb, [Vector((0, 0, 0.0)), Vector((0, 0, 0.18)), Vector((0, 0, 0.34))], [0.38, 0.34, 0.26], 8, M_STONE, lambda p, t: WHITE, cap=True)
    # Gently curved wooden post rising to 2.02m
    post_pts = gsw.catmull([Vector((0, 0, 0.32)), Vector((0, 0.02, 0.95)), Vector((0, 0.00, 1.55)), Vector((0, -0.14, 1.98)), Vector((0, -0.34, 1.92))], 3)
    post_r = [lerp(0.085, 0.048, i / (len(post_pts) - 1)) for i in range(len(post_pts))]
    gsw.tube(mb, post_pts, post_r, 8, M_WOOD, lambda p, t: WHITE, cap=True)
    # Decorative gold collar bands
    prism_ring(mb, 0.90, 0.95, 0.068, 0.095, 0.068, 0.095, 10, M_GOLD)
    prism_ring(mb, 1.50, 1.54, 0.060, 0.084, 0.060, 0.084, 10, M_GOLD)
    # Suspended hexagonal memory lantern at (0, -0.34, 1.52..1.84)
    lc = Vector((0, -0.34, 1.66))
    gsw.tube(mb, [Vector((0, -0.34, 1.92)), Vector((0, -0.34, 1.80))], [0.012, 0.012], 6, M_GOLD, lambda p, t: WHITE, cap=True)
    gsw.tube(mb, [lc + Vector((0, 0, 0.15)), lc + Vector((0, 0, 0.23))], [0.22, 0.05], 6, M_WOOD, lambda p, t: WHITE, cap=True)
    gsw.tube(mb, [lc + Vector((0, 0, -0.18)), lc + Vector((0, 0, -0.13))], [0.08, 0.18], 6, M_WOOD, lambda p, t: WHITE, cap=True)
    gsw.ellipsoid(mb, lc, (0.125, 0.125, 0.135), M_EMIT, WHITE, segs=12, rings=8)
    for k in range(6):
        a = 2 * math.pi * k / 6
        px, py = lc.x + math.cos(a) * 0.155, lc.y + math.sin(a) * 0.155
        gsw.tube(mb, [Vector((px, py, lc.z - 0.13)), Vector((px, py, lc.z + 0.15))], [0.012, 0.012], 5, M_GOLD, lambda p, t: WHITE, cap=True)

    coll = get_coll(name)
    me = mb.build("MemoryLantern", [V4_MATS["M_Stone_Warm"], V4_MATS["M_Wood_Cedar"], V4_MATS["M_Lantern_Emissive"], V4_MATS["M_Gold_Carved"]])
    obj = new_obj("MemoryLantern", me, coll)
    V4_ASSETS[name] = {"objects": [obj], "is_armature": False, "x_offset": x_offset, "info": {"tris": len(mb.f)}}
    log(name, "tris", len(mb.f))


def build_echo_pillar(x_offset=0.0):
    name = "SM_EchoPillar"
    mb = MB()
    M_STONE, M_MOSS, M_CRYS, M_GOLD = 0, 1, 2, 3
    # Stepped circular/octagonal plinth (pivot z=0)
    gsw.tube(mb, [Vector((0, 0, 0.0)), Vector((0, 0, 0.20)), Vector((0, 0, 0.36))], [0.58, 0.52, 0.40], 8, M_STONE, lambda p, t: WHITE, cap=True)
    # Tapered carved stone monolith body
    gsw.tube(mb, [Vector((0, 0, 0.34)), Vector((0, 0, 1.15)), Vector((0, 0, 1.92))], [0.30, 0.25, 0.19], 6, M_STONE, lambda p, t: WHITE, cap=True)
    # Moss collar hugs the base
    gsw.ellipsoid(mb, (0.18, -0.14, 0.35), (0.20, 0.18, 0.10), M_MOSS, WHITE, segs=10, rings=6)
    gsw.ellipsoid(mb, (-0.16, 0.18, 0.32), (0.22, 0.19, 0.11), M_MOSS, WHITE, segs=10, rings=6)
    # Carved gold crown collar
    prism_ring(mb, 1.84, 1.96, 0.16, 0.24, 0.18, 0.28, 8, M_GOLD)
    # Recessed glowing rune strips along 3 sides
    for k in range(3):
        a = 2 * math.pi * k / 3
        p = (math.cos(a) * 0.21, math.sin(a) * 0.21, 1.18)
        box_geom(mb, p, (0.024, 0.032, 0.44), M_CRYS, rot=Matrix.Rotation(a, 3, 'Z'))
    # Floating crystal orb at apex (~2.26m)
    gsw.ellipsoid(mb, (0, 0, 2.26), (0.145, 0.145, 0.205), M_CRYS, WHITE, segs=12, rings=8)
    prism_ring(mb, 2.23, 2.27, 0.20, 0.23, 0.20, 0.23, 16, M_GOLD)

    coll = get_coll(name)
    me = mb.build("EchoPillar", [V4_MATS["M_Stone_Dark"], V4_MATS["M_Stone_Moss"], V4_MATS["M_Echo_Crystal"], V4_MATS["M_Gold_Carved"]])
    obj = new_obj("EchoPillar", me, coll)
    V4_ASSETS[name] = {"objects": [obj], "is_armature": False, "x_offset": x_offset, "info": {"tris": len(mb.f)}}
    log(name, "tris", len(mb.f))


def flat_disc(mb, center, radius, segs, mat, up=True, color=WHITE, radial_mod=None):
    cx, cy, cz = center
    nrm = (0, 0, 1) if up else (0, 0, -1)
    ci = mb.add((cx, cy, cz), nrm, color, (0.5, 0.5))
    ring = []
    for i in range(segs):
        a = 2 * math.pi * i / segs
        r = radius * (radial_mod(a) if radial_mod else 1.0)
        p = (cx + math.cos(a) * r, cy + math.sin(a) * r, cz)
        ring.append(mb.add(p, nrm, color, (0.5 + 0.5 * math.cos(a), 0.5 + 0.5 * math.sin(a))))
    for i in range(segs):
        j = (i + 1) % segs
        if up:
            mb.tri(ci, ring[i], ring[j], mat)
        else:
            mb.tri(ci, ring[j], ring[i], mat)


def build_scenic_stone(x_offset=0.0):
    name = "SM_ScenicStone"
    mb = MB()
    M_STONE, M_MOSS, M_GOLD = 0, 1, 2
    rmod = lambda a: 1.0 + 0.08 * math.sin(3 * a) + 0.05 * math.cos(5 * a)
    # Sculpted contemplation terrace boulder with crisp flat top at z = 0.68m
    gsw.tube(mb,
             [Vector((0, 0, -0.05)), Vector((0, 0, 0.24)), Vector((0, 0, 0.56)), Vector((0, 0, 0.68))],
             [1.22, 1.15, 0.98, 0.88], 16, M_STONE, lambda p, t: WHITE, cap=False,
             radial_mod=lambda p, t, a: rmod(a))
    flat_disc(mb, (0, 0, 0.68), 0.88, 16, M_STONE, up=True, radial_mod=rmod)
    flat_disc(mb, (0, 0, -0.05), 1.22, 16, M_STONE, up=False, radial_mod=rmod)
    # Moss cushions along rim
    for k in range(5):
        a = 2 * math.pi * k / 5 + 0.3
        gsw.ellipsoid(mb, (math.cos(a) * 0.84, math.sin(a) * 0.80, 0.58), (0.28, 0.22, 0.09), M_MOSS, WHITE, segs=10, rings=6)
    # Carved concentric gold meditation ring on top surface
    prism_ring(mb, 0.675, 0.705, 0.42, 0.48, 0.42, 0.48, 22, M_GOLD)
    prism_ring(mb, 0.675, 0.705, 0.16, 0.21, 0.16, 0.21, 18, M_GOLD)

    coll = get_coll(name)
    me = mb.build("ScenicStone", [V4_MATS["M_Stone_Warm"], V4_MATS["M_Stone_Moss"], V4_MATS["M_Gold_Carved"]])
    obj = new_obj("ScenicStone", me, coll)
    V4_ASSETS[name] = {"objects": [obj], "is_armature": False, "x_offset": x_offset, "info": {"tris": len(mb.f)}}
    log(name, "tris", len(mb.f))


# ============================================================== 4. Biome Landmarks (4 ArtCatalog P1 slots + Central Plaza)
def build_dawn_valley_arch(x_offset=0.0):
    name = "SM_DawnValleyArch"
    mb = MB()
    M_STONE, M_WOOD, M_VINE, M_BLOS, M_GOLD = 0, 1, 2, 3, 4
    rng = random.Random(401)
    # Carved stone plinths on left/right (+/- 2.65m -> ~6.0m total span)
    for s in (-1, 1):
        box_geom(mb, (s * 2.65, 0, 0.35), (0.48, 0.48, 0.42), M_STONE)
        box_geom(mb, (s * 2.65, 0, 0.80), (0.38, 0.38, 0.12), M_GOLD)
        # Main curved timber arch pillars rising to join at z = 4.55m
        pts = gsw.catmull([Vector((s * 2.65, 0, 0.85)), Vector((s * 2.55, 0, 2.35)), Vector((s * 1.95, 0, 3.65)), Vector((s * 0.65, 0, 4.42)), Vector((0, 0, 4.55))], 4)
        radii = [lerp(0.24, 0.17, i / (len(pts) - 1)) for i in range(len(pts))]
        gsw.tube(mb, pts, radii, 10, M_WOOD, lambda p, t: WHITE, cap=True)
        # Decorative outer double rib
        pts2 = gsw.catmull([Vector((s * 2.95, 0, 0.82)), Vector((s * 2.85, 0, 2.25)), Vector((s * 2.25, 0, 3.72)), Vector((s * 0.85, 0, 4.66)), Vector((0, 0, 4.82))], 4)
        gsw.tube(mb, pts2, [0.11] * len(pts2), 8, M_WOOD, lambda p, t: WHITE, cap=True)
    # Warm golden sun emblem keystone at apex
    gsw.ellipsoid(mb, (0, 0, 4.62), (0.34, 0.14, 0.34), M_GOLD, WHITE, segs=16, rings=10)
    for k in range(8):
        a = 2 * math.pi * k / 8
        box_geom(mb, (math.cos(a) * 0.44, 0, 4.62 + math.sin(a) * 0.44), (0.14, 0.05, 0.04), M_GOLD, rot=Matrix.Rotation(a, 3, 'Y'))
    # Wrapping vines + lush leaf puffs + dawn blossoms
    for k in range(18):
        t = k / 17.0
        a = lerp(-0.18, math.pi + 0.18, t)
        cx = math.cos(a) * 2.60
        cz = 1.65 + math.sin(a) * 3.05
        cy = math.sin(k * 1.4) * 0.22
        if cz > 1.0:
            gsw.ellipsoid(mb, (cx, cy, cz), (0.28 + rng.uniform(0, 0.12), 0.24, 0.22), M_VINE, WHITE, segs=9, rings=6)
            if k % 2 == 0:
                gsw.blossom(mb, Vector((cx, cy - 0.18, cz + 0.08)), Vector((0, -1, 0.3)).normalized(), 5, 0.15, 0.12, 0.3, M_BLOS, M_GOLD, lambda q: WHITE, rot0=k)

    coll = get_coll(name)
    me = mb.build("DawnValleyArch", [V4_MATS["M_Stone_Warm"], V4_MATS["M_Wood_Cedar"], V4_MATS["M_Vine_Leaf"], V4_MATS["M_Blossom_Warm"], V4_MATS["M_Gold_Carved"]])
    obj = new_obj("DawnValleyArch", me, coll)
    V4_ASSETS[name] = {"objects": [obj], "is_armature": False, "x_offset": x_offset, "info": {"tris": len(mb.f)}}
    log(name, "tris", len(mb.f))


def build_dusk_lake_pavilion(x_offset=0.0):
    name = "SM_DuskLakePavilionPier"
    mb = MB()
    M_STONE, M_WOOD, M_ROOF, M_GLOW, M_GOLD = 0, 1, 2, 3, 4
    # Raised stone terrace base (walkable open center so player passes seamlessly onto the pier)
    box_geom(mb, (0, 0, 0.06), (2.45, 2.15, 0.18), M_STONE)
    # 4 corner timber pillars with stone plinths & knee braces (open interior!)
    for sx in (-1, 1):
        for sy in (-1, 1):
            px, py = sx * 2.02, sy * 1.72
            box_geom(mb, (px, py, 0.32), (0.28, 0.28, 0.18), M_STONE)
            gsw.tube(mb, [Vector((px, py, 0.44)), Vector((px, py, 3.05))], [0.145, 0.130], 8, M_WOOD, lambda p, t: WHITE, cap=True)
            # Corner hanging warm lantern
            lx, ly, lz = sx * 2.38, sy * 2.08, 2.52
            gsw.tube(mb, [Vector((px, py, 2.95)), Vector((lx, ly, 2.86))], [0.045, 0.036], 6, M_WOOD, lambda p, t: WHITE, cap=True)
            gsw.ellipsoid(mb, (lx, ly, lz), (0.14, 0.14, 0.19), M_GLOW, WHITE, segs=10, rings=7)
            gsw.tube(mb, [Vector((lx, ly, lz + 0.17)), Vector((lx, ly, lz + 0.26))], [0.19, 0.04], 6, M_GOLD, lambda p, t: WHITE, cap=True)
    # Upper eaves tie beams
    for sy in (-1, 1):
        box_geom(mb, (0, sy * 1.72, 2.98), (2.30, 0.14, 0.14), M_WOOD)
    for sx in (-1, 1):
        box_geom(mb, (sx * 2.02, 0, 2.98), (0.14, 1.98, 0.14), M_WOOD)
    # Gracefully flared pagoda-inspired double-tier octagonal roof eaves (crisp flat caps, zero dome bulge!)
    for z0, z1, r0, r1 in ((2.94, 3.74, 3.25, 1.48), (3.58, 4.24, 1.92, 0.20)):
        gsw.tube(mb, [Vector((0, 0, z0)), Vector((0, 0, z0 + 0.38 * (z1 - z0))), Vector((0, 0, z1))],
                 [r0, lerp(r0, r1, 0.54), r1], 8, M_ROOF, lambda p, t: WHITE, cap=False,
                 radial_mod=lambda p, t, a: 1.0 + 0.08 * (math.cos(4 * a) > 0.5))
        flat_disc(mb, (0, 0, z0), r0 * 1.02, 8, M_WOOD, up=False)
        flat_disc(mb, (0, 0, z1), r1 * 1.02, 8, M_ROOF, up=True)
    gsw.ellipsoid(mb, (0, 0, 4.38), (0.16, 0.16, 0.24), M_GOLD, WHITE, segs=12, rings=8)

    coll = get_coll(name)
    me = mb.build("DuskLakePavilionPier", [V4_MATS["M_Stone_Warm"], V4_MATS["M_Wood_Cedar"], V4_MATS["M_Roof_Teal"], V4_MATS["M_Lantern_Emissive"], V4_MATS["M_Gold_Carved"]])
    obj = new_obj("DuskLakePavilionPier", me, coll)
    V4_ASSETS[name] = {"objects": [obj], "is_armature": False, "x_offset": x_offset, "info": {"tris": len(mb.f)}}
    log(name, "tris", len(mb.f))


def build_rain_forest_shrine(x_offset=0.0):
    name = "SM_RainForestShrine"
    mb = MB()
    M_STONE, M_MOSS, M_WOOD, M_ROOF, M_GLOW = 0, 1, 2, 3, 4
    # Stepped mossy stone altar sanctuary
    box_geom(mb, (0, 0, 0.12), (2.15, 1.55, 0.18), M_STONE)
    box_geom(mb, (0, 0.15, 0.34), (1.75, 1.15, 0.16), M_STONE)
    # Moss patches on steps
    gsw.ellipsoid(mb, (-1.65, -1.05, 0.26), (0.48, 0.35, 0.11), M_MOSS, WHITE, segs=10, rings=6)
    gsw.ellipsoid(mb, (1.58, 0.90, 0.30), (0.52, 0.38, 0.12), M_MOSS, WHITE, segs=10, rings=6)
    # Sheltered sanctuary frame pillars
    for sx in (-1, 1):
        box_geom(mb, (sx * 1.48, -0.35, 1.58), (0.16, 0.16, 1.25), M_WOOD)
        box_geom(mb, (sx * 1.48, 0.72, 1.58), (0.16, 0.16, 1.25), M_WOOD)
    # Back low carved stone wall & alcove
    box_geom(mb, (0, 0.72, 1.32), (1.52, 0.22, 0.96), M_STONE)
    box_geom(mb, (0, 0.42, 0.92), (0.62, 0.36, 0.56), M_STONE)
    # Warm glowing sheltered shrine lantern inside alcove
    gsw.ellipsoid(mb, (0, 0.38, 1.66), (0.24, 0.24, 0.28), M_GLOW, WHITE, segs=12, rings=8)
    gsw.tube(mb, [Vector((0, 0.38, 1.88)), Vector((0, 0.38, 2.02))], [0.34, 0.08], 6, M_WOOD, lambda p, t: WHITE, cap=True)
    # Curved rain-shedding timber roof (crisp hipped silhouette)
    box_geom(mb, (0, 0.18, 2.75), (2.25, 1.55, 0.16), M_WOOD)
    gsw.tube(mb, [Vector((0, 0.18, 2.78)), Vector((0, 0.18, 3.25)), Vector((0, 0.18, 3.74))],
             [2.55, 1.55, 0.26], 4, M_ROOF, lambda p, t: WHITE, cap=False,
             radial_mod=lambda p, t, a: 1.06 + 0.12 * (math.cos(a) ** 2))
    flat_disc(mb, (0, 0.18, 2.78), 2.55, 4, M_WOOD, up=False)
    flat_disc(mb, (0, 0.18, 3.74), 0.26, 4, M_ROOF, up=True)

    coll = get_coll(name)
    me = mb.build("RainForestShrine", [V4_MATS["M_Stone_Dark"], V4_MATS["M_Stone_Moss"], V4_MATS["M_Wood_Dark"], V4_MATS["M_Roof_Slate"], V4_MATS["M_Lantern_Emissive"]])
    obj = new_obj("RainForestShrine", me, coll)
    V4_ASSETS[name] = {"objects": [obj], "is_armature": False, "x_offset": x_offset, "info": {"tris": len(mb.f)}}
    log(name, "tris", len(mb.f))


def build_firefly_gorge_gate(x_offset=0.0):
    name = "SM_FireflyGorgeGate"
    mb = MB()
    M_STONE, M_MOSS, M_ROOT, M_CRYS, M_GOLD = 0, 1, 2, 3, 4
    # Twin carved ancient gorge monolith pillars (~5.6m span)
    for s in (-1, 1):
        gsw.tube(mb,
                 [Vector((s * 2.48, 0, -0.1)), Vector((s * 2.42, 0, 1.65)), Vector((s * 2.18, 0, 3.45)), Vector((s * 1.72, 0, 4.42))],
                 [0.68, 0.56, 0.44, 0.30], 7, M_STONE, lambda p, t: WHITE, cap=True)
        gsw.ellipsoid(mb, (s * 2.55, -0.35, 0.32), (0.56, 0.48, 0.36), M_MOSS, WHITE, segs=10, rings=6)
        # Gnarled intertwining glowing root arch climbing each side
        rpts = gsw.catmull([Vector((s * 2.85, 0.25, 0.0)), Vector((s * 2.65, -0.22, 1.75)), Vector((s * 2.10, 0.14, 3.55)), Vector((s * 0.85, 0.0, 4.65)), Vector((0, 0, 4.88))], 4)
        gsw.tube(mb, rpts, [lerp(0.20, 0.09, i / (len(rpts) - 1)) for i in range(len(rpts))], 7, M_ROOT, lambda p, t: WHITE, cap=True)
        # Luminous hanging crystal shards framing entrance
        gsw.ellipsoid(mb, (s * 1.82, -0.10, 3.15), (0.14, 0.14, 0.32), M_CRYS, WHITE, segs=8, rings=6)
        gsw.ellipsoid(mb, (s * 1.32, 0.08, 3.92), (0.11, 0.11, 0.26), M_CRYS, WHITE, segs=8, rings=6)
    # Central suspended teal-gold key crystal + ornate gold halo
    gsw.ellipsoid(mb, (0, 0, 4.18), (0.22, 0.22, 0.44), M_CRYS, WHITE, segs=10, rings=8)
    prism_ring(mb, 4.16, 4.21, 0.34, 0.40, 0.34, 0.40, 18, M_GOLD)

    coll = get_coll(name)
    me = mb.build("FireflyGorgeGate", [V4_MATS["M_Stone_Dark"], V4_MATS["M_Stone_Moss"], V4_MATS["M_Gorge_Root"], V4_MATS["M_Echo_Crystal"], V4_MATS["M_Gold_Carved"]])
    obj = new_obj("FireflyGorgeGate", me, coll)
    V4_ASSETS[name] = {"objects": [obj], "is_armature": False, "x_offset": x_offset, "info": {"tris": len(mb.f)}}
    log(name, "tris", len(mb.f))


def build_central_plaza_ring(x_offset=0.0):
    name = "SM_CentralPlazaRing"
    mb = MB()
    M_STONE, M_MOSS, M_GOLD, M_GLOW = 0, 1, 2, 3
    # Broad low circular stone plaza terrace encircling the Hero GreatTree (inner opening 4.4m, outer 13.0m)
    prism_ring(mb, -0.35, 0.16, 2.35, 6.55, 2.40, 6.35, 32, M_STONE)
    # Inner carved gold compass ring inlay
    prism_ring(mb, 0.155, 0.195, 3.65, 3.92, 3.65, 3.92, 32, M_GOLD)
    prism_ring(mb, 0.155, 0.195, 5.45, 5.72, 5.45, 5.72, 32, M_GOLD)
    # 4 cardinal waystone bollards (offset 45 deg off main roads so N/S/E/W walking paths remain 100% open!)
    for k in range(4):
        a = math.radians(45 + k * 90)
        px, py = math.cos(a) * 5.85, math.sin(a) * 5.85
        gsw.tube(mb, [Vector((px, py, 0.0)), Vector((px, py, 1.08)), Vector((px, py, 1.32))], [0.28, 0.22, 0.14], 6, M_STONE, lambda p, t: WHITE, cap=True)
        gsw.ellipsoid(mb, (px, py, 1.48), (0.14, 0.14, 0.18), M_GLOW, WHITE, segs=10, rings=7)
        gsw.ellipsoid(mb, (px + math.cos(a) * 0.26, py + math.sin(a) * 0.26, 0.24), (0.36, 0.30, 0.12), M_MOSS, WHITE, segs=8, rings=5)

    coll = get_coll(name)
    me = mb.build("CentralPlazaRing", [V4_MATS["M_Stone_Warm"], V4_MATS["M_Stone_Moss"], V4_MATS["M_Gold_Carved"], V4_MATS["M_Lantern_Emissive"]])
    obj = new_obj("CentralPlazaRing", me, coll)
    V4_ASSETS[name] = {"objects": [obj], "is_armature": False, "x_offset": x_offset, "info": {"tris": len(mb.f)}}
    log(name, "tris", len(mb.f))


# ============================================================== export
STATIC_EXPORT_KW = {
    "use_selection": True,
    "apply_unit_scale": True,
    "apply_scale_options": 'FBX_SCALE_ALL',
    "axis_forward": '-Z',
    "axis_up": 'Y',
    "bake_space_transform": True,
    "mesh_smooth_type": 'FACE',
    "use_mesh_modifiers": True,
    "use_tspace": False,
    "colors_type": 'LINEAR',
    "add_leaf_bones": False,
    "path_mode": 'COPY',
    "embed_textures": False,
}

ARMATURE_EXPORT_KW = {
    "use_selection": True,
    "apply_unit_scale": True,
    "apply_scale_options": 'FBX_SCALE_ALL',
    "axis_forward": '-Z',
    "axis_up": 'Y',
    "bake_space_transform": False,
    "mesh_smooth_type": 'FACE',
    "use_mesh_modifiers": True,
    "use_tspace": False,
    "colors_type": 'LINEAR',
    "add_leaf_bones": False,
    "use_armature_deform_only": False,
    "path_mode": 'COPY',
    "embed_textures": False,
}


def filter_kw(kw):
    valid = {p.identifier for p in bpy.ops.export_scene.fbx.get_rna_type().properties}
    return {k: v for k, v in kw.items() if k in valid}


def export_all():
    results = {}
    vl = bpy.context.view_layer
    static_kw = filter_kw(STATIC_EXPORT_KW)
    arm_kw = filter_kw(ARMATURE_EXPORT_KW)

    for name, a in V4_ASSETS.items():
        objs = a["objects"]
        root = objs[0]
        for o in bpy.data.objects:
            if o is not None and o.name in vl.objects:
                o.select_set(False)
        root.location = (0, 0, 0)
        for o in objs:
            if o is not None and o.name in vl.objects:
                o.select_set(True)
        vl.objects.active = root
        vl.update()
        path = os.path.join(OUT, name + ".fbx")
        kw = arm_kw if a.get("is_armature") else static_kw
        bpy.ops.export_scene.fbx(filepath=path, **kw)
        results[name] = {"path": path, "bytes": os.path.getsize(path), "info": a["info"]}
        root.location = (a["x_offset"], 0, 0)
        log("exported", name, results[name]["bytes"], "bytes")
    return results


def clear_scene():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    for m in list(bpy.data.meshes):
        bpy.data.meshes.remove(m)
    for ar in list(bpy.data.armatures):
        bpy.data.armatures.remove(ar)
    for c in list(bpy.data.collections):
        bpy.data.collections.remove(c)


def main(res):
    t0 = time.time()
    os.makedirs(OUT, exist_ok=True)
    clear_scene()
    build_v4_materials()

    x = 0.0
    build_sylva_traveler(x_offset=x); x += 3.5
    build_flower_fairy_v2(x_offset=x); x += 2.5
    build_glow_mote(x_offset=x); x += 1.5
    build_memory_lantern(x_offset=x); x += 2.5
    build_echo_pillar(x_offset=x); x += 2.5
    build_scenic_stone(x_offset=x); x += 4.0
    build_dawn_valley_arch(x_offset=x); x += 8.0
    build_dusk_lake_pavilion(x_offset=x); x += 8.0
    build_rain_forest_shrine(x_offset=x); x += 7.0
    build_firefly_gorge_gate(x_offset=x); x += 8.0
    build_central_plaza_ring(x_offset=x)

    res["exports"] = export_all()
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_V4, compress=True)
    res["blend"] = BLEND_V4
    res["elapsed_s"] = round(time.time() - t0, 2)
    with open(BUILD_INFO, "w", encoding="utf-8") as f:
        json.dump(res, f, indent=1, default=str)
    log("ALL V4 ASSETS DONE in %.1fs" % (time.time() - t0))


if __name__ == "__main__":
    result = {"ok": False, "version": bpy.app.version_string, "started": time.strftime("%Y-%m-%d %H:%M:%S")}
    try:
        if os.path.exists(SENTINEL):
            os.remove(SENTINEL)
        main(result)
        result["ok"] = True
    except Exception:
        result["error"] = traceback.format_exc()
        print(result["error"], flush=True)
    finally:
        result["log"] = LOG
        with open(SENTINEL, "w", encoding="utf-8") as f:
            json.dump(result, f, indent=1, default=str)
