// Chapter 5 look pass 2 (c5-look2, 2026-11-29; user batch 2 item 5): a very faint dust in one W2 skylight's sunbeam,
// readable only from close by and from the side (the high terrace), never from the floor. The mesh (BoulleeLook2Style)
// is N motes, each a quad of four vertices sharing its centre; uv = the corner, uv2 = (phase, size). The vertex shader
// turns each into a camera-facing speck a few millimetres across that drifts slowly; it fades out beyond _Near metres
// and towards the beam's ends, and twinkles as it turns in the light. Additive, no depth write, no shadows.
// Hand-written HLSL (project rule: no Shader Graph).
Shader "NullSpace/SHD_Boullee_SunDust"
{
    Properties
    {
        _Colour ("Mote colour (linear, x strength)", Color) = (1.0, 0.92, 0.78, 1)
        _Strength ("Strength", Range(0, 2)) = 0.35
        _Near ("Fully visible within (m)", Float) = 3.5
        _Far ("Gone beyond (m)", Float) = 9
        _Drift ("Drift (m)", Float) = 0.12
        _Visible ("Visible (day 1, night 0)", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+5" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Colour;
                half _Strength, _Visible;
                float _Near, _Far, _Drift;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half fade : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float ph = input.uv2.x, sz = input.uv2.y;
                float t = _Time.y * 0.07;
                float3 c = TransformObjectToWorld(input.positionOS.xyz);
                c += _Drift * float3(sin(t + ph * 6.28), sin(t * 0.7 + ph * 17.0) * 0.6, cos(t * 0.9 + ph * 11.0));
                float3 toCam = _WorldSpaceCameraPos - c;
                float dist = length(toCam);
                float3 f = toCam / max(dist, 1e-3);
                float3 r = normalize(cross(float3(0, 1, 0), f) + float3(1e-4, 0, 0));
                float3 u = cross(f, r);
                float2 k = input.uv * 2.0 - 1.0;
                float3 p = c + (r * k.x + u * k.y) * sz;
                o.positionCS = TransformWorldToHClip(p);
                o.uv = k;
                float twinkle = 0.55 + 0.45 * sin(_Time.y * (0.6 + ph) + ph * 40.0);
                o.fade = (half)(saturate((_Far - dist) / max(_Far - _Near, 1e-3)) * twinkle * _Visible);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half d = (half)dot(input.uv, input.uv);
                half m = saturate(1.0h - d) * input.fade * _Strength;
                return half4(_Colour.rgb * m, 0);
            }
            ENDHLSL
        }
    }
}
