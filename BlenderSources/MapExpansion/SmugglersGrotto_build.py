# Builds the Smugglers' Grotto props for Castle of Dice (map expansion v2, 2026-12-03).
#
# Headless only:
#   blender.exe -b --factory-startup --python BlenderSources/MapExpansion/SmugglersGrotto_build.py -- [--render]
# Exports one FBX per prop to Assets/Models/MapExpansion/SmugglersGrotto and (with --render) preview renders to
# D:\Unity\_shots\2026-12-03_map-expansion\SmugglersGrotto\blender.
#
# Blender is Z-up. Props are authored with their FRONT toward -Y, which is +Z in Unity (Unity x = -Blender x).
# Units are metres at game scale (the heroes stand about 2.5 m). Low poly, flat shaded; material names map to
# CastleOfDice/Village Triplanar materials in SmugglersGrottoSetup.
#   SG_Wreck            small sloop run aground, listing, mast with crow's nest (origin = mast foot at the waterline)
#   SG_Rowboat          the smugglers' rowboat with oars and a stern lantern (origin = centre at the waterline)
#   SG_Cannon_Carriage  truck carriage of the long nine (origin on the ground under the trunnions, pivot 1.05 m up)
#   SG_Cannon_Barrel    the gun barrel, origin at the trunnions, muzzle at 2.05 m toward the front
#   SG_Shack            smugglers' lean-to on stilts with a net on its wall
#   SG_Jetty            plank jetty, 12 m, runs from the origin toward the front; deck top 0.25 m
#   SG_Mooring_Post     the leaning mooring post (origin at the waterline)
#   SG_SeaWall_A..D     collapsed masonry pieces that close the inner cave
#   SG_Cliff_Mouth      rock face with a dark cave mouth (marsh entrance and the grotto's way out)
#   SG_Wall_A..C        tall cave wall chunks
#   SG_Islet            the rock in the middle of the lagoon
#   SG_Stalagmite_A/B   floor spikes
#   SG_Net_Rack         drying rack with a fishing net
import bpy, bmesh, math, os, random, sys
from mathutils import Vector, Matrix, Euler

HERE = os.path.dirname(os.path.abspath(__file__))
OUT_DIR = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "Models", "MapExpansion", "SmugglersGrotto"))
SHOT_DIR = r"D:\Unity\_shots\2026-12-03_map-expansion\SmugglersGrotto\blender"
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
RENDER = "--render" in ARGS
rnd = random.Random(1203)


def mat(name, rgb, rough=0.85, emit=None):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*rgb, 1)
    bsdf.inputs["Roughness"].default_value = rough
    if emit is not None:
        bsdf.inputs["Emission Color"].default_value = (*emit, 1)
        bsdf.inputs["Emission Strength"].default_value = 3.0
    m.diffuse_color = (*rgb, 1)
    return m


ROCK = mat("SG_Rock", (0.36, 0.37, 0.40))
ROCK_DARK = mat("SG_RockDark", (0.24, 0.25, 0.29))
ROCK_WET = mat("SG_RockWet", (0.20, 0.27, 0.27))
STONE = mat("SG_Stone", (0.52, 0.50, 0.46))
STONE_MOSS = mat("SG_StoneMoss", (0.34, 0.42, 0.30))
WOOD = mat("SG_Wood", (0.52, 0.38, 0.23))
WOOD_DARK = mat("SG_WoodDark", (0.30, 0.21, 0.14))
WOOD_GREY = mat("SG_WoodGrey", (0.47, 0.44, 0.39))
HULL_WET = mat("SG_HullWet", (0.17, 0.25, 0.20))
IRON = mat("SG_Iron", (0.16, 0.16, 0.18), 0.5)
RUST = mat("SG_Rust", (0.42, 0.24, 0.14))
ROPE = mat("SG_Rope", (0.62, 0.52, 0.33))
SAIL = mat("SG_Sail", (0.70, 0.66, 0.54))
RED = mat("SG_ClothRed", (0.62, 0.12, 0.10))
NET = mat("SG_Net", (0.40, 0.36, 0.26))
FLOAT = mat("SG_Float", (0.80, 0.42, 0.16))
GLOW = mat("SG_LampGlow", (1.0, 0.72, 0.35), 0.5, (1.0, 0.65, 0.3))
VOID = mat("SG_Void", (0.02, 0.02, 0.025), 1.0)


class MB:
    """Collects closed solids into one bmesh with a material list."""

    def __init__(self):
        self.bm = bmesh.new()
        self.mats = []

    def mi(self, m):
        if m not in self.mats:
            self.mats.append(m)
        return self.mats.index(m)

    def _paint(self, verts, m):
        idx = self.mi(m)
        faces = set()
        for v in verts:
            for f in v.link_faces:
                faces.add(f)
        for f in faces:
            f.material_index = idx
        return list(faces)

    def box(self, c, size, m, rot=(0, 0, 0), jit=0.0):
        mx = Matrix.Translation(Vector(c)) @ Euler(rot).to_matrix().to_4x4() @ Matrix.Diagonal((size[0], size[1], size[2], 1))
        res = bmesh.ops.create_cube(self.bm, size=1.0, matrix=mx)
        if jit > 0:
            for v in res["verts"]:
                v.co += Vector((rnd.uniform(-jit, jit), rnd.uniform(-jit, jit), rnd.uniform(-jit, jit)))
        self._paint(res["verts"], m)
        return res["verts"]

    def cyl(self, p0, p1, r0, r1, m, segs=8):
        p0, p1 = Vector(p0), Vector(p1)
        d = p1 - p0
        mx = Matrix.Translation((p0 + p1) / 2) @ d.to_track_quat('Z', 'Y').to_matrix().to_4x4()
        res = bmesh.ops.create_cone(self.bm, cap_ends=True, cap_tris=False, segments=segs, radius1=max(r0, 0.001),
                                    radius2=max(r1, 0.001), depth=d.length, matrix=mx)
        self._paint(res["verts"], m)
        return res["verts"]

    def rock(self, c, size, m, rough=0.14, cuts=2, rot=None, seed=None):
        r = random.Random(seed) if seed is not None else rnd
        tmp = bmesh.new()
        bmesh.ops.create_cube(tmp, size=2.0)
        bmesh.ops.subdivide_edges(tmp, edges=tmp.edges[:], cuts=cuts, use_grid_fill=True)
        for v in tmp.verts:
            n = v.co.normalized()
            v.co = v.co.lerp(n * 1.15, 0.6)
            v.co += Vector((r.uniform(-1, 1), r.uniform(-1, 1), r.uniform(-1, 1))) * rough
        e = rot if rot is not None else (r.uniform(-0.25, 0.25), r.uniform(-0.25, 0.25), r.uniform(0, 6.28))
        mx = Matrix.Translation(Vector(c)) @ Euler(e).to_matrix().to_4x4() @ Matrix.Diagonal((size[0] / 2, size[1] / 2, size[2] / 2, 1))
        bmesh.ops.transform(tmp, matrix=mx, verts=tmp.verts[:])
        me = bpy.data.meshes.new("tmp")
        tmp.to_mesh(me)
        tmp.free()
        n0 = len(self.bm.verts)
        self.bm.from_mesh(me)
        bpy.data.meshes.remove(me)
        self.bm.verts.ensure_lookup_table()
        new = self.bm.verts[n0:]
        self._paint(new, m)
        return new

    def lathe(self, profile, m, segs=10, axis='Z', origin=(0, 0, 0), cap_mats=None):
        """Revolves (r, d) points; d runs along the axis ('Z' up or 'Y-' = toward the front). Closed with end caps."""
        idx = self.mi(m)
        o = Vector(origin)
        rings = []
        for r, d in profile:
            ring = []
            for s in range(segs):
                a = 2 * math.pi * s / segs
                if axis == 'Z':
                    p = Vector((r * math.cos(a), r * math.sin(a), d))
                else:
                    p = Vector((r * math.cos(a), -d, r * math.sin(a)))
                ring.append(self.bm.verts.new(o + p))
            rings.append(ring)
        faces = []
        for i in range(len(rings) - 1):
            a, b = rings[i], rings[i + 1]
            for s in range(segs):
                t = (s + 1) % segs
                f = self.bm.faces.new((a[s], a[t], b[t], b[s]))
                f.material_index = idx
                faces.append(f)
        for k, ring in ((0, rings[0]), (1, rings[-1])):
            f = self.bm.faces.new(ring)
            f.material_index = self.mi(cap_mats[k]) if cap_mats and cap_mats[k] else idx
            faces.append(f)
        return faces

    def shell(self, stations, m, inner=0.88, lift=0.1):
        """A thick open hull: stations are lists of (x, y, z) from the port gunwale over the keel to starboard."""
        idx = self.mi(m)
        outs, ins = [], []
        for st in stations:
            cx = sum(p[0] for p in st) / len(st)
            top = max(p[2] for p in st)
            o = [self.bm.verts.new(p) for p in st]
            i = []
            for p in st:
                z = p[2] if p[2] >= top - 1e-4 else p[2] + lift * (1 - (p[2] - min(q[2] for q in st)) / max(0.01, top - min(q[2] for q in st)) * 0.6)
                i.append(self.bm.verts.new((cx + (p[0] - cx) * inner, p[1], min(z, top))))
            outs.append(o)
            ins.append(i)
        n = len(stations[0])
        faces = []
        for a in range(len(stations) - 1):
            for k in range(n - 1):
                faces.append(self.bm.faces.new((outs[a][k], outs[a][k + 1], outs[a + 1][k + 1], outs[a + 1][k])))
                faces.append(self.bm.faces.new((ins[a][k], ins[a + 1][k], ins[a + 1][k + 1], ins[a][k + 1])))
            for k in (0, n - 1):
                faces.append(self.bm.faces.new((outs[a][k], outs[a + 1][k], ins[a + 1][k], ins[a][k])))
        for a in (0, len(stations) - 1):
            for k in range(n - 1):
                faces.append(self.bm.faces.new((outs[a][k], ins[a][k], ins[a][k + 1], outs[a][k + 1])))
        for f in faces:
            f.material_index = idx
        return faces

    def net(self, o, u, v, nu, nv, m, t=0.035):
        """A diamond lattice net spanning o + s*u + t*v."""
        o, u, v = Vector(o), Vector(u), Vector(v)
        for sign in (1, -1):
            for k in range(-nv, nu + 1):
                a0, b0 = (k, 0) if sign > 0 else (k + nv, 0)
                a1, b1 = (k + nv, nv) if sign > 0 else (k, nv)
                # clip to 0..nu
                pts = []
                for (a, b) in ((a0, b0), (a1, b1)):
                    pts.append([a, b])
                (xa, ya), (xb, yb) = pts
                dx = xb - xa
                lo, hi = 0.0, 1.0
                if dx != 0:
                    t0, t1 = (0 - xa) / dx, (nu - xa) / dx
                    lo, hi = max(lo, min(t0, t1)), min(hi, max(t0, t1))
                if hi - lo < 0.05:
                    continue
                pa = o + u * ((xa + dx * lo) / nu) + v * ((ya + (yb - ya) * lo) / nv)
                pb = o + u * ((xa + dx * hi) / nu) + v * ((ya + (yb - ya) * hi) / nv)
                self.cyl(pa, pb, t, t, m, segs=3)

    def transform(self, mx):
        bmesh.ops.transform(self.bm, matrix=mx, verts=self.bm.verts[:])

    def to_object(self, name, coll):
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces[:])
        me = bpy.data.meshes.new(name)
        self.bm.to_mesh(me)
        self.bm.free()
        for m in self.mats:
            me.materials.append(m)
        for p in me.polygons:
            p.use_smooth = False
        ob = bpy.data.objects.new(name, me)
        coll.objects.link(ob)
        return ob


def lerp(a, b, t):
    return a + (b - a) * t


def interp(table, t):
    """Piecewise-linear lookup in [(t, value), ...]."""
    for i in range(len(table) - 1):
        (t0, v0), (t1, v1) = table[i], table[i + 1]
        if t <= t1:
            k = 0 if t1 == t0 else (t - t0) / (t1 - t0)
            return lerp(v0, v1, max(0.0, min(1.0, k)))
    return table[-1][1]


def hull_stations(length, beam_table, keel_table, sheer_table, count, y_bow):
    """Stations from the bow (-Y, front) to the stern (+Y)."""
    out = []
    for i in range(count):
        t = i / (count - 1)
        b, zk, zg = interp(beam_table, t), interp(keel_table, t), interp(sheer_table, t)
        y = y_bow + length * t
        out.append([(-b, y, zg), (-b * 0.94, y, lerp(zg, zk, 0.45)), (-b * 0.58, y, lerp(zg, zk, 0.86)), (0.0, y, zk),
                    (b * 0.58, y, lerp(zg, zk, 0.86)), (b * 0.94, y, lerp(zg, zk, 0.45)), (b, y, zg)])
    return out


# ------------------------------------------------------------------------------------------------ the wreck

def wreck(coll):
    mb = MB()
    L, y_bow = 12.0, -5.6
    beam = [(0, 0.15), (0.08, 0.95), (0.2, 1.75), (0.42, 2.3), (0.62, 2.3), (0.85, 1.95), (1, 1.55)]
    keel = [(0, -0.5), (0.15, -1.15), (0.5, -1.35), (0.85, -1.2), (1, -0.8)]
    sheer = [(0, 1.75), (0.2, 1.25), (0.5, 1.0), (0.8, 1.25), (1, 1.7)]
    faces = mb.shell(hull_stations(L, beam, keel, sheer, 11, y_bow), WOOD_DARK, inner=0.9, lift=0.14)
    wet = mb.mi(HULL_WET)
    for f in faces:
        if f.calc_center_median().z < -0.25:
            f.material_index = wet
    # wale strakes along the gunwale and a keel
    for side in (-1, 1):
        for i in range(10):
            t0, t1 = i / 10, (i + 1) / 10
            p0 = Vector((side * (interp(beam, t0) + 0.03), y_bow + L * t0, interp(sheer, t0) - 0.08))
            p1 = Vector((side * (interp(beam, t1) + 0.03), y_bow + L * t1, interp(sheer, t1) - 0.08))
            d = p1 - p0
            mb.box((p0 + p1) / 2, (0.12, d.length + 0.04, 0.2), WOOD, rot=(math.atan2(d.z, abs(d.y)), 0, math.atan2(-d.x, d.y)))
    mb.box((0, 0.4, -1.42), (0.22, 9.6, 0.3), WOOD_DARK)
    # deck planks, some gone
    for i in range(22):
        y = -4.4 + i * 0.47
        t = (y - y_bow) / L
        if 0.28 < t < 0.4 and i % 2 == 0:
            continue  # the hatch
        if rnd.random() < 0.16:
            continue
        w = interp(beam, t) * 1.74
        tilt = rnd.uniform(-0.04, 0.04)
        mb.box((rnd.uniform(-0.05, 0.05), y, 0.5 + rnd.uniform(-0.02, 0.02)), (w, 0.42, 0.07), WOOD_GREY if i % 4 else WOOD, rot=(0, tilt, rnd.uniform(-0.03, 0.03)))
    # broken planks sticking out of the bow quarter
    for k in range(4):
        mb.box((1.55 + 0.1 * k, -3.2 + 0.45 * k, 0.1 + 0.2 * k), (0.9, 0.3, 0.07), WOOD, rot=(rnd.uniform(-0.3, 0.3), rnd.uniform(0.5, 1.0), rnd.uniform(-0.5, 0.5)))
    # quarterdeck with a rail, tiller and rudder
    mb.box((0, 5.1, 1.0), (3.3, 2.3, 0.9), WOOD_DARK)
    mb.box((0, 5.1, 1.5), (3.5, 2.5, 0.1), WOOD_GREY)
    for x in (-1.6, -0.8, 0, 0.8, 1.6):
        mb.box((x, 6.25, 1.95), (0.1, 0.1, 0.8), WOOD)
    mb.box((0, 6.25, 2.35), (3.5, 0.14, 0.1), WOOD)
    mb.box((0, 6.55, 0.2), (0.14, 0.5, 2.6), WOOD_DARK)
    mb.cyl((0, 6.45, 1.75), (0.3, 5.0, 2.05), 0.06, 0.05, WOOD, 5)
    mb.box((0.25, 3.6, 1.0), (0.9, 0.08, 1.1), WOOD)  # cabin door, ajar
    # hatch coaming and a barrel that never made it ashore
    for (x, y, sx, sy) in ((0, -1.7, 1.7, 0.12), (0, -0.3, 1.7, 0.12), (-0.85, -1.0, 0.12, 1.5), (0.85, -1.0, 0.12, 1.5)):
        mb.box((x, y - 0.6, 0.62), (sx, sy, 0.2), WOOD)
    mb.cyl((-1.1, 2.2, 0.55), (-1.1, 2.2, 1.45), 0.36, 0.36, WOOD, 8)
    mb.cyl((-1.1, 2.2, 0.75), (-1.1, 2.2, 0.83), 0.385, 0.385, IRON, 8)
    mb.cyl((-1.1, 2.2, 1.2), (-1.1, 2.2, 1.28), 0.385, 0.385, IRON, 8)
    # mast (its foot is the origin), crow's nest, cockbilled yard and what is left of the sail
    mb.cyl((0, 0, -0.9), (0, 0, 10.6), 0.27, 0.13, WOOD, 8)
    mb.cyl((0, 0, 0.5), (0, 0, 0.72), 0.36, 0.36, IRON, 8)
    nest_z = 8.0
    mb.lathe([(0.25, nest_z - 0.25), (0.72, nest_z), (0.82, nest_z + 0.75), (0.74, nest_z + 0.75), (0.66, nest_z + 0.1), (0.2, nest_z + 0.1)], WOOD_DARK, 9)
    mb.cyl((0, 0, nest_z + 0.3), (0, 0, nest_z + 0.42), 0.84, 0.84, IRON, 9)
    for a in range(4):
        ang = a * math.pi / 2 + 0.4
        mb.cyl((0.16 * math.cos(ang), 0.16 * math.sin(ang), nest_z - 0.9), (0.6 * math.cos(ang), 0.6 * math.sin(ang), nest_z - 0.05), 0.05, 0.05, WOOD, 4)
    yard_z, tilt = 6.3, math.radians(13)
    half = 3.3
    ya = Vector((-half * math.cos(tilt), -0.3, yard_z - half * math.sin(tilt)))
    yb = Vector((half * math.cos(tilt), -0.3, yard_z + half * math.sin(tilt)))
    mb.cyl(ya, yb, 0.09, 0.09, WOOD_DARK, 6)
    for k, (u, h) in enumerate(((0.1, 2.9), (0.28, 1.7), (0.47, 3.3), (0.66, 1.2), (0.85, 2.3))):
        p = ya.lerp(yb, u)
        mb.box((p.x, p.y - 0.02, p.z - h / 2 - 0.08), (1.15, 0.04, h), SAIL, rot=(rnd.uniform(-0.12, 0.12), tilt * 0.4, rnd.uniform(-0.08, 0.08)))
    for (x, y) in ((-2.15, -1.6), (2.15, -1.6), (-2.2, 1.6), (2.2, 1.6)):
        mb.cyl((x, y, 1.0), (0, 0, nest_z - 0.3), 0.03, 0.03, ROPE, 3)
    mb.box((0.02, 0.35, 10.2), (0.03, 0.7, 0.45), RED, rot=(0.15, 0, 0.1))
    # bowsprit and an anchor hung off the bow
    mb.cyl((0, -4.9, 1.5), (0, -8.2, 2.5), 0.14, 0.08, WOOD, 6)
    mb.cyl((0, -8.0, 2.44), (0, 0, nest_z + 0.2), 0.025, 0.025, ROPE, 3)
    mb.cyl((0.55, -4.7, 1.3), (0.55, -4.7, 0.1), 0.06, 0.06, RUST, 5)
    mb.box((0.55, -4.7, 0.05), (0.9, 0.1, 0.12), RUST, rot=(0, 0.25, 0))
    mb.box((0.55, -4.7, 1.25), (0.5, 0.08, 0.08), RUST)
    # aground: listing to starboard, bow up
    mb.transform(Euler((math.radians(-5), math.radians(11), 0)).to_matrix().to_4x4())
    return mb.to_object("SG_Wreck", coll)


# ------------------------------------------------------------------------------------------------ the rowboat

def rowboat(coll):
    mb = MB()
    L, y_bow = 4.8, -2.4
    beam = [(0, 0.06), (0.12, 0.5), (0.35, 0.86), (0.6, 0.9), (0.85, 0.74), (1, 0.55)]
    keel = [(0, -0.05), (0.15, -0.36), (0.5, -0.42), (0.9, -0.36), (1, -0.25)]
    sheer = [(0, 0.62), (0.25, 0.4), (0.6, 0.34), (1, 0.46)]
    faces = mb.shell(hull_stations(L, beam, keel, sheer, 9, y_bow), WOOD, inner=0.9, lift=0.07)
    wet = mb.mi(HULL_WET)
    for f in faces:
        if f.calc_center_median().z < -0.22:
            f.material_index = wet
    mb.box((0, 0.1, -0.46), (0.1, 4.3, 0.1), WOOD_DARK)
    # gunwale rails
    for side in (-1, 1):
        for i in range(8):
            t0, t1 = i / 8, (i + 1) / 8
            p0 = Vector((side * interp(beam, t0), y_bow + L * t0, interp(sheer, t0) + 0.02))
            p1 = Vector((side * interp(beam, t1), y_bow + L * t1, interp(sheer, t1) + 0.02))
            d = p1 - p0
            mb.box((p0 + p1) / 2, (0.1, d.length + 0.02, 0.07), WOOD_DARK, rot=(math.atan2(d.z, abs(d.y)), 0, math.atan2(-d.x, d.y)))
    # thwarts, bottom boards, stern sheet
    for y, w in ((-1.0, 1.45), (0.35, 1.62), (1.55, 1.4)):
        mb.box((0, y, 0.2), (w, 0.3, 0.06), WOOD_GREY)
    for x in (-0.3, 0, 0.3):
        mb.box((x, 0.2, -0.26), (0.26, 3.3, 0.04), WOOD_GREY)
    mb.box((0, 2.2, 0.22), (0.95, 0.4, 0.05), WOOD_GREY)
    # oars shipped along the thwarts, rowlocks
    for side in (-1, 1):
        mb.cyl((side * 0.42, -1.9, 0.3), (side * 0.5, 1.5, 0.27), 0.035, 0.035, WOOD_GREY, 5)
        mb.box((side * 0.41, -2.1, 0.31), (0.2, 0.75, 0.03), WOOD_GREY, rot=(0, 0.2 * side, 0.02))
        mb.box((side * 0.88, 0.5, 0.45), (0.06, 0.08, 0.16), IRON)
    # mooring rope coil in the bow, ring bolt, stern lantern pole
    mb.cyl((0, -1.75, 0.0), (0, -1.75, 0.1), 0.26, 0.26, ROPE, 8)
    mb.cyl((0, -1.75, 0.1), (0, -1.75, 0.18), 0.19, 0.19, ROPE, 8)
    mb.box((0, -2.33, 0.58), (0.1, 0.06, 0.1), IRON)
    mb.cyl((0.3, 2.28, 0.2), (0.3, 2.28, 1.75), 0.04, 0.035, WOOD_DARK, 5)
    mb.box((0.3, 2.13, 1.72), (0.05, 0.36, 0.05), WOOD_DARK)
    mb.box((0.3, 2.0, 1.48), (0.2, 0.2, 0.28), GLOW)
    mb.box((0.3, 2.0, 1.64), (0.26, 0.26, 0.05), IRON)
    mb.box((0.3, 2.0, 1.32), (0.24, 0.24, 0.05), IRON)
    # a keg and a sack: tonight's cargo
    mb.cyl((-0.2, 1.1, -0.2), (-0.2, 1.1, 0.42), 0.24, 0.24, WOOD_DARK, 8)
    mb.cyl((-0.2, 1.1, -0.02), (-0.2, 1.1, 0.04), 0.26, 0.26, IRON, 8)
    mb.cyl((-0.2, 1.1, 0.24), (-0.2, 1.1, 0.3), 0.26, 0.26, IRON, 8)
    mb.rock((0.3, -0.5, -0.02), (0.55, 0.7, 0.4), SAIL, rough=0.08)
    return mb.to_object("SG_Rowboat", coll)


# ------------------------------------------------------------------------------------------------ the cannon

def cannon_carriage(coll):
    mb = MB()
    for side in (-1, 1):
        x = side * 0.44
        mb.box((x, -0.25, 0.72), (0.17, 0.9, 0.66), WOOD_DARK)   # front step (carries the trunnion)
        mb.box((x, 0.5, 0.62), (0.17, 0.62, 0.46), WOOD_DARK)
        mb.box((x, 1.0, 0.52), (0.17, 0.5, 0.26), WOOD_DARK)
        mb.box((x, 0.0, 1.07), (0.2, 0.36, 0.06), IRON)           # cap square over the trunnion
        mb.box((x, -0.5, 0.75), (0.19, 0.07, 0.7), IRON)
        mb.box((x * 1.25, 0.95, 0.6), (0.06, 0.12, 0.12), IRON)   # ring bolt
    mb.box((0, 0.2, 0.42), (0.9, 2.1, 0.12), WOOD)                # bed
    mb.box((0, 0.2, 0.52), (0.5, 1.7, 0.1), WOOD_DARK)
    mb.box((0, 0.75, 0.66), (0.34, 0.6, 0.2), WOOD, rot=(math.radians(-10), 0, 0))  # quoin
    mb.cyl((0, 1.1, 0.66), (0, 1.38, 0.62), 0.05, 0.05, WOOD, 5)
    for y in (-0.5, 0.9):
        mb.box((0, y, 0.3), (1.6, 0.2, 0.2), WOOD_DARK)           # axle tree
        for side in (-1, 1):
            mb.cyl((side * 0.62, y, 0.3), (side * 0.8, y, 0.3), 0.3, 0.3, WOOD, 10)
            mb.cyl((side * 0.64, y, 0.3), (side * 0.78, y, 0.3), 0.325, 0.325, IRON, 10)
            mb.cyl((side * 0.6, y, 0.3), (side * 0.86, y, 0.3), 0.07, 0.07, IRON, 6)
    # breeching rope looped over the cascabel end, rammer on the cheek
    mb.cyl((-0.62, 0.95, 0.62), (0.62, 0.95, 0.62), 0.045, 0.045, ROPE, 5)
    mb.cyl((0.62, -0.9, 0.95), (0.62, 1.5, 0.8), 0.035, 0.035, WOOD, 5)
    mb.cyl((0.62, -0.9, 0.95), (0.62, -1.15, 0.97), 0.09, 0.09, WOOD_GREY, 6)
    return mb.to_object("SG_Cannon_Carriage", coll)


def cannon_barrel(coll):
    mb = MB()
    prof = [(0.05, -1.2), (0.11, -1.14), (0.11, -1.04), (0.06, -0.98), (0.31, -0.92), (0.34, -0.84), (0.34, -0.76), (0.29, -0.72),
            (0.265, 0.1), (0.3, 0.12), (0.3, 0.22), (0.245, 0.24), (0.19, 1.74), (0.24, 1.84), (0.25, 1.98), (0.21, 2.05)]
    mb.lathe(prof, IRON, 10, axis='Y-', cap_mats=(None, VOID))
    mb.cyl((-0.56, 0, 0), (0.56, 0, 0), 0.1, 0.1, IRON, 8)
    mb.box((0, 0.7, 0.3), (0.05, 0.1, 0.06), RUST)  # touch hole
    return mb.to_object("SG_Cannon_Barrel", coll)


# ------------------------------------------------------------------------------------------------ shack and jetty

def shack(coll):
    mb = MB()
    W, D, F = 4.8, 3.8, 0.5  # width (x), depth (y), floor height
    hf, hb = 3.1, 2.3        # wall height above the floor at the front (-Y) and the back
    for x in (-W / 2 + 0.2, 0, W / 2 - 0.2):
        for y in (-D / 2 + 0.2, D / 2 - 0.2):
            mb.cyl((x, y, -0.5), (x + rnd.uniform(-0.05, 0.05), y, F), 0.14, 0.12, WOOD_DARK, 6)
    n = 11
    for i in range(n):
        y = -D / 2 + (i + 0.5) * D / n
        mb.box((0, y, F + rnd.uniform(0, 0.02)), (W + rnd.uniform(-0.1, 0.15), D / n - 0.03, 0.08), WOOD_GREY if i % 3 else WOOD)
    # corner posts
    for x in (-W / 2 + 0.1, W / 2 - 0.1):
        mb.box((x, -D / 2 + 0.1, F + hf / 2), (0.18, 0.18, hf), WOOD_DARK)
        mb.box((x, D / 2 - 0.1, F + hb / 2), (0.18, 0.18, hb), WOOD_DARK)
    # back wall and side walls: upright planks, a few short or missing
    nb = 14
    for i in range(nb):
        x = -W / 2 + (i + 0.5) * W / nb
        h = hb - (rnd.uniform(0.2, 0.7) if rnd.random() < 0.15 else 0)
        mb.box((x, D / 2 - 0.08, F + h / 2), (W / nb - 0.03, 0.06, h), WOOD if i % 4 else WOOD_GREY, rot=(0, rnd.uniform(-0.02, 0.02), 0))
    ns = 11
    for side in (-1, 1):
        for i in range(ns):
            y = -D / 2 + (i + 0.5) * D / ns
            if side < 0 and 3 <= i <= 5:
                top = lerp(hf, hb, (i + 0.5) / ns)
                mb.box((side * (W / 2 - 0.08), y, F + 0.45), (0.06, D / ns - 0.03, 0.9), WOOD)       # under the window
                mb.box((side * (W / 2 - 0.08), y, F + top - 0.3), (0.06, D / ns - 0.03, 0.6), WOOD)  # over it
                continue
            h = lerp(hf, hb, (i + 0.5) / ns) - (0.3 if rnd.random() < 0.12 else 0)
            mb.box((side * (W / 2 - 0.08), y, F + h / 2), (0.06, D / ns - 0.03, h), WOOD if (i + side) % 3 else WOOD_GREY)
    mb.box((-W / 2 - 0.1, -0.33, F + 2.0), (0.06, 1.1, 0.7), WOOD_GREY, rot=(0, math.radians(-50), 0))  # window flap, propped
    # front: half wall on the left, door frame on the right, the door hanging off one hinge
    for i in range(7):
        x = -W / 2 + (i + 0.5) * (W * 0.5) / 7
        mb.box((x, -D / 2 + 0.08, F + hf / 2), (W * 0.5 / 7 - 0.03, 0.06, hf), WOOD if i % 3 else WOOD_GREY)
    mb.box((0.05, -D / 2 + 0.08, F + 1.4), (0.16, 0.14, 2.8), WOOD_DARK)
    mb.box((1.3, -D / 2 + 0.08, F + 2.85), (2.6, 0.14, 0.16), WOOD_DARK)
    mb.box((1.9, -D / 2 - 0.35, F + 1.25), (0.07, 1.0, 2.4), WOOD, rot=(0, 0.06, math.radians(18)))
    mb.box((1.9, -D / 2 - 0.35, F + 1.25), (0.09, 1.02, 0.12), IRON, rot=(0, 0.06, math.radians(18)))
    # lean-to roof: overlapping boards down the slope, a patch, an overhang at the front
    slope = math.atan2(hf - hb, D)
    nr = 9
    for i in range(nr):
        x = -W / 2 - 0.25 + (i + 0.5) * (W + 0.5) / nr
        mb.box((x, -0.15, F + (hf + hb) / 2 + 0.12 + (0.04 if i % 2 else 0)), ((W + 0.5) / nr + 0.06, D + 1.0, 0.06),
               WOOD_DARK if i % 3 else WOOD_GREY, rot=(-slope, 0, rnd.uniform(-0.015, 0.015)))
    mb.box((-0.9, 0.4, F + (hf + hb) / 2 + 0.2), (1.2, 0.9, 0.05), SAIL, rot=(-slope, 0, 0.2))
    # steps up to the door
    mb.box((1.3, -D / 2 - 0.45, 0.14), (1.4, 0.5, 0.28), WOOD)
    mb.box((1.3, -D / 2 - 0.95, 0.0), (1.4, 0.5, 0.2), WOOD_GREY)
    # net drying on the east wall with cork floats, lantern on the front post
    mb.net((W / 2 + 0.04, -1.5, F + 0.5), (0, 2.9, 0), (0.12, 0, 2.0), 9, 6, NET)
    for k in range(5):
        mb.rock((W / 2 + 0.16, -1.3 + k * 0.62, F + 0.45), (0.2, 0.2, 0.2), FLOAT, rough=0.05, cuts=1)
    mb.box((-W / 2 + 0.1, -D / 2 - 0.25, F + 2.55), (0.06, 0.5, 0.06), IRON)
    mb.box((-W / 2 + 0.1, -D / 2 - 0.42, F + 2.3), (0.22, 0.22, 0.3), GLOW)
    mb.box((-W / 2 + 0.1, -D / 2 - 0.42, F + 2.47), (0.28, 0.28, 0.05), IRON)
    mb.box((-W / 2 + 0.1, -D / 2 - 0.42, F + 2.13), (0.26, 0.26, 0.05), IRON)
    # inside: a bunk and a shelf (seen through the door and the gaps)
    mb.box((-1.4, 1.2, F + 0.45), (1.9, 0.9, 0.3), WOOD)
    mb.box((-1.4, 1.2, F + 0.63), (1.8, 0.8, 0.08), RED)
    mb.box((1.2, 1.7, F + 1.5), (1.6, 0.3, 0.06), WOOD_DARK)
    return mb.to_object("SG_Shack", coll)


def jetty(coll):
    mb = MB()
    L, W, top = 12.0, 2.6, 0.25
    n = int(L / 0.42)
    for i in range(n):
        y = -(i + 0.5) * L / n
        if i in (9, 21):
            mb.box((0.5, y, top - 0.05), (W * 0.55, L / n - 0.04, 0.08), WOOD_GREY, rot=(0, 0.05, 0.03))
            continue
        mb.box((rnd.uniform(-0.06, 0.06), y, top - 0.04 + rnd.uniform(-0.012, 0.012)), (W + rnd.uniform(-0.12, 0.16), L / n - 0.04, 0.08),
               WOOD if i % 5 else WOOD_GREY, rot=(0, 0, rnd.uniform(-0.025, 0.025)))
    for x in (-W / 2 + 0.35, W / 2 - 0.35):
        mb.box((x, -L / 2, top - 0.2), (0.18, L, 0.22), WOOD_DARK)
    k = 6
    for i in range(k):
        y = -0.5 - i * (L - 0.9) / (k - 1)
        for side in (-1, 1):
            tall = (i + (side > 0)) % 2 == 0
            h = top + (1.15 if tall else 0.15)
            lean = rnd.uniform(-0.04, 0.04)
            mb.cyl((side * (W / 2 + 0.06), y, -2.2), (side * (W / 2 + 0.06) + lean, y, h), 0.15, 0.13, WOOD_DARK, 6)
            mb.cyl((side * (W / 2 + 0.06), y, -0.6), (side * (W / 2 + 0.06) + lean * 0.3, y, -0.05), 0.165, 0.16, HULL_WET, 6)
            if tall:
                mb.cyl((side * (W / 2 + 0.06) + lean, y, h - 0.3), (side * (W / 2 + 0.06) + lean, y, h - 0.18), 0.17, 0.17, ROPE, 6)
        mb.box((0, y, top - 0.36), (W + 0.3, 0.14, 0.14), WOOD_DARK)
    # ladder at the head, rope coil and a bollard
    for x in (-0.3, 0.3):
        mb.box((x, -L - 0.08, -0.5), (0.07, 0.07, 1.9), WOOD_DARK)
    for z in (-1.1, -0.7, -0.3, 0.1):
        mb.box((0, -L - 0.08, z), (0.6, 0.06, 0.06), WOOD)
    mb.cyl((0.8, -L + 0.9, top), (0.8, -L + 0.9, top + 0.1), 0.32, 0.32, ROPE, 9)
    mb.cyl((0.8, -L + 0.9, top + 0.1), (0.8, -L + 0.9, top + 0.19), 0.23, 0.23, ROPE, 9)
    mb.cyl((-0.9, -L + 0.5, top), (-0.9, -L + 0.5, top + 0.55), 0.13, 0.11, IRON, 6)
    mb.cyl((-0.9, -L + 0.5, top + 0.5), (-0.9, -L + 0.5, top + 0.6), 0.18, 0.18, IRON, 6)
    return mb.to_object("SG_Jetty", coll)


def mooring_post(coll):
    mb = MB()
    mb.cyl((0, 0, -1.6), (0, 0, 3.6), 0.21, 0.16, WOOD_DARK, 7)
    mb.cyl((0, 0, -1.0), (0, 0, 0.35), 0.225, 0.215, HULL_WET, 7)
    mb.cyl((0, 0, 2.5), (0, 0, 2.62), 0.2, 0.2, IRON, 7)
    mb.box((0, -0.24, 2.4), (0.16, 0.05, 0.22), IRON)
    for z in (1.5, 1.62, 1.74):
        mb.cyl((0, 0, z), (0, 0, z + 0.11), 0.235, 0.235, ROPE, 7)
    mb.cyl((0.1, -0.22, 1.5), (0.5, -0.5, -0.4), 0.035, 0.035, ROPE, 4)
    mb.box((0.32, 0, 3.1), (0.5, 0.04, 0.7), RED, rot=(0, 0.15, 0.2))
    mb.box((0, 0, 3.62), (0.3, 0.3, 0.06), WOOD_GREY, rot=(0, 0, 0.5))
    mb.transform(Euler((0, math.radians(18), 0)).to_matrix().to_4x4())
    return mb.to_object("SG_Mooring_Post", coll)


def net_rack(coll):
    mb = MB()
    for x in (-1.6, 1.6):
        mb.cyl((x, -0.5, 0), (x, 0, 2.2), 0.06, 0.05, WOOD_DARK, 5)
        mb.cyl((x, 0.5, 0), (x, 0, 2.2), 0.06, 0.05, WOOD_DARK, 5)
    mb.cyl((-1.9, 0, 2.15), (1.9, 0, 2.15), 0.055, 0.055, WOOD, 5)
    mb.net((-1.5, 0.02, 2.1), (3.0, 0, 0), (0, -0.35, -1.75), 10, 6, NET)
    for k in range(6):
        mb.rock((-1.4 + k * 0.56, -0.36, 0.33), (0.18, 0.18, 0.18), FLOAT, rough=0.05, cuts=1)
    mb.cyl((1.2, 0.6, 0), (1.2, 0.6, 0.5), 0.25, 0.3, WOOD_GREY, 8)  # a tub
    return mb.to_object("SG_Net_Rack", coll)


# ------------------------------------------------------------------------------------------------ stone and rock

def sea_wall(coll, name, seed, ragged):
    mb = MB()
    r = random.Random(seed)
    bw, bh, bd = 0.98, 0.58, 0.85
    rows = 3
    for row in range(rows):
        off = 0.5 * bw if row % 2 else 0.0
        for col in range(-2, 2):
            if ragged and row == rows - 1 and r.random() < 0.45:
                continue
            x = (col + 0.5) * bw + off - 0.25 * bw
            if abs(x) > 1.75:
                continue
            w = bw * r.uniform(0.86, 1.0)
            m = STONE_MOSS if r.random() < 0.18 else STONE
            mb.box((x + r.uniform(-0.03, 0.03), r.uniform(-0.06, 0.06), (row + 0.5) * bh), (w, bd * r.uniform(0.85, 1.05), bh * 0.96), m,
                   rot=(r.uniform(-0.05, 0.05), r.uniform(-0.05, 0.05), r.uniform(-0.06, 0.06)), jit=0.035)
    for k in range(3):
        mb.rock((r.uniform(-1.3, 1.3), -0.55 - r.uniform(0, 0.25), 0.16), (0.5, 0.45, 0.36), STONE, rough=0.12, cuts=1, seed=seed * 7 + k)
    return mb.to_object(name, coll)


def cliff_mouth(coll):
    mb = MB()
    s = 500
    for side in (-1, 1):
        mb.rock((side * 5.7, 2.4, 2.6), (5.6, 7.5, 9.5), ROCK, seed=s + side)
        mb.rock((side * 4.7, -0.4, 1.2), (2.8, 3.0, 5.0), ROCK, seed=s + 10 + side)
        mb.rock((side * 8.2, 2.8, 1.6), (4.6, 6.5, 6.6), ROCK_DARK, seed=s + 20 + side)
        mb.rock((side * 6.6, -1.2, 0.4), (2.4, 2.2, 2.4), ROCK_DARK, seed=s + 30 + side)
    mb.rock((0, 2.0, 7.3), (10.5, 6.5, 4.6), ROCK, seed=s + 50, rot=(0.05, 0.03, 0.1))
    mb.rock((0.6, 3.6, 9.0), (12.0, 6.0, 3.6), ROCK_DARK, seed=s + 51, rot=(0, 0.05, 0.3))
    mb.rock((0, 6.2, 3.0), (13.0, 4.6, 8.0), ROCK_DARK, seed=s + 53, rot=(0, 0, 0))
    # the dark way in, and its trodden floor
    mb.box((0, 2.3, 2.5), (6.6, 0.3, 6.2), VOID)
    mb.box((0, 1.0, 5.5), (6.6, 2.6, 0.3), VOID)
    for side in (-1, 1):
        mb.box((side * 3.2, 1.0, 2.5), (0.3, 2.6, 6.2), VOID)
    mb.box((0, 0.4, -0.02), (5.0, 3.6, 0.1), ROCK_DARK)
    # a hanging lantern hook on the left rock, stones at the foot
    mb.box((-2.75, -1.5, 3.1), (0.9, 0.06, 0.06), IRON)
    mb.box((-2.4, -1.5, 2.86), (0.22, 0.22, 0.3), GLOW)
    mb.box((-2.4, -1.5, 3.03), (0.28, 0.28, 0.05), IRON)
    mb.box((-2.4, -1.5, 2.69), (0.26, 0.26, 0.05), IRON)
    for k, (x, y, sz) in enumerate(((3.9, -2.6, 1.0), (-4.2, -3.0, 0.8), (5.0, -3.2, 0.6), (-5.6, -2.6, 1.2))):
        mb.rock((x, y, sz * 0.2), (sz * 1.3, sz * 1.1, sz), ROCK_DARK if k % 2 else ROCK, seed=s + 60 + k, cuts=1)
    return mb.to_object("SG_Cliff_Mouth", coll)


def wall(coll, name, seed, height):
    mb = MB()
    r = random.Random(seed)
    for k, x in enumerate((-2.9, 0.0, 2.9)):
        h = height * r.uniform(0.82, 1.08)
        mb.rock((x + r.uniform(-0.3, 0.3), r.uniform(0.2, 1.0), h * 0.5 - 1.2), (4.3, 4.6, h + 2.4), ROCK if (k + seed) % 3 else ROCK_DARK, seed=seed * 11 + k,
                rot=(r.uniform(-0.06, 0.06), r.uniform(-0.06, 0.06), r.uniform(0, 6.28)))
    for k in range(3):
        mb.rock((r.uniform(-3.4, 3.4), -1.3 + r.uniform(-0.4, 0.3), r.uniform(0.2, 1.4)), (r.uniform(2.2, 3.4), 2.4, r.uniform(2.0, 4.2)), ROCK_DARK, seed=seed * 13 + k)
    # an overhanging brow, leaning into the cave, and a ledge half way
    mb.rock((r.uniform(-1.5, 1.5), -0.9, height * 0.82), (5.6, 3.6, 3.0), ROCK, seed=seed * 17, rot=(0.25, 0, r.uniform(0, 6.28)))
    mb.rock((r.uniform(-2.5, 2.5), -1.0, height * 0.45), (3.2, 2.6, 2.0), ROCK, seed=seed * 19)
    mb.rock((r.uniform(-3, 3), -1.6, 0.1), (1.6, 1.4, 1.1), ROCK_WET, seed=seed * 23, cuts=1)
    return mb.to_object(name, coll)


def islet(coll):
    mb = MB()
    mb.rock((0, 0, -0.3), (5.2, 4.2, 3.6), ROCK, seed=901, rot=(0.05, 0.05, 0.4))
    mb.rock((1.3, 0.6, 0.5), (2.6, 2.4, 3.4), ROCK_DARK, seed=902)
    mb.rock((-1.6, -0.5, -0.2), (2.4, 2.2, 2.0), ROCK_WET, seed=903)
    mb.rock((0.4, -1.6, -0.5), (2.0, 1.6, 1.4), ROCK_WET, seed=904)
    mb.rock((0, 0, -1.2), (6.6, 5.6, 1.4), ROCK_WET, seed=905, rot=(0, 0, 0.2))
    return mb.to_object("SG_Islet", coll)


def stalagmite(coll, name, spikes):
    mb = MB()
    for (x, y, r, h) in spikes:
        mb.cyl((x, y, -0.3), (x + rnd.uniform(-0.08, 0.08), y + rnd.uniform(-0.08, 0.08), h * 0.55), r, r * 0.55, ROCK, 6)
        mb.cyl((x, y, h * 0.5), (x + rnd.uniform(-0.12, 0.12), y + rnd.uniform(-0.12, 0.12), h), r * 0.56, 0.04, ROCK_DARK, 6)
        mb.rock((x, y, 0.0), (r * 3.0, r * 3.0, r * 1.4), ROCK_DARK, cuts=1)
    return mb.to_object(name, coll)


# ------------------------------------------------------------------------------------------------ export and renders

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


def setup_render(scene):
    scene.render.engine = 'CYCLES'
    scene.cycles.samples = 20
    scene.cycles.device = 'CPU'
    scene.render.resolution_x, scene.render.resolution_y = 1000, 760
    scene.view_settings.view_transform = 'Standard'
    world = bpy.data.worlds.new("SG_World")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.55, 0.66, 0.80, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.6
    scene.world = world
    sun = bpy.data.objects.new("SG_Sun", bpy.data.lights.new("SG_Sun", 'SUN'))
    sun.data.energy = 2.8
    sun.data.angle = 0.05
    sun.rotation_euler = (math.radians(52), 0, math.radians(-38))
    scene.collection.objects.link(sun)
    cam = bpy.data.objects.new("SG_Cam", bpy.data.cameras.new("SG_Cam"))
    cam.data.lens = 50
    scene.collection.objects.link(cam)
    scene.camera = cam
    return cam


def render(scene, cam, ob, props):
    for o in props:
        o.hide_render = o is not ob
    pts = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    centre, size = (lo + hi) / 2, (hi - lo).length
    cam.location = centre + Vector((-0.8, -1.25, 0.6)).normalized() * size * 1.4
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
        lambda: wreck(coll),
        lambda: rowboat(coll),
        lambda: cannon_carriage(coll),
        lambda: cannon_barrel(coll),
        lambda: shack(coll),
        lambda: jetty(coll),
        lambda: mooring_post(coll),
        lambda: net_rack(coll),
        lambda: sea_wall(coll, "SG_SeaWall_A", 11, False),
        lambda: sea_wall(coll, "SG_SeaWall_B", 12, False),
        lambda: sea_wall(coll, "SG_SeaWall_C", 13, True),
        lambda: sea_wall(coll, "SG_SeaWall_D", 14, True),
        lambda: cliff_mouth(coll),
        lambda: wall(coll, "SG_Wall_A", 21, 12.0),
        lambda: wall(coll, "SG_Wall_B", 22, 13.5),
        lambda: wall(coll, "SG_Wall_C", 23, 11.0),
        lambda: islet(coll),
        lambda: stalagmite(coll, "SG_Stalagmite_A", ((0, 0, 0.42, 2.6), (0.8, 0.4, 0.3, 1.5), (-0.5, 0.7, 0.24, 1.0))),
        lambda: stalagmite(coll, "SG_Stalagmite_B", ((0, 0, 0.6, 4.0), (-0.9, -0.3, 0.3, 1.3))),
    ]
    props = []
    for fn in builders:
        ob = fn()
        props.append(ob)
        export(ob)
        print("[SmugglersGrotto] %-20s %5d tris  size %s" % (ob.name, tri_count(ob), tuple(round(d, 2) for d in ob.dimensions)))
    if RENDER:
        cam = setup_render(scene)
        for ob in props:
            render(scene, cam, ob, props)


build()
