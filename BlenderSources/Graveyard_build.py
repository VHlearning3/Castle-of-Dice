# Graveyard props in front of the Castle Courtyard gate (Castle of Dice, Zone 3, 2026-10-11), after Vili's
# low-poly spooky graveyard reference: a small chapel, a dark stone entrance arch, an iron fence, headstones
# marked RIP, tilted wooden crosses, open coffins and bare twisted trees.
# Run: blender -b --factory-startup --python Graveyard_build.py   (GRAVEYARD_PREVIEW_DIR=<dir> also renders previews)
# Blender X = world X, Blender Y = world Z (north), Z up. Every piece faces south (-Y); Unity's PlaceModel adds 180
# degrees of yaw because the FBX front ends up looking along +Z. Origins sit on the ground.
#
#   GY_Chapel        stone chapel, slate roof, belfry with a cross, arched door, glowing pointed windows. 6 x 9 m.
#   GY_Arch          entrance arch: two square pillars, a pointed stone arch with a keystone and a cross, iron spikes.
#   GY_Fence         one 3 m run of iron railings on a low stone plinth, starting at a stone post at x = 0.
#   GY_FencePost     the stone post alone (end of a run).
#   GY_Tomb_Round    rounded headstone with RIP on the front.
#   GY_Tomb_Cross    stone cross on a stepped base.
#   GY_Tomb_Pointed  pointed headstone with RIP and a carved cross.
#   GY_Tomb_Obelisk  small obelisk on a plinth.
#   GY_WoodCross     two crooked planks with a cross piece.
#   GY_Coffin_Open   coffin with a red lining, lid off; GY_Coffin_Lid the lid alone; GY_Coffin_Closed shut.
#   GY_Grave_Mound   long low mound of dug earth.
#   GY_DeadTree_A/B  bare twisted trees.
#   GY_LanternPost   crooked post with a hanging iron lantern (green glass).
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
from mathutils import Vector, Matrix
from lowpoly_mesh import MeshBuilder, mat, empty, clear_scene, export_fbx

HERE = os.path.dirname(os.path.abspath(__file__))
OUT_DIR = os.path.join(HERE, "..", "Assets", "Models", "Graveyard")

# Names map to the Unity materials in CourtyardGraveyardBuild (AddRemap by name)
M_STONE = mat("GY_Stone", (0.42, 0.42, 0.42), 0.85)
M_STONE_DARK = mat("GY_StoneDark", (0.24, 0.24, 0.25), 0.85)
M_MOSS = mat("GY_Moss", (0.20, 0.27, 0.16), 0.9)
M_ROOF = mat("GY_Roof", (0.13, 0.14, 0.17), 0.7)
M_WOOD = mat("GY_Wood", (0.30, 0.21, 0.14), 0.8)
M_WOOD_DARK = mat("GY_WoodDark", (0.14, 0.10, 0.07), 0.8)
M_IRON = mat("GY_Iron", (0.07, 0.07, 0.08), 0.5, 0.7)
M_TEXT = mat("GY_Engraving", (0.08, 0.08, 0.08), 0.9)
M_BARK = mat("GY_Bark", (0.16, 0.13, 0.11), 0.95)
M_DIRT = mat("GY_Dirt", (0.22, 0.17, 0.12), 1.0)
M_LINING = mat("GY_Lining", (0.35, 0.04, 0.05), 0.9)
M_GLOW = mat("GY_Glow", (0.45, 1.0, 0.45), 0.5, 0.0, 1.0, (0.4, 1.0, 0.4))
M_BONE = mat("GY_Bone", (0.80, 0.77, 0.66), 0.7)

rng = random.Random(20261011)


def pointed(hw, spring, rise, segs=8):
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


def round_top(hw, spring, segs=8):
    return [(-hw * math.cos(math.pi * i / segs), spring + hw * math.sin(math.pi * i / segs)) for i in range(segs + 1)]


def band(mb, outer, inner, y0, y1, m):
    """Solid band between two matching outlines in the x-z plane (an arch), as convex quad prisms."""
    for i in range(len(outer) - 1):
        q = [outer[i], outer[i + 1], inner[i + 1], inner[i]]
        mb.solid([(x, y0, z) for x, z in q], [(x, y1, z) for x, z in q], m)


def text_mesh(text, size, center, parent, name, depth=0.025, m=M_TEXT):
    """Raised letters standing on the x-z plane, facing -Y, centred on center (x, y, z)."""
    cu = bpy.data.curves.new(name, "FONT")
    cu.body = text
    cu.size = size
    cu.extrude = depth * 0.5
    cu.align_x = "CENTER"
    cu.align_y = "CENTER"
    ob = bpy.data.objects.new(name, cu)
    bpy.context.scene.collection.objects.link(ob)
    ob.rotation_euler = (math.radians(90), 0, 0)
    ob.location = center
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
    me.transform(ob.matrix_world)
    bpy.data.objects.remove(ob, do_unlink=True)
    me.materials.append(m)
    for p in me.polygons:
        p.use_smooth = False
    out = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(out)
    out.parent = parent
    return out


def new_root(name):
    root = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(root)
    return root


# ---------------------------------------------------------------- chapel

def build_chapel():
    root = new_root("GY_Chapel")
    mb = MeshBuilder()
    HX, Y0, Y1, EAVE, RIDGE, T = 3.0, -4.5, 4.5, 4.6, 7.6, 0.5
    # plinth and the walled body (solid, no interior)
    mb.box(-HX - 0.25, HX + 0.25, Y0 - 0.25, Y1 + 0.25, 0.0, 0.45, M_STONE_DARK)
    mb.box(-HX, HX, Y0, Y1, 0.45, EAVE, M_STONE)
    # gables front and back
    for y0, y1 in ((Y0, Y0 + T), (Y1 - T, Y1)):
        mb.solid([(-HX, y0, EAVE), (HX, y0, EAVE), (0, y0, RIDGE)], [(-HX, y1, EAVE), (HX, y1, EAVE), (0, y1, RIDGE)], M_STONE)
    # slate roof: two slabs overhanging the walls
    OV, TH = 0.45, 0.22
    slope = (RIDGE - EAVE) / HX
    for s in (-1, 1):
        x_eave = s * (HX + OV)
        z_eave = EAVE - OV * slope
        pts = lambda yy: [(0, yy, RIDGE + 0.05), (x_eave, yy, z_eave), (x_eave, yy, z_eave + TH), (0, yy, RIDGE + 0.05 + TH)]
        mb.solid(pts(Y0 - 0.4), pts(Y1 + 0.4), M_ROOF)
    mb.box(-0.18, 0.18, Y0 - 0.45, Y1 + 0.45, RIDGE + 0.05, RIDGE + 0.4, M_STONE_DARK)   # ridge cap
    # corner buttresses
    for sx in (-1, 1):
        for sy, y in ((-1, Y0), (1, Y1)):
            mb.solid([(sx * HX - 0.35, y - sy * 0.0, 0.0), (sx * HX + 0.35, y, 0.0), (sx * HX + 0.35, y + sy * 0.75, 0.0), (sx * HX - 0.35, y + sy * 0.75, 0.0)][::1],
                     [(sx * HX - 0.3, y, 3.2), (sx * HX + 0.3, y, 3.2), (sx * HX + 0.3, y + sy * 0.3, 3.2), (sx * HX - 0.3, y + sy * 0.3, 3.2)], M_STONE_DARK)
    # side buttresses between the windows
    for sx in (-1, 1):
        for y in (-1.5, 1.5):
            mb.solid([(sx * HX, y - 0.3, 0.0), (sx * (HX + 0.7), y - 0.3, 0.0), (sx * (HX + 0.7), y + 0.3, 0.0), (sx * HX, y + 0.3, 0.0)],
                     [(sx * HX, y - 0.25, 3.6), (sx * (HX + 0.25), y - 0.25, 3.6), (sx * (HX + 0.25), y + 0.25, 3.6), (sx * HX, y + 0.25, 3.6)], M_STONE_DARK)
    # pointed windows on the sides, glowing green, with stone surrounds
    for sx in (-1, 1):
        for y in (-3.0, 0.0, 3.0):
            win = [(-0.42, 1.6)] + pointed(0.42, 2.7, 0.75, 5) + [(0.42, 1.6)]
            x_face = sx * HX
            mb.solid([(x_face, y + px, z) for px, z in win], [(x_face + sx * 0.03, y + px, z) for px, z in win], M_GLOW)
            mb.box(min(x_face, x_face + sx * 0.18), max(x_face, x_face + sx * 0.18), y - 0.6, y + 0.6, 1.38, 1.55, M_STONE_DARK)
    # round window in the back gable
    rw = [(0.55 * math.cos(2 * math.pi * i / 10), 5.6 + 0.55 * math.sin(2 * math.pi * i / 10)) for i in range(10)]
    mb.solid([(x, Y1, z) for x, z in rw], [(x, Y1 + 0.03, z) for x, z in rw], M_GLOW)
    # front: arched door in a stone surround, steps
    door = [(-0.85, 0.45)] + pointed(0.85, 2.3, 0.9, 6) + [(0.85, 0.45)]
    mb.solid([(x, Y0, z) for x, z in door], [(x, Y0 - 0.04, z) for x, z in door], M_WOOD_DARK)
    outer = pointed(1.15, 2.3, 1.15, 6)
    inner = pointed(0.85, 2.3, 0.9, 6)
    band(mb, outer, inner, Y0 - 0.12, Y0 + 0.01, M_STONE_DARK)
    for s in (-1, 1):
        x0, x1 = (0.85, 1.15) if s > 0 else (-1.15, -0.85)
        mb.box(x0, x1, Y0 - 0.12, Y0 + 0.01, 0.45, 2.3, M_STONE_DARK)
    mb.box(-0.6, 0.6, Y0 - 0.07, Y0 - 0.04, 1.2, 1.28, M_IRON)    # iron straps on the door
    mb.box(-0.6, 0.6, Y0 - 0.07, Y0 - 0.04, 2.0, 2.08, M_IRON)
    mb.box(-1.3, 1.3, Y0 - 1.3, Y0 - 0.25, 0.0, 0.18, M_STONE_DARK)   # steps
    mb.box(-1.15, 1.15, Y0 - 0.9, Y0 - 0.25, 0.18, 0.34, M_STONE_DARK)
    # small round window above the door
    rw2 = [(0.38 * math.cos(2 * math.pi * i / 8), 5.4 + 0.38 * math.sin(2 * math.pi * i / 8)) for i in range(8)]
    mb.solid([(x, Y0, z) for x, z in rw2], [(x, Y0 - 0.03, z) for x, z in rw2], M_GLOW)
    # belfry on the front gable: open stone frame, a bell, pyramid cap and an iron cross
    BY = Y0 + 0.4
    for sx in (-1, 1):
        mb.box(sx * 0.75 - 0.18, sx * 0.75 + 0.18, BY - 0.35, BY + 0.35, RIDGE - 0.4, RIDGE + 1.7, M_STONE)
    mb.box(-0.95, 0.95, BY - 0.45, BY + 0.45, RIDGE + 1.7, RIDGE + 1.95, M_STONE_DARK)
    for i in range(4):
        base = [(-0.95, BY - 0.45), (0.95, BY - 0.45), (0.95, BY + 0.45), (-0.95, BY + 0.45)]
        a, b = base[i], base[(i + 1) % 4]
        mb.face(((a[0], a[1], RIDGE + 1.95), (b[0], b[1], RIDGE + 1.95), (0, BY, RIDGE + 3.0)), M_ROOF, (0, BY, RIDGE + 2.2))
    bell = [(0.05, RIDGE + 1.55), (0.22, RIDGE + 1.45), (0.3, RIDGE + 1.0), (0.42, RIDGE + 0.75), (0.0, RIDGE + 0.75)]
    rings = [[(r * math.cos(2 * math.pi * i / 10), BY + r * math.sin(2 * math.pi * i / 10), z) for i in range(10)] for r, z in bell]
    mb.loft([[(max(p[0], -9), p[1], p[2]) for p in rg] for rg in rings[:-1]], M_IRON)
    cz = RIDGE + 3.0
    mb.box(-0.06, 0.06, BY - 0.06, BY + 0.06, cz - 0.1, cz + 1.1, M_IRON)
    mb.box(-0.35, 0.35, BY - 0.06, BY + 0.06, cz + 0.6, cz + 0.72, M_IRON)
    # cross on the back gable
    mb.box(-0.1, 0.1, Y1 - 0.35, Y1 - 0.15, RIDGE + 0.3, RIDGE + 1.5, M_STONE)
    mb.box(-0.4, 0.4, Y1 - 0.35, Y1 - 0.15, RIDGE + 0.95, RIDGE + 1.15, M_STONE)
    # moss patches along the plinth
    for x, y in ((-HX - 0.26, -2.2), (HX + 0.26, 1.8), (-1.6, Y0 - 0.26), (2.1, Y1 + 0.26)):
        if abs(x) > HX:
            mb.box(x - 0.02, x + 0.02, y - 0.9, y + 0.9, 0.05, 0.4, M_MOSS)
        else:
            mb.box(x - 0.9, x + 0.9, y - 0.02, y + 0.02, 0.05, 0.4, M_MOSS)
    mb.finish("Chapel_Mesh", root)
    return root


# ---------------------------------------------------------------- arch, fence

def build_arch():
    root = new_root("GY_Arch")
    mb = MeshBuilder()
    PX, PW, SPRING, RISE, D = 2.8, 0.45, 3.2, 1.7, 0.5
    for s in (-1, 1):
        x = s * PX
        mb.box(x - PW - 0.12, x + PW + 0.12, -D - 0.12, D + 0.12, 0.0, 0.5, M_STONE_DARK)     # base
        mb.box(x - PW, x + PW, -D, D, 0.5, SPRING + 0.2, M_STONE_DARK)
        mb.box(x - PW - 0.08, x + PW + 0.08, -D - 0.08, D + 0.08, SPRING - 0.05, SPRING + 0.25, M_STONE)   # impost
    inner = pointed(PX - PW, SPRING + 0.2, RISE, 8)
    outer = pointed(PX + PW, SPRING + 0.2, RISE + 0.75, 8)
    band(mb, outer, inner, -D * 0.9, D * 0.9, M_STONE_DARK)
    # keystone, then a stone cross on top
    top = SPRING + 0.2 + RISE + 0.75
    mb.box(-0.32, 0.32, -D, D, top - 0.65, top + 0.05, M_STONE)
    mb.box(-0.1, 0.1, -0.1, 0.1, top + 0.05, top + 1.35, M_STONE)
    mb.box(-0.42, 0.42, -0.1, 0.1, top + 0.8, top + 1.0, M_STONE)
    # iron spikes on the pillar heads
    for s in (-1, 1):
        x = s * PX
        mb.cyl((x, 0), 0.05, SPRING + 0.25, SPRING + 1.0, M_IRON, 6)
        mb.face(((x - 0.12, 0, SPRING + 1.0), (x + 0.12, 0, SPRING + 1.0), (x, 0, SPRING + 1.35)), M_IRON)
        mb.face(((x, -0.12, SPRING + 1.0), (x, 0.12, SPRING + 1.0), (x, 0, SPRING + 1.35)), M_IRON)
    # moss on the bases
    for s in (-1, 1):
        mb.box(s * PX - 0.6, s * PX + 0.6, -D - 0.14, -D - 0.12, 0.05, 0.45, M_MOSS)
    mb.finish("Arch_Mesh", root)
    empty("PillarTop_L", root, (-PX, 0, SPRING + 1.4))
    empty("PillarTop_R", root, (PX, 0, SPRING + 1.4))
    return root


def build_fence():
    root = new_root("GY_Fence")
    mb = MeshBuilder()
    L = 3.0
    mb.box(0.0, L, -0.2, 0.2, 0.0, 0.32, M_STONE_DARK)                      # plinth
    mb.box(-0.25, 0.25, -0.25, 0.25, 0.0, 1.85, M_STONE_DARK)               # post at the start
    mb.box(-0.3, 0.3, -0.3, 0.3, 1.85, 2.0, M_STONE)
    mb.cyl((0, 0), 0.12, 2.0, 2.25, M_STONE, 8)
    for z in (0.5, 1.35):
        mb.box(0.2, L, -0.03, 0.03, z, z + 0.06, M_IRON)
    n = 11
    for i in range(n):
        x = 0.35 + (L - 0.45) * i / (n - 1)
        h = 1.55 + (0.12 if i % 2 == 0 else 0.0)
        mb.box(x - 0.025, x + 0.025, -0.025, 0.025, 0.32, h, M_IRON)
        mb.face(((x - 0.07, 0, h), (x + 0.07, 0, h), (x, 0, h + 0.2)), M_IRON)
        mb.face(((x, -0.07, h), (x, 0.07, h), (x, 0, h + 0.2)), M_IRON)
    mb.finish("Fence_Mesh", root)

    post = new_root("GY_FencePost")
    pb = MeshBuilder()
    pb.box(-0.25, 0.25, -0.25, 0.25, 0.0, 1.85, M_STONE_DARK)
    pb.box(-0.3, 0.3, -0.3, 0.3, 1.85, 2.0, M_STONE)
    pb.cyl((0, 0), 0.12, 2.0, 2.25, M_STONE, 8)
    pb.finish("FencePost_Mesh", post)
    return root, post


# ---------------------------------------------------------------- headstones

def build_tomb_round():
    root = new_root("GY_Tomb_Round")
    mb = MeshBuilder()
    mb.box(-0.55, 0.55, -0.22, 0.22, 0.0, 0.16, M_STONE_DARK)
    slab = [(-0.42, 0.16)] + round_top(0.42, 0.85, 8) + [(0.42, 0.16)]
    mb.prism_xz(slab, -0.1, 0.1, M_STONE)
    rim = round_top(0.42, 0.85, 8)
    rim_in = round_top(0.34, 0.85, 8)
    band(mb, rim, rim_in, -0.12, -0.09, M_STONE_DARK)
    mb.box(-0.43, 0.43, -0.13, 0.13, 0.1, 0.22, M_MOSS)
    mb.finish("TombRound_Mesh", root)
    text_mesh("RIP", 0.26, (0, -0.105, 0.82), root, "TombRound_Text")
    return root


def build_tomb_pointed():
    root = new_root("GY_Tomb_Pointed")
    mb = MeshBuilder()
    mb.box(-0.5, 0.5, -0.24, 0.24, 0.0, 0.18, M_STONE_DARK)
    slab = [(-0.38, 0.18)] + pointed(0.38, 0.95, 0.45, 5) + [(0.38, 0.18)]
    mb.prism_xz(slab, -0.09, 0.09, M_STONE)
    # carved cross above the letters
    mb.box(-0.025, 0.025, -0.11, -0.09, 0.98, 1.3, M_TEXT)
    mb.box(-0.1, 0.1, -0.11, -0.09, 1.16, 1.21, M_TEXT)
    mb.finish("TombPointed_Mesh", root)
    text_mesh("RIP", 0.22, (0, -0.095, 0.66), root, "TombPointed_Text")
    return root


def build_tomb_cross():
    root = new_root("GY_Tomb_Cross")
    mb = MeshBuilder()
    mb.box(-0.5, 0.5, -0.35, 0.35, 0.0, 0.18, M_STONE_DARK)
    mb.box(-0.35, 0.35, -0.25, 0.25, 0.18, 0.36, M_STONE_DARK)
    mb.box(-0.1, 0.1, -0.09, 0.09, 0.36, 1.55, M_STONE)
    mb.box(-0.42, 0.42, -0.09, 0.09, 1.08, 1.27, M_STONE)
    ring_o = [(0.3 * math.cos(2 * math.pi * i / 12), 1.18 + 0.3 * math.sin(2 * math.pi * i / 12)) for i in range(13)]
    ring_i = [(0.22 * math.cos(2 * math.pi * i / 12), 1.18 + 0.22 * math.sin(2 * math.pi * i / 12)) for i in range(13)]
    band(mb, ring_o, ring_i, -0.06, 0.06, M_STONE)
    mb.box(-0.36, 0.36, -0.26, 0.26, 0.3, 0.38, M_MOSS)
    mb.finish("TombCross_Mesh", root)
    return root


def build_tomb_obelisk():
    root = new_root("GY_Tomb_Obelisk")
    mb = MeshBuilder()
    mb.box(-0.55, 0.55, -0.55, 0.55, 0.0, 0.25, M_STONE_DARK)
    mb.box(-0.42, 0.42, -0.42, 0.42, 0.25, 0.75, M_STONE)
    mb.solid([(-0.28, -0.28, 0.75), (0.28, -0.28, 0.75), (0.28, 0.28, 0.75), (-0.28, 0.28, 0.75)],
             [(-0.17, -0.17, 2.1), (0.17, -0.17, 2.1), (0.17, 0.17, 2.1), (-0.17, 0.17, 2.1)], M_STONE)
    for i in range(4):
        base = [(-0.17, -0.17), (0.17, -0.17), (0.17, 0.17), (-0.17, 0.17)]
        a, b = base[i], base[(i + 1) % 4]
        mb.face(((a[0], a[1], 2.1), (b[0], b[1], 2.1), (0, 0, 2.45)), M_STONE, (0, 0, 2.2))
    mb.box(-0.43, 0.43, -0.43, 0.43, 0.2, 0.3, M_MOSS)
    mb.finish("TombObelisk_Mesh", root)
    text_mesh("RIP", 0.2, (0, -0.425, 0.5), root, "TombObelisk_Text")
    return root


def build_wood_cross():
    root = new_root("GY_WoodCross")
    mb = MeshBuilder()
    mb.obox((0.0, 0.0, 0.65), (0.12, 0.09, 1.45), M_WOOD, (0, 3, 0))
    mb.obox((0.0, -0.01, 1.0), (0.7, 0.08, 0.11), M_WOOD, (0, -6, 0))
    mb.obox((0.0, -0.06, 1.0), (0.14, 0.04, 0.14), M_WOOD_DARK, (0, 0, 0))  # lashing
    mb.finish("WoodCross_Mesh", root)
    return root


# ---------------------------------------------------------------- coffins, mound

COFFIN = [(-0.32, -1.0), (0.32, -1.0), (0.45, 0.45), (0.3, 1.0), (-0.3, 1.0), (-0.45, 0.45)]


def coffin_poly(scale=1.0):
    return [(x * scale, y * scale) for x, y in COFFIN]


def build_coffins():
    open_root = new_root("GY_Coffin_Open")
    mb = MeshBuilder()
    outer = coffin_poly(1.0)
    inner = coffin_poly(0.86)
    mb.prism_xy(outer, 0.0, 0.08, M_WOOD_DARK)                             # bottom
    for i in range(len(outer)):                                           # walls
        j = (i + 1) % len(outer)
        q = [outer[i], outer[j], inner[j], inner[i]]
        mb.solid([(x, y, 0.08) for x, y in q], [(x, y, 0.55) for x, y in q], M_WOOD)
    mb.prism_xy(inner, 0.08, 0.14, M_LINING)                              # red lining
    mb.box(-0.2, 0.2, 0.55, 0.85, 0.14, 0.26, M_LINING)                   # pillow
    # a skull on the pillow and a few bones
    sk = [(0.0, 0.25), (0.11, 0.3), (0.13, 0.38), (0.1, 0.46), (0.0, 0.5)]
    rings = [[(0.0 + r * math.cos(2 * math.pi * i / 8), 0.62 + r * math.sin(2 * math.pi * i / 8) * 0.9, z) for i in range(8)] for r, z in [(max(a, 0.001), b) for a, b in sk]]
    mb.loft(rings, M_BONE)
    for (x, y), rot in (((0.05, 0.05), 20), ((-0.08, -0.4), -15), ((0.1, -0.55), 35)):
        mb.obox((x, y, 0.2), (0.07, 0.45, 0.07), M_BONE, (0, 0, rot))
    mb.finish("CoffinOpen_Mesh", open_root)

    lid_root = new_root("GY_Coffin_Lid")
    lb = MeshBuilder()
    lb.prism_xy(coffin_poly(1.04), 0.0, 0.08, M_WOOD)
    lb.box(-0.04, 0.04, -0.75, 0.5, 0.08, 0.11, M_WOOD_DARK)
    lb.box(-0.25, 0.25, 0.15, 0.23, 0.08, 0.11, M_WOOD_DARK)
    lb.finish("CoffinLid_Mesh", lid_root)

    shut = new_root("GY_Coffin_Closed")
    cb = MeshBuilder()
    cb.prism_xy(outer, 0.0, 0.55, M_WOOD)
    cb.prism_xy(coffin_poly(1.04), 0.55, 0.63, M_WOOD_DARK)
    cb.box(-0.04, 0.04, -0.75, 0.5, 0.63, 0.66, M_IRON)
    cb.box(-0.25, 0.25, 0.15, 0.23, 0.63, 0.66, M_IRON)
    cb.finish("CoffinClosed_Mesh", shut)
    return open_root, lid_root, shut


def build_mound():
    root = new_root("GY_Grave_Mound")
    mb = MeshBuilder()
    rings = []
    prof = [(1.0, 0.0), (0.85, 0.18), (0.55, 0.32), (0.0, 0.38)]
    for s, z in prof:
        rg = []
        for i in range(12):
            a = 2 * math.pi * i / 12
            jit = 1.0 + (rng.random() - 0.5) * 0.12
            rg.append((0.6 * s * math.cos(a) * jit, 1.15 * s * math.sin(a) * jit, z))
        rings.append(rg)
    mb.loft(rings, M_DIRT, cap_start=True, cap_end=False)
    mb.finish("Mound_Mesh", root)
    return root


# ---------------------------------------------------------------- dead trees, lantern

def branch(mb, p, d, length, r0, depth, seed):
    rnd = random.Random(seed)
    segs = 4 if depth == 0 else 3
    pts = [Vector(p)]
    dirv = Vector(d).normalized()
    for k in range(segs):
        bend = Vector(((rnd.random() - 0.5) * 0.9, (rnd.random() - 0.5) * 0.9, (rnd.random() - 0.3) * 0.4))
        dirv = (dirv + bend * 0.55).normalized()
        if depth == 0:
            dirv.z = max(dirv.z, 0.55)
            dirv = dirv.normalized()
        pts.append(pts[-1] + dirv * (length / segs))
    for k in range(segs):
        ra = r0 * (1.0 - 0.6 * k / segs)
        rb = r0 * (1.0 - 0.6 * (k + 1) / segs)
        if k == segs - 1 and depth >= 2:
            rb = 0.012
        mb.limb(tuple(pts[k]), tuple(pts[k + 1]), ra, rb, M_BARK, 6 if depth == 0 else 5)
    if depth >= 2:
        return
    kids = 3 if depth == 0 else 2
    for c in range(kids):
        k = segs - 1 - (c % 2) if depth == 0 else segs - 1
        at = pts[max(1, k - c // 2)]
        ang = rnd.random() * 2 * math.pi
        out = Vector((math.cos(ang), math.sin(ang), 0.5 + rnd.random() * 0.6))
        branch(mb, tuple(at), tuple(out), length * (0.55 + rnd.random() * 0.2), r0 * 0.45, depth + 1, seed * 7 + c + 1)


def build_dead_tree(name, seed, height):
    root = new_root(name)
    mb = MeshBuilder()
    # flared roots
    for i in range(5):
        a = 2 * math.pi * i / 5 + seed
        mb.limb((0, 0, 0.35), (1.0 * math.cos(a), 1.0 * math.sin(a), -0.05), 0.2, 0.05, M_BARK, 5)
    branch(mb, (0, 0, 0), (0.1, 0.05, 1), height, 0.36, 0, seed)
    mb.finish(name + "_Mesh", root)
    return root


def build_lantern_post():
    root = new_root("GY_LanternPost")
    mb = MeshBuilder()
    mb.obox((0, 0, 1.25), (0.16, 0.16, 2.5), M_WOOD_DARK, (2, -3, 0))
    mb.obox((0.0, -0.4, 2.42), (0.1, 0.9, 0.1), M_WOOD_DARK, (0, 0, 0))
    mb.box(-0.015, 0.015, -0.8, -0.77, 1.95, 2.37, M_IRON)
    # lantern: iron cage with green glass
    mb.box(-0.16, 0.16, -0.95, -0.63, 1.48, 1.52, M_IRON)
    mb.box(-0.12, 0.12, -0.91, -0.67, 1.52, 1.86, M_GLOW)
    mb.box(-0.16, 0.16, -0.95, -0.63, 1.86, 1.9, M_IRON)
    mb.face(((-0.16, -0.95, 1.9), (0.16, -0.95, 1.9), (0, -0.79, 2.05)), M_IRON, (0, -0.79, 1.95))
    mb.face(((0.16, -0.95, 1.9), (0.16, -0.63, 1.9), (0, -0.79, 2.05)), M_IRON, (0, -0.79, 1.95))
    mb.face(((0.16, -0.63, 1.9), (-0.16, -0.63, 1.9), (0, -0.79, 2.05)), M_IRON, (0, -0.79, 1.95))
    mb.face(((-0.16, -0.63, 1.9), (-0.16, -0.95, 1.9), (0, -0.79, 2.05)), M_IRON, (0, -0.79, 1.95))
    mb.finish("LanternPost_Mesh", root)
    empty("Light_Point", root, (0, -0.79, 1.7))
    return root


# ---------------------------------------------------------------- build, preview, export

def triangulate(root):
    for ob in [root] + list(root.children_recursive):
        if ob.type == "MESH" and not any(m.type == "TRIANGULATE" for m in ob.modifiers):
            ob.modifiers.new("Tri", "TRIANGULATE")


def preview(objs, path, cam_loc, look, lens=35):
    scn = bpy.context.scene
    keep = set()
    for o in objs:
        keep.add(o)
        keep.update(o.children_recursive)
    for ob in scn.objects:
        if ob.type in ("MESH", "EMPTY"):
            ob.hide_render = ob not in keep
    cam = bpy.data.objects.get("PreviewCam")
    if cam is None:
        cam = bpy.data.objects.new("PreviewCam", bpy.data.cameras.new("PreviewCam"))
        scn.collection.objects.link(cam)
    cam.data.lens = lens
    cam.location = cam_loc
    cam.rotation_euler = (Vector(look) - Vector(cam_loc)).to_track_quat("-Z", "Y").to_euler()
    scn.camera = cam
    if bpy.data.objects.get("PreviewSun") is None:
        sun = bpy.data.objects.new("PreviewSun", bpy.data.lights.new("PreviewSun", "SUN"))
        sun.data.energy = 3.0
        sun.rotation_euler = (math.radians(50), 0, math.radians(-30))
        scn.collection.objects.link(sun)
    scn.render.engine = "BLENDER_EEVEE" if "BLENDER_EEVEE" in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items] else "BLENDER_WORKBENCH"
    scn.render.resolution_x, scn.render.resolution_y = 1400, 800
    scn.render.filepath = path
    world = scn.world or bpy.data.worlds.new("World")
    scn.world = world
    world.color = (0.3, 0.32, 0.34)
    bpy.ops.render.render(write_still=True)


clear_scene()
models = {}
models["GY_Chapel"] = build_chapel()
models["GY_Arch"] = build_arch()
fence, post = build_fence()
models["GY_Fence"] = fence
models["GY_FencePost"] = post
models["GY_Tomb_Round"] = build_tomb_round()
models["GY_Tomb_Pointed"] = build_tomb_pointed()
models["GY_Tomb_Cross"] = build_tomb_cross()
models["GY_Tomb_Obelisk"] = build_tomb_obelisk()
models["GY_WoodCross"] = build_wood_cross()
co, cl, cc = build_coffins()
models["GY_Coffin_Open"] = co
models["GY_Coffin_Lid"] = cl
models["GY_Coffin_Closed"] = cc
models["GY_Grave_Mound"] = build_mound()
models["GY_DeadTree_A"] = build_dead_tree("GY_DeadTree_A", 3, 6.5)
models["GY_DeadTree_B"] = build_dead_tree("GY_DeadTree_B", 11, 5.2)
models["GY_LanternPost"] = build_lantern_post()

# Lay them out in a row for the preview and the .blend
layout = ["GY_Chapel", "GY_Arch", "GY_Fence", "GY_FencePost", "GY_Tomb_Round", "GY_Tomb_Pointed", "GY_Tomb_Cross", "GY_Tomb_Obelisk",
          "GY_WoodCross", "GY_Coffin_Open", "GY_Coffin_Lid", "GY_Coffin_Closed", "GY_Grave_Mound", "GY_DeadTree_A", "GY_DeadTree_B", "GY_LanternPost"]
spots = {"GY_Chapel": (-12, 6), "GY_Arch": (0, 6), "GY_Fence": (4, 6), "GY_FencePost": (8.5, 6), "GY_Tomb_Round": (-3, -2), "GY_Tomb_Pointed": (-1.5, -2),
         "GY_Tomb_Cross": (0, -2), "GY_Tomb_Obelisk": (1.6, -2), "GY_WoodCross": (3, -2), "GY_Coffin_Open": (4.5, -2), "GY_Coffin_Lid": (6, -2),
         "GY_Coffin_Closed": (7.5, -2), "GY_Grave_Mound": (9, -2), "GY_DeadTree_A": (13, 4), "GY_DeadTree_B": (17, 4), "GY_LanternPost": (11, -2)}
for name in layout:
    triangulate(models[name])
    models[name].location = (spots[name][0], spots[name][1], 0)

if bpy.app.background:
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "Graveyard.blend"))
    for name in layout:
        root = models[name]
        keep = root.location.copy()
        root.location = (0, 0, 0)
        bpy.context.view_layer.update()
        export_fbx(root, os.path.join(OUT_DIR, name + ".fbx"))
        root.location = keep
    shots = os.environ.get("GRAVEYARD_PREVIEW_DIR")
    if shots:
        bpy.context.view_layer.update()
        allroots = [models[n] for n in layout]
        preview(allroots, os.path.join(shots, "gy_all.png"), (3, -22, 9), (3, 2, 2), 30)
        preview([models["GY_Chapel"], models["GY_Arch"]], os.path.join(shots, "gy_chapel.png"), (-4, -12, 5), (-7, 5, 3.5), 35)
        preview([models[n] for n in layout[4:13] + ["GY_LanternPost"]], os.path.join(shots, "gy_small.png"), (3, -8, 2.2), (3, -2, 0.6), 35)
