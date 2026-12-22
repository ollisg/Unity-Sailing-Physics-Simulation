// Updates the persistent foam map (see GerstnerWaveController, "Persistent Foam").
// One pass over the map every frame:
//   new = old (shifted by wind drift / camera movement, whole texels only) * decay
//         + crest foam injected where the waves are currently breaking (and where the hull's own waves break)
// The foam the hull lays itself is in a finer map of its own (WakeFoam.shader).
// Runs only in Play mode. Lives in a Resources folder so it is included in builds.
Shader "Hidden/GerstnerFoamUpdate"
{
    Properties
    {
        _MainTex ("Previous foam map", 2D) = "black" {}
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            ZTest Always
            ZWrite Off
            Cull Off
            Blend Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #define MAX_WAVES 128

            TEXTURE2D(_MainTex);
            TEXTURE2D(_WaveTex);       // hull wave map (same texel grid): R = height, G = vertical speed
            float  _WaveFoamOn;
            float  _WaveFoamRate;      // foam added per update at a fully breaking hull wave
            float  _WaveFoamHeight;    // height (m) above which a hull wave starts to break
            float  _WaveFoamSlope;     // slope above which it breaks
            float  _WaveFoamLinear;    // 1: Linear hull wave model (B = the hull's pressure head): only crests break, not the
                                       // trough the hull itself sits in

            float4 _GerstnerWaveA[MAX_WAVES];
            float4 _GerstnerWaveB[MAX_WAVES];
            float  _WaveCount;

            float2 _MapOrigin;     // world XZ of the map's corner (texel 0,0)
            float  _MapSize;       // metres covered by the map
            float  _MapRes;        // texels per side
            float4 _Shift;         // xy: where each texel's old content sits, in texels (integer valued)
            float  _Decay;         // multiplier per update (exp(-dt / lifetime))
            float  _Inject;        // foam added per update where a crest is breaking
            float  _Threshold;
            float  _Softness;
            float  _KCut;          // waves with a larger k than this are too fine for the map

            // Seabed (globals set by Seabed), as in GerstnerWaterCommon.hlsl
            TEXTURE2D(_SeabedTex);
            SAMPLER(sampler_seabed_linear_clamp);
            float4 _SeabedParams;
            float4 _SeabedLook;
            // Share of their open-sea height the waves keep at world XZ p (1 in deep water): the significant height stays under
            // _WaveDepthCap's share of the depth. Same formula as GerstnerWaveController.DepthFactor, which the boat feels.
            float  _WaveDepthCap;     // global, GerstnerWaveController: breaking ratio / significant height (1/m), 0 = off
            float GerstnerDepthFactor(float2 p)
            {
                if (_SeabedLook.w < 0.5 || _WaveDepthCap <= 0.0) return 1.0;
                float2 rel = (p - _SeabedParams.xy) * _SeabedParams.zw;
                if (any(rel < 0.0) || any(rel > 1.0)) return 1.0;
                float n = _SeabedLook.z;
                float bottom = SAMPLE_TEXTURE2D_LOD(_SeabedTex, sampler_seabed_linear_clamp, (rel * (n - 1.0) + 0.5) / n, 0).r;
                float r = max(_SeabedLook.y - bottom, 0.0) * _WaveDepthCap;
                float over = max(r - 0.5, 0.0);
                return r >= 1.5 ? 1.0 : r - 0.5 * over * over;
            }

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings   { float4 positionCS : SV_POSITION; };

            Varyings vert(Attributes IN)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return o;
            }

            // Same crest measure as the water shader (1 - Jacobian, normalised), but waves finer than
            // the map can show are left out of the Jacobian (they would only alias). They still count
            // in the normalisation so the threshold keeps its meaning.
            float Crest(float2 p)
            {
                float jxx = 0, jzz = 0, jxz = 0;
                float maxCompression = 0;

                int count = (int)_WaveCount;
                [loop]
                for (int i = 0; i < count; i++)
                {
                    float4 a = _GerstnerWaveA[i];
                    float4 b = _GerstnerWaveB[i];
                    float2 d = a.xy;
                    float amp = a.z;
                    float k = a.w;
                    if (amp * k < 5e-4) continue;

                    float qka = b.x * k * amp;
                    maxCompression += qka;
                    if (k > _KCut) continue;

                    float s = sin(k * dot(d, p) + b.z);
                    float qks = qka * s;
                    jxx += qks * d.x * d.x;
                    jzz += qks * d.y * d.y;
                    jxz += qks * d.x * d.y;
                }

                float f = GerstnerDepthFactor(p);
                jxx *= f; jzz *= f; jxz *= f;
                float jacobian = (1.0 - jxx) * (1.0 - jzz) - jxz * jxz;
                return (1.0 - jacobian) / max(maxCompression, 1e-4);
            }

            float frag(Varyings IN) : SV_Target
            {
                // Pixel coordinates, used for both reading and writing, so any render-target
                // flip on Metal / Direct3D / OpenGL cancels out.
                int2 p = int2(IN.positionCS.xy);
                float2 wxz = _MapOrigin + IN.positionCS.xy * (_MapSize / _MapRes);

                int2 src = p + int2(_Shift.xy);
                float prev = 0;
                if (all(src >= 0) && all(src < (int)_MapRes))
                    prev = LOAD_TEXTURE2D(_MainTex, src).r;

                float crest = Crest(wxz);
                float inject = smoothstep(_Threshold, _Threshold + _Softness, crest) * _Inject;

                // foam on the hull's own waves: where they are high or steep
                if (_WaveFoamOn > 0.5)
                {
                    int2 mx = (int2)_MapRes - 1;
                    float hC = LOAD_TEXTURE2D(_WaveTex, p).r;
                    float hl = LOAD_TEXTURE2D(_WaveTex, clamp(p + int2(-1, 0), 0, mx)).r;
                    float hr = LOAD_TEXTURE2D(_WaveTex, clamp(p + int2(1, 0), 0, mx)).r;
                    float hd = LOAD_TEXTURE2D(_WaveTex, clamp(p + int2(0, -1), 0, mx)).r;
                    float hu = LOAD_TEXTURE2D(_WaveTex, clamp(p + int2(0, 1), 0, mx)).r;
                    float slope = length(float2(hr - hl, hu - hd)) * 0.5 * (_MapRes / _MapSize);
                    float steep = smoothstep(_WaveFoamSlope, _WaveFoamSlope * 2.0, slope);
                    if (_WaveFoamLinear > 0.5)
                    {
                        // a crest is above the calm level; the hull's own dip (under its head) is not a breaking wave
                        float head = LOAD_TEXTURE2D(_WaveTex, p).b;
                        steep *= smoothstep(0.0, _WaveFoamHeight * 0.5, hC) * (1.0 - smoothstep(0.002, 0.01, head));
                    }
                    float brk = max(smoothstep(_WaveFoamHeight, _WaveFoamHeight * 2.0, hC), steep);
                    inject += brk * _WaveFoamRate;
                }

                return saturate(prev * _Decay + inject);
            }
            ENDHLSL
        }
    }
}
