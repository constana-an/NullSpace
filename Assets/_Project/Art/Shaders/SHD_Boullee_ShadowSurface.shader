// Chapter 5 Boullée look of the shadow surface (contract §3.3 / §3.4; replaces the greybox look of SHD_ShadowSurface on
// Boullee_v1 levels, same per-renderer inputs set by Puzzles/ShadowSurface: _ShadowMask R = solid now, G = solid in the
// previewed step, B = chasm cell; _ShadowMaskRect, _ShadowMaskSize). Still never reads a shadow map: picture = collider.
//   shadow (solid)  a sheet of cool stone shadow, nearly opaque, faint grain and a fine 0.5 m grid ("you can walk here")
//   light (void)    a faint warm haze of the mirror's light over the deep pit (the pit below stays visible)
//   edge            where solid meets void, a warm lit line on the solid side, kept >= ~1.5 px wide at any distance
//                   (screen-space width from the bilinear mask), plus a soft glow on the void side
//   preview         the next step's outline as a moving dashed line, cells it adds as slow warm stripes, cells it
//                   removes as Signal-Red stripes (same rules as the greybox shader)
//   _FogLayer = 1   one of the pit's depth-fog sheets: flat colour over chasm cells only
// Hand-written HLSL (project rule: no Shader Graph).
Shader "NullSpace/SHD_Boullee_ShadowSurface"
{
    Properties
    {
        _ShadowMask ("Cell mask (set per renderer)", 2D) = "black" {}
        _ShadowMaskRect ("Mask rect x0 z0 width depth", Vector) = (0, 0, 1, 1)
        _ShadowMaskSize ("Mask size nx nz 1/nx 1/nz", Vector) = (1, 1, 1, 1)
        _ShadowColor ("Shadow sheet", Color) = (0.055, 0.058, 0.075, 0.95)
        _GridColor ("Shadow grid", Color) = (0.16, 0.16, 0.19, 1)
        _EdgeColor ("Lit edge (HDR)", Color) = (1.6, 1.25, 0.9, 1)
        _HazeColor ("Light haze over the pit", Color) = (1.0, 0.84, 0.62, 0.10)
        _GlowColor ("Glow at the shadow's edge (void side)", Color) = (1.0, 0.82, 0.58, 0.35)
        _PreviewColor ("Preview", Color) = (1.0, 0.80, 0.56, 0.85)
        _PreviewLossColor ("Preview: cell disappears", Color) = (0.78, 0.16, 0.13, 0.75)
        _FogColor ("Fog layer colour", Color) = (0.03, 0.028, 0.03, 0.3)
        _EdgePixels ("Edge line width (px)", Float) = 1.6
        _EdgeMetres ("Edge line width near (m)", Float) = 0.035
        _GlowMetres ("Edge glow width (m)", Float) = 0.35
        _LightSolid ("Light is floor", Float) = 0
        _PreviewOn ("Preview on", Float) = 0
        _FogLayer ("Pit fog layer", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-20" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_ShadowMask);
            SAMPLER(sampler_linear_clamp);
            CBUFFER_START(UnityPerMaterial)
                float4 _ShadowMask_ST;
                float4 _ShadowMaskRect;
                float4 _ShadowMaskSize;
                half4 _ShadowColor;
                half4 _GridColor;
                half4 _EdgeColor;
                half4 _HazeColor;
                half4 _GlowColor;
                half4 _PreviewColor;
                half4 _PreviewLossColor;
                half4 _FogColor;
                float _EdgePixels;
                float _EdgeMetres;
                float _GlowMetres;
                float _LightSolid;
                float _PreviewOn;
                float _FogLayer;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            half4 Cell(int2 c)
            {
                int2 size = int2(_ShadowMaskSize.xy);
                if (c.x < 0 || c.y < 0 || c.x >= size.x || c.y >= size.y) return half4(0, 0, 0, 0);
                return LOAD_TEXTURE2D(_ShadowMask, c);
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }

            // "walkable" field from the bilinear mask: 1 = solid (or a platform), 0 = lit void; its 0.5 contour is the
            // cell boundary (texel centres are cell centres)
            float Walk(float2 uv, float channel)
            {
                half4 m = SAMPLE_TEXTURE2D_LOD(_ShadowMask, sampler_linear_clamp, uv, 0);
                float s = channel < 0.5 ? m.r : m.g;
                return saturate(s + 1.0 - m.b);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 local = (i.positionWS.xz - _ShadowMaskRect.xy) / _ShadowMaskRect.zw * _ShadowMaskSize.xy;
                int2 c = int2(floor(local));
                half4 m = Cell(c);
                clip(m.b - 0.5h); // platforms (and outside the area) are drawn by the level, not here
                if (_FogLayer > 0.5) return _FogColor;

                float2 uv = local * _ShadowMaskSize.zw;
                float metresPerCell = _ShadowMaskRect.z * _ShadowMaskSize.z;
                bool solid = m.r > 0.5h;

                // distance to the solid/void boundary, in metres (field gradient) and in pixels (screen derivative)
                float f = Walk(uv, 0);
                float2 grad = float2(ddx(f), ddy(f));
                float fw = max(length(grad), 1e-5);
                float distPx = abs(f - 0.5) / fw;
                float slope = 1.0 / max(metresPerCell, 1e-4);               // field change per metre across an edge
                float distM = abs(f - 0.5) / slope;
                float onEdge = f > 0.02 && f < 0.98 ? 1.0 : 0.0;
                float line_ = onEdge * max(1.0 - smoothstep(_EdgePixels * 0.5, _EdgePixels, distPx),
                                           1.0 - smoothstep(_EdgeMetres * 0.6, _EdgeMetres, distM));

                half4 col;
                if (solid)
                {
                    float2 w = i.positionWS.xz;
                    half grain = (Noise(w * 3.1) * 0.6 + Noise(w * 11.0) * 0.4) - 0.5;
                    float2 g = abs(frac(w * 2.0) - 0.5);
                    float2 gw = fwidth(w * 2.0);
                    half grid = saturate(1.0 - min((0.5 - g.x) / max(gw.x * 1.2, 1e-4), (0.5 - g.y) / max(gw.y * 1.2, 1e-4)));
                    half fade = saturate(1.0 - max(gw.x, gw.y) * 1.5);       // the grid fades out where it would alias
                    half3 rgb = _ShadowColor.rgb * (1.0 + grain * 0.35);
                    rgb = lerp(rgb, _GridColor.rgb, grid * fade * 0.55);
                    col = half4(rgb, _ShadowColor.a);
                    col = lerp(col, half4(_EdgeColor.rgb, 1), saturate(line_));
                }
                else
                {
                    // haze with slow drifting motes; a soft glow hugging the shadow's edge
                    float2 w = i.positionWS.xz;
                    half motes = Noise(w * 1.7 + _Time.y * float2(0.05, 0.03)) * Noise(w * 4.3 - _Time.y * 0.04);
                    half a = _HazeColor.a * (0.75 + motes * 0.6);
                    float glow = (f > 0.002) ? exp(-distM / max(_GlowMetres, 1e-3)) : 0.0;
                    half3 rgb = _HazeColor.rgb;
                    col = half4(lerp(rgb, _GlowColor.rgb, saturate(glow)), saturate(a + _GlowColor.a * glow));
                    col = lerp(col, half4(_EdgeColor.rgb, 1), saturate(line_) * 0.65);
                }

                if (_PreviewOn > 0.5)
                {
                    bool next = m.g > 0.5h;
                    float fn = Walk(uv, 1);
                    float fwn = max(length(float2(ddx(fn), ddy(fn))), 1e-5);
                    float edgeN = (fn > 0.02 && fn < 0.98) ? 1.0 - smoothstep(1.0, 2.2, abs(fn - 0.5) / fwn) : 0.0;
                    float s = i.positionWS.x + i.positionWS.z;
                    half stripe = step(0.5, frac(s * 1.6 - _Time.y * 0.6));
                    half dash = step(0.42, frac(s * 1.2 + _Time.y * 1.2));
                    if (edgeN * dash > 0.5) col = half4(_PreviewColor.rgb * 1.4, 1);
                    else if (next && !solid && stripe > 0.5h) col = lerp(col, half4(_PreviewColor.rgb, 1), _PreviewColor.a);
                    else if (!next && solid && stripe > 0.5h) col = lerp(col, half4(_PreviewLossColor.rgb, 1), _PreviewLossColor.a);
                }
                return col;
            }
            ENDHLSL
        }
    }
}
