// The fine map of the foam that boats lay on the water (see Simulation/Environment/WakeFoamMap.cs).
// R = fresh foam (gone in seconds), G = old foam (the lacy web that lasts), B = the smooth water of the wake.
// Pass 0 fades last update's map (shifted by whole texels as the map follows the camera), pass 1 adds the new stamps,
// drawing only the texels they cover. Lives in a Resources folder so it is included in builds.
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
            float  _MapRes;
            float4 _Shift;    // xy: where each texel's old content sits, in texels (integer valued)
            float4 _Decay;    // multiplier per update for R, G, B

            float4 vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }

            float4 frag(float4 positionCS : SV_POSITION) : SV_Target
            {
                int2 src = int2(positionCS.xy) + int2(_Shift.xy);
                if (any(src < 0) || any(src >= (int)_MapRes)) return 0;
                float3 prev = LOAD_TEXTURE2D(_MainTex, src).rgb;
                // capped so a boat lying still does not store up minutes of foam; the small step lets it end at zero
                prev = max(min(prev, 1.3) * _Decay.rgb - 0.0001, 0.0);
                return float4(prev, 0);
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
            struct Varyings   { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 add : TEXCOORD1; };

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
                o.add = IN.add.rgb;
                return o;
            }

            float4 frag(Varyings IN) : SV_Target
            {
                float fall = saturate(1.0 - dot(IN.uv, IN.uv));
                return float4(IN.add * fall * fall, 0);
            }
            ENDHLSL
        }
    }
}
