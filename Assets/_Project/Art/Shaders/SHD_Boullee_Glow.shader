// Chapter 5 look pass (2026-11-29): a small additive glow quad.
//   _Radial 0: bright at uv.y = 0, falling off towards uv.y = 1, soft at both u ends (E5's light under the back panel)
//   _Radial 1: a star point: a hot centre, a halo and four short rays (N5's star map)
// _Level (0..1, per renderer) is the light's strength. Additive, no depth write. Hand-written HLSL.
Shader "NullSpace/SHD_Boullee_Glow"
{
    Properties
    {
        [HDR] _Color ("Light (linear radiance)", Color) = (1.6, 0.95, 0.45, 1)
        _Falloff ("Falloff along v", Float) = 3
        _Radial ("1 = star point", Float) = 0
        _Level ("Level (per renderer)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Falloff;
                float _Radial;
                float _Level;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.uv = i.uv;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float k;
                if (_Radial > 0.5)
                {
                    float2 q = (i.uv - 0.5) * 2.0;
                    float r = length(q);
                    float rays = exp(-abs(q.x) * 40.0) * exp(-abs(q.y) * 5.0) + exp(-abs(q.y) * 40.0) * exp(-abs(q.x) * 5.0);
                    k = (exp(-r * r * 70.0) * 2.0 + exp(-r * r * 9.0) * 0.30 + rays * 0.5) * saturate((1.0 - r) * 4.0);
                }
                else
                {
                    float ends = smoothstep(0.0, 0.12, i.uv.x) * smoothstep(0.0, 0.12, 1.0 - i.uv.x);
                    k = exp(-i.uv.y * _Falloff) * ends * saturate((1.0 - i.uv.y) * 4.0);
                }
                return half4(_Color.rgb * (half)(k * _Level), 1);
            }
            ENDHLSL
        }
    }
}
