"""Fit the hull wave map's multi-scale stencil to the dispersion of water waves (standard library only).

The hull wave map (Assets/Resources/HullWaveUpdate.shader, Linear model) steps

    d2(eta)/dt2 = -(g / dx) * sum_m w_m * D_m * (-Lap_m)(eta + head)

where Lap_m is an isotropic 9-point Laplacian with hop L_m texels (axis and diagonal neighbours at L_m), written in
texel units, and dx is the texel size in metres. The shader alternates the two halves of each stencil between steps
(4/3 of the axis part, then 2/3 of the diagonal part), which averages to this operator at half the texture reads. For a plane wave of wavenumber k (kappa = k dx in texel units) the
deep-water target is omega^2 = g k, so the weights w_m are fitted, without a sign change, to

    sum_m w_m * S_m(kappa, theta) = kappa,        S_m = -Lap_m of exp(i kappa (x cos theta + y sin theta)).

The fit is independent of dx: the same weights serve any map size. Waves longer than the largest hop travel at the
shallow-water speed sqrt(g dx sum w_m), the price of a finite stencil.

Finite depth (omega^2 = g k tanh(k h)): each scale is multiplied by tanh(kappa_m h / dx), with one representative
wavenumber kappa_m per scale, fitted here over depths of 1 to 64 texels.

Run:  python3 -B tools/fit_hull_wave_stencil.py
Prints the weights and kappa_m for the shader, and the phase speed errors.
"""
import math

HOPS = [1, 2, 5, 8, 13, 21, 34]   # chosen: about 1.6 apart; factor 2 left +-10 % ripple, hop 3 fitted to zero
KAPPA_MIN, KAPPA_MAX = 0.05, 2.0      # chosen band: 20 to 0.5 m waves on 0.156 m texels
THETAS = [0.0, math.pi / 8, math.pi / 4]


def lap_symbol(kappa, theta, L):
    """-Lap of the isotropic 9-point stencil with hop L (texel units), for a plane wave."""
    kx, ky = kappa * math.cos(theta) * L, kappa * math.sin(theta) * L
    axis = (4.0 - 2.0 * math.cos(kx) - 2.0 * math.cos(ky)) / (L * L)
    diag = (4.0 - 4.0 * math.cos(kx) * math.cos(ky)) / (2.0 * L * L)
    return (2.0 / 3.0) * axis + (1.0 / 3.0) * diag


def samples():
    n = 120
    out = []
    for i in range(n):
        kappa = KAPPA_MIN * (KAPPA_MAX / KAPPA_MIN) ** (i / (n - 1))
        for th in THETAS:
            out.append((kappa, th))
    return out


def solve(a, b):
    """Gaussian elimination with partial pivoting."""
    n = len(b)
    m = [row[:] + [b[i]] for i, row in enumerate(a)]
    for c in range(n):
        p = max(range(c, n), key=lambda r: abs(m[r][c]))
        m[c], m[p] = m[p], m[c]
        if abs(m[c][c]) < 1e-300:
            raise ValueError("singular")
        for r in range(n):
            if r != c:
                f = m[r][c] / m[c][c]
                for k in range(c, n + 1):
                    m[r][k] -= f * m[c][k]
    return [m[i][n] / m[i][i] for i in range(n)]


def nnls(rows, rhs):
    """Least squares with non-negative weights: drop the most negative weight until none is left."""
    active = list(range(len(rows[0])))
    while True:
        ata = [[sum(r[i] * r[j] for r in rows) for j in active] for i in active]
        atb = [sum(r[i] * y for r, y in zip(rows, rhs)) for i in active]
        x = solve(ata, atb)
        worst = min(range(len(x)), key=lambda i: x[i])
        if x[worst] >= 0.0:
            w = [0.0] * len(rows[0])
            for i, v in zip(active, x):
                w[i] = v
            return w
        del active[worst]


def fit_deep():
    rows, rhs = [], []
    for kappa, th in samples():
        rows.append([lap_symbol(kappa, th, L) / kappa for L in HOPS])   # relative error: divide by the target
        rhs.append(1.0)
    return nnls(rows, rhs)


def omega2(w, kms, kappa, th, h):
    """omega^2 dx / g of the stencil at depth h texels (h = None: deep)."""
    s = 0.0
    for wm, km, L in zip(w, kms, HOPS):
        f = 1.0 if h is None else math.tanh(km * h)
        s += wm * f * lap_symbol(kappa, th, L)
    return s


def depth_error(w, kms):
    err = 0.0
    for h in [1, 2, 4, 8, 16, 32, 64]:
        for kappa, th in samples()[::3]:
            target = kappa * math.tanh(kappa * h)
            err += (omega2(w, kms, kappa, th, h) / target - 1.0) ** 2
    return err


def fit_depth(w):
    kms = [math.pi / (2.0 * L) for L in HOPS]       # start: a quarter of the scale's own Nyquist
    for _ in range(6):                               # coordinate search on a log grid
        for m in range(len(HOPS)):
            best, best_k = None, kms[m]
            for i in range(-30, 31):
                k = kms[m] * 1.06 ** i
                trial = kms[:m] + [k] + kms[m + 1:]
                e = depth_error(w, trial)
                if best is None or e < best:
                    best, best_k = e, k
            kms[m] = best_k
    return kms


def main():
    w = fit_deep()
    print("hops (texels):     ", HOPS)
    print("weights w_m:       ", ", ".join(f"{v:.6f}" for v in w))
    print(f"long-wave limit:    c^2 = g dx * {sum(w):.4f}  (on 0.156 m texels: c = {math.sqrt(9.81 * 0.15625 * sum(w)):.2f} m/s,"
          f" a deep-water wave of {2 * math.pi * 9.81 * 0.15625 * sum(w) / 9.81:.1f} m)")
    print("\nphase speed error, deep water (stencil / theory - 1), by wave direction 0, 22.5, 45 deg:")
    for kappa in [0.05, 0.08, 0.12, 0.2, 0.3, 0.5, 0.8, 1.2, 1.6, 2.0]:
        errs = [math.sqrt(omega2(w, [0] * len(HOPS), kappa, th, None) / kappa) - 1.0 for th in THETAS]
        print(f"   kappa {kappa:4.2f} (wavelength {2 * math.pi / kappa:6.1f} texels): " +
              "  ".join(f"{e * 100:+6.1f} %" for e in errs))
    kms = fit_depth(w)
    print("\nkappa_m (texel units):", ", ".join(f"{v:.5f}" for v in kms))
    print("phase speed error at depth h (texels), wave along an axis:")
    for h in [1, 4, 16, 64]:
        line = []
        for kappa in [0.05, 0.2, 0.8, 2.0]:
            target = kappa * math.tanh(kappa * h)
            line.append(f"{(math.sqrt(omega2(w, kms, kappa, 0.0, h) / target) - 1.0) * 100:+6.1f} %")
        print(f"   h {h:3d}: kappa 0.05 / 0.2 / 0.8 / 2.0:  " + "  ".join(line))


if __name__ == "__main__":
    main()
