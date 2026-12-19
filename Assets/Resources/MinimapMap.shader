// The minimap's map layer (Minimap.cs), drawn on the GPU into a small render texture each frame: shadow, water, shallows,
// land with an ink coast line, the dashed grid fixed to the world, the white and the ink rim. It reads the same sea-bottom
// height texture as the water shader (set by Seabed), so the coast is exact at any zoom and turn, with no CPU work.
// What moves on the map (marks, boats, arrows, the N) is drawn over it by the CPU in a transparent texture.
// Colours are given as they should look; _Linear = 1 converts them once for the GUI, which encodes them again
// in a linear colour space project (the same fix as HudRaster.Apply).
Shader "Hidden/MinimapMap"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            ZTest Always ZWrite Off Cull Off Blend Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_SeabedTex);
            SAMPLER(sampler_seabed_linear_clamp);
            float4 _SeabedParams;   // xy = world XZ of the first sample, zw = 1 / extent (all zero without a seabed)
            float4 _SeabedLook;     // z = samples per side

            float4 _Frame;    // x = canvas size (px), y = map radius (px), z = px per metre, w = ui scale
            float4 _CentreC;  // xy = map centre on the canvas (px, origin bottom-left), zw = world XZ of the boat
            float4 _Rot;      // x = cos, y = sin of the camera yaw, z = water level (world Y), w = shallow depth (m)
            float4 _GridP;    // x = grid cell (m), y = dash period (m), z = dash share of the period, w = line width (px)
            float4 _Ink, _CWater, _CShallow, _CLand, _CGrid, _CRim;
            float _Linear;

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings   { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes IN)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                o.uv = IN.uv;
                return o;
            }

            float Cov(float x) { return saturate(x + 0.5); }

            float4 Over(float4 dst, float4 src)
            {
                float a = src.a + dst.a * (1.0 - src.a);
                float3 rgb = a > 1e-5 ? (src.rgb * src.a + dst.rgb * dst.a * (1.0 - src.a)) / a : float3(0, 0, 0);
                return float4(rgb, a);
            }

            // water depth (m) at world XZ, capped at 6 m: deep water, outside the terrain and without a seabed are all the
            // same flat value, so the coast line is drawn only where there is a shore
            float Depth(float2 p)
            {
                if (_SeabedParams.z <= 0.0) return 6.0;
                float2 rel = (p - _SeabedParams.xy) * _SeabedParams.zw;
                if (any(rel < 0.0) || any(rel > 1.0)) return 6.0;
                float n = _SeabedLook.z;
                float bottom = SAMPLE_TEXTURE2D_LOD(_SeabedTex, sampler_seabed_linear_clamp, (rel * (n - 1.0) + 0.5) / n, 0).r;
                return min(_Rot.z - bottom, 6.0);
            }

            float DashMask(float u, float period, float dash)   // u in metres along the line from a multiple of the period
            {
                float px = _Frame.z;
                float t = frac(u / period) * period * px;       // px from the start of this period
                return saturate(t + 0.5) * saturate(dash * period * px - t + 0.5);
            }

            float3 MapColor(float2 q)
            {
                float ui = _Frame.w;
                float2 v = q / _Frame.z;
                float2 w = _CentreC.zw + float2(v.x * _Rot.x + v.y * _Rot.y, -v.x * _Rot.y + v.y * _Rot.x);
                float depth = Depth(w);
                float fw = max(fwidth(depth), 1e-4);
                float s = depth / fw;                          // px from the shore, positive on the water side
                float sh = (depth - _Rot.w) / fw;              // px from the edge of the shallows
                float3 c = _CWater.rgb;
                c = lerp(c, _CShallow.rgb, saturate(0.5 - sh));
                c = lerp(c, _Ink.rgb, saturate(2.4 * ui + 0.5 - s));       // the coast line, outside the land
                c = lerp(c, _CLand.rgb, saturate(0.5 - s));

                // dashed grid fixed to the world
                float cell = _GridP.x, period = _GridP.y, half = 0.5 * _GridP.w, px = _Frame.z;
                float2 g = w / cell;
                float2 off = abs(g - round(g)) * cell * px;                // px to the nearest line of each direction
                float lx = saturate(half - off.x + 0.5) * DashMask(w.y, period, _GridP.z);   // a line of constant x, dashed along z
                float lz = saturate(half - off.y + 0.5) * DashMask(w.x, period, _GridP.z);
                c = lerp(c, _CGrid.rgb, _CGrid.a * max(lx, lz));
                return c;
            }

            float3 ToDisplay(float3 c)
            {
                if (_Linear < 0.5) return c;
                float3 lo = c / 12.92, hi = pow((c + 0.055) / 1.055, 2.4);
                return lerp(lo, hi, step(0.04045, c));
            }

            float4 frag(Varyings IN) : SV_Target
            {
                float ui = _Frame.w, r = _Frame.y;
                float2 pp = IN.uv * _Frame.x;
                float2 q = pp - _CentreC.xy;
                float d = length(q);
                float3 map = MapColor(q);                              // before any branch: it takes derivatives

                float4 o = float4(0, 0, 0, 0);
                float2 qs = pp - (_CentreC.xy + float2(2.0, -3.0) * ui);
                o = Over(o, float4(0, 0, 0, 0.3 * Cov(r + 4.0 * ui - length(qs))));           // drop shadow
                o = Over(o, float4(map, Cov(r - d)));                                           // the map
                o = Over(o, float4(_CRim.rgb, _CRim.a * Cov(r - 0.5 * ui - d) * saturate(d - (r - 2.5 * ui) + 0.5)));   // white inner line
                o = Over(o, float4(_Ink.rgb, Cov(r + 4.0 * ui - d) * saturate(d - r + 0.5)));  // thick ink edge
                return float4(ToDisplay(o.rgb), o.a);
            }
            ENDHLSL
        }
    }
}
