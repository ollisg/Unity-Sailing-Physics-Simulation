// Cheap 2D cloud layer shared by the sky (SkyClouds.shader) and the water (reflections and
// cloud shadows), so all three always show the same clouds.
// The clouds are heaps with a flat base at _CloudParams.w metres, as tall as the noise is high above the cover
// threshold. The sky follows a view ray through three heights (base, middle, top), so a cloud shows its grey base and,
// above it, its sunlit side: 2 reads of a tiling noise texture in clear sky, 3 in a cloud. The water's reflection
// uses a flat version with one read, the shadow two.
// All values are globals set by SkyClouds.cs. With no SkyClouds in the scene they are 0 and
// everything here does nothing.
#ifndef SAILING_CLOUDS_INCLUDED
#define SAILING_CLOUDS_INCLUDED

TEXTURE2D(_CloudNoise);
SAMPLER(sampler_CloudNoise);
float4 _CloudParams;  // x coverage 0-1, y edge sharpness, z 1 / tile size (1/m), w layer height (m), 0 = off
float4 _CloudOffset;  // xy drift of the main layer, zw drift of the detail layer (texture UV)
float4 _CloudShape;   // x detail amount, y detail scale, z unused, w aerial fade distance (m)
float4 _CloudLit;     // rgb colour of the sunlit side (linear)
float4 _CloudShade;   // rgb colour of the shaded underside (linear)
float4 _CloudSun;     // xyz direction towards the sun, w shadow strength
float4 _CloudMisc;    // x noise texture size (texels), y sun compensation for the water, z silver lining,
                      // w dome radius (m): the layer is a sphere shell of this radius, 0 = flat
float4 _CloudSkyTint; // rgb storm sky colour, a how stormy it is (0-1)
float4 _CloudForm;    // x height of the tallest heaps (m), y how dark the shaded parts get, z edge crispness, w unused
float4 _CloudBank;    // clouds on the horizon: x height of the tallest (sine of the elevation), y amount 0-1, zw slow drift of their shape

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

// Where a ray meets the cloud base: point q (world XZ), distance t, cosI (steepness against the layer).
bool CloudHit(float3 origin, float3 dir, out float2 q, out float t, out float cosI)
{
    q = 0; t = 0; cosI = 1;
    float h = _CloudParams.w - origin.y;
    if (_CloudParams.w <= 0.0 || h <= 0.0 || dir.y <= 0.0) return false;
    float R = _CloudMisc.w;
    if (R > 0.0)
    {
        // Curved layer: a sphere shell 'h' above us on a small planet of radius R, so the clouds
        // bend down to the horizon like a dome instead of stretching out flat forever.
        float rl = R + h;
        float b = R * dir.y;
        float s = sqrt(b * b + rl * rl - R * R);
        t = s - b;
        cosI = max(s / rl, 0.015);   // dir against the shell's normal at the hit point
    }
    else
    {
        cosI = max(dir.y, 0.015);
        t = h / cosI;
    }
    q = origin.xz + dir.xz * t;
    return true;
}

float CloudLod(float t, float cosI, float footAngle)
{
    float foot = t * footAngle * _CloudParams.z * _CloudMisc.x;   // pixel size on the layer, in texels
    return 0.5 * log2(max(foot * foot / cosI, 1.0));
}

float CloudShapeAt(float2 q, float lod)
{
    return SAMPLE_TEXTURE2D_LOD(_CloudNoise, sampler_CloudNoise, q * _CloudParams.z + _CloudOffset.xy, lod).r;
}

// Clouds tens of kilometres away, seen from the side: a bank of towers along the horizon with flat bases and lumpy tops.
// Painted by compass direction and elevation, behind the layer overhead, which fades out where they begin.
// Only the strip near the horizon pays for it: one read, three where there is cloud.
float3 HorizonClouds(float3 dir, float3 sky)
{
    float H = _CloudBank.x;
    if (_CloudParams.w <= 0.0 || _CloudBank.y <= 0.0 || dir.y <= 0.004 || dir.y >= H * 1.25) return sky;
    float az = atan2(dir.z, dir.x) * 0.15915494;     // -0.5..0.5, whole tiles round the compass, so no seam
    float y = dir.y / H;

    // how tall the bank is in this direction: groups of towers with gaps between them
    float2 g = SAMPLE_TEXTURE2D_LOD(_CloudNoise, sampler_CloudNoise, float2(az * 3.0 + _CloudBank.z, 0.37), 1.0).rg;
    float lack = 1.0 - lerp(0.5, 0.95, _CloudParams.x) * _CloudBank.y;
    float top = saturate((g.r - lack) * 1.5);
    top *= (0.55 + 0.6 * g.g) * (1.4 - 0.4 * top);      // long low banks with a few tall towers
    if (top + 0.3 < y || top <= 0.0) return sky;

    // lumps, the same size both ways
    float2 uv = float2(az * 19.0 + _CloudBank.z, dir.y * 19.0 * 0.15915494 + _CloudBank.w);
    float lump = SAMPLE_TEXTURE2D_LOD(_CloudNoise, sampler_CloudNoise, uv, 0.0).g;
    float inside = top - y + (lump - 0.55) * 0.36 * saturate(top * 2.5);
    half a = (half)smoothstep(0.0, 0.09, inside);
    if (a < 0.003h) return sky;

    // light on the lumps: how the surface falls away towards the sun (sideways and up)
    float2 across = float2(-dir.z, dir.x);
    float2 toSun = float2(dot(across, _CloudSun.xz), max(_CloudSun.y, 0.25));
    float2 step = toSun * rcp(max(length(toSun), 1e-3)) * 0.022;
    float next = SAMPLE_TEXTURE2D_LOD(_CloudNoise, sampler_CloudNoise, uv + step, 1.0).g;
    half light = (half)saturate(0.42 + (lump - next) * 0.6 + 0.45 * y / max(top, 0.2) - 0.25 * saturate(inside * 1.5));
    light *= 1.0h - 0.35h * (half)saturate(dot(dir.xz, _CloudSun.xz));     // towards the sun we see their shaded side
    light *= 1.0h - 0.55h * (half)_CloudSkyTint.a;                         // under a storm sky no sun reaches them
    half3 col = lerp((half3)_CloudShade.rgb * half3(0.42h, 0.50h, 0.60h), (half3)_CloudLit.rgb, light);

    // the air between: they pale into the sky, most at the base, which ends in the haze above the horizon
    half haze = (half)(0.66 * smoothstep(0.0, 0.3, y));
    return lerp(sky, col, a * haze);
}

// Blends the clouds over 'sky' for a ray from 'origin' going 'dir' (normalised).
// footAngle: how wide a cone of directions the pixel covers (radians), picks a blurrier mip in
// the distance so the clouds don't sparkle at the horizon.
float3 CloudLayer(float3 origin, float3 dir, float footAngle, float3 sky)
{
    // the layer ends above the clouds seen from the side, so the two never overlap: on the way down its clouds shrink,
    // thin out and fade between these two elevations (sines)
    bool bank = _CloudBank.y > 0.0;
    float low = bank ? 1.0 * _CloudBank.x : 0.0, high = bank ? 2.0 * _CloudBank.x : (_CloudMisc.w > 0.0 ? 0.04 : 0.08);
    float2 q; float t, cosI;
    if (dir.y <= low || !CloudHit(origin, dir, q, t, cosI)) return sky;
    float lod = CloudLod(t, cosI, footAngle);
    half fade = (half)smoothstep(low, high, dir.y);
    float cover = _CloudParams.x, thr = 1.0 - cover;
    if (bank) thr += (1.0 - fade) * 0.6 * cover;

    // how far the ray moves sideways between the base and the top of the tallest heaps; limited to the size of a heap,
    // or three heights would be too few and show as steps
    float2 rel = dir.xz * (_CloudForm.x / cosI);
    rel *= min(1.0, 650.0 / max(length(rel), 1.0));
    float2 ends = float2(CloudShapeAt(q, lod), CloudShapeAt(q + rel, lod));
    float3 n = float3(ends.x, 0.5 * (ends.x + ends.y), ends.y);   // the middle is taken from its neighbours, not read
    // a point at a given height is inside only where the heap reaches it
    n -= thr + float3(0.0, 0.15, 0.42) * cover;
    if (max(n.x, max(n.y, n.z)) + 0.2 * _CloudShape.x < 0.0) return sky;

    // billows: they eat into the edges and carry the small light and shade
    float2 uvD = (q + rel * 0.3) * _CloudParams.z * _CloudShape.y + _CloudOffset.zw;
    float billow = SAMPLE_TEXTURE2D_LOD(_CloudNoise, sampler_CloudNoise, uvD, lod + log2(_CloudShape.y)).g;
    half3 raw = (half3)((n + (billow - 0.6) * _CloudShape.x * 0.5) * _CloudParams.y);
    half3 a = saturate(raw * (half)_CloudForm.z);
    a = a * a * (3.0h - 2.0h * a);
    // front to back: the base first, then the middle, then the top
    half2 left = half2(1.0h - a.x, (1.0h - a.x) * (1.0h - a.y));
    half3 w = half3(a.x, a.y * left.x, a.z * left.y);
    half cloud = w.x + w.y + w.z;
    if (cloud < 0.002h) return sky;

    // light: the cloud's thickness overhead and the billows. A read towards the sun was tried and made no visible difference.
    half block = (half)saturate(n.y * 1.6);
    half3 dark = half3(0.36h, 0.12h, 0.0h) + half3(1.15h, 0.5h, 0.15h) * saturate(raw * 0.6h) + block * half3(0.35h, 0.45h, 0.35h)
               + (half)(0.3 - 0.6 * billow);
    dark = max(dark, 0.0h);
    dark = dark * (half)_CloudForm.y * 1.25h / (dark + 0.75h);
    // thin edges let the light through
    half shade = min(dot(dark, w) / cloud, 1.0h) * (0.45h + 0.55h * cloud * cloud);
    half3 col = lerp((half3)_CloudLit.rgb, (half3)_CloudShade.rgb * half3(0.36h, 0.42h, 0.50h), shade);

    // far clouds fade into the sky colour, and the layer fades out at the horizon
    half aerial = (half)exp(-t / max(_CloudShape.w, 1.0));
    float3 result = lerp(sky, col, cloud * saturate(fade * 2.0h) * aerial);

    // silver lining: thin cloud edges light up when you look towards the sun
    if (_CloudMisc.z > 0.0)
    {
        half toward = (half)saturate(dot(dir, _CloudSun.xyz));
        toward *= toward;
        result += _CloudLit.rgb * (toward * toward * toward * (cloud * (1.0h - cloud) * 4.0h) * _CloudMisc.z * fade * aerial);
    }
    return result;
}

// The same clouds for the water's reflection: flat, one read. Waves break the mirror image up, so the heaps don't show and
// the edges and dark bases are soft (2026-12-23: crisp ones looked like oil on the water).
float3 CloudLayerSimple(float3 origin, float3 dir, float footAngle, float3 sky)
{
    float2 q; float t, cosI;
    if (!CloudHit(origin, dir, q, t, cosI)) return sky;
    float d = saturate((CloudShapeAt(q, CloudLod(t, cosI, footAngle)) - 1.0 + _CloudParams.x) * _CloudParams.y * 0.5);
    float3 col = lerp(_CloudLit.rgb, _CloudShade.rgb * float3(0.62, 0.70, 0.80), (0.3 + 0.5 * d) * _CloudForm.y);
    float aerial = exp(-t / max(_CloudShape.w, 1.0));
    return lerp(sky, col, d * aerial * smoothstep(0.0, 0.08, dir.y));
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
