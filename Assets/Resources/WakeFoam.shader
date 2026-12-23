// The fine map of the foam that boats lay on the water (see Simulation/Environment/WakeFoamMap.cs).
// R = fresh foam (gone in seconds), G = old foam (the lacy web that lasts), B = the smooth water of the wake,
// A = the height of the small waves shown right now.
// Pass 0 fades last update's map (shifted by whole texels as the map follows the camera, and moved with the whirls where there
// are any), pass 1 adds the new stamps, drawing only the texels they cover, pass 2 draws the whirls' water speed on its own map. Lives in a Resources folder so it is included in builds.
Shader "Hidden/WakeFoam"
{
    Properties { _MainTex ("Previous map", 2D) = "black" {} }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZTest Always
        ZWrite Off
        Cull Off

        Pass
        {
            Name "Fade"
            Blend Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_wake_linear_clamp);
            TEXTURE2D(_WakeFlow);
            float  _FlowStep;  // seconds per update / texel size (0 = no whirls)
            float  _MapRes;
            float4 _Shift;    // xy: where each texel's old content sits, in texels (integer valued)
            float4 _Decay;    // multiplier per update for each channel

            float4 vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }

            // Catmull-Rom in five reads (Jimenez): keeps the foam's edges over hundreds of small moves, where plain
            // bilinear reading would smear them
            float4 Sharp(float2 at)
            {
                float2 c = floor(at - 0.5) + 0.5, f = at - c;
                float2 w0 = f * (-0.5 + f * (1.0 - 0.5 * f)), w1 = 1.0 + f * f * (-2.5 + 1.5 * f);
                float2 w2 = f * (0.5 + f * (2.0 - 1.5 * f)), w3 = f * f * (-0.5 + 0.5 * f);
                float2 w12 = w1 + w2, p12 = (c + w2 / w12) / _MapRes, p0 = (c - 1.0) / _MapRes, p3 = (c + 2.0) / _MapRes;
                float4 s = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_wake_linear_clamp, p12, 0) * (w12.x * w12.y);
                float k = w12.x * w12.y;
                s += SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_wake_linear_clamp, float2(p12.x, p0.y), 0) * (w12.x * w0.y); k += w12.x * w0.y;
                s += SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_wake_linear_clamp, float2(p0.x, p12.y), 0) * (w0.x * w12.y); k += w0.x * w12.y;
                s += SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_wake_linear_clamp, float2(p3.x, p12.y), 0) * (w3.x * w12.y); k += w3.x * w12.y;
                s += SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_wake_linear_clamp, float2(p12.x, p3.y), 0) * (w12.x * w3.y); k += w12.x * w3.y;
                return max(s / k, 0.0);
            }

            float4 frag(float4 positionCS : SV_POSITION) : SV_Target
            {
                int2 src = int2(positionCS.xy) + int2(_Shift.xy);
                if (any(src < 0) || any(src >= (int)_MapRes)) return 0;
                float4 prev;
                float2 flow = _FlowStep > 0.0 ? SAMPLE_TEXTURE2D_LOD(_WakeFlow, sampler_wake_linear_clamp, positionCS.xy / _MapRes, 0).xy : 0.0;
                if (dot(flow, flow) < 1e-5) prev = LOAD_TEXTURE2D(_MainTex, src);      // still water keeps its texels untouched
                else prev = Sharp(positionCS.xy + _Shift.xy - flow * _FlowStep);        // where this water was an update ago
                // capped so a boat lying still does not store up minutes of foam; the small step lets it end at zero
                return max(min(prev, 1.3) * _Decay - 0.0001, 0.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Stamp"
            Blend One One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float2 _MapOrigin;   // world XZ of the map's corner
            float  _MapSize;     // metres covered

            struct Attributes { float3 positionOS : POSITION; float4 uv : TEXCOORD0; float4 add : TEXCOORD1; };
            struct Varyings   { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float4 add : TEXCOORD1; };

            Varyings vert(Attributes IN)
            {
                Varyings o;
                // positionOS.xy is the corner's world X and Z
                float2 ndc = (IN.positionOS.xy - _MapOrigin) / _MapSize * 2.0 - 1.0;
                #if UNITY_UV_STARTS_AT_TOP
                ndc.y = -ndc.y;
                #endif
                o.positionCS = float4(ndc, 0.5, 1);
                o.uv = IN.uv.xy;
                o.add = IN.add;
                return o;
            }

            float4 frag(Varyings IN) : SV_Target
            {
                float fall = saturate(1.0 - dot(IN.uv, IN.uv));
                return IN.add * fall * fall;
            }
            ENDHLSL
        }

        Pass
        {
            Name "Whirls"
            Blend One One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float2 _MapOrigin;   // world XZ of the map's corner
            float  _MapSize;     // metres covered

            struct Attributes { float3 positionOS : POSITION; float4 uv : TEXCOORD0; float4 add : TEXCOORD1; };
            struct Varyings   { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float4 add : TEXCOORD1; };

            Varyings vert(Attributes IN)
            {
                Varyings o;
                // positionOS.xy is the corner's world X and Z
                float2 ndc = (IN.positionOS.xy - _MapOrigin) / _MapSize * 2.0 - 1.0;
                #if UNITY_UV_STARTS_AT_TOP
                ndc.y = -ndc.y;
                #endif
                o.positionCS = float4(ndc, 0.5, 1);
                o.uv = IN.uv.xy;
                o.add = IN.add;
                return o;
            }

            float4 frag(Varyings IN) : SV_Target
            {
                // uv in radii of the whirl
                float r2 = dot(IN.uv, IN.uv);
                float speed = IN.add.x * exp(0.5 * (1.0 - r2)) * saturate(9.0 - r2);
                return float4(float2(-IN.uv.y, IN.uv.x) * speed, 0, 0);
            }
            ENDHLSL
        }
    }
}
