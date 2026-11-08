// NULL SPACE — SHD_PaperFacet (chapter 3 "Paper_v1", ArtBible §16). Hand-written URP HLSL.
// High-key folded paper: every mesh facet is lit by its own (authored) normal, so a flat wall whose triangles carry
// slightly tilted normals reads as folded paper without leaving the collision plane (S14 ±3 cm rule).
// v2 (S14 M1 fidelity): smooth light, not bands. Light energy (cool hemispheric ambient + warm sun + capped lamps) maps
// through a soft ramp: shadow -> _BaseColor towards the cool _ShadeColor, lit -> towards the warm _LitColor.
// Occlusion: (1) analytic room AO — every room mesh carries its room-local position (uv3) and the room's interior half
// size (uv2), so floor/wall/ceiling seams and corners darken like bounced light would; (2) URP SSAO (paper renderer).
// Paper: crisp fold creases from per-triangle barycentrics (uv1.xyz, uv1.w = ridge +1 / valley -1), a fine fibre grain
// on the normal and in value. No outline. Distance haze for the vista. _Emission keeps glows / accents flat.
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
        _Wrap ("Light wrap (soft terminator)", Range(0, 1)) = 0.45
        _AOStrength ("Room AO strength", Range(0, 1)) = 0.55
        _AORadius ("Room AO radius (m)", Float) = 0.9
        _CreaseWidth ("Crease width (px)", Range(0, 4)) = 1.2
        _CreaseStrength ("Crease contrast", Range(0, 1)) = 0.45
        _Fiber ("Fibre normal", Range(0, 0.2)) = 0.04
        _FillDir ("Sky fill direction (world)", Vector) = (-0.5, 0.35, -0.8, 0)
        _FillStrength ("Sky fill strength", Range(0, 1)) = 0.35
        _HazeColor ("Haze colour", Color) = (0.82, 0.88, 0.95, 1)
        _HazeStart ("Haze start (m)", Float) = 40
        _HazeEnd ("Haze end (m)", Float) = 260
        _HazeAmount ("Haze amount", Range(0, 1)) = 0
        _Emission ("Flat / glow (0..1)", Range(0, 1)) = 0
        _EmissionBoost ("Glow boost", Range(1, 4)) = 1
        _BakeScale ("Baked bounce scale", Range(0, 4)) = 1
        _Bleed ("Baked colour bleed", Range(0, 1)) = 0.6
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
            half _BakeScale;
            half _Bleed;
            half _Wrap;
            half _AOStrength;
            float _AORadius;
            half _CreaseWidth;
            half _CreaseStrength;
            half _Fiber;
            float4 _FillDir;
            half _FillStrength;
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
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 bary : TEXCOORD1;
                float4 roomHalf : TEXCOORD2;   // w = 2: this vertex carries baked bounce light in COLOR (PaperBake)
                float3 roomPos : TEXCOORD3;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 bary : TEXCOORD2;
                float4 roomHalf : TEXCOORD3;
                float3 roomPos : TEXCOORD4;
                half3 baked : TEXCOORD5;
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
                o.bary = input.bary;
                o.roomHalf = input.roomHalf;
                o.roomPos = input.roomPos;
                o.baked = input.roomHalf.w > 1.5 ? input.color.rgb : half3(-1, -1, -1);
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
                half ndl = saturate((dot(n, light.direction) + _Wrap) / (1.0 + _Wrap));
                half luma = dot(light.color, half3(0.2126h, 0.7152h, 0.0722h));
                return ndl * light.distanceAttenuation * light.shadowAttenuation * luma;
            }

            // Bounce-light occlusion of a box room: near a seam between two of the six interior planes it gets darker,
            // more in corners. roomHalf = 0 (meshes outside rooms) disables it.
            half RoomAO(float3 p, float3 h)
            {
                if (dot(h, h) < 1e-4) return 1.0;
                float3 d = max(h - abs(p), 0.0);
                float3 o = 1.0 - saturate(d / _AORadius);
                o = o * o * (3.0 - 2.0 * o);
                half occ = saturate(o.x * o.y + o.y * o.z + o.z * o.x);
                return 1.0 - _AOStrength * occ;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = input.positionWS;
                float3 n = normalize(input.normalWS);
                // Paper fibre: a fine, directional jitter of the normal (a few degrees).
                float3 fp = positionWS * float3(14.0, 3.0, 14.0);
                float3 jit = float3(ValueNoise(fp), ValueNoise(fp + 17.3), ValueNoise(fp + 41.7)) - 0.5;
                n = normalize(n + jit * _Fiber);

                half ambient = n.y >= 0 ? lerp(_AmbientSide, _AmbientUp, n.y) : lerp(_AmbientSide, _AmbientDown, -n.y);
                // Directional sky fill: planes turned towards the bright side of the sky read lighter, facet by facet —
                // the main fold cue in the reference, which is mostly in soft shade.
                ambient += _FillStrength * (dot(n, normalize(_FillDir.xyz)) * 0.5 + 0.5) - _FillStrength * 0.5;
                ambient = max(ambient, 0.0);
                float4 shadowCoord = TransformWorldToShadowCoord(positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half sun = LightEnergy(mainLight, n);
                half lamps = 0;
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = positionWS;
                inputData.normalWS = n;
                inputData.normalizedScreenSpaceUV = screenUV;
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

                // Occlusion: analytic room AO on the ambient, SSAO on ambient (and a little on direct light).
                half roomAO = RoomAO(input.roomPos, input.roomHalf.xyz);
                half3 bleed = half3(1, 1, 1);
                if (input.baked.r >= 0)
                {
                    // Baked one-bounce sky + sun + lamp light (per vertex, PaperBake): replaces the analytic hemisphere
                    // and most of the box AO; its hue tints the paper (warm floor bounce, orange next to frames).
                    half3 gi = max(input.baked, 0) * _BakeScale;
                    half gl = dot(gi, half3(0.2126h, 0.7152h, 0.0722h));
                    half fill = _FillStrength * (dot(n, normalize(_FillDir.xyz)) * 0.5 + 0.5) - _FillStrength * 0.5;
                    ambient = max(gl + fill, 0.0);
                    roomAO = lerp(1.0, roomAO, 0.35);
                    bleed = lerp(half3(1, 1, 1), clamp(gi / max(gl, 1e-3), 0.6, 1.6), _Bleed);
                }
                half ssaoIndirect = 1.0, ssaoDirect = 1.0;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                AmbientOcclusionFactor aoFactor = GetScreenSpaceAmbientOcclusion(screenUV);
                ssaoIndirect = aoFactor.indirectAmbientOcclusion;
                ssaoDirect = aoFactor.directAmbientOcclusion;
                #endif
                half energy = ambient * roomAO * ssaoIndirect + (sun + min(lamps, _LampCap)) * ssaoDirect * lerp(1.0, roomAO, 0.35);

                half3 baseColor = _BaseColor.rgb;
                half3 shade = MixPerceptual(baseColor, _ShadeColor.rgb, _ShadeAmount);
                half3 lit = MixPerceptual(baseColor, _LitColor.rgb, _LitAmount);
                // Smooth ramp (soft paper light): shadow up to _BandMid, base around it, lit by _BandHigh.
                half tMid = smoothstep(0.0, max(_BandMid, 1e-3) * 2.0, energy);
                half tHigh = smoothstep(_BandMid, _BandHigh + _BandSoftness, energy);
                half3 color = lerp(lerp(shade, baseColor, tMid), lit, tHigh);

                // Fold creases: a crisp line along each facet's edges, light on ridges, dark in valleys.
                float sumB = input.bary.x + input.bary.y + input.bary.z;
                if (sumB > 0.5)
                {
                    float3 b = input.bary.xyz;
                    float3 w = fwidth(b) * _CreaseWidth;
                    float3 e = 1.0 - smoothstep(w * 0.5, w * 1.5, b);
                    half edge = max(e.x, max(e.y, e.z));
                    // Valleys: a thin darker line; ridges: barely lighter (the planes themselves carry the fold).
                    half3 creaseColor = input.bary.w >= 0 ? lerp(color, lit, 0.5) : MixPerceptual(color, _ShadeColor.rgb, 0.6);
                    color = lerp(color, creaseColor, edge * _CreaseStrength * (input.bary.w >= 0 ? 0.4 : 1.0));
                }

                float grain = ValueNoise(positionWS * _GrainScale) * 2.0 - 1.0;
                grain += (ValueNoise(fp * 0.6) - 0.5) * 0.8;
                color *= 1.0 + grain * _Grain;

                color *= lerp(half3(1, 1, 1), bleed, 1.0 - _Emission);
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
