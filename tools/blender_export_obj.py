"""Export a hull FBX as a world-coordinate OBJ for tools/panel_wave.py (run by Blender):

    /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup -P tools/blender_export_obj.py -- \\
        Assets/Graphics/Models/ILCA7simplifiedhull.fbx TestResults/ilca_hull.obj

A third argument keeps only the mesh object of that name (the detailed hull of ILCA7.fbx is "Hull1")."""
import bpy, sys
src, dst, *only = sys.argv[sys.argv.index('--')+1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
with open(dst,'w') as f:
    n=1
    for o in bpy.data.objects:
        if o.type!='MESH' or (only and o.name!=only[0]): continue
        me=o.data; me.calc_loop_triangles(); M=o.matrix_world
        for v in me.vertices:
            p=M@v.co; f.write(f"v {p.x:.6f} {p.y:.6f} {p.z:.6f}\n")
        for t in me.loop_triangles:
            f.write("f %d %d %d\n"%tuple(n+i for i in t.vertices))
        n+=len(me.vertices)
