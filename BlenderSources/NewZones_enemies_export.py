# Exports Vili's low-poly mummy and the three pumpkins (D:\Unity\Blender_Scenes\AssetLibrary\Low poly enemies.blend)
# for the new zones. Runs in background on the saved .blend, which is never saved:
#   blender -b "...\Low poly enemies.blend" -P BlenderSources/NewZones_enemies_export.py -- <project root>
# One FBX per enemy in Assets/Models/NewZones/Enemies/<Name>.fbx: the rig, its skinned mesh, a dummy root empty (so Unity
# keeps the "Armature" level in clip paths) and one NLA strip per take (<Name>_Idle/_Walk|_Hop/_Attack/_Death).
# The sarcophagus goes out as a static prop. Colours: <Name>_materials.json (Principled base colour + emission).
import bpy, json, os, sys

args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
ROOT = args[0] if args else os.getcwd()
OUT = os.path.join(ROOT, "Assets", "Models", "NewZones", "Enemies")
os.makedirs(OUT, exist_ok=True)
scene = bpy.context.scene

# Every "<Name>_Rig" armature with a mesh "<Name>" is exported: the mummy and pumpkins in "Low poly enemies.blend",
# the people of the vampire subplot in "Low poly NPCs.blend" (BlenderSources/NewZones_npcs_build.py)
ENEMIES = [(o.name[:-4], o.name, o.name[:-4]) for o in bpy.data.objects
           if o.type == "ARMATURE" and o.name.endswith("_Rig") and o.name[:-4] in bpy.data.objects]


def mat_info(m):
    col, em = list(m.diffuse_color[:3]), [0, 0, 0]
    if m.use_nodes:
        p = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
        if p is not None:
            if not p.inputs["Base Color"].is_linked: col = list(p.inputs["Base Color"].default_value[:3])
            ec, es = p.inputs.get("Emission Color"), p.inputs.get("Emission Strength")
            if ec is not None and es is not None and es.default_value > 0:
                em = [c * es.default_value for c in ec.default_value[:3]]
    return {"name": m.name, "color": col, "emission": em, "alpha": 1.0}


def select_only(objs):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.hide_set(False); o.hide_viewport = False; o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]


for name, rig_name, mesh_name in ENEMIES:
    rig, mesh = bpy.data.objects[rig_name], bpy.data.objects[mesh_name]
    for coll in rig.users_collection:
        coll.hide_viewport = False
        lc = bpy.context.view_layer.layer_collection.children.get(coll.name)
        if lc: lc.exclude = False; lc.hide_viewport = False
    rig.animation_data_create()
    ad = rig.animation_data
    for t in list(ad.nla_tracks): ad.nla_tracks.remove(t)
    for act in [a for a in bpy.data.actions if a.name.startswith(name + "_")]:
        track = ad.nla_tracks.new(); track.name = act.name.split("_")[-1]
        strip = track.strips.new(track.name, int(act.frame_range[0]), act)
        if hasattr(strip, "action_slot") and len(act.slots): strip.action_slot = act.slots[0]
        track.mute = False
    ad.action = None
    # rest position at the origin: the pumpkin rigs sit at x 3..4.7 in the library
    keep = rig.location.copy(); rig.location = (0, 0, 0)
    dummy = bpy.data.objects.new(name + "_Root", None); scene.collection.objects.link(dummy)
    select_only([rig, mesh, dummy])
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + ".fbx"), use_selection=True,
                             object_types={"ARMATURE", "MESH", "EMPTY"}, apply_unit_scale=True,
                             apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
                             add_leaf_bones=False, bake_anim=True, bake_anim_use_nla_strips=True,
                             bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True,
                             bake_anim_simplify_factor=0.0, mesh_smooth_type="FACE", path_mode="STRIP")
    rig.location = keep
    bpy.data.objects.remove(dummy)
    mats = [mat_info(m) for m in mesh.data.materials if m]
    with open(os.path.join(OUT, name + "_materials.json"), "w") as f:
        json.dump({"materials": mats, "lights": []}, f, indent=1)
    print("NEWZONES_ENEMY", name, "tracks", [t.name for t in ad.nla_tracks])

for prop in [p for p in ("Sarcophagus_Base", "Sarcophagus_Lid") if p in bpy.data.objects]:
    o = bpy.data.objects[prop]
    keep = o.location.copy(); o.location = (0, 0, keep.z)
    select_only([o])
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, prop + ".fbx"), use_selection=True, object_types={"MESH"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
                             bake_anim=False, mesh_smooth_type="FACE", path_mode="STRIP")
    with open(os.path.join(OUT, prop + "_materials.json"), "w") as f:
        json.dump({"materials": [mat_info(m) for m in o.data.materials if m], "lights": []}, f, indent=1)
    o.location = keep
print("NEWZONES_ENEMIES_DONE")
