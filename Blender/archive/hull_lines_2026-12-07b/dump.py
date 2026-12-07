# Dumps Hull1's world-space vertices and triangles to hull.npz (next to this script).
import bpy, numpy as np, os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
o = bpy.data.objects["Hull1"]; me = o.data; me.calc_loop_triangles()
mw = np.array(o.matrix_world)
co = np.empty(len(me.vertices)*3); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
w = co @ mw[:3, :3].T + mw[:3, 3]
tri = np.empty(len(me.loop_triangles)*3, dtype=np.int64); me.loop_triangles.foreach_get("vertices", tri)
np.savez(os.path.join(HERE, "hull.npz"), w=w, tri=tri.reshape(-1, 3), mw=mw)
print("DUMPED", w.shape, tri.shape, "x", w[:,0].min(), w[:,0].max(), "y", w[:,1].min(), w[:,1].max(), "z", w[:,2].min(), w[:,2].max())
