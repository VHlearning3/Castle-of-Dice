# Background Blender: bake the hero lute's base colour onto the web lute's UVs (selected -> active).
import bpy, sys, os
SRC = r"D:\Claude blender work\Standard templates 3d\Gemini Male model"
HERO_FBX = os.path.join(SRC, "High poly bard lute.fbx")
WEB_FBX = os.path.join(SRC, "Web bard lute.fbx")
HERO_TEX = os.path.join(SRC, r"textures\baked_hero\T_Bard_Lute_BaseColor.png")
OUT = sys.argv[sys.argv.index("--") + 1]

bpy.ops.wm.read_factory_settings(use_empty=True)
def imp(p):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=p)
    return [o for o in bpy.data.objects if o not in before and o.type == 'MESH']
hero = imp(HERO_FBX); web = imp(WEB_FBX)
print("hero", [(o.name, len(o.data.polygons), o.data.uv_layers.active.name if o.data.uv_layers.active else None) for o in hero])
print("web", [(o.name, len(o.data.polygons), [u.name for u in o.data.uv_layers]) for o in web])

img_src = bpy.data.images.load(HERO_TEX)
m = bpy.data.materials.new("HeroLute"); m.use_nodes = True
nt = m.node_tree; bsdf = nt.nodes["Principled BSDF"]
tex = nt.nodes.new("ShaderNodeTexImage"); tex.image = img_src
nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
for o in hero:
    o.data.materials.clear(); o.data.materials.append(m)

target = web[0]
# The web lute's own UVs are a few huge overlapping triangles: give it a fresh unwrap first
bpy.ops.object.select_all(action='DESELECT'); target.select_set(True); bpy.context.view_layer.objects.active = target
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=0.01, area_weight=0.0, scale_to_bounds=True)
bpy.ops.object.mode_set(mode='OBJECT')
img = bpy.data.images.new("LuteBake", 1024, 1024, alpha=False)
wm = bpy.data.materials.new("WebLute"); wm.use_nodes = True
tn = wm.node_tree.nodes.new("ShaderNodeTexImage"); tn.image = img
wm.node_tree.nodes.active = tn
target.data.materials.clear(); target.data.materials.append(wm)

sc = bpy.context.scene
sc.render.engine = 'CYCLES'; sc.cycles.samples = 4; sc.cycles.device = 'CPU'
bpy.ops.object.select_all(action='DESELECT')
for o in hero: o.select_set(True)
target.select_set(True); bpy.context.view_layer.objects.active = target
b = sc.render.bake
b.use_selected_to_active = True; b.cage_extrusion = 0.01; b.max_ray_distance = 0.05; b.margin = 8
bpy.ops.object.bake(type='DIFFUSE', pass_filter={'COLOR'}, use_selected_to_active=True, cage_extrusion=0.01, max_ray_distance=0.05, margin=8)
img.filepath_raw = OUT; img.file_format = 'PNG'; img.save()
print("BAKED", OUT)
FBX_OUT = sys.argv[sys.argv.index("--") + 2]
print("web obj", target.location[:], target.rotation_euler[:], target.scale[:])
bpy.ops.object.select_all(action='DESELECT'); target.select_set(True); bpy.context.view_layer.objects.active = target
wm.name = "M_Bard_WebGL_Lute"
bpy.ops.export_scene.fbx(filepath=FBX_OUT, use_selection=True, object_types={'MESH'}, apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='FACE', bake_anim=False, path_mode='STRIP')
print("EXPORTED", FBX_OUT)

