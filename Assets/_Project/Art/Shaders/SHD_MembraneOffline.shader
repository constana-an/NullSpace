// S7A: film of a connected but unpowered socket (SYS-14 "OFFLINE"). Unlit, opaque: dark Navy with static diagonal
// hatching and a lighter rim, so "no power" reads differently from a sealed (grey) or open (glowing Peach) film.
// The hatching runs in object space, so it turns with the shell and does not swim during a ROTATE. It does not move:
// a dead door is still. Colours are written from NullSpacePalette by the generator (ArtLevelStyle) and are palette
// ramps (ArtMaterialAudit checks _BaseColor, _StripeColor and _RimColor). Passes mirror SHD_RecursiveShaft.
Shader "NullSpace/SHD_MembraneOffline"
{
    Properties
    {
        _BaseColor ("Film", Color) = (0.125, 0.141, 0.227, 1)
        _StripeColor ("Hatching", Color) = (0.25, 0.26, 0.33, 1)
        _RimColor ("Rim", Color) = (0.4, 0.4, 0.45, 1)
        _Period ("Hatch period (m)", Float) = 0.32
        _StripeFraction ("Hatch fraction", Range(0, 1)) = 0.32
        _RimWidth ("Rim width (m)", Float) = 0.06
        _HalfSize ("Film half size (m; doors are 2.2 m squares)", Float) = 1.1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _StripeColor;
            half4 _RimColor;
            float _Period;
            float _StripeFraction;
            float _RimWidth;
            float _HalfSize;
        CBUFFER_END

        // Same per-renderer id as SHD_Stylized_Flat (outline normals alpha).
        half ObjectId()
        {
            float3 p = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
            p = frac(p * 0.1031 + 0.37);
            p += dot(p, p.yzx + 33.33);
            return frac((p.x + p.y) * p.z) * 0.9 + 0.05;
        }
        ENDHLSL

        Pass
        {
            Name "MembraneOffline"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.positionOS = input.positionOS.xyz;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.positionOS;
                // Diagonal hatching on whichever plane the film lies in (a thin box: one coordinate is ~constant).
                float s = frac((p.x + p.y + p.z) / max(_Period, 1e-3));
                half3 color = s < _StripeFraction ? _StripeColor.rgb : _BaseColor.rgb;
                // Rim: the film is a thin square box centred on its origin, so the largest |coordinate| is the distance
                // from the centre in its wide axes whatever its orientation (the thin axis never exceeds a few cm).
                float3 a = abs(p);
                float edge = _HalfSize - max(a.x, max(a.y, a.z));
                if (edge < _RimWidth) color = _RimColor.rgb;
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 DepthVert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return TransformObjectToHClip(input.positionOS.xyz);
            }

            half DepthFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex NormalsVert
            #pragma fragment NormalsFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            Varyings NormalsVert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half4 NormalsFrag(Varyings input) : SV_Target
            {
                return half4(NormalizeNormalPerPixel(input.normalWS), ObjectId());
            }
            ENDHLSL
        }
    }
}
