# Castle of Dice: low-poly people of "A Rose for Vargrave" -> D:/Unity/Blender_Scenes/AssetLibrary/"Low poly NPCs.blend".
# Copy of AssetLibrary/build_npcs_vargrave.py (needs cod_lowpoly.py and cod_enemies.py from that folder next to it).
# First run:  blender -b --factory-startup -P build_npcs_vargrave.py -- <out.blend> <render_dir>
# Rebuild:    blender -b "Low poly NPCs.blend" -P build_npcs_vargrave.py -- <out.blend> <render_dir>
# Every character: A-pose, facing -Y, feet at the origin, ~1.6-1.85 m, rigid-skinned to "<Name>_Rig" (the mummy's
# humanoid bone names) with actions <Name>_Idle / _Talk / _Walk / _Attack / _Death (fake user, bone-only).
import bpy, bmesh, math, os, sys
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import importlib, cod_lowpoly as C, cod_enemies as E
importlib.reload(C); importlib.reload(E)
from cod_lowpoly import box, ball, tube_round, cone

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else bpy.data.filepath
RDIR = argv[1] if len(argv) > 1 else None
scene = bpy.context.scene
if not bpy.data.filepath:
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)


# ---------- materials (sRGB picks from the concepts) ----------
def mat(name, rgb, rough=0.8, metal=0.0, emit=0.0):
    lin = tuple(c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in rgb)
    mn = "M_NPC_" + name
    m = bpy.data.materials.get(mn) or bpy.data.materials.new(mn)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = (*lin, 1)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    b.inputs["Emission Color"].default_value = (*lin, 1)
    b.inputs["Emission Strength"].default_value = emit
    m.diffuse_color = (*lin, 1)
    C.MATS[name] = m
    return name

for n, c, *rest in [
    ("SkinPale", (0.90, 0.88, 0.89)), ("SkinFair", (0.95, 0.82, 0.72)), ("SkinOld", (0.87, 0.78, 0.62)),
    ("SkinWarm", (0.86, 0.68, 0.55)), ("SkinGrey", (0.88, 0.86, 0.84)),
    ("Eye", (0.12, 0.08, 0.07)), ("EyeRed", (0.80, 0.08, 0.12), 0.5, 0.0, 1.5), ("EyeGreen", (0.25, 0.45, 0.22)),
    ("EyeAmber", (1.0, 0.62, 0.12), 0.5, 0.0, 3.0), ("Brow", (0.16, 0.12, 0.10)), ("Lip", (0.70, 0.40, 0.42)),
    ("Fang", (0.96, 0.95, 0.92)),
    ("HairBlack", (0.15, 0.14, 0.17)), ("HairRed", (0.70, 0.30, 0.14)), ("HairCopper", (0.82, 0.40, 0.20)),
    ("HairGrey", (0.70, 0.70, 0.70)), ("HairBrown", (0.38, 0.25, 0.15)),
    ("Crimson", (0.55, 0.10, 0.15)), ("CrimsonDark", (0.30, 0.06, 0.10)), ("Charcoal", (0.20, 0.19, 0.22)),
    ("Vest", (0.27, 0.25, 0.30)), ("Shirt", (0.93, 0.91, 0.86)), ("Ruby", (0.75, 0.05, 0.12), 0.3, 0.0, 0.6),
    ("Silver", (0.80, 0.82, 0.86), 0.35, 0.8), ("Gold", (0.85, 0.66, 0.30), 0.4, 0.7), ("Boot", (0.12, 0.10, 0.10)),
    ("Leather", (0.42, 0.28, 0.18)), ("LeatherDark", (0.26, 0.17, 0.11)),
    ("Teal", (0.24, 0.44, 0.38)), ("Apron", (0.80, 0.66, 0.46)), ("Cream", (0.92, 0.89, 0.82)),
    ("Brass", (0.75, 0.58, 0.28), 0.4, 0.6), ("Lens", (0.55, 0.85, 0.85), 0.2, 0.0, 0.6),
    ("PotionGreen", (0.35, 0.80, 0.40), 0.3, 0.0, 1.0), ("PotionPink", (0.80, 0.40, 0.75), 0.3, 0.0, 1.0),
    ("PotionBlue", (0.40, 0.70, 0.90), 0.3, 0.0, 1.0),
    ("Moss", (0.36, 0.48, 0.30)), ("MossDark", (0.25, 0.34, 0.20)), ("Plum", (0.45, 0.36, 0.52)),
    ("Toadstool", (0.80, 0.22, 0.16)), ("Wood", (0.45, 0.34, 0.24)), ("LanternGlow", (0.75, 0.95, 0.45), 0.4, 0.0, 4.0),
    ("Mustard", (0.85, 0.68, 0.36)), ("Sack", (0.55, 0.40, 0.28)), ("Herb", (0.38, 0.62, 0.30)),
    ("RobeBlack", (0.20, 0.19, 0.21)), ("RobeGrey", (0.30, 0.29, 0.31)), ("Orange", (0.90, 0.48, 0.18)),
    ("OrangeDark", (0.60, 0.28, 0.08)), ("PumpkinGlow", (1.0, 0.65, 0.15), 0.5, 0.0, 4.0), ("Vine", (0.30, 0.42, 0.20)),
    ("Ragged", (0.48, 0.42, 0.34)), ("RaggedDark", (0.33, 0.29, 0.24)), ("Blue", (0.34, 0.42, 0.55)),
]:
    mat(n, c, *rest)


# ---------- skeleton (same names and proportions as the mummy, scaled per character) ----------
def skeleton(h):
    k = h / 1.80
    def V(x, y, z): return Vector((x * k, y * k, z * k))
    a = math.radians(40)
    ad = {s: Vector((s * math.cos(a), 0, -math.sin(a))) for s in (1, -1)}
    SH = {s: V(s * 0.19, 0, 1.43) for s in (1, -1)}
    EL = {s: SH[s] + ad[s] * 0.28 * k for s in (1, -1)}
    WR = {s: EL[s] + ad[s] * 0.26 * k for s in (1, -1)}
    HE = {s: WR[s] + ad[s] * 0.17 * k for s in (1, -1)}
    HIP = {s: V(s * 0.10, 0, 0.92) for s in (1, -1)}
    KN = {s: V(s * 0.11, -0.01, 0.50) for s in (1, -1)}
    AN = {s: V(s * 0.12, 0.0, 0.09) for s in (1, -1)}
    TO = {s: V(s * 0.125, -0.15, 0.03) for s in (1, -1)}
    bones = [("Hips", V(0, 0, 0.92), V(0, 0, 1.02), None), ("Spine", V(0, 0, 1.02), V(0, 0, 1.20), "Hips"),
             ("Chest", V(0, 0, 1.20), V(0, 0, 1.45), "Spine"), ("Neck", V(0, 0, 1.45), V(0, 0, 1.55), "Chest"),
             ("Head", V(0, 0, 1.55), V(0, 0, 1.80), "Neck")]
    for s, x in ((1, ".L"), (-1, ".R")):
        bones += [("UpperArm" + x, SH[s], EL[s], "Chest"), ("LowerArm" + x, EL[s], WR[s], "UpperArm" + x),
                  ("Hand" + x, WR[s], HE[s], "LowerArm" + x), ("UpperLeg" + x, HIP[s], KN[s], "Hips"),
                  ("LowerLeg" + x, KN[s], AN[s], "UpperLeg" + x), ("Foot" + x, AN[s], TO[s], "LowerLeg" + x)]
    return k, ad, SH, EL, WR, HE, HIP, KN, AN, bones


def oval(P, layers, m, sides=8, y=0.0, caps=(True, True), x=0.0):
    """faceted oval column from [(z, rx, ry)] (rx 0 = point)"""
    rings = []
    for z, rx, ry in layers:
        if rx <= 1e-9:
            rings.append(P.v((x, y, z))); continue
        rings.append([P.v((x + rx * math.cos(2 * math.pi * i / sides + math.pi / sides),
                           y + ry * math.sin(2 * math.pi * i / sides + math.pi / sides), z)) for i in range(sides)])
    for a, b in zip(rings, rings[1:]):
        if isinstance(a, list) and isinstance(b, list):
            for i in range(sides):
                j = (i + 1) % sides
                P.face([a[i], a[j], b[j], b[i]], m)
        elif isinstance(a, list):
            for i in range(sides):
                P.face([a[i], a[(i + 1) % sides], b], m)
        elif isinstance(b, list):
            for i in range(sides):
                P.face([b[(i + 1) % sides], b[i], a], m)
    if caps[0] and isinstance(rings[0], list): P.face(list(reversed(rings[0])), m)
    if caps[1] and isinstance(rings[-1], list): P.face(rings[-1], m)


def panel(P, pts, m, t=0.008):
    """flat plate from 3D points (front face toward -Y), thickness t toward +Y"""
    f = [P.v(Vector(p)) for p in pts]
    b = [P.v(Vector(p) + Vector((0, t, 0))) for p in pts]
    P.face(f, m); P.face(list(reversed(b)), m)
    n = len(pts)
    for i in range(n):
        j = (i + 1) % n
        P.face([f[j], f[i], b[i], b[j]], m)


# ---------- one person ----------
def person(name, spec):
    h = spec.get("height", 1.75)
    k, ad, SH, EL, WR, HE, HIP, KN, AN, bones = skeleton(h)
    idx = {b[0]: i for i, b in enumerate(bones)}
    P = E.SkinPart(idx)
    skin, s2 = spec["skin"], spec.get("skin2", spec["skin"])
    torso, waist = spec["torso"], spec.get("waist", spec["torso"])
    w = spec.get("width", 1.0) * k
    z = lambda v: v * k

    # legs / skirt
    P.set_bone("Hips")
    skirt = spec.get("skirt")
    if skirt:
        top, bottom, m = skirt
        oval(P, [(z(0.06), bottom * w, bottom * 0.75 * w), (z(0.5), (top + bottom) * 0.5 * w, (top + bottom) * 0.37 * w),
                 (z(1.02), top * w, top * 0.72 * w)], m, 10)
        for s in (1, -1):   # feet peeking out
            P.set_bone("Foot" + (".L" if s > 0 else ".R"))
            box(P, (AN[s].x, -0.08 * k, z(0.04)), (0.10 * k, 0.24 * k, 0.08 * k), spec.get("boot", "Boot"), 0.8)
    else:
        oval(P, [(z(0.86), 0.15 * w, 0.10 * w), (z(1.02), 0.16 * w, 0.11 * w)], spec.get("pants", "Charcoal"), 8)
        for s, x in ((1, ".L"), (-1, ".R")):
            P.set_bone("UpperLeg" + x)
            tube_round(P, [HIP[s] + Vector((0, 0, 0.03 * k)), KN[s]], 0.075 * w, spec.get("pants", "Charcoal"), 7, 0.06 * w)
            P.set_bone("LowerLeg" + x)
            tube_round(P, [KN[s], AN[s] + Vector((0, 0, 0.12 * k))], 0.06 * w, spec.get("pants", "Charcoal"), 7, 0.05 * w)
            tube_round(P, [AN[s] + Vector((0, 0, 0.2 * k)), AN[s]], 0.065 * w, spec.get("boot", "Boot"), 7, 0.058 * w)
            P.set_bone("Foot" + x)
            box(P, (AN[s].x, -0.06 * k, z(0.04)), (0.10 * k, 0.24 * k, 0.08 * k), spec.get("boot", "Boot"), 0.8)

    # body
    P.set_bone("Spine")
    oval(P, [(z(0.98), 0.15 * w, 0.10 * w), (z(1.12), 0.14 * w, 0.095 * w), (z(1.24), 0.16 * w, 0.105 * w)], waist, 8)
    if spec.get("belt"):
        oval(P, [(z(1.06), 0.152 * w, 0.104 * w), (z(1.10), 0.152 * w, 0.104 * w)], spec["belt"], 8)
        box(P, (0, -0.105 * w, z(1.08)), (0.05 * k, 0.012, 0.045 * k), "Gold")
    P.set_bone("Chest")
    oval(P, [(z(1.18), 0.15 * w, 0.10 * w), (z(1.30), 0.19 * w, 0.12 * w), (z(1.41), 0.20 * w, 0.115 * w),
             (z(1.47), 0.14 * w, 0.09 * w), (z(1.49), 0.06 * w, 0.05 * w)], torso, 8)
    for f in spec.get("front", []):   # vest, apron bib, sash: flat plates on the chest
        f(P, k, w)
    P.set_bone("Neck")
    tube_round(P, [Vector((0, 0, z(1.44))), Vector((0, 0.005, z(1.57)))], 0.05 * k, skin, 6, 0.045 * k)

    # head
    P.set_bone("Head")
    hw = spec.get("head_w", 1.0)
    oval(P, [(z(1.53), 0.055 * k, 0.065 * k), (z(1.57), 0.085 * k * hw, 0.095 * k), (z(1.65), 0.098 * k * hw, 0.108 * k),
             (z(1.73), 0.095 * k * hw, 0.105 * k), (z(1.78), 0.078 * k * hw, 0.088 * k), (z(1.81), 0.0, 0.0)], skin, 8)
    eye = spec.get("eye", "Eye")
    for ex in (-0.034, 0.034):
        box(P, (ex * k, -0.102 * k, z(1.672)), (0.026 * k, 0.010 * k, 0.012 * k), eye)
        box(P, (ex * k, -0.104 * k, z(1.697)), (0.032 * k, 0.010 * k, 0.007 * k), spec.get("brow", "Brow"))
    cone(P, (0, -0.10 * k, z(1.66)), (0, -1, -0.6), 0.016 * k, spec.get("nose", 0.03) * k, s2, 4)
    box(P, (0, -0.101 * k, z(1.605)), (0.034 * k, 0.010 * k, 0.008 * k), spec.get("mouth", "Lip"))
    if spec.get("fangs"):
        for fx in (-0.01, 0.01):
            cone(P, (fx * k, -0.104 * k, z(1.602)), (0, 0, -1), 0.005 * k, 0.014 * k, "Fang", 3)
    for hfn in spec.get("hair", []):
        hfn(P, k)

    # arms
    for s, x in ((1, ".L"), (-1, ".R")):
        up, lo = spec.get("sleeve", (torso, torso))
        P.set_bone("UpperArm" + x)
        ball(P, SH[s], 0.058 * w, spec.get("shoulder", up), 6, 4)
        tube_round(P, [SH[s], EL[s]], 0.05 * w, up, 6, 0.045 * w)
        P.set_bone("LowerArm" + x)
        tube_round(P, [EL[s], WR[s]], 0.045 * w, lo, 6, 0.038 * w)
        if spec.get("cuff"):
            tube_round(P, [WR[s] - ad[s] * 0.05 * k, WR[s]], 0.046 * w, spec["cuff"], 6, 0.046 * w)
        P.set_bone("Hand" + x)
        tube_round(P, [WR[s], WR[s] + ad[s] * 0.11 * k], 0.034 * k, spec.get("hand", skin), 6, 0.026 * k)
        cone(P, WR[s] + ad[s] * 0.04 * k + Vector((0, -0.03 * k, 0)), ad[s] + Vector((0, -0.6, 0.3)), 0.012 * k, 0.05 * k,
             spec.get("hand", skin), 4)
    for extra in spec.get("extras", []):
        extra(P, k, w, SH, EL, WR, HE, ad)
    P.flush()
    return P, bones


# ---------- costume pieces ----------
def hair_slick(m):
    def f(P, k):
        oval(P, [(1.62 * k, 0.104 * k, 0.112 * k), (1.73 * k, 0.106 * k, 0.116 * k), (1.80 * k, 0.088 * k, 0.098 * k),
                 (1.84 * k, 0.0, 0.0)], m, 8, y=0.01 * k)
        panel(P, [(-0.07 * k, -0.11 * k, 1.78 * k), (0.07 * k, -0.11 * k, 1.78 * k), (0.0, -0.115 * k, 1.70 * k)], m)  # widow's peak
        for s in (1, -1):
            box(P, (s * 0.1 * k, -0.02 * k, 1.66 * k), (0.02 * k, 0.05 * k, 0.09 * k), m)
    return f

def hair_long(m, length=0.30, bangs=True):
    def f(P, k):
        oval(P, [(1.80 * k - length * k, 0.11 * k, 0.07 * k), (1.62 * k, 0.12 * k, 0.12 * k), (1.75 * k, 0.11 * k, 0.12 * k),
                 (1.83 * k, 0.085 * k, 0.095 * k), (1.86 * k, 0.0, 0.0)], m, 8, y=0.02 * k, caps=(True, False))
        if bangs:
            panel(P, [(-0.09 * k, -0.105 * k, 1.80 * k), (0.09 * k, -0.105 * k, 1.80 * k), (0.06 * k, -0.11 * k, 1.72 * k),
                      (-0.06 * k, -0.11 * k, 1.73 * k)], m)
    return f

def hair_buns(m, gem="Herb"):
    def f(P, k):
        oval(P, [(1.66 * k, 0.106 * k, 0.112 * k), (1.76 * k, 0.104 * k, 0.112 * k), (1.83 * k, 0.07 * k, 0.08 * k),
                 (1.85 * k, 0.0, 0.0)], m, 8, y=0.012 * k)
        for s in (1, -1):
            ball(P, (s * 0.10 * k, 0.0, 1.82 * k), 0.055 * k, m, 6, 4)
            ball(P, (s * 0.08 * k, -0.04 * k, 1.84 * k), 0.012 * k, gem, 4, 3)
    return f

def braid(m, tie="Herb"):
    def f(P, k):
        for i in range(7):
            ball(P, (0.06 * k - i * 0.008 * k, -0.06 * k - i * 0.004 * k, (1.55 - i * 0.065) * k), 0.032 * k, m, 6, 3)
        ball(P, (0.005 * k, -0.09 * k, 1.08 * k), 0.016 * k, tie, 4, 3)
    return f

def goggles(P, k):
    oval(P, [(1.77 * k, 0.11 * k, 0.118 * k), (1.80 * k, 0.11 * k, 0.118 * k)], "LeatherDark", 8)
    for s in (1, -1):
        tube_round(P, [Vector((s * 0.04 * k, -0.11 * k, 1.785 * k)), Vector((s * 0.04 * k, -0.14 * k, 1.785 * k))], 0.03 * k, "Brass", 8)
        box(P, (s * 0.04 * k, -0.142 * k, 1.785 * k), (0.04 * k, 0.004, 0.04 * k), "Lens")

def witch_hat(P, k):
    oval(P, [(1.77 * k, 0.26 * k, 0.24 * k), (1.80 * k, 0.24 * k, 0.22 * k)], "MossDark", 10)
    oval(P, [(1.79 * k, 0.12 * k, 0.12 * k), (1.84 * k, 0.12 * k, 0.12 * k)], "Crimson", 8)
    tube_round(P, [Vector((0, 0, 1.8 * k)), Vector((0.01 * k, 0.01 * k, 1.96 * k)), Vector((0.06 * k, 0.05 * k, 2.06 * k))],
               0.12 * k, "MossDark", 7, 0.0)
    ball(P, (0.05 * k, -0.1 * k, 1.9 * k), 0.035 * k, "Toadstool", 6, 3)
    tube_round(P, [Vector((0.05 * k, -0.1 * k, 1.86 * k)), Vector((0.05 * k, -0.1 * k, 1.9 * k))], 0.01 * k, "Cream", 4)

def grey_hair(P, k):
    oval(P, [(1.50 * k, 0.12 * k, 0.08 * k), (1.62 * k, 0.118 * k, 0.12 * k), (1.77 * k, 0.11 * k, 0.12 * k)], "HairGrey", 8,
         y=0.02 * k, caps=(True, False))

def pumpkin_crown(P, k):
    oval(P, [(1.79 * k, 0.105 * k, 0.115 * k), (1.84 * k, 0.11 * k, 0.12 * k)], "Orange", 8)
    for i in range(5):
        a = -0.6 + i * 0.3
        cone(P, (math.sin(a) * 0.105 * k, -math.cos(a) * 0.105 * k, 1.83 * k), (0, 0, 1), 0.02 * k, 0.09 * k, "Orange", 4)
        ball(P, (math.sin(a) * 0.105 * k, -math.cos(a) * 0.105 * k, 1.94 * k), 0.01 * k, "PumpkinGlow", 4, 3)

def hood_hair(P, k):
    # hair falling behind the face (shifted back so the face stays clear)
    oval(P, [(1.40 * k, 0.12 * k, 0.09 * k), (1.62 * k, 0.118 * k, 0.10 * k), (1.80 * k, 0.105 * k, 0.10 * k)], "HairBlack", 8,
         y=0.05 * k, caps=(True, False))


def vest_front(P, k, w):
    panel(P, [(-0.08 * w, -0.118 * w, 1.42 * k), (0.08 * w, -0.118 * w, 1.42 * k), (0.07 * w, -0.112 * w, 1.0 * k),
              (0.0, -0.112 * w, 0.96 * k), (-0.07 * w, -0.112 * w, 1.0 * k)], "Vest")
    panel(P, [(-0.035 * w, -0.125 * w, 1.47 * k), (0.035 * w, -0.125 * w, 1.47 * k), (0.0, -0.124 * w, 1.36 * k)], "Shirt")
    ball(P, (0, -0.132 * w, 1.42 * k), 0.018 * k, "Ruby", 6, 3)
    for zz in (1.30, 1.22):
        ball(P, (0, -0.125 * w, zz * k), 0.01 * k, "Silver", 4, 3)

def apron_front(m, top=1.32, bottom=0.25):
    def f(P, k, w):
        panel(P, [(-0.09 * w, -0.125 * w, top * k), (0.09 * w, -0.125 * w, top * k), (0.13 * w, -0.2 * w, bottom * k),
                  (-0.13 * w, -0.2 * w, bottom * k)], m)
    return f

def potions(P, k, w):
    for x, m in ((-0.08, "PotionGreen"), (-0.03, "PotionPink"), (0.06, "PotionBlue")):
        ball(P, (x * w, -0.14 * w, 1.0 * k), 0.022 * k, m, 6, 3)

def orange_stripe(P, k, w):
    panel(P, [(-0.05 * w, -0.13 * w, 1.40 * k), (0.05 * w, -0.13 * w, 1.40 * k), (0.07 * w, -0.27 * w, 0.06 * k),
              (-0.07 * w, -0.27 * w, 0.06 * k)], "Orange")
    ball(P, (0, -0.15 * w, 1.33 * k), 0.035 * k, "PumpkinGlow", 6, 4)
    for zz in (0.9, 0.7, 0.5, 0.3):
        box(P, (0.01 * k, -0.135 * w - (1.4 - zz) * 0.13 * w, zz * k), (0.03 * k, 0.006, 0.02 * k), "Vine")

def plum_shawl(P, k, w):
    panel(P, [(-0.21 * w, -0.11 * w, 1.47 * k), (0.21 * w, -0.11 * w, 1.47 * k), (0.0, -0.13 * w, 1.18 * k)], "Plum")


def cape(collar=True):
    def f(P, k, w, SH, EL, WR, HE, ad):
        P.set_bone("Chest")
        # a long crimson cape hanging from the shoulders to the ankles
        oval(P, [(0.08 * k, 0.36 * w, 0.25 * w), (0.7 * k, 0.30 * w, 0.2 * w), (1.30 * k, 0.24 * w, 0.15 * w),
                 (1.47 * k, 0.18 * w, 0.12 * w)], "Crimson", 10, y=0.04 * k, caps=(False, False))
        if collar:
            for s in (1, -1):
                panel(P, [(s * 0.10 * w, 0.02 * k, 1.46 * k), (s * 0.20 * w, 0.0, 1.47 * k), (s * 0.24 * w, 0.06 * k, 1.78 * k),
                          (s * 0.14 * w, 0.08 * k, 1.72 * k)], "CrimsonDark", 0.012)
    return f

def staff(top_kind):
    def f(P, k, w, SH, EL, WR, HE, ad):
        # held upright beside the right hand as it hangs in the standing pose; it stays put with the body
        P.set_bone("Hips")
        hand = Vector((-0.40 * k, -0.07 * k, 0.9 * k))
        base = Vector((hand.x, hand.y - 0.02, 0.0))
        top = Vector((hand.x, hand.y - 0.02, 1.85 * k))
        tube_round(P, [base, top], 0.022 * k, "Wood", 6)
        if top_kind == "lantern":
            tube_round(P, [top, top + Vector((0.12 * k, 0, 0))], 0.015 * k, "Wood", 5)
            box(P, top + Vector((0.12 * k, 0, -0.12 * k)), (0.07 * k, 0.07 * k, 0.11 * k), "LanternGlow")
            box(P, top + Vector((0.12 * k, 0, -0.06 * k)), (0.08 * k, 0.08 * k, 0.015 * k), "LeatherDark")
        else:
            oval(P, [(top.z - 0.08 * k, 0.09 * k, 0.09 * k), (top.z, 0.12 * k, 0.11 * k), (top.z + 0.08 * k, 0.09 * k, 0.09 * k)],
                 "Orange", 8, y=top.y, x=top.x)
            for e in (-0.035, 0.035):
                box(P, (top.x + e * k, top.y - 0.11 * k, top.z + 0.01 * k), (0.03 * k, 0.01, 0.025 * k), "PumpkinGlow")
            box(P, (top.x, top.y - 0.11 * k, top.z - 0.035 * k), (0.07 * k, 0.01, 0.015 * k), "PumpkinGlow")
            cone(P, (top.x, top.y, top.z + 0.08 * k), (0.2, 0, 1), 0.015 * k, 0.06 * k, "Vine", 4)
    return f

def satchel(P, k, w, SH, EL, WR, HE, ad):
    P.set_bone("Spine")
    box(P, (-0.13 * w, -0.13 * w, 1.0 * k), (0.12 * k, 0.05 * k, 0.11 * k), "Leather")
    for x in (-0.16, -0.13, -0.1):
        cone(P, (x * w, -0.13 * w, 1.05 * k), (0, 0, 1), 0.01 * k, 0.05 * k, "Herb", 4)
    P.set_bone("Chest")
    tube_round(P, [Vector((-0.14 * w, -0.12 * w, 1.06 * k)), Vector((0.0, -0.125 * w, 1.25 * k)), Vector((0.16 * w, -0.08 * w, 1.45 * k))],
               0.012 * k, "LeatherDark", 4)

def brooch_star(P, k, w, SH, EL, WR, HE, ad):
    P.set_bone("Chest")
    ball(P, (-0.12 * w, -0.12 * w, 1.36 * k), 0.022 * k, "Silver", 6, 3)


SPECS = {
    "Casimir": dict(height=1.85, skin="SkinPale", skin2="SkinGrey", torso="Crimson", waist="Vest", eye="EyeRed", fangs=True,
                    pants="Charcoal", boot="Boot", sleeve=("Crimson", "Crimson"), cuff="Shirt", hand="SkinPale", belt="CrimsonDark",
                    shoulder="CrimsonDark", hair=[hair_slick("HairBlack")], front=[vest_front], extras=[cape(), brooch_star],
                    skirt=None, width=1.0),
    "Elowen": dict(height=1.70, skin="SkinFair", torso="Cream", waist="Teal", sleeve=("Cream", "Leather"), skirt=(0.17, 0.27, "Teal"),
                   hair=[hair_long("HairCopper", 0.42), goggles, braid("HairRed")], belt="LeatherDark",
                   front=[apron_front("Apron", 1.12, 0.12), potions], extras=[], mouth="Lip"),
    "GrannyBramble": dict(height=1.55, skin="SkinOld", torso="Moss", sleeve=("Plum", "Moss"), skirt=(0.16, 0.30, "Moss"),
                          eye="EyeGreen", nose=0.06, hair=[grey_hair, witch_hat], belt="LeatherDark", front=[plum_shawl],
                          extras=[staff("lantern")], shoulder="Plum", boot="LeatherDark", mouth="Brow"),
    "Tilda": dict(height=1.55, skin="SkinFair", torso="Cream", waist="Mustard", sleeve=("Cream", "Cream"), skirt=(0.15, 0.22, "Mustard"),
                  pants="Leather", hair=[hair_buns("HairCopper")], front=[apron_front("Leather", 1.25, 0.45)],
                  extras=[satchel], boot="LeatherDark", width=0.92),
    "MotherHollow": dict(height=1.85, skin="SkinGrey", torso="RobeBlack", sleeve=("RobeGrey", "RobeBlack"), skirt=(0.19, 0.36, "RobeBlack"),
                         eye="EyeAmber", hair=[hood_hair, pumpkin_crown], belt="LeatherDark", front=[orange_stripe],
                         extras=[staff("pumpkin")], shoulder="RobeGrey", cuff="Orange", mouth="CrimsonDark"),
    "PrisonerA": dict(height=1.75, skin="SkinWarm", torso="Ragged", sleeve=("Ragged", "SkinWarm"), pants="RaggedDark",
                      hair=[hair_long("HairBrown", 0.14, False)], belt="LeatherDark", boot="LeatherDark", extras=[]),
    "PrisonerB": dict(height=1.62, skin="SkinFair", torso="Blue", sleeve=("Blue", "Blue"), skirt=(0.15, 0.24, "RaggedDark"),
                      hair=[hair_long("HairBrown", 0.32)], belt="Leather", boot="LeatherDark", extras=[]),
}


# ---------- actions (bone-only, loopable idle and talk, short walk/attack/death) ----------
X, Y, Z = (1, 0, 0), (0, 1, 0), (0, 0, 1)
ARM_DOWN = 32  # the A-pose arms hang closer to the body while standing
REST = {"rot": [("UpperArm.L", Y, ARM_DOWN), ("UpperArm.R", Y, -ARM_DOWN), ("LowerArm.L", X, -12), ("LowerArm.R", X, -12)]}

def legs(ul, ll, ur, lr):
    return {"rot": [("UpperLeg.L", X, ul), ("LowerLeg.L", X, ll), ("UpperLeg.R", X, ur), ("LowerLeg.R", X, lr)]}

def actions_for(rig, n):
    M = E.merge
    idle = [(1, M(REST, {"rot": []})), (30, M(REST, {"rot": [("Chest", X, -2), ("Head", Z, 5), ("Head", X, -2)], "loc": {"Hips": (0, 0, 0.006)}})),
            (60, M(REST, {"rot": []}))]
    talk = [(1, M(REST, {"rot": []})),
            (12, M(REST, {"rot": [("UpperArm.R", X, -40), ("UpperArm.R", Z, 15), ("LowerArm.R", X, -40), ("Head", Z, -6)]})),
            (24, M(REST, {"rot": [("UpperArm.R", X, -30), ("UpperArm.R", Z, 25), ("LowerArm.R", X, -55), ("Hand.R", Z, 20), ("Head", X, 4)]})),
            (36, M(REST, {"rot": [("UpperArm.L", X, -25), ("LowerArm.L", X, -35), ("Head", Z, 6)]})),
            (48, M(REST, {"rot": []}))]
    walk = [(1, M(REST, legs(-22, 8, 18, 14), {"rot": [("UpperArm.L", X, 14), ("UpperArm.R", X, -14)]})),
            (9, M(REST, legs(-2, 30, -2, 6), {"loc": {"Hips": (0, 0, 0.015)}})),
            (17, M(REST, legs(18, 14, -22, 8), {"rot": [("UpperArm.L", X, -14), ("UpperArm.R", X, 14)]})),
            (25, M(REST, legs(-2, 6, -2, 30), {"loc": {"Hips": (0, 0, 0.015)}})),
            (33, M(REST, legs(-22, 8, 18, 14), {"rot": [("UpperArm.L", X, 14), ("UpperArm.R", X, -14)]}))]
    attack = [(1, M(REST, {"rot": []})),
              (8, M(REST, {"rot": [("Chest", Z, -20), ("UpperArm.R", X, -140), ("LowerArm.R", X, -30)]})),
              (13, M(REST, {"rot": [("Chest", Z, 18), ("Spine", X, 10), ("UpperArm.R", X, -70), ("UpperArm.R", Z, 40), ("LowerArm.R", X, -5)]})),
              (24, M(REST, {"rot": []}))]
    death = [(1, M(REST, {"rot": []})),
             (8, M(REST, {"rot": [("Spine", X, -12), ("Head", X, -15), ("UpperArm.L", X, -60), ("UpperArm.R", X, -60)]})),
             (18, M(legs(-80, 110, -84, 116), {"rot": [("Spine", X, 25), ("Head", X, 15)], "loc": {"Hips": (0, 0, -0.42)}})),
             (30, M(legs(-10, 20, -6, 14), {"rot": [("Hips", X, 85), ("Head", Z, 60), ("UpperArm.L", Z, -40), ("UpperArm.R", Z, 50)],
                                            "loc": {"Hips": (0, -0.3, -0.78)}}))]
    for suffix, keys, loop in (("Idle", idle, True), ("Talk", talk, True), ("Walk", walk, True), ("Attack", attack, False), ("Death", death, False)):
        E.make_action(rig, n + "_" + suffix, keys, loop)


# ---------- build ----------
built = []
for i, (n, spec) in enumerate(SPECS.items()):
    coll = E.clear_collection(n, scene)
    for a in [a for a in bpy.data.actions if a.name.startswith(n + "_")]:
        bpy.data.actions.remove(a)
    P, bones = person(n, spec)
    rig = E.make_rig(n + "_Rig", bones, coll)
    ob = E.finish_skinned(n, P, coll, rig, bones)
    for poly in ob.data.polygons:
        poly.use_smooth = False
    actions_for(rig, n)
    rig.location = (i * 1.2, 0, 0)
    ob["castle_of_dice"] = "A-pose, facing -Y, feet at origin, rigid-skinned to " + rig.name
    built.append((n, rig, ob))
    print(f"NPC {n}: {sum(len(p.vertices) - 2 for p in ob.data.polygons)} tris, {ob.dimensions.z:.2f} m tall")

if RDIR:
    os.makedirs(RDIR, exist_ok=True)
    cam = E.preview_rig(scene)
    for o in bpy.data.objects:
        if o.type in ("MESH", "ARMATURE"):
            o.hide_render = o.name not in {b[2].name for b in built}
    for n, rig, ob in built:
        rig.animation_data_create()
        rig.animation_data.action = bpy.data.actions[n + "_Idle"]
    scene.frame_set(1)
    span = (len(built) - 1) * 1.2
    E.shoot(scene, os.path.join(RDIR, "npcs_lineup.png"), (span / 2, 0, 0.95), span + 1.8, 2400, 900, (math.radians(90), 0, 0))
    E.shoot(scene, os.path.join(RDIR, "npcs_lineup_3q.png"), (span / 2, 0, 0.95), span + 2.2, 2400, 900,
            (math.radians(80), 0, math.radians(-25)))
bpy.ops.wm.save_as_mainfile(filepath=OUT)
print("NPCS_DONE", OUT)
