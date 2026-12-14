// Chapter 3 compiled comic room (Comic_v2: Tools/Blender/comic/compile_comic_room.py, Editor/ComicCompiledStyle.cs).
// The Blender compiler models the room (walls, dado, checker floor, beams, frames, props) with:
//   vertex colour  = flat albedo, sRGB bytes (FBX vertex colours are not converted by Unity: linearised here)
//   UV0            = light-mask atlas. The compiler writes R = room-fixed key light (N.L, hard shadows from props),
//                    G = lamp; the importer (ComicCompiledImport) folds them into one BC4 channel whose 0.5 level is
//                    "key above 0.12 or lamp above 0.5", so only .r is read here
//   UV1            = (outline id / 32, surface mode)
// Exactly one shade step, as SHD_Comic_Toon: lit = folded light mask above 0.5 (baked key or lamp above its threshold)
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
        [HideInInspector] _PrintX ("Paper X", Vector) = (1,0,0,0)
        [HideInInspector] _PrintY ("Paper Y", Vector) = (0,1,0,0)
        [HideInInspector] _PrintZ ("Paper Z", Vector) = (0,0,1,0)
        [HideInInspector] _PrintBox ("Paper bounds", Vector) = (0,0,0,0)
        [HideInInspector] _ExitOpening ("Exit cutaway (Origami outro)", Float) = 0
        _LightMask ("Light mask (R: lit above 0.5)", 2D) = "white" {}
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
            float4 _PrintX, _PrintY, _PrintZ, _PrintBox;
            half _WorldThreshold;
            float4 _ShadeMul;
            half _ReceiveWorldShadows;
            float _ExitOpening;
        CBUFFER_END
        void ExitCutaway(float3 p)
        {
            #if defined(_EXIT_CUTAWAY)
            // Open diagonally across the top. Below the lamp preserve all of the walls.
            float2 delta = abs(p.xz - float2(36,10));
            float gap = max(max(delta.x,delta.y), (delta.x + delta.y) * .72);
            clip(max(7.27 - p.y, gap - _ExitOpening));
            #endif
        }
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
            #pragma multi_compile_local _ _EXIT_CUTAWAY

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
                float4 paper : TEXCOORD5;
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
                float4 vertex = float4(input.positionOS.xyz, 1);
                o.paper = float4(dot(_PrintX, vertex), dot(_PrintY, vertex), dot(_PrintZ, vertex), round(input.uv1.x * 32));
                return o;
            }

            // 1 when v > t, anti-aliased over one screen pixel of v
            half Above(half v, half t)
            {
                half w = max(fwidth(v) * 0.75, 1e-4);
                return saturate((v - t) / w + 0.5);
            }

            // cpalette.py ids 1..4 are walls, 5 the dado, 6..7 the checker floor.
            // Keep the ceiling, painted clues, cut lines, ink pass and movable pieces untouched.
            half3 PrintFinish(float4 paper, half3 display, half lit)
            {
                float3 p = paper.xyz;
                float id = round(paper.w);
                bool tile = id >= 6;
                float2 margin = _PrintBox.xz - abs(p.xz);
                float floorEdge = min(margin.x, margin.y);
                float side = max(margin.x, margin.y);
                float2 uv = tile ? p.xz : float2(margin.x < margin.y ? p.z : p.x, p.y);
                // Elliptical footprint of the dot screen: soften the dot first, then fade
                // the pattern completely before a cell occupies fewer than three pixels.
                float2 screen = float2(uv.x + uv.y, uv.y - uv.x) * 8.0;
                float2 fw = fwidth(screen);
                float footprint = max(fw.x, fw.y);
                float2 q = frac(screen + .5) - .5;
                float width = clamp(footprint * .5, .004, .17);
                float dotMask = (1 - smoothstep(.172 - width, .172 + width, length(q)))
                                * (1 - smoothstep(.145, .32, footprint));
                // Folded edges where sheets meet. The contact colour belongs to the paper,
                // so the two baked light states and the trim around interactive doors stay intact.
                float edge = tile ? floorEdge : min(side, min(p.y, _PrintBox.y - p.y));
                float fold = 1 - smoothstep(0, .34, edge);
                float printWeight = saturate(.14 + .44 * (1 - lit) + .55 * fold);
                float h = max(.002, fwidth(p.y) * .65);
                float inset = abs(p.y - .825);
                float rule = saturate((.014 - inset) / h + .5) * (1 - smoothstep(.016, .048, h));
                float lip = saturate((.021 - abs(p.y - .875)) / h + .5);
                float seam = tile ? 0 : saturate(rule + .63 * (1 - smoothstep(.02, .095, p.y)));
                float wash = saturate(.5 + uv.x * .085 + uv.y * .15);
                half3 ink = half3(.125h, .116h, .196h);
                half3 stock = half3(1.0h, .949h, .798h);
                display = lerp(display, stock, .067 * wash + (id == 5 ? .39 * lip : 0));
                display = lerp(display, ink, .17 * fold + .31 * seam + .21 * dotMask * printWeight);
                return display;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                ExitCutaway(input.positionWS);
                half lit = 1.0;
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                if (input.mode < 0.5)
                {
                    half m = SAMPLE_TEXTURE2D(_LightMask, sampler_LightMask, input.uv).r;
                    lit = Above(m, 0.5);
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
                if (_PrintBox.w > .5 && input.mode < .5 && input.paper.w >= .5 && input.paper.w < 7.5)
                    display = PrintFinish(input.paper, display, lit);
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
            #pragma multi_compile_local _ _EXIT_CUTAWAY

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DepthCutaway { float4 pos : SV_POSITION; float3 world : TEXCOORD0; };
            DepthCutaway DepthVert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                DepthCutaway o;
                o.world = TransformObjectToWorld(input.positionOS.xyz);
                o.pos = TransformObjectToHClip(input.positionOS.xyz);
                return o;
            }

            half DepthFrag(DepthCutaway i) : SV_Target { ExitCutaway(i.world); return 0; }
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
            #pragma multi_compile_local _ _EXIT_CUTAWAY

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
                float3 world : TEXCOORD2;
            };

            Varyings NormalsVert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.world = TransformObjectToWorld(input.positionOS.xyz);
                o.id = input.uv1.x;
                return o;
            }

            half4 NormalsFrag(Varyings input) : SV_Target
            {
                ExitCutaway(input.world);
                return half4(NormalizeNormalPerPixel(input.normalWS), input.id);
            }
            ENDHLSL
        }
    }
}
