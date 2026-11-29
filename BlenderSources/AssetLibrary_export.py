# Exports every weapon and item of D:\Unity\Blender_Scenes\AssetLibrary\CastleOfDice_Assets.blend
# to Assets/Models/AssetLibrary/<Collection>/<Object>.fbx, one FBX per object with its origin
# (the grip / base point) at the world origin, plus AssetLibrary_materials.json with each
# material's base colour and emission. The .blend is opened read-only: nothing is saved.
#
# Run inside Blender (the open window, via the MCP add-on), after opening the .blend:
#   exec(open(r"D:\Unity\castle-assetlib\BlenderSources\AssetLibrary_export.py").read())
import bpy, json, os

ROOT = r"D:\Unity\castle-assetlib\Assets\Models\AssetLibrary"
COLLECTIONS = ["Swords", "Axes", "Bows", "Daggers", "Hammers", "Knuckles",
               "Shields", "Spears", "Staves", "Items"]


def mat_info(m):
    col, emi, strength = [0.8, 0.8, 0.8], [0, 0, 0], 0.0
    if m.use_nodes:
        for n in m.node_tree.nodes:
            if n.type == "BSDF_PRINCIPLED":
                col = list(n.inputs["Base Color"].default_value)[:3]
                emi = list(n.inputs["Emission Color"].default_value)[:3]
                strength = n.inputs["Emission Strength"].default_value
                break
    else:
        col = list(m.diffuse_color)[:3]
    return {"name": m.name, "color": col,
            "emission": [c * strength for c in emi], "alpha": 1.0}


def run():
    exported, mats = [], {}
    for cname in COLLECTIONS:
        col = bpy.data.collections[cname]
        folder = os.path.join(ROOT, cname)
        os.makedirs(folder, exist_ok=True)
        for ob in [o for o in col.objects if o.type == "MESH" and o.parent is None]:
            for s in ob.material_slots:
                if s.material:
                    mats[s.material.name] = mat_info(s.material)
            saved = ob.matrix_world.copy()
            ob.location = (0, 0, 0)
            for o in bpy.context.view_layer.objects:
                o.select_set(False)
            ob.select_set(True)
            bpy.context.view_layer.objects.active = ob
            bpy.ops.export_scene.fbx(
                filepath=os.path.join(folder, ob.name + ".fbx"),
                use_selection=True, object_types={"MESH"},
                apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
                axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                use_mesh_modifiers=True, mesh_smooth_type="FACE",
                add_leaf_bones=False, bake_anim=False, path_mode="STRIP")
            ob.matrix_world = saved
            exported.append(cname + "/" + ob.name)
    with open(os.path.join(ROOT, "AssetLibrary_materials.json"), "w") as f:
        json.dump({"materials": sorted(mats.values(), key=lambda m: m["name"])}, f, indent=1)
    return {"exported": len(exported), "materials": len(mats)}


result = run()
