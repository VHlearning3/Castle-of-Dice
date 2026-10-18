# Village-style pass: a finer Cursed Fountain and courtyard brazier for Zone 3.
#   blender -b --factory-startup --python BlenderSources/VillageStyle_CourtyardProps.py -- <out_dir>
# Builds both props from code (metres, Z up), saves BlenderSources/VillageStyle_CourtyardProps.blend and writes
# <out_dir>/Prop_CursedFountain.json and Prop_Brazier.json: one triangle list per material slot, in the slot
# order of the existing Unity meshes (Fountain: Stone, StoneLight, StoneDark, WaterGreen, StoneStatue, GemGreen;
# Brazier: Iron, Coals, Flame). VillageStyleBuild writes them into those mesh assets, so the scene is untouched.
# Surfaces come from the village-style triplanar materials; UV v only matters for the flames (0 base .. 1 tip).
import bpy, bmesh, math, json, os, sys, random
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = argv[0] if argv else os.path.join(HERE, "..", "ArtSources", "VillageStyle", "Meshes")
os.makedirs(OUT, exist_ok=True)
random.seed(11)

bpy.ops.wm.read_factory_settings(use_empty=True)
TAU = math.pi * 2


class Prop:
    """Collects triangles per slot: (positions, normals, uv) per corner, flat or smooth by group."""

    def __init__(self, name, slots):
        self.name, self.slots = name, slots
        self.bm = {s: bmesh.new() for s in slots}
        self.uvv = {s: [] for s in slots}   # per bmesh vertex: v coordinate

    def add(self, slot, verts, faces, v=None):
        bm = self.bm[slot]
        base = len(bm.verts)
        bv = [bm.verts.new(p) for p in verts]
        self.uvv[slot].extend(v if v is not None else [0.0] * len(verts))
        for f in faces:
            try:
                bm.faces.new([bv[i] for i in f])
            except ValueError:
                pass
        return base

    def export(self, smooth_angle=35.0):
        out = {"name": self.name, "submeshes": []}
        coll = bpy.data.collections.new(self.name)
        bpy.context.scene.collection.children.link(coll)
        for s in self.slots:
            bm = self.bm[s]
            bm.verts.index_update()
            bm.verts.ensure_lookup_table()
            uvl = bm.loops.layers.uv.new("uv")
            vv = self.uvv[s]
            for f in bm.faces:
                for l in f.loops:
                    l[uvl].uv = (0.0, vv[l.vert.index])
            me = bpy.data.meshes.new(self.name + "_" + s)
            bm.to_mesh(me)
            ob = bpy.data.objects.new(self.name + "_" + s, me)
            coll.objects.link(ob)
            # flat faces, smooth only across shallow angles (low-poly look)
            for p in me.polygons:
                p.use_smooth = True
            me.set_sharp_from_angle(angle=math.radians(smooth_angle))
            me.calc_loop_triangles()
            uv = me.uv_layers.active.data
            P, N, U = [], [], []
            for tri in me.loop_triangles:
                for li in reversed(tri.loops):   # Blender (x, y, z) Z up -> Unity (x, z, y) is a mirror: reverse the corners to keep faces front-facing
                    lp = me.loops[li]
                    co = me.vertices[lp.vertex_index].co
                    n = lp.normal
                    P += [co.x, co.z, co.y]
                    N += [n.x, n.z, n.y]
                    U += [uv[li].uv[0], uv[li].uv[1]]
            out["submeshes"].append({"slot": s, "positions": P, "normals": N, "uvs": U})
        with open(os.path.join(OUT, self.name + ".json"), "w") as fh:
            json.dump(out, fh)
        print("EXPORTED", self.name, [len(m["positions"]) // 9 for m in out["submeshes"]], "triangles")


# ------------------------------------------------------------------ shape helpers

def ring(n, r, z, rot=0.0, cx=0.0, cy=0.0):
    return [Vector((cx + r * math.cos(rot + TAU * i / n), cy + r * math.sin(rot + TAU * i / n), z)) for i in range(n)]


def lathe(prop, slot, profile, n, rot=0.0, cap_top=False, cap_bottom=False, center=(0.0, 0.0), v=None):
    """profile: [(radius, z), ...] bottom to top; quads between rings, optional caps."""
    verts, faces, vs = [], [], []
    for k, (r, z) in enumerate(profile):
        verts += ring(n, r, z, rot, center[0], center[1])
        vs += [v[k] if v else 0.0] * n
    for k in range(len(profile) - 1):
        a, b = k * n, (k + 1) * n
        for i in range(n):
            j = (i + 1) % n
            faces.append((a + i, a + j, b + j, b + i))
    if cap_bottom:
        faces.append(tuple(reversed(range(0, n))))
    if cap_top:
        top = (len(profile) - 1) * n
        faces.append(tuple(range(top, top + n)))
    prop.add(slot, verts, faces, vs)


def box(prop, slot, c, size, rz=0.0, bevel=0.0):
    hx, hy, hz = size[0] / 2, size[1] / 2, size[2] / 2
    m = Matrix.Rotation(rz, 4, 'Z')
    if bevel <= 0:
        pts = [(-hx, -hy, -hz), (hx, -hy, -hz), (hx, hy, -hz), (-hx, hy, -hz), (-hx, -hy, hz), (hx, -hy, hz), (hx, hy, hz), (-hx, hy, hz)]
        verts = [Vector(c) + m @ Vector(p) for p in pts]
        faces = [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
        prop.add(slot, verts, faces)
        return
    # chamfered box: a lathe of 4 sides with a bevelled top and bottom edge
    r = math.hypot(hx, hy)
    lathe_box = [(r - bevel * 1.4, -hz), (r, -hz + bevel), (r, hz - bevel), (r - bevel * 1.4, hz)]
    verts, faces = [], []
    for k, (rr, z) in enumerate(lathe_box):
        sx, sy = hx * rr / r, hy * rr / r
        for (px, py) in ((-sx, -sy), (sx, -sy), (sx, sy), (-sx, sy)):
            verts.append(Vector(c) + m @ Vector((px, py, z)))
    for k in range(3):
        a, b = k * 4, (k + 1) * 4
        for i in range(4):
            j = (i + 1) % 4
            faces.append((a + i, a + j, b + j, b + i))
    faces.append((3, 2, 1, 0))
    faces.append((12, 13, 14, 15))
    prop.add(slot, verts, faces)


def octa_ring(prop, slot, r_out, r_in, z0, z1, n=8, rot=math.pi / 8):
    """A flat ring (wall) between two octagons, closed on all four sides."""
    o0, o1, i0, i1 = ring(n, r_out, z0, rot), ring(n, r_out, z1, rot), ring(n, r_in, z0, rot), ring(n, r_in, z1, rot)
    verts = o0 + o1 + i0 + i1
    faces = []
    for i in range(n):
        j = (i + 1) % n
        faces.append((i, j, n + j, n + i))                      # outer wall
        faces.append((2 * n + j, 2 * n + i, 3 * n + i, 3 * n + j))  # inner wall
        faces.append((n + i, n + j, 3 * n + j, 3 * n + i))      # top
        faces.append((j, i, 2 * n + i, 2 * n + j))              # bottom
    prop.add(slot, verts, faces)


def disc(prop, slot, r, z, n=8, rot=math.pi / 8, v=0.0):
    verts = ring(n, r, z, rot)
    prop.add(slot, verts, [tuple(range(n))], [v] * n)


def rock(prop, slot, c, r, squash=0.6, seed=0):
    rnd = random.Random(seed)
    bmr = bmesh.new()
    bmesh.ops.create_icosphere(bmr, subdivisions=1, radius=r)
    verts = []
    for v in bmr.verts:
        p = v.co.copy()
        p *= 0.8 + 0.4 * rnd.random()
        p.z *= squash
        verts.append(Vector(c) + p)
    faces = [tuple(v.index for v in f.verts) for f in bmr.faces]
    bmr.free()
    prop.add(slot, verts, faces)


# ------------------------------------------------------------------ the Cursed Fountain

F = Prop("Prop_CursedFountain", ["Stone", "StoneLight", "StoneDark", "WaterGreen", "StoneStatue", "GemGreen"])
R8 = math.pi / 8
# plinth step and basin
lathe(F, "StoneDark", [(7.55, 0.0), (7.55, 0.18), (7.35, 0.26)], 8, R8, cap_top=True)
octa_ring(F, "Stone", 7.05, 6.35, 0.26, 0.92)
# coping: a bevelled lip that overhangs the wall a little
lathe(F, "StoneLight", [(7.05, 0.92), (7.28, 0.98), (7.28, 1.1), (7.12, 1.18), (6.3, 1.18), (6.22, 1.1), (6.22, 0.98), (6.35, 0.92)], 8, R8)
# corner posts with pyramid caps
for i in range(8):
    a = R8 + TAU * i / 8
    c = (6.75 * math.cos(a), 6.75 * math.sin(a))
    box(F, "Stone", (c[0], c[1], 1.42), (0.62, 0.62, 0.5), a, bevel=0.06)
    lathe(F, "StoneLight", [(0.5, 1.67), (0.5, 1.75), (0.05, 2.05)], 4, a + math.pi / 4, center=c, cap_bottom=True)
# water in the basin
disc(F, "WaterGreen", 6.36, 0.78)
# central pedestal: base drum, column, mid bowl, upper column, top bowl
lathe(F, "StoneDark", [(1.55, 0.26), (1.55, 0.55), (1.35, 0.68), (1.12, 0.68)], 8, R8, cap_top=True)
lathe(F, "Stone", [(1.0, 0.68), (0.9, 1.25), (0.78, 1.55)], 8, R8)
lathe(F, "StoneLight", [(0.78, 1.55), (1.2, 1.62), (2.05, 1.82), (2.45, 2.02), (2.5, 2.14), (2.32, 2.16), (1.4, 2.0), (0.4, 1.95)], 12, 0.0, cap_top=True)
disc(F, "WaterGreen", 2.3, 2.1, n=12, rot=0.0)
lathe(F, "Stone", [(0.42, 2.0), (0.36, 2.6), (0.42, 2.9)], 8, R8)
lathe(F, "StoneLight", [(0.42, 2.9), (0.85, 2.98), (1.12, 3.16), (1.14, 3.26), (1.0, 3.27), (0.3, 3.2)], 10, 0.0, cap_top=True)
disc(F, "WaterGreen", 1.02, 3.22, n=10, rot=0.0)
# water falling from the bowls: thin curved streams
for i in range(4):
    a = TAU * i / 4 + 0.4
    pts = []
    for t in (0.0, 0.25, 0.5, 0.75, 1.0):
        rr = 1.12 + 0.55 * t
        pts.append((rr, 3.22 - 1.1 * t * t))
    for k in range(len(pts) - 1):
        (r0, z0), (r1, z1) = pts[k], pts[k + 1]
        p0 = Vector((r0 * math.cos(a), r0 * math.sin(a), z0)); p1 = Vector((r1 * math.cos(a), r1 * math.sin(a), z1))
        mid = (p0 + p1) / 2; d = p1 - p0
        box(F, "WaterGreen", mid, (0.12, 0.05, d.length + 0.04), 0.0)
for i in range(8):
    a = TAU * i / 8 + 0.2
    for k in range(5):
        t0, t1 = k / 5, (k + 1) / 5
        r0, r1 = 2.5 + 0.9 * t0, 2.5 + 0.9 * t1
        z0, z1 = 2.12 - 1.35 * t0 * t0, 2.12 - 1.35 * t1 * t1
        p0 = Vector((r0 * math.cos(a), r0 * math.sin(a), z0)); p1 = Vector((r1 * math.cos(a), r1 * math.sin(a), z1))
        d = p1 - p0
        rot = Vector((0, 0, 1)).rotation_difference(d.normalized()).to_matrix().to_4x4()
        bms = bmesh.new()
        bmesh.ops.create_cone(bms, cap_ends=False, segments=5, radius1=0.07, radius2=0.06, depth=d.length + 0.02)
        verts = [(p0 + d / 2) + (rot @ v.co) for v in bms.verts]
        faces = [tuple(v.index for v in f.verts) for f in bms.faces]
        bms.free()
        F.add("WaterGreen", verts, faces)
# the cursed statue: a hooded figure lifting the green gem
STATUE_Z = 3.2
_marks = {s: len(F.bm[s].verts) for s in ("StoneStatue", "StoneDark", "GemGreen")}
lathe(F, "StoneStatue", [(0.62, 3.2), (0.6, 3.35), (0.5, 3.8), (0.42, 4.25), (0.36, 4.5), (0.26, 4.62)], 8, 0.0, cap_bottom=True)
for i in range(8):   # robe folds
    a = TAU * i / 8
    box(F, "StoneStatue", (0.5 * math.cos(a), 0.5 * math.sin(a), 3.75), (0.12, 0.09, 0.95), a, bevel=0.02)
hood = bmesh.new()
bmesh.ops.create_uvsphere(hood, u_segments=8, v_segments=6, radius=0.3)
hv = [Vector((0.0, -0.03, 4.82)) + Vector((v.co.x, v.co.y * 1.05, v.co.z * 1.15)) for v in hood.verts]
hf = [tuple(v.index for v in f.verts) for f in hood.faces]
hood.free()
F.add("StoneStatue", hv, hf)
box(F, "StoneDark", (0.0, -0.23, 4.78), (0.26, 0.08, 0.3), 0.0)          # dark face opening
for side in (-1, 1):   # arms raised to hold the gem
    shoulder = Vector((0.3 * side, 0.0, 4.55)); hand = Vector((0.16 * side, -0.12, 5.25))
    d = hand - shoulder
    rot = Vector((0, 0, 1)).rotation_difference(d.normalized()).to_matrix().to_4x4()
    bma = bmesh.new()
    bmesh.ops.create_cone(bma, cap_ends=True, segments=6, radius1=0.11, radius2=0.08, depth=d.length)
    F.add("StoneStatue", [(shoulder + d / 2) + (rot @ v.co) for v in bma.verts], [tuple(v.index for v in f.verts) for f in bma.faces])
    bma.free()
gem = bmesh.new()
bmesh.ops.create_cone(gem, cap_ends=True, segments=6, radius1=0.24, radius2=0.0, depth=0.34)
gv = [Vector((0.0, -0.1, 5.58)) + v.co for v in gem.verts]
F.add("GemGreen", gv, [tuple(v.index for v in f.verts) for f in gem.faces])
gem.free()
gem = bmesh.new()
bmesh.ops.create_cone(gem, cap_ends=True, segments=6, radius1=0.0, radius2=0.24, depth=0.22)
F.add("GemGreen", [Vector((0.0, -0.1, 5.3)) + v.co for v in gem.verts], [tuple(v.index for v in f.verts) for f in gem.faces])
gem.free()
# the statue reads too tall for the bowls: shrink it to 70 % about the top bowl
for s, start in _marks.items():
    bm = F.bm[s]
    bm.verts.ensure_lookup_table()
    for k in range(start, len(bm.verts)):
        p = bm.verts[k].co
        bm.verts[k].co = Vector((p.x * 0.7, p.y * 0.7, STATUE_Z + (p.z - STATUE_Z) * 0.7))
# a few loose stones and moss-dark blocks round the plinth
for i in range(10):
    a = random.random() * TAU; r = 7.7 + random.random() * 0.5
    rock(F, "StoneDark", (r * math.cos(a), r * math.sin(a), 0.08), 0.18 + random.random() * 0.12, seed=i)
F.export()

# ------------------------------------------------------------------ the courtyard brazier

B = Prop("Prop_Brazier", ["Iron", "Coals", "Flame"])
lathe(B, "Iron", [(0.5, 0.0), (0.5, 0.06), (0.42, 0.1), (0.2, 0.16)], 8, R8, cap_top=True)       # foot
lathe(B, "Iron", [(0.13, 0.16), (0.11, 0.6), (0.13, 0.95)], 8, R8)                             # stem
for z in (0.22, 0.58, 0.92):                                                                   # collars
    lathe(B, "Iron", [(0.13, z - 0.03), (0.19, z - 0.01), (0.19, z + 0.03), (0.13, z + 0.05)], 8, R8)
for i in range(4):                                                                             # side scrolls
    a = TAU * i / 4 + R8
    box(B, "Iron", (0.24 * math.cos(a), 0.24 * math.sin(a), 0.75), (0.05, 0.05, 0.42), a)
lathe(B, "Iron", [(0.12, 0.95), (0.3, 1.0), (0.52, 1.12), (0.66, 1.3), (0.7, 1.4), (0.62, 1.42), (0.5, 1.28), (0.25, 1.15), (0.0, 1.13)], 10, 0.0)
for i in range(10):                                                                            # rivets on the rim
    a = TAU * i / 10
    box(B, "Iron", (0.69 * math.cos(a), 0.69 * math.sin(a), 1.36), (0.05, 0.05, 0.05), a)
for i in range(12):                                                                            # coals heaped in the bowl
    a = random.random() * TAU; r = random.random() * 0.45
    rock(B, "Coals", (r * math.cos(a), r * math.sin(a), 1.28 + 0.1 * (1 - r / 0.45)), 0.12 + random.random() * 0.06, squash=0.7, seed=100 + i)
# flames: bent tongues, v runs 0 at the base to 1 at the tip (the flame material tints the tip)
def tongue(c, height, radius, bend, turn, seed):
    rnd = random.Random(seed)
    prof, vs = [], []
    steps = 6
    for k in range(steps + 1):
        t = k / steps
        prof.append((radius * (1 - t) ** 0.75 * (1 + 0.25 * math.sin(t * 7 + seed)), height * t))
        vs.append(t)
    verts, faces, vv = [], [], []
    n = 6
    for k, (r, z) in enumerate(prof):
        t = k / steps
        off = Vector((bend * t * t * math.cos(turn), bend * t * t * math.sin(turn), 0))
        for i in range(n):
            a = TAU * i / n + rnd.random() * 0.2
            verts.append(Vector(c) + off + Vector((r * math.cos(a), r * math.sin(a), z)))
            vv.append(vs[k])
    for k in range(steps):
        a0, b0 = k * n, (k + 1) * n
        for i in range(n):
            j = (i + 1) % n
            faces.append((a0 + i, a0 + j, b0 + j, b0 + i))
    B.add("Flame", verts, faces, vv)

tongue((0.0, 0.0, 1.32), 1.0, 0.36, 0.12, 0.3, 1)
for i in range(5):
    a = TAU * i / 5 + 0.5
    tongue((0.26 * math.cos(a), 0.26 * math.sin(a), 1.3), 0.55 + 0.2 * random.random(), 0.17, 0.12, a, 10 + i)
B.export(smooth_angle=50.0)

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "VillageStyle_CourtyardProps.blend"))
