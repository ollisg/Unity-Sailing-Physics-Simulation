// The clouds, shared by the sky (SkyClouds.shader) and the water (reflections and cloud shadows), so all always show the same ones.
// There is one field of cloud heaps in the air: flat bases at _CloudParams.w metres, tops up to _CloudForm.x higher. CloudMap.shader
// marches through it and paints what is seen in every direction above the horizon into a map; SkyClouds.cs has that done a few rows a
// frame. So a heap overhead and a tower on the horizon are the same thing, seen from below or from the side. The sky and the
// reflection only read the map (the last two maps, blended), shifted for how far the clouds and the camera have moved since.
// The shadow reads the field's noise itself. All values are globals set by SkyClouds.cs; without it they are 0 and nothing is drawn.
#ifndef SAILING_CLOUDS_INCLUDED
#define SAILING_CLOUDS_INCLUDED

TEXTURE2D(_CloudNoise);
SAMPLER(sampler_CloudNoise);
float4 _CloudParams;  // x coverage 0-1, y edge sharpness, z 1 / tile size (1/m), w layer height (m), 0 = off
float4 _CloudOffset;  // xy drift of the main layer, zw drift of the detail layer (texture UV)
float4 _CloudShape;   // x detail amount, y detail scale, z how dark the shaded parts get, w aerial fade distance (m)
float4 _CloudLit;     // rgb colour of the sunlit side (linear)
float4 _CloudShade;   // rgb colour of the shaded underside (linear)
float4 _CloudSun;     // xyz direction towards the sun, w shadow strength
float4 _CloudMisc;    // x noise texture size (texels), y sun compensation for the water, z silver lining,
                      // w dome radius (m): the layer is a sphere shell of this radius, 0 = flat
float4 _CloudSkyTint; // rgb storm sky colour, a how stormy it is (0-1)
float4 _CloudForm;    // x height of the tallest heaps (m), y haze 0-1, zw unused
TEXTURE2D(_CloudMapA);      // the older and the newer map: R light x cover, G cover, B cover x clearness of the air before it, A cover x height
TEXTURE2D(_CloudMapB);
SAMPLER(sampler_CloudMap_trilinear_clamp);
float4 _CloudMapShift;      // xy: world XZ + this = place in the air relative to the camera the older map was made from; zw the newer
float4 _CloudMapInfo;       // x blend from the older to the newer, y the angle one texel covers (radians), w 1 = there are maps

// Greys and darkens the clear sky towards the storm colour as the weather gets worse.
float3 StormSky(float3 sky)
{
    if (_CloudParams.w <= 0.0) return sky;
    float lum = dot(sky, float3(0.2126, 0.7152, 0.0722));
    return lerp(sky, lum * _CloudSkyTint.rgb, saturate(_CloudSkyTint.a));
}

// 0 = clear sky, 1 = solid cloud, at world XZ point q. lod = texture mip of the main layer.
float CloudDensity(float2 q, float lod)
{
    float2 uv = q * _CloudParams.z;
    float n1 = SAMPLE_TEXTURE2D_LOD(_CloudNoise, sampler_CloudNoise, uv + _CloudOffset.xy, max(lod, 0.0)).r;
    float n2 = SAMPLE_TEXTURE2D_LOD(_CloudNoise, sampler_CloudNoise, uv * _CloudShape.y + _CloudOffset.zw,
                                    max(lod + log2(_CloudShape.y), 0.0)).g;
    float n = n1 + (n2 - 0.5) * _CloudShape.x;
    return saturate((n - (1.0 - _CloudParams.x)) * _CloudParams.y);
}

// How far along a ray the layer 'h' metres above its start is; cosI = steepness against the layer.
float CloudReach(float up, float h, out float cosI)
{
    float R = _CloudMisc.w;
    if (R <= 0.0) { cosI = max(up, 0.015); return h / cosI; }
    // Curved layer: a sphere shell on a planet of radius R, so the clouds come down to the horizon and stand there side by side.
    float rl = R + h, b = R * up;
    float s = sqrt(b * b + rl * rl - R * R);
    cosI = max(s / rl, 0.015);
    return s - b;
}

// Directions above the horizon <-> the square map (octahedral: the zenith in the middle, the horizon along the four sides).
float2 CloudMapUV(float3 d)
{
    float2 p = d.xz / (abs(d.x) + abs(d.y) + abs(d.z));
    return float2(p.x + p.y, p.x - p.y) * 0.5 + 0.5;
}
float3 CloudMapDir(float2 uv)
{
    uv = uv * 2.0 - 1.0;
    float2 p = float2(uv.x + uv.y, uv.x - uv.y) * 0.5;
    return normalize(float3(p.x, max(1.0 - abs(p.x) - abs(p.y), 0.0), p.y));
}

// The far heaps are this much taller than those overhead, so that some still stand up along the horizon. More, and they no longer
// shrink with the distance: at 2.4 the horizon looked as near as the sky overhead (author, 2026-12-23).
#define CLOUD_TALL 1.5

// One map, read where a ray towards dir (its start above the sea at height y0) meets the cloud there now. shift: see _CloudMapShift.
half4 CloudMapRead(TEXTURE2D_PARAM(map, smp), float3 origin, float3 dir, float2 shift, float lod, bool exact)
{
    float c, h = _CloudParams.w - origin.y;
    float up = h + 0.3 * _CloudForm.x, t = CloudReach(dir.y, up, c);
    float2 q = origin.xz + dir.xz * t + shift;
    half4 m = (half4)SAMPLE_TEXTURE2D_LOD(map, smp, CloudMapUV(float3(q.x, dir.y * t, q.y)), lod);
    // the first read guessed the cloud's height; the map tells it, and the second read is made for that
    if (exact && m.g > 0.02h)
    {
        up = h + saturate(m.a / m.g) * CLOUD_TALL * _CloudForm.x; t = CloudReach(dir.y, up, c);
        q = origin.xz + dir.xz * t + shift;
        m = (half4)SAMPLE_TEXTURE2D_LOD(map, smp, CloudMapUV(float3(q.x, dir.y * t, q.y)), lod);
    }
    return m;
}

// Air is not clear: the sky pales towards the horizon, and is nowhere pure blue.
float3 HazySky(float3 sky, float up)
{
    float lum = dot(sky, float3(0.2126, 0.7152, 0.0722));
    return lerp(sky, lum * float3(0.58, 1.06, 1.18), _CloudForm.y * (0.62 + 0.38 * exp(-9.0 * max(up, 0.0)))) * (1.0 - 0.2 * _CloudForm.y);
}

// Blends the clouds over 'sky' for a ray from 'origin' going 'dir' (normalised). footAngle: the cone of directions it stands
// for (radians): a wider one reads a blurrier map.
float3 CloudLayer(float3 origin, float3 dir, float footAngle, float3 sky)
{
    if (_CloudMapInfo.w <= 0.0 || _CloudParams.w <= origin.y) return sky;
    sky = HazySky(sky, dir.y);
    if (dir.y <= 0.0) return sky;
    float lod = log2(max(footAngle / max(_CloudMapInfo.y, 1e-5), 1.0));
    bool exact = lod < 2.0;
    half4 m = lerp(CloudMapRead(TEXTURE2D_ARGS(_CloudMapA, sampler_CloudMap_trilinear_clamp), origin, dir, _CloudMapShift.xy, lod, exact),
                   CloudMapRead(TEXTURE2D_ARGS(_CloudMapB, sampler_CloudMap_trilinear_clamp), origin, dir, _CloudMapShift.zw, lod, exact), (half)_CloudMapInfo.x);
    if (m.g < 0.004h) return sky;
    half3 bright = (half3)_CloudLit.rgb * half3(0.60h, 0.64h, 0.74h);       // the sunlit side just reaches white, so its folds still show
    half3 dark = lerp(bright, (half3)_CloudShade.rgb * half3(0.41h, 0.43h, 0.475h), (half)_CloudShape.z);
    half3 col = lerp(dark, bright, saturate(m.r / m.g));
    float3 result = lerp(sky, col, m.b);
    // silver lining: thin cloud edges light up when you look towards the sun
    if (_CloudMisc.z > 0.0)
    {
        half toward = (half)saturate(dot(dir, _CloudSun.xyz));
        toward *= toward;
        result += _CloudLit.rgb * (toward * toward * toward * (m.b * (1.0h - m.g) * 4.0h) * _CloudMisc.z);
    }
    return result;
}

// Sunlight left after passing the cloud layer (1 = clear, 1 - strength under a thick cloud).
// Uses fixed blurry mips (3 for the main layer, 5 for detail), matched by SkyClouds.cs on the CPU.
float CloudShadow(float3 posWS)
{
    if (_CloudParams.w <= 0.0) return 1.0;
    float sy = max(_CloudSun.y, 0.1);
    float2 q = posWS.xz + _CloudSun.xz / sy * (_CloudParams.w - posWS.y);
    return 1.0 - CloudDensity(q, 3.0) * _CloudSun.w;
}

// Factor for the sun's light on the water, from the shadow above. In Play mode SkyClouds dims the sun by the cloud
// shadow at the boat, so the boat and sailor get shaded too; the water undoes that dimming and
// uses its own per-pixel shadow instead.
float CloudSunFactor(float shadow)
{
    return _CloudParams.w <= 0.0 ? 1.0 : shadow * max(_CloudMisc.y, 1.0);
}

#endif
