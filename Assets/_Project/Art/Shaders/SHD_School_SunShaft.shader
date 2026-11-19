// Chapter 4 lobby: afternoon sun through the high windows (Rendering/SchoolLobbySun.cs fades _Intensity in when the
// lobby sensor lights). Additive, soft-edged quads: the shafts (crossed slabs from the window to the floor, dust drifting
// slowly in them) and the light pools on the floor. TEXCOORD0 = 0..1 across (x) and along (y) the quad; COLOR.rgb tint,
// COLOR.a = strength (shafts fade toward the floor). Presentation only, no depth write.
Shader "NullSpace/SHD_School_SunShaft"
{
    Properties
    {
        _Color ("Sun colour", Color) = (1.0, 0.86, 0.62, 1)
        _Intensity ("Intensity (0 = off)", Range(0, 2)) = 0
        _Edge ("Soft edge (fraction)", Range(0.01, 0.5)) = 0.18
        _Dust ("Dust in the shaft", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "SchoolSunShaft"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            Offset -1, -1
            Blend One One

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Intensity;
                half _Edge;
                half _Dust;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                half facing : TEXCOORD3;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise2(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), u.x), lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), u.x), u.y);
            }

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = input.uv;
                o.color = input.color;
                float3 n = normalize(TransformObjectToWorldNormal(input.normalOS));
                float3 v = normalize(_WorldSpaceCameraPos - o.positionWS);
                o.facing = (half)abs(dot(n, v));
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 e = smoothstep(0.0, _Edge, input.uv) * smoothstep(0.0, _Edge, 1.0 - input.uv);
                half a = e.x * e.y * input.color.a * _Intensity;
                // a slab seen edge-on would show as a hard bright line: fade it out
                a *= smoothstep(0.05, 0.45, input.facing);
                float3 p = input.positionWS;
                float dust = Noise2(p.xz * 3.0 + p.y * 2.0 + _Time.y * float2(0.05, 0.03)) * Noise2(p.zy * 7.0 - _Time.y * 0.04);
                a *= 1.0 + _Dust * (dust * 2.0 - 0.5);
                return half4(_Color.rgb * input.color.rgb * a, 0);
            }
            ENDHLSL
        }
    }
}
