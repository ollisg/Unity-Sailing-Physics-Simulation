// Updates the persistent foam map (see GerstnerWaveController, "Persistent Foam").
// One pass over the map every frame:
//   new = old (shifted by wind drift / camera movement, whole texels only) * decay
//         + crest foam injected where the waves are currently breaking
// R = surface foam. G = air under the surface (Air Layer on): the hull's share of it rises and turns into surface foam
// with the rise time (_AirRise = 1 - exp(-dt / rise time)); it shows as pale water under the reflection.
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
            float  _AirOn;             // 1: the map has an air layer (G)
            float  _AirRise;           // share of the air that reaches the surface this update
            float  _AirShare;          // share of the hull's foam stamps that goes under the surface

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

            // foam laid down by objects (the hull): xy = world XZ, z = radius (m), w = foam per second
            #define MAX_SOURCES 128
            float4 _Sources[MAX_SOURCES];
            float  _SourceCount;
            float  _SourceDt;      // seconds since the last update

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

                float jacobian = (1.0 - jxx) * (1.0 - jzz) - jxz * jxz;
                return (1.0 - jacobian) / max(maxCompression, 1e-4);
            }

            float2 frag(Varyings IN) : SV_Target
            {
                // Pixel coordinates, used for both reading and writing, so any render-target
                // flip on Metal / Direct3D / OpenGL cancels out.
                int2 p = int2(IN.positionCS.xy);
                float2 wxz = _MapOrigin + IN.positionCS.xy * (_MapSize / _MapRes);

                int2 src = p + int2(_Shift.xy);
                float prev = 0, air = 0;
                if (all(src >= 0) && all(src < (int)_MapRes))
                {
                    float2 pa = LOAD_TEXTURE2D(_MainTex, src).rg;
                    prev = pa.x; air = pa.y * _AirOn;
                }

                float crest = Crest(wxz);
                float inject = smoothstep(_Threshold, _Threshold + _Softness, crest) * _Inject;

                float stamped = 0;
                int sc = (int)_SourceCount;
                [loop]
                for (int s = 0; s < sc; s++)
                {
                    float4 src = _Sources[s];
                    float d = distance(wxz, src.xy) / max(src.z, 1e-3);
                    float fall = saturate(1.0 - d);
                    stamped += src.w * fall * fall;
                }
                float share = _AirOn > 0.5 ? _AirShare : 0.0;
                inject += stamped * _SourceDt * (1.0 - share);
                float risen = air * _AirRise;                     // air that reached the surface: foam now
                air = air - risen + stamped * _SourceDt * share;
                inject += risen;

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

                return float2(saturate(prev * _Decay + inject), saturate(air));
            }
            ENDHLSL
        }
    }
}
