# Assets for variants in EnemiesV2:
# 1) MoonfangWolf_Painted.png (frost-silver moonlit coat + ice-blue markings derived cleanly from Wolf_Painted.png)
# 2) MinerHelmet/MinerHelmet.fbx + MinerHelmet_Atlas.png + MinerHelmet_Emit.png (iron helmet + glowing lamp for DeadMiner)
# Run: blender.exe -b --factory-startup --python build_variants_assets.py
import bpy, bmesh, math, os, sys
import numpy as np
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from ev2_common import *
from ev2_img import save_rgb_png, load_rgb_png
npc_common, npc_build = redirect_kit()

ROOT = r"D:\Unity\castle-enemies"


def make_moonfang_texture():
    src = os.path.join(ROOT, "Assets", "Characters", "Wolf", "Wolf_Painted.png")
    out_dir = os.path.join(UNITY_PROPS, "MoonfangWolf")
    os.makedirs(out_dir, exist_ok=True)
    out_path = os.path.join(out_dir, "MoonfangWolf_Painted.png")

    arr = load_rgb_png(src)
    lum = 0.299 * arr[..., 0] + 0.587 * arr[..., 1] + 0.114 * arr[..., 2]
    # Shift brown-grey wolf pelage to silvery frost coat with pale cyan-indigo dark markings
    pale = np.stack([
        np.clip(lum * 1.15 + 0.22, 0.0, 0.94),
        np.clip(lum * 1.18 + 0.26, 0.0, 0.96),
        np.clip(lum * 1.25 + 0.34, 0.0, 1.00),
    ], axis=-1)
    # Darken very dark streaks slightly slate-blue for wolf stripe contrast
    dark_mask = lum < 0.28
    pale[dark_mask] *= np.array([0.52, 0.58, 0.72], dtype=np.float32)
    save_rgb_png(out_path, pale, flip_y=True)
    print("WROTE", out_path)


def build_miner_helmet():
    for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
    for m in list(bpy.data.meshes): bpy.data.meshes.remove(m)
    out_dir = os.path.join(UNITY_PROPS, "MinerHelmet")
    os.makedirs(out_dir, exist_ok=True)

    bm = bmesh.new()
    pa = bm.faces.layers.int.new("part")

    # Dome helmet cap around origin (head bone center offset baked cleanly)
    sub_h = bmesh.new()
    bmesh.ops.create_icosphere(sub_h, subdivisions=2, radius=0.145)
    for f in list(sub_h.faces):
        if f.calc_center_median().z < -0.02:
            sub_h.faces.remove(f)
    bmesh.ops.solidify(sub_h, geom=sub_h.faces[:], thickness=0.015)
    # Front iron lamp box + brass rim
    sub_l = bmesh.new()
    bmesh.ops.create_cube(sub_l, size=1.0)
    for v in sub_l.verts:
        v.co = Vector((v.co.x * 0.055, v.co.y * 0.055 - 0.155, v.co.z * 0.055 + 0.055))
    sub_g = bmesh.new()
    bmesh.ops.create_cube(sub_g, size=1.0)
    for v in sub_g.verts:
        v.co = Vector((v.co.x * 0.042, v.co.y * 0.015 - 0.185, v.co.z * 0.042 + 0.055))

    for sub, pid in ((sub_h, 0), (sub_l, 1), (sub_g, 2)):
        bmesh.ops.triangulate(sub, faces=sub.faces[:])
        vs = [bm.verts.new(v.co) for v in sub.verts]
        for f in sub.faces:
            nf = bm.faces.new([vs[v.index] for v in f.verts])
            nf[pa] = pid
        sub.free()

    me = bpy.data.meshes.new("MinerHelmet")
    obj = bpy.data.objects.new("MinerHelmet", me)
    bpy.context.scene.collection.objects.link(obj)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(me); bm.free()

    bpy.context.view_layer.objects.active = obj; obj.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(55), island_margin=0.03)
    bpy.ops.object.mode_set(mode='OBJECT')

    SZ = 256
    img = np.zeros((SZ, SZ, 3), dtype=np.float32)
    emit = np.zeros((SZ, SZ, 3), dtype=np.float32)
    bm = bmesh.new(); bm.from_mesh(obj.data)
    uv_lay = bm.loops.layers.uv.active; pa = bm.faces.layers.int.get("part")
    cols = {0: np.array([0.24, 0.25, 0.28]), 1: np.array([0.48, 0.36, 0.18]), 2: np.array([1.0, 0.85, 0.35])}
    emits = {0: np.array([0, 0, 0]), 1: np.array([0, 0, 0]), 2: np.array([1.0, 0.85, 0.35])}
    yy, xx = np.mgrid[0:SZ, 0:SZ]
    for f in bm.faces:
        p = f[pa]; uvs = [l[uv_lay].uv for l in f.loops]
        x0, y0 = uvs[0].x * SZ, uvs[0].y * SZ; x1, y1 = uvs[1].x * SZ, uvs[1].y * SZ; x2, y2 = uvs[2].x * SZ, uvs[2].y * SZ
        xmin = max(0, int(math.floor(min(x0, x1, x2))) - 2); xmax = min(SZ - 1, int(math.ceil(max(x0, x1, x2))) + 2)
        ymin = max(0, int(math.floor(min(y0, y1, y2))) - 2); ymax = min(SZ - 1, int(math.ceil(max(y0, y1, y2))) + 2)
        if xmax <= xmin or ymax <= ymin: continue
        px = xx[ymin:ymax + 1, xmin:xmax + 1] + 0.5; py = yy[ymin:ymax + 1, xmin:xmax + 1] + 0.5
        den = (y1 - y2) * (x0 - x2) + (x2 - x1) * (y0 - y2)
        if abs(den) < 1e-6: continue
        w0 = ((y1 - y2) * (px - x2) + (x2 - x1) * (py - y2)) / den
        w1 = ((y2 - y0) * (px - x2) + (x0 - x2) * (py - y2)) / den
        w2 = 1.0 - w0 - w1
        inside = (w0 >= -0.08) & (w1 >= -0.08) & (w2 >= -0.08)
        img[ymin:ymax + 1, xmin:xmax + 1][inside] = cols[p]
        emit[ymin:ymax + 1, xmin:xmax + 1][inside] = emits[p]
    bm.free()

    atlas_path = os.path.join(out_dir, "MinerHelmet_Atlas.png")
    emit_path = os.path.join(out_dir, "MinerHelmet_Emit.png")
    save_rgb_png(atlas_path, img, flip_y=False)
    save_rgb_png(emit_path, emit, flip_y=False)

    fbx_path = os.path.join(out_dir, "MinerHelmet.fbx")
    bpy.ops.object.select_all(action='DESELECT'); obj.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=fbx_path, use_selection=True, object_types={'MESH'},
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
        axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE',
        path_mode='STRIP', embed_textures=False,
    )
    print("EXPORTED", fbx_path, "TRIS", tri_count(obj))


make_moonfang_texture()
build_miner_helmet()
