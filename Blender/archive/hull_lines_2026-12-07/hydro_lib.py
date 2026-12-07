# Hydrostatics of a closed hull mesh by vertical rays (Blender bpy + mathutils). Level trim, flat water.
import bpy, numpy as np
from mathutils.bvhtree import BVHTree
from mathutils import Vector

def world_bvh(obj):
    dg = bpy.context.evaluated_depsgraph_get()
    return BVHTree.FromObject(obj, dg, deform=True, cage=False, epsilon=0.0)

def bottoms(obj, dx=0.004, dy=0.01):
    mw = obj.matrix_world
    pts = np.array([mw @ v.co for v in obj.data.vertices])
    xs = np.arange(pts[:,0].min()+dx/2, pts[:,0].max(), dx)
    ys = np.arange(pts[:,1].min()+dy/2, pts[:,1].max(), dy)
    # BVH in local space; rays transformed
    bvh = BVHTree.FromObject(obj, bpy.context.evaluated_depsgraph_get())
    inv = mw.inverted(); z0 = pts[:,2].min() - 1.0
    up = (inv.to_3x3() @ Vector((0,0,1))).normalized()
    B = np.full((len(ys), len(xs)), np.nan)
    for j, y in enumerate(ys):
        for i, x in enumerate(xs):
            hit = bvh.ray_cast(inv @ Vector((x, y, z0)), up, 5.0)
            if hit[0] is not None: B[j, i] = (mw @ hit[0]).z
    return xs, ys, B, dx, dy, pts

def hydro(xs, ys, B, dx, dy, w):
    d = np.where(np.isnan(B), 0.0, np.clip(w - B, 0, None))
    wet = d > 0
    V = d.sum()*dx*dy
    Aw = wet.sum()*dx*dy
    rows = np.where(wet.any(axis=1))[0]
    if len(rows) == 0: return None
    ylo, yhi = ys[rows[0]]-dy/2, ys[rows[-1]]+dy/2
    widths = wet.sum(axis=1)*dx
    sec = d.sum(axis=1)*dx
    T = w - np.nanmin(B)
    ycb = (d.sum(axis=1)*ys).sum()*dx*dy / V
    ycf = (wet.sum(axis=1)*ys).sum()*dx*dy / Aw
    return dict(V=V, Aw=Aw, ylo=ylo, yhi=yhi, L=yhi-ylo, B=widths.max(), Amax=sec.max(), T=T, ycb=ycb, ycf=ycf, sec=sec, widths=widths)

def level_at(xs, ys, B, dx, dy, Vt):
    lo, hi = np.nanmin(B), np.nanmin(B)+0.6
    for _ in range(50):
        m = 0.5*(lo+hi)
        if hydro(xs, ys, B, dx, dy, m)["V"] < Vt: lo = m
        else: hi = m
    return 0.5*(lo+hi)

def coeffs(h, bow_at_low_y):
    L = h["L"]
    frac = (lambda y: (y - h["ylo"])/L) if bow_at_low_y else (lambda y: (h["yhi"] - y)/L)
    lcb, lcf = frac(h["ycb"]), frac(h["ycf"])
    return dict(Lwl=L, Bwl=h["B"], T=h["T"], Aw=h["Aw"], V=h["V"], Cp=h["V"]/(h["Amax"]*L), Cm=h["Amax"]/(h["B"]*h["T"]),
                LCB=lcb, LCF=lcf, LCB_LCF=lcb/lcf)
