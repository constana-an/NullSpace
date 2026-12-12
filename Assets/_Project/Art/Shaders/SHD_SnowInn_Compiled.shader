// Chapter 6 compiled snow-inn rooms and exterior (SnowInn_v1: Tools/Blender/ch6/inn/compile_inn_room.py,
// compile_inn_exterior.py; Editor/SnowInnLevelStyle.cs).
//   vertex colour = flat albedo as sRGB bytes (FBX vertex colours are not converted by Unity: linearised here),
//                   alpha = emission strength / 8 (ipal.EMIT_MAX)
//   UV0           = light atlas (Light.exr: Cycles DIFFUSE direct + indirect, no colour = the light a white surface
//                   gets, OIDN-denoised). Lamps fixed to the shell are in it, so a rotatable room keeps its light
//                   when it turns (§3: the lamp hangs on the shell).
//   UV1.x         = detail class (review r1 P0-6; ipal.DETAIL): 0 none, 1 plaster mottling, 2 tatami weave, 3 wood grain,
//                   4 snow (large swell + glints), 5 stone speckle. One tiling RGBA detail map (TEX_SnowInn_Detail:
//                   R mottle, G weave, B grain, A swell), triplanar in object space x object scale (sticks to a
//                   turning shell), modulating the albedo by a few per cent per class.
// colour = albedo x detail x light x _Exposure + albedo x emission x _EmitScale, then URP fog (the far mountains melt into
// the dusk). No real-time light: everything static is baked in Blender (Blender-first art rule).
// SRP Batcher compatible; casts real-time shadows so the moon does not reach gameplay objects inside rooms.
Shader "NullSpace/SHD_SnowInn_Compiled"
{
    Properties
    {
        _Light ("Baked light (linear HDR)", 2D) = "white" {}
        _Exposure ("Exposure", Float) = 1
        _EmitScale ("Emission scale", Float) = 8
        _Tint ("Light tint (grade)", Color) = (1, 1, 1, 1)
        _Detail ("Detail (R mottle, G weave, B grain, A swell)", 2D) = "gray" {}
        _DetailStrength ("Detail strength", Float) = 1
        _Layered ("Light layers (C6-L2: R sun, G sky, B lamp)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _Light_ST;
            half _Exposure;
            half _EmitScale;
            half4 _Tint;
            float4 _Detail_ST;
            half _DetailStrength;
            half _Layered;
        CBUFFER_END
        TEXTURE2D(_Light);
        SAMPLER(sampler_Light);
        // C6-L1 act look (Rendering/SnowInnActLook.cs), global, stored as gain - 1 so unset (0) = no change: the bake is
        // split by its warmth into three bands - cool (moon through the clerestories / windows), neutral (the room fills),
        // warm (lamps, lanterns, embers) - and each band gets its own gain; cool self-lit glass follows the cool gain
        // (lamps keep their glow); _SnowInnActLift adds albedo x lift (dawn's soft shadows, night's blue floor).
        half4 _SnowInnActCool;
        half4 _SnowInnActNeutral;
        half4 _SnowInnActWarm;
        half4 _SnowInnActLift;
        half4 _SnowInnActSnowTint;

        // (r - b) / luminance of the baked light: the moon / clerestory beam sits near -2, the dim room fill and its tatami
        // bounce at 0.2-0.45, lamps and lamp pools 0.7-1.1; the bands are kept wide apart so bake noise never flips a texel
        half SnowInnWarmth(half3 c)
        {
            half lum = dot(c, half3(0.2126, 0.7152, 0.0722));
            return (c.r - c.b) / max(lum, 1e-3);
        }

        // C6-L2 light layers (rooms compiled with lightLayers "sun,sky,lamp"; the exterior keeps the warmth bands above):
        // Light.exr R / G / B = luminance of the sun / sky / lamp bakes; each act gives each layer a linear colour
        // (_SnowInnLayerSun / Sky / Lamp, w = 1 when set; unset = the dusk defaults below, so menus and captures without
        // the act look show dusk). _SnowInnLampEmit = gain - 1 on warm emission (lantern paper), _SnowInnGlassEmit = gain - 1
        // on cool emission (clerestory glass).
        half4 _SnowInnLayerSun;
        half4 _SnowInnLayerSky;
        half4 _SnowInnLayerLamp;
        half4 _SnowInnGlassEmit;
        half _SnowInnLampEmit;
        static const half3 SnowInnDuskSun = half3(1.55, 0.92, 0.52);
        static const half3 SnowInnDuskSky = half3(0.80, 0.74, 0.80);
        static const half3 SnowInnDuskLamp = half3(0.13, 0.08, 0.04);

        half3 SnowInnLayerCol(half4 g, half3 dusk) { return g.w > 0.5 ? g.rgb : dusk; }

        half3 SnowInnActGain(half w)
        {
            half3 g = lerp(_SnowInnActCool.rgb, _SnowInnActNeutral.rgb, smoothstep(-0.9, -0.2, w));
            return 1 + lerp(g, _SnowInnActWarm.rgb, smoothstep(0.50, 0.76, w));
        }
        TEXTURE2D(_Detail);
        SAMPLER(sampler_Detail);
        ENDHLSL

        Pass
        {
            Name "SnowInnCompiledForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            // 4.5, not 3.5: CALCULATE_TEXTURE2D_LOD (Frag) is CalculateLevelOfDetail on D3D11, which ps_4_0 cannot map
            // (the Windows build failed: "cannot map expression to ps_4_0 instruction set", 2026-12-05)
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                float2 uv0 : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 albedo : TEXCOORD1;   // rgb linear, a = emission / 8
                half fog : TEXCOORD2;
                float3 positionM : TEXCOORD3;   // object space x object scale (metres on the shell)
                float3 normalOS : TEXCOORD4;
                nointerpolation float cls : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.uv = input.uv0;
                float3 sc = float3(length(GetObjectToWorldMatrix()._m00_m10_m20), length(GetObjectToWorldMatrix()._m01_m11_m21),
                                   length(GetObjectToWorldMatrix()._m02_m12_m22));
                o.positionM = input.positionOS.xyz * sc;
                o.normalOS = input.normalOS;
                o.cls = input.uv1.x;
                #if UNITY_COLORSPACE_GAMMA
                o.albedo = half4(input.color.rgb, input.color.a);
                #else
                o.albedo = half4(SRGBToLinear(input.color.rgb), input.color.a);
                #endif
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            // triplanar sample of the tiling detail map, tiles per metre = scale
            half4 Tri(float3 p, float3 n, float scale)
            {
                float3 w = pow(abs(n), 4);
                w /= max(w.x + w.y + w.z, 1e-4);
                return SAMPLE_TEXTURE2D(_Detail, sampler_Detail, p.zy * scale) * w.x
                     + SAMPLE_TEXTURE2D(_Detail, sampler_Detail, p.xz * scale) * w.y
                     + SAMPLE_TEXTURE2D(_Detail, sampler_Detail, p.xy * scale) * w.z;
            }

            float Hash3(float3 p) { return frac(sin(dot(p, float3(127.1, 311.7, 74.7))) * 43758.5453); }

            // albedo multiplier per detail class (a few per cent: material, not noise)
            half3 Detail(float3 p, float3 n, float cls)
            {
                int k = (int)round(cls);
                if (k <= 0) return 1;
                half m = 0;
                if (k == 1) m = (Tri(p, n, 0.45).r - 0.5) * 0.12 + (Tri(p, n, 1.7).r - 0.5) * 0.05;     // plaster: +-6 % mottling
                else if (k == 2) m = (Tri(p, n, 1.25).g - 0.5) * 0.22;                                  // tatami: rush weave
                else if (k == 3) m = (Tri(p, n, 0.9).b - 0.5) * 0.28;                                   // wood: grain
                else if (k == 4)                                                                        // snow: swell + glints
                {
                    m = (Tri(p, n, 0.12).a - 0.5) * 0.12 + (Tri(p, n, 0.6).r - 0.5) * 0.04;
                    float3 cell = floor(p * 55);
                    m += step(0.9965, Hash3(cell)) * 0.6 * saturate(n.y);
                }
                else m = (Tri(p, n, 1.4).r - 0.5) * 0.2 + (Tri(p, n, 3.1).g - 0.5) * 0.08;           // stone: speckle
                return 1 + m * _DetailStrength;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                // review r1 P2: the exterior atlas has mips (far snow shimmered); islands are 4 texels apart, so never
                // go past mip 2 (neighbouring islands would bleed together). Rooms have no mips: this is mip 0 there.
                float lod = min(CALCULATE_TEXTURE2D_LOD(_Light, sampler_Light, input.uv), 2.0);
                half3 light = SAMPLE_TEXTURE2D_LOD(_Light, sampler_Light, input.uv, lod).rgb;
                half3 albedo = input.albedo.rgb * Detail(input.positionM, input.normalOS, input.cls);
                half3 emit = input.albedo.rgb * input.albedo.a * _EmitScale;
                half glassW = 1 - smoothstep(-0.6, -0.1, SnowInnWarmth(input.albedo.rgb));   // 1 = cool glass
                half lampShare;
                if (_Layered > 0.5)
                {
                    half3 sun = SnowInnLayerCol(_SnowInnLayerSun, SnowInnDuskSun);
                    half3 sky = SnowInnLayerCol(_SnowInnLayerSky, SnowInnDuskSky);
                    half3 lamp = SnowInnLayerCol(_SnowInnLayerLamp, SnowInnDuskLamp);
                    half3 lit = light.r * sun + light.g * sky + light.b * lamp;
                    lampShare = Luminance(light.b * lamp) / max(Luminance(lit), 1e-4);
                    light = lit;
                    emit *= lerp(1 + _SnowInnLampEmit, 1 + _SnowInnGlassEmit.rgb, glassW);
                }
                else
                {
                    half warmth = SnowInnWarmth(light);
                    light *= SnowInnActGain(warmth);
                    lampShare = smoothstep(0.50, 0.76, warmth);
                    // cool glass dims with the moon band (by its luminance, so the glass keeps its own blue)
                    emit *= lerp(1, 1 + dot(_SnowInnActCool.rgb, half3(0.2126, 0.7152, 0.0722)), glassW);
                }
                half3 c = albedo * (light * _Exposure * _Tint.rgb + _SnowInnActLift.rgb);
                // Recolour baked snow's diffuse light at the same luminance, retaining most of the amber in lamp pools.
                if ((int)round(input.cls) == 4)
                    c = lerp(c, Luminance(c) * _SnowInnActSnowTint.rgb, _SnowInnActSnowTint.a * (1 - .72h * lampShare));
                c += emit;
                c = MixFog(c, input.fog);
                return half4(c, 1);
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
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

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
                #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return positionCS;
            }

            half ShadowFrag() : SV_Target { return 0; }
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
                return half4(NormalizeNormalPerPixel(input.normalWS), 0);
            }
            ENDHLSL
        }
    }
}
