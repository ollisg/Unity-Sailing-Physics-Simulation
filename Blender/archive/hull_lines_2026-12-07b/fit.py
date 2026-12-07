# Fits the seven reshape strengths to every hull-shape check of the hydrostatics test (grade.py). Writes fit.json, log in fit.log.
import numpy as np, os, sys, json, time
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import hydro as H, grade as G, deform as D
d = np.load(os.path.join(HERE, "hull.npz")); W0, T = d["w"], d["tri"]
T = T[W0[T].min(axis=1)[:, 2] < 0.35]
sign = 1.0 if H.volume(W0, T, 10.0)[0] > 0 else -1.0
Gh = np.load(os.path.join(HERE, "G_hull.npy"))
r0 = H.measure(W0, T, G.VBOAT, 0.0, sign); zw = r0["h"]
P = r0["P"]; pts = P[np.abs(P[:, 2] - zw) < 0.003]
bow, stern = pts[:, 1].min(), pts[:, 1].max(); T0 = zw - W0[:, 2].min(); x0 = 0.5*(W0[:, 0].min() + W0[:, 0].max())
F = D.fields(W0, zw, bow, stern, T0, x0)
log = open(os.path.join(HERE, "fit.log"), "a")
def cost(p, show=False):
    if any(abs(v) > b for v, b in zip(p, D.BOUND)): return 1e9
    out = G.grade(D.deform(W0, F, p), T, sign, Gh)
    e = np.array([o[3] for o in out])
    c = float((e**2).sum() + 30*(np.clip(e - 0.9, 0, None)**2).sum() + 0.05*sum((v/b)**2 for v, b in zip(p, D.BOUND)))
    print(f"{time.strftime('%H:%M:%S')} cost {c:8.3f}  out {int((e > 1).sum())}  worst {e.max():.2f}  p {np.round(p, 4).tolist()}", file=log, flush=True)
    return c
def nm(f, x, step, it):
    n = len(x); S = [np.array(x, float)] + [np.array(x, float) + np.eye(n)[i]*step[i] for i in range(n)]
    Fv = [f(v) for v in S]
    for k in range(it):
        o_ = np.argsort(Fv); S = [S[i] for i in o_]; Fv = [Fv[i] for i in o_]
        c = np.mean(S[:-1], axis=0); xr = c + (c - S[-1]); fr = f(xr)
        if fr < Fv[0]:
            xe = c + 2*(c - S[-1]); fe = f(xe); S[-1], Fv[-1] = (xe, fe) if fe < fr else (xr, fr)
        elif fr < Fv[-2]: S[-1], Fv[-1] = xr, fr
        else:
            xc = c + 0.5*(S[-1] - c); fc = f(xc)
            if fc < Fv[-1]: S[-1], Fv[-1] = xc, fc
            else: S = [S[0]] + [S[0] + 0.5*(v - S[0]) for v in S[1:]]; Fv = [Fv[0]] + [f(v) for v in S[1:]]
    i = int(np.argmin(Fv)); return S[i], Fv[i]
x = json.load(open(os.path.join(HERE, "fit.json")))["params"] if "--from-fit" in sys.argv else [0.0]*7
steps = [0.02, 0.02, 0.02, 0.004, 0.01, 0.002, 0.004] if "--from-fit" in sys.argv else [0.05, 0.05, 0.05, 0.01, 0.02, 0.005, 0.01]
best, fb = nm(cost, x, steps, 150)
best, fb = nm(cost, best, [0.02, 0.02, 0.02, 0.004, 0.01, 0.002, 0.004], 80)    # restart, smaller steps
out = G.grade(D.deform(W0, F, best), T, sign, Gh)
json.dump({"params": [float(v) for v in best], "names": D.NAMES, "cost": fb, "zw": float(zw), "bow": float(bow), "stern": float(stern), "T0": float(T0), "x0": float(x0),
           "checks": [(n, float(m), float(r), float(e)) for n, m, r, e in out]}, open(os.path.join(HERE, "fit.json"), "w"), indent=1)
print("DONE", file=log, flush=True)
