// Chapter 6 footprints in the snow (SnowInn_v1, Ch6 P2 §6): one quad per print (SnowInnFootprintPresenter) over the baked
// snow. The foot mask is turned into a height field (a pressed hollow with a little pushed-up rim); its gradient gives a
// normal, lit by the scene's main light AND a fixed raking light, so a print reads as a dent at any distance and in flat
// light (the greybox only faded an alpha, which vanished a few metres away). Blended as a 2x multiply: 0.5 = no change,
// so the quad's edge is invisible and the baked snow's own light stays; below 0.5 darkens (cool blue in the hollow),
// above brightens (the lit side of the rim). _Sink (property block, 0 = recorded / shallow, 1 = the replay pressed it):
// deeper, darker, slightly wet.
Shader "NullSpace/SHD_SnowInn_Footprint"
{
    Properties
    {
        _MaskTex ("Foot mask (alpha)", 2D) = "white" {}
        _Sink ("Sink 0 shallow - 1 pressed", Range(0, 1)) = 0
        _Grow ("Quad / foot size", Float) = 1.4
        _Hollow ("Hollow colour (multiply, 0.5 = none)", Color) = (0.36, 0.38, 0.47, 1)
        _Strength ("Strength", Range(0, 2)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-60" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "SnowInnFootprint"
            Tags { "LightMode" = "UniversalForward" }
            Blend DstColor SrcColor
            ZWrite Off
            Cull Back
            Offset -2, -2
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_MaskTex); SAMPLER(sampler_MaskTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MaskTex_TexelSize;
                half _Grow;
                half4 _Hollow;
                half _Strength;
            CBUFFER_END
            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(half, _Sink)
            UNITY_INSTANCING_BUFFER_END(Props)

            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 tangentWS : TEXCOORD1;   // foot +X (mirrored for a left foot)
                float3 bitangentWS : TEXCOORD2; // foot +Z (toes)
                float3 normalWS : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            V Vert(A i)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_TRANSFER_INSTANCE_ID(i, o);
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.uv = (i.uv - 0.5) * _Grow + 0.5;
                o.tangentWS = TransformObjectToWorldDir(float3(1, 0, 0));
                o.bitangentWS = TransformObjectToWorldDir(float3(0, 0, 1));
                o.normalWS = TransformObjectToWorldDir(float3(0, 1, 0));
                return o;
            }

            float Mask(float2 uv)
            {
                float2 inside = step(0, uv) * step(uv, 1);
                return SAMPLE_TEXTURE2D_LOD(_MaskTex, sampler_MaskTex, saturate(uv), 0).a * inside.x * inside.y;   // crisp sole outline (r2)
            }

            // height: a pressed hollow (deeper toward the heel / ball), plus the snow it pushed up round the edge
            float Height(float2 uv, float depth)
            {
                float m = Mask(uv);
                float2 o = float2(0.09, 0.04);
                float wide = (Mask(uv + float2(o.x, 0)) + Mask(uv - float2(o.x, 0)) + Mask(uv + float2(0, o.y)) + Mask(uv - float2(0, o.y))
                            + Mask(uv + o) + Mask(uv - o) + Mask(uv + float2(o.x, -o.y)) + Mask(uv - float2(o.x, -o.y))) / 8;
                float rim = saturate(wide - m) * 0.35;
                return -m * depth + rim * depth;
            }

            half4 Frag(V i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half sink = UNITY_ACCESS_INSTANCED_PROP(Props, _Sink);
                float depth = lerp(0.7, 1.0, sink);
                float2 e = float2(1.5 / 32, 1.5 / 72);     // ~1.5 mask texels
                float h0 = Height(i.uv, depth);
                float hx = Height(i.uv + float2(e.x, 0), depth) - Height(i.uv - float2(e.x, 0), depth);
                float hz = Height(i.uv + float2(0, e.y), depth) - Height(i.uv - float2(0, e.y), depth);
                // foot is 0.13 x 0.30 m; a hollow ~3 cm deep at full depth
                float2 slope = float2(hx / (2 * e.x * 0.13), hz / (2 * e.y * 0.30)) * 0.05;
                float3 t = normalize(i.tangentWS), b = normalize(i.bitangentWS), up = normalize(i.normalWS);
                float3 n = normalize(up - t * slope.x - b * slope.y);

                Light main = GetMainLight();
                float3 rake = normalize(float3(0.45, 0.7, 0.35));
                float flatMain = saturate(dot(up, main.direction)), flatRake = dot(up, rake);
                half lum = saturate(dot(main.color, 0.33));
                float s = (saturate(dot(n, main.direction)) - flatMain) * lum * 0.9 + (dot(n, rake) - flatRake) * 0.8;

                float m = Mask(i.uv);
                half3 f = 0.5 + s * 0.5;
                f = lerp(f, f * (_Hollow.rgb / 0.5), m * lerp(0.75, 1.0, sink));   // the shadowed bottom of the hollow
                f += saturate(h0) * 0.6;                                          // lit crest of the pushed-up rim
                f = lerp(0.5, f, _Strength);
                return half4(f, 1);
            }
            ENDHLSL
        }
    }
}
