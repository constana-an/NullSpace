// Chapter 6 contact shadow (SnowInn_v1, review r1 P1-3): a soft dark disc-ish square under a moving box on the baked
// floor (SnowInnContactShadow). Rounded-square falloff on the quad's UV, alpha-blended cool dark, _Strength per renderer
// (property block: fades as the box rises). Transparent, no depth write, drawn before other transparents.
Shader "NullSpace/SHD_SnowInn_Blob"
{
    Properties
    {
        _Color ("Shadow colour (alpha = darkness)", Color) = (0.07, 0.05, 0.1, 0.55)
        _Strength ("Strength", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-50" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "SnowInnBlob"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Strength;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            V Vert(A i) { V o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.uv = i.uv; return o; }
            half4 Frag(V i) : SV_Target
            {
                float2 q = abs(i.uv * 2 - 1);
                float d = length(max(q - 0.35, 0)) / 0.65;          // rounded square: flat core, soft rim
                half a = _Color.a * _Strength * (1 - smoothstep(0.0, 1.0, d));
                return half4(_Color.rgb, a);
            }
            ENDHLSL
        }
    }
}
