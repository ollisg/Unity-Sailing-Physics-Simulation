#ifndef GERSTNER_SHALLOW_INCLUDED
#define GERSTNER_SHALLOW_INCLUDED

// Shallow water and refraction for the Gerstner waves, shared by the water shader and the foam map update so that both
// see the same waves (docs/seabed.md). Needs MAX_WAVES defined first and Core.hlsl included.
//
// Globals, set by Seabed and GerstnerWaveController; all zero without a seabed = open sea everywhere:
// _SeabedTex: bottom world Y per terrain sample. _SeabedParams: xy = world XZ of the first sample, zw = 1 / extent.
// _SeabedLook: x = 1 / shallow colour depth, y = surf foam, z = samples per side, w = 1 when on.
// _ShoalTable: x = depth bin (sqrt-spaced up to _ShoalInfo.y), y = wave; r = factor on the height, g = on the horizontal
// motion (both before breaking), b = breakingRatio x depth / significant height of the shoaled sea (breaking cap =
// min(1, b / refraction rms)). _ShoalInfo: x = calm water Y, y = deepest bin (m), z = bins, w = 1 when on.
// Refraction (WaveRefraction): _RefrTex slice i = wave i over the refraction grid: r = phase offset from the open-sea
// plane wave (rad), gb = local wavevector (rad/m), a = refraction height factor Kr. _RefrKr: energy-weighted rms of Kr.
// _RefrParams: xy = world XZ of node (0, 0), zw = 1 / grid extent. _RefrInfo: x = 1 when on, y = nodes per side.
// A wave uses its slice only when _GerstnerWaveB[i].w = 1 (its field is ready).
TEXTURE2D(_SeabedTex);
TEXTURE2D(_ShoalTable);
TEXTURE2D_ARRAY(_RefrTex);
TEXTURE2D(_RefrKr);
SAMPLER(sampler_seabed_linear_clamp);
float4 _SeabedParams;
float4 _SeabedLook;
float4 _SeabedShallowColor;
float4 _ShoalInfo;
float4 _RefrParams;
float4 _RefrInfo;
float4 _ShoreChop;   // x = chop wavelength (m), y = share of their open-sea height the short waves keep (0 = off)

// Least height factor a wave keeps in the shallows: the wind raises chop again within a few metres, so the short waves do
// not break away or stay in an island's shadow (must match ChopFloor in GerstnerWaveController). k = open-sea wavenumber.
float ChopFloor(float k)
{
    float lc = max(_ShoreChop.x, 0.5);
    return _ShoreChop.y * saturate((lc - 6.2831853 / max(k, 1e-6)) / (0.5 * lc));
}

struct ShallowPoint
{
    float  shoalU;    // shallow-water table column, -1 in open water
    float2 refrUV;    // refraction grid coordinate, -1 outside it
    float  cap;       // breaking cap on every wave's height (1 = not breaking)
    float  tint;      // 0..1, how much of the bottom shows through (shallow-water colour)
    float  breaking;  // 1 - cap: share of the sea's height lost to breaking here
};

ShallowPoint ShallowAt(float2 p)
{
    ShallowPoint sp;
    sp.shoalU = -1.0; sp.refrUV = -1.0; sp.cap = 1.0; sp.tint = 0.0; sp.breaking = 0.0;
    if (_ShoalInfo.w < 0.5 || _SeabedLook.w < 0.5) return sp;

    float2 rel = (p - _SeabedParams.xy) * _SeabedParams.zw;
    if (any(rel < 0.0) || any(rel > 1.0)) return sp;
    float n = _SeabedLook.z;
    float bottom = SAMPLE_TEXTURE2D_LOD(_SeabedTex, sampler_seabed_linear_clamp, (rel * (n - 1.0) + 0.5) / n, 0).r;
    float depth = _ShoalInfo.x - bottom;
    sp.tint = exp(-max(depth, 0.0) * _SeabedLook.x);

    if (_RefrInfo.x > 0.5)
    {
        float2 rr = (p - _RefrParams.xy) * _RefrParams.zw;
        if (all(rr >= 0.0) && all(rr <= 1.0))
            sp.refrUV = (rr * (_RefrInfo.y - 1.0) + 0.5) / _RefrInfo.y;
    }

    if (depth >= _ShoalInfo.y) return sp;
    float bins = _ShoalInfo.z;
    sp.shoalU = (sqrt(max(depth, 0.0) / _ShoalInfo.y) * (bins - 1.0) + 0.5) / bins;
    float r = SAMPLE_TEXTURE2D_LOD(_ShoalTable, sampler_seabed_linear_clamp, float2(sp.shoalU, 0.5 / MAX_WAVES), 0).b;
    float krRms = sp.refrUV.x >= 0.0 ? SAMPLE_TEXTURE2D_LOD(_RefrKr, sampler_seabed_linear_clamp, sp.refrUV, 0).r : 1.0;
    sp.cap = min(1.0, r / max(krRms, 1e-3));
    sp.breaking = 1.0 - sp.cap;
    return sp;
}

// Wave i at this point: shoaling, breaking cap and refraction applied to its phase, direction, wavenumber and height.
// ampH is the amplitude of its horizontal swing (before the steepness Q).
void ShallowWave(ShallowPoint sp, int i, float4 b, inout float phase, inout float2 d, inout float k, inout float amp,
                 out float ampH)
{
    float a0 = amp, k0 = k;
    float ks = 1.0, hv = 1.0;
    ampH = amp;
    if (sp.shoalU >= 0.0)
    {
        float2 f = SAMPLE_TEXTURE2D_LOD(_ShoalTable, sampler_seabed_linear_clamp, float2(sp.shoalU, (i + 0.5) / MAX_WAVES), 0).rg;
        ks = f.x; hv = f.x > 1e-6 ? min(f.y / f.x, 2.0) : 0.0;
        ampH = amp * f.y * sp.cap;
        amp *= f.x * sp.cap;
    }
    if (sp.refrUV.x >= 0.0 && b.w > 0.5)
    {
        float4 r = SAMPLE_TEXTURE2D_ARRAY_LOD(_RefrTex, sampler_seabed_linear_clamp, sp.refrUV, i, 0);
        phase += r.r;
        k = max(length(r.gb), 1e-6);
        d = r.gb / k;
        amp *= r.a; ampH *= r.a;
    }
    if (sp.shoalU >= 0.0 || sp.refrUV.x >= 0.0)
    {
        float fl = ChopFloor(k0) * min(ks, 1.0);
        if (fl * a0 > amp) { amp = fl * a0; ampH = amp * hv; }
    }
}

// Where a breaking wave's crest is: the height of the surface over the local significant amplitude (Hs / 2 =
// sqrt(2 sum a^2)). Above about 0.5 the point is on the top of one of the larger waves, whose crests run along the
// shore after refraction; those are the ones that break as white rollers.
float RollerHeight(float height, float sumA2)
{
    return height / max(sqrt(2.0 * sumA2), 1e-3);
}

// Surf: how strongly the sea is breaking here, 0..1 (scaled by the material's Surf Foam).
float SurfStrength(ShallowPoint sp)
{
    return smoothstep(0.02, 0.3, sp.breaking) * _SeabedLook.y;
}

#endif
