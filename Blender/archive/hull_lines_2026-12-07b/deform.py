# The hull reshape: seven smooth fields on the hull below the level waterline, fading out over 25 cm of topside.
# Shared by fit.py (offline) and apply_export.py (Blender). Blender axes: x across, y aft (bow at low y), z up.
import numpy as np, math
NAMES = ["bilge", "bow_end", "stern_end", "aft_bottom_m", "mid_width", "mid_depth_m", "fore_bottom_m"]
BOUND = [0.3, 0.3, 0.3, 0.04, 0.08, 0.02, 0.03]

def fields(w0, zw, bow, stern, T0, x0):
    t = np.clip((w0[:, 1] - bow)/(stern - bow), -0.1, 1.1)          # 0 at the bow's waterline end, 1 at the stern's
    d = np.clip((zw - w0[:, 2])/T0, 0, 1)                            # 0 at the waterline and above, 1 at keel depth
    s = np.clip((w0[:, 2] - zw)/0.25, 0, 1); above = 1 - s*s*(3 - 2*s)
    eb = np.clip(1 - t/0.45, 0, 1)**2; es = np.clip((t - 0.55)/0.45, 0, 1)**2
    mid = np.where((t > 0.2) & (t < 0.85), np.sin(math.pi*(t - 0.2)/0.65)**2, 0.0)
    aft = np.clip((t - 0.4)/0.6, 0, 1)**2; fore = np.clip(1 - t/0.4, 0, 1)**2
    midz = np.where((t > 0) & (t < 1), np.sin(math.pi*np.clip(t, 0, 1))**2, 0.0)
    return dict(t=t, d=d, above=above, eb=eb, es=es, mid=mid, aft=aft, fore=fore, midz=midz, x0=x0)

def deform(w0, F, p):
    a, bb, bs, c, m, k, cf = p
    f = (1 + a*np.sin(math.pi*F["d"]))*(1 - (bb*F["eb"] + bs*F["es"])*F["above"])*(1 + m*F["mid"]*F["above"])
    w = w0.copy(); w[:, 0] = F["x0"] + (w0[:, 0] - F["x0"])*f
    w[:, 2] = w0[:, 2] + (c*F["aft"] + cf*F["fore"] - k*F["midz"])*F["d"]
    return w
