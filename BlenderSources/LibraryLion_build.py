# Seated stone lion on a plinth for the Grand Archives' staircase (Castle of Dice, 2026-10-11).
# Low-poly, built from primitives; faces +X. Run:
#   blender -b --factory-startup --python BlenderSources/LibraryLion_build.py -- <project root>
# Writes Assets/Models/Library/Library_Lion.fbx (and saves BlenderSources/LibraryLion.blend).
import bpy, bmesh, math, os, sys
from mathutils import Vector, Matrix

root = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else os.getcwd()
bpy.ops.wm.read_factory_settings(use_empty=True)

parts = []

def add(obj, name):
    obj.name = name
    parts.append(obj)
    return obj

def cube(name, loc, size, rot=(0, 0, 0), bevel=0.0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc, rotation=rot)
    o = bpy.context.object
    o.scale = size
    bpy.ops.object.transform_apply(scale=True, rotation=True, location=False)
    if bevel > 0:
        m = o.modifiers.new("b", "BEVEL"); m.width = bevel; m.segments = 1
        bpy.ops.object.modifier_apply(modifier="b")
    return add(o, name)

def ball(name, loc, size, subdiv=2, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=subdiv, radius=1, location=loc, rotation=rot)
    o = bpy.context.object
    o.scale = size
    bpy.ops.object.transform_apply(scale=True, rotation=True, location=False)
    return add(o, name)

def cyl(name, loc, r, depth, rot=(0, 0, 0), verts=8, r2=None):
    if r2 is None:
        bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=depth, location=loc, rotation=rot)
    else:
        bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r, radius2=r2, depth=depth, location=loc, rotation=rot)
    return add(bpy.context.object, name)

# Plinth: base, die and cap
cube("Plinth_Base", (0, 0, 0.12), (2.5, 1.35, 0.24), bevel=0.04)
cube("Plinth_Die", (0, 0, 0.62), (2.2, 1.1, 0.8), bevel=0.03)
cube("Plinth_Cap", (0, 0, 1.08), (2.45, 1.3, 0.16), bevel=0.04)
top = 1.16

# Seated lion facing +X: haunches at the back, chest up front, straight forelegs
ball("Haunch_L", (-0.55, 0.32, top + 0.38), (0.5, 0.3, 0.42))
ball("Haunch_R", (-0.55, -0.32, top + 0.38), (0.5, 0.3, 0.42))
ball("Body", (-0.15, 0, top + 0.62), (0.62, 0.42, 0.55), rot=(0, math.radians(-35), 0))
ball("Chest", (0.3, 0, top + 0.95), (0.38, 0.4, 0.5))
for s, side in ((1, "L"), (-1, "R")):
    cyl("Foreleg_" + side, (0.45, s * 0.2, top + 0.42), 0.12, 0.84, verts=8)
    ball("Paw_" + side, (0.55, s * 0.2, top + 0.07), (0.2, 0.13, 0.08), subdiv=1)
    ball("HindPaw_" + side, (-0.05, s * 0.42, top + 0.07), (0.24, 0.13, 0.08), subdiv=1)
# Mane: a ring of spiky locks round the neck
ball("Mane", (0.38, 0, top + 1.42), (0.42, 0.5, 0.52), subdiv=1)
for i in range(14):
    a = i / 14 * 2 * math.pi
    d = Vector((0, math.cos(a), math.sin(a)))
    loc = Vector((0.33, 0, top + 1.42)) + d * 0.48
    rot = Vector((0, 0, 1)).rotation_difference(d).to_euler()
    cyl("Mane_Lock_%d" % i, loc, 0.13, 0.32, rot=rot, verts=5, r2=0.0)
# Head and muzzle, ears
ball("Head", (0.62, 0, top + 1.48), (0.3, 0.28, 0.3))
cube("Muzzle", (0.88, 0, top + 1.36), (0.24, 0.26, 0.2), bevel=0.05)
ball("Nose", (1.0, 0, top + 1.42), (0.06, 0.09, 0.05), subdiv=1)
for s, side in ((1, "L"), (-1, "R")):
    cyl("Ear_" + side, (0.52, s * 0.22, top + 1.78), 0.08, 0.14, verts=5, r2=0.0)
    ball("Brow_" + side, (0.84, s * 0.1, top + 1.56), (0.07, 0.08, 0.04), subdiv=1)
# Tail curled round the plinth's edge
bpy.ops.curve.primitive_bezier_curve_add(location=(0, 0, 0))
tail = bpy.context.object
sp = tail.data.splines[0]
sp.bezier_points[0].co = (-0.95, 0.15, top + 0.2); sp.bezier_points[0].handle_left = (-1.1, 0.0, top + 0.3); sp.bezier_points[0].handle_right = (-0.9, 0.4, top + 0.05)
sp.bezier_points[1].co = (-0.2, 0.62, top + 0.06); sp.bezier_points[1].handle_left = (-0.6, 0.66, top + 0.05); sp.bezier_points[1].handle_right = (0.1, 0.6, top + 0.06)
tail.data.bevel_depth = 0.06; tail.data.bevel_resolution = 1; tail.data.resolution_u = 6
bpy.ops.object.convert(target="MESH")
add(tail, "Tail")
ball("Tail_Tuft", (0.12, 0.6, top + 0.1), (0.13, 0.11, 0.1), subdiv=1)

# One mesh, flat low-poly shading
bpy.ops.object.select_all(action="DESELECT")
for o in parts: o.select_set(True)
bpy.context.view_layer.objects.active = parts[0]
bpy.ops.object.join()
lion = bpy.context.object
lion.name = "Library_Lion"
bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
for p in lion.data.polygons: p.use_smooth = False
mat = bpy.data.materials.new("M_LB_Statue")
lion.data.materials.clear(); lion.data.materials.append(mat)

out = os.path.join(root, "Assets", "Models", "Library", "Library_Lion.fbx")
os.makedirs(os.path.dirname(out), exist_ok=True)
bpy.ops.export_scene.fbx(filepath=out, use_selection=True, apply_scale_options="FBX_SCALE_UNITS", bake_space_transform=True,
                         object_types={"MESH"}, mesh_smooth_type="FACE", add_leaf_bones=False)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(root, "BlenderSources", "LibraryLion.blend"))
print("LION_DONE", out, len(lion.data.polygons))
