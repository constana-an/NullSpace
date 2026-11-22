// Chapter 5 compiled Boullee room (Boullee_v1: Tools/Blender/ch5/boullee/compile_boullee_room.py, Editor/BoulleeLevelStyle.cs).
// Vertex layout written by the Blender compiler (bgeom.py):
//   COLOR      tint, sRGB bytes (linearised here)
//   TEXCOORD0  texture coordinates in repeats
//   TEXCOORD1  light-map atlas (Light.exr: linear half-float irradiance from Cycles) | mode 4: red, green of the corner light
//   TEXCOORD2  x = texture id (0..3 = _Tex0.._Tex3, 7 = none), y = surface mode
//   TEXCOORD3  x = blue of the per-corner light (mode 4), y = finish (A4): 0 matte limestone, 1 polished dark stone,
//              2 honed.
// A4 surface model (Documentation/ArtBible/Ch5_A4_Blender_Lookdev_Rules.md §1): each texture's alpha is roughness
// (ashlar ~0.69-0.88, smooth 0.52-0.76, floors 0.42-0.72, dark 0.24-0.39); every stone is a dielectric (F0 0.035,
// polished 0.045) with roughness-aware Fresnel: the room's reflection probe at that roughness plus GGX specular of the
// real-time main light. Polished dark stone therefore reads glossy, limestone matte, floors in between.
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
        [NoScaleOffset] _Tex4 ("Dark stone", 2D) = "white" {}
        _Polish ("Polished stone reflection", Range(0, 2)) = 1
        _PolishRoughness ("Polished stone roughness floor", Range(0, 1)) = 0.12
        _PitFade ("Real-time light fade below y (x = world y, y = metres)", Vector) = (-10000, 1, 0, 0)
        _TexMean ("Linear mean of the textures", Float) = 0.62
        _Exposure ("Exposure", Range(0.1, 8)) = 1
        _Emissive ("Emissive multiplier (mode 1)", Range(0, 100)) = 24
        _UnlitLight ("Light for unlit surfaces (mode 2)", Range(0, 8)) = 1.5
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
            half _RealtimeSun;
            half _Polish;
            half _PolishRoughness;
            float4 _PitFade;
        CBUFFER_END

        TEXTURE2D(_Light); SAMPLER(sampler_Light);
        TEXTURE2D(_Tex0); SAMPLER(sampler_Tex0);
        TEXTURE2D(_Tex1);
        TEXTURE2D(_Tex2); SAMPLER(sampler_Tex2);
        TEXTURE2D(_Tex3);
        TEXTURE2D(_Tex4);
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
                float4 uvTex : TEXCOORD0;      // z = blue of the corner light, w = finish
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
                o.uvTex = float4(input.uv0, input.uv3.x, input.uv3.y);
                o.uvLight = input.uv1;
                o.id = input.uv2;
                #if UNITY_COLORSPACE_GAMMA
                o.tint = input.color.rgb;
                #else
                o.tint = SRGBToLinear(input.color.rgb);
                #endif
                return o;
            }

            // rgb = stone value (sRGB-encoded, normalised to _TexMean), a = roughness (linear data, A4)
            half4 Texture(float id, float2 uv)
            {
                [branch] if (id < 0.5) return SAMPLE_TEXTURE2D(_Tex0, sampler_Tex0, uv);
                [branch] if (id < 1.5) return SAMPLE_TEXTURE2D(_Tex1, sampler_Tex0, uv);
                [branch] if (id < 2.5) return SAMPLE_TEXTURE2D(_Tex2, sampler_Tex2, uv);   // clamped, not tiling
                [branch] if (id < 3.5) return SAMPLE_TEXTURE2D(_Tex3, sampler_Tex0, uv);
                [branch] if (id < 4.5) return SAMPLE_TEXTURE2D(_Tex4, sampler_Tex0, uv);
                return half4(_TexMean.xxx, 0.8h);
            }

            // GGX / Smith (height-correlated, approximated) specular for the real-time main light
            half GGXSpec(half3 n, half3 v, half3 l, half rough)
            {
                half3 h = SafeNormalize(v + l);
                half a = max(rough * rough, 0.002h);
                half a2 = a * a;
                half nh = saturate(dot(n, h)), nv = saturate(dot(n, v)) + 1e-4h, nl = saturate(dot(n, l));
                half d = nh * nh * (a2 - 1.0h) + 1.0h;
                half D = a2 / (PI * d * d + 1e-5h);
                half Vis = 0.5h / (nl * (nv * (1.0h - a) + a) + nv * (nl * (1.0h - a) + a) + 1e-5h);
                return D * Vis * nl;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float mode = input.id.y;
                [branch] if (mode > 0.5 && mode < 1.5) return half4(input.tint * _Emissive, 1);
                [branch] if (mode > 1.5 && mode < 2.5) return half4(input.tint * _UnlitLight, 1);
                half4 tex = Texture(input.id.x, input.uvTex.xy);
                half3 albedo = input.tint * tex.rgb / _TexMean;
                half rough = tex.a;
                float finish = input.uvTex.w;
                bool polished = finish > 0.5 && finish < 1.5;
                if (polished) rough = min(rough, _PolishRoughness + tex.a * 0.5h);
                else if (finish > 1.5) rough *= 0.85h;                                    // honed
                half f0 = polished ? 0.045h : 0.035h;                                      // dielectric stone
                half3 light = mode > 3.5 ? half3(input.uvLight, input.uvTex.z)
                                         : SAMPLE_TEXTURE2D(_Light, sampler_Light, input.uvLight).rgb;
                float3 n = normalize(input.normalWS);
                float3 v = normalize(_WorldSpaceCameraPos - input.positionWS);
                half nv = saturate(dot(n, v));
                // Fresnel with roughness (rough stone barely brightens at grazing angles)
                half fres = f0 + (max(1.0h - rough, f0) - f0) * pow(1.0h - nv, 5.0h);
                half3 spec = 0;
                [branch] if (_RealtimeSun > 0.001)
                {
                    Light ml = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                    half ndl = saturate(dot(n, ml.direction));
                    // the mirror's light reaches only the top of a deep pit: it fades out below the shadow surface
                    half depthFade = saturate(1.0 - (_PitFade.x - input.positionWS.y) / max(_PitFade.y, 1e-3));
                    half3 radiance = ml.color * (ml.shadowAttenuation * _RealtimeSun * depthFade);
                    light += radiance * ndl;
                    spec += radiance * GGXSpec(n, v, ml.direction, rough) * f0;
                }
                half3 c = albedo * light * (1.0h - fres);
                // probe reflection of the room for every stone, by its own roughness; the probe sees a baked room, so
                // it is scaled by this surface's own light (a sill in shadow does not mirror the sunlit hall)
                half lum = dot(light, half3(0.3h, 0.5h, 0.2h));
                half3 env = GlossyEnvironmentReflection(reflect(-v, n), rough, 1.0h);
                c += env * fres * saturate(0.25h + lum) * (polished ? _Polish : 1.0h);
                c += spec;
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
