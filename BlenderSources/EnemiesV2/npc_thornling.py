# Thornling: the Gourdling's thin vine body with a knot of twisted branches for a head (no pumpkin), two glowing amber
# eyes deep in the bramble, thorns on shoulders and forearms, leaf collar and leaf skirt. UBC male rig, 1K atlas + Emit.
# Run: blender -b NPC_SharedKit.blend --factory-startup --python npc_thornling.py
import bpy, sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from ev2_common import *
npc_common, npc_build = redirect_kit()
from npc_vargrave import *          # Char, spikes, mask_of, paint_where, EP ...
from npc_pumpkins import thin_limbs

NAME = "Thornling"


def bramble_head(C):
    """Dark core + eight branches that wind round it and splay into an antler crown; thorns, leaves, amber eyes."""
    rng = random.Random(11)
    hb = C.bone("Head"); nk = C.bone("neck_01")
    c = Vector((0, hb.y - 0.01, hb.z + 0.13)); R = Vector((0.135, 0.130, 0.140))
    eye_z = c.z + 0.012; eyes = [Vector((sg * 0.052, c.y - R.y * 0.88, eye_z)) for sg in (1, -1)]

    # core
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=2, radius=1.0)
    for v in bm.verts:
        j = 1.0 + rng.uniform(-0.07, 0.07)
        v.co = Vector((c.x + v.co.x * R.x * j, c.y + v.co.y * R.y * j, c.z + v.co.z * R.z * j))
        if v.co.y < c.y - 0.06 and abs(v.co.z - eye_z) < 0.07 and abs(v.co.x) < 0.11: v.co.y += 0.035   # eye hollow
    C.new_mesh(f"{NAME}_core", bm, "face", [("Head", 1.0)])

    def on_core(az, pol, lift=0.012):
        s = math.sin(pol)
        return Vector((c.x + (R.x + lift) * s * math.sin(az), c.y - (R.y + lift) * s * math.cos(az), c.z + (R.z + lift) * math.cos(pol)))

    bmb = bmesh.new(); bmt = bmesh.new(); bml = bmesh.new()
    # trunk from the neck stump into the knot
    tube(bmb, [Vector((0, nk.y, nk.z - 0.03)), Vector((0, nk.y - 0.005, nk.z + 0.03)), Vector((0, c.y, c.z - R.z + 0.03))],
         [0.050, 0.046, 0.060], sides=6, tip=False)
    N = 8
    for i in range(N):
        az0 = 2 * math.pi * (i + 0.5) / N + rng.uniform(-0.15, 0.15)
        tw = (1.5 if i % 2 == 0 else -1.2) + rng.uniform(-0.2, 0.2)
        pts = []; rad = []
        steps = 6
        for k in range(steps):
            t = k / (steps - 1)
            pol = math.radians(158 - 122 * t); az = az0 + tw * t
            p = on_core(az, pol, lift=0.010 + 0.012 * math.sin(t * math.pi))
            # keep the eye window open: branches bend over or under it like brows and cheeks
            if p.y < c.y - 0.05 and abs(p.x) < 0.105 and abs(p.z - eye_z) < 0.052:
                p.z = eye_z + (0.058 if p.z >= eye_z else -0.058)
            pts.append(p); rad.append(0.032 - 0.014 * t)
        # antler tip: leaves the core up and outward
        out = (pts[-1] - c); out.z = 0; out = out.normalized() if out.length > 1e-4 else Vector((1, 0, 0))
        L = (0.24 if i % 2 == 0 else 0.15) * rng.uniform(0.9, 1.15)
        d1 = (out * 0.75 + Vector((0, 0, 1)) * 0.75).normalized(); d2 = (out * 0.35 + Vector((0, 0, 1))).normalized()
        p1 = pts[-1] + d1 * L * 0.5; p2 = p1 + d2 * L * 0.5
        pts += [p1, p2]; rad += [0.013, 0.0]
        tube(bmb, pts, rad, sides=4, twist=0.35)
        # side twig on the long antlers
        if i % 2 == 0:
            sd = (out * 1.0 + Vector((0, 0, 0.35))).normalized()
            tube(bmb, [p1 - d1 * 0.02, p1 + sd * 0.055, p1 + sd * 0.10 + Vector((0, 0, 0.035))], [0.010, 0.007, 0.0], sides=3, cap0=False)
        # thorns along the hugging part
        for k in (1, 3, 4):
            p = pts[k]; n_ = Vector(((p.x - c.x) / R.x, (p.y - c.y) / R.y, (p.z - c.z) / R.z)).normalized()
            if n_.y < -0.55 and abs(p.z - eye_z) < 0.09: continue
            cone(bmt, p + n_ * 0.012, n_ + Vector((0, 0, 0.25)), 0.070 * rng.uniform(0.8, 1.2), 0.014)
        # leaves: one near each tip, one low on the knot
        lb = p1 if i % 2 else pts[-3]
        leaf(bml, lb, (out + Vector((0, 0, rng.uniform(-0.2, 0.5)))), 0.12 * rng.uniform(0.85, 1.2), 0.06)
        if i % 3 == 0:
            p = pts[2]; n_ = (p - c).normalized()
            if not (n_.y < -0.5 and abs(p.z - eye_z) < 0.09):
                leaf(bml, p + n_ * 0.02, n_ + Vector((0, 0, -0.3)), 0.10, 0.055)
    C.new_mesh(f"{NAME}_branches", bmb, "branch", [("Head", 1.0)])
    C.new_mesh(f"{NAME}_headthorns", bmt, "thorn", [("Head", 1.0)])
    C.new_mesh(f"{NAME}_headleaves", bml, "leaf", [("Head", 1.0)])
    bme = bmesh.new()
    for e in eyes: octa(bme, e + Vector((0, 0.012, 0)), (0.030, 0.018, 0.024))
    C.new_mesh(f"{NAME}_eyes", bme, "mask", [("Head", 1.0)])
    return c, eyes


def limb_thorns(C):
    ua = C.bone("upperarm_l"); el = C.bone("lowerarm_l"); hd = C.bone("hand_l")
    for sg, side in ((1, "l"), (-1, "r")):
        # shoulder cluster: three long thorns
        bm = bmesh.new()
        for (dx, dy, lean, L) in ((0.00, 0.0, 0.25, 0.17), (0.05, -0.03, 0.75, 0.12), (-0.04, 0.035, -0.15, 0.11), (0.02, 0.05, 0.45, 0.09)):
            cone(bm, (sg * (ua.x + dx - 0.01), ua.y + dy, ua.z + 0.012), (sg * lean, dy * 4, 1.0), L, 0.022, sides=4)
        C.new_mesh(f"{NAME}_shoulder_{side}", bm, "thorn", [("clavicle_" + side, 0.5), ("upperarm_" + side, 0.5)])
        # forearm row
        bm = bmesh.new()
        for k, t in enumerate((0.15, 0.45, 0.75)):
            x = el.x + (hd.x - el.x) * t
            cone(bm, (sg * x, el.y + 0.005, el.z + 0.008), (sg * 0.45, 0.25 if k % 2 else -0.2, 1.0), 0.10 - 0.015 * k, 0.016, sides=3)
            cone(bm, (sg * (x + 0.03), el.y + 0.012, el.z), (sg * 0.3, 1.0, 0.2), 0.07, 0.013, sides=3)
        C.new_mesh(f"{NAME}_forearm_{side}", bm, "thorn", [("lowerarm_" + side, 1.0)])
        # knee thorn
        cf = C.bone("calf_" + side); bm = bmesh.new()
        cone(bm, (cf.x, cf.y - 0.03, cf.z + 0.01), (sg * 0.2, -1.0, 0.5), 0.09, 0.016, sides=3)
        C.new_mesh(f"{NAME}_knee_{side}", bm, "thorn", [("calf_" + side, 1.0)])


def build():
    guard(NAME)
    C = Char(NAME, "M")
    c, eyes = bramble_head(C)
    nk = C.bone("neck_01")
    C.body(drop=lambda cc, n: cc.z > nk.z + 0.02, key="bark")
    thin_limbs(C, C.body_obj)
    hip = C.bone("pelvis").z
    spikes(C, "leaf", (0, 0.02, nk.z - 0.02), 0.11, 12, 0.17, 0.05, tilt_out=1.2, bone="spine_03", z_axis=Vector((0, 0, -1)))
    lk = spikes(C, "leaf", (0, 0.02, hip + 0.06), 0.15, 14, 0.27, 0.06, tilt_out=0.5, bone="pelvis", z_axis=Vector((0, 0, -1)))
    skirt_weights(lk, C.rig, hip + 0.1, hip - 0.3, share=0.6)
    limb_thorns(C)
    ua = C.bone("upperarm_l")

    def paint(ctx):
        P = ctx["P"]; N = ctx["N"]; shp = P.shape[:2]
        bk = mask_of(ctx, "bark"); br = mask_of(ctx, "branch")
        arm = (np.abs(P[..., 0]) > ua.x - 0.02) & (P[..., 2] > hip + 0.2)
        # bark grain: long dark streaks running along each limb
        g_v = np.sin(P[..., 0] * 95 + np.sin(P[..., 2] * 9) * 2.4 + P[..., 1] * 60)
        g_a = np.sin(P[..., 2] * 150 + P[..., 1] * 110 + np.sin(P[..., 0] * 10) * 2.0)
        grain = np.where(arm, g_a, g_v)
        paint_where(ctx, bk & (grain > 0.35), "3A281C", 0.75)
        paint_where(ctx, bk & (grain < -0.75), "7A5A40", 0.55)
        # dark-green creeper spiralling round torso and legs, moss on what faces up
        sp = np.sin(P[..., 2] * 34 + np.arctan2(P[..., 1] - 0.03, P[..., 0]) * 2.0)
        paint_where(ctx, bk & ~arm & (sp > 0.80), "2F5226", 0.95)
        nz = EP.vnoise(shp, 26, 5, 2)
        paint_where(ctx, bk & (nz > 0.60) & (N[..., 2] > -0.2), "3E5A22", 0.70)
        # branches: grain + lighter antler tips + moss in the knot
        gb = np.sin(P[..., 2] * 120 + P[..., 0] * 90 + P[..., 1] * 70)
        paint_where(ctx, br & (gb > 0.4), "3E2B1E", 0.6)
        tipw = np.clip((P[..., 2] - (c.z + 0.12)) / 0.16, 0, 1)
        ctx["img"][br] = ctx["img"][br] * (1 - 0.45 * tipw[br][..., None]) + hexc("9A7B58") * (0.45 * tipw[br][..., None])
        nz2 = EP.vnoise(shp, 18, 9, 2)
        paint_where(ctx, br & (nz2 > 0.66) & (P[..., 2] < c.z + 0.10), "35541F", 0.75)
        # thorns: pale, darker at the root
        th = mask_of(ctx, "thorn")
        nz3 = EP.vnoise(shp, 6, 2, 1)
        ctx["img"][th] *= (0.86 + 0.25 * nz3[th])[..., None]
        # leaves
        lm = mask_of(ctx, "leaf"); nz4 = EP.vnoise(shp, 10, 4, 2)
        ctx["img"][lm] *= (0.75 + 0.45 * nz4[lm])[..., None]
        paint_where(ctx, lm & (nz4 > 0.70), "5B7A2A", 0.5)
        # core: almost black, amber light spilling from the eyes
        cm = mask_of(ctx, "face"); em = mask_of(ctx, "mask")
        d = np.minimum(*[np.sqrt((P[..., 0] - e.x) ** 2 + (P[..., 2] - e.z) ** 2) for e in eyes])
        halo = np.clip(1 - d / 0.075, 0, 1) * (P[..., 1] < c.y - 0.02)
        ctx["img"][cm] = ctx["img"][cm] * (1 - halo[cm][..., None]) + hexc("C8640A") * halo[cm][..., None]
        # eyes: amber with a bright core
        de = np.minimum(*[np.sqrt((P[..., 0] - e.x) ** 2 + (P[..., 2] - e.z) ** 2) for e in eyes])
        paint_where(ctx, em & (de < 0.016), "FFE38A")
        emit = np.zeros(shp); emit[em] = 1.0; emit[cm] = np.clip(halo[cm] * 1.2, 0, 1)
        ctx["emit"] = emit
        glow = np.zeros(shp, dtype=np.float32); glow[em] = 1.0; glow[cm & (halo > 0.35)] = 1.0
        ctx["glow"] = glow

    pal = {"bark": "5A4030", "branch": "55392A", "thorn": "C2A878", "leaf": "2F5A28", "face": "17110D", "mask": "FFAE1E", "lips": False}
    C.finish(pal, paint, target=4600, export=False)
    C.export()
    fin = D.objects[NAME]
    print("TRIS", NAME, tri_count(fin))
    sheet_render([fin], NAME)
    sheet_render([fin], NAME + "_game", views=((25, 50), (155, 50)), res=(220, 300), pad=1.6)


build()
