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
        [HideInInspector] _BathOrigin ("Decorative bath origin and enable", Vector) = (0,0,0,0)
        [HideInInspector] _BathHalfSize ("Decorative bath half size", Vector) = (0,0,0,0)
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
            float4 _BathOrigin;
            float4 _BathHalfSize;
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
                float3 bath : TEXCOORD6;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.bath = p.positionWS - _BathOrigin.xyz;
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

            // Snow is anchored to the shell, even when the room turns. A crystal fades to zero
            // at its cell boundary and disappears before a pixel spans a whole cell.
            float SnowCrystal(float2 metres)
            {
                float2 q = metres * 55.0;
                float2 footprint = fwidth(q);
                float visibility = 1.0 - smoothstep(0.18, 0.75, max(footprint.x, footprint.y));
                float2 delta = frac(q) - 0.5;
                float shape = 1.0 - smoothstep(0.015, 0.24, dot(delta, delta));
                // Integer hash avoids the large-argument sin error on distant geometry.
                uint2 cell = asuint((int2)floor(q));
                uint seed = cell.x * 0x9e3779b9u + cell.y * 0x85ebca6bu;
                seed = (seed ^ (seed >> 16)) * 0x7feb352du;
                seed ^= seed >> 15;
                return visibility * shape * smoothstep(0.986, 1.0, (seed & 65535u) / 65535.0);
            }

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
                    m += SnowCrystal(p.xz) * 0.48 * saturate(n.y);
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
                {
                    c = lerp(c, Luminance(c) * _SnowInnActSnowTint.rgb, _SnowInnActSnowTint.a * (1 - .72h * lampShare));
                    // Exposed caps catch the sky. Banks and eaves turn blue below the lip,
                    // leaving pools of warm light and the colour of the lanterns intact.
                    half skyFace = saturate(input.normalOS.y);
                    half3 snowGrade = lerp(half3(.76h, .86h, .98h), half3(1.03h, 1.04h, 1.05h), skyFace);
                    c *= lerp(snowGrade, half3(1, 1, 1), lampShare);
                }
                c += emit;
                [branch] if (_BathOrigin.w > .5)
                {
                    // Project the south shoji into the water. The hinge between panes
                    // follows the wall as the eye moves. All geometry and baked colours
                    // remain in place. There is no extra camera or texture lookup.
                    float3 b = input.bath;
                    float2 inset = _BathHalfSize.xy - abs(b.xz);
                    float border = min(inset.x, inset.y);
                    float3 eye = GetCameraPositionWS() - _BathOrigin.xyz;
                    float3 ray = b - eye;
                    float travel = max(0, b.z - _BathHalfSize.w) / max(.18, -ray.z);
                    float2 pane = b.xy + float2(ray.x, -ray.y) * travel;
                    pane.x -= _BathHalfSize.z;
                    float2 footprint = fwidth(pane);
                    float fade = 1-smoothstep(.04,.21,max(footprint.x, footprint.y));
                    if (border > .21 && b.y > -.28 && b.y < .07)
                    {
                        // Reflect the five 1.5 m bays and their transoms. Filter the small wooden
                        // divisions into the paper colour in the distance, before they become subpixel.
                        float wave = sin(10*b.z + 1.4*sin(2.2*b.x + 3.3*b.z));
                        float chop = sin(19*b.z - 3.7*b.x + .9*wave);
                        pane += float2(.052*wave+.022*chop,.079*wave+.044*chop) * fade;
                        float x = abs(frac(pane.x / 1.5 + .5) - .5)*1.5;
                        float y = pane.y - 1.10;
                        float bay = (1-smoothstep(.53,.695,x))*fade + .81*(1-fade);
                        float window = (1-smoothstep(.49,.73,abs(y))) * (1-smoothstep(3.48,3.78,abs(pane.x)))
                                     * smoothstep(.08,.60,-ray.z);
                        float2 bars = abs(frac(float2(x/.203,y/.211)+.5)-.5);
                        float2 grid = 1-smoothstep(.035,.23,bars);
                        float lattice = .28*grid.y + .14*grid.x + .18*(1-smoothstep(.01,.056,x));
                        float broad = .81 + .125*wave + .065*chop;
                        float reflected = window * bay * lerp(.74,broad,fade) * (1 - lerp(.06,lattice,fade));
                        half3 water = half3(.009,.046,.059) + half3(.010,.036,.038)*saturate(.55+b.z*.34+.09*wave);
                        half3 paper = lerp(half3(.49,.207,.06),half3(.57,.391,.187),smoothstep(-.6,.6,y));
                        water += paper*reflected*(1+_SnowInnLampEmit);
                        // Preserve the baked teal variation but suppress the fixed gold flecks.
                        water += min(c,half3(.022,.072,.065))*.23;
                        c = lerp(c,water,smoothstep(.21,.285,border));
                    }
                    // Warm light rakes the near lip; the stone gets cooler towards the floor.
                    float under = 1-smoothstep(-.64,-.20,b.y);
                    float contact = 1-smoothstep(.02,.52,abs(border));
                    c *= 1 - .37 * under * contact;
                    float poolside = smoothstep(.02,.19,-border) * (1-smoothstep(.21,1.42,-border));
                    float windowBand = 1-smoothstep(.31,.48,abs(frac((b.x-_BathHalfSize.z+.28*b.z)/1.5+.5)-.5));
                    c += half3(.066,.034,.014) * poolside * windowBand * (1-smoothstep(1.79,2.25,abs(b.x)))
                       * smoothstep(1.21,1.40,b.z) * (1-smoothstep(-.635,-.58,b.y));
                }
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
