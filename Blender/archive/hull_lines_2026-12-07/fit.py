import bpy, sys, json, math, numpy as np
import os; HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import importlib, hydro_lib as H; importlib.reload(H)
VT = 0.16293
T_REF = dict(Lwl=3.795, Bwl=1.105, Aw=2.873, T=0.0953, LCB=0.531, Cm=0.757, LCB_LCF=0.940)
T_REF["Cp"] = VT / (T_REF["Cm"]*T_REF["Bwl"]*T_REF["T"]*T_REF["Lwl"])
W = dict(Lwl=1, Bwl=1, Aw=2, T=1, LCB=3, Cm=2, LCB_LCF=2, Cp=2)
o = bpy.data.objects["Hull1"]; me = o.data
mw = np.array(o.matrix_world); mwi = np.linalg.inv(mw)
co = np.empty(len(me.vertices)*3); me.vertices.foreach_get("co", co); co = co.reshape(-1,3)
w0 = co @ mw[:3,:3].T + mw[:3,3]
xs, ys, Bm, dx, dy, _ = H.bottoms(o)
zw = H.level_at(xs, ys, Bm, dx, dy, VT); h0 = H.hydro(xs, ys, Bm, dx, dy, zw)
bow, stern = h0["ylo"], h0["yhi"]; T0 = h0["T"]; x0 = 0.5*(w0[:,0].min()+w0[:,0].max())
t = np.clip((w0[:,1]-bow)/(stern-bow), -0.1, 1.1)
d = np.clip((zw - w0[:,2])/T0, 0, 1)                      # 0 at the waterline and above, 1 at the keel depth
s = np.clip((w0[:,2]-zw)/0.25, 0, 1); above = 1 - s*s*(3-2*s)   # full at the waterline and below, fading to 0 at 25 cm above it
eb = np.clip(1 - t/0.45, 0, 1)**2; es = np.clip((t-0.55)/0.45, 0, 1)**2
mid = np.where((t > 0.2) & (t < 0.85), np.sin(math.pi*(t-0.2)/0.65)**2, 0.0)
aft = np.clip((t-0.4)/0.6, 0, 1)**2
def deform(p):
    a, bb, bs, c, m = p
    f = (1 + a*np.sin(math.pi*d)) * (1 - (bb*eb + bs*es)*above) * (1 + m*mid*above)
    w = w0.copy(); w[:,0] = x0 + (w0[:,0]-x0)*f
    w[:,2] = w0[:,2] + c*aft*d
    return w
def setw(w):
    me.vertices.foreach_set("co", ((w - mw[:3,3]) @ mwi[:3,:3].T).ravel()); me.update()
def evaluate(p, fine=False):
    setw(deform(p))
    g = H.bottoms(o, *( (0.004,0.01) if fine else (0.008,0.02) ))
    z = H.level_at(g[0], g[1], g[2], g[3], g[4], VT)
    return H.coeffs(H.hydro(g[0], g[1], g[2], g[3], g[4], z), True)
def cost(p):
    if abs(p[0])>0.4 or abs(p[1])>0.3 or abs(p[2])>0.3 or abs(p[3])>0.03 or abs(p[4])>0.1: return 1e9
    c = evaluate(p)
    return sum(W[k]*((c[k]-T_REF[k])/T_REF[k])**2 for k in W) + 3e-3*sum(q*q for q in p)
def nm(f, x, step, it=120):
    n = len(x); S = [np.array(x, float)] + [np.array(x, float) + np.eye(n)[i]*step[i] for i in range(n)]
    F = [f(v) for v in S]
    for k in range(it):
        o_ = np.argsort(F); S = [S[i] for i in o_]; F = [F[i] for i in o_]
        c = np.mean(S[:-1], axis=0); xr = c + (c - S[-1]); fr = f(xr)
        if fr < F[0]:
            xe = c + 2*(c - S[-1]); fe = f(xe)
            S[-1], F[-1] = (xe, fe) if fe < fr else (xr, fr)
        elif fr < F[-2]: S[-1], F[-1] = xr, fr
        else:
            xc = c + 0.5*(S[-1]-c); fc = f(xc)
            if fc < F[-1]: S[-1], F[-1] = xc, fc
            else:
                S = [S[0]] + [S[0] + 0.5*(v-S[0]) for v in S[1:]]; F = [F[0]] + [f(v) for v in S[1:]]
    i = int(np.argmin(F)); return S[i], F[i]
print("TARGET", {k: round(v,4) for k,v in T_REF.items()})
print("START", {k: round(float(v),4) for k,v in evaluate([0,0,0,0,0]).items()}, "cost", cost([0,0,0,0,0]))
best, fb = nm(cost, [0.05,0.05,0.05,0.0,0.01], [0.05,0.05,0.05,0.01,0.01])
fin = evaluate(best, True)
print("BEST", [round(float(v),4) for v in best], "cost", fb)
print("RESULT", {k: round(float(v),4) for k,v in fin.items()})
json.dump({"params": [float(v) for v in best], "zw": float(zw), "bow": float(bow), "stern": float(stern), "T0": float(T0), "x0": float(x0),
           "result": {k: float(v) for k,v in fin.items()}, "target": T_REF}, open(os.path.join(HERE, "fit.json"),"w"), indent=1)
