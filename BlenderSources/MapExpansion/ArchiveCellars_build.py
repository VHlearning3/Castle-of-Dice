# Builds the Archive Cellars props for Castle of Dice (map expansion, 2026-12-03).
#
# Headless only:
#   blender.exe -b --factory-startup --python BlenderSources/MapExpansion/ArchiveCellars_build.py -- [--no-render]
# Exports one FBX per prop to Assets/Models/MapExpansion/ArchiveCellars and renders a preview of each to
# D:\Unity\_shots\2026-12-03_map-expansion\ArchiveCellars\blender (skipped with --no-render).
#
# Blender is Z-up, metres at game scale (heroes stand about 2.5 m). Every prop's front faces -Y (Unity +Z) and its
# origin sits on the floor. Flat shaded, no UVs: Unity puts CastleOfDice/Village Triplanar materials on the
# material names below (ArchiveCellarsSetup.cs).
#   Seal_Stone_1..3      ruined seal stone: stepped round plinth with a rune ring, a broken standing stone with a
#                        carved sigil, a snapped iron band and violet crystals growing out of it (the three sigils)
#   Book_Chest           iron-bound book chest, shut and padlocked
#   Book_Chest_Open      the same chest thrown open, full of books
#   Bookshelf_Ruined     a standing shelf with sagging boards, few books and mould
#   Bookshelf_Toppled    the shelf fallen on its back over rubble, its books spilled around it
#   Book_Pile_A / _B     mouldy stack / spilled heap with an open book
#   Pact_Cauldron        big iron cauldron on three legs over a cold fire ring, violet brew
#   Glow_Mushrooms_A/_B  clusters of glowing mushrooms (on a rotten log / on stones)
#   Cellar_Pillar        square vault pillar with capital and four broken rib stubs (6.9 m)
#   Wall_Arcade          blind arch for the cellar walls (6 m wide, stands 0.45 m proud of the wall)
#   Cellar_Stair_Head    the way down in the Grand Archives: stone dais, open trapdoor, steps into a dark well,
#                        back wall with crystal lamps (back at y = +3, front steps at y = -3.6)
#   Candle_Cluster       a few candles of different heights on a stone
import bpy, bmesh, math, os, random, sys
from mathutils import Vector, Matrix, Euler

HERE = os.path.dirname(os.path.abspath(__file__))
OUT_DIR = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "Models", "MapExpansion", "ArchiveCellars"))
SHOT_DIR = r"D:\Unity\_shots\2026-12-03_map-expansion\ArchiveCellars\blender"
BLEND_PATH = os.path.join(HERE, "ArchiveCellars.blend")
RENDER = "--no-render" not in sys.argv
rnd = random.Random(1203)


def mat(name, rgb, rough=0.85, metal=0.0, emit=None):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*rgb, 1)
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Metallic"].default_value = metal
    if emit is not None:
        bsdf.inputs["Emission Color"].default_value = (*emit, 1)
        bsdf.inputs["Emission Strength"].default_value = 2.0
    m.diffuse_color = (*rgb, 1)
    return m


M_STONE = mat("AC_Stone", (0.42, 0.42, 0.47))
M_STONE_D = mat("AC_StoneDark", (0.27, 0.27, 0.32))
M_TRIM = mat("AC_StoneTrim", (0.56, 0.55, 0.56))
M_RUNE = mat("AC_RuneViolet", (0.62, 0.32, 0.95), 0.4, 0.0, (0.6, 0.3, 1.0))
M_CRYSTAL = mat("AC_Crystal", (0.55, 0.28, 0.90), 0.15, 0.0, (0.5, 0.22, 0.9))
M_WOOD = mat("AC_Wood", (0.30, 0.20, 0.13))
M_WOOD_L = mat("AC_WoodLight", (0.45, 0.32, 0.20))
M_IRON = mat("AC_Iron", (0.14, 0.14, 0.16), 0.55, 0.8)
M_BOOKS = [mat("AC_BookRed", (0.50, 0.12, 0.12)), mat("AC_BookBlue", (0.15, 0.22, 0.45)),
           mat("AC_BookGreen", (0.16, 0.36, 0.22)), mat("AC_BookBrown", (0.38, 0.25, 0.14))]
M_PAGE = mat("AC_Page", (0.82, 0.76, 0.60))
M_MOULD = mat("AC_Mould", (0.36, 0.46, 0.34))
M_BREW = mat("AC_Brew", (0.60, 0.25, 0.95), 0.2, 0.0, (0.6, 0.25, 1.0))
M_CAP = mat("AC_MushCap", (0.25, 0.85, 0.80), 0.4, 0.0, (0.2, 0.9, 0.8))
M_STEM = mat("AC_MushStem", (0.78, 0.84, 0.78))
M_VOID = mat("AC_Void", (0.02, 0.02, 0.03), 1.0)
M_EMBER = mat("AC_Ember", (0.95, 0.40, 0.10), 0.5, 0.0, (1.0, 0.4, 0.1))
M_WAX = mat("AC_Wax", (0.90, 0.86, 0.72))
M_FLAME = mat("AC_Flame", (1.0, 0.75, 0.30), 0.5, 0.0, (1.0, 0.7, 0.25))


def rot(rx=0.0, ry=0.0, rz=0.0):
    return Euler((math.radians(rx), math.radians(ry), math.radians(rz)), 'XYZ').to_matrix().to_4x4()


def tr(x, y, z):
    return Matrix.Translation((x, y, z))


class MB:
    """Collects closed solids into one bmesh; self.xf is applied to everything that is added."""

    def __init__(self):
        self.bm = bmesh.new()
        self.mats = []
        self.xf = Matrix.Identity(4)
        self.stack = []

    def push(self, m):
        self.stack.append(self.xf.copy())
        self.xf = self.xf @ m

    def pop(self):
        self.xf = self.stack.pop()

    def mi(self, m):
        if m not in self.mats:
            self.mats.append(m)
        return self.mats.index(m)

    def v(self, p):
        return self.bm.verts.new(self.xf @ Vector(p))

    def face(self, vs, idx):
        try:
            f = self.bm.faces.new(vs)
            f.material_index = idx
        except ValueError:
            pass

    def loft(self, rings, m, caps=True):
        """Rings of equal length (lists of points), joined in order."""
        idx = self.mi(m)
        vr = [[self.v(p) for p in ring] for ring in rings]
        n = len(vr[0])
        for i in range(len(vr) - 1):
            for s in range(n):
                self.face((vr[i][s], vr[i][(s + 1) % n], vr[i + 1][(s + 1) % n], vr[i + 1][s]), idx)
        if caps:
            self.face(list(reversed(vr[0])), idx)
            self.face(vr[-1], idx)

    def box(self, c, size, m, r=None, jit=0.0):
        hx, hy, hz = size[0] / 2, size[1] / 2, size[2] / 2
        local = tr(*c) @ (r if r is not None else Matrix.Identity(4))
        self.push(local)

        def j(p):
            return (p[0] + rnd.uniform(-jit, jit), p[1] + rnd.uniform(-jit, jit), p[2] + rnd.uniform(-jit, jit)) if jit else p

        self.loft([[j((-hx, -hy, -hz)), j((hx, -hy, -hz)), j((hx, hy, -hz)), j((-hx, hy, -hz))],
                   [j((-hx, -hy, hz)), j((hx, -hy, hz)), j((hx, hy, hz)), j((-hx, hy, hz))]], m)
        self.pop()

    @staticmethod
    def _basis(d):
        d = d.normalized()
        up = Vector((0, 0, 1)) if abs(d.z) < 0.95 else Vector((1, 0, 0))
        a = d.cross(up).normalized()
        b = a.cross(d).normalized()
        return a, b

    def prism(self, p0, p1, r0, r1, m, segs=6, twist=0.0):
        """n-gon between two points; r1 = 0 gives a point."""
        p0, p1 = Vector(p0), Vector(p1)
        a, b = self._basis(p1 - p0)
        rings = []
        for p, r in ((p0, r0), (p1, max(r1, 0.001))):
            rings.append([tuple(p + (a * math.cos(2 * math.pi * s / segs + twist) + b * math.sin(2 * math.pi * s / segs + twist)) * r)
                          for s in range(segs)])
        self.loft(rings, m)

    def beam(self, p0, p1, w, h, m):
        """Box between two points: w across (horizontal), h the other way."""
        p0, p1 = Vector(p0), Vector(p1)
        a, b = self._basis(p1 - p0)
        rings = [[tuple(p - a * w / 2 - b * h / 2), tuple(p + a * w / 2 - b * h / 2), tuple(p + a * w / 2 + b * h / 2), tuple(p - a * w / 2 + b * h / 2)]
                 for p in (p0, p1)]
        self.loft(rings, m)

    def lathe(self, profile, m, c=(0, 0, 0), segs=10):
        """Revolves (r, z) points around Z at c; closed with caps at both ends."""
        rings = [[(c[0] + r * math.cos(2 * math.pi * s / segs), c[1] + r * math.sin(2 * math.pi * s / segs), c[2] + z) for s in range(segs)]
                 for r, z in profile]
        self.loft(rings, m)

    def rock(self, c, r, m, squash=(1, 1, 1), rough=0.22):
        idx = self.mi(m)
        ret = bmesh.ops.create_icosphere(self.bm, subdivisions=1, radius=1.0)
        faces = set()
        yaw = rot(0, 0, rnd.uniform(0, 360))
        for v in ret['verts']:
            p = Vector((v.co.x * squash[0], v.co.y * squash[1], v.co.z * squash[2])) * r * (1 + rnd.uniform(-rough, rough))
            v.co = self.xf @ (Vector(c) + (yaw @ p))
            faces.update(v.link_faces)
        for f in faces:
            f.material_index = idx

    def crystal(self, base, direction, length, r, m=None):
        m = m or M_CRYSTAL
        base, d = Vector(base), Vector(direction).normalized()
        mid = base + d * length * 0.72
        self.prism(base, mid, r, r * 0.9, m, 6)
        self.prism(mid, base + d * length, r * 0.9, 0.0, m, 6)

    def book(self, c, r=None, size=None, m=None, plain=False):
        """A book lying flat at c (its centre), spine toward -Y."""
        w, d, t = size or (rnd.uniform(0.26, 0.36), rnd.uniform(0.20, 0.27), rnd.uniform(0.05, 0.10))
        m = m or rnd.choice(M_BOOKS)
        self.push(tr(*c) @ (r if r is not None else Matrix.Identity(4)))
        if plain:
            self.box((0, 0, 0), (w, d, t), m)
        else:
            c_t = 0.014
            self.box((0, 0, -t / 2 + c_t / 2), (w, d, c_t), m)
            self.box((0, 0, t / 2 - c_t / 2), (w, d, c_t), m)
            self.box((0, -d / 2 + c_t / 2, 0), (w, c_t, t - 2 * c_t), m)
            self.box((0, 0.012, 0), (w - 0.03, d - 0.04, t - 2 * c_t), M_PAGE)
        self.pop()

    def open_book(self, c, r=None):
        self.push(tr(*c) @ (r if r is not None else Matrix.Identity(4)))
        m = rnd.choice(M_BOOKS)
        for s in (-1, 1):
            self.box((s * 0.15, 0, 0.012), (0.30, 0.38, 0.015), m, rot(0, -s * 8, 0))
            self.box((s * 0.145, 0, 0.04), (0.27, 0.35, 0.035), M_PAGE, rot(0, -s * 8, 0))
        self.pop()

    def to_object(self, name, coll):
        me = bpy.data.meshes.new(name)
        self.bm.to_mesh(me)
        self.bm.free()
        for m in self.mats:
            me.materials.append(m)
        ob = bpy.data.objects.new(name, me)
        coll.objects.link(ob)
        return ob


# ---------------------------------------------------------------------------------------------- the props

def seal_stone(coll, n):
    r = random.Random(40 + n)
    mb = MB()
    height = (1.95, 1.7, 2.1)[n - 1]
    lean = ((2, -3), (-4, 2), (3, 4))[n - 1]
    # Stepped plinth, one bite broken out of the lower step
    mb.lathe([(1.30, 0.0), (1.30, 0.16), (1.12, 0.20), (1.12, 0.34), (0.90, 0.38), (0.0, 0.38)], M_STONE_D, segs=10)
    # Rune ring on the lower step: ten worn tiles, two missing
    for k in range(10):
        if k in ((n * 3) % 10, (n * 3 + 4) % 10):
            continue
        a = 2 * math.pi * (k + 0.5) / 10
        mb.box((1.21 * math.cos(a), 1.21 * math.sin(a), 0.175), (0.11, 0.30, 0.04), M_RUNE, rot(0, 0, math.degrees(a)))
    # The standing stone: an eight-sided slab, tapering, broken off on a slant
    rx, ry, ch = 0.50, 0.27, 0.10
    mb.push(tr(0, 0, 0.36) @ rot(lean[0], lean[1], 0))

    def ring(z, s, top=False):
        pts = [(-rx + ch, -ry), (rx - ch, -ry), (rx, -ry + ch), (rx, ry - ch), (rx - ch, ry), (-rx + ch, ry), (-rx, ry - ch), (-rx, -ry + ch)]
        out = []
        for x, y in pts:
            zz = z
            if top:
                zz = z - 0.55 * (x / rx * (1 if n != 2 else -1) * 0.5 + 0.5) + r.uniform(-0.06, 0.06)
            out.append((x * s + r.uniform(-0.015, 0.015), y * s + r.uniform(-0.015, 0.015), zz))
        return out

    h = height - 0.36
    mb.loft([ring(0, 1.0), ring(h * 0.35, 0.96), ring(h * 0.7, 0.9), ring(h, 0.84, True)], M_STONE)
    # Carved sigil on the front face: a plaque with a diamond, a stroke and two dots
    zc = h * 0.42
    mb.box((0, -ry * 0.95 - 0.02, zc), (0.56, 0.05, 0.74), M_STONE_D)
    y = -ry * 0.95 - 0.05
    for s in (-1, 1):
        for t in (-1, 1):
            mb.box((s * 0.095, y, zc + t * 0.095 + 0.06), (0.27, 0.03, 0.045), M_RUNE, rot(0, s * t * 45, 0))
    mb.box((0, y, zc - 0.02), (0.045, 0.03, 0.5), M_RUNE)
    for s in (-1, 1):
        mb.box((s * 0.19, y, zc - 0.25), (0.06, 0.03, 0.06), M_RUNE, rot(0, 45, 0))
    # Iron band that once sealed it, snapped at the back, one end hanging
    zb = h * 0.80
    sb = 0.90
    mb.box((0, -ry * sb - 0.03, zb), (rx * 2 * sb + 0.10, 0.04, 0.10), M_IRON)
    for s in (-1, 1):
        mb.box((s * (rx * sb + 0.03), 0, zb), (0.04, ry * 2 * sb + 0.10, 0.10), M_IRON)
    mb.box((-rx * 0.45, ry * sb + 0.03, zb), (rx * 0.9, 0.04, 0.10), M_IRON)
    mb.box((rx * 0.75, ry * sb + 0.06, zb - 0.18), (0.10, 0.04, 0.36), M_IRON, rot(12, 0, 8))
    # Crystals breaking out of the top
    mb.crystal((0.12, 0.0, h - 0.45), (0.25, 0.1, 1), 0.62, 0.085)
    mb.crystal((-0.12, 0.05, h - 0.45), (-0.4, -0.1, 1), 0.48, 0.07)
    mb.pop()
    # Crystals at the foot, on the plinth and beside it
    side = 1 if n != 2 else -1
    base = Vector((side * 0.62, -0.42, 0.34))
    for k in range(5):
        d = Vector((side * r.uniform(0.1, 0.8), r.uniform(-0.7, 0.2), 1.0))
        off = Vector((r.uniform(-0.22, 0.22), r.uniform(-0.2, 0.2), 0))
        mb.crystal(base + off, d, r.uniform(0.45, 0.95), r.uniform(0.06, 0.12))
    for k in range(3):
        a = math.radians(200 + n * 40 + k * 18)
        p = Vector((1.42 * math.cos(a), 1.42 * math.sin(a), 0.0))
        mb.crystal(p, (math.cos(a) * 0.4, math.sin(a) * 0.4, 1), r.uniform(0.3, 0.55), r.uniform(0.05, 0.08))
    # The broken-off top and rubble
    mb.rock((-side * 0.78, 0.45, 0.50), 0.26, M_STONE, (1.2, 0.9, 0.7))
    mb.rock((-side * 1.35, -0.75, 0.13), 0.22, M_STONE, (1.2, 1.0, 0.6))
    mb.rock((side * 0.4, 1.38, 0.10), 0.17, M_STONE_D, (1.0, 1.0, 0.6))
    return mb.to_object("Seal_Stone_%d" % n, coll)


def chest_parts(mb, open_lid):
    w, d, h = 1.40, 0.85, 0.60
    for s in (-1, 1):
        mb.box((s * 0.5, 0, 0.05), (0.16, d + 0.06, 0.10), M_WOOD)
    mb.box((0, 0, 0.10 + h / 2), (w, d, h), M_WOOD_L)
    for x in (-0.52, 0.0, 0.52):
        mb.box((x, 0, 0.10 + h / 2), (0.10, d + 0.04, h + 0.02), M_IRON)
    mb.box((0, 0, 0.14), (w + 0.04, d + 0.04, 0.07), M_IRON)
    mb.box((0, 0, 0.10 + h - 0.035), (w + 0.04, d + 0.04, 0.07), M_IRON)
    for s in (-1, 1):
        # ring handles
        mb.box((s * (w / 2 + 0.03), 0, 0.50), (0.04, 0.14, 0.10), M_IRON)
        mb.box((s * (w / 2 + 0.07), 0, 0.40), (0.035, 0.30, 0.035), M_IRON)
        for t in (-1, 1):
            mb.box((s * (w / 2 + 0.07), t * 0.14, 0.45), (0.035, 0.035, 0.12), M_IRON)
    # lock plate
    mb.box((0, -d / 2 - 0.03, 0.56), (0.20, 0.03, 0.24), M_IRON)
    top = 0.10 + h

    def arc(x, scale):
        pts = [(x, -d / 2 * scale, 0.0), (x, d / 2 * scale, 0.0)]
        for k in range(1, 6):
            a = math.pi * k / 6
            pts.append((x, d / 2 * scale * math.cos(a), 0.34 * scale * math.sin(a)))
        return [pts[0]] + list(reversed(pts[2:])) + [pts[1]]

    hinge = tr(0, d / 2, top) @ (rot(-104, 0, 0) if open_lid else Matrix.Identity(4)) @ tr(0, -d / 2, 0)
    mb.push(hinge)
    mb.loft([arc(-w / 2, 1.0), arc(w / 2, 1.0)], M_WOOD_L)
    for x in (-0.52, 0.0, 0.52):
        mb.loft([arc(x - 0.05, 1.06), arc(x + 0.05, 1.06)], M_IRON)
    mb.box((0, -d / 2 - 0.02, 0.06), (0.14, 0.03, 0.16), M_IRON)
    mb.pop()
    if not open_lid:
        mb.box((0, -d / 2 - 0.06, 0.60), (0.13, 0.05, 0.15), M_IRON)  # padlock
    else:
        mb.box((0, 0, top + 0.005), (w - 0.12, d - 0.12, 0.02), M_VOID)
        for k in range(7):
            mb.book((rnd.uniform(-0.45, 0.45), rnd.uniform(-0.22, 0.22), top + 0.05 + 0.02 * k), rot(rnd.uniform(-10, 10), rnd.uniform(-10, 10), rnd.uniform(0, 360)))
        mb.book((0.2, -0.75, 0.05), rot(0, 0, 25))
        mb.book((-0.35, -0.85, 0.05), rot(0, 0, -50))
        mb.open_book((-0.9, -0.5, 0.0), rot(0, 0, 20))


def book_chest(coll, open_lid):
    mb = MB()
    chest_parts(mb, open_lid)
    return mb.to_object("Book_Chest_Open" if open_lid else "Book_Chest", coll)


SHELF_W, SHELF_H, SHELF_D = 2.4, 3.2, 0.6


def shelf_frame(mb, fill, broken):
    w, h, d = SHELF_W, SHELF_H, SHELF_D
    for s in (-1, 1):
        mb.box((s * (w / 2 - 0.04), 0, h / 2), (0.08, d, h), M_WOOD)
    mb.box((0, d / 2 - 0.02, h / 2), (w - 0.1, 0.04, h - 0.1), M_WOOD)
    mb.box((0, 0, h - 0.04), (w + 0.14, d + 0.08, 0.10), M_WOOD)
    mb.box((0, 0, 0.06), (w, d, 0.12), M_WOOD)
    levels = [0.12, 0.74, 1.36, 1.98, 2.60]
    for i, z in enumerate(levels):
        sag = i == broken
        if i > 0:
            if sag:
                # one end fallen to the shelf below
                mb.box((0.02, 0, z - 0.28), (w - 0.2, d - 0.06, 0.05), M_WOOD_L, rot(0, 14, 0))
            else:
                mb.box((0, 0, z), (w - 0.16, d - 0.04, 0.05), M_WOOD_L)
        if sag:
            continue
        x = -w / 2 + 0.12
        while x < w / 2 - 0.2:
            bw = rnd.uniform(0.05, 0.11)
            if rnd.random() > fill:
                x += rnd.uniform(0.15, 0.5)
                continue
            bh = rnd.uniform(0.30, 0.50)
            bd = rnd.uniform(0.28, 0.38)
            tilt = rnd.choice((0, 0, 0, 12, -12))
            mb.box((x + bw / 2, -d / 2 + 0.06 + bd / 2, z + 0.03 + bh / 2), (bw, bd, bh), rnd.choice(M_BOOKS), rot(0, tilt, 0))
            x += bw + (0.012 if tilt == 0 else 0.09)
        if rnd.random() < 0.6:
            mb.book((rnd.uniform(-0.8, 0.8), -0.05, z + 0.07), rot(0, 0, rnd.uniform(-30, 30)))
    # mould creeping over the top and one side
    mb.rock((-0.7, -0.05, h + 0.03), 0.3, M_MOULD, (1.3, 0.8, 0.22))
    mb.rock((0.85, -0.2, h + 0.02), 0.2, M_MOULD, (1.2, 0.8, 0.25))
    mb.rock((-w / 2 - 0.02, -0.1, 1.1), 0.3, M_MOULD, (0.2, 0.8, 1.3))


def bookshelf_ruined(coll):
    mb = MB()
    shelf_frame(mb, 0.55, 3)
    mb.book((0.5, -0.6, 0.05), rot(0, 0, 30))
    mb.book((0.75, -0.75, 0.05), rot(0, 0, -15))
    mb.book((-0.9, -0.55, 0.05), rot(0, 0, 70))
    return mb.to_object("Bookshelf_Ruined", coll)


def bookshelf_toppled(coll):
    mb = MB()
    # Lying on its back, books up, its top end propped on rubble
    mb.push(tr(0, -1.55, 0.32) @ rot(-78, 0, 6))
    shelf_frame(mb, 0.3, 2)
    mb.pop()
    mb.rock((0.5, 1.35, 0.25), 0.42, M_STONE, (1.2, 1.0, 0.8))
    mb.rock((-0.6, 1.5, 0.2), 0.35, M_STONE_D, (1.2, 1.0, 0.8))
    mb.box((1.55, 0.4, 0.03), (0.18, 1.5, 0.05), M_WOOD_L, rot(0, 0, 24))
    # The spill
    for k in range(20):
        a = rnd.uniform(0, 2 * math.pi)
        rad = rnd.uniform(1.5, 2.3)
        x, y = math.cos(a) * rad * 0.85, math.sin(a) * rad * 1.05 - 0.2
        if abs(x) < 1.35 and -1.7 < y < 1.8:
            x = math.copysign(rnd.uniform(1.4, 1.95), x)
        mb.book((x, y, 0.05), rot(rnd.uniform(-6, 6), rnd.uniform(-6, 6), rnd.uniform(0, 360)))
        if k % 5 == 0:
            mb.book((x + 0.05, y + 0.04, 0.14), rot(0, 0, rnd.uniform(0, 360)))
    mb.open_book((-1.7, -1.3, 0.0), rot(0, 0, 40))
    mb.open_book((1.75, 1.2, 0.0), rot(0, 0, -65))
    mb.rock((-1.6, 0.6, 0.02), 0.3, M_MOULD, (1.3, 1.0, 0.15))
    return mb.to_object("Bookshelf_Toppled", coll)


def book_pile(coll, heap):
    mb = MB()
    if not heap:
        z = 0.0
        for k in range(10):
            t = rnd.uniform(0.06, 0.11)
            mb.book((rnd.uniform(-0.04, 0.04) + k * 0.008, rnd.uniform(-0.04, 0.04), z + t / 2), rot(0, 0, rnd.uniform(-25, 25)), (rnd.uniform(0.3, 0.4), rnd.uniform(0.22, 0.3), t))
            z += t
        mb.book((0.42, 0.05, 0.19), rot(0, 62, 8), (0.36, 0.26, 0.08))
        mb.book((-0.38, -0.2, 0.05), rot(0, 0, 40))
        mb.book((-0.42, -0.16, 0.13), rot(0, 0, 75))
        mb.rock((0.02, 0.0, z + 0.01), 0.16, M_MOULD, (1.2, 0.9, 0.25))
        mb.rock((0.3, -0.35, 0.02), 0.2, M_MOULD, (1.2, 1.0, 0.15))
    else:
        for k in range(16):
            a = rnd.uniform(0, 2 * math.pi)
            rad = rnd.uniform(0, 0.75)
            lift = max(0.0, 0.36 - rad * 0.42)
            mb.book((math.cos(a) * rad, math.sin(a) * rad, 0.05 + lift), rot(rnd.uniform(-14, 14), rnd.uniform(-14, 14), rnd.uniform(0, 360)))
        mb.open_book((0.05, -0.05, 0.44), rot(4, -3, 20))
        mb.rock((-0.6, 0.4, 0.02), 0.24, M_MOULD, (1.3, 1.0, 0.15))
        mb.rock((0.5, -0.55, 0.04), 0.15, M_MOULD, (1.2, 1.0, 0.3))
    return mb.to_object("Book_Pile_B" if heap else "Book_Pile_A", coll)


def cauldron(coll):
    mb = MB()
    mb.lathe([(0.0, 0.34), (0.30, 0.34), (0.66, 0.46), (0.90, 0.80), (0.92, 1.10), (0.80, 1.32), (0.86, 1.46), (0.74, 1.46), (0.72, 1.38), (0.0, 1.38)], M_IRON, segs=10)
    mb.lathe([(0.0, 1.38), (0.71, 1.38), (0.71, 1.42), (0.0, 1.42)], M_BREW, segs=10)
    for k in range(3):
        a = 2 * math.pi * k / 3 + 0.5
        mb.prism((0.55 * math.cos(a), 0.55 * math.sin(a), 0.55), (0.82 * math.cos(a), 0.82 * math.sin(a), 0.0), 0.08, 0.055, M_IRON, 5)
    for s in (-1, 1):
        mb.box((s * 0.93, 0, 1.20), (0.08, 0.16, 0.10), M_IRON)
        mb.box((s * 1.0, 0, 0.98), (0.04, 0.34, 0.04), M_IRON)
        for t in (-1, 1):
            mb.box((s * 0.98, t * 0.16, 1.09), (0.04, 0.04, 0.24), M_IRON)
    # bubbles and the ladle
    mb.rock((0.25, 0.15, 1.43), 0.09, M_BREW, rough=0.05)
    mb.rock((-0.3, -0.1, 1.42), 0.06, M_BREW, rough=0.05)
    mb.rock((0.05, -0.35, 1.42), 0.05, M_BREW, rough=0.05)
    mb.prism((-0.2, 0.3, 1.40), (-0.95, 0.75, 1.95), 0.03, 0.03, M_WOOD, 5)
    # cold fire ring
    for k in range(9):
        a = 2 * math.pi * k / 9
        mb.rock((1.30 * math.cos(a), 1.30 * math.sin(a), 0.12), rnd.uniform(0.2, 0.28), M_STONE if k % 2 else M_STONE_D, (1.1, 1.0, 0.75))
    for k in range(4):
        a = 2 * math.pi * k / 4 + 0.4
        mb.prism((0.2 * math.cos(a), 0.2 * math.sin(a), 0.22), (1.0 * math.cos(a), 1.0 * math.sin(a), 0.08), 0.09, 0.08, M_WOOD, 6)
        mb.box((0.6 * math.cos(a + 0.5), 0.6 * math.sin(a + 0.5), 0.06), (0.14, 0.12, 0.08), M_EMBER, rot(0, 0, k * 40), 0.02)
    return mb.to_object("Pact_Cauldron", coll)


def mushroom(mb, p, h, r, leanx=0.0, leany=0.0):
    top = (p[0] + leanx, p[1] + leany, p[2] + h)
    mb.prism(p, top, r * 0.28, r * 0.2, M_STEM, 6)
    a = (top[0], top[1], top[2] - 0.03)
    b = (top[0] + leanx * 0.2, top[1] + leany * 0.2, top[2] + r * 0.42)
    c = (top[0] + leanx * 0.3, top[1] + leany * 0.3, top[2] + r * 0.7)
    mb.prism(a, b, r, r * 0.62, M_CAP, 7)
    mb.prism(b, c, r * 0.62, r * 0.1, M_CAP, 7)


def mushrooms(coll, variant):
    mb = MB()
    if variant == 0:
        mb.prism((-0.8, 0.1, 0.16), (0.8, -0.05, 0.14), 0.17, 0.15, M_WOOD, 7)
        mb.rock((0.2, 0.0, 0.26), 0.2, M_MOULD, (1.4, 0.8, 0.3))
        spots = [(-0.55, 0.05, 0.3, 0.75, 0.24), (-0.2, -0.12, 0.26, 0.45, 0.16), (0.1, 0.1, 0.3, 0.95, 0.30), (0.45, -0.05, 0.27, 0.55, 0.19),
                 (0.7, 0.3, 0.0, 0.35, 0.13), (-0.75, -0.35, 0.0, 0.4, 0.15), (0.25, -0.45, 0.0, 0.28, 0.11)]
    else:
        mb.rock((0.0, 0.0, 0.14), 0.42, M_STONE_D, (1.2, 1.0, 0.5))
        mb.rock((0.55, 0.3, 0.1), 0.25, M_STONE, (1.1, 1.0, 0.6))
        spots = [(0.0, 0.05, 0.3, 1.15, 0.36), (-0.35, -0.25, 0.1, 0.6, 0.2), (0.35, -0.2, 0.15, 0.75, 0.25), (-0.45, 0.35, 0.0, 0.45, 0.16),
                 (0.6, 0.55, 0.0, 0.3, 0.12), (0.1, -0.6, 0.0, 0.34, 0.13), (-0.7, 0.0, 0.0, 0.25, 0.1), (0.8, -0.1, 0.0, 0.42, 0.14)]
    for x, y, z, h, r in spots:
        mushroom(mb, (x, y, z), h, r, rnd.uniform(-0.08, 0.08), rnd.uniform(-0.08, 0.08))
    return mb.to_object("Glow_Mushrooms_B" if variant else "Glow_Mushrooms_A", coll)


def pillar(coll):
    mb = MB()
    mb.box((0, 0, 0.2), (1.35, 1.35, 0.4), M_STONE_D, jit=0.015)
    mb.box((0, 0, 0.52), (1.12, 1.12, 0.26), M_TRIM)
    mb.prism((0, 0, 0.65), (0, 0, 4.3), 0.50, 0.46, M_STONE, 8, math.pi / 8)
    mb.box((0, 0, 4.4), (1.0, 1.0, 0.22), M_TRIM)
    mb.box((0, 0, 4.66), (1.3, 1.3, 0.32), M_STONE_D, jit=0.015)
    # Four ribs spring from the capital and break off
    for k in range(4):
        a = math.pi / 2 * k
        dx, dy = math.cos(a), math.sin(a)
        steps = (3, 2, 3, 1)[k]
        prev = Vector((dx * 0.35, dy * 0.35, 4.82))
        for i in range(1, steps + 1):
            ang = math.radians(20 * i)
            out = 0.35 + 3.0 * (1 - math.cos(ang))
            p = Vector((dx * out, dy * out, 4.82 + 3.0 * math.sin(ang)))
            mb.beam(prev, p, 0.42, 0.46, M_STONE if i % 2 else M_TRIM)
            prev = p
    mb.rock((0.75, -0.6, 0.12), 0.2, M_STONE, (1.1, 1.0, 0.7))
    return mb.to_object("Cellar_Pillar", coll)


def wall_arcade(coll):
    mb = MB()
    d = 0.45
    for s in (-1, 1):
        x = s * 2.65
        mb.box((x, -d / 2 - 0.03, 0.2), (0.86, d + 0.06, 0.4), M_STONE_D)
        mb.box((x, -d / 2, 1.8), (0.7, d, 2.8), M_STONE, jit=0.01)
        mb.box((x, -d / 2 - 0.04, 3.3), (0.9, d + 0.08, 0.26), M_TRIM)
    n = 9
    rad = 2.65
    for k in range(n):
        a0, a1 = math.pi * k / n, math.pi * (k + 1) / n
        p0 = (rad * math.cos(a0), -d / 2, 3.43 + rad * math.sin(a0))
        p1 = (rad * math.cos(a1), -d / 2, 3.43 + rad * math.sin(a1))
        key = k == n // 2
        mb.beam(p0, p1, d + (0.1 if key else 0.0), 0.72 if key else 0.58, M_TRIM if (k % 2 == 0 or key) else M_STONE)
    mb.box((0, -d - 0.06, 3.43 + rad), (0.2, 0.04, 0.2), M_RUNE, rot(0, 45, 0))
    return mb.to_object("Wall_Arcade", coll)


def candles(mb, c, count=4):
    for k in range(count):
        a = 2 * math.pi * k / count + 0.3
        rr = 0.0 if k == 0 else 0.13
        h = rnd.uniform(0.14, 0.38)
        p = (c[0] + rr * math.cos(a), c[1] + rr * math.sin(a), c[2])
        mb.prism(p, (p[0], p[1], p[2] + h), 0.045, 0.04, M_WAX, 6)
        mb.prism((p[0], p[1], p[2] + h + 0.01), (p[0], p[1], p[2] + h + 0.12), 0.025, 0.0, M_FLAME, 5)
    mb.rock((c[0], c[1], c[2] + 0.005), 0.2, M_WAX, (1.0, 1.0, 0.1), 0.1)


def candle_cluster(coll):
    mb = MB()
    mb.rock((0, 0, 0.14), 0.34, M_STONE, (1.1, 1.0, 0.5), 0.12)
    candles(mb, (0, 0, 0.27), 5)
    return mb.to_object("Candle_Cluster", coll)


def stair_head(coll):
    mb = MB()
    top = 0.5
    ox, oy0, oy1 = 1.2, -1.9, 2.3  # the well
    # Dais around the well, one step up at the front
    mb.box((0, -3.3, 0.125), (3.8, 0.6, 0.25), M_TRIM)
    mb.box((0, (-3.0 + oy0) / 2, top / 2), (4.6, oy0 + 3.0, top), M_STONE)
    for s in (-1, 1):
        mb.box((s * (ox + 2.3) / 2, (oy0 + oy1) / 2, top / 2), (2.3 - ox, oy1 - oy0, top), M_STONE)
    mb.box((0, (oy1 + 3.0) / 2, top / 2), (4.6, 3.0 - oy1, top), M_STONE)
    # Steps sinking into the well, then darkness
    for k in range(4):
        z = top - 0.11 * (k + 1)
        mb.box((0, oy0 + 0.25 + 0.5 * k, z / 2), (ox * 2, 0.5, z), M_TRIM if k < 2 else M_STONE_D)
    mb.box((0, (oy0 + 2.0 + oy1) / 2, 0.02), (ox * 2, oy1 - oy0 - 2.0, 0.04), M_VOID)
    # Kerb walls and the back wall with a blind arch
    for s in (-1, 1):
        mb.box((s * (ox + 0.2), (oy0 + oy1) / 2, top + 0.4), (0.4, oy1 - oy0, 0.8), M_STONE, jit=0.01)
        mb.box((s * (ox + 0.2), (oy0 + oy1) / 2, top + 0.86), (0.52, oy1 - oy0 + 0.1, 0.12), M_TRIM)
        # front posts with candles
        mb.box((s * (ox + 0.2), oy0 - 0.25, top + 0.6), (0.56, 0.56, 1.2), M_STONE_D)
        mb.box((s * (ox + 0.2), oy0 - 0.25, top + 1.26), (0.7, 0.7, 0.12), M_TRIM)
        candles(mb, (s * (ox + 0.2), oy0 - 0.25, top + 1.32), 3)
    mb.box((0, (oy1 + 3.0) / 2, top + 1.6), (4.6, 3.0 - oy1, 3.2), M_STONE, jit=0.01)
    mb.box((0, 2.65, top + 3.3), (4.9, 0.8, 0.2), M_TRIM)
    mb.box((0, oy1 - 0.02, top + 1.05), (2.0, 0.06, 2.1), M_VOID)
    for k in range(7):
        a0, a1 = math.pi * k / 7, math.pi * (k + 1) / 7
        mb.beam((1.15 * math.cos(a0), oy1 - 0.08, top + 2.1 + 1.15 * math.sin(a0) * 0.75), (1.15 * math.cos(a1), oy1 - 0.08, top + 2.1 + 1.15 * math.sin(a1) * 0.75),
                0.22, 0.3, M_TRIM if k % 2 == 0 else M_STONE_D)
    for s in (-1, 1):
        mb.box((s * 1.15, oy1 - 0.08, top + 1.05), (0.3, 0.22, 2.1), M_TRIM)
        # crystal lamps on iron brackets
        mb.box((s * 1.85, oy1 - 0.2, top + 2.0), (0.08, 0.4, 0.08), M_IRON)
        mb.box((s * 1.85, oy1 - 0.4, top + 2.05), (0.22, 0.22, 0.06), M_IRON)
        mb.crystal((s * 1.85, oy1 - 0.4, top + 2.08), (0, 0, 1), 0.5, 0.1)
    # The trapdoor: two iron-bound leaves thrown open over the kerbs
    for s in (-1, 1):
        mb.push(tr(s * (ox + 0.42), (oy0 + oy1) / 2, top + 0.94) @ rot(0, s * 62, 0))
        mb.box((s * 0.62, 0, 0), (1.24, oy1 - oy0 - 0.3, 0.09), M_WOOD_L)
        for y in (-1.4, 0.0, 1.4):
            mb.box((s * 0.62, y, 0.0), (1.28, 0.14, 0.13), M_IRON)
        mb.box((s * 1.1, 0.7, -s * 0.07), (0.05, 0.3, 0.05), M_IRON)
        mb.pop()
    return mb.to_object("Cellar_Stair_Head", coll)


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
    world = bpy.data.worlds.new("AC_World")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.45, 0.45, 0.60, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.8
    scene.world = world
    sun = bpy.data.objects.new("AC_Sun", bpy.data.lights.new("AC_Sun", 'SUN'))
    sun.data.energy = 3.0
    sun.data.angle = 0.05
    sun.rotation_euler = (math.radians(52), 0, math.radians(-38))
    scene.collection.objects.link(sun)
    cam = bpy.data.objects.new("AC_Cam", bpy.data.cameras.new("AC_Cam"))
    cam.data.lens = 50
    scene.collection.objects.link(cam)
    scene.camera = cam
    me = bpy.data.meshes.new("AC_Floor")
    me.from_pydata([(-40, -40, 0), (40, -40, 0), (40, 40, 0), (-40, 40, 0)], [], [(0, 1, 2, 3)])
    floor = bpy.data.objects.new("AC_Floor", me)
    me.materials.append(mat("AC_FloorPreview", (0.36, 0.35, 0.38)))
    scene.collection.objects.link(floor)
    return cam, floor


def render(scene, cam, ob, props):
    for o in props:
        o.hide_render = o is not ob
    pts = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    centre, size = (lo + hi) / 2, (hi - lo).length
    cam.location = centre + Vector((-0.75, -1.25, 0.75)).normalized() * size * 1.45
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
        lambda: seal_stone(coll, 1), lambda: seal_stone(coll, 2), lambda: seal_stone(coll, 3),
        lambda: book_chest(coll, False), lambda: book_chest(coll, True),
        lambda: bookshelf_ruined(coll), lambda: bookshelf_toppled(coll),
        lambda: book_pile(coll, False), lambda: book_pile(coll, True),
        lambda: cauldron(coll), lambda: mushrooms(coll, 0), lambda: mushrooms(coll, 1),
        lambda: pillar(coll), lambda: wall_arcade(coll), lambda: candle_cluster(coll), lambda: stair_head(coll),
    ]
    props = []
    for fn in builders:
        ob = fn()
        finish(ob)
        props.append(ob)
        export(ob)
        print("[ArchiveCellars] %-20s %5d tris" % (ob.name, tri_count(ob)))
    if RENDER:
        cam, floor = setup_render(scene)
        for ob in props:
            render(scene, cam, ob, props)
        for o in props:
            o.hide_render = False
        bpy.data.objects.remove(floor, do_unlink=True)
    x = 0.0
    for ob in props:
        w = ob.dimensions.x
        ob.location.x = x + w / 2
        x += w + 1.5
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
    print("[ArchiveCellars] done ->", OUT_DIR)


build()
