// Chapter 5 look pass 2 (c5-look2, 2026-11-29; Ch5_Study_v1 §3 option A, user decision): the far stand-in masses seen
// over S1's facade (long plinth -> thick wall -> sphere). Unlit with its own light: colour x lerp(shade, lit, wrapped
// N.L) with an art light direction per time of day (so the sphere keeps a left-right gradient and reads as a ball,
// not a disc, under the near-vertical sun), and a faint fresnel towards the sky colour at the silhouette edge. No
// shadows cast or received, no depth-only pass (casts nothing into the shadow maps). Values are set per renderer by
// Rendering/BoulleeFarSilhouette (day / night). Hand-written HLSL (project rule: no Shader Graph).
Shader "NullSpace/SHD_Boullee_FarMass"
{
    Properties
    {
        _Colour ("Albedo-ish colour (linear)", Color) = (0.6, 0.58, 0.54, 1)
        _LightDir ("Towards the light (world)", Vector) = (-0.6, 0.6, -0.5, 0)
        _Lit ("Lit side", Float) = 1.0
        _Shade ("Shadow side", Float) = 0.6
        _Wrap ("Wrap", Range(0, 1)) = 0.35
        _EdgeColour ("Edge towards (sky, linear)", Color) = (0.6, 0.72, 0.72, 1)
        _Edge ("Edge amount", Range(0, 1)) = 0.25
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+10" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            ZWrite On
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Colour, _EdgeColour;
                float4 _LightDir;
                half _Lit, _Shade, _Wrap, _Edge;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 n : TEXCOORD0; float3 wp : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.wp = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.wp);
                o.n = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.n);
                float3 l = normalize(_LightDir.xyz);
                half d = (half)saturate((dot(n, l) + _Wrap) / (1.0 + _Wrap));
                half3 c = _Colour.rgb * lerp(_Shade, _Lit, d);
                float3 v = normalize(_WorldSpaceCameraPos - input.wp);
                half f = (half)pow(1.0 - saturate(abs(dot(n, v))), 3.0);
                c = lerp(c, _EdgeColour.rgb, f * _Edge);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
