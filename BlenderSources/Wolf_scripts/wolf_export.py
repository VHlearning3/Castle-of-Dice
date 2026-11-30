# Export Wolf_v2.blend to FBX the same way as the old Wolf.fbx (Blender defaults, NLA takes, no leaf bones).
import bpy
OUT = r'D:\Unity\Blender_Scenes\Wolf\export\Wolf.fbx'
arm = bpy.data.objects['Armature']; mesh = bpy.data.objects['Wolf_Mesh']
for t in arm.animation_data.nla_tracks: t.mute = False
arm.animation_data.action = None
for pb in arm.pose.bones:
    pb.location = (0, 0, 0); pb.rotation_quaternion = (1, 0, 0, 0); pb.rotation_euler = (0, 0, 0); pb.scale = (1, 1, 1)
bpy.ops.object.select_all(action='DESELECT')
arm.select_set(True); mesh.select_set(True); bpy.context.view_layer.objects.active = arm
bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, object_types={'ARMATURE', 'MESH'},
    add_leaf_bones=False, bake_anim=True, bake_anim_use_nla_strips=True, bake_anim_use_all_actions=False,
    bake_anim_force_startend_keying=True, path_mode='COPY', embed_textures=False)
print('EXPORTED', OUT)
