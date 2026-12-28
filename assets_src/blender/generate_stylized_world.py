"""Small-Magic / Ghibli stylized world asset generator for Blender 5.3.1 (headless).

Run:  blender-launcher.exe --background --factory-startup --python generate_stylized_world.py
Writes build_done.json sentinel in a finally: block.
"""
import bpy
import bmesh
import json
import math
import os
import random
import sys
import time
import traceback

import numpy as np
from mathutils import Matrix, Vector

ROOT = r"E:\Uni-Emo-Reg_Sys"
SRC = os.path.join(ROOT, "assets_src", "blender")
OUT = os.path.join(ROOT, "EmoRegUnity", "Assets", "_Project", "Art", "Models", "StylizedWorld")
TEX = os.path.join(OUT, "Textures")
SENTINEL = os.path.join(SRC, "build_done.json")
BLEND = os.path.join(SRC, "stylized_world_master.blend")
BUILD_INFO = os.path.join(SRC, "build_info.json")
sys.path.insert(0, SRC)

UP = Vector((0, 0, 1))
LOG = []


def log(*a):
    s = " ".join(str(x) for x in a)
    LOG.append(s)
    print("[SMGEN]", s, flush=True)


def clamp(x, a=0.0, b=1.0):
    return a if x < a else (b if x > b else x)


def sstep(e0, e1, x):
    t = clamp((x - e0) / (e1 - e0))
    return t * t * (3 - 2 * t)


def lerp(a, b, t):
    return a + (b - a) * t


# ============================================================== mesh builder
class MB:
    """Accumulates triangles with per-vertex custom normal, RGBA colour and UV."""

    def __init__(self):
        self.v, self.n, self.c, self.uv, self.f, self.m = [], [], [], [], [], []

    def add(self, p, n, c, uv):
        n = Vector(n)
        if n.length < 1e-9:
            n = Vector((0, 0, 1))
        self.v.append(tuple(p))
        self.n.append(tuple(n.normalized()))
        self.c.append(tuple(c))
        self.uv.append(tuple(uv))
        return len(self.v) - 1

    def tri(self, a, b, c, mat):
        if a == b or b == c or a == c:
            return
        self.f.append((a, b, c))
        self.m.append(mat)

    def quad(self, a, b, c, d, mat):
        self.tri(a, b, c, mat)
        self.tri(a, c, d, mat)

    def extend(self, o, mat_override=None):
        off = len(self.v)
        self.v += o.v
        self.n += o.n
        self.c += o.c
        self.uv += o.uv
        self.f += [(a + off, b + off, c + off) for a, b, c in o.f]
        self.m += [mat_override if mat_override is not None else mm for mm in o.m]

    def tris(self):
        return len(self.f)

    def build(self, name, mats):
        me = bpy.data.meshes.new(name)
        me.from_pydata(self.v, [], self.f)
        me.update()
        nl = len(me.loops)
        lv = np.zeros(nl, dtype=np.int32)
        me.loops.foreach_get("vertex_index", lv)
        uvl = me.uv_layers.new(name="UVMap")
        uvl.data.foreach_set("uv", np.asarray(self.uv, dtype=np.float32)[lv].ravel())
        ca = me.color_attributes.new(name="Col", type='FLOAT_COLOR', domain='POINT')
        ca.data.foreach_set("color", np.asarray(self.c, dtype=np.float32).ravel())
        try:
            me.color_attributes.active_color = ca
        except Exception:
            pass
        try:
            me.color_attributes.render_color_index = me.color_attributes.active_color_index
        except Exception:
            pass
        for m in mats:
            me.materials.append(m)
        me.polygons.foreach_set("material_index", np.asarray(self.m, dtype=np.int32))
        try:
            me.shade_smooth()
        except Exception:
            me.polygons.foreach_set("use_smooth", np.ones(len(self.f), dtype=bool))
        me.normals_split_custom_set_from_vertices(self.n)
        me.update()
        return me


# ============================================================== geometry helpers
def catmull(ctrl, per_seg):
    ctrl = [Vector(c) for c in ctrl]
    P = [ctrl[0] + (ctrl[0] - ctrl[1])] + ctrl + [ctrl[-1] + (ctrl[-1] - ctrl[-2])]
    pts = []
    for i in range(1, len(P) - 2):
        p0, p1, p2, p3 = P[i - 1], P[i], P[i + 1], P[i + 2]
        for k in range(per_seg):
            t = k / per_seg
            t2, t3 = t * t, t * t * t
            pts.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2
                              + (-p0 + 3 * p1 - 3 * p2 + p3) * t3))
    pts.append(ctrl[-1].copy())
    return pts


def frames_along(pts):
    n = len(pts)
    tang = []
    for i in range(n):
        if i == 0:
            t = pts[1] - pts[0]
        elif i == n - 1:
            t = pts[-1] - pts[-2]
        else:
            t = pts[i + 1] - pts[i - 1]
        tang.append(t.normalized())
    ref = UP if abs(tang[0].z) < 0.9 else Vector((1, 0, 0))
    nrm = tang[0].cross(ref).normalized()
    fr = []
    for i in range(n):
        if i > 0:
            q = tang[i - 1].rotation_difference(tang[i])
            nrm = q @ nrm
            nrm = (nrm - tang[i] * nrm.dot(tang[i])).normalized()
        fr.append((tang[i], nrm, tang[i].cross(nrm)))
    return fr


def tube(mb, pts, radii, sides, mat, color_fn, u_rep=1.0, v_scale=1.0, cap=True, radial_mod=None, v0=0.0):
    fr = frames_along(pts)
    rows = []
    vacc = v0
    n = len(pts)
    for i in range(n):
        if i > 0:
            vacc += (pts[i] - pts[i - 1]).length * v_scale
        t, nr, bn = fr[i]
        row = []
        for j in range(sides + 1):
            a = 2 * math.pi * j / sides
            d = nr * math.cos(a) + bn * math.sin(a)
            r = radii[i] * (radial_mod(pts[i], i / (n - 1), a) if radial_mod else 1.0)
            p = pts[i] + d * r
            row.append(mb.add(p, d, color_fn(p, i / (n - 1)), (j / sides * u_rep, vacc)))
        rows.append(row)
    for i in range(n - 1):
        for j in range(sides):
            mb.quad(rows[i][j], rows[i][j + 1], rows[i + 1][j + 1], rows[i + 1][j], mat)
    if cap:
        t = fr[-1][0]
        tip = pts[-1] + t * radii[-1] * 0.9
        ti = mb.add(tip, t, color_fn(tip, 1.0), (0.5 * u_rep, vacc + 0.05))
        for j in range(sides):
            mb.tri(rows[-1][j], rows[-1][j + 1], ti, mat)
    return rows


def ellipsoid(mb, center, radii, mat, color, segs=12, rings=8, rot=None, th_max=math.pi, normal_fn=None):
    rot = rot or Matrix.Identity(3)
    center = Vector(center)
    rx, ry, rz = radii
    grid = []
    for i in range(rings + 1):
        th = th_max * i / rings
        row = []
        for j in range(segs + 1):
            ph = 2 * math.pi * j / segs
            d = Vector((math.sin(th) * math.cos(ph), math.sin(th) * math.sin(ph), math.cos(th)))
            p = center + rot @ Vector((d.x * rx, d.y * ry, d.z * rz))
            nn = rot @ Vector((d.x / rx, d.y / ry, d.z / rz))
            if normal_fn:
                nn = normal_fn(p, nn)
            col = color(p) if callable(color) else color
            row.append(mb.add(p, nn, col, (j / segs, 1 - i / rings)))
        grid.append(row)
    for i in range(rings):
        for j in range(segs):
            a, b, c, d = grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]
            if i == 0:
                mb.tri(a, b, c, mat)
            elif i == rings - 1 and th_max >= math.pi - 1e-6:
                mb.tri(a, b, d, mat)
            else:
                mb.quad(a, b, c, d, mat)
    return grid


def strip_surface(mb, rows, normals, mat, color, uvs, double=False):
    """rows: list of rows, each a list of points (left->right). normals: same shape.
    Faces wound so that (right-dir) x (row-advance-dir) ... caller passes points such that
    front faces follow the provided normals; we auto-orient each quad by its normal."""
    ids = []
    for r, row in enumerate(rows):
        ids.append([mb.add(p, normals[r][k], color(p) if callable(color) else color, uvs[r][k])
                    for k, p in enumerate(row)])
    back = None
    if double:
        back = []
        for r, row in enumerate(rows):
            back.append([mb.add(p, -Vector(normals[r][k]), color(p) if callable(color) else color, uvs[r][k])
                         for k, p in enumerate(row)])
    for r in range(len(rows) - 1):
        for k in range(len(rows[r]) - 1):
            a, b, c, d = ids[r][k], ids[r][k + 1], ids[r + 1][k + 1], ids[r + 1][k]
            pa, pb, pc = Vector(mb.v[a]), Vector(mb.v[b]), Vector(mb.v[c])
            fn = (pb - pa).cross(Vector(mb.v[d]) - pa)
            ref = Vector(mb.n[a]) + Vector(mb.n[c])
            flip = fn.dot(ref) < 0
            if flip:
                mb.quad(a, d, c, b, mat)
            else:
                mb.quad(a, b, c, d, mat)
            if double:
                A, B, C, D = back[r][k], back[r][k + 1], back[r + 1][k + 1], back[r + 1][k]
                if flip:
                    mb.quad(A, B, C, D, mat)
                else:
                    mb.quad(A, D, C, B, mat)
    return ids


def orient_tri(mb, a, b, c, mat, ref):
    pa, pb, pc = Vector(mb.v[a]), Vector(mb.v[b]), Vector(mb.v[c])
    if (pb - pa).cross(pc - pa).dot(Vector(ref)) < 0:
        mb.tri(a, c, b, mat)
    else:
        mb.tri(a, b, c, mat)


def basis_from(axis):
    axis = Vector(axis).normalized()
    ref = Vector((0, 0, 1)) if abs(axis.z) < 0.95 else Vector((1, 0, 0))
    e1 = axis.cross(ref).normalized()
    e2 = axis.cross(e1).normalized()
    return axis, e1, e2


def blossom(mb, center, axis, n_petals, plen, pwid, cup, mat_petal, mat_center, colfn,
            center_r=None, pointed=0.0, double=True, rot0=0.0, center_dome=0.4):
    a, e1, e2 = basis_from(axis)
    center = Vector(center)
    cr = center_r if center_r is not None else plen * 0.28
    for k in range(n_petals):
        ang = rot0 + 2 * math.pi * k / n_petals
        dk = e1 * math.cos(ang) + e2 * math.sin(ang)
        pk = a.cross(dk).normalized()
        base = center + dk * cr * 0.55
        rows, nrms, uvs = [], [], []
        prof = [(0.0, 0.18), (0.45, 1.0), (0.85, 0.92), (1.0 + pointed * 0.25, 0.35 - pointed * 0.3)]
        for t, w in prof:
            c = base + dk * plen * t + a * (cup * plen * t * t)
            hw = pwid * 0.5 * max(w, 0.04)
            curl = a * (cup * 0.25 * plen)
            row = [c - pk * hw + curl * 0.3, c, c + pk * hw + curl * 0.3]
            nn = (a - dk * cup * 1.2 * t).normalized()
            rows.append(row)
            nrms.append([nn, nn, nn])
            uvs.append([(0, t), (0.5, t), (1, t)])
        strip_surface(mb, rows, nrms, mat_petal, colfn, uvs, double=double)
    # dome centre
    ring = []
    nseg = 7
    top = mb.add(center + a * cr * center_dome, a, colfn(center), (0.5, 0.5))
    for k in range(nseg):
        ang = 2 * math.pi * k / nseg
        d = e1 * math.cos(ang) + e2 * math.sin(ang)
        ring.append(mb.add(center + d * cr, (d * 0.6 + a).normalized(), colfn(center), (0.5 + 0.5 * math.cos(ang), 0.5 + 0.5 * math.sin(ang))))
    for k in range(nseg):
        orient_tri(mb, ring[k], ring[(k + 1) % nseg], top, mat_center, a)
    under = mb.add(center - a * cr * 0.5, -a, colfn(center), (0.5, 0.5))
    for k in range(nseg):
        orient_tri(mb, ring[k], ring[(k + 1) % nseg], under, mat_center, -a)


# ============================================================== materials
IMAGES = {}
MATS = {}


def load_img(fname):
    if fname in IMAGES:
        return IMAGES[fname]
    img = bpy.data.images.load(os.path.join(TEX, fname), check_existing=True)
    IMAGES[fname] = img
    return img


def make_mat(name, color, image=None, use_alpha=False, emission=None, emission_strength=0.0,
             rough=0.85, metallic=0.0, alpha=1.0, blend=False):
    m = bpy.data.materials.new(name)
    m.diffuse_color = (color[0], color[1], color[2], alpha)
    try:
        if m.node_tree is None:
            m.use_nodes = True
    except Exception:
        pass
    nt = m.node_tree
    if nt is not None:
        bsdf = next((n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'), None)
        outn = next((n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL'), None)
        if bsdf is None:
            bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
        if outn is None:
            outn = nt.nodes.new("ShaderNodeOutputMaterial")
        if not outn.inputs["Surface"].is_linked:
            nt.links.new(bsdf.outputs[0], outn.inputs["Surface"])
        bsdf.inputs["Base Color"].default_value = (color[0], color[1], color[2], 1)
        bsdf.inputs["Roughness"].default_value = rough
        bsdf.inputs["Metallic"].default_value = metallic
        if alpha < 1.0:
            bsdf.inputs["Alpha"].default_value = alpha
        if emission is not None:
            for key in ("Emission Color", "Emission"):
                if key in bsdf.inputs:
                    bsdf.inputs[key].default_value = (emission[0], emission[1], emission[2], 1)
                    break
            if "Emission Strength" in bsdf.inputs:
                bsdf.inputs["Emission Strength"].default_value = emission_strength
        if image is not None:
            tex = nt.nodes.new("ShaderNodeTexImage")
            tex.image = load_img(image)
            tex.location = (-400, 200)
            nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
            if use_alpha:
                nt.links.new(tex.outputs["Alpha"], bsdf.inputs["Alpha"])
    for attr, val in (("surface_render_method", 'BLENDED' if blend else 'DITHERED'),
                      ("blend_method", 'BLEND' if blend else ('CLIP' if use_alpha else 'OPAQUE'))):
        try:
            setattr(m, attr, val)
        except Exception:
            pass
    try:
        m.use_backface_culling = not (use_alpha or blend)
    except Exception:
        pass
    MATS[name] = m
    return m


def build_materials():
    make_mat("M_Bark", (0.46, 0.33, 0.24), image="Tex_SM_Bark.png", rough=0.95)
    make_mat("M_Canopy", (0.52, 0.76, 0.38), image="Tex_SM_LeafCluster.png", use_alpha=True, rough=0.9)
    make_mat("M_Canopy_Conifer", (0.30, 0.52, 0.32), image="Tex_SM_PineNeedle.png", use_alpha=True, rough=0.9)
    make_mat("M_Grass", (0.42, 0.74, 0.30), rough=0.9)
    make_mat("M_FlowerStem", (0.27, 0.56, 0.23), rough=0.9)
    make_mat("M_Petal_Blue", (0.14, 0.30, 0.86), rough=0.7)
    make_mat("M_Petal_Red", (0.90, 0.13, 0.10), rough=0.7)
    make_mat("M_Petal_White", (0.97, 0.97, 0.93), rough=0.7)
    make_mat("M_Petal_Yellow", (1.00, 0.80, 0.12), rough=0.5)
    make_mat("M_FlowerCenter", (0.98, 0.76, 0.20), rough=0.8)
    make_mat("M_FlowerCenter_Dark", (0.10, 0.08, 0.09), rough=0.8)
    make_mat("M_StaffWood", (0.55, 0.38, 0.24), image="Tex_SM_Bark.png", rough=0.7)
    make_mat("M_StaffCrystal", (0.45, 0.95, 1.00), emission=(0.35, 0.95, 1.0), emission_strength=2.5,
             rough=0.05, alpha=0.65, blend=True)
    make_mat("M_StaffGold", (1.00, 0.78, 0.34), metallic=1.0, rough=0.3)
    make_mat("M_FairySkin", (1.00, 0.88, 0.79), rough=0.7)
    make_mat("M_FairyHair", (0.80, 0.55, 0.70), rough=0.6)
    make_mat("M_FairyEye", (0.12, 0.22, 0.30), rough=0.2)
    make_mat("M_FairyDress", (0.38, 0.74, 0.55), rough=0.8)
    make_mat("M_FairyPetal", (0.99, 0.72, 0.84), rough=0.7)
    make_mat("M_FairyWing", (0.85, 0.95, 1.00), image="Tex_SM_FairyWing.png", use_alpha=True,
             emission=(0.7, 0.9, 1.0), emission_strength=0.8, blend=True)
    make_mat("M_FairyGlow", (1.00, 0.97, 0.80), emission=(1.0, 0.95, 0.7), emission_strength=3.0)
    make_mat("M_LanternWood", (0.42, 0.29, 0.19), image="Tex_SM_Bark.png", rough=0.85)
    make_mat("M_LanternMetal", (0.30, 0.27, 0.24), metallic=0.8, rough=0.45)
    make_mat("M_LanternPaper", (1.00, 0.86, 0.60), emission=(1.0, 0.75, 0.40), emission_strength=1.2,
             alpha=0.85, blend=True)
    make_mat("M_LanternGlow", (1.00, 0.86, 0.55), emission=(1.0, 0.80, 0.45), emission_strength=6.0)
    make_mat("M_LotusPetal", (1.00, 0.84, 0.90), emission=(1.0, 0.7, 0.8), emission_strength=0.6, rough=0.6)
    make_mat("M_LotusPad", (0.30, 0.58, 0.36), rough=0.8)


# ============================================================== scene helpers
ASSETS = {}   # name -> dict(objects=[...], info={...})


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


def register(asset, objs, info, x_offset):
    """Store asset; offset root along X in the master .blend for a tidy layout (export resets)."""
    ASSETS[asset] = {"objects": objs, "info": info, "x_offset": x_offset}


# ============================================================== normals transfer
def make_canopy_proxy(lobes, voxel):
    bm = bmesh.new()
    for (c, rx, ry, rz) in lobes:
        m = Matrix.Translation(c) @ Matrix.Diagonal((rx * 1.06, ry * 1.06, rz * 1.06, 1.0))
        bmesh.ops.create_uvsphere(bm, u_segments=24, v_segments=14, radius=1.0, matrix=m)
    me = bpy.data.meshes.new("NormalProxy_src")
    bm.to_mesh(me)
    bm.free()
    coll = get_coll("_Scratch")
    obj = bpy.data.objects.new("NormalProxy", me)
    coll.objects.link(obj)
    rm = obj.modifiers.new("Remesh", 'REMESH')
    rm.mode = 'VOXEL'
    rm.voxel_size = voxel
    sm = obj.modifiers.new("Smooth", 'SMOOTH')
    sm.factor = 1.0
    sm.iterations = 14
    dg = bpy.context.evaluated_depsgraph_get()
    dg.update()
    ev = obj.evaluated_get(dg)
    me2 = bpy.data.meshes.new_from_object(ev)
    obj.modifiers.clear()
    obj.data = me2
    try:
        me2.shade_smooth()
    except Exception:
        pass
    bpy.data.meshes.remove(me)
    return obj


def datatransfer_normals(cmb, proxy):
    me = bpy.data.meshes.new("tmp_canopy")
    me.from_pydata(cmb.v, [], cmb.f)
    me.update()
    try:
        me.shade_smooth()
    except Exception:
        pass
    obj = bpy.data.objects.new("tmp_canopy", me)
    get_coll("_Scratch").objects.link(obj)
    mod = obj.modifiers.new("NormalTransfer", 'DATA_TRANSFER')
    mod.object = proxy
    mod.use_loop_data = True
    mod.data_types_loops = {'CUSTOM_NORMAL'}
    mod.loop_mapping = 'POLYINTERP_NEAREST'
    mod.mix_mode = 'REPLACE'
    mod.mix_factor = 1.0
    dg = bpy.context.evaluated_depsgraph_get()
    dg.update()
    ev = obj.evaluated_get(dg)
    m2 = ev.to_mesh()
    nl = len(m2.loops)
    cn = np.zeros(nl * 3, dtype=np.float32)
    m2.corner_normals.foreach_get("vector", cn)
    lv = np.zeros(nl, dtype=np.int32)
    m2.loops.foreach_get("vertex_index", lv)
    ev.to_mesh_clear()
    acc = np.zeros((len(cmb.v), 3))
    np.add.at(acc, lv, cn.reshape(-1, 3))
    ln = np.linalg.norm(acc, axis=1, keepdims=True)
    acc = acc / np.maximum(ln, 1e-9)
    bpy.data.objects.remove(obj)
    bpy.data.meshes.remove(me)
    return acc


def metaball_normal(p, lobes):
    g = Vector((0, 0, 0))
    for (c, rx, ry, rz) in lobes:
        d = p - c
        q = Vector((d.x / rx, d.y / ry, d.z / rz))
        w = math.exp(-2.2 * q.length_squared)
        g += Vector((q.x / rx, q.y / ry, q.z / rz)) * w
    if g.length < 1e-9:
        return (p - lobes[0][0]).normalized()
    return g.normalized()


# ============================================================== broadleaf trees
def trunk_color(H):
    def f(p, t):
        z = p.z
        ao = 0.30 if z < 0 else clamp(0.42 + 0.45 * z / H, 0.28, 0.9)
        wind = clamp(0.16 * max(z, 0) / H, 0, 1)
        return (ao, wind, clamp(z / H), 1.0)
    return f


def branch_color(H, w0, w1):
    def f(p, t):
        return (clamp(0.45 + 0.35 * p.z / H, 0.28, 0.9), lerp(w0, w1, t), clamp(p.z / H), 1.0)
    return f


def point_on_path(pts, frac):
    idx = frac * (len(pts) - 1)
    i = min(int(idx), len(pts) - 2)
    return pts[i].lerp(pts[i + 1], idx - i)


def build_broadleaf(name, seed, style, H, crown_r, n_lobes, card_size, trunk_r, target_tris,
                    sink=0.6, hero=False, x_offset=0.0):
    rng = random.Random(seed)
    mb = MB()
    lean = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), 0)).normalized() * crown_r * (0.10 if not hero else 0.05)
    # ---------------------------------------------------------------- lobes
    lobes = []
    crz = crown_r * 0.78
    if hero:
        tiers = [(0.50, 7, 0.70, 0.40), (0.66, 6, 0.50, 0.42), (0.80, 4, 0.26, 0.40)]
        for (hf, cnt, dfrac, rfrac) in tiers:
            off = rng.uniform(0, 6.28)
            for k in range(cnt):
                ph = off + 2 * math.pi * k / cnt + rng.uniform(-0.25, 0.25)
                d = crown_r * dfrac * rng.uniform(0.9, 1.1)
                r = crown_r * rfrac * rng.uniform(0.9, 1.12)
                c = Vector((math.cos(ph) * d, math.sin(ph) * d, H * hf + rng.uniform(-0.4, 0.4))) + lean
                lobes.append([c, r, r * rng.uniform(0.9, 1.05), r * 0.72])
        lobes.append([Vector((0, 0, H * 0.86)) + lean, crown_r * 0.36, crown_r * 0.36, crown_r * 0.28])
    else:
        top_r = crown_r * rng.uniform(0.52, 0.6)
        lobes.append([Vector((0, 0, 0)), top_r, top_r * rng.uniform(0.92, 1.05), top_r * 0.84])
        off = rng.uniform(0, 6.28)
        ring = n_lobes - 1
        for k in range(ring):
            ph = off + 2 * math.pi * k / ring + rng.uniform(-0.3, 0.3)
            if style == "tall":
                d = crown_r * rng.uniform(0.38, 0.46)
                dz = rng.uniform(-0.9, 0.1) * crz
            elif style == "wide":
                d = crown_r * rng.uniform(0.55, 0.68)
                dz = rng.uniform(-0.45, -0.1) * crz
            else:
                d = crown_r * rng.uniform(0.45, 0.55)
                dz = rng.uniform(-0.55, 0.0) * crz
            r = crown_r * rng.uniform(0.44, 0.56)
            lobes.append([Vector((math.cos(ph) * d, math.sin(ph) * d, dz)), r, r * rng.uniform(0.9, 1.08), r * rng.uniform(0.72, 0.86)])
        if style == "tall":
            lobes[0][0].z += crz * 0.35
        top = max(l[0].z + l[3] for l in lobes)
        for l in lobes:
            l[0] = l[0] + Vector((0, 0, H - top)) + lean
    lobes = [(l[0], l[1], l[2], l[3]) for l in lobes]
    crown_bottom = min(l[0].z - l[3] for l in lobes)
    crown_top = max(l[0].z + l[3] for l in lobes)
    crown_c = Vector((lean.x, lean.y, (crown_bottom + crown_top) * 0.5))

    # ---------------------------------------------------------------- trunk
    trunk_top_z = lerp(crown_bottom, crown_c.z, 0.75)
    nctrl = 6 if hero else 5
    ctrl = []
    for i in range(nctrl):
        t = i / (nctrl - 1)
        z = lerp(-sink, trunk_top_z, t)
        wob = (crown_r * 0.06) * math.sin(t * 3.3 + seed) if 0 < i < nctrl - 1 else 0
        side = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), 0)) * wob
        ctrl.append(Vector((lean.x * t * t, lean.y * t * t, z)) + side)
    ctrl[0] = Vector((0, 0, -sink))
    ctrl[1].xy = (0, 0) if not hero else ctrl[1].xy
    tpts = catmull(ctrl, 4 if hero else 3)
    sides = 12 if hero else 9
    flare_h = 2.4 if hero else 0.9
    tr = []
    for p in tpts:
        t = clamp((p.z + sink) / (trunk_top_z + sink))
        r = trunk_r * (1 - 0.58 * t)
        zz = max(p.z, 0)
        r *= 1 + (0.9 if hero else 0.45) * (1 - clamp(zz / flare_h)) ** 2
        tr.append(r)
    nb = 6 if hero else 5
    ph0 = rng.uniform(0, 6.28)

    def buttress(p, t, a):
        w = (1 - clamp(max(p.z, 0) / flare_h)) ** 2
        return 1 + (0.55 if hero else 0.32) * max(0.0, math.cos(nb * a + ph0)) ** 3 * w

    tcol = trunk_color(H)
    tube(mb, tpts, tr, sides, 0, tcol, u_rep=2.0, v_scale=1.0 / (2 * math.pi * trunk_r) * 2.0,
         cap=True, radial_mod=buttress)

    # ---------------------------------------------------------------- roots (hero)
    if hero:
        for k in range(nb):
            a = ph0 / nb * 0 + (2 * math.pi * k / nb) - ph0 / nb
            # align roots with buttress peaks: cos(nb*a+ph0)=1 -> a = -ph0/nb + 2pi k/nb
            dirv = Vector((math.cos(a), math.sin(a), 0))
            L = rng.uniform(3.0, 4.2)
            rc = [dirv * trunk_r * 0.9 + Vector((0, 0, 1.1)),
                  dirv * (trunk_r * 1.5 + L * 0.35) + Vector((0, 0, 0.35)),
                  dirv * (trunk_r * 1.5 + L * 0.75) + Vector((rng.uniform(-.3, .3), rng.uniform(-.3, .3), -0.15)),
                  dirv * (trunk_r * 1.5 + L) + Vector((0, 0, -sink))]
            rp = catmull(rc, 3)
            rr = [lerp(trunk_r * 0.55, trunk_r * 0.10, i / (len(rp) - 1)) for i in range(len(rp))]
            tube(mb, rp, rr, 8, 0, tcol, u_rep=1.0, v_scale=0.5, cap=True)

    # ---------------------------------------------------------------- branches
    bcount = 0
    for li, (c, rx, ry, rz) in enumerate(lobes):
        if not hero and li == 0 and style != "wide":
            continue
        frac = rng.uniform(0.55, 0.85) if not hero else lerp(0.45, 0.92, clamp((c.z - crown_bottom) / (crown_top - crown_bottom)))
        start = point_on_path(tpts, frac)
        if start.z > c.z - rz * 0.2:
            start = point_on_path(tpts, 0.6)
        tgt = c.lerp(Vector((crown_c.x, crown_c.y, c.z)), 0.25) + Vector((0, 0, -rz * 0.15))
        midp = start.lerp(tgt, 0.5) + Vector((0, 0, (tgt - start).length * (0.10 if hero else 0.16)))
        if hero:
            midp = start.lerp(tgt, 0.55) + Vector((0, 0, -(tgt - start).length * 0.05))
            midp += Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), 0)) * 0.6
        bp = catmull([start, midp, tgt], 3 if hero else 2)
        r0 = trunk_r * (1 - 0.58 * frac) * (0.62 if hero else 0.55)
        br = [lerp(r0, r0 * 0.25, i / (len(bp) - 1)) for i in range(len(bp))]
        tube(mb, bp, br, 7 if hero else 6, 0, branch_color(H, 0.12, 0.40), u_rep=1.0, v_scale=0.6, cap=True)
        bcount += 1
        if hero:
            # secondary sweeping twigs
            for s in range(1):
                st = point_on_path(bp, rng.uniform(0.5, 0.8))
                dirv = (tgt - start).normalized()
                sidev = dirv.cross(UP).normalized() * (1 if rng.random() < 0.5 else -1)
                e = st + sidev * rz * 0.55 + dirv * rz * 0.3 + Vector((0, 0, rz * 0.25))
                sp = catmull([st, st.lerp(e, 0.5) + Vector((0, 0, 0.2)), e], 2)
                sr = [lerp(r0 * 0.35, r0 * 0.08, i / (len(sp) - 1)) for i in range(len(sp))]
                tube(mb, sp, sr, 5, 0, branch_color(H, 0.3, 0.6), u_rep=1.0, v_scale=0.6, cap=True)
                bcount += 1
    wood_tris = mb.tris()

    # ---------------------------------------------------------------- leaf cards
    n_cards = max(200, (target_tris - wood_tris) // 2)
    areas = [r1 * r2 + r2 * r3 + r1 * r3 for (_, r1, r2, r3) in lobes]
    tot = sum(areas)
    cmb = MB()
    card_info = []
    for li, (c, rx, ry, rz) in enumerate(lobes):
        cnt = int(round(n_cards * areas[li] / tot))
        made = 0
        tries = 0
        while made < cnt and tries < cnt * 30:
            tries += 1
            d = Vector((rng.gauss(0, 1), rng.gauss(0, 1), rng.gauss(0, 1)))
            if d.length < 1e-6:
                continue
            d.normalize()
            if d.z < -0.55 and rng.random() < 0.65:
                continue
            depth = rng.uniform(0.74, 1.0)
            p = c + Vector((d.x * rx, d.y * ry, d.z * rz)) * depth
            hidden = False
            for lj, (c2, a2, b2, c2z) in enumerate(lobes):
                if lj == li:
                    continue
                q = p - c2
                if (q.x / a2) ** 2 + (q.y / b2) ** 2 + (q.z / c2z) ** 2 < 0.62:
                    hidden = True
                    break
            if hidden:
                continue
            ns = Vector(((p - c).x / rx ** 2, (p - c).y / ry ** 2, (p - c).z / rz ** 2)).normalized()
            rnd = Vector((rng.gauss(0, 1), rng.gauss(0, 1), rng.gauss(0, 1))).normalized()
            ncard = (ns * 0.62 + rnd * 0.38 + UP * 0.12).normalized()
            vup = UP - ncard * UP.dot(ncard)
            if vup.length < 0.2:
                vup = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), 0)) - ncard * 0.0
                vup = vup - ncard * vup.dot(ncard)
            vup.normalize()
            rot = Matrix.Rotation(rng.uniform(-0.45, 0.45), 3, ncard)
            t2 = (rot @ vup).normalized()
            t1 = t2.cross(ncard).normalized()
            s = card_size * rng.uniform(0.78, 1.22) * 0.5
            corners = [p - t1 * s - t2 * s, p + t1 * s - t2 * s, p + t1 * s + t2 * s, p - t1 * s + t2 * s]
            uvs = [(0, 0), (1, 0), (1, 1), (0, 1)]
            if rng.random() < 0.5:
                uvs = [(1, 0), (0, 0), (0, 1), (1, 1)]
            ids = []
            for k in range(4):
                q = corners[k]
                dq = q - c
                ratio = math.sqrt((dq.x / rx) ** 2 + (dq.y / ry) ** 2 + (dq.z / rz) ** 2)
                hrel = clamp((q.z - crown_bottom) / max(crown_top - crown_bottom, 1e-3))
                hd = clamp((q.xy - crown_c.xy).length / crown_r)
                ao = 0.28 + 0.72 * clamp(0.45 * sstep(0.55, 1.12, ratio) + 0.33 * hrel + 0.22 * hd)
                wind = clamp(0.30 + 0.45 * hd + 0.25 * sstep(0.7, 1.15, ratio))
                col = (ao, wind, clamp(q.z / H), 1.0)
                ids.append(cmb.add(q, ncard, col, uvs[k]))
            cmb.quad(ids[0], ids[1], ids[2], ids[3], 1)
            made += 1
    # ---------------------------------------------------------------- normal transfer
    method = "DataTransfer_CUSTOM_NORMAL_from_smoothed_voxel_proxy"
    try:
        proxy = make_canopy_proxy(lobes, voxel=max(0.10, crown_r * 0.05))
        nrm = datatransfer_normals(cmb, proxy)
        analytic = np.array([tuple(metaball_normal(Vector(v), lobes)) for v in cmb.v])
        agree = float(np.mean(np.sum(nrm * analytic, axis=1)))
        facen = np.array([tuple(Vector(n)) for n in cmb.n])
        same_as_face = float(np.mean(np.sum(nrm * facen, axis=1)))
        log(name, "transfer agree(metaball)=%.3f same_as_card=%.3f" % (agree, same_as_face))
        if agree < 0.55 or same_as_face > 0.97:
            raise RuntimeError("transfer result implausible")
        nrm = nrm * 0.85 + analytic * 0.15
        nrm /= np.linalg.norm(nrm, axis=1, keepdims=True)
        cmb.n = [tuple(x) for x in nrm]
        mesh_p = proxy.data
        bpy.data.objects.remove(proxy)
        bpy.data.meshes.remove(mesh_p)
    except Exception as e:
        log(name, "DataTransfer fallback -> metaball analytic:", repr(e))
        method = "analytic_metaball_spherical"
        cmb.n = [tuple(metaball_normal(Vector(v), lobes)) for v in cmb.v]
    mb.extend(cmb)
    coll = get_coll(name)
    me = mb.build(name, [MATS["M_Bark"], MATS["M_Canopy"]])
    o = new_obj(name, me, coll)
    info = {"kind": "tree_broadleaf" if not hero else "tree_hero", "height": H, "lobes": len(lobes),
            "leaf_cards": len(cmb.f) // 2, "wood_tris": wood_tris, "branches": bcount,
            "root_sink": -sink, "canopy_normal_method": method}
    register(name, [o], info, x_offset)
    log(name, "tris", mb.tris(), info)
    return o


# ============================================================== conifers
def build_conifer(name, seed, H, base_r, tiers, fronds, trunk_r, sink=0.6, x_offset=0.0):
    rng = random.Random(seed)
    mb = MB()
    lean = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), 0)) * 0.15
    ctrl = [Vector((0, 0, -sink)), Vector((0, 0, H * 0.25)),
            Vector((lean.x * 0.5, lean.y * 0.5, H * 0.6)), Vector((lean.x, lean.y, H * 0.985))]
    tp = catmull(ctrl, 3)
    tr = []
    for p in tp:
        t = clamp((p.z + sink) / (H + sink))
        r = lerp(trunk_r, trunk_r * 0.12, t ** 0.9) * (1 + 0.35 * (1 - clamp(max(p.z, 0) / 0.7)) ** 2)
        tr.append(r)

    def butt(p, t, a):
        w = (1 - clamp(max(p.z, 0) / 0.6)) ** 2
        return 1 + 0.25 * max(0.0, math.cos(5 * a)) ** 3 * w

    tube(mb, tp, tr, 8, 0, trunk_color(H), u_rep=2.0, v_scale=1.0 / (2 * math.pi * trunk_r) * 2.0,
         cap=False, radial_mod=butt)
    wood = mb.tris()

    def axis_at(z):
        return point_on_path(tp, clamp((z + sink) / (H * 0.985 + sink)))

    def cone_normal(p):
        a = axis_at(p.z)
        hv = Vector((p.x - a.x, p.y - a.y, 0))
        r = hv.length
        if r < 1e-4:
            return UP.copy()
        n = hv / r + UP * 0.62
        n = n.normalized()
        w = clamp(r / 0.35)
        return UP.lerp(n, w).normalized()

    cmb = MB()
    z0, z1 = H * 0.18, H * 0.78
    nfr = 0

    def frond(origin, dirh, L, W, lift, droop, tier_r):
        nonlocal nfr
        dirh = dirh.normalized()
        side = UP.cross(dirh).normalized()
        rows = []
        for i in range(4):
            t = i / 3
            s = origin + dirh * (L * t) + UP * (L * (lift * t - droop * t * t))
            tang = (dirh + UP * (lift - 2 * droop * t)).normalized()
            fn = side.cross(tang).normalized()
            if fn.z < 0:
                fn = -fn
            w = W * (0.55 + 0.45 * math.sin(math.pi * min(1.0, t * 0.9 + 0.1)))
            rows.append((s - side * w - fn * w * 0.35, s, s + side * w - fn * w * 0.35, t))
        ids = []
        for (l, s, r, t) in rows:
            row = []
            for k, q in enumerate((l, s, r)):
                hd = (q.xy - axis_at(q.z).xy).length
                ao = 0.28 + 0.72 * clamp(0.55 * clamp(hd / max(tier_r, 0.3)) + 0.45 * clamp(q.z / H))
                wind = clamp(t * (0.45 + 0.55 * clamp(q.z / H)) + 0.1 * t)
                row.append(cmb.add(q, cone_normal(q), (ao, wind, clamp(q.z / H), 1.0), (k * 0.5, t)))
            ids.append(row)
        for i in range(3):
            l0, s0, r0 = ids[i]
            l1, s1, r1 = ids[i + 1]
            cmb.quad(s0, l0, l1, s1, 1)
            cmb.quad(r0, s0, s1, r1, 1)
        nfr += 1

    for i in range(tiers):
        f = i / max(tiers - 1, 1)
        z = lerp(z0, z1, f) + rng.uniform(-0.12, 0.12)
        R = base_r * (1 - 0.62 * f) * rng.uniform(0.92, 1.08)
        spacing = (z1 - z0) / max(tiers - 1, 1)
        # each tier = drooping jagged skirt made of 4 stacked frond rings (long -> short)
        for ring, (zoff, lfac, cfac, lift, droop) in enumerate(((0.0, 1.0, 1.0, 0.05, 0.62),
                                                                (0.30, 0.80, 0.75, 0.12, 0.62),
                                                                (0.58, 0.62, 0.55, 0.25, 0.66),
                                                                (0.84, 0.44, 0.42, 0.40, 0.70))):
            n = max(5, int(round(fronds * (1 - 0.40 * f) * cfac)))
            off = rng.uniform(0, 6.28)
            zz = z + spacing * zoff
            a = axis_at(zz)
            for k in range(n):
                ph = off + 2 * math.pi * k / n + rng.uniform(-0.15, 0.15)
                d = Vector((math.cos(ph), math.sin(ph), 0))
                L = R * lfac * rng.uniform(0.88, 1.08)
                frond(Vector((a.x, a.y, zz)) + d * tr[0] * 0.25, d, L, L * 0.40, lift, droop, R)
    # crown leader: short, near-vertical fronds forming a soft pointed tip
    at = axis_at(H * 0.86)
    for k in range(5):
        ph = 2 * math.pi * k / 5 + rng.uniform(-0.2, 0.2)
        d = Vector((math.cos(ph), math.sin(ph), 0))
        L = H * 0.075
        frond(Vector((at.x, at.y, H * 0.86)), d, L, L * 0.40, 3.2, 0.9, base_r * 0.25)
    for k in range(5):
        ph = 2 * math.pi * k / 5 + 0.6
        d = Vector((math.cos(ph), math.sin(ph), 0))
        L = H * 0.11
        frond(Vector((at.x, at.y, H * 0.82)), d, L, L * 0.40, 0.6, 0.8, base_r * 0.25)
    mb.extend(cmb)
    coll = get_coll(name)
    me = mb.build(name, [MATS["M_Bark"], MATS["M_Canopy_Conifer"]])
    o = new_obj(name, me, coll)
    info = {"kind": "tree_conifer", "height": H, "tiers": tiers, "fronds": nfr, "wood_tris": wood,
            "root_sink": -sink, "canopy_normal_method": "analytic_outward_tilted_cone(+0.62 up)"}
    register(name, [o], info, x_offset)
    log(name, "tris", mb.tris(), info)
    return o


# ============================================================== grass
def grass_blade(mb, rng, root, dirh, h, W, lean, var, mat=0, z_top_scale=1.0):
    dirh = dirh.normalized()
    side = UP.cross(dirh).normalized()
    widths = [0.38, 1.0, 0.72]
    ts = [0.0, 1 / 3, 2 / 3, 1.0]
    nrm = (UP * 0.9 + dirh * 0.40).normalized()
    rows = []
    for i, t in enumerate(ts):
        c = root + dirh * (lean * h * t * t) + UP * (h * t * (1 - 0.18 * lean * t))
        tang = (dirh * (2 * lean * t) + UP * (1 - 0.36 * lean * t)).normalized()
        fwd = side.cross(tang).normalized()  # faces outward (dirh-ish)
        if fwd.dot(dirh) < 0:
            fwd = -fwd
        col = (0.35 + 0.65 * sstep(0.0, 0.7, t), t, var, 1.0)
        if i < 3:
            w = W * widths[i]
            L = mb.add(c - side * w, nrm, col, (0.0, t))
            M = mb.add(c + fwd * w * 0.28, nrm, col, (0.5, t))
            R = mb.add(c + side * w, nrm, col, (1.0, t))
            rows.append((L, M, R))
        else:
            rows.append(mb.add(c, nrm, col, (0.5, 1.0)))
    for i in range(2):
        L0, M0, R0 = rows[i]
        L1, M1, R1 = rows[i + 1]
        mb.quad(M0, M1, L1, L0, mat)
        mb.quad(R0, R1, M1, M0, mat)
    L2, M2, R2 = rows[2]
    tip = rows[3]
    mb.tri(M2, tip, L2, mat)
    mb.tri(R2, tip, M2, mat)


def build_grass(name, seed, n_blades, target_h, spread, W, x_offset=0.0):
    rng = random.Random(seed)
    mb = MB()
    for b in range(n_blades):
        a = rng.uniform(0, 2 * math.pi)
        rr = spread * math.sqrt(rng.random()) * 0.5
        root = Vector((math.cos(a) * rr, math.sin(a) * rr, -0.03))
        out = Vector((math.cos(a), math.sin(a), 0)) if rr > 0.01 else Vector((1, 0, 0))
        jitter = rng.uniform(-0.9, 0.9)
        dirh = Matrix.Rotation(jitter, 3, UP) @ out
        h = target_h * (1.0 if b == 0 else rng.uniform(0.62, 0.98))
        grass_blade(mb, rng, root, dirh, h, W * rng.uniform(0.8, 1.2), rng.uniform(0.22, 0.62), rng.random())
    zmax = max(v[2] for v in mb.v)
    s = target_h / zmax
    mb.v = [(v[0], v[1], (v[2] + 0.03) * s - 0.03) for v in mb.v]
    coll = get_coll(name)
    me = mb.build(name, [MATS["M_Grass"]])
    o = new_obj(name, me, coll)
    info = {"kind": "grass", "blades": n_blades, "height": target_h, "segments_per_blade": 3}
    register(name, [o], info, x_offset)
    log(name, "tris", mb.tris())
    return o


# ============================================================== flowers
FLOWER_KINDS = {
    "Blue":   dict(mat="M_Petal_Blue", center="M_FlowerCenter", plen=0.052, pwid=0.040, cup=0.25, pointed=0.6, H=0.72),
    "Red":    dict(mat="M_Petal_Red", center="M_FlowerCenter_Dark", plen=0.062, pwid=0.064, cup=0.55, pointed=0.0, H=0.72),
    "White":  dict(mat="M_Petal_White", center="M_FlowerCenter", plen=0.060, pwid=0.030, cup=0.10, pointed=0.2, H=0.68),
    "Yellow": dict(mat="M_Petal_Yellow", center="M_FlowerCenter", plen=0.045, pwid=0.044, cup=0.65, pointed=0.0, H=0.64),
}


def build_flower(kind, seed, x_offset=0.0):
    name = "SM_Flower_" + kind
    k = FLOWER_KINDS[kind]
    rng = random.Random(seed)
    mb = MB()
    H = k["H"]
    bend = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), 0)).normalized()
    ctrl = [Vector((0, 0, -0.03)), Vector((0, 0, H * 0.35)) + bend * 0.02,
            Vector((0, 0, H * 0.72)) + bend * 0.06, Vector((0, 0, H)) + bend * 0.10]
    sp = catmull(ctrl, 2)
    var = rng.random()

    def scol(p, t=None):
        g = clamp((p.z + 0.03) / (H + 0.03))
        return (0.35 + 0.65 * sstep(0, 0.6, g), g, var, 1.0)

    tube(mb, sp, [lerp(0.0062, 0.0036, i / (len(sp) - 1)) for i in range(len(sp))], 5, 0,
         lambda p, t: scol(p), u_rep=1, v_scale=1, cap=False)
    # leaves
    for li, zf in enumerate((0.16, 0.30)):
        root = point_on_path(sp, zf)
        d = Matrix.Rotation(rng.uniform(0, 6.28), 3, UP) @ Vector((1, 0, 0))
        tmp = MB()
        grass_blade(tmp, rng, root, d, 0.15 - li * 0.03, 0.016, 0.8, var)
        # override colours with height-based contract
        tmp.c = [scol(Vector(v)) for v in tmp.v]
        mb.extend(tmp, mat_override=0)
    fr = frames_along(sp)
    axis = (fr[-1][0] * 0.6 + UP * 0.4 + bend * 0.25).normalized()
    head = sp[-1] + fr[-1][0] * 0.004
    blossom(mb, head, axis, 5, k["plen"], k["pwid"], k["cup"], 1, 2, scol,
            pointed=k["pointed"], rot0=rng.uniform(0, 6.28))
    # side blossoms (cluster)
    for s in range(2):
        st = point_on_path(sp, 0.86 - s * 0.08)
        dirs = Matrix.Rotation(rng.uniform(0, 6.28), 3, UP) @ Vector((1, 0, 0))
        e = st + dirs * 0.06 + UP * (0.05 - s * 0.012)
        pp = catmull([st, st.lerp(e, 0.5) + UP * 0.02, e], 2)
        tube(mb, pp, [0.0028, 0.0024, 0.0021, 0.0019, 0.0018], 3, 0, lambda p, t: scol(p), cap=False)
        ax = (dirs * 0.5 + UP).normalized()
        sc = 0.72 - s * 0.12
        blossom(mb, e, ax, 5, k["plen"] * sc, k["pwid"] * sc, k["cup"], 1, 2, scol,
                pointed=k["pointed"], rot0=rng.uniform(0, 6.28))
    coll = get_coll(name)
    me = mb.build(name, [MATS["M_FlowerStem"], MATS[k["mat"]], MATS[k["center"]]])
    o = new_obj(name, me, coll)
    info = {"kind": "flower", "color": kind, "height": H, "blossoms": 3}
    register(name, [o], info, x_offset)
    log(name, "tris", mb.tris())
    return o


# ============================================================== staff
WHITE = (1.0, 1.0, 1.0, 1.0)


def build_staff(x_offset=0.0):
    name = "SM_ResonanceStaff"
    mb = MB()
    wc = lambda p, t=None: WHITE
    bottom, top = -0.48, 0.80
    ctrl = [Vector((0, 0, bottom)), Vector((0.012, 0, -0.1)), Vector((0, 0.0, 0.30)),
            Vector((-0.02, 0.008, 0.58)), Vector((0.0, 0.0, top))]
    sp = catmull(ctrl, 6)
    rad = []
    for p in sp:
        t = (p.z - bottom) / (top - bottom)
        r = lerp(0.017, 0.022, t)
        r *= 1 + 0.18 * math.exp(-((p.z - 0.0) / 0.09) ** 2)  # grip swell
        r *= 1 + 0.05 * math.sin(t * 40)  # gentle carved knots
        rad.append(r)
    tube(mb, sp, rad, 8, 0, wc, u_rep=1, v_scale=2.0, cap=True)
    # bottom ferrule cap
    tube(mb, [Vector((0, 0, bottom - 0.02)), Vector((0, 0, bottom + 0.03))], [0.016, 0.019], 8, 2, wc, cap=False)
    # gold grip bands
    for zc in (-0.10, 0.10, 0.70):
        p0 = point_on_path(sp, (zc - bottom) / (top - bottom))
        tube(mb, [p0 - UP * 0.012, p0 + UP * 0.012], [0.025, 0.025], 10, 2, wc, cap=False)
    # carved wooden tulip-cup (5 petal-scalloped rim) cradling the floating crystal
    crystal_c = Vector((0, 0, 0.97))
    prof = [(0.775, 0.021), (0.80, 0.023), (0.83, 0.030), (0.855, 0.040), (0.875, 0.048), (0.895, 0.052), (0.91, 0.050)]
    cup_pts = [Vector((0, 0, z)) for z, _ in prof]
    cup_r = [r for _, r in prof]

    def tulip(p, t, a):
        return 1 + 0.30 * t * t * max(0.0, math.cos(5 * a + 0.3)) ** 2

    rows = tube(mb, cup_pts, cup_r, 20, 0, wc, u_rep=1, v_scale=2.0, cap=False, radial_mod=tulip)
    inner = mb.add(Vector((0, 0, 0.87)), UP, WHITE, (0.5, 0.5))
    for j in range(20):
        orient_tri(mb, rows[-1][j], rows[-1][j + 1], inner, 0, UP)
    # crystal (elongated hexagonal bipyramid, faceted normals via split verts), floating above the shaft
    ch, cr = 0.095, 0.038
    topv, botv = crystal_c + UP * ch, crystal_c - UP * ch * 0.75
    ring = [crystal_c + Vector((math.cos(a) * cr, math.sin(a) * cr, 0)) for a in [2 * math.pi * i / 6 for i in range(6)]]
    for i in range(6):
        a, b = ring[i], ring[(i + 1) % 6]
        for apex in (topv, botv):
            n = (a - apex).cross(b - apex)
            ref = ((a + b) * 0.5 - crystal_c)
            if n.dot(ref) < 0:
                n = -n
            ids = [mb.add(apex, n, WHITE, (0.5, 1)), mb.add(a, n, WHITE, (0, 0)), mb.add(b, n, WHITE, (1, 0))]
            orient_tri(mb, ids[0], ids[1], ids[2], 1, n)
    # golden petal halo (thin torus + 10 outward-blooming petals)
    R = 0.072
    tor = [crystal_c + Vector((math.cos(a) * R, math.sin(a) * R, 0.006 * math.sin(5 * a)))
           for a in [2 * math.pi * i / 30 for i in range(31)]]
    tube(mb, tor, [0.0042] * 31, 6, 2, wc, cap=False)
    for k in range(10):
        a = 2 * math.pi * k / 10
        d = Vector((math.cos(a), math.sin(a), 0))
        pc = crystal_c + d * R
        tng = Vector((-d.y, d.x, 0))
        dirp = (d * 0.8 + UP * 0.6).normalized()
        ax = dirp.cross(tng).normalized()
        if ax.z < 0:
            ax = -ax
        rows, nr, uv = [], [], []
        for t, w in ((0.0, 0.005), (0.4, 0.016), (0.8, 0.013), (1.0, 0.002)):
            c = pc + dirp * 0.05 * t + ax * 0.008 * t * t
            rows.append([c - tng * w + ax * w * 0.3, c, c + tng * w + ax * w * 0.3])
            nr.append([ax, ax, ax])
            uv.append([(0, t), (0.5, t), (1, t)])
        strip_surface(mb, rows, nr, 2, WHITE, uv, double=True)
    coll = get_coll(name)
    me = mb.build(name, [MATS["M_StaffWood"], MATS["M_StaffCrystal"], MATS["M_StaffGold"]])
    o = new_obj(name, me, coll)
    # NOTE: no FBX empties (bake_space_transform mis-converts empties); crystal centre documented in info.
    info = {"kind": "prop_staff", "length_m": round(crystal_c.z + ch - (bottom - 0.02), 3),
            "grip_pivot": "origin (Unity Y=0)", "crystal_center_unity": [0.0, round(crystal_c.z, 3), 0.0]}
    register(name, [o], info, x_offset)
    log(name, "tris", mb.tris())
    return o


# ============================================================== fairy
def build_fairy(x_offset=0.0):
    name = "SM_FlowerFairy"
    mb = MB()
    M_SKIN, M_HAIR, M_EYE, M_DRESS, M_PETAL, M_GLOW = 0, 1, 2, 3, 4, 5
    W = WHITE
    # head + hair
    ellipsoid(mb, (0, 0, 0.28), (0.115, 0.108, 0.12), M_SKIN, W, segs=18, rings=12)
    ellipsoid(mb, (0, 0.022, 0.305), (0.124, 0.118, 0.118), M_HAIR, W, segs=18, rings=12)
    for i in range(5):  # bangs tufts
        x = (i - 2) * 0.038
        rot = Matrix.Rotation(-0.35 * (i - 2) * 0.5, 3, 'Y') @ Matrix.Rotation(0.5, 3, 'X')
        ellipsoid(mb, (x, -0.085 + abs(i - 2) * 0.008, 0.355 - abs(i - 2) * 0.012), (0.03, 0.022, 0.045),
                  M_HAIR, W, segs=8, rings=6, rot=rot)
    for s in (-1, 1):  # side locks + back bun
        ellipsoid(mb, (s * 0.112, 0.01, 0.22), (0.032, 0.034, 0.085), M_HAIR, W, segs=8, rings=6,
                  rot=Matrix.Rotation(s * 0.18, 3, 'Y'))
    ellipsoid(mb, (0, 0.115, 0.33), (0.055, 0.045, 0.055), M_HAIR, W, segs=10, rings=7)
    # eyes + highlights + blush-free cute face
    for s in (-1, 1):
        ellipsoid(mb, (s * 0.043, -0.099, 0.268), (0.021, 0.010, 0.030), M_EYE, W, segs=10, rings=6)
        ellipsoid(mb, (s * 0.037, -0.108, 0.281), (0.0065, 0.004, 0.0075), M_GLOW, W, segs=6, rings=4)
    # neck + bodice
    tube(mb, [Vector((0, 0, 0.15)), Vector((0, 0, 0.19))], [0.022, 0.02], 8, M_SKIN, lambda p, t: W, cap=False)
    bp = [Vector((0, 0, z)) for z in (-0.01, 0.04, 0.09, 0.13, 0.165)]
    tube(mb, bp, [0.050, 0.056, 0.050, 0.042, 0.026], 10, M_DRESS, lambda p, t: W, cap=True)
    # arms + hands
    for s in (-1, 1):
        ap = catmull([Vector((s * 0.040, 0, 0.152)), Vector((s * 0.082, -0.005, 0.10)),
                      Vector((s * 0.100, -0.030, 0.035))], 2)
        tube(mb, ap, [0.015, 0.013, 0.012, 0.011, 0.010], 6, M_SKIN, lambda p, t: W, cap=False)
        ellipsoid(mb, ap[-1] + Vector((0, -0.004, -0.012)), (0.016, 0.014, 0.018), M_SKIN, W, segs=8, rings=6)
        # puff sleeve petal
        ellipsoid(mb, (s * 0.048, 0.0, 0.150), (0.026, 0.026, 0.020), M_PETAL, W, segs=8, rings=6)
    # legs + petal shoes
    for s in (-1, 1):
        lp = [Vector((s * 0.024, 0, -0.03)), Vector((s * 0.028, 0, -0.14)), Vector((s * 0.030, -0.005, -0.235))]
        tube(mb, lp, [0.014, 0.011, 0.009], 6, M_SKIN, lambda p, t: W, cap=False)
        ellipsoid(mb, (s * 0.030, -0.012, -0.245), (0.016, 0.026, 0.013), M_PETAL, W, segs=8, rings=6)
    # petal dress: two layers
    for layer, (n, rtop, rbot, ztop, zbot, mat, ph0) in enumerate((
            (6, 0.050, 0.120, 0.035, -0.170, M_DRESS, 0.26),
            (7, 0.052, 0.150, 0.045, -0.135, M_PETAL, 0.0))):
        for k in range(n):
            a = ph0 + 2 * math.pi * k / n
            d = Vector((math.cos(a), math.sin(a), 0))
            tg = Vector((-d.y, d.x, 0))
            rows, nr, uv = [], [], []
            for t, w in ((0.0, 0.020), (0.35, 0.050), (0.7, 0.062), (1.0, 0.030)):
                r = lerp(rtop, rbot, t ** 0.8)
                z = lerp(ztop, zbot, t)
                c = d * r + Vector((0, 0, z))
                outn = (d * 0.8 + UP * 0.35).normalized()
                rows.append([c - tg * w + d * 0.006, c, c + tg * w + d * 0.006])
                nr.append([outn, outn, outn])
                uv.append([(0, t), (0.5, t), (1, t)])
            strip_surface(mb, rows, nr, mat, W, uv, double=True)
    # blossom crown
    for k in range(5):
        a = math.radians(-90 + (k - 2) * 32)
        p = Vector((math.cos(a) * 0.085, math.sin(a) * 0.085 + 0.02, 0.375 - abs(k - 2) * 0.012))
        ax = (Vector((p.x, p.y - 0.02, 0)).normalized() * 0.6 + UP).normalized()
        blossom(mb, p, ax, 5, 0.026, 0.022, 0.35, M_PETAL, M_GLOW, lambda q: W, rot0=k)
    coll = get_coll(name)
    mats = [MATS[m] for m in ("M_FairySkin", "M_FairyHair", "M_FairyEye", "M_FairyDress", "M_FairyPetal", "M_FairyGlow")]
    me = mb.build("FlowerFairy", mats)
    body = new_obj("FlowerFairy", me, coll)
    # ---- wings: separate objects pivoted at the shoulders (Blender +X = character left, +Y = back)
    import sm_textures
    ru, rv = sm_textures.WING_ROOT_UV
    WW, WH = 0.48, 0.66
    wings = []
    for side, wname in ((1, "Wing_L"), (-1, "Wing_R")):
        wmb = MB()
        nu, nv = 5, 6
        grid_f, grid_b = [], []
        for i in range(nv + 1):
            v = i / nv
            rf, rb = [], []
            for j in range(nu + 1):
                u = j / nu
                x = (u - ru) * WW
                z = (v - rv) * WH
                y = 0.06 * (max(x, 0) / WW) ** 2 + 0.02 * (z / WH)
                p = Vector((side * x, y, z))
                nf = Vector((0, -1, 0.0))
                col = (1.0, 1.0, 1.0, 1.0)
                rf.append(wmb.add(p, nf, col, (u, v)))
                rb.append(wmb.add(p, -nf, col, (u, v)))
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
        wme = wmb.build(wname, [MATS["M_FairyWing"]])
        wo = new_obj(wname, wme, coll, parent=body, loc=(side * 0.05, 0.06, 0.155))
        wings.append(wo)
    info = {"kind": "companion_fairy", "height": 0.65, "pivots": {"Wing_L": [0.05, 0.06, 0.155], "Wing_R": [-0.05, 0.06, 0.155]},
            "wing_flap_axis": "Unity local Y (wing plane = local XY, rest rotation identity)"}
    register(name, [body] + wings, info, x_offset)
    log(name, "tris body", mb.tris())
    return body


# ============================================================== hanging lantern
def build_hanging_lantern(x_offset=0.0):
    name = "SM_HangingLantern"
    W = WHITE
    wc = lambda p, t=None: W
    mb = MB()
    M_WOOD, M_METAL = 0, 1
    # post (8-sided, slightly tapered, sunk 0.4 m)
    pp = [Vector((0, 0, z)) for z in (-0.40, 0.0, 0.8, 1.6, 2.35, 2.55)]
    tube(mb, pp, [0.085, 0.082, 0.076, 0.070, 0.064, 0.060], 8, M_WOOD, wc, u_rep=1, v_scale=0.8, cap=True)
    tube(mb, [Vector((0, 0, -0.05)), Vector((0, 0, 0.12))], [0.13, 0.115], 8, M_WOOD, wc, cap=False)  # base collar
    # curved cantilever arm toward -Y (Unity +Z) with scroll tip
    hook = Vector((0, -0.86, 2.36))
    arm = catmull([Vector((0, 0.02, 2.30)), Vector((0, -0.30, 2.46)), Vector((0, -0.70, 2.48)),
                   Vector((0, -0.95, 2.42)), Vector((0, -1.02, 2.32)), Vector((0, -0.96, 2.26))], 3)
    tube(mb, arm, [lerp(0.045, 0.018, i / (len(arm) - 1)) for i in range(len(arm))], 7, M_WOOD, wc,
         u_rep=1, v_scale=0.8, cap=True)
    brace = catmull([Vector((0, -0.02, 1.85)), Vector((0, -0.22, 2.12)), Vector((0, -0.44, 2.45))], 3)
    tube(mb, brace, [0.030] * len(brace), 6, M_WOOD, wc, cap=True)
    # hook ring at the pivot
    ring = [hook + Vector((0, math.cos(a) * 0.025, 0.035 + math.sin(a) * 0.025)) for a in [2 * math.pi * i / 12 for i in range(13)]]
    tube(mb, ring, [0.005] * 13, 5, M_METAL, wc, cap=False)
    coll = get_coll(name)
    post = new_obj("LanternPost", mb.build("LanternPost", [MATS["M_LanternWood"], MATS["M_LanternMetal"]]), coll)

    # ---- LanternPivot: origin exactly at the hook; everything hangs below (local coords)
    lm = MB()
    L_WOOD, L_METAL, L_PAPER, L_GLOW = 0, 1, 2, 3
    tube(lm, [Vector((0, 0, 0.01)), Vector((0, 0, -0.17))], [0.004, 0.004], 5, L_METAL, wc, cap=False)  # chain rod
    tube(lm, [Vector((0, 0, 0.012)) + Vector((0, math.cos(a) * 0.018, math.sin(a) * 0.018)) for a in
              [2 * math.pi * i / 10 for i in range(11)]], [0.004] * 11, 5, L_METAL, wc, cap=False)
    top_z, bot_z, hw = -0.19, -0.53, 0.11
    # roof (4-sided pyramid with overhang) – wood
    apex = Vector((0, 0, -0.15))
    eaves = [Vector((sx * 0.15, sy * 0.15, top_z - 0.01)) for sx, sy in ((1, 1), (-1, 1), (-1, -1), (1, -1))]
    for i in range(4):
        a, b = eaves[i], eaves[(i + 1) % 4]
        n = (a - apex).cross(b - apex)
        if n.z < 0:
            n = -n
        ids = [lm.add(apex, n, W, (0.5, 1)), lm.add(a, n, W, (0, 0)), lm.add(b, n, W, (1, 0))]
        orient_tri(lm, ids[0], ids[1], ids[2], L_WOOD, n)
        ids2 = [lm.add(apex + Vector((0, 0, -0.02)), -n, W, (0.5, 1)), lm.add(a, -n, W, (0, 0)), lm.add(b, -n, W, (1, 0))]
        orient_tri(lm, ids2[0], ids2[1], ids2[2], L_WOOD, -n)
    # frame posts
    for sx, sy in ((1, 1), (-1, 1), (-1, -1), (1, -1)):
        tube(lm, [Vector((sx * hw, sy * hw, top_z)), Vector((sx * hw, sy * hw, bot_z))], [0.010, 0.010], 4, L_WOOD, wc, cap=False)
    # top/bottom frames (square rings)
    for z in (top_z, bot_z):
        sq = [Vector((sx * hw, sy * hw, z)) for sx, sy in ((1, 1), (-1, 1), (-1, -1), (1, -1), (1, 1))]
        tube(lm, sq, [0.012] * 5, 4, L_WOOD, wc, cap=False)
    # bottom plate
    bpz = bot_z - 0.012
    pts = [Vector((sx * hw, sy * hw, bpz)) for sx, sy in ((1, 1), (-1, 1), (-1, -1), (1, -1))]
    ids = [lm.add(p, (0, 0, -1), W, (0.5 + p.x, 0.5 + p.y)) for p in pts]
    orient_tri(lm, ids[0], ids[1], ids[2], L_WOOD, (0, 0, -1))
    orient_tri(lm, ids[0], ids[2], ids[3], L_WOOD, (0, 0, -1))
    # paper panels (slightly bulged, double-sided)
    inset = hw * 0.92
    for k, (ax, sgn) in enumerate(((0, 1), (1, 1), (0, -1), (1, -1))):
        rows, nr, uv = [], [], []
        for i in range(4):
            t = i / 3
            z = lerp(top_z, bot_z, t)
            bulge = 0.018 * math.sin(math.pi * t)
            row = []
            for j in range(3):
                s = (j - 1) * inset
                off = inset + bulge * (1 - abs(j - 1) * 0.6)
                p = Vector((sgn * off, s, z)) if ax == 0 else Vector((s, sgn * off, z))
                row.append(p)
            n = Vector((sgn, 0, 0)) if ax == 0 else Vector((0, sgn, 0))
            rows.append(row)
            nr.append([n, n, n])
            uv.append([(0, 1 - t), (0.5, 1 - t), (1, 1 - t)])
        strip_surface(lm, rows, nr, L_PAPER, W, uv, double=True)
    # glow core
    ellipsoid(lm, (0, 0, (top_z + bot_z) * 0.5), (0.045, 0.045, 0.065), L_GLOW, W, segs=10, rings=7)
    tube(lm, [Vector((0, 0, bot_z - 0.012)), Vector((0, 0, bot_z - 0.06))], [0.012, 0.003], 5, L_WOOD, wc, cap=True)  # tassel knob
    lme = lm.build("LanternPivot", [MATS[m] for m in ("M_LanternWood", "M_LanternMetal", "M_LanternPaper", "M_LanternGlow")])
    pivot = new_obj("LanternPivot", lme, coll, parent=post, loc=hook)
    info = {"kind": "prop_hanging_lantern", "pivots": {"LanternPivot": list(hook)},
            "glow_core_local_unity": [0.0, round((top_z + bot_z) * 0.5, 3), 0.0],
            "lantern_hang_length": round(-bot_z + 0.06, 3), "post_root_sink": -0.40}
    register(name, [post, pivot], info, x_offset)
    log(name, "tris post", mb.tris(), "pivot", lm.tris())
    return post


# ============================================================== lake float lantern
def build_lake_lantern(x_offset=0.0):
    name = "SM_LakeFloatLantern"
    W = WHITE
    mb = MB()
    M_PETAL, M_PAD, M_GLOW = 0, 1, 2
    # lily pad base (waterline at z=0, slightly submerged)
    ring_o, ring_i = [], []
    nseg = 20
    ctr_t = mb.add((0, 0, 0.018), (0, 0, 1), W, (0.5, 0.5))
    ctr_b = mb.add((0, 0, -0.035), (0, 0, -1), W, (0.5, 0.5))
    for k in range(nseg):
        a = 2 * math.pi * k / nseg
        r = 0.27 * (1 + 0.03 * math.sin(a * 5))
        p_top = Vector((math.cos(a) * r, math.sin(a) * r, 0.008))
        p_bot = Vector((math.cos(a) * r * 0.92, math.sin(a) * r * 0.92, -0.03))
        n_out = Vector((math.cos(a), math.sin(a), 0.4)).normalized()
        ring_o.append(mb.add(p_top, n_out, W, (0.5 + 0.5 * math.cos(a), 0.5 + 0.5 * math.sin(a))))
        ring_i.append(mb.add(p_bot, Vector((math.cos(a), math.sin(a), -0.6)).normalized(), W,
                             (0.5 + 0.45 * math.cos(a), 0.5 + 0.45 * math.sin(a))))
    for k in range(nseg):
        k2 = (k + 1) % nseg
        orient_tri(mb, ctr_t, ring_o[k], ring_o[k2], M_PAD, (0, 0, 1))
        orient_tri(mb, ctr_b, ring_i[k], ring_i[k2], M_PAD, (0, 0, -1))
        a, b, c, d = ring_o[k], ring_o[k2], ring_i[k2], ring_i[k]
        out = (Vector(mb.v[a]) + Vector(mb.v[b])).normalized()
        orient_tri(mb, a, b, c, M_PAD, out)
        orient_tri(mb, a, c, d, M_PAD, out)
    # lotus petals: outer (8, spread) + inner (8, upright) + core (5)
    for layer, (n, plen, pw, tilt, z0, rot0) in enumerate(((8, 0.20, 0.10, 0.55, 0.010, 0.0),
                                                           (8, 0.17, 0.085, 1.05, 0.020, math.pi / 8),
                                                           (5, 0.11, 0.06, 1.30, 0.030, 0.2))):
        for k in range(n):
            a = rot0 + 2 * math.pi * k / n
            d = Vector((math.cos(a), math.sin(a), 0))
            tg = Vector((-d.y, d.x, 0))
            dirp = (d * math.cos(tilt) + UP * math.sin(tilt)).normalized()
            inward = dirp.cross(tg).normalized()
            if inward.dot(UP) < 0:
                inward = -inward
            base = d * (0.035 + layer * 0.0) + UP * z0
            rows, nr, uv = [], [], []
            for t, w in ((0.0, 0.25), (0.35, 0.9), (0.7, 0.85), (0.92, 0.45), (1.0, 0.05)):
                c = base + dirp * plen * t + UP * (0.05 * plen * t * t) - d * (0.08 * plen * t * t)
                hw = pw * 0.5 * w
                cup = inward * (hw * 0.45)
                rows.append([c - tg * hw + cup, c, c + tg * hw + cup])
                nn = (inward * 0.7 + d * 0.3 + UP * 0.3).normalized()
                nr.append([nn, nn, nn])
                uv.append([(0, t), (0.5, t), (1, t)])
            strip_surface(mb, rows, nr, M_PETAL, W, uv, double=True)
    # glowing wish core (candle orb)
    tube(mb, [Vector((0, 0, 0.0)), Vector((0, 0, 0.06))], [0.03, 0.026], 10, M_GLOW, lambda p, t: W, cap=False)
    ellipsoid(mb, (0, 0, 0.085), (0.032, 0.032, 0.042), M_GLOW, W, segs=10, rings=7)
    coll = get_coll(name)
    me = mb.build(name, [MATS["M_LotusPetal"], MATS["M_LotusPad"], MATS["M_LanternGlow"]])
    o = new_obj(name, me, coll)
    info = {"kind": "prop_float_lantern", "waterline_pivot": "origin Y=0", "radius": 0.28}
    register(name, [o], info, x_offset)
    log(name, "tris", mb.tris())
    return o


# ============================================================== export
EXPORT_KW = dict(
    use_selection=True, object_types={'MESH'}, global_scale=1.0,
    apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
    axis_forward='-Z', axis_up='Y', bake_space_transform=True,
    use_mesh_modifiers=True, mesh_smooth_type='OFF', use_triangles=True, use_tspace=False,
    colors_type='LINEAR', prioritize_active_color=True, use_custom_props=False,
    add_leaf_bones=False, bake_anim=False, path_mode='RELATIVE', embed_textures=False,
    use_metadata=True,
)


def descendants(o):
    out = [o]
    for c in o.children:
        out += descendants(c)
    return out


def export_all():
    results = {}
    vl = bpy.context.view_layer
    for name, a in ASSETS.items():
        objs = a["objects"]
        root = objs[0]
        swap = name.startswith("SM_Conifer")
        mat_leaf, mat_pine = MATS["M_Canopy"], MATS["M_Canopy_Conifer"]
        if swap:
            mat_leaf.name = "M_Canopy__broadleaf_tmp"
            mat_pine.name = "M_Canopy"
        try:
            for o in bpy.data.objects:
                if o is not None and o.name in vl.objects:
                    o.select_set(False)
            root.location = (0, 0, 0)
            for o in descendants(root):
                o.select_set(True)
            vl.objects.active = root
            vl.update()
            path = os.path.join(OUT, name + ".fbx")
            bpy.ops.export_scene.fbx(filepath=path, **EXPORT_KW)
            results[name] = {"path": path, "bytes": os.path.getsize(path)}
        finally:
            if swap:
                mat_pine.name = "M_Canopy_Conifer"
                mat_leaf.name = "M_Canopy"
        root.location = (a["x_offset"], 0, 0)
    return results


def mesh_stats(o):
    me = o.data
    me.calc_loop_triangles()
    return len(me.loop_triangles)


# ============================================================== main
def clear_scene():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    for m in list(bpy.data.meshes):
        bpy.data.meshes.remove(m)
    for c in list(bpy.data.collections):
        bpy.data.collections.remove(c)
    for m in list(bpy.data.materials):
        bpy.data.materials.remove(m)
    sc = bpy.context.scene
    sc.unit_settings.system = 'METRIC'
    sc.unit_settings.scale_length = 1.0


def main(result):
    t0 = time.time()
    import importlib
    import sm_textures
    importlib.reload(sm_textures)
    os.makedirs(TEX, exist_ok=True)
    regen = os.environ.get("SM_REGEN_TEX", "1") == "1" or not all(
        os.path.exists(os.path.join(TEX, f)) for f in ("Tex_SM_LeafCluster.png", "Tex_SM_PineNeedle.png",
                                                        "Tex_SM_Bark.png", "Tex_SM_FairyWing.png"))
    result["textures"] = sm_textures.generate_all(TEX) if regen else "kept existing"
    log("textures done %.1fs" % (time.time() - t0))
    clear_scene()
    build_materials()
    x = 0.0
    build_broadleaf("SM_Broadleaf_A", 101, "round", 8.2, 3.5, 5, 1.6, 0.31, 2200, x_offset=x); x += 10
    build_broadleaf("SM_Broadleaf_B", 202, "tall", 9.6, 3.1, 6, 1.5, 0.29, 2400, x_offset=x); x += 10
    build_broadleaf("SM_Broadleaf_C", 303, "wide", 7.4, 4.0, 7, 1.65, 0.34, 2500, x_offset=x); x += 12
    build_broadleaf("SM_GreatTree_Hero", 404, "hero", 19.5, 8.6, 18, 2.8, 1.0, 8500, sink=1.0, hero=True, x_offset=x); x += 22
    build_conifer("SM_Conifer_A", 505, 11.0, 2.7, 5, 14, 0.26, x_offset=x); x += 8
    build_conifer("SM_Conifer_B", 606, 14.0, 3.1, 6, 13, 0.30, x_offset=x); x += 8
    build_conifer("SM_Conifer_C", 707, 8.5, 2.3, 4, 15, 0.22, x_offset=x); x += 8
    build_grass("SM_GrassClump_Tall", 808, 11, 1.05, 0.24, 0.030, x_offset=x); x += 2
    build_grass("SM_GrassClump_Lush", 909, 17, 0.82, 0.36, 0.036, x_offset=x); x += 2
    for i, kind in enumerate(("Blue", "Red", "White", "Yellow")):
        build_flower(kind, 1000 + i * 17, x_offset=x); x += 1
    build_staff(x_offset=x); x += 1.5
    build_fairy(x_offset=x); x += 1.5
    build_hanging_lantern(x_offset=x); x += 3
    build_lake_lantern(x_offset=x); x += 1.5
    # remove scratch
    sc = bpy.data.collections.get("_Scratch")
    if sc:
        for o in list(sc.objects):
            bpy.data.objects.remove(o)
        bpy.data.collections.remove(sc)
    log("geometry done %.1fs" % (time.time() - t0))
    result["exports"] = export_all()
    log("export done %.1fs" % (time.time() - t0))
    # source-side info for audit
    src = {}
    for name, a in ASSETS.items():
        objs = []
        for o in a["objects"]:
            d = {"name": o.name, "type": o.type, "parent": o.parent.name if o.parent else None}
            if o.type == 'MESH':
                d["tris"] = mesh_stats(o)
                d["materials"] = [m.name for m in o.data.materials]
                d["has_custom_normals"] = bool(o.data.has_custom_normals)
                d["color_attributes"] = [c.name for c in o.data.color_attributes]
            objs.append(d)
        src[name] = {"info": a["info"], "objects": objs}
    result["source"] = src
    for img in bpy.data.images:
        img.filepath = bpy.path.relpath(img.filepath) if False else img.filepath
    bpy.ops.wm.save_as_mainfile(filepath=BLEND, compress=True)
    result["blend"] = BLEND
    with open(BUILD_INFO, "w", encoding="utf-8") as f:
        json.dump(result, f, indent=1, default=str)
    log("saved %.1fs" % (time.time() - t0))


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
        result["counts"] = {"assets": len(ASSETS),
                            "fbx": len([f for f in os.listdir(OUT) if f.endswith(".fbx")]) if os.path.isdir(OUT) else 0}
        with open(SENTINEL, "w", encoding="utf-8") as f:
            json.dump({k: v for k, v in result.items() if k != "source"}, f, indent=1, default=str)
