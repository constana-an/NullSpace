// Chapter 3 comic safety band (Comic_v2, compiled rotating rooms): the band paint drawn as translucent diagonal hatching
// over the compiled face colours instead of an opaque cream sheet, so the six face colours stay readable in every pose.
// _BaseColor is the hatch colour: RoomRotationController's rejection flash sets it to Signal Red through a property
// block, so the band still flashes red. Hatching is in the paint slab's own plane (object space): it turns with the shell.
// Transparent, no depth / normals: no ink lines of its own. _BaseColor.a scales the opacity: Comic_v3 sets it to 0 on the
// band fill, so the band only shows while the rejection flash (an opaque Signal Red) is on.
Shader "NullSpace/SHD_Comic_Band"
{
    Properties
    {
        _BaseColor ("Hatch colour", Color) = (0.153, 0.251, 0.435, 1)
        _Alpha ("Hatch opacity", Range(0, 1)) = 0.16
        _Spacing ("Stripe spacing (m)", Float) = 0.5
        _Width ("Stripe width (fraction)", Range(0, 1)) = 0.2
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "BandHatch"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Alpha;
                float _Spacing;
                half _Width;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                float3 s = float3(length(UNITY_MATRIX_M._m00_m10_m20), length(UNITY_MATRIX_M._m01_m11_m21), length(UNITY_MATRIX_M._m02_m12_m22));
                float3 p = input.positionOS.xyz * s;
                // the slab's two in-plane axes (drop the thinnest)
                o.uv = (s.y <= s.x && s.y <= s.z) ? p.xz : (s.x <= s.z ? p.yz : p.xy);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float t = (input.uv.x + input.uv.y) / _Spacing;
                float f = abs(frac(t) - 0.5) * 2.0;            // 0 at a stripe centre, 1 between
                float w = max(fwidth(t) * 2.0, 1e-4);
                half stripe = saturate((_Width - f) / w + 0.5);
                return half4(_BaseColor.rgb, stripe * _Alpha * _BaseColor.a);
            }
            ENDHLSL
        }
    }
}
