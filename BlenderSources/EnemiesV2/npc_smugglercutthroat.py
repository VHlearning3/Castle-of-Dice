# Smuggler Cutthroat: weathered coastal bandit with red-slate bandana + knotted tails, open linen shirt + dark leather
# vest, crimson waist sash + buckled belt & pouch, rolled sea-stained trousers, cuffed boots, stitched eye scar & stubble.
# Run: blender -b NPC_SharedKit.blend --factory-startup --python npc_smugglercutthroat.py
import bpy, bmesh, sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from ev2_common import *
npc_common, npc_build = redirect_kit()
from npc_vargrave import *

NAME = "SmugglerCutthroat"


def build():
    guard(NAME)
    C = Char(NAME, "M")
    hz = C.bone("Head").z
    nz = C.bone("neck_01").z
    wz = C.bone("spine_01").z
    hip = C.bone("pelvis").z
    cz = C.bone("calf_l").z
    ex = C.bone("lowerarm_l").x
    hx = C.bone("hand_l").x

    # Bandana skullcap + hanging knot tails at nape
    bandana = C.shell(
        "bandana",
        lambda c, n: (c.z > hz + 0.135) or (c.z > hz + 0.085 and c.y > -0.025),
        offset=0.011,
        smooth=1,
    )
    bmt = bmesh.new()
    for sg in (-1, 1):
        tube(
            bmt,
            [
                Vector((0.015 * sg, 0.085, hz + 0.10)),
                Vector((0.045 * sg, 0.115, hz + 0.055)),
                Vector((0.065 * sg, 0.125, hz - 0.015)),
            ],
            [0.018, 0.014, 0.004],
            sides=4,
        )
    knot_pts = [Vector((0, 0.082, hz + 0.102)), Vector((0, 0.105, hz + 0.095))]
    tube(bmt, knot_pts, [0.024, 0.020], sides=5, tip=False)
    C.new_mesh(f"{NAME}_BandanaTails", bmt, "bandana", [("Head", 1.0)])

    # Open chest shirt (rolled above elbows) + leather vest (non-overlapping radii so skin never pokes through)
    shirt = C.shell(
        "shirt",
        lambda c, n: (wz < c.z < nz + 0.015) and abs(c.x) < ex + 0.055 and not (c.y < 0.01 and c.z > nz - 0.14 and abs(c.x) < 0.052),
        offset=0.015,
        smooth=0,
    )
    vest = C.shell(
        "vest",
        lambda c, n: (wz - 0.03 < c.z < nz + 0.005) and abs(c.x) < 0.185 and not (c.y < 0.01 and abs(c.x) < 0.072),
        offset=0.025,
        smooth=0,
    )

    # Trousers + crimson waist sash + belt + pouch + cuffed boots + forearm bracers
    pants = C.shell("pants", lambda c, n: cz - 0.10 < c.z < wz + 0.04 and abs(c.x) < 0.25, offset=0.013, smooth=0)
    sash = C.shell("sash", lambda c, n: wz - 0.055 < c.z < wz + 0.055 and abs(c.x) < 0.22, offset=0.027, smooth=0)
    C.take("P_Belt_M", "belt")
    C.take("P_Pouch_M", "pouch")
    boots = C.take("P_Boots_M", "boot")
    C.shell("bracer", lambda c, n: ex + 0.06 < abs(c.x) < hx - 0.02, offset=0.015, smooth=0)

    C.eyes()
    C.body(
        hide_under=[shirt, vest, pants, boots],
        dist=0.055,
        drop=lambda c, n: (0.24 < c.z < wz - 0.02 and abs(c.x) < 0.24)
        or (wz <= c.z < nz - 0.02 and abs(c.x) < ex + 0.045 and (c.y > -0.01 or c.z < nz - 0.16 or abs(c.x) > 0.065)),
    )

    def paint(ctx):
        P = ctx["P"]
        shp = P.shape[:2]
        sm = mask_of(ctx, "skin")
        bm = mask_of(ctx, "bandana")
        vm = mask_of(ctx, "vest")
        pm = mask_of(ctx, "pants")
        shm = mask_of(ctx, "shirt")
        bt = mask_of(ctx, "belt")

        # Weathered fabric noise on bandana, shirt, pants, vest
        nz1 = EP.vnoise(shp, 22, 7, 2)
        paint_where(ctx, bm & (nz1 > 0.62), "5B2326", 0.55)
        paint_where(ctx, bm & (nz1 < 0.30), "361618", 0.45)
        paint_where(ctx, vm & (nz1 > 0.58), "2A231E", 0.5)
        # Vest brass studs down front edges
        for sz in (wz + 0.06, wz + 0.14, wz + 0.22, wz + 0.30):
            d_stud = np.minimum(
                np.sqrt((P[..., 0] - 0.088) ** 2 + (P[..., 2] - sz) ** 2),
                np.sqrt((P[..., 0] + 0.088) ** 2 + (P[..., 2] - sz) ** 2),
            )
            paint_where(ctx, vm & (P[..., 1] < 0.0) & (d_stud < 0.011), "B89242")

        # Sea-salt stain & dark hems on trousers
        paint_where(ctx, pm & (P[..., 2] < cz + 0.08), "262B30", 0.65)
        # Belt brass buckle
        paint_where(ctx, bt & (np.abs(P[..., 0]) < 0.032) & (P[..., 1] < 0), "C89D48")
        # Sweat/grime at shirt collar
        paint_where(ctx, shm & (nz1 > 0.60), "A89B82", 0.45)

        # Stubble beard + diagonal scar over right eye
        jaw = sm & (P[..., 1] < -0.02) & (P[..., 2] < hz + 0.065) & (P[..., 2] > hz - 0.02)
        paint_where(ctx, jaw & (nz1 > 0.38), "6E5548", 0.50)
        # Diagonal scar across +X eye (-X in screen)
        scar_d = np.abs((P[..., 0] + 0.032) * 0.8 + (P[..., 2] - (hz + 0.105)) * 0.6)
        scar_l = np.sqrt((P[..., 0] + 0.032) ** 2 + (P[..., 2] - (hz + 0.105)) ** 2)
        paint_where(ctx, sm & (P[..., 1] < -0.04) & (scar_d < 0.0022) & (scar_l < 0.032), "8A403C", 0.85)

    pal = {
        "bandana": "7A2828",
        "shirt": "C7BCA4",
        "vest": "382F29",
        "sash": "8F2D2C",
        "pants": "3E464D",
        "belt": "2E231B",
        "pouch": "5A412C",
        "boot": "362920",
        "bracer": "473527",
        "skin": "C89C7E",
        "brow": "2A211C",
        "eye": "ECE5D6",
        "iris": "4A3B28",
        "lip_col": "8E584B",
    }
    for o, _ in C.parts:
        o.hide_viewport = False
        o.hide_set(False)
    C.finish(pal, paint, target=4200, export=False)
    C.export()
    fin = D.objects[NAME]
    print("TRIS", NAME, tri_count(fin))
    sheet_render([fin], NAME)
    sheet_render([fin], NAME + "_game", views=((25, 50), (155, 50)), res=(220, 300), pad=1.6)


build()
