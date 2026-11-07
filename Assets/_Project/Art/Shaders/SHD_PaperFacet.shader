// NULL SPACE — SHD_PaperFacet (chapter 3 "Paper_v1", ArtBible §16). Hand-written URP HLSL.
// High-key folded paper: every mesh facet is lit by its own (authored) normal, so a flat wall whose triangles carry
// slightly tilted normals reads as folded paper without leaving the collision plane (S14 ±3 cm rule).
// Light energy (hemispheric ambient + sun + capped lamps) is quantised into three soft bands:
//   shadow -> _BaseColor mixed towards the cool _ShadeColor (blue-grey), mid -> _BaseColor, lit -> towards _LitColor.
// No outline (the volume disables it for this style). A faint paper grain, and a distance haze towards _HazeColor so
// the floating vista dissolves into the pale sky like the reference. _Emission keeps glows / accents flat.
Shader "NullSpace/SHD_PaperFacet"
{
    Properties
    {
        _BaseColor ("Base (mid band)", Color) = (0.95, 0.95, 0.94, 1)
        _ShadeColor ("Cool shadow", Color) = (0.66, 0.73, 0.84, 1)
        _ShadeAmount ("Shadow strength", Range(0, 1)) = 0.55
        _LitColor ("Lit target", Color) = (1, 1, 1, 1)
        _LitAmount ("Lit strength", Range(0, 1)) = 0.6
        _BandMid ("Shadow/mid threshold", Range(0, 2)) = 0.3
        _BandHigh ("Mid/lit threshold", Range(0, 3)) = 0.9
        _BandSoftness ("Band softness", Range(0.001, 0.5)) = 0.08
        _AmbientUp ("Ambient (up)", Range(0, 1)) = 0.35
        _AmbientSide ("Ambient (side)", Range(0, 1)) = 0.25
        _AmbientDown ("Ambient (down)", Range(0, 1)) = 0.12
        _LampCap ("Max lamp energy", Range(0, 3)) = 0.9
        _Grain ("Paper grain", Range(0, 0.1)) = 0.018
        _GrainScale ("Grain scale", Float) = 9
        _HazeColor ("Haze colour", Color) = (0.82, 0.88, 0.95, 1)
        _HazeStart ("Haze start (m)", Float) = 40
        _HazeEnd ("Haze end (m)", Float) = 260
        _HazeAmount ("Haze amount", Range(0, 1)) = 0
        _Emission ("Flat / glow (0..1)", Range(0, 1)) = 0
        _EmissionBoost ("Glow boost", Range(1, 4)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _ShadeColor;
            half _ShadeAmount;
            half4 _LitColor;
            half _LitAmount;
            half _BandMid;
            half _BandHigh;
            half _BandSoftness;
            half _AmbientUp;
            half _AmbientSide;
            half _AmbientDown;
            half _LampCap;
            half _Grain;
            float _GrainScale;
            half4 _HazeColor;
            float _HazeStart;
            float _HazeEnd;
            half _HazeAmount;
            half _Emission;
            half _EmissionBoost;
        CBUFFER_END

        half3 MixPerceptual(half3 a, half3 b, half t)
        {
            #if UNITY_COLORSPACE_GAMMA
            return lerp(a, b, t);
            #else
            return SRGBToLinear(lerp(LinearToSRGB(a), LinearToSRGB(b), t));
            #endif
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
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
                return o;
            }

            float Hash13(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            float ValueNoise(float3 x)
            {
                float3 i = floor(x), f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                float n000 = Hash13(i), n100 = Hash13(i + float3(1, 0, 0));
                float n010 = Hash13(i + float3(0, 1, 0)), n110 = Hash13(i + float3(1, 1, 0));
                float n001 = Hash13(i + float3(0, 0, 1)), n101 = Hash13(i + float3(1, 0, 1));
                float n011 = Hash13(i + float3(0, 1, 1)), n111 = Hash13(i + float3(1, 1, 1));
                return lerp(lerp(lerp(n000, n100, f.x), lerp(n010, n110, f.x), f.y),
                            lerp(lerp(n001, n101, f.x), lerp(n011, n111, f.x), f.y), f.z);
            }

            half LightEnergy(Light light, float3 n)
            {
                half ndl = saturate(dot(n, light.direction));
                half luma = dot(light.color, half3(0.2126h, 0.7152h, 0.0722h));
                return ndl * light.distanceAttenuation * light.shadowAttenuation * luma;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = input.positionWS;
                float3 n = normalize(input.normalWS);

                half ambient = n.y >= 0 ? lerp(_AmbientSide, _AmbientUp, n.y) : lerp(_AmbientSide, _AmbientDown, -n.y);
                float4 shadowCoord = TransformWorldToShadowCoord(positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half energy = ambient + LightEnergy(mainLight, n);
                half lamps = 0;
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = positionWS;
                inputData.normalWS = n;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                half4 shadowMask = half4(1, 1, 1, 1);
                #if USE_CLUSTER_LIGHT_LOOP
                UNITY_LOOP for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
                {
                    Light l = GetAdditionalLight(lightIndex, positionWS, shadowMask);
                    lamps += LightEnergy(l, n);
                }
                #endif
                uint pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light l = GetAdditionalLight(lightIndex, positionWS, shadowMask);
                    lamps += LightEnergy(l, n);
                LIGHT_LOOP_END
                #endif
                energy += min(lamps, _LampCap);

                half3 baseColor = _BaseColor.rgb;
                half3 shade = MixPerceptual(baseColor, _ShadeColor.rgb, _ShadeAmount);
                half3 lit = MixPerceptual(baseColor, _LitColor.rgb, _LitAmount);
                half s = _BandSoftness;
                half toMid = smoothstep(_BandMid - s, _BandMid + s, energy);
                half toHigh = smoothstep(_BandHigh - s, _BandHigh + s, energy);
                half3 color = lerp(lerp(shade, baseColor, toMid), lit, toHigh);

                float grain = ValueNoise(positionWS * _GrainScale) * 2.0 - 1.0;
                color *= 1.0 + grain * _Grain;

                color = lerp(color, baseColor * _EmissionBoost, _Emission);

                float dist = distance(positionWS, GetCameraPositionWS());
                half haze = saturate((dist - _HazeStart) / max(_HazeEnd - _HazeStart, 1.0)) * _HazeAmount;
                color = lerp(color, _HazeColor.rgb, haze);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 ShadowVert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                float3 lightDirectionWS = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                positionCS = ApplyShadowClamping(positionCS);
                return positionCS;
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
                return half4(normalize(input.normalWS) * 0.5 + 0.5, 0);
            }
            ENDHLSL
        }
    }
}
