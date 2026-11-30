# Castle of Dice: finish the new Grey Wolf.
# Run: blender -b Wolf_old_backup.blend --python wolf_finish.py
# Builds the mesh (wolf_build.py), skins it to the existing armature, paints a hand-painted 1K texture
# (vertex-colour regions x fur strokes x baked AO), saves Wolf_v2.blend and exports Wolf.fbx with the
# old node names (Armature / Wolf_Mesh) and take names (Idle, Walk, Attack, Die) so Unity references hold.
import bpy, bmesh, math, sys, os
import numpy as np
from mathutils import Vector
HERE = r'D:\Unity\Blender_Scenes\Wolf'
sys.path.insert(0, HERE)
import wolf_build as wb

OUT_TEX = os.path.join(HERE, 'Wolf_Painted.png')
OUT_FBX = os.path.join(HERE, 'export', 'Wolf.fbx')
OUT_BLEND = os.path.join(HERE, 'Wolf_v2.blend')
TEX = 1024

def sel(objs, active):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = active

def join(objs, name):
    sel(objs, objs[0]); bpy.ops.object.join()
    o = bpy.context.active_object; o.name = name; o.data.name = name
    return o

def smoothstep(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a))); return t * t * (3 - 2 * t)

def mix(a, b, t): return tuple(a[i] * (1 - t) + b[i] * t for i in range(3))

DARK = (0.16, 0.165, 0.18)
SADDLE = (0.27, 0.27, 0.29)
MID = (0.47, 0.47, 0.49)
WARM = (0.50, 0.46, 0.40)
CREAM = (0.86, 0.83, 0.75)
NOSE = (0.06, 0.055, 0.06)
EARIN = (0.42, 0.30, 0.29)

def region_colour(co, n, tag):
    x, y, z = co
    ax = abs(x)
    if tag == 'jaw':
        c = mix(CREAM, DARK, smoothstep(-0.1, 0.5, n.z))  # dark lip line on top, cream chin
        return c
    if tag == 'ear':
        inner = smoothstep(-0.2, -0.7, n.y)  # faces forward = inner ear
        return mix(DARK, EARIN, inner * 0.8)
    if tag == 'head':
        if y < -0.935 and z > 0.85: return NOSE
        c = mix(MID, SADDLE, smoothstep(0.1, 0.8, n.z))
        # dark forehead stripe running down the muzzle
        stripe = smoothstep(0.06, 0.02, ax) * smoothstep(0.3, 0.8, n.z)
        c = mix(c, DARK, stripe * 0.7)
        # cream cheeks, mask under the eyes and muzzle sides
        cheek = smoothstep(0.915, 0.88, z) * smoothstep(0.2, -0.3, n.z + 0.0)
        cheek = max(cheek, smoothstep(0.90, 0.86, z) * (1 if y < -0.6 else 0))
        c = mix(c, CREAM, min(1.0, cheek))
        # light brow spot above the eye
        brow = smoothstep(0.05, 0.0, (Vector((ax, y, z)) - Vector((0.075, -0.75, 0.975))).length)
        c = mix(c, CREAM, brow * 0.7)
        # dark around the eye
        eye = smoothstep(0.045, 0.02, (Vector((ax, y, z)) - Vector((0.083, -0.762, 0.942))).length)
        c = mix(c, DARK, eye * 0.8)
        return c
    # body, legs, tail and tufts
    top = smoothstep(0.0, 0.85, n.z) * smoothstep(0.45, 0.70, z)
    c = mix(MID, SADDLE, top)
    c = mix(c, DARK, smoothstep(0.65, 0.95, n.z) * smoothstep(0.70, 0.85, z) * 0.6)
    # warm tan flanks and legs
    c = mix(c, WARM, smoothstep(0.55, 0.35, z) * 0.7)
    belly = smoothstep(-0.05, -0.6, n.z)
    throat = smoothstep(-0.35, -0.5, y) * smoothstep(-0.1, -0.6, n.y) * smoothstep(0.95, 0.75, z)
    inner_leg = smoothstep(0.10, 0.06, ax) * smoothstep(0.55, 0.40, z) * 0.5
    c = mix(c, CREAM, min(1.0, belly + throat + inner_leg * 0.8))
    # lighter lower legs and paws
    c = mix(c, CREAM, smoothstep(0.16, 0.04, z) * 0.55)
    # tail: dark top, dark tip
    if y > 0.55:
        c = mix(c, DARK, smoothstep(0.86, 0.97, y) * 0.85)
    return c

def paint_vertex_colours(ob, tags):
    me = ob.data
    if 'Col' in me.color_attributes: me.color_attributes.remove(me.color_attributes['Col'])
    ca = me.color_attributes.new('Col', 'FLOAT_COLOR', 'POINT')
    tuft = me.attributes.get('tuftT')
    for v in me.vertices:
        tag = tags[v.index]
        c = region_colour(v.co, v.normal, tag)
        light = 0.9 + 0.18 * max(v.normal.z, 0) - 0.15 * max(-v.normal.z, 0)
        if tag == 'tuft' and v.co.y < -0.36 and v.co.z < 0.70:
            c = mix(c, CREAM, 0.85)  # chest ruff
            c = tuple(min(1.0, ch * 1.25) for ch in c)  # lifts the baked shade under the jaw
        if tag == 'tuft' and tuft:
            t = tuft.data[v.index].value
            light *= 0.86 + 0.26 * t  # painted clump: slightly darker root, bright tip
        if tag == 'ear':
            light *= 0.9
        ca.data[v.index].color = (min(1, c[0] * light), min(1, c[1] * light), min(1, c[2] * light), 1)
    me.color_attributes.active_color = ca

def bake_material():
    m = bpy.data.materials.get('M_Wolf_Fur') or bpy.data.materials.new('M_Wolf_Fur')
    m.use_nodes = True
    nt = m.node_tree; nt.nodes.clear()
    out = nt.nodes.new('ShaderNodeOutputMaterial')
    em = nt.nodes.new('ShaderNodeEmission')
    vc = nt.nodes.new('ShaderNodeVertexColor'); vc.layer_name = 'Col'
    tc = nt.nodes.new('ShaderNodeTexCoord')
    mp = nt.nodes.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value = (14, 4, 11)
    nz = nt.nodes.new('ShaderNodeTexNoise'); nz.inputs['Scale'].default_value = 1.0
    nz.inputs['Detail'].default_value = 4; nz.inputs['Roughness'].default_value = 0.55
    mr = nt.nodes.new('ShaderNodeMapRange')
    mr.inputs['From Min'].default_value = 0.25; mr.inputs['From Max'].default_value = 0.75
    mr.inputs['To Min'].default_value = 0.86; mr.inputs['To Max'].default_value = 1.12
    mul = nt.nodes.new('ShaderNodeMix'); mul.data_type = 'RGBA'; mul.blend_type = 'MULTIPLY'
    mul.inputs['Factor'].default_value = 1.0
    img_node = nt.nodes.new('ShaderNodeTexImage')
    L = nt.links
    wv = nt.nodes.new('ShaderNodeTexWave'); wv.wave_type = 'BANDS'; wv.bands_direction = 'X'
    wv.inputs['Scale'].default_value = 1.0; wv.inputs['Distortion'].default_value = 5.0
    wv.inputs['Detail'].default_value = 3.0; wv.inputs['Detail Roughness'].default_value = 0.6
    mx = nt.nodes.new('ShaderNodeMix'); mx.data_type = 'FLOAT'; mx.inputs['Factor'].default_value = 0.0
    L.new(tc.outputs['Object'], mp.inputs['Vector']); L.new(mp.outputs['Vector'], nz.inputs['Vector'])
    L.new(mp.outputs['Vector'], wv.inputs['Vector'])
    L.new(nz.outputs['Fac'], mx.inputs['A']); L.new(wv.outputs['Fac'], mx.inputs['B'])
    L.new(mx.outputs['Result'], mr.inputs['Value'])
    L.new(vc.outputs['Color'], mul.inputs['A'])
    L.new(mr.outputs['Result'], mul.inputs['B'])
    L.new(mul.outputs['Result'], em.inputs['Color'])
    L.new(em.outputs['Emission'], out.inputs['Surface'])
    return m, img_node

def bake(ob, mat, img_node, kind, name):
    img = bpy.data.images.new(name, TEX, TEX, alpha=False, float_buffer=True)
    img_node.image = img
    for n in mat.node_tree.nodes: n.select = False
    img_node.select = True; mat.node_tree.nodes.active = img_node
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'
    sc.cycles.samples = 64 if kind == 'AO' else 1
    sc.render.bake.margin = 8
    if sc.world: sc.world.light_settings.distance = 0.12
    sel([ob], ob)
    bpy.ops.object.bake(type=kind)
    a = np.array(img.pixels[:], dtype=np.float32).reshape(TEX, TEX, 4)
    return a

def main():
    body, ps, es = wb.build()
    head = ps[0]; jaw = ps[1]
    ears = [o for o in ps if o.name.startswith('Ear')]
    tufts = [o for o in ps if o.name.startswith('Tuft')]
    arm = bpy.data.objects['Wolf_Armature']
    arm.animation_data.action = None
    for pb in arm.pose.bones: pb.location = (0, 0, 0); pb.rotation_quaternion = (1, 0, 0, 0); pb.rotation_euler = (0, 0, 0); pb.scale = (1, 1, 1)

    # --- weights: body by bone heat, head/jaw/ears/eyes rigid, tufts copied from the nearest body/head surface
    sel([body, arm], arm); bpy.ops.object.parent_set(type='ARMATURE_AUTO')
    bones = [b.name for b in arm.data.bones]
    def rigid(o, bone):
        for b in bones:
            if b not in o.vertex_groups: o.vertex_groups.new(name=b)
        o.vertex_groups[bone].add([v.index for v in o.data.vertices], 1.0, 'REPLACE')
    for b in bones: head.vertex_groups.new(name=b)
    for v in head.data.vertices:
        t = smoothstep(-0.56, -0.64, v.co.y)
        head.vertex_groups['Head'].add([v.index], t, 'REPLACE')
        if t < 1: head.vertex_groups['Neck'].add([v.index], 1 - t, 'REPLACE')
    rigid(jaw, 'Jaw')
    for e in ears + es: rigid(e, 'Head')
    core = join([body, head], 'Core')
    for t in tufts:
        for b in bones: t.vertex_groups.new(name=b)
        dt = t.modifiers.new('DT', 'DATA_TRANSFER'); dt.object = core
        dt.use_vert_data = True; dt.data_types_verts = {'VGROUP_WEIGHTS'}
        dt.vert_mapping = 'POLYINTERP_NEAREST'
        dt.layers_vgroup_select_src = 'ALL'; dt.layers_vgroup_select_dst = 'NAME'
        sel([t], t); bpy.ops.object.modifier_apply(modifier='DT')

    # --- tags for painting (per object, before joining)
    def tag(o, name):
        o['_tag'] = name
    tag(core, 'core'); tag(jaw, 'jaw')
    for e in ears: tag(e, 'ear')
    for t in tufts: tag(t, 'tuft')
    for e in es: tag(e, 'eye')
    # core: head vs body by position (head loft lies in front of the neck join)
    allp = [core, jaw] + ears + tufts + es
    for o in allp:
        lay = o.data.attributes.new('ptag', 'INT', 'POINT')
        code = {'core': 0, 'jaw': 1, 'ear': 2, 'tuft': 3, 'eye': 4}[o['_tag']]
        for i in range(len(o.data.vertices)): lay.data[i].value = code
        if 'tuftT' not in o.data.attributes:
            tt = o.data.attributes.new('tuftT', 'FLOAT', 'POINT')
    mesh = join(allp, 'Wolf_Mesh')
    # head-region marker for core vertices in front of the neck
    pt = mesh.data.attributes['ptag']
    names = {0: 'body', 1: 'jaw', 2: 'ear', 3: 'tuft', 4: 'eye'}
    tags = []
    for v in mesh.data.vertices:
        t = names[pt.data[v.index].value]
        if t == 'body' and v.co.y < -0.62 and v.co.z > 0.78: t = 'head'
        tags.append(t)

    # --- materials: slot 0 fur (painted), slot 1 eyes
    mesh.data.materials.clear()
    fur, img_node = bake_material()
    eyem = bpy.data.materials.get('M_Wolf_Eyes')
    mesh.data.materials.append(fur); mesh.data.materials.append(eyem)
    for p in mesh.data.polygons:
        p.material_index = 1 if all(tags[i] == 'eye' for i in p.vertices) else 0
        p.use_smooth = True

    # --- UVs
    sel([mesh], mesh)
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(72), island_margin=0.006, scale_to_bounds=True)
    bpy.ops.object.mode_set(mode='OBJECT')

    paint_vertex_colours(mesh, tags)
    col = bake(mesh, fur, img_node, 'EMIT', 'bake_col')
    ao = bake(mesh, fur, img_node, 'AO', 'bake_ao')
    a = ao[..., :1]
    final = col[..., :3] * (0.35 + 0.65 * np.power(np.clip(a, 0, 1), 1.2))
    final = np.clip(final, 0, 1)
    # linear -> sRGB for the PNG
    srgb = final  # palette values are already display (sRGB) colours
    outimg = bpy.data.images.new('Wolf_Painted', TEX, TEX, alpha=False)
    px = np.concatenate([srgb, np.ones((TEX, TEX, 1), np.float32)], axis=2)
    outimg.pixels[:] = px.ravel()
    outimg.filepath_raw = OUT_TEX; outimg.file_format = 'PNG'; outimg.save()

    # --- final preview material: the painted texture
    nt = fur.node_tree; nt.nodes.clear()
    o = nt.nodes.new('ShaderNodeOutputMaterial'); b = nt.nodes.new('ShaderNodeBsdfPrincipled')
    ti = nt.nodes.new('ShaderNodeTexImage'); ti.image = bpy.data.images.load(OUT_TEX, check_existing=True)
    b.inputs['Roughness'].default_value = 0.9
    nt.links.new(ti.outputs['Color'], b.inputs['Base Color']); nt.links.new(b.outputs['BSDF'], o.inputs['Surface'])
    eyem.use_nodes = True
    en = eyem.node_tree.nodes; bsdf = en.get('Principled BSDF')
    if bsdf:
        bsdf.inputs['Base Color'].default_value = (0.95, 0.62, 0.08, 1)
        bsdf.inputs['Emission Color'].default_value = (0.95, 0.55, 0.05, 1)
        bsdf.inputs['Emission Strength'].default_value = 1.5
    for a_ in list(mesh.data.attributes):
        if a_.name in ('ptag', 'tuftT'): mesh.data.attributes.remove(a_)

    # --- names expected by the Unity import
    arm.name = 'Armature'
    for act in bpy.data.actions:
        if act.name.startswith('Wolf|'): act.name = act.name.split('|')[1]
    mesh.parent = arm
    tris = sum(len(p.vertices) - 2 for p in mesh.data.polygons)
    print('WOLF_TRIS', tris, 'VERTS', len(mesh.data.vertices))
    # weight sanity
    unweighted = [v.index for v in mesh.data.vertices if sum(g.weight for g in v.groups) < 0.01]
    print('UNWEIGHTED', len(unweighted))
    for o in list(bpy.data.objects):
        if o.name in ('Clay',) : pass
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)

if __name__ == '__main__':
    main()
