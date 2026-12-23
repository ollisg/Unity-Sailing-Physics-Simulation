// The gulls (Environment/Gulls.cs): one mesh, one instance per bird, placed, banked and flapped here.
// A wing is two stiff parts, the arm and the hand, that turn up and down one after the other; sitting, they fold back along the body.
Shader "Sailing/Gull"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Gull"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma editor_sync_compilation
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Gull { float3 at; float yaw, pitch, bank, phase, flap, fold, size, pad0, pad1; };
            StructuredBuffer<Gull> _Gulls;

            struct In  { float3 p : POSITION; float3 n : NORMAL; float4 c : COLOR; float2 uv : TEXCOORD0; uint id : SV_InstanceID; };
            struct Out { float4 cs : SV_POSITION; float3 n : TEXCOORD0; float4 c : TEXCOORD1; float3 ws : TEXCOORD2; };

            float2 Rot(float2 v, float a) { float s, c; sincos(a, s, c); return float2(c * v.x - s * v.y, s * v.x + c * v.y); }

            Out vert(In v)
            {
                Gull g = _Gulls[v.id];
                float3 p = v.p, n = v.n;
                float s = abs(v.uv.x), side = v.uv.x < 0.0 ? -1.0 : 1.0;
                if (s > 0.0)
                {
                    float beat = sin(g.phase), late = sin(g.phase - 1.1);
                    float arm = lerp(0.12, 0.10 + 0.55 * beat, g.flap), hand = lerp(-0.16, -0.12 + 0.45 * late, g.flap);
                    float inner = min(s, 0.45) * 0.5, outer = max(s - 0.45, 0.0) * 0.5;
                    float2 xy = Rot(float2(inner, 0.0), arm) + Rot(float2(outer, 0.0), arm + hand);
                    float3 spread = float3(side * xy.x, p.y + xy.y, p.z);
                    float2 nn = Rot(float2(side * n.x, n.y), s > 0.45 ? arm + hand : arm);
                    // folded: against the body, tips crossing over the tail
                    float3 folded = float3(side * (0.050 - 0.030 * s), 0.036 - 0.014 * v.uv.y - 0.010 * s, 0.075 - 0.30 * s - 0.05 * v.uv.y);
                    p = lerp(spread, folded, g.fold);
                    n = normalize(lerp(float3(side * nn.x, nn.y, n.z), float3(side * 0.8, 0.6, 0.0), g.fold));
                }
                else p.y += -0.012 * g.flap * sin(g.phase) * (1.0 - g.fold);      // the body answers the beat
                p *= g.size;
                p.xy = Rot(p.xy, -g.bank); n.xy = Rot(n.xy, -g.bank);
                p.zy = Rot(p.zy, g.pitch); n.zy = Rot(n.zy, g.pitch);
                p.zx = Rot(p.zx, g.yaw);   n.zx = Rot(n.zx, g.yaw);
                Out o;
                o.ws = p + g.at;
                o.cs = TransformWorldToHClip(o.ws);
                o.n = n; o.c = v.c;
                return o;
            }

            half4 frag(Out i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 n = normalize(i.n), eye = GetWorldSpaceNormalizeViewDir(i.ws);
                if (dot(n, eye) < 0.0) n = -n;
                Light sun = GetMainLight();
                float d = dot(n, sun.direction);
                float through = saturate(-d) * 0.35;                 // sunlight shows through the feathers
                half3 col = i.c.rgb * (sun.color * (saturate(d) * 0.75 + through) + SampleSH(n));
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
