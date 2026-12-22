Shader "Custom/URP/LevelTreesFar"
{
    // The far trees of a level (Levels/LevelTrees.cs): upright cards turned to the camera with a picture of the tree
    // (made at start from the near mesh), all in one draw without a mesh: six vertices a tree, in runs of up to 64.
    // Fewer, slightly wider trees are drawn the farther they are. Lives in Resources so builds include it.
    Properties
    {
        [NoScaleOffset] _Cards ("Pictures of the trees", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Cards"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma editor_sync_compilation
            #include "LevelTrees.hlsl"

            struct V2F
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 local      : TEXCOORD1;                  // x -1 to 1 across the card, y 0 to 1 up it, z change to this step
                nointerpolation float3 color : TEXCOORD2;
                nointerpolation float2 toEye : TEXCOORD3;       // level direction to the camera
            };

            static const float2 Corners[6] = { float2(0, 0), float2(0, 1), float2(1, 1), float2(0, 0), float2(1, 1), float2(1, 0) };

            V2F vert(uint id : SV_VertexID)
            {
                V2F o = (V2F)0;
                o.positionCS = float4(0, 0, -1, 1);             // nothing drawn unless set below
                uint run = id / 384u, k = (id / 6u) % 64u;
                uint2 chunk = _Chunks[run];
                if (k >= chunk.y) return o;
                Tree t = _Trees[chunk.x + k];

                float2 toEye = _TreeEye.xz - t.pos.xz;
                float dist = max(length(toEye), 0.01);
                toEye /= dist;
                float appear = Step(dist, _TreeSteps.y);
                float left = clamp(_TreeThin.x / dist, _TreeThin.y, 1.0);            // the share of the trees drawn here
                // a tree about to be left out shrinks away, and so do the last ones before the end
                float size = saturate((left - t.rank) / (0.12 * left)) * saturate((_TreeSteps.w - dist) / (0.08 * _TreeSteps.w));
                if (left >= 1.0) size = 1.0;
                if (appear <= 0.0 || size <= 0.0) return o;

                float2 c = Corners[id % 6u];
                float4 shape = _Shapes[(uint)t.shape];
                float x = 2.0 * c.x - 1.0;
                float2 side = float2(toEye.y, -toEye.x);
                float wider = lerp(1.7, 1.0, left);                                  // makes up for the missing ones
                float3 p = t.pos;
                p.xz += side * (0.5 * x * shape.y * t.scale * wider * size);
                p.y += (c.y * shape.x - 0.25) * t.scale * size;
                o.positionCS = TransformWorldToHClip(p);

                float flip = frac(t.yaw * 7.31) < 0.5 ? c.x : 1.0 - c.x;
                o.uv = float2((t.shape + lerp(0.01, 0.99, flip)) / _TreeShapes, c.y);
                o.local = float3(x, c.y, appear);
                o.color = Tint(t.tint);
                o.toEye = toEye;
                return o;
            }

            half4 frag(V2F i) : SV_Target
            {
                clip(i.local.z - Dither(i.positionCS.xy) - 0.001);
                float4 tex = SAMPLE_TEXTURE2D(_Cards, sampler_Cards, i.uv);
                clip(Coverage(tex.a, i.uv, _Cards_TexelSize.zw) - 0.45);
                // lit as a round, upright crown
                float x = clamp(i.local.x * 1.3, -0.95, 0.95);
                float2 side = float2(i.toEye.y, -i.toEye.x);
                float2 level = side * x + i.toEye * sqrt(1.0 - x * x);
                float3 n = normalize(float3(level.x, 0.25 + 0.5 * i.local.y, level.y));
                return half4(Shade(tex.rgb * i.color, n, float3(i.toEye.x, 0.0, i.toEye.y), 1.0), 1.0);
            }
            ENDHLSL
        }
    }
}
