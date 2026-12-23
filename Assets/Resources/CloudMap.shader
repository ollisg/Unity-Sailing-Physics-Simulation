// Paints what is seen of the clouds in every direction above the horizon into a map (SkyClouds.cs, a few rows a frame).
// Each pixel is a ray from the camera, marched through the air between the clouds' flat bases and their highest tops.
//   a heap reaches as high as the noise is above the cover's threshold, made of round lumps with hollows between;
//   light: what is left of the sun after the cloud in its way (five samples), plus some skylight that grows with height.
// Out: R light x cover, G cover, B cover x clearness of the air before it, A cover x height (0 base, 1 highest possible top). Lives in Resources so builds include it.
Shader "Hidden/CloudMap"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            ZTest Always ZWrite Off Cull Off Blend Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #pragma editor_sync_compilation
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/Graphics/Sky/SailingClouds.hlsl"

            TEXTURE3D(_Lumps);
            SAMPLER(sampler_Lumps);
            float4 _PaintField;    // x cover, y detail amount, z depth of the hollows, w 1 / size of the lumps (1/m)
            float4 _PaintOffset;   // xy offset of the shape noise, zw of the detail (the camera is at the origin)
            float4 _PaintLump;     // xyz offset of the lumps (z upwards), w pixels per side
            float4 _PaintSun;      // xyz towards the sun

            float4 _PaintPlace;    // the camera's place in the field, never wrapped: xy in tiles of the noise, zw in tiles of the lumps

            static const int Steps = 260;
            static const float Thick = 0.020;     // light lost per metre of solid cloud (1/m, chosen; real ones are denser and as opaque)

            float4 vert(uint id : SV_VertexID) : SV_POSITION { return float4(id == 1 ? 3.0 : -1.0, id == 2 ? 3.0 : -1.0, 0.5, 1.0); }

            // how much taller the heaps are this far away (m)
            float Tall(float far) { return lerp(1.0, CLOUD_TALL, smoothstep(9000.0, 40000.0, far)); }

            // 0: near, 1: far, where the heaps are read wider; one even field would stack up into stripes there
            float Afar(float2 q) { return smoothstep(12000.0, 40000.0, length(q)); }

            // how far inside a heap this point is, before the lumps: > 0 inside. up: 0 at the bases, 1 at the highest tops
            float Heap(float2 q, float up, float lod, float w)
            {
                // only the broad shape is taken from the flat noise: its small details would stand up as pillars
                float n = SAMPLE_TEXTURE2D_LOD(_CloudNoise, sampler_CloudNoise, q * _CloudParams.z + _PaintOffset.xy, max(lod, 2.6)).r;
                float2 a = q * _CloudParams.z + _PaintPlace.xy;             // read turned and larger, so nothing lines up with the near field
                // the heaps stand in groups with open sky between; an overcast stays closed
                float group = SAMPLE_TEXTURE2D_LOD(_CloudNoise, sampler_CloudNoise, float2(0.819 * a.x - 0.574 * a.y, 0.574 * a.x + 0.819 * a.y) * 0.17 + float2(0.31, 0.77), 2.0).r;
                float cover = _PaintField.x * lerp(1.0, 0.35 + 1.3 * group, 1.0 - smoothstep(0.5, 0.85, _PaintField.x));
                if (w > 0.0)
                    n = lerp(n, SAMPLE_TEXTURE2D_LOD(_CloudNoise, sampler_CloudNoise, float2(0.469 * a.x + 0.883 * a.y, 0.883 * a.x - 0.469 * a.y) * 0.8 + float2(0.13, 0.59), max(lod - 0.3, 2.0)).r, w);
                return min((n - 1.0 + cover) * 4.4, 0.9) - up * (0.35 + 0.75 * up);    // a dome: the higher, the narrower
            }

            // 0 clear air, 1 solid cloud. Three sizes of round lumps eat into the heap; the smallest frays its edges.
            float Solid(float3 p, float up, float lod)
            {
                float body = Heap(p.xz, up, lod, Afar(p.xz));
                if (body < -1.25 * _PaintField.z) return 0.0;
                float3 l = float3(p.x * _PaintField.w + _PaintLump.x, p.y * _PaintField.w - _PaintLump.z, p.z * _PaintField.w + _PaintLump.y);
                float ll = max(lod - 1.0, 0.0);
                float lump = SAMPLE_TEXTURE3D_LOD(_Lumps, sampler_Lumps, l, ll).r - 0.5;
                float small = SAMPLE_TEXTURE3D_LOD(_Lumps, sampler_Lumps, l * 3.0 + 0.37, ll + 1.58).r - 0.5;
                body += (lump * 2.08 + small * 1.75) * _PaintField.z;
                if (body < -0.63 * _PaintField.z) return 0.0;
                float fray = SAMPLE_TEXTURE3D_LOD(_Lumps, sampler_Lumps, l * 9.0 + float3(0.11, 0.73, 0.41), ll + 3.17).r - 0.5;
                body += fray * 1.42 * _PaintField.z * saturate(1.35 - 1.2 * body);
                // near heaps are seen in more detail than far ones: crisper, with one more size of frays
                float close = 1.0 - smoothstep(2000.0, 9000.0, length(p));
                if (close > 0.0)
                    body += (SAMPLE_TEXTURE3D_LOD(_Lumps, sampler_Lumps, l * 27.0 + float3(0.61, 0.23, 0.87), max(ll + 1.5, 1.5)).r - 0.5) * 0.9 * _PaintField.z * close * saturate(1.2 - 1.5 * body);
                return saturate(body * lerp(2.9, 7.0, close)) * saturate((up + small * 0.1) * 9.0);       // the bases are nearly flat
            }

            float4 frag(float4 pos : SV_POSITION) : SV_Target
            {
                float3 dir = CloudMapDir(pos.xy / _PaintLump.w);
                float base = _CloudParams.w, high = _CloudForm.x, R = _CloudMisc.w, c;
                float t0 = CloudReach(dir.y, base, c);
                float t1 = min(CloudReach(dir.y, base + high * Tall(CloudReach(dir.y, base + high * CLOUD_TALL, c)), c), t0 + 34000.0);
                float wide = max((t1 - t0) / 88.0, 22.0);
                // each ray starts at its own fraction of a step, so the steps do not show as bands
                float t = t0 + wide * frac(52.9829189 * frac(dot(floor(pos.xy), float2(0.06711056, 0.00583715))));
                float3 sun = normalize(float3(_PaintSun.x, max(_PaintSun.y, 0.12), _PaintSun.z));

                float clear = 1.0, light = 0.0, air = 0.0, height = 0.0;
                int near = 0;           // > 0: in or just past a cloud, small steps
                [loop]
                for (int i = 0; i < Steps && t < t1; i++)
                {
                    float dt = near > 0 ? wide * 0.22 : wide;
                    float3 p = dir * t;
                    float far = length(p.xz), tall = high * Tall(far);
                    float y = R > 0.0 ? p.y + dot(p.xz, p.xz) / (2.0 * R) : p.y;         // height over the curved sea
                    float up = (y - base) / tall;
                    float lod = max(log2(t * 0.0013 * _CloudParams.z * _CloudMisc.x), 0.0);
                    p.y = y;
                    float solid = up > 0.0 && up < 1.0 ? Solid(p, up, lod) : 0.0;
                    if (solid <= 0.004) { near--; t += dt; continue; }
                    if (near <= 0) { near = 7; t -= wide * 0.78; continue; }             // go back and find its surface
                    near = 7;

                    float way = 0.0, s = 0.0;
                    [unroll]
                    for (int k = 0; k < 5; k++)
                    {
                        float ds = tall * 0.028 * (k + 1);
                        s += ds;
                        float3 r = p + sun * s;
                        float ru = (r.y - base) / tall;
                        if (ru < 1.0) way += Solid(r, ru, lod + 1.0) * ds;
                    }
                    way *= high / tall;
                    float sunlit = 0.62 * exp(-way * 0.012) + 0.38 * exp(-way * 0.0028);     // much of the light finds its way by scattering
                    float lit = saturate(0.92 * sunlit + 0.10 * up);

                    float here = clear * (1.0 - exp(-solid * Thick * dt));
                    light += here * lit;
                    air += here * exp(-t / max(_CloudShape.w, 1.0));
                    height += here * up * tall / (high * CLOUD_TALL);
                    clear -= here;
                    if (clear < 0.02) break;
                    t += dt;
                }
                float cover = 1.0 - clear;
                // a thin veil only blurs the edge of a heap
                float solidity = smoothstep(0.0, 0.85, cover) / max(cover, 1e-4);
                return float4(light, cover, air, height) * solidity;
            }
            ENDHLSL
        }
    }
}
