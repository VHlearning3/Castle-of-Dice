# Bat Swarm (Marsh + Cave Bat Swarm): 5 stylized low-poly flying bats hovering in formation (y=1.0..2.3m),
# webbed wings, dark charcoal-brown fur + glowing crimson eyes (_Emit), Generic Armature with 5 baked actions
# (Idle, Walk, Attack, Hit, Die) exported in FBX -> Assets/Characters/EnemiesV2/BatSwarm/BatSwarm.fbx.
# Run: blender.exe -b --factory-startup --python build_batswarm.py
import bpy, bmesh, math, os, sys
from mathutils import Vector, Euler, Matrix

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from ev2_common import *
npc_common, npc_build = redirect_kit()

ROOT_OUT = os.path.join(UNITY_PROPS, "BatSwarm")
BLEND_OUT = os.path.join(BLEND_PROPS, "BatSwarm.blend")
SHOT_DIR = r"D:\Unity\_shots\2026-12-03_enemies\blender"
os.makedirs(ROOT_OUT, exist_ok=True)
os.makedirs(BLEND_OUT and os.path.dirname(BLEND_OUT), exist_ok=True)


def clear_all():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for m in list(bpy.data.meshes):
        bpy.data.meshes.remove(m)
    for a in list(bpy.data.armatures):
        bpy.data.armatures.remove(a)
    for act in list(bpy.data.actions):
        bpy.data.actions.remove(act)


def add_bat_geo(bm, idx):
    """Build single low-poly bat in bone local space around origin (body, ears, eyes, L/R wings) with part tags."""
    # Part IDs stored in face int attribute "part": 0=fur, 1=wing, 2=eye
    pa = bm.faces.layers.int.get("part") or bm.faces.layers.int.new("part")

    def tag_last(prev_count, p):
        bm.faces.ensure_lookup_table()
        for f in bm.faces[prev_count:]:
            f[pa] = p

    n0 = len(bm.faces)
    # Torso & head ellipsoid aligned along -Y forward
    bmesh.ops.create_icosphere(bm, subdivisions=1, radius=1.0)
    for v in bm.verts:
        # shift vertices created in this step via coords (last 12 verts)
        pass
    # Easier: build into temp bmesh and merge into bm cleanly
    return pa


def make_bat_mesh(name, idx):
    bm = bmesh.new()
    pa = bm.faces.layers.int.new("part")

    def merge_part(src, part_id, vgroups, rig):
        pass

    # Build body, head, ears (part=0), eyes (part=2), left wing (part=1, WingL_i), right wing (part=1, WingR_i)
    parts = []

    def new_sphere(scale, offset, subdiv=1):
        sub = bmesh.new()
        bmesh.ops.create_icosphere(sub, subdivisions=subdiv, radius=1.0)
        for v in sub.verts:
            v.co = Vector((v.co.x * scale[0] + offset[0], v.co.y * scale[1] + offset[1], v.co.z * scale[2] + offset[2]))
        return sub

    # Body
    parts.append((new_sphere((0.065, 0.11, 0.065), (0, 0, 0)), 0, f"Bat_{idx}"))
    # Head
    parts.append((new_sphere((0.055, 0.060, 0.055), (0, -0.115, 0.025)), 0, f"Bat_{idx}"))

    # Pointed ears
    sub_e = bmesh.new()
    for sg in (-1, 1):
        cone(sub_e, Vector((sg * 0.032, -0.105, 0.060)), Vector((sg * 0.35, -0.1, 1.0)), 0.065, 0.022, sides=3)
    parts.append((sub_e, 0, f"Bat_{idx}"))

    # Glowing eyes
    sub_ey = bmesh.new()
    for sg in (-1, 1):
        octa(sub_ey, (sg * 0.022, -0.165, 0.036), (0.013, 0.010, 0.013))
    parts.append((sub_ey, 2, f"Bat_{idx}"))

    # Wings: attached to WingL_i / WingR_i
    for sg, wbone in ((1, f"WingL_{idx}"), (-1, f"WingR_{idx}")):
        sub_w = bmesh.new()
        # Wing root sits at shoulder (+/-0.055, -0.02, 0.02)
        p0 = Vector((sg * 0.050, -0.02, 0.02))
        p1 = Vector((sg * 0.21, -0.055, 0.075))
        p2 = Vector((sg * 0.38, -0.025, 0.045))
        t1 = Vector((sg * 0.31, 0.105, -0.02))
        t2 = Vector((sg * 0.16, 0.115, -0.03))
        t3 = Vector((sg * 0.05, 0.095, -0.015))
        # Double-sided thin membrane: top & tiny lower offset verts
        pts_top = [p0, p1, p2, t1, t2, t3]
        vs_top = [sub_w.verts.new(p) for p in pts_top]
        vs_bot = [sub_w.verts.new(p + Vector((0, 0, -0.008))) for p in pts_top]
        # Top fan from p0
        for k in range(1, 5):
            sub_w.faces.new((vs_top[0], vs_top[k], vs_top[k + 1]))
            sub_w.faces.new((vs_bot[0], vs_bot[k + 1], vs_bot[k]))
        # Leading spar tube
        tube(sub_w, [p0, p1, p2], [0.012, 0.009, 0.004], sides=4, tip=True)
        parts.append((sub_w, 1, wbone))

    # Build mesh object with UV & vertex groups
    me = bpy.data.meshes.new(name)
    obj = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(obj)
    for _, _, bn in parts:
        if bn not in obj.vertex_groups:
            obj.vertex_groups.new(name=bn)

    vmap = []
    for sub, pid, bn in parts:
        sub.faces.ensure_lookup_table()
        bmesh.ops.triangulate(sub, faces=sub.faces[:])
        off = len(bm.verts)
        new_vs = [bm.verts.new(v.co) for v in sub.verts]
        vmap.append((bn, list(range(off, off + len(new_vs)))))
        for f in sub.faces:
            nf = bm.faces.new([new_vs[v.index] for v in f.verts])
            nf[pa] = pid
        sub.free()

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(me)
    bm.free()
    for bn, idxs in vmap:
        obj.vertex_groups[bn].add(idxs, 1.0, 'ADD')
    return obj


def make_material_and_textures(fin):
    import numpy as np
    from ev2_img import save_rgb_png
    SZ = 512
    # Smart UV unwrap
    bpy.context.view_layer.objects.active = fin
    fin.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(55), island_margin=0.02)
    bpy.ops.object.mode_set(mode='OBJECT')

    # Rasterize UVs directly per polygon using numpy
    img = np.zeros((SZ, SZ, 3), dtype=np.float32)
    emit = np.zeros((SZ, SZ, 3), dtype=np.float32)
    bm = bmesh.new()
    bm.from_mesh(fin.data)
    uv_lay = bm.loops.layers.uv.active
    pa = bm.faces.layers.int.get("part")
    cols = {
        0: np.array([0.21, 0.16, 0.14], dtype=np.float32),  # Charcoal-brown fur
        1: np.array([0.13, 0.10, 0.12], dtype=np.float32),  # Dark membrane wing
        2: np.array([1.00, 0.25, 0.12], dtype=np.float32),  # Crimson glowing eye
    }
    emits = {
        0: np.array([0.0, 0.0, 0.0], dtype=np.float32),
        1: np.array([0.0, 0.0, 0.0], dtype=np.float32),
        2: np.array([1.0, 0.25, 0.12], dtype=np.float32),
    }

    yy, xx = np.mgrid[0:SZ, 0:SZ]
    for f in bm.faces:
        if len(f.verts) != 3:
            continue
        p = f[pa]
        uvs = [l[uv_lay].uv for l in f.loops]
        x0, y0 = uvs[0].x * SZ, uvs[0].y * SZ
        x1, y1 = uvs[1].x * SZ, uvs[1].y * SZ
        x2, y2 = uvs[2].x * SZ, uvs[2].y * SZ
        xmin = max(0, int(math.floor(min(x0, x1, x2))) - 2)
        xmax = min(SZ - 1, int(math.ceil(max(x0, x1, x2))) + 2)
        ymin = max(0, int(math.floor(min(y0, y1, y2))) - 2)
        ymax = min(SZ - 1, int(math.ceil(max(y0, y1, y2))) + 2)
        if xmax <= xmin or ymax <= ymin:
            continue
        px = xx[ymin:ymax + 1, xmin:xmax + 1] + 0.5
        py = yy[ymin:ymax + 1, xmin:xmax + 1] + 0.5
        den = (y1 - y2) * (x0 - x2) + (x2 - x1) * (y0 - y2)
        if abs(den) < 1e-6:
            continue
        w0 = ((y1 - y2) * (px - x2) + (x2 - x1) * (py - y2)) / den
        w1 = ((y2 - y0) * (px - x2) + (x0 - x2) * (py - y2)) / den
        w2 = 1.0 - w0 - w1
        inside = (w0 >= -0.08) & (w1 >= -0.08) & (w2 >= -0.08)
        shade = 0.90 + 0.18 * (((px * 13 + py * 7) % 11) / 11.0)
        img[ymin:ymax + 1, xmin:xmax + 1][inside] = np.clip(cols[p] * (shade[inside, None] if p != 2 else 1.0), 0, 1)
        emit[ymin:ymax + 1, xmin:xmax + 1][inside] = emits[p]
    bm.free()

    atlas_path = os.path.join(ROOT_OUT, "BatSwarm_Atlas.png")
    emit_path = os.path.join(ROOT_OUT, "BatSwarm_Emit.png")
    save_rgb_png(atlas_path, img, flip_y=False)
    save_rgb_png(emit_path, emit, flip_y=False)

    mat = bpy.data.materials.new("M_BatSwarm")
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(atlas_path)
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    etex = nt.nodes.new("ShaderNodeTexImage")
    etex.image = bpy.data.images.load(emit_path)
    nt.links.new(etex.outputs["Color"], bsdf.inputs["Emission Color"])
    if "Emission Strength" in bsdf.inputs:
        bsdf.inputs["Emission Strength"].default_value = 2.0
    fin.data.materials.append(mat)
    return atlas_path


def animate_swarm(rig, bat_locs):
    """Build Idle, Walk, Attack, Hit, Die actions and attach armature cleanly."""
    rig.animation_data_create()
    # Blender 5 layered actions or standard action API
    def make_act(name, frames, pose_fn):
        act = bpy.data.actions.new(name)
        rig.animation_data.action = act
        bpy.context.view_layer.objects.active = rig
        bpy.ops.object.mode_set(mode='POSE')
        for f in frames:
            bpy.context.scene.frame_set(f)
            pose_fn(f)
            for pb in rig.pose.bones:
                pb.keyframe_insert(data_path="location", frame=f)
                pb.keyframe_insert(data_path="rotation_euler", frame=f)
        bpy.ops.object.mode_set(mode='OBJECT')
        return act

    def reset_bones():
        for pb in rig.pose.bones:
            pb.rotation_mode = 'XYZ'
            pb.location = Vector((0, 0, 0))
            pb.rotation_euler = Euler((0, 0, 0))

    def idle_pose(f):
        reset_bones()
        t = f / 24.0 * 2 * math.pi
        for i in range(5):
            ph = t * 2.0 + i * 1.15
            b = rig.pose.bones[f"Bat_{i}"]
            b.location = Vector((0, math.sin(ph) * 0.03, math.cos(ph * 0.7) * 0.04))
            b.rotation_euler = Euler((math.sin(ph) * 0.12, 0, math.cos(ph * 0.5) * 0.15))
            flap = math.sin(ph * 2.4) * 0.75
            rig.pose.bones[f"WingL_{i}"].rotation_euler = Euler((0, -flap, 0))
            rig.pose.bones[f"WingR_{i}"].rotation_euler = Euler((0, flap, 0))

    def walk_pose(f):
        reset_bones()
        t = f / 20.0 * 2 * math.pi
        rig.pose.bones["Root"].rotation_euler = Euler((0.18, 0, 0))
        for i in range(5):
            ph = t * 2.5 + i * 1.3
            rig.pose.bones[f"Bat_{i}"].location = Vector((0, -0.05, math.sin(ph) * 0.05))
            flap = math.sin(ph * 2.0) * 0.90
            rig.pose.bones[f"WingL_{i}"].rotation_euler = Euler((0, -flap, 0))
            rig.pose.bones[f"WingR_{i}"].rotation_euler = Euler((0, flap, 0))

    def attack_pose(f):
        reset_bones()
        u = f / 18.0
        lunge = math.sin(u * math.pi)
        rig.pose.bones["Root"].location = Vector((0, -0.45 * lunge, -0.15 * lunge))
        for i in range(5):
            flap = math.sin(u * 4 * math.pi + i) * 0.95
            rig.pose.bones[f"Bat_{i}"].rotation_euler = Euler((0.35 * lunge, 0, 0))
            rig.pose.bones[f"WingL_{i}"].rotation_euler = Euler((0, -flap, 0))
            rig.pose.bones[f"WingR_{i}"].rotation_euler = Euler((0, flap, 0))

    def hit_pose(f):
        reset_bones()
        u = f / 12.0
        k = math.sin(u * math.pi)
        rig.pose.bones["Root"].location = Vector((0, 0.25 * k, 0.12 * k))
        for i in range(5):
            rig.pose.bones[f"Bat_{i}"].rotation_euler = Euler((-0.45 * k, 0, (i - 2) * 0.25 * k))

    def die_pose(f):
        reset_bones()
        u = min(1.0, f / 22.0)
        rig.pose.bones["Root"].location = Vector((0, 0, -1.55 * (u ** 1.3)))
        for i in range(5):
            b = rig.pose.bones[f"Bat_{i}"]
            b.rotation_euler = Euler((1.4 * u, (i - 2) * 0.8 * u, 0.9 * u))
            rig.pose.bones[f"WingL_{i}"].rotation_euler = Euler((0, 0.9 * u, 0))
            rig.pose.bones[f"WingR_{i}"].rotation_euler = Euler((0, -0.9 * u, 0))

    specs = [
        ("Idle", [0, 6, 12, 18, 24], idle_pose),
        ("Walk", [0, 5, 10, 15, 20], walk_pose),
        ("Attack", [0, 4, 9, 14, 18], attack_pose),
        ("Hit", [0, 4, 8, 12], hit_pose),
        ("Die", [0, 7, 15, 22], die_pose),
    ]
    for aname, frames, fn in specs:
        act = make_act(aname, frames, fn)
        act.use_fake_user = True
        tr = rig.animation_data.nla_tracks.new()
        tr.name = aname
        tr.strips.new(aname, 0, act)
    rig.animation_data.action = None
    reset_bones()


def build():
    clear_all()
    bat_locs = [
        Vector((0.00, -0.10, 1.85)),   # center leader
        Vector((-0.42, 0.12, 2.15)),   # upper-left
        Vector((0.40, 0.08, 2.08)),    # upper-right
        Vector((-0.34, -0.24, 1.35)),  # lower-left
        Vector((0.36, 0.22, 1.42)),    # lower-right
    ]

    # Build armature
    arm_data = bpy.data.armatures.new("BatSwarm_Rig")
    rig = bpy.data.objects.new("BatSwarm_Rig", arm_data)
    bpy.context.scene.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode='EDIT')
    eb = arm_data.edit_bones
    root_b = eb.new("Root")
    root_b.head = Vector((0, 0, 0)); root_b.tail = Vector((0, 0, 0.25))
    for i, pos in enumerate(bat_locs):
        b = eb.new(f"Bat_{i}"); b.parent = root_b
        b.head = pos; b.tail = pos + Vector((0, -0.18, 0.02))
        for sg, wn in ((1, f"WingL_{i}"), (-1, f"WingR_{i}")):
            wb = eb.new(wn); wb.parent = b
            wb.head = pos + Vector((sg * 0.05, -0.02, 0.02))
            wb.tail = pos + Vector((sg * 0.35, -0.02, 0.04))
    bpy.ops.object.mode_set(mode='OBJECT')

    # Build bat meshes shifted to formation locations, join cleanly
    bats = []
    for i, pos in enumerate(bat_locs):
        bo = make_bat_mesh(f"Bat_{i}", i)
        for v in bo.data.vertices:
            v.co += pos
        bo.data.update()
        bats.append(bo)

    for ob in bpy.data.objects:
        ob.select_set(False)
    for bo in bats:
        bo.select_set(True)
    bpy.context.view_layer.objects.active = bats[0]
    bpy.ops.object.join()
    fin = bats[0]
    fin.name = "BatSwarm"
    fin.data.name = "BatSwarm"
    fin.parent = rig
    mod = fin.modifiers.new("Armature", 'ARMATURE')
    mod.object = rig

    make_material_and_textures(fin)
    animate_swarm(rig, bat_locs)

    for p in fin.data.polygons:
        p.use_smooth = False

    print("TRIS BatSwarm", tri_count(fin))
    sheet_render([fin], "BatSwarm")
    sheet_render([fin], "BatSwarm_game", views=((25, 50), (155, 50)), res=(220, 300), pad=1.6)

    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    fbx_path = os.path.join(ROOT_OUT, "BatSwarm.fbx")
    bpy.ops.object.select_all(action='DESELECT')
    rig.select_set(True); fin.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(
        filepath=fbx_path, use_selection=True, object_types={'ARMATURE', 'MESH'},
        add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True,
        bake_anim_use_nla_strips=True, apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
        mesh_smooth_type='FACE', path_mode='STRIP', embed_textures=False,
    )
    print("EXPORTED", fbx_path)


build()
