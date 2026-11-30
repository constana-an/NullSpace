// Chapter 5 Boullee props that move or are placed anywhere (Tools/Blender/ch5/props/build_props.py -> Art/Models/Ch5/
// Props: mirror, crank, shadow casters, pit-edge kit; Documentation/ArtBible/Chapter5_Props_A2.md). Same vertex layout
// as SHD_Boullee_Compiled (bgeom.py), but lit in real time, because the props turn and the shadow halls' light
// follows the mirror step:
//   COLOR      tint, sRGB bytes (linearised here)
//   TEXCOORD0  texture coordinates in repeats (_Tex0 Ashlar, _Tex1 Smooth; id 7 = tint only)
//   TEXCOORD1  x = ambient occlusion baked in Blender (prop + ground; no directional light is baked)
//   TEXCOORD2  x = texture id (0 Ashlar, 1 Smooth, 4 Dark, 7 none), y = surface mode: 4 stone, 5 bronze (metal),
//              6 mirror (polished metal), 7 polished dark stone (A4: diffuse + a clear-coat reflection of the probe),
//              3 tooled stone (c5-look3: stone lit through _Tool, the hand-tooling trim map baked in Blender,
//              props/bake_tooling.py; the geometry is flat; the tooling fades out with distance)
// _BaseColor (A4): alpha 0 = use the vertex tint; a per-renderer property block with alpha 1 replaces the tint (the
// door frames are gameplay renderers: CONNECT / FOLD flash them through _BaseColor, as on the greybox frames).
// Stone: albedo (tint x texture / _TexMean) x (ambient SH x ao + main light x shadow) plus a dielectric reflection at the
// texture's roughness (alpha, A4). Metals: the tint is the specular colour (brass F0 ~ 244,228,173; patina >= 180),
// roughness 0.25-0.45 from the texture alpha; reflection probe (GlossyEnvironmentReflection) + a normalised Blinn-Phong highlight of the main light,
// scaled by ao. Receives and casts main-light shadows (the real shadows are decoration: the shadow-bridge surface draws
// its own CPU mask, contract §3.3). A5: brass reflections are hue-clamped to the brass F0 (no green cast from the
// probe). SRP Batcher compatible.
Shader "NullSpace/SHD_Boullee_Prop"
{
    Properties
    {
        [NoScaleOffset] _Tex0 ("Ashlar", 2D) = "white" {}
        [NoScaleOffset] _Tex1 ("Smooth", 2D) = "white" {}
        [NoScaleOffset] _Tex4 ("Dark stone", 2D) = "white" {}
        [NoScaleOffset] _Tool ("c5-look3: hand tooling (RG normal, B AO; linear) for mode 3", 2D) = "bump" {}
        _ToolTile ("c5-look3: tooling repeats per texture repeat (u, v); z = strength, w = fade-out distance (m)", Vector) = (1, 1, 1, 14)
        _BaseColor ("Tint override (alpha 1 = on; flashes)", Color) = (0, 0, 0, 0)
        _PolishRoughness ("Polished stone roughness (mode 7)", Range(0, 1)) = 0.1
        _TexMean ("Linear mean of the textures", Float) = 0.62
        _Ambient ("Ambient (SH) multiplier", Range(0, 4)) = 1
        _AmbientGrey ("A14: ambient made neutral grey (same luminance), 0 = as sampled", Range(0, 1)) = 0
        _Sun ("Main light multiplier", Range(0, 4)) = 1
        _Exposure ("Exposure", Range(0.1, 8)) = 1
        _MetalSmoothness ("Bronze smoothness (mode 5)", Range(0, 1)) = 0.55
        _MirrorSmoothness ("Mirror smoothness (mode 6)", Range(0, 1)) = 0.96
        _MetalDiffuse ("Patina diffuse on metal", Range(0, 1)) = 0.08
        _Flash ("Refusal flash (per renderer, Rendering/BoulleeMirrorArt)", Range(0, 1)) = 0
        _Lamps ("A11: share of the door lamps this material takes (the plaque: the compiled attic round it ignores them)", Range(0, 1)) = 1
        _MirrorReflOn ("A11: mirror face uses the planar reflection (per renderer, Rendering/BoulleeMirrorReflection)", Float) = 0
        [NoScaleOffset] _MirrorReflTex ("A11: planar reflection (set per renderer)", 2D) = "black" {}
        _MirrorReflRect ("A15: the screen rectangle the reflection covers (x0, y0, 1/w, 1/h; flipped x; per renderer)", Vector) = (0, 0, 1, 1)
        _MirrorAir ("A14: planar reflection seen through the hall's air: x = shift to the sunlit air's warm white, y = veil", Vector) = (0.55, 0.05, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half _TexMean;
            half _Ambient;
            half _AmbientGrey;
            half _Sun;
            half _Exposure;
            half _MetalSmoothness;
            half _MirrorSmoothness;
            half _MetalDiffuse;
            half _Flash;
            half _MirrorReflOn;
            float4 _MirrorReflRect;
            half4 _MirrorAir;
            half _Lamps;
            half4 _BaseColor;
            half _PolishRoughness;
            float4 _ToolTile;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "BoulleePropForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            // A10 (Ch5_A10_Plan P0.1): the renderer is Forward+, where unity_SpecCube0 is only the sky; the probes (the
            // room's and the mirror's own) are reached through the cluster loop / blending with the position overload
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #define PROBE_ENV(r, rough, occ) GlossyEnvironmentReflection(r, input.positionWS, rough, occ, GetNormalizedScreenSpaceUV(input.positionCS))

            TEXTURE2D(_Tex0); SAMPLER(sampler_Tex0);
            TEXTURE2D(_Tex1);
            TEXTURE2D(_Tex4);
            TEXTURE2D(_Tool);
            TEXTURE2D(_MirrorReflTex); SAMPLER(sampler_MirrorReflTex);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                float2 uv0 : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
                float2 uv2 : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 uvAo : TEXCOORD0;              // xy texture, z ao
                nointerpolation float2 id : TEXCOORD1;
                half3 tint : TEXCOORD2;
                float3 positionWS : TEXCOORD3;
                float3 normalWS : TEXCOORD4;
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
                o.uvAo = float3(input.uv0, input.uv1.x);
                o.id = input.uv2;
                #if UNITY_COLORSPACE_GAMMA
                o.tint = input.color.rgb;
                #else
                o.tint = SRGBToLinear(input.color.rgb);
                #endif
                return o;
            }

            half4 Texture(float id, float2 uv)
            {
                half4 t = half4(_TexMean.xxx, 0.64h);
                [branch] if (id < 0.5) t = SAMPLE_TEXTURE2D(_Tex0, sampler_Tex0, uv);
                else if (id < 1.5) t = SAMPLE_TEXTURE2D(_Tex1, sampler_Tex0, uv);
                else if (id > 3.5 && id < 4.5) t = SAMPLE_TEXTURE2D(_Tex4, sampler_Tex0, uv);
                return t;
            }

            // c5-look3: the tooling normal in world space, tangent frame from screen derivatives (props have no tangents)
            float3 ToolNormal(float3 n, float3 p, float2 uv, half2 rg, half strength)
            {
                float3 dp1 = ddx(p), dp2 = ddy(p);
                float2 du1 = ddx(uv), du2 = ddy(uv);
                float3 dp2perp = cross(dp2, n), dp1perp = cross(n, dp1);
                float3 t = dp2perp * du1.x + dp1perp * du2.x;
                float3 b = dp2perp * du1.y + dp1perp * du2.y;
                float inv = rsqrt(max(max(dot(t, t), dot(b, b)), 1e-20));
                float2 xy = (rg * 2.0 - 1.0) * strength;
                float z = sqrt(saturate(1.0 - dot(xy, xy)));
                return normalize(t * inv * xy.x + b * inv * xy.y + n * z);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 n = normalize(input.normalWS);
                float3 v = normalize(_WorldSpaceCameraPos - input.positionWS);
                half ao = saturate(input.uvAo.z);
                float mode = input.id.y;
                if (mode > 2.5 && mode < 3.5)   // not [branch]: the tooling takes screen derivatives
                {
                    float2 tuv = input.uvAo.xy * _ToolTile.xy;
                    half4 tool = SAMPLE_TEXTURE2D(_Tool, sampler_Tex0, tuv);
                    half near = (half)saturate(1.0 - distance(_WorldSpaceCameraPos, input.positionWS) / max(_ToolTile.w, 1e-3));
                    half k = (half)_ToolTile.z * near;
                    n = ToolNormal(n, input.positionWS, tuv, tool.rg, k);
                    ao *= lerp(1.0h, tool.b, k);
                }
                half3 tint = _BaseColor.a > 0.5h ? _BaseColor.rgb : input.tint;
                half4 tex = Texture(input.id.x, input.uvAo.xy);
                half3 albedo = tint * tex.rgb / _TexMean;
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half ndl = saturate(dot(n, sun.direction));
                half3 direct = sun.color * (sun.shadowAttenuation * sun.distanceAttenuation * ndl) * _Sun;
                half3 ambient = SampleSH(n) * _Ambient;
                ambient = lerp(ambient, dot(ambient, half3(0.2126h, 0.7152h, 0.0722h)).xxx, _AmbientGrey);
                // A7 (Ch5_A7_Plan P2.1): the night rooms' door lamps (BoulleeDoorStyle.DoorLamps, unshadowed point
                // lights) light the brass frames, the enamel linings and the plaques; the compiled shell ignores them
                half3 lamps = 0;
                #if defined(_ADDITIONAL_LIGHTS)
                {
                    InputData inputData = (InputData)0;
                    inputData.positionWS = input.positionWS;
                    inputData.normalWS = n;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                    half4 shadowMask = half4(1, 1, 1, 1);
                    uint pixelLightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light l = GetAdditionalLight(lightIndex, input.positionWS, shadowMask);
                        lamps += l.color * (l.distanceAttenuation * saturate(dot(n, l.direction) * 0.75h + 0.25h));
                    LIGHT_LOOP_END
                }
                #endif
                lamps *= _Lamps;
                ambient += lamps;
                half3 c;
                [branch] if (mode < 4.5)
                {
                    // stone (A4): matte, with a roughness-aware dielectric reflection of the room (texture alpha)
                    half nv = saturate(dot(n, v));
                    half fres = 0.035h + (max(1.0h - tex.a, 0.035h) - 0.035h) * pow(1.0h - nv, 5.0h);
                    half3 env = PROBE_ENV(reflect(-v, n), tex.a, ao);
                    c = albedo * (ambient * ao + direct * lerp(1.0h, ao, 0.35h)) * (1.0h - fres) + env * _Ambient * fres;
                }
                else if (mode > 6.5)
                {
                    half nv = saturate(dot(n, v));
                    half fres = 0.045h + 0.955h * pow(1.0h - nv, 5.0h);
                    half3 env = PROBE_ENV(reflect(-v, n), min(_PolishRoughness + tex.a * 0.5h, tex.a), ao);
                    float3 h = SafeNormalize(sun.direction + v);
                    half spec = 30.0h * pow(saturate(dot(n, h)), 300.0h);
                    c = albedo * (ambient * ao + direct) * (1.0h - fres) + (env * _Ambient + direct * spec * ao) * fres;
                }
                else
                {
                    // brass (A4 look-dev rules §1): roughness 0.25-0.45 from the texture's alpha (worn high spots
                    // smoother); the mirror stays polished
                    half metalRough = lerp(0.25h, 0.45h, saturate((tex.a - 0.52h) / 0.24h));
                    half smooth = mode > 5.5 ? _MirrorSmoothness : lerp(1.0h - metalRough, _MetalSmoothness, 0.0h);
                    half rough = 1.0h - smooth;
                    half nv = saturate(dot(n, v));
                    half3 f = albedo + (1.0h - albedo) * pow(1.0h - nv, 5.0h);
                    half3 env = PROBE_ENV(reflect(-v, n), rough, ao);
                    // A11 (Ch5_A11_Plan P1.4): the mirror face samples a planar reflection when one is bound (the hall
                    // rendered from the eye mirrored in the face's plane, HDR, before post): sharp, the skylight's frame
                    // reads. The texture is the reflection flipped left to right (a proper camera); x is flipped back.
                    // Its radiance is the scene's own, so it is not scaled by _Ambient like the probe.
                    bool planar = mode > 5.5 && _MirrorReflOn > 0.5h;
                    if (planar)
                    {
                        float2 suv = GetNormalizedScreenSpaceUV(input.positionCS);
                        // A15: the reflection is rendered only over the face's screen rectangle (BoulleeMirrorReflection)
                        float2 ruv = (float2(1.0 - suv.x, suv.y) - _MirrorReflRect.xy) * _MirrorReflRect.zw;
                        env = SAMPLE_TEXTURE2D(_MirrorReflTex, sampler_MirrorReflTex, ruv).rgb / max(_Ambient, 1e-3h);
                        // A14 (Ch5_A14_Plan P1.3): the reflection camera renders no sun shaft and no haze, so the sky in
                        // the mirror was a saturated cyan square while the skylight seen directly, through the shaft's
                        // sunlit air, reads warm white. The reflected light takes that air: its hue shifts toward the
                        // shaft's warm white with its brightness, plus a faint veil
                        half eL = dot(env, half3(0.2126h, 0.7152h, 0.0722h));
                        half bright = saturate(eL * 1.5h);
                        env = lerp(env, eL * half3(1.04h, 0.97h, 0.86h), _MirrorAir.x * bright);
                        env += half3(1.0h, 0.85h, 0.66h) * _MirrorAir.y;
                    }
                    // A5 (review ③): the probe sees cool sky / grey stone; tinted by a yellow F0 that reads green. Brass
                    // keeps the reflection's brightness but takes its hue from its own F0 (hue 40-50 deg); only 20 % of
                    // the reflected colour survives. The mirror (mode 6) reflects true colours.
                    if (mode < 5.5)
                    {
                        half envL = dot(env, half3(0.2126h, 0.7152h, 0.0722h));
                        env = lerp(envL.xxx, env, 0.2h);
                        // A7 (P3.5): dark verdigris in the recesses (low baked AO), not a uniform yellow metal
                        half patina = 1.0h - saturate(ao * 2.4h - 0.25h);
                        albedo = lerp(albedo, half3(0.10h, 0.16h, 0.13h), patina * 0.8h);
                        f = albedo + (1.0h - albedo) * pow(1.0h - nv, 5.0h);
                    }
                    float3 h = SafeNormalize(sun.direction + v);
                    half p = exp2(11.0h * smooth + 1.0h);
                    half spec = (p + 8.0h) / (8.0h * PI) * pow(saturate(dot(n, h)), p);
                    c = env * f * _Ambient + direct * f * spec * ao
                      + albedo * _MetalDiffuse * (ambient * ao + direct) + lamps * f * 0.45h * ao;
                }
                c = lerp(c, half3(0.78h, 0.04h, 0.03h) * 2.2h, _Flash);   // Signal Red, refusal (contract §3.1.4)
                return half4(c * _Exposure, 1);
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
            struct A { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Vd { float4 positionCS : SV_POSITION; };
            Vd DepthVert(A i) { Vd o; UNITY_SETUP_INSTANCE_ID(i); o.positionCS = TransformObjectToHClip(i.positionOS.xyz); return o; }
            half DepthFrag(Vd i) : SV_Target { return 0; }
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
            #pragma vertex DNVert
            #pragma fragment DNFrag
            #pragma multi_compile_instancing
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Vd { float4 positionCS : SV_POSITION; float3 n : TEXCOORD0; };
            Vd DNVert(A i) { Vd o; UNITY_SETUP_INSTANCE_ID(i); o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.n = TransformObjectToWorldNormal(i.normalOS); return o; }
            half4 DNFrag(Vd i) : SV_Target { return half4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
}
