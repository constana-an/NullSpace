// Step 1: cover of an incompatible door crossing (DoorTraversalController.TraversalVeil). A camera-facing quad just
// past the near plane, in the open membrane's colour, closing from the screen edges in (soft iris) as _Cover goes 0 -> 1;
// fully opaque at 1 (the swap frame). Drawn last, never depth-tested. Hand-written HLSL for URP (no Shader Graph).
// In a Resources folder so builds include it without a scene reference.
Shader "NullSpace/SHD_TraversalVeil"
{
    Properties
    {
        _BaseColor ("Colour", Color) = (0.96, 0.85, 0.72, 1)
        _Cover ("Cover", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Overlay" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Veil"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Cover;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 screen : TEXCOORD0; };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.screen = ComputeScreenPos(o.positionCS);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.screen.xy / i.screen.w * 2 - 1;
                uv.x *= _ScreenParams.x / _ScreenParams.y;
                // 0 at the centre, ~1 in the corners of a 16:9 screen
                half r = saturate(length(uv) / 2.04);
                half a = saturate(_Cover * 1.6h - (1 - r) * 0.6h);
                // a faint brighter rim where the iris is closing, like the film's glowing edge
                half rim = saturate(1 - abs(a - 0.5h) * 2) * 0.12h;
                return half4(_BaseColor.rgb * (1 + rim), a);
            }
            ENDHLSL
        }
    }
}
