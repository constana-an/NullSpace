// NULL SPACE stylized flat surface (Sprint 6A, VerticalSlice_v0.2_Plan §4.2, GDD 5.1 / C.5).
// Lambert from the main light + every additional light (with real-time shadows: rotatable rooms cannot be baked,
// v1.1 §1.7) plus a small hemispheric "ambient energy", quantised into three bands:
//   shadow  -> _ShadeColor   (palette colour pulled towards Navy-violet, never towards grey)
//   mid     -> _BaseColor    (the surface's palette colour)
//   sunlit  -> _BaseColor pulled towards _HighlightColor (Ivory) by _HighlightAmount
// Gameplay recolours frames / bands with a MaterialPropertyBlock on _BaseColor; the shadow and highlight colours are
// derived from it at runtime when _ShadeFromBase > 0, so a flashed frame keeps its banding.
// A world-space low-frequency value tint (C-10 "slight colour variation", amplitude _TintStrength <= 3 %) breaks up
// large walls. _EmissionStrength blends towards the flat _BaseColor (membranes, lamps, EXIT glow).
// SRP Batcher compatible: every material property lives in UnityPerMaterial.
Shader "NullSpace/SHD_Stylized_Flat"
{
    Properties
    {
        _PanelPlaneWS ("Fixed panel plane (normal, distance)", Vector) = (0,0,0,0)
        _BaseColor ("Base (mid band)", Color) = (0.96, 0.94, 0.91, 1)
        _ShadeColor ("Shadow band", Color) = (0.30, 0.29, 0.40, 1)
        _HighlightColor ("Sunlit target", Color) = (0.96, 0.94, 0.91, 1)
        _HighlightAmount ("Sunlit blend", Range(0, 1)) = 0.4
        _ShadeFromBase ("Derive shadow from base", Range(0, 1)) = 0
        _ShadeTarget ("Shadow target (Navy-violet)", Color) = (0.125, 0.141, 0.227, 1)
        _ShadeAmount ("Shadow blend", Range(0, 1)) = 0.62
        _BandMid ("Shadow/mid threshold", Range(0, 2)) = 0.22
        _BandHigh ("Mid/sunlit threshold", Range(0, 3)) = 0.85
        _BandSoftness ("Band edge softness", Range(0.001, 0.2)) = 0.02
        _AmbientUp ("Ambient energy (up-facing)", Range(0, 1)) = 0.12
        _AmbientSide ("Ambient energy (walls)", Range(0, 1)) = 0.06
        _AmbientDown ("Ambient energy (down-facing)", Range(0, 1)) = 0.0
        _TintStrength ("Low-frequency tint", Range(0, 0.03)) = 0.025
        _TintScale ("Tint scale (1/m)", Float) = 0.21
        _EmissionStrength ("Emission (flat base)", Range(0, 1)) = 0
        // Step 2C: distance haze (the ending city), keyword _DISTANCE_HAZE. x = start (m), y = end (m), z = max.
        _HazeColor ("Haze colour", Color) = (0.94, 0.71, 0.64, 1)
        _HazeParams ("Haze start / end / max", Vector) = (400, 1500, 1, 0)
        _FacetDarken ("Bevel facet darken", Range(0, 0.6)) = 0
        _LampCap ("Max energy from lamps", Range(0, 3)) = 1.2
        _FillDirection ("Sky fill direction (world, towards the light)", Vector) = (0, 0, -1, 0)
        _FillStrength ("Sky fill energy", Range(0, 1)) = 0
        _WarmColor ("Warm light colour", Color) = (0.914, 0.627, 0.557, 1)
        _WarmMid ("Warm tint (mid band)", Range(0, 0.6)) = 0
        _WarmHigh ("Warm tint (lit band)", Range(0, 0.6)) = 0
        _WarmShade ("Warm tint (shadow band)", Range(0, 0.6)) = 0
        // Step 2A baked indirect light (ArtBake): with _BAKED_LIGHTMAP, _BakeTex on uv1 holds sky + bounce light
        // relative to the room's mean (1 = typical surface, neutral colour).
        _BakeShade ("Baked: occluded -> shadow target", Range(0, 1)) = 0
        _BakeLift ("Baked: open -> highlight", Range(0, 1)) = 0
        _BakeWarm ("Baked: warm bounce -> warm colour", Range(0, 1)) = 0
        _BakeSolar ("Baked direct sun on this static receiver", Range(0, 1)) = 0
        [NoScaleOffset] _PartDetailTex ("Part tonal detail (uv0)", 2D) = "white" {}
        [NoScaleOffset] _BakeTex ("Baked light (uv1)", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _PanelPlaneWS;
            half4 _BaseColor;
            half4 _ShadeColor;
            half4 _HighlightColor;
            half _HighlightAmount;
            half _ShadeFromBase;
            half4 _ShadeTarget;
            half _ShadeAmount;
            half _BandMid;
            half _BandHigh;
            half _BandSoftness;
            half _AmbientUp;
            half _AmbientSide;
            half _AmbientDown;
            half _TintStrength;
            float _TintScale;
            half _EmissionStrength;
            half4 _HazeColor;
            float4 _HazeParams;
            half _FacetDarken;
            half _LampCap;
            float4 _FillDirection;
            half _FillStrength;
            half4 _WarmColor;
            half _WarmMid;
            half _WarmHigh;
            half _WarmShade;
            half _BakeShade;
            half _BakeLift;
            half _BakeWarm;
            half _BakeSolar;
        CBUFFER_END

        TEXTURE2D(_PartDetailTex);
        SAMPLER(sampler_PartDetailTex);
        TEXTURE2D(_BakeTex);
        SAMPLER(sampler_BakeTex);

        // Palette ramps are mixed perceptually (in sRGB), as the Art Bible defines them.
        half3 MixPerceptual(half3 a, half3 b, half t)
        {
            #if UNITY_COLORSPACE_GAMMA
            return lerp(a, b, t);
            #else
            return SRGBToLinear(lerp(LinearToSRGB(a), LinearToSRGB(b), t));
            #endif
        }

        // Per-renderer id for the outline (normals alpha): creases inside one part (panel seams) are not lines.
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
            #pragma shader_feature_local _PART_DETAIL
            #pragma shader_feature_local _BAKED_LIGHTMAP
            #pragma shader_feature_local _DISTANCE_HAZE

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                #if defined(_PART_DETAIL)
                float2 uv0 : TEXCOORD0;
                #endif
                float2 uv1 : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 normalOS : TEXCOORD2;
                float2 bakeUV : TEXCOORD3;
                #if defined(_PART_DETAIL)
                float2 partUV : TEXCOORD4;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.normalOS = input.normalOS;
                o.bakeUV = input.uv1;
                #if defined(_PART_DETAIL)
                o.partUV = input.uv0;
                #endif
                return o;
            }

            // Smooth value noise, ~1 cycle per 1/_TintScale metres.
            float Hash13(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            float ValueNoise(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float n000 = Hash13(i), n100 = Hash13(i + float3(1, 0, 0));
                float n010 = Hash13(i + float3(0, 1, 0)), n110 = Hash13(i + float3(1, 1, 0));
                float n001 = Hash13(i + float3(0, 0, 1)), n101 = Hash13(i + float3(1, 0, 1));
                float n011 = Hash13(i + float3(0, 1, 1)), n111 = Hash13(i + float3(1, 1, 1));
                return lerp(lerp(lerp(n000, n100, f.x), lerp(n010, n110, f.x), f.y),
                            lerp(lerp(n001, n101, f.x), lerp(n011, n111, f.x), f.y), f.z);
            }

            // Unshadowed energy of one light (shadow handled by AccumulateLight).
            half LightEnergy(Light light, float3 normalWS)
            {
                half ndl = saturate(dot(normalWS, light.direction));
                half luma = dot(light.color, half3(0.2126h, 0.7152h, 0.0722h));
                return ndl * light.distanceAttenuation * luma;
            }

            // Step 1: crisp shadow edge. The filtered (PCF) attenuation is cut at 0.5, where its contour is closest to
            // the true shadow boundary and steadiest under camera motion, with a narrow fixed ramp (about a sixth of the
            // PCF penumbra: a 1–2 px edge up close, sub-pixel far away, where SMAA takes over). Before, the raw penumbra
            // ramp went straight into the bands, so every sun patch got a wobbly mid-band rim wherever the ramp crossed
            // the thresholds (the "salmon halo" around skylight stripes). A screen-derivative (fwidth) ramp was tried:
            // its 2 × 2-quad granularity scalloped long edges; a wider penumbra-only filter only turned the shadow-map
            // texel serration into larger soft bumps.
            half CrispShadow(half attenuation)
            {
                return smoothstep(0.42h, 0.58h, attenuation);
            }

            // Edge-aware light sum: lights fully lit / fully shadowed at this pixel go into both energies; a light whose
            // crisp shadow edge crosses the pixel goes only into the "hi" energy and its coverage into the blend weight,
            // so an edge pixel blends the two band colours instead of stepping through an intermediate band.
            struct LightSum
            {
                half lo;
                half hi;
                half edgeEnergy;
                half edgeCovered;
            };

            void AccumulateLight(inout LightSum sum, half energy, half shadowAttenuation)
            {
                half c = CrispShadow(shadowAttenuation);
                half on = step(0.999h, c);
                half partial = (1.0h - on) * step(0.001h, c);
                sum.lo += energy * on;
                sum.hi += energy * (on + partial);
                sum.edgeEnergy += energy * partial;
                sum.edgeCovered += energy * partial * c;
            }

            half3 BandColor(half energy, half3 shade, half3 baseColor, half3 sunlit)
            {
                half s = _BandSoftness;
                half toMid = smoothstep(_BandMid - s, _BandMid + s, energy);
                half toHigh = smoothstep(_BandHigh - s, _BandHigh + s, energy);
                half3 color = lerp(lerp(shade, baseColor, toMid), sunlit, toHigh);
                // Warm light: lit planes lean towards Peach (the dusk key light of C-6 / C-13), shadows stay Navy-violet.
                // Art_v2: shadows lean warm too (_WarmShade, 0 in Art_v1), so a shaded wall reads mauve, not slate (C-6).
                return MixPerceptual(color, _WarmColor.rgb, lerp(lerp(_WarmShade, _WarmMid, toMid), _WarmHigh, toHigh));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = input.positionWS;
                // Light every facet with its part's dominant object-space axis, so bevels and seams share the band of
                // the plane they belong to (planar, graphic-novel lighting) and are then darkened a step below it.
                float3 no = normalize(input.normalOS);
                float3 ao = abs(no);
                float3 snapped = ao.x >= ao.y && ao.x >= ao.z ? float3(sign(no.x), 0, 0)
                               : ao.y >= ao.z ? float3(0, sign(no.y), 0) : float3(0, 0, sign(no.z));
                float3 n = normalize(TransformObjectToWorldNormal(snapped));

                #if defined(_PART_DETAIL)
                // The hall's stone facing is 26 mm proud of its backing. Keep shallow
                // returns in the same light band. Deeper window reveals retain their relief.
                half groove = 0;
                if (dot(_PanelPlaneWS.xyz, _PanelPlaneWS.xyz) > .5 &&
                    abs(dot(positionWS, _PanelPlaneWS.xyz) - _PanelPlaneWS.w) < .031)
                {
                    n = _PanelPlaneWS.xyz;
                    groove = 1.0h - saturate(dot(input.normalWS, n));
                }
                #endif

                // Hemispheric ambient energy: up-facing surfaces catch more bounce than walls, ceilings none.
                half ambient = n.y >= 0 ? lerp(_AmbientSide, _AmbientUp, n.y) : lerp(_AmbientSide, _AmbientDown, -n.y);
                // Sky fill: planes facing the sun's side of the sky read a band lighter, as whole planes (graphic-novel
                // planar lighting, C-1 / C-6). World space, so a turned room re-lights by its new orientation.
                ambient += _FillStrength * saturate(dot(n, normalize(_FillDirection.xyz)));

                float4 shadowCoord = TransformWorldToShadowCoord(positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                // The sun is uncapped, so shafts through windows stay the brightest thing in a room; lamps and spots are
                // capped (_LampCap) so only the core of a lamp pool reaches the light band.
                LightSum sun = (LightSum)0;
                #if defined(_BAKED_LIGHTMAP)
                if (_BakeSolar < 0.5h)
                #endif
                    AccumulateLight(sun, LightEnergy(mainLight, n), mainLight.shadowAttenuation);
                LightSum lamps = (LightSum)0;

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
                    AccumulateLight(lamps, LightEnergy(l, n), l.shadowAttenuation);
                }
                #endif
                uint pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light l = GetAdditionalLight(lightIndex, positionWS, shadowMask);
                    AccumulateLight(lamps, LightEnergy(l, n), l.shadowAttenuation);
                LIGHT_LOOP_END
                #endif

                half energyLo = ambient + sun.lo + min(lamps.lo, _LampCap);
                half energyHi = ambient + sun.hi + min(lamps.hi, _LampCap);
                half edgeEnergy = sun.edgeEnergy + lamps.edgeEnergy;
                half coverage = edgeEnergy > 1e-4h ? (sun.edgeCovered + lamps.edgeCovered) / max(edgeEnergy, 1e-4h) : 0.0h;

                half3 baseColor = _BaseColor.rgb;
                half3 shade = lerp(_ShadeColor.rgb, MixPerceptual(baseColor, _ShadeTarget.rgb, _ShadeAmount), _ShadeFromBase);
                half3 sunlit = MixPerceptual(baseColor, _HighlightColor.rgb, _HighlightAmount);
                half3 color = BandColor(energyLo, shade, baseColor, sunlit);
                UNITY_BRANCH if (coverage > 0.0h)
                    color = lerp(color, BandColor(energyHi, shade, baseColor, sunlit), coverage);

                // Bevel facets (normals off the part's own axes, e.g. the 2 cm panel seams) read a step darker. Object
                // space, so a room shell caught mid-rotation does not darken as a whole.
                half offAxis = saturate((1.0 - max(ao.x, max(ao.y, ao.z))) / 0.25);
                #if defined(_PART_DETAIL)
                offAxis = max(offAxis, .55h * groove);
                #endif
                color = MixPerceptual(color, _ShadeTarget.rgb, offAxis * _FacetDarken);

                // Step 2A: baked indirect + sky light, relative to the room's mean. Occluded places (corners, under
                // frames and cornices) lean to the shadow target, open ones a little to the highlight, and where the
                // bounce is warmer than the mean (next to sun patches) to the warm colour. Smooth, over the bands.
                #if defined(_BAKED_LIGHTMAP)
                {
                    half3 bakedLight = SAMPLE_TEXTURE2D(_BakeTex, sampler_BakeTex, input.bakeUV).rgb;
                    half bl = dot(bakedLight, half3(0.2126h, 0.7152h, 0.0722h));
                    color = MixPerceptual(color, _ShadeTarget.rgb, _BakeShade * saturate(1.0h - bl));
                    // Full-sun receivers use the same baked atlas to reconstruct the aperture shape.
                    half solarMask = _BakeSolar * smoothstep(1.35h, 4.0h, bl);
                    half lift = max(_BakeLift * saturate(bl - 1.0h), 0.89h * solarMask);
                    color = MixPerceptual(color, _HighlightColor.rgb, lift);
                    // Only clearly warm bounce (next to a sunlit floor) tints: a faint room-wide warmth would wash out the
                    // cool shadow side of the colour script.
                    half warmth = saturate(((bakedLight.r - bakedLight.b) / max(bl, 0.05h) - 0.15h) * 2.5h) * saturate(bl);
                    color = MixPerceptual(color, _WarmColor.rgb, _BakeWarm * warmth);
                }
                #endif

                float noise = ValueNoise(positionWS * _TintScale) * 2.0 - 1.0;
                color *= 1.0 + noise * _TintStrength;

                #if defined(_PART_DETAIL)
                // Restrained texture only modulates value; preserve the chapter's palette bands and lens hues.
                half grain = Luminance(SAMPLE_TEXTURE2D(_PartDetailTex, sampler_PartDetailTex, input.partUV).rgb);
                color *= lerp(0.77h, 1.06h, saturate(grain));
                #endif
                color = lerp(color, baseColor, _EmissionStrength);
                #if defined(_DISTANCE_HAZE)
                {
                    float hazeT = saturate((distance(positionWS, _WorldSpaceCameraPos) - _HazeParams.x) / max(_HazeParams.y - _HazeParams.x, 1.0));
                    color = lerp(color, _HazeColor.rgb, half(hazeT * (2.0 - hazeT) * _HazeParams.z));
                }
                #endif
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

        // Feeds _CameraNormalsTexture for the outline (normal edges).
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
