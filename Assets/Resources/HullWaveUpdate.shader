// Height-field wave simulation for the waves the hull makes (see GerstnerWaveController, "Hull Waves").
// Map layout (RG half float): R = water height (m), G = vertical speed (m/s).
// Pass 0 moves the map when the camera has moved (whole texels).
// Pass 1 is one simulation step: damped wave equation + pushes from the hull.
Shader "Hidden/HullWaveUpdate"
{
    Properties { _MainTex ("Previous wave map", 2D) = "black" {} }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_MainTex);
        float4 _Shift;         // xy: where each texel's old content sits, in texels
        float2 _MapOrigin;     // world XZ of the corner of the map
        float  _MapSize;       // metres
        float  _MapRes;        // texels per side
        float  _K;             // (c * dt / dx)^2
        float  _B;             // (restoring frequency * dt)^2: pulls the water back to flat
        float  _VDamp;         // velocity damping per step
        float  _HDamp;         // height damping per step
        float  _StepDt;
        #define MAX_WSOURCES 128
        float4 _Sources[MAX_WSOURCES]; // xy = world XZ, z = radius (m), w = push (m/s^2)
        float  _SourceCount;

        struct Attributes { float4 positionOS : POSITION; };
        struct Varyings   { float4 positionCS : SV_POSITION; };

        Varyings vert(Attributes IN)
        {
            Varyings o;
            o.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
            return o;
        }

        float2 Ld(int2 q)
        {
            if (any(q < 0) || any(q >= (int)_MapRes)) return float2(0, 0);
            return LOAD_TEXTURE2D(_MainTex, q).rg;
        }
        ENDHLSL

        Pass // 0: shift
        {
            ZTest Always ZWrite Off Cull Off Blend Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment fragShift
            float4 fragShift(Varyings IN) : SV_Target
            {
                int2 p = int2(IN.positionCS.xy);
                return float4(Ld(p + int2(_Shift.xy)), 0, 0);
            }
            ENDHLSL
        }

        Pass // 1: one simulation step
        {
            ZTest Always ZWrite Off Cull Off Blend Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment fragStep
            float4 fragStep(Varyings IN) : SV_Target
            {
                int2 p = int2(IN.positionCS.xy);
                float2 hv = Ld(p);
                float lap = Ld(p + int2(-1, 0)).x + Ld(p + int2(1, 0)).x
                          + Ld(p + int2(0, -1)).x + Ld(p + int2(0, 1)).x - 4.0 * hv.x;
                float v = (hv.y + _K * lap - _B * hv.x) * _VDamp;

                float2 wxz = _MapOrigin + IN.positionCS.xy * (_MapSize / _MapRes);
                int sc = (int)_SourceCount;
                [loop]
                for (int s = 0; s < sc; s++)
                {
                    float4 q = _Sources[s];
                    float d = distance(wxz, q.xy) / max(q.z, 1e-3);
                    float fall = saturate(1.0 - d);
                    v += q.w * fall * fall * _StepDt;
                }

                float h = (hv.x + v) * _HDamp;

                // soak the waves up near the border so they don't bounce back into the view
                float2 e = min(IN.positionCS.xy, _MapRes - IN.positionCS.xy);
                float sponge = saturate(min(e.x, e.y) / (_MapRes * 0.1));
                float keep = lerp(0.8, 1.0, sponge);
                h *= keep; v *= keep;

                return float4(clamp(h, -0.6, 0.6), clamp(v, -8.0, 8.0), 0, 0);
            }
            ENDHLSL
        }
    }
}
