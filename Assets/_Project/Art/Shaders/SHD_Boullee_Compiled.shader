// Chapter 5 compiled Boullee room (Boullee_v1: Tools/Blender/ch5/boullee/compile_boullee_room.py, Editor/BoulleeLevelStyle.cs).
// Vertex layout written by the Blender compiler (bgeom.py):
//   COLOR      tint, sRGB bytes (linearised here)
//   TEXCOORD0  texture coordinates in repeats
//   TEXCOORD1  light-map atlas (Light.exr: linear half-float irradiance from Cycles) | mode 4: red, green of the corner light
//   TEXCOORD2  x = texture id (0..3 = _Tex0.._Tex3, 7 = none), y = surface mode
//   TEXCOORD3  x = blue of the per-corner light (mode 4)
// Modes: 0 baked = albedo x light map; 1 emissive = tint x _Emissive (star holes: HDR, bloom picks them up);
//        2 unlit = tint x _UnlitLight (the sky seen through the oculus); 4 vertex-lit = albedo x per-corner light.
// Albedo = tint x texture / _TexMean (the Blender textures are normalised to that linear mean, so the tint is the
// surface's average colour). Output is linear HDR x _Exposure: the level's Volume (ACES, bloom) tone-maps it together
// with the real-time gameplay objects. Rooms are baked; a shadow hall (manifest realtimeSun) also adds the scene's main
// light x its real-time shadows x _RealtimeSun: the mirror's reflected sun (Rendering/BoulleeMirrorLight), so the
// piers' real shadows on the banks continue the bridge the shadow surface draws. _RealtimeSun 0 = fully baked (every
// other room). The shell itself casts no shadow (no ShadowCaster pass). SRP Batcher compatible.
Shader "NullSpace/SHD_Boullee_Compiled"
{
    Properties
    {
        [NoScaleOffset] _Light ("Light map (linear HDR)", 2D) = "white" {}
        [NoScaleOffset] _Tex0 ("Ashlar", 2D) = "white" {}
        [NoScaleOffset] _Tex1 ("Smooth", 2D) = "white" {}
        [NoScaleOffset] _Tex2 ("Hall floor", 2D) = "white" {}
        [NoScaleOffset] _Tex3 ("Slab", 2D) = "white" {}
        _TexMean ("Linear mean of the textures", Float) = 0.62
        _Exposure ("Exposure", Range(0.1, 8)) = 1
        _Emissive ("Emissive multiplier (mode 1)", Range(0, 100)) = 24
        _UnlitLight ("Light for unlit surfaces (mode 2)", Range(0, 8)) = 1.5
        _Sheen ("Floor sheen (texture ids 2, 3)", Range(0, 1)) = 0.25
        _RealtimeSun ("Real-time main light (shadow halls)", Range(0, 4)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half _TexMean;
            half _Exposure;
            half _Emissive;
            half _UnlitLight;
            half _Sheen;
            half _RealtimeSun;
        CBUFFER_END

        TEXTURE2D(_Light); SAMPLER(sampler_Light);
        TEXTURE2D(_Tex0); SAMPLER(sampler_Tex0);
        TEXTURE2D(_Tex1);
        TEXTURE2D(_Tex2); SAMPLER(sampler_Tex2);
        TEXTURE2D(_Tex3);
        ENDHLSL

        Pass
        {
            Name "BoulleeCompiledForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                float2 uv0 : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
                float2 uv2 : TEXCOORD2;
                float2 uv3 : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 uvTex : TEXCOORD0;      // z = blue of the corner light
                float2 uvLight : TEXCOORD1;
                nointerpolation float2 id : TEXCOORD2;
                half3 tint : TEXCOORD3;
                float3 positionWS : TEXCOORD4;
                float3 normalWS : TEXCOORD5;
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
                o.uvTex = float3(input.uv0, input.uv3.x);
                o.uvLight = input.uv1;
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
                [branch] if (id < 0.5) return SAMPLE_TEXTURE2D(_Tex0, sampler_Tex0, uv).rgb;
                [branch] if (id < 1.5) return SAMPLE_TEXTURE2D(_Tex1, sampler_Tex0, uv).rgb;
                [branch] if (id < 2.5) return SAMPLE_TEXTURE2D(_Tex2, sampler_Tex2, uv).rgb;   // clamped, not tiling
                [branch] if (id < 3.5) return SAMPLE_TEXTURE2D(_Tex3, sampler_Tex0, uv).rgb;
                return _TexMean.xxx;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float mode = input.id.y;
                [branch] if (mode > 0.5 && mode < 1.5) return half4(input.tint * _Emissive, 1);
                [branch] if (mode > 1.5 && mode < 2.5) return half4(input.tint * _UnlitLight, 1);
                half3 albedo = input.tint * Texture(input.id.x, input.uvTex.xy) / _TexMean;
                half3 light = mode > 3.5 ? half3(input.uvLight, input.uvTex.z)
                                         : SAMPLE_TEXTURE2D(_Light, sampler_Light, input.uvLight).rgb;
                [branch] if (_RealtimeSun > 0.001)
                {
                    Light ml = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                    half ndl = saturate(dot(normalize(input.normalWS), ml.direction));
                    light += ml.color * (ndl * ml.shadowAttenuation * _RealtimeSun);
                }
                half3 c = albedo * light;
                // polished floor: a soft grazing-angle lift scaled by the light that falls on it (no real reflection)
                [branch] if (input.id.x > 1.5 && input.id.x < 3.5)
                {
                    float3 v = normalize(_WorldSpaceCameraPos - input.positionWS);
                    half f = pow(1.0 - saturate(dot(normalize(input.normalWS), v)), 4.0);
                    c += light * (_Sheen * f * 0.35);
                }
                return half4(c * _Exposure, 1);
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
            struct A { float4 positionOS : POSITION; };
            struct Vd { float4 positionCS : SV_POSITION; };
            Vd DepthVert(A i) { Vd o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); return o; }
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
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Vd { float4 positionCS : SV_POSITION; float3 n : TEXCOORD0; };
            Vd DNVert(A i) { Vd o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.n = TransformObjectToWorldNormal(i.normalOS); return o; }
            half4 DNFrag(Vd i) : SV_Target { return half4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
}
