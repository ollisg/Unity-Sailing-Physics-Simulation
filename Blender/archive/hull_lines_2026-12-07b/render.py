import bpy, sys, math
from mathutils import Vector
out = sys.argv[sys.argv.index("--")+1]
sc = bpy.context.scene
for o in list(bpy.data.objects):
    if o.name != "Hull1": o.hide_render = True
h = bpy.data.objects["Hull1"]; h.hide_render = False
sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'SINGLE'
sc.display.shading.show_cavity = True
sc.render.resolution_x, sc.render.resolution_y = 900, 500; sc.render.film_transparent = False
cam = bpy.data.objects.get("Camera") or bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
if cam.name not in sc.collection.objects and not cam.users_collection: sc.collection.objects.link(cam)
sc.camera = cam; cam.data.type = 'ORTHO'
views = {"side": ((5,0.0,0.1), (math.radians(90),0,math.radians(90)), 4.6), "bow": ((0,-6,0.15), (math.radians(90),0,0), 1.7), "bottom": ((0,-0.2,-5), (math.pi,0,0), 4.6), "stern": ((0,6,0.15), (math.radians(90),0,math.radians(180)), 1.7),
         "persp": ((3.2,4.5,-1.2), None, 4.0)}
for name,(loc,rot,scale) in views.items():
    cam.location = loc; cam.data.ortho_scale = scale
    if rot: cam.rotation_euler = rot
    else:
        d = Vector((0,-0.2,0.1)) - Vector(loc); cam.rotation_euler = d.to_track_quat('-Z','Y').to_euler()
    sc.render.filepath = f"{out}_{name}.png"; bpy.ops.render.render(write_still=True)
