// Chapter 7 compiled opera room (Opera_v1: Tools/Blender/ch7/opera/compile_level.sh, Editor/OperaLevelStyle.cs,
// Documentation/Architecture/C7_Opera_Compiled_Contract.md). One material per FBX material slot, all sharing the
// room's light atlas.
// Vertex layout written by the Blender compiler:
//   TEXCOORD0  material UV (the slot's base / normal / mask maps)
//   TEXCOORD1  light atlas (Light.exr: linear HDR diffuse irradiance from Cycles, albedo NOT multiplied in)
// Surface: albedo = _BaseColor x _BaseMap; mask (URP convention) R metallic, G occlusion, A smoothness, each times the
// material's _Metallic / _Smoothness. Light = diffuse albedo x (1 - metallic) x atlas, plus the reflection probe at the
// surface's roughness, Fresnel-weighted and occluded by how lit the atlas says the point is (dark corners do not
// mirror the bright probe), plus GGX specular and a small diffuse share of URP's additional (gameplay) lights. Output
// is linear HDR x _Exposure, tone-mapped by the level Volume with everything else; fog as URP.
// Modes (_Mode): 0 baked shell; 1 emissive (bulbs, shades: albedo x _EmissiveGain, no atlas); 2 vista (unlit albedo x
// atlas-free _VistaLight, outside views); 3 glass (alpha from _BaseColor.a x map alpha, probe reflection only).
// The shell casts shadows so gameplay spot lights (follow spot) stay inside their room.
Shader "NullSpace/SHD_C7_Compiled"
{
    Properties
    {
        _BaseMap ("Base map (sRGB)", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _NormalMap ("Normal map", 2D) = "bump" {}
        [NoScaleOffset] _MaskMap ("Mask (R metal, G AO, A smooth)", 2D) = "white" {}
        [NoScaleOffset] _Light ("Light atlas (uv1, linear HDR)", 2D) = "white" {}
        _Metallic ("Metallic", Range(0, 1)) = 0
        _Smoothness ("Smoothness", Range(0, 1)) = 0.3
        _HasNormal ("Has normal map", Float) = 0
        _HasMask ("Has mask map", Float) = 0
        _NormalStrength ("Normal strength", Range(0, 2)) = 1
        _Exposure ("Exposure", Range(0.05, 8)) = 1
        [HideInInspector] _FoyerOrigin ("Foyer centre / active", Vector) = (0,0,0,0)
        _Mode ("Mode: 0 baked, 1 emissive, 2 vista, 3 glass", Float) = 0
        _EmissiveGain ("Emissive gain (mode 1)", Range(0, 50)) = 6
        _VistaLight ("Vista light (mode 2)", Range(0, 4)) = 0.6
        _RealtimeShare ("Additional lights: diffuse share on the baked shell", Range(0, 1)) = 0.35
        _EnvOcclusionKnee ("Atlas luminance at which the probe reflection is fully on", Range(0.01, 4)) = 0.6
        [HideInInspector] _SrcBlend ("Src", Float) = 1
        [HideInInspector] _DstBlend ("Dst", Float) = 0
        [HideInInspector] _ZWrite ("ZWrite", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _Metallic;
            half _Smoothness;
            half _HasNormal;
            half _HasMask;
            half _NormalStrength;
            half _Exposure;
            float4 _FoyerOrigin;
            half _Mode;
            half _EmissiveGain;
            half _VistaLight;
            half _RealtimeShare;
            half _EnvOcclusionKnee;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);   SAMPLER(sampler_BaseMap);
            TEXTURE2D(_NormalMap); SAMPLER(sampler_NormalMap);
            TEXTURE2D(_MaskMap);   SAMPLER(sampler_MaskMap);
            TEXTURE2D(_Light);     SAMPLER(sampler_Light);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv0        : TEXCOORD0;
                float2 uv1        : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv0        : TEXCOORD0;
                float2 uv1        : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                half3  normalWS   : TEXCOORD3;
                half4  tangentWS  : TEXCOORD4;
                half   fog        : TEXCOORD5;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(v.normalOS, v.tangentOS);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = n.normalWS;
                o.tangentWS = half4(n.tangentWS, v.tangentOS.w * GetOddNegativeScale());
                o.uv0 = TRANSFORM_TEX(v.uv0, _BaseMap);
                o.uv1 = v.uv1;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv0);
                half3 albedo = baseSample.rgb * _BaseColor.rgb;
                half alpha = baseSample.a * _BaseColor.a;

                if (_Mode > 0.5h && _Mode < 1.5h)   // emissive
                {
                    half3 e = albedo * _EmissiveGain * _Exposure;
                    return half4(MixFog(e, i.fog), 1);
                }
                if (_Mode > 1.5h && _Mode < 2.5h)   // vista
                {
                    half3 c = albedo * _VistaLight * _Exposure;
                    return half4(MixFog(c, i.fog), 1);
                }

                half4 mask = _HasMask > 0.5h ? SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, i.uv0) : half4(1, 1, 1, 1);
                // BC4 slots store the original smoothness alpha in R. Their source
                // metal and ambient-occlusion channels are constant black and white.
                if (_HasMask > 1.5h) mask = half4(0, 1, 0, mask.r);
                half metallic = saturate(mask.r * _Metallic);
                half occlusion = mask.g;
                half smoothness = saturate(mask.a * _Smoothness);

                half3 n = normalize(i.normalWS);
                if (_HasNormal > 0.5h)
                {
                    half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, i.uv0), _NormalStrength);
                    half3 t = normalize(i.tangentWS.xyz);
                    half3 b = cross(n, t) * i.tangentWS.w;
                    n = normalize(mul(nTS, half3x3(t, b, n)));
                }

                // Broaden highlights only where the normal varies across a pixel.
                float3 dx = ddx(n), dy = ddy(n);
                smoothness *= 1 - .34 * saturate((dot(dx,dx) + dot(dy,dy)) * .55);
                float3 viewWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half3 baked = SAMPLE_TEXTURE2D(_Light, sampler_Light, i.uv1).rgb;
                half bakedLum = dot(baked, half3(0.2126h, 0.7152h, 0.0722h));

                BRDFData brdf;
                InitializeBRDFData(albedo, metallic, half3(0, 0, 0), smoothness, alpha, brdf);

                // diffuse: the Blender bake (incoming light) x albedo
                half3 color = (_Mode > 2.5h) ? half3(0, 0, 0) : brdf.diffuse * baked * occlusion;

                // specular from the probe, occluded where the bake says it is dark
                half envOcc = saturate(bakedLum / _EnvOcclusionKnee) * occlusion;
                half3 reflectVector = reflect(-viewWS, n);
                half NoV = saturate(dot(n, viewWS));
                half fresnelTerm = Pow4(1.0h - NoV);
                float2 screenUV = GetNormalizedScreenSpaceUV(i.positionCS);
                half3 env = GlossyEnvironmentReflection(reflectVector, i.positionWS, brdf.perceptualRoughness, 1.0h, screenUV);
                color += EnvironmentBRDFSpecular(brdf, fresnelTerm) * env * envOcc;

                // gameplay (additional) lights: GGX specular plus a share of their diffuse (their wall light is baked)
                #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = screenUV;
                LIGHT_LOOP_BEGIN(count)
                    Light light = GetAdditionalLight(lightIndex, i.positionWS, half4(1, 1, 1, 1));
                    half3 radiance = light.color * (light.distanceAttenuation * light.shadowAttenuation) * saturate(dot(n, light.direction));
                    color += radiance * (brdf.diffuse * _RealtimeShare + brdf.specular * DirectBRDFSpecular(brdf, n, light.direction, viewWS));
                LIGHT_LOOP_END
                #endif

                color *= _Exposure;
                if (_FoyerOrigin.w > .5)
                {
                    float3 p = i.positionWS - _FoyerOrigin.xyz;
                    // Falloff from the chandelier across the runner, fading under
                    // the stairs. Work with the baked light so recesses stay dark.
                    float2 f = float2(p.x*.36, (p.z+.45)*.24);
                    float pool = exp2(-dot(f,f)*1.65);
                    float floorWeight = saturate(n.y) * (1-smoothstep(.25,1.6,abs(p.y)));
                    float side = smoothstep(1.75,4.8,abs(p.x));
                    color *= 1 - side * half3(.23,.20,.14) * (1-smoothstep(1,4,p.y));
                    color += color * pool * floorWeight * half3(.52,.32,.13);
                }
                half outAlpha = (_Mode > 2.5h) ? saturate(alpha + fresnelTerm * 0.5h) : 1.0h;
                return half4(MixFog(color, i.fog), outAlpha);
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
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };

            float4 ShadowVert(Attributes v) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(v.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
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
            struct Attributes { float4 positionOS : POSITION; };
            float4 DepthVert(Attributes v) : SV_POSITION { return TransformObjectToHClip(v.positionOS.xyz); }
            half DepthFrag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
