// Chapter 3 comic light shaft (Comic_v1 trial): a flat pale-yellow wedge, one uniform tint over its whole screen
// area (front faces of a convex prism, no caps, so every covered pixel is blended exactly once), and its own ink
// outline: the "NullSpaceInkMask" pass marks the shaft's depth-tested coverage in the outline feature's ink mask,
// whose boundary the comic edge pass draws as a line.
// Drawn in the opaque queue range (AlphaTest+1) so it lands before the outline pass, which then inks it.
// Not in the depth / normals prepass: it neither hides nor creates lines behind it.
Shader "NullSpace/SHD_Comic_Shaft"
{
    Properties
    {
        _Color ("Tint (rgb) and amount (a)", Color) = (1.0, 0.94, 0.60, 0.42)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "AlphaTest+1" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Color;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        float4 Vert(Attributes input) : SV_POSITION
        {
            UNITY_SETUP_INSTANCE_ID(input);
            return TransformObjectToHClip(input.positionOS.xyz);
        }
        ENDHLSL

        Pass
        {
            Name "ShaftTint"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            half4 Frag() : SV_Target { return _Color; }
            ENDHLSL
        }

        Pass
        {
            Name "InkMask"
            Tags { "LightMode" = "NullSpaceInkMask" }
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            half4 Frag() : SV_Target { return 1; }
            ENDHLSL
        }
    }
}
