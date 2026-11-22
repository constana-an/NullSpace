// Chapter 5 Boullee props that move or are placed anywhere (Tools/Blender/ch5/props/build_props.py -> Art/Models/Ch5/
// Props: mirror, crank, shadow casters, pit-edge kit; Documentation/ArtBible/Chapter5_Props_A2.md). Same vertex layout
// as SHD_Boullee_Compiled (bgeom.py), but lit in real time, because the props turn and the shadow halls' light
// follows the mirror step:
//   COLOR      tint, sRGB bytes (linearised here)
//   TEXCOORD0  texture coordinates in repeats (_Tex0 Ashlar, _Tex1 Smooth; id 7 = tint only)
//   TEXCOORD1  x = ambient occlusion baked in Blender (prop + ground; no directional light is baked)
//   TEXCOORD2  x = texture id, y = surface mode: 4 stone, 5 bronze (metal), 6 mirror (polished metal)
// Stone: albedo (tint x texture / _TexMean) x (ambient SH x ao + main light x shadow). Metals: the tint is the
// specular colour; reflection probe (GlossyEnvironmentReflection) + a normalised Blinn-Phong highlight of the main light,
// scaled by ao. Receives and casts main-light shadows (the real shadows are decoration: the shadow-bridge surface draws
// its own CPU mask, contract §3.3). SRP Batcher compatible.
Shader "NullSpace/SHD_Boullee_Prop"
{
    Properties
    {
        [NoScaleOffset] _Tex0 ("Ashlar", 2D) = "white" {}
        [NoScaleOffset] _Tex1 ("Smooth", 2D) = "white" {}
        _TexMean ("Linear mean of the textures", Float) = 0.62
        _Ambient ("Ambient (SH) multiplier", Range(0, 4)) = 1
        _Sun ("Main light multiplier", Range(0, 4)) = 1
        _Exposure ("Exposure", Range(0.1, 8)) = 1
        _MetalSmoothness ("Bronze smoothness (mode 5)", Range(0, 1)) = 0.55
        _MirrorSmoothness ("Mirror smoothness (mode 6)", Range(0, 1)) = 0.96
        _MetalDiffuse ("Patina diffuse on metal", Range(0, 1)) = 0.25
        _Flash ("Refusal flash (per renderer, Rendering/BoulleeMirrorArt)", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half _TexMean;
            half _Ambient;
            half _Sun;
            half _Exposure;
            half _MetalSmoothness;
            half _MirrorSmoothness;
            half _MetalDiffuse;
            half _Flash;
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
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            TEXTURE2D(_Tex0); SAMPLER(sampler_Tex0);
            TEXTURE2D(_Tex1);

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

            half3 Texture(float id, float2 uv)
            {
                half3 t = _TexMean.xxx;
                [branch] if (id < 0.5) t = SAMPLE_TEXTURE2D(_Tex0, sampler_Tex0, uv).rgb;
                else if (id < 1.5) t = SAMPLE_TEXTURE2D(_Tex1, sampler_Tex0, uv).rgb;
                return t;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 n = normalize(input.normalWS);
                float3 v = normalize(_WorldSpaceCameraPos - input.positionWS);
                half ao = saturate(input.uvAo.z);
                float mode = input.id.y;
                half3 albedo = input.tint * Texture(input.id.x, input.uvAo.xy) / _TexMean;
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half ndl = saturate(dot(n, sun.direction));
                half3 direct = sun.color * (sun.shadowAttenuation * sun.distanceAttenuation * ndl) * _Sun;
                half3 ambient = SampleSH(n) * _Ambient;
                half3 c;
                [branch] if (mode < 4.5)
                {
                    c = albedo * (ambient * ao + direct * lerp(1.0h, ao, 0.35h));
                }
                else
                {
                    half smooth = mode > 5.5 ? _MirrorSmoothness : _MetalSmoothness;
                    half rough = 1.0h - smooth;
                    half nv = saturate(dot(n, v));
                    half3 f = albedo + (1.0h - albedo) * pow(1.0h - nv, 5.0h);
                    half3 env = GlossyEnvironmentReflection(reflect(-v, n), rough, ao);
                    float3 h = SafeNormalize(sun.direction + v);
                    half p = exp2(11.0h * smooth + 1.0h);
                    half spec = (p + 8.0h) / (8.0h * PI) * pow(saturate(dot(n, h)), p);
                    c = env * f * _Ambient + direct * f * spec * ao
                      + albedo * _MetalDiffuse * (ambient * ao + direct);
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
