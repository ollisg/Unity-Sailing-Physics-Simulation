#ifndef GERSTNER_WATER_COMMON_INCLUDED
#define GERSTNER_WATER_COMMON_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Assets/Graphics/Sky/SailingClouds.hlsl"

#define MAX_WAVES 128

CBUFFER_START(UnityPerMaterial)
    float4 _DeepColor;
    float4 _ShallowColor;
    float4 _FoamColor;
    float  _FoamThreshold;
    float  _FoamSoftness;
    float  _FoamNoiseScale;
    float  _FoamNoiseStrength;
    float  _FoamTexScale;
    float  _FoamTexMix;
    float4 _FoamMapParams; // xy = map origin (world XZ), z = 1 / map size, w = 1 when the map is valid
    float  _FoamTrailAmount;
    float4 _WakeMapParams; // xy = map origin (world XZ), z = 1 / map size, w = 1 when the map is valid
    float4 _HullWaveParams; // xy = map origin (world XZ), z = 1 / map size, w = 1 when the map is valid
    float4 _HullWaveInfo;   // x = texel size (m), y = height scale
    float  _Smoothness;
    float  _SpecularPower;
    float  _FresnelPower;
    float  _ReflectionStrength;
    float  _ReflectionAmount;
    float  _MaxReflection;
    float  _CloudReflection;
    float  _CloudShadowDarkening;
    float  _Roughness;
    float  _SunGlitter;
    float  _CrestGlow;
    float  _HazeDistance;
    float  _NormalStrength;
    float  _NormalTiling;
    float  _NormalSpeed;
    float4 _SkyTex_TexelSize;
    float4 _SkyCube_TexelSize;
    float4 _SkyTint;
    float  _SkyExposure;
    float  _SkyRotation;
    float  _UseSkyTex;
    float  _EnvReflectionResolution;
    float  _TessPixels;
    float  _TessMax;
    float  _WaveCount;
    float  _TotalAmplitude;
    float  _WaveTime;
    float  _CullMargin;
CBUFFER_END

// Skybox texture, synced from the skybox material by GerstnerWaveController.
// _UseSkyTex: 0 = none (reflection probe only), 1 = equirect 2D (Skybox/Panoramic), 2 = cubemap (Skybox/Cubemap)
// Inline sampler for the 2D one: repeat wrap, so there is no seam at the 0/360 deg line.
TEXTURE2D(_SkyTex);
SAMPLER(sampler_linear_repeat);
TEXTURE2D(_NormalMap);
SAMPLER(sampler_NormalMap);
TEXTURE2D(_FoamTex);
SAMPLER(sampler_FoamTex);
TEXTURE2D(_FoamMap);
SAMPLER(sampler_FoamMap);
TEXTURE2D(_WakeMap);   // R = fresh foam, G = old foam, B = smooth wake water, A = small waves (WakeFoamMap)
SAMPLER(sampler_WakeMap);
TEXTURE2D(_WakeFlow);  // water speed of the wake's whirls, X and Z (m/s)
TEXTURE2D(_FoamLace);  // the web old foam breaks into
SAMPLER(sampler_FoamLace);
TEXTURE2D(_HullWaveMap);
SAMPLER(sampler_HullWaveMap);
TEXTURECUBE(_SkyCube);
SAMPLER(sampler_SkyCube);
float4 _SkyCube_HDR;

// Per wave data, filled by GerstnerWaveController (Material.SetVectorArray)
// _GerstnerWaveA = (dir.x, dir.z, amplitude, k)       k = 2*PI / wavelength
// _GerstnerWaveB = (steepness Q, omega, phase, unused)
// Arrays live outside the cbuffer, so this shader isn't SRP Batcher compatible.
// That's fine for a single water surface.
float4 _GerstnerWaveA[MAX_WAVES];
float4 _GerstnerWaveB[MAX_WAVES];

// The hulls' own shape in the water (GerstnerWaveController.HullShape; picture only), up to MAX_HULLS:
// _HullDispA = (centre X, centre Z, forward X, forward Z)    _HullDispB = (half length, half beam, plane Y, speed)
// _HullDispC = (plane slope along X, along Z, strength, unused)
#define MAX_HULLS 4
float4 _HullDispA[MAX_HULLS];
float4 _HullDispB[MAX_HULLS];
float4 _HullDispC[MAX_HULLS];
float  _HullDispCount;

// Seabed (globals set by Seabed; all zero without one): tints shallow water and lowers the waves there.
// _SeabedTex: bottom world Y per terrain sample. _SeabedParams: xy = world XZ of the first sample, zw = 1 / extent.
// _SeabedLook: x = 1 / shallow colour depth, y = calm water Y, z = samples per side, w = 1 when on.
TEXTURE2D(_SeabedTex);
SAMPLER(sampler_seabed_linear_clamp);
float4 _SeabedParams;
float4 _SeabedLook;
float4 _SeabedShallowColor;

// 0..1: how much of the bottom shows through the water at world XZ p (0 in deep water and off the terrain).
float SeabedTint(float2 p)
{
    if (_SeabedLook.w < 0.5) return 0.0;
    float2 rel = (p - _SeabedParams.xy) * _SeabedParams.zw;
    if (any(rel < 0.0) || any(rel > 1.0)) return 0.0;
    float n = _SeabedLook.z;
    float bottom = SAMPLE_TEXTURE2D_LOD(_SeabedTex, sampler_seabed_linear_clamp, (rel * (n - 1.0) + 0.5) / n, 0).r;
    return exp(-max(_SeabedLook.y - bottom, 0.0) * _SeabedLook.x);
}

// Share of their open-sea height the waves keep at world XZ p (1 in deep water): the significant height stays under
// _WaveDepthCap's share of the depth. Same formula as GerstnerWaveController.DepthFactor, which the boat feels.
float  _WaveDepthCap;     // global, GerstnerWaveController: breaking ratio / significant height (1/m), 0 = off
float GerstnerDepthFactor(float2 p)
{
    if (_SeabedLook.w < 0.5 || _WaveDepthCap <= 0.0) return 1.0;
    float2 rel = (p - _SeabedParams.xy) * _SeabedParams.zw;
    if (any(rel < 0.0) || any(rel > 1.0)) return 1.0;
    float n = _SeabedLook.z;
    float bottom = SAMPLE_TEXTURE2D_LOD(_SeabedTex, sampler_seabed_linear_clamp, (rel * (n - 1.0) + 0.5) / n, 0).r;
    float r = max(_SeabedLook.y - bottom, 0.0) * _WaveDepthCap;
    float over = max(r - 0.5, 0.0);
    return r >= 1.5 ? 1.0 : r - 0.5 * over * over;
}

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS   : TEXCOORD1;
    float  height     : TEXCOORD2; // -1..1, relative to total amplitude
    float  crest      : TEXCOORD3; // local surface compression (0 = flat, ~1 = sharpest possible crest)
    float2 flatXZ     : TEXCOORD4; // undisplaced position, the foam map is keyed to it
};

// Sums all Gerstner waves at world XZ position p.
// Returns displacement (xyz), outputs the analytic normal and the local crest factor.
//
// Crest factor: Gerstner waves push surface points horizontally towards each crest.
// The Jacobian J of the horizontal displacement tells how much the surface is squeezed
// at a point (J = 1 flat, J -> 0 at a perfectly sharp crest). 1 - J is high on every
// crest regardless of its absolute height, so foam follows each individual wave top
// instead of a global height level.
float3 GerstnerWaves(float2 p, float t, out float3 normal, out float crest)
{
    float3 offset = 0;
    float2 nxz = 0;
    float  ny  = 0;

    float jxx = 0, jzz = 0, jxz = 0; // derivatives of the horizontal displacement
    float maxCompression = 0;        // sum(Q*k*A) = compression if all crests line up

    int count = (int)_WaveCount;
    [loop]
    for (int i = 0; i < count; i++)
    {
        float4 a = _GerstnerWaveA[i];
        float4 b = _GerstnerWaveB[i];

        float2 d   = a.xy;
        float  amp = a.z;
        float  k   = a.w;
        float  Q   = b.x;
        float  w   = b.y;

        // Waves that are completely faded out, or so small their slope is invisible, are skipped.
        // The data is the same for every vertex, so this branch costs nothing.
        if (amp * k < 5e-4) continue;

        float phase = k * dot(d, p) - w * t + b.z;
        float s, c;
        sincos(phase, s, c);

        offset.xz += Q * amp * d * c;
        offset.y  += amp * s;

        nxz += d * (k * amp * c);
        ny  += Q * k * amp * s;

        float qka = Q * k * amp;
        float qks = qka * s;
        jxx += qks * d.x * d.x;
        jzz += qks * d.y * d.y;
        jxz += qks * d.x * d.y;
        maxCompression += qka;
    }

    float f = GerstnerDepthFactor(p);
    offset *= f; nxz *= f; ny *= f;
    jxx *= f; jzz *= f; jxz *= f;

    normal = normalize(float3(-nxz.x, 1.0 - ny, -nxz.y));

    float jacobian = (1.0 - jxx) * (1.0 - jzz) - jxz * jxz;
    // Normalize so the foam threshold behaves the same whatever the choppiness / wave count.
    crest = (1.0 - jacobian) / max(maxCompression, 1e-4);
    return offset;
}

// ------------------------------------------------------------------
// The water pushed aside by a hull (chosen by eye, not a flow solution; the hull wave map is the real wake):
//  - a heap along the bow's outline, the water piling up against the stem and climbing its sides, about the stagnation
//    head u²/2g scaled down and capped;
//  - a shallow trough along the sides amidships, where the water runs fast past the hull;
//  - the sea's waves calmed to the hull's own water plane around the hull and in its lee, since the hull breaks them up:
//    the crests that reach it do not pass through it.
// e = 1 on an ellipse through the waterline's ends and widest point.
// ------------------------------------------------------------------
void HullCoords(float2 p, float4 A, float4 B, out float a, out float b)
{
    float2 f = A.zw, s = float2(-f.y, f.x), d = p - A.xy;
    a = dot(d, f) / max(B.x, 0.1);    // in half lengths, + towards the bow
    b = dot(d, s) / max(B.y, 0.05);   // in half beams
}

float HullHeap(float2 p, float4 A, float4 B, float4 C)
{
    float a, b;
    HullCoords(p, A, B, a, b);
    float r = sqrt(a * a + b * b) - 1.0;                                  // metres-ish outside the outline, in outline units
    float heap = min(0.03 * B.w * B.w * (B.x / 2.15), 0.24) * C.z;        // m
    float bow = smoothstep(-0.2, 0.9, a);                                  // 1 at the stem, 0 amidships and aft
    float ridge = exp(-pow((r - 0.12) / 0.36, 2.0)) * smoothstep(-0.35, 0.0, r);
    float side = smoothstep(-0.9, -0.2, a) * (1.0 - smoothstep(0.1, 0.6, a));
    float trough = exp(-pow((r - 0.9) / 0.5, 2.0));
    return heap * (bow * ridge - 0.15 * side * trough);
}

// 0 = the sea as it is, 1 = flattened to the hull's plane
float HullCalm(float2 p, float4 A, float4 B, float4 C)
{
    float a, b;
    HullCoords(p, A, B, a, b);
    float around = 1.0 - smoothstep(0.55, 1.0, length(float2(a / 1.35, b / 2.4)));
    float lee = 1.0 - smoothstep(0.2, 1.0, length(float2((a + 2.0) / 2.0, b / 2.4)));
    return max(0.7 * around, 0.6 * lee) * saturate(C.z);
}

// Takes the flat (undisplaced) world position of a surface point and returns
// the displaced, ready-to-rasterize vertex.
Varyings BuildWaterVertex(float3 flatPosWS)
{
    float3 normal;
    float  crest;
    // Time is 0: the controller bakes the motion into each wave's phase (b.z), so waves can change
    // wavelength and direction over time without jumping. _WaveTime only drives the foam/detail scrolling.
    float3 offset = GerstnerWaves(flatPosWS.xz, 0.0, normal, crest);
    // The hulls' shape in the water: calm the sea to each hull's plane, then add the heap and troughs
    int hulls = (int)_HullDispCount;
    [loop]
    for (int hi = 0; hi < hulls; hi++)
    {
        float4 hA = _HullDispA[hi], hB = _HullDispB[hi], hC = _HullDispC[hi];
        float calm = HullCalm(flatPosWS.xz, hA, hB, hC);
        if (calm > 0.0)
        {
            float2 d = flatPosWS.xz - hA.xy;
            float target = hB.z - flatPosWS.y + clamp(hC.x * d.x + hC.y * d.y, -0.25, 0.25);
            offset.xz *= 1.0 - calm;
            offset.y = lerp(offset.y, target, calm);
            normal = normalize(lerp(normal, normalize(float3(-hC.x, 1.0, -hC.y)), calm));
            crest *= 1.0 - calm;
        }
        float h0 = HullHeap(flatPosWS.xz, hA, hB, hC);
        const float e = 0.1;
        float hx = HullHeap(flatPosWS.xz + float2(e, 0), hA, hB, hC) - HullHeap(flatPosWS.xz - float2(e, 0), hA, hB, hC);
        float hz = HullHeap(flatPosWS.xz + float2(0, e), hA, hB, hC) - HullHeap(flatPosWS.xz - float2(0, e), hA, hB, hC);
        offset.y += h0;
        normal = normalize(float3(normal.x - hx / (2.0 * e) * normal.y, normal.y, normal.z - hz / (2.0 * e) * normal.y));
    }
    // Waves made by the hull (height-field simulation, see HullWaveUpdate.shader)
    if (_HullWaveParams.w > 0.5)
    {
        float2 huv = (flatPosWS.xz - _HullWaveParams.xy) * _HullWaveParams.z;
        float fade = saturate(min(min(huv.x, 1.0 - huv.x), min(huv.y, 1.0 - huv.y)) * 12.0);
        float du = _HullWaveInfo.x * _HullWaveParams.z;
        float hC = SAMPLE_TEXTURE2D_LOD(_HullWaveMap, sampler_HullWaveMap, huv, 0).r;
        float hl = SAMPLE_TEXTURE2D_LOD(_HullWaveMap, sampler_HullWaveMap, huv - float2(du, 0), 0).r;
        float hr = SAMPLE_TEXTURE2D_LOD(_HullWaveMap, sampler_HullWaveMap, huv + float2(du, 0), 0).r;
        float hd = SAMPLE_TEXTURE2D_LOD(_HullWaveMap, sampler_HullWaveMap, huv - float2(0, du), 0).r;
        float hu = SAMPLE_TEXTURE2D_LOD(_HullWaveMap, sampler_HullWaveMap, huv + float2(0, du), 0).r;
        float amp = _HullWaveInfo.y * fade;
        offset.y += hC * amp;
        float2 g = float2(hr - hl, hu - hd) / max(2.0 * _HullWaveInfo.x, 1e-4) * amp;
        normal = normalize(float3(normal.x - g.x * normal.y, normal.y, normal.z - g.y * normal.y));
    }

    float3 posWS = flatPosWS + offset;

    Varyings OUT;
    OUT.positionWS = posWS;
    OUT.positionCS = TransformWorldToHClip(posWS);
    OUT.normalWS   = normal;
    OUT.height     = offset.y / max(_TotalAmplitude, 1e-4);
    OUT.crest      = crest;
    OUT.flatXZ     = flatPosWS.xz;
    return OUT;
}

// ------------------------------------------------------------------
// Sky reflection
// ------------------------------------------------------------------

// Unity's skybox shaders rotate their vertices by _Rotation degrees around Y; apply the same here.
float3 RotateSkyDir(float3 dir)
{
    float a = _SkyRotation * PI / 180.0;
    float sa, ca;
    sincos(a, sa, ca);
    dir.xz = float2(ca * dir.x - sa * dir.z, sa * dir.x + ca * dir.z);
    return dir;
}

// Same direction -> UV mapping as Unity's Skybox/Panoramic shader (360, latitude-longitude).
float2 SkyDirToEquirectUV(float3 dir)
{
    dir = normalize(dir);
    float latitude  = acos(clamp(dir.y, -1.0, 1.0));
    float longitude = atan2(dir.z, dir.x);
    float2 sphere = float2(longitude * (0.5 / PI), latitude * (1.0 / PI));
    return float2(0.5, 1.0) - sphere;
}

// Unity skybox shaders: c * _Tint * unity_ColorSpaceDouble * _Exposure
float3 ApplySkyTintExposure(float3 c)
{
#ifdef UNITY_COLORSPACE_GAMMA
    float colorSpaceDouble = 2.0;
#else
    float colorSpaceDouble = 4.59479380;
#endif
    return c * _SkyTint.rgb * colorSpaceDouble * _SkyExposure;
}

float3 SampleSkyTexture(float3 dir)
{
    dir = RotateSkyDir(dir);
    float3 c;
    if (_UseSkyTex > 1.5)
        c = DecodeHDREnvironment(SAMPLE_TEXTURECUBE_LOD(_SkyCube, sampler_SkyCube, dir, 0), _SkyCube_HDR);
    else
        c = SAMPLE_TEXTURE2D_LOD(_SkyTex, sampler_linear_repeat, SkyDirToEquirectUV(dir), 0).rgb;

    return ApplySkyTintExposure(c);
}

// Inverse of URP's PerceptualRoughnessToMipmapLevel, so we can pick an exact cubemap mip.
float MipToPerceptualRoughness(float mip)
{
    float m = saturate(mip / UNITY_SPECCUBE_LOD_STEPS) * 6.0;
    return saturate((1.7 - sqrt(max(2.89 - 2.8 * m / 6.0, 0.0))) / 1.4);
}

float3 SkyReflectionBase(float3 R, float perceptualRoughness)
{
    // Keep the reflection above the horizon: on a wavy surface reflect() can point
    // slightly downward, which would pick up the (dark) lower half of the sky.
    R.y = max(R.y, 0.01);
    R = normalize(R);

    // Skybox cubemap: hardware mip selection keeps it sharp up close and smooth in the
    // distance (needs Generate Mip Maps on the cubemap texture). Roughness adds blur.
    if (_UseSkyTex > 1.5)
    {
        float4 enc = SAMPLE_TEXTURECUBE_BIAS(_SkyCube, sampler_SkyCube, RotateSkyDir(R),
                                             perceptualRoughness * 6.0);
        return ApplySkyTintExposure(DecodeHDREnvironment(enc, _SkyCube_HDR));
    }

    // How wide a cone of directions this pixel covers (radians). Used to avoid
    // sparkly aliasing in the distance where the sharp texture has no mipmaps.
    float footprint = max(length(ddx(R)), length(ddy(R))) + 1e-6;

    // Ambient cubemap (URP's environment reflection, baked from the same skybox, has mips).
    float cubeTexelAngle = (PI * 0.5) / max(_EnvReflectionResolution, 1.0);
    float cubeMip = max(log2(footprint / cubeTexelAngle), 0.0);
    float roughForCube = max(perceptualRoughness, MipToPerceptualRoughness(cubeMip));
    float3 cubeRefl = GlossyEnvironmentReflection(R, roughForCube, 1.0);

    if (_UseSkyTex < 0.5)
        return cubeRefl;

    // Full-resolution reflection straight from the skybox texture, faded to the
    // filtered cubemap when the pixel footprint gets bigger than ~2 sky texels
    // (distance / grazing angles) or the surface gets rough.
    float skyTexelAngle = (2.0 * PI) * _SkyTex_TexelSize.x;   // equirect covers 360 deg
    float toCube = saturate(log2(footprint / skyTexelAngle) - 1.0);
    toCube = max(toCube, saturate(perceptualRoughness * 6.0));

    float3 sharp = SampleSkyTexture(R);
    return lerp(sharp, cubeRefl, toCube);
}

// Sky reflection with the cloud layer on top (same clouds as the skybox).
float3 SkyReflection(float3 R, float perceptualRoughness, float3 positionWS)
{
    float3 sky = StormSky(SkyReflectionBase(R, perceptualRoughness));
    R.y = max(R.y, 0.01);
    R = normalize(R);
    float footprint = max(length(ddx(R)), length(ddy(R))) + 1e-6;
    // soft on purpose: ripples smear a mirrored cloud, and crisp dark bases looked like oil on the water
    float3 clouded = CloudLayer(positionWS, R, footprint + perceptualRoughness * 0.25, sky);
    return lerp(sky, clouded, _CloudReflection);
}

// ------------------------------------------------------------------
// Foam breakup: smooth value noise plus a tileable foam texture
// ------------------------------------------------------------------

float Hash21(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float ValueNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = Hash21(i);
    float b = Hash21(i + float2(1, 0));
    float c = Hash21(i + float2(0, 1));
    float d = Hash21(i + float2(1, 1));
    return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
}

float FoamNoise(float2 xz)
{
    // Smooth blobs: big, soft variation (skipped when the material uses only the texture)
    float soft = 0.0;
    if (_FoamTexMix < 0.999)
    {
        float2 p = xz * _FoamNoiseScale;
        soft = ValueNoise(p + _WaveTime * 0.05) * 0.65
             + ValueNoise(p * 2.7 - _WaveTime * 0.08) * 0.35;
    }

    // Fine bubbly breakup from the foam texture. Two layers at different scales and drift,
    // so the tiling never shows. Values are evenly spread 0..1, like the noise above.
    float2 uv = xz * _FoamTexScale;
    float f1 = SAMPLE_TEXTURE2D(_FoamTex, sampler_FoamTex, uv + _WaveTime * float2(0.011, 0.007)).r;
    float f2 = SAMPLE_TEXTURE2D(_FoamTex, sampler_FoamTex, uv * 2.37 + float2(0.31, 0.77)
                                - _WaveTime * float2(0.013, -0.009)).r;
    float fine = f1 * 0.6 + f2 * 0.4;

    return lerp(soft, fine, _FoamTexMix); // 0..1
}

// ------------------------------------------------------------------
// The foam boats leave (WakeFoamMap): dense and white where fresh, then a thinning web of threads.
// By world position, so it stays where the hull laid it.
// ------------------------------------------------------------------

// slope = how much the wake's small waves tilt the surface (d height / dx, dz)
float4 SampleWake(float2 xz, out float2 slope)
{
    slope = 0;
    if (_WakeMapParams.w < 0.5) return 0;
    const float e = 0.25;            // m, the step the slope is taken over
    const float height = 0.3;        // m of a full small wave (chosen, well above life so it reads from a chase camera)
    float fw = length(fwidth(xz));   // taken before any early exit: derivatives need every pixel of a quad
    float2 c = (xz - _WakeMapParams.xy) * _WakeMapParams.z;
    float d = e * _WakeMapParams.z;
    // Beyond the map (plus the step of the slope and the ragged edge, both under e) there is nothing: no foam, no slope.
    // Most of the sea is out here, so it skips the seven map samples and the noise.
    if (any(c < -d) || any(c > 1.0 + d)) return 0;
    slope.x = SAMPLE_TEXTURE2D(_WakeMap, sampler_WakeMap, c + float2(d, 0)).a - SAMPLE_TEXTURE2D(_WakeMap, sampler_WakeMap, c - float2(d, 0)).a;
    slope.y = SAMPLE_TEXTURE2D(_WakeMap, sampler_WakeMap, c + float2(0, d)).a - SAMPLE_TEXTURE2D(_WakeMap, sampler_WakeMap, c - float2(0, d)).a;
    slope *= height / (2.0 * e) * saturate(1.4 - fw * 4.0);
    xz += (float2(ValueNoise(xz * 2.3), ValueNoise(xz * 2.3 + 5.2)) - 0.5) * 0.24;   // ragged edges
    float2 uv = (xz - _WakeMapParams.xy) * _WakeMapParams.z;
    float edge = saturate(min(min(uv.x, 1.0 - uv.x), min(uv.y, 1.0 - uv.y)) * 12.0);
    return saturate(SAMPLE_TEXTURE2D(_WakeMap, sampler_WakeMap, uv)) * edge;
}

// dxz, dyz = ddx / ddy of xz, taken by the caller outside any branch (this runs only where the map has foam)
float WakeFoam(float3 wake, float2 xz, float fn, float2 dxz, float2 dyz)
{
    // bend the web a little so its cells never look regular
    float2 p = xz + (float2(ValueNoise(xz * 1.7), ValueNoise(xz * 1.7 + 7.1)) - 0.5) * 0.4;
    // and wind it round the wake's whirls: the pattern is read from where the water there was a moment ago
    p -= SAMPLE_TEXTURE2D_LOD(_WakeFlow, sampler_seabed_linear_clamp, (xz - _WakeMapParams.xy) * _WakeMapParams.z, 0).xy * 1.4;
    float web = max(SAMPLE_TEXTURE2D_GRAD(_FoamLace, sampler_FoamLace, p * 0.42 + _WaveTime * 0.003, dxz * 0.42, dyz * 0.42).r,
                    SAMPLE_TEXTURE2D_GRAD(_FoamLace, sampler_FoamLace, p * 1.15 - _WaveTime * 0.004, dxz * 1.15, dyz * 1.15).r * 0.85);
    // fresh foam: a thick froth with holes in it, thickest where the web's threads run
    float froth = fn * 0.65 + (1.0 - web) * 0.45;
    float dense = smoothstep(froth, froth + 0.3, wake.x * 0.92) * 0.92;
    web = smoothstep(1.0 - wake.y * 0.75, 1.2 - wake.y * 0.75, web);       // the threads thin as the foam ages
    web = lerp(web, wake.y * 0.35, saturate((length(abs(dxz) + abs(dyz)) - 0.05) * 5.0));   // too fine to see: its average
    float patches = lerp(0.3, 1.0, smoothstep(0.3, 0.65, ValueNoise(xz * 0.9 + 3.1)));
    return max(dense, web * patches * saturate(wake.y * 2.5) * 0.8);
}

// ------------------------------------------------------------------
// Detail normals: three scrolling layers of a normal map in world space, the finest for the hand-sized ripples near the eye.
// They add the small ripples that break up the sky reflection.
// ------------------------------------------------------------------

float3 ApplyDetailNormals(float3 N, float2 xz)
{
    // the second layer is bigger and turned 37 degrees, so the two never line up into a visible tile
    float2 xr = float2(0.7986 * xz.x - 0.6018 * xz.y, 0.6018 * xz.x + 0.7986 * xz.y);
    float2 uv1 = xz * _NormalTiling        + _WaveTime * _NormalSpeed * float2( 1.0,  0.35);
    float2 uv2 = xr * _NormalTiling * 0.23 + _WaveTime * _NormalSpeed * float2(-0.28, 0.4);

    float3 n1 = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv1), _NormalStrength);
    float3 n2 = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv2), _NormalStrength);
    // without this one the water close by is smooth between metre-long ripples and looks oily; far away its mips are flat
    float2 uv3 = xr.yx * _NormalTiling * 4.3 + _WaveTime * _NormalSpeed * float2(1.9, -1.3);
    float3 n3 = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv3), _NormalStrength * 0.8);
    float3 nTS = normalize(float3(n1.xy + n2.xy + n3.xy, n1.z * n2.z * n3.z)); // whiteout blend

    // Tangent frame on the wave surface: tangent along +X, bitangent along +Z
    float3 T = normalize(float3(1, 0, 0) - N * N.x);
    float3 B = cross(T, N);
    return normalize(T * nTS.x + B * nTS.y + N * nTS.z);
}

// ------------------------------------------------------------------
// Shading
// ------------------------------------------------------------------

half4 ShadeWater(Varyings IN)
{
    float2 dxz = ddx(IN.positionWS.xz), dyz = ddy(IN.positionWS.xz);   // before any branch below
    float2 ripple;
    float4 wake = SampleWake(IN.positionWS.xz, ripple);
    float3 N = ApplyDetailNormals(normalize(IN.normalWS), IN.positionWS.xz);
    N = normalize(lerp(N, normalize(IN.normalWS), wake.z * 0.85));   // between the foam lines the water is flat
    N = normalize(N - float3(ripple.x, 0, ripple.y));                 // the small waves at its edges
    float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);

    Light mainLight = GetMainLight();
    float cloudShadow = CloudShadow(IN.positionWS);       // moving cloud shadows, read once
    mainLight.color *= CloudSunFactor(cloudShadow);
    float ndl = saturate(dot(N, mainLight.direction));
    float3 ambient = SampleSH(N);

    // Ripples too small for a pixel no longer tilt the surface, but they still spread the light: the further away, the
    // rougher the water. This gives the long glitter path under the sun and a sea darker than the sky at the horizon.
    float dist = length(IN.positionWS - _WorldSpaceCameraPos);
    float rough = _Roughness * lerp(0.75, 1.0, saturate((length(dxz) + length(dyz)) * 2.5));

    // The water's own colour: light scattered back from below. Opaque: nothing behind the surface is read.
    float  t01     = saturate(IN.height * 0.5 + 0.5);
    float3 baseCol = lerp(_DeepColor.rgb, _ShallowColor.rgb, t01 * t01 * 0.55);
    baseCol = lerp(baseCol, _SeabedShallowColor.rgb, SeabedTint(IN.positionWS.xz));   // sand colour in shallow water
    baseCol = lerp(baseCol, _ShallowColor.rgb * 1.5 + 0.04, saturate(wake.x * 0.35 + wake.y * 0.08 + wake.a * 0.3));   // air in the water, and the lit crests
    float3 diffuse = baseCol * (mainLight.color * (ndl * 0.7 + 0.3) + ambient);
    // Crests between the eye and the sun glow green, as sunlight scatters inside the thin top of the wave
    float back = saturate(dot(V, -normalize(mainLight.direction + N * 0.6)));
    diffuse += _ShallowColor.rgb * mainLight.color * (back * back * back * t01 * t01 * _CrestGlow);

    // Fresnel of a rough sea (Bruneton et al. 2010): 2 % looking straight down, much less than a mirror at the horizon.
    // Reflection Amount pushes it towards an all-reflection, stylized look (1).
    float  nv   = saturate(dot(N, V));
    float  fres = 0.02 + 0.98 * pow(1.0 - nv, _FresnelPower * exp(-2.69 * rough)) / (1.0 + 22.7 * rough * sqrt(rough));
    fres = saturate(lerp(fres, 1.0, _ReflectionAmount) * _ReflectionStrength);
    fres = min(fres, _MaxReflection); // always let some of the water's own colour through
    // The ripples that tilt towards the eye show most, and they mirror the sky higher up: lift the ray with the roughness
    float3 R = reflect(-V, N);
    R.y = max(R.y, 0.0) + rough * 0.7;
    float3 refl = SkyReflection(R, rough * 0.8, IN.positionWS);
    float3 col  = lerp(diffuse, refl, fres);

    // Sun glitter: GGX highlight with the same roughness
    float3 H = normalize(mainLight.direction + V);
    float  nh = saturate(dot(N, H)), vh = saturate(dot(V, H));
    float  a2 = max(rough * rough, 1e-4), gd = nh * nh * (a2 - 1.0) + 1.0;
    float  fh = 0.02 + 0.98 * pow(1.0 - vh, 5.0);
    col += mainLight.color * min(a2 / (gd * gd) * fh * 0.25 / max(vh, 0.15), 6.0) * (_SunGlitter * ndl);

    // Crest foam: local surface compression, broken up with noise
    float fn   = FoamNoise(IN.positionWS.xz);
    float foam = smoothstep(_FoamThreshold, _FoamThreshold + _FoamSoftness, IN.crest + (fn - 0.5) * _FoamNoiseStrength);
    // air stirred into the water around a breaking crest: a pale green rim, so the foam doesn't end in a hard line
    float aerated = smoothstep(_FoamThreshold * 0.55, _FoamThreshold + _FoamSoftness, IN.crest) * 0.4;

    // Persistent foam: what the foam map remembers from earlier crests. As it fades it breaks up
    // into patches (the noise threshold rises through it) instead of just getting more transparent.
    if (_FoamMapParams.w > 0.5)
    {
        float2 fuv = (IN.flatXZ - _FoamMapParams.xy) * _FoamMapParams.z;
        float trail = SAMPLE_TEXTURE2D(_FoamMap, sampler_FoamMap, fuv).r * _FoamTrailAmount;
        float edge = saturate(min(min(fuv.x, 1.0 - fuv.x), min(fuv.y, 1.0 - fuv.y)) * 8.0); // fade out at the map border
        foam = max(foam, smoothstep(fn, fn + 0.15, trail * 1.15) * edge);
    }
    foam *= 1.0 - 0.8 * wake.z;                                       // no sea foam left in the smooth middle
    // Both are exactly 0 without fresh or old foam (WakeFoam's two terms scale with wake.x and wake.y) or without small waves (wake.a),
    // so the open sea and the empty part of the map skip them.
    if (wake.x + wake.y > 0.0) foam = max(foam, WakeFoam(wake.rgb, IN.positionWS.xz, fn, dxz, dyz));
    if (wake.a > 0.0) foam = max(foam, smoothstep(0.4, 0.85, wake.a * (0.4 + 1.2 * ValueNoise(IN.positionWS.xz * 6.0))) * 0.35);  // flecks on the crests
    float3 light = mainLight.color * (ndl * 0.6 + 0.4) + ambient;
    col = lerp(col, _ShallowColor.rgb * light, aerated * (1.0 - wake.z));
    // thin foam lets the water's colour show between its bubbles, thick foam is white
    float3 foamLit = _FoamColor.rgb * light * (0.72 + 0.28 * fn);
    col = lerp(col, foamLit, foam * _FoamColor.a * lerp(0.65 + 0.35 * fn, 1.0, foam * foam));

    // cloud shadows: the reflection dominates the look, so darken the whole surface (and the foam) too
    col *= lerp(1.0, cloudShadow, _CloudShadowDarkening);

    // Haze: far water takes the colour of the sky just above it (its own reflection there), no extra read
    col = lerp(col, refl, 1.0 - exp(-dist / max(_HazeDistance, 1.0)));

    return half4(col, 1.0);
}

#endif
