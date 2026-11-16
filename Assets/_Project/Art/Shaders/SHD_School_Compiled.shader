// Chapter 4 compiled school room (School_v1: Tools/Blender/school/compile_school_room.py, Editor/SchoolLevelStyle.cs).
// Vertex layout written by the Blender compiler (sgeom.py):
//   COLOR      tint, sRGB bytes (FBX vertex colours are not converted by Unity: linearised here)
//   TEXCOORD0  metric texture coordinates (already divided by the texture's metres per repeat)
//   TEXCOORD1  light-map atlas (Light.exr: linear half-float irradiance from Cycles: sun, sky, room lamps, bounce)
//   TEXCOORD2  x = texture id (0..6 = _Tex0.._Tex6, 7 = none), y = surface mode
//   TEXCOORD3  x = blue of the per-vertex light (mode 4; its red and green are in TEXCOORD1)
// Modes: 0 baked = albedo x light map; 1 emissive = albedo x _Emissive (lamp tubes, EXIT boxes);
//        2 unlit = albedo x _UnlitLight (far exterior: its tint already carries a simple sun term);
//        3 sky = the dome's vertex colour + a warm glow toward the sun (no haze);
//        4 vertex-lit = albedo x light baked per vertex (fine parts: furniture, window bars, lamps, frames; their faces
//          are smaller than a light-map texel).
// Texture detail: albedo = lerp(texture average (lowest mip), texture, _Detail[id]) so plaster / paint mottling can be
// toned down without regenerating the textures. The dado paint (id 2) gets a small grazing-angle sheen (semi-gloss
// oil paint) scaled by its baked light. Distance haze (modes 0 and 2, beyond _HazeStart) pales the far field, warmer
// toward the sun.
// Albedo = texture x tint (both linear). The room is fully baked: no real-time light or shadow is read (contract §3),
// so the result is the same whichever rooms are culled. A filmic curve (Narkowicz ACES fit) maps the HDR result
// after _Exposure; real-time gameplay objects keep their own (untonemapped) look.
// Outdoor surfaces of a room (facade tile, texture id 3) are scaled by _FacadeLight = exterior exposure / the room's.
// SRP Batcher compatible.
Shader "NullSpace/SHD_School_Compiled"
{
    Properties
    {
        [NoScaleOffset] _Light ("Light map (linear HDR)", 2D) = "white" {}
        [NoScaleOffset] _Tex0 ("Terrazzo", 2D) = "white" {}
        [NoScaleOffset] _Tex1 ("Plaster", 2D) = "white" {}
        [NoScaleOffset] _Tex2 ("Dado paint", 2D) = "white" {}
        [NoScaleOffset] _Tex3 ("Facade tile", 2D) = "white" {}
        [NoScaleOffset] _Tex4 ("Ceiling", 2D) = "white" {}
        [NoScaleOffset] _Tex5 ("Desk wood", 2D) = "white" {}
        [NoScaleOffset] _Tex6 ("Blackboard", 2D) = "white" {}
        _Exposure ("Exposure", Range(0.1, 8)) = 1.6
        _Emissive ("Emissive multiplier (mode 1)", Range(0, 20)) = 4
        _UnlitLight ("Light for unlit surfaces (mode 2)", Range(0, 4)) = 1
        _Saturation ("Saturation after the curve", Range(0, 2)) = 1
        _FacadeLight ("Light scale of facade tile (texture id 3)", Range(0.05, 2)) = 1
        _Detail0 ("Texture detail ids 0-3", Vector) = (1, 0.35, 0.3, 1)
        _Detail1 ("Texture detail ids 4-6", Vector) = (0.5, 1, 1, 1)
        _Sheen ("Dado sheen", Range(0, 1)) = 0.35
        _SunDir ("Direction toward the sun (world)", Vector) = (-0.408, 0.816, -0.408, 0)
        _HazeColor ("Haze colour", Color) = (0.80, 0.84, 0.88, 1)
        _HazeSunColor ("Haze colour toward the sun", Color) = (1.0, 0.92, 0.80, 1)
        _HazeStart ("Haze start (m)", Float) = 40
        _HazeDistance ("Haze distance (m)", Float) = 260
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half _Exposure;
            half _Emissive;
            half _UnlitLight;
            half _Saturation;
            half _FacadeLight;
            float4 _Detail0;
            float4 _Detail1;
            half _Sheen;
            float4 _SunDir;
            half4 _HazeColor;
            half4 _HazeSunColor;
            float _HazeStart;
            float _HazeDistance;
        CBUFFER_END
        TEXTURE2D(_Light); SAMPLER(sampler_Light);
        TEXTURE2D(_Tex0); SAMPLER(sampler_Tex0);
        TEXTURE2D(_Tex1);
        TEXTURE2D(_Tex2);
        TEXTURE2D(_Tex3);
        TEXTURE2D(_Tex4);
        TEXTURE2D(_Tex5);
        TEXTURE2D(_Tex6);
        ENDHLSL

        Pass
        {
            Name "SchoolCompiledForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog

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
                float3 uvTex : TEXCOORD0;     // z = blue of the vertex light
                float2 uvLight : TEXCOORD1;
                nointerpolation float2 id : TEXCOORD2;
                half3 tint : TEXCOORD3;
                half fog : TEXCOORD4;
                float3 positionWS : TEXCOORD5;
                float3 normalWS : TEXCOORD6;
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
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            #define SCHOOL_TEX(T, uv, k) lerp(SAMPLE_TEXTURE2D_LOD(T, sampler_Tex0, uv, 12).rgb, SAMPLE_TEXTURE2D(T, sampler_Tex0, uv).rgb, k)

            half3 Albedo(float id, float2 uv)
            {
                // one texture per face (the id is constant over a face): a branch, not seven samples
                [branch] if (id < 0.5) return SCHOOL_TEX(_Tex0, uv, _Detail0.x);
                [branch] if (id < 1.5) return SCHOOL_TEX(_Tex1, uv, _Detail0.y);
                [branch] if (id < 2.5) return SCHOOL_TEX(_Tex2, uv, _Detail0.z);
                [branch] if (id < 3.5) return SCHOOL_TEX(_Tex3, uv, _Detail0.w);
                [branch] if (id < 4.5) return SCHOOL_TEX(_Tex4, uv, _Detail1.x);
                [branch] if (id < 5.5) return SCHOOL_TEX(_Tex5, uv, _Detail1.y);
                [branch] if (id < 6.5) return SCHOOL_TEX(_Tex6, uv, _Detail1.z);
                return half3(1, 1, 1);
            }

            half3 Filmic(half3 x)
            {
                // Narkowicz 2015 ACES fit, linear in / linear out
                const half a = 2.51, b = 0.03, c = 2.43, d = 0.59, e = 0.14;
                return saturate((x * (a * x + b)) / (x * (c * x + d) + e));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 toCam = _WorldSpaceCameraPos - input.positionWS;
                float dist = length(toCam);
                float3 view = toCam / max(dist, 1e-4);
                float3 toSun = normalize(_SunDir.xyz);
                if (input.id.y > 2.5 && input.id.y < 3.5)
                {
                    // sky dome: vertex colour + a soft warm glow round the sun
                    half glow = pow(saturate(dot(-view, toSun)), 6.0);
                    half3 sky = input.tint * _UnlitLight + _HazeSunColor.rgb * glow * 0.35;
                    return half4(Filmic(sky * _Exposure), 1);
                }
                half3 albedo = Albedo(input.id.x, input.uvTex.xy) * input.tint;
                half3 lit;
                if (input.id.y < 0.5)
                {
                    half3 light = SAMPLE_TEXTURE2D(_Light, sampler_Light, input.uvLight).rgb;
                    lit = albedo * light;
                    // facade tile is only ever outdoors: a room's outside faces are exposed like the exterior, not
                    // like its interior (white tile in the sun saturates at the interior exposure)
                    if (input.id.x > 2.5 && input.id.x < 3.5) lit *= _FacadeLight;
                    if (input.id.x > 1.5 && input.id.x < 2.5)
                    {
                        half f = pow(1.0 - saturate(dot(normalize(input.normalWS), view)), 4.0);
                        lit += f * _Sheen * light * 0.25;
                    }
                }
                else if (input.id.y > 3.5)
                    lit = albedo * max(half3(input.uvLight.x, input.uvLight.y, input.uvTex.z), 0.0);
                else if (input.id.y < 1.5)
                    lit = albedo * _Emissive;
                else
                    lit = albedo * _UnlitLight;
                half3 c = Filmic(lit * _Exposure);
                half haze = 1.0 - exp(-max(0.0, dist - _HazeStart) / _HazeDistance);
                half sunward = pow(saturate(dot(-view, toSun) * 0.5 + 0.5), 3.0);
                c = lerp(c, lerp(_HazeColor.rgb, _HazeSunColor.rgb, sunward), haze);
                half l = dot(c, half3(0.2126, 0.7152, 0.0722));
                c = lerp(l.xxx, c, _Saturation);
                c = MixFog(c, input.fog);
                return half4(c, 1);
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
