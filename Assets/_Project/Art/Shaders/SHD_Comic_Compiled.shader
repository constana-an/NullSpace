// Chapter 3 compiled comic room (Comic_v2: Tools/Blender/comic/compile_comic_room.py, Editor/ComicCompiledStyle.cs).
// The Blender compiler models the room (walls, dado, checker floor, beams, frames, props) with:
//   vertex colour  = flat albedo, sRGB bytes (FBX vertex colours are not converted by Unity: linearised here)
//   UV0            = light-mask atlas: _LightMask R = room-fixed key light (N.L, hard shadows from props), G = lamp
//   UV1            = (outline id / 32, surface mode)
// Exactly one shade step, as SHD_Comic_Toon: lit = baked key above _KeyThreshold or baked lamp above _LampThreshold
// (mode 0), always lit (mode 1: plates, sky, bulbs), or N.L of the world key light (mode 2: the outside of the box).
// The bake is in room space, so a rotating room keeps its tones after it turns. Real-time objects' hard shadows from
// the world key light (crates) are cut into the lit tone as well. Shade = albedo x lerp(1, _ShadeMul, depth) in display
// space, depth = vertex colour alpha (1 = the full step; compiled crates 0.5: cpalette.SHADE_DEPTH).
// The threshold is anti-aliased over one pixel (fwidth), so a baked shadow edge stays a clean line.
// DepthNormals writes the outline id into the normals alpha for the comic edge pass (colour boundaries get ink).
// SRP Batcher compatible.
Shader "NullSpace/SHD_Comic_Compiled"
{
    Properties
    {
        _LightMask ("Light mask (R key, G lamp)", 2D) = "white" {}
        _KeyThreshold ("Key lit above", Range(0, 1)) = 0.12
        _LampThreshold ("Lamp lit above", Range(0, 1.01)) = 0.5
        _WorldThreshold ("World N.L lit above (mode 2)", Range(-1, 1)) = 0.1
        _ShadeMul ("Shade multiplier (display values)", Vector) = (0.79, 0.80, 0.93, 1)
        _ReceiveWorldShadows ("Cut real-time shadows into the lit tone", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _LightMask_ST;
            half _KeyThreshold;
            half _LampThreshold;
            half _WorldThreshold;
            float4 _ShadeMul;
            half _ReceiveWorldShadows;
        CBUFFER_END
        TEXTURE2D(_LightMask);
        SAMPLER(sampler_LightMask);
        ENDHLSL

        Pass
        {
            Name "ComicCompiledForward"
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
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                nointerpolation float mode : TEXCOORD3;
                half4 albedo : TEXCOORD4;   // rgb display (sRGB) values, a = shade depth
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
                o.uv = input.uv0;
                o.mode = input.uv1.y;
                o.albedo = input.color;
                return o;
            }

            // 1 when v > t, anti-aliased over one screen pixel of v
            half Above(half v, half t)
            {
                half w = max(fwidth(v) * 0.75, 1e-4);
                return saturate((v - t) / w + 0.5);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half lit = 1.0;
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                if (input.mode < 0.5)
                {
                    half2 m = SAMPLE_TEXTURE2D(_LightMask, sampler_LightMask, input.uv).rg;
                    lit = max(Above(m.r, _KeyThreshold), Above(m.g, _LampThreshold));
                    half world = lerp(1.0, step(0.5, mainLight.shadowAttenuation), _ReceiveWorldShadows);
                    lit *= world;
                }
                else if (input.mode > 1.5)
                {
                    float ndl = dot(normalize(input.normalWS), mainLight.direction);
                    lit = step(_WorldThreshold, ndl);
                }
                half3 shade = input.albedo.rgb * lerp(1.0, _ShadeMul.rgb, input.albedo.a);
                half3 display = lerp(shade, input.albedo.rgb, lit);
                #if UNITY_COLORSPACE_GAMMA
                return half4(display, 1);
                #else
                return half4(SRGBToLinear(display), 1);
                #endif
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

        // Normals + outline id (alpha) for the comic outline.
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
                float2 uv1 : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                nointerpolation float id : TEXCOORD1;
            };

            Varyings NormalsVert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.id = input.uv1.x;
                return o;
            }

            half4 NormalsFrag(Varyings input) : SV_Target
            {
                return half4(NormalizeNormalPerPixel(input.normalWS), input.id);
            }
            ENDHLSL
        }
    }
}
