import bpy
D=bpy.data
print("VER", bpy.app.version_string)
for o in sorted(D.objects, key=lambda o:o.name):
    if o.type=='MESH':
        bbx=[o.matrix_world@__import__('mathutils').Vector(c) for c in o.bound_box]
        mn=[round(min(v[i] for v in bbx),2) for i in range(3)]; mx=[round(max(v[i] for v in bbx),2) for i in range(3)]
        print("OBJ", o.name, sum(len(p.vertices)-2 for p in o.data.polygons), mn, mx, [c.name for c in o.users_collection])
    else: print("OBJ", o.name, o.type)
rig=D.objects["NPC_M_Rig"]
for b in rig.data.bones:
    h=rig.matrix_world@b.head_local
    print("BONE", b.name, [round(x,3) for x in h], b.parent.name if b.parent else None)
