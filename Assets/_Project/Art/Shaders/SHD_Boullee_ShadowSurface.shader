// Chapter 5 Boullée look of the shadow surface (contract §3.3 / §3.4; replaces the greybox look of SHD_ShadowSurface on
// Boullee_v1 levels, same per-renderer inputs set by Puzzles/ShadowSurface: _ShadowMask R = solid now, G = solid in the
// previewed step, B = chasm cell; _ShadowMaskRect, _ShadowMaskSize). Still never reads a shadow map: picture = collider.
// A4 (ArtBible Ch5_A4_Blender_Lookdev_Rules.md §3): the bridge is the pier's shadow taking form, not a neon outline.
//   shadow (solid)  shadowed stone: a cool dark slab lit only by the room's ambient (SH), faint grain, a very faint
//                   0.5 m grid; it darkens a little towards its edge (the umbra rim), so the walkable border reads
//                   without a line
//   penumbra        the solid/void border is softened like a real sun shadow: width = distance from the surface to the
//                   caster along the light (ray against the caster boxes _CasterMin/Max0..3) x _SunTan, the same sun
//                   angle as the Blender bake and the real-time soft shadows. The 0.5 level stays on the cell border
//                   (the collider), so "where the shade is more than half" = walkable; a 1 px AA floor keeps it crisp far off
//   light (void)    almost transparent warm haze over the deep pit, with dust motes on several layers above and below
//                   the surface: each mote is drawn only where its own point is in light (projected along the light onto
//                   the mask), so the dust visibly stops at the shadow's edge
//   preview         cells the next step adds: a ghosted shadow slab, slowly breathing; cells it removes: warm light
//                   seeping through; the next border as a subdued cool dashed line (no neon)
//   _LightSolid = 1 light is the floor: the slab is warm lit stone, the void a dark haze
//   _FogLayer = 1   one of the pit's depth-fog sheets: flat colour over chasm cells only (compiled pits hide them)
// Hand-written HLSL (project rule: no Shader Graph).
Shader "NullSpace/SHD_Boullee_ShadowSurface"
{
    Properties
    {
        _ShadowMask ("Cell mask (set per renderer)", 2D) = "black" {}
        _ShadowMaskRect ("Mask rect x0 z0 width depth", Vector) = (0, 0, 1, 1)
        _ShadowMaskSize ("Mask size nx nz 1/nx 1/nz", Vector) = (1, 1, 1, 1)
        _ShadowColor ("Shadowed stone albedo, alpha = opacity", Color) = (0.34, 0.35, 0.40, 0.97)
        _GridColor ("Grid (multiplier)", Color) = (0.82, 0.84, 0.90, 1)
        _LitColor ("Lit floor albedo (_LightSolid)", Color) = (0.80, 0.72, 0.60, 0.96)
        _HazeColor ("Light haze over the pit", Color) = (1.0, 0.84, 0.62, 0.05)
        _MoteColor ("Dust motes in the light (HDR)", Color) = (0.9, 0.76, 0.56, 1)
        _PreviewColor ("Preview ghost: opacity of the shadow-to-be", Color) = (1, 1, 1, 0.62)
        _PreviewLossColor ("Preview: light seeping in", Color) = (1.0, 0.86, 0.66, 0.22)
        _OutlineColor ("Preview outline", Color) = (0.70, 0.76, 0.88, 0.7)
        _FogColor ("Fog layer colour", Color) = (0.03, 0.028, 0.03, 0.3)
        _SunTan ("tan(sun angular diameter)", Float) = 0.0244
        _MinPenumbra ("Penumbra width at the caster (m)", Float) = 0.02
        _RimMetres ("Umbra rim width (m)", Float) = 0.30
        _Ambient ("Ambient (SH) multiplier", Float) = 2.0
        _Exposure ("Exposure", Float) = 1.45
        _CasterMin0 ("Caster 0 min (w = 1 if used)", Vector) = (0, 0, 0, 0)
        _CasterMax0 ("Caster 0 max", Vector) = (0, 0, 0, 0)
        _CasterMin1 ("Caster 1 min", Vector) = (0, 0, 0, 0)
        _CasterMax1 ("Caster 1 max", Vector) = (0, 0, 0, 0)
        _CasterMin2 ("Caster 2 min", Vector) = (0, 0, 0, 0)
        _CasterMax2 ("Caster 2 max", Vector) = (0, 0, 0, 0)
        _CasterMin3 ("Caster 3 min", Vector) = (0, 0, 0, 0)
        _CasterMax3 ("Caster 3 max", Vector) = (0, 0, 0, 0)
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_ShadowMask);
            SAMPLER(sampler_linear_clamp);
            CBUFFER_START(UnityPerMaterial)
                float4 _ShadowMask_ST;
                float4 _ShadowMaskRect;
                float4 _ShadowMaskSize;
                half4 _ShadowColor;
                half4 _GridColor;
                half4 _LitColor;
                half4 _HazeColor;
                half4 _MoteColor;
                half4 _PreviewColor;
                half4 _PreviewLossColor;
                half4 _OutlineColor;
                half4 _FogColor;
                float _SunTan;
                float _MinPenumbra;
                float _RimMetres;
                half _Ambient;
                half _Exposure;
                float4 _CasterMin0, _CasterMax0, _CasterMin1, _CasterMax1, _CasterMin2, _CasterMax2, _CasterMin3, _CasterMax3;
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

            float2 ToUV(float2 xz) { return (xz - _ShadowMaskRect.xy) / _ShadowMaskRect.zw; }

            // "walkable" field from the bilinear mask: 1 = solid (or a platform), 0 = lit void; its 0.5 contour is the
            // cell boundary (texel centres are cell centres)
            float Walk(float2 uv, float channel)
            {
                half4 m = SAMPLE_TEXTURE2D_LOD(_ShadowMask, sampler_linear_clamp, uv, 0);
                float s = channel < 0.5 ? m.r : m.g;
                return saturate(s + 1.0 - m.b);
            }

            // distance along the light from p to the nearest caster (slab test against the boxes grown by 0.4 m so
            // points just outside the shadow still find their caster); large when nothing is near
            float CasterDistance(float3 p, float3 l)
            {
                float best = 1e4;
                float4 mins[4] = { _CasterMin0, _CasterMin1, _CasterMin2, _CasterMin3 };
                float4 maxs[4] = { _CasterMax0, _CasterMax1, _CasterMax2, _CasterMax3 };
                [unroll] for (int k = 0; k < 4; k++)
                {
                    if (mins[k].w < 0.5) continue;
                    float3 lo = mins[k].xyz - 0.4, hi = maxs[k].xyz + 0.4;
                    float3 inv = 1.0 / (abs(l) > 1e-5 ? l : 1e-5);
                    float3 t0 = (lo - p) * inv, t1 = (hi - p) * inv;
                    float3 tn = min(t0, t1), tf = max(t0, t1);
                    float a = max(max(tn.x, tn.y), tn.z), b = min(min(tf.x, tf.y), tf.z);
                    if (b >= max(a, 0.0)) best = min(best, max(a, 0.0));
                }
                return best;
            }

            // soft shadow coverage at xz: the walkable field averaged over a disc of the penumbra's width (12 taps)
            float Soft(float2 xz, float radius, float channel)
            {
                static const float2 disc[12] = {
                    float2(1, 0), float2(0.5, 0.866), float2(-0.5, 0.866), float2(-1, 0), float2(-0.5, -0.866), float2(0.5, -0.866),
                    float2(0.5, 0.0), float2(0.25, 0.433), float2(-0.25, 0.433), float2(-0.5, 0.0), float2(-0.25, -0.433), float2(0.25, -0.433) };
                float sum = Walk(ToUV(xz), channel) * 2.0;
                [unroll] for (int k = 0; k < 12; k++) sum += Walk(ToUV(xz + disc[k] * radius), channel);
                return sum / 14.0;
            }

            // dust motes on a horizontal layer h metres above (or below) the surface, seen along the view ray; drawn
            // only where that point is lit (projected along the light onto the mask)
            half Motes(float3 cam, float3 view, float y, float h, float3 l, float seed)
            {
                float ly = y + h;
                float s = (ly - cam.y) / (abs(view.y) > 1e-4 ? view.y : 1e-4);
                if (s <= 0.0) return 0;
                float3 q = cam + view * s;
                float2 drift = _Time.y * float2(0.035, -0.02) * (1.0 + seed * 0.3);
                float2 g = q.xz * 2.6 + seed * 17.0 + drift;
                float2 cell = floor(g), f = frac(g) - 0.5;
                float r = Hash(cell + seed);
                float2 o = (float2(Hash(cell + 3.1), Hash(cell + 7.7)) - 0.5) * 0.6;
                float d = length(f - o);
                float size = 0.010 + 0.008 * r;
                // a speck, never larger than about two pixels' worth of softness
                float soft = max(size, length(fwidth(q.xz * 2.6)) * 1.2);
                half mote = (r > 0.90 ? 1.0h : 0.0h) * saturate(1.0 - d / soft) * saturate(size / soft);
                // the light column: q is lit when its projection onto the surface along the light is not in shadow
                float2 p = q.xz - l.xz * (h / max(l.y, 0.05));
                float lit = 1.0 - Walk(ToUV(p), 0);
                half twinkle = 0.6h + 0.4h * sin(_Time.y * (0.7 + r) + r * 40.0);
                return mote * smoothstep(0.35, 0.65, lit) * twinkle * saturate(1.0 - s / 40.0);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 local = (i.positionWS.xz - _ShadowMaskRect.xy) / _ShadowMaskRect.zw * _ShadowMaskSize.xy;
                int2 c = int2(floor(local));
                half4 m = Cell(c);
                clip(m.b - 0.5h); // platforms (and outside the area) are drawn by the level, not here
                if (_FogLayer > 0.5) return _FogColor;

                float3 l = normalize(_MainLightPosition.xyz);
                if (l.y < 0.05) l = normalize(float3(l.x, 0.05, l.z));
                float3 p = i.positionWS;
                float2 uv = ToUV(p.xz);
                float metresPerCell = _ShadowMaskRect.z * _ShadowMaskSize.z;

                // penumbra: width from the distance to the caster along the light; never below one pixel (AA)
                float t = CasterDistance(p, l);
                float pixel = length(fwidth(p.xz));
                float width = t < 1e3 ? max(t * _SunTan, _MinPenumbra) : _MinPenumbra;
                float radius = max(width * 0.5, pixel * 0.7);
                float shade = Soft(p.xz, radius, 0);                 // 1 in full shadow, 0.5 on the cell border
                // keep the 0.5 level exactly on the collider's border: sharpen the averaged field around 0.5 a little
                // when the hard field disagrees (thin features would otherwise lose their middle)
                float hard = Walk(uv, 0);
                shade = lerp(shade, hard, 0.15);

                // distance inside the shadow from its border (metres), for the umbra rim
                float inner = saturate(Soft(p.xz, _RimMetres * 0.5, 0) * 2.0 - 1.0);

                float3 cam = _WorldSpaceCameraPos;
                float3 view = normalize(p - cam);
                half3 ambient = SampleSH(half3(0, 1, 0)) * _Ambient;

                // the shadowed slab: stone in shade
                float2 w = p.xz;
                half grain = (Noise(w * 3.1) * 0.6 + Noise(w * 11.0) * 0.3 + Noise(w * 37.0) * 0.1) - 0.5;
                float2 gg = abs(frac(w * 2.0) - 0.5);
                float2 gw = fwidth(w * 2.0);
                half grid = saturate(1.0 - min((0.5 - gg.x) / max(gw.x * 1.2, 1e-4), (0.5 - gg.y) / max(gw.y * 1.2, 1e-4)));
                half gridFade = saturate(1.0 - max(gw.x, gw.y) * 1.5);
                bool lightFloor = _LightSolid > 0.5;
                half3 slabAlbedo = lightFloor ? _LitColor.rgb : _ShadowColor.rgb;
                half3 slab = slabAlbedo * (1.0h + grain * 0.30h);
                slab *= lerp(1.0h, _GridColor.rgb, grid * gridFade * 0.5h);
                slab *= lerp(0.72h, 1.0h, inner);                      // umbra rim: a touch darker towards the edge
                // shadowed stone is lit by the room, not by the sun: the probe's ambient plus a little of the main
                // light's bounce (the lit banks around it), so its grain and grid stay readable
                slab *= lightFloor ? _MainLightColor.rgb * 0.6h + ambient : ambient + _MainLightColor.rgb * 0.035h;

                // the light over the pit: thin haze + motes on five layers (above and below the surface)
                half motes = 0;
                motes += Motes(cam, view, p.y, 0.35, l, 1.0);
                motes += Motes(cam, view, p.y, 1.1, l, 2.0);
                motes += Motes(cam, view, p.y, 2.2, l, 3.0);
                motes += Motes(cam, view, p.y, -0.8, l, 4.0) * 0.5h;
                motes *= 0.6h;
                half3 haze = lightFloor ? half3(0.03h, 0.03h, 0.035h) : _HazeColor.rgb * _MainLightColor.rgb * 0.5h;
                half hazeA = lightFloor ? 0.5h : _HazeColor.a;
                half3 voidRgb = haze;
                half voidA = hazeA;
                if (!lightFloor)
                {
                    voidRgb = lerp(haze, _MoteColor.rgb, saturate(motes));
                    voidA = saturate(hazeA + motes * 0.8h);
                }

                // compose: shade = coverage of the slab (soft penumbra)
                half a = _ShadowColor.a * shade;
                half3 rgb = slab;
                half4 col = half4(lerp(voidRgb, rgb, saturate(a / max(a + voidA * (1.0 - a), 1e-4))), saturate(a + voidA * (1.0 - a)));
                // the void side of the penumbra is in partial light: a faint warm lift right at the edge
                col.rgb += _HazeColor.rgb * _MainLightColor.rgb * 0.03h * (1.0h - abs(shade * 2.0h - 1.0h)) * (lightFloor ? 0.0h : 1.0h);

                if (_PreviewOn > 0.5)
                {
                    half breathe = 0.75h + 0.25h * sin(_Time.y * 2.4);
                    float ghost = Soft(p.xz, radius, 1);               // the next step's soft shadow
                    half gain = saturate(ghost - shade);               // shadow that will appear
                    half loss = saturate(shade - ghost);               // shadow that will go
                    // the shadow-to-be: the same shadowed stone, ghosted (half opacity, slowly breathing)
                    half ga = gain * _PreviewColor.a * breathe;
                    col.rgb = lerp(col.rgb, slab, ga / max(col.a + ga * (1.0h - col.a), 1e-3h));
                    col.a = saturate(col.a + ga * (1.0h - col.a));
                    // the shadow that will go: warm light seeping into it
                    half la = loss * _PreviewLossColor.a * breathe;
                    col.rgb = lerp(col.rgb, _PreviewLossColor.rgb * ambient * 1.6h, la);
                    // the next border: a subdued dashed line, ~1.5 px
                    float fn = Walk(uv, 1);
                    float fwn = max(length(float2(ddx(fn), ddy(fn))), 1e-5);
                    float edgeN = (fn > 0.02 && fn < 0.98) ? 1.0 - smoothstep(0.75, 1.6, abs(fn - 0.5) / fwn) : 0.0;
                    float s = p.x + p.z;
                    half dash = step(0.45, frac(s * 1.4 - _Time.y * 0.5));
                    col.rgb = lerp(col.rgb, _OutlineColor.rgb * (ambient + 0.25h), edgeN * dash * _OutlineColor.a);
                    col.a = max(col.a, edgeN * dash * _OutlineColor.a);
                }
                col.rgb *= _Exposure;
                return col;
            }
            ENDHLSL
        }
    }
}
