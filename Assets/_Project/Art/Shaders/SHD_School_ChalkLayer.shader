// Chapter 4: the player's chalk on a blackboard (Props/SchoolChalkboard.cs). _ChalkTex is a small RG8 texture written
// on the CPU: R = chalk, G = eraser dust. Unlit, alpha-blended over the compiled board; no depth write. Chalk alpha
// is sharpened a little so the per-pixel grain of the strokes reads as dry chalk instead of a soft blur.
Shader "NullSpace/SHD_School_ChalkLayer"
{
    Properties
    {
        [NoScaleOffset] _ChalkTex ("Chalk (R) / dust (G)", 2D) = "black" {}
        _ChalkColor ("Chalk colour", Color) = (0.86, 0.86, 0.82, 1)
        _DustColor ("Dust colour", Color) = (0.62, 0.64, 0.63, 1)
        _DustStrength ("Dust strength", Range(0, 4)) = 1.3
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ChalkLayer"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ChalkColor;
                half4 _DustColor;
                half _DustStrength;
            CBUFFER_END
            TEXTURE2D(_ChalkTex); SAMPLER(sampler_ChalkTex);

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half fog : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = input.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half2 s = SAMPLE_TEXTURE2D(_ChalkTex, sampler_ChalkTex, input.uv).rg;
                half chalk = smoothstep(0.12h, 0.62h, s.r);
                half dust = saturate(s.g * _DustStrength);
                half a = chalk + dust * (1.0h - chalk);
                half3 c = (_ChalkColor.rgb * chalk + _DustColor.rgb * dust * (1.0h - chalk)) / max(a, 1e-3h);
                c = MixFog(c, input.fog);
                return half4(c, a);
            }
            ENDHLSL
        }
    }
}
