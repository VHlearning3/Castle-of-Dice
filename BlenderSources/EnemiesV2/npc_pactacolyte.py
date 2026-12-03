# Pact Acolyte (Archive Cellars): dark indigo-charcoal hooded cultist with pointed cowl, iron-bone pauldrons,
# pact scroll tube at belt, glowing violet eyes inside hood mask and violet arcane sigils along hem & stole (_Emit).
# Run: blender -b NPC_SharedKit.blend --factory-startup --python npc_pactacolyte.py
import bpy, bmesh, sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from ev2_common import *
npc_common, npc_build = redirect_kit()
from npc_vargrave import *

NAME = "PactAcolyte"


def build():
    guard(NAME)
    C = Char(NAME, "M")
    robe = C.take("T1_Robe_M", "robe")
    point_hood(C, robe, height=0.06, start=0.12)
    ragged_hem(robe, 0.58, amp=0.10, teeth=10)
    under = under_skirt(C)
    tun = tunic(C)
    mask = mask_plate(C)
    gloves = C.take("P_Gloves_M", "glove")
    boots = C.take("P_Boots_M", "boot")
    C.take("P_Belt_M", "belt")

    # Hanging pact scroll cylinder at left thigh + iron-rim shoulder plates
    bx = C.bone("thigh_l")
    bms = bmesh.new()
    tube(
        bms,
        [Vector((bx.x + 0.06, bx.y - 0.04, bx.z + 0.03)), Vector((bx.x + 0.075, bx.y - 0.04, bx.z - 0.14))],
        [0.022, 0.022],
        sides=7,
        tip=False,
    )
    C.new_mesh(f"{NAME}_Scroll", bms, "scroll", [("thigh_l", 1.0)])

    ua = C.bone("upperarm_l")
    for sg, side in ((1, "l"), (-1, "r")):
        spikes(
            C,
            f"pauldron_{side}",
            (sg * (ua.x + 0.01), ua.y, ua.z + 0.035),
            0.055,
            5,
            0.09,
            0.025,
            tilt_out=0.6,
            bone="clavicle_" + side,
            arc=(-70, 70) if sg > 0 else (110, 250),
        )

    hip = C.bone("pelvis").z
    C.body(hide_under=[robe, mask, under, tun, gloves, boots], dist=0.06, drop=lambda c, n: 0.12 < c.z < hip + 0.10 and abs(c.x) < 0.3)

    hz = C.bone("Head").z
    nz = C.bone("neck_01").z

    def paint(ctx):
        P = ctx["P"]
        shp = P.shape[:2]
        rm = mask_of(ctx, "robe")
        mm = mask_of(ctx, "mask")
        tm = mask_of(ctx, "tunic")
        sm = mask_of(ctx, "scroll")
        bm = mask_of(ctx, "belt")

        nz1 = EP.vnoise(shp, 28, 7, 2)
        # Indigo shoulder cowl & tattered violet cloth shading
        paint_where(ctx, rm & (P[..., 2] < nz + 0.04) & (P[..., 2] > nz - 0.18) & (np.abs(P[..., 0]) < 0.30), "27203A")
        paint_where(ctx, rm & (nz1 > 0.65), "1B1726", 0.55)
        # Deep shadow inside front hood
        paint_where(ctx, rm & (P[..., 2] > hz - 0.03) & (P[..., 1] < -0.04) & (np.abs(P[..., 0]) < 0.085), "0E0B14", 0.85)

        # Glowing violet eye slits + arcane stole chevrons + belt buckle + glowing seal on scroll
        emit = np.zeros(shp, dtype=np.float32)
        eyes = mm & (np.abs(P[..., 2] - (hz + 0.099)) < 0.008) & (np.abs(np.abs(P[..., 0]) - 0.032) < 0.019)
        paint_where(ctx, eyes, "D68CFF")
        emit[eyes] = 1.0

        # Glowing violet front stole rune line
        stole = (rm | tm) & (P[..., 1] < 0) & (np.abs(P[..., 0]) < 0.038) & (P[..., 2] > 0.35) & (P[..., 2] < nz - 0.14)
        rune = stole & (np.sin(P[..., 2] * 36.0) > 0.72) & (np.abs(P[..., 0]) > 0.012)
        paint_where(ctx, rune, "A95EFF", 0.90)
        emit[rune] = 0.85

        # Hem violet glow sigils
        hem_sigil = rm & (P[..., 2] < 0.50) & (np.abs(np.sin(np.arctan2(P[..., 0], P[..., 1]) * 8.0)) > 0.92) & (P[..., 2] > 0.32)
        paint_where(ctx, hem_sigil, "994CEB", 0.85)
        emit[hem_sigil] = 0.75

        # Scroll wax seal & iron belt buckle
        paint_where(ctx, bm & (np.abs(P[..., 0]) < 0.03) & (P[..., 1] < 0), "8A7696")
        wax = sm & (np.abs(P[..., 2] - (bx.z - 0.055)) < 0.025) & (P[..., 1] < bx.y - 0.02)
        paint_where(ctx, wax, "9A2B4C")
        ctx["emit"] = emit

    pal = {
        "robe": "221E2E",
        "under": "161420",
        "tunic": "32284A",
        "mask": "16131D",
        "glove": "1A1822",
        "boot": "1D1924",
        "belt": "1B1722",
        "scroll": "CBB894",
        "pauldron_l": "3E3A4A",
        "pauldron_r": "3E3A4A",
        "skin": "9EA0AD",
        "lips": False,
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
