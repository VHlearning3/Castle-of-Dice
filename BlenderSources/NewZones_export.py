# Exports one of Vili's new zone scenes (Blackfen Marsh, Vargrave Manor, Elowen's Tower, Vargrave Undercroft) for Unity.
# Run in background on the saved .blend; the .blend itself is never saved:
#   blender -b "D:\Unity\Blender_Scenes\Swamp\Swamp.blend" -P BlenderSources/NewZones_export.py -- <project root> Swamp
# Keys: Swamp, Manor, AlchemistTower, Dungeon  ->  Assets/Models/NewZones/<Key>.fbx + <Key>_materials.json
# - cameras and fog volumes are dropped, lights become empties (Light_*) carrying type, energy and colour
# - every mesh is triangulated (Unity drops non-planar n-gons) and gets world-scale box UVs
# - each material's colour is written to the JSON: the Principled base colour, or for procedural materials the mean
#   of the colours in their ramps / brick / mix nodes, plus emission. Unity rebuilds the materials on the
#   "CastleOfDice/Village Triplanar" shader (village pack look, evenly tiled), so no textures are baked here.
import bpy, bmesh, json, os, sys

args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
ROOT = args[0] if args else os.getcwd()
KEY = args[1] if len(args) > 1 else "Zone"
OUT_DIR = os.path.join(ROOT, "Assets", "Models", "NewZones")
os.makedirs(OUT_DIR, exist_ok=True)
FBX = os.path.join(OUT_DIR, KEY + ".fbx")
scene = bpy.context.scene


# ------------------------------------------------------------------ material colours
def socket_colors(node):
    out = []
    if node.type == "VALTORGB":
        out += [tuple(e.color[:3]) for e in node.color_ramp.elements]
    elif node.type == "RGB":
        out.append(tuple(node.outputs[0].default_value[:3]))
    elif node.type in ("TEX_BRICK", "TEX_CHECKER"):
        for name in ("Color1", "Color2"):
            s = node.inputs.get(name)
            if s and not s.is_linked: out.append(tuple(s.default_value[:3]))
    elif node.type in ("MIX", "MIX_RGB"):
        for s in node.inputs:
            if s.type == "RGBA" and not s.is_linked: out.append(tuple(s.default_value[:3]))
    return out


def upstream(socket, seen):
    cols = []
    for link in socket.links:
        n = link.from_node
        if n in seen: continue
        seen.add(n)
        cols += socket_colors(n)
        for s in n.inputs:
            if s.is_linked and s.type in ("RGBA", "VALUE", "VECTOR"):
                cols += upstream(s, seen) if n.type != "VALTORGB" else []
    return cols


def material_info(m):
    info = {"name": m.name, "color": list(m.diffuse_color[:3]), "emission": [0, 0, 0], "alpha": 1.0}
    if not m.use_nodes: return info
    p = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
    if p is None: return info
    bc = p.inputs["Base Color"]
    if bc.is_linked:
        cols = upstream(bc, set())
        if cols:
            info["color"] = [sum(c[i] for c in cols) / len(cols) for i in range(3)]
    else:
        info["color"] = list(bc.default_value[:3])
    em, es = p.inputs.get("Emission Color"), p.inputs.get("Emission Strength")
    if em is not None and es is not None and es.default_value > 0 and not em.is_linked:
        info["emission"] = [c * es.default_value for c in em.default_value[:3]]
    info["alpha"] = p.inputs["Alpha"].default_value if not p.inputs["Alpha"].is_linked else 1.0
    info["metallic"] = p.inputs["Metallic"].default_value if not p.inputs["Metallic"].is_linked else 0.0
    info["roughness"] = p.inputs["Roughness"].default_value if not p.inputs["Roughness"].is_linked else 0.6
    return info


# ------------------------------------------------------------------ clean up the scene for export
for o in list(bpy.data.objects):
    if o.type == "CAMERA" or o.name.startswith("Fog_Volume"):
        bpy.data.objects.remove(o)
markers = bpy.data.collections.new("Markers"); scene.collection.children.link(markers)
for o in [o for o in bpy.data.objects if o.type == "LIGHT"]:
    e = bpy.data.objects.new(o.name, None); e.matrix_world = o.matrix_world.copy()
    e["light_type"] = o.data.type; e["energy"] = o.data.energy; e["color"] = list(o.data.color)
    name = o.name; bpy.data.objects.remove(o); e.name = name
    markers.objects.link(e)

lights = {}
for o in markers.objects:
    lights[o.name] = {"type": o["light_type"], "energy": o["energy"], "color": list(o["color"]),
                      "pos": [o.location.x, o.location.z, o.location.y],
                      "rot": [o.rotation_euler.x, o.rotation_euler.y, o.rotation_euler.z]}

used = {}
for o in scene.objects:
    if o.type != "MESH": continue
    for m in o.data.materials:
        if m is not None and m.name not in used: used[m.name] = material_info(m)

# ------------------------------------------------------------------ triangulate + world-scale box UVs
for o in scene.objects:
    if o.type != "MESH": continue
    if o.data.users > 1: o.data = o.data.copy()
    mw = o.matrix_world; nm = mw.to_3x3().inverted().transposed()
    bm = bmesh.new(); bm.from_mesh(o.data)
    # flat ground planes modelled facing down (the tower's ground) render black in Unity: turn them up
    if o.dimensions.z < 0.5 and bm.faces and sum(1 for f in bm.faces if f.normal.z < -0.5) > len(bm.faces) * 0.5:
        bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
    # ground meshes must face up everywhere: Unity's colliders are one-sided, and patches of Vili's swamp terrain
    # faced down, so clicks and the hero went straight through them (2026-10-27)
    if o.name.startswith("Terrain"):
        flip = [f for f in bm.faces if f.normal.z < -0.2]
        if flip:
            bmesh.ops.reverse_faces(bm, faces=flip)
            print("FLIPPED", o.name, len(flip), "of", len(bm.faces))
    # The marsh's arrival (Vili 2026-10-29): the south path ran in a steep trench cut into the bowl's slope, open to the
    # void at the terrain's edge. Level the south end around the path to the path's height, easing back into the hills.
    if KEY == "Swamp" and o.name.startswith("Terrain"):
        PATH_Z, PATH_X = 0.1, 1.1
        def smooth(e0, e1, v):
            t = max(0.0, min(1.0, (v - e0) / (e1 - e0)))
            return t * t * (3 - 2 * t)
        inv = mw.inverted()
        moved = 0
        for v in bm.verts:
            p = mw @ v.co
            south = 1.0 - smooth(-16.0, -11.0, p.y)          # 1 south of y -16, 0 north of y -11
            near = 1.0 - smooth(9.0, 19.0, abs(p.x - PATH_X))  # 1 within 9 m of the path, 0 past 19 m
            w = south * near
            if w > 0.0:
                p.z = p.z + (PATH_Z - p.z) * w
                v.co = inv @ p
                moved += 1
        print("LEVELLED", o.name, moved, "verts")
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    uv = bm.loops.layers.uv.active or bm.loops.layers.uv.new("UVMap")
    for f in bm.faces:
        nw = (nm @ f.normal); ax = max(range(3), key=lambda i: abs(nw[i]))
        for loop in f.loops:
            p = mw @ loop.vert.co
            u, v = [(p.y, p.z), (p.x, p.z), (p.x, p.y)][ax]
            loop[uv].uv = (u / 2.0, v / 2.0)
    bm.to_mesh(o.data); bm.free()

bpy.ops.object.select_all(action="SELECT")
bpy.ops.export_scene.fbx(filepath=FBX, use_selection=True, object_types={"MESH", "EMPTY"},
                         apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
                         mesh_smooth_type="FACE", path_mode="STRIP", embed_textures=False, bake_anim=False)
with open(os.path.join(OUT_DIR, KEY + "_materials.json"), "w") as f:
    json.dump({"materials": list(used.values()), "lights": [dict(name=k, **v) for k, v in lights.items()]}, f, indent=1)
meshes = [o for o in scene.objects if o.type == "MESH"]
print("NEWZONES_EXPORT %s meshes=%d tris=%d mats=%d -> %s" % (KEY, len(meshes),
      sum(len(o.data.polygons) for o in meshes), len(used), FBX))
