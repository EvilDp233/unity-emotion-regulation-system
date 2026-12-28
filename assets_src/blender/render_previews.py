"""Render quick preview images of every asset from the master .blend (for visual QA).
Run: blender-launcher.exe --background --python render_previews.py   (opens master blend itself)
Sentinel: previews/previews_done.json
"""
import bpy
import json
import math
import os
import traceback
from mathutils import Vector

SRC = r"E:\Uni-Emo-Reg_Sys\assets_src\blender"
PREV = os.path.join(SRC, "previews")
SENT = os.path.join(PREV, "previews_done.json")
MODE = os.environ.get("SM_PREVIEW_MODE", "TEXTURE")
ONLY = [s for s in os.environ.get("SM_PREVIEW_ONLY", "").split(",") if s]

res = {"ok": False, "done": []}
try:
    os.makedirs(PREV, exist_ok=True)
    if os.path.exists(SENT):
        os.remove(SENT)
    bpy.ops.wm.open_mainfile(filepath=os.path.join(SRC, "stylized_world_master.blend"))
    sc = bpy.context.scene
    engines = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items]
    res["engines"] = engines
    eng = os.environ.get("SM_ENGINE", "BLENDER_EEVEE" if "BLENDER_EEVEE" in engines else "BLENDER_EEVEE_NEXT")
    sc.render.engine = eng
    if eng == "CYCLES":
        sc.cycles.samples = 24
        sc.cycles.device = 'CPU'
    sc.render.resolution_x = 640
    sc.render.resolution_y = 640
    sc.render.film_transparent = False
    world = bpy.data.worlds.new("PrevWorld")
    sc.world = world
    world.color = (0.55, 0.68, 0.85)
    try:
        world.use_nodes = True
    except Exception:
        pass
    if world.node_tree:
        bg = next((n for n in world.node_tree.nodes if n.type == 'BACKGROUND'), None)
        if bg:
            bg.inputs[0].default_value = (0.55, 0.68, 0.88, 1)
            bg.inputs[1].default_value = 0.9
    sun_d = bpy.data.lights.new("Sun", 'SUN')
    sun_d.energy = 3.5
    sun = bpy.data.objects.new("Sun", sun_d)
    sc.collection.objects.link(sun)
    sun.rotation_euler = (math.radians(50), 0, math.radians(-40))
    cam_d = bpy.data.cameras.new("Cam")
    cam_d.lens = 50
    cam = bpy.data.objects.new("Cam", cam_d)
    sc.collection.objects.link(cam)
    sc.camera = cam
    colls = [c for c in bpy.data.collections if c.name.startswith("SM_")]
    if ONLY:
        colls = [c for c in colls if c.name in ONLY]
    for c in bpy.data.collections:
        c.hide_render = True
    for c in colls:
        for c2 in bpy.data.collections:
            c2.hide_render = c2 is not c
        pts = []
        for o in c.all_objects:
            if o.type == 'MESH':
                pts += [o.matrix_world @ Vector(b) for b in o.bound_box]
        mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
        mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
        ctr = (mn + mx) * 0.5
        rad = (mx - mn).length * 0.5
        dist = rad / math.tan(cam_d.angle * 0.5) * 1.05
        d = Vector((0.55, -1.0, 0.32)).normalized()
        cam.location = ctr + d * dist
        cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
        cam_d.clip_end = dist * 4
        sc.render.filepath = os.path.join(PREV, c.name + ".png")
        bpy.ops.render.render(write_still=True)
        res["done"].append(c.name)
    res["ok"] = True
except Exception:
    res["error"] = traceback.format_exc()
finally:
    with open(SENT, "w") as f:
        json.dump(res, f, indent=1)
