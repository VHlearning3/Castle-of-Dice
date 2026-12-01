# Sir Roland's close helm, modelled after the approved painted portrait
# (D:\Unity\Konseptit\Muotokuvat\approved\Roland.png): rounded skull with a comb, a keeled visor,
# one eye slit split by the keel, breath holes on both cheeks, pivot rivets and a dark mail neck.
#
# Run (background Blender, never the open MCP window):
#   blender -b --factory-startup --python BlenderSources/Roland_Helmet_build.py -- <repo root> [shots dir]
# Writes:
#   Assets/Characters/Player_knight_helmet/Knight_Helmet.fbx          (helmet only, in the knight's model space)
#   Assets/Characters/Player_knight_helmet/Knight_Helmet_Painted.png  (colour map for CastleOfDice/Village Triplanar)
#   D:\Unity\Blender_Scenes\BaseCharacters\Knight_UBC\Roland_Helmet.blend  (helmet + the knight as reference)
# Unity side: CastleOfTheD20.Editor.KnightHelmetSetup hangs the mesh on the head bone.
import bpy, bmesh, math, os, sys
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
ROOT = argv[0] if argv else r"D:\Unity\castle-roland-helmet"
SHOTS = argv[1] if len(argv) > 1 else r"D:\Unity\_shots\2026-12-01_roland-helmet\blender"
# "narrow" (the one in the game since Vili's review: the first cut looked chubby next to the portrait) or "wide"
VARIANT = argv[2] if len(argv) > 2 else "narrow"
NARROW = VARIANT != "wide"
SUFFIX = "" if NARROW else "_Wide"
if not NARROW:
    SHOTS = os.path.join(SHOTS, "wide")
KNIGHT = os.path.join(ROOT, "Assets", "Characters", "PlayerKnightModel_UBC.fbx")
KNIGHT_TEX = os.path.join(ROOT, "Assets", "Materials", "VillageStyle", "Characters", "VS_Knight_Painted.png")
OUT_DIR = os.path.join(ROOT, "Assets", "Characters", "Player_knight_helmet")
OUT_FBX = os.path.join(OUT_DIR, "Knight_Helmet" + SUFFIX + ".fbx")
OUT_TEX = os.path.join(OUT_DIR, "Knight_Helmet_Painted.png")
OUT_BLEND = r"D:\Unity\Blender_Scenes\BaseCharacters\Knight_UBC\Roland_Helmet" + SUFFIX + ".blend"
os.makedirs(OUT_DIR, exist_ok=True)
os.makedirs(SHOTS, exist_ok=True)

# ---------------------------------------------------------------- shape (knight model space, metres, front = -Y)
Y0 = 0.012                      # helmet axis (the old head's centre)
RX, RYF, RYB = (0.0575, 0.070, 0.077) if NARROW else (0.065, 0.078, 0.086)
ZB, ZC, ZT = 0.866, 0.916, (1.014 if NARROW else 1.004)
DOME_P = 2.15 if NARROW else 2.0       # lower = a more pointed crown
KEEL = 0.019 if NARROW else 0.024
JAW = 0.80 if NARROW else 0.84         # how much the visor narrows at the chin   # skull rim, widest ring, crown
SLIT0, SLIT1 = 0.9265, 0.9385      # eye slit
VIS_MAX = math.radians(81)         # the visor reaches this far round each side
SEG = 20
TEX_Z0, TEX_Z1 = 0.836, 1.022
UV_DARK = (0.05, 0.04)
UV_RIVET = (0.5, 0.04)


def vfac(z):
    if z >= ZC:
        t = min(1.0, (z - ZC) / (ZT - ZC))
        return max(0.0, 1.0 - t ** DOME_P) ** (1 / DOME_P)
    t = (ZC - z) / (ZC - ZB)
    return 1.0 - 0.07 * t * t


def radial(th):
    """Unit direction from the axis for angle th (0 = front, + = the model's +X side)."""
    return Vector((math.sin(th), -math.cos(th), 0.0))


def skull_pt(th, z, extra=0.0):
    f = vfac(z)
    ry = RYF if math.cos(th) > 0 else RYB
    p = Vector((RX * f * math.sin(th), Y0 - ry * f * math.cos(th), z))
    return p + radial(th) * extra


def vis_bottom(th):
    return 0.838 + 0.026 * (abs(th) / VIS_MAX) ** 1.2


def taper(p, s):
    """The visor narrows towards the chin."""
    k = JAW + (1.0 - JAW) * min(1.0, s * 1.4)
    return Vector((p.x * k, Y0 + (p.y - Y0) * k, p.z))


def visor_pt(th, s, lift=0.0):
    """Outer visor surface: s 0 = bottom edge, 1 = top edge (the slit's lower lip)."""
    z = vis_bottom(th) + (SLIT0 - vis_bottom(th)) * s
    keel = KEEL * (1.0 - abs(th) / VIS_MAX) ** 1.3 * (0.72 + 0.28 * math.sin(math.pi * min(1.0, s * 1.15)))
    edge = 0.003 + 0.005 * (1.0 - (abs(th) / VIS_MAX) ** 3)   # thin where it meets the skull at the pivots
    return taper(skull_pt(th, z, edge + keel + lift), s)


def visor_normal(th, s):
    e = 1e-3
    du = visor_pt(th + e, s) - visor_pt(th - e, s)
    dv = visor_pt(th, min(1, s + e)) - visor_pt(th, max(0, s - e))
    n = du.cross(dv).normalized()
    return n if n.dot(radial(th)) > 0 else -n


bm = bmesh.new()
uv_layer = bm.loops.layers.uv.new("UVMap")
face_kind = {}   # face -> 'steel' | 'dark' | 'rivet'


def face(points, want, kind="steel"):
    vs = [bm.verts.new(p) for p in points]
    f = bm.faces.new(vs)
    f.normal_update()
    if f.normal.dot(want) < 0:
        f.normal_flip()
    f.smooth = True
    face_kind[f] = kind
    return f


def grid(rows, want_fn, kind="steel", closed=False):
    """rows: list of lists of points (same length). want_fn(p) gives the outward direction at p."""
    n = len(rows[0])
    for r in range(len(rows) - 1):
        for c in range(n if closed else n - 1):
            c2 = (c + 1) % n
            pts = [rows[r][c], rows[r][c2], rows[r + 1][c2], rows[r + 1][c]]
            centre = sum(pts, Vector()) / 4
            face(pts, want_fn(centre), kind)


def out_from_axis(p):
    d = Vector((p.x, p.y - Y0, 0.0))
    return d.normalized() if d.length > 1e-6 else Vector((0, 0, 1))


def out_from_core(p):
    return (p - Vector((0, Y0, ZC - 0.01))).normalized()


# ---- skull: rim band, bowl, slit band, dome with a comb
thetas = [2 * math.pi * i / SEG for i in range(SEG)]
thetas = [t if t <= math.pi else t - 2 * math.pi for t in thetas]


def comb(th, z):
    """Raised ridge along the centre line: over the crown and down the back."""
    on_line = abs(math.sin(th)) < 1e-6
    if not on_line:
        return 0.0
    front = math.cos(th) > 0
    lo = SLIT1 - 0.012 if front else 0.895
    return 0.0045 * max(0.0, min(1.0, (z - lo) / 0.012))


def brow(th, z):
    """The skull's edge over the eye slit stands a little proud."""
    if abs(th) > math.radians(75) or z < SLIT1 - 1e-4 or z > 0.951:
        return 0.0
    peak = 0.009 if abs(th) < 1e-6 else 0.0             # the brow rises to a point where the comb starts
    return (0.0045 + peak) * (1.0 - (z - SLIT1) / 0.02)


ring_z = [0.860, 0.869, 0.871, 0.885, 0.902, ZC, SLIT0, SLIT1, 0.950] + [0.950 + (ZT - 0.950) * k for k in (0.25, 0.5, 0.71, 0.87, 0.96)]
rows = []
for z in ring_z:
    flare = 0.004 if z < 0.870 else 0.0
    rows.append([skull_pt(t, z, flare + comb(t, z) + brow(t, z)) for t in thetas])
# rim underside, so the band has thickness
rows.insert(0, [skull_pt(t, 0.860, -0.012) for t in thetas])
for r in range(len(rows) - 1):
    for c in range(SEG):
        c2 = (c + 1) % SEG
        pts = [rows[r][c], rows[r][c2], rows[r + 1][c2], rows[r + 1][c]]
        centre = sum(pts, Vector()) / 4
        mid_th = math.atan2(centre.x, -(centre.y - Y0))
        z_lo, z_hi = rows[r][c].z, rows[r + 1][c].z
        in_slit = abs(z_lo - SLIT0) < 1e-4 and abs(z_hi - SLIT1) < 1e-4 and abs(mid_th) < math.radians(55)
        want = Vector((0, 0, -1)) if r == 0 else out_from_core(centre)
        face(pts, want, "dark" if in_slit else "steel")
# crown fan
top = Vector((0, Y0 + 0.004, ZT + 0.003))
last = rows[-1]
for c in range(SEG):
    c2 = (c + 1) % SEG
    face([last[c], last[c2], top], Vector((0, 0, 1)))

# ---- visor: keeled plate with its own thickness
VC = 13
vth = [-VIS_MAX + 2 * VIS_MAX * i / (VC - 1) for i in range(VC)]
VS = [0.0, 0.2, 0.42, 0.64, 0.84, 1.0]
vrows = [[visor_pt(t, s) for t in vth] for s in VS]
grid(vrows, out_from_axis)
inner = lambda t, s: taper(skull_pt(t, vis_bottom(t) + (SLIT0 - vis_bottom(t)) * s, -0.006), s)
# top lip (faces up), bottom lip (faces down), side edges
for i in range(VC - 1):
    face([vrows[-1][i], vrows[-1][i + 1], inner(vth[i + 1], 1), inner(vth[i], 1)], Vector((0, 0, 1)))
    face([vrows[0][i], vrows[0][i + 1], inner(vth[i + 1], 0), inner(vth[i], 0)], Vector((0, 0, -1)))
for side, i in ((-1, 0), (1, VC - 1)):
    tang = Vector((math.cos(vth[i]), math.sin(vth[i]), 0)) * side
    for r in range(len(VS) - 1):
        face([vrows[r][i], vrows[r + 1][i], inner(vth[i], VS[r + 1]), inner(vth[i], VS[r])], tang)

# ---- the keel carries on over the slit as a nose bar
bar_z0, bar_z1 = SLIT0 - 0.004, SLIT1 + 0.007
half, edge_a = math.radians(8), math.radians(2.2)
BAR_TOP = 0.0095                 # flush with the brow's point, so the bar reads as the keel running on up


def bar_front(th, top):
    if top:
        return skull_pt(th, bar_z1, BAR_TOP)
    p = visor_pt(th, 1.0)
    return Vector((p.x, p.y, bar_z0))


for sgn in (-1, 1):
    back0, back1 = skull_pt(sgn * half, bar_z0, -0.003), skull_pt(sgn * half, bar_z1, -0.003)
    face([bar_front(sgn * edge_a, False), bar_front(sgn * edge_a, True), back1, back0], Vector((sgn, -0.4, 0)))
    # front face, two halves meeting on the keel line
    face([bar_front(0, False), bar_front(0, True), bar_front(sgn * edge_a, True), bar_front(sgn * edge_a, False)], Vector((sgn * 0.3, -1, 0)))

# ---- breath holes: small dark hexagons floating a hair above each cheek
HOLES = [(21, .66), (29, .74), (38, .64), (26, .54), (35, .50), (45, .58), (30, .40), (41, .37),
         (23, .34), (51, .46), (47, .72), (56, .60), (36, .27)]


def disc(centre, normal, radius, kind, sides=6, apex=0.0):
    a = normal.cross(Vector((0, 0, 1))).normalized()
    b = normal.cross(a).normalized()
    ring = [centre + (a * math.cos(2 * math.pi * k / sides) + b * math.sin(2 * math.pi * k / sides)) * radius for k in range(sides)]
    if apex <= 0:
        face(ring, normal, kind)
        return
    tip = centre + normal * apex
    cap = [centre + (p - centre) * 0.45 + normal * apex for p in ring]
    for k in range(sides):
        k2 = (k + 1) % sides
        f = face([ring[k], ring[k2], cap[k2], cap[k]], ((ring[k] + ring[k2]) / 2 - centre).normalized() + normal, kind)
    face(cap, normal, kind)


for deg, s in HOLES:
    for sgn in (-1, 1):
        th = math.radians(deg) * sgn
        n = visor_normal(th, s)
        disc(visor_pt(th, s) + n * 0.0007, n, 0.0021, "dark")

# ---- rivets: visor pivots, chin, rim
for deg, s in ((72, 0.80), (58, 0.10)):
    for sgn in (-1, 1):
        th = math.radians(deg) * sgn
        n = visor_normal(th, s)
        disc(visor_pt(th, s) - n * 0.0005, n, 0.0042 if s > 0.5 else 0.0030, "rivet", apex=0.0026)
for deg in (112, 150):
    for sgn in (-1, 1):
        th = math.radians(deg) * sgn
        disc(skull_pt(th, 0.8645, 0.0035), radial(th), 0.0026, "rivet", apex=0.002)

# ---- mail neck: a dark sleeve from inside the helm down into the gorget
NS = 12
nth = [2 * math.pi * i / NS for i in range(NS)]


def neck_pt(th, z, k):
    ryf, ryb = 0.068 - 0.008 * k, 0.078 - 0.006 * k
    rx = 0.061 - 0.004 * k
    ry = ryf if math.cos(th) > 0 else ryb
    shrink = 0.84 if k == 0.0 else 1.0     # the top ring hides well inside the skull
    shrink *= RX / 0.065                   # the sleeve follows the helm's width
    return Vector((rx * shrink * math.sin(th), Y0 - ry * shrink * math.cos(th), z))


nrows = [[neck_pt(t, 0.838, 1.0) for t in nth], [neck_pt(t, 0.862, 0.4) for t in nth], [neck_pt(t, 0.878, 0.0) for t in nth]]
grid(nrows, out_from_axis, "dark", closed=True)

# ---- UVs: steel unwraps round the helmet axis, dark and rivet faces sit on flat swatches
for f, kind in face_kind.items():
    if kind == "dark":
        for l in f.loops: l[uv_layer].uv = UV_DARK
        continue
    if kind == "rivet":
        for l in f.loops: l[uv_layer].uv = UV_RIVET
        continue
    us = []
    for l in f.loops:
        p = l.vert.co
        d = Vector((p.x, p.y - Y0))
        us.append(0.5 if d.length < 1e-5 else math.atan2(p.x, -(p.y - Y0)) / (2 * math.pi) + 0.5)
    if max(us) - min(us) > 0.5:
        us = [u + 1.0 if u < 0.5 else u for u in us]
    for l, u in zip(f.loops, us):
        v = 0.12 + 0.86 * (l.vert.co.z - TEX_Z0) / (TEX_Z1 - TEX_Z0)
        l[uv_layer].uv = (u, min(0.985, max(0.115, v)))

# the model's head is small for its shoulders; the portrait's helm is not
SCALE, PIVOT = 1.12, Vector((0, Y0, 0.872))
for v in bm.verts:
    v.co = PIVOT + (v.co - PIVOT) * SCALE
# weld within each kind so smooth shading works, keep hard creases as splits
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
bm.normal_update()
sharp = []
for e in bm.edges:
    if len(e.link_faces) != 2:
        continue
    a, b = e.link_faces
    if face_kind.get(a) != face_kind.get(b) or a.normal.angle(b.normal, 0) > math.radians(34):
        sharp.append(e)
bmesh.ops.split_edges(bm, edges=sharp)
for f in bm.faces: f.smooth = True
tris = sum(len(f.verts) - 2 for f in bm.faces)

# ---------------------------------------------------------------- scene
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=KNIGHT)
knight = [o for o in bpy.data.objects if o.type == 'MESH'][0]
arm = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
knight.name = "Knight_Body_REFERENCE"

me = bpy.data.meshes.new("Knight_Helmet")
bm.to_mesh(me)
helmet = bpy.data.objects.new("Knight_Helmet", me)
bpy.context.scene.collection.objects.link(helmet)

# does the helm really swallow the old head? (old head verts above the neck, tested against the skull shell)
dg = bpy.context.evaluated_depsgraph_get()
tree = BVHTree.FromBMesh(bm)
hi = knight.vertex_groups["mixamorig:Head"].index
outside = 0
worst = 0.0
for v in knight.data.vertices:
    w = sum(g.weight for g in v.groups if g.group == hi)
    p = knight.matrix_world @ v.co
    if w < 0.5 or p.z < 0.872:
        continue
    loc, nrm, idx, dist = tree.find_nearest(p)
    if (p - loc).dot(nrm) > 0 and (p - Vector((0, Y0, p.z))).length > (loc - Vector((0, Y0, loc.z))).length:
        outside += 1
        worst = max(worst, dist)
print(f"[Helmet] tris {tris}, verts {len(me.vertices)}, old head verts outside the helm: {outside} (worst {worst * 1000:.1f} mm)")
bbox = [knight.matrix_world @ v.co for v in knight.data.vertices]
print("[Helmet] knight bbox", [round(min(p[i] for p in bbox), 4) for i in range(3)], [round(max(p[i] for p in bbox), 4) for i in range(3)])
hb = arm.data.bones["mixamorig:Head"]
print("[Helmet] head bone", tuple(round(c, 4) for c in arm.matrix_world @ hb.head_local))
bm.free()

# ---------------------------------------------------------------- painted colour map (u = angle round the helm, v = height)
N = 512
vv, uu = np.meshgrid((np.arange(N) + 0.5) / N, (np.arange(N) + 0.5) / N, indexing="ij")
th = (uu - 0.5) * 2 * np.pi
z = TEX_Z0 + (vv - 0.12) / 0.86 * (TEX_Z1 - TEX_Z0)
deg = np.degrees(th)
adeg = np.abs(deg)


def bump(x, c, w):
    return np.exp(-((x - c) / w) ** 2)


def wrapd(a, c):
    return (a - c + 180) % 360 - 180


lum = 0.84 + 0.20 * np.clip((z - 0.85) / 0.15, 0, 1)                     # lighter towards the crown
lum += 0.12 * bump(wrapd(deg, -38), 0, 26) * np.clip((z - 0.86) / 0.05, 0, 1)   # key light, upper left
lum += 0.05 * bump(wrapd(deg, 150), 0, 30)                               # soft back rim light
lum -= 0.05 * bump(wrapd(deg, 60), 0, 28) * np.clip((0.95 - z) / 0.08, 0, 1)    # shade on the far cheek
lum += 0.13 * bump(wrapd(deg, 0), 0, 2.2) * (z > 0.945)                  # comb, front
lum += 0.11 * bump(wrapd(deg, 180), 0, 2.2) * (z > 0.895)                # comb, back
lum += 0.10 * bump(deg, -1.5, 1.8) * (z < SLIT0)                          # keel: lit edge ...
lum -= 0.08 * bump(deg, 5.0, 3.5) * (z < SLIT0)                           # ... and its shadow side
lum += 0.10 * bump(z, SLIT0 - 0.003, 0.0028) * (adeg < 81)               # visor's top lip
lum -= 0.07 * bump(z, SLIT0 - 0.012, 0.006) * (adeg < 81)                # soft shade under the lip
lum += 0.08 * bump(z, SLIT1 + 0.003, 0.003) * (adeg < 75)                # brow edge
lum -= 0.10 * bump(z, 0.868, 0.006)                                      # under the rim band
lum += 0.07 * bump(z, 0.8645, 0.0022)                                    # rim highlight
lum -= 0.09 * bump(adeg, 86, 4.0) * (z < SLIT0 + 0.004) * (z > 0.87)     # skull shaded where the visor ends
# brush work: slow blotches and fine strokes that follow the plate
lum += 0.022 * (np.sin(3 * th + z * 95) + np.sin(5 * th - z * 150 + 1.0) + np.sin(2 * th + z * 55 + 2.0)) / 3
lum += 0.006 * np.sin(z * 300 + 3.5 * np.sin(7 * th + 0.6))
rng = np.random.default_rng(20261201)
for _ in range(26):                                                      # a few battle scratches
    c_th, c_z = rng.uniform(-180, 180), rng.uniform(0.875, 0.985)
    ang, ln = rng.uniform(-0.9, 0.9), rng.uniform(4, 13)
    along = wrapd(deg, c_th) * np.cos(ang) + (z - c_z) * 900 * np.sin(ang)
    across = -wrapd(deg, c_th) * np.sin(ang) + (z - c_z) * 900 * np.cos(ang)
    lum += rng.choice([0.07, -0.05]) * np.exp(-(across / 0.45) ** 2) * (np.abs(along) < ln)

steel = np.array([0.80, 0.82, 0.89])                                  # sRGB, matches the body's blue-grey plate
col = steel[None, None, :] * lum[..., None]
warm = np.clip(lum - 1.0, 0, 1)[..., None] * np.array([0.10, 0.07, 0.0]) # highlights lean warm white
cool = np.clip(0.85 - lum, 0, 1)[..., None] * np.array([-0.05, -0.02, 0.05])  # shadows lean blue
col = np.clip(col + warm + cool, 0, 1)
strip = vv < 0.09
col[strip] = np.array([0.045, 0.045, 0.06])                              # slit, holes, mail
col[strip & (uu > 0.3) & (uu < 0.7)] = np.array([0.80, 0.83, 0.88])      # rivet heads
lin = np.where(col <= 0.04045, col / 12.92, ((col + 0.055) / 1.055) ** 2.4)
rgba = np.concatenate([lin, np.ones((N, N, 1))], axis=2).astype(np.float32)
img = bpy.data.images.new("Knight_Helmet_Painted", N, N, alpha=False)
img.pixels.foreach_set(rgba.ravel())
img.filepath_raw = OUT_TEX
img.file_format = 'PNG'
img.save()

# ---------------------------------------------------------------- materials (render preview only; Unity uses Village Triplanar)
def lit_material(name, image, metallic, rough):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes["Principled BSDF"]
    t = nt.nodes.new("ShaderNodeTexImage")
    t.image = image
    nt.links.new(t.outputs["Color"], b.inputs["Base Color"])
    b.inputs["Metallic"].default_value = metallic
    b.inputs["Roughness"].default_value = rough
    return m


me.materials.append(lit_material("M_Knight_Helmet", img, 0.25, 0.5))
body_img = bpy.data.images.load(KNIGHT_TEX)
knight.data.materials.clear()
knight.data.materials.append(lit_material("Knight_Body_Preview", body_img, 0.1, 0.6))

# ---------------------------------------------------------------- review shots
scene = bpy.context.scene
for eng in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE"):
    try:
        scene.render.engine = eng
        break
    except TypeError:
        pass
scene.render.resolution_x, scene.render.resolution_y = 900, 900
scene.render.film_transparent = False
world = bpy.data.worlds.new("W")
scene.world = world
world.use_nodes = True
world.node_tree.nodes["Background"].inputs[0].default_value = (0.20, 0.035, 0.03, 1)
world.node_tree.nodes["Background"].inputs[1].default_value = 0.9
try:
    scene.view_settings.view_transform = 'Standard'
except Exception:
    pass


def light(name, loc, energy, color=(1, 1, 1)):
    d = bpy.data.lights.new(name, 'SUN')
    d.energy = energy
    d.color = color
    o = bpy.data.objects.new(name, d)
    scene.collection.objects.link(o)
    o.location = loc
    o.rotation_euler = (Vector((0, 0, 0.9)) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    return o


light("Key", (-2.0, -2.5, 3.0), 3.2, (1.0, 0.96, 0.9))
light("Fill", (2.5, -1.5, 1.2), 1.0, (0.85, 0.9, 1.0))
light("Rim", (1.0, 3.0, 2.5), 1.6)
cam_d = bpy.data.cameras.new("Cam")
cam = bpy.data.objects.new("Cam", cam_d)
scene.collection.objects.link(cam)
scene.camera = cam
cam_d.lens = 85


def shot(name, yaw_deg, pitch_deg, target, dist):
    yaw, pitch = math.radians(yaw_deg), math.radians(pitch_deg)
    # yaw 0 = straight in front of the knight (who faces -Y); positive yaw swings towards his right (-X)
    d = Vector((-math.sin(yaw) * math.cos(pitch), -math.cos(yaw) * math.cos(pitch), math.sin(pitch)))
    cam.location = Vector(target) + d * dist
    cam.rotation_euler = (Vector(target) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    scene.render.filepath = os.path.join(SHOTS, name + ".png")
    bpy.ops.render.render(write_still=True)


bust = (0, 0.0, 0.84)
head = (0, 0.0, 0.92)
shot("helmet_portrait_angle", 28, 4, bust, 1.55)
shot("helmet_front", 0, 0, head, 0.95)
shot("helmet_34_left", -40, 8, head, 0.95)
shot("helmet_side", 90, 0, head, 0.95)
shot("helmet_back", 150, 10, head, 0.95)
shot("helmet_game_camera", 20, 48, (0, 0, 0.6), 3.2)
helmet.hide_render = True
shot("old_portrait_angle", 28, 4, bust, 1.55)
helmet.hide_render = False

# ---------------------------------------------------------------- save + export
for im in list(bpy.data.images):
    if im.source == 'FILE' and not os.path.exists(bpy.path.abspath(im.filepath)): bpy.data.images.remove(im)
bpy.ops.file.pack_all()
bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
bpy.ops.object.select_all(action='DESELECT')
helmet.select_set(True)
bpy.context.view_layer.objects.active = helmet
bpy.ops.export_scene.fbx(filepath=OUT_FBX, use_selection=True, object_types={'MESH'}, mesh_smooth_type='OFF',
                         axis_forward='-Z', axis_up='Y', apply_unit_scale=True, bake_space_transform=False,
                         add_leaf_bones=False, bake_anim=False, path_mode='STRIP')
print("[Helmet] wrote", OUT_FBX, OUT_TEX, OUT_BLEND)
