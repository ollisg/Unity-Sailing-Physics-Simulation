# Hull restoring moment at 7.5° heel, as BuoyancyTest computes it: the boat held at its floating pitch, heeled about the
# hull's forward axis, waterline found for the boat's displaced volume, arm = sideways gap between B and G; the test reads
# the arm off a 2° curve by straight-line interpolation (6° and 8°), averaged over both sides.
import numpy as np, hydro as H, grade as G

RHO_G = 1025.0*9.81

def heel_rot(w, deg):
    t = np.radians(deg); c, s = np.cos(t), np.sin(t)
    out = w.copy(); out[:, 0] = w[:, 0]*c + w[:, 2]*s; out[:, 2] = -w[:, 0]*s + w[:, 2]*c
    return out

def arm(W, T, sign, Gh, pitch, heel):
    P = H.rot(heel_rot(W, heel), pitch); h = H.water_for(P, T, G.VBOAT, sign); _, cb = H.volume(P, T, h)
    g = H.rot(heel_rot(Gh[None, :], heel), pitch)[0]
    return cb[0] - g[0]

def rm75(W, T, sign, Gh, pitch):
    a = {d: arm(W, T, sign, Gh, pitch, d) for d in (-8, -6, 6, 8)}
    p, m = a[6] + 0.75*(a[8] - a[6]), a[-6] + 0.75*(a[-8] - a[-6])
    return abs(RHO_G*G.VBOAT*0.5*(p - m))
