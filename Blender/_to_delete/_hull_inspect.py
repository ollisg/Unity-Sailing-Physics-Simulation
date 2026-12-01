import bpy, json, mathutils
out = {"version": bpy.app.version_string, "dirty": bpy.data.is_dirty, "file": bpy.data.filepath,
       "unit_scale": bpy.context.scene.unit_settings.scale_length, "objects": []}
for o in bpy.data.objects:
    d = {"name": o.name, "type": o.type, "parent": o.parent.name if o.parent else None,
         "loc": [round(x,4) for x in o.location], "rot": [round(x,4) for x in o.rotation_euler],
         "scale": [round(x,4) for x in o.scale], "dims": [round(x,4) for x in o.dimensions],
         "mods": [m.type for m in o.modifiers]}
    if o.type == 'MESH':
        d["verts"] = len(o.data.vertices); d["polys"] = len(o.data.polygons)
        d["shape_keys"] = bool(o.data.shape_keys)
    out["objects"].append(d)
h = bpy.data.objects.get("Hull1")
if h:
    mw = h.matrix_world
    ws = [mw @ v.co for v in h.data.vertices]
    xs = [p.x for p in ws]; ys = [p.y for p in ws]; zs = [p.z for p in ws]
    out["hull_world_bounds"] = {"x": [min(xs), max(xs)], "y": [min(ys), max(ys)], "z": [min(zs), max(zs)]}
    out["hull_matrix_world"] = [[round(c,5) for c in row] for row in mw]
    # vertex count by z slab and by x slab
    import bmesh
    bm = bmesh.new(); bm.from_mesh(h.data)
    out["open_edges"] = sum(1 for e in bm.edges if len(e.link_faces) == 1)
    out["nonmanifold_edges"] = sum(1 for e in bm.edges if len(e.link_faces) > 2)
    bm.free()
    out["bevel_or_mirror"] = [m.type for m in h.modifiers]
json.dump(out, open("/Users/ollituunanen/Documents/GitHub/Unity Sailing Physics Simulation/Blender/_hull_inspect.json","w"), indent=1)
print("hull inspect written")
