# Builds the Elderwood props for Castle of Dice (map expansion v2, 2026-12-03): the ancient elder oak, the elven
# vault arch, the singing standing stones and their crystals, the echo stone, and forest set pieces.
#
# Run headless only:
#   blender -b --factory-startup --python BlenderSources/MapExpansion/Elderwood_build.py -- [--preview <dir>] [--only A,B]
# Exports one FBX per object to Assets/Models/MapExpansion/Elderwood. With --preview it also renders a PNG of each.
#
# Blender is Z-up, metres at game scale (heroes stand about 2.5 m). Unity turns the models so Blender +Y points
# along Unity -Z (the "front" of the arch, the oak's rope bough and the echo stone face +Y here). Origins sit on
# the ground. Flat shaded low poly; the material names map to CastleOfDice/Village Triplanar materials in
# ElderwoodSetup (Assets/Scripts/Editor/MapExpansion/ElderwoodSetup.cs).
import bpy, bmesh, math, os, random, sys
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
OUT_DIR = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "Models", "MapExpansion", "Elderwood"))
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
PREVIEW_DIR = ARGS[ARGS.index("--preview") + 1] if "--preview" in ARGS else None
ONLY = ARGS[ARGS.index("--only") + 1].split(",") if "--only" in ARGS else None


def mat(name, rgb, emit=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*rgb, 1)
    bsdf.inputs["Roughness"].default_value = 0.85
    if emit > 0:
        bsdf.inputs["Emission Color"].default_value = (*rgb, 1)
        bsdf.inputs["Emission Strength"].default_value = emit
    m.diffuse_color = (*rgb, 1)
    return m


BARK = mat("EW_Bark", (0.30, 0.23, 0.17))
BARK_D = mat("EW_BarkDark", (0.19, 0.14, 0.11))
LEAF = mat("EW_Leaf", (0.15, 0.36, 0.25))
LEAF_D = mat("EW_LeafDark", (0.09, 0.25, 0.20))
LEAF_L = mat("EW_LeafLight", (0.27, 0.47, 0.30))
MOSS = mat("EW_Moss", (0.30, 0.45, 0.18))
HOLLOW = mat("EW_Hollow", (0.04, 0.03, 0.03))
FUNGUS = mat("EW_Fungus", (0.75, 0.66, 0.50))
GLOWCAP = mat("EW_GlowCap", (0.35, 0.95, 0.85), 2.0)
STEM = mat("EW_Stem", (0.80, 0.86, 0.80))
ELF = mat("EW_ElfStone", (0.78, 0.82, 0.86))
ELF_D = mat("EW_ElfStoneDark", (0.52, 0.58, 0.66))
RUNE = mat("EW_Rune", (0.50, 0.80, 1.00), 3.0)
CRYSTAL_W = mat("EW_CrystalWhite", (0.86, 0.95, 1.00), 2.0)
CRYSTAL = mat("EW_Crystal", (0.75, 0.80, 0.95), 1.0)
MENHIR = mat("EW_Menhir", (0.50, 0.53, 0.58))
ROCK = mat("EW_Rock", (0.36, 0.37, 0.40))
ROCK_D = mat("EW_RockDark", (0.26, 0.27, 0.31))
VINE = mat("EW_Vine", (0.18, 0.38, 0.20))
HILL = mat("EW_Hill", (0.14, 0.27, 0.20))
SNOW = mat("EW_Snow", (0.85, 0.90, 0.98))
ROPE = mat("EW_Rope", (0.62, 0.50, 0.32))
WOOD = mat("EW_Wood", (0.42, 0.30, 0.19))
LANTERN = mat("EW_Lantern", (0.60, 0.90, 1.00), 3.0)


class MB:
    """Collects faces into one bmesh with a material list."""

    def __init__(self, seed=1):
        self.bm = bmesh.new()
        self.mats = []
        self.rng = random.Random(seed)

    def mi(self, m):
        if m not in self.mats:
            self.mats.append(m)
        return self.mats.index(m)

    def box(self, center, size, m, rot=None, taper=1.0):
        """A box; rot is a 3x3 Matrix; taper scales the top face (local +Z) in X and Y."""
        idx = self.mi(m)
        hx, hy, hz = size[0] / 2, size[1] / 2, size[2] / 2
        corners = []
        for z in (-hz, hz):
            k = taper if z > 0 else 1.0
            for y in (-hy, hy):
                for x in (-hx, hx):
                    corners.append(Vector((x * k, y * k, z)))
        c = Vector(center)
        vs = [self.bm.verts.new((rot @ p if rot else p) + c) for p in corners]
        for q in ((0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4), (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5)):
            self.bm.faces.new([vs[i] for i in q]).material_index = idx

    def tube(self, pts, radii, m, segs=6, jitter=0.0, cap=True, lobes=None, twist=0.0):
        """Lofts rings along the polyline pts with the radii. lobes = (count, amount, falloff_per_ring)."""
        idx = self.mi(m)
        pts = [Vector(p) for p in pts]
        rings = []
        ref = Vector((0, 0, 1))
        for i, p in enumerate(pts):
            if i == 0:
                t = pts[1] - pts[0]
            elif i == len(pts) - 1:
                t = pts[-1] - pts[-2]
            else:
                t = pts[i + 1] - pts[i - 1]
            t.normalize()
            a = ref.cross(t)
            if a.length < 0.05:
                a = Vector((1, 0, 0)).cross(t)
            a.normalize()
            b = t.cross(a)
            ring = []
            for s in range(segs):
                ang = 2 * math.pi * s / segs + twist * i
                r = radii[i] * (1 + self.rng.uniform(-jitter, jitter))
                if lobes:
                    n, amt, fall = lobes
                    r *= 1 + amt * max(0.0, 1 - fall * i) * math.sin(n * ang + 0.7)
                ring.append(self.bm.verts.new(p + a * (r * math.cos(ang)) + b * (r * math.sin(ang))))
            rings.append(ring)
        for i in range(len(rings) - 1):
            for s in range(segs):
                f = self.bm.faces.new((rings[i][s], rings[i][(s + 1) % segs], rings[i + 1][(s + 1) % segs], rings[i + 1][s]))
                f.material_index = idx
        if cap:
            self.bm.faces.new(list(reversed(rings[0]))).material_index = idx
            self.bm.faces.new(rings[-1]).material_index = idx
        return rings

    def blob(self, center, radius, m, subdiv=1, noise=0.18, squash=(1, 1, 1), flat_bottom=None):
        """A faceted lump: an icosphere with jittered vertices. flat_bottom clamps z to that height."""
        idx = self.mi(m)
        ret = bmesh.ops.create_icosphere(self.bm, subdivisions=subdiv, radius=1.0)
        c = Vector(center)
        for v in ret["verts"]:
            k = 1 + self.rng.uniform(-noise, noise)
            p = Vector((v.co.x * radius * squash[0] * k, v.co.y * radius * squash[1] * k, v.co.z * radius * squash[2] * k)) + c
            if flat_bottom is not None and p.z < flat_bottom:
                p.z = flat_bottom
            v.co = p
        for f in {f for v in ret["verts"] for f in v.link_faces}:
            f.material_index = idx

    def crystal(self, base, height, radius, m, tilt=(0, 0), sides=6, tip=0.3):
        """A hexagonal crystal shard standing on base, leaning by tilt (radians about X and Y)."""
        idx = self.mi(m)
        rot = Matrix.Rotation(tilt[0], 3, 'X') @ Matrix.Rotation(tilt[1], 3, 'Y')
        b = Vector(base)
        low, high = [], []
        for s in range(sides):
            a = 2 * math.pi * s / sides
            low.append(self.bm.verts.new(b + rot @ Vector((radius * 0.8 * math.cos(a), radius * 0.8 * math.sin(a), 0))))
            high.append(self.bm.verts.new(b + rot @ Vector((radius * math.cos(a), radius * math.sin(a), height * (1 - tip)))))
        top = self.bm.verts.new(b + rot @ Vector((radius * 0.15, 0, height)))
        for s in range(sides):
            n = (s + 1) % sides
            self.bm.faces.new((low[s], low[n], high[n], high[s])).material_index = idx
            self.bm.faces.new((high[s], high[n], top)).material_index = idx
        self.bm.faces.new(list(reversed(low))).material_index = idx

    def disc(self, center, radius, height, m, segs=12, taper=1.0, jitter=0.0):
        """A low cylinder (dais, cap)."""
        idx = self.mi(m)
        c = Vector(center)
        lo, hi = [], []
        for s in range(segs):
            a = 2 * math.pi * s / segs
            k = 1 + self.rng.uniform(-jitter, jitter)
            lo.append(self.bm.verts.new(c + Vector((radius * k * math.cos(a), radius * k * math.sin(a), 0))))
            hi.append(self.bm.verts.new(c + Vector((radius * k * taper * math.cos(a), radius * k * taper * math.sin(a), height))))
        for s in range(segs):
            n = (s + 1) % segs
            self.bm.faces.new((lo[s], lo[n], hi[n], hi[s])).material_index = idx
        self.bm.faces.new(hi).material_index = idx
        self.bm.faces.new(list(reversed(lo))).material_index = idx

    def to_object(self, name, coll):
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        me = bpy.data.meshes.new(name)
        self.bm.to_mesh(me)
        self.bm.free()
        for m in self.mats:
            me.materials.append(m)
        ob = bpy.data.objects.new(name, me)
        coll.objects.link(ob)
        return ob


def wiggle(rng, a, b, n, amp):
    """n+1 points from a to b with sideways noise (ends kept)."""
    a, b = Vector(a), Vector(b)
    pts = []
    for i in range(n + 1):
        t = i / n
        p = a.lerp(b, t)
        if 0 < i < n:
            p += Vector((rng.uniform(-amp, amp), rng.uniform(-amp, amp), rng.uniform(-amp, amp) * 0.6))
        pts.append(p)
    return pts


def taper(r0, r1, n):
    return [r0 + (r1 - r0) * i / n for i in range(n + 1)]


# ---------------------------------------------------------------- the ancient elder oak

OAK_BOUGHS = [
    # (start, end, start radius): the great limbs; the first is the rope bough reaching toward +Y
    ((0.1, 0.9, 5.0), (0.0, 6.4, 6.9), 0.62),
    ((0.8, 0.2, 6.0), (6.8, 2.2, 11.0), 0.70),
    ((-0.7, 0.3, 6.1), (-7.0, 1.2, 10.4), 0.68),
    ((0.3, -0.8, 6.2), (2.6, -6.2, 11.6), 0.66),
    ((-0.3, -0.6, 6.3), (-3.8, -5.4, 12.2), 0.60),
    ((0.0, 0.0, 6.4), (0.6, 0.8, 13.4), 0.62),
]


def oak_limb_points(rng, start, end, n=5, sag=0.0, amp=0.35):
    pts = wiggle(rng, start, end, n, amp)
    for i, p in enumerate(pts):
        t = i / n
        p.z += math.sin(t * math.pi) * sag
    return pts


def elder_oak(coll):
    b = MB(11)
    rng = b.rng
    # Trunk: buttressed foot, a waist, a swelling where the limbs part
    spine = [(0, 0, -0.4), (0, 0, 0.3), (0.05, 0.0, 1.2), (0.12, -0.05, 2.5), (0.05, 0.05, 4.0), (0.0, 0.1, 5.3), (0.05, 0.1, 6.6)]
    radii = [3.1, 2.55, 1.95, 1.65, 1.55, 1.7, 1.35]
    b.tube(spine, radii, BARK, segs=10, jitter=0.06, lobes=(5, 0.22, 0.3), twist=0.12)
    # Roots clawing outward
    for i in range(8):
        a = 2 * math.pi * i / 8 + rng.uniform(-0.2, 0.2)
        d = rng.uniform(3.6, 5.6)
        start = (1.6 * math.cos(a), 1.6 * math.sin(a), 1.0)
        mid = (2.7 * math.cos(a + 0.1), 2.7 * math.sin(a + 0.1), 0.42)
        end = (d * math.cos(a + 0.25), d * math.sin(a + 0.25), -0.25)
        pts = [Vector(start), Vector(mid), (Vector(mid) + Vector(end)) / 2 + Vector((rng.uniform(-0.3, 0.3), rng.uniform(-0.3, 0.3), 0.05)), Vector(end)]
        b.tube(pts, [0.78, 0.56, 0.36, 0.12], BARK if i % 2 else BARK_D, segs=6, jitter=0.08)
        b.blob((mid[0] * 1.25, mid[1] * 1.25, 0.52), 0.42, MOSS, 1, 0.2, (1.3, 1.0, 0.35))
    # Great limbs and their forks
    tips = []
    for k, (s, e, r0) in enumerate(OAK_BOUGHS):
        pts = oak_limb_points(rng, s, e, 5, 0.5 if k else 0.1, 0.35 if k else 0.12)
        b.tube(pts, taper(r0, 0.2 if k else 0.26, 5), BARK, segs=7, jitter=0.06)
        tips.append(pts[-1])
        if k == 0:
            continue
        for j in (2, 3, 4):
            base = pts[j]
            out = (pts[j] - Vector(s))
            out.z = 0
            if out.length < 0.01:
                out = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), 0))
            out.normalize()
            side = Vector((-out.y, out.x, 0)) * (1 if (j + k) % 2 else -1)
            tip = base + side * rng.uniform(2.2, 3.6) + out * rng.uniform(0.5, 1.5) + Vector((0, 0, rng.uniform(1.2, 2.6)))
            sub = wiggle(rng, base, tip, 3, 0.25)
            b.tube(sub, taper(0.3 - 0.04 * j, 0.08, 3), BARK_D if j % 2 else BARK, segs=5, jitter=0.05)
            tips.append(sub[-1])
    # A dead snag and a broken stub low on the trunk
    b.tube(wiggle(rng, (-1.0, -0.5, 3.4), (-2.6, -1.6, 4.4), 2, 0.1), [0.3, 0.2, 0.14], BARK_D, segs=5)
    b.tube([(1.1, -0.2, 2.6), (1.9, -0.5, 2.9)], [0.34, 0.26], BARK_D, segs=6)
    # The hollow: a dark knot facing the front, with a bark lip
    b.blob((0.1, 1.55, 2.0), 0.55, HOLLOW, 1, 0.05, (0.8, 0.35, 1.25))
    for i in range(9):
        a = 2 * math.pi * i / 9
        b.blob((0.1 + 0.55 * math.cos(a), 1.62, 2.0 + 0.82 * math.sin(a)), 0.26, BARK_D, 1, 0.2, (1, 0.7, 1))
    # Moss collars, bracket fungi
    for i in range(10):
        a = rng.uniform(0, 2 * math.pi)
        z = rng.uniform(0.6, 4.6)
        r = 1.5 + max(0.0, 1.4 - z) * 0.6
        b.blob((r * math.cos(a), r * math.sin(a), z), rng.uniform(0.3, 0.5), MOSS, 1, 0.25, (1.0, 1.0, 0.7))
    for i in range(7):
        a = rng.uniform(0.2, 2.6) + (0 if i % 2 else 3.0)
        z = 1.2 + i * 0.42
        b.disc((1.66 * math.cos(a), 1.66 * math.sin(a), z), 0.42, 0.1, FUNGUS, segs=7, taper=0.7)
    # Moss along the tops of the limbs and hanging drapes under them
    for k, (s, e, r0) in enumerate(OAK_BOUGHS[:5]):
        s, e = Vector(s), Vector(e)
        for t in (0.25, 0.45, 0.65):
            p = s.lerp(e, t)
            b.blob((p.x, p.y, p.z + r0 * 0.55 + (0.3 if k else 0.1)), 0.42, MOSS, 1, 0.2, (1.3, 1.3, 0.4))
        for t in (0.35, 0.55, 0.8):
            if k == 0 and t < 0.6:
                continue  # the rope hangs here
            p = s.lerp(e, t)
            ln = rng.uniform(0.9, 2.0)
            b.box((p.x + rng.uniform(-0.1, 0.1), p.y + rng.uniform(-0.1, 0.1), p.z - ln / 2), (0.16, 0.16, ln), VINE)
    ob = b.to_object("Elder_Oak", coll)
    return ob


def elder_oak_canopy(coll):
    b = MB(12)
    rng = b.rng
    # Leaf clumps round the limb ends and layered crowns above
    spots = []
    for k, (s, e, r0) in enumerate(OAK_BOUGHS[1:]):
        e = Vector(e)
        spots.append((e + Vector((0, 0, 0.8)), rng.uniform(3.6, 4.4)))
        for j in range(3):
            off = Vector((rng.uniform(-3.5, 3.5), rng.uniform(-3.5, 3.5), rng.uniform(-0.6, 2.2)))
            spots.append((e + off, rng.uniform(2.4, 3.4)))
    spots.append((Vector((0.5, 0.5, 15.2)), 4.4))
    spots.append((Vector((-2.5, 3.6, 12.2)), 3.0))
    spots.append((Vector((3.0, 4.0, 11.8)), 2.8))
    spots.append((Vector((0.2, 7.6, 9.4)), 2.3))
    mats = [LEAF, LEAF_D, LEAF, LEAF_L, LEAF_D]
    for i, (c, r) in enumerate(spots):
        b.blob(c, r, mats[i % len(mats)], 2, 0.13, (1.15, 1.15, 0.72))
    # smaller tufts round the big clumps break up the outline
    for i in range(34):
        c, r = spots[rng.randrange(len(spots))]
        a = rng.uniform(0, 2 * math.pi)
        p = c + Vector((math.cos(a) * r * 1.05, math.sin(a) * r * 1.05, rng.uniform(-0.5, 0.9) * r * 0.5))
        b.blob(p, rng.uniform(1.1, 1.8), mats[(i + 2) % len(mats)], 1, 0.2, (1.15, 1.15, 0.7))
    return b.to_object("Elder_Oak_Canopy", coll)


# ---------------------------------------------------------------- the elven vault arch

def arch_path(half, spring, apex, n_side=4, n_arc=7):
    """Centre line of a pointed arch, from the left foot to the right foot (x, z)."""
    left = [(-half, spring * i / n_side) for i in range(n_side + 1)]
    # ogive: a circular arc from the spring point to the apex whose centre lies on the spring line
    rise = apex - spring
    r = (half * half + rise * rise) / (2 * half)
    cx = -half + r
    a0 = math.pi
    a1 = math.pi - math.atan2(rise, cx)
    arc = [(cx + r * math.cos(a0 + (a1 - a0) * i / n_arc), spring + r * math.sin(a0 + (a1 - a0) * i / n_arc)) for i in range(1, n_arc + 1)]
    pts = left + arc
    return pts + [(-x, z) for x, z in reversed(pts[:-1])]


def elven_arch(coll):
    b = MB(21)
    rng = b.rng
    half, spring, apex = 2.25, 3.0, 5.4   # centre line; the ring is 0.7 thick, so the opening is 3.8 m wide
    pts = arch_path(half, spring, apex)
    # Voussoirs: one stone between each pair of points, slightly proud or shy
    for i in range(len(pts) - 1):
        (x0, z0), (x1, z1) = pts[i], pts[i + 1]
        mid = Vector(((x0 + x1) / 2, 0, (z0 + z1) / 2))
        d = Vector((x1 - x0, 0, z1 - z0))
        ln = d.length
        ang = math.atan2(d.x, d.z)
        rot = Matrix.Rotation(ang, 3, 'Y')
        thick = 0.7 + rng.uniform(-0.04, 0.06)
        depth = 0.95 + rng.uniform(-0.06, 0.08)
        b.box(mid, (thick, depth, ln + 0.06), ELF if i % 3 else ELF_D, rot)
    # Plinths, capitals, the keystone and its crystal
    for sx in (-1, 1):
        b.box((sx * half, 0, 0.25), (1.2, 1.4, 0.5), ELF_D, taper=0.88)
        b.box((sx * half, 0, spring), (1.0, 1.2, 0.22), ELF_D)
        # slender engaged shafts on the front
        b.tube([(sx * (half + 0.18), 0.52, 0.5), (sx * (half + 0.18), 0.52, spring - 0.1)], [0.13, 0.11], ELF, segs=6)
        # sweeping horn finials, like antlers or young leaves
        horn = [(sx * (half + 0.2), 0, spring + 0.9), (sx * (half + 0.95), 0, spring + 1.7), (sx * (half + 1.1), 0, spring + 2.8), (sx * (half + 0.55), 0, spring + 3.7)]
        b.tube(horn, [0.26, 0.2, 0.13, 0.04], ELF, segs=5)
        horn2 = [(sx * (half + 0.3), 0, spring + 0.2), (sx * (half + 1.0), 0, spring + 0.5), (sx * (half + 1.5), 0, spring + 1.2)]
        b.tube(horn2, [0.2, 0.13, 0.04], ELF_D, segs=5)
    b.box((0, 0, apex + 0.25), (0.8, 1.15, 1.2), ELF, taper=0.6)
    b.crystal((0, 0, apex + 0.8), 1.2, 0.26, CRYSTAL_W)
    b.crystal((0.28, 0, apex + 0.7), 0.6, 0.14, CRYSTAL_W, tilt=(0, 0.5))
    b.crystal((-0.28, 0, apex + 0.7), 0.6, 0.14, CRYSTAL_W, tilt=(0, -0.5))
    # Star runes on the front of the keystone and capitals
    b.box((0, 0.6, apex + 0.2), (0.28, 0.06, 0.28), RUNE, Matrix.Rotation(math.pi / 4, 3, 'Y'))
    for sx in (-1, 1):
        b.box((sx * half, 0.62, spring), (0.2, 0.06, 0.2), RUNE, Matrix.Rotation(math.pi / 4, 3, 'Y'))
    # Moss on the shoulders and feet, a vine up the left leg
    for (x, z) in pts[5:9] + pts[-9:-5]:
        if rng.random() < 0.8:
            b.blob((x * 1.08, rng.uniform(-0.2, 0.2), z + 0.3), rng.uniform(0.3, 0.45), MOSS, 1, 0.25, (1.2, 1.5, 0.5))
    for sx in (-1, 1):
        for i in range(3):
            b.blob((sx * (half + rng.uniform(-0.5, 0.6)), rng.uniform(-0.6, 0.7), 0.5), rng.uniform(0.3, 0.5), MOSS, 1, 0.25, (1.3, 1.3, 0.45))
    vine = []
    for i in range(12):
        t = i / 11
        a = t * 7.0
        vine.append((-half + 0.52 * math.cos(a), 0.62 * math.sin(a), 0.4 + t * 4.2))
    b.tube(vine, [0.07] * 12, VINE, segs=4)
    for i in (2, 4, 6, 8, 10):
        p = Vector(vine[i])
        b.blob((p.x * 1.02, p.y * 1.25, p.z), 0.2, MOSS, 1, 0.3, (1, 1, 0.5))
    return b.to_object("Elven_Arch", coll)


def elven_vault_door(coll):
    """The sealed slab behind the arch: a pointed stone door with the star-tree rune."""
    b = MB(22)
    half, spring, apex = 2.0, 3.0, 5.15
    outline = arch_path(half, spring, apex, 1, 6)
    idx = b.mi(ELF_D)
    front = [b.bm.verts.new((x, 0.2, z)) for x, z in outline]
    back = [b.bm.verts.new((x, -0.2, z)) for x, z in outline]
    b.bm.faces.new(front).material_index = idx
    b.bm.faces.new(list(reversed(back))).material_index = idx
    n = len(outline)
    for i in range(n):
        j = (i + 1) % n
        b.bm.faces.new((front[i], back[i], back[j], front[j])).material_index = idx
    # Rune: a seam, a trunk with branches and five stars (one per singing stone)
    b.box((0, 0.21, 2.3), (0.07, 0.05, 4.4), RUNE)
    for sx in (-1, 1):
        b.box((sx * 0.45, 0.21, 3.1), (0.07, 0.05, 1.3), RUNE, Matrix.Rotation(sx * 0.75, 3, 'Y'))
        b.box((sx * 0.6, 0.21, 2.1), (0.07, 0.05, 1.6), RUNE, Matrix.Rotation(sx * 0.9, 3, 'Y'))
    for (x, z) in ((0, 4.6), (-0.95, 3.65), (0.95, 3.65), (-1.3, 2.55), (1.3, 2.55)):
        b.box((x, 0.22, z), (0.24, 0.05, 0.24), RUNE, Matrix.Rotation(math.pi / 4, 3, 'Y'))
    # a worn plinth band
    b.box((0, 0.24, 0.35), (3.7, 0.1, 0.5), ELF)
    return b.to_object("Elven_Vault_Door", coll)


def elven_vault_mound(coll):
    """A horseshoe of mossy rock behind the arch (open to +Y and to the sky), with a flagged floor."""
    b = MB(23)
    rng = b.rng
    # inner clear space: |x| < 2.1, y from -0.5 to -3.3
    ring = []
    for i in range(11):
        t = i / 10
        a = math.pi * (1.0 + t)        # from -X round the back (-Y) to +X
        ring.append((3.9 * math.cos(a), -1.3 + 3.6 * math.sin(a) * 0.95, t))
    for (x, y, t) in ring:
        h = 3.2 + 2.4 * math.sin(t * math.pi) + rng.uniform(-0.4, 0.5)
        r = rng.uniform(1.7, 2.1)
        b.blob((x, y, h * 0.42), r, ROCK if rng.random() < 0.6 else ROCK_D, 1, 0.2, (1.0, 1.0, h / (2 * r) * 1.15), flat_bottom=-0.3)
        b.blob((x * 1.03, y * 1.03, h * 0.92), r * 0.75, MOSS if rng.random() < 0.7 else HILL, 1, 0.22, (1.15, 1.15, 0.4))
    # outer skirt of smaller rocks
    for i in range(12):
        a = math.pi * (0.95 + 1.1 * i / 11)
        d = rng.uniform(5.2, 6.2)
        r = rng.uniform(0.8, 1.4)
        b.blob((d * math.cos(a), -1.3 + d * math.sin(a), r * 0.4), r, ROCK_D if i % 2 else ROCK, 1, 0.22, (1, 1, 0.8), flat_bottom=-0.2)
    # shoulders beside the arch legs
    for sx in (-1, 1):
        b.blob((sx * 4.3, -0.9, 1.5), 1.4, ROCK, 1, 0.2, (0.9, 0.9, 1.5), flat_bottom=-0.3)
        b.blob((sx * 4.3, -0.9, 3.3), 0.9, MOSS, 1, 0.25, (1.2, 1.2, 0.45))
    # flagged floor of the niche
    for ix in range(-2, 3):
        for iy in range(4):
            b.box((ix * 0.86 + rng.uniform(-0.03, 0.03), -0.6 - iy * 0.82, 0.02), (0.8, 0.76, 0.1 + rng.uniform(0, 0.04)), ELF_D if (ix + iy) % 2 else ELF)
    # crystals growing from the back wall
    b.crystal((-1.5, -3.1, 0.2), 1.5, 0.22, CRYSTAL_W, tilt=(0.25, 0.3))
    b.crystal((1.6, -3.0, 0.3), 1.1, 0.18, CRYSTAL_W, tilt=(0.3, -0.35))
    return b.to_object("Elven_Vault_Mound", coll)


# ---------------------------------------------------------------- singing stones

def singing_stone(coll, name, seed, height, lean):
    """A tall elven menhir with a cleft crown (the crystal is its own model) and a rune band."""
    b = MB(seed)
    rng = b.rng
    n = 5
    pts, radii = [], []
    for i in range(n + 1):
        t = i / n
        pts.append((lean[0] * t * t, lean[1] * t * t, -0.3 + (height + 0.3) * t))
        radii.append((0.78 - 0.34 * t) * (1 + rng.uniform(-0.08, 0.08)))
    radii[0] = 0.92
    b.tube(pts, radii, MENHIR, segs=6, jitter=0.07, twist=0.25)
    top = Vector(pts[-1])
    # two prongs of the cleft crown holding the crystal
    for sx in (-1, 1):
        b.tube([top + Vector((sx * 0.22, 0, -0.3)), top + Vector((sx * 0.42, 0, 0.35)), top + Vector((sx * 0.3, 0, 0.8))], [0.24, 0.17, 0.05], MENHIR, segs=5)
    # rune band and three marks on the front (+Y)
    mid = Vector(pts[2])
    b.tube([mid + Vector((0, 0, -0.06)), mid + Vector((0, 0, 0.06))], [radii[2] * 1.06, radii[2] * 1.06], ELF_D, segs=6, twist=0.25)
    for k in range(3):
        p = Vector(pts[1]).lerp(Vector(pts[3]), 0.2 + 0.3 * k)
        b.box((p.x, p.y + radii[2] * 0.93, p.z + 0.28), (0.16, 0.08, 0.16), RUNE, Matrix.Rotation(math.pi / 4, 3, 'Y'))
    # moss skirt and a cap of moss on the lee shoulder
    for i in range(5):
        a = rng.uniform(0, 2 * math.pi)
        b.blob((0.85 * math.cos(a), 0.85 * math.sin(a), 0.12), rng.uniform(0.28, 0.42), MOSS, 1, 0.25, (1.3, 1.3, 0.5))
    p = Vector(pts[4])
    b.blob((p.x - 0.2, p.y - 0.25, p.z + 0.1), 0.34, MOSS, 1, 0.25, (1.1, 1.1, 0.6))
    ob = b.to_object(name, coll)
    ob["top"] = tuple(top)
    return ob


def singing_crystal(coll, name, seed):
    """The crystal cluster in a stone's crown; origin at the cleft. Tinted per note in Unity."""
    b = MB(seed)
    rng = b.rng
    b.crystal((0, 0, -0.25), 1.55, 0.3, CRYSTAL, tilt=(rng.uniform(-0.08, 0.08), rng.uniform(-0.08, 0.08)))
    b.crystal((0.2, 0.12, -0.2), 0.95, 0.17, CRYSTAL, tilt=(-0.35, 0.45))
    b.crystal((-0.2, -0.1, -0.2), 0.8, 0.15, CRYSTAL, tilt=(0.3, -0.5))
    b.crystal((0.02, -0.22, -0.2), 0.6, 0.12, CRYSTAL, tilt=(0.6, 0.1))
    return b.to_object(name, coll)


def echo_stone(coll):
    """A holed stone standing on edge: sing through the ring and the stones answer. Faces +Y."""
    b = MB(31)
    rng = b.rng
    major, minor, segs, rs = 1.05, 0.42, 12, 6
    cz = 1.75
    idx_a, idx_b = b.mi(ELF), b.mi(ELF_D)
    rings = []
    for i in range(segs):
        a = 2 * math.pi * i / segs
        k = 1 + rng.uniform(-0.05, 0.05)
        ring = []
        for j in range(rs):
            c = 2 * math.pi * j / rs
            r = major * k + minor * math.cos(c) * (1.15 if math.sin(a) < -0.5 else 1.0)
            ring.append(b.bm.verts.new((r * math.cos(a), minor * 0.8 * math.sin(c), cz + r * math.sin(a))))
        rings.append(ring)
    for i in range(segs):
        for j in range(rs):
            f = b.bm.faces.new((rings[i][j], rings[i][(j + 1) % rs], rings[(i + 1) % segs][(j + 1) % rs], rings[(i + 1) % segs][j]))
            f.material_index = idx_a if i % 4 else idx_b
    # foot block holding the ring
    b.box((0, 0, 0.3), (1.9, 1.0, 0.6), ELF_D, taper=0.8)
    # runes round the ring's face and a heart crystal floating in the hole
    for i in range(5):
        a = math.pi / 2 + 2 * math.pi * i / 5
        b.box((major * math.cos(a), 0.36, cz + major * math.sin(a)), (0.17, 0.06, 0.17), RUNE, Matrix.Rotation(math.pi / 4, 3, 'Y'))
    b.crystal((0, 0, cz), 0.5, 0.17, CRYSTAL_W, tip=0.75)
    b.crystal((0, 0, cz), 0.5, 0.17, CRYSTAL_W, tilt=(math.pi, 0), tip=0.75)
    # moss on the crown and at the foot
    b.blob((0.25, -0.05, cz + major + 0.36), 0.36, MOSS, 1, 0.25, (1.4, 1.0, 0.45))
    b.blob((-0.9, 0.3, 0.55), 0.34, MOSS, 1, 0.25, (1.2, 1.2, 0.5))
    return b.to_object("Echo_Stone", coll)


def echo_dais(coll):
    """The round stepped dais under the echo stone, with five rays pointing at the singing stones."""
    b = MB(32)
    b.disc((0, 0, -0.1), 2.6, 0.22, ELF_D, segs=14, taper=0.96)
    b.disc((0, 0, 0.12), 2.05, 0.12, ELF, segs=14, taper=0.97)
    for i in range(5):
        yaw = math.radians(252 + 72 * i)          # the stones' bearings in Unity (clockwise from +Z)
        dx, dy = -math.sin(yaw), -math.cos(yaw)   # the same direction in Blender's XY
        b.box((2.3 * dx, 2.3 * dy, 0.125), (0.5, 0.12, 0.02), RUNE, Matrix.Rotation(math.atan2(dy, dx), 3, 'Z'))
    return b.to_object("Echo_Dais", coll)


# ---------------------------------------------------------------- forest set pieces

def hollow_log(coll):
    """A fallen hollow trunk, 7 m along X, mossy, with fungi and a broken root end."""
    b = MB(41)
    rng = b.rng
    n, segs = 7, 9
    idx_o, idx_i, idx_e = b.mi(BARK), b.mi(HOLLOW), b.mi(BARK_D)
    outer, inner = [], []
    for i in range(n + 1):
        x = -3.5 + 7.0 * i / n
        ro = 0.95 - 0.12 * i / n
        ro_k = [ro * (1 + rng.uniform(-0.07, 0.07)) for _ in range(segs)]
        sag = -0.06 * math.sin(math.pi * i / n)
        o_ring, i_ring = [], []
        for s in range(segs):
            a = 2 * math.pi * s / segs
            jag = rng.uniform(-0.35, 0.25) if i in (0, n) else 0
            o_ring.append(b.bm.verts.new((x + jag, ro_k[s] * math.cos(a), ro + sag + ro_k[s] * math.sin(a) * 0.92)))
            i_ring.append(b.bm.verts.new((x + jag, ro_k[s] * 0.74 * math.cos(a), ro + sag + ro_k[s] * 0.74 * math.sin(a) * 0.92)))
        outer.append(o_ring)
        inner.append(i_ring)
    for i in range(n):
        for s in range(segs):
            t = (s + 1) % segs
            b.bm.faces.new((outer[i][s], outer[i][t], outer[i + 1][t], outer[i + 1][s])).material_index = idx_o
            b.bm.faces.new((inner[i][t], inner[i][s], inner[i + 1][s], inner[i + 1][t])).material_index = idx_i
    for i in (0, n):
        for s in range(segs):
            t = (s + 1) % segs
            b.bm.faces.new((outer[i][s], inner[i][s], inner[i][t], outer[i][t])).material_index = idx_e
    # root stubs at the thick end, a branch stub, moss and fungi
    for k in range(4):
        a = 0.6 + k * 1.5
        b.tube([(-3.3, 0.8 * math.cos(a), 0.95 + 0.8 * math.sin(a)), (-4.3, 1.5 * math.cos(a), 0.95 + 1.4 * math.sin(a))], [0.3, 0.1], BARK_D, segs=5)
    b.tube([(1.2, 0.5, 1.5), (1.6, 1.1, 2.3)], [0.22, 0.12], BARK_D, segs=5)
    for i in range(7):
        x = rng.uniform(-3.0, 3.0)
        b.blob((x, rng.uniform(-0.3, 0.3), 1.78 - 0.02 * abs(x)), rng.uniform(0.35, 0.6), MOSS, 1, 0.25, (1.5, 1.0, 0.3))
    for i in range(5):
        x = rng.uniform(-2.5, 2.8)
        b.disc((x, 0.86, rng.uniform(0.7, 1.3)), 0.3, 0.08, FUNGUS, segs=7, taper=0.7)
    return b.to_object("Hollow_Log", coll)


def mossy_rocks(coll, name, seed, count, spread, big):
    b = MB(seed)
    rng = b.rng
    for i in range(count):
        a = rng.uniform(0, 2 * math.pi)
        d = rng.uniform(spread * 0.5, spread) if i else 0
        r = big * (1.0 if i == 0 else rng.uniform(0.35, 0.7))
        x, y = d * math.cos(a), d * math.sin(a)
        b.blob((x, y, r * 0.45), r, ROCK if i % 2 == 0 else ROCK_D, 1, 0.22, (1.0, rng.uniform(0.75, 1.0), rng.uniform(0.7, 0.95)), flat_bottom=-0.2)
        if rng.random() < 0.8:
            b.blob((x + rng.uniform(-0.2, 0.2) * r, y, r * 1.0), r * 0.62, MOSS, 1, 0.25, (1.15, 1.0, 0.35))
    return b.to_object(name, coll)


def cliff_rock(coll):
    """A wall of weathered rock, about 10 m wide, 7 m tall, 5 m deep, for the mountain side and the borders."""
    b = MB(51)
    rng = b.rng
    for i in range(6):
        x = -4.2 + i * 1.7 + rng.uniform(-0.3, 0.3)
        h = rng.uniform(5.0, 7.4)
        r = rng.uniform(1.7, 2.3)
        b.blob((x, rng.uniform(-0.6, 0.6), h * 0.44), r, ROCK if i % 2 else ROCK_D, 1, 0.2, (1.0, 1.15, h / (2 * r) * 1.1), flat_bottom=-0.4)
    for i in range(7):
        x = rng.uniform(-5, 5)
        r = rng.uniform(0.8, 1.5)
        b.blob((x, rng.uniform(1.4, 2.6), r * 0.45), r, ROCK_D if i % 2 else ROCK, 1, 0.22, flat_bottom=-0.3)
    for i in range(5):
        x = rng.uniform(-4, 4)
        b.blob((x, rng.uniform(-0.3, 0.8), rng.uniform(5.2, 6.6)), rng.uniform(0.7, 1.1), MOSS if i % 2 else HILL, 1, 0.25, (1.4, 1.2, 0.35))
    return b.to_object("Cliff_Rock", coll)


def hill_mound(coll):
    """A long hill for the world's edge: 26 x 13 m, 7 m tall."""
    b = MB(61)
    rng = b.rng
    b.blob((0, 0, -1.0), 1.0, HILL, 2, 0.07, (13.0, 6.5, 8.0), flat_bottom=-0.5)
    for i in range(6):
        a = rng.uniform(0, 2 * math.pi)
        d = rng.uniform(0.55, 0.9)
        x, y = 13 * d * math.cos(a), 6.5 * d * math.sin(a)
        b.blob((x, y, (1 - d) * 6 + 0.3), rng.uniform(0.9, 1.6), ROCK if i % 2 else ROCK_D, 1, 0.22, flat_bottom=-0.3)
    return b.to_object("Hill_Mound", coll)


def mountain_peak(coll):
    """A distant crag with a snow cap, seen over the trees toward Ironridge: 34 m wide, 30 m tall."""
    b = MB(71)
    rng = b.rng
    idx_r, idx_d, idx_s = b.mi(ROCK), b.mi(ROCK_D), b.mi(SNOW)
    segs, levels = 9, 5
    rings = []
    for l in range(levels):
        t = l / (levels - 1)
        ring = []
        for s in range(segs):
            a = 2 * math.pi * s / segs + l * 0.25
            r = (17 * (1 - t) ** 1.25 + 1.6) * (1 + rng.uniform(-0.18, 0.18))
            ring.append(b.bm.verts.new((r * math.cos(a) + t * 2.0, r * math.sin(a) * 0.8, 26 * t + rng.uniform(-0.8, 0.8) - 0.5)))
        rings.append(ring)
    top = b.bm.verts.new((2.4, 0.2, 30))
    for l in range(levels - 1):
        for s in range(segs):
            n = (s + 1) % segs
            for tri in ((rings[l][s], rings[l][n], rings[l + 1][n]), (rings[l][s], rings[l + 1][n], rings[l + 1][s])):
                b.bm.faces.new(tri).material_index = idx_s if l >= levels - 2 else (idx_r if (s + l) % 2 else idx_d)
    for s in range(segs):
        b.bm.faces.new((rings[-1][s], rings[-1][(s + 1) % segs], top)).material_index = idx_s
    return b.to_object("Mountain_Peak", coll)


def root_gate(coll):
    """Two old trunks leaning together into a living gateway (opening about 4.6 m wide, 5 m high) with a hanging lantern."""
    b = MB(81)
    rng = b.rng
    for sx in (-1, 1):
        spine = [(sx * 3.3, 0, -0.3), (sx * 3.15, 0, 0.6), (sx * 3.0, 0.1 * sx, 2.4), (sx * 2.7, 0, 4.4), (sx * 1.7, -0.1 * sx, 6.0), (sx * 0.2, 0, 6.8), (-sx * 1.6, 0.25 * sx, 7.3), (-sx * 3.4, 0.5 * sx, 8.6)]
        b.tube(spine, [1.0, 0.8, 0.62, 0.55, 0.48, 0.4, 0.28, 0.1], BARK if sx < 0 else BARK_D, segs=8, jitter=0.07, lobes=(4, 0.18, 0.4))
        for i in range(4):
            a = (0.4 + i * 0.9) * sx + (0 if sx > 0 else math.pi)
            b.tube([(sx * 3.2 + 0.7 * math.cos(a), 0.7 * math.sin(a), 0.5), (sx * 3.2 + 2.0 * math.cos(a), 2.0 * math.sin(a), -0.2)], [0.36, 0.1], BARK_D, segs=5)
        # side limbs with leaf clumps
        for (z, out, up) in ((4.6, 2.6, 2.2), (5.8, 3.4, 1.4)):
            tip = (sx * (2.6 + out), rng.uniform(-1.2, 1.2), z + up)
            b.tube(wiggle(rng, (sx * 2.6, 0, z), tip, 3, 0.2), taper(0.3, 0.08, 3), BARK, segs=5)
            b.blob((tip[0], tip[1], tip[2] + 0.6), rng.uniform(1.8, 2.4), LEAF if z < 5 else LEAF_D, 1, 0.18, (1.15, 1.15, 0.7))
        b.blob((sx * 3.0, 0.4, 0.7), 0.6, MOSS, 1, 0.25, (1.3, 1.2, 0.5))
        b.blob((sx * 2.3, -0.2, 5.3), 0.45, MOSS, 1, 0.25, (1.2, 1.2, 0.5))
    # crown of leaves over the meeting limbs
    for (x, y, z, r) in ((0, 0.3, 8.2, 2.7), (-2.6, -0.6, 8.8, 2.3), (2.7, 0.6, 8.9, 2.4), (0.4, -1.0, 9.6, 2.2)):
        b.blob((x, y, z), r, LEAF_D if x else LEAF, 2, 0.12, (1.2, 1.1, 0.65))
    # smaller tufts break up the outline
    for i in range(16):
        a = rng.uniform(0, 2 * math.pi)
        d = rng.uniform(2.5, 6.5)
        b.blob((d * math.cos(a), 0.45 * d * math.sin(a), rng.uniform(7.2, 10.2)), rng.uniform(1.0, 1.6), (LEAF, LEAF_L, LEAF_D)[i % 3], 1, 0.2, (1.15, 1.1, 0.7))
    # hanging vines and the lantern
    for x in (-1.5, -0.6, 1.1, 1.9):
        ln = rng.uniform(0.8, 1.6)
        b.box((x, rng.uniform(-0.15, 0.15), 6.6 - abs(x) * 0.35 - ln / 2), (0.12, 0.12, ln), VINE)
    b.box((0.25, 0, 6.2), (0.05, 0.05, 1.0), ROPE)
    b.box((0.25, 0, 5.55), (0.34, 0.34, 0.08), WOOD)
    b.box((0.25, 0, 5.3), (0.26, 0.26, 0.42), LANTERN)
    b.box((0.25, 0, 5.05), (0.34, 0.34, 0.08), WOOD)
    return b.to_object("Root_Gate", coll)


def glow_mushrooms(coll):
    """A clump of pale mushrooms with softly glowing caps (path lights of the old forest)."""
    b = MB(91)
    rng = b.rng
    for (x, y, h, r) in ((0, 0, 0.9, 0.42), (0.45, 0.2, 0.55, 0.28), (-0.35, 0.3, 0.42, 0.22), (0.1, -0.45, 0.35, 0.2), (-0.5, -0.25, 0.65, 0.3), (0.6, -0.3, 0.3, 0.16)):
        lean = (rng.uniform(-0.12, 0.12), rng.uniform(-0.12, 0.12))
        b.tube([(x, y, -0.05), (x + lean[0], y + lean[1], h)], [r * 0.3, r * 0.22], STEM, segs=5)
        b.disc((x + lean[0], y + lean[1], h - 0.02), r, r * 0.5, GLOWCAP, segs=7, taper=0.25)
    return b.to_object("Glow_Mushrooms", coll)


# ---------------------------------------------------------------- export and previews

def export(ob):
    os.makedirs(OUT_DIR, exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT_DIR, ob.name + ".fbx"), use_selection=True,
                             apply_scale_options='FBX_SCALE_NONE', axis_forward='-Z', axis_up='Y',
                             object_types={'MESH'}, mesh_smooth_type='FACE', bake_space_transform=True)


def tri_count(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def setup_preview(scene):
    engines = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items]
    scene.render.engine = "BLENDER_EEVEE" if "BLENDER_EEVEE" in engines else ("BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_WORKBENCH")
    scene.render.resolution_x, scene.render.resolution_y = 1100, 900
    world = bpy.data.worlds.new("EW_World")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.10, 0.14, 0.24, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 1.0
    scene.world = world
    sun = bpy.data.objects.new("EW_Sun", bpy.data.lights.new("EW_Sun", 'SUN'))
    sun.data.energy = 3.0
    sun.data.color = (0.8, 0.88, 1.0)
    sun.rotation_euler = (math.radians(50), 0, math.radians(35))
    scene.collection.objects.link(sun)
    cam = bpy.data.objects.new("EW_Cam", bpy.data.cameras.new("EW_Cam"))
    scene.collection.objects.link(cam)
    scene.camera = cam
    return cam


def render_preview(scene, cam, obs, name):
    for o in scene.objects:
        if o.type == 'MESH':
            o.hide_render = o not in obs
    lo = Vector((1e9, 1e9, 1e9))
    hi = Vector((-1e9, -1e9, -1e9))
    for o in obs:
        for v in o.data.vertices:
            w = o.matrix_world @ v.co
            for i in range(3):
                lo[i] = min(lo[i], w[i])
                hi[i] = max(hi[i], w[i])
    centre = (lo + hi) / 2
    size = max((hi - lo).length, 1.0)
    direction = Vector((0.55, 1.0, 0.45)).normalized()   # from the front (+Y), a little to the side and above
    cam.location = centre + direction * size * 1.25
    cam.rotation_euler = (centre - cam.location).to_track_quat('-Z', 'Y').to_euler()
    cam.data.lens = 40
    cam.data.clip_end = 500
    scene.render.filepath = os.path.join(PREVIEW_DIR, name + ".png")
    bpy.ops.render.render(write_still=True)


def build():
    scene = bpy.context.scene
    for o in list(scene.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    coll = scene.collection
    builders = [
        ("Elder_Oak", lambda: elder_oak(coll)),
        ("Elder_Oak_Canopy", lambda: elder_oak_canopy(coll)),
        ("Elven_Arch", lambda: elven_arch(coll)),
        ("Elven_Vault_Door", lambda: elven_vault_door(coll)),
        ("Elven_Vault_Mound", lambda: elven_vault_mound(coll)),
        ("Singing_Stone_A", lambda: singing_stone(coll, "Singing_Stone_A", 101, 3.3, (0.15, -0.1))),
        ("Singing_Stone_B", lambda: singing_stone(coll, "Singing_Stone_B", 102, 2.9, (-0.2, 0.05))),
        ("Singing_Stone_C", lambda: singing_stone(coll, "Singing_Stone_C", 103, 3.6, (0.05, 0.18))),
        ("Singing_Crystal_A", lambda: singing_crystal(coll, "Singing_Crystal_A", 111)),
        ("Singing_Crystal_B", lambda: singing_crystal(coll, "Singing_Crystal_B", 112)),
        ("Echo_Stone", lambda: echo_stone(coll)),
        ("Echo_Dais", lambda: echo_dais(coll)),
        ("Hollow_Log", lambda: hollow_log(coll)),
        ("Mossy_Rocks_A", lambda: mossy_rocks(coll, "Mossy_Rocks_A", 121, 5, 2.2, 1.5)),
        ("Mossy_Rocks_B", lambda: mossy_rocks(coll, "Mossy_Rocks_B", 122, 4, 1.6, 1.0)),
        ("Cliff_Rock", lambda: cliff_rock(coll)),
        ("Hill_Mound", lambda: hill_mound(coll)),
        ("Mountain_Peak", lambda: mountain_peak(coll)),
        ("Root_Gate", lambda: root_gate(coll)),
        ("Glow_Mushrooms", lambda: glow_mushrooms(coll)),
    ]
    report = {}
    made = {}
    for name, fn in builders:
        if ONLY and name not in ONLY:
            continue
        ob = fn()
        made[name] = ob
        info = {"tris": tri_count(ob)}
        if "top" in ob:
            info["top"] = tuple(round(c, 2) for c in ob["top"])
            del ob["top"]
        lo = [min(v.co[i] for v in ob.data.vertices) for i in range(3)]
        hi = [max(v.co[i] for v in ob.data.vertices) for i in range(3)]
        info["min"] = tuple(round(c, 2) for c in lo)
        info["max"] = tuple(round(c, 2) for c in hi)
        report[name] = info
        export(ob)
    if PREVIEW_DIR:
        os.makedirs(PREVIEW_DIR, exist_ok=True)
        cam = setup_preview(scene)
        groups = {"Elder_Oak": ["Elder_Oak", "Elder_Oak_Canopy"], "Elder_Oak_Bare": ["Elder_Oak"], "Elven_Vault": ["Elven_Arch", "Elven_Vault_Door", "Elven_Vault_Mound"],
                  "Elven_Arch": ["Elven_Arch"], "Singing_Stones": ["Singing_Stone_A", "Singing_Crystal_A"], "Echo_Stone": ["Echo_Stone", "Echo_Dais"]}
        for name in ("Hollow_Log", "Mossy_Rocks_A", "Cliff_Rock", "Hill_Mound", "Mountain_Peak", "Root_Gate", "Glow_Mushrooms", "Singing_Stone_C", "Elven_Vault_Door"):
            groups[name] = [name]
        for gname, names in groups.items():
            obs = [made[n] for n in names if n in made]
            if len(obs) != len(names):
                continue
            if gname == "Singing_Stones":
                made["Singing_Crystal_A"].location = report["Singing_Stone_A"]["top"]
            if gname == "Elven_Vault":
                made["Elven_Vault_Door"].location = (0, -0.55, 0)
            bpy.context.view_layer.update()
            render_preview(scene, cam, obs, gname)
            if gname == "Singing_Stones":
                made["Singing_Crystal_A"].location = (0, 0, 0)
            if gname == "Elven_Vault":
                made["Elven_Vault_Door"].location = (0, 0, 0)
    return report


result = build()
for k, v in result.items():
    print("EW_REPORT", k, v)
