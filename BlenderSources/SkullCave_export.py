# Exports Vili's skull cave (D:\Unity\Blender_Scenes\SkullCave\Skull_Cave.blend) for Unity.
# Run in background on the saved .blend; the .blend itself is never saved:
#   blender -b "D:\Unity\Blender_Scenes\SkullCave\Skull_Cave.blend" -P BlenderSources/SkullCave_export.py -- <project root>
# - bakes seamless 1024 px textures (4D noise on a torus, so they tile with no seams) for rock, skull stone,
#   ground and path, written to Assets/Textures/SkullCave
# - gives every mesh world-scale box UVs, so texel density is the same everywhere and nothing stretches
# - turns lights and key spots into empties (Light_*, Spot_*) and exports Assets/Models/SkullCave/SkullCave_Entrance.fbx
import bpy, bmesh, math, os, sys
from mathutils import Vector

ROOT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else os.getcwd()
TEX_DIR = os.path.join(ROOT, "Assets", "Textures", "SkullCave")
FBX = os.path.join(ROOT, "Assets", "Models", "SkullCave", "SkullCave_Entrance.fbx")
os.makedirs(TEX_DIR, exist_ok=True); os.makedirs(os.path.dirname(FBX), exist_ok=True)
scene = bpy.context.scene

# ------------------------------------------------------------------ seamless texture bake
def periodic_coords(nt, scale):
    """UV in 0..1 -> point on a 4D torus (x, y, z, w): any noise sampled there tiles in u and v."""
    n, l = nt.nodes, nt.links
    tc = n.new("ShaderNodeTexCoord"); sep = n.new("ShaderNodeSeparateXYZ")
    l.new(tc.outputs["UV"], sep.inputs[0])
    outs = []
    for comp in ("X", "Y"):
        ang = n.new("ShaderNodeMath"); ang.operation = "MULTIPLY"; ang.inputs[1].default_value = 2 * math.pi
        l.new(sep.outputs[comp], ang.inputs[0])
        for op in ("COSINE", "SINE"):
            m = n.new("ShaderNodeMath"); m.operation = op; l.new(ang.outputs[0], m.inputs[0])
            s = n.new("ShaderNodeMath"); s.operation = "MULTIPLY"; s.inputs[1].default_value = scale
            l.new(m.outputs[0], s.inputs[0]); outs.append(s.outputs[0])
    comb = n.new("ShaderNodeCombineXYZ")
    for i in range(3): l.new(outs[i], comb.inputs[i])
    return comb.outputs[0], outs[3]

def bake_texture(name, dark, light, line_color=None, noise_scale=1.0, cell_scale=1.6, line_width=0.035, mottling=0.8):
    img = bpy.data.images.new(name, 1024, 1024, alpha=False)
    mat = bpy.data.materials.new("Bake_" + name); mat.use_nodes = True
    nt = mat.node_tree; n, l = nt.nodes, nt.links
    for node in list(n):
        if node.type != "OUTPUT_MATERIAL": n.remove(node)
    vec, w = periodic_coords(nt, 1.0)
    nz = n.new("ShaderNodeTexNoise"); nz.noise_dimensions = "4D"
    nz.inputs["Scale"].default_value = noise_scale; nz.inputs["Detail"].default_value = 4.0
    l.new(vec, nz.inputs["Vector"]); l.new(w, nz.inputs["W"])
    ramp = n.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = 0.35; ramp.color_ramp.elements[0].color = (*dark, 1)
    ramp.color_ramp.elements[1].position = 0.65; ramp.color_ramp.elements[1].color = (*light, 1)
    l.new(nz.outputs["Fac"], ramp.inputs["Fac"])
    col = ramp.outputs["Color"]
    # large faceted patches (voronoi cells) shade the stone like hand-painted planes
    vr = n.new("ShaderNodeTexVoronoi"); vr.voronoi_dimensions = "4D"; vr.inputs["Scale"].default_value = cell_scale
    l.new(vec, vr.inputs["Vector"]); l.new(w, vr.inputs["W"])
    patch = n.new("ShaderNodeMix"); patch.data_type = "RGBA"; patch.blend_type = "MULTIPLY"
    mr = n.new("ShaderNodeMapRange"); mr.inputs["To Min"].default_value = mottling; mr.inputs["To Max"].default_value = 1.1
    l.new(vr.outputs["Color"], mr.inputs["Value"])
    patch.inputs["Factor"].default_value = 1.0
    l.new(col, patch.inputs[6]); l.new(mr.outputs[0], patch.inputs[7]); col = patch.outputs[2]
    if line_color:
        # thin light cracks along the cell borders, like the painted edges in the reference
        ve = n.new("ShaderNodeTexVoronoi"); ve.voronoi_dimensions = "4D"; ve.feature = "DISTANCE_TO_EDGE"
        ve.inputs["Scale"].default_value = cell_scale
        l.new(vec, ve.inputs["Vector"]); l.new(w, ve.inputs["W"])
        edge = n.new("ShaderNodeMapRange"); edge.inputs["From Min"].default_value = 0.0
        edge.inputs["From Max"].default_value = line_width
        edge.inputs["To Min"].default_value = 0.3; edge.inputs["To Max"].default_value = 0.0
        l.new(ve.outputs["Distance"], edge.inputs["Value"])
        mix = n.new("ShaderNodeMix"); mix.data_type = "RGBA"
        l.new(edge.outputs[0], mix.inputs["Factor"]); l.new(col, mix.inputs[6])
        mix.inputs[7].default_value = (*line_color, 1); col = mix.outputs[2]
    em = n.new("ShaderNodeEmission"); l.new(col, em.inputs["Color"])
    l.new(em.outputs[0], n["Material Output"].inputs["Surface"])
    tex = n.new("ShaderNodeTexImage"); tex.image = img; n.active = tex
    bpy.ops.mesh.primitive_plane_add(size=2)
    plane = bpy.context.active_object; plane.data.materials.append(mat)
    bpy.ops.object.select_all(action="DESELECT"); plane.select_set(True); bpy.context.view_layer.objects.active = plane
    bpy.ops.object.bake(type="EMIT", margin=0)
    img.filepath_raw = os.path.join(TEX_DIR, name + ".png"); img.file_format = "PNG"; img.save()
    bpy.data.objects.remove(plane); bpy.data.materials.remove(mat)

scene.render.engine = "CYCLES"; scene.cycles.samples = 1; scene.cycles.device = "CPU"
bake_texture("T_SkullCave_Rock", (0.075, 0.09, 0.13), (0.24, 0.28, 0.36), line_color=(0.38, 0.43, 0.52), cell_scale=0.9, line_width=0.025)
bake_texture("T_SkullCave_SkullStone", (0.07, 0.075, 0.09), (0.22, 0.23, 0.26), line_color=(0.32, 0.33, 0.36), cell_scale=1.2, line_width=0.02)
bake_texture("T_SkullCave_Ground", (0.07, 0.075, 0.085), (0.15, 0.16, 0.18), noise_scale=2.0, cell_scale=3.0, mottling=0.9)
bake_texture("T_SkullCave_Path", (0.16, 0.15, 0.14), (0.28, 0.27, 0.26), noise_scale=2.5, cell_scale=4.0, mottling=0.85)

# ------------------------------------------------------------------ clean up the scene for export
for o in list(bpy.data.objects):
    if o.type == "CAMERA" or o.name == "Fog_Volume":
        bpy.data.objects.remove(o)
lights = [o for o in bpy.data.objects if o.type == "LIGHT"]
markers = bpy.data.collections.new("Markers"); scene.collection.children.link(markers)
for o in lights:
    e = bpy.data.objects.new(o.name, None); e.matrix_world = o.matrix_world.copy()
    e["light_type"] = o.data.type; e["energy"] = o.data.energy; e["color"] = list(o.data.color)
    name = o.name; bpy.data.objects.remove(o); e.name = name
    markers.objects.link(e)
for name, loc in (("Spot_Arrival", (0.9, -67.5, 0.1)), ("Spot_SkullMouth", (0.0, 1.0, 0.85)),
                  ("Spot_Camera_Look", (0.0, -30.0, 0.0))):
    e = bpy.data.objects.new(name, None); e.location = loc; markers.objects.link(e)

# ------------------------------------------------------------------ world-scale box UVs
TILE = {"M_SkullCave_Rock": 6.0, "M_SkullCave_SkullStone": 5.0, "M_SkullCave_Teeth": 2.0,
        "M_SkullCave_Steps": 2.5, "M_SkullCave_FrostGround": 8.0, "M_SkullCave_DirtPath": 4.0,
        "M_SkullCave_RedWood": 2.0}
for o in scene.objects:
    if o.type != "MESH": continue
    mw = o.matrix_world; nm = mw.to_3x3().inverted().transposed()
    bm = bmesh.new(); bm.from_mesh(o.data)
    bmesh.ops.triangulate(bm, faces=bm.faces[:])  # Unity drops non-planar n-gons (broken tooth tips)
    uv = bm.loops.layers.uv.active or bm.loops.layers.uv.new("UVMap")
    for f in bm.faces:
        mat = o.data.materials[f.material_index] if f.material_index < len(o.data.materials) else None
        t = TILE.get(mat.name if mat else "", 4.0)
        nw = (nm @ f.normal); ax = max(range(3), key=lambda i: abs(nw[i]))
        for loop in f.loops:
            p = mw @ loop.vert.co
            u, v = [(p.y, p.z), (p.x, p.z), (p.x, p.y)][ax]
            if ax == 0 and nw.x < 0: u = -u
            if ax == 1 and nw.y > 0: u = -u
            if ax == 2 and nw.z < 0: u = -u
            loop[uv].uv = (u / t, v / t)
    bm.to_mesh(o.data); bm.free()

bpy.ops.object.select_all(action="SELECT")
bpy.ops.export_scene.fbx(filepath=FBX, use_selection=True, object_types={"MESH", "EMPTY"},
                         apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
                         mesh_smooth_type="FACE", path_mode="STRIP", embed_textures=False, bake_anim=False)
meshes = [o for o in scene.objects if o.type == "MESH"]
print("SKULLCAVE_EXPORT meshes=%d tris=%d -> %s" % (len(meshes),
      sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in meshes), FBX))
