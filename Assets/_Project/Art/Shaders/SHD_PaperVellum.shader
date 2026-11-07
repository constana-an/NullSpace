// NULL SPACE — SHD_PaperVellum (chapter 3 "Paper_v1", ArtBible §16). Hand-written URP HLSL, transparent.
// Tracing paper / vellum for membranes: a translucent sheet whose edges glow (fresnel + a frame-edge band in object
// space), optionally with an ink dot-dash pattern (offline / unpowered). States are separate materials:
//   connected = bright, warm-white glowing vellum (_Glow high, _Alpha mid);
//   offline   = dim grey vellum, _Dash on (charcoal dot-dash diagonals), no glow;
// (sealed is an opaque flat grey SHD_PaperFacet slab, not this shader).
// The membrane mesh carries its sheet coordinates (PaperPartRenderer): uv0 = position in the sheet's plane (m, centred),
// uv1 = the sheet's half size (m), so the edge glow and the ink pattern are physical whatever the wall's orientation.
Shader "NullSpace/SHD_PaperVellum"
{
    Properties
    {
        _BaseColor ("Sheet colour", Color) = (0.93, 0.95, 1, 1)
        _Alpha ("Sheet opacity", Range(0, 1)) = 0.55
        _GlowColor ("Glow colour", Color) = (0.86, 0.93, 1, 1)
        _Glow ("Glow strength", Range(0, 4)) = 1.6
        _EdgeWidth ("Edge glow width (m)", Range(0, 0.5)) = 0.12
        _Rim ("Fresnel rim", Range(0, 2)) = 0.6
        _DashColor ("Ink colour", Color) = (0.22, 0.23, 0.25, 1)
        _Dash ("Dot-dash ink (0/1)", Range(0, 1)) = 0
        _DashSpacing ("Ink line spacing (m)", Float) = 0.28
        _DashWidth ("Ink line width (m)", Float) = 0.025
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "ForwardVellum"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Alpha;
                half4 _GlowColor;
                half _Glow;
                float _EdgeWidth;
                half _Rim;
                half4 _DashColor;
                half _Dash;
                float _DashSpacing;
                float _DashWidth;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 sheet : TEXCOORD0;
                float2 halfSize : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 sheet : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                o.sheet = float4(input.sheet, input.halfSize);
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float2 p = input.sheet.xy, h = max(input.sheet.zw, 1e-3);
                float2 d = h - abs(p);
                half edgeGlow = 1.0 - smoothstep(0.0, max(_EdgeWidth, 1e-3), min(d.x, d.y));

                float3 v = normalize(GetCameraPositionWS() - input.positionWS);
                half rim = pow(1.0 - saturate(abs(dot(normalize(input.normalWS), v))), 2.0) * _Rim;

                half3 color = _BaseColor.rgb + _GlowColor.rgb * (_Glow * (0.35 + 0.65 * edgeGlow) + rim);
                half alpha = saturate(_Alpha + edgeGlow * 0.35 + rim * 0.3);

                // Offline: charcoal dot-dash diagonals (in the sheet's plane: x and y of the largest face).
                float ln = abs(frac((p.x + p.y) / _DashSpacing) - 0.5) * _DashSpacing;
                float dash = frac((p.x - p.y) / 0.36);
                float dotdash = step(dash, 0.55) + step(0.72, dash) * step(dash, 0.8);
                half ink = (1.0 - smoothstep(_DashWidth * 0.5, _DashWidth, ln)) * saturate(dotdash) * _Dash;
                color = lerp(color, _DashColor.rgb, ink);
                alpha = max(alpha, ink);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
