// Chapter 4 small real-time props (Editor/SchoolExterior.cs): the football, the flag rope and its hooks, the lobby
// blinds, the shaft's painted floor numbers. Vertex colour x _Color, lit by the main (sun) light without shadows plus
// the scene's ambient, so they sit with the baked rooms' daylight. _Metal adds a soft sky-coloured sheen at grazing
// angles (steel hooks). Opaque, SRP Batcher compatible. Presentation only.
Shader "NullSpace/SHD_School_Prop"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 1, 1, 1)
        _Metal ("Metal sheen", Range(0, 1)) = 0
        _Lift ("Ambient lift", Range(0, 2)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "SchoolProp"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Metal;
                half _Lift;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.color = input.color;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 n = normalize(input.normalWS);
                Light sun = GetMainLight();
                half3 albedo = input.color.rgb * _Color.rgb;
                half3 ambient = SampleSH(n) * _Lift;
                half3 lit = albedo * (ambient + sun.color * saturate(dot(n, sun.direction)));
                float3 v = normalize(_WorldSpaceCameraPos - input.positionWS);
                half f = pow(1.0 - saturate(dot(n, v)), 3.0);
                lit += _Metal * f * half3(0.55, 0.62, 0.70);
                return half4(lit, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment F
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 V(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half F() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
