// Chapter 5 Boullée gameplay light beam (C5M P2, Playtest_Ch5_ExpertReview_v1 §2: "the translucent pink prism reads as a
// UI marker, not sunlight"). Replaces SHD_LightBeam's flat peach box on LightBeamSystem's renderers in Boullee levels
// (Rendering/BoulleeBeamTime swaps the material per renderer; the gameplay mesh, its 0.3 m size and the beam path are
// unchanged). Prism (_Spot 0): a thin shaft: the view ray's closest distance to the beam's axis (object +Z through the
// object origin) gives a soft core of _CoreRadius metres with a faint halo, so it reads as a narrow ray from any side
// (no box edges, no doubled faces). Spot (_Spot 1): the landing spot (on the sensor): a small hot centre and a soft
// pool. Colour from _BaseColor (rgb; a = strength): day warm white, night moon white (BoulleeBeamTime).
// Additive, no depth write. Hand-written HLSL (project rule: no Shader Graph).
Shader "NullSpace/SHD_Boullee_GameplayBeam"
{
    Properties
    {
        _BaseColor ("Tint (rgb), strength (a)", Color) = (1, 0.94, 0.84, 1)
        _CoreRadius ("Core radius (m)", Float) = 0.035
        _Halo ("Halo strength (x core)", Float) = 0.18
        _HaloRadius ("Halo radius (m)", Float) = 0.12
        _Spot ("1 = landing spot quad", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _CoreRadius;
                float _Halo;
                float _HaloRadius;
                float _Spot;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = input.uv;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                if (_Spot > 0.5)
                {
                    // the landing spot: the quad is 0.38 m; a hot centre (~4 cm) and a soft pool
                    float r = length(input.uv - 0.5) * 2.0;
                    half core = (half)exp(-r * r * 60.0);
                    half pool = (half)(exp(-r * r * 6.0) * 0.35);
                    return half4(_BaseColor.rgb, _BaseColor.a * saturate(core + pool));
                }
                // the prism: distance between the view ray and the beam axis (skew lines)
                float3 c = _WorldSpaceCameraPos;
                float3 v = normalize(input.positionWS - c);
                float3 p0 = TransformObjectToWorld(float3(0, 0, 0));
                float3 a = normalize(TransformObjectToWorldDir(float3(0, 0, 1)));
                float3 n = cross(a, v);
                float ln = length(n);
                float d = ln > 1e-4 ? abs(dot(p0 - c, n)) / ln : length(cross(p0 - c, a));
                float x = d / max(_CoreRadius, 1e-4);
                float h = d / max(_HaloRadius, 1e-4);
                half k = (half)(exp(-x * x * 2.0) + _Halo * exp(-h * h * 2.0));
                // each face is crossed twice by most view rays (front and back of the open prism): halve the strength
                half ends = (half)(smoothstep(0.0, 0.04, input.uv.y) * smoothstep(0.0, 0.04, 1.0 - input.uv.y));
                return half4(_BaseColor.rgb, _BaseColor.a * 0.5h * k * ends);
            }
            ENDHLSL
        }
    }
}
