Shader "Custom/URP/LevelTrees"
{
    // The near and mid trees of a level (Levels/LevelTrees.cs): meshes (TreeModels), one instance per entry of _Visible,
    // placed from one list of trees on the graphics card. The far ones are LevelTreesFar.shader.
    // The steps from one to the next are dithered over a band of distance, so nothing pops.
    // Lit like the terrain: sun, sky light, no cloud shadow of its own. Lives in Resources so builds include it.
    Properties
    {
        [NoScaleOffset] _Leaves ("Leaves and bark", 2D) = "white" {}
    }

    HLSLINCLUDE
    #pragma target 4.5
    #include "LevelTrees.hlsl"

    struct MeshIn
    {
        float3 position : POSITION;
        float3 normal   : NORMAL;
        float2 uv       : TEXCOORD0;
        float4 color    : COLOR;
        uint   id       : SV_InstanceID;
    };

    struct MeshOut
    {
        float4 positionCS : SV_POSITION;
        float2 uv         : TEXCOORD0;
        float3 normal     : TEXCOORD1;
        float3 color      : TEXCOORD2;
        float3 world      : TEXCOORD3;
        nointerpolation float2 fade : TEXCOORD4;   // x change to this step, y change to the next
    };

    MeshOut PlaceMesh(MeshIn v)
    {
        MeshOut o;
        Tree t = _Trees[_Visible[(uint)_TreeFirst + v.id]];
        float3 p = t.pos + Turn(v.position * t.scale, t.yaw);
        float phase = _TreeEye.w + dot(t.pos.xz, float2(0.071, 0.053));
        p.xz += _TreeWind.xy * _TreeWind.z * v.color.a * (0.6 * sin(phase * 1.3) + 0.4 * sin(phase * 2.9 + v.position.y * 1.7));
        o.world = p;
        o.positionCS = TransformWorldToHClip(p);
        o.uv = v.uv;
        o.normal = Turn(v.normal, t.yaw);
        o.color = v.color.rgb * Tint(t.tint);
        float dist = distance(t.pos.xz, _TreeEye.xz);
        o.fade = _TreeLod < 0.5 ? float2(1.0, Step(dist, _TreeSteps.x)) : float2(Step(dist, _TreeSteps.x), Step(dist, _TreeSteps.y));
        return o;
    }

    void ClipSteps(float2 fade, float2 pixel)
    {
        float d = Dither(pixel);
        clip(min(fade.x - d - 0.001, d - fade.y + 0.001));
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        // 0: near and mid
        Pass
        {
            Name "Mesh"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex PlaceMesh
            #pragma fragment frag
            #pragma editor_sync_compilation

            half4 frag(MeshOut i) : SV_Target
            {
                ClipSteps(i.fade, i.positionCS.xy);
                float4 tex = SAMPLE_TEXTURE2D(_Leaves, sampler_Leaves, i.uv);
                float leaf = i.uv.x < 0.75 ? 1.0 : 0.0;
                clip(lerp(1.0, Coverage(tex.a, i.uv, _Leaves_TexelSize.zw), leaf) - 0.45);
                return half4(Shade(tex.rgb * i.color, normalize(i.normal), GetWorldSpaceNormalizeViewDir(i.world), leaf), 1.0);
            }
            ENDHLSL
        }

        // 1: their shadows
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            Cull Off
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma editor_sync_compilation
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;

            struct V2F { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            V2F vert(MeshIn v)
            {
                V2F o;
                MeshOut m = PlaceMesh(v);
                o.positionCS = TransformWorldToHClip(ApplyShadowBias(m.world, _LightDirection, _LightDirection));
                #if UNITY_REVERSED_Z
                o.positionCS.z = min(o.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                o.positionCS.z = max(o.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.uv = v.uv;
                return o;
            }

            half4 frag(V2F i) : SV_Target
            {
                float a = SAMPLE_TEXTURE2D(_Leaves, sampler_Leaves, i.uv).a;
                clip((i.uv.x < 0.75 ? a : 1.0) - 0.4);
                return 0;
            }
            ENDHLSL
        }

        // 2: a tree's picture for the far cards: its colours without light, from the side
        Pass
        {
            Name "Picture"
            Tags { "LightMode" = "TreePicture" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma editor_sync_compilation
            float4x4 _PictureVP;

            struct V2F { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 color : TEXCOORD1; };

            V2F vert(MeshIn v)
            {
                V2F o;
                o.positionCS = mul(_PictureVP, float4(v.position, 1.0));
                o.uv = v.uv;
                o.color = v.color.rgb;
                return o;
            }

            half4 frag(V2F i) : SV_Target
            {
                float4 tex = SAMPLE_TEXTURE2D(_Leaves, sampler_Leaves, i.uv);
                clip((i.uv.x < 0.75 ? tex.a : 1.0) - 0.45);
                return half4(tex.rgb * i.color, 1.0);
            }
            ENDHLSL
        }
    }
}
