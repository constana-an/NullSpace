// Chapter 4 wash-room tap water (Props/SchoolTap.cs). Unlit, alpha blended, both faces.
// _Mode 0 = the falling stream (a thin cylinder, object y = along the fall): bright streaks run down it, the edge
//           (grazing view) is denser than the middle so it reads as a round rope of water;
// _Mode 1 = the ripple disc in the basin (object xz, radius 0.5): rings run outward and fade at the rim.
Shader "NullSpace/SHD_School_Water"
{
    Properties
    {
        _Color ("Water tint", Color) = (0.80, 0.90, 0.95, 0.45)
        _Highlight ("Streak colour", Color) = (1, 1, 1, 0.85)
        _Mode ("Mode (0 stream, 1 ripple)", Float) = 0
        _Speed ("Speed", Float) = 3.5
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Water"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _Highlight;
                float _Mode;
                float _Speed;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 posOS : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 viewWS : TEXCOORD2; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.posOS = input.positionOS.xyz;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.viewWS = GetWorldSpaceViewDir(p.positionWS);
                return o;
            }

            float Hash(float n) { return frac(sin(n) * 43758.5453); }

            half4 Frag(Varyings input) : SV_Target
            {
                float t = _Time.y * _Speed;
                if (_Mode < 0.5)
                {
                    float ang = atan2(input.posOS.z, input.posOS.x);
                    float lane = floor((ang + PI) / (2.0 * PI) * 7.0);
                    float y = input.posOS.y * 6.0 + t * (1.0 + 0.35 * Hash(lane));
                    // Keep the pulses continuous across the phase wrap. Average
                    // subpixel streams rather than showing single-frame white flecks.
                    float phase = abs(frac(y + Hash(lane + 3.1) + 0.65) - 0.5);
                    float footprint = fwidth(input.posOS.y) * 6.0;
                    float streak = lerp(1.0 - smoothstep(.045, .205, phase), .25, smoothstep(.08, .48, footprint));
                    half rim = 1.0h - saturate(abs(dot(normalize(input.normalWS), normalize(input.viewWS))));
                    half a = saturate(_Color.a + rim * 0.45h + streak * _Highlight.a * 0.6h);
                    half3 c = lerp(_Color.rgb, _Highlight.rgb, saturate(streak * 0.8h + rim * 0.3h));
                    return half4(c, a);
                }
                float r = length(input.posOS.xz) * 2.0;           // 0 centre .. 1 rim
                float cycles = r * 4.0 - t * 0.6;
                float pixel = fwidth(cycles);
                float dist = abs(frac(cycles + .62) - .5);
                float width = max(.125, pixel * .65);
                float band = (1.0 - smoothstep(0.0, width * 1.65, dist)) * (.125 / width);
                float ring = lerp(band, .103, smoothstep(.25, .65, pixel)) * saturate(1.0 - r);
                half a2 = saturate((ring * 0.9 + (1.0 - smoothstep(0.0, 0.25, r)) * 0.5) * _Highlight.a);
                return half4(_Highlight.rgb, a2 * step(r, 1.0));
            }
            ENDHLSL
        }
    }
}
