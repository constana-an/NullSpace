// Chapter 3 "ligne claire" comic surface (Comic_v1 trial, ArtBible/Chapter3_Comic_Direction.md).
// Flat fill + exactly one shade step: lit when N·L from the main light is above _ShadeThreshold AND the (thresholded)
// main-light shadow attenuation is above 0.5, else the shade tone = base multiplied in display (sRGB) space by
// _ShadeMul (cool lavender tint, the concept's 0.79 / 0.80 / 0.93). No ambient, no additional lights, no SSAO,
// no gloss, no noise.
// Regions: vertex colour R selects _AltColor (dado band on walls); _Mode 1 = checker in the slab's own plane (floor
//   tiles, two tones, faint 1 px joints); _Mode 2 = membrane (pale-cyan rim, white core, thin ring between them).
// Outline id: DepthNormals writes _ComicId (or _AltId in the alt region) into the normals alpha, so the comic outline
//   pass draws a line on every colour boundary (OutlineRendererFeature, NullSpaceOutline.comicEdges).
// Gameplay recolours frames / bands through _BaseColor (MaterialPropertyBlock); the shade tone follows it.
// SRP Batcher compatible: every material property lives in UnityPerMaterial.
Shader "NullSpace/SHD_Comic_Toon"
{
    Properties
    {
        _BaseColor ("Base", Color) = (0.95, 0.90, 0.77, 1)
        _AltColor ("Alt region (vertex R / checker B / membrane core)", Color) = (0.24, 0.62, 0.60, 1)
        _RingColor ("Membrane ring / floor joint", Color) = (0.56, 0.84, 0.84, 1)
        _ShadeMul ("Shade multiplier (display values, not a colour: no linearisation)", Vector) = (0.79, 0.80, 0.93, 1)
        _ShadeThreshold ("Lit when N.L above", Range(-1, 1)) = -0.1
        _Mode ("0 plain, 1 checker, 2 membrane", Float) = 0
        _TileSize ("Checker tile (m) / membrane rim (m)", Float) = 1.3333
        _JointStrength ("Checker joint strength", Range(0, 1)) = 0.35
        _Unlit ("Always lit (plates, glow)", Range(0, 1)) = 0
        _ComicId ("Outline id", Range(0, 1)) = 0.5
        _AltId ("Outline id of the alt region", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _AltColor;
            half4 _RingColor;
            float4 _ShadeMul;
            half _ShadeThreshold;
            float _Mode;
            float _TileSize;
            half _JointStrength;
            half _Unlit;
            half _ComicId;
            half _AltId;
        CBUFFER_END

        float3 ObjectScale()
        {
            return float3(length(UNITY_MATRIX_M._m00_m10_m20), length(UNITY_MATRIX_M._m01_m11_m21), length(UNITY_MATRIX_M._m02_m12_m22));
        }

        // The two in-plane coordinates (metres, object axes) of a thin box: drops its thinnest axis.
        float2 SlabUV(float3 positionOS, float3 scale)
        {
            float3 p = positionOS * scale;
            if (scale.y <= scale.x && scale.y <= scale.z) return p.xz;
            if (scale.x <= scale.z) return p.yz;
            return p.xy;
        }

        float2 SlabHalf(float3 scale)
        {
            if (scale.y <= scale.x && scale.y <= scale.z) return scale.xz * 0.5;
            if (scale.x <= scale.z) return scale.yz * 0.5;
            return scale.xy * 0.5;
        }
        ENDHLSL

        Pass
        {
            Name "ComicForward"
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
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                float region : TEXCOORD3;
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
                o.positionOS = input.positionOS.xyz;
                // Builtin meshes have no colours: Unity feeds white, so "alt" is R > 0.5 only with a real colour channel
                // and plain meshes read as the base. Our split meshes write (1,0,0,1) below the dado and (0,0,0,1) above.
                o.region = input.color.r * (1.0 - input.color.g);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half3 baseColor = input.region > 0.5 ? _AltColor.rgb : _BaseColor.rgb;
                float3 scale = ObjectScale();

                if (_Mode > 0.5 && _Mode < 1.5)
                {
                    // Checker in the slab's own plane (object space, so it turns with the room shell).
                    float2 uv = SlabUV(input.positionOS, scale) / _TileSize;
                    float2 cell = floor(uv);
                    float parity = abs(fmod(cell.x + cell.y, 2.0));
                    baseColor = parity > 0.5 ? _AltColor.rgb : _BaseColor.rgb;
                    float2 g = abs(frac(uv + 0.5) - 0.5);
                    float2 w = fwidth(uv) * 0.75;
                    float joint = (g.x < w.x || g.y < w.y) ? 1.0 : 0.0;
                    baseColor = lerp(baseColor, _RingColor.rgb, joint * _JointStrength);
                }
                else if (_Mode > 1.5)
                {
                    // Membrane: pale-cyan rim, white core, one thin ring on the boundary.
                    float2 uv = SlabUV(input.positionOS, scale);
                    float2 e = SlabHalf(scale) - abs(uv);
                    float d = min(e.x, e.y);
                    float rim = _TileSize;
                    baseColor = d < rim ? _BaseColor.rgb : _AltColor.rgb;
                    float fw = max(fwidth(d), 1e-5);
                    if (abs(d - rim) < fw * 1.2) baseColor = _RingColor.rgb;
                }

                half lit = 1.0;
                if (_Unlit < 0.5)
                {
                    float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                    Light mainLight = GetMainLight(shadowCoord);
                    float ndl = dot(normalize(input.normalWS), mainLight.direction);
                    lit = step(_ShadeThreshold, ndl) * step(0.5, mainLight.shadowAttenuation);
                }
                #if UNITY_COLORSPACE_GAMMA
                half3 shade = baseColor * _ShadeMul.rgb;
                #else
                half3 shade = SRGBToLinear(LinearToSRGB(baseColor) * _ShadeMul.rgb);
                #endif
                return half4(lerp(shade, baseColor, lit), 1);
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
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float region : TEXCOORD1;
            };

            Varyings NormalsVert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.region = input.color.r * (1.0 - input.color.g);
                return o;
            }

            half4 NormalsFrag(Varyings input) : SV_Target
            {
                return half4(NormalizeNormalPerPixel(input.normalWS), input.region > 0.5 ? _AltId : _ComicId);
            }
            ENDHLSL
        }
    }
}
