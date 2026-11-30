import bpy, sys
sys.path.insert(0, r'D:\Unity\Blender_Scenes\Wolf')
import wolf_render
o = r'D:\Unity\_shots\2026-11-30_wolf\wip'
tag = sys.argv[-1]
for ob in bpy.data.objects:
    if ob.type=='CAMERA': ob.hide_render=True
arm = bpy.data.objects['Armature']
if arm.animation_data is None: arm.animation_data_create()
for t in arm.animation_data.nla_tracks: t.mute = True
arm.animation_data.action = None
for pb in arm.pose.bones:
    pb.location=(0,0,0); pb.rotation_quaternion=(1,0,0,0); pb.rotation_euler=(0,0,0); pb.scale=(1,1,1)
wolf_render.render_set(tag, o, views=['side','q34','head','front'])
for act, fr in (('Walk', 7), ('Attack', 12), ('Die', 34)):
    arm.animation_data.action = bpy.data.actions[act]
    if hasattr(arm.animation_data, 'action_slot') and bpy.data.actions[act].slots:
        arm.animation_data.action_slot = bpy.data.actions[act].slots[0]
    wolf_render.render_set(f'{tag}_{act}', o, views=['q34'], frame=fr)
