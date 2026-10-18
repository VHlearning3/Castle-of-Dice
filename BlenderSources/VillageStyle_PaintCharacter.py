# Village-style character pass (2026-10-18): bakes hand-painted lighting into a copy of a character's colour texture.
#   blender -b --factory-startup --python BlenderSources/VillageStyle_PaintCharacter.py -- <model.fbx> <basecolor> <out.png> [size] [ao] [top] [edge]
# Bakes ambient occlusion, object-space normals and convexity (Cycles pointiness) on the rest-pose mesh, then
# paints them into the base colour the way the LowPolyVillageAll textures are painted: soft cool shadows in the
# crevices, lighter tops, light caught on raised edges, a touch more saturation. The input files are only read.
import sys
import bpy
import numpy as np

argv = sys.argv[sys.argv.index("--") + 1:]
fbx, base_path, out_path = argv[0], argv[1], argv[2]
size = int(argv[3]) if len(argv) > 3 else 2048
ao_amount = float(argv[4]) if len(argv) > 4 else 0.6
top_amount = float(argv[5]) if len(argv) > 5 else 0.25
edge_amount = float(argv[6]) if len(argv) > 6 else 0.22

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=fbx)
meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
if not meshes:
    raise SystemExit("no mesh in " + fbx)

# rest pose, world-aligned: drop parents and armature modifiers, apply transforms (object space = world, Z up)
bpy.ops.object.select_all(action='DESELECT')
for o in meshes:
    o.select_set(True)
bpy.context.view_layer.objects.active = meshes[0]
bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM')
for o in meshes:
    for m in list(o.modifiers):
        if m.type == 'ARMATURE':
            o.modifiers.remove(m)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
for o in list(bpy.context.scene.objects):
    if o.type != 'MESH':
        bpy.data.objects.remove(o, do_unlink=True)

# every model is baked at human size (1.8 m), so the occlusion reach means the same on each of them
zs = [(o.matrix_world @ v.co).z for o in meshes for v in o.data.vertices]
height = max(zs) - min(zs)
k = 1.8 / max(height, 1e-6)
for o in meshes:
    o.scale = (k, k, k)
bpy.ops.object.select_all(action='DESELECT')
for o in meshes:
    o.select_set(True)
bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)

scene = bpy.context.scene
scene.render.engine = 'CYCLES'
scene.cycles.device = 'CPU'
scene.cycles.samples = 48
scene.render.bake.margin = 12
scene.world = bpy.data.worlds.new("bake_world")
scene.world.light_settings.distance = 0.25    # AO reach in metres: folds and joints, not the whole body


def bake_image(name):
    img = bpy.data.images.new(name, size, size, alpha=False, float_buffer=False)
    img.colorspace_settings.name = 'Non-Color'
    return img


def bake_material(img, emission_from_pointiness=False):
    mat = bpy.data.materials.new("bake_" + img.name)
    mat.use_nodes = True
    nt = mat.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    out = nt.nodes.new('ShaderNodeOutputMaterial')
    if emission_from_pointiness:
        geo = nt.nodes.new('ShaderNodeNewGeometry')
        em = nt.nodes.new('ShaderNodeEmission')
        nt.links.new(geo.outputs['Pointiness'], em.inputs['Color'])
        nt.links.new(em.outputs['Emission'], out.inputs['Surface'])
    else:
        bsdf = nt.nodes.new('ShaderNodeBsdfDiffuse')
        nt.links.new(bsdf.outputs['BSDF'], out.inputs['Surface'])
    tex = nt.nodes.new('ShaderNodeTexImage')
    tex.image = img
    nt.nodes.active = tex
    tex.select = True
    return mat


def bake(kind, img, pointiness=False, **kw):
    mat = bake_material(img, pointiness)
    for o in meshes:
        o.data.materials.clear()
        o.data.materials.append(mat)
    bpy.ops.object.select_all(action='DESELECT')
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.bake(type=kind, use_clear=True, margin=12, **kw)


ao_img = bake_image("ao")
bake('AO', ao_img)
nrm_img = bake_image("normal")
bake('NORMAL', nrm_img, normal_space='OBJECT')
pt_img = bake_image("pointiness")
bake('EMIT', pt_img, pointiness=True)


def pixels(img):
    a = np.empty(size * size * 4, dtype=np.float32)
    img.pixels.foreach_get(a)
    return a.reshape(size, size, 4)


base = bpy.data.images.load(base_path)
base.colorspace_settings.name = 'Non-Color'   # work on the stored (sRGB) values directly
if base.size[0] != size or base.size[1] != size:
    base.scale(size, size)
col = pixels(base)[:, :, :3]
ao = pixels(ao_img)[:, :, 0:1]
# Tripo atlases reuse UV space for hidden inner faces; their pitch-black AO would blacken the visible copy too
ao = np.where(ao < 0.2, 1.0, ao).astype(np.float32)
nz = pixels(nrm_img)[:, :, 2:3] * 2.0 - 1.0
pt = pixels(pt_img)[:, :, 0:1]


def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3 - 2 * t)


# convexity is relative: centre it on the median so flat areas stay neutral
mid = float(np.median(pt))
edge = smooth(mid + 0.02, mid + 0.09, pt)
cavity = smooth(mid - 0.02, mid - 0.09, pt)

shade = 1.0 - ao_amount * (1.0 - ao)                          # soft occlusion
cool = np.array([0.86, 0.84, 0.97], dtype=np.float32)          # painted shadows lean cool
tint = 1.0 + (cool - 1.0) * (1.0 - ao) * 1.2
top = (1.0 - top_amount * 0.5) + top_amount * smooth(-0.3, 0.9, nz)
c = col * shade * tint * top * (1.0 - 0.22 * cavity)
warm = np.array([1.0, 0.96, 0.85], dtype=np.float32)
c = c + edge * edge_amount * (0.35 + 0.65 * c) * warm         # light caught on raised edges
grey = c.mean(axis=2, keepdims=True)
c = grey + (c - grey) * 1.12                                   # a little more saturation
c = np.clip(c, 0.0, 1.0)

out = bpy.data.images.new("painted", size, size, alpha=False)
out.colorspace_settings.name = 'Non-Color'
rgba = np.concatenate([c, np.ones((size, size, 1), dtype=np.float32)], axis=2)
out.pixels.foreach_set(rgba.ravel())
out.filepath_raw = out_path
out.file_format = 'PNG'
out.save()
print("PAINTED", out_path, "median pointiness", mid)
