Shader "Custom/URP/BuoyGlow"
{
    // Soft additive halo for buoy lamps. Always faces the camera and keeps a roughly constant size
    // on screen: its world size is _Size plus _DistScale times the distance to the camera, so a lamp
    // stays visible from far away (bloom cannot do this, it only works on the few pixels the lamp covers).
    // Unit quad in, no texture needed. Lives in Resources so builds include it.
    Properties
    {
        [HDR] _Color ("Colour", Color) = (1, 1, 1, 1)
        _Size        ("Radius at the lamp (m)", Float) = 0.5
        _DistScale  ("Extra radius per metre of distance", Float) = 0.015
        _Falloff     ("Falloff (higher = tighter)", Float) = 3
        _Pull        ("Pull toward camera (m)", Float) = 0.3
        _NearFade    ("Dim when closer than (m)", Float) = 6
        _FadeRange   ("Gone at distance (m)", Float) = 300
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+10"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }

            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float  _Size;
                float  _DistScale;
                float  _Falloff;
                float  _Pull;
                float  _NearFade;
                float  _FadeRange;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings   { float4 positionCS : SV_POSITION; float2 q : TEXCOORD0; float dim : TEXCOORD1; };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 camPos = GetCameraPositionWS();
                float3 centre = TransformObjectToWorld(float3(0, 0, 0));
                float dist = distance(camPos, centre);
                float radius = _Size + dist * _DistScale;

                // Move the glow in front of the lamp mesh, or the lamp hides the middle of it
                centre += (camPos - centre) / max(dist, 0.001) * min(_Pull, dist);
                // Close up the halo is huge and blown out: dim it, but never to nothing
                float dim = lerp(0.25, 1.0, saturate(dist / max(_NearFade, 0.001)));
                // Gets dimmer the further away, gone at _FadeRange; then collapse the quad so it costs nothing
                float farFade = 1.0 - smoothstep(0.0, max(_FadeRange, 0.001), dist);
                OUT.dim = dim * farFade;
                if (farFade <= 0.0) radius = 0.0;

                // Quad is -0.5..0.5; q runs -1..1 across it
                float2 q = IN.positionOS.xy * 2.0;
                float3 right = UNITY_MATRIX_V[0].xyz;
                float3 up    = UNITY_MATRIX_V[1].xyz;
                float3 world = centre + (right * q.x + up * q.y) * radius;

                OUT.positionCS = TransformWorldToHClip(world);
                OUT.q = q;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float r2 = dot(IN.q, IN.q);
                float fall = saturate(1.0 - r2);
                // Bright core plus a wide soft skirt
                float glow = pow(fall, _Falloff) + 0.125 * pow(fall, 1.5);
                return half4(_Color.rgb * (glow * IN.dim), 1);
            }
            ENDHLSL
        }
    }
}
