// Step 2D: the "powered" look of a power cable. An additive overlay on a copy of the cable's mesh whose uv.x is the
// distance along the route (metres, from the plate): short bright dashes travel from the plate to what it powers.
// Shown only while the plate is pressed (Rendering/CablePulse). No depth write, so the outline pass ignores it.
// Hand-written HLSL for URP (project rule: no Shader Graph). SRP Batcher compatible.
Shader "NullSpace/SHD_CablePulse"
{
    Properties
    {
        _BaseColor ("Pulse colour", Color) = (1, 0.80, 0.62, 1)
        _Spacing ("Dash spacing (m)", Float) = 1.6
        _Length ("Dash length (0-1 of spacing)", Range(0.02, 0.9)) = 0.22
        _Speed ("Speed (m/s)", Float) = 1.2
        _Strength ("Dash strength", Range(0, 2)) = 0.9
        _Rest ("Steady glow between dashes", Range(0, 1)) = 0.12
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Spacing;
                float _Length;
                float _Speed;
                half _Strength;
                half _Rest;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float along : TEXCOORD0; };
            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.along = i.uv.x;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float w = frac((i.along - _Time.y * _Speed) / max(_Spacing, 1e-3));
                // bright head at w = 1 (the leading end), fading tail behind it
                half dash = smoothstep(1.0 - _Length, 1.0 - _Length * 0.4, w) * (1.0 - smoothstep(0.97, 1.0, w));
                return half4(_BaseColor.rgb * (_Rest + dash * _Strength), 1);
            }
            ENDHLSL
        }
    }
}
