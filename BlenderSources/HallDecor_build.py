# Castle Hall (Zone 5) furnishings after Vili's floor sketch (Castle of Dice, 2026-10-11).
# Run: blender -b --factory-startup --python HallDecor_build.py   (HALLDECOR_PREVIEW_DIR=<dir> renders previews)
# Blender X = world X, Blender Y = world Z (north), Z up. Every piece faces south (-Y): Unity's PlaceModel turns it.
# Origins sit on the floor under the piece's centre, or on the wall plane (y = 0, piece in front of it toward -Y)
# for wall pieces. Materials are remapped by name to Unity materials in HallDecorBuild.cs.
#
#   HD_Statue_Knight     stone knight with a greatsword, point down, on a stepped plinth (Throne Room door)
#   HD_Bookshelf_Small   a small open bookshelf full of books (Library door)
#   HD_Frame_Land        gilt frame for a 2.4 x 1.6 m landscape (canvas made in Unity); wall piece
#   HD_Frame_Tall        gilt frame for a 1.3 x 1.7 m portrait; wall piece
#   HD_Armor_Stand       plate armour on a wooden stand (Courtyard door, armoury)
#   HD_Weapon_Rack       wall rack with swords, spears and an axe; back on the wall
#   HD_Shield_Plaque     heater shield with a cross over two crossed swords; wall piece
#   HD_Trophy_Stag       stag head on an oak plaque; wall piece
#   HD_Trophy_Boar       boar head on an oak plaque; wall piece
#   HD_Training_Dummy    straw dummy on a post with a battered wooden shield
#   HD_Barrel_Weapons    barrel of spears and swords
#   HD_Sofa, HD_Armchair, HD_Coffee_Table, HD_Side_Table     living room
#   HD_Dining_Chair, HD_Long_Table, HD_Sideboard, HD_Place_Setting, HD_Feast     dining hall
#   HD_Bust_Pedestal, HD_Gallery_Panel, HD_Stanchion_Post, HD_Stanchion_Rope, HD_Gallery_Bench     art gallery
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from mathutils import Vector
from lowpoly_mesh import MeshBuilder, mat, empty, clear_scene, export_fbx

HERE = os.path.dirname(os.path.abspath(__file__))
OUT_DIR = os.path.join(HERE, "..", "Assets", "Models", "HallDecor")

M_WOOD = mat("HD_Wood", (0.35, 0.22, 0.13), 0.7)
M_WOOD_DARK = mat("HD_WoodDark", (0.16, 0.09, 0.05), 0.6)
M_STONE = mat("HD_Stone", (0.55, 0.54, 0.52), 0.9)
M_MARBLE = mat("HD_Marble", (0.88, 0.86, 0.82), 0.4)
M_STEEL = mat("HD_Steel", (0.62, 0.64, 0.68), 0.3, 1.0)
M_IRON = mat("HD_Iron", (0.10, 0.10, 0.11), 0.5, 0.8)
M_GOLD = mat("HD_Gold", (0.95, 0.70, 0.25), 0.3, 1.0)
M_BRASS = mat("HD_Brass", (0.80, 0.58, 0.22), 0.35, 1.0)
M_RED = mat("HD_VelvetRed", (0.45, 0.04, 0.06), 0.9)
M_GREEN = mat("HD_VelvetGreen", (0.10, 0.25, 0.14), 0.9)
M_LEATHER = mat("HD_Leather", (0.30, 0.16, 0.08), 0.6)
M_LINEN = mat("HD_Linen", (0.90, 0.87, 0.80), 0.9)
M_STRAW = mat("HD_Straw", (0.78, 0.64, 0.30), 0.95)
M_BURLAP = mat("HD_Burlap", (0.55, 0.43, 0.28), 0.95)
M_FUR = mat("HD_Fur", (0.36, 0.24, 0.15), 0.95)
M_FUR_DARK = mat("HD_FurDark", (0.17, 0.12, 0.09), 0.95)
M_BONE = mat("HD_Bone", (0.85, 0.80, 0.68), 0.6)
M_EYE = mat("HD_Eye", (0.02, 0.02, 0.02), 0.2)
M_PEWTER = mat("HD_Pewter", (0.66, 0.66, 0.64), 0.35, 0.9)
M_CANDLE = mat("HD_Candle", (0.93, 0.88, 0.74), 0.7)
M_FLAME = mat("HD_Flame", (1.0, 0.75, 0.35), 0.5, 0.0, 1.0, (1.0, 0.6, 0.2))
M_ROAST = mat("HD_Roast", (0.55, 0.28, 0.10), 0.5)
M_BREAD = mat("HD_Bread", (0.80, 0.55, 0.25), 0.8)
M_APPLE = mat("HD_Apple", (0.70, 0.08, 0.06), 0.4)
M_GRAPE = mat("HD_Grape", (0.30, 0.10, 0.35), 0.3)
M_WINE = mat("HD_Wine", (0.35, 0.02, 0.06), 0.2)
M_ROPE = mat("HD_RopeRed", (0.55, 0.03, 0.05), 0.8)
M_BLUE = mat("HD_ClothBlue", (0.10, 0.18, 0.45), 0.9)
BOOKS = [mat("HD_Book_" + n, c, 0.8) for n, c in (("Red", (0.45, 0.07, 0.06)), ("Blue", (0.10, 0.17, 0.40)),
                                                 ("Green", (0.10, 0.30, 0.15)), ("Brown", (0.38, 0.22, 0.10)),
                                                 ("Purple", (0.28, 0.10, 0.35)), ("Tan", (0.70, 0.58, 0.38)))]


# ---------------------------------------------------------------- shape helpers

def ring(c, r, z, n=10, rot=0.0, sy=1.0):
    return [(c[0] + r * math.cos(rot + 2 * math.pi * i / n), c[1] + sy * r * math.sin(rot + 2 * math.pi * i / n), z) for i in range(n)]


def lathe(mb, c, profile, m, n=10, sy=1.0):
    """Turned solid around a vertical axis through c=(x,y): profile = [(radius, z), ...] bottom to top."""
    mb.loft([ring(c, max(r, 0.0005), z, n, 0.0, sy) for r, z in profile], m)


def lathe_axis(mb, p0, axis, profile, m, n=8):
    """Turned solid along any axis from p0: profile = [(radius, t), ...] with t the distance along the axis."""
    a = Vector(axis).normalized()
    s = a.orthogonal().normalized()
    u = a.cross(s)
    rings = []
    for r, t in profile:
        c = Vector(p0) + a * t
        rr = max(r, 0.0005)
        rings.append([tuple(c + (s * math.cos(2 * math.pi * i / n) + u * math.sin(2 * math.pi * i / n)) * rr) for i in range(n)])
    mb.loft(rings, m)


def ball(mb, center, r, m, n=8, sz=1.0):
    cx, cy, cz = center
    prof = [(r * math.sin(math.pi * i / 6), cz - sz * r * math.cos(math.pi * i / 6)) for i in range(7)]
    lathe(mb, (cx, cy), prof, m, n)


def ellipsoid(mb, center, rx, ry, rz, m, n=10):
    cx, cy, cz = center
    rings = []
    for i in range(7):
        t = math.pi * i / 6
        rings.append(ring((cx, cy), max(rx * math.sin(t), 0.0005), cz - rz * math.cos(t), n, 0.0, ry / rx))
    mb.loft(rings, m)


def octa(mb, center, r, m, tall=1.0):
    c = Vector(center)
    top, bot = c + Vector((0, 0, r * tall)), c - Vector((0, 0, r * tall))
    eq = [c + Vector((r * math.cos(a), r * math.sin(a), 0)) for a in (0, math.pi / 2, math.pi, 1.5 * math.pi)]
    for i in range(4):
        mb.face((tuple(eq[i]), tuple(eq[(i + 1) % 4]), tuple(top)), m, tuple(c))
        mb.face((tuple(eq[(i + 1) % 4]), tuple(eq[i]), tuple(bot)), m, tuple(c))


def flat_xz(mb, pts, y0, y1, m):
    """Prism from an outline in the x-z plane (a wall-facing shape) between depths y0 and y1."""
    mb.solid([(x, y0, z) for x, z in pts], [(x, y1, z) for x, z in pts], m)


def heater(cx, cz, w, h, n=8):
    """Heater shield outline (x, z): flat top, curved sides to a point at the bottom."""
    pts = [(cx - w / 2, cz + h / 2), (cx + w / 2, cz + h / 2)]
    for i in range(1, n + 1):
        t = i / n
        x = w / 2 * math.cos(t * math.pi / 2) ** 0.8
        z = h / 2 - t * h * 0.98
        pts.append((cx + x, cz + z - (0.0 if i < n else 0.0)))
    pts.append((cx, cz - h / 2))
    for i in range(n, 0, -1):
        t = i / n
        x = w / 2 * math.cos(t * math.pi / 2) ** 0.8
        z = h / 2 - t * h * 0.98
        pts.append((cx - x, cz + z))
    # drop the duplicate tip neighbours
    out = []
    for p in pts:
        if not out or (Vector(p) - Vector(out[-1])).length > 1e-4:
            out.append(p)
    return out


def sword(mb, base, up, side, length=1.15, blade_w=0.07, m_blade=M_STEEL):
    """Arming sword from its pommel at `base` along `up`; `side` is the blade's flat width axis."""
    b, u, s = Vector(base), Vector(up).normalized(), Vector(side).normalized()
    t = u.cross(s).normalized()
    ball(mb, tuple(b), 0.045, M_BRASS, 6)
    mb.limb(tuple(b + u * 0.03), tuple(b + u * 0.22), 0.025, 0.025, M_LEATHER, 6)
    g = b + u * 0.24
    mb.limb(tuple(g - s * 0.16), tuple(g + s * 0.16), 0.022, 0.022, M_BRASS, 6)
    p0, p1 = g + u * 0.02, b + u * length
    w, d = blade_w * 0.5, 0.012
    ring0 = [tuple(p0 - s * w), tuple(p0 + t * d), tuple(p0 + s * w), tuple(p0 - t * d)]
    mid = p0 + (p1 - p0) * 0.82
    ring1 = [tuple(mid - s * w * 0.85), tuple(mid + t * d), tuple(mid + s * w * 0.85), tuple(mid - t * d)]
    tip = [tuple(p1)] * 4
    mb.loft([ring0, ring1, tip], m_blade)


def spear(mb, base, top, m_head=M_STEEL):
    b, t = Vector(base), Vector(top)
    u = (t - b).normalized()
    mb.limb(tuple(b), tuple(t - u * 0.35), 0.025, 0.022, M_WOOD, 6)
    s = u.orthogonal().normalized()
    h0 = t - u * 0.38
    mb.limb(tuple(h0 - u * 0.05), tuple(h0 + u * 0.03), 0.035, 0.035, M_IRON, 6)
    mid = t - u * 0.22
    rings = [[tuple(h0 + s * 0.02), tuple(h0 + u.cross(s) * 0.01), tuple(h0 - s * 0.02), tuple(h0 - u.cross(s) * 0.01)],
             [tuple(mid + s * 0.07), tuple(mid + u.cross(s) * 0.012), tuple(mid - s * 0.07), tuple(mid - u.cross(s) * 0.012)],
             [tuple(t)] * 4]
    mb.loft(rings, m_head)


def axe(mb, base, top):
    b, t = Vector(base), Vector(top)
    u = (t - b).normalized()
    mb.limb(tuple(b), tuple(t), 0.028, 0.025, M_WOOD, 6)
    s = Vector((1, 0, 0)) if abs(u.x) < 0.9 else Vector((0, 1, 0))
    s = (s - u * s.dot(u)).normalized()
    n = u.cross(s).normalized()
    h = t - u * 0.15
    blade = [h - u * 0.06, h + u * 0.06, h + u * 0.16 + s * 0.28, h + s * 0.32, h - u * 0.2 + s * 0.28]
    mb.solid([tuple(p - n * 0.012) for p in blade], [tuple(p + n * 0.012) for p in blade], M_STEEL)


def candle(mb, x, y, z, h=0.25, r=0.035):
    lathe(mb, (x, y), [(0.07, z), (0.08, z + 0.03), (0.05, z + 0.05)], M_BRASS, 8)
    lathe(mb, (x, y), [(r, z + 0.04), (r, z + 0.04 + h), (r * 0.7, z + 0.06 + h)], M_CANDLE, 8)
    octa(mb, (x, y, z + 0.13 + h), 0.03, M_FLAME, 2.3)


def new_root(name):
    root = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(root)
    return root


# ---------------------------------------------------------------- knight statue (Throne Room door)

def build_statue():
    root = new_root("HD_Statue_Knight")
    mb = MeshBuilder()
    S = M_STONE
    # stepped plinth with a moulded cap
    mb.box(-0.75, 0.75, -0.75, 0.75, 0.0, 0.22, S)
    mb.box(-0.62, 0.62, -0.62, 0.62, 0.22, 0.95, S)
    mb.box(-0.7, 0.7, -0.7, 0.7, 0.95, 1.07, S)
    mb.box(-0.52, 0.52, -0.66, -0.62, 0.38, 0.8, S)                    # carved front panel
    flat_xz(mb, heater(0, 0.6, 0.3, 0.36), -0.68, -0.66, S)             # shield relief
    B = 1.07
    # feet and greaves (standing feet apart)
    for s in (-1, 1):
        x = s * 0.2
        mb.box(x - 0.1, x + 0.1, -0.24, 0.12, B, B + 0.13, S)           # sabaton
        mb.limb((x, -0.02, B + 0.1), (x * 0.95, 0.0, B + 0.55), 0.1, 0.095, S, 8)
        ball(mb, (x * 0.95, -0.02, B + 0.58), 0.1, S, 8)                 # knee cop
        mb.limb((x * 0.95, 0.0, B + 0.6), (x * 0.8, 0.02, B + 1.05), 0.11, 0.13, S, 8)
    # tassets / skirt and belt
    mb.loft([ring((0, 0.02), 0.3, B + 0.9, 10, 0.0, 0.75), ring((0, 0.02), 0.26, B + 1.15, 10, 0.0, 0.75)], S)
    lathe(mb, (0, 0.02), [(0.26, B + 1.13), (0.27, B + 1.18), (0.26, B + 1.23)], S, 10, 0.75)
    # cuirass: a tapered loft, broad chest
    mb.loft([ring((0, 0.02), 0.25, B + 1.2, 10, 0.0, 0.72), ring((0, 0.0), 0.3, B + 1.5, 10, 0.0, 0.75),
             ring((0, 0.0), 0.34, B + 1.78, 10, 0.0, 0.7), ring((0, 0.02), 0.22, B + 1.92, 10, 0.0, 0.7)], S)
    mb.box(-0.02, 0.02, -0.25, -0.2, B + 1.3, B + 1.85, S)              # ridge down the breastplate
    # pauldrons
    for s in (-1, 1):
        ellipsoid(mb, (s * 0.36, 0.0, B + 1.8), 0.17, 0.16, 0.13, S, 8)
    # arms: down and forward to the pommel in front of the chest, hands together
    hands = Vector((0, -0.42, B + 1.38))
    for s in (-1, 1):
        sh = Vector((s * 0.38, 0.0, B + 1.75))
        el = Vector((s * 0.33, -0.12, B + 1.42))
        mb.limb(tuple(sh), tuple(el), 0.085, 0.075, S, 8)
        ball(mb, tuple(el), 0.08, S, 8)
        mb.limb(tuple(el), tuple(hands + Vector((s * 0.07, 0.0, 0.02))), 0.07, 0.065, S, 8)
        ball(mb, tuple(hands + Vector((s * 0.07, 0.0, 0.02))), 0.08, S, 8)
    # greatsword, point down on the plinth in front of the feet
    sw_top = hands + Vector((0, 0, 0.18))
    ball(mb, tuple(sw_top + Vector((0, 0, 0.06))), 0.06, S, 8)
    mb.limb(tuple(sw_top), tuple(hands - Vector((0, 0, 0.12))), 0.03, 0.03, S, 6)
    g = hands - Vector((0, 0, 0.14))
    mb.limb(tuple(g - Vector((0.24, 0, 0))), tuple(g + Vector((0.24, 0, 0))), 0.035, 0.035, S, 6)
    for s in (-1, 1):
        ball(mb, tuple(g + Vector((s * 0.26, 0, 0))), 0.045, S, 6)
    tip = Vector((0, -0.42, B + 0.02))
    w = 0.07
    mb.loft([[(-w, -0.42 - 0.015, g.z - 0.03), (0, -0.42 + 0.02, g.z - 0.03), (w, -0.42 - 0.015, g.z - 0.03), (0, -0.42 - 0.04, g.z - 0.03)],
             [(-w * 0.8, -0.42 - 0.015, B + 0.25), (0, -0.42 + 0.02, B + 0.25), (w * 0.8, -0.42 - 0.015, B + 0.25), (0, -0.42 - 0.04, B + 0.25)],
             [tuple(tip)] * 4], S)
    # neck, great helm with a crest
    mb.limb((0, 0.0, B + 1.9), (0, 0.0, B + 2.02), 0.1, 0.1, S, 8)
    lathe(mb, (0, 0.0), [(0.0, B + 1.98), (0.17, B + 2.0), (0.18, B + 2.25), (0.16, B + 2.36), (0.1, B + 2.42), (0.0, B + 2.45)], S, 10, 1.08)
    mb.box(-0.13, 0.13, -0.2, -0.17, B + 2.2, B + 2.24, M_STONE)        # visor slit lip
    mb.box(-0.015, 0.015, -0.21, -0.17, B + 2.03, B + 2.32, S)           # nasal ridge
    flat_xz(mb, [(-0.02, B + 2.38), (0.02, B + 2.38), (0.03, B + 2.62), (-0.03, B + 2.62)], -0.12, 0.16, S)  # crest
    # cape hanging behind
    cape_top = [(-0.32, 0.14, B + 1.85), (0.32, 0.14, B + 1.85), (0.3, 0.2, B + 1.85), (-0.3, 0.2, B + 1.85)]
    cape_bot = [(-0.42, 0.22, B + 0.25), (0.42, 0.22, B + 0.25), (0.4, 0.3, B + 0.25), (-0.4, 0.3, B + 0.25)]
    mb.solid(cape_bot, cape_top, S)
    mb.finish("Statue_Mesh", root, uv_scale=1.0)
    return root


# ---------------------------------------------------------------- small bookshelf (Library door)

def build_bookshelf():
    root = new_root("HD_Bookshelf_Small")
    mb = MeshBuilder()
    W, D, H = 1.8, 0.48, 2.15
    hw = W / 2
    mb.box(-hw, -hw + 0.06, -D / 2, D / 2, 0.0, H, M_WOOD)
    mb.box(hw - 0.06, hw, -D / 2, D / 2, 0.0, H, M_WOOD)
    mb.box(-hw, hw, D / 2 - 0.03, D / 2, 0.0, H, M_WOOD_DARK)          # back board
    mb.box(-hw - 0.05, hw + 0.05, -D / 2 - 0.05, D / 2, H, H + 0.07, M_WOOD)   # top cornice
    mb.box(-hw + 0.1, hw - 0.1, -D / 2 - 0.02, D / 2 - 0.05, H + 0.07, H + 0.2, M_WOOD_DARK)  # crest
    mb.box(-hw, hw, -D / 2, D / 2, 0.0, 0.1, M_WOOD_DARK)               # plinth
    shelves = [0.1, 0.6, 1.1, 1.6]
    for z in shelves:
        mb.box(-hw + 0.06, hw - 0.06, -D / 2, D / 2 - 0.03, z, z + 0.04, M_WOOD)
    rnd = random.Random(7)
    for k, z in enumerate(shelves):
        x = -hw + 0.09
        top = (shelves[k + 1] if k + 1 < len(shelves) else H) - 0.04
        while x < hw - 0.12:
            if rnd.random() < 0.07 and x < hw - 0.45:          # a gap with a book lying down
                lay = rnd.choice(BOOKS)
                mb.box(x, x + 0.3, -D / 2 + 0.06, D / 2 - 0.08, z + 0.04, z + 0.1, lay)
                x += 0.34
                continue
            w = rnd.uniform(0.045, 0.085)
            h = min(top - z - 0.06, rnd.uniform(0.3, 0.44))
            d = rnd.uniform(0.26, 0.34)
            book = rnd.choice(BOOKS)
            lean = 0.0
            mb.box(x, x + w, -D / 2 + 0.05, -D / 2 + 0.05 + d, z + 0.04, z + 0.04 + h, book)
            if rnd.random() < 0.35:                              # gilt band on the spine
                mb.box(x - 0.002, x + w + 0.002, -D / 2 + 0.045, -D / 2 + 0.05, z + 0.04 + h * 0.75, z + 0.04 + h * 0.8, M_GOLD)
            x += w + 0.005
    # a candle and a small skull-less ornament on top: a brass globe
    lathe(mb, (0.45, 0.0), [(0.08, H + 0.2), (0.03, H + 0.24), (0.03, H + 0.3)], M_BRASS, 8)
    ball(mb, (0.45, 0.0, H + 0.42), 0.13, M_BLUE, 10)
    candle(mb, -0.45, 0.0, H + 0.2, 0.18)
    mb.finish("Bookshelf_Mesh", root, uv_scale=0.5)
    return root


# ---------------------------------------------------------------- picture frames (canvas built in Unity)

def frame(name, cw, ch):
    root = new_root(name)
    mb = MeshBuilder()
    fw = 0.17          # molding width
    hw, hh = cw / 2, ch / 2
    D0, D1 = 0.0, -0.11
    # four mitred molding pieces, a raised inner lip and a gold bead
    outer = [(-hw - fw, -hh - fw), (hw + fw, -hh - fw), (hw + fw, hh + fw), (-hw - fw, hh + fw)]
    inner = [(-hw, -hh), (hw, -hh), (hw, hh), (-hw, hh)]
    for i in range(4):
        j = (i + 1) % 4
        quad = [outer[i], outer[j], inner[j], inner[i]]
        mb.solid([(x, D0, z) for x, z in quad], [(x, D1, z) for x, z in quad], M_GOLD)
        mid_o = [((outer[i][0] * 3 + inner[i][0]) / 4, (outer[i][1] * 3 + inner[i][1]) / 4), ((outer[j][0] * 3 + inner[j][0]) / 4, (outer[j][1] * 3 + inner[j][1]) / 4)]
        mid_i = [((outer[i][0] + inner[i][0] * 3) / 4, (outer[i][1] + inner[i][1] * 3) / 4), ((outer[j][0] + inner[j][0] * 3) / 4, (outer[j][1] + inner[j][1] * 3) / 4)]
        rq = [mid_o[0], mid_o[1], mid_i[1], mid_i[0]]
        mb.solid([(x, D1, z) for x, z in rq], [(x, D1 - 0.035, z) for x, z in rq], M_BRASS)
    # corner rosettes
    for x, z in ((-hw - fw / 2, -hh - fw / 2), (hw + fw / 2, -hh - fw / 2), (hw + fw / 2, hh + fw / 2), (-hw - fw / 2, hh + fw / 2)):
        lathe_axis(mb, (x, D1, z), (0, -1, 0), [(0.09, 0.0), (0.07, 0.04), (0.0, 0.06)], M_GOLD, 8)
    # crest on the top
    lathe_axis(mb, (0, D1 + 0.02, hh + fw + 0.08), (0, -1, 0), [(0.14, 0.0), (0.1, 0.05), (0.0, 0.07)], M_GOLD, 10)
    mb.box(-0.4, 0.4, D1 + 0.03, D0, hh + fw - 0.02, hh + fw + 0.05, M_GOLD)
    # backing board behind the canvas
    mb.box(-hw, hw, -0.015, 0.0, -hh, hh, M_WOOD_DARK)
    mb.finish(name + "_Mesh", root, uv_scale=1.0)
    empty("Canvas", root, (0, -0.03, 0))
    return root


# ---------------------------------------------------------------- armour stand (Courtyard door, armoury)

def build_armor_stand():
    root = new_root("HD_Armor_Stand")
    mb = MeshBuilder()
    # wooden base and post
    mb.box(-0.5, 0.5, -0.45, 0.45, 0.0, 0.12, M_WOOD_DARK)
    for x, y in ((-0.45, -0.4), (0.45, -0.4), (-0.45, 0.4), (0.45, 0.4)):
        ball(mb, (x, y, 0.05), 0.06, M_WOOD_DARK, 6)
    mb.limb((0, 0.05, 0.12), (0, 0.05, 1.7), 0.05, 0.05, M_WOOD, 8)
    mb.limb((0, 0.05, 1.05), (0, 0.05, 1.2), 0.07, 0.07, M_WOOD, 8)
    mb.limb((-0.55, 0.05, 2.05), (0.55, 0.05, 2.05), 0.04, 0.04, M_WOOD, 6)   # shoulder bar (hidden in the armour)
    # legs: greaves hanging on two pegs
    for s in (-1, 1):
        x = s * 0.17
        mb.limb((x, 0.0, 0.2), (x, 0.0, 0.65), 0.085, 0.1, M_STEEL, 8)
        ball(mb, (x, -0.03, 0.68), 0.09, M_STEEL, 8)
        mb.limb((x, 0.0, 0.7), (x * 0.9, 0.0, 1.05), 0.1, 0.12, M_STEEL, 8)
        mb.box(x - 0.08, x + 0.08, -0.22, 0.08, 0.12, 0.22, M_STEEL)
    # faulds and tassets
    mb.loft([ring((0, 0.02), 0.32, 0.95, 10, 0.0, 0.7), ring((0, 0.02), 0.27, 1.25, 10, 0.0, 0.72)], M_STEEL)
    for z0 in (1.02, 1.12):
        lathe(mb, (0, 0.02), [(0.3 - (z0 - 0.95) * 0.15, z0), (0.31 - (z0 - 0.95) * 0.15, z0 + 0.03)], M_BRASS, 10, 0.72)
    # cuirass
    mb.loft([ring((0, 0.02), 0.26, 1.25, 10, 0.0, 0.72), ring((0, 0.0), 0.31, 1.55, 10, 0.0, 0.75),
             ring((0, 0.0), 0.35, 1.85, 10, 0.0, 0.7), ring((0, 0.02), 0.2, 2.0, 10, 0.0, 0.7)], M_STEEL)
    mb.box(-0.018, 0.018, -0.26, -0.2, 1.32, 1.9, M_BRASS)
    lathe(mb, (0, 0.02), [(0.27, 1.24), (0.28, 1.28), (0.27, 1.32)], M_LEATHER, 10, 0.72)   # belt
    mb.box(-0.06, 0.06, -0.22, -0.18, 1.24, 1.32, M_BRASS)                                     # buckle
    # pauldrons, arms hanging
    for s in (-1, 1):
        ellipsoid(mb, (s * 0.38, 0.0, 1.88), 0.18, 0.17, 0.14, M_STEEL, 8)
        lathe(mb, (s * 0.38, 0.0), [(0.18, 1.79), (0.19, 1.82), (0.0, 1.83)], M_BRASS, 8)
        mb.limb((s * 0.42, 0.0, 1.8), (s * 0.45, 0.02, 1.45), 0.08, 0.075, M_STEEL, 8)
        ball(mb, (s * 0.45, 0.02, 1.43), 0.08, M_STEEL, 8)
        mb.limb((s * 0.45, 0.02, 1.42), (s * 0.43, -0.06, 1.12), 0.07, 0.065, M_STEEL, 8)
        ellipsoid(mb, (s * 0.43, -0.07, 1.06), 0.07, 0.06, 0.09, M_IRON, 8)                  # gauntlet
    # helmet with a visor and a red plume
    mb.limb((0, 0.02, 1.98), (0, 0.02, 2.08), 0.11, 0.11, M_STEEL, 8)
    lathe(mb, (0, 0.0), [(0.0, 2.05), (0.17, 2.07), (0.18, 2.3), (0.15, 2.42), (0.08, 2.48), (0.0, 2.5)], M_STEEL, 10, 1.1)
    mb.box(-0.13, 0.13, -0.2, -0.16, 2.24, 2.27, M_IRON)
    for z in (2.13, 2.17):
        mb.box(-0.1, 0.1, -0.2, -0.17, z, z + 0.015, M_IRON)
    mb.limb((0, 0.0, 2.48), (0, 0.06, 2.62), 0.025, 0.02, M_BRASS, 6)
    for i in range(5):
        a = math.radians(-40 + 20 * i)
        mb.limb((0, 0.06, 2.6), (0, 0.06 + 0.3 * math.sin(a + 0.6), 2.6 + 0.25 * math.cos(a + 0.6)), 0.05, 0.015, M_RED, 6)
    mb.finish("ArmorStand_Mesh", root, uv_scale=1.0)
    return root


# ---------------------------------------------------------------- armoury pieces

def build_weapon_rack():
    root = new_root("HD_Weapon_Rack")
    mb = MeshBuilder()
    W = 2.8
    hw = W / 2
    # frame: two uprights, a top board, a bottom trough
    for s in (-1, 1):
        mb.box(s * hw - 0.07, s * hw + 0.07, -0.08, 0.06, 0.0, 2.3, M_WOOD_DARK)
        mb.box(s * hw - 0.12, s * hw + 0.12, -0.5, 0.06, 0.0, 0.08, M_WOOD_DARK)          # foot
    mb.box(-hw - 0.1, hw + 0.1, -0.12, 0.06, 2.25, 2.4, M_WOOD)
    mb.box(-hw, hw, -0.45, 0.06, 0.08, 0.2, M_WOOD)                                       # trough
    mb.box(-hw, hw, -0.45, -0.4, 0.2, 0.34, M_WOOD)
    mb.box(-hw, hw, -0.18, 0.04, 1.55, 1.63, M_WOOD)                                      # notched upper rail
    # swords leaning in the trough, hilts up at the rail
    for i, x in enumerate((-1.05, -0.75, -0.45)):
        sword(mb, (x, -0.12, 1.75), (0.0, -0.1, -1.0), (1, 0, 0), 1.45)
    # spears
    for x in (-0.05, 0.25, 0.55):
        spear(mb, (x, -0.3, 0.2), (x, -0.08, 3.0))
    # axes on pegs
    for x in (0.95, 1.2):
        axe(mb, (x, -0.3, 0.2), (x, -0.1, 1.95))
    # pegs with a shield hanging at the top
    mb.limb((0, 0.0, 2.05), (0, -0.2, 2.05), 0.025, 0.025, M_WOOD, 6)
    mb.finish("WeaponRack_Mesh", root, uv_scale=0.5)
    return root


def build_shield_plaque():
    root = new_root("HD_Shield_Plaque")
    mb = MeshBuilder()
    # crossed swords behind
    for s in (-1, 1):
        a = math.radians(40 * s)
        up = Vector((math.sin(a), 0, math.cos(a)))
        sword(mb, tuple(Vector((0, -0.06, 0)) - up * 0.55), tuple(up), (math.cos(a), 0, -math.sin(a)), 1.25)
    # heater shield: blue field, gold border, white cross
    sh = heater(0, 0, 0.9, 1.1, 10)
    flat_xz(mb, sh, -0.1, -0.16, M_BLUE)
    inner = heater(0, 0.01, 0.78, 0.98, 10)
    border = heater(0, 0, 0.9, 1.1, 10)
    for i in range(len(border)):
        j = (i + 1) % len(border)
        a, b = Vector((border[i][0], border[i][1])), Vector((border[j][0], border[j][1]))
        d = b - a
        if d.length < 1e-4:
            continue
        n = Vector((-d.y, d.x)).normalized() * 0.03
        q = [a - n, b - n, b + n, a + n]
        flat_xz(mb, [(p.x, p.y) for p in q], -0.16, -0.175, M_GOLD)
    flat_xz(mb, [(-0.06, 0.4), (0.06, 0.4), (0.06, -0.42), (-0.06, -0.42)], -0.16, -0.18, M_LINEN)
    flat_xz(mb, [(-0.32, 0.12), (0.32, 0.12), (0.32, 0.0), (-0.32, 0.0)], -0.16, -0.18, M_LINEN)
    lathe_axis(mb, (0, -0.18, 0.06), (0, -1, 0), [(0.1, 0.0), (0.08, 0.03), (0.0, 0.04)], M_GOLD, 8)
    mb.finish("ShieldPlaque_Mesh", root, uv_scale=1.0)
    return root


def plaque(mb):
    flat_xz(mb, heater(0, 0, 0.75, 0.95, 8), 0.0, -0.06, M_WOOD)
    flat_xz(mb, heater(0, 0.02, 0.62, 0.8, 8), -0.06, -0.08, M_WOOD_DARK)


def build_stag():
    root = new_root("HD_Trophy_Stag")
    mb = MeshBuilder()
    plaque(mb)
    # neck and head pointing out and slightly down
    lathe_axis(mb, (0, -0.06, -0.05), (0, -1, 0.15), [(0.2, 0.0), (0.19, 0.18), (0.15, 0.32)], M_FUR, 10)
    head = Vector((0, -0.42, 0.04))
    ellipsoid(mb, tuple(head), 0.14, 0.18, 0.15, M_FUR, 10)
    lathe_axis(mb, tuple(head + Vector((0, -0.12, -0.04))), (0, -1, -0.35), [(0.1, 0.0), (0.075, 0.18), (0.05, 0.26)], M_FUR, 8)
    ball(mb, tuple(head + Vector((0, -0.4, -0.13))), 0.04, M_EYE, 6)
    for s in (-1, 1):
        ball(mb, tuple(head + Vector((s * 0.11, -0.08, 0.05))), 0.025, M_EYE, 6)
        # ears
        e0 = head + Vector((s * 0.1, 0.05, 0.1))
        lathe_axis(mb, tuple(e0), (s * 0.8, 0.1, 0.4), [(0.05, 0.0), (0.045, 0.1), (0.0, 0.18)], M_FUR, 6)
        # antlers: main beam up and out, three tines
        a0 = head + Vector((s * 0.06, 0.02, 0.14))
        beam = [a0, a0 + Vector((s * 0.18, 0.0, 0.25)), a0 + Vector((s * 0.32, -0.05, 0.5)), a0 + Vector((s * 0.36, -0.02, 0.78)), a0 + Vector((s * 0.3, 0.02, 0.98))]
        for k in range(len(beam) - 1):
            mb.limb(tuple(beam[k]), tuple(beam[k + 1]), 0.035 - k * 0.006, 0.03 - k * 0.006, M_BONE, 6)
        for k, (dx, dy, dz) in ((1, (0.0, -0.18, 0.12)), (2, (-s * 0.08, -0.16, 0.16)), (3, (s * 0.12, -0.05, 0.2))):
            p = beam[k]
            mb.limb(tuple(p), tuple(p + Vector((dx, dy, dz))), 0.022, 0.008, M_BONE, 5)
    mb.finish("Stag_Mesh", root, uv_scale=1.0)
    return root


def build_boar():
    root = new_root("HD_Trophy_Boar")
    mb = MeshBuilder()
    plaque(mb)
    lathe_axis(mb, (0, -0.06, -0.06), (0, -1, 0.05), [(0.24, 0.0), (0.23, 0.15), (0.2, 0.25)], M_FUR_DARK, 10)
    head = Vector((0, -0.38, -0.04))
    ellipsoid(mb, tuple(head), 0.19, 0.2, 0.18, M_FUR_DARK, 10)
    lathe_axis(mb, tuple(head + Vector((0, -0.12, -0.03))), (0, -1, -0.15), [(0.13, 0.0), (0.1, 0.18), (0.08, 0.26), (0.0, 0.27)], M_FUR_DARK, 8)
    lathe_axis(mb, tuple(head + Vector((0, -0.38, -0.07))), (0, -1, 0), [(0.075, 0.0), (0.075, 0.03), (0.0, 0.035)], M_FUR, 8)   # snout disc
    for s in (-1, 1):
        ball(mb, tuple(head + Vector((s * 0.13, -0.1, 0.06))), 0.025, M_EYE, 6)
        lathe_axis(mb, tuple(head + Vector((s * 0.12, 0.02, 0.15))), (s * 0.6, 0.2, 0.7), [(0.07, 0.0), (0.05, 0.1), (0.0, 0.18)], M_FUR_DARK, 6)
        # tusks curving up
        t0 = head + Vector((s * 0.07, -0.33, -0.12))
        mb.limb(tuple(t0), tuple(t0 + Vector((s * 0.06, -0.05, 0.08))), 0.022, 0.016, M_BONE, 5)
        mb.limb(tuple(t0 + Vector((s * 0.06, -0.05, 0.08))), tuple(t0 + Vector((s * 0.05, -0.02, 0.16))), 0.016, 0.004, M_BONE, 5)
    # bristly ridge
    for k in range(5):
        p = head + Vector((0, 0.18 - k * 0.07, 0.17 - k * 0.01))
        octa(mb, tuple(p), 0.04, M_FUR_DARK, 1.6)
    mb.finish("Boar_Mesh", root, uv_scale=1.0)
    return root


def build_dummy():
    root = new_root("HD_Training_Dummy")
    mb = MeshBuilder()
    mb.box(-0.4, 0.4, -0.08, 0.08, 0.0, 0.1, M_WOOD_DARK)
    mb.box(-0.08, 0.08, -0.4, 0.4, 0.0, 0.1, M_WOOD_DARK)
    mb.limb((0, 0, 0.1), (0, 0, 2.05), 0.06, 0.055, M_WOOD, 8)
    mb.limb((-0.6, 0, 1.55), (0.6, 0, 1.55), 0.05, 0.05, M_WOOD, 8)                 # arms
    # straw body bound with rope, burlap head
    mb.loft([ring((0, 0), 0.22, 0.9, 10), ring((0, 0), 0.27, 1.15, 10), ring((0, 0), 0.28, 1.5, 10), ring((0, 0), 0.22, 1.7, 10)], M_STRAW)
    for z in (1.05, 1.35, 1.6):
        lathe(mb, (0, 0), [(0.285, z), (0.29, z + 0.03), (0.285, z + 0.06)], M_BURLAP, 10)
    for s in (-1, 1):
        mb.limb((s * 0.25, 0, 1.55), (s * 0.62, 0, 1.55), 0.09, 0.08, M_STRAW, 8)
        lathe_axis(mb, (s * 0.62, 0, 1.55), (s, 0, 0), [(0.1, 0.0), (0.12, 0.05), (0.0, 0.08)], M_STRAW, 8)
    ellipsoid(mb, (0, 0, 1.92), 0.17, 0.16, 0.2, M_BURLAP, 10)
    mb.box(-0.09, 0.09, -0.17, -0.14, 1.95, 1.98, M_FUR_DARK)                         # painted eyes band
    # battered shield strapped on the left arm, a sword cut across it
    flat_xz(mb, heater(-0.45, 1.35, 0.5, 0.62, 6), -0.12, -0.18, M_WOOD)
    flat_xz(mb, [(-0.66, 1.5), (-0.62, 1.53), (-0.27, 1.2), (-0.3, 1.17)], -0.18, -0.19, M_FUR_DARK)
    mb.finish("Dummy_Mesh", root, uv_scale=0.5)
    return root


def build_barrel_weapons():
    root = new_root("HD_Barrel_Weapons")
    mb = MeshBuilder()
    prof = [(0.36, 0.0), (0.42, 0.25), (0.44, 0.5), (0.42, 0.75), (0.36, 1.0)]
    lathe(mb, (0, 0), prof, M_WOOD, 14)
    for z in (0.12, 0.88):
        lathe(mb, (0, 0), [(0.405, z - 0.04), (0.41, z), (0.405, z + 0.04)], M_IRON, 14)
    lathe(mb, (0, 0), [(0.33, 0.93), (0.33, 0.97)], M_WOOD_DARK, 14)
    spear(mb, (0.1, 0.05, 0.9), (0.18, 0.12, 2.6))
    spear(mb, (-0.12, 0.06, 0.9), (-0.25, 0.1, 2.45))
    sword(mb, (0.05, -0.15, 1.55), (0.05, 0.02, -1.0), (1, 0, 0), 1.3)
    sword(mb, (-0.15, -0.05, 1.5), (0.1, -0.05, -1.0), (0.7, 0.7, 0), 1.3)
    axe(mb, (0.12, -0.08, 0.9), (0.28, -0.18, 1.85))
    mb.finish("BarrelWeapons_Mesh", root, uv_scale=0.5)
    return root


# ---------------------------------------------------------------- living room

def cushion(mb, x0, x1, y0, y1, z0, z1, m, r=0.05):
    mb.box(x0 + r, x1 - r, y0 + r, y1 - r, z0, z1, m)
    mb.box(x0, x1, y0 + r, y1 - r, z0 + r, z1 - r, m)
    mb.box(x0 + r, x1 - r, y0, y1, z0 + r, z1 - r, m)


def build_sofa():
    root = new_root("HD_Sofa")
    mb = MeshBuilder()
    L, D = 3.0, 1.0
    hl = L / 2
    mb.box(-hl, hl, -D / 2, D / 2, 0.12, 0.45, M_WOOD_DARK)            # frame
    for x in (-hl + 0.1, hl - 0.1):
        for y in (-D / 2 + 0.1, D / 2 - 0.1):
            lathe(mb, (x, y), [(0.05, 0.0), (0.06, 0.06), (0.04, 0.13)], M_WOOD_DARK, 6)
    for i in range(3):
        x0 = -hl + 0.22 + i * (L - 0.44) / 3
        cushion(mb, x0 + 0.02, x0 + (L - 0.44) / 3 - 0.02, -D / 2 + 0.02, D / 2 - 0.25, 0.45, 0.66, M_GREEN)
        cushion(mb, x0 + 0.03, x0 + (L - 0.44) / 3 - 0.03, D / 2 - 0.36, D / 2 - 0.12, 0.62, 1.12, M_GREEN)
    mb.box(-hl, hl, D / 2 - 0.16, D / 2, 0.45, 1.3, M_GREEN)            # back
    for x in range(-14, 15, 4):
        ball(mb, (x * 0.1, D / 2 - 0.17, 1.2), 0.02, M_GOLD, 6)
    mb.box(-hl, hl, D / 2 - 0.18, D / 2 + 0.02, 1.25, 1.36, M_WOOD_DARK)
    for s in (-1, 1):
        x0, x1 = (hl - 0.22, hl) if s > 0 else (-hl, -hl + 0.22)
        mb.box(x0, x1, -D / 2, D / 2, 0.45, 0.85, M_GREEN)
        lathe_axis(mb, ((x0 + x1) / 2, -D / 2 - 0.02, 0.85), (0, 1, 0), [(0.13, 0.0), (0.13, D + 0.02)], M_GREEN, 10)
        lathe_axis(mb, ((x0 + x1) / 2, -D / 2 - 0.03, 0.85), (0, 1, 0), [(0.1, 0.0), (0.0, 0.02)], M_GOLD, 10)
    mb.finish("Sofa_Mesh", root, uv_scale=0.5)
    return root


def build_armchair():
    root = new_root("HD_Armchair")
    mb = MeshBuilder()
    W, D = 1.1, 1.0
    hw = W / 2
    mb.box(-hw, hw, -D / 2, D / 2, 0.12, 0.45, M_WOOD_DARK)
    for x in (-hw + 0.08, hw - 0.08):
        for y in (-D / 2 + 0.08, D / 2 - 0.08):
            lathe(mb, (x, y), [(0.05, 0.0), (0.06, 0.06), (0.04, 0.13)], M_WOOD_DARK, 6)
    cushion(mb, -hw + 0.2, hw - 0.2, -D / 2 + 0.02, D / 2 - 0.2, 0.45, 0.66, M_RED)
    # tall wing back
    mb.box(-hw, hw, D / 2 - 0.18, D / 2, 0.45, 1.55, M_RED)
    mb.box(-hw - 0.02, hw + 0.02, D / 2 - 0.2, D / 2 + 0.02, 1.5, 1.6, M_WOOD_DARK)
    for s in (-1, 1):
        x0, x1 = (hw - 0.2, hw) if s > 0 else (-hw, -hw + 0.2)
        mb.box(x0, x1, -D / 2, D / 2, 0.45, 0.82, M_RED)
        mb.box(x0, x1, D / 2 - 0.35, D / 2, 0.82, 1.35, M_RED)     # wing
        lathe_axis(mb, ((x0 + x1) / 2, -D / 2 - 0.02, 0.82), (0, 1, 0), [(0.11, 0.0), (0.11, D - 0.3)], M_RED, 10)
    for x in range(-3, 4):
        ball(mb, (x * 0.12, D / 2 - 0.19, 1.25), 0.02, M_GOLD, 6)
    mb.finish("Armchair_Mesh", root, uv_scale=0.5)
    return root


def build_coffee_table():
    root = new_root("HD_Coffee_Table")
    mb = MeshBuilder()
    L, W, H = 1.7, 0.95, 0.52
    mb.box(-L / 2, L / 2, -W / 2, W / 2, H - 0.07, H, M_WOOD)
    mb.box(-L / 2 + 0.05, L / 2 - 0.05, -W / 2 + 0.05, W / 2 - 0.05, H - 0.15, H - 0.07, M_WOOD_DARK)
    for x in (-L / 2 + 0.12, L / 2 - 0.12):
        for y in (-W / 2 + 0.12, W / 2 - 0.12):
            lathe(mb, (x, y), [(0.05, 0.0), (0.07, 0.05), (0.04, 0.12), (0.06, 0.25), (0.04, 0.38), (0.05, H - 0.15)], M_WOOD_DARK, 8)
    mb.box(-L / 2 + 0.12, L / 2 - 0.12, -0.03, 0.03, 0.12, 0.16, M_WOOD_DARK)
    # tray with a jug, goblets and a chess board
    mb.box(-0.75, -0.05, -0.32, 0.32, H, H + 0.02, M_WOOD_DARK)
    for i in range(8):
        for j in range(8):
            m = M_LINEN if (i + j) % 2 == 0 else M_WOOD_DARK
            mb.box(-0.72 + i * 0.08, -0.72 + (i + 1) * 0.08, -0.32 + j * 0.08 + 0.0, -0.32 + (j + 1) * 0.08, H + 0.02, H + 0.025, m)
    for x, y, m in ((-0.6, -0.2, M_LINEN), (-0.44, 0.12, M_WOOD_DARK), (-0.3, -0.05, M_LINEN), (-0.2, 0.2, M_WOOD_DARK)):
        lathe(mb, (x, y), [(0.025, H + 0.025), (0.018, H + 0.06), (0.012, H + 0.09), (0.018, H + 0.1)], m, 6)
    lathe(mb, (0.35, 0.1), [(0.07, H), (0.1, H + 0.08), (0.08, H + 0.18), (0.05, H + 0.24), (0.07, H + 0.27)], M_PEWTER, 10)
    for x, y in ((0.55, -0.15), (0.2, -0.22)):
        lathe(mb, (x, y), [(0.04, H), (0.02, H + 0.02), (0.012, H + 0.1), (0.045, H + 0.13), (0.05, H + 0.2)], M_PEWTER, 8)
    mb.finish("CoffeeTable_Mesh", root, uv_scale=0.5)
    return root


def build_side_table():
    root = new_root("HD_Side_Table")
    mb = MeshBuilder()
    H = 0.75
    lathe(mb, (0, 0), [(0.28, 0.0), (0.3, 0.04), (0.12, 0.08), (0.06, 0.15), (0.05, 0.5), (0.1, 0.62), (0.06, H - 0.05)], M_WOOD_DARK, 10)
    lathe(mb, (0, 0), [(0.38, H - 0.05), (0.4, H - 0.02), (0.38, H)], M_WOOD, 12)
    candle(mb, -0.12, 0.05, H, 0.25)
    candle(mb, 0.1, -0.08, H, 0.18)
    # a stack of two books
    mb.box(-0.05, 0.25, 0.02, 0.24, H, H + 0.05, BOOKS[0])
    mb.box(-0.02, 0.22, 0.04, 0.22, H + 0.05, H + 0.09, BOOKS[1])
    mb.finish("SideTable_Mesh", root, uv_scale=0.5)
    empty("Light_Spot", root, (0, 0, H + 0.45))
    return root


# ---------------------------------------------------------------- dining hall

def build_chair():
    root = new_root("HD_Dining_Chair")
    mb = MeshBuilder()
    W, D, SEAT = 0.55, 0.52, 0.5
    hw, hd = W / 2, D / 2
    for x in (-hw + 0.04, hw - 0.04):
        mb.box(x - 0.035, x + 0.035, -hd + 0.0, -hd + 0.07, 0.0, SEAT, M_WOOD_DARK)        # front legs
        mb.box(x - 0.035, x + 0.035, hd - 0.07, hd, 0.0, 1.45, M_WOOD_DARK)                  # back posts
        ball(mb, (x, hd - 0.035, 1.5), 0.045, M_WOOD_DARK, 6)
    mb.box(-hw, hw, -hd, hd, SEAT - 0.05, SEAT, M_WOOD)
    cushion(mb, -hw + 0.04, hw - 0.04, -hd + 0.03, hd - 0.08, SEAT, SEAT + 0.07, M_RED, 0.02)
    for z in (0.12, 0.3):
        mb.box(-hw + 0.04, hw - 0.04, -hd + 0.01, -hd + 0.05, z, z + 0.04, M_WOOD_DARK)
    mb.box(-hw + 0.04, hw - 0.04, hd - 0.06, hd - 0.01, 0.95, 1.38, M_RED)                 # padded back
    mb.box(-hw + 0.02, hw - 0.02, hd - 0.07, hd, 1.36, 1.44, M_WOOD_DARK)
    mb.box(-hw + 0.02, hw - 0.02, hd - 0.07, hd, 0.88, 0.95, M_WOOD_DARK)
    mb.finish("Chair_Mesh", root, uv_scale=0.5)
    return root


def build_long_table():
    root = new_root("HD_Long_Table")
    mb = MeshBuilder()
    L, W, H = 8.0, 2.0, 0.95
    hl, hw = L / 2, W / 2
    mb.box(-hl, hl, -hw, hw, H - 0.1, H, M_WOOD)
    mb.box(-hl + 0.1, hl - 0.1, -hw + 0.1, hw - 0.1, H - 0.2, H - 0.1, M_WOOD_DARK)
    # trestle legs
    for x in (-hl + 0.6, 0.0, hl - 0.6):
        mb.box(x - 0.09, x + 0.09, -hw + 0.25, hw - 0.25, 0.08, H - 0.2, M_WOOD_DARK)
        mb.box(x - 0.14, x + 0.14, -hw + 0.12, hw - 0.12, 0.0, 0.1, M_WOOD_DARK)
    mb.box(-hl + 0.6, hl - 0.6, -0.06, 0.06, 0.25, 0.37, M_WOOD_DARK)                         # stretcher
    # linen runner hanging over both ends
    mb.box(-hl - 0.02, hl + 0.02, -0.45, 0.45, H, H + 0.012, M_LINEN)
    for s in (-1, 1):
        mb.box(s * (hl + 0.012) - 0.012, s * (hl + 0.012) + 0.012, -0.45, 0.45, H - 0.45, H + 0.012, M_LINEN)
        mb.box(-hl, hl, s * 0.45 - 0.03, s * 0.45 + 0.03, H + 0.012, H + 0.016, M_RED)
    mb.finish("LongTable_Mesh", root, uv_scale=0.5)
    return root


def build_sideboard():
    root = new_root("HD_Sideboard")
    mb = MeshBuilder()
    L, D, H = 3.0, 0.6, 1.05
    hl, hd = L / 2, D / 2
    mb.box(-hl, hl, -hd, hd, 0.12, H, M_WOOD)
    mb.box(-hl - 0.04, hl + 0.04, -hd - 0.04, hd, H, H + 0.06, M_WOOD_DARK)
    for x in (-hl + 0.1, hl - 0.1):
        for y in (-hd + 0.08, hd - 0.08):
            lathe(mb, (x, y), [(0.05, 0.0), (0.06, 0.06), (0.05, 0.12)], M_WOOD_DARK, 6)
    for i in range(3):
        x0 = -hl + 0.1 + i * (L - 0.2) / 3
        mb.box(x0 + 0.05, x0 + (L - 0.2) / 3 - 0.05, -hd - 0.02, -hd, 0.22, H - 0.1, M_WOOD_DARK)
        ball(mb, (x0 + (L - 0.2) / 6, -hd - 0.04, 0.6), 0.03, M_BRASS, 6)
    # upper shelf with plates on edge
    mb.box(-hl + 0.1, hl - 0.1, hd - 0.1, hd, H + 0.06, H + 1.1, M_WOOD_DARK)
    mb.box(-hl + 0.1, hl - 0.1, hd - 0.28, hd, H + 0.55, H + 0.59, M_WOOD)
    for i in range(6):
        x = -1.25 + i * 0.5
        for z0 in (H + 0.06, H + 0.59):
            lathe_axis(mb, (x, hd - 0.16, z0 + 0.2), (0, -1, 0.15), [(0.19, 0.0), (0.2, 0.015), (0.12, 0.03)], M_PEWTER, 12)
    # jug and a candlestick
    lathe(mb, (-0.9, -0.05), [(0.1, H + 0.06), (0.15, H + 0.18), (0.12, H + 0.32), (0.07, H + 0.42), (0.1, H + 0.46)], M_PEWTER, 10)
    candle(mb, 0.9, -0.05, H + 0.06, 0.3)
    lathe(mb, (0.0, -0.05), [(0.22, H + 0.06), (0.25, H + 0.12), (0.2, H + 0.16)], M_PEWTER, 12)
    for x, y in ((-0.06, -0.08), (0.08, -0.02), (0.0, 0.06)):
        ball(mb, (x, y, H + 0.2), 0.07, M_APPLE, 8)
    mb.finish("Sideboard_Mesh", root, uv_scale=0.5)
    return root


def build_place_setting():
    root = new_root("HD_Place_Setting")
    mb = MeshBuilder()
    lathe(mb, (0, 0), [(0.13, 0.0), (0.17, 0.012), (0.18, 0.025), (0.15, 0.02)], M_PEWTER, 14)
    lathe(mb, (0.26, 0.12), [(0.05, 0.0), (0.02, 0.02), (0.015, 0.1), (0.05, 0.13), (0.055, 0.22)], M_PEWTER, 8)
    lathe(mb, (0.26, 0.12), [(0.045, 0.17), (0.045, 0.19)], M_WINE, 8)
    mb.box(-0.25, -0.22, -0.12, 0.12, 0.0, 0.01, M_PEWTER)       # knife
    mb.box(0.21, 0.24, -0.12, 0.04, 0.0, 0.01, M_PEWTER)          # spoon handle
    ellipsoid(mb, (0.225, 0.08, 0.008), 0.03, 0.045, 0.01, M_PEWTER, 6)
    # a bread roll on the plate
    ellipsoid(mb, (0.0, -0.02, 0.05), 0.06, 0.05, 0.035, M_BREAD, 8)
    mb.finish("PlaceSetting_Mesh", root, uv_scale=1.0)
    return root


def build_feast():
    root = new_root("HD_Feast")
    mb = MeshBuilder()
    # roast on a platter
    lathe(mb, (0, 0), [(0.3, 0.0), (0.38, 0.02), (0.4, 0.04), (0.33, 0.035)], M_PEWTER, 16, 0.7)
    ellipsoid(mb, (0, 0, 0.13), 0.24, 0.16, 0.12, M_ROAST, 10)
    for s in (-1, 1):
        mb.limb((s * 0.12, -0.08, 0.1), (s * 0.28, -0.18, 0.14), 0.06, 0.04, M_ROAST, 6)
        ball(mb, (s * 0.3, -0.19, 0.145), 0.025, M_BONE, 6)
    # bread loaves
    for x, y in ((-0.85, 0.1), (-0.7, -0.15)):
        ellipsoid(mb, (x, y, 0.06), 0.13, 0.08, 0.07, M_BREAD, 8)
    # fruit bowl
    lathe(mb, (0.85, 0.05), [(0.08, 0.0), (0.05, 0.04), (0.22, 0.1), (0.24, 0.13)], M_PEWTER, 12)
    for x, y, m in ((0.8, 0.0, M_APPLE), (0.92, 0.1, M_APPLE), (0.86, 0.12, M_GRAPE), (0.92, -0.04, M_GRAPE), (0.78, 0.12, M_APPLE)):
        ball(mb, (x, y, 0.16), 0.06 if m is M_APPLE else 0.04, m, 8)
    # wine jug and a candelabrum
    lathe(mb, (0.4, 0.3), [(0.09, 0.0), (0.13, 0.1), (0.1, 0.24), (0.05, 0.32), (0.08, 0.36)], M_PEWTER, 10)
    lathe(mb, (-0.4, 0.3), [(0.12, 0.0), (0.1, 0.03), (0.03, 0.06), (0.025, 0.3)], M_BRASS, 8)
    for dx in (-0.12, 0.0, 0.12):
        mb.limb((-0.4, 0.3, 0.3), (-0.4 + dx, 0.3, 0.33), 0.012, 0.012, M_BRASS, 4)
        candle(mb, -0.4 + dx, 0.3, 0.33, 0.2 if dx else 0.26, 0.025)
    mb.finish("Feast_Mesh", root, uv_scale=1.0)
    empty("Light_Spot", root, (-0.4, 0.3, 0.8))
    return root


# ---------------------------------------------------------------- art gallery

def build_bust():
    root = new_root("HD_Bust_Pedestal")
    mb = MeshBuilder()
    M = M_MARBLE
    # fluted column pedestal
    lathe(mb, (0, 0), [(0.32, 0.0), (0.32, 0.08), (0.27, 0.12), (0.22, 0.16), (0.2, 1.0), (0.25, 1.04), (0.3, 1.1), (0.3, 1.16)], M, 16)
    # bust: shoulders, chest, neck, head with laurel
    mb.loft([ring((0, 0), 0.24, 1.16, 12, 0.0, 0.55), ring((0, 0), 0.3, 1.34, 12, 0.0, 0.55), ring((0, 0), 0.28, 1.46, 12, 0.0, 0.58),
             ring((0, 0), 0.14, 1.53, 12, 0.0, 0.8)], M)
    mb.limb((0, 0.0, 1.5), (0, -0.01, 1.62), 0.07, 0.065, M, 8)
    ellipsoid(mb, (0, -0.01, 1.76), 0.12, 0.14, 0.16, M, 12)
    lathe_axis(mb, (0, -0.13, 1.74), (0, -1, -0.4), [(0.025, 0.0), (0.02, 0.05), (0.0, 0.07)], M, 6)   # nose
    for k in range(10):
        a = math.pi * (0.1 + 0.8 * k / 9)
        octa(mb, (0.13 * math.cos(a + math.pi / 2 + math.pi / 2), 0.12 * math.sin(a), 1.84), 0.03, M_GOLD, 1.5)
    mb.finish("Bust_Mesh", root, uv_scale=1.0)
    return root


def build_gallery_panel():
    root = new_root("HD_Gallery_Panel")
    mb = MeshBuilder()
    L, T, H = 4.2, 0.24, 3.2
    hl = L / 2
    mb.box(-hl, hl, -T / 2, T / 2, 0.15, H, M_RED)                               # fabric covered panel
    mb.box(-hl - 0.06, hl + 0.06, -T / 2 - 0.04, T / 2 + 0.04, H, H + 0.12, M_WOOD_DARK)
    mb.box(-hl - 0.04, hl + 0.04, -T / 2 - 0.03, T / 2 + 0.03, 0.0, 0.18, M_WOOD_DARK)
    for s in (-1, 1):
        mb.box(s * hl - 0.06, s * hl + 0.06, -T / 2 - 0.04, T / 2 + 0.04, 0.0, H + 0.12, M_WOOD_DARK)
        mb.box(s * hl - 0.12, s * hl + 0.12, -0.5, 0.5, 0.0, 0.08, M_WOOD_DARK)  # feet
    mb.finish("GalleryPanel_Mesh", root, uv_scale=0.5)
    return root


def build_stanchion_post():
    root = new_root("HD_Stanchion_Post")
    mb = MeshBuilder()
    lathe(mb, (0, 0), [(0.18, 0.0), (0.18, 0.03), (0.06, 0.06), (0.03, 0.1), (0.03, 0.88), (0.05, 0.92), (0.03, 0.96)], M_BRASS, 10)
    ball(mb, (0, 0, 1.0), 0.05, M_BRASS, 8)
    mb.finish("StanchionPost_Mesh", root, uv_scale=1.0)
    return root


def build_stanchion_rope():
    """Velvet rope from x 0 to x 1 (scaled along x in Unity), hooks at both ends at height 0.9."""
    root = new_root("HD_Stanchion_Rope")
    mb = MeshBuilder()
    n = 10
    pts = [Vector((i / n, 0.0, 0.9 - 0.18 * math.sin(math.pi * i / n))) for i in range(n + 1)]
    for i in range(n):
        mb.limb(tuple(pts[i]), tuple(pts[i + 1]), 0.025, 0.025, M_ROPE, 6)
    mb.finish("StanchionRope_Mesh", root, uv_scale=1.0)
    return root


def build_gallery_bench():
    root = new_root("HD_Gallery_Bench")
    mb = MeshBuilder()
    L, W, H = 2.4, 0.6, 0.48
    mb.box(-L / 2, L / 2, -W / 2, W / 2, H - 0.06, H, M_WOOD_DARK)
    cushion(mb, -L / 2 + 0.04, L / 2 - 0.04, -W / 2 + 0.04, W / 2 - 0.04, H, H + 0.1, M_RED, 0.03)
    for x in (-L / 2 + 0.12, L / 2 - 0.12):
        for y in (-W / 2 + 0.1, W / 2 - 0.1):
            lathe(mb, (x, y), [(0.04, 0.0), (0.06, 0.05), (0.035, 0.15), (0.05, 0.3), (0.035, H - 0.06)], M_WOOD_DARK, 8)
    for z in range(-5, 6, 2):
        ball(mb, (z * 0.2, -W / 2 + 0.04, H + 0.06), 0.015, M_GOLD, 6)
    mb.finish("GalleryBench_Mesh", root, uv_scale=0.5)
    return root


# ---------------------------------------------------------------- build, preview renders, export

def preview(roots, path, cam_loc, look, lens=50):
    scn = bpy.context.scene
    keep = set()
    for r in roots:
        keep.add(r)
        keep.update(r.children_recursive)
    for ob in scn.objects:
        ob.hide_render = ob.type == "MESH" and ob not in keep
    cam = bpy.data.objects.get("PreviewCam")
    if cam is None:
        cam = bpy.data.objects.new("PreviewCam", bpy.data.cameras.new("PreviewCam"))
        scn.collection.objects.link(cam)
    cam.data.lens = lens
    cam.location = cam_loc
    d = Vector(look) - Vector(cam_loc)
    cam.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    scn.camera = cam
    if bpy.data.objects.get("PreviewSun") is None:
        sun = bpy.data.objects.new("PreviewSun", bpy.data.lights.new("PreviewSun", "SUN"))
        sun.data.energy = 3.0
        sun.rotation_euler = (math.radians(50), 0, math.radians(-30))
        scn.collection.objects.link(sun)
    engines = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items]
    scn.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else ("BLENDER_EEVEE" if "BLENDER_EEVEE" in engines else "BLENDER_WORKBENCH")
    scn.render.resolution_x, scn.render.resolution_y = 1400, 900
    scn.render.filepath = path
    world = scn.world or bpy.data.worlds.new("World")
    scn.world = world
    world.color = (0.25, 0.25, 0.28)
    bpy.ops.render.render(write_still=True)


clear_scene()
builders = [
    ("HD_Statue_Knight", build_statue), ("HD_Bookshelf_Small", build_bookshelf),
    ("HD_Frame_Land", lambda: frame("HD_Frame_Land", 2.4, 1.6)), ("HD_Frame_Tall", lambda: frame("HD_Frame_Tall", 1.3, 1.7)),
    ("HD_Armor_Stand", build_armor_stand), ("HD_Weapon_Rack", build_weapon_rack), ("HD_Shield_Plaque", build_shield_plaque),
    ("HD_Trophy_Stag", build_stag), ("HD_Trophy_Boar", build_boar), ("HD_Training_Dummy", build_dummy),
    ("HD_Barrel_Weapons", build_barrel_weapons), ("HD_Sofa", build_sofa), ("HD_Armchair", build_armchair),
    ("HD_Coffee_Table", build_coffee_table), ("HD_Side_Table", build_side_table), ("HD_Dining_Chair", build_chair),
    ("HD_Long_Table", build_long_table), ("HD_Sideboard", build_sideboard), ("HD_Place_Setting", build_place_setting),
    ("HD_Feast", build_feast), ("HD_Bust_Pedestal", build_bust), ("HD_Gallery_Panel", build_gallery_panel),
    ("HD_Stanchion_Post", build_stanchion_post), ("HD_Stanchion_Rope", build_stanchion_rope), ("HD_Gallery_Bench", build_gallery_bench),
]
roots = {}
for i, (name, fn) in enumerate(builders):
    r = fn()
    roots[name] = r
    r.location = ((i % 6) * 4.0, (i // 6) * 4.0, 0)

if bpy.app.background:
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "HallDecor.blend"))
    for name, root in roots.items():
        keep = root.location.copy()
        root.location = (0, 0, 0)
        bpy.context.view_layer.update()
        export_fbx(root, os.path.join(OUT_DIR, name + ".fbx"))
        root.location = keep
    bpy.context.view_layer.update()
    shots = os.environ.get("HALLDECOR_PREVIEW_DIR")
    if shots:
        os.makedirs(shots, exist_ok=True)
        groups = [
            ("door_pieces", ["HD_Statue_Knight", "HD_Bookshelf_Small", "HD_Frame_Land", "HD_Armor_Stand"]),
            ("armoury", ["HD_Weapon_Rack", "HD_Shield_Plaque", "HD_Trophy_Stag", "HD_Trophy_Boar", "HD_Training_Dummy", "HD_Barrel_Weapons"]),
            ("living", ["HD_Sofa", "HD_Armchair", "HD_Coffee_Table", "HD_Side_Table"]),
            ("dining", ["HD_Dining_Chair", "HD_Sideboard", "HD_Place_Setting", "HD_Feast", "HD_Frame_Tall"]),
            ("gallery", ["HD_Bust_Pedestal", "HD_Gallery_Panel", "HD_Stanchion_Post", "HD_Stanchion_Rope", "HD_Gallery_Bench"]),
        ]
        for tag, names in groups:
            # line the group up in a row and shoot it from the front-left
            for k, n in enumerate(names):
                roots[n].location = (k * 3.6, 0, 0)
            bpy.context.view_layer.update()
            span = (len(names) - 1) * 3.6
            preview([roots[n] for n in names], os.path.join(shots, tag + ".png"),
                    (span * 0.5 - 2.5, -4.2 - span * 0.75, 2.6 + span * 0.12), (span * 0.5, 0, 1.0), 35)
            for k, n in enumerate(names):
                roots[n].location = (100 + k * 4, 100, 0)
