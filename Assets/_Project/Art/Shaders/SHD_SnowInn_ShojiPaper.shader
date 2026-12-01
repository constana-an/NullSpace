// Chapter 6 warm-lit shoji (SnowInn_v1, Ch6 P2 §7): the paper of a shoji panel (and the paper of a hand lantern).
// Dark: ivory paper lit by the room. Lit (_Lit, faded by SnowInnShojiPresenter): glowing amber paper with a hotspot
// toward the lantern on its stand, fibre mottling, the kumiko lattice dark against the glow. Silhouettes of what stands
// behind the paper (ShojiOutline) are drawn in the paper itself, up to 8 per panel (property block arrays, panel-local
// metres; origin = the paper's centre, x = right seen from the room, y = up): a door is a ring (its frame), a box a filled
// shape; each softens and pales with its distance behind the paper (_Info.y blur, .z darkness), a discovered door's
// outline flashes red (.w). Object-space lattice: the cube's scale gives metres, so any panel size works.
Shader "NullSpace/SHD_SnowInn_ShojiPaper"
{
    Properties
    {
        _Paper ("Paper (dark)", Color) = (0.86, 0.82, 0.74, 1)
        _Glow ("Glow (lit)", Color) = (1.0, 0.62, 0.30, 1)
        _GlowIntensity ("Glow intensity", Float) = 1.6
        _Lattice ("Kumiko", Color) = (0.22, 0.15, 0.11, 1)
        _Cell ("Lattice cell (m)", Vector) = (0.34, 0.40, 0, 0)
        _Bar ("Bar width (m)", Float) = 0.022
        _Shadow ("Silhouette colour", Color) = (0.13, 0.08, 0.09, 1)
        _Flash ("Discovered flash colour", Color) = (0.85, 0.12, 0.10, 1)
        _Lit ("Lit", Range(0, 1)) = 0
        _Hot ("Hotspot (panel-local m: x, y, radius)", Vector) = (0, -0.6, 2.2, 0)
        _Count ("Silhouette count", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "SnowInnShojiPaper"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Paper, _Glow, _Lattice, _Shadow, _Flash;
                half _GlowIntensity, _Bar, _Lit, _Count;
                float4 _Cell, _Hot;
            CBUFFER_END
            float4 _Rects[8];   // xMin, yMin, xMax, yMax (panel-local m)
            float4 _Info[8];    // x: 1 = ring (door) / 0 = filled (box), y: blur (m), z: darkness, w: flash

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct V
            {
                float4 positionCS : SV_POSITION;
                float2 local : TEXCOORD0;      // panel-local metres
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                half fog : TEXCOORD3;
            };

            V Vert(A i)
            {
                V o;
                float3 ws = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(ws);
                o.positionWS = ws;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                float sx = length(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20));
                float sy = length(float3(UNITY_MATRIX_M._m01, UNITY_MATRIX_M._m11, UNITY_MATRIX_M._m21));
                o.local = i.positionOS.xy * float2(sx, sy);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float VNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }

            // signed distance to a rectangle (negative inside)
            float RectSD(float2 p, float4 r)
            {
                float2 c = (r.xy + r.zw) * 0.5, h = (r.zw - r.xy) * 0.5;
                float2 d = abs(p - c) - h;
                return length(max(d, 0)) + min(max(d.x, d.y), 0);
            }

            half4 Frag(V i) : SV_Target
            {
                float2 p = i.local;
                // lattice (object-space metres, centred so the bars are symmetric on the panel)
                float2 g = abs(frac(p / _Cell.xy + 0.5) - 0.5) * _Cell.xy;
                float bar = 1 - smoothstep(_Bar * 0.5, _Bar * 0.5 + 0.004, min(g.x, g.y));
                float fibre = VNoise(p * 9.0) * 0.6 + VNoise(p * 31.0) * 0.4;

                // silhouettes behind the paper
                float sil = 0;
                half3 silCol = _Shadow.rgb;
                [unroll] for (int k = 0; k < 8; k++)
                {
                    if (k >= (int)_Count) break;
                    float4 r = _Rects[k];
                    float4 info = _Info[k];
                    float sd = RectSD(p, r);
                    float ring = 0.18;   // a door's frame band (lead r2: a clear dark ring, sharp edges)
                    float d = info.x > 0.5 ? abs(sd + ring * 0.5) - ring * 0.5 : sd;
                    float blur = max(info.y, 0.006);
                    float s = (1 - smoothstep(-blur, blur, d)) * info.z;
                    if (s > sil) { sil = s; silCol = lerp(_Shadow.rgb, _Flash.rgb, info.w); }
                }

                // dark paper: lit by the room
                Light main = GetMainLight();
                float3 n = normalize(i.normalWS);
                half3 light = SampleSH(n) + main.color * saturate(dot(n, main.direction)) * 0.4;
                #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                for (uint li = 0; li < count; li++)
                {
                    Light l = GetAdditionalLight(li, i.positionWS);
                    light += l.color * l.distanceAttenuation * saturate(dot(n, l.direction) * 0.5 + 0.5) * 0.6;
                }
                #endif
                half lumL = saturate(dot(light, half3(0.3, 0.5, 0.2)));
                half3 dark = _Paper.rgb * (0.9 + 0.1 * fibre) * (0.5 + 0.55 * lumL);   // neutral: the violet ambient would tint it purple
                dark = lerp(dark, _Lattice.rgb * (0.6 + 0.6 * lumL), bar);

                // lit paper: amber glow, hotspot toward the lantern, fibres, lattice dark against it
                float hot = 1 - smoothstep(0.0, _Hot.z, length(p - _Hot.xy));
                half3 glow = _Glow.rgb * _GlowIntensity * (0.45 + 0.75 * hot) * (0.88 + 0.24 * fibre);
                glow = lerp(glow, glow * 1.25 + 0.08, hot * hot * 0.5);
                glow = lerp(glow, silCol * 0.5, saturate(sil * 1.25));   // an absolute dark, not a tint of the glow: readable from 5 m
                glow = lerp(glow, _Lattice.rgb * 0.5, bar * 0.92);

                half3 col = lerp(dark, glow, _Lit);
                col = MixFog(col, i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex DVert
            #pragma fragment DFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 DVert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half DFrag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
