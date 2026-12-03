# Enemies v2 (2026-12-03): shared setup for the kit characters and the plain-FBX props.
# Run everything in background Blender only:
#   blender.exe -b <NPC_SharedKit.blend> --factory-startup --python <script.py> -- <args>
# The shared NPC kit tools are imported read-only; their output folders are redirected in memory to this worktree.
import bpy, bmesh, math, os, sys
import numpy as np
from mathutils import Vector, Matrix

TOOLS = r"D:\Unity\Blender_Scenes\BaseCharacters\NPC_UBC\_tools"
GTOOLS = r"D:\Unity\Blender_Scenes\BaseCharacters\NPC_UBC\_gemini_tools"
HERO_TOOLS = r"D:\Unity\Blender_Scenes\BaseCharacters\Heroes_UBC\_tools"
for p in (HERO_TOOLS, GTOOLS, TOOLS):
    if p not in sys.path: sys.path.insert(0, p)

ROOT = r"D:\Unity\castle-enemies"
UNITY_NPC = os.path.join(ROOT, "Assets", "Characters", "NPC_UBC")
UNITY_PROPS = os.path.join(ROOT, "Assets", "Characters", "EnemiesV2")
BLEND_PROPS = r"D:\Unity\Blender_Scenes\EnemiesV2"
SHOTS = r"D:\Unity\_shots\2026-12-03_enemies\blender"
NEW_CHARS = ("Thornling", "SmugglerCutthroat", "SmugglerPowderman", "PactAcolyte")   # the only names these scripts may write
for d in (SHOTS, BLEND_PROPS): os.makedirs(d, exist_ok=True)

D = bpy.data


def redirect_kit():
    """Point the kit pipeline at this worktree and at today's shots folder (module globals, nothing on disk changes)."""
    import npc_common, npc_build
    npc_common.SHOTS = SHOTS; npc_build.SHOTS = SHOTS; npc_build.UNITY = UNITY_NPC; npc_build.SZ = 1024
    return npc_common, npc_build


def guard(name):
    if name not in NEW_CHARS: raise RuntimeError("EnemiesV2 scripts only write " + ", ".join(NEW_CHARS))


# ------------------------------------------------------------------------------------------------ geometry
def frame(tang):
    t = tang.normalized()
    ref = Vector((0, 0, 1)) if abs(t.z) < 0.9 else Vector((1, 0, 0))
    u = t.cross(ref).normalized(); v = t.cross(u).normalized()
    return u, v


def tube(bm, pts, radii, sides=4, cap0=True, tip=True, twist=0.0):
    """Tapering low-poly tube along pts (list of Vector); the last point becomes a single tip vertex when tip=True."""
    pts = [Vector(p) for p in pts]; n = len(pts); rings = []
    last = n - 1 if tip else n
    for k in range(last):
        tg = (pts[min(k + 1, n - 1)] - pts[max(k - 1, 0)])
        u, v = frame(tg)
        rings.append([bm.verts.new(pts[k] + (u * math.cos(a) + v * math.sin(a)) * radii[k])
                      for a in [2 * math.pi * i / sides + twist * k for i in range(sides)]])
    for j in range(len(rings) - 1):
        for i in range(sides):
            bm.faces.new((rings[j][i], rings[j][(i + 1) % sides], rings[j + 1][(i + 1) % sides], rings[j + 1][i]))
    if tip:
        tv = bm.verts.new(pts[-1])
        for i in range(sides): bm.faces.new((rings[-1][i], rings[-1][(i + 1) % sides], tv))
    else:
        bm.faces.new(rings[-1])
    if cap0: bm.faces.new(list(reversed(rings[0])))
    return rings


def cone(bm, base, direction, length, radius, sides=3):
    d = Vector(direction).normalized(); u, v = frame(d); base = Vector(base)
    ring = [bm.verts.new(base + (u * math.cos(a) + v * math.sin(a)) * radius) for a in [2 * math.pi * i / sides for i in range(sides)]]
    tv = bm.verts.new(base + d * length)
    for i in range(sides): bm.faces.new((ring[i], ring[(i + 1) % sides], tv))
    bm.faces.new(list(reversed(ring)))


def leaf(bm, base, direction, length, width, up=Vector((0, 0, 1)), bend=0.25):
    """Closed thin leaf (4 tris): readable from both sides without a double-sided material."""
    d = Vector(direction).normalized(); s = d.cross(up)
    if s.length < 1e-4: s = Vector((1, 0, 0))
    s.normalize(); nrm = s.cross(d).normalized(); base = Vector(base)
    a = bm.verts.new(base); t = bm.verts.new(base + d * length + nrm * (bend * length * 0.3))
    l = bm.verts.new(base + d * length * 0.45 - s * width * 0.5 + nrm * width * 0.12)
    r = bm.verts.new(base + d * length * 0.45 + s * width * 0.5 + nrm * width * 0.12)
    k = bm.verts.new(base + d * length * 0.45 - nrm * width * 0.10)
    bm.faces.new((a, l, t)); bm.faces.new((a, t, r)); bm.faces.new((a, k, l)); bm.faces.new((k, t, l))
    bm.faces.new((a, r, k)); bm.faces.new((k, r, t))


def octa(bm, c, r):
    c = Vector(c); r = Vector(r) if not isinstance(r, (int, float)) else Vector((r, r, r))
    vs = [bm.verts.new(c + Vector(o) * 1.0) for o in ((r.x, 0, 0), (-r.x, 0, 0), (0, r.y, 0), (0, -r.y, 0), (0, 0, r.z), (0, 0, -r.z))]
    for a, b, cc in ((0, 2, 4), (2, 1, 4), (1, 3, 4), (3, 0, 4), (2, 0, 5), (1, 2, 5), (3, 1, 5), (0, 3, 5)):
        bm.faces.new((vs[a], vs[b], vs[cc]))


# ------------------------------------------------------------------------------------------------ review renders
def _camera(center, size, az, el):
    sc = bpy.context.scene
    cam = D.objects.get("Ev2Cam") or D.objects.new("Ev2Cam", D.cameras.new("Ev2Cam"))
    if cam.name not in sc.collection.objects: sc.collection.objects.link(cam)
    cam.data.type = 'ORTHO'; cam.data.ortho_scale = size; sc.camera = cam
    a, e = math.radians(az), math.radians(el)
    d = Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e)))
    cam.location = Vector(center) + d * 12; cam.rotation_euler = d.to_track_quat('Z', 'Y').to_euler()
    cam.data.clip_end = 100
    return cam


def sheet_render(objs, name, views=((0, 0), (90, 0), (180, 0), (35, 40)), res=(420, 600), color='TEXTURE', bg=(0.27, 0.30, 0.34), pad=1.10, flat=False):
    """One PNG with all views side by side: SHOTS/<name>_sheet.png. views = (azimuth, elevation) in degrees; 0 = front (-Y)."""
    import npc_common
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'; sh = sc.display.shading
    sh.light = 'STUDIO'; sh.color_type = color; sh.show_cavity = True; sh.show_shadows = False
    sc.render.film_transparent = False
    if sc.world is None: sc.world = D.worlds.new("Ev2World")
    sc.world.use_nodes = False; sc.world.color = bg
    sc.render.resolution_x, sc.render.resolution_y = res; sc.render.resolution_percentage = 100
    keep = set(o.name for o in objs)
    hid = {o.name: o.hide_render for o in D.objects}
    for o in D.objects: o.hide_render = o.name not in keep
    dg = bpy.context.evaluated_depsgraph_get(); pts = []
    for o in objs:
        if o.type != 'MESH': continue
        e = o.evaluated_get(dg); pts += [e.matrix_world @ v.co for v in e.data.vertices]
    mn = [min(p[i] for p in pts) for i in range(3)]; mx = [max(p[i] for p in pts) for i in range(3)]
    center = [(mn[i] + mx[i]) / 2 for i in range(3)]
    ext = max(mx[2] - mn[2], max(mx[0] - mn[0], mx[1] - mn[1]) * res[1] / res[0])
    paths = []
    for i, (az, el) in enumerate(views):
        _camera(center, ext * pad, az, el)
        p = os.path.join(SHOTS, f"_{name}_v{i}.png"); sc.render.filepath = p
        bpy.ops.render.render(write_still=True); paths.append(p)
    out = npc_common.sheet(paths, os.path.join(SHOTS, f"{name}_sheet.png"))
    for p in paths:
        try: os.remove(p)
        except OSError: pass
    for o in D.objects: o.hide_render = hid.get(o.name, False)
    print("SHEET", out)
    return out


def tri_count(o): return sum(len(p.vertices) - 2 for p in o.data.polygons)
