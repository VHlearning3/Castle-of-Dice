# Bound Tome (Archive Cellars): floating cursed grimoire (y=1.2..2.2m) with dark-iron bound leather wing-covers,
# thick golden-ivory pages etched with glowing violet pact sigils (_Emit), and an iron lock chain. Generic Armature
# with 5 baked actions (Idle flap, Walk lunge, Attack jaw-snap, Hit, Die drop) -> Assets/Characters/EnemiesV2/BoundTome/BoundTome.fbx.
# Run: blender.exe -b --factory-startup --python build_boundtome.py
import bpy, bmesh, math, os, sys
from mathutils import Vector, Euler

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from ev2_common import *
npc_common, npc_build = redirect_kit()

ROOT_OUT = os.path.join(UNITY_PROPS, "BoundTome")
BLEND_OUT = os.path.join(BLEND_PROPS, "BoundTome.blend")
os.makedirs(ROOT_OUT, exist_ok=True)
os.makedirs(os.path.dirname(BLEND_OUT), exist_ok=True)


def clear_all():
    for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
    for m in list(bpy.data.meshes): bpy.data.meshes.remove(m)
    for a in list(bpy.data.armatures): bpy.data.armatures.remove(a)
    for act in list(bpy.data.actions): bpy.data.actions.remove(act)


def add_box(sub, c, size, rx=0.0, ry=0.0, rz=0.0):
    bmesh.ops.create_cube(sub, size=1.0)
    rot = Euler((rx, ry, rz)).to_matrix()
    for v in sub.verts[-8:]:
        v.co = c + rot @ Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))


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

    cz = 1.65
    # Spine (part=0 leather, part=1 iron/gold trim, part=4 glowing eye/sigil)
    sub_sp = bmesh.new()
    add_box(sub_sp, Vector((0, 0, cz)), (0.12, 0.44, 0.08))
    add_sub(sub_sp, 0, "Spine")

    sub_sig = bmesh.new()
    octa(sub_sig, (0, -0.02, cz + 0.05), (0.045, 0.09, 0.035))
    add_sub(sub_sig, 4, "Spine")

    # Left & Right hinged covers + corner iron bosses + glowing sigils
    for sg, b_cov, b_pag in ((-1, "Cover_L", "Pages_L"), (1, "Cover_R", "Pages_R")):
        sub_c = bmesh.new()
        add_box(sub_c, Vector((sg * 0.22, 0, cz)), (0.38, 0.46, 0.045), ry=sg * 0.28)
        add_sub(sub_c, 0, b_cov)

        sub_ir = bmesh.new()
        for yoff in (-0.21, 0.21):
            add_box(sub_ir, Vector((sg * 0.38, yoff, cz - 0.05)), (0.09, 0.06, 0.06), ry=sg * 0.28)
        add_box(sub_ir, Vector((sg * 0.39, 0, cz - 0.05)), (0.06, 0.10, 0.06), ry=sg * 0.28)
        add_sub(sub_ir, 1, b_cov)

        # Page blocks
        sub_p = bmesh.new()
        add_box(sub_p, Vector((sg * 0.19, 0, cz + 0.055)), (0.31, 0.40, 0.055), ry=sg * 0.22)
        add_sub(sub_p, 2, b_pag)

        # Glowing violet rune strips painted onto page block top
        sub_r = bmesh.new()
        add_box(sub_r, Vector((sg * 0.19, 0, cz + 0.086)), (0.20, 0.26, 0.008), ry=sg * 0.22)
        add_sub(sub_r, 3, b_pag)

    # Trailing broken chains hanging below spine
    sub_ch = bmesh.new()
    for sg in (-1, 1):
        pts = [Vector((sg * 0.05, 0.02, cz - 0.04)), Vector((sg * 0.09, 0.05, cz - 0.28)), Vector((sg * 0.06, 0.08, cz - 0.54))]
        tube(sub_ch, pts, [0.016, 0.014, 0.010], sides=4, tip=True)
    add_sub(sub_ch, 1, "Spine")

    me = bpy.data.meshes.new("BoundTome")
    obj = bpy.data.objects.new("BoundTome", me)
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
    bpy.context.view_layer.objects.active = obj; obj.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(55), island_margin=0.02)
    bpy.ops.object.mode_set(mode='OBJECT')

    img = np.zeros((SZ, SZ, 3), dtype=np.float32)
    emit = np.zeros((SZ, SZ, 3), dtype=np.float32)
    bm = bmesh.new(); bm.from_mesh(obj.data)
    uv_lay = bm.loops.layers.uv.active; pa = bm.faces.layers.int.get("part")
    cols = {
        0: np.array([0.24, 0.14, 0.20], dtype=np.float32),  # Dark plum-leather cover
        1: np.array([0.22, 0.23, 0.26], dtype=np.float32),  # Iron clasp/chain
        2: np.array([0.84, 0.77, 0.60], dtype=np.float32),  # Parchment pages
        3: np.array([0.66, 0.36, 0.98], dtype=np.float32),  # Glowing page runes
        4: np.array([0.86, 0.56, 1.00], dtype=np.float32),  # Arcane core eye
    }
    emits = {
        0: np.array([0.0, 0.0, 0.0], dtype=np.float32),
        1: np.array([0.0, 0.0, 0.0], dtype=np.float32),
        2: np.array([0.0, 0.0, 0.0], dtype=np.float32),
        3: np.array([0.65, 0.32, 1.00], dtype=np.float32),
        4: np.array([0.85, 0.50, 1.00], dtype=np.float32),
    }

    yy, xx = np.mgrid[0:SZ, 0:SZ]
    for f in bm.faces:
        if len(f.verts) != 3: continue
        p = f[pa]
        uvs = [l[uv_lay].uv for l in f.loops]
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

    atlas_path = os.path.join(ROOT_OUT, "BoundTome_Atlas.png")
    emit_path = os.path.join(ROOT_OUT, "BoundTome_Emit.png")
    save_rgb_png(atlas_path, img, flip_y=False)
    save_rgb_png(emit_path, emit, flip_y=False)

    mat = bpy.data.materials.new("M_BoundTome"); mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    tex = mat.node_tree.nodes.new("ShaderNodeTexImage"); tex.image = bpy.data.images.load(atlas_path)
    mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    etex = mat.node_tree.nodes.new("ShaderNodeTexImage"); etex.image = bpy.data.images.load(emit_path)
    mat.node_tree.links.new(etex.outputs["Color"], bsdf.inputs["Emission Color"])
    if "Emission Strength" in bsdf.inputs: bsdf.inputs["Emission Strength"].default_value = 2.2
    obj.data.materials.append(mat)


def animate_tome(rig):
    rig.animation_data_create()
    def make_act(name, frames, pose_fn):
        act = bpy.data.actions.new(name); rig.animation_data.action = act
        bpy.context.view_layer.objects.active = rig; bpy.ops.object.mode_set(mode='POSE')
        for f in frames:
            bpy.context.scene.frame_set(f); pose_fn(f)
            for pb in rig.pose.bones:
                pb.keyframe_insert(data_path="location", frame=f); pb.keyframe_insert(data_path="rotation_euler", frame=f)
        bpy.ops.object.mode_set(mode='OBJECT'); return act

    def reset():
        for pb in rig.pose.bones: pb.rotation_mode = 'XYZ'; pb.location = Vector((0, 0, 0)); pb.rotation_euler = Euler((0, 0, 0))

    def idle(f):
        reset(); t = f / 24.0 * 2 * math.pi
        flap = math.sin(t) * 0.35
        rig.pose.bones["Spine"].location = Vector((0, 0, math.sin(t) * 0.09))
        rig.pose.bones["Spine"].rotation_euler = Euler((-0.30, 0, 0))
        rig.pose.bones["Cover_L"].rotation_euler = Euler((0, flap, 0)); rig.pose.bones["Pages_L"].rotation_euler = Euler((0, flap * 0.7, 0))
        rig.pose.bones["Cover_R"].rotation_euler = Euler((0, -flap, 0)); rig.pose.bones["Pages_R"].rotation_euler = Euler((0, -flap * 0.7, 0))

    def walk(f):
        reset(); t = f / 20.0 * 2 * math.pi
        flap = math.sin(t * 2) * 0.55
        rig.pose.bones["Root"].rotation_euler = Euler((0.25, 0, 0))
        rig.pose.bones["Cover_L"].rotation_euler = Euler((0, flap, 0)); rig.pose.bones["Cover_R"].rotation_euler = Euler((0, -flap, 0))

    def attack(f):
        reset(); u = f / 18.0; k = math.sin(u * math.pi)
        snap = (0.75 * k - 0.55) if u > 0.35 else -0.45 * k
        rig.pose.bones["Spine"].location = Vector((0, -0.45 * k, 0.12 * k))
        rig.pose.bones["Spine"].rotation_euler = Euler((-0.45, 0, 0))
        rig.pose.bones["Cover_L"].rotation_euler = Euler((0, snap, 0)); rig.pose.bones["Cover_R"].rotation_euler = Euler((0, -snap, 0))

    def hit(f):
        reset(); k = math.sin(f / 12.0 * math.pi)
        rig.pose.bones["Spine"].location = Vector((0, 0.25 * k, 0.1 * k)); rig.pose.bones["Spine"].rotation_euler = Euler((-0.5 * k, 0, 0))

    def die(f):
        reset(); u = min(1.0, f / 22.0)
        rig.pose.bones["Root"].location = Vector((0, 0, -1.52 * (u ** 1.3)))
        rig.pose.bones["Cover_L"].rotation_euler = Euler((0, -1.1 * u, 0)); rig.pose.bones["Cover_R"].rotation_euler = Euler((0, 1.1 * u, 0))

    for aname, frames, fn in [
        ("Idle", [0, 6, 12, 18, 24], idle), ("Walk", [0, 5, 10, 15, 20], walk),
        ("Attack", [0, 4, 9, 14, 18], attack), ("Hit", [0, 4, 8, 12], hit), ("Die", [0, 7, 15, 22], die),
    ]:
        act = make_act(aname, frames, fn); act.use_fake_user = True
        tr = rig.animation_data.nla_tracks.new(); tr.name = aname; tr.strips.new(aname, 0, act)
    rig.animation_data.action = None; reset()


def build():
    clear_all()
    arm_data = bpy.data.armatures.new("BoundTome_Rig")
    rig = bpy.data.objects.new("BoundTome_Rig", arm_data)
    bpy.context.scene.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode='EDIT')
    eb = arm_data.edit_bones
    rt = eb.new("Root"); rt.head = Vector((0, 0, 0)); rt.tail = Vector((0, 0, 0.3))
    sp = eb.new("Spine"); sp.parent = rt; sp.head = Vector((0, 0, 1.65)); sp.tail = Vector((0, -0.25, 1.65))
    for sg, c, p in ((-1, "Cover_L", "Pages_L"), (1, "Cover_R", "Pages_R")):
        cb = eb.new(c); cb.parent = sp; cb.head = Vector((sg * 0.05, 0, 1.65)); cb.tail = Vector((sg * 0.35, 0, 1.65))
        pb = eb.new(p); pb.parent = sp; pb.head = Vector((sg * 0.04, 0, 1.70)); pb.tail = Vector((sg * 0.28, 0, 1.70))
    bpy.ops.object.mode_set(mode='OBJECT')

    fin = build_mesh(); fin.parent = rig
    mod = fin.modifiers.new("Armature", 'ARMATURE'); mod.object = rig
    paint_and_mat(fin)
    animate_tome(rig)
    for p in fin.data.polygons: p.use_smooth = False

    print("TRIS BoundTome", tri_count(fin))
    sheet_render([fin], "BoundTome")
    sheet_render([fin], "BoundTome_game", views=((25, 50), (155, 50)), res=(220, 300), pad=1.6)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    fbx_path = os.path.join(ROOT_OUT, "BoundTome.fbx")
    bpy.ops.object.select_all(action='DESELECT'); rig.select_set(True); fin.select_set(True); bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(
        filepath=fbx_path, use_selection=True, object_types={'ARMATURE', 'MESH'},
        add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True,
        bake_anim_use_nla_strips=True, apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
        mesh_smooth_type='FACE', path_mode='STRIP', embed_textures=False,
    )
    print("EXPORTED", fbx_path)


build()
