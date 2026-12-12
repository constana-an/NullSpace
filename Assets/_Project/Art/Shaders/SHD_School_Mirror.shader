// Chapter 4 washroom mirror (T5): a planar reflection. NullSpace.Rendering.PlanarMirror renders the room from the
// mirrored eye into _ReflectionTex with a proper (non-mirrored) camera, so the texture is the reflection flipped left
// to right; this pass samples it at the pane's own screen position with x flipped back. A slight silvering tint, a
// faint darkening toward grazing angles and one soft diagonal sheen keep it reading as a mirror, not a window.
// Without a reflection yet (_ReflectionOn = 0: not rendered this session, or in an edit-mode view that never asked
// for one) it shows _FallbackColor so the pane is never black. Opaque, front face only.
Shader "NullSpace/SHD_School_Mirror"
{
    Properties
    {
        _ReflectionTex ("Reflection (set by PlanarMirror)", 2D) = "black" {}
        _Tint ("Silvering tint", Color) = (0.92, 0.94, 0.94, 1)
        _FallbackColor ("Without reflection", Color) = (0.62, 0.66, 0.68, 1)
        _EdgeDarken ("Grazing darkening", Range(0, 1)) = 0.25
        _SheenColor ("Sheen", Color) = (1, 1, 1, 0.06)
        _SheenParams ("Sheen (slope, width, offset, softness)", Vector) = (0.9, 0.12, 0.2, 0.06)
        [HideInInspector] _ReflectionOn ("Reflection valid", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Mirror"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_ReflectionTex);
            SAMPLER(sampler_ReflectionTex);
            float4 _ReflectionTex_TexelSize;

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half4 _FallbackColor;
                half _EdgeDarken;
                half4 _SheenColor;
                float4 _SheenParams;
                float _ReflectionOn;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                float3 normalOS : TEXCOORD3;
                float2 panel : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewWS = GetWorldSpaceViewDir(positionWS);
                output.positionOS = input.positionOS.xyz;
                output.panel = input.uv;
                output.normalOS = input.normalOS;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float2 at = float2(1.0 - uv.x, uv.y);
                // Small tent over the half-resolution image. Clamp at screen edges.
                float2 t = abs(_ReflectionTex_TexelSize.xy) * .55;
                half3 reflection = SAMPLE_TEXTURE2D(_ReflectionTex, sampler_ReflectionTex, at).rgb * .5h;
                reflection += (SAMPLE_TEXTURE2D(_ReflectionTex, sampler_ReflectionTex, at + t).rgb
                            + SAMPLE_TEXTURE2D(_ReflectionTex, sampler_ReflectionTex, at - t).rgb
                            + SAMPLE_TEXTURE2D(_ReflectionTex, sampler_ReflectionTex, at + float2(-t.x,t.y)).rgb
                            + SAMPLE_TEXTURE2D(_ReflectionTex, sampler_ReflectionTex, at + float2(t.x,-t.y)).rgb) * .125h;
                half3 color = lerp(_FallbackColor.rgb, reflection * _Tint.rgb, saturate(_ReflectionOn));

                half facing = saturate(abs(dot(normalize(input.normalWS), normalize(input.viewWS))));
                color *= 1.0h - _EdgeDarken * pow(1.0h - facing, 3.0h);

                // one soft diagonal sheen in the pane's plane (object space: the horizontal axis the normal is not on)
                float3 p = input.positionOS;
                float along = abs(input.normalOS.x) > 0.5 ? p.z : p.x;
                float diag = along + p.y * _SheenParams.x + _SheenParams.z;
                half sheen = 1.0h - smoothstep(_SheenParams.y, _SheenParams.y + _SheenParams.w, abs(diag));
                color = lerp(color, _SheenColor.rgb, sheen * _SheenColor.a);
                // The edge is ground into the glass, so the ribbon and its
                // occlusion follow the pane even as the reflected camera moves.
                float2 edges = min(input.panel, 1 - input.panel) * float2(2.7, .8);
                float edge = min(edges.x, edges.y);
                float aa = max(.001, fwidth(edge));
                float bevel = (1 - smoothstep(.004 - aa, .011 + aa, abs(edge - .014))) * saturate(.012 / aa);
                color *= 1.0h - .28h * (1 - smoothstep(0.0, .058, edge));
                color = lerp(color, half3(.65,.82,.82), bevel * .34);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }
    }
}
