# Castle of Dice: new Grey Wolf body. Builds an organic low-poly wolf on the EXISTING Wolf_Armature
# (bones and actions unchanged), run in background Blender on a copy of BlenderSources/Wolf.blend.
import bpy, bmesh, math, mathutils, sys
from mathutils import Vector
sys.path.insert(0, r'D:\Unity\Blender_Scenes\Wolf')

def clear_old():
    for n in ('Wolf_Mesh', 'SheetCam2'):
        o = bpy.data.objects.get(n)
        if o: bpy.data.objects.remove(o, do_unlink=True)

def skin_mesh(name, verts, edges, radii, root=0, subsurf=1):
    me = bpy.data.meshes.new(name)
    me.from_pydata([Vector(v) for v in verts], edges, [])
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    sk = ob.modifiers.new('Skin', 'SKIN')
    sk.use_smooth_shade = True
    sk.branch_smoothing = 0.6
    for i, r in enumerate(radii):
        d = me.skin_vertices[0].data[i]
        d.radius = r
        d.use_root = (i == root)
    if subsurf:
        ss = ob.modifiers.new('Sub', 'SUBSURF'); ss.levels = subsurf; ss.render_levels = subsurf
    bpy.context.view_layer.objects.active = ob
    for m in list(ob.modifiers):
        bpy.ops.object.modifier_apply(modifier=m.name)
    return ob

# ---- body graph (wolf faces -Y, x = left/right) ----
V = []; E = []; R = []
def add(p, r, link=None):
    V.append(p); R.append(r)
    i = len(V) - 1
    if link is not None: E.append((link, i))
    return i

chest = add((0, -0.30, 0.63), (0.18, 0.25))
withers = add((0, -0.13, 0.66), (0.155, 0.21), chest)
waist = add((0, 0.12, 0.67), (0.125, 0.155), withers)
rump = add((0, 0.38, 0.665), (0.14, 0.16), waist)
tb = add((0, 0.55, 0.66), (0.07, 0.07), rump)
t1 = add((0, 0.69, 0.585), (0.11, 0.11), tb)
t2 = add((0, 0.83, 0.45), (0.115, 0.115), t1)
t3 = add((0, 0.94, 0.30), (0.035, 0.035), t2)
neckb = add((0, -0.46, 0.76), (0.165, 0.20), chest)
neck = add((0, -0.585, 0.865), (0.13, 0.145), neckb)
for s in (1, -1):
    sh = add((0.10 * s, -0.30, 0.58), (0.085, 0.11), chest)
    el = add((0.115 * s, -0.26, 0.37), (0.06, 0.06), sh)
    wr = add((0.115 * s, -0.29, 0.10), (0.037, 0.037), el)
    pw = add((0.115 * s, -0.35, 0.033), (0.058, 0.034), wr)
    hp = add((0.105 * s, 0.40, 0.58), (0.095, 0.12), rump)
    kn = add((0.121 * s, 0.30, 0.40), (0.07, 0.075), hp)
    hk = add((0.121 * s, 0.46, 0.19), (0.036, 0.04), kn)
    ft = add((0.121 * s, 0.43, 0.06), (0.035, 0.035), hk)
    pw2 = add((0.121 * s, 0.37, 0.033), (0.058, 0.034), ft)

def cone(name, base, tip, r, verts=5, flat=1.0, up=(0, 0, 1)):
    """Low-poly fur tuft / ear: a cone from base to tip, flattened across 'up' by flat."""
    base = Vector(base); tip = Vector(tip)
    bm = bmesh.new()
    d = (tip - base).normalized()
    u = Vector(up); side = d.cross(u).normalized(); u = side.cross(d).normalized()
    ring = []
    for i in range(verts):
        a = 2 * math.pi * i / verts
        ring.append(bm.verts.new(base + side * math.cos(a) * r + u * math.sin(a) * r * flat))
    t = bm.verts.new(tip)
    for i in range(verts):
        bm.faces.new((ring[i], ring[(i + 1) % verts], t))
    bm.faces.new(list(reversed(ring)))
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
    for p in me.polygons: p.use_smooth = True
    return ob

def clump(name, base, tip, r, bend=(0, 0, 0), flat=0.4, up=(0, 0, 1), verts=6):
    """Curved fur clump: lens-shaped ring at base, smaller bent ring in the middle, point at tip."""
    base = Vector(base); tip = Vector(tip); bend = Vector(bend)
    d = (tip - base).normalized()
    u = Vector(up); side = d.cross(u)
    if side.length < 1e-4: side = d.cross(Vector((1, 0, 0)))
    side.normalize(); u = side.cross(d).normalized()
    mid = base.lerp(tip, 0.5) + bend
    bm = bmesh.new()
    tl = bm.verts.layers.float.new('tuftT')
    def ring(c, rr):
        return [bm.verts.new(c + side * math.cos(2 * math.pi * i / verts) * rr + u * math.sin(2 * math.pi * i / verts) * rr * flat) for i in range(verts)]
    r0 = ring(base, r); r1 = ring(mid, r * 0.62); t = bm.verts.new(tip)
    for i in range(verts):
        j = (i + 1) % verts
        bm.faces.new((r0[i], r0[j], r1[j], r1[i]))
        bm.faces.new((r1[i], r1[j], t))
    bm.faces.new(list(reversed(r0)))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for v in r0: v[tl] = 0.0
    for v in r1: v[tl] = 0.55
    t[tl] = 1.0
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
    for p in me.polygons: p.use_smooth = True
    return ob

_BVH = None
def surface_bvh(objs):
    from mathutils.bvhtree import BVHTree
    bm = bmesh.new()
    for o in objs:
        t = bmesh.new(); t.from_mesh(o.data); t.transform(o.matrix_world)
        me = bpy.data.meshes.new('tmp'); t.to_mesh(me); t.free(); bm.from_mesh(me); bpy.data.meshes.remove(me)
    tree = BVHTree.FromBMesh(bm); bm.free(); return tree

def tuft(name, near, back, length, r, lift=0.22, flat=0.32, sink=0.55, verts=6):
    """Fur clump that starts on the body surface nearest 'near' and lies along 'back', lifted by 'lift'."""
    p, n, _, _ = _BVH.find_nearest(Vector(near))
    b = Vector(back).normalized()
    t = (b - n * b.dot(n)).normalized()
    lift *= 0.75
    d = (t * (1 - lift) + n * lift).normalized()
    base = p - n * r * sink
    tip = p + d * length
    return clump(name, base, tip, r, n * length * 0.06, flat, n, verts)

def parts(body, head):
    global _BVH
    _BVH = surface_bvh([body, head])
    out = []
    jv = [(0, -0.72, 0.845), (0, -0.81, 0.836), (0, -0.885, 0.838)]
    out.append(skin_mesh('Wolf_JawPart', jv, [(0, 1), (1, 2)], [(0.07, 0.042), (0.048, 0.028), (0.03, 0.018)], 0, 1))
    B = (0, 1, 0); D = (0, 0.3, -1)
    for s in (1, -1):
        out.append(clump('Ear', (0.075 * s, -0.665, 0.985), (0.115 * s, -0.645, 1.11), 0.058, (0.0, 0.012, 0), 0.38, (0, 1, 0), 4))
        # cheek ruff
        out.append(tuft('Tuft', (0.14 * s, -0.69, 0.90), (0.5 * s, 1, -0.2), 0.13, 0.045, 0.35))
        out.append(tuft('Tuft', (0.12 * s, -0.66, 0.84), (0.4 * s, 1, -0.6), 0.13, 0.045, 0.35))
        # neck mane, three rows
        for (y, z, L, r) in ((-0.58, 0.97, 0.18, 0.07), (-0.55, 0.86, 0.18, 0.075), (-0.52, 0.74, 0.17, 0.07),
                             (-0.44, 0.92, 0.17, 0.07), (-0.42, 0.80, 0.17, 0.07), (-0.40, 0.66, 0.15, 0.065)):
            out.append(tuft('Tuft', (0.15 * s, y, z), (0.15 * s, 1, -0.15), L, r, 0.2))
        # elbow, haunch, belly fringe
        out.append(tuft('Tuft', (0.14 * s, 0.33, 0.52), (0, 1, -0.6), 0.12, 0.045, 0.2))
        # tail fluff
        out.append(tuft('Tuft', (0.08 * s, 0.70, 0.60), (0.2 * s, 1, -0.6), 0.14, 0.05, 0.2))
        out.append(tuft('Tuft', (0.09 * s, 0.82, 0.46), (0.2 * s, 0.6, -1), 0.13, 0.045, 0.2))
    # chest ruff
    out.append(tuft('Tuft', (0, -0.55, 0.64), D, 0.20, 0.08, 0.15, 0.45))
    out.append(tuft('Tuft', (0.07, -0.50, 0.55), D, 0.17, 0.06, 0.15, 0.45))
    out.append(tuft('Tuft', (-0.07, -0.50, 0.55), D, 0.17, 0.06, 0.15, 0.45))
    # crest along the back of the head, neck and shoulders
    for (y, z, L, r) in ((-0.62, 1.02, 0.15, 0.055), (-0.50, 0.98, 0.17, 0.065), (-0.36, 0.92, 0.17, 0.065), (-0.20, 0.86, 0.15, 0.06)):
        out.append(tuft('Tuft', (0, y, z), B, L, r, 0.15, 0.4))
    # tail tip
    out.append(tuft('Tuft', (0, 0.93, 0.33), (0, 0.5, -1), 0.12, 0.06, 0.1, 0.7))
    return out

def eyes():
    out = []
    for s in (1, -1):
        bpy.ops.mesh.primitive_uv_sphere_add(segments=8, ring_count=6, radius=0.019, location=(0.083 * s, -0.762, 0.942))
        e = bpy.context.active_object; e.name = 'Eye'; e.scale = (0.7, 1.0, 0.75)
        e.rotation_euler = (0, 0, math.radians(-35 * s))
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
        bpy.ops.object.shade_smooth()
        out.append(e)
    return out

HEAD = [  # y, z centre, half width, half height top, half height bottom
    (-0.57, 0.885, 0.10, 0.10, 0.10),
    (-0.63, 0.915, 0.13, 0.105, 0.10),
    (-0.69, 0.93, 0.14, 0.095, 0.09),
    (-0.74, 0.925, 0.115, 0.08, 0.08),
    (-0.785, 0.905, 0.085, 0.06, 0.07),
    (-0.84, 0.885, 0.068, 0.045, 0.055),
    (-0.90, 0.877, 0.058, 0.04, 0.045),
    (-0.945, 0.877, 0.045, 0.034, 0.036),
    (-0.965, 0.878, 0.025, 0.02, 0.022),
]

def loft(name, sections, n=12, expo=2.6, subsurf=1):
    bm = bmesh.new(); rings = []
    for (y, zc, w, ht, hb) in sections:
        ring = []
        for i in range(n):
            a = 2 * math.pi * i / n
            c, sn = math.cos(a), math.sin(a)
            x = w * math.copysign(abs(c) ** (2 / expo), c)
            zz = math.copysign(abs(sn) ** (2 / expo), sn) * (ht if sn > 0 else hb)
            ring.append(bm.verts.new((x, y, zc + zz)))
        rings.append(ring)
    for a, b in zip(rings, rings[1:]):
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((a[i], a[j], b[j], b[i]))
    bm.faces.new(list(reversed(rings[0]))); bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
    for p in me.polygons: p.use_smooth = True
    if subsurf:
        ss = ob.modifiers.new('Sub', 'SUBSURF'); ss.levels = subsurf
        bpy.context.view_layer.objects.active = ob
        bpy.ops.object.modifier_apply(modifier='Sub')
    return ob

def build():
    clear_old()
    body = skin_mesh('Wolf_Body', V, E, R, root=chest, subsurf=1)
    head = loft('Wolf_Head', HEAD)
    return body, [head] + parts(body, head), eyes()

if __name__ == '__main__':
    body, ps, es = build()
    def clay(n, c):
        m = bpy.data.materials.new(n); m.use_nodes = True
        m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = c
        return m
    m = clay('Clay', (0.45, 0.45, 0.48, 1))
    for o in [body] + ps: o.data.materials.append(m)
    me = clay('EyeClay', (0.9, 0.6, 0.05, 1))
    for o in es: o.data.materials.append(me)
    import wolf_render
    for ob in bpy.data.objects:
        if ob.type == 'CAMERA': ob.hide_render = True
    arm = bpy.data.objects['Wolf_Armature']; arm.animation_data.action = None
    print('TRIS', sum(len(p.vertices) - 2 for p in body.data.polygons))
    wolf_render.render_set(sys.argv[-1] if sys.argv[-1].startswith('v') else 'v2', r'D:\Unity\_shots\2026-11-30_wolf\wip', views=['side', 'q34', 'head'])
