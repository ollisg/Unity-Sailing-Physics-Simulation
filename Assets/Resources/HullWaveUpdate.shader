// Height-field wave simulation for the waves the hull makes (see GerstnerWaveController, "Hull Waves").
// Map layout: R = water height (m), G = vertical speed, B = pressure head of the hull (m, Linear model), A = water depth (m,
// Linear model; 1000 = deep or no seabed).
// Pass 0 moves the map when the camera has moved (whole texels).
// Pass 1 is one step of the Simple model (before 2026-12-16): damped wave equation at one speed + pushes from the hull.
//        G holds the speed times the step.
// Pass 2 (Linear model) writes the hull's pressure head (B) and the water depth (A) for this step.
// Pass 3 (Linear model) is one step of the linear free-surface equation under that head:
//        d²η/dt² = -ω²(k)·(η + head),  ω² = g k tanh(k h)
//        with ω² from a sum of Laplacians at seven hop lengths (weights fitted in tools/fit_hull_wave_stencil.py).
//        G holds the vertical speed in m/s.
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
        float4 _Sources[MAX_WSOURCES]; // Simple: xy = world XZ, z = radius (m), w = push (m/s^2). Linear: w = volume (m³)
        float  _SourceCount;

        // Linear model
        #define HOPS 7
        float  _Hop[HOPS];     // hop length (texels)
        float  _W[HOPS];       // weight w_m * g / dx (1/s²)
        float  _KM[HOPS];      // representative wavenumber of each hop (1/m), for the depth factor tanh(k h)
        float  _Parity;        // 0: axis neighbours (4/3 weight), 1: diagonal neighbours (2/3 weight)
        float  _UseDepth;      // 1: the seabed slows the waves
        float  _MinRadius;     // smallest head blob (m): 1.5 texels, so the map can resolve it
        float  _ShallowDamp;   // extra damping per step in water a few centimetres deep (a beach absorbs, chosen)

        // Seabed (globals set by Seabed; all zero without one), as in GerstnerWaterCommon.hlsl
        TEXTURE2D(_SeabedTex);
        SAMPLER(sampler_seabed_linear_clamp);
        float4 _SeabedParams;
        float4 _SeabedLook;

        struct Attributes { float4 positionOS : POSITION; };
        struct Varyings   { float4 positionCS : SV_POSITION; };

        Varyings vert(Attributes IN)
        {
            Varyings o;
            o.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
            return o;
        }

        float4 Ld4(int2 q)
        {
            if (any(q < 0) || any(q >= (int)_MapRes)) return float4(0, 0, 0, 1000);
            return LOAD_TEXTURE2D(_MainTex, q);
        }
        float2 Ld(int2 q) { return Ld4(q).rg; }

        float SeabedDepth(float2 p)
        {
            if (_UseDepth < 0.5 || _SeabedLook.w < 0.5) return 1000.0;
            float2 rel = (p - _SeabedParams.xy) * _SeabedParams.zw;
            if (any(rel < 0.0) || any(rel > 1.0)) return 1000.0;
            float n = _SeabedLook.z;
            float bottom = SAMPLE_TEXTURE2D_LOD(_SeabedTex, sampler_seabed_linear_clamp, (rel * (n - 1.0) + 0.5) / n, 0).r;
            return _SeabedLook.y - bottom;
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
                return Ld4(p + int2(_Shift.xy));
            }
            ENDHLSL
        }

        Pass // 1: one step of the Simple model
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

        Pass // 2: Linear model, the hull's pressure head and the water depth
        {
            ZTest Always ZWrite Off Cull Off Blend Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment fragHead
            float4 fragHead(Varyings IN) : SV_Target
            {
                int2 p = int2(IN.positionCS.xy);
                float4 c = Ld4(p);
                float2 wxz = _MapOrigin + IN.positionCS.xy * (_MapSize / _MapRes);
                // Each blob is a round Gaussian holding its station's volume: head = V / (π r²) · exp(-d² / r²).
                float head = 0;
                int sc = (int)_SourceCount;
                [loop]
                for (int s = 0; s < sc; s++)
                {
                    float4 q = _Sources[s];
                    float r = max(q.z, _MinRadius);
                    float2 d = wxz - q.xy;
                    float u = dot(d, d) / (r * r);
                    if (u < 9.0) head += q.w / (PI * r * r) * exp(-u);
                }
                return float4(c.rg, head, SeabedDepth(wxz));
            }
            ENDHLSL
        }

        Pass // 3: Linear model, one step
        {
            ZTest Always ZWrite Off Cull Off Blend Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment fragLinear

            // η + head of a neighbour; a dry neighbour is a wall (it gives back the centre's value)
            float Nb(int2 q, float centre)
            {
                float4 t = Ld4(q);
                return t.a > 0.03 ? t.r + t.b : centre;
            }

            float4 fragLinear(Varyings IN) : SV_Target
            {
                int2 p = int2(IN.positionCS.xy);
                float4 c = Ld4(p);
                float depth = c.a;
                if (depth <= 0.03) return float4(0, 0, c.b, depth);    // dry land: no water to move
                float s0 = c.r + c.b;

                // Σ_m w_m tanh(k_m h) Lap_m(η + head), alternating the two halves of each 9-point stencil between steps
                float acc = 0;
                bool diag = _Parity > 0.5;
                [unroll]
                for (int m = 0; m < HOPS; m++)
                {
                    int L = (int)_Hop[m];
                    float sum;
                    if (!diag)
                        sum = (Nb(p + int2(L, 0), s0) + Nb(p - int2(L, 0), s0) + Nb(p + int2(0, L), s0) + Nb(p - int2(0, L), s0)
                               - 4.0 * s0) * (4.0 / 3.0) / (L * L);
                    else
                        sum = (Nb(p + int2(L, L), s0) + Nb(p - int2(L, L), s0) + Nb(p + int2(L, -L), s0) + Nb(p + int2(-L, L), s0)
                               - 4.0 * s0) * (2.0 / 3.0) / (2.0 * L * L);
                    // tanh's argument stays below 10 (tanh 10 = 1 in single precision): Metal works tanh out from e^{2x},
                    // which overflows to ∞/∞ = NaN for large x, and a NaN spreads over the whole map
                    acc += _W[m] * tanh(min(_KM[m] * depth, 10.0)) * sum;
                }

                // semi-implicit Euler: speed first, then height with the new speed
                float shallow = 1.0 - smoothstep(0.05, 0.4, depth);
                float v = (c.g + _StepDt * acc) * _VDamp * (1.0 - _ShallowDamp * shallow);
                float h = c.r + _StepDt * v;
                if (isnan(h) || isnan(v)) { h = 0; v = 0; }      // never let one bad texel take over the map

                // soak the waves up near the border so they don't bounce back into the view
                float2 e = min(IN.positionCS.xy, _MapRes - IN.positionCS.xy);
                float sponge = saturate(min(e.x, e.y) / (_MapRes * 0.1));
                float keep = lerp(0.9, 1.0, sponge);
                h *= keep; v *= keep;

                return float4(clamp(h, -0.6, 0.6), clamp(v, -8.0, 8.0), c.b, depth);
            }
            ENDHLSL
        }
    }
}
