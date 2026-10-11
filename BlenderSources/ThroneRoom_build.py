# Throne Room (Zone 7) furniture after Vili's gothic throne hall reference (Castle of Dice, 2026-10-11).
# Run: blender -b --factory-startup --python ThroneRoom_build.py
# Blender X = world X, Blender Y = world Z (north), Z up. Every piece faces south (-Y), the way the hall looks
# from the throne towards the door.
#
#   Throne_Gothic   the Gargoyle King's throne: stepped stone plinth, dark carved wood, a tall pointed back with
#                   red velvet, gold studs and trim, pinnacles with crockets and a crown crest. Origin = floor
#                   under the seat centre.
#   Chandelier      iron ring chandelier, two rings of candles, hung on a long chain. Origin = the outer ring.
#   Candelabra      a tall brass floor candelabra with five candles. Origin = floor.
#   Banner_Dragon   a red swallow-tail banner with gold border and a rampant dragon, on a gold rod.
#                   Origin = the rod (it hangs below).
#   (windows and the stained glass are built in Unity with generated textures, ThroneRoomRebuild)
import sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
from mathutils import Vector
from lowpoly_mesh import MeshBuilder, mat, empty, clear_scene, export_fbx

HERE = os.path.dirname(os.path.abspath(__file__))
OUT_DIR = os.path.join(HERE, "..", "Assets", "Models", "ThroneRoom")

M_WOOD = mat("Throne_Wood", (0.16, 0.09, 0.06), 0.55)
M_WOOD_DARK = mat("Throne_WoodDark", (0.08, 0.045, 0.03), 0.6)
M_STONE = mat("Throne_Stone", (0.30, 0.29, 0.28), 0.8)
M_GOLD = mat("Throne_Gold", (0.95, 0.70, 0.25), 0.3, 1.0)
M_VELVET = mat("Throne_Velvet", (0.45, 0.03, 0.05), 0.9)
M_RUBY = mat("Throne_Ruby", (0.8, 0.05, 0.1), 0.15, 0.0, 1.0, (0.6, 0.0, 0.05))
M_IRON = mat("Throne_Iron", (0.09, 0.09, 0.1), 0.5, 0.8)
M_CANDLE = mat("Throne_Candle", (0.93, 0.88, 0.74), 0.7)
M_FLAME = mat("Throne_Flame", (1.0, 0.75, 0.35), 0.5, 0.0, 1.0, (1.0, 0.6, 0.2))
M_BANNER = mat("Throne_BannerRed", (0.55, 0.04, 0.05), 0.95)


# ---------------------------------------------------------------- shape helpers

def rrect(cx, cy, hx, hy, r, z, seg=3):
    """Rounded rectangle ring (counter-clockwise) at height z."""
    pts = []
    corners = [(cx + hx - r, cy + hy - r, 0), (cx - hx + r, cy + hy - r, 90), (cx - hx + r, cy - hy + r, 180), (cx + hx - r, cy - hy + r, 270)]
    for x, y, a0 in corners:
        for i in range(seg + 1):
            a = math.radians(a0 + 90 * i / seg)
            pts.append((x + r * math.cos(a), y + r * math.sin(a), z))
    return pts


def ring(c, r, z, n=10, rot=0.0):
    return [(c[0] + r * math.cos(rot + 2 * math.pi * i / n), c[1] + r * math.sin(rot + 2 * math.pi * i / n), z) for i in range(n)]


def lathe(mb, c, profile, m, n=10):
    """Turned solid around a vertical axis through c=(x,y): profile = [(radius, z), ...] bottom to top."""
    rings = [ring(c, max(r, 0.0005), z, n) for r, z in profile]
    mb.loft(rings, m)


def ball(mb, center, r, m, n=8):
    cx, cy, cz = center
    prof = [(r * math.sin(math.pi * i / 6), cz - r * math.cos(math.pi * i / 6)) for i in range(7)]
    lathe(mb, (cx, cy), prof, m, n)


def octa(mb, center, r, m, tall=1.0):
    c = Vector(center)
    top, bot = c + Vector((0, 0, r * tall)), c - Vector((0, 0, r * tall))
    eq = [c + Vector((r * math.cos(a), r * math.sin(a), 0)) for a in (0, math.pi / 2, math.pi, 1.5 * math.pi)]
    for i in range(4):
        mb.face((tuple(eq[i]), tuple(eq[(i + 1) % 4]), tuple(top)), m, tuple(c))
        mb.face((tuple(eq[(i + 1) % 4]), tuple(eq[i]), tuple(bot)), m, tuple(c))


def pointed(hw, spring, rise, segs=8):
    """Pointed (two-centred) arch outline from the left springing over the apex to the right springing, as (x, z)."""
    r = (hw * hw + rise * rise) / (2.0 * hw)
    cx = r - hw                      # centre of the left arc, right of the middle
    a_end = math.acos(max(-1.0, min(1.0, -cx / r)))
    left = []
    for i in range(segs + 1):
        a = math.pi - (math.pi - a_end) * i / segs
        left.append((cx + r * math.cos(a), spring + r * math.sin(a)))
    left[-1] = (0.0, spring + rise)
    right = [(-x, z) for x, z in reversed(left[:-1])]
    return left + right


def strip(mb, pts, y, width, depth, m, ref_dy):
    """Flat trim band along a polyline in the x-z plane at depth y (proud toward -y by depth)."""
    for i in range(len(pts) - 1):
        a, b = Vector((pts[i][0], 0, pts[i][1])), Vector((pts[i + 1][0], 0, pts[i + 1][1]))
        d = (b - a)
        if d.length < 1e-5:
            continue
        nrm = Vector((-d.z, 0, d.x)).normalized() * (width * 0.5)
        quad = [a - nrm, b - nrm, b + nrm, a + nrm]
        bottom = [(p.x, y, p.z) for p in quad]
        top = [(p.x, y + depth, p.z) for p in quad]
        mb.solid(bottom, top, m)


def gable_poly(hw, z_spring, rise, segs=8):
    pts = pointed(hw, z_spring, rise, segs)
    return pts


# ---------------------------------------------------------------- throne

def build_throne():
    root = bpy.data.objects.new("Throne_Gothic", None)
    bpy.context.scene.collection.objects.link(root)
    mb = MeshBuilder()

    # Stepped stone plinth with a gold lip
    mb.box(-1.95, 1.95, -1.55, 1.45, 0.0, 0.16, M_STONE)
    mb.box(-1.8, 1.8, -1.4, 1.32, 0.16, 0.32, M_STONE)
    mb.box(-1.82, 1.82, -1.42, 1.34, 0.30, 0.34, M_GOLD)

    # Seat block: dark carved wood, three gold framed front panels
    mb.box(-1.42, 1.42, -1.08, 0.95, 0.34, 1.02, M_WOOD)
    mb.box(-1.46, 1.46, -1.12, 0.98, 0.96, 1.04, M_GOLD)          # gold edge under the cushion
    for px in (-0.92, 0.0, 0.92):
        mb.box(px - 0.36, px + 0.36, -1.13, -1.09, 0.44, 0.88, M_WOOD_DARK)   # sunk panel
        for x0, x1, z0, z1 in ((px - 0.4, px + 0.4, 0.40, 0.44), (px - 0.4, px + 0.4, 0.88, 0.92),
                               (px - 0.4, px - 0.36, 0.40, 0.92), (px + 0.36, px + 0.4, 0.40, 0.92)):
            mb.box(x0, x1, -1.15, -1.09, z0, z1, M_GOLD)
        octa(mb, (px, -1.16, 0.66), 0.07, M_RUBY, 1.3)

    # Velvet cushion with rounded, swelling edges
    mb.loft([rrect(0, -0.12, 1.28, 0.92, 0.1, 1.03), rrect(0, -0.12, 1.36, 1.0, 0.16, 1.12),
             rrect(0, -0.12, 1.32, 0.96, 0.16, 1.2), rrect(0, -0.12, 1.18, 0.82, 0.12, 1.25)], M_VELVET)

    # Arms: side panels with lancet inlays, a moulded rail and a turned front post with a gold ball
    for s in (-1, 1):
        x0, x1 = (1.42, 1.78) if s > 0 else (-1.78, -1.42)
        mb.box(x0, x1, -1.05, 0.95, 0.34, 1.62, M_WOOD)
        outer = x1 if s > 0 else x0
        for cy in (-0.55, 0.35):
            lancet = [(cy + x, z) for x, z in pointed(0.22, 1.12, 0.35, 5)]
            poly = [(cy - 0.22, 0.52)] + lancet + [(cy + 0.22, 0.52)]
            # inlay on the outer face (poly in y-z)
            xo = outer + 0.012 * s
            mb.solid([(outer, y, z) for y, z in poly], [(xo, y, z) for y, z in poly], M_VELVET)
            frame = [(cy - 0.22, 0.52)] + lancet + [(cy + 0.22, 0.52), (cy - 0.22, 0.52)]
            for i in range(len(frame) - 1):
                a, b = Vector((0, frame[i][0], frame[i][1])), Vector((0, frame[i + 1][0], frame[i + 1][1]))
                d = b - a
                if d.length < 1e-5:
                    continue
                n = Vector((0, -d.z, d.y)).normalized() * 0.03
                q = [a - n, b - n, b + n, a + n]
                mb.solid([(outer, p.y, p.z) for p in q], [(outer + 0.03 * s, p.y, p.z) for p in q], M_GOLD)
        cx = (x0 + x1) * 0.5
        mb.box(cx - 0.26, cx + 0.26, -1.25, 1.0, 1.62, 1.74, M_WOOD_DARK)     # arm rail
        mb.box(cx - 0.28, cx + 0.28, -1.27, 1.0, 1.60, 1.63, M_GOLD)
        lathe(mb, (cx, -1.12), [(0.2, 0.34), (0.2, 0.42), (0.14, 0.48), (0.13, 0.9), (0.18, 0.98), (0.12, 1.06),
                                (0.12, 1.5), (0.17, 1.58), (0.0, 1.6)], M_WOOD_DARK, 10)
        lathe(mb, (cx, -1.12), [(0.15, 0.94), (0.19, 0.98), (0.15, 1.02)], M_GOLD, 10)
        ball(mb, (cx, -1.12, 1.92), 0.17, M_GOLD, 10)
        lathe(mb, (cx, -1.12), [(0.08, 1.72), (0.11, 1.76), (0.07, 1.8)], M_GOLD, 8)
        # lion-paw feet: gold claws at the front corner
        for dx in (-0.12, 0.0, 0.12):
            ball(mb, (cx + dx, -1.3, 0.38), 0.07, M_GOLD, 6)

    # Tall back: wood frame with a pointed gable, velvet panel, gold border and studs
    BACK_Y0, BACK_Y1 = 0.9, 1.28
    frame = [(-1.55, 1.0)] + pointed(1.55, 3.9, 2.1, 10) + [(1.55, 1.0)]
    mb.solid([(x, BACK_Y0, z) for x, z in frame], [(x, BACK_Y1, z) for x, z in frame], M_WOOD)
    panel = [(-1.18, 1.26)] + pointed(1.18, 3.7, 1.7, 10) + [(1.18, 1.26)]
    mb.solid([(x, BACK_Y0, z) for x, z in panel], [(x, BACK_Y0 - 0.025, z) for x, z in panel], M_VELVET)
    border = panel + [panel[0]]
    strip(mb, border, BACK_Y0 - 0.05, 0.07, 0.03, M_GOLD, -1)
    outer_border = [(-1.5, 1.0)] + pointed(1.5, 3.9, 2.03, 10) + [(1.5, 1.0)]
    strip(mb, outer_border, BACK_Y0 - 0.035, 0.05, 0.02, M_GOLD, -1)
    # diamond tufting
    for row in range(7):
        z = 1.55 + row * 0.38
        for col in range(-3, 4):
            x = col * 0.3 + (0.15 if row % 2 else 0.0)
            if abs(x) > 1.0 - (0.0 if z < 3.7 else (z - 3.7) * 0.75):
                continue
            octa(mb, (x, BACK_Y0 - 0.04, z), 0.04, M_GOLD)
    # ruby and a gold sun at the top of the panel
    octa(mb, (0, BACK_Y0 - 0.07, 4.95), 0.13, M_RUBY, 1.4)
    for i in range(12):
        a = 2 * math.pi * i / 12
        p0 = (0.16 * math.cos(a), 4.95 + 0.16 * math.sin(a))
        p1 = (0.34 * math.cos(a), 4.95 + 0.34 * math.sin(a))
        strip(mb, [p0, p1], BACK_Y0 - 0.055, 0.045 if i % 2 else 0.07, 0.025, M_GOLD, -1)
    # crockets along the gable and a crown crest at the apex
    gable = pointed(1.55, 3.9, 2.1, 10)
    for i in range(1, len(gable) - 1, 2):
        x, z = gable[i]
        if abs(x) < 0.15:
            continue
        nx = 1 if x > 0 else -1
        octa(mb, (x + nx * 0.06, (BACK_Y0 + BACK_Y1) * 0.5, z + 0.08), 0.09, M_GOLD, 1.6)
    lathe(mb, (0, (BACK_Y0 + BACK_Y1) * 0.5), [(0.3, 6.0), (0.32, 6.04), (0.32, 6.18), (0.28, 6.22)], M_GOLD, 10)
    for i in range(5):
        a = math.pi * (0.1 + 0.8 * i / 4)
        px = 0.3 * math.cos(a + math.pi)
        py = (BACK_Y0 + BACK_Y1) * 0.5 - 0.3 * math.sin(a)
        lathe(mb, (px, py), [(0.06, 6.2), (0.0, 6.42)], M_GOLD, 6)
        ball(mb, (px, py, 6.44), 0.035, M_GOLD, 6)
    octa(mb, (0, (BACK_Y0 + BACK_Y1) * 0.5 - 0.31, 6.11), 0.07, M_RUBY, 1.2)

    # Pinnacled side posts
    for s in (-1, 1):
        px, py = s * 1.68, (BACK_Y0 + BACK_Y1) * 0.5
        mb.box(px - 0.2, px + 0.2, py - 0.22, py + 0.22, 0.34, 5.0, M_WOOD_DARK)
        for z in (1.62, 3.3, 4.95):
            mb.box(px - 0.23, px + 0.23, py - 0.25, py + 0.25, z, z + 0.08, M_GOLD)
        # pyramid spire
        base = [(px - 0.2, py - 0.22, 5.03), (px + 0.2, py - 0.22, 5.03), (px + 0.2, py + 0.22, 5.03), (px - 0.2, py + 0.22, 5.03)]
        tip = (px, py, 6.5)
        for i in range(4):
            mb.face((base[i], base[(i + 1) % 4], tip), M_WOOD_DARK, (px, py, 5.3))
        for k, z in enumerate((5.35, 5.7, 6.05)):
            f = (6.5 - z) / (6.5 - 5.03)
            for dx, dy in ((0.2, 0), (-0.2, 0), (0, -0.22), (0, 0.22)):
                octa(mb, (px + dx * f * 1.05, py + dy * f * 1.05, z), 0.05, M_GOLD, 1.5)
        ball(mb, (px, py, 6.57), 0.09, M_GOLD, 8)

    ob = mb.finish("Throne_Mesh", root)
    return root


# ---------------------------------------------------------------- chandelier

def chain_links(mb, x, y, z0, z1, m, link=0.22):
    n = int((z1 - z0) / (link * 0.8))
    for i in range(n):
        z = z0 + i * link * 0.8
        hw, hh, t = 0.06, link * 0.5, 0.022
        if i % 2 == 0:
            mb.box(x - hw, x - hw + t, y - t, y + t, z, z + link, m)
            mb.box(x + hw - t, x + hw, y - t, y + t, z, z + link, m)
            mb.box(x - hw, x + hw, y - t, y + t, z, z + t, m)
            mb.box(x - hw, x + hw, y - t, y + t, z + link - t, z + link, m)
        else:
            mb.box(x - t, x + t, y - hw, y - hw + t, z, z + link, m)
            mb.box(x - t, x + t, y + hw - t, y + hw, z, z + link, m)
            mb.box(x - t, x + t, y - hw, y + hw, z, z + t, m)
            mb.box(x - t, x + t, y - hw, y + hw, z + link - t, z + link, m)


def candle(mb, x, y, z, h=0.32, r=0.045):
    lathe(mb, (x, y), [(0.09, z), (0.1, z + 0.05), (0.07, z + 0.07)], M_IRON, 8)
    lathe(mb, (x, y), [(r, z + 0.06), (r, z + 0.06 + h), (r * 0.7, z + 0.08 + h)], M_CANDLE, 8)
    octa(mb, (x, y, z + 0.17 + h), 0.035, M_FLAME, 2.3)


def build_chandelier():
    root = bpy.data.objects.new("Chandelier", None)
    bpy.context.scene.collection.objects.link(root)
    mb = MeshBuilder()
    R_OUT, R_IN, Z_IN = 1.75, 0.95, 0.55
    N_OUT, N_IN = 12, 6
    # outer ring as a band of segments with a scalloped drip pan under each candle
    for i in range(32):
        a0, a1 = 2 * math.pi * i / 32, 2 * math.pi * (i + 1) / 32
        mb.limb((R_OUT * math.cos(a0), R_OUT * math.sin(a0), 0), (R_OUT * math.cos(a1), R_OUT * math.sin(a1), 0), 0.055, 0.055, M_IRON, 6)
        mb.limb((R_OUT * math.cos(a0), R_OUT * math.sin(a0), -0.12), (R_OUT * math.cos(a1), R_OUT * math.sin(a1), -0.12), 0.025, 0.025, M_IRON, 4)
    for i in range(20):
        a0, a1 = 2 * math.pi * i / 20, 2 * math.pi * (i + 1) / 20
        mb.limb((R_IN * math.cos(a0), R_IN * math.sin(a0), Z_IN), (R_IN * math.cos(a1), R_IN * math.sin(a1), Z_IN), 0.04, 0.04, M_IRON, 6)
    # spokes and the central spindle
    for i in range(6):
        a = 2 * math.pi * (i + 0.5) / 6
        mb.limb((0, 0, 0.15), (R_OUT * math.cos(a), R_OUT * math.sin(a), 0), 0.03, 0.03, M_IRON, 4)
        mb.limb((0, 0, 0.7), (R_IN * math.cos(a), R_IN * math.sin(a), Z_IN), 0.025, 0.025, M_IRON, 4)
    lathe(mb, (0, 0), [(0.0, -0.75), (0.08, -0.6), (0.05, -0.45), (0.12, -0.3), (0.06, -0.12), (0.06, 0.3), (0.13, 0.42),
                       (0.06, 0.55), (0.06, 1.0), (0.1, 1.08), (0.04, 1.2), (0.04, 1.6)], M_IRON, 10)
    ball(mb, (0, 0, -0.32), 0.1, M_GOLD, 8)
    for i in range(N_OUT):
        a = 2 * math.pi * i / N_OUT
        candle(mb, R_OUT * math.cos(a), R_OUT * math.sin(a), 0.03)
    for i in range(N_IN):
        a = 2 * math.pi * (i + 0.5) / N_IN
        candle(mb, R_IN * math.cos(a), R_IN * math.sin(a), Z_IN + 0.03, 0.28)
    # three hanging chains to a ring, then the long chain up
    for i in range(3):
        a = 2 * math.pi * i / 3 + math.pi / 6
        mb.limb((R_OUT * math.cos(a), R_OUT * math.sin(a), 0.04), (0, 0, 2.6), 0.018, 0.018, M_IRON, 4)
    lathe(mb, (0, 0), [(0.12, 2.55), (0.14, 2.62), (0.12, 2.69)], M_IRON, 10)
    chain_links(mb, 0, 0, 2.68, 16.0, M_IRON)
    mb.finish("Chandelier_Mesh", root)
    empty("Light_Spot", root, (0, 0, 0.4))
    return root


# ---------------------------------------------------------------- candelabra

def build_candelabra():
    root = bpy.data.objects.new("Candelabra", None)
    bpy.context.scene.collection.objects.link(root)
    mb = MeshBuilder()
    # three claw feet and a domed foot
    for i in range(3):
        a = 2 * math.pi * i / 3 + math.pi / 2
        p0 = (0.12 * math.cos(a), 0.12 * math.sin(a), 0.3)
        p1 = (0.42 * math.cos(a), 0.42 * math.sin(a), 0.08)
        mb.limb(p0, p1, 0.05, 0.035, M_GOLD, 6)
        ball(mb, (0.45 * math.cos(a), 0.45 * math.sin(a), 0.05), 0.06, M_GOLD, 6)
    lathe(mb, (0, 0), [(0.0, 0.2), (0.18, 0.22), (0.12, 0.34), (0.06, 0.42), (0.05, 0.9), (0.1, 0.96), (0.05, 1.02),
                       (0.045, 1.6), (0.09, 1.66), (0.045, 1.72), (0.045, 2.05), (0.12, 2.1), (0.0, 2.14)], M_GOLD, 10)
    # four arms curving out and up, and a taller middle candle
    for i in range(4):
        a = 2 * math.pi * i / 4 + math.pi / 4
        c, s = math.cos(a), math.sin(a)
        pts = [(0.0, 1.98), (0.18, 1.94), (0.34, 2.0), (0.42, 2.12), (0.44, 2.22)]
        for k in range(len(pts) - 1):
            r0, z0 = pts[k]
            r1, z1 = pts[k + 1]
            mb.limb((r0 * c, r0 * s, z0), (r1 * c, r1 * s, z1), 0.028, 0.028, M_GOLD, 5)
        lathe(mb, (0.44 * c, 0.44 * s), [(0.03, 2.2), (0.1, 2.24), (0.08, 2.28)], M_GOLD, 8)
        lathe(mb, (0.44 * c, 0.44 * s), [(0.045, 2.27), (0.045, 2.6), (0.03, 2.62)], M_CANDLE, 8)
        octa(mb, (0.44 * c, 0.44 * s, 2.7), 0.04, M_FLAME, 2.2)
    lathe(mb, (0, 0), [(0.1, 2.12), (0.12, 2.17), (0.05, 2.17), (0.05, 2.62), (0.035, 2.64)], M_GOLD, 8)
    lathe(mb, (0, 0), [(0.05, 2.17), (0.05, 2.62)], M_CANDLE, 8)
    octa(mb, (0, 0, 2.72), 0.045, M_FLAME, 2.2)
    mb.finish("Candelabra_Mesh", root)
    empty("Light_Spot", root, (0, 0, 2.75))
    return root


# ---------------------------------------------------------------- banner with a rampant dragon

# Heraldic dragon rampant facing left, unit box (x -1..1, y -1..1), drawn as overlapping simple shapes:
# each entry is a convex outline, or a ("limb", points, width0, width1) tapered band along a path.
DRAGON = [
    # body, chest and neck
    [(-0.22, 0.05), (-0.05, -0.12), (0.25, -0.30), (0.42, -0.22), (0.38, 0.02), (0.10, 0.18), (-0.12, 0.22)],
    ("limb", [(-0.12, 0.12), (-0.26, 0.32), (-0.36, 0.48)], 0.24, 0.13),
    # head with an open jaw and two swept horns
    [(-0.42, 0.42), (-0.28, 0.52), (-0.34, 0.62), (-0.56, 0.66), (-0.80, 0.58), (-0.84, 0.52), (-0.56, 0.48)],
    [(-0.52, 0.47), (-0.80, 0.44), (-0.84, 0.38), (-0.50, 0.40)],
    [(-0.40, 0.60), (-0.31, 0.58), (-0.12, 0.86)],
    [(-0.48, 0.64), (-0.40, 0.64), (-0.30, 0.92)],
    # bat wing fanned from the shoulder, scalloped edge
    [(-0.02, 0.14), (0.02, 0.56), (0.20, 0.96), (0.30, 0.66)],
    [(-0.02, 0.14), (0.30, 0.66), (0.56, 0.86), (0.50, 0.52)],
    [(-0.02, 0.14), (0.50, 0.52), (0.84, 0.60), (0.66, 0.36)],
    [(-0.02, 0.14), (0.66, 0.36), (0.90, 0.24), (0.40, 0.10)],
    ("limb", [(-0.02, 0.14), (0.10, 0.60), (0.20, 0.96)], 0.07, 0.03),
    # raised fore legs with claws
    ("limb", [(-0.14, 0.08), (-0.38, 0.12), (-0.52, 0.28)], 0.11, 0.07),
    [(-0.50, 0.24), (-0.62, 0.36), (-0.56, 0.24), (-0.66, 0.24), (-0.54, 0.18)],
    ("limb", [(-0.04, -0.08), (-0.30, -0.10), (-0.44, 0.02)], 0.11, 0.07),
    [(-0.42, -0.02), (-0.56, 0.08), (-0.50, -0.04), (-0.60, -0.08), (-0.46, -0.10)],
    # hind legs
    ("limb", [(0.30, -0.24), (0.22, -0.56), (0.36, -0.80)], 0.16, 0.09),
    [(0.28, -0.78), (0.52, -0.84), (0.56, -0.92), (0.26, -0.90)],
    ("limb", [(0.08, -0.16), (-0.08, -0.48), (0.02, -0.74)], 0.13, 0.08),
    [(-0.06, -0.72), (0.16, -0.78), (0.18, -0.86), (-0.08, -0.84)],
    # tail curling down and back with a spade tip
    ("limb", [(0.38, -0.12), (0.62, -0.30), (0.78, -0.56), (0.70, -0.82), (0.52, -0.92)], 0.12, 0.04),
    [(0.54, -0.86), (0.40, -1.00), (0.36, -0.88), (0.48, -0.84)],
]


def dragon_parts(mb, cx, cz, scale, y0, y1, m):
    def P(x, y):
        return (cx - x * scale, cz + y * scale)   # mirrored: faces the hall's left seen from the front

    def prism(pts):
        mb.solid([(x, y0, z) for x, z in pts], [(x, y1, z) for x, z in pts], m)
    for part in DRAGON:
        if isinstance(part, tuple) and part[0] == "limb":
            _, path, w0, w1 = part
            n = len(path)
            for k in range(n - 1):
                a, b = Vector(P(*path[k]) + (0,)), Vector(P(*path[k + 1]) + (0,))
                d = (b - a)
                if d.length < 1e-6:
                    continue
                perp = Vector((-d.y, d.x, 0)).normalized()
                wa = (w0 + (w1 - w0) * k / (n - 1)) * scale * 0.5
                wb = (w0 + (w1 - w0) * (k + 1) / (n - 1)) * scale * 0.5
                quad = [a - perp * wa, b - perp * wb, b + perp * wb, a + perp * wa]
                prism([(q.x, q.y) for q in quad])
                # round the joint with a small octagon
                prism([(b.x + wb * math.cos(t * math.pi / 4), b.y + wb * math.sin(t * math.pi / 4)) for t in range(8)])
        else:
            prism([P(x, y) for x, y in part])


def build_banner():
    root = bpy.data.objects.new("Banner_Dragon", None)
    bpy.context.scene.collection.objects.link(root)
    mb = MeshBuilder()
    W, TOP, BOT, NOTCH = 0.85, -0.12, -4.6, -3.95
    # cloth: two convex halves of the swallow tail, gentle folds as a slight zig-zag in depth
    folds = 6
    for k in range(folds):
        x0 = -W + 2 * W * k / folds
        x1 = -W + 2 * W * (k + 1) / folds
        y0 = 0.035 * (1 if k % 2 else -1)
        y1 = 0.035 * (-1 if k % 2 else 1)

        def bottom_at(x):
            t = abs(x) / W
            return NOTCH + (BOT - NOTCH) * t
        quad = [(x0, y0, TOP), (x1, y1, TOP), (x1, y1, bottom_at(x1)), (x0, y0, bottom_at(x0))]
        back = [(x, y + 0.025, z) for x, y, z in quad]
        mb.solid(quad, back, M_BANNER)
        # gold border along the tail edge, and the top hem
        mb.solid([(x0, y0 - 0.006, bottom_at(x0)), (x1, y1 - 0.006, bottom_at(x1)), (x1, y1 - 0.006, bottom_at(x1) + 0.12), (x0, y0 - 0.006, bottom_at(x0) + 0.12)],
                 [(x0, y0 - 0.02, bottom_at(x0)), (x1, y1 - 0.02, bottom_at(x1)), (x1, y1 - 0.02, bottom_at(x1) + 0.12), (x0, y0 - 0.02, bottom_at(x0) + 0.12)], M_GOLD)
        mb.solid([(x0, y0 - 0.006, TOP - 0.3), (x1, y1 - 0.006, TOP - 0.3), (x1, y1 - 0.006, TOP - 0.18), (x0, y0 - 0.006, TOP - 0.18)],
                 [(x0, y0 - 0.02, TOP - 0.3), (x1, y1 - 0.02, TOP - 0.3), (x1, y1 - 0.02, TOP - 0.18), (x0, y0 - 0.02, TOP - 0.18)], M_GOLD)
    for s in (-1, 1):
        mb.box(s * W - 0.06 if s > 0 else -W, s * W if s > 0 else -W + 0.06, -0.06, -0.035, BOT + 0.1 if False else NOTCH + (BOT - NOTCH) + 0.05, TOP, M_GOLD)
    # rod, finials and the cord
    mb.limb((-1.05, -0.01, 0), (1.05, -0.01, 0), 0.045, 0.045, M_GOLD, 8)
    for s in (-1, 1):
        ball(mb, (s * 1.12, -0.01, 0), 0.08, M_GOLD, 8)
    mb.limb((-0.95, -0.01, 0), (0, 0.05, 0.6), 0.012, 0.012, M_GOLD, 4)
    mb.limb((0.95, -0.01, 0), (0, 0.05, 0.6), 0.012, 0.012, M_GOLD, 4)
    for x in (-0.6, -0.2, 0.2, 0.6):
        mb.limb((x, -0.01, 0), (x, 0.0, TOP - 0.1), 0.02, 0.02, M_GOLD, 4)   # hanging loops
    mb.finish("Banner_Mesh", root)
    # the dragon, gold, just in front of the cloth
    scale, cz = 0.6, -1.95
    emb = MeshBuilder()
    dragon_parts(emb, 0.0, cz, scale, -0.075, -0.05, M_GOLD)
    emb.finish("Banner_Dragon_Emblem", root)
    # a ring around it
    rmb = MeshBuilder()
    for i in range(40):
        a0, a1 = 2 * math.pi * i / 40, 2 * math.pi * (i + 1) / 40
        r = 0.74
        rmb.limb((r * math.cos(a0), -0.06, cz + r * math.sin(a0)), (r * math.cos(a1), -0.06, cz + r * math.sin(a1)), 0.022, 0.022, M_GOLD, 4)
    rmb.finish("Banner_Ring", root)
    return root


# ---------------------------------------------------------------- build, preview renders, export

def preview(root, path, cam_loc, look, lens=50):
    scn = bpy.context.scene
    for ob in scn.objects:
        ob.hide_render = not (ob == root or ob in root.children_recursive)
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
    scn.render.engine = "BLENDER_EEVEE" if "BLENDER_EEVEE" in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items] else "BLENDER_WORKBENCH"
    scn.render.resolution_x, scn.render.resolution_y = 900, 900
    scn.render.filepath = path
    world = scn.world or bpy.data.worlds.new("World")
    scn.world = world
    world.color = (0.25, 0.25, 0.28)
    bpy.ops.render.render(write_still=True)


clear_scene()
throne = build_throne()
chand = build_chandelier()
cand = build_candelabra()
banner = build_banner()
throne.location = (0, 0, 0)
chand.location = (8, 0, 3)
cand.location = (-6, 0, 0)
banner.location = (14, 0, 6)

if bpy.app.background:
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "ThroneRoom.blend"))
    for root, name in ((throne, "Throne_Gothic"), (chand, "Chandelier"), (cand, "Candelabra"), (banner, "Banner_Dragon")):
        keep = root.location.copy()
        root.location = (0, 0, 0)
        bpy.context.view_layer.update()
        export_fbx(root, os.path.join(OUT_DIR, name + ".fbx"))
        root.location = keep
    shots = os.environ.get("THRONE_PREVIEW_DIR")
    if shots:
        bpy.context.view_layer.update()
        preview(throne, os.path.join(shots, "throne_front.png"), (3.2, -8.5, 3.6), (0, 0, 2.6), 45)
        preview(throne, os.path.join(shots, "throne_side.png"), (7.5, -3.0, 2.8), (0, 0, 2.6), 45)
        preview(chand, os.path.join(shots, "chandelier.png"), (12, -5, 6.5), (8, 0, 3.3), 50)
        preview(cand, os.path.join(shots, "candelabra.png"), (-4.5, -4.5, 2.2), (-6, 0, 1.4), 50)
        preview(banner, os.path.join(shots, "banner.png"), (14, -7.5, 4.5), (14, 0, 4.0), 50)
