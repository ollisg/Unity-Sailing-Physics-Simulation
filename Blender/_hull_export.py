import bpy, json
P = "/Users/ollituunanen/Documents/GitHub/Unity Sailing Physics Simulation"
fbx = P + "/Assets/Graphics/Models/ILCA7.fbx"
old = open(P + "/Blender/_to_delete/ILCA7_before_midship.fbx", "rb").read()
bpy.ops.object.select_all(action='DESELECT')
sel = []
for o in bpy.data.objects:
    if (o.name + "\x00\x01Model").encode("latin1") in old and o.name in bpy.context.view_layer.objects:
        o.select_set(True); sel.append(o.name)
bpy.context.view_layer.objects.active = bpy.data.objects["Hull1"]
bpy.ops.export_scene.fbx(filepath=fbx, use_selection=True, global_scale=1.0, apply_unit_scale=True, apply_scale_options='FBX_SCALE_NONE',
    use_space_transform=True, bake_space_transform=True, object_types={'CAMERA','MESH','EMPTY','LIGHT','ARMATURE','OTHER'},
    use_mesh_modifiers=True, mesh_smooth_type='OFF', add_leaf_bones=True, primary_bone_axis='Y', secondary_bone_axis='X',
    bake_anim=True, path_mode='AUTO', axis_forward='-Z', axis_up='Y')
bpy.ops.wm.save_mainfile()
json.dump({"exported": sel}, open(P + "/Blender/_hull_export.json", "w"))
print("exported", sel)
