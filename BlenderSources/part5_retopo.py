"""Castle of Dice - Part 5 Retopo & Optimization Pipeline.

Decimates/retopologizes all 5 over-budget targets (6 FBXs) in Blender while protecting faces, hands,
material boundaries, UVs, skeleton bone axes, and animation takes, then saves updated .blend sources
and re-exports directly to the Unity project FBX paths.
"""

import os
import bpy
from mathutils import Euler


ROOT = r"D:\Unity\castle-workflow"


def _win_override():
    win = bpy.context.window or bpy.context.window_manager.windows[0]
    scr = win.screen
    area = next(a for a in scr.areas if a.type == "VIEW_3D")
    reg = next(r for r in area.regions if r.type == "WINDOW")
    return bpy.context.temp_override(window=win, area=area, region=reg, screen=scr)


def _tri_count(obj):
    return sum(len(p.vertices) - 2 for p in obj.data.polygons)


def _select_only(objs, active=None):
    for o in bpy.data.objects:
        o.select_set(False)
    for o in objs:
        o.hide_viewport = False
        o.hide_render = False
        o.select_set(True)
    if active is not None:
        bpy.context.view_layer.objects.active = active


def _weld_doubles(obj, dist=0.0002):
    with _win_override():
        _select_only([obj], obj)
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.mesh.remove_doubles(threshold=dist)
        bpy.ops.object.mode_set(mode="OBJECT")


def _decimate(obj, target_ratio, weight_fn=None, factor=0.65, delimit=("UV", "SEAM")):
    vg_name = None
    if weight_fn is not None:
        vg_name = "_p5_keep_mask"
        if vg_name in obj.vertex_groups:
            obj.vertex_groups.remove(obj.vertex_groups[vg_name])
        vg = obj.vertex_groups.new(name=vg_name)
        for v in obj.data.vertices:
            w = float(weight_fn(v))
            if w > 0.0:
                vg.add([v.index], max(0.0, min(1.0, w)), "REPLACE")

    with _win_override():
        _select_only([obj], obj)
        # Ensure Decimate runs BEFORE any modifier stack issues; apply immediately
        mod = obj.modifiers.new(name="_P5Decimate", type="DECIMATE")
        mod.decimate_type = "COLLAPSE"
        mod.ratio = target_ratio
        mod.use_collapse_triangulate = True
        mod.delimit = set(delimit)
        if vg_name is not None:
            mod.vertex_group = vg_name
            mod.invert_vertex_group = True  # Verified: True keeps high-weight verts protected
            mod.vertex_group_factor = factor
        bpy.ops.object.modifier_move_to_index(modifier=mod.name, index=0)
        bpy.ops.object.modifier_apply(modifier=mod.name)

    if vg_name is not None and vg_name in obj.vertex_groups:
        obj.vertex_groups.remove(obj.vertex_groups[vg_name])

    # Keep skinning strict (max 4 weights/vert, normalized) when rigged
    if len(obj.vertex_groups) > 0:
        with _win_override():
            _select_only([obj], obj)
            bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)
            bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)


def _calibrate_decimate(obj, target_tris, weight_fn=None, factor=0.65, delimit=("UV", "SEAM")):
    cur = _tri_count(obj)
    if cur <= target_tris:
        return cur
    ratio = max(0.08, min(0.95, float(target_tris) / float(cur)))
    _decimate(obj, ratio, weight_fn=weight_fn, factor=factor, delimit=delimit)
    after = _tri_count(obj)
    # Optional second fine trim if overshoot > 8%
    if after > int(target_tris * 1.08):
        ratio2 = max(0.25, float(target_tris) / float(after))
        _decimate(obj, ratio2, weight_fn=weight_fn, factor=factor * 0.5, delimit=delimit)
        after = _tri_count(obj)
    return after


def process_mirror_twin():
    blend_path = os.path.join(ROOT, "BlenderSources", "MirrorTwin.blend")
    fbx_out = os.path.join(ROOT, "Assets", "Characters", "MirrorTwin", "MirrorTwin.fbx")
    bpy.ops.wm.open_mainfile(filepath=blend_path)

    body = bpy.data.objects["Twin_Body"]
    skirt = bpy.data.objects["Twin_Skirt"]
    belt = bpy.data.objects["Twin_Belt"]
    trident = bpy.data.objects["Twin_Trident"]
    arm = bpy.data.objects["Armature"]

    def w_body(v):
        x, y, z = v.co.x, v.co.y, v.co.z
        if z > 1.38:
            return 1.0  # Face, eyes, lips, elf ears, crown hair
        if abs(x) > 0.56:
            return 0.70  # Hands
        if 1.12 < z < 1.38 and abs(x) < 0.16 and y < -0.02:
            return 0.60  # Chest/collar silhouette
        return 0.0

    def w_skirt(v):
        z = v.co.z
        if z > 0.85:
            return 0.85
        if z < 0.16:
            return 0.70
        return 0.0

    def w_trident(v):
        # Head tines at y < -0.40, butt spike at y > 0.35
        if v.co.y < -0.45 or v.co.y > 0.35:
            return 0.80
        return 0.0

    _weld_doubles(belt, 0.0002)
    _weld_doubles(trident, 0.0002)

    t_body = _calibrate_decimate(body, 4550, weight_fn=w_body, factor=0.65, delimit=("UV", "SEAM"))
    t_skirt = _calibrate_decimate(skirt, 1650, weight_fn=w_skirt, factor=0.55, delimit=("UV", "SEAM"))
    t_belt = _calibrate_decimate(belt, 580, weight_fn=None, delimit=("MATERIAL",))
    t_trident = _calibrate_decimate(trident, 500, weight_fn=w_trident, factor=0.60, delimit=("MATERIAL", "UV"))

    # Match MirrorTwin_scripts/export.py rest pose & MirrorTwin.fbx export settings exactly
    if arm.animation_data:
        arm.animation_data_clear()
    for pb in arm.pose.bones:
        pb.rotation_quaternion = (1, 0, 0, 0)
        pb.location = (0, 0, 0)
    if "MirrorTwin_Ref" not in bpy.data.objects:
        ref = bpy.data.objects.new("MirrorTwin_Ref", None)
        bpy.context.scene.collection.objects.link(ref)
    bpy.context.scene.render.fps = 30
    bpy.context.scene.frame_set(0)
    bpy.context.view_layer.update()

    bpy.ops.wm.save_as_mainfile(filepath=blend_path)

    with _win_override():
        bpy.ops.export_scene.fbx(
            filepath=fbx_out,
            use_selection=False,
            object_types={"ARMATURE", "MESH", "EMPTY"},
            bake_anim=False,
            apply_unit_scale=True,
            apply_scale_options="FBX_SCALE_UNITS",
            add_leaf_bones=False,
            path_mode="STRIP",
            embed_textures=False,
            mesh_smooth_type="FACE",
            use_armature_deform_only=True,
        )

    total = t_body + t_skirt + t_belt + t_trident
    print(f"[MirrorTwin] body={t_body}, skirt={t_skirt}, belt={t_belt}, trident={t_trident} -> TOTAL={total}")
    return total


def process_elf_waitress():
    blend_path = os.path.join(ROOT, "BlenderSources", "Elf_Waitress.blend")
    fbx_out = os.path.join(ROOT, "Assets", "Characters", "NPC_Elf_Waitress", "Elf_Waitress.fbx")
    bpy.ops.wm.open_mainfile(filepath=blend_path)

    arm = bpy.data.objects["Elf_Waitress"]
    body = bpy.data.objects["Elf_Waitress_Body"]
    tray_beer = bpy.data.objects["Tray_Beer"]
    tray_bread = bpy.data.objects["Tray_Bread"]

    def w_waitress(v):
        x, y, z = v.co.x, v.co.y, v.co.z
        # Back ponytail bulk is behind the torso (y > 0.035) and can be heavily simplified
        if y > 0.035 and z > 0.35 and abs(x) < 0.16:
            return 0.0
        if z > 0.845 and y < 0.015:
            return 1.0  # Face, eyes, mouth, front bangs, ears
        if abs(x) > 0.34:
            return 0.70  # Hands gripping trays
        if 0.50 <= z <= 0.845:
            return 0.55  # Bodice, arms, waist, upper hips
        return 0.45      # Slit green skirt, thighs, calves, boots

    t_body = _calibrate_decimate(body, 3850, weight_fn=w_waitress, factor=0.55, delimit=("UV",))
    t_beer = _calibrate_decimate(tray_beer, 520, weight_fn=None, delimit=("UV",))
    t_bread = _calibrate_decimate(tray_bread, 330, weight_fn=None, delimit=("UV",))

    # Match stage6_export.py save/export sequence
    for pb in arm.pose.bones:
        pb.matrix_basis.identity()
    if arm.animation_data:
        arm.animation_data.action = None
        for tr in arm.animation_data.nla_tracks:
            tr.mute = True
    bpy.context.view_layer.update()
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)

    if arm.animation_data:
        for tr in arm.animation_data.nla_tracks:
            tr.mute = False
    with _win_override():
        _select_only([arm, body, tray_bread, tray_beer], arm)
        bpy.ops.export_scene.fbx(
            filepath=fbx_out,
            use_selection=True,
            object_types={"ARMATURE", "MESH"},
            apply_unit_scale=True,
            apply_scale_options="FBX_SCALE_UNITS",
            axis_forward="-Z",
            axis_up="Y",
            add_leaf_bones=False,
            primary_bone_axis="Y",
            secondary_bone_axis="X",
            bake_anim=True,
            bake_anim_use_all_bones=True,
            bake_anim_use_nla_strips=True,
            bake_anim_use_all_actions=False,
            bake_anim_force_startend_keying=True,
            bake_anim_step=1.0,
            bake_anim_simplify_factor=0.5,
            mesh_smooth_type="FACE",
            use_mesh_modifiers=True,
            use_armature_deform_only=False,
            path_mode="STRIP",
            embed_textures=False,
        )

    total = t_body + t_beer + t_bread
    print(f"[Elf_Waitress] body={t_body}, tray_beer={t_beer}, tray_bread={t_bread} -> TOTAL={total}")
    return total


def process_blonde_elf():
    blend_path = os.path.join(ROOT, "BlenderSources", "BlondeElf.blend")
    fbx_out = os.path.join(ROOT, "Assets", "Characters", "BlondeElf", "BlondeElf.fbx")
    bpy.ops.wm.open_mainfile(filepath=blend_path)

    arm = bpy.data.objects["Armature"]
    body = bpy.data.objects["BlondeElf_Body"]

    def w_blonde(v):
        x, y, z = v.co.x, v.co.y, v.co.z
        if y > 0.08 and z < 1.50 and abs(x) < 0.25:
            return 0.0  # Back long hair cape bulk
        if z > 1.38 and y < 0.06:
            return 1.0  # Face, eyes, eyebrows, grin lips, elf ears
        if abs(x) > 0.56:
            return 0.70  # Hands
        if 0.55 < z <= 1.38 and y < 0.05:
            return 0.45  # Smooth thighs, bodice, front tab swirl
        return 0.15

    t_body = _calibrate_decimate(body, 4650, weight_fn=w_blonde, factor=0.55, delimit=("UV", "SEAM"))

    if arm.animation_data:
        arm.animation_data_clear()
    for pb in arm.pose.bones:
        pb.rotation_quaternion = (1, 0, 0, 0)
        pb.location = (0, 0, 0)
    if "BlondeElf_Ref" not in bpy.data.objects:
        ref = bpy.data.objects.new("BlondeElf_Ref", None)
        bpy.context.scene.collection.objects.link(ref)
    bpy.context.scene.render.fps = 30
    bpy.context.scene.frame_set(0)
    bpy.context.view_layer.update()

    bpy.ops.wm.save_as_mainfile(filepath=blend_path)

    with _win_override():
        bpy.ops.export_scene.fbx(
            filepath=fbx_out,
            use_selection=False,
            object_types={"ARMATURE", "MESH", "EMPTY"},
            bake_anim=False,
            apply_unit_scale=True,
            apply_scale_options="FBX_SCALE_UNITS",
            add_leaf_bones=False,
            path_mode="STRIP",
            embed_textures=False,
            mesh_smooth_type="FACE",
            use_armature_deform_only=True,
        )

    print(f"[BlondeElf] body={t_body}")
    return t_body


def _reimport_tripo_retopo(fbx_path, blend_save_path, target_tris, weight_fn, factor=0.55):
    bpy.ops.wm.read_homefile(use_empty=False, use_factory_startup=True)
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)

    with _win_override():
        bpy.ops.import_scene.fbx(filepath=fbx_path, automatic_bone_orientation=False, use_anim=True)

    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    mesh = next(o for o in bpy.data.objects if o.type == "MESH")

    # Convert imported actions into NLA strips named without the "Armature|" prefix
    arm.animation_data_create()
    arm.animation_data.action = None
    for t in list(arm.animation_data.nla_tracks):
        arm.animation_data.nla_tracks.remove(t)
    for act in sorted(list(bpy.data.actions), key=lambda a: a.name):
        take_name = act.name.split("|", 1)[-1]
        act.name = take_name
        tr = arm.animation_data.nla_tracks.new()
        tr.name = take_name
        st = tr.strips.new(take_name, int(round(act.frame_range[0])), act)
        st.name = take_name
        if hasattr(st, "action_slot") and act.slots:
            st.action_slot = act.slots[0]
        st.extrapolation = "NOTHING"

    # Reset pose cleanly before decimating
    for pb in arm.pose.bones:
        pb.matrix_basis.identity()
    for tr in arm.animation_data.nla_tracks:
        tr.mute = True
    bpy.context.view_layer.update()

    t_after = _calibrate_decimate(mesh, target_tris, weight_fn=weight_fn, factor=factor, delimit=("UV",))

    # Restore NLA tracks for FBX bake
    for tr in arm.animation_data.nla_tracks:
        tr.mute = False
    bpy.context.scene.frame_set(1)
    bpy.context.view_layer.update()

    bpy.ops.wm.save_as_mainfile(filepath=blend_save_path)

    with _win_override():
        _select_only([arm, mesh], arm)
        bpy.ops.export_scene.fbx(
            filepath=fbx_path,
            use_selection=True,
            object_types={"ARMATURE", "MESH"},
            apply_unit_scale=True,
            apply_scale_options="FBX_SCALE_ALL",
            axis_forward="-Z",
            axis_up="Y",
            add_leaf_bones=False,
            primary_bone_axis="Y",
            secondary_bone_axis="X",
            bake_anim=True,
            bake_anim_use_all_bones=True,
            bake_anim_use_nla_strips=True,
            bake_anim_use_all_actions=False,
            bake_anim_force_startend_keying=True,
            bake_anim_step=1.0,
            bake_anim_simplify_factor=0.5,
            mesh_smooth_type="FACE",
            use_mesh_modifiers=True,
            use_armature_deform_only=False,
            path_mode="STRIP",
            embed_textures=False,
        )

    return t_after


def process_golems():
    def w_golem(v):
        x, y, z = v.co.x, v.co.y, v.co.z
        if z > 0.56 and abs(x) < 0.14:
            return 0.90  # Stone skull/face/eyes
        if abs(x) > 0.25 and 0.25 < z < 0.52:
            return 0.50  # Heavy stone fists
        return 0.0

    g1 = os.path.join(ROOT, "Assets", "Characters", "3_Boss_1st stage_stone+golem+3d+model(1)", "tripo_convert_013987b6-8a6c-453f-b599-cc964fbc38ee.fbx")
    g2 = os.path.join(ROOT, "Assets", "Characters", "3_Boss+2nd+stage+stone+golem+3d+model_Clone1", "tripo_convert_88af72af-f931-4552-992d-56645f758afc.fbx")

    t1 = _reimport_tripo_retopo(g1, os.path.join(ROOT, "BlenderSources", "Golem_Stage1_retopo.blend"), 7400, w_golem, factor=0.55)
    t2 = _reimport_tripo_retopo(g2, os.path.join(ROOT, "BlenderSources", "Golem_Stage2_retopo.blend"), 7400, w_golem, factor=0.55)
    print(f"[Golems] stage1={t1}, stage2={t2}")
    return t1, t2


def process_rat():
    def w_rat(v):
        x, y, z = v.co.x, v.co.y, v.co.z
        if x > 0.22:
            return 0.95  # Snout, whiskers, eyes, ears
        if z < 0.09:
            return 0.65  # Claws/paws
        if x < -0.35:
            return 0.55  # Tail tip
        return 0.0

    rat_fbx = os.path.join(ROOT, "Assets", "Characters", "low-poly+rat+3d+model(1)", "tripo_convert_7efcb97a-f610-452a-92cc-f77e43bb2a34.fbx")
    t_rat = _reimport_tripo_retopo(rat_fbx, os.path.join(ROOT, "BlenderSources", "Enemy_Rat_retopo.blend"), 2820, w_rat, factor=0.48)
    print(f"[Enemy_Rat] tris={t_rat}")
    return t_rat


def main():
    mt = process_mirror_twin()
    ew = process_elf_waitress()
    be = process_blonde_elf()
    g1, g2 = process_golems()
    rt = process_rat()
    print("\n=== PART 5 RETOPO SUMMARY ===")
    print(f"  MirrorTwin:     {mt} tris (target <= 8200)")
    print(f"  Elf_Waitress:   {ew} tris (target <= 4800)")
    print(f"  BlondeElf:      {be} tris (target <= 4800)")
    print(f"  Golem_Stage1:   {g1} tris (target <= 8000)")
    print(f"  Golem_Stage2:   {g2} tris (target <= 8000)")
    print(f"  Enemy_Rat:      {rt} tris (target <= 3000)")


if __name__ == "__main__":
    main()
