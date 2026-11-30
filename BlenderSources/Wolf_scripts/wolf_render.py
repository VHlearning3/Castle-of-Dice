# Render helper for the wolf: studio shots from a few angles. Usage inside blender: render_set(prefix, outdir)
import bpy, math, mathutils, os

def _cam(name, loc, target):
    cam = bpy.data.objects.get(name)
    if not cam:
        cd = bpy.data.cameras.new(name); cam = bpy.data.objects.new(name, cd)
        bpy.context.scene.collection.objects.link(cam)
    cam.location = loc
    d = mathutils.Vector(target) - mathutils.Vector(loc)
    cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
    cam.data.lens = 50
    return cam

def setup_light():
    sc = bpy.context.scene
    if not bpy.data.objects.get('KeySun'):
        l = bpy.data.lights.new('KeySun', 'SUN'); l.energy = 3.5; l.angle = 0.2
        o = bpy.data.objects.new('KeySun', l); sc.collection.objects.link(o)
        o.rotation_euler = (math.radians(50), math.radians(10), math.radians(-40))
    w = sc.world or bpy.data.worlds.new('W'); sc.world = w
    w.use_nodes = True
    bg = w.node_tree.nodes.get('Background')
    bg.inputs[0].default_value = (0.55, 0.6, 0.68, 1); bg.inputs[1].default_value = 0.8
    if not bpy.data.objects.get('Ground'):
        bpy.ops.mesh.primitive_plane_add(size=8, location=(0, 0, 0))
        g = bpy.context.active_object; g.name = 'Ground'
        m = bpy.data.materials.new('GroundMat'); m.use_nodes = True
        m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (0.35, 0.42, 0.25, 1)
        g.data.materials.append(m)

def render_set(prefix, outdir, engine='BLENDER_EEVEE', res=900, frame=None, views=None):
    sc = bpy.context.scene
    setup_light()
    sc.render.engine = engine
    sc.render.resolution_x = res; sc.render.resolution_y = int(res * 0.75)
    sc.render.film_transparent = False
    sc.view_settings.view_transform = 'Standard'
    if frame is not None: sc.frame_set(frame)
    t = (0, 0, 0.55)
    allv = {
        'side': ((3.6, 0, 0.75), t),
        'q34': ((2.4, -2.6, 1.3), t),
        'front': ((0.4, -3.4, 0.9), (0, -0.4, 0.7)),
        'back': ((-2.2, 2.8, 1.4), t),
        'head': ((0.9, -1.75, 1.05), (0, -0.8, 0.86)),
        'top': ((0.01, 0, 4.0), t),
    }
    out = []
    for k in (views or ['side', 'q34', 'front', 'head']):
        loc, tg = allv[k]
        sc.camera = _cam('Cam_' + k, loc, tg)
        p = os.path.join(outdir, f'{prefix}_{k}.png')
        sc.render.filepath = p
        bpy.ops.render.render(write_still=True)
        out.append(p)
    return out
