# Bog Wisp (Blackfen Marsh): hovering swamp lantern-spirit (y=1.1..2.4m), dark driftwood/bone cage round a bright
# cyan-teal spirit orb core, tattered ghostly lower tendrils & 4 floating ember shards (_Atlas + glowing _Emit).
# Generic Armature with 5 baked actions (Idle, Walk, Attack, Hit, Die) -> Assets/Characters/EnemiesV2/BogWisp/BogWisp.fbx.
# Run: blender.exe -b --factory-startup --python build_bogwisp.py
import bpy, bmesh, math, os, sys
from mathutils import Vector, Euler

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from ev2_common import *
npc_common, npc_build = redirect_kit()

ROOT_OUT = os.path.join(UNITY_PROPS, "BogWisp")
BLEND_OUT = os.path.join(BLEND_PROPS, "BogWisp.blend")
os.makedirs(ROOT_OUT, exist_ok=True)
os.makedirs(os.path.dirname(BLEND_OUT), exist_ok=True)


def clear_all():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for m in list(bpy.data.meshes):
        bpy.data.meshes.remove(m)
    for a in list(bpy.data.armatures):
        bpy.data.armatures.remove(a)
    for act in list(bpy.data.actions):
        bpy.data.actions.remove(act)


def build_mesh():
    bm = bmesh.new()
    pa = bm.faces.layers.int.new("part")
    groups = []

    def add_sub(sub, part_id, bone):
        bmesh.ops.triangulate(sub, faces=sub.faces[:])
        off = len(bm.verts)
        vs = [bm.verts.new(v.co) for v in sub.verts]
        groups.append((bone, list(range(off, off + len(vs)))))
        for f in sub.faces:
            nf = bm.faces.new([vs[v.index] for v in f.verts])
            nf[pa] = part_id
        sub.free()

    cz = 1.75
    # 0 = core glowing orb (bright cyan-green)
    sub = bmesh.new()
    bmesh.ops.create_icosphere(sub, subdivisions=2, radius=0.22)
    for v in sub.verts:
        v.co += Vector((0, 0, cz))
    add_sub(sub, 0, "Core")

    # 1 = dark driftwood/root cage ribs arching around orb + brow horns
    sub = bmesh.new()
    for i in range(6):
        a = 2 * math.pi * i / 6.0
        pts = [
            Vector((math.sin(a) * 0.14, math.cos(a) * 0.14, cz - 0.34)),
            Vector((math.sin(a + 0.18) * 0.31, math.cos(a + 0.18) * 0.31, cz - 0.05)),
            Vector((math.sin(a + 0.32) * 0.25, math.cos(a + 0.32) * 0.25, cz + 0.26)),
            Vector((math.sin(a + 0.22) * 0.08, math.cos(a + 0.22) * 0.08, cz + 0.44)),
        ]
        tube(sub, pts, [0.026, 0.032, 0.022, 0.0], sides=4, tip=True)
    # Crown twisted twig spikes
    for i in range(4):
        a = 2 * math.pi * i / 4.0 + 0.4
        cone(sub, Vector((math.sin(a) * 0.14, math.cos(a) * 0.14, cz + 0.32)), Vector((math.sin(a) * 0.5, math.cos(a) * 0.5, 1.0)), 0.26, 0.032, sides=4)
    add_sub(sub, 1, "Core")

    # 2 = wispy ghost tendril skirt & tail hanging down (Tail_1, Tail_2)
    sub_t1 = bmesh.new()
    for i in range(7):
        a = 2 * math.pi * i / 7.0
        r0 = 0.20
        pts = [
            Vector((math.sin(a) * r0, math.cos(a) * r0, cz - 0.15)),
            Vector((math.sin(a + 0.15) * 0.16, math.cos(a + 0.15) * 0.16, cz - 0.46)),
            Vector((math.sin(a + 0.35) * 0.08, math.cos(a + 0.35) * 0.08, cz - 0.80)),
        ]
        tube(sub_t1, pts, [0.042, 0.026, 0.0], sides=3, tip=True)
    add_sub(sub_t1, 2, "Tail_1")

    sub_t2 = bmesh.new()
    for i in range(3):
        a = 2 * math.pi * i / 3.0 + 0.5
        pts = [
            Vector((math.sin(a) * 0.10, math.cos(a) * 0.10, cz - 0.55)),
            Vector((math.sin(a - 0.2) * 0.12, math.cos(a - 0.2) * 0.12, cz - 0.88)),
            Vector((math.sin(a - 0.4) * 0.04, math.cos(a - 0.4) * 0.04, cz - 1.15)),
        ]
        tube(sub_t2, pts, [0.030, 0.018, 0.0], sides=3, tip=True)
    add_sub(sub_t2, 2, "Tail_2")

    # 3 = orbiting glow shards & glowing eyes inside front window (Orb_1, Orb_2)
    for k, (bn, ang, zoff) in enumerate((("Orb_1", 0.3, 0.10), ("Orb_2", 3.4, -0.12))):
        sub_o = bmesh.new()
        for m in range(2):
            a = ang + m * math.pi * 0.5
            octa(sub_o, (math.sin(a) * 0.44, math.cos(a) * 0.44, cz + zoff + m * 0.15), (0.045, 0.045, 0.075))
        add_sub(sub_o, 3, bn)

    me = bpy.data.meshes.new("BogWisp")
    obj = bpy.data.objects.new("BogWisp", me)
    bpy.context.scene.collection.objects.link(obj)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(me)
    bm.free()

    for bn, idxs in groups:
        vg = obj.vertex_groups.get(bn) or obj.vertex_groups.new(name=bn)
        vg.add(idxs, 1.0, 'ADD')
    return obj


def paint_and_mat(obj):
    import numpy as np
    from ev2_img import save_rgb_png
    SZ = 512
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(55), island_margin=0.02)
    bpy.ops.object.mode_set(mode='OBJECT')

    img = np.zeros((SZ, SZ, 3), dtype=np.float32)
    emit = np.zeros((SZ, SZ, 3), dtype=np.float32)
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    uv_lay = bm.loops.layers.uv.active
    pa = bm.faces.layers.int.get("part")
    cols = {
        0: np.array([0.52, 0.98, 0.84], dtype=np.float32),  # Core orb bright seafoam-cyan
        1: np.array([0.20, 0.19, 0.16], dtype=np.float32),  # Mossy dark bog wood
        2: np.array([0.24, 0.72, 0.62], dtype=np.float32),  # Wisp tendrils
        3: np.array([0.65, 1.00, 0.88], dtype=np.float32),  # Orbiting wisp shards
    }
    emits = {
        0: np.array([0.50, 1.00, 0.84], dtype=np.float32),
        1: np.array([0.0, 0.0, 0.0], dtype=np.float32),
        2: np.array([0.16, 0.60, 0.50], dtype=np.float32),
        3: np.array([0.60, 1.00, 0.86], dtype=np.float32),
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
        img[ymin:ymax + 1, xmin:xmax + 1][inside] = cols[p]
        emit[ymin:ymax + 1, xmin:xmax + 1][inside] = emits[p]
    bm.free()

    atlas_path = os.path.join(ROOT_OUT, "BogWisp_Atlas.png")
    emit_path = os.path.join(ROOT_OUT, "BogWisp_Emit.png")
    save_rgb_png(atlas_path, img, flip_y=False)
    save_rgb_png(emit_path, emit, flip_y=False)

    mat = bpy.data.materials.new("M_BogWisp")
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    tex = mat.node_tree.nodes.new("ShaderNodeTexImage"); tex.image = bpy.data.images.load(atlas_path)
    mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    etex = mat.node_tree.nodes.new("ShaderNodeTexImage"); etex.image = bpy.data.images.load(emit_path)
    mat.node_tree.links.new(etex.outputs["Color"], bsdf.inputs["Emission Color"])
    if "Emission Strength" in bsdf.inputs:
        bsdf.inputs["Emission Strength"].default_value = 2.4
    obj.data.materials.append(mat)


def animate_wisp(rig):
    rig.animation_data_create()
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

    def reset():
        for pb in rig.pose.bones:
            pb.rotation_mode = 'XYZ'; pb.location = Vector((0, 0, 0)); pb.rotation_euler = Euler((0, 0, 0))

    def idle(f):
        reset(); t = f / 24.0 * 2 * math.pi
        rig.pose.bones["Core"].location = Vector((math.sin(t) * 0.05, math.cos(t) * 0.04, math.sin(t * 2) * 0.10))
        rig.pose.bones["Tail_1"].rotation_euler = Euler((math.sin(t) * 0.14, math.cos(t) * 0.12, 0))
        rig.pose.bones["Tail_2"].rotation_euler = Euler((math.sin(t + 1) * 0.22, math.cos(t + 1) * 0.18, 0))
        rig.pose.bones["Orb_1"].rotation_euler = Euler((0, 0, t))
        rig.pose.bones["Orb_2"].rotation_euler = Euler((0, 0, -t))

    def walk(f):
        reset(); t = f / 20.0 * 2 * math.pi
        rig.pose.bones["Root"].rotation_euler = Euler((0.20, 0, 0))
        rig.pose.bones["Tail_1"].rotation_euler = Euler((0.28 + math.sin(t) * 0.1, 0, 0))
        rig.pose.bones["Orb_1"].rotation_euler = Euler((0, 0, t * 1.5))

    def attack(f):
        reset(); k = math.sin(f / 18.0 * math.pi)
        rig.pose.bones["Core"].location = Vector((0, -0.45 * k, 0.15 * k))
        rig.pose.bones["Orb_1"].rotation_euler = Euler((k * 0.5, 0, f * 0.35))
        rig.pose.bones["Orb_2"].rotation_euler = Euler((-k * 0.5, 0, -f * 0.35))

    def hit(f):
        reset(); k = math.sin(f / 12.0 * math.pi)
        rig.pose.bones["Core"].location = Vector((0, 0.25 * k, 0.12 * k))
        rig.pose.bones["Core"].rotation_euler = Euler((-0.4 * k, 0, 0))

    def die(f):
        reset(); u = min(1.0, f / 22.0)
        rig.pose.bones["Root"].location = Vector((0, 0, -1.55 * (u ** 1.3)))
        rig.pose.bones["Root"].rotation_euler = Euler((0.8 * u, 0.5 * u, 0))

    for aname, frames, fn in [
        ("Idle", [0, 6, 12, 18, 24], idle), ("Walk", [0, 5, 10, 15, 20], walk),
        ("Attack", [0, 4, 9, 14, 18], attack), ("Hit", [0, 4, 8, 12], hit), ("Die", [0, 7, 15, 22], die),
    ]:
        act = make_act(aname, frames, fn); act.use_fake_user = True
        tr = rig.animation_data.nla_tracks.new(); tr.name = aname; tr.strips.new(aname, 0, act)
    rig.animation_data.action = None; reset()


def build():
    clear_all()
    arm_data = bpy.data.armatures.new("BogWisp_Rig")
    rig = bpy.data.objects.new("BogWisp_Rig", arm_data)
    bpy.context.scene.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode='EDIT')
    eb = arm_data.edit_bones
    rt = eb.new("Root"); rt.head = Vector((0, 0, 0)); rt.tail = Vector((0, 0, 0.3))
    cr = eb.new("Core"); cr.parent = rt; cr.head = Vector((0, 0, 1.75)); cr.tail = Vector((0, 0, 2.05))
    t1 = eb.new("Tail_1"); t1.parent = cr; t1.head = Vector((0, 0, 1.55)); t1.tail = Vector((0, 0, 1.15))
    t2 = eb.new("Tail_2"); t2.parent = t1; t2.head = Vector((0, 0, 1.15)); t2.tail = Vector((0, 0, 0.75))
    for k in ("Orb_1", "Orb_2"):
        ob = eb.new(k); ob.parent = cr; ob.head = Vector((0, 0, 1.75)); ob.tail = Vector((0, 0, 1.90))
    bpy.ops.object.mode_set(mode='OBJECT')

    fin = build_mesh()
    fin.parent = rig
    mod = fin.modifiers.new("Armature", 'ARMATURE'); mod.object = rig
    paint_and_mat(fin)
    animate_wisp(rig)
    for p in fin.data.polygons: p.use_smooth = False

    print("TRIS BogWisp", tri_count(fin))
    sheet_render([fin], "BogWisp")
    sheet_render([fin], "BogWisp_game", views=((25, 50), (155, 50)), res=(220, 300), pad=1.6)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    fbx_path = os.path.join(ROOT_OUT, "BogWisp.fbx")
    bpy.ops.object.select_all(action='DESELECT')
    rig.select_set(True); fin.select_set(True); bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(
        filepath=fbx_path, use_selection=True, object_types={'ARMATURE', 'MESH'},
        add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True,
        bake_anim_use_nla_strips=True, apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
        mesh_smooth_type='FACE', path_mode='STRIP', embed_textures=False,
    )
    print("EXPORTED", fbx_path)


build()
