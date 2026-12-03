# Props of the zone extensions (Castle of Dice, map expansion v2, 2026-12-03):
#   Castle Courtyard chapel yard (Cleric quest), Blackfen Marsh withered grove (Druid quest),
#   Vargrave Manor <-> Undercroft return stair.
# Run headless:
#   blender.exe -b --factory-startup --python BlenderSources/MapExpansion/ZoneExtensions_build.py -- [--no-render]
# Exports one FBX per prop to Assets/Models/MapExpansion/ZoneExtensions and renders previews to
# D:\Unity\_shots\2026-12-03_map-expansion\ZoneExtensions\blender.
# Blender X = world X, Blender Y = world Z (north), Z up. Every piece faces south (-Y); the Unity setup adds 180
# degrees of yaw like the Graveyard kit. Origins sit on the ground.
#
#   ZE_Chapel          low stone chapel with a bell tower (door in the tower, slate roofs, bronze bell, apse).
#   ZE_Crypt           crypt platform with the pit under the slab.   ZE_CryptLid   the carved lid (2.0 x 2.9 m).
#   ZE_SpiritLantern   stone-footed iron post with a hanging blue spirit lantern.
#   ZE_HollowOak       huge dead hollow oak, mouth to the front.      ZE_OakRegrowth  its green crown, moss and ivy.
#   ZE_OakBrambles     thorn tangle over the oak's mouth.
#   ZE_DeadGrove_A/B   clusters of grey dead trees, stumps and logs.  ZE_GreenGrove_A/B  the same clusters alive.
#   ZE_DriedPond       cracked dry pond bed.                          ZE_PondWater    the water, lilies and reeds.
#   ZE_StairDown       manor stair head: stone steps sinking into a dark arch.   ZE_StairUp  undercroft stair foot.
#   ZE_StairRubble     rubble pile for the stair.
import sys, os, math, random
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, ".."))
import bpy
from mathutils import Vector
from lowpoly_mesh import MeshBuilder, mat, empty, clear_scene, export_fbx

OUT_DIR = os.path.join(HERE, "..", "..", "Assets", "Models", "MapExpansion", "ZoneExtensions")
SHOT_DIR = r"D:\Unity\_shots\2026-12-03_map-expansion\ZoneExtensions\blender"
RENDER = "--no-render" not in sys.argv

# Names map to Unity materials in ZoneExtensionsSetup (AddRemap by name)
M_STONE = mat("ZE_Stone", (0.50, 0.50, 0.49))
M_STONE_DARK = mat("ZE_StoneDark", (0.29, 0.29, 0.31))
M_STONE_PALE = mat("ZE_StonePale", (0.72, 0.72, 0.70))
M_ROOF = mat("ZE_Roof", (0.19, 0.22, 0.29), 0.7)
M_WOOD = mat("ZE_Wood", (0.36, 0.25, 0.16))
M_WOOD_DARK = mat("ZE_WoodDark", (0.18, 0.13, 0.09))
M_IRON = mat("ZE_Iron", (0.09, 0.09, 0.10), 0.5, 0.7)
M_BRONZE = mat("ZE_Bronze", (0.62, 0.45, 0.20), 0.4, 0.8)
M_GLOW = mat("ZE_GlowBlue", (0.45, 0.72, 1.0), 0.5, 0.0, 1.0, (0.45, 0.72, 1.0))
M_MOSS = mat("ZE_Moss", (0.27, 0.37, 0.19), 0.95)
M_ENGRAVE = mat("ZE_Engraving", (0.12, 0.12, 0.13), 0.9)
M_PIT = mat("ZE_Pit", (0.03, 0.03, 0.04), 1.0)
M_BARK_GREY = mat("ZE_BarkGrey", (0.43, 0.41, 0.39), 0.95)
M_BARK_GREY_DARK = mat("ZE_BarkGreyDark", (0.27, 0.25, 0.24), 0.95)
M_HOLLOW = mat("ZE_Hollow", (0.06, 0.05, 0.04), 1.0)
M_FUNGUS = mat("ZE_Fungus", (0.78, 0.69, 0.50), 0.9)
M_BARK = mat("ZE_Bark", (0.36, 0.26, 0.17), 0.95)
M_LEAF = mat("ZE_Leaf", (0.30, 0.52, 0.21), 0.9)
M_LEAF_LIGHT = mat("ZE_LeafLight", (0.47, 0.66, 0.27), 0.9)
M_THORN = mat("ZE_Thorn", (0.21, 0.15, 0.12), 0.9)
M_MUD = mat("ZE_Mud", (0.44, 0.37, 0.28), 1.0)
M_MUD_DARK = mat("ZE_MudDark", (0.20, 0.16, 0.13), 1.0)
M_REED_DEAD = mat("ZE_ReedDead", (0.56, 0.49, 0.31), 0.9)
M_REED = mat("ZE_Reed", (0.36, 0.56, 0.24), 0.9)
M_WATER = mat("ZE_Water", (0.20, 0.42, 0.46), 0.3)
M_FLOWER = mat("ZE_Flower", (0.93, 0.62, 0.78), 0.8)


def new_root(name):
    root = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(root)
    return root


def pointed(hw, spring, rise, segs=6):
    """Pointed arch outline from the left springing over the apex to the right springing, as (x, z)."""
    r = (hw * hw + rise * rise) / (2.0 * hw)
    cx = r - hw
    a_end = math.acos(max(-1.0, min(1.0, -cx / r)))
    left = []
    for i in range(segs + 1):
        a = math.pi - (math.pi - a_end) * i / segs
        left.append((cx + r * math.cos(a), spring + r * math.sin(a)))
    left[-1] = (0.0, spring + rise)
    right = [(-x, z) for x, z in reversed(left[:-1])]
    return left + right


def band_xz(mb, outer, inner, y0, y1, m):
    for i in range(len(outer) - 1):
        q = [outer[i], outer[i + 1], inner[i + 1], inner[i]]
        mb.solid([(x, y0, z) for x, z in q], [(x, y1, z) for x, z in q], m)


def fan_xz(mb, outline, y0, y1, m):
    """Fills a pointed-arch outline (plus its sill) with convex slices between y0 and y1."""
    base_z = outline[0][1]
    for i in range(len(outline) - 1):
        (xa, za), (xb, zb) = outline[i], outline[i + 1]
        q = [(xa, base_z), (xb, base_z), (xb, zb), (xa, za)]
        if abs(xa - xb) < 1e-5:
            continue
        mb.solid([(x, y0, z) for x, z in q], [(x, y1, z) for x, z in q], m)


def fan_yz(mb, outline, x0, x1, m):
    base_z = outline[0][1]
    for i in range(len(outline) - 1):
        (ya, za), (yb, zb) = outline[i], outline[i + 1]
        if abs(ya - yb) < 1e-5:
            continue
        q = [(ya, base_z), (yb, base_z), (yb, zb), (ya, za)]
        mb.solid([(x0, y, z) for y, z in q], [(x1, y, z) for y, z in q], m)


def blob(mb, c, rx, ry, rz, m, rng, sides=7, rings=4, jit=0.18):
    """Lumpy low-poly ball (foliage, rocks, moss)."""
    rs = []
    for k in range(rings + 1):
        ang = math.pi * k / rings
        zz, rr = -math.cos(ang), math.sin(ang)
        if k in (0, rings):
            rs.append([(c[0], c[1], c[2] + zz * rz)] * sides)
        else:
            off = rng.random() * 6.283
            rs.append([(c[0] + math.cos(off + 2 * math.pi * i / sides) * rx * rr * (1 + rng.uniform(-jit, jit)),
                        c[1] + math.sin(off + 2 * math.pi * i / sides) * ry * rr * (1 + rng.uniform(-jit, jit)),
                        c[2] + zz * rz + rng.uniform(-jit, jit) * rz * 0.4) for i in range(sides)])
    # rings twist against each other, so stitch with the same offset: rebuild with a shared offset per blob
    off = rng.random() * 6.283
    rs2 = []
    for k in range(rings + 1):
        ang = math.pi * k / rings
        zz, rr = -math.cos(ang), math.sin(ang)
        if k in (0, rings):
            rs2.append([(c[0], c[1], c[2] + zz * rz)] * sides)
        else:
            rs2.append([(c[0] + math.cos(off + 2 * math.pi * i / sides) * rx * rr * (1 + rng.uniform(-jit, jit)),
                         c[1] + math.sin(off + 2 * math.pi * i / sides) * ry * rr * (1 + rng.uniform(-jit, jit)),
                         c[2] + zz * rz + rng.uniform(-jit, jit) * rz * 0.4) for i in range(sides)])
    mb.loft(rs2, m, cap_start=False, cap_end=False)


def grow(mb, p, d, length, rad, m, rng, depth, level=0, tips=None, sides=6, spread=1.0):
    """A bare branching limb; records the twig ends in tips."""
    segs = 3 if level == 0 else 2
    pts = [Vector(p)]
    dirv = Vector(d).normalized()
    for s in range(segs):
        dirv = (dirv + Vector((rng.uniform(-0.28, 0.28), rng.uniform(-0.28, 0.28), rng.uniform(-0.05, 0.18))) * spread).normalized()
        pts.append(pts[-1] + dirv * length / segs)
    last = level == depth - 1
    for s in range(segs):
        r0 = rad * (1 - 0.5 * s / segs)
        r1 = rad * (1 - 0.5 * (s + 1) / segs)
        if last and s == segs - 1:
            r1 = rad * 0.1
        mb.limb(pts[s] - (pts[s + 1] - pts[s]).normalized() * r0 * 0.4, pts[s + 1], r0, r1, m, sides=sides if level == 0 else 5)
    if last:
        if tips is not None:
            tips.append(tuple(pts[-1]))
        return
    n = 3 if level == 0 else 2
    for b in range(n):
        idx = segs if b == 0 else rng.randint(1, segs)
        a = rng.uniform(0, 2 * math.pi)
        out = Vector((math.cos(a), math.sin(a), rng.uniform(0.3, 0.9))).normalized()
        nd = (dirv * 0.5 + out).normalized()
        grow(mb, pts[idx], nd, length * rng.uniform(0.5, 0.72), rad * 0.5, m, rng, depth, level + 1, tips, sides, spread)


# ---------------------------------------------------------------- chapel with bell tower

def build_chapel():
    root = new_root("ZE_Chapel")
    mb = MeshBuilder()
    rng = random.Random(31)
    HX, Y0, Y1, EAVE, RIDGE = 2.6, -3.0, 3.4, 3.1, 5.0
    TX, TY0, TY1, TTOP = 1.6, -5.4, -2.9, 6.4
    # plinths
    mb.box(-HX - 0.22, HX + 0.22, Y0, Y1 + 0.22, 0.0, 0.42, M_STONE_DARK)
    mb.box(-TX - 0.2, TX + 0.2, TY0 - 0.2, TY1, 0.0, 0.42, M_STONE_DARK)
    # nave
    mb.box(-HX, HX, Y0, Y1, 0.42, EAVE, M_STONE)
    mb.solid([(-HX, Y1 - 0.5, EAVE), (HX, Y1 - 0.5, EAVE), (0, Y1 - 0.5, RIDGE)], [(-HX, Y1, EAVE), (HX, Y1, EAVE), (0, Y1, RIDGE)], M_STONE)
    OV, TH = 0.4, 0.2
    slope = (RIDGE - EAVE) / HX
    for s in (-1, 1):
        xe, ze = s * (HX + OV), EAVE - OV * slope
        pts = lambda yy: [(0, yy, RIDGE + 0.04), (xe, yy, ze), (xe, yy, ze + TH), (0, yy, RIDGE + 0.04 + TH)]
        mb.solid(pts(TY1 - 0.02), pts(Y1 + 0.35), M_ROOF)
        # slate courses: thin darker lips down the slope
        for k in range(1, 4):
            t = k / 4.0
            x_a, z_a = xe * t, RIDGE + 0.04 + TH + (ze - RIDGE - 0.04) * t
            lip = lambda yy: [(x_a, yy, z_a), (x_a + s * 0.1, yy, z_a - 0.1 * slope), (x_a + s * 0.1, yy, z_a - 0.1 * slope + 0.06), (x_a, yy, z_a + 0.06)]
            mb.solid(lip(TY1 - 0.02), lip(Y1 + 0.37), M_STONE_DARK)
    mb.box(-0.16, 0.16, TY1, Y1 + 0.4, RIDGE + 0.04, RIDGE + 0.36, M_STONE_DARK)
    # gable cross at the back
    mb.box(-0.07, 0.07, Y1 + 0.1, Y1 + 0.24, RIDGE + 0.36, RIDGE + 1.1, M_STONE_PALE)
    mb.box(-0.3, 0.3, Y1 + 0.1, Y1 + 0.24, RIDGE + 0.72, RIDGE + 0.86, M_STONE_PALE)
    # side windows (glowing panes in dark surrounds) and buttresses
    for sx in (-1, 1):
        for y in (-1.3, 1.5):
            win = [(-0.36, 1.25)] + pointed(0.36, 2.0, 0.6, 4) + [(0.36, 1.25)]
            sur = [(-0.5, 1.12)] + pointed(0.5, 2.0, 0.78, 4) + [(0.5, 1.12)]
            xf = sx * HX
            fan_yz(mb, [(yy + y, z) for yy, z in sur], xf - sx * 0.02, xf + sx * 0.1, M_STONE_DARK)
            fan_yz(mb, [(yy + y, z) for yy, z in win], xf + sx * 0.05, xf + sx * 0.13, M_GLOW)
            mb.box(min(xf + sx * 0.05, xf + sx * 0.16), max(xf + sx * 0.05, xf + sx * 0.16), y - 0.03, y + 0.03, 1.25, 2.55, M_IRON)
        for y in (0.1, Y1 - 0.3):
            mb.solid([(sx * HX, y - 0.3, 0.0), (sx * (HX + 0.7), y - 0.3, 0.0), (sx * (HX + 0.7), y + 0.3, 0.0), (sx * HX, y + 0.3, 0.0)],
                     [(sx * HX, y - 0.25, 2.7), (sx * (HX + 0.22), y - 0.25, 2.7), (sx * (HX + 0.22), y + 0.25, 2.7), (sx * HX, y + 0.25, 2.7)], M_STONE_DARK)
    # apse
    ap = [(-1.5, Y1), (1.5, Y1), (1.5, Y1 + 0.8), (0.75, Y1 + 1.5), (-0.75, Y1 + 1.5), (-1.5, Y1 + 0.8)]
    mb.prism_xy([(x * 1.08, Y1 + (y - Y1) * 1.1) for x, y in ap], 0.0, 0.42, M_STONE_DARK)
    mb.prism_xy(ap, 0.42, 2.5, M_STONE)
    mb.loft([[(x * 1.12, Y1 + (y - Y1) * 1.14, 2.5) for x, y in ap], [(0, Y1 + 0.1, 3.7)] * len(ap)], M_ROOF, cap_start=True, cap_end=False)
    mb.box(-0.22, 0.22, Y1 + 1.5, Y1 + 1.58, 1.1, 1.9, M_GLOW)
    mb.box(-0.3, 0.3, Y1 + 1.49, Y1 + 1.55, 1.0, 2.0, M_STONE_DARK)
    # bell tower
    mb.box(-TX, TX, TY0, TY1, 0.42, TTOP, M_STONE)
    for z in (3.0, TTOP - 0.12):
        mb.box(-TX - 0.1, TX + 0.1, TY0 - 0.1, TY1 + 0.1, z, z + 0.22, M_STONE_DARK)
    # quoins on the front corners
    k = 0
    z = 0.42
    while z < 2.9:
        w = 0.5 if k % 2 == 0 else 0.32
        for sx in (-1, 1):
            x0, x1 = sorted((sx * (TX + 0.05), sx * (TX - w)))
            mb.box(x0, x1, TY0 - 0.05, TY0 + w, z, z + 0.38, M_STONE_PALE)
        z += 0.42
        k += 1
    # the door: pointed arch, planks, iron bands, stone surround
    door = [(-0.72, 0.42)] + pointed(0.72, 1.85, 0.75, 6) + [(0.72, 0.42)]
    outer = pointed(1.0, 1.85, 1.02, 6)
    inner = pointed(0.72, 1.85, 0.75, 6)
    band_xz(mb, outer, inner, TY0 - 0.16, TY0 + 0.02, M_STONE_PALE)
    for sx in (-1, 1):
        x0, x1 = sorted((sx * 0.72, sx * 1.0))
        mb.box(x0, x1, TY0 - 0.16, TY0 + 0.02, 0.42, 1.85, M_STONE_PALE)
    fan_xz(mb, door, TY0 - 0.07, TY0 + 0.02, M_WOOD)
    for x in (-0.36, 0.0, 0.36):
        mb.box(x - 0.012, x + 0.012, TY0 - 0.085, TY0 - 0.06, 0.45, 2.2, M_WOOD_DARK)
    for z in (0.85, 1.7):
        mb.box(-0.68, 0.68, TY0 - 0.1, TY0 - 0.06, z, z + 0.1, M_IRON)
    mb.cyl((0.42, TY0 - 0.1), 0.07, 1.25, 1.33, M_IRON, 6)
    mb.box(-1.5, 1.5, TY0 - 1.0, TY0 - 0.2, 0.0, 0.2, M_STONE_DARK)
    mb.box(-1.15, 1.15, TY0 - 0.62, TY0 - 0.2, 0.2, 0.42, M_STONE)
    # round window over the door
    oct_o = [(0.62 * math.cos(math.pi / 8 + i * math.pi / 4), 4.5 + 0.62 * math.sin(math.pi / 8 + i * math.pi / 4)) for i in range(8)]
    oct_i = [(0.44 * math.cos(math.pi / 8 + i * math.pi / 4), 4.5 + 0.44 * math.sin(math.pi / 8 + i * math.pi / 4)) for i in range(8)]
    mb.prism_xz(oct_o, TY0 - 0.1, TY0 + 0.02, M_STONE_PALE)
    mb.prism_xz(oct_i, TY0 - 0.14, TY0 + 0.02, M_GLOW)
    mb.box(-0.44, 0.44, TY0 - 0.17, TY0 - 0.13, 4.47, 4.53, M_IRON)
    mb.box(-0.03, 0.03, TY0 - 0.17, TY0 - 0.13, 4.06, 4.94, M_IRON)
    # slit windows on the tower sides
    for sx in (-1, 1):
        x0, x1 = sorted((sx * TX, sx * (TX + 0.05)))
        mb.box(x0, x1, (TY0 + TY1) / 2 - 0.12, (TY0 + TY1) / 2 + 0.12, 3.7, 5.0, M_ENGRAVE)
    # belfry: corner piers, lintels, bell
    BZ0, BZ1 = TTOP + 0.1, TTOP + 1.55
    for sx in (-1, 1):
        for y in (TY0, TY1 - 0.46):
            x0, x1 = sorted((sx * TX, sx * (TX - 0.46)))
            mb.box(x0, x1, y, y + 0.46, BZ0, BZ1, M_STONE)
    mb.box(-TX - 0.12, TX + 0.12, TY0 - 0.12, TY1 + 0.12, BZ1, BZ1 + 0.3, M_STONE_DARK)
    mb.box(-TX + 0.1, TX - 0.1, TY0 + 0.1, TY1 - 0.1, BZ0 - 0.02, BZ0 + 0.06, M_WOOD_DARK)   # belfry floor
    cy = (TY0 + TY1) / 2
    mb.box(-TX + 0.2, TX - 0.2, cy - 0.09, cy + 0.09, BZ1 - 0.2, BZ1, M_WOOD_DARK)   # bell beam
    bell = [(0.10, BZ1 - 0.2), (0.16, BZ1 - 0.3), (0.34, BZ1 - 0.5), (0.42, BZ1 - 0.85), (0.56, BZ1 - 1.05)]
    rings = [[(r * math.cos(2 * math.pi * i / 8), cy + r * math.sin(2 * math.pi * i / 8), z) for i in range(8)] for r, z in bell]
    mb.loft(rings, M_BRONZE)
    mb.cyl((0, cy), 0.07, BZ1 - 1.2, BZ1 - 1.0, M_IRON, 6)
    # spire and cross
    RZ = BZ1 + 0.3
    sq = [(-TX - 0.3, TY0 - 0.3, RZ), (TX + 0.3, TY0 - 0.3, RZ), (TX + 0.3, TY1 + 0.3, RZ), (-TX - 0.3, TY1 + 0.3, RZ)]
    mid = [(-TX * 0.5, cy - 0.62, RZ + 1.0), (TX * 0.5, cy - 0.62, RZ + 1.0), (TX * 0.5, cy + 0.62, RZ + 1.0), (-TX * 0.5, cy + 0.62, RZ + 1.0)]
    mb.loft([sq, mid, [(0, cy, RZ + 2.5)] * 4], M_ROOF, cap_start=True, cap_end=False)
    mb.box(-0.05, 0.05, cy - 0.05, cy + 0.05, RZ + 2.4, RZ + 3.3, M_IRON)
    mb.box(-0.3, 0.3, cy - 0.05, cy + 0.05, RZ + 2.9, RZ + 3.0, M_IRON)
    # moss at the foot and on the plinth
    for x, y in ((-HX - 0.3, 1.0), (HX + 0.25, -1.6), (-TX - 0.3, TY0 + 0.4), (1.9, Y1 + 0.9), (TX + 0.25, -4.0), (-2.3, Y1 + 0.4)):
        blob(mb, (x, y, 0.22), 0.5, 0.45, 0.3, M_MOSS, rng, 6, 3)
    mb.finish("Chapel_Mesh", root)
    empty("Door_Point", root, (0, TY0 - 0.3, 0))
    empty("Bell_Point", root, (0, cy, BZ1 - 0.6))
    return root


# ---------------------------------------------------------------- crypt

def build_crypt():
    root = new_root("ZE_Crypt")
    mb = MeshBuilder()
    HXo, HYo, hx, hy = 2.5, 2.1, 0.85, 1.3
    # lower course (dark) and the upper bed (stone), both as a ring round the pit
    for x0, x1, y0, y1 in ((-HXo, -hx, -HYo, HYo), (hx, HXo, -HYo, HYo), (-hx, hx, -HYo, -hy), (-hx, hx, hy, HYo)):
        mb.box(x0, x1, y0, y1, 0.0, 0.16, M_STONE_DARK)
    ins = 0.22
    for x0, x1, y0, y1 in ((-HXo + ins, -hx, -HYo + ins, HYo - ins), (hx, HXo - ins, -HYo + ins, HYo - ins),
                           (-hx, hx, -HYo + ins, -hy), (-hx, hx, hy, HYo - ins)):
        mb.box(x0, x1, y0, y1, 0.16, 0.30, M_STONE)
    # paving joints on the bed
    for x in (-1.75, 1.75):
        mb.box(x - 0.02, x + 0.02, -HYo + ins, HYo - ins, 0.30, 0.305, M_ENGRAVE)
    for y in (-1.6, 1.6):
        mb.box(-HXo + ins, HXo - ins, y - 0.02, y + 0.02, 0.30, 0.305, M_ENGRAVE)
    # the pit: dark floor, two steps going down at the back
    mb.face([(-hx, -hy, 0.02), (hx, -hy, 0.02), (hx, hy, 0.02), (-hx, hy, 0.02)], M_PIT, (0, 0, -1))
    mb.box(-hx, hx, hy - 0.3, hy, 0.02, 0.2, M_STONE_DARK)
    mb.box(-hx, hx, hy - 0.55, hy - 0.3, 0.02, 0.1, M_STONE_DARK)
    # front step
    mb.box(-1.3, 1.3, -HYo - 0.5, -HYo, 0.0, 0.14, M_STONE)
    mb.finish("Crypt_Mesh", root)
    return root


def build_crypt_lid():
    root = new_root("ZE_CryptLid")
    mb = MeshBuilder()
    HX, HY = 1.0, 1.45
    mb.box(-HX, HX, -HY, HY, -0.12, 0.04, M_STONE_PALE)
    mb.box(-HX + 0.07, HX - 0.07, -HY + 0.07, HY - 0.07, 0.04, 0.09, M_STONE_PALE)
    # raised border frame
    f0, f1 = 0.07, 0.2
    for x0, x1, y0, y1 in ((-HX + f0, HX - f0, -HY + f0, -HY + f1), (-HX + f0, HX - f0, HY - f1, HY - f0),
                           (-HX + f0, -HX + f1, -HY + f1, HY - f1), (HX - f1, HX - f0, -HY + f1, HY - f1)):
        mb.box(x0, x1, y0, y1, 0.09, 0.13, M_STONE)
    # the long cross with a stepped foot and a ring at the crossing
    mb.box(-0.08, 0.08, -0.95, 1.05, 0.09, 0.16, M_STONE)
    mb.box(-0.46, 0.46, 0.36, 0.52, 0.09, 0.16, M_STONE)
    mb.box(-0.3, 0.3, -1.08, -0.95, 0.09, 0.14, M_STONE)
    mb.box(-0.2, 0.2, -0.95, -0.85, 0.09, 0.15, M_STONE)
    n = 10
    ro, ri, cyy = 0.34, 0.25, 0.44
    for i in range(n):
        a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        q = [(ro * math.cos(a0), cyy + ro * math.sin(a0)), (ro * math.cos(a1), cyy + ro * math.sin(a1)),
             (ri * math.cos(a1), cyy + ri * math.sin(a1)), (ri * math.cos(a0), cyy + ri * math.sin(a0))]
        mb.solid([(x, y, 0.09) for x, y in q], [(x, y, 0.135) for x, y in q], M_STONE)
    # corner bosses
    for sx in (-1, 1):
        for sy in (-1, 1):
            cx, cy = sx * 0.6, sy * 1.07
            sq = [(cx - 0.1, cy - 0.1, 0.09), (cx + 0.1, cy - 0.1, 0.09), (cx + 0.1, cy + 0.1, 0.09), (cx - 0.1, cy + 0.1, 0.09)]
            mb.loft([sq, [(cx, cy, 0.19)] * 4], M_STONE, cap_start=False, cap_end=False)
    # engraved rune strokes beside the cross
    rng = random.Random(5)
    for sx in (-1, 1):
        for k in range(7):
            y = -0.72 + k * 0.15
            w = rng.choice((0.1, 0.16, 0.22))
            x = sx * 0.42
            mb.box(x - w / 2, x + w / 2, y - 0.02, y + 0.02, 0.09, 0.096, M_ENGRAVE)
            if rng.random() < 0.5:
                mb.box(x - 0.02, x + 0.02, y - 0.02, y + 0.1, 0.09, 0.096, M_ENGRAVE)
    # iron lifting rings on the long sides
    for sx in (-1, 1):
        for y in (-0.8, 0.8):
            x0, x1 = sorted((sx * HX, sx * (HX + 0.06)))
            mb.box(x0, x1, y - 0.1, y + 0.1, -0.08, 0.0, M_IRON)
    mb.finish("CryptLid_Mesh", root)
    return root


def build_lantern():
    root = new_root("ZE_SpiritLantern")
    mb = MeshBuilder()
    mb.box(-0.26, 0.26, -0.26, 0.26, 0.0, 0.3, M_STONE_DARK)
    mb.box(-0.19, 0.19, -0.19, 0.19, 0.3, 0.42, M_STONE)
    mb.limb((0, 0, 0.42), (0.03, 0, 1.6), 0.055, 0.05, M_IRON, 6)
    mb.limb((0.03, 0, 1.6), (0, 0, 2.55), 0.05, 0.045, M_IRON, 6)
    mb.limb((0, 0, 2.5), (0, -0.4, 2.78), 0.04, 0.035, M_IRON, 5)
    mb.limb((0, -0.4, 2.78), (0, -0.72, 2.66), 0.035, 0.03, M_IRON, 5)
    mb.limb((0, 0, 2.1), (0, -0.3, 2.6), 0.025, 0.025, M_IRON, 4)
    LY = -0.72
    mb.box(-0.012, 0.012, LY - 0.012, LY + 0.012, 2.42, 2.66, M_IRON)
    cap = [(-0.17, LY - 0.17, 2.3), (0.17, LY - 0.17, 2.3), (0.17, LY + 0.17, 2.3), (-0.17, LY + 0.17, 2.3)]
    mb.loft([cap, [(0, LY, 2.44)] * 4], M_IRON, cap_start=True, cap_end=False)
    mb.box(-0.105, 0.105, LY - 0.105, LY + 0.105, 1.98, 2.3, M_GLOW)
    for sx in (-1, 1):
        for sy in (-1, 1):
            mb.box(sx * 0.12 - 0.018, sx * 0.12 + 0.018, LY + sy * 0.12 - 0.018, LY + sy * 0.12 + 0.018, 1.96, 2.3, M_IRON)
    mb.box(-0.15, 0.15, LY - 0.15, LY + 0.15, 1.92, 1.98, M_IRON)
    mb.finish("SpiritLantern_Mesh", root)
    empty("Light_Point", root, (0, LY, 2.14))
    return root


# ---------------------------------------------------------------- hollow oak

OAK_N = 12
OAK_LEVELS = [-0.7, 0.7, 1.9, 3.3, 4.6, 5.6]   # the foot goes below ground for sloping sites
OAK_RAD = [3.0, 2.35, 2.05, 2.0, 2.15, 2.3]
OAK_THICK = [0.95, 0.6, 0.45, 0.42, 0.4, 0.36]
OAK_OPEN = (0, 1, 2)   # sectors left open below level 3 (the mouth, centred on -Y)


def oak_points():
    rng = random.Random(77)
    P, Q = {}, {}
    for i in range(OAK_N):
        a = math.radians(-135 + 30 * i)
        for k, z in enumerate(OAK_LEVELS):
            r = OAK_RAD[k] * (1 + rng.uniform(-0.09, 0.09))
            zz = z + (rng.uniform(-0.12, 0.12) if 0 < k < len(OAK_LEVELS) - 1 else 0.0)
            P[(i, k)] = (r * math.cos(a), r * math.sin(a), zz)
            ri = r - OAK_THICK[k]
            Q[(i, k)] = (ri * math.cos(a), ri * math.sin(a), zz)
    return P, Q


def oak_limbs(mb, m, tips):
    rng = random.Random(123)
    for a_deg, lift, length, rad in ((150, 0.75, 5.2, 0.6), (30, 0.6, 5.6, 0.62), (265, 0.95, 4.4, 0.5), (85, 1.5, 3.6, 0.42)):
        a = math.radians(a_deg)
        start = (1.75 * math.cos(a), 1.75 * math.sin(a), 5.0)
        grow(mb, start, (math.cos(a), math.sin(a), lift), length, rad, m, rng, 3, 0, tips, 6, 0.8)


def build_oak():
    root = new_root("ZE_HollowOak")
    mb = MeshBuilder()
    rng = random.Random(78)
    P, Q = oak_points()
    top = len(OAK_LEVELS) - 1
    for i in range(OAK_N):
        j = (i + 1) % OAK_N
        for k in range(top):
            if i in OAK_OPEN and k < 3:
                continue
            ref = tuple((Vector(P[(i, k)]) + Vector(Q[(j, k + 1)])) * 0.5)
            mb.face([P[(i, k)], P[(j, k)], P[(j, k + 1)], P[(i, k + 1)]], M_BARK_GREY, ref)
            mb.face([Q[(i, k)], Q[(j, k)], Q[(j, k + 1)], Q[(i, k + 1)]], M_HOLLOW, ref)
            mb.face([P[(i, k)], Q[(i, k)], Q[(i, k + 1)], P[(i, k + 1)]], M_BARK_GREY_DARK, ref)
            mb.face([P[(j, k)], Q[(j, k)], Q[(j, k + 1)], P[(j, k + 1)]], M_BARK_GREY_DARK, ref)
            mb.face([P[(i, k)], P[(j, k)], Q[(j, k)], Q[(i, k)]], M_BARK_GREY_DARK, ref)
            mb.face([P[(i, k + 1)], P[(j, k + 1)], Q[(j, k + 1)], Q[(i, k + 1)]], M_BARK_GREY_DARK, ref)
        # jagged broken rim
        ring = [P[(i, top)], P[(j, top)], Q[(j, top)], Q[(i, top)]]
        c = Vector(P[(i, top)]) * 0.3 + Vector(P[(j, top)]) * 0.3 + Vector(Q[(i, top)]) * 0.2 + Vector(Q[(j, top)]) * 0.2
        peak = (c.x, c.y, OAK_LEVELS[top] + rng.uniform(0.35, 1.7))
        mb.loft([ring, [peak] * 4], M_BARK_GREY, cap_start=False, cap_end=False)
    # roots
    for a_deg in (-170, -140, 150, 115, 80, 45, 10, -25, -42, 180):
        a = math.radians(a_deg + rng.uniform(-6, 6))
        r1 = rng.uniform(3.9, 4.9)
        p0 = (2.0 * math.cos(a), 2.0 * math.sin(a), 1.25)
        p1 = (3.0 * math.cos(a + 0.08), 3.0 * math.sin(a + 0.08), 0.42)
        p2 = (r1 * math.cos(a + 0.2), r1 * math.sin(a + 0.2), -0.7)
        mb.limb(p0, p1, 0.6, 0.4, M_BARK_GREY, 5)
        mb.limb(p1, p2, 0.4, 0.13, M_BARK_GREY, 5)
    # hollow floor
    floor = [(1.75 * math.cos(2 * math.pi * i / 12), 1.75 * math.sin(2 * math.pi * i / 12), 0.03) for i in range(12)]
    mb.face(floor, M_HOLLOW, (0, 0, -1))
    # limbs
    oak_limbs(mb, M_BARK_GREY, [])
    # bracket fungi and burls
    for a_deg, z in ((200, 1.5), (205, 2.0), (212, 1.75), (-20, 2.6), (-14, 3.0), (95, 1.2)):
        a = math.radians(a_deg)
        r = 2.12
        mb.cyl((r * math.cos(a), r * math.sin(a)), 0.36, z, z + 0.09, M_FUNGUS, 6, a)
    for a_deg, z, s in ((170, 3.4, 0.42), (60, 2.3, 0.4)):
        a = math.radians(a_deg)
        blob(mb, (2.1 * math.cos(a), 2.1 * math.sin(a), z), s, s, s * 0.9, M_BARK_GREY_DARK, rng, 6, 3, 0.12)
    mb.finish("HollowOak_Mesh", root)
    return root


def build_oak_regrowth():
    root = new_root("ZE_OakRegrowth")
    mb = MeshBuilder()
    rng = random.Random(79)
    tips = []
    dummy = MeshBuilder()
    oak_limbs(dummy, M_BARK_GREY, tips)
    dummy.bm.free()
    for t in tips:
        s = rng.uniform(1.0, 1.6)
        blob(mb, (t[0], t[1], t[2] + 0.2), s, s, s * 0.72, rng.choice((M_LEAF, M_LEAF, M_LEAF_LIGHT)), rng, 7, 4)
    # a soft crown over the broken top
    for x, y, z, s in ((0.3, 0.2, 7.6, 2.3), (-1.6, 1.0, 7.0, 1.8), (1.7, -0.6, 6.9, 1.7), (0.0, -1.7, 6.6, 1.5)):
        blob(mb, (x, y, z), s, s, s * 0.6, M_LEAF if s > 1.7 else M_LEAF_LIGHT, rng, 8, 4)
    # moss and ivy on the bark, grass at the roots
    P, Q = oak_points()
    for i, k in ((4, 1), (5, 2), (7, 1), (8, 3), (10, 2), (11, 1), (3, 3), (6, 4), (9, 1), (4, 4)):
        p = Vector(P[(i, k)]) * 0.55 + Vector(P[((i + 1) % OAK_N, k)]) * 0.45
        out = Vector((p.x, p.y, 0)).normalized()
        c = p + out * 0.02 + Vector((0, 0, 0.4))
        tang = Vector((-out.y, out.x, 0))
        w, h = rng.uniform(0.5, 0.8), rng.uniform(0.6, 1.1)
        q = [c - tang * w - Vector((0, 0, h)), c + tang * w - Vector((0, 0, h * 0.8)), c + tang * w * 0.7 + Vector((0, 0, h)), c - tang * w * 0.8 + Vector((0, 0, h * 0.9))]
        mb.solid([tuple(v) for v in q], [tuple(v + out * 0.12) for v in q], M_MOSS)
    for a_deg in range(-30, 250, 35):
        a = math.radians(a_deg + rng.uniform(-10, 10))
        r = rng.uniform(3.2, 4.4)
        for b in range(4):
            bx, by = r * math.cos(a) + rng.uniform(-0.25, 0.25), r * math.sin(a) + rng.uniform(-0.25, 0.25)
            mb.limb((bx, by, 0.0), (bx + rng.uniform(-0.15, 0.15), by + rng.uniform(-0.15, 0.15), rng.uniform(0.35, 0.65)), 0.07, 0.0, M_LEAF_LIGHT, 4)
    mb.finish("OakRegrowth_Mesh", root)
    return root


def build_brambles():
    root = new_root("ZE_OakBrambles")
    mb = MeshBuilder()
    rng = random.Random(41)
    for v in range(9):
        x0 = -1.7 + v * 0.42 + rng.uniform(-0.1, 0.1)
        x1 = rng.uniform(-1.6, 1.6)
        top = rng.uniform(2.2, 3.5)
        y0 = rng.uniform(-0.25, 0.25)
        pts = []
        n = 7
        for s in range(n + 1):
            t = s / n
            x = x0 + (x1 - x0) * t + math.sin(t * math.pi * 2 + v) * 0.25
            z = top * math.sin(t * math.pi * 0.5) ** 0.8
            y = y0 + math.sin(t * 5 + v * 1.7) * 0.22
            pts.append(Vector((x, y, z)))
        for s in range(n):
            r0 = 0.085 * (1 - 0.55 * s / n)
            r1 = 0.085 * (1 - 0.55 * (s + 1) / n)
            mb.limb(pts[s], pts[s + 1], r0, r1, M_THORN, 5)
            for _ in range(2):
                d = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-0.3, 1))).normalized()
                base = pts[s].lerp(pts[s + 1], rng.random())
                mb.limb(base, base + d * rng.uniform(0.16, 0.3), 0.035, 0.0, M_THORN, 4)
    # two cross vines tying it together
    for z, sgn in ((1.1, 1), (2.1, -1)):
        pts = [Vector((-1.75 + i * 0.5, math.sin(i * 1.3) * 0.2, z + sgn * (i - 3.5) * 0.12 + math.sin(i * 2.1) * 0.12)) for i in range(8)]
        for s in range(7):
            mb.limb(pts[s], pts[s + 1], 0.06, 0.055, M_THORN, 5)
            d = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(0, 1))).normalized()
            mb.limb(pts[s], pts[s] + d * 0.25, 0.035, 0.0, M_THORN, 4)
    mb.finish("OakBrambles_Mesh", root)
    return root


# ---------------------------------------------------------------- dead / green tree clusters

GROVES = {
    "A": dict(seed=11, trees=[(-1.8, 0.7, 7.6, 0.40), (1.7, 1.5, 6.0, 0.32), (0.4, -1.7, 4.6, 0.25)], stump=(2.5, -1.3), log=((-3.0, -1.5), (-0.9, -2.7)), bush=(-2.7, 2.1)),
    "B": dict(seed=23, trees=[(1.5, -0.4, 8.4, 0.44), (-1.6, 1.2, 5.4, 0.30)], stump=(-2.2, -1.6), log=((0.6, 2.4), (3.0, 1.6)), bush=(2.6, -2.2)),
}


def build_grove(key, green):
    g = GROVES[key]
    root = new_root(("ZE_GreenGrove_" if green else "ZE_DeadGrove_") + key)
    mb = MeshBuilder()
    bark = M_BARK if green else M_BARK_GREY
    bark2 = M_WOOD_DARK if green else M_BARK_GREY_DARK
    for n, (x, y, h, r) in enumerate(g["trees"]):
        rng = random.Random(g["seed"] * 100 + n)
        tips = []
        mb.limb((x, y, -0.8), (x, y, 0.55), r * 1.9, r * 1.05, bark, 6)
        grow(mb, (x, y, 0.4), (rng.uniform(-0.2, 0.2), rng.uniform(-0.2, 0.2), 1), h, r, bark, rng, 3, 0, tips, 6)
        for a_deg in (20, 140, 260):
            a = math.radians(a_deg + rng.uniform(-25, 25))
            mb.limb((x + math.cos(a) * r * 0.6, y + math.sin(a) * r * 0.6, 0.45), (x + math.cos(a) * r * 3.6, y + math.sin(a) * r * 3.6, -0.4), r * 0.55, r * 0.15, bark, 5)
        if green:
            lr = random.Random(g["seed"] * 7 + n)
            for t in tips:
                s = lr.uniform(0.75, 1.2) * (0.8 + h / 14.0)
                blob(mb, (t[0], t[1], t[2] + 0.1), s, s, s * 0.75, lr.choice((M_LEAF, M_LEAF, M_LEAF_LIGHT)), lr, 7, 4)
            blob(mb, (x, y, 0.4 + h * 0.86), h * 0.2, h * 0.2, h * 0.15, M_LEAF, lr, 8, 4)
        empty("Trunk_%d" % n, root, (x, y, 0))
    rng = random.Random(g["seed"])
    # stump with a jagged break
    sx, sy = g["stump"]
    ring0 = [(sx + 0.5 * math.cos(2 * math.pi * i / 7), sy + 0.5 * math.sin(2 * math.pi * i / 7), -0.6) for i in range(7)]
    ring1 = [(sx + 0.4 * math.cos(2 * math.pi * i / 7), sy + 0.4 * math.sin(2 * math.pi * i / 7), 0.45 + rng.uniform(0, 0.45)) for i in range(7)]
    mb.loft([ring0, ring1], bark)
    mb.face([(p[0] * 0.999 + sx * 0.001, p[1] * 0.999 + sy * 0.001, p[2] - 0.01) for p in ring1], M_FUNGUS if not green else M_WOOD, (sx, sy, -1))
    # fallen log
    (ax, ay), (bx, by) = g["log"]
    mb.limb((ax, ay, 0.24), (bx, by, 0.28), 0.3, 0.24, bark2, 6)
    mb.limb(((ax + bx) / 2, (ay + by) / 2, 0.3), ((ax + bx) / 2 + 0.3, (ay + by) / 2 + 0.5, 0.95), 0.09, 0.03, bark2, 4)
    # a twiggy bush
    bx0, by0 = g["bush"]
    tips = []
    for b in range(5):
        a = 2 * math.pi * b / 5 + rng.uniform(-0.3, 0.3)
        grow(mb, (bx0, by0, 0.0), (math.cos(a) * 0.7, math.sin(a) * 0.7, 1), rng.uniform(1.0, 1.6), 0.06, bark, rng, 2, 0, tips, 4)
    if green:
        for t in tips:
            blob(mb, t, 0.42, 0.42, 0.34, rng.choice((M_LEAF, M_LEAF_LIGHT)), rng, 6, 3)
        blob(mb, (sx + 0.2, sy - 0.1, 0.55), 0.45, 0.4, 0.2, M_MOSS, rng, 6, 3)
        blob(mb, ((ax + bx) / 2, (ay + by) / 2, 0.5), 0.7, 0.4, 0.14, M_MOSS, rng, 6, 3)
        for _ in range(26):   # grass tufts and a few flowers
            gx, gy = rng.uniform(-3.4, 3.4), rng.uniform(-3.2, 3.2)
            for b in range(3):
                mb.limb((gx + b * 0.08, gy, 0.0), (gx + b * 0.08 + rng.uniform(-0.12, 0.12), gy + rng.uniform(-0.12, 0.12), rng.uniform(0.3, 0.55)), 0.06, 0.0, M_LEAF_LIGHT, 4)
        for _ in range(7):
            gx, gy = rng.uniform(-3.2, 3.2), rng.uniform(-3.0, 3.0)
            mb.limb((gx, gy, 0.0), (gx, gy, 0.4), 0.02, 0.02, M_REED, 4)
            blob(mb, (gx, gy, 0.45), 0.11, 0.11, 0.08, M_FLOWER, rng, 5, 2)
    else:
        for _ in range(8):    # dry twigs on the ground
            gx, gy, a = rng.uniform(-3.2, 3.2), rng.uniform(-3.0, 3.0), rng.uniform(0, 6.28)
            mb.limb((gx, gy, 0.05), (gx + math.cos(a) * 0.8, gy + math.sin(a) * 0.8, 0.09), 0.045, 0.02, bark2, 4)
    mb.finish(root.name[3:] + "_Mesh", root)
    return root


# ---------------------------------------------------------------- dried pond

def pond_outline(scale, rng_seed=9, n=14):
    rng = random.Random(rng_seed)
    return [(3.1 * scale * (1 + rng.uniform(-0.14, 0.14)) * math.cos(2 * math.pi * i / n),
             2.7 * scale * (1 + rng.uniform(-0.14, 0.14)) * math.sin(2 * math.pi * i / n)) for i in range(n)]


def inside(poly, x, y):
    c = False
    for i in range(len(poly)):
        (x1, y1), (x2, y2) = poly[i], poly[i - 1]
        if (y1 > y) != (y2 > y) and x < (x2 - x1) * (y - y1) / (y2 - y1) + x1:
            c = not c
    return c


REED_SPOTS = ((-2.6, 0.9), (2.2, 1.7), (2.7, -0.9), (-1.2, -2.3), (0.4, 2.5))


def build_pond():
    root = new_root("ZE_DriedPond")
    mb = MeshBuilder()
    rng = random.Random(10)
    o = pond_outline(1.0)
    outer = [(x * 1.3, y * 1.3, -0.7) for x, y in o]
    crest = [(x, y, 0.2) for x, y in o]
    inner = [(x * 0.84, y * 0.84, 0.05) for x, y in o]
    mb.loft([outer, crest, inner], M_MUD, cap_start=False, cap_end=False)
    bed = [(x * 0.84, y * 0.84) for x, y in o]
    mb.face([(x, y, 0.05) for x, y in bed], M_MUD_DARK, (0, 0, -1))
    # cracked plates
    step = 0.82
    gx = -3.2
    row = 0
    while gx < 3.3:
        gy = -3.0 + (0.41 if row % 2 else 0.0)
        while gy < 3.1:
            cx, cy = gx + rng.uniform(-0.12, 0.12), gy + rng.uniform(-0.12, 0.12)
            if all(inside(bed, cx + 0.42 * math.cos(a), cy + 0.42 * math.sin(a)) for a in (0, 1.57, 3.14, 4.71)):
                rr = rng.uniform(0.33, 0.4)
                off = rng.uniform(0, 1)
                plate = [(cx + rr * (1 + rng.uniform(-0.2, 0.2)) * math.cos(off + 2 * math.pi * i / 6), cy + rr * (1 + rng.uniform(-0.2, 0.2)) * math.sin(off + 2 * math.pi * i / 6)) for i in range(6)]
                h = rng.uniform(0.09, 0.13)
                top = [(cx + (x - cx) * 0.88, cy + (y - cy) * 0.88, h) for x, y in plate]
                mb.solid([(x, y, 0.05) for x, y in plate], top, M_MUD)
            gy += step
        gx += step * 0.87
        row += 1
    for a_deg, s in ((15, 0.42), (80, 0.3), (150, 0.5), (215, 0.34), (290, 0.45), (335, 0.3)):
        a = math.radians(a_deg)
        blob(mb, (3.3 * math.cos(a), 2.9 * math.sin(a), 0.12), s, s * 0.85, s * 0.6, M_STONE, rng, 6, 3)
    for x, y in REED_SPOTS:
        for b in range(6):
            bx, by = x + rng.uniform(-0.25, 0.25), y + rng.uniform(-0.25, 0.25)
            mb.limb((bx, by, 0.08), (bx + rng.uniform(-0.35, 0.35), by + rng.uniform(-0.35, 0.35), rng.uniform(0.6, 1.2)), 0.025, 0.012, M_REED_DEAD, 4)
    # a holed bucket and old bones in the mud
    mb.loft([[(0.9 + 0.2 * math.cos(2 * math.pi * i / 7), -0.5 + 0.2 * math.sin(2 * math.pi * i / 7), 0.08) for i in range(7)],
             [(1.0 + 0.26 * math.cos(2 * math.pi * i / 7), -0.42 + 0.26 * math.sin(2 * math.pi * i / 7), 0.42) for i in range(7)]], M_WOOD, cap_end=False)
    mb.limb((-1.2, 0.5, 0.14), (-0.5, 0.75, 0.14), 0.035, 0.035, M_FUNGUS, 5)
    for k in range(4):
        mb.limb((-1.1 + k * 0.18, 0.54 + k * 0.06, 0.14), (-1.16 + k * 0.18, 0.84 + k * 0.06, 0.2), 0.02, 0.01, M_FUNGUS, 4)
    mb.finish("DriedPond_Mesh", root)
    return root


def build_pond_water():
    root = new_root("ZE_PondWater")
    mb = MeshBuilder()
    rng = random.Random(12)
    o = pond_outline(1.0)
    mb.face([(x * 0.9, y * 0.9, 0.16) for x, y in o], M_WATER, (0, 0, -1))
    for x, y, r in ((-1.2, 0.6, 0.34), (-0.6, 1.1, 0.26), (1.1, -0.7, 0.36), (1.6, 0.2, 0.24), (0.2, -1.4, 0.3), (-1.7, -0.6, 0.25), (0.6, 1.2, 0.3)):
        pad = [(x + r * math.cos(0.5 + 2 * math.pi * i / 7), y + r * math.sin(0.5 + 2 * math.pi * i / 7), 0.175) for i in range(6)] + [(x, y, 0.175)]
        mb.face(pad, M_LEAF, (x, y, -1))
    for x, y in ((-0.6, 1.1), (1.1, -0.7), (0.2, -1.4)):
        blob(mb, (x, y, 0.24), 0.13, 0.13, 0.09, M_FLOWER, rng, 6, 2)
    for x, y in REED_SPOTS:
        for b in range(7):
            bx, by = x * 0.93 + rng.uniform(-0.3, 0.3), y * 0.93 + rng.uniform(-0.3, 0.3)
            top = (bx + rng.uniform(-0.2, 0.2), by + rng.uniform(-0.2, 0.2), rng.uniform(1.0, 1.7))
            mb.limb((bx, by, 0.1), top, 0.03, 0.012, M_REED, 4)
            if b % 3 == 0:
                mb.limb((top[0], top[1], top[2] - 0.3), top, 0.05, 0.04, M_WOOD, 5)
    mb.finish("PondWater_Mesh", root)
    return root


# ---------------------------------------------------------------- manor <-> undercroft stair

def build_stair(name, down):
    """A stair in a stone surround, mouth to the front (-Y). down: a kerbed well whose steps darken toward a black
    arch (manor floor, fits the 3.3 m of wall between two windows); up: steps climbing into a dark arch (undercroft)."""
    root = new_root(name)
    mb = MeshBuilder()
    if down:
        W, C, D, H = 1.1, 0.4, 3.0, 3.2
        mb.box(-W - C, -W, -0.2, D, 0.0, 1.1, M_STONE)
        mb.box(W, W + C, -0.2, D, 0.0, 1.1, M_STONE)
        mb.box(-W - C - 0.06, -W + 0.06, -0.26, D + 0.02, 1.1, 1.24, M_STONE_DARK)
        mb.box(W - 0.06, W + C + 0.06, -0.26, D + 0.02, 1.1, 1.24, M_STONE_DARK)
        for sx in (-1, 1):   # newel blocks at the mouth
            x0, x1 = sorted((sx * (W - 0.04), sx * (W + C + 0.04)))
            mb.box(x0, x1, -0.3, 0.2, 1.24, 1.5, M_STONE_PALE)
        mb.box(-W - C, W + C, D, D + 0.5, 0.0, H, M_STONE)
        outer = pointed(W + 0.02, 1.55, 1.05, 6)
        inner = pointed(W - 0.22, 1.55, 0.85, 6)
        band_xz(mb, outer, inner, D - 0.12, D + 0.02, M_STONE_PALE)
        for sx in (-1, 1):
            x0, x1 = sorted((sx * (W - 0.22), sx * (W + 0.02)))
            mb.box(x0, x1, D - 0.12, D + 0.02, 0.0, 1.55, M_STONE_PALE)
        fan_xz(mb, [(-(W - 0.22), 0.0)] + inner + [(W - 0.22, 0.0)], D - 0.05, D + 0.01, M_PIT)
        mb.box(-W - C - 0.06, W + C + 0.06, D - 0.06, D + 0.56, H, H + 0.18, M_STONE_DARK)
        mb.box(-0.14, 0.14, D - 0.2, D - 0.1, 2.4, 2.8, M_STONE_DARK)     # keystone
        n = 6
        for i in range(n):
            y0 = 0.0 + i * (D - 0.05) / n
            m = M_STONE if i < 1 else (M_STONE_DARK if i < 3 else M_PIT)
            mb.box(-W, W, y0, y0 + (D - 0.05) / n, -0.02, 0.13 - i * 0.02, m)
        mb.box(-W - 0.1, W + 0.1, -0.5, 0.0, 0.0, 0.16, M_STONE_PALE)   # threshold slab
    else:
        W, C, D, H = 1.3, 0.5, 3.6, 4.4
        mb.box(-W - C, -W, 0.0, D, 0.0, H, M_STONE)
        mb.box(W, W + C, 0.0, D, 0.0, H, M_STONE)
        mb.box(-W - C, W + C, D, D + 0.5, 0.0, H, M_STONE)
        for i in range(8):
            y0 = 0.1 + i * 0.44
            mb.box(-W, W, y0, D, i * 0.2, (i + 1) * 0.2, M_STONE_DARK if i % 2 else M_STONE)
        outer = pointed(W + 0.3, 2.6, 1.3, 6)
        inner = pointed(W, 2.6, 1.05, 6)
        band_xz(mb, outer, inner, -0.14, 0.04, M_STONE_PALE)
        for sx in (-1, 1):
            x0, x1 = sorted((sx * W, sx * (W + 0.3)))
            mb.box(x0, x1, -0.14, 0.04, 0.0, 2.6, M_STONE_PALE)
        # wall over the arch: slices from the arch line up to the top
        for i in range(len(inner) - 1):
            (xa, za), (xb, zb) = inner[i], inner[i + 1]
            q = [(xa, za), (xb, zb), (xb, H), (xa, H)]
            mb.solid([(x, 0.0, z) for x, z in q], [(x, 0.45, z) for x, z in q], M_STONE)
        mb.box(-W, W, D - 0.06, D, 1.6, H, M_PIT)                        # the dark way up
        mb.box(-W, W, 0.45, D, H - 0.06, H, M_PIT)
        mb.box(-W - C - 0.07, W + C + 0.07, -0.08, D + 0.57, H, H + 0.2, M_STONE_DARK)
        mb.box(-0.16, 0.16, -0.2, -0.1, 3.7, 4.1, M_STONE_DARK)          # keystone
    mb.finish(name[3:] + "_Mesh", root)
    empty("Light_Point", root, (0, 1.2, 2.4))
    return root


def build_rubble():
    root = new_root("ZE_StairRubble")
    mb = MeshBuilder()
    rng = random.Random(64)
    for _ in range(16):
        x, y = rng.uniform(-1.3, 1.3), rng.uniform(-0.7, 0.7)
        s = rng.uniform(0.22, 0.5) * (1.2 - abs(x) * 0.35)
        z = max(0.0, 0.75 - abs(x) * 0.45 - abs(y) * 0.5) * rng.uniform(0.4, 1.0)
        if rng.random() < 0.5:
            blob(mb, (x, y, z + s * 0.5), s, s * 0.85, s * 0.7, rng.choice((M_STONE, M_STONE_DARK)), rng, 5, 3, 0.25)
        else:
            mb.obox((x, y, z + s * 0.4), (s * 1.5, s, s * 0.8), rng.choice((M_STONE, M_STONE_PALE)), (rng.uniform(-25, 25), rng.uniform(-25, 25), rng.uniform(0, 180)))
    mb.limb((-1.2, 0.2, 0.1), (0.9, -0.3, 0.75), 0.11, 0.1, M_WOOD_DARK, 4)
    mb.finish("StairRubble_Mesh", root)
    return root


# ---------------------------------------------------------------- build, export, preview

def triangulate(root):
    for ob in [root] + list(root.children_recursive):
        if ob.type == "MESH":
            ob.modifiers.new("Tri", "TRIANGULATE")


def preview(roots, path):
    scn = bpy.context.scene
    if not isinstance(roots, (list, tuple)):
        roots = [roots]
    keep = set()
    for r in roots:
        keep.add(r)
        keep.update(r.children_recursive)
    lo, hi = Vector((1e9, 1e9, 1e9)), Vector((-1e9, -1e9, -1e9))
    for ob in scn.objects:
        if ob.type in ("MESH", "EMPTY"):
            ob.hide_render = ob not in keep
        if ob in keep and ob.type == "MESH":
            for v in ob.data.vertices:
                w = ob.matrix_world @ v.co
                for i in range(3):
                    lo[i], hi[i] = min(lo[i], w[i]), max(hi[i], w[i])
    centre = (lo + hi) / 2
    size = max((hi - lo).length, 1.0)
    cam = bpy.data.objects.get("PreviewCam")
    if cam is None:
        cam = bpy.data.objects.new("PreviewCam", bpy.data.cameras.new("PreviewCam"))
        scn.collection.objects.link(cam)
        sun = bpy.data.objects.new("PreviewSun", bpy.data.lights.new("PreviewSun", "SUN"))
        sun.data.energy = 3.2
        sun.rotation_euler = (math.radians(52), 0, math.radians(-35))
        scn.collection.objects.link(sun)
        world = bpy.data.worlds.new("World")
        world.use_nodes = True
        world.node_tree.nodes["Background"].inputs[0].default_value = (0.32, 0.36, 0.42, 1)
        world.node_tree.nodes["Background"].inputs[1].default_value = 1.0
        scn.world = world
        engines = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items]
        scn.render.engine = "BLENDER_EEVEE" if "BLENDER_EEVEE" in engines else ("BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_WORKBENCH")
        scn.render.resolution_x, scn.render.resolution_y = 1200, 900
    cam.data.lens = 40
    cam.data.clip_end = 500
    cam.location = centre + Vector((-0.5, -1.0, 0.45)).normalized() * size * 1.5
    cam.rotation_euler = (centre - cam.location).to_track_quat("-Z", "Y").to_euler()
    scn.camera = cam
    scn.render.filepath = path
    bpy.ops.render.render(write_still=True)


clear_scene()
models = [
    build_chapel(), build_crypt(), build_crypt_lid(), build_lantern(),
    build_oak(), build_oak_regrowth(), build_brambles(),
    build_grove("A", False), build_grove("B", False), build_grove("A", True), build_grove("B", True),
    build_pond(), build_pond_water(),
    build_stair("ZE_StairDown", True), build_stair("ZE_StairUp", False), build_rubble(),
]
for m in models:
    triangulate(m)

if bpy.app.background:
    for m in models:
        export_fbx(m, os.path.join(OUT_DIR, m.name + ".fbx"))
    # lay them out in a row for the .blend
    x = 0.0
    for m in models:
        m.location = (x, 0, 0)
        x += 14.0
    bpy.context.view_layer.update()
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "ZoneExtensions.blend"))
    if RENDER:
        os.makedirs(SHOT_DIR, exist_ok=True)
        for m in models:
            preview(m, os.path.join(SHOT_DIR, m.name + ".png"))
        # the oak dressed: dead with brambles, and healed with its crown
        oak, crown, br = models[4], models[5], models[6]
        br.location = (oak.location.x, -2.25, 0)
        crown.location = oak.location
        bpy.context.view_layer.update()
        preview([oak, br], os.path.join(SHOT_DIR, "Oak_dead_with_brambles.png"))
        preview([oak, crown], os.path.join(SHOT_DIR, "Oak_healed.png"))
