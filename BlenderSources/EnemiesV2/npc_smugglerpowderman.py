# Smuggler Powderman: heavy sapper with knit hood-cap & brass soot goggles, waxed leather apron, diagonal chest bandolier
# carrying 3 black powder bombs with glowing orange fuses (_Emit), heavy gloves & boots, soot smudges on face and tunic.
# Run: blender -b NPC_SharedKit.blend --factory-startup --python npc_smugglerpowderman.py
import bpy, bmesh, sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from ev2_common import *
npc_common, npc_build = redirect_kit()
from npc_vargrave import *

NAME = "SmugglerPowderman"


def build():
    guard(NAME)
    C = Char(NAME, "M")
    hz = C.bone("Head").z
    nz = C.bone("neck_01").z
    wz = C.bone("spine_01").z
    cz = C.bone("calf_l").z
    ex = C.bone("lowerarm_l").x
    sp3 = C.bone("spine_03")

    # Knit cap + brass goggles pushed onto forehead
    cap = C.shell(
        "cap",
        lambda c, n: (c.z > hz + 0.13) or (c.z > hz + 0.075 and c.y > -0.015),
        offset=0.012,
        smooth=1,
    )
    bmg = bmesh.new()
    # Goggle strap + twin circular brass lenses on forehead
    ring_pts = []
    for i in range(13):
        a = -0.35 * math.pi + 1.7 * math.pi * (i / 12.0)
        ring_pts.append(Vector((math.sin(a) * 0.095, -math.cos(a) * 0.108, hz + 0.145)))
    tube(bmg, ring_pts, [0.008] * len(ring_pts), sides=4, cap0=False, tip=False)
    for sg in (-1, 1):
        gx, gy, gz = 0.036 * sg, -0.105, hz + 0.145
        tube(bmg, [Vector((gx, gy + 0.008, gz)), Vector((gx, gy - 0.016, gz))], [0.022, 0.022], sides=8, tip=False)
    C.new_mesh(f"{NAME}_Goggles", bmg, "brass", [("Head", 1.0)])

    # Heavy shirt + waxed apron + trousers + boots + gloves (solid shirt shell so no skin pokes through)
    shirt = C.shell("shirt", lambda c, n: (wz - 0.02 < c.z < nz + 0.015) and abs(c.x) < ex + 0.08, offset=0.018, smooth=0)
    apron = C.take("T4_Apron_M", "apron")
    pants = C.shell("pants", lambda c, n: cz - 0.10 < c.z < wz + 0.04 and abs(c.x) < 0.25, offset=0.013, smooth=0)
    C.take("P_Belt_M", "belt")
    gloves = C.take("P_Gloves_M", "glove")
    boots = C.take("P_Boots_M", "boot")

    # Diagonal bandolier strap + 3 hip/chest powder bombs with lit fuse tips
    bmb = bmesh.new()
    strap_pts = [
        Vector((-0.14, -0.09, sp3.z + 0.08)),
        Vector((-0.05, -0.14, sp3.z - 0.04)),
        Vector((0.06, -0.15, wz + 0.06)),
        Vector((0.16, 0.01, wz + 0.01)),
        Vector((0.06, 0.15, wz + 0.06)),
        Vector((-0.06, 0.13, sp3.z + 0.05)),
        Vector((-0.14, -0.09, sp3.z + 0.08)),
    ]
    tube(bmb, strap_pts, [0.018] * len(strap_pts), sides=4, tip=False)
    C.new_mesh(f"{NAME}_Bandolier", bmb, "belt", [("spine_02", 0.6), ("spine_03", 0.4)])

    bombs_pos = [
        Vector((-0.07, -0.155, sp3.z - 0.02)),
        Vector((0.01, -0.165, (sp3.z + wz) * 0.5 + 0.02)),
        Vector((0.09, -0.155, wz + 0.08)),
    ]
    bm_bomb = bmesh.new()
    bm_fuse = bmesh.new()
    for bp in bombs_pos:
        bmesh.ops.create_icosphere(bm_bomb, subdivisions=1, radius=0.042)
        for v in bm_bomb.verts[-12:]:
            v.co += bp
        cone(bm_fuse, bp + Vector((0, -0.015, 0.040)), Vector((0.2, -0.3, 1.0)), 0.032, 0.008, sides=4)
    C.new_mesh(f"{NAME}_Bombs", bm_bomb, "iron", [("spine_02", 0.65), ("spine_03", 0.35)])
    C.new_mesh(f"{NAME}_Fuses", bm_fuse, "fuse", [("spine_02", 0.65), ("spine_03", 0.35)])

    C.eyes()
    C.body(
        hide_under=[shirt, apron, pants, boots, gloves],
        dist=0.055,
        drop=lambda c, n: (0.24 < c.z < nz - 0.015 and abs(c.x) < ex + 0.06),
    )

    def paint(ctx):
        P = ctx["P"]
        shp = P.shape[:2]
        sm = mask_of(ctx, "skin")
        ap = mask_of(ctx, "apron")
        sh = mask_of(ctx, "shirt")
        bm = mask_of(ctx, "brass")
        fm = mask_of(ctx, "fuse")
        im = mask_of(ctx, "iron")

        nz1 = EP.vnoise(shp, 24, 9, 2)
        # Waxed leather patina + soot across lower apron and rolled sleeves
        paint_where(ctx, ap & (nz1 > 0.56), "2B211A", 0.6)
        paint_where(ctx, sh & (nz1 > 0.64), "4A463E", 0.45)
        paint_where(ctx, sm & (P[..., 1] < -0.04) & (nz1 > 0.68), "4E433A", 0.55)

        # Cyan glass sheen in goggle lenses
        for sg in (-1, 1):
            d_g = np.sqrt((P[..., 0] - 0.036 * sg) ** 2 + (P[..., 2] - (hz + 0.145)) ** 2)
            paint_where(ctx, bm & (P[..., 1] < -0.112) & (d_g < 0.016), "6898AA")

        # Silver bands around iron bombs
        paint_where(ctx, im & (nz1 > 0.68), "5E646E", 0.45)

        # Glowing orange embers on fuse tips
        emit = np.zeros(shp, dtype=np.float32)
        glow_tip = fm & (P[..., 2] > wz + 0.06)
        paint_where(ctx, fm, "FF7A1A")
        emit[fm] = 0.95
        ctx["emit"] = emit
        glow = np.zeros(shp, dtype=np.float32)
        glow[glow_tip] = 1.0
        ctx["glow"] = glow

    pal = {
        "cap": "3C4448",
        "brass": "A88438",
        "shirt": "8D826E",
        "apron": "4A3527",
        "pants": "32302E",
        "belt": "241C16",
        "glove": "282422",
        "boot": "2A211B",
        "iron": "262A30",
        "fuse": "FF8B28",
        "skin": "CFA388",
        "brow": "3A2C22",
        "eye": "ECE5D6",
        "iris": "4E4634",
        "lip_col": "8E5A4E",
    }
    for o, _ in C.parts:
        o.hide_viewport = False
        o.hide_set(False)
    C.finish(pal, paint, target=4400, export=False)
    C.export()
    fin = D.objects[NAME]
    print("TRIS", NAME, tri_count(fin))
    sheet_render([fin], NAME)
    sheet_render([fin], NAME + "_game", views=((25, 50), (155, 50)), res=(220, 300), pad=1.6)


build()
