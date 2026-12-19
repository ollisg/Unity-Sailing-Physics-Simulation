using UnityEngine;

/// <summary>
/// A tiny CPU rasteriser into one Texture2D, used by the minimap and the polar diagram so that each is shown with a
/// single GUI texture call instead of one call per ring, spoke or dot. Pixel (0, 0) is the bottom-left corner, y runs up.
/// Shapes are alpha blended over what is already there; discs, rings, rounded rectangles and short lines are smoothed
/// with a one pixel edge. Draws only, changes nothing in the simulation. Apply converts the pixels once for the GUI
/// (see there), so each frame must be drawn again from scratch (Clear or CopyFrom) before the next Apply.
/// </summary>
public sealed class HudRaster
{
    public int W { get; private set; }
    public int H { get; private set; }
    public Color32[] Px { get; private set; }
    public Texture2D Texture { get; private set; }

    /// <summary>Makes (or remakes) the texture at this size. Returns true if the size changed.</summary>
    public bool Resize(int w, int h)
    {
        if (Texture != null && W == w && H == h) return false;
        if (Texture != null) Object.Destroy(Texture);
        W = w; H = h;
        Texture = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        Px = new Color32[w * h];
        return true;
    }

    public void Clear() { System.Array.Clear(Px, 0, Px.Length); }
    public void CopyFrom(Color32[] src) { System.Array.Copy(src, Px, Px.Length); }
    // GUI textures come out too bright in a linear colour space project (the colours are encoded to sRGB once more), so
    // the colours are written as they should look and converted once here, with a table, to what the GUI needs.
    static byte[] _toLinear;
    static byte[] ToLinear()
    {
        if (_toLinear != null) return _toLinear;
        _toLinear = new byte[256];
        for (int i = 0; i < 256; i++)
            _toLinear[i] = (byte)Mathf.RoundToInt(255f * (QualitySettings.activeColorSpace == ColorSpace.Linear ? Mathf.GammaToLinearSpace(i / 255f) : i / 255f));
        return _toLinear;
    }

    public void Apply()
    {
        var lut = ToLinear();
        for (int i = 0; i < Px.Length; i++)
        {
            Color32 c = Px[i];
            if (c.a == 0) continue;
            Px[i] = new Color32(lut[c.r], lut[c.g], lut[c.b], c.a);
        }
        Texture.SetPixels32(Px); Texture.Apply(false);
    }
    public void Release() { if (Texture != null) Object.Destroy(Texture); Texture = null; Px = null; W = H = 0; }

    public void Put(int x, int y, Color col, float coverage = 1f)
    {
        if (x < 0 || y < 0 || x >= W || y >= H) return;
        float a = col.a * coverage;
        if (a <= 0f) return;
        Blend(y * W + x, (Color32)col, (int)(a * 255f + 0.5f));
    }

    // Source-over blend of colour c with alpha a8 (0 to 255) onto pixel k; whole numbers in the common cases (an opaque
    // source, an empty or an opaque destination), the general formula otherwise.
    void Blend(int k, Color32 c, int a8)
    {
        if (a8 <= 0) return;
        if (a8 >= 255) { Px[k] = c; return; }
        Color32 d = Px[k];
        if (d.a == 0) { Px[k] = new Color32(c.r, c.g, c.b, (byte)a8); return; }
        if (d.a == 255)
        {
            int inv = 255 - a8;
            Px[k] = new Color32((byte)((c.r * a8 + d.r * inv + 127) / 255), (byte)((c.g * a8 + d.g * inv + 127) / 255),
                                (byte)((c.b * a8 + d.b * inv + 127) / 255), 255);
            return;
        }
        float a = a8 / 255f, da = d.a / 255f, oa = a + da * (1f - a), invf = 1f - a;
        Px[k] = new Color32(
            (byte)(255f * (c.r / 255f * a + d.r / 255f * da * invf) / oa),
            (byte)(255f * (c.g / 255f * a + d.g / 255f * da * invf) / oa),
            (byte)(255f * (c.b / 255f * a + d.b / 255f * da * invf) / oa),
            (byte)(255f * oa));
    }

    // A run of pixels (row y, columns x0 to x1) of one colour and one alpha.
    void Run(int y, int x0, int x1, Color32 c, int a8)
    {
        x0 = Mathf.Max(x0, 0); x1 = Mathf.Min(x1, W - 1);
        if (x1 < x0) return;
        int k = y * W + x0, end = y * W + x1;
        if (a8 >= 255) { for (; k <= end; k++) Px[k] = c; return; }
        for (; k <= end; k++) Blend(k, c, a8);
    }

    public void Tri(Vector2 a, Vector2 b, Vector2 c, Color col)
    {
        int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))));
        int x1 = Mathf.Min(W - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
        int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))));
        int y1 = Mathf.Min(H - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));
        float area = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
        if (Mathf.Abs(area) < 1e-6f) return;
        for (int y = y0; y <= y1; y++)
        for (int x = x0; x <= x1; x++)
        {
            float px = x + 0.5f, py = y + 0.5f;
            float w0 = (b.x - a.x) * (py - a.y) - (b.y - a.y) * (px - a.x);
            float w1 = (c.x - b.x) * (py - b.y) - (c.y - b.y) * (px - b.x);
            float w2 = (a.x - c.x) * (py - c.y) - (a.y - c.y) * (px - c.x);
            if (area > 0f ? (w0 >= 0f && w1 >= 0f && w2 >= 0f) : (w0 <= 0f && w1 <= 0f && w2 <= 0f)) Put(x, y, col);
        }
    }

    public void Quad(Vector2 p, float h, Color col)
    {
        int x0 = Mathf.FloorToInt(p.x - h), x1 = Mathf.CeilToInt(p.x + h) - 1;
        int y0 = Mathf.FloorToInt(p.y - h), y1 = Mathf.CeilToInt(p.y + h) - 1;
        for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) Put(x, y, col);
    }

    /// <summary>Filled circle, smoothed at the edge; with an inner radius, a ring. The solid middle of each row is filled
    /// as a run and only the one pixel edges are worked out one by one.</summary>
    public void Disk(Vector2 c, float r, Color col, float inner = -1f)
    {
        int y0 = Mathf.Max(0, Mathf.FloorToInt(c.y - r - 1f)), y1 = Mathf.Min(H - 1, Mathf.CeilToInt(c.y + r + 1f));
        Color32 c32 = col;
        int a8 = (int)(col.a * 255f + 0.5f);
        if (a8 <= 0) return;
        bool ring = inner > 0f;
        float rs = r - 0.5f, hs = inner - 0.5f, hf = inner + 0.5f;   // solid out to rs; hole in to hs; solid again from hf
        for (int y = y0; y <= y1; y++)
        {
            float dy = y + 0.5f - c.y, dy2 = dy * dy;
            float outer = (r + 0.5f) * (r + 0.5f) - dy2;
            if (outer <= 0f) continue;
            int xa = Mathf.Max(0, Mathf.FloorToInt(c.x - Mathf.Sqrt(outer) - 1f)), xb = Mathf.Min(W - 1, Mathf.CeilToInt(c.x + Mathf.Sqrt(outer) + 1f));
            // solid zones as pixel ranges [l0, l1] (left of the centre) and [r0, r1] (right)
            int sl0 = 1, sl1 = 0, sr0 = 1, sr1 = 0, hl = 1, hr = 0;   // empty ranges
            float solid = rs > 0f ? rs * rs - dy2 : -1f;
            if (solid > 0f)
            {
                float sw = Mathf.Sqrt(solid);
                if (!ring)
                {
                    sl0 = Mathf.CeilToInt(c.x - sw - 0.5f); sr1 = Mathf.FloorToInt(c.x + sw - 0.5f);
                    sl1 = sr1; sr0 = sr1 + 1;   // one run
                }
                else
                {
                    float inside = hf * hf - dy2;            // inside this the ring is not yet solid
                    float iw = inside > 0f ? Mathf.Sqrt(inside) : 0f;
                    if (iw < sw)
                    {
                        sl0 = Mathf.CeilToInt(c.x - sw - 0.5f); sl1 = Mathf.FloorToInt(c.x - iw - 0.5f);
                        sr0 = Mathf.CeilToInt(c.x + iw - 0.5f); sr1 = Mathf.FloorToInt(c.x + sw - 0.5f);
                        if (sr0 <= sl1) sr0 = sl1 + 1;   // the two runs share no pixel
                    }
                    float hole = hs > 0f ? hs * hs - dy2 : -1f;   // nothing at all inside this
                    if (hole > 0f) { float hw = Mathf.Sqrt(hole); hl = Mathf.CeilToInt(c.x - hw - 0.5f); hr = Mathf.FloorToInt(c.x + hw - 0.5f); }
                }
            }
            int x = xa;
            while (x <= xb)
            {
                if (x >= sl0 && x <= sl1) { Run(y, x, sl1, c32, a8); x = sl1 + 1; continue; }
                if (x >= sr0 && x <= sr1) { Run(y, x, sr1, c32, a8); x = sr1 + 1; continue; }
                if (ring && x >= hl && x <= hr) { x = hr + 1; continue; }
                float dx = x + 0.5f - c.x;
                float d = Mathf.Sqrt(dx * dx + dy2);
                float cov = Mathf.Clamp01(r - d + 0.5f);
                if (ring) cov = Mathf.Min(cov, Mathf.Clamp01(d - inner + 0.5f));
                if (cov > 0f) Blend(y * W + x, c32, (int)(a8 * cov + 0.5f));
                x++;
            }
        }
    }

    public void Ring(Vector2 c, float r, float w, Color col) { Disk(c, r + w, col, r); }

    /// <summary>A line of width w. Smooth: round ends and a smoothed edge, by distance to the segment (use it for
    /// short lines, it visits the whole bounding box); otherwise two triangles with hard edges.</summary>
    public void Line(Vector2 a, Vector2 b, float w, Color col, bool smooth = false)
    {
        if (smooth)
        {
            float hw = 0.5f * w;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - hw - 1f)), x1 = Mathf.Min(W - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + hw + 1f));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - hw - 1f)), y1 = Mathf.Min(H - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + hw + 1f));
            float abx = b.x - a.x, aby = b.y - a.y, len2 = Mathf.Max(abx * abx + aby * aby, 1e-6f);
            float reach = hw + 0.5f, reach2 = reach * reach;
            Color32 c32 = col;
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float px = x + 0.5f - a.x, py = y + 0.5f - a.y;
                float t = (px * abx + py * aby) / len2;
                t = t < 0f ? 0f : t > 1f ? 1f : t;
                float ex = px - abx * t, ey = py - aby * t;
                float d2 = ex * ex + ey * ey;
                if (d2 >= reach2) continue;
                float cov = Mathf.Clamp01(hw - Mathf.Sqrt(d2) + 0.5f);
                if (cov > 0f) Blend(y * W + x, c32, (int)(col.a * cov * 255f + 0.5f));
            }
            return;
        }
        Vector2 n = (b - a).normalized; n = new Vector2(-n.y, n.x) * (0.5f * w);
        Tri(a - n, b - n, b + n, col); Tri(a - n, b + n, a + n, col);
    }

    /// <summary>A boat-like arrowhead at p pointing along dir, length 2 size.</summary>
    public void Arrow(Vector2 p, Vector2 dir, float size, Color col)
    {
        Vector2 side = new Vector2(-dir.y, dir.x);
        Vector2 tip = p + dir * size, back = p - dir * size;
        Tri(tip, back + side * size * 0.55f, back - side * size * 0.55f, col);
    }

    /// <summary>A rounded rectangle, smoothed at the edge. With border above 0 only a band of that width inside the edge.</summary>
    public void RoundRect(Rect r, float radius, Color col, float border = 0f)
    {
        Vector2 half = r.size * 0.5f, mid = r.center;
        int x0 = Mathf.Max(0, Mathf.FloorToInt(r.xMin - 1f)), x1 = Mathf.Min(W - 1, Mathf.CeilToInt(r.xMax + 1f));
        int y0 = Mathf.Max(0, Mathf.FloorToInt(r.yMin - 1f)), y1 = Mathf.Min(H - 1, Mathf.CeilToInt(r.yMax + 1f));
        for (int y = y0; y <= y1; y++)
        for (int x = x0; x <= x1; x++)
        {
            float qx = Mathf.Abs(x + 0.5f - mid.x) - (half.x - radius), qy = Mathf.Abs(y + 0.5f - mid.y) - (half.y - radius);
            float d = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
            float cov = Mathf.Clamp01(0.5f - d);
            if (border > 0f) cov = Mathf.Min(cov, Mathf.Clamp01(d + border + 0.5f));
            if (cov > 0f) Put(x, y, col, cov);
        }
    }
}
