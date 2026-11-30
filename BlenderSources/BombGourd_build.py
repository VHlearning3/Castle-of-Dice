# Bomb Gourd (Vili's concept 30.11.2026): Pumpkin_Tall lifted onto four root legs, riveted iron band, lit fuse instead of
# the stem. Runs on Vili's "Low poly enemies.blend" in background WITHOUT saving it, then re-exports only Pumpkin_Tall with
# the same settings as NewZones_enemies_export.py (same file, GUID, takes and material slots).
#   blender -b "D:\Unity\Blender_Scenes\AssetLibrary\Low poly enemies.blend" -P BlenderSources/BombGourd_build.py -- <project root>
import bpy, bmesh, math, os, sys, json
from mathutils import Vector, Matrix

args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
ROOT = args[0] if args else os.getcwd()
OUT = os.path.join(ROOT, "Assets", "Models", "NewZones", "Enemies")
D = bpy.data
rig, mesh = D.objects["Pumpkin_Tall_Rig"], D.objects["Pumpkin_Tall"]
mats = [m.name for m in mesh.data.materials]
MI = {n: i for i, n in enumerate(mats)}
LIFT = 0.20
inv = mesh.matrix_world.inverted(); mw = mesh.matrix_world
bm = bmesh.new(); bm.from_mesh(mesh.data)
dl = bm.verts.layers.deform.verify()
gi = {g.name: g.index for g in mesh.vertex_groups}
# drop the old stem/leaves on top, lift the body
kill = [f for f in bm.faces if f.material_index in (MI["M_Enemy_Stem"], MI["M_Enemy_StemDark"], MI["M_Enemy_Leaf"])]
bmesh.ops.delete(bm, geom=kill, context='FACES')
bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
for v in bm.verts: v.co.z += LIFT
W = [mw @ v.co for v in bm.verts]
cx = (min(p.x for p in W) + max(p.x for p in W)) / 2; cy = (min(p.y for p in W) + max(p.y for p in W)) / 2
ztop = max(p.z for p in W); zbot = min(p.z for p in W)
def radius_at(z):
    ps = [p for p in W if abs(p.z - z) < 0.04]
    return max(math.hypot(p.x - cx, p.y - cy) for p in ps) if ps else 0.25
def add_geo(verts_faces, mat, bone, w=1.0):
    vs, fs = verts_faces
    nv = [bm.verts.new(inv @ Vector(p)) for p in vs]
    for v in nv: v[dl][gi[bone]] = w
    for f in fs:
        try:
            face = bm.faces.new([nv[i] for i in f]); face.material_index = MI[mat]; face.smooth = False
        except ValueError: pass
def tube(points, r, seg=6):
    vs, fs = [], []
    for k, p in enumerate(points):
        d = (Vector(points[min(k + 1, len(points) - 1)]) - Vector(points[max(k - 1, 0)])).normalized()
        a = d.orthogonal().normalized(); b = d.cross(a)
        rr = r * (1 - 0.5 * k / max(1, len(points) - 1))
        for i in range(seg):
            t = 2 * math.pi * i / seg; vs.append(tuple(Vector(p) + (a * math.cos(t) + b * math.sin(t)) * rr))
    for k in range(len(points) - 1):
        for i in range(seg):
            fs.append((k * seg + i, k * seg + (i + 1) % seg, (k + 1) * seg + (i + 1) % seg, (k + 1) * seg + i))
    fs.append(tuple(range(seg))[::-1])
    return vs, fs
# iron band with rivets around the middle
zb = zbot + (ztop - zbot) * 0.38; rb = radius_at(zb) + 0.012; seg = 16; vs = []; fs = []
for j, (dz, rr) in enumerate([(-0.04, rb), (0.04, rb), (0.04, rb + 0.012), (-0.04, rb + 0.012)]):
    for i in range(seg):
        t = 2 * math.pi * i / seg; vs.append((cx + math.sin(t) * rr, cy + math.cos(t) * rr, zb + dz))
for j in range(4):
    for i in range(seg):
        a, b = j * seg + i, j * seg + (i + 1) % seg; c, d = ((j + 1) % 4) * seg + (i + 1) % seg, ((j + 1) % 4) * seg + i
        fs.append((a, b, c, d))
add_geo((vs, fs), "M_Enemy_StemDark", "Body")
for i in range(8):
    t = 2 * math.pi * (i + 0.5) / 8; p = Vector((cx + math.sin(t) * (rb + 0.016), cy + math.cos(t) * (rb + 0.016), zb))
    add_geo(([tuple(p + Vector(d) * 0.012) for d in ((1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1))],
             [(0, 2, 4), (2, 1, 4), (1, 3, 4), (3, 0, 4), (2, 0, 5), (1, 2, 5), (3, 1, 5), (0, 3, 5)]), "M_Enemy_Stem", "Body")
# fuse: curved cord from the top, glowing spark at the end
pts = [(cx, cy, ztop - 0.02), (cx + 0.01, cy, ztop + 0.08), (cx + 0.05, cy + 0.01, ztop + 0.15), (cx + 0.10, cy + 0.01, ztop + 0.18)]
add_geo(tube(pts, 0.018), "M_Enemy_StemDark", "Top")
sp = Vector(pts[-1]); star = []
for k in range(6):
    t = 2 * math.pi * k / 6
    star.append((Vector((math.sin(t), 0.4 * math.cos(t * 2), math.cos(t))) * 0.05))
vs = [tuple(sp)] + [tuple(sp + d) for d in star] + [tuple(sp + d * 0.3 + Vector((0, 0.03, 0))) for d in star]
fs = [(0, 1 + k, 7 + (k + 1) % 6) for k in range(6)] + [(0, 7 + (k + 1) % 6, 1 + (k + 1) % 6) for k in range(6)]
add_geo((vs, fs), "M_Enemy_PumpkinGlow", "Top")
# four twisted root legs
for k in range(4):
    t = 2 * math.pi * (k + 0.5) / 4; d = Vector((math.sin(t), math.cos(t), 0))
    p0 = Vector((cx, cy, zbot + 0.04)) + d * 0.12
    pts = [tuple(p0), tuple(p0 + d * 0.06 + Vector((0, 0, -0.08))), tuple(p0 + d * 0.15 + Vector((0, 0, -0.17))), tuple(p0 + d * 0.24 + Vector((0, 0, -(zbot + 0.04))))]
    add_geo(tube(pts, 0.035), "M_Enemy_Vine", "Root")
bm.to_mesh(mesh.data); bm.free(); mesh.data.update()
print("BOMBGOURD tris", sum(len(p.vertices) - 2 for p in mesh.data.polygons))

# ---- export exactly like NewZones_enemies_export.py, only this enemy
name = "Pumpkin_Tall"; scene = bpy.context.scene
for coll in rig.users_collection:
    lc = bpy.context.view_layer.layer_collection.children.get(coll.name)
    if lc: lc.exclude = False; lc.hide_viewport = False
rig.animation_data_create(); ad = rig.animation_data
for t in list(ad.nla_tracks): ad.nla_tracks.remove(t)
for act in [a for a in D.actions if a.name.startswith(name + "_")]:
    track = ad.nla_tracks.new(); track.name = act.name.split("_")[-1]
    strip = track.strips.new(track.name, int(act.frame_range[0]), act)
    if hasattr(strip, "action_slot") and len(act.slots): strip.action_slot = act.slots[0]
ad.action = None
rig.location = (0, 0, 0)
dummy = D.objects.new(name + "_Root", None); scene.collection.objects.link(dummy)
bpy.ops.object.select_all(action="DESELECT")
for o in (rig, mesh, dummy): o.hide_set(False); o.select_set(True)
bpy.context.view_layer.objects.active = rig
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + ".fbx"), use_selection=True,
                         object_types={"ARMATURE", "MESH", "EMPTY"}, apply_unit_scale=True,
                         apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
                         add_leaf_bones=False, bake_anim=True, bake_anim_use_nla_strips=True,
                         bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True,
                         bake_anim_simplify_factor=0.0, mesh_smooth_type="FACE", path_mode="STRIP")
# preview
cam = D.objects.new("BGCam", D.cameras.new("BGCam")); scene.collection.objects.link(cam); scene.camera = cam
cam.data.type = 'ORTHO'; cam.data.ortho_scale = 1.6
cam.location = (0.4, -5, 0.6); cam.rotation_euler = (math.radians(88), 0, math.radians(5))
scene.render.engine = 'BLENDER_WORKBENCH'; scene.display.shading.color_type = 'MATERIAL'
scene.render.resolution_x = scene.render.resolution_y = 500; scene.render.film_transparent = True
for o in D.objects: o.hide_render = o not in (mesh,)
scene.render.filepath = r"D:\Unity\_shots\2026-11-30_npc\BombGourd_front.png"; bpy.ops.render.render(write_still=True)
print("EXPORTED", name)
