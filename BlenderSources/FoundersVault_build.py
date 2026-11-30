# Builds the Founder's Vault props for Castle of Dice (Vili 2026-11-30): the five chalices of the Founder's Chalice
# puzzle, the Great Seal floor ring and the stair head in the Great Hall that leads down to the vault.
#
# Run inside the open Blender through MCP:  exec(open(r"<this file>").read())
# It builds everything in its own scene "FoundersVault_Build", exports the FBX files and then deletes that scene,
# so the file that is open in Blender is left as it was (nothing is saved).
#
# Blender is Z-up; Unity turns the models so +Y in Blender points along -Z. Units are metres at game scale (the
# heroes stand about 2.5 m), so a chalice is about 0.4 m tall. Origins sit on the base.
#   Chalice_ruby_gold      gold cup with rubies, spotless
#   Chalice_silver_lion    silver goblet with a gold lion crest plate
#   Chalice_crystal_wine   crystal wine glass with still crimson liquid
#   Chalice_black_iron     heavy dented iron tankard with rune bands
#   Chalice_clay_mug       cracked clay mug of plain water
#   Great_Seal             round rune ring set in the floor (8 m across), runs across the vault threshold
#   Vault_Stair_Head       a stone stair head standing against the hall wall: arch, cheek walls and steps down
#                          into darkness (the floor is never cut; the steps sink into a black well)
# Material names map to Unity materials in FoundersVaultSetup (CastleOfDice/Village Triplanar).
import bpy, bmesh, math, os, random
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"D:\Unity\castle-marshfix\BlenderSources"
OUT_DIR = os.path.join(HERE, "..", "Assets", "Models", "FoundersVault")
SCENE_NAME = "FoundersVault_Build"
random.seed(1130)


def mat(name, rgb, rough=0.8, metal=0.0, emit=None):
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


M_GOLD = mat("FV_Gold", (0.86, 0.66, 0.22), 0.35, 1.0)
M_RUBY = mat("FV_Ruby", (0.62, 0.04, 0.08), 0.2)
M_SILVER = mat("FV_Silver", (0.74, 0.76, 0.80), 0.3, 1.0)
M_GLASS = mat("FV_Glass", (0.78, 0.86, 0.90), 0.05)
M_CRIMSON = mat("FV_Crimson", (0.75, 0.05, 0.08), 0.1, 0.0, (0.9, 0.08, 0.1))
M_IRON = mat("FV_Iron", (0.12, 0.12, 0.13), 0.6, 0.8)
M_RUNE = mat("FV_RuneGlow", (0.95, 0.42, 0.10), 0.5, 0.0, (1.0, 0.45, 0.1))
M_CLAY = mat("FV_Clay", (0.62, 0.42, 0.28), 0.95)
M_WATER = mat("FV_Water", (0.55, 0.72, 0.80), 0.05)
M_SEAL = mat("FV_SealStone", (0.48, 0.46, 0.44), 0.9)
M_SEAL_RUNE = mat("FV_SealRune", (0.55, 0.78, 0.95), 0.4, 0.0, (0.45, 0.75, 1.0))
M_WALL = mat("FV_HallWall", (0.45, 0.40, 0.30))
M_STONE = mat("FV_DoorStone", (0.70, 0.66, 0.57))
M_TRIM = mat("FV_DoorStoneTrim", (0.58, 0.55, 0.48))
M_STEP = mat("FV_StairStone", (0.52, 0.50, 0.47))
M_VOID = mat("FV_Void", (0.035, 0.03, 0.03), 1.0)


class MB:
    """Collects faces into one bmesh with a material list."""

    def __init__(self):
        self.bm = bmesh.new()
        self.mats = []

    def mi(self, m):
        if m not in self.mats:
            self.mats.append(m)
        return self.mats.index(m)

    def lathe(self, profile, m, segs=12, jitter=0.0, cap_top=False, cap_bottom=True, z0=0.0):
        """Revolves (r, z) points around Z. Profile runs bottom to top."""
        idx = self.mi(m)
        rings = []
        for r, z in profile:
            ring = []
            for s in range(segs):
                a = 2 * math.pi * s / segs
                rr = r * (1 + random.uniform(-jitter, jitter)) if r > 0 else 0
                ring.append(self.bm.verts.new((rr * math.cos(a), rr * math.sin(a), z + z0)))
            rings.append(ring)
        for i in range(len(rings) - 1):
            for s in range(segs):
                a, b = rings[i][s], rings[i][(s + 1) % segs]
                c, d = rings[i + 1][(s + 1) % segs], rings[i + 1][s]
                f = self.bm.faces.new((a, b, c, d))
                f.material_index = idx
                f.smooth = True
        if cap_bottom:
            f = self.bm.faces.new(list(reversed(rings[0])))
            f.material_index = idx
        if cap_top:
            f = self.bm.faces.new(rings[-1])
            f.material_index = idx

    def disc(self, r, z, m, segs=12, flip=False):
        idx = self.mi(m)
        vs = [self.bm.verts.new((r * math.cos(2 * math.pi * s / segs), r * math.sin(2 * math.pi * s / segs), z)) for s in range(segs)]
        f = self.bm.faces.new(list(reversed(vs)) if flip else vs)
        f.material_index = idx

    def box(self, center, size, m, rot_z=0.0):
        idx = self.mi(m)
        cx, cy, cz = center
        hx, hy, hz = size[0] / 2, size[1] / 2, size[2] / 2
        rot = Matrix.Rotation(rot_z, 3, 'Z')
        corners = [Vector((x, y, z)) for z in (-hz, hz) for y in (-hy, hy) for x in (-hx, hx)]
        vs = [self.bm.verts.new(rot @ c + Vector((cx, cy, cz))) for c in corners]
        for q in ((0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)):
            f = self.bm.faces.new([vs[i] for i in q])
            f.material_index = idx

    def ico(self, center, r, m, subdiv=1):
        idx = self.mi(m)
        ret = bmesh.ops.create_icosphere(self.bm, subdivisions=subdiv, radius=r)
        bmesh.ops.translate(self.bm, verts=ret["verts"], vec=Vector(center))
        for f in {f for v in ret["verts"] for f in v.link_faces}:
            f.material_index = idx

    def torus_arc(self, center, major, minor, m, a0, a1, segs=8, rsegs=6, axis='Y'):
        """A handle: a torus arc in the XZ plane (axis Y) centred at center."""
        idx = self.mi(m)
        rings = []
        for i in range(segs + 1):
            a = a0 + (a1 - a0) * i / segs
            cx = major * math.cos(a)
            cz = major * math.sin(a)
            ring = []
            for j in range(rsegs):
                b = 2 * math.pi * j / rsegs
                ox = math.cos(a) * minor * math.cos(b)
                oz = math.sin(a) * minor * math.cos(b)
                oy = minor * math.sin(b)
                ring.append(self.bm.verts.new((center[0] + cx + ox, center[1] + oy, center[2] + cz + oz)))
            rings.append(ring)
        for i in range(segs):
            for j in range(rsegs):
                f = self.bm.faces.new((rings[i][j], rings[i][(j + 1) % rsegs], rings[i + 1][(j + 1) % rsegs], rings[i + 1][j]))
                f.material_index = idx
                f.smooth = True

    def to_object(self, name, coll):
        bmesh.ops.remove_doubles(self.bm, verts=self.bm.verts, dist=0.0005)
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        me = bpy.data.meshes.new(name)
        self.bm.to_mesh(me)
        self.bm.free()
        for m in self.mats:
            me.materials.append(m)
        ob = bpy.data.objects.new(name, me)
        coll.objects.link(ob)
        return ob


# ---------------------------------------------------------------- chalices (about 0.4 m tall)

def ruby_gold(coll):
    b = MB()
    # foot, stem with a knop, wide bowl, inner bowl
    b.lathe([(0.13, 0.0), (0.13, 0.02), (0.09, 0.04), (0.035, 0.08), (0.035, 0.15), (0.06, 0.17), (0.035, 0.19),
             (0.04, 0.22), (0.12, 0.27), (0.16, 0.34), (0.17, 0.40), (0.155, 0.40), (0.14, 0.34), (0.10, 0.28), (0.0, 0.25)],
            M_GOLD, segs=14)
    for s in range(6):
        a = 2 * math.pi * s / 6
        b.ico((0.162 * math.cos(a), 0.162 * math.sin(a), 0.345), 0.022, M_RUBY)
    return b.to_object("Chalice_ruby_gold", coll)


def silver_lion(coll):
    b = MB()
    b.lathe([(0.12, 0.0), (0.12, 0.02), (0.05, 0.05), (0.03, 0.10), (0.03, 0.17), (0.11, 0.21), (0.12, 0.40),
             (0.105, 0.40), (0.10, 0.22), (0.0, 0.20)], M_SILVER, segs=14)
    # lion crest: a gold shield plate with a raised mane disc on the -Y (front) side
    b.box((0.0, -0.118, 0.31), (0.09, 0.012, 0.11), M_GOLD)
    b.ico((0.0, -0.128, 0.32), 0.03, M_GOLD)
    b.box((0.0, -0.13, 0.285), (0.04, 0.01, 0.025), M_GOLD)
    return b.to_object("Chalice_silver_lion", coll)


def crystal_wine(coll):
    b = MB()
    b.lathe([(0.11, 0.0), (0.11, 0.01), (0.02, 0.02), (0.012, 0.05), (0.012, 0.20), (0.05, 0.22), (0.11, 0.29),
             (0.12, 0.36), (0.10, 0.42), (0.093, 0.42), (0.11, 0.36), (0.10, 0.29), (0.0, 0.23)], M_GLASS, segs=14)
    # the crimson liquid: a solid that fills the bowl almost to the rim, its flat top never ripples
    b.lathe([(0.0, 0.235), (0.095, 0.29), (0.112, 0.34), (0.106, 0.385)], M_CRIMSON, segs=14, cap_top=True, cap_bottom=False)
    return b.to_object("Chalice_crystal_wine", coll)


def black_iron(coll):
    b = MB()
    b.lathe([(0.12, 0.0), (0.125, 0.02), (0.115, 0.05), (0.115, 0.30), (0.125, 0.33), (0.125, 0.35), (0.11, 0.35),
             (0.105, 0.33), (0.105, 0.04), (0.0, 0.04)], M_IRON, segs=10, jitter=0.06)
    # two rune bands: thin glowing rings with small rune blocks
    for z in (0.10, 0.25):
        b.lathe([(0.121, z - 0.012), (0.121, z + 0.012)], M_RUNE, segs=10, cap_bottom=False)
        for s in range(5):
            a = 2 * math.pi * s / 5 + z * 7
            b.box((0.124 * math.cos(a), 0.124 * math.sin(a), z), (0.02, 0.02, 0.035), M_RUNE, rot_z=a)
    b.torus_arc((0.0, 0.0, 0.18), 0.17, 0.022, M_IRON, -1.1, 1.1)
    return b.to_object("Chalice_black_iron", coll)


def clay_mug(coll):
    b = MB()
    b.lathe([(0.10, 0.0), (0.11, 0.02), (0.115, 0.12), (0.11, 0.24), (0.115, 0.26), (0.10, 0.26), (0.095, 0.24),
             (0.10, 0.03), (0.0, 0.03)], M_CLAY, segs=9, jitter=0.07)
    # a chipped rim notch and a crack (dark sliver)
    b.box((0.10, 0.03, 0.245), (0.03, 0.035, 0.03), M_CLAY, rot_z=0.3)
    b.box((-0.112, 0.0, 0.15), (0.006, 0.012, 0.16), M_IRON, rot_z=0.0)
    b.disc(0.098, 0.22, M_WATER, segs=9)
    b.torus_arc((0.0, 0.0, 0.135), 0.15, 0.022, M_CLAY, -0.9, 0.9, segs=6)
    return b.to_object("Chalice_clay_mug", coll)


# ---------------------------------------------------------------- the Great Seal (floor ring, 8 m across)

def great_seal(coll):
    b = MB()
    r_out, r_in, h = 4.0, 3.4, 0.04
    b.lathe([(r_in, 0.0), (r_out, 0.0), (r_out, h), (r_in, h), (r_in, 0.0)], M_SEAL, segs=40, cap_bottom=False)
    for s in range(16):
        a = 2 * math.pi * s / 16
        rr = (r_out + r_in) / 2
        b.box((rr * math.cos(a), rr * math.sin(a), h + 0.005), (0.14, 0.32, 0.012), M_SEAL_RUNE, rot_z=a)
        b.box((rr * math.cos(a + 0.09), rr * math.sin(a + 0.09), h + 0.005), (0.22, 0.06, 0.012), M_SEAL_RUNE, rot_z=a)
    # the founder's sign in the middle: a square within a circle
    b.lathe([(0.9, 0.0), (1.1, 0.0), (1.1, h), (0.9, h), (0.9, 0.0)], M_SEAL_RUNE, segs=24, cap_bottom=False)
    b.box((0.0, 0.0, h / 2), (0.9, 0.9, h), M_SEAL, rot_z=math.pi / 4)
    return b.to_object("Great_Seal", coll)


# ---------------------------------------------------------------- the stair head in the Great Hall
# Stands against the wall (wall face at y = 0, the hall toward -Y), 6 m wide, 6.5 m tall, 5 m deep into the hall.
# Steps run from the opening down into a black well that ends below the floor; the hall floor is not cut, so the
# well is drawn as a black box sunk into a raised stone curb.

def stair_head(coll):
    b = MB()
    W, D, H = 6.0, 5.0, 6.5
    open_hw, spring = 1.5, 3.0
    # back wall slab against the hall wall
    b.box((0.0, 0.25, H / 2), (W, 0.5, H), M_WALL)
    # cheek walls
    for x in (-W / 2 + 0.4, W / 2 - 0.4):
        b.box((x, -D / 2 + 0.5, 2.4), (0.8, D - 0.5, 4.8), M_STONE)
    # front arch: piers and a voussoir arch
    for x in (-open_hw - 0.45, open_hw + 0.45):
        b.box((x, -D + 0.45, spring / 2), (0.9, 0.9, spring), M_TRIM)
    steps = 9
    for i in range(steps + 1):
        a0 = math.pi * i / steps
        x = math.cos(a0) * (open_hw + 0.45)
        z = spring + math.sin(a0) * (open_hw + 0.45)
        b.box((x, -D + 0.45, z), (0.55, 0.9, 0.55), M_TRIM, rot_z=0.0)
    # lintel block over the arch and a roof slab
    b.box((0.0, -D + 0.45, spring + open_hw + 1.1), (W, 0.9, 0.9), M_STONE)
    b.box((0.0, -D / 2 + 0.25, 5.0), (W, D, 0.4), M_STONE)
    # curb around the well, and the black well
    b.box((0.0, -D / 2 + 0.25, 0.1), (2 * open_hw + 0.6, D - 1.6, 0.2), M_TRIM)
    b.box((0.0, -D / 2 + 0.4, -0.6), (2 * open_hw, D - 2.0, 1.25), M_VOID)
    # steps going down from the arch toward the wall
    n, run, rise = 7, (D - 2.2) / 7, 0.22
    for i in range(n):
        y = -D + 1.3 + run * (i + 0.5)
        top = 0.2 - rise * i
        b.box((0.0, y, top - 0.15), (2 * open_hw - 0.1, run, 0.3), M_STEP)
    return b.to_object("Vault_Stair_Head", coll)


def export(ob, name):
    os.makedirs(OUT_DIR, exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT_DIR, name + ".fbx"), use_selection=True,
                             apply_scale_options='FBX_SCALE_NONE', axis_forward='-Z', axis_up='Y',
                             object_types={'MESH', 'EMPTY'}, mesh_smooth_type='FACE', bake_space_transform=True)
    return os.path.join(OUT_DIR, name + ".fbx")


def tri_count(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def build():
    previous = bpy.context.window.scene
    scene = bpy.data.scenes.new(SCENE_NAME)
    bpy.context.window.scene = scene
    report = {}
    try:
        coll = scene.collection
        for fn in (ruby_gold, silver_lion, crystal_wine, black_iron, clay_mug, great_seal, stair_head):
            ob = fn(coll)
            report[ob.name] = tri_count(ob)
            export(ob, ob.name)
    finally:
        objs = list(scene.objects)
        meshes = [o.data for o in objs]
        bpy.context.window.scene = previous
        for o in objs:
            bpy.data.objects.remove(o, do_unlink=True)
        for me in meshes:
            if me.users == 0:
                bpy.data.meshes.remove(me)
        bpy.data.scenes.remove(scene)
        for m in list(bpy.data.materials):
            if m.name.startswith("FV_") and m.users == 0:
                bpy.data.materials.remove(m)
    return report


result = build()
print(result)
