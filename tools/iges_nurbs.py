"""Read rational B-spline surfaces (IGES entity 128) from an IGES file and evaluate them. Pure Python.

Used to turn the Delft Systematic Yacht Hull Series geometry (tools/dsyhs_hull.py) into a physics mesh. Only what
those files need: fixed-format IGES, entity 128 (with its weights), and the global unit scale.
"""


def _sections(path):
    d_lines, p_lines, g = [], [], []
    with open(path, 'r', errors='replace') as f:
        for line in f:
            line = line.rstrip('\r\n').ljust(80)
            s = line[72]
            if s == 'D': d_lines.append(line)
            elif s == 'P': p_lines.append(line)
            elif s == 'G': g.append(line[:72])
    return d_lines, p_lines, ''.join(g)


def _parse_params(text, pdelim=',', rdelim=';'):
    """Split IGES parameter text into tokens, honouring Hollerith strings (nH...)."""
    out, i, n, tok = [], 0, len(text), ''
    while i < n:
        c = text[i]
        if c == pdelim or c == rdelim:
            out.append(tok.strip()); tok = ''
            if c == rdelim: break
            i += 1; continue
        if c == 'H' and tok.strip().isdigit():
            k = int(tok.strip())
            out.append(text[i + 1:i + 1 + k]); tok = ''
            i += 1 + k
            # skip to the next delimiter
            while i < n and text[i] not in (pdelim, rdelim): i += 1
            if i < n and text[i] == rdelim: break
            i += 1; continue
        tok += c; i += 1
    return out


def _num(s):
    return float(s.replace('D', 'E').replace('d', 'e')) if s else 0.0


def unit_to_m(global_text):
    g = _parse_params(global_text)
    # field 14: unit flag, 15: unit name (IGES 5.3); 1 inch, 2 mm, 4 ft, 6 m, 10 cm
    try:
        flag = int(float(g[13]))
    except (IndexError, ValueError):
        flag = 2
    return {1: 0.0254, 2: 0.001, 3: 1.0, 4: 0.3048, 5: 1609.344, 6: 1.0, 7: 1000.0, 8: 25.4e-9, 9: 1e-6, 10: 0.01, 11: 1e-10}.get(flag, 0.001)


class Surface:
    def __init__(self, k1, k2, m1, m2, u, v, w, p, u0, u1, v0, v1):
        self.k1, self.k2, self.m1, self.m2 = k1, k2, m1, m2   # last control index in u and v; degrees
        self.u, self.v, self.w, self.p = u, v, w, p            # knots, weights (v-major rows of u), points
        self.u0, self.u1, self.v0, self.v1 = u0, u1, v0, v1

    def _basis(self, knots, deg, n_last, t):
        # Cox-de Boor, returns (span, values for span-deg..span)
        if t >= knots[n_last + 1]: span = n_last
        else:
            span = deg
            while span < n_last and knots[span + 1] <= t: span += 1
        N = [1.0] + [0.0] * deg
        left, right = [0.0] * (deg + 1), [0.0] * (deg + 1)
        for j in range(1, deg + 1):
            left[j] = t - knots[span + 1 - j]
            right[j] = knots[span + j] - t
            saved = 0.0
            for r in range(j):
                den = right[r + 1] + left[j - r]
                tmp = N[r] / den if den != 0 else 0.0
                N[r] = saved + right[r + 1] * tmp
                saved = left[j - r] * tmp
            N[j] = saved
        return span, N

    def at(self, s, t):
        """Point at parameters s in [u0, u1], t in [v0, v1]."""
        su, Nu = self._basis(self.u, self.m1, self.k1, s)
        sv, Nv = self._basis(self.v, self.m2, self.k2, t)
        x = y = z = wsum = 0.0
        for b in range(self.m2 + 1):
            j = sv - self.m2 + b
            for a in range(self.m1 + 1):
                i = su - self.m1 + a
                idx = j * (self.k1 + 1) + i
                c = Nu[a] * Nv[b] * self.w[idx]
                px, py, pz = self.p[idx]
                x += c * px; y += c * py; z += c * pz; wsum += c
        return (x / wsum, y / wsum, z / wsum)


def read_surfaces(path):
    d_lines, p_lines, g = _sections(path)
    scale = unit_to_m(g)
    surfaces = []
    for i in range(0, len(d_lines), 2):
        etype = int(d_lines[i][0:8])
        if etype != 128: continue
        pstart = int(d_lines[i][8:16])
        pcount = int(d_lines[i + 1][24:32])
        text = ''.join(l[:64] for l in p_lines[pstart - 1:pstart - 1 + pcount])
        q = [_num(x) for x in _parse_params(text)[1:]]
        k1, k2, m1, m2 = int(q[0]), int(q[1]), int(q[2]), int(q[3])
        pos = 9
        a, b = k1 + m1 + 2, k2 + m2 + 2
        n = (k1 + 1) * (k2 + 1)
        u = q[pos:pos + a]; pos += a
        v = q[pos:pos + b]; pos += b
        w = q[pos:pos + n]; pos += n
        pts = [(q[pos + 3 * k] * scale, q[pos + 3 * k + 1] * scale, q[pos + 3 * k + 2] * scale) for k in range(n)]
        pos += 3 * n
        u0, u1, v0, v1 = q[pos:pos + 4]
        surfaces.append(Surface(k1, k2, m1, m2, u, v, w, pts, u0, u1, v0, v1))
    return surfaces
