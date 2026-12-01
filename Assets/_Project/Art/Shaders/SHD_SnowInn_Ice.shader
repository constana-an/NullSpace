// Chapter 6 ice (SnowInn_v1): ice blocks and ice floors on the greybox unit cube. Pale blue-white body that thickens
// toward grazing angles, hoar frost along the box edges (measured in metres from the object's real scale), faint inner
// cracks, specular glints from the main light and the room lights. Translucent; _BaseColor.a is the overall opacity so
// IceBlock's melt fade (it only writes _BaseColor.a) keeps working. _Floor = 1: a thin sheet on the floor (glossy
// streaks, frost only at the rim, mostly see-through). Never emissive: it must not read as light. SRP Batcher compatible.
Shader "NullSpace/SHD_SnowInn_Ice"
{
    Properties
    {
        _BaseColor ("Tint (alpha = opacity, IceBlock fades it)", Color) = (0.86, 0.93, 1.0, 1.0)
        _Deep ("Deep colour", Color) = (0.42, 0.6, 0.82, 1)
        _Frost ("Frost colour", Color) = (0.95, 0.97, 1.0, 1)
        _FrostWidth ("Frost width (m)", Float) = 0.07
        _Opacity ("Body opacity", Range(0, 1)) = 0.84
        _Floor ("Floor sheet (0/1)", Float) = 0
        _Smoothness ("Wetness (IceBlock raises it while melting)", Range(0, 1)) = 0.3
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "SnowInnIce"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _Deep;
                half4 _Frost;
                float _FrostWidth;
                half _Opacity;
                float _Floor;
                half _Smoothness;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                float3 normalOS : TEXCOORD3;
                half fog : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionOS = input.positionOS.xyz;
                o.normalOS = input.normalOS;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            // distance (0..1 cell units) to the nearest Voronoi edge: thin bright lines = cracks / scratches
            float CrackLines(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float d1 = 8, d2 = 8;
                for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                {
                    float2 g = float2(x, y);
                    float2 r = g + float2(Hash(i + g), Hash(i + g + 17.3)) - f;
                    float d = dot(r, r);
                    if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) d2 = d;
                }
                return sqrt(d2) - sqrt(d1);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                float3 v = normalize(GetWorldSpaceViewDir(input.positionWS));
                float3 scale = float3(length(GetObjectToWorldMatrix()._m00_m10_m20),
                                      length(GetObjectToWorldMatrix()._m01_m11_m21),
                                      length(GetObjectToWorldMatrix()._m02_m12_m22));
                // metres to the nearest edge of this face of the unit cube
                float3 m = (0.5 - abs(input.positionOS)) * scale;
                float3 an = abs(input.normalOS);
                float edge = an.x > 0.5 ? min(m.y, m.z) : an.y > 0.5 ? min(m.x, m.z) : min(m.x, m.y);
                float floorSheet = step(0.5, _Floor);
                // the floor sheet only frosts at its rim (its thin sides are always "edge")
                float frost = 1 - smoothstep(0.0, _FrostWidth * (floorSheet > 0.5 ? 2.6 : 1.0), edge);
                frost *= 0.75 + 0.25 * Hash(floor(input.positionWS.xz * 37) + floor(input.positionWS.y * 37));
                float wet = saturate((_Smoothness - 0.3) / 0.7);       // 0 = dry frosted ice, 1 = wet, glassy
                frost *= 1 - wet * 0.85;
                float gloss = lerp(60, 160, wet);

                float fres = pow(1 - saturate(dot(n, v)), 3);
                half3 body = lerp(_Deep.rgb, _BaseColor.rgb, 0.55 + 0.45 * fres);

                // lighting: soft wrap diffuse + sharp glints (main light + room lights)
                Light main = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 lit = SampleSH(n) * 0.9;
                half3 spec = 0;
                float3 h = normalize(main.direction + v);
                lit += main.color * main.shadowAttenuation * saturate(dot(n, main.direction) * 0.5 + 0.5) * 0.6;
                spec += main.color * main.shadowAttenuation * pow(saturate(dot(n, h)), gloss) * (1.2 + wet * 1.5);
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;     // the clustered light loop reads these
                inputData.positionWS = input.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light l = GetAdditionalLight(lightIndex, input.positionWS);
                    half3 c = l.color * l.distanceAttenuation;
                    float3 hl = normalize(l.direction + v);
                    lit += c * saturate(dot(n, l.direction) * 0.5 + 0.5) * 0.5;
                    spec += c * pow(saturate(dot(n, hl)), gloss) * (1.4 + wet * 1.5);
                LIGHT_LOOP_END
                #endif

                // inner cracks (blocks) / long skate-like scratches (floor), in world space so tiles don't repeat
                float2 cp = floorSheet > 0.5 ? input.positionWS.xz * float2(0.9, 2.6)
                          : (an.y > 0.5 ? input.positionWS.xz : (an.x > 0.5 ? input.positionWS.zy : input.positionWS.xy)) * 1.6;
                float crack = 1 - smoothstep(0.0, floorSheet > 0.5 ? 0.025 : 0.035, CrackLines(cp));

                half3 col = body * lit + spec;
                // the floor sheet must read as ice at a glance (it changes how you move): cool blue-white glaze with a
                // sky-like sheen toward grazing angles, not a grey film over the tatami
                col = lerp(col, half3(0.62, 0.80, 0.97) * (dot(lit, 0.33) + 0.3) + fres * 0.4 * lit, lerp(0.45, 0.7, floorSheet));
                col = lerp(col, _Frost.rgb * (lit + 0.15), saturate(frost));
                col += crack * (floorSheet > 0.5 ? 0.06 : 0.22) * lit;
                half a = floorSheet > 0.5 ? lerp(0.72, 0.94, fres) : lerp(_Opacity, 1.0, fres * 0.6);
                a = saturate(max(a, frost * 0.95) + crack * 0.15 + dot(spec, 0.33));
                col = MixFog(col, input.fog);
                // IceBlock's solid alpha is 0.82: treat that as fully present so solid ice reads solid; its melt fade still scales it
                return half4(col, a * saturate(_BaseColor.a / 0.82));
            }
            ENDHLSL
        }
    }
}
