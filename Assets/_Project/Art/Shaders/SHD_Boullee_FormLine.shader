// Chapter 5 look pass 2 (c5-look2, 2026-11-29; user batch 2 item 3): S1's first door forming. Thin quads on the facade
// around the opening: a light line (additive, _Mode 0) that runs along the freshly aligned outline, and stone-joint
// shadows (multiply, _Mode 1) that settle on the lintel and jambs. _Amount per renderer (Rendering/BoulleeDoorForming).
// Hand-written HLSL (project rule: no Shader Graph).
Shader "NullSpace/SHD_Boullee_FormLine"
{
    Properties
    {
        [HDR] _Colour ("Line colour (HDR) / shadow tint", Color) = (2.4, 2.0, 1.5, 1)
        _Amount ("Amount", Range(0, 1)) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _Src ("Src blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _Dst ("Dst blend", Float) = 1
        _Mode ("0 = additive line, 1 = multiply shadow", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-20" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend [_Src] [_Dst]
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Colour;
                half _Amount, _Mode;
                float _Src, _Dst;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes i) { Varyings o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.uv = i.uv; return o; }
            half4 Frag(Varyings i) : SV_Target
            {
                half across = (half)(1.0 - abs(i.uv.y * 2.0 - 1.0));             // soft across the strip
                if (_Mode < 0.5)
                    return half4(_Colour.rgb * _Amount * across, 0);
                half k = _Amount * saturate(across * 1.6h);
                return half4(lerp(half3(1, 1, 1), _Colour.rgb, k), 1);
            }
            ENDHLSL
        }
    }
}
