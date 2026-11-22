// Ch5 §3.3 / §3.4 shadow surface. Reads the CPU-computed cell mask of its ShadowSurface (same cells as the floor
// colliders; never the shadow map): R = solid now, G = solid in the previewed mirror step, B = chasm cell.
// Shadow rule: solid = dark opaque slab with a fine grid and a bright rim ("you can walk here"); void = a very faint
// haze over the dark pit. Light rule (_LightSolid = 1): solid = warm light slab, void = faint dark haze.
// Preview (_PreviewOn = 1): cells that the next step makes solid get moving stripes, the next step's outline a dashed
// line, cells that would vanish get red stripes. _FogLayer = 1 turns the material into one of the pit's depth-fog
// sheets (flat colour over chasm cells only). Hand-written HLSL (project rule: no Shader Graph).
Shader "NullSpace/SHD_ShadowSurface"
{
    Properties
    {
        _ShadowMask ("Cell mask (set per renderer)", 2D) = "black" {}
        _ShadowMaskRect ("Mask rect x0 z0 width depth", Vector) = (0, 0, 1, 1)
        _ShadowMaskSize ("Mask size nx nz 1/nx 1/nz", Vector) = (1, 1, 1, 1)
        _SolidColor ("Walkable (shadow rule)", Color) = (0.13, 0.15, 0.27, 1)
        _GridColor ("Walkable grid", Color) = (0.36, 0.40, 0.62, 1)
        _RimColor ("Walkable rim", Color) = (0.98, 0.80, 0.62, 1)
        _VoidColor ("Void haze (shadow rule)", Color) = (0.05, 0.05, 0.12, 0.22)
        _LitSolidColor ("Walkable (light rule)", Color) = (0.98, 0.86, 0.70, 1)
        _LitGridColor ("Walkable grid (light rule)", Color) = (0.82, 0.64, 0.50, 1)
        _VoidShadowColor ("Void haze (light rule)", Color) = (0.04, 0.04, 0.09, 0.30)
        _PreviewColor ("Preview", Color) = (1.0, 0.78, 0.55, 0.85)
        _PreviewLossColor ("Preview: cell disappears", Color) = (0.86, 0.22, 0.20, 0.75)
        _FogColor ("Fog layer colour", Color) = (0.02, 0.02, 0.05, 0.3)
        _GridScale ("Grid lines per metre", Float) = 2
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
            CBUFFER_START(UnityPerMaterial)
                float4 _ShadowMask_ST;
                float4 _ShadowMaskRect;
                float4 _ShadowMaskSize;
                half4 _SolidColor;
                half4 _GridColor;
                half4 _RimColor;
                half4 _VoidColor;
                half4 _LitSolidColor;
                half4 _LitGridColor;
                half4 _VoidShadowColor;
                half4 _PreviewColor;
                half4 _PreviewLossColor;
                half4 _FogColor;
                float _GridScale;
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

            // One texel per cell, read exactly (no filtering): the picture is the collider.
            half4 Cell(int2 c)
            {
                int2 size = int2(_ShadowMaskSize.xy);
                if (c.x < 0 || c.y < 0 || c.x >= size.x || c.y >= size.y) return half4(0, 0, 0, 0);
                return LOAD_TEXTURE2D(_ShadowMask, c);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 local = (i.positionWS.xz - _ShadowMaskRect.xy) / _ShadowMaskRect.zw * _ShadowMaskSize.xy;
                int2 c = int2(floor(local));
                half4 m = Cell(c);
                clip(m.b - 0.5h); // platforms (and outside the area) are drawn by the level, not here
                if (_FogLayer > 0.5) return _FogColor;

                bool solid = m.r > 0.5h;
                // Rim: a solid cell next to a non-solid chasm cell (one cell = 6.25 cm, a crisp edge line).
                half4 n0 = Cell(c + int2(1, 0)), n1 = Cell(c + int2(-1, 0)), n2 = Cell(c + int2(0, 1)), n3 = Cell(c + int2(0, -1));
                bool rim = solid && ((n0.b > 0.5h && n0.r < 0.5h) || (n1.b > 0.5h && n1.r < 0.5h)
                                  || (n2.b > 0.5h && n2.r < 0.5h) || (n3.b > 0.5h && n3.r < 0.5h));
                float2 g = abs(frac(i.positionWS.xz * _GridScale) - 0.5);
                half gridLine = step(0.465, max(g.x, g.y));

                half4 color;
                if (_LightSolid > 0.5)
                    color = solid ? half4(lerp(_LitSolidColor.rgb, _LitGridColor.rgb, gridLine), 1) : _VoidShadowColor;
                else
                    color = solid ? half4(lerp(_SolidColor.rgb, _GridColor.rgb, gridLine), 1) : _VoidColor;
                if (rim) color = half4(_LightSolid > 0.5 ? _SolidColor.rgb : _RimColor.rgb, 1);

                if (_PreviewOn > 0.5)
                {
                    bool next = m.g > 0.5h;
                    bool edge = next && ((n0.b > 0.5h && n0.g < 0.5h) || (n1.b > 0.5h && n1.g < 0.5h)
                                      || (n2.b > 0.5h && n2.g < 0.5h) || (n3.b > 0.5h && n3.g < 0.5h));
                    float s = i.positionWS.x + i.positionWS.z;
                    half stripe = step(0.5, frac(s * 2.5 - _Time.y * 0.8));
                    half dash = step(0.45, frac(s * 1.5 + _Time.y * 1.2));
                    if (edge && dash > 0.5h) color = half4(_PreviewColor.rgb, 1);
                    else if (next && !solid && stripe > 0.5h) color = lerp(color, half4(_PreviewColor.rgb, 1), _PreviewColor.a);
                    else if (!next && solid && stripe > 0.5h) color = lerp(color, half4(_PreviewLossColor.rgb, 1), _PreviewLossColor.a);
                }
                return color;
            }
            ENDHLSL
        }
    }
}
