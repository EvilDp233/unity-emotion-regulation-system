"""Re-import every exported FBX in Blender and write asset_audit.json (contract verification).

Run: blender-launcher.exe --background --factory-startup --python verify_fbx_audit.py
Sentinel: verify_done.json
"""
import bpy
import json
import math
import os
import time
import traceback

import numpy as np

ROOT = r"E:\Uni-Emo-Reg_Sys"
SRC = os.path.join(ROOT, "assets_src", "blender")
OUT = os.path.join(ROOT, "EmoRegUnity", "Assets", "_Project", "Art", "Models", "StylizedWorld")
TEX = os.path.join(OUT, "Textures")
SENTINEL = os.path.join(SRC, "verify_done.json")
AUDIT = os.path.join(SRC, "asset_audit.json")
BUILD_INFO = os.path.join(SRC, "build_info.json")

ASSETS = ["SM_Broadleaf_A", "SM_Broadleaf_B", "SM_Broadleaf_C", "SM_GreatTree_Hero",
          "SM_Conifer_A", "SM_Conifer_B", "SM_Conifer_C",
          "SM_GrassClump_Tall", "SM_GrassClump_Lush",
          "SM_Flower_Blue", "SM_Flower_Red", "SM_Flower_White", "SM_Flower_Yellow",
          "SM_ResonanceStaff", "SM_FlowerFairy", "SM_HangingLantern", "SM_LakeFloatLantern",
          "SK_SylvaTraveler", "SM_GlowMote", "SM_MemoryLantern", "SM_EchoPillar", "SM_ScenicStone",
          "SM_DawnValleyArch", "SM_DuskLakePavilionPier", "SM_RainForestShrine",
          "SM_FireflyGorgeGate", "SM_CentralPlazaRing"]
TEXTURES = ["Tex_SM_LeafCluster.png", "Tex_SM_PineNeedle.png", "Tex_SM_Bark.png", "Tex_SM_FairyWing.png"]

CONTRACT = {
    "SM_Broadleaf_A": dict(tris=(1400, 2800), mats=["M_Bark", "M_Canopy"], min_y=-0.6, R=(0.28, 1.0)),
    "SM_Broadleaf_B": dict(tris=(1400, 2800), mats=["M_Bark", "M_Canopy"], min_y=-0.6, R=(0.28, 1.0)),
    "SM_Broadleaf_C": dict(tris=(1400, 2800), mats=["M_Bark", "M_Canopy"], min_y=-0.6, R=(0.28, 1.0)),
    "SM_GreatTree_Hero": dict(tris=(4500, 9000), mats=["M_Bark", "M_Canopy"], min_y=-1.0, R=(0.28, 1.0), height=(16, 22)),
    "SM_Conifer_A": dict(tris=(1200, 2600), mats=["M_Bark", "M_Canopy"], min_y=-0.6, R=(0.28, 1.0)),
    "SM_Conifer_B": dict(tris=(1200, 2600), mats=["M_Bark", "M_Canopy"], min_y=-0.6, R=(0.28, 1.0)),
    "SM_Conifer_C": dict(tris=(1200, 2600), mats=["M_Bark", "M_Canopy"], min_y=-0.6, R=(0.28, 1.0)),
    "SM_GrassClump_Tall": dict(height=(0.85, 1.15), R=(0.35, 1.0), G=(0.0, 1.0)),
    "SM_GrassClump_Lush": dict(height=(0.65, 0.95), R=(0.35, 1.0), G=(0.0, 1.0)),
    "SM_Flower_Blue": dict(height=(0.60, 0.85), R=(0.35, 1.0)),
    "SM_Flower_Red": dict(height=(0.60, 0.85), R=(0.35, 1.0)),
    "SM_Flower_White": dict(height=(0.60, 0.85), R=(0.35, 1.0)),
    "SM_Flower_Yellow": dict(height=(0.60, 0.85), R=(0.35, 1.0)),
    "SM_ResonanceStaff": dict(mats=["M_StaffWood", "M_StaffCrystal", "M_StaffGold"], length=(1.50, 1.60)),
    "SM_FlowerFairy": dict(pivots=["Wing_L", "Wing_R"]),
    "SM_HangingLantern": dict(pivots=["LanternPivot"]),
    "SM_LakeFloatLantern": dict(),
    "SK_SylvaTraveler": dict(tris=(2500, 15000), height=(1.50, 1.85), pivots=["weapon_r"], bones=["hips", "spine", "chest", "head", "upperarm_l", "lowerarm_l", "hand_l", "upperarm_r", "lowerarm_r", "hand_r", "thigh_l", "calf_l", "thigh_r", "calf_r", "CloakBone01", "CloakBone02", "CloakBone03"]),
    "SM_GlowMote": dict(tris=(200, 3000)),
    "SM_MemoryLantern": dict(tris=(300, 4000), height=(1.8, 2.3)),
    "SM_EchoPillar": dict(tris=(300, 4000), height=(2.1, 2.8)),
    "SM_ScenicStone": dict(tris=(200, 3500), height=(0.5, 1.0)),
    "SM_DawnValleyArch": dict(tris=(800, 12000), height=(4.2, 5.6)),
    "SM_DuskLakePavilionPier": dict(tris=(500, 12000), height=(3.8, 5.2)),
    "SM_RainForestShrine": dict(tris=(500, 12000), height=(3.2, 4.5)),
    "SM_FireflyGorgeGate": dict(tris=(600, 12000), height=(4.2, 5.8)),
    "SM_CentralPlazaRing": dict(tris=(300, 8000)),
}


def to_unity(v):
    return [round(-v[0], 4), round(v[2], 4), round(-v[1], 4)]


def clear():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    for coll in (bpy.data.meshes, bpy.data.materials, bpy.data.images, bpy.data.actions):
        for d in list(coll):
            try:
                coll.remove(d)
            except Exception:
                pass


def import_kwargs():
    props = {p.identifier for p in bpy.ops.import_scene.fbx.get_rna_type().properties}
    kw = {}
    if "use_custom_normals" in props:
        kw["use_custom_normals"] = True
    if "colors_type" in props:
        kw["colors_type"] = 'LINEAR'
    if "use_image_search" in props:
        kw["use_image_search"] = False
    return kw


def mesh_audit(o):
    me = o.data
    me.calc_loop_triangles()
    tris = len(me.loop_triangles)
    nl = len(me.loops)
    d = {"tris": tris, "verts": len(me.vertices), "materials": [m.name if m else None for m in me.materials],
         "has_custom_normals": bool(me.has_custom_normals), "color_attributes": []}
    for ca in me.color_attributes:
        n = len(ca.data)
        arr = np.zeros(n * 4, dtype=np.float32)
        ca.data.foreach_get("color", arr)
        arr = arr.reshape(-1, 4)
        d["color_attributes"].append({
            "name": ca.name, "domain": ca.domain, "type": ca.data_type,
            "min": [round(float(x), 3) for x in arr.min(0)], "max": [round(float(x), 3) for x in arr.max(0)]})
    # custom-normal deviation vs flat face normals
    cn = np.zeros(nl * 3, dtype=np.float32)
    me.corner_normals.foreach_get("vector", cn)
    cn = cn.reshape(-1, 3)
    pn = np.zeros(len(me.polygons) * 3, dtype=np.float32)
    me.polygons.foreach_get("normal", pn)
    pn = pn.reshape(-1, 3)
    ls = np.zeros(len(me.polygons), dtype=np.int32)
    me.polygons.foreach_get("loop_start", ls)
    lt = np.zeros(len(me.polygons), dtype=np.int32)
    me.polygons.foreach_get("loop_total", lt)
    mi = np.zeros(len(me.polygons), dtype=np.int32)
    me.polygons.foreach_get("material_index", mi)
    poly_of_loop = np.repeat(np.arange(len(me.polygons)), lt)
    dots = np.clip(np.sum(cn * pn[poly_of_loop], axis=1), -1, 1)
    ang = np.degrees(np.arccos(dots))
    d["normal_dev_deg_mean"] = round(float(ang.mean()), 2)
    per_slot = {}
    for s in range(len(me.materials)):
        m = mi[poly_of_loop] == s
        if m.any():
            per_slot[d["materials"][s] or str(s)] = round(float(ang[m].mean()), 2)
    d["normal_dev_deg_by_material"] = per_slot
    # world bbox (Unity space)
    co = np.zeros(len(me.vertices) * 3, dtype=np.float32)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    mw = np.array(o.matrix_world)
    w = co @ mw[:3, :3].T + mw[:3, 3]
    u = np.stack([-w[:, 0], w[:, 2], -w[:, 1]], axis=1)
    return d, u


def audit_one(name, kw):
    clear()
    path = os.path.join(OUT, name + ".fbx")
    rec = {"file": os.path.relpath(path, os.path.join(ROOT, "EmoRegUnity")).replace("\\", "/"),
           "exists": os.path.exists(path), "bytes": os.path.getsize(path) if os.path.exists(path) else 0}
    if not rec["exists"] or rec["bytes"] < 1000:
        rec["valid"] = False
        return rec
    bpy.ops.import_scene.fbx(filepath=path, **kw)
    objs = []
    allu = []
    tri_total = 0
    mats = []
    hcn = []
    hvc = []
    rng_R = []
    for o in bpy.data.objects:
        od = {"name": o.name, "type": o.type, "parent": o.parent.name if o.parent else None,
              "world_pos_unity": to_unity(o.matrix_world.translation),
              "local_rot_euler_deg": [round(math.degrees(a), 2) for a in o.matrix_local.to_euler()],
              "scale": [round(s, 4) for s in o.matrix_world.to_scale()]}
        if o.type == 'MESH':
            md, u = mesh_audit(o)
            od.update(md)
            allu.append(u)
            tri_total += md["tris"]
            for m in md["materials"]:
                if m not in mats:
                    mats.append(m)
            hcn.append(md["has_custom_normals"])
            hvc.append(len(md["color_attributes"]) > 0)
            for ca in md["color_attributes"]:
                rng_R.append((ca["min"], ca["max"]))
        objs.append(od)
    U = np.concatenate(allu, 0)
    bmin, bmax = U.min(0), U.max(0)
    rec.update({
        "valid": True, "objects": objs, "triangles": tri_total, "material_slots": mats,
        "bbox_min_unity": [round(float(x), 3) for x in bmin], "bbox_max_unity": [round(float(x), 3) for x in bmax],
        "size_unity": [round(float(x), 3) for x in (bmax - bmin)],
        "has_custom_normals": all(hcn) and len(hcn) > 0, "has_vertex_colors": all(hvc) and len(hvc) > 0,
        "special_pivots": {}})
    names = {o.name: o for o in bpy.data.objects}
    for pv in ("Wing_L", "Wing_R", "LanternPivot", "CrystalAnchor", "LanternGlowAnchor"):
        if pv in names:
            o = names[pv]
            rec["special_pivots"][pv] = {"world_pos_unity": to_unity(o.matrix_world.translation),
                                         "parent": o.parent.name if o.parent else None,
                                         "local_rot_euler_deg": [round(math.degrees(a), 2) for a in o.matrix_local.to_euler()]}
    # contract checks
    c = CONTRACT.get(name, {})
    checks = {}
    if "tris" in c:
        checks["tri_budget"] = c["tris"][0] <= tri_total <= c["tris"][1]
    if "mats" in c:
        checks["material_slots"] = mats == c["mats"]
    if "min_y" in c:
        checks["root_sink"] = bmin[1] <= c["min_y"] + 0.02
    if "height" in c:
        checks["height"] = c["height"][0] <= bmax[1] <= c["height"][1]
    if "length" in c:
        checks["length"] = c["length"][0] <= (bmax[1] - bmin[1]) <= c["length"][1]
        checks["grip_pivot_at_origin"] = bmin[1] < 0 < bmax[1]
    if "R" in c and rng_R:
        mn = min(r[0][0] for r in rng_R)
        mx = max(r[1][0] for r in rng_R)
        checks["vc_R_range"] = (c["R"][0] - 0.02 <= mn) and (mx <= c["R"][1] + 0.01) and (mx - mn > 0.3)
        checks["vc_A_is_1"] = all(abs(r[0][3] - 1) < 0.01 and abs(r[1][3] - 1) < 0.01 for r in rng_R)
    if "G" in c and rng_R:
        checks["vc_G_root0_tip1"] = min(r[0][1] for r in rng_R) <= 0.02 and max(r[1][1] for r in rng_R) >= 0.98
    if "pivots" in c:
        checks["pivots_present"] = all(p in names for p in c["pivots"])
    if "bones" in c:
        bone_names = set()
        for o in bpy.data.objects:
            if o.type == 'ARMATURE' and o.data:
                bone_names.update(b.name for b in o.data.bones)
        rec["bones_count"] = len(bone_names)
        missing_bones = [bn for bn in c["bones"] if bn not in bone_names]
        rec["missing_bones"] = missing_bones
        checks["bones_present"] = len(missing_bones) == 0
    checks["custom_normals"] = rec["has_custom_normals"]
    checks["vertex_colors"] = rec["has_vertex_colors"]
    checks["unit_scale_1"] = all(all(abs(s - 1) < 1e-3 for s in o["scale"]) for o in objs)
    if name.startswith("SM_Broadleaf") or name.startswith("SM_GreatTree") or name.startswith("SM_Conifer"):
        dev = objs[0].get("normal_dev_deg_by_material", {}).get("M_Canopy", 0)
        checks["canopy_normals_soft_transferred(dev>15deg)"] = dev > 15
    rec["checks"] = {k: bool(v) for k, v in checks.items()}
    rec["all_checks_pass"] = bool(all(checks.values()))
    return rec


def main(res):
    kw = import_kwargs()
    res["import_kwargs"] = kw
    src = {}
    if os.path.exists(BUILD_INFO):
        with open(BUILD_INFO, encoding="utf-8") as f:
            src = json.load(f).get("source", {})
    audit = {
        "generated": time.strftime("%Y-%m-%d %H:%M:%S"), "blender": bpy.app.version_string,
        "coordinate_note": "bbox / positions are in Unity space (x=-bx, y=bz, z=-by), metres; FBX exported -Z forward, Y up, "
                           "apply_unit_scale, FBX_SCALE_ALL, bake_space_transform (identity root rotation in Unity).",
        "vertex_color_contract": {
            "trees": "R=inner->outer AO 0.28..1, G=wind sway 0..1, B=height gradient 0..1, A=1",
            "grass_flowers": "R=root AO 0.35..1, G=bend weight 0 root->1 tip, B=blade variation, A=1",
            "props": "RGBA=1 (white)"},
        "master_blend": os.path.join(SRC, "stylized_world_master.blend"),
        "textures": {}, "assets": {}}
    for t in TEXTURES:
        p = os.path.join(TEX, t)
        info = {"exists": os.path.exists(p), "bytes": os.path.getsize(p) if os.path.exists(p) else 0}
        if info["exists"]:
            img = bpy.data.images.load(p)
            info["size"] = list(img.size)
            info["channels"] = img.channels
            bpy.data.images.remove(img)
        audit["textures"][t] = info
    for name in ASSETS:
        try:
            rec = audit_one(name, kw)
        except Exception:
            rec = {"valid": False, "error": traceback.format_exc()}
        if name in src:
            rec["source_info"] = src[name].get("info")
        audit["assets"][name] = rec
        print("[AUDIT]", name, rec.get("triangles"), rec.get("all_checks_pass"), flush=True)
    audit["summary"] = {
        "fbx_count": sum(1 for r in audit["assets"].values() if r.get("valid")),
        "all_pass": all(r.get("all_checks_pass") for r in audit["assets"].values()),
        "failed": {n: [k for k, v in r.get("checks", {}).items() if not v] for n, r in audit["assets"].items()
                   if not r.get("all_checks_pass")},
        "tris": {n: r.get("triangles") for n, r in audit["assets"].items()}}
    with open(AUDIT, "w", encoding="utf-8") as f:
        json.dump(audit, f, indent=1, default=lambda o: o.item() if hasattr(o, "item") else str(o))
    res["summary"] = audit["summary"]


if __name__ == "__main__":
    res = {"ok": False, "version": bpy.app.version_string}
    try:
        if os.path.exists(SENTINEL):
            os.remove(SENTINEL)
        main(res)
        res["ok"] = True
    except Exception:
        res["error"] = traceback.format_exc()
    finally:
        with open(SENTINEL, "w", encoding="utf-8") as f:
            json.dump(res, f, indent=1)
