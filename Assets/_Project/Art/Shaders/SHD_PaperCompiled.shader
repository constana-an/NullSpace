// Compiled paper room (Blender room compiler, Tools/Blender/hero/compile_room.py): baked lighting-only lightmap (UV0,
// linear HDR) x per-face paper albedo (vertex colour, sRGB) x shared tileable fibre (world triplanar) x tint.
// Two sun modes (compile_room.py --sun, recorded in the room's manifest):
// - baked (older bakes): the lightmap holds the sun too; real-time main-light shadows (player / box) only darken it by
//   _ShadowStrength, and the shell casts no shadows.
// - realtime (step 3, 2026-11-12): the lightmap holds sky, fill / lantern and all bounce light; the sun's direct light is
//   added here as _SunIrradiance x N.L x real-time shadow, in the lightmap's own units (Cycles diffuse bake = energy x
//   colour x cos / pi), so sharp shadows no longer depend on the lightmap's 10 texels per metre. The shell casts.
// _BaseColor is the gameplay tint hook (door-frame flash via MaterialPropertyBlock).
// Hand-written HLSL for URP (project rule: no Shader Graph).
Shader "NullSpace/SHD_PaperCompiled"
{
    Properties
    {
        _LightMap ("Lighting (baked, linear HDR)", 2D) = "white" {}
        _FibreMap ("Paper fibre (tileable)", 2D) = "gray" {}
        _FibreScale ("Fibre tiles per metre", Float) = 0.9
        _FibreAmount ("Fibre albedo modulation", Range(0, 0.4)) = 0.1
        _Exposure ("Exposure", Float) = 1
        _PaperLut ("Display LUT (Blender AgX MHC)", 2D) = "white" {}
        _LutEV ("Exposure (EV, = Blender view exposure)", Float) = 0.25
        _ShadowStrength ("Real-time shadow strength (baked-sun mode)", Range(0, 1)) = 0.45
        _SunIrradiance ("Real-time sun (lightmap units; 0 = baked-sun mode)", Vector) = (0, 0, 0, 0)
        _BaseColor ("Tint (gameplay flash)", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _LightMap_ST;
            float4 _FibreMap_ST;
            float _FibreScale;
            half _FibreAmount;
            half _Exposure;
            float _LutEV;
            half _ShadowStrength;
            half4 _SunIrradiance;
            half4 _BaseColor;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "PaperCompiled"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/_Project/Art/Shaders/PaperLut.hlsl"

            TEXTURE2D(_LightMap);  SAMPLER(sampler_LightMap);
            TEXTURE2D(_FibreMap);  SAMPLER(sampler_FibreMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                half3 albedo : TEXCOORD3;
                half fog : TEXCOORD4;
            };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.uv = i.uv;
                o.albedo = SRGBToLinear(i.color.rgb);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half Fibre(float3 p, float3 n, half amount)
            {
                float3 w = pow(abs(n), 4.0);
                w /= max(w.x + w.y + w.z, 1e-4);
                p *= _FibreScale;
                half t = SAMPLE_TEXTURE2D(_FibreMap, sampler_FibreMap, p.zy).r * w.x
                       + SAMPLE_TEXTURE2D(_FibreMap, sampler_FibreMap, p.xz).r * w.y
                       + SAMPLE_TEXTURE2D(_FibreMap, sampler_FibreMap, p.xy).r * w.z;
                return 1.0h + (t - 0.5h) * 2.0h * amount;
            }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                half3 light = SAMPLE_TEXTURE2D(_LightMap, sampler_LightMap, i.uv).rgb;
                float3 n = normalize(i.normalWS) * (front ? 1.0 : -1.0);   // single-sided paper, drawn both ways
                Light main = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                light += _SunIrradiance.rgb * saturate(dot(n, main.direction)) * main.shadowAttenuation;   // realtime-sun mode
                half lum = dot(i.albedo, half3(0.2126h, 0.7152h, 0.0722h));
                half3 c = light * i.albedo * Fibre(i.positionWS, n, _FibreAmount * saturate(lum * 2.5h)) * _Exposure;   // no grain on charcoal
                c *= lerp(1.0h, main.shadowAttenuation, _ShadowStrength);   // baked-sun mode only (0 in realtime-sun mode)
                c *= _BaseColor.rgb;
                c = MixFog(c, i.fog);
                c = PaperLut(c, _LutEV);   // display transform (URP tonemapping is off)
                return half4(c, 1);
            }
            ENDHLSL
        }

        Pass
        {
            // realtime-sun mode: the shell casts the room's own sun shadows (the renderer's shadowCastingMode decides)
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            struct ShadowAttributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            float4 ShadowVert(ShadowAttributes i) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(i.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(i.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                float3 lightDirectionWS = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                return ApplyShadowClamping(positionCS);
            }
            half4 ShadowFrag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            struct Attributes { float4 positionOS : POSITION; };
            float4 Vert(Attributes i) : SV_POSITION { return TransformObjectToHClip(i.positionOS.xyz); }
            half Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                return o;
            }
            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 n = normalize(i.normalWS) * (front ? 1 : -1);
                return half4(n, 0);
            }
            ENDHLSL
        }
    }
}
