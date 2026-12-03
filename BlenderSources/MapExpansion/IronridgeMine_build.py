# Builds the Ironridge Mine props for Castle of Dice (map expansion, 2026-12-03).
#
# Headless only:
#   blender.exe -b --factory-startup --python BlenderSources/MapExpansion/IronridgeMine_build.py -- [--no-render]
# Exports one FBX per prop to Assets/Models/MapExpansion/IronridgeMine and renders a preview of each to
# D:\Unity\_shots\2026-12-03_map-expansion\IronridgeMine\blender (skipped with --no-render).
#
# Blender is Z-up, metres at game scale (heroes stand about 2.5 m). Every prop's front faces -Y and its origin
# sits on the ground at its centre. Flat shaded, no UVs: Unity puts CastleOfDice/Village Triplanar materials on
# the material names below (IronridgeMineSetup.cs).
#   Mine_Portal          timber mine mouth: two frames, knee braces, roof and side lagging, sign with crossed
#                        picks, two lantern hooks with lit lanterns (clear opening about 4.4 x 3.7 m)
#   Mine_Portal_Old      the same mouth without lanterns (the boarded west drift)
#   Mine_Timber_Set      one support set for inside a tunnel
#   Mine_Boards          planks nailed across a mouth
#   Rail_Straight        4 m of track (1 m gauge), rail top at 0.215 m
#   Rail_Buffer          end of the line: short track and a buffer stop
#   Ore_Cart             plank tub with iron bands on four wheels, heaped with ore (wheels sit on the rail top)
#   Ore_Heap             a tipped pile of rock and ore
#   Lift_Headframe       timber headframe with sheave wheel and roof, hanging cage, shaft collar, back stays
#                        and the winch
#   Miners_Tent          A-frame canvas tent with bedroll
#   Miners_Tent_Fallen   the same tent with its back end collapsed
#   Lean_To              plank lean-to with a workbench, crates and a bucket
#   Tool_Rack            rack with picks, a shovel, a sledgehammer and a rope coil
#   Fire_Pit             cold fire: stone ring, ash, charred logs, iron tripod and pot
#   Pickaxe              one loose pickaxe (lying flat)
#   Trail_Gate           two posts and a cap beam with a hanging board, marks the path down to Elderwood
import bpy, bmesh, math, os, random, sys
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
OUT_DIR = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "Models", "MapExpansion", "IronridgeMine"))
SHOT_DIR = r"D:\Unity\_shots\2026-12-03_map-expansion\IronridgeMine\blender"
BLEND_PATH = os.path.join(HERE, "IronridgeMine.blend")
RENDER = "--no-render" not in sys.argv
random.seed(1203)


def mat(name, rgb, rough=0.85, metal=0.0, emit=None):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*rgb, 1)
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Metallic"].default_value = metal
    if emit is not None:
        bsdf.inputs["Emission Color"].default_value = (*emit, 1)
        bsdf.inputs["Emission Strength"].default_value = 3.0
    m.diffuse_color = (*rgb, 1)
    return m


TIMBER = mat("IR_Timber", (0.42, 0.29, 0.17))
TIMBER_DARK = mat("IR_TimberDark", (0.27, 0.19, 0.12))
PLANK = mat("IR_Plank", (0.55, 0.41, 0.26))
PLANK_GREY = mat("IR_PlankGrey", (0.47, 0.42, 0.36))
IRON = mat("IR_Iron", (0.20, 0.20, 0.23), 0.55, 0.6)
RUST = mat("IR_Rust", (0.45, 0.24, 0.14), 0.8, 0.3)
ROCK = mat("IR_Rock", (0.44, 0.44, 0.46))
ORE = mat("IR_Ore", (0.62, 0.36, 0.20))
CANVAS = mat("IR_Canvas", (0.72, 0.65, 0.50))
CANVAS_DARK = mat("IR_CanvasDark", (0.52, 0.46, 0.36))
ROPE = mat("IR_Rope", (0.60, 0.50, 0.32))
LAMP = mat("IR_LampGlow", (1.0, 0.72, 0.35), 0.4, 0.0, (1.0, 0.65, 0.25))
VOID = mat("IR_Void", (0.03, 0.03, 0.035), 1.0)
ASH = mat("IR_Ash", (0.55, 0.54, 0.52))
CHARCOAL = mat("IR_Charcoal", (0.10, 0.09, 0.09))
BLANKET = mat("IR_Blanket", (0.50, 0.20, 0.16))


def V(p):
    return Vector(p)


def jitter(v, j):
    return v + Vector((random.uniform(-j, j), random.uniform(-j, j), random.uniform(-j, j))) if j > 0 else v


class MB:
    """Collects flat-shaded faces into one bmesh with a material list."""

    def __init__(self):
        self.bm = bmesh.new()
        self.mats = []

    def mi(self, m):
        if m not in self.mats:
            self.mats.append(m)
        return self.mats.index(m)

    def _hexa(self, pts, m):
        """Eight points: bottom ring 0-3 (counter-clockwise seen from above), top ring 4-7."""
        idx = self.mi(m)
        vs = [self.bm.verts.new(p) for p in pts]
        for q in ((3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)):
            f = self.bm.faces.new([vs[i] for i in q])
            f.material_index = idx

    def box(self, c, size, m, rot=(0.0, 0.0, 0.0), jit=0.0):
        c = V(c)
        hx, hy, hz = size[0] / 2, size[1] / 2, size[2] / 2
        r = (Matrix.Rotation(rot[2], 3, 'Z') @ Matrix.Rotation(rot[1], 3, 'Y') @ Matrix.Rotation(rot[0], 3, 'X'))
        local = [(-hx, -hy, -hz), (hx, -hy, -hz), (hx, hy, -hz), (-hx, hy, -hz),
                 (-hx, -hy, hz), (hx, -hy, hz), (hx, hy, hz), (-hx, hy, hz)]
        self._hexa([jitter(r @ V(p) + c, jit) for p in local], m)

    @staticmethod
    def _basis(d):
        d = d.normalized()
        ref = Vector((0, 0, 1)) if abs(d.z) < 0.92 else Vector((0, 1, 0))
        side = d.cross(ref).normalized()
        up = side.cross(d).normalized()
        return d, side, up

    def beam(self, p0, p1, w, h, m, roll=0.0, jit=0.012, w2=None, h2=None):
        """A box from p0 to p1: w across (level for a sloping beam), h the other way. w2/h2 taper the far end."""
        p0, p1 = V(p0), V(p1)
        d, side, up = self._basis(p1 - p0)
        if roll:
            rot = Matrix.Rotation(roll, 3, d)
            side, up = rot @ side, rot @ up
        w2 = w if w2 is None else w2
        h2 = h if h2 is None else h2
        a = [p0 + side * sx * w / 2 + up * sz * h / 2 for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        b = [p1 + side * sx * w2 / 2 + up * sz * h2 / 2 for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        idx = self.mi(m)
        vs = [self.bm.verts.new(jitter(p, jit)) for p in a + b]
        for q in ((0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)):
            f = self.bm.faces.new([vs[i] for i in q])
            f.material_index = idx

    def cyl(self, p0, p1, r, m, segs=8, r2=None, caps=True):
        p0, p1 = V(p0), V(p1)
        d, side, up = self._basis(p1 - p0)
        r2 = r if r2 is None else r2
        idx = self.mi(m)
        ra, rb = [], []
        for s in range(segs):
            a = 2 * math.pi * s / segs
            o = side * math.cos(a) + up * math.sin(a)
            ra.append(self.bm.verts.new(p0 + o * r))
            rb.append(self.bm.verts.new(p1 + o * r2))
        for s in range(segs):
            f = self.bm.faces.new((ra[s], ra[(s + 1) % segs], rb[(s + 1) % segs], rb[s]))
            f.material_index = idx
        if caps:
            f = self.bm.faces.new(list(reversed(ra)))
            f.material_index = idx
            f = self.bm.faces.new(rb)
            f.material_index = idx

    def rock(self, c, r, m, squash=(1.0, 1.0, 1.0), rough=0.22):
        idx = self.mi(m)
        ret = bmesh.ops.create_icosphere(self.bm, subdivisions=1, radius=1.0)
        rot = Matrix.Rotation(random.uniform(0, 6.28), 3, 'Z') @ Matrix.Rotation(random.uniform(0, 6.28), 3, 'X')
        for v in ret["verts"]:
            p = rot @ (v.co * (1 + random.uniform(-rough, rough)))
            v.co = Vector((p.x * r * squash[0], p.y * r * squash[1], p.z * r * squash[2])) + V(c)
        for f in {f for v in ret["verts"] for f in v.link_faces}:
            f.material_index = idx

    def sheet(self, pts, m):
        """A thin two-sided polygon (cloth)."""
        idx = self.mi(m)
        vs = [self.bm.verts.new(V(p)) for p in pts]
        f = self.bm.faces.new(vs)
        f.material_index = idx
        vs2 = [self.bm.verts.new(V(p)) for p in reversed(pts)]
        f = self.bm.faces.new(vs2)
        f.material_index = idx

    def lathe(self, profile, m, c=(0, 0, 0), segs=8):
        idx = self.mi(m)
        c = V(c)
        rings = []
        for r, z in profile:
            rings.append([self.bm.verts.new(c + Vector((r * math.cos(2 * math.pi * s / segs), r * math.sin(2 * math.pi * s / segs), z)))
                          for s in range(segs)])
        for i in range(len(rings) - 1):
            for s in range(segs):
                f = self.bm.faces.new((rings[i][s], rings[i][(s + 1) % segs], rings[i + 1][(s + 1) % segs], rings[i + 1][s]))
                f.material_index = idx
        f = self.bm.faces.new(list(reversed(rings[0])))
        f.material_index = idx
        f = self.bm.faces.new(rings[-1])
        f.material_index = idx

    def to_object(self, name, coll):
        bmesh.ops.triangulate(self.bm, faces=[f for f in self.bm.faces if len(f.verts) > 4])
        me = bpy.data.meshes.new(name)
        self.bm.to_mesh(me)
        self.bm.free()
        for m in self.mats:
            me.materials.append(m)
        ob = bpy.data.objects.new(name, me)
        coll.objects.link(ob)
        return ob


# ---------------------------------------------------------------------------------------------- shared pieces

def frame(mb, y, half=2.45, top=3.75, post=0.42, splay=0.18, over=0.75, braces=True, cap_mat=None):
    """One timber set in the XZ plane at depth y: two splayed posts, a cap beam, knee braces and wedges."""
    for s in (-1, 1):
        mb.beam((s * (half + splay), y, 0.0), (s * half, y, top), post, post, TIMBER, roll=random.uniform(-0.04, 0.04))
        mb.box((s * half, y, top + 0.02), (0.5, 0.3, 0.07), PLANK, rot=(0, 0, random.uniform(-0.2, 0.2)))  # wedge
        if braces:
            mb.beam((s * (half - 0.05), y, top - 1.3), (s * (half - 1.3), y, top + 0.02), 0.2, 0.2, TIMBER_DARK)
    mb.beam((-(half + over), y, top + 0.28), (half + over + random.uniform(-0.1, 0.15), y, top + 0.28), 0.5, 0.48,
            cap_mat or TIMBER_DARK, roll=random.uniform(-0.03, 0.03))


def pick(mb, a, b, head_dir):
    """A pickaxe: handle from a to b, the head across b along head_dir."""
    a, b, hd = V(a), V(b), V(head_dir).normalized()
    axis = (b - a).normalized()
    mb.cyl(a, b + axis * 0.05, 0.03, PLANK, segs=6)
    mb.box(b, (0.1, 0.1, 0.1), IRON)
    for s in (-1, 1):
        mb.cyl(b, b + hd * s * 0.46 - axis * 0.12, 0.045, IRON, segs=4, r2=0.012)


def lantern(mb, top, lit=True):
    """A small iron lantern hanging with its ring at 'top'."""
    t = V(top)
    mb.cyl(t, t - Vector((0, 0, 0.16)), 0.012, IRON, segs=4)
    c = t - Vector((0, 0, 0.16))
    mb.cyl(c - Vector((0, 0, 0.11)), c, 0.15, IRON, segs=4, r2=0.02)  # cap
    for sx in (-1, 1):
        for sy in (-1, 1):
            mb.box(c + Vector((sx * 0.1, sy * 0.1, -0.24)), (0.025, 0.025, 0.28), IRON)
    mb.box(c + Vector((0, 0, -0.39)), (0.26, 0.26, 0.04), IRON)
    mb.box(c + Vector((0, 0, -0.24)), (0.16, 0.16, 0.24), LAMP if lit else CHARCOAL)


# ---------------------------------------------------------------------------------------------- the props

def mine_portal(coll, name="Mine_Portal", lanterns=True):
    mb = MB()
    half, top = 2.45, 3.75
    yf, yb = -0.45, 0.6
    frame(mb, yf, half, top, braces=True)
    frame(mb, yb, half, top, braces=False, cap_mat=TIMBER)
    # iron straps round the front post heads and bolt heads on the cap
    for s in (-1, 1):
        mb.box((s * (half + 0.01), yf, top - 0.22), (0.5, 0.5, 0.1), IRON)
        mb.box((s * (half - 1.3), yf - 0.26, top + 0.28), (0.09, 0.05, 0.09), IRON)
        mb.box((s * (half + 0.45), yf - 0.26, top + 0.28), (0.09, 0.05, 0.09), IRON)
        # girts between the two frames
        for z in (1.2, 2.6):
            x = s * (half + 0.18 * (1 - z / top) + 0.02)
            mb.beam((x, yf, z), (x, yb, z), 0.16, 0.2, TIMBER_DARK)
        # side lagging: boards outside the posts holding back the rock
        z = 0.32
        while z < top:
            x = s * (half + 0.33 + 0.14 * (1 - z / top))
            m = PLANK if random.random() < 0.5 else PLANK_GREY
            mb.box((x, (yf + yb) / 2 + random.uniform(-0.05, 0.05), z), (0.06, yb - yf + 0.5 + random.uniform(-0.1, 0.2), 0.4), m,
                   rot=(random.uniform(-0.03, 0.03), 0, random.uniform(-0.02, 0.02)), jit=0.01)
            z += 0.47
    # roof lagging over the caps
    x = -(half + 0.55)
    while x < half + 0.55:
        w = random.uniform(0.3, 0.4)
        if random.random() > 0.1:
            m = PLANK if random.random() < 0.45 else PLANK_GREY
            y0, y1 = yf - 0.4 - random.uniform(0, 0.2), yb + 0.4 + random.uniform(0, 0.25)
            mb.box((x + w / 2, (y0 + y1) / 2, top + 0.56), (w - 0.03, y1 - y0, 0.06), m,
                   rot=(0, random.uniform(-0.03, 0.03), random.uniform(-0.05, 0.05)), jit=0.01)
        x += w
    # the sign: a board on the cap with crossed picks
    mb.box((0, yf - 0.29, top + 0.3), (1.7, 0.07, 0.66), PLANK, rot=(0, random.uniform(-0.03, 0.03), 0), jit=0.012)
    for s in (-1, 1):
        mb.box((s * 0.75, yf - 0.33, top + 0.3), (0.07, 0.03, 0.07), IRON)
        a = Vector((s * 0.45, yf - 0.36, top + 0.02))
        b = Vector((-s * 0.42, yf - 0.36, top + 0.56))
        d = (b - a).normalized()
        pick(mb, a, b, Vector((d.z, 0, -d.x)))
    # lantern hooks on the front posts
    for s in (-1, 1):
        x = s * (half + 0.04)
        mb.beam((x, yf - 0.2, 2.95), (x, yf - 0.85, 3.02), 0.05, 0.05, IRON, jit=0.004)
        mb.beam((x, yf - 0.2, 2.5), (x, yf - 0.7, 2.98), 0.04, 0.04, IRON, jit=0.004)
        mb.box((x, yf - 0.85, 2.96), (0.07, 0.07, 0.1), IRON)
        if lanterns:
            lantern(mb, (x, yf - 0.85, 2.92), True)
    return mb.to_object(name, coll)


def mine_timber_set(coll):
    mb = MB()
    frame(mb, 0.0, 2.45, 3.75, braces=True)
    for s in (-1, 1):
        mb.box((s * 2.46, 0, 3.53), (0.5, 0.5, 0.1), IRON)
    return mb.to_object("Mine_Timber_Set", coll)


def mine_boards(coll):
    mb = MB()
    for z in (0.55, 1.35, 2.2, 3.0):
        t = random.uniform(-0.1, 0.1)
        ln = random.uniform(2.55, 2.8)
        m = PLANK_GREY if random.random() < 0.6 else PLANK
        mb.beam((-ln, 0, z - math.sin(t) * ln), (ln, 0, z + math.sin(t) * ln), 0.06, 0.32, m, jit=0.015)
        for s in (-1, 1):
            mb.box((s * 2.3, -0.045, z + s * math.sin(t) * 2.3), (0.06, 0.03, 0.06), IRON)
    mb.beam((-2.3, -0.07, 0.4), (2.3, -0.07, 3.3), 0.06, 0.3, PLANK, jit=0.015)
    mb.beam((-2.3, -0.13, 3.25), (2.3, -0.13, 0.45), 0.06, 0.3, PLANK_GREY, jit=0.015)
    return mb.to_object("Mine_Boards", coll)


def rails(mb, y0, y1, gauge=1.0):
    for s in (-1, 1):
        mb.beam((s * gauge / 2, y0, 0.16), (s * gauge / 2, y1, 0.16), 0.07, 0.11, RUST, jit=0.004)
    y = y0 + 0.33
    while y < y1 - 0.1:
        ln = random.uniform(1.6, 1.85)
        mb.box((random.uniform(-0.05, 0.05), y, 0.055), (ln, 0.24, 0.11), TIMBER_DARK if random.random() < 0.7 else TIMBER,
               rot=(0, 0, random.uniform(-0.06, 0.06)), jit=0.012)
        for s in (-1, 1):
            for o in (-0.07, 0.07):
                mb.box((s * gauge / 2 + o, y, 0.125), (0.04, 0.05, 0.04), IRON)
        y += 0.66


def rail_straight(coll):
    mb = MB()
    rails(mb, -2.0, 2.0)
    return mb.to_object("Rail_Straight", coll)


def rail_buffer(coll):
    mb = MB()
    rails(mb, -1.0, 0.9)
    for s in (-1, 1):
        mb.beam((s * 0.62, 0.85, 0.0), (s * 0.62, 0.95, 1.05), 0.2, 0.2, TIMBER)
        mb.beam((s * 0.62, -0.2, 0.05), (s * 0.62, 0.86, 0.85), 0.14, 0.14, TIMBER_DARK)
    mb.beam((-0.95, 0.8, 0.78), (0.95, 0.8, 0.78), 0.26, 0.24, TIMBER_DARK)
    mb.box((0, 0.66, 0.78), (0.5, 0.05, 0.28), IRON)
    return mb.to_object("Rail_Buffer", coll)


def ore_cart(coll):
    mb = MB()
    rail_top, wr = 0.215, 0.26
    az = rail_top + wr
    for y in (-0.55, 0.55):
        mb.cyl((-0.6, y, az), (0.6, y, az), 0.045, RUST, segs=6)
        for s in (-1, 1):
            mb.cyl((s * 0.455, y, az), (s * 0.545, y, az), wr, IRON, segs=10)
            mb.cyl((s * 0.43, y, az), (s * 0.455, y, az), wr + 0.05, IRON, segs=10)
            mb.cyl((s * 0.545, y, az), (s * 0.58, y, az), 0.09, RUST, segs=6)
    # chassis
    cz = az + 0.16
    for s in (-1, 1):
        mb.beam((s * 0.34, -1.08, cz), (s * 0.34, 1.08, cz), 0.13, 0.15, TIMBER_DARK)
    for y in (-0.95, 0.0, 0.95):
        mb.beam((-0.42, y, cz), (0.42, y, cz), 0.14, 0.13, TIMBER_DARK)
    # the tub: wider at the top, hollow
    zb, zt = cz + 0.08, cz + 0.95
    bx, by, tx, ty = 0.5, 0.86, 0.74, 1.04
    wall = 0.07
    idx = mb.mi(PLANK)

    def ring(hx, hy, z):
        return [mb.bm.verts.new((sx * hx, sy * hy, z)) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]

    ob, ot = ring(bx, by, zb), ring(tx, ty, zt)
    it, ib = ring(tx - wall, ty - wall, zt), ring(bx + 0.05, by + 0.05, zt - 0.3)
    faces = [(ob[3], ob[2], ob[1], ob[0])]
    for i in range(4):
        j = (i + 1) % 4
        faces += [(ob[i], ob[j], ot[j], ot[i]), (ot[i], ot[j], it[j], it[i]), (it[i], it[j], ib[j], ib[i])]
    faces.append((ib[0], ib[1], ib[2], ib[3]))
    for q in faces:
        f = mb.bm.faces.new(q)
        f.material_index = idx
    # plank seams: thin darker laths along the sides
    for k in (1, 2):
        t = k / 3.0
        hx, hy, z = bx + (tx - bx) * t + 0.012, by + (ty - by) * t + 0.012, zb + (zt - zb) * t
        for s in (-1, 1):
            mb.box((s * hx, 0, z), (0.02, hy * 2, 0.03), TIMBER_DARK)
            mb.box((0, s * hy, z), (hx * 2, 0.02, 0.03), TIMBER_DARK)
    # iron bands, corner irons and the rim
    for y in (-0.62, 0.0, 0.62):
        for s in (-1, 1):
            mb.beam((s * (bx + 0.02), y, zb - 0.02), (s * (tx + 0.02), y, zt + 0.02), 0.09, 0.035, IRON, jit=0.003)
        mb.beam((-bx, y, zb - 0.02), (bx, y, zb - 0.02), 0.09, 0.035, IRON, jit=0.003)
    for sx in (-1, 1):
        for sy in (-1, 1):
            mb.beam((sx * (bx + 0.01), sy * (by + 0.01), zb), (sx * (tx + 0.01), sy * (ty + 0.01), zt + 0.02), 0.09, 0.09, RUST, jit=0.003)
    for s in (-1, 1):
        mb.beam((s * (tx - 0.03), -ty, zt + 0.02), (s * (tx - 0.03), ty, zt + 0.02), 0.1, 0.06, IRON, jit=0.003)
        mb.beam((-tx, s * (ty - 0.03), zt + 0.02), (tx, s * (ty - 0.03), zt + 0.02), 0.1, 0.06, IRON, jit=0.003)
    # the load
    for i in range(13):
        a, r = random.uniform(0, 6.28), random.uniform(0, 1)
        x, y = math.cos(a) * r * 0.42, math.sin(a) * r * 0.7
        z = zt - 0.1 + (1 - r) * 0.34 + random.uniform(-0.04, 0.05)
        mb.rock((x, y, z), random.uniform(0.17, 0.27), ORE if random.random() < 0.55 else ROCK, squash=(1, 1, 0.8))
    # coupling hook in front, push bar behind
    mb.beam((0, 1.08, cz), (0, 1.36, cz), 0.06, 0.05, IRON, jit=0.003)
    mb.box((0, 1.4, cz), (0.16, 0.06, 0.16), RUST)
    for s in (-1, 1):
        mb.beam((s * 0.42, -1.05, cz + 0.05), (s * 0.42, -1.32, zt - 0.05), 0.05, 0.05, IRON, jit=0.003)
    mb.cyl((-0.52, -1.32, zt - 0.05), (0.52, -1.32, zt - 0.05), 0.035, RUST, segs=6)
    return mb.to_object("Ore_Cart", coll)


def ore_heap(coll):
    mb = MB()
    for i in range(16):
        a, r = random.uniform(0, 6.28), random.uniform(0, 1) ** 0.7
        x, y = math.cos(a) * r * 1.25, math.sin(a) * r * 1.05
        s = random.uniform(0.28, 0.5) * (1.15 - 0.4 * r)
        mb.rock((x, y, s * 0.45 + (1 - r) * 0.55), s, ORE if random.random() < 0.45 else ROCK, squash=(1, 1, 0.75))
    for i in range(6):
        a = random.uniform(0, 6.28)
        mb.rock((math.cos(a) * 1.6, math.sin(a) * 1.45, 0.07), random.uniform(0.1, 0.17), ORE if i % 2 else ROCK, squash=(1, 1, 0.7))
    return mb.to_object("Ore_Heap", coll)


def lift_headframe(coll):
    mb = MB()
    H, base, topw = 7.2, 2.0, 0.9

    def hw(z):
        return base + (topw - base) * z / H

    for sx in (-1, 1):
        for sy in (-1, 1):
            mb.beam((sx * base, sy * base, 0), (sx * topw, sy * topw, H), 0.36, 0.36, TIMBER, jit=0.015)
            mb.box((sx * base, sy * base, 0.12), (0.6, 0.6, 0.24), ROCK, jit=0.03)  # footing stones
    # girts and braces
    for z in (2.5, 5.0):
        w = hw(z)
        for s in (-1, 1):
            mb.beam((-w - 0.25, s * w, z), (w + 0.25, s * w, z), 0.2, 0.26, TIMBER_DARK)
            mb.beam((s * w, -w - 0.25, z), (s * w, w + 0.25, z), 0.2, 0.26, TIMBER_DARK)
    w0, w1, w2 = hw(0.15), hw(2.5), hw(5.0)
    for s in (-1, 1):
        # sides: X between the girts, one diagonal below
        mb.beam((s * w1, -w1, 2.6), (s * w2, w2, 4.9), 0.16, 0.16, TIMBER_DARK)
        mb.beam((s * w1, w1, 2.6), (s * w2, -w2, 4.9), 0.16, 0.16, TIMBER_DARK)
        mb.beam((s * w0, s * w0, 0.2), (s * w1, -s * w1, 2.4), 0.16, 0.16, TIMBER_DARK)
    for sy in (-1, 1):
        mb.beam((-w1, sy * w1, 2.6), (w2, sy * w2, 4.9), 0.16, 0.16, TIMBER_DARK)
        mb.beam((w1, sy * w1, 2.6), (-w2, sy * w2, 4.9), 0.16, 0.16, TIMBER_DARK)
    mb.beam((-w0, w0, 0.2), (w1, w1, 2.4), 0.16, 0.16, TIMBER_DARK)
    for z, sgn in ((5.1, 1), (5.1, -1)):
        mb.beam((sgn * w2, -sgn * w2, z), (-sgn * topw, sgn * topw, H - 0.1), 0.14, 0.14, TIMBER_DARK)
    # top frame
    for s in (-1, 1):
        mb.beam((-topw - 0.45, s * topw, H + 0.15), (topw + 0.45, s * topw, H + 0.15), 0.3, 0.3, TIMBER)
        mb.beam((s * topw, -topw - 0.45, H + 0.15), (s * topw, topw + 0.45, H + 0.15), 0.3, 0.3, TIMBER)
    # sheave wheel (axis X), its rim over the shaft centre
    sc = Vector((0, 0.85, H + 1.2))
    R = 0.85
    for s in (-1, 1):
        mb.beam((s * 0.45, sc.y - 0.5, H + 0.3), (s * 0.45, sc.y, sc.z + 0.05), 0.18, 0.2, TIMBER_DARK)
        mb.beam((s * 0.45, sc.y + 0.5, H + 0.3), (s * 0.45, sc.y, sc.z + 0.05), 0.18, 0.2, TIMBER_DARK)
        mb.beam((s * 0.45, -topw - 0.3, H + 0.34), (s * 0.45, topw + 0.75, H + 0.34), 0.2, 0.14, TIMBER)
    mb.cyl((-0.7, sc.y, sc.z), (0.7, sc.y, sc.z), 0.05, IRON, segs=6)
    mb.cyl((-0.14, sc.y, sc.z), (0.14, sc.y, sc.z), 0.14, RUST, segs=8)
    n = 12
    for i in range(n):
        a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        p0 = sc + Vector((0, math.cos(a0) * R, math.sin(a0) * R))
        p1 = sc + Vector((0, math.cos(a1) * R, math.sin(a1) * R))
        mb.beam(p0, p1, 0.12, 0.1, RUST, jit=0.003)
        if i % 2 == 0:
            mb.cyl(sc, p0, 0.03, IRON, segs=4)
    # little roof over the wheel
    rz, ry = H + 2.55, sc.y
    for sx in (-1, 1):
        for sy in (-1, 1):
            mb.beam((sx * 1.05, ry + sy * 1.0, H + 0.3), (sx * 1.05, ry + sy * 1.0, rz - 0.55), 0.14, 0.14, TIMBER)
    mb.beam((-1.35, ry, rz + 0.02), (1.35, ry, rz + 0.02), 0.12, 0.12, TIMBER_DARK)
    for s in (-1, 1):
        x = -1.3
        while x < 1.25:
            wdt = random.uniform(0.3, 0.42)
            if random.random() > 0.12:
                mb.beam((x + wdt / 2, ry, rz + 0.08), (x + wdt / 2, ry + s * 1.35, rz - 0.62), wdt - 0.03, 0.05,
                        PLANK_GREY if random.random() < 0.6 else PLANK, jit=0.012)
            x += wdt
    # hoist cable: down to the cage, and back over the wheel to the winch
    cage_top = 3.2
    mb.cyl((0, 0, sc.z), (0, 0, cage_top), 0.022, IRON, segs=4, caps=False)
    wy, wz = 6.2, 1.15
    mb.cyl((0, sc.y + R * 0.6, sc.z + R * 0.75), (0, wy - 0.25, wz + 0.4), 0.022, IRON, segs=4, caps=False)
    # back stays
    for s in (-1, 1):
        mb.beam((s * topw, topw, H), (s * 1.75, 5.0, 0), 0.3, 0.3, TIMBER, jit=0.015)
        mb.box((s * 1.75, 5.0, 0.1), (0.55, 0.55, 0.2), ROCK, jit=0.03)
    mb.beam((-1.6, 3.6, 2.35), (1.6, 3.6, 2.35), 0.16, 0.2, TIMBER_DARK)
    # the cage
    ch, cb = 0.75, 0.55
    ct = cb + 2.3
    for sx in (-1, 1):
        for sy in (-1, 1):
            mb.box((sx * ch, sy * ch, (cb + ct) / 2), (0.07, 0.07, ct - cb), RUST)
            mb.beam((sx * ch, sy * ch, ct), (0, 0, cage_top), 0.05, 0.05, RUST, jit=0.003)
    for z in (cb, cb + 1.15, ct):
        for s in (-1, 1):
            mb.beam((-ch, s * ch, z), (ch, s * ch, z), 0.06, 0.06, RUST, jit=0.003)
            mb.beam((s * ch, -ch, z), (s * ch, ch, z), 0.06, 0.06, RUST, jit=0.003)
    mb.box((0, 0, cb - 0.02), (ch * 2, ch * 2, 0.05), IRON)
    for s in (-1, 1):
        mb.beam((s * ch, -ch, cb), (s * ch, ch, cb + 1.15), 0.04, 0.02, IRON, jit=0.003)
        mb.beam((s * ch, ch, cb + 1.15), (s * ch, -ch, ct), 0.04, 0.02, IRON, jit=0.003)
    mb.beam((-ch, ch, cb), (ch, ch, cb + 1.15), 0.04, 0.02, IRON, jit=0.003)
    mb.beam((ch, ch, cb + 1.15), (-ch, ch, ct), 0.04, 0.02, IRON, jit=0.003)
    # shaft collar and the black shaft
    co, cw = 1.4, 0.3
    for s in (-1, 1):
        mb.beam((-co, s * (co - cw / 2), 0.22), (co, s * (co - cw / 2), 0.22), cw, 0.44, TIMBER_DARK)
        mb.beam((s * (co - cw / 2), -co + cw, 0.22), (s * (co - cw / 2), co - cw, 0.22), cw, 0.44, TIMBER)
    idx = mb.mi(VOID)
    hvoid = co - cw
    vs = [mb.bm.verts.new((sx * hvoid, sy * hvoid, 0.3)) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    mb.bm.faces.new(vs).material_index = idx
    # the shaft is closed off: boards nailed between the legs
    for z, t in ((1.0, 0.05), (1.75, -0.07)):
        w = hw(z) + 0.12
        mb.beam((-w, -hw(z) - 0.2, z - t), (w, -hw(z) - 0.2, z + t), 0.05, 0.24, PLANK_GREY)
        mb.beam((-hw(z) - 0.2, -w, z + t), (-hw(z) - 0.2, w, z - t), 0.05, 0.24, PLANK)
        mb.beam((hw(z) + 0.2, -w, z - t), (hw(z) + 0.2, w, z + t), 0.05, 0.24, PLANK_GREY)
    mb.beam((-hw(1.0) - 0.1, -hw(0.6) - 0.26, 0.5), (hw(1.0) + 0.1, -hw(2.0) - 0.26, 2.15), 0.05, 0.22, PLANK)
    # the winch
    for s in (-1, 1):
        x = s * 0.98
        mb.beam((x, wy - 0.7, 0), (x, wy, wz + 0.18), 0.16, 0.16, TIMBER)
        mb.beam((x, wy + 0.7, 0), (x, wy, wz + 0.18), 0.16, 0.16, TIMBER)
        mb.beam((x, wy - 0.9, 0.08), (x, wy + 0.9, 0.08), 0.18, 0.16, TIMBER_DARK)
        mb.cyl((s * 0.72, wy, wz), (s * 0.78, wy, wz), 0.56, IRON, segs=10)
        mb.beam((s * 1.3, wy, wz), (s * 1.3, wy + s * 0.3, wz + 0.34), 0.05, 0.05, IRON, jit=0.003)
        mb.cyl((s * 1.3, wy + s * 0.3, wz + 0.34), (s * 1.62, wy + s * 0.3, wz + 0.34), 0.035, PLANK, segs=6)
    mb.beam((-1.0, wy + 0.82, 0.08), (1.0, wy + 0.82, 0.08), 0.16, 0.16, TIMBER_DARK)
    mb.cyl((-1.32, wy, wz), (1.32, wy, wz), 0.05, IRON, segs=6)
    mb.cyl((-0.72, wy, wz), (0.72, wy, wz), 0.4, ROPE, segs=10)
    mb.cyl((0.84, wy, wz), (0.9, wy, wz), 0.34, RUST, segs=12)
    mb.box((0.87, wy - 0.42, wz + 0.2), (0.05, 0.3, 0.06), IRON, rot=(0.6, 0, 0))
    return mb.to_object("Lift_Headframe", coll)


def miners_tent(coll, name="Miners_Tent", fallen=False):
    mb = MB()
    L, half, hf = 1.7, 1.7, 2.3
    hb = 0.75 if fallen else 2.3

    def ridge(u):
        return Vector((0, -L + 2 * L * u, hf + (hb - hf) * u))

    def cross_poles(y, h):
        for s in (-1, 1):
            mb.cyl((s * (half + 0.08), y, 0), (-s * 0.28, y, h + 0.4), 0.05, TIMBER, segs=6)

    cross_poles(-L, hf)
    if fallen:
        mb.cyl((1.9, L + 0.2, 0.06), (-0.3, L + 0.5, 0.5), 0.05, TIMBER, segs=6)
        mb.cyl((-1.75, L, 0), (0.1, L, hb + 0.1), 0.05, TIMBER, segs=6)
    else:
        cross_poles(L, hb)
    mb.cyl(ridge(0) + Vector((0, -0.25, 0)), ridge(1) + Vector((0, 0.25, 0)), 0.05, TIMBER_DARK, segs=6)
    # canvas: 3 x 3 patches a side, sagging between ridge and ground
    nu, nv = 3, 3
    for s in (-1, 1):
        grid = []
        for i in range(nu + 1):
            u = i / nu
            row = []
            for j in range(nv + 1):
                v = j / nv
                r = ridge(u)
                ground = Vector((s * (half + (0.25 if fallen and u > 0.6 else 0.0)), r.y, 0.0))
                p = r.lerp(ground, v)
                sag = 0.14 * math.sin(math.pi * v) * (0.5 + 0.5 * math.sin(math.pi * u))
                p += Vector((-s * sag * 0.8, 0, -sag * 0.6))
                if 0 < j < nv or (j == nv and 0 < i < nu):
                    p += Vector((random.uniform(-0.03, 0.03), random.uniform(-0.03, 0.03), random.uniform(-0.02, 0.02)))
                if j == nv:
                    p.z = 0.02
                row.append(p)
            grid.append(row)
        for i in range(nu):
            for j in range(nv):
                m = CANVAS_DARK if random.random() < 0.14 else CANVAS
                a, b, c, d = grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]
                mb.sheet((a, b, c), m)
                mb.sheet((a, c, d), m)
    # back wall and front flaps (the right one tied open)
    if not fallen:
        mb.sheet(((-half, L, 0.02), (0, L, hb), (half, L, 0.02)), CANVAS)
    else:
        mb.sheet(((-half, L, 0.02), (0, L, hb), (half + 0.25, L, 0.02)), CANVAS_DARK)
    mb.sheet(((-half, -L, 0.02), (0, -L, hf), (-0.12, -L - 0.05, 0.02)), CANVAS)
    mb.sheet(((half, -L, 0.02), (0, -L, hf), (1.2, -L - 0.3, 0.02)), CANVAS)
    # guy ropes and pegs
    for y, sgn, h in ((-L - 0.25, -1, hf), (L + 0.25, 1, hb)):
        if fallen and sgn > 0:
            continue
        mb.cyl((0, y, h), (0, y + sgn * 1.25, 0.05), 0.015, ROPE, segs=4, caps=False)
        mb.box((0, y + sgn * 1.25, 0.1), (0.07, 0.07, 0.3), TIMBER_DARK, rot=(sgn * 0.4, 0, 0))
    for s in (-1, 1):
        for y in (-L, 0.0, L):
            mb.box((s * (half + 0.1), y, 0.08), (0.06, 0.06, 0.24), TIMBER_DARK, rot=(0, s * 0.4, 0))
    # bedroll and blanket inside
    mb.box((-0.6, 0.1, 0.035), (0.95, 2.0, 0.06), CANVAS_DARK, rot=(0, 0, 0.06), jit=0.01)
    mb.cyl((0.35, -0.35, 0.17), (0.95, -0.25, 0.17), 0.17, BLANKET, segs=8)
    mb.cyl((0.45, -0.34, 0.17), (0.5, -0.33, 0.17), 0.18, ROPE, segs=8)
    mb.cyl((0.8, -0.28, 0.17), (0.85, -0.27, 0.17), 0.18, ROPE, segs=8)
    return mb.to_object(name, coll)


def crate(mb, c, s, rz):
    c = V(c)
    mb.box(c + Vector((0, 0, s / 2)), (s, s, s), PLANK, rot=(0, 0, rz), jit=0.008)
    r = Matrix.Rotation(rz, 3, 'Z')
    for sx in (-1, 1):
        for sy in (-1, 1):
            mb.box(c + r @ Vector((sx * s / 2, sy * s / 2, s / 2)), (0.07, 0.07, s + 0.03), TIMBER_DARK, rot=(0, 0, rz))
    for z in (0.04, s - 0.04):
        for sgn in (-1, 1):
            mb.box(c + r @ Vector((0, sgn * s / 2, z)), (s + 0.03, 0.05, 0.08), TIMBER_DARK, rot=(0, 0, rz))
            mb.box(c + r @ Vector((sgn * s / 2, 0, z)), (0.05, s + 0.03, 0.08), TIMBER_DARK, rot=(0, 0, rz))


def lean_to(coll):
    mb = MB()
    hw_, yf, yb, zf, zb = 1.7, -1.0, 1.1, 2.35, 1.3
    for s in (-1, 1):
        mb.cyl((s * hw_, yf, 0), (s * hw_, yf, zf), 0.085, TIMBER, segs=6)
        mb.cyl((s * hw_, yb, 0), (s * hw_, yb, zb), 0.085, TIMBER, segs=6)
        mb.beam((s * hw_, yf - 0.35, zf + 0.17), (s * hw_, yb + 0.3, zb + 0.02), 0.12, 0.14, TIMBER_DARK)
    mb.beam((-hw_ - 0.3, yf, zf - 0.02), (hw_ + 0.3, yf, zf - 0.02), 0.14, 0.14, TIMBER_DARK)
    mb.beam((-hw_ - 0.3, yb, zb - 0.05), (hw_ + 0.3, yb, zb - 0.05), 0.14, 0.14, TIMBER_DARK)
    mb.beam((0, yf - 0.3, zf + 0.15), (0, yb + 0.3, zb + 0.02), 0.1, 0.12, TIMBER_DARK)
    x = -hw_ - 0.3
    while x < hw_ + 0.25:
        w = random.uniform(0.3, 0.42)
        if random.random() > 0.1:
            e = random.uniform(0, 0.2)
            mb.beam((x + w / 2, yf - 0.4 - e, zf + 0.32 + e * 0.5), (x + w / 2, yb + 0.35, zb + 0.12), w - 0.03, 0.045,
                    PLANK_GREY if random.random() < 0.55 else PLANK, jit=0.012)
        x += w
    for z in (0.35, 0.8):
        mb.beam((-hw_ - 0.1, yb + 0.09, z), (hw_ + 0.1, yb + 0.09, z + random.uniform(-0.05, 0.05)), 0.04, 0.3, PLANK_GREY)
    # workbench
    mb.box((-0.5, 0.45, 0.92), (2.1, 0.75, 0.07), PLANK, rot=(0, 0, 0.02), jit=0.012)
    for x in (-1.35, 0.35):
        for y in (0.2, 0.7):
            mb.beam((x, y, 0), (x + 0.04, y, 0.9), 0.09, 0.09, TIMBER_DARK)
        mb.beam((x, 0.2, 0.35), (x, 0.7, 0.35), 0.06, 0.08, TIMBER_DARK)
    mb.rock((-0.9, 0.5, 1.07), 0.14, ORE)
    mb.rock((-0.6, 0.38, 1.03), 0.09, ROCK)
    mb.box((0.0, 0.5, 1.0), (0.3, 0.13, 0.12), IRON, rot=(0, 0, 0.5))  # hammer head
    mb.cyl((0.0, 0.5, 1.0), (-0.25, 0.1, 1.0), 0.025, PLANK, segs=5)
    crate(mb, (1.15, 0.5, 0), 0.72, 0.2)
    crate(mb, (1.1, 0.48, 0.72), 0.5, -0.3)
    # bucket
    mb.lathe([(0.17, 0.0), (0.22, 0.36)], PLANK_GREY, c=(-1.2, -0.55, 0), segs=8)
    mb.lathe([(0.215, 0.0), (0.225, 0.05)], IRON, c=(-1.2, -0.55, 0.26), segs=8)
    return mb.to_object("Lean_To", coll)


def tool_rack(coll):
    mb = MB()
    for s in (-1, 1):
        mb.beam((s * 1.05, 0.08, 0), (s * 1.05, 0.0, 1.75), 0.12, 0.12, TIMBER_DARK)
        mb.beam((s * 1.05, -0.45, 0.06), (s * 1.05, 0.45, 0.06), 0.14, 0.12, TIMBER)
        mb.beam((s * 1.05, 0.4, 0.1), (s * 1.05, 0.03, 0.95), 0.08, 0.08, TIMBER)
    mb.beam((-1.2, 0.0, 1.55), (1.2, 0.0, 1.55), 0.1, 0.1, TIMBER)
    mb.beam((-1.15, 0.03, 0.55), (1.15, 0.03, 0.55), 0.08, 0.1, TIMBER)
    # two picks, a shovel and a sledgehammer leaning on the top rail
    pick(mb, (-0.72, -0.5, 0.03), (-0.72, -0.08, 1.66), (1, 0, 0))
    pick(mb, (-0.22, -0.42, 0.03), (-0.26, -0.08, 1.7), (1, 0.15, 0))
    mb.cyl((0.3, -0.42, 0.3), (0.3, -0.07, 1.68), 0.028, PLANK, segs=6)
    mb.beam((0.3, -0.42, 0.33), (0.3, -0.5, 0.0), 0.26, 0.03, IRON, w2=0.2, jit=0.004)
    mb.cyl((0.74, -0.36, 0.2), (0.74, -0.07, 1.5), 0.03, PLANK, segs=6)
    mb.box((0.74, -0.38, 0.14), (0.36, 0.17, 0.17), IRON, rot=(0.2, 0, 0))
    # rope coil on the left post, an unlit lantern on the right
    c = Vector((-1.05, -0.09, 1.3))
    n = 8
    for i in range(n):
        a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        mb.beam(c + Vector((math.cos(a0) * 0.22, 0, math.sin(a0) * 0.22 - 0.2)), c + Vector((math.cos(a1) * 0.22, 0, math.sin(a1) * 0.22 - 0.2)),
                0.09, 0.07, ROPE, jit=0.004)
    mb.box(c + Vector((0, 0.02, 0.05)), (0.05, 0.12, 0.05), IRON)
    mb.beam((1.05, -0.06, 1.62), (1.05, -0.4, 1.66), 0.04, 0.04, IRON, jit=0.003)
    lantern(mb, (1.05, -0.4, 1.64), False)
    return mb.to_object("Tool_Rack", coll)


def fire_pit(coll):
    mb = MB()
    n = 10
    for i in range(n):
        a = 2 * math.pi * i / n + random.uniform(-0.1, 0.1)
        mb.rock((math.cos(a) * 0.88, math.sin(a) * 0.88, 0.1), random.uniform(0.2, 0.28), ROCK, squash=(1, 1, 0.7))
    mb.cyl((0, 0, 0), (0, 0, 0.06), 0.74, ASH, segs=9)
    for a in (0.3, 2.3, 4.4):
        mb.cyl((math.cos(a) * 0.52, math.sin(a) * 0.52, 0.1), (math.cos(a + 2.7) * 0.25, math.sin(a + 2.7) * 0.25, 0.24), 0.09, CHARCOAL, segs=6)
    mb.rock((0.1, -0.05, 0.1), 0.12, CHARCOAL, squash=(1, 1, 0.6))
    apex = Vector((0, 0, 1.9))
    for a in (math.pi / 2, math.pi * 7 / 6, math.pi * 11 / 6):
        foot = Vector((math.cos(a) * 1.02, math.sin(a) * 1.02, 0))
        mb.cyl(foot, apex + (apex - foot).normalized() * 0.18, 0.024, IRON, segs=5)
    mb.cyl(apex, (0, 0, 1.12), 0.012, IRON, segs=4, caps=False)
    mb.lathe([(0.05, 0.66), (0.22, 0.7), (0.28, 0.84), (0.27, 1.02), (0.22, 1.08)], IRON, segs=8)
    mb.cyl((0, 0, 1.07), (0, 0, 1.085), 0.21, CHARCOAL, segs=8)
    for s in (-1, 1):
        mb.cyl((s * 0.22, 0, 1.08), (0, 0, 1.14), 0.012, IRON, segs=4, caps=False)
    return mb.to_object("Fire_Pit", coll)


def pickaxe(coll):
    mb = MB()
    pick(mb, (0, -0.55, 0.05), (0, 0.5, 0.07), (1, 0, 0.12))
    return mb.to_object("Pickaxe", coll)


def trail_gate(coll):
    mb = MB()
    frame(mb, 0.0, half=2.3, top=3.3, post=0.34, splay=0.12, over=0.6, braces=True)
    for s in (-1, 1):
        mb.rock((s * 2.55, 0.1, 0.12), 0.34, ROCK, squash=(1, 1, 0.7))
        mb.box((s * 0.8, 0, 3.02), (0.03, 0.03, 0.5), IRON)
    mb.box((0, 0, 2.52), (2.2, 0.07, 0.6), PLANK, rot=(0, 0.02, 0), jit=0.012)
    mb.box((0, -0.045, 2.52), (1.9, 0.02, 0.06), TIMBER_DARK)
    mb.beam((2.34, -0.17, 2.6), (2.34, -0.75, 2.68), 0.05, 0.05, IRON, jit=0.003)
    lantern(mb, (2.34, -0.75, 2.64), True)
    return mb.to_object("Trail_Gate", coll)


# ---------------------------------------------------------------------------------------------- export and renders

def finish(ob):
    me = ob.data
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = False
    me.update()


def export(ob):
    os.makedirs(OUT_DIR, exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT_DIR, ob.name + ".fbx"), use_selection=True,
                             apply_scale_options='FBX_SCALE_NONE', axis_forward='-Z', axis_up='Y',
                             object_types={'MESH', 'EMPTY'}, mesh_smooth_type='FACE', bake_space_transform=True)


def tri_count(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def setup_render(scene):
    scene.render.engine = 'CYCLES'
    scene.cycles.samples = 24
    scene.cycles.device = 'CPU'
    scene.render.resolution_x, scene.render.resolution_y = 1000, 760
    scene.view_settings.view_transform = 'Standard'
    world = bpy.data.worlds.new("IR_World")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.62, 0.70, 0.82, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.45
    scene.world = world
    sun = bpy.data.objects.new("IR_Sun", bpy.data.lights.new("IR_Sun", 'SUN'))
    sun.data.energy = 2.6
    sun.data.angle = 0.05
    sun.rotation_euler = (math.radians(52), 0, math.radians(-38))
    scene.collection.objects.link(sun)
    cam = bpy.data.objects.new("IR_Cam", bpy.data.cameras.new("IR_Cam"))
    cam.data.lens = 50
    scene.collection.objects.link(cam)
    scene.camera = cam
    me = bpy.data.meshes.new("IR_Floor")
    me.from_pydata([(-40, -40, 0), (40, -40, 0), (40, 40, 0), (-40, 40, 0)], [], [(0, 1, 2, 3)])
    floor = bpy.data.objects.new("IR_Floor", me)
    me.materials.append(mat("IR_FloorPreview", (0.50, 0.49, 0.46)))
    scene.collection.objects.link(floor)
    return cam


def render(scene, cam, ob, props):
    for o in props:
        o.hide_render = o is not ob
    pts = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    centre, size = (lo + hi) / 2, (hi - lo).length
    cam.location = centre + Vector((-0.75, -1.25, 0.62)).normalized() * size * 1.45
    cam.rotation_euler = (centre - cam.location).to_track_quat('-Z', 'Y').to_euler()
    os.makedirs(SHOT_DIR, exist_ok=True)
    scene.render.filepath = os.path.join(SHOT_DIR, ob.name + ".png")
    bpy.ops.render.render(write_still=True)


def build():
    scene = bpy.context.scene
    for o in list(scene.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    coll = scene.collection
    builders = [
        lambda: mine_portal(coll, "Mine_Portal", True),
        lambda: mine_portal(coll, "Mine_Portal_Old", False),
        lambda: mine_timber_set(coll),
        lambda: mine_boards(coll),
        lambda: rail_straight(coll),
        lambda: rail_buffer(coll),
        lambda: ore_cart(coll),
        lambda: ore_heap(coll),
        lambda: lift_headframe(coll),
        lambda: miners_tent(coll, "Miners_Tent", False),
        lambda: miners_tent(coll, "Miners_Tent_Fallen", True),
        lambda: lean_to(coll),
        lambda: tool_rack(coll),
        lambda: fire_pit(coll),
        lambda: pickaxe(coll),
        lambda: trail_gate(coll),
    ]
    props = []
    for fn in builders:
        ob = fn()
        finish(ob)
        props.append(ob)
        export(ob)
        print("[IronridgeMine] %-20s %5d tris" % (ob.name, tri_count(ob)))
    if RENDER:
        cam = setup_render(scene)
        for ob in props:
            render(scene, cam, ob, props)
        for o in props:
            o.hide_render = False
    # lay the props out in a row and keep the .blend for hand edits
    x = 0.0
    for ob in props:
        w = ob.dimensions.x
        ob.location.x = x + w / 2
        x += w + 1.5
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
    print("[IronridgeMine] done ->", OUT_DIR)


build()
