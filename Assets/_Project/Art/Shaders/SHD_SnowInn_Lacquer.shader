// Chapter 6 lacquer (SnowInn_v1, review r1 P0-3): the reconfigurable door frames must be the most saturated thing on
// screen indoors and out. URP Lit under a cool back-lit moon and a dark ambient turned the vermilion into dull brown, so
// this shades albedo x max(real-time light, a warm floor) - the floor stands for the lacquer catching the room's lamp
// light - plus a fresnel / specular sheen from the main and additional lights. Also the navy fixed frames (lower floor).
// Hand-written HLSL for URP; SRP Batcher compatible; casts shadows (ShadowCaster pass).
Shader "NullSpace/SHD_SnowInn_Lacquer"
{
    Properties
    {
        _BaseColor ("Lacquer", Color) = (0.784, 0.196, 0.169, 1)
        _Floor ("Warm floor (lamp light on lacquer)", Color) = (0.62, 0.56, 0.5, 1)
        _Gloss ("Specular power", Float) = 48
        _Sheen ("Fresnel sheen", Float) = 0.35
        _SheenColor ("Sheen colour", Color) = (1, 0.86, 0.72, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "SnowInnLacquer"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _Floor;
                float _Gloss;
                half _Sheen;
                half4 _SheenColor;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half fog : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                float3 v = normalize(GetWorldSpaceViewDir(input.positionWS));
                Light main = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 lit = SampleSH(n);
                half3 spec = 0;
                half3 mc = main.color * main.shadowAttenuation;
                lit += mc * saturate(dot(n, main.direction));
                spec += mc * pow(saturate(dot(n, normalize(main.direction + v))), _Gloss);
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;     // the clustered light loop reads these
                inputData.positionWS = input.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light l = GetAdditionalLight(lightIndex, input.positionWS);
                    half3 c = l.color * l.distanceAttenuation * l.shadowAttenuation;
                    lit += c * saturate(dot(n, l.direction));
                    spec += c * pow(saturate(dot(n, normalize(l.direction + v))), _Gloss);
                LIGHT_LOOP_END
                #endif
                half3 col = _BaseColor.rgb * max(lit, _Floor.rgb) + spec * 0.5;
                half fres = pow(1 - saturate(dot(n, v)), 4);
                col += _SheenColor.rgb * fres * _Sheen * max(dot(lit, 0.33), 0.35);
                col = MixFog(col, input.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _Floor;
                float _Gloss;
                half _Sheen;
                half4 _SheenColor;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            float4 ShadowVert(A i) : SV_POSITION
            {
                float3 p = TransformObjectToWorld(i.positionOS.xyz);
                float3 n = TransformObjectToWorldNormal(i.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 ld = normalize(_LightPosition - p);
                #else
                float3 ld = _LightDirection;
                #endif
                float4 c = TransformWorldToHClip(ApplyShadowBias(p, n, ld));
                #if UNITY_REVERSED_Z
                c.z = min(c.z, UNITY_NEAR_CLIP_VALUE);
                #else
                c.z = max(c.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return c;
            }
            half4 ShadowFrag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
