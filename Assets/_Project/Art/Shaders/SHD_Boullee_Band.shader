// Chapter 5 Boullee_v1: the rotatable room's safety band (C5M W3, Editor/BoulleeLevelStyle.BoulleeSafetyBand). The band
// renderers stay the greybox ones (same boxes, names and positions under Geometry/SafetyBand: RoomRotationController
// flashes them Signal Red through a property block on _BaseColor); only their material changes: the band reads as an
// inlay of darker stone with a fine bronze fillet set into the ashlar, and its edge lines as bronze strips.
// Mesh: Unity's unit cube scaled by the transform (LevelPresentationBuilder), so the face's size in metres comes from the
// object-to-world column lengths. Lighting: _RoomLight (a constant per look standing in for the room's own lamps, which
// live in the compiled shell's object space; the main light would shine through the shell, which casts no shadow) plus
// the scene's ambient SH x _Ambient, plus a soft sheen on bronze. Never a collider.
// C5M I4 (Playtest_Ch5_ExpertReview_v1 §2: "W3's shelves read as near-black panels"): _Books 1 draws the inlay as a
// library shelf: rows of book spines (muted leather colours, varied heights, a few gilt title bands, the odd gap) on
// shelf boards running along the face's first axis (the rotation axis on every band face, so the shelves turn with the
// room like its courses). A rejection flash (_BaseColor away from _BooksRef) still floods the band red. Hand-written HLSL (project rule: no Shader Graph). SRP Batcher compatible.
Shader "NullSpace/SHD_Boullee_Band"
{
    Properties
    {
        [NoScaleOffset] _Tex ("Stone grain (the compiled shell's dark stone)", 2D) = "white" {}
        _BaseColor ("Colour (linear; the rejection flash replaces it)", Color) = (0.09, 0.085, 0.08, 1)
        _TexMean ("Linear mean of the texture", Float) = 0.62
        _TexScale ("Grain repeats per metre", Float) = 0.8
        _Metal ("Bronze (1) or stone (0)", Range(0, 1)) = 0
        _Fillet ("Bronze fillet: inset from the face edge (x, m), width (y, m); y = 0: none", Vector) = (0.05, 0.022, 0, 0)
        _FilletColour ("Fillet bronze (linear)", Color) = (0.42, 0.30, 0.16, 1)
        _Ambient ("Ambient (SH) multiplier", Range(0, 8)) = 1
        _RoomLight ("The room's lamp light on the band (linear; day / night set by the hall variant)", Color) = (0.9, 0.85, 0.78, 1)
        _Sheen ("Bronze sheen", Range(0, 2)) = 0.6
        _Exposure ("Exposure", Range(0.1, 8)) = 1
        _Books ("C5M I4: draw the inlay as book shelves (1) or plain stone (0)", Range(0, 1)) = 0
        _BooksRef ("C5M I4: the inlay colour the shelves stand for (a flash moves _BaseColor away from it)", Color) = (0.13, 0.12, 0.11, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _FilletColour;
            half4 _RoomLight;
            float4 _Fillet;
            half _TexMean;
            float _TexScale;
            half _Metal;
            half _Ambient;
            half _Sheen;
            half _Exposure;
            half _Books;
            half4 _BooksRef;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "BoulleeBand"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Tex); SAMPLER(sampler_Tex);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float3 normalOS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float3 normalWS : TEXCOORD3;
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
                o.positionOS = input.positionOS.xyz;
                o.normalOS = input.normalOS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float4x4 m = GetObjectToWorldMatrix();
                float3 size = float3(length(m._m00_m10_m20), length(m._m01_m11_m21), length(m._m02_m12_m22));
                // the face's two in-plane axes (the third is its normal) in metres from the face centre
                float3 an = abs(input.normalOS);
                float2 uvAxis, half2D;
                if (an.x > an.y && an.x > an.z) { uvAxis = input.positionOS.yz * size.yz; half2D = size.yz * 0.5; }
                else if (an.y > an.z)           { uvAxis = input.positionOS.xz * size.xz; half2D = size.xz * 0.5; }
                else                            { uvAxis = input.positionOS.xy * size.xy; half2D = size.xy * 0.5; }
                float2 toEdge = half2D - abs(uvAxis);
                float edge = min(toEdge.x, toEdge.y);

                half grain = SAMPLE_TEXTURE2D(_Tex, sampler_Tex, uvAxis * _TexScale).r / max(_TexMean, 1e-3h);
                half3 albedo = _BaseColor.rgb * lerp(grain, 1.0h, _Metal * 0.7h);
                half metal = _Metal;
                // C5M I4: the books stand on the faces that are walls in the room's current pose (rows across world up,
                // spines upright); faces turned to floor / ceiling keep the plain dark inlay (no books lying flat)
                float3 nW = normalize(input.normalWS);
                half wallK = (half)(1.0 - smoothstep(0.5, 0.75, abs(nW.y)));
                [branch] if (_Books > 0.5 && wallK > 0.0)
                {
                    float3 e1, e2;
                    if (an.x > an.y && an.x > an.z) { e1 = float3(0, 1, 0); e2 = float3(0, 0, 1); }
                    else if (an.y > an.z)           { e1 = float3(1, 0, 0); e2 = float3(0, 0, 1); }
                    else                            { e1 = float3(1, 0, 0); e2 = float3(0, 1, 0); }
                    float3 upOS = normalize(TransformWorldToObjectDir(float3(0, 1, 0)));
                    float2 upF = float2(dot(e1, upOS), dot(e2, upOS));
                    float2 bu = uvAxis, bh = half2D;
                    if (abs(upF.x) > abs(upF.y)) { bu = uvAxis.yx; bh = half2D.yx; upF = upF.yx; }
                    // shelves 0.42 m apart up the wall, a 3.5 cm board; spines 4-7 cm along it (a hash per slot)
                    const float rowH = 0.42, board = 0.035;
                    float yy = (upF.y >= 0.0 ? bu.y : -bu.y) + bh.y;
                    float row = floor(yy / rowH);
                    float v = yy - row * rowH;
                    float xx = bu.x + bh.x + frac(sin(row * 12.9898) * 43758.5453) * 0.3;
                    float slot = floor(xx / 0.055);
                    float u = frac(xx / 0.055);
                    float h1 = frac(sin(dot(float2(row, slot), float2(127.1, 311.7))) * 43758.5453);
                    float h2 = frac(sin(dot(float2(row, slot), float2(269.5, 183.3))) * 43758.5453);
                    float bookTop = board + rowH * (0.62 + 0.26 * h2);
                    // old leather, sun-faded: kept dark so the shelves sit in the stone instead of shouting
                    static const half3 leather[6] = { half3(0.11h, 0.035h, 0.025h), half3(0.15h, 0.095h, 0.04h), half3(0.04h, 0.07h, 0.045h),
                                                      half3(0.16h, 0.12h, 0.08h), half3(0.035h, 0.045h, 0.075h), half3(0.09h, 0.05h, 0.03h) };
                    half3 spine = leather[(int)floor(h1 * 5.999)] * (half)(0.75 + 0.35 * h2);
                    float px = max(fwidth(xx) * 18.0, 1e-3);
                    half gap = (half)(smoothstep(0.0, px, u) * smoothstep(0.0, px, 1.0 - u));     // the dark joint between spines
                    half3 c3 = lerp(half3(0.015h, 0.012h, 0.009h), spine, gap);                    // shelf back behind the gaps
                    half gilt = (half)(step(abs(v - bookTop * 0.78), 0.007) * step(h1, 0.4));
                    c3 = lerp(c3, half3(0.26h, 0.19h, 0.08h), gilt);
                    if (v > bookTop || h1 > 0.95) c3 = half3(0.015h, 0.012h, 0.009h);             // above the books / an empty slot
                    if (v < board) c3 = half3(0.12h, 0.075h, 0.04h);                               // the shelf board (dark oak)
                    half flash = (half)saturate(distance(_BaseColor.rgb, _BooksRef.rgb) * 4.0);
                    albedo = lerp(albedo, lerp(c3, _BaseColor.rgb, flash), wallK);
                }
                // the fine bronze fillet inset from the face's edge (stone inlays only)
                if (_Fillet.y > 0.0)
                {
                    float px = max(fwidth(edge), 1e-4);
                    half f = (half)(smoothstep(_Fillet.x - px, _Fillet.x + px, edge)
                                  * (1.0 - smoothstep(_Fillet.x + _Fillet.y - px, _Fillet.x + _Fillet.y + px, edge)));
                    albedo = lerp(albedo, _FilletColour.rgb, f);
                    metal = max(metal, f);
                }
                float3 n = normalize(input.normalWS);
                // the room's lamps (a constant per look: the band sits on the faces round the axis, lit like the ashlar
                // round it) + the scene's ambient; faces turned toward the room's current ceiling get a little more
                half3 ambient = max(SampleSH(n), 0.0h) * _Ambient + _RoomLight.rgb * (half)(0.8 + 0.2 * saturate(-n.y));
                float3 v = normalize(GetWorldSpaceViewDir(input.positionWS));
                half fres = (half)pow(1.0 - saturate(dot(n, v)), 4.0);
                half lum = dot(ambient, half3(0.3h, 0.5h, 0.2h));
                half3 c = albedo * ambient * (1.0h - 0.5h * metal) + albedo * (metal * _Sheen * (0.25h + fres) * lum * 2.0h);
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
