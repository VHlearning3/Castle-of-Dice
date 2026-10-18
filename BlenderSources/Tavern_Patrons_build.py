# Castle of Dice: four low-poly tavern patrons on one Mixamo skeleton, with four shared takes
# (Sit_Idle, Sit_Drink, Stand_Idle, Stand_Drink). Built from code; every body part is weighted 100% to one bone
# (classic low-poly rigid skinning), so there is no weight painting to go wrong.
# Run:  blender -b --factory-startup --python BlenderSources/Tavern_Patrons_build.py
# Writes BlenderSources/Tavern_Patrons.blend and Assets/Characters/Tavern_Patrons/Patron_*.fbx + palette.
import bpy, bmesh, math, os, sys, random
from mathutils import Vector, Matrix, Quaternion

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, ".."))
sys.path.insert(0, os.path.join(HERE, "Elf_Waitress_build"))
import poselib, retarget          # shared with the elf waitress build
from poselib import K

OUT = os.path.join(ROOT, "Assets", "Characters", "Tavern_Patrons")
SKEL = "C:/Users/Omistaja/Downloads/Action Adventure Pack/tripo_convert_518b7d3a-bfb7-4f2e-bd7b-543871aa89a8.fbx"
IDLE = "C:/Users/Omistaja/Downloads/Action Adventure Pack/idle (2).fbx"
os.makedirs(OUT, exist_ok=True)
random.seed(3)

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.fps = 30

# ------------------------------------------------------------------ palette
PAL = {
    "skin_light": (0, (236, 196, 160)), "skin_tan": (1, (204, 150, 108)), "skin_old": (2, (226, 182, 150)),
    "hair_brown": (3, (96, 58, 32)), "hair_grey": (4, (176, 172, 168)), "hair_red": (5, (176, 72, 34)),
    "hair_black": (6, (40, 32, 30)), "eye": (7, (30, 24, 22)), "lip": (8, (170, 90, 80)),
    "linen": (9, (222, 210, 182)), "vest_brown": (10, (110, 70, 40)), "pants_green": (11, (72, 92, 50)),
    "boot": (12, (60, 40, 28)), "belt": (13, (52, 36, 24)), "buckle": (14, (200, 170, 80)),
    "robe_blue": (15, (58, 80, 132)), "robe_trim": (16, (196, 170, 96)), "dress_red": (17, (150, 40, 40)),
    "apron": (18, (232, 228, 214)), "mail": (19, (130, 134, 140)), "tabard": (20, (120, 30, 36)),
    "pants_brown": (21, (98, 70, 48)), "mug": (22, (150, 98, 54)), "mug_band": (23, (60, 56, 54)),
    "foam": (24, (246, 236, 206)), "beer": (25, (214, 140, 34)), "cap_green": (26, (60, 96, 60)),
    "teeth": (27, (240, 236, 224)),
    # village-style refinement (2026-10-18)
    "eye_white": (28, (236, 230, 220)), "stubble": (29, (156, 122, 102)), "patch": (30, (84, 62, 40)),
    "button": (31, (70, 50, 34)), "steel": (32, (176, 180, 186)), "blush": (33, (214, 140, 120)),
    "rope": (34, (180, 150, 96)),
}
N = 8
img = bpy.data.images.new("Tavern_Patrons_Palette", N * 4, N * 4, alpha=False)
px = [0.0] * (N * 4 * N * 4 * 4)
for name, (idx, rgb) in PAL.items():
    cx, cy = idx % N, idx // N
    for y in range(cy * 4, cy * 4 + 4):
        for x in range(cx * 4, cx * 4 + 4):
            i = (y * N * 4 + x) * 4
            px[i:i + 4] = [rgb[0] / 255, rgb[1] / 255, rgb[2] / 255, 1.0]
img.pixels = px
img.filepath_raw = os.path.join(OUT, "Tavern_Patrons_Palette.png"); img.file_format = 'PNG'; img.save()
MAT = bpy.data.materials.new("M_Tavern_Patrons"); MAT.use_nodes = True
_t = MAT.node_tree.nodes.new("ShaderNodeTexImage"); _t.image = img; _t.interpolation = 'Closest'
MAT.node_tree.links.new(_t.outputs["Color"], MAT.node_tree.nodes["Principled BSDF"].inputs["Base Color"])
MAT.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.85


def cell_uv(color):
    idx = PAL[color][0]
    return ((idx % N + 0.5) / N, (idx // N + 0.5) / N)


# ------------------------------------------------------------------ skeleton (the Mixamo rig of a 1 m Tripo character)
before = set(bpy.data.objects)
bpy.ops.import_scene.fbx(filepath=SKEL)
rig = [o for o in bpy.data.objects if o.type == 'ARMATURE' and o not in before][0]
for o in [o for o in bpy.data.objects if o not in before and o is not rig]: bpy.data.objects.remove(o)
for a in list(bpy.data.actions): bpy.data.actions.remove(a)
rig.animation_data_clear()
bpy.context.view_layer.objects.active = rig; rig.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
bl = rig.data.bones
up = (bl[K("Head")].head_local - bl[K("Hips")].head_local).normalized()
R = up.rotation_difference(Vector((0, 0, 1))).to_matrix()
fwd = R @ (bl[K("LeftToeBase")].head_local - bl[K("LeftFoot")].head_local); fwd.z = 0; fwd.normalize()
R = fwd.rotation_difference(Vector((0, -1, 0))).to_matrix() @ R
rig.matrix_world = R.to_4x4() @ rig.matrix_world
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
# centre the body over the origin (the Tripo rig stands 8 cm behind it)
off = Vector((-bl[K("Hips")].head_local.x, -bl[K("Hips")].head_local.y, 0))
rig.location = off
bpy.ops.object.transform_apply(location=True)
for pb in rig.pose.bones:
    pb.rotation_mode = 'QUATERNION'; pb.matrix_basis = Matrix()
rig.name = "Patron_Rig"; rig.data.name = "Patron_Rig"
bpy.context.view_layer.update()

def J(name):
    return rig.data.bones[K(name)].head_local.copy()
def T(name):
    return rig.data.bones[K(name)].tail_local.copy()

# ------------------------------------------------------------------ mesh builder (rigid parts)
class Body:
    def __init__(self, name):
        self.name = name
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new("UVMap")
        self.groups = {}      # bone -> [vert indices]
        self.vi = 0

    def _face(self, pts, color, ref, bone):
        vs = [self.bm.verts.new(tuple(p)) for p in pts]
        f = self.bm.faces.new(vs)
        f.normal_update()
        if f.normal.dot(f.calc_center_median() - Vector(ref)) < 0: f.normal_flip()
        for l in f.loops: l[self.uv].uv = cell_uv(color)
        self.groups.setdefault(bone, []).extend(range(self.vi, self.vi + len(vs)))
        self.vi += len(vs)

    def box(self, c, s, color, bone, axes=None, taper=1.0):
        """Box centred at c, size s along axes (x, y, z unit vectors); taper shrinks the +z end."""
        c = Vector(c)
        ax, ay, az = axes if axes else (Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1)))
        hx, hy, hz = s[0] / 2, s[1] / 2, s[2] / 2
        P = {}
        for i, sx in enumerate((-1, 1)):
            for j, sy in enumerate((-1, 1)):
                for k, sz in enumerate((-1, 1)):
                    t = taper if sz > 0 else 1.0
                    P[(i, j, k)] = c + ax * sx * hx * t + ay * sy * hy * t + az * sz * hz
        quads = [((0, 0, 0), (0, 1, 0), (0, 1, 1), (0, 0, 1)), ((1, 0, 0), (1, 0, 1), (1, 1, 1), (1, 1, 0)),
                 ((0, 0, 0), (0, 0, 1), (1, 0, 1), (1, 0, 0)), ((0, 1, 0), (1, 1, 0), (1, 1, 1), (0, 1, 1)),
                 ((0, 0, 0), (1, 0, 0), (1, 1, 0), (0, 1, 0)), ((0, 0, 1), (0, 1, 1), (1, 1, 1), (1, 0, 1))]
        for q in quads: self._face([P[k] for k in q], color, c, bone)

    def limb(self, a, b, r1, r2, color, bone, sides=6, flat=1.0):
        """Tapered prism from a to b (radius r1 -> r2); flat squashes it front to back."""
        a, b = Vector(a), Vector(b)
        d = (b - a).normalized()
        side = d.cross(Vector((0, 1, 0)))
        if side.length < 0.1: side = d.cross(Vector((1, 0, 0)))
        side.normalize(); front = side.cross(d).normalized()
        ring = lambda p, r: [p + (side * math.cos(2 * math.pi * i / sides) + front * flat * math.sin(2 * math.pi * i / sides)) * r for i in range(sides)]
        A, B = ring(a, r1), ring(b, r2)
        mid = (a + b) / 2
        self._face(A, color, mid, bone); self._face(B, color, mid, bone)
        for i in range(sides):
            j = (i + 1) % sides
            self._face([A[i], A[j], B[j], B[i]], color, mid, bone)

    # ---- rounded parts (village-style refinement): bmesh primitives copied in with one colour and one bone
    def _add(self, tmp, color, bone, mat):
        bmesh.ops.transform(tmp, matrix=mat, verts=tmp.verts)
        vmap = {}
        for v in tmp.verts:
            vmap[v] = self.bm.verts.new(v.co)
        for f in tmp.faces:
            try:
                nf = self.bm.faces.new([vmap[v] for v in f.verts])
            except ValueError:
                continue
            for l in nf.loops: l[self.uv].uv = cell_uv(color)
        self.groups.setdefault(bone, []).extend(range(self.vi, self.vi + len(vmap)))
        self.vi += len(vmap)
        tmp.free()

    @staticmethod
    def _frame(c, axes=None):
        if axes is None:
            ax, ay, az = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))
        else:
            ax = Vector(axes[0]).normalized()
            ay = Vector(axes[1]); ay = (ay - ax * ay.dot(ax)).normalized()
            az = ax.cross(ay)
        m = Matrix((ax, ay, az)).transposed().to_4x4()
        m.translation = Vector(c)
        return m

    def rbox(self, c, s, color, bone, axes=None, bevel=0.45, taper=1.0, segments=2):
        """Box with rounded edges (bevel = share of the smallest side)."""
        tmp = bmesh.new()
        bmesh.ops.create_cube(tmp, size=1.0)
        bmesh.ops.scale(tmp, vec=Vector(s), verts=tmp.verts)
        off = min(s) * bevel * 0.5
        if off > 1e-5:
            bmesh.ops.bevel(tmp, geom=list(tmp.edges), offset=off, segments=segments, profile=0.5, affect='EDGES', clamp_overlap=True)
        if taper != 1.0:
            for v in tmp.verts:
                k = 1.0 + (taper - 1.0) * (v.co.z / s[2] + 0.5)
                v.co.x *= k; v.co.y *= k
        self._add(tmp, color, bone, self._frame(c, axes))

    def sphere(self, c, r, color, bone, segs=10, rings=7, keep=None, axes=None):
        """Ellipsoid with radii r; keep(local_co) -> bool trims it (hair caps, beards)."""
        tmp = bmesh.new()
        bmesh.ops.create_uvsphere(tmp, u_segments=segs, v_segments=rings, radius=1.0)
        bmesh.ops.scale(tmp, vec=Vector(r), verts=tmp.verts)
        if keep:
            gone = [v for v in tmp.verts if not keep(v.co)]
            if gone: bmesh.ops.delete(tmp, geom=gone, context='VERTS')
        self._add(tmp, color, bone, self._frame(c, axes))

    def tube(self, a, b, r1, r2, color, bone, sides=10, flat=1.0, caps=True):
        """Round tapered limb from a to b; flat squashes it front to back."""
        a, b = Vector(a), Vector(b)
        d = b - a
        tmp = bmesh.new()
        bmesh.ops.create_cone(tmp, cap_ends=caps, segments=sides, radius1=r1, radius2=r2, depth=d.length)
        if flat != 1.0:
            for v in tmp.verts: v.co.y *= flat
        az = d.normalized()
        side = az.cross(Vector((0, 1, 0)))
        if side.length < 0.1: side = az.cross(Vector((1, 0, 0)))
        side.normalize()
        front = az.cross(side)
        m = Matrix((side, front, az)).transposed().to_4x4()
        m.translation = (a + b) / 2
        self._add(tmp, color, bone, m)

    def finish(self, rig_obj):
        me = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(me); self.bm.free()
        me.materials.append(MAT)
        for p in me.polygons: p.use_smooth = True
        me.set_sharp_from_angle(angle=math.radians(40))   # rounded parts shade soft, hard corners stay crisp
        ob = bpy.data.objects.new(self.name, me)
        sc.collection.objects.link(ob)
        for bone, idxs in self.groups.items():
            g = ob.vertex_groups.new(name=K(bone))
            g.add(idxs, 1.0, 'REPLACE')
        ob.parent = rig_obj
        mod = ob.modifiers.new("Armature", 'ARMATURE'); mod.object = rig_obj
        return ob


def build_patron(name, p):
    """p: dict of look parameters. Rounded parts, a modelled face and clothing details (village-style pass);
    every part still rides one bone, so the rig and the four takes are unchanged."""
    b = Body(name)
    w = p.get("width", 1.0)
    skin = p["skin"]
    belly = p.get("belly", 0)
    hips, sp, sp1, sp2, neck, head = J("Hips"), J("Spine"), J("Spine1"), J("Spine2"), J("Neck"), J("Head")
    trim = p.get("trim", p["shirt"])
    # ---------------- torso: rounded segments that overlap, so bending never opens a gap
    b.rbox((0, 0, hips.z - 0.01), (0.17 * w, 0.115 * w, 0.1), p["pants"], "Hips", bevel=0.6)
    b.rbox((0, -belly * 0.5, sp.z + 0.035), (0.165 * w, (0.108 + belly) * w, 0.09), p["shirt"], "Spine", bevel=0.7)
    if belly:
        b.sphere((0, -0.03 * w - belly * 0.6, sp.z + 0.03), (0.07 * w, 0.035 + belly * 0.5, 0.05), p["shirt"], "Spine")
    b.rbox((0, 0, sp1.z + 0.035), (0.182 * w, 0.118 * w, 0.085), p["shirt"], "Spine1", bevel=0.7, taper=1.04)
    b.rbox((0, 0, sp2.z + 0.03), (0.2 * w, 0.115 * w, 0.08), p["shirt"], "Spine2", bevel=0.75, taper=0.86)
    # collar
    b.tube(neck - Vector((0, 0, 0.022)), neck + Vector((0, 0, 0.004)), 0.05 * w, 0.038 * w, trim, "Spine2", sides=12)
    if p.get("vest"):
        v = p["vest"]
        b.rbox((0, -0.004, sp1.z + 0.02), (0.19 * w, 0.122 * w, 0.135), v, "Spine1", bevel=0.55)
        # the vest stands open at the front: a strip of shirt and two rows of wooden buttons
        b.rbox((0, -0.061 * w, sp1.z + 0.03), (0.032 * w, 0.006, 0.12), p["shirt"], "Spine1", bevel=0.4)
        for k in range(3):
            for s in (1, -1):
                b.sphere((s * 0.022 * w, -0.064 * w, sp1.z + 0.07 - k * 0.035), (0.006, 0.004, 0.006), "button", "Spine1", segs=6, rings=4)
    if p.get("tabard"):
        t = p["tabard"]
        for s in (1, -1):
            b.rbox((0, s * 0.064 * w, sp1.z - 0.01), (0.125 * w, 0.012, 0.22), t, "Spine1", bevel=0.5)
            b.rbox((0, s * 0.071 * w, sp1.z - 0.01), (0.135 * w, 0.004, 0.012), "buckle", "Spine1", bevel=0.3)
        # emblem: a gold lozenge on the chest
        b.rbox((0, -0.072 * w, sp1.z + 0.035), (0.03, 0.006, 0.03), "buckle", "Spine1", bevel=0.4,
               axes=(Vector((1, 0, 1)), Vector((0, 1, 0))))
    if p.get("robe_trim"):
        b.rbox((0, -0.062 * w, sp1.z + 0.0), (0.03, 0.008, 0.2), p["robe_trim"], "Spine1", bevel=0.4)
        b.rbox((0, -0.058 * w, sp.z + 0.02), (0.03, 0.008, 0.11), p["robe_trim"], "Spine", bevel=0.4)
        b.sphere((0, -0.07 * w, sp2.z + 0.03), (0.012, 0.006, 0.016), "buckle", "Spine2", segs=8, rings=5)      # pendant
    if p.get("apron"):
        b.rbox((0, -0.06 * w - belly, sp.z - 0.02), (0.13 * w, 0.008, 0.16), p["apron"], "Spine", bevel=0.4)
    # belt with a buckle and a pouch
    belt = p.get("belt", "belt")
    b.rbox((0, 0, sp.z - 0.012), (0.178 * w, 0.118 * w + belly, 0.024), belt, "Spine", bevel=0.35)
    by = -(0.06 * w + belly * 0.6)
    b.rbox((0, by, sp.z - 0.012), (0.032, 0.008, 0.028), "buckle", "Spine", bevel=0.4)
    b.rbox((0, by - 0.002, sp.z - 0.012), (0.016, 0.008, 0.014), belt, "Spine", bevel=0.3)
    if p.get("pouch", True):
        b.rbox((0.075 * w, -0.035 * w, sp.z - 0.04), (0.03, 0.035, 0.045), "belt", "Spine", bevel=0.6)
        b.rbox((0.075 * w, -0.045 * w, sp.z - 0.022), (0.032, 0.02, 0.012), "patch", "Spine", bevel=0.5)
    if p.get("sword"):
        a = Vector((0.1 * w, 0.03, sp.z - 0.03)); e = Vector((0.115 * w, 0.11, hips.z - 0.3))
        b.tube(a, e, 0.016, 0.012, "belt", "Hips", sides=8, flat=0.5)
        b.tube(a - (e - a).normalized() * 0.06, a, 0.008, 0.008, "steel", "Hips", sides=6)                      # grip
        b.rbox(a + Vector((0, 0, 0.002)), (0.012, 0.06, 0.012), "buckle", "Hips", bevel=0.4)                    # crossguard
    # ---------------- shoulders, neck
    for s, side in ((1, "Left"), (-1, "Right")):
        sh = Vector((s * 0.075 * w, 0, J(side + "Arm").z + 0.004))
        b.sphere(sh, (0.042 * w, 0.054 * w, 0.038), p.get("sleeve", p["shirt"]), side + "Shoulder", segs=10, rings=6)
        if p.get("pauldron"):
            b.sphere(sh + Vector((s * 0.01, 0, 0.012)), (0.05 * w, 0.06 * w, 0.042), p["pauldron"], side + "Shoulder",
                     segs=10, rings=7, keep=lambda co: co.z > -0.012)
            b.tube(sh + Vector((s * 0.01, 0, -0.008)), sh + Vector((s * 0.01, 0, -0.002)), 0.052 * w, 0.052 * w, "belt", side + "Shoulder", sides=10)
    b.tube(neck - Vector((0, 0, 0.012)), head + Vector((0, 0, 0.012)), 0.029 * w, 0.027, skin, "Neck", sides=10)
    # ---------------- head: skull and jaw, a modelled face
    hc = Vector((0, -0.006, head.z + 0.06))
    b.sphere(hc, (0.054, 0.06, 0.066), skin, "Head", segs=12, rings=8)
    jaw = hc + Vector((0, -0.008, -0.035))
    b.sphere(jaw, (0.046, 0.05, 0.04), skin, "Head", segs=12, rings=7)
    b.rbox((0, hc.y - 0.062, hc.z - 0.006), (0.017, 0.02, 0.03), skin, "Head", bevel=0.8, taper=0.75)      # nose
    for s in (1, -1):
        b.sphere((s * 0.054, hc.y + 0.004, hc.z - 0.002), (0.009, 0.016, 0.022), skin, "Head", segs=8, rings=5)  # ears
        b.sphere((s * 0.022, hc.y - 0.053, hc.z + 0.012), (0.012, 0.005, 0.009), "eye_white", "Head", segs=8, rings=5)
        b.sphere((s * 0.021, hc.y - 0.0572, hc.z + 0.011), (0.0062, 0.0032, 0.0068), "eye", "Head", segs=8, rings=5)
        b.rbox((s * 0.023, hc.y - 0.057, hc.z + 0.029), (0.025, 0.007, 0.0075), p.get("brow", p["hair"]), "Head", bevel=0.8,
               axes=(Vector((1, 0, -0.12 * s)), Vector((0, 1, 0))))
        b.sphere((s * 0.03, hc.y - 0.046, hc.z - 0.014), (0.013, 0.006, 0.01), p.get("cheek", "blush"), "Head", segs=8, rings=5)
    b.rbox((0, hc.y - 0.0565, hc.z - 0.033), (0.026, 0.005, 0.0065), "lip", "Head", bevel=0.8)
    # ---------------- hair
    hair = p.get("hair_style", "short")
    H = p["hair"]
    cap_c = hc + Vector((0, 0.004, 0.004))
    cap_r = (0.0575, 0.0635, 0.0695)
    if hair in ("short", "long", "braid"):
        b.sphere(cap_c, cap_r, H, "Head", segs=14, rings=9, keep=lambda co: co.z > -0.018 - 0.55 * co.y)
        b.sphere(hc + Vector((0.008, -0.042, 0.04)), (0.052, 0.024, 0.02), H, "Head", segs=10, rings=5,
                 axes=(Vector((1, 0, 0.18)), Vector((0, 1, 0))))      # fringe swept to one side
        if hair == "long":
            b.rbox((0, hc.y + 0.05, hc.z - 0.065), (0.112, 0.034, 0.13), H, "Head", bevel=0.7, taper=0.9)
            for s in (1, -1):
                b.rbox((s * 0.05, hc.y + 0.01, hc.z - 0.045), (0.016, 0.05, 0.1), H, "Head", bevel=0.7)
        if hair == "braid":
            for k in range(6):
                z = hc.z - 0.03 - k * 0.032
                b.sphere((0, hc.y + 0.07 + k * 0.003, z), (0.02 - k * 0.0015, 0.018 - k * 0.0012, 0.02), H, "Neck" if k else "Head", segs=8, rings=5)
            b.sphere((0, hc.y + 0.088, hc.z - 0.225), (0.014, 0.014, 0.012), "cap_green", "Neck", segs=8, rings=5)
    elif hair == "bald":
        # a fringe round the back and sides of the head
        b.sphere(cap_c, (0.06, 0.066, 0.07), H, "Head", segs=14, rings=9, keep=lambda co: -0.04 < co.z < 0.004 and co.y > -0.03)
    if p.get("hat"):
        b.tube(hc + Vector((0, 0.004, 0.07)), hc + Vector((0, 0.004, 0.082)), 0.085, 0.085, p["hat"], "Head", sides=14)
        b.sphere(hc + Vector((0, 0.004, 0.09)), (0.058, 0.062, 0.045), p["hat"], "Head", segs=12, rings=7, keep=lambda co: co.z > -0.01)
    # ---------------- beards
    beard = p.get("beard")
    bc = p.get("beard_color", H)
    if beard in ("full", "long"):
        b.sphere(hc + Vector((0, -0.04, -0.055)), (0.05, 0.032, 0.044), bc, "Head", segs=12, rings=7, keep=lambda co: co.y < 0.012)
        for s in (1, -1):
            b.sphere((s * 0.014, hc.y - 0.0585, hc.z - 0.022), (0.018, 0.007, 0.0075), bc, "Head", segs=8, rings=5,
                     axes=(Vector((1, 0, -0.35 * s)), Vector((0, 1, 0))))
        if beard == "long":
            b.tube(hc + Vector((0, -0.054, -0.08)), hc + Vector((0, -0.05, -0.2)), 0.034, 0.006, bc, "Head", sides=10, flat=0.6)
    elif beard == "stubble":
        b.sphere(jaw + Vector((0, -0.002, -0.002)), (0.048, 0.052, 0.042), "stubble", "Head", segs=12, rings=7,
                 keep=lambda co: co.y < -0.012 and co.z < 0.004)
        b.rbox((0, hc.y - 0.0575, hc.z - 0.033), (0.026, 0.005, 0.0065), "lip", "Head", bevel=0.8)
    # ---------------- arms and hands
    for s, side in ((1, "Left"), (-1, "Right")):
        a, e, wr, h = J(side + "Arm"), J(side + "ForeArm"), J(side + "Hand"), T(side + "Hand")
        sleeve = p.get("sleeve", p["shirt"]); fore = p.get("forearm", sleeve)
        b.tube(a, e, 0.035 * w, 0.03 * w, sleeve, side + "Arm", flat=0.9)
        b.tube(e, wr, 0.03 * w, 0.024 * w, fore, side + "ForeArm", flat=0.9)
        if p.get("rolled"):
            b.tube(e + (wr - e) * 0.05, e + (wr - e) * 0.2, 0.034 * w, 0.033 * w, sleeve, side + "ForeArm", sides=10)
        else:
            b.tube(wr - (wr - e).normalized() * 0.03, wr - (wr - e).normalized() * 0.008, 0.029 * w, 0.03 * w, p.get("cuff", trim), side + "ForeArm", sides=10)
        hd = (h - wr).normalized()
        axes = (hd, Vector((0, 1, 0)))
        b.rbox(wr + hd * 0.026, (0.048, 0.044, 0.022), skin, side + "Hand", axes=axes, bevel=0.8)               # palm
        b.rbox(wr + hd * 0.06, (0.03, 0.042, 0.019), skin, side + "Hand", axes=axes, bevel=0.8, taper=0.9)      # fingers
        b.sphere(wr + hd * 0.02 + Vector((0, -0.026, -0.004)), (0.01, 0.016, 0.009), skin, side + "Hand", segs=8, rings=5)  # thumb
    # ---------------- legs and boots
    for s, side in ((1, "Left"), (-1, "Right")):
        hp, kn, an, toe = J(side + "UpLeg"), J(side + "Leg"), J(side + "Foot"), J(side + "ToeBase")
        b.tube(hp + Vector((s * 0.01, 0, 0.02)), kn, 0.05 * w, 0.038 * w, p["pants"], side + "UpLeg", sides=12)
        b.tube(kn, an + Vector((0, 0, 0.02)), 0.038 * w, 0.03, p.get("legwear", p["pants"]), side + "Leg", sides=12)
        if p.get("knee_patch"):
            b.rbox((kn.x, kn.y - 0.036 * w, kn.z + 0.01), (0.04, 0.008, 0.045), "patch", side + "Leg", bevel=0.6)
        b.rbox((an.x, an.y - 0.022, 0.032), (0.062, 0.115, 0.064), p["boots"], side + "Foot", bevel=0.7)
        b.sphere((an.x, toe.y - 0.012, 0.024), (0.03, 0.036, 0.024), p["boots"], side + "ToeBase", segs=10, rings=6)
        b.rbox((an.x, an.y - 0.022, 0.004), (0.066, 0.12, 0.012), "belt", side + "Foot", bevel=0.4)            # sole
        if p.get("boot_top"):
            b.tube(an, an + Vector((0, 0, 0.09)), 0.036, 0.04, p["boots"], side + "Leg", sides=12)
            b.tube(an + Vector((0, 0, 0.085)), an + Vector((0, 0, 0.11)), 0.045, 0.043, "belt", side + "Leg", sides=12)   # turned-down cuff
        hem = p.get("hem")
        if hem:
            length, color = hem
            b.rbox((s * 0.045 * w, 0, hips.z - 0.06), (0.095 * w, 0.128 * w, 0.065), color, side + "UpLeg", bevel=0.5)
            if length > 0.12:
                b.rbox((s * 0.047 * w, 0.0, (hips.z - 0.09 + kn.z) / 2), (0.102 * w, 0.118 * w, hips.z - 0.09 - kn.z + 0.02), color, side + "UpLeg", bevel=0.5)
            if length > 0.3:
                low = (kn.z + 0.06) / 2 + 0.01
                b.rbox((s * 0.045 * w, 0.0, low), (0.102 * w, 0.112 * w, kn.z - 0.06), color, side + "Leg", bevel=0.5)
                if p.get("hem_trim"):
                    b.rbox((s * 0.045 * w, 0.0, low - (kn.z - 0.06) / 2 + 0.01), (0.106 * w, 0.116 * w, 0.016), p["hem_trim"], side + "Leg", bevel=0.4)
    return b


def tankard(b, hand="Right"):
    """A wooden tankard held upright in the hand once the arm is in its hold pose (built in pose space later)."""
    return  # built per pose below


PATRONS = {
    "Patron_Farmer": dict(width=1.18, belly=0.03, skin="skin_tan", hair="hair_brown", hair_style="bald", beard="full", beard_color="hair_brown",
                          shirt="linen", vest="vest_brown", pants="pants_green", boots="boot", boot_top=True, rolled=True,
                          forearm="skin_tan", knee_patch=True, cheek="blush"),
    "Patron_Elder": dict(width=0.96, skin="skin_old", hair="hair_grey", hair_style="long", beard="long", beard_color="hair_grey",
                         shirt="robe_blue", sleeve="robe_blue", pants="robe_blue", legwear="pants_brown", boots="boot",
                         hem=(0.35, "robe_blue"), hem_trim="robe_trim", robe_trim="robe_trim", trim="robe_trim", belt="rope",
                         pouch=False, cuff="robe_trim"),
    "Patron_Lass": dict(width=0.92, skin="skin_light", hair="hair_red", hair_style="braid", shirt="linen", vest="dress_red",
                        pants="dress_red", legwear="dress_red", boots="boot", hem=(0.5, "dress_red"), apron="apron", pouch=False),
    "Patron_Sellsword": dict(width=1.08, skin="skin_light", hair="hair_black", hair_style="short", beard="stubble", beard_color="hair_black",
                             shirt="mail", tabard="tabard", sleeve="mail", forearm="vest_brown", pants="pants_brown", boots="boot",
                             boot_top=True, pauldron="mail", sword=True, cuff="belt", trim="vest_brown"),
}

# ------------------------------------------------------------------ poses and takes on the shared rig
ARM = [K(s + n) for s in ("Left", "Right") for n in ("Shoulder", "Arm", "ForeArm", "Hand")]

def pose_quats(pose, extra=None):
    for pb in rig.pose.bones: pb.matrix_basis = Matrix()
    bpy.context.view_layer.update()
    if extra: extra()
    poselib.apply_pose(rig, pose)
    q = {pb.name: pb.rotation_quaternion.copy() for pb in rig.pose.bones}
    loc = rig.pose.bones[K("Hips")].location.copy()
    for pb in rig.pose.bones: pb.matrix_basis = Matrix()
    bpy.context.view_layer.update()
    return q, loc

# right hand around a mug at the waist (forearm forward), left arm relaxed down
HOLD = [
    ("LeftArm", (0.12, 0.02, -1.0), (0, -1, 0), (0, -1, 0)),
    ("LeftForeArm", (0.05, -0.15, -1.0), (0, 0, -1), (-1, 0, 0)),
    ("LeftHand", (0.03, -0.1, -1.0), (0, 0, -1), (-1, 0, 0)),
    ("RightArm", (-0.12, 0.05, -1.0), (0, -1, 0), (0, -1, 0)),
    ("RightForeArm", (0.05, -1.0, 0.3), (0, 0, -1), (1, 0, 0)),
    ("RightHand", (0.05, -1.0, 0.15), (0, 0, -1), (1, 0, 0)),
]
# mug at the mouth: elbow forward and out, hand turned in so the mug tips towards the lips
SIP = [
    ("LeftArm", (0.12, 0.02, -1.0), (0, -1, 0), (0, -1, 0)),
    ("LeftForeArm", (0.05, -0.15, -1.0), (0, 0, -1), (-1, 0, 0)),
    ("LeftHand", (0.03, -0.1, -1.0), (0, 0, -1), (-1, 0, 0)),
    ("RightArm", (-0.3, -0.8, -0.15), (0, -1, 0), (0, 0, 1)),
    ("RightForeArm", (0.7, -0.15, 1.0), (0, 0, -1), (1, 0, 0.6)),
    ("RightHand", (0.85, -0.5, 0.45), (0, 0, -1), (1, 0, -0.2)),
]

def seat_hips():
    pb = rig.pose.bones[K("Hips")]
    rest = rig.data.bones[K("Hips")].matrix_local
    want = rest.to_translation() + Vector((0, 0.02, -0.26))
    pb.location = rest.to_3x3().normalized().inverted() @ (want - rest.to_translation())
    bpy.context.view_layer.update()

SEAT_LEGS = [
    ("LeftUpLeg", (0.05, -1.0, -0.05), (0, -1, 0), (0, 0, 1)),
    ("LeftLeg", (0.0, 0.1, -1.0), (0, -1, 0), (0, -1, 0)),
    ("LeftFoot", (0.0, -1.0, -0.45), None, None),
    ("RightUpLeg", (-0.05, -1.0, -0.05), (0, -1, 0), (0, 0, 1)),
    ("RightLeg", (0.0, 0.1, -1.0), (0, -1, 0), (0, -1, 0)),
    ("RightFoot", (0.0, -1.0, -0.45), None, None),
    ("Spine", (0, -0.12, 1.0), None, None),
]
# seated: forearms resting forward on the table, mug in the right hand
SEAT_ARMS = [
    ("LeftArm", (0.2, -0.45, -0.85), (0, -1, 0), (0, 0, 1)),
    ("LeftForeArm", (-0.35, -1.0, 0.1), (0, 0, -1), (0, 0, -1)),
    ("LeftHand", (-0.4, -1.0, 0.0), (0, 0, -1), (0, 0, -1)),
    ("RightArm", (-0.2, -0.45, -0.85), (0, -1, 0), (0, 0, 1)),
    ("RightForeArm", (0.25, -1.0, 0.15), (0, 0, -1), (1, 0, 0)),
    ("RightHand", (0.2, -1.0, 0.1), (0, 0, -1), (1, 0, 0)),
]
SEAT_SIP = SEAT_ARMS[:3] + SIP[3:]

Q_HOLD, _ = pose_quats(HOLD)
Q_SIP, _ = pose_quats(SIP)
Q_SEAT, L_SEAT = pose_quats(SEAT_LEGS + SEAT_ARMS, seat_hips)
Q_SEAT_SIP, _ = pose_quats(SEAT_LEGS + SEAT_SIP, seat_hips)

def keyset(act, frames_quats, hips_locs=None):
    rig.animation_data_create(); rig.animation_data.action = act
    for f, q in frames_quats.items():
        for name, quat in q.items():
            pb = rig.pose.bones[name]
            pb.rotation_quaternion = quat
            pb.keyframe_insert("rotation_quaternion", frame=f, group=name)
    if hips_locs:
        for f, loc in hips_locs.items():
            pb = rig.pose.bones[K("Hips")]
            pb.location = loc
            pb.keyframe_insert("location", frame=f, group=K("Hips"))

def bend(q, bone, axis_world, deg):
    rest = rig.data.bones[bone].matrix_local.to_3x3().normalized()
    ax = (rest.inverted() @ Vector(axis_world)).normalized()
    out = dict(q); out[bone] = q[bone] @ Quaternion(ax, math.radians(deg)); return out

def mix(qa, qb, t):
    return {n: qa[n].slerp(qb[n], t) for n in qa}

def smooth(t): return t * t * (3 - 2 * t)

def drink_curve(f, f_up=30, f_hold=58, f_down=82):
    if f < f_up - 18: return 0.0
    if f < f_up: return smooth((f - (f_up - 18)) / 18)
    if f <= f_hold: return 1.0
    if f < f_down: return smooth(1 - (f - f_hold) / (f_down - f_hold))
    return 0.0

ACTS = {}
# Stand_Idle: the Mixamo idle with the mug held
src, act, objs = retarget.import_take(IDLE)
a = retarget.retarget(rig, src, act, "Stand_Idle")
for o in objs:
    if o.name in bpy.data.objects: bpy.data.objects.remove(o)
bpy.data.actions.remove(act)
ACTS["Stand_Idle"] = a
def overlay_arms(act, qmap_by_frame):
    rig.animation_data.action = act
    for name in ARM:
        path = 'pose.bones["%s"].rotation_quaternion' % name
        for fc in [fc for fc in _fcurves(act) if fc.data_path == path]:
            fc.keyframe_points.clear()
        for f, q in qmap_by_frame.items():
            rig.pose.bones[name].rotation_quaternion = q[name]
            rig.pose.bones[name].keyframe_insert("rotation_quaternion", frame=f, group=name)
def _fcurves(act):
    if hasattr(act, "layers") and len(act.layers):
        out = []
        for layer in act.layers:
            for strip in layer.strips:
                for cb in strip.channelbags: out.extend(cb.fcurves)
        return out
    return list(act.fcurves)
overlay_arms(a, {1: Q_HOLD, int(a.frame_range[1]): Q_HOLD})

# Stand_Drink: idle body, the mug comes up, tips, goes down (4 s loop), head tilts back while drinking
src, act, objs = retarget.import_take(IDLE)
a = retarget.retarget(rig, src, act, "Stand_Drink", frame_range=(1, 120))
for o in objs:
    if o.name in bpy.data.objects: bpy.data.objects.remove(o)
bpy.data.actions.remove(act)
keys = list(range(1, 121, 3)) + [120]
overlay_arms(a, {f: mix(Q_HOLD, Q_SIP, drink_curve(f)) for f in keys})
rig.animation_data.action = a
for f in keys:
    sc.frame_set(f)
    pbh = rig.pose.bones[K("Head")]
    base = pbh.rotation_quaternion.copy()
    rest = rig.data.bones[K("Head")].matrix_local.to_3x3().normalized()
    ax = (rest.inverted() @ Vector((1, 0, 0))).normalized()
    pbh.rotation_quaternion = base @ Quaternion(ax, math.radians(-22 * drink_curve(f)))
    pbh.keyframe_insert("rotation_quaternion", frame=f, group=K("Head"))
ACTS["Stand_Drink"] = a

# Sit_Idle: seated, a slow breath and a small sway (4 s loop)
a = bpy.data.actions.new("Sit_Idle")
fq, fl = {}, {}
for f in range(1, 122, 10):
    t = math.sin((f - 1) / 120 * 2 * math.pi)
    q = bend(Q_SEAT, K("Spine1"), (1, 0, 0), 2.5 * t)
    q = bend(q, K("Head"), (0, 0, 1), 4 * math.sin((f - 1) / 120 * 2 * math.pi + 1.0))
    fq[f] = q; fl[f] = L_SEAT
keyset(a, fq, fl)
ACTS["Sit_Idle"] = a

# Sit_Drink: seated, lifts the mug from the table, drinks, sets it back (4 s loop)
a = bpy.data.actions.new("Sit_Drink")
fq, fl = {}, {}
for f in list(range(1, 121, 3)) + [120]:
    d = drink_curve(f)
    q = mix(Q_SEAT, Q_SEAT_SIP, d)
    q = bend(q, K("Head"), (1, 0, 0), -20 * d)
    q = bend(q, K("Spine1"), (1, 0, 0), -4 * d)
    fq[f] = q; fl[f] = L_SEAT
keyset(a, fq, fl)
ACTS["Sit_Drink"] = a
rig.animation_data.action = None
for pb in rig.pose.bones: pb.matrix_basis = Matrix()
bpy.context.view_layer.update()

# ------------------------------------------------------------------ the tankard, modelled in the hold pose and moved back to rest space
def tankard_on_hand(b, rig_obj):
    for pb in rig_obj.pose.bones: pb.matrix_basis = Matrix()
    bpy.context.view_layer.update()
    for name, q in Q_HOLD.items(): rig_obj.pose.bones[name].rotation_quaternion = q
    bpy.context.view_layer.update()
    pb = rig_obj.pose.bones[K("RightHand")]
    pose_m = pb.matrix                                   # armature space, posed
    rest_m = rig_obj.data.bones[K("RightHand")].matrix_local
    to_rest = rest_m @ pose_m.inverted()
    palm = pose_m @ Vector((0, 0.035, 0))                 # a little along the hand
    inward = (pose_m.to_3x3() @ Vector((1, 0, 0))).normalized()
    c = palm + Vector((0.0, 0.0, -0.005)) + inward * 0.0
    h = 0.075; r = 0.027
    base = c + Vector((0, 0, -h * 0.45))
    tmp = Body("tmp")
    tmp.tube(base, base + Vector((0, 0, h)), r, r * 0.95, "mug", "RightHand", sides=12)
    tmp.tube(base + Vector((0, 0, 0.01)), base + Vector((0, 0, 0.018)), r * 1.07, r * 1.07, "mug_band", "RightHand", sides=12)
    tmp.tube(base + Vector((0, 0, h - 0.016)), base + Vector((0, 0, h - 0.008)), r * 1.03, r * 1.03, "mug_band", "RightHand", sides=12)
    tmp.sphere(base + Vector((0, 0, h + 0.004)), (r * 0.98, r * 0.98, 0.014), "foam", "RightHand", segs=12, rings=6, keep=lambda co: co.z > -0.002)
    tmp.rbox(base + inward * (r + 0.008) + Vector((0, 0, h * 0.5)), (0.008, 0.012, h * 0.7), "mug", "RightHand", bevel=0.8,
             axes=(inward, Vector((0, 0, 1)).cross(inward)))
    # move into rest space and append to the patron's body
    for v in tmp.bm.verts:
        v.co = to_rest @ v.co
    for pb2 in rig_obj.pose.bones: pb2.matrix_basis = Matrix()
    bpy.context.view_layer.update()
    return tmp

# ------------------------------------------------------------------ painted texture (village-style pass)
# The palette colours are baked onto a proper UV unwrap, then painted like the LowPolyVillageAll textures:
# soft cool occlusion where parts meet, lighter tops, light on raised edges and brush blotches.
import numpy as np
PAINT_SIZE = 1024
DETAIL = os.path.join(ROOT, "Assets", "Materials", "VillageStyle", "Textures", "VS_Detail_Plaster.png")


def _bake_target(name, colorspace):
    img = bpy.data.images.new(name, PAINT_SIZE, PAINT_SIZE, alpha=False)
    img.colorspace_settings.name = colorspace
    return img


def _bake(ob, kind, target, palette_img=None, pointiness=False, **kw):
    mat = bpy.data.materials.new("bake_" + target.name); mat.use_nodes = True
    nt = mat.node_tree
    for n in list(nt.nodes): nt.nodes.remove(n)
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    if palette_img is not None:
        uvn = nt.nodes.new("ShaderNodeUVMap"); uvn.uv_map = "Palette"
        tx = nt.nodes.new("ShaderNodeTexImage"); tx.image = palette_img; tx.interpolation = 'Closest'
        em = nt.nodes.new("ShaderNodeEmission")
        nt.links.new(uvn.outputs["UV"], tx.inputs["Vector"]); nt.links.new(tx.outputs["Color"], em.inputs["Color"])
        nt.links.new(em.outputs["Emission"], out.inputs["Surface"])
    elif pointiness:
        geo = nt.nodes.new("ShaderNodeNewGeometry"); em = nt.nodes.new("ShaderNodeEmission")
        nt.links.new(geo.outputs["Pointiness"], em.inputs["Color"]); nt.links.new(em.outputs["Emission"], out.inputs["Surface"])
    else:
        bs = nt.nodes.new("ShaderNodeBsdfDiffuse"); nt.links.new(bs.outputs["BSDF"], out.inputs["Surface"])
    tn = nt.nodes.new("ShaderNodeTexImage"); tn.image = target
    nt.nodes.active = tn; tn.select = True
    ob.data.materials.clear(); ob.data.materials.append(mat)
    bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True); bpy.context.view_layer.objects.active = ob
    bpy.ops.object.bake(type=kind, use_clear=True, margin=6, **kw)


def _px(img):
    a = np.empty(PAINT_SIZE * PAINT_SIZE * 4, dtype=np.float32); img.pixels.foreach_get(a)
    return a.reshape(PAINT_SIZE, PAINT_SIZE, 4)


def _sstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0.0, 1.0); return t * t * (3 - 2 * t)


def paint_patron(ob, name):
    me = ob.data
    me.uv_layers[0].name = "Palette"
    paint_uv = me.uv_layers.new(name="UVMap")
    me.uv_layers.active = paint_uv
    bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True); bpy.context.view_layer.objects.active = ob
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(55), island_margin=0.006)
    bpy.ops.object.mode_set(mode='OBJECT')

    sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.samples = 32
    if sc.world is None: sc.world = bpy.data.worlds.new("bake_world")
    sc.world.light_settings.distance = 0.12            # occlusion reach on a 1 m tall figure
    col_img = _bake_target(name + "_col", 'sRGB'); _bake(ob, 'EMIT', col_img, palette_img=img)
    ao_img = _bake_target(name + "_ao", 'Non-Color'); _bake(ob, 'AO', ao_img)
    nrm_img = _bake_target(name + "_nrm", 'Non-Color'); _bake(ob, 'NORMAL', nrm_img, normal_space='OBJECT')
    pt_img = _bake_target(name + "_pt", 'Non-Color'); _bake(ob, 'EMIT', pt_img, pointiness=True)

    col = _px(col_img)[:, :, :3]
    ao = _px(ao_img)[:, :, 0:1]
    nz = _px(nrm_img)[:, :, 2:3] * 2.0 - 1.0
    pt = _px(pt_img)[:, :, 0:1]
    mid = float(np.median(pt))
    edge = _sstep(mid + 0.02, mid + 0.08, pt)
    cavity = _sstep(mid - 0.02, mid - 0.08, pt)
    ao = np.where(ao < 0.15, 1.0, ao).astype(np.float32)   # faces buried inside other parts are never seen
    shade = 1.0 - 0.5 * (1.0 - ao)
    cool = np.array([0.86, 0.84, 0.97], dtype=np.float32)
    tint = 1.0 + (cool - 1.0) * (1.0 - ao) * 1.2
    top = 0.9 + 0.25 * _sstep(-0.3, 0.9, nz)
    c = col * shade * tint * top * (1.0 - 0.2 * cavity)
    c = c + edge * 0.3 * (0.35 + 0.65 * c) * np.array([1.0, 0.96, 0.85], dtype=np.float32)
    # brush blotches from the village plaster swatch (stored linear, 0.5 = neutral), tiled 3x over the atlas
    if os.path.exists(DETAIL):
        d = bpy.data.images.load(DETAIL); d.colorspace_settings.name = 'Non-Color'
        dw, dh = d.size
        dp = np.empty(dw * dh * 4, dtype=np.float32); d.pixels.foreach_get(dp); dp = dp.reshape(dh, dw, 4)[:, :, 0]
        ys = (np.arange(PAINT_SIZE) * 3 * dh // PAINT_SIZE) % dh
        xs = (np.arange(PAINT_SIZE) * 3 * dw // PAINT_SIZE) % dw
        blot = dp[np.ix_(ys, xs)][:, :, None] * 2.0
        c = c * (1.0 + 0.22 * (blot - 1.0))
    grey = c.mean(axis=2, keepdims=True)
    c = np.clip(grey + (c - grey) * 1.1, 0.0, 1.0)

    out = bpy.data.images.new(name + "_Painted", PAINT_SIZE, PAINT_SIZE, alpha=False)
    out.colorspace_settings.name = 'Non-Color'
    out.pixels.foreach_set(np.concatenate([c, np.ones((PAINT_SIZE, PAINT_SIZE, 1), dtype=np.float32)], axis=2).ravel())
    path = os.path.join(OUT, name + "_Painted.png")
    out.filepath_raw = path; out.file_format = 'PNG'; out.save()
    out.colorspace_settings.name = 'sRGB'

    me.uv_layers.remove(me.uv_layers["Palette"])
    mat = bpy.data.materials.new("M_" + name); mat.use_nodes = True
    tx = mat.node_tree.nodes.new("ShaderNodeTexImage"); tx.image = out
    mat.node_tree.links.new(tx.outputs["Color"], mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"])
    mat.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.9
    me.materials.clear(); me.materials.append(mat)
    print("PAINTED", path, "median pointiness", mid)

# ------------------------------------------------------------------ build, export
for f in os.listdir(OUT):
    if f.endswith(".fbx") and f.startswith("Patron_"): os.remove(os.path.join(OUT, f))
results = []
for name, look in PATRONS.items():
    arm_obj = rig.copy(); arm_obj.data = rig.data.copy(); arm_obj.name = name; arm_obj.data.name = name + "_Rig"
    sc.collection.objects.link(arm_obj)
    arm_obj.animation_data_clear()
    for pb in arm_obj.pose.bones: pb.matrix_basis = Matrix()
    body = build_patron(name + "_Body", look)
    body_ob = body.finish(arm_obj)
    mug = tankard_on_hand(None, arm_obj)
    mug_ob = mug.finish(arm_obj); mug_ob.name = name + "_Tankard"
    # one mesh, one painted atlas: the tankard joins the body (its vertices keep the RightHand group)
    bpy.ops.object.select_all(action='DESELECT'); mug_ob.select_set(True); body_ob.select_set(True)
    bpy.context.view_layer.objects.active = body_ob
    bpy.ops.object.join()
    paint_patron(body_ob, name)
    arm_obj.animation_data_create()
    for take in ("Sit_Idle", "Sit_Drink", "Stand_Idle", "Stand_Drink"):
        tr = arm_obj.animation_data.nla_tracks.new(); tr.name = take
        st = tr.strips.new(take, 1, ACTS[take]); st.name = take
        if hasattr(st, "action_slot") and len(ACTS[take].slots): st.action_slot = ACTS[take].slots[0]   # Blender 4.4+ slotted actions
    results.append((arm_obj, body_ob))
    print("PATRON", name, len(body_ob.data.polygons), "faces")

rig.hide_set(True); rig.hide_render = True
for a in ACTS.values(): a.use_fake_user = True
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ROOT, "BlenderSources", "Tavern_Patrons.blend"))

for arm_obj, body_ob in results:
    bpy.ops.object.select_all(action='DESELECT')
    for o in (arm_obj, body_ob): o.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(OUT, arm_obj.name + ".fbx"), use_selection=True, object_types={'ARMATURE', 'MESH'},
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y',
        add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X',
        bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=True, bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True, bake_anim_step=1.0, bake_anim_simplify_factor=0.5,
        mesh_smooth_type='FACE', path_mode='STRIP', embed_textures=False)
print("PATRONS OK")
