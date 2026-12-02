// Chapter 5 Boullée look of the shadow surface (contract §3.3 / §3.4; replaces the greybox look of SHD_ShadowSurface on
// Boullee_v1 levels, same per-renderer inputs set by Puzzles/ShadowSurface: _ShadowMask R = solid now, G = solid in the
// previewed step, B = chasm cell; _ShadowMaskRect, _ShadowMaskSize). Still never reads a shadow map: picture = collider.
// A4 (ArtBible Ch5_A4_Blender_Lookdev_Rules.md §3): the bridge is the pier's shadow taking form, not a neon outline.
// A5 (Ch5_A4_Review ①): the shadow reads as a SOLID SLAB AT WALKWAY HEIGHT with a clear walkable boundary:
//   shadow (solid)  the banks' own floor stone in shade: the Slab texture + trim map in the banks' exact texture space
//                   (_SlabOrigin = the room's origin, 4 m repeats), so the 2 m slab joints run on across the chasm (a faint
//                   3-5 % value step), lit by the room's ambient
//   edge            a 2-4 cm cool Fresnel line on the slab side (dimmer than the walls), and outside it, over the pit, a
//                   dark contact band (the slab's thickness seen over its edge)
//   penumbra        width = distance to the caster along the light x _SunTan (same sun angle as the bake), 8-tap disc,
//                   only inside the penumbra band (a 5-tap test skips solid / void interiors: frame time, review ①)
//   light (void)    almost transparent warm haze over the deep pit, dust motes on three layers, each drawn only where its
//                   own point is in light; over the slab they thin out (no dust within 0.5 m above the bridge)
//   preview         cells the next step adds: a ghost slab at 0.8 opacity breathing over 1.5 s; cells it removes: warm
//                   light seeping in; the next border as warm-white dashes (>= 2 px, the open membrane's colour: in this
//                   chapter "glowing = walkable")
//   _LightSolid = 1 light is the floor: the slab is warm lit stone, the void a dark haze
//   _FogLayer = 1   one of the pit's depth-fog sheets: flat colour over chasm cells only (compiled pits hide them)
//   night (B2, Playtest_Ch5_ExpertReview_v1; _BoulleeNight = 1, Rendering/BoulleeNightLight) a walkable slab is moon-white
//                   stone (_NightStone at least) with a moon-white lip and the dark contact band of its thickness, for
//                   both rules, so the walkway always reads brighter than the pit. Day path unchanged (branch on the
//                   global). A surface that is fog takes SHD_Boullee_NightFog instead (Rendering/BoulleeNightFog).
//   night edge (B2 fix) the slab's outline at night is analytic: Puzzles/ShadowSurface packs the shadow polygons the cells
//                   are made from (_ShadowPolys, Spatial/ShadowEdgeField); EdgeMargin is the signed distance to the inner
//                   envelope of the cells' staircase (> 0 = the whole cell under the pixel is solid). The slab ends there
//                   and the lip lies just inside it: straight, anti-aliased, never wider than the collider. Without
//                   polygons (count 0) the mask-only edge as before.
//   round 3 (c5-look2-r3, BoulleeBridgeState.hlsl; _BridgeOn = 1, set with _BridgeMap / _BridgeJoin per renderer by
//                   Rendering/BoulleeBridgeState): solid cells that do not join two banks (_BridgeMap R = 0) and the crank
//                   preview's ghost show as broken fragments with dashed edges, never a continuous slab; a span that joins
//                   two banks is the slab as above; joined lights the span where it meets each bank (_BridgeMap G).
// Hand-written HLSL (project rule: no Shader Graph).
Shader "NullSpace/SHD_Boullee_ShadowSurface"
{
    Properties
    {
        _ShadowMask ("Cell mask (set per renderer)", 2D) = "black" {}
        _ShadowMaskRect ("Mask rect x0 z0 width depth", Vector) = (0, 0, 1, 1)
        _ShadowMaskSize ("Mask size nx nz 1/nx 1/nz", Vector) = (1, 1, 1, 1)
        _ShadowColor ("Shadowed stone albedo, alpha = opacity (A11: the banks' ashlar, bpal bank_floor)", Color) = (0.19, 0.18, 0.165, 0.985)
        [NoScaleOffset] _SlabTex ("Banks' floor texture (TEX_Boullee_Slab)", 2D) = "grey" {}
        [NoScaleOffset] _SlabTrim ("Its trim map (TEX_Boullee_Slab_N)", 2D) = "bump" {}
        _SlabOrigin ("Banks' texture origin xz (room origin), metres per repeat along x (z) and along z (w; 0 = z)", Vector) = (0, 0, 4, 0)
        _EdgeColor ("Cool Fresnel edge (HDR, below the walls' luminance)", Color) = (0.50, 0.60, 0.78, 1)
        _EdgeMetres ("Edge line width (m)", Float) = 0.04
        _ShadeGain ("A11 (lead review): light on the slab in shade, x (ambient + 5 % sun): matches the banks' shaded floor", Float) = 1
        _EdgeGain ("A11: the edge = the slab's own stone, this much brighter (a lit lip, not a coloured line)", Float) = 1.8
        _ContactMetres ("Contact band over the pit (m)", Float) = 0.07
        _LitColor ("Lit floor albedo (_LightSolid)", Color) = (0.80, 0.72, 0.60, 0.96)
        _HazeColor ("Light haze over the pit", Color) = (1.0, 0.84, 0.62, 0.05)
        _MoteColor ("Dust motes in the light (HDR)", Color) = (0.9, 0.76, 0.56, 1)
        _PreviewColor ("Preview ghost: opacity of the shadow-to-be", Color) = (1, 1, 1, 0.8)
        _PreviewLossColor ("Preview: light seeping in", Color) = (1.0, 0.86, 0.66, 0.22)
        [HDR] _OutlineColor ("Preview outline (warm white = the open membrane)", Color) = (1.35, 1.15, 0.88, 1)
        _FogColor ("Fog layer colour", Color) = (0.03, 0.028, 0.03, 0.3)
        _SunTan ("tan(sun angular diameter)", Float) = 0.0244
        _MinPenumbra ("Penumbra width at the caster (m)", Float) = 0.02
        _RimMetres ("Umbra rim width (m)", Float) = 0.30
        _Ambient ("Ambient (SH) multiplier", Float) = 2.4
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
        _NightStone ("B2 night: the slab's moon-white stone (linear radiance, before exposure)", Color) = (0.20, 0.22, 0.27, 1)
        _NightLip ("B2 night: the slab's lip", Color) = (0.50, 0.55, 0.66, 1)
        [NoScaleOffset] _ShadowPolys ("B2 fix: shadow polygons' half-planes (set per renderer)", 2D) = "black" {}
        _ShadowPolyCount ("B2 fix: polygon rows in _ShadowPolys (set per renderer; 0 = mask-only edge)", Float) = 0
        [NoScaleOffset] _BridgeMap ("Round 3: R = span joining two banks, G = nearness to a bank (set per renderer)", 2D) = "black" {}
        _BridgeOn ("Round 3: three-state look on (set per renderer)", Float) = 0
        _BridgeJoin ("Round 3: joined light", Range(0, 1)) = 0
        [HDR] _JoinColour ("Round 3: joined light colour (linear, before exposure)", Color) = (1.35, 1.15, 0.88, 1)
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
            #include "BoulleeBridgeState.hlsl"
            TEXTURE2D(_ShadowMask);
            SAMPLER(sampler_linear_clamp);
            TEXTURE2D(_SlabTex); SAMPLER(sampler_SlabTex);
            TEXTURE2D(_SlabTrim);
            TEXTURE2D(_BridgeMap);
            TEXTURE2D_FLOAT(_ShadowPolys);   // B2 fix: Spatial/ShadowEdgeField rows (9 texels: 8 half-planes + bbox)
            float _BoulleeNight;       // B2: global (Rendering/BoulleeNightLight)
            float _BoulleeCapturing;   // A14: set by Rendering/BoulleeThroughViewRig while a film / probe capture renders
            CBUFFER_START(UnityPerMaterial)
                float4 _ShadowMask_ST;
                float4 _ShadowMaskRect;
                float4 _ShadowMaskSize;
                half4 _ShadowColor;
                float4 _SlabOrigin;
                half4 _EdgeColor;
                float _EdgeMetres;
                half _ShadeGain;
                half _EdgeGain;
                float _ContactMetres;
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
                half4 _NightStone;
                half4 _NightLip;
                float _ShadowPolyCount;
                float _BridgeOn;
                half _BridgeJoin;
                half4 _JoinColour;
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

            // the same field, cubic B-spline reconstructed (4 bilinear taps, ~2-cell support): its 0.5 contour runs
            // straight along a diagonal border instead of tracing the 6.25 cm staircase of the cells (A5)
            float WalkS(float2 uv, float channel)
            {
                float2 n = _ShadowMaskSize.xy;
                float2 st = uv * n - 0.5;
                float2 i = floor(st), f = st - i;
                float2 f2 = f * f, f3 = f2 * f;
                float2 w0 = (1.0 - 3.0 * f + 3.0 * f2 - f3) / 6.0;
                float2 w1 = (4.0 - 6.0 * f2 + 3.0 * f3) / 6.0;
                float2 w2 = (1.0 + 3.0 * f + 3.0 * f2 - 3.0 * f3) / 6.0;
                float2 w3 = f3 / 6.0;
                float2 g0 = w0 + w1, g1 = w2 + w3;
                float2 h0 = (i - 0.5 + w1 / g0) / n, h1 = (i + 1.5 + w3 / g1) / n;
                return g0.y * (g0.x * Walk(float2(h0.x, h0.y), channel) + g1.x * Walk(float2(h1.x, h0.y), channel))
                     + g1.y * (g0.x * Walk(float2(h0.x, h1.y), channel) + g1.x * Walk(float2(h1.x, h1.y), channel));
            }

            // B2 fix: Spatial/ShadowEdgeField.Margin (same arithmetic): signed metres to the inner envelope of the solid
            // cells' staircase (> 0: the whole cell under q is solid), exact within ShadowEdgeField.Reach of an edge
            float EdgeMargin(float2 q, bool lightRule)
            {
                float w = lightRule ? 1e4 : -1e4;
                int n = (int)_ShadowPolyCount;
                for (int k = 0; k < n; k++)
                {
                    float4 bb = LOAD_TEXTURE2D(_ShadowPolys, int2(8, k));
                    if (any(q < bb.xy - 1.5) || any(q > bb.zw + 1.5)) continue;   // ShadowEdgeField.SkipMetres
                    float m = -1e9;
                    [unroll] for (int i = 0; i < 8; i++)
                    {
                        float4 e = LOAD_TEXTURE2D(_ShadowPolys, int2(i, k));
                        m = max(m, dot(e.xy, q) - e.z + (lightRule ? -e.w : e.w));
                    }
                    w = lightRule ? min(w, m) : max(w, -m);
                }
                return w;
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

            // soft shadow coverage at xz: the walkable field averaged over a disc of the penumbra's width (8 taps + centre)
            float Soft(float2 xz, float radius, float channel)
            {
                static const float2 disc[8] = {
                    float2(1, 0), float2(0.707, 0.707), float2(0, 1), float2(-0.707, 0.707),
                    float2(-1, 0), float2(-0.707, -0.707), float2(0, -1), float2(0.707, -0.707) };
                static const float rr[8] = { 1.0, 0.55, 1.0, 0.55, 1.0, 0.55, 1.0, 0.55 };
                float sum = WalkS(ToUV(xz), channel) * 2.0;
                [unroll] for (int k = 0; k < 8; k++) sum += WalkS(ToUV(xz + disc[k] * (radius * rr[k])), channel);
                return sum / 10.0;
            }

            // 1 / 0 when the whole disc of `radius` round xz is solid / void (4 taps on its rim + the centre), else -1
            float Uniform(float2 xz, float radius, float channel, out float centre)
            {
                centre = Walk(ToUV(xz), channel);
                float a = Walk(ToUV(xz + float2(radius, 0)), channel), b = Walk(ToUV(xz - float2(radius, 0)), channel);
                float c = Walk(ToUV(xz + float2(0, radius)), channel), d = Walk(ToUV(xz - float2(0, radius)), channel);
                float lo = min(min(min(a, b), min(c, d)), centre), hi = max(max(max(a, b), max(c, d)), centre);
                return lo > 0.999 ? 1.0 : (hi < 0.001 ? 0.0 : -1.0);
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
                float pixel = length(fwidth(p.xz));
                bool lightFloor = _LightSolid > 0.5;

                // penumbra width from the distance to the caster along the light; the band where the disc (plus the
                // B-spline's two cells) is mixed is the only place that pays for the soft field
                float t = CasterDistance(p, l);
                float width = t < 1e3 ? max(t * _SunTan, _MinPenumbra) : _MinPenumbra;
                float radius = max(width * 0.5, pixel * 0.7);
                float bandR = max(radius + 0.14, pixel * 2.0);
                float hard;
                float uni = Uniform(p.xz, bandR, 0, hard);
                float shade = uni, wide = uni, axial = 1.0;
                if (uni < 0.0)
                {
                    shade = Soft(p.xz, radius, 0);
                    wide = shade;
                    // the border's direction in the plane (world gradient of the field): the thin edge line and the
                    // contact band are drawn only where the border runs along a room axis (the bridge, the banks).
                    // On a diagonal border the cells' staircase modulates the field's gradient, and a line of fixed
                    // width in metres shows every step as a tooth; there the soft fill alone marks the border
                    const float e = 0.25;   // wide enough to average a near-axis staircase (steps several cells long)
                    float2 gw = float2(WalkS(ToUV(p.xz + float2(e, 0)), 0) - WalkS(ToUV(p.xz - float2(e, 0)), 0),
                                       WalkS(ToUV(p.xz + float2(0, e)), 0) - WalkS(ToUV(p.xz - float2(0, e)), 0));
                    float gl = length(gw);
                    axial = gl > 1e-3 ? smoothstep(0.97, 0.995, max(abs(gw.x), abs(gw.y)) / gl) : 0.0;
                }
                // B2 fix: at night the slab's outline is analytic (EdgeMargin): the slab ends on the inner envelope of the
                // cells, anti-aliased over a pixel, so it is straight and never drawn beyond the collider
                bool night = _BoulleeNight > 0.5;
                bool exact = night && _ShadowPolyCount > 0.5;
                float margin = 0.0;
                float aa = max(pixel * 0.6, 1e-4);
                if (exact)
                {
                    margin = EdgeMargin(p.xz, lightFloor);
                    shade = min(shade, (float)saturate(margin / aa + 0.5));
                }
                // signed distance to the border in metres (+ on the slab) for the edge line and the contact band
                float sg = max(length(float2(ddx(wide), ddy(wide))) / max(pixel, 1e-5), 1e-3);
                float dEdge = uni < 0.0 ? (wide - 0.5) / sg : (uni > 0.5 ? 10.0 : -10.0);

                float3 cam = _WorldSpaceCameraPos;
                float3 view = normalize(p - cam);
                half3 ambient = SampleSH(half3(0, 1, 0)) * _Ambient;
                ambient = lerp(dot(ambient, half3(0.3h, 0.5h, 0.2h)).xxx, ambient, 0.5h);   // the slab is grey stone, not tan

                // the slab: the banks' floor stone in shade, in the banks' own texture space (joints run on)
                float2 suv = (p.xz - _SlabOrigin.xy) / float2(_SlabOrigin.z, _SlabOrigin.w > 0.0 ? _SlabOrigin.w : _SlabOrigin.z);
                half4 stex = SAMPLE_TEXTURE2D(_SlabTex, sampler_SlabTex, suv);
                half4 strim = SAMPLE_TEXTURE2D(_SlabTrim, sampler_SlabTex, suv);
                half value = stex.r / 0.62h;                            // the texture's linear mean (gen_textures TARGET_MEAN)
                half joint = lerp(1.0h, strim.b, 0.6h);                 // sunk joints: a 3-5 % darker line
                half3 slabAlbedo = lightFloor ? _LitColor.rgb : _ShadowColor.rgb;
                half3 slab = slabAlbedo * lerp(1.0h, value, 0.5h) * joint;
                // A11 (lead review of iter4): the slab is the shadow continuing across the pit, so it is as bright as the
                // banks' floor in the pier's shadow (the baked bounce of the sunlit hall), not a black strip
                slab *= lightFloor ? _MainLightColor.rgb * 0.6h + ambient : (ambient + _MainLightColor.rgb * 0.05h) * _ShadeGain;
                // look pass (2026-11-29), one rule for both bridges: a shadow bridge is stone with its grain and a visible
                // thickness (below); a light bridge is a lit face that runs the way its light travels
                if (lightFloor && dot(l.xz, l.xz) > 1e-4)
                {
                    float2 ld = normalize(l.xz);
                    slab *= 0.84h + 0.32h * (half)Noise(float2(dot(p.xz, float2(-ld.y, ld.x)) * 4.0, dot(p.xz, ld) * 0.3));
                }
                if (night) slab = max(slab, _NightStone.rgb * lerp(1.0h, value, 0.5h) * joint);
                // the walkable boundary: a thin cool Fresnel line on the slab side (stronger at grazing angles)
                half graze = 0.45h + 0.55h * pow(1.0h - saturate(abs(view.y)), 2.0h);
                // A10 (Ch5_A10_Plan P0.3): at a low eye the edge is the slab's thickness catching the sky: brighter and
                // at least two pixels wide at grazing angles, so the bridge reads as a slab, not a painted strip
                float ew = max(_EdgeMetres, pixel * lerp(1.2, 2.4, graze));
                half edgeLine = (dEdge > 0.0 && dEdge < ew * 1.6) ? (1.0h - smoothstep(ew * 0.6, ew * 1.6, dEdge)) : 0.0h;
                edgeLine *= axial;
                // A10: the line belongs to the shadow slab only; along a bank's coping (a platform cell next to a lit
                // chasm cell) it drew a dashed blue rule round the pit
                half bankNear = max(max(1.0h - Cell(c + int2(1, 0)).b, 1.0h - Cell(c - int2(1, 0)).b),
                                    max(1.0h - Cell(c + int2(0, 1)).b, 1.0h - Cell(c - int2(0, 1)).b));
                // A11 (Ch5_A11_Plan P0.2): gated by the soft field and the bank test only. A10 also required the pixel's
                // own cell to be shadow (m.r); along a near-axial border the cells step, so the line dropped out on
                // every other run of cells: the "blue dashes" at a low eye
                edgeLine *= 1.0h - bankNear;
                // A11 (P0.2): at a low eye the screen-space distance (dEdge, from 2x2 derivatives) and the axial test
                // both flicker along the bridge (the cells' staircase): the line came and went in dashes. There the
                // rim is taken from the soft coverage itself (continuous by construction: the penumbra band always
                // contains the transition): the slab's last few centimetres, a thin cool edge of constant presence
                half low = (half)smoothstep(0.55, 0.85, graze);
                half rim = (half)(smoothstep(0.5, 0.62, shade) * (1.0 - smoothstep(0.82, 0.97, shade))) * (1.0h - bankNear);
                edgeLine = lerp(edgeLine, max(edgeLine, rim), low);
                // A11 (lead review): the edge is the slab's own stone catching light at its lip (x _EdgeGain, a touch of the
                // cool tint), not a blue rule
                // A14 (Ch5_A14_Plan P1.2): no thin lines in a film / probe capture (sub-texel there: they aliased into a
                // jagged rule that the swap frame then dropped); the soft penumbra alone marks the border, as at a distance
                half lines = 1.0h - (half)saturate(_BoulleeCapturing);
                // B2 fix: the night lip is the band just inside the analytic outline (inside the collider), not the soft
                // field's rim (that traced the cells' staircase: a jagged lip)
                if (exact) edgeLine = (half)(saturate(margin / aa + 0.5) * saturate((min(ew, 0.3) - margin) / aa + 0.5));
                edgeLine *= lines;
                // round 3: a piece of shadow / light that does not join two banks is a fragment: its edge breaks
                half2 span = _BridgeOn > 0.5 ? (half2)SAMPLE_TEXTURE2D_LOD(_BridgeMap, sampler_linear_clamp, ToUV(p.xz), 0).rg : half2(1, 0);
                half loose = (half)saturate(1.0h - span.x * 1.6h);
                half pieces = BridgeChunk(p.xz + 0.37, 0.55, 0.62);
                edgeLine *= lerp(1.0h, BridgeDash(p.x + p.z, 0.36, 0.5), loose);
                if (night) slab = lerp(slab, _NightLip.rgb, edgeLine * graze);
                else if (!lightFloor) slab = lerp(slab, slab * _EdgeGain * lerp(half3(1, 1, 1), _EdgeColor.rgb / max(dot(_EdgeColor.rgb, half3(0.3h, 0.5h, 0.2h)), 1e-3h), 0.15h), edgeLine * graze);
                // round 3 (first-time player on D2's band: "might be just a beam of light on something lower"): a light
                // span in force by day gets the same two lit edges as the shadow slab, so it reads as a tread at walkway height
                else slab = lerp(slab, slab * _EdgeGain * 1.25h, edgeLine * graze * span.x);

                // the light over the pit: thin haze + motes on three layers; over the slab they thin out
                half motes = 0;
                motes += Motes(cam, view, p.y, 0.35, l, 1.0);
                motes += Motes(cam, view, p.y, 1.3, l, 2.0);
                motes += Motes(cam, view, p.y, -0.8, l, 4.0) * 0.5h;
                motes *= 0.6h * (1.0h - shade) * (1.0h - shade);
                // the haze over the lit pit is a faint veil, not a sheet: capped in brightness so a strong mirror light
                // does not paint an orange floor at walkway height (the pit must read deep, review ①)
                half3 haze = lightFloor ? half3(0.03h, 0.03h, 0.035h)
                                        : _HazeColor.rgb * min(dot(_MainLightColor.rgb, half3(0.3h, 0.5h, 0.2h)), 1.0h) * 0.35h;
                half hazeA = lightFloor ? 0.22h : _HazeColor.a;   // look pass: thin enough to see the pit wall below
                half3 voidRgb = haze;
                half voidA = hazeA;
                // round 3: a light span in force by day also shows its thickness (the dark contact band over the pit)
                if (!lightFloor || night || span.x > 0.5h)
                {
                    if (!lightFloor)
                    {
                        voidRgb = lerp(haze, _MoteColor.rgb, saturate(motes));
                        voidA = saturate(hazeA + motes * 0.8h);
                    }
                    // the slab's thickness seen over its edge: a dark contact band on the pit side
                    float cw = max(_ContactMetres * (lightFloor || night ? 1.0 : 2.2), pixel * 1.5);
                    half contact = (dEdge < 0.0 && dEdge > -cw * 1.5) ? (1.0h - smoothstep(cw * 0.5, cw * 1.5, -dEdge)) : 0.0h;
                    contact *= axial * (1.0h - bankNear);
                    // B2 fix: outside the analytic outline (a pit-side band, smooth like the lip)
                    if (exact) contact = (half)(saturate(-margin / aa + 0.5) * (1.0 - smoothstep(cw * 0.5, cw * 1.5, -margin)));
                    contact *= lines;
                    voidRgb = lerp(voidRgb, lightFloor || night ? half3(0.012h, 0.011h, 0.010h) : slab * 0.22h, contact);
                    voidA = max(voidA, contact * 0.9h);
                }

                // compose: shade = coverage of the slab (soft penumbra)
                half a = _ShadowColor.a * shade;
                // round 3: fragments: broken chunks of the slab with a mere ghost between them
                // B2 (night readability, c5-review-b1b2): at night every walkable cell is drawn as whole stone. H1's S_HNW
                // stepping slab is walkable by design yet never joins two banks, and its see-through chunks read as glass
                // over the pit; the broken lip (BridgeDash above) still says "not a bridge". By day nothing changes.
                if (!night) a *= lerp(1.0h, lerp(0.12h, 0.75h, pieces), loose);
                half4 col = half4(lerp(voidRgb, slab, saturate(a / max(a + voidA * (1.0 - a), 1e-4))), saturate(a + voidA * (1.0 - a)));

                if (_PreviewOn > 0.5)
                {
                    half breathe = 0.80h + 0.20h * sin(_Time.y * (6.2832 / 1.5));   // 1.5 s
                    float gh;
                    float guni = Uniform(p.xz, bandR, 1, gh);
                    float ghost = guni < 0.0 ? Soft(p.xz, radius, 1) : guni;
                    half gain = saturate(ghost - shade);               // shadow that will appear
                    half loss = saturate(shade - ghost);               // shadow that will go
                    half3 ghostSlab = _ShadowColor.rgb * lerp(1.0h, value, 0.5h) * joint * (ambient + 0.05h);
                    half ga = gain * _PreviewColor.a * breathe;
                    if (_BridgeOn > 0.5) ga *= 0.5h * pieces;   // round 3: the ghost is broken pieces, not a slab
                    col.rgb = lerp(col.rgb, ghostSlab, ga / max(col.a + ga * (1.0h - col.a), 1e-3h));
                    col.a = saturate(col.a + ga * (1.0h - col.a));
                    half la = loss * _PreviewLossColor.a * breathe;
                    col.rgb = lerp(col.rgb, _PreviewLossColor.rgb * ambient * 1.6h, la);
                    // the next border: warm-white dashes, at least 2 px wide on screen
                    float fn = guni < 0.0 ? ghost : guni;
                    float fwn = max(length(float2(ddx(fn), ddy(fn))), 1e-5);
                    float edgeN = (fn > 0.02 && fn < 0.98) ? 1.0 - smoothstep(1.0, 1.8, abs(fn - 0.5) / fwn) : 0.0;
                    float s = p.x + p.z;
                    half dash = step(0.42, frac(s * 1.25 - _Time.y * 0.5));
                    // A14 (P1.2): the next border only where it crosses the chasm, not along the banks' coping (a
                    // platform cell next to a chasm cell): there it drew dashed rules round the whole pit
                    half o = edgeN * dash * breathe * (1.0h - bankNear) * lines;
                    col.rgb = lerp(col.rgb, _OutlineColor.rgb, o);
                    col.a = max(col.a, o);
                }
                // round 3, joined: the span lights where it meets each bank (a seam at the bank, a wash onto the span)
                if (_BridgeOn > 0.5 && _BridgeJoin > 0.001h)
                {
                    half near = span.y;
                    half g = _BridgeJoin * (near * near * 0.55h + smoothstep(0.82h, 1.0h, near) * 0.9h) * shade;
                    col.rgb += _JoinColour.rgb * g / max(col.a, 0.05h);
                    col.a = max(col.a, saturate(g));
                }
                col.rgb *= _Exposure;
                return col;
            }
            ENDHLSL
        }
    }
}
