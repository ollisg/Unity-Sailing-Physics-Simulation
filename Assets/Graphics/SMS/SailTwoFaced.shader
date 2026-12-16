// A sail with its own picture on each face, so that lettering reads the right way round from both sides (the sail is one
// sheet of triangles). Lit by the main light and the sky, with some light coming through from behind.
Shader "Sailing/Two Faced Sail"
{
    Properties
    {
        _StarboardMap ("Starboard face", 2D) = "white" {}
        _PortMap ("Port face", 2D) = "white" {}
        _Translucency ("Light through the cloth", Range(0, 1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_StarboardMap); SAMPLER(sampler_StarboardMap);
            TEXTURE2D(_PortMap); SAMPLER(sampler_PortMap);
            float _Translucency;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; float fog : TEXCOORD3; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                half3 albedo = front ? SAMPLE_TEXTURE2D(_StarboardMap, sampler_StarboardMap, i.uv).rgb
                                     : SAMPLE_TEXTURE2D(_PortMap, sampler_PortMap, i.uv).rgb;
                float3 n = normalize(i.normalWS) * (front ? 1.0 : -1.0);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float facing = dot(n, sun.direction);
                float direct = saturate(facing) + _Translucency * saturate(-facing);
                half3 colour = albedo * (SampleSH(n) + sun.color * direct * lerp(1.0, sun.shadowAttenuation, 0.7) * 0.85);
                return half4(MixFog(colour, i.fog), 1);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
