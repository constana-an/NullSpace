// Chapter 6 ice (SnowInn_v1): ice blocks and ice floors on the greybox unit cube. Pale blue-white body that thickens
// toward grazing angles, hoar frost along the box edges (measured in metres from the object's real scale), faint inner
// cracks, specular glints from the main light and the room lights. Translucent; _BaseColor.a is the overall opacity so
// IceBlock's melt fade (it only writes _BaseColor.a) keeps working. _Floor = 1: a thin sheet on the floor (glossy
// streaks, frost only at the rim, mostly see-through). Never emissive: it must not read as light. SRP Batcher compatible.
// Round 3 (lead 2026-12-01): ice floors get a fake environment - a reflected sky / ceiling gradient toward grazing angles
// and a broad moon / lamp sheen - so they part from the floor at a glance (no real reflection). Blocks and hatch seals
// read as a thick translucent body: the colour deepens and the opacity rises with the view path through the box
// (thickness / cos), two layers of inner cracks sit at depth (parallax), and a thin seal shows the vermilion hatch frame
// faintly through its margin, inside the frost rim.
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
        _Absorb ("Absorption per metre (blocks)", Float) = 1.8
        _FrameTint ("Door frame seen through a seal (alpha 0 = none)", Color) = (0, 0, 0, 0)
        _Seal ("Seal (0/1): reads as a thick slab", Float) = 0
        _PondSheet ("Broad frozen pool", Range(0, 1)) = 0
        _ReflectStrength ("Floor: real reflection strength", Range(0, 2)) = 1
        [HideInInspector] _ReflectionTex ("Reflection (set by PlanarMirror)", 2D) = "black" {}
        [HideInInspector] _ReflectionOn ("Reflection valid", Float) = 0
        [HideInInspector] _HeatDir ("Steam heat (xyz = flow direction, w = amount)", Vector) = (0, 0, 0, 0)
        [Enum(Off, 0, On, 1)] _ZWrite ("ZWrite (seals: on, so the door film inside the slab never draws over it)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "SnowInnIce"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite [_ZWrite]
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
                float _Absorb;
                half4 _FrameTint;
                float _Seal;
                half _ReflectStrength;
                half _PondSheet;
                float _ReflectionOn;
                float4 _HeatDir;
            CBUFFER_END
            TEXTURE2D(_ReflectionTex);
            SAMPLER(sampler_ReflectionTex);
            // V12 step 03 diagnostics (IceDiagnostics.cs, build arg -iceDiag <mask>). A plain global outside
            // UnityPerMaterial (SRP Batcher stays compatible) read as a bit mask: no keywords, no new variants.
            // 0 (never set) = the shipped look. Bits: 1 floor long-crack colour off, 2 long-crack bend of the
            // reflection UV off, 4 lamp glare streak / specular / sheen off, 8 frost and fine-crack colour off,
            // 16 planar reflection off in the shader (mirror still renders; compare with -noplanarmirror),
            // 32 candidate A (screen-derivative band limit: frost grain, long cracks, no crack UV bend),
            // 64 candidate B (soft knee on reflected hot spots), 128 frost grain off, 256 reflected hot spots off,
            // 512 candidate C (floor sheet: alpha falls off over the outermost pixel of each face = edge coverage),
            // 1024 integrate floor frost cells, 2048 feather the top silhouette (r9).
            // 32768 and 65536 keep the r9 ramp and lift the far edge by 0.85 or 1.1 projected pixels.
            float _NS_IceDiag;
            #define ICE_DIAG(bit) ((((uint)_NS_IceDiag) & (bit)) != 0u)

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

            #define LIFT_RIM (ICE_DIAG(32768) || ICE_DIAG(65536))

            // On long channels the cedar rail stands above the ice. An in-plane extension
            // disappears behind the rail. Instead raise only the far long edge along the
            // local normal. The projected derivative of height normal to the rim gives
            // pixels per object-space unit. Cap the lift at half the sheet thickness.
            float FarRimLift(float3 pos, float4 clip)
            {
                float4x4 mvp = mul(GetWorldToHClipMatrix(), GetObjectToWorldMatrix());
                bool alongX = length(GetObjectToWorldMatrix()._m00_m10_m20) >
                              length(GetObjectToWorldMatrix()._m02_m12_m22);
                float2 eye = TransformWorldToObject(GetCameraPositionWS()).xz;
                float across = alongX ? eye.y * sign(pos.z) : eye.x * sign(pos.x);
                float farSide = smoothstep(.5, .6, -across);
                float4 axis = alongX ? mvp._m00_m10_m20_m30 : mvp._m02_m12_m22_m32;
                float2 edge = (axis.xy * clip.w - clip.xy * axis.w) * _ScaledScreenParams.xy;
                float2 up = (mvp._m01_m11 * clip.w - clip.xy * mvp._m31) * _ScaledScreenParams.xy;
                float det = abs(edge.x * up.y - edge.y * up.x);
                float pixels = ICE_DIAG(65536) ? 1.1 : .85;
                float lift = 2 * pixels * clip.w * clip.w * length(edge) / max(det, 1e-6);
                return farSide * min(.5, lift);
            }

            Varyings Vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                if (LIFT_RIM && _Floor > .5 && _PondSheet < .5 && input.positionOS.y > 0)
                {
                    // Move the coincident vertices together so the top and sides stay joined.
                    float3 raised = input.positionOS.xyz;
                    raised.y += FarRimLift(raised, p.positionCS);
                    p.positionCS = TransformObjectToHClip(raised);
                }
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionOS = input.positionOS.xyz;
                o.normalOS = input.normalOS;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            float VNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }

            // Integrate the piecewise-constant grain over a screen pixel. Below one cell/pixel
            // each axis can cross at most one boundary. The existing detail fade handles larger spans.
            float FilterFloorGrain(float3 p, float2 span)
            {
                float2 corner = floor(p.xz + .5);
                float2 w = saturate(.5 + (p.xz - corner) / max(span, 1e-5));
                float2 cell = corner + floor(p.y);
                return lerp(lerp(Hash(cell - 1), Hash(cell - float2(0, 1)), w.x),
                            lerp(Hash(cell - float2(1, 0)), Hash(cell), w.x), w.y);
            }

            // a light's glare on a glazed floor stretched toward the viewer (anisotropic lobe: narrow sideways, long
            // along the view) - the lamp's highlight reads as a streak across the ice
            half Streak(float3 n, float3 v, float3 l, float3 t1, float3 t2)
            {
                float3 h = normalize(l + v);
                float hn = max(dot(h, n), 0.05);
                float a = dot(h, t1) / hn, b = dot(h, t2) / hn;
                return exp(-(a * a / 0.0025 + b * b / 0.12)) * saturate(dot(n, l) * 4);
            }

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

            // Filter a thin line in its own metric, including the energy of
            // partially covered pixels. Prevent a bright one-pixel ridge at grazing angles.
            float IceLine(float dist, float inner, float outer, float span)
            {
                float feather = max(outer - inner, span);
                float halfWidth = .5 * (outer + inner);
                float width = max(.5 * feather, halfWidth);
                return (1 - smoothstep(width - .5 * feather, width + .5 * feather, dist)) * halfWidth / width;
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
                float3 granule = input.positionWS * 37.0;
                float3 pixels = fwidth(granule);
                float cellsPerPixel = max(pixels.x, max(pixels.y, pixels.z));
                float detail = 1 - smoothstep(.28, 1.0, cellsPerPixel);
                // candidate A: the grain cells have hard edges, so they crawl while they are only 1-4 px wide; keep
                // their full contrast only from ~16 px cells and fade it out by ~3 px (old: from 3.6 px, out by 1 px)
                detail = ICE_DIAG(32) ? 1 - smoothstep(.06, .3, cellsPerPixel) : detail;
                detail = ICE_DIAG(128) ? 0 : detail;
                float grain = Hash(floor(granule.xz) + floor(granule.y));
                bool floorTop = floorSheet > .5 && input.normalOS.y > .5 && _PondSheet < .5;
                if (ICE_DIAG(1024) && floorTop)
                    grain = FilterFloorGrain(granule, pixels.xz);
                frost *= lerp(.875, .75 + .25 * grain, detail);
                float wet = saturate((_Smoothness - 0.3) / 0.7);       // 0 = dry frosted ice, 1 = wet, glassy
                frost *= 1 - wet * 0.85;
                float gloss = lerp(60, 160, wet);

                float fres = pow(1 - saturate(dot(n, v)), 3);
                float ndv = saturate(dot(n, v));
                // blocks: the view path through the box (thickness along this face's normal / cos) sets how deep the
                // colour gets and how much shows through - a thin seal seen square-on is clear, a block's side is dense
                float thick = dot(scale, an);
                float sealOn = step(0.5, _Seal);
                // a seal's big faces are meant to read as a slab ~0.7 m deep (the wall / slab it plugs is only 0.25 m):
                // cloudy, dense, the lattice under it only a shadow - not clear glass over floor tiles
                float path = lerp(thick, max(thick, 0.7), sealOn);
                float absorb = 1 - exp(-_Absorb * path / max(ndv, 0.25));
                half3 body = floorSheet > 0.5 ? lerp(_Deep.rgb, _BaseColor.rgb, 0.55 + 0.45 * fres)
                                              : lerp(_BaseColor.rgb * 1.02, _Deep.rgb * 0.92, absorb);

                // lighting: soft wrap diffuse + sharp glints (main light + room lights)
                Light main = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 lit = SampleSH(n) * 0.9;
                half3 spec = 0;
                half3 sheen = 0;                         // broad lobe: the moon / lamp's soft glare on a floor sheet
                float3 h = normalize(main.direction + v);
                sheen += main.color * main.shadowAttenuation * pow(saturate(dot(n, h)), 32);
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
                    sheen += c * pow(saturate(dot(n, hl)), 32) * 2;
                LIGHT_LOOP_END
                #endif
                if (ICE_DIAG(4)) { spec = 0; sheen = 0; }

                // inner cracks (blocks) / long skate-like scratches (floor), in world space so tiles don't repeat
                float2 cp = floorSheet > 0.5 ? input.positionWS.xz * float2(0.9, 2.6)
                          : (an.y > 0.5 ? input.positionWS.xz : (an.x > 0.5 ? input.positionWS.zy : input.positionWS.xy)) * 1.6;
                float crack;
                if (floorSheet > 0.5)
                {
                    float2 footprint = fwidth(cp);
                    crack = IceLine(CrackLines(cp), 0, .025, max(footprint.x, footprint.y));
                }
                else
                {
                    // two crack layers inside the body, shifted along the view ray (parallax): depth, not paint
                    float3 vin = -v / max(ndv, 0.3);
                    float3 p1 = input.positionWS + vin * min(thick * 0.3, 0.12);
                    float3 p2 = input.positionWS + vin * min(thick * 0.7, 0.3);
                    float2 c1 = (an.y > 0.5 ? p1.xz : (an.x > 0.5 ? p1.zy : p1.xy)) * 1.1;
                    float2 c2 = (an.y > 0.5 ? p2.xz : (an.x > 0.5 ? p2.zy : p2.xy)) * 0.7 + 5.3;
                    float2 a1 = fwidth(c1), a2 = fwidth(c2);
                    crack = IceLine(CrackLines(c1), 0, .03, max(a1.x, a1.y)) * .8
                          + IceLine(CrackLines(c2), 0, .025, max(a2.x, a2.y)) * .45;
                }
                // a thin seal (one axis much thinner than the others) seen through its big face: the hatch frame's
                // lacquer glows faintly through the margin just inside the frost rim
                float maxS = max(scale.x, max(scale.y, scale.z));
                float bigFace = thick < 0.5 * maxS ? 1 : 0;
                float frameBand = sealOn * bigFace * _FrameTint.a * (1 - smoothstep(0.05, 0.26, edge));
                // cloudy inclusions in a seal: soft milky patches that break up whatever lies under it
                float cloud = sealOn * bigFace * smoothstep(0.35, 0.8, Hash(floor(input.positionWS.xz * 3.1) + floor(input.positionWS.y * 3.1)) * 0.5
                              + 0.5 * (1 - CrackLines(input.positionWS.xz * 0.9 + input.positionWS.y)));

                half3 col = body * lit + spec;
                col = lerp(col, _FrameTint.rgb * max(lit, 0.45), frameBand * 0.5);
                col = lerp(col, _Frost.rgb * (lit * 0.9 + 0.1), cloud * 0.35);
                // the floor sheet must read as ice at a glance (it changes how you move): cool blue-white glaze with a
                // sky-like sheen toward grazing angles, not a grey film over the tatami
                col = lerp(col, half3(0.62, 0.80, 0.97) * (dot(lit, 0.33) + 0.3) + fres * 0.4 * lit, lerp(0.3, 0.7, floorSheet));
                if (floorSheet > 0.5)
                {
                    // lead r4 review: the floor read as pale tiles (the tatami grid showed through and cut it up). It is
                    // now one continuous, nearly opaque sheet: large soft value drifts, one or two long cracks per sheet
                    // (seeded by its position), a fake mirrored environment toward grazing angles and the lamp / moon
                    // glare stretched into a streak toward the viewer; a darker thickness line inside the frost rim.
                    float2 q = input.positionWS.xz;
                    float big = smoothstep(0.2, 0.8, VNoise(q * 0.32) * 0.65 + VNoise(q * 1.0 + 7.1) * 0.35);
                    float3 c0 = GetObjectToWorldMatrix()._m03_m13_m23;
                    float ang = Hash(c0.xz + 0.37) * 3.1416;
                    float2 d1 = float2(cos(ang), sin(ang)), rel = q - c0.xz;
                    float wob = (VNoise(q * 2.3) - 0.5) * 0.22 + (VNoise(q * 9.0) - 0.5) * 0.04;
                    float signed1 = dot(rel, float2(-d1.y, d1.x)) + wob;
                    float l1 = abs(signed1);
                    float ang2 = ang + 0.9 + Hash(c0.zx + 1.3) * 0.9;
                    float2 d2 = float2(cos(ang2), sin(ang2));
                    float signed2 = dot(rel, float2(-d2.y, d2.x)) - (Hash(c0.xz + 3.7) - 0.5) * 1.2 + wob * 0.8;
                    float l2 = abs(signed2);
                    float fork = dot(rel, d1) + (Hash(c0.xz + 9.1) - 0.5);
                    float forkWidth = max(.004, fwidth(fork) * .5);
                    float branch = smoothstep(-forkWidth, forkWidth, fork);
                    float span1 = fwidth(signed1), span2 = fwidth(signed2);
                    // candidate A: filter the long cracks over ~2 px instead of ~1 (IceLine keeps their energy, so a
                    // far crack gets wider and fainter rather than dropping out); near cracks are unchanged
                    span1 = ICE_DIAG(32) ? span1 * 2 : span1;
                    span2 = ICE_DIAG(32) ? span2 * 2 : span2;
                    float longCrack = saturate(IceLine(l1, .008, .024, span1)
                        + IceLine(l2, .006, .02, span2) * branch * .8);
                    float halo = (1 - smoothstep(0.0, 0.18, l1)) * 0.6 + (1 - smoothstep(0.0, 0.13, l2)) * branch * 0.45;

                    float3 t1 = normalize(cross(n, v) + float3(1e-4, 0, 0));
                    float3 t2 = cross(t1, n);
                    half3 glare = main.color * main.shadowAttenuation * Streak(n, v, main.direction, t1, t2);
                    #if defined(_ADDITIONAL_LIGHTS)
                    LIGHT_LOOP_BEGIN(count)
                        Light l2l = GetAdditionalLight(lightIndex, input.positionWS);
                        glare += l2l.color * l2l.distanceAttenuation * Streak(n, v, l2l.direction, t1, t2);
                    LIGHT_LOOP_END
                    #endif
                    glare = ICE_DIAG(4) ? 0 : glare;

                    float3 r = reflect(-v, n);
                    half3 env = lerp(half3(0.14, 0.13, 0.22), half3(0.78, 0.8, 1.0), saturate(r.y * 1.4 + 0.15));
                    // r7 (review r1 phase 2): a dark, deep body - two value steps under the snow - lit up by what it
                    // really reflects (a PlanarMirror on the sheet: door frames, lamps, the amber films), the streaked
                    // glare and the frost rim; the fake environment only fills in where no reflection is rendered
                    half3 ice = lerp(half3(0.05, 0.10, 0.19), half3(0.19, 0.28, 0.42), big);
                    half lum = dot(lit, 0.33);
                    half reflOn = ICE_DIAG(16) ? 0 : saturate(_ReflectionOn);
                    col = ice * (lum * 0.27 + 0.08) + env * (0.012 + fres * 0.18) * (0.6 + 0.8 * big) * (1 - 0.8 * reflOn) + glare * 1.6;
                    // glazed, not a mirror: a soft five-tap blur pushed about by the same drift that shades the sheet,
                    // and bent along the long cracks; bright things (lamps, films, lit lacquer) come through strongest
                    // the reflection bends along the wide halo and the thin crack; candidate A keeps only the halo (the
                    // thin crack's 1 px ramp moved the sampled lamp by up to 2 reflection texels across 1-3 px)
                    float crackBend = ICE_DIAG(2) || ICE_DIAG(32) ? 0 : longCrack;
                    float2 suv = GetNormalizedScreenSpaceUV(input.positionCS);
                    float2 ruv = float2(1.0 - suv.x, suv.y)
                               + (float2(VNoise(q * 1.7), VNoise(q * 1.7 + 3.3)) - 0.5) * 0.014
                               + float2(0.0, 0.006) * (halo + crackBend);
                    float blur = 0.004 + 0.004 * (1 - big);
                    half3 rs = SAMPLE_TEXTURE2D(_ReflectionTex, sampler_ReflectionTex, ruv).rgb * 0.36;
                    rs += SAMPLE_TEXTURE2D(_ReflectionTex, sampler_ReflectionTex, ruv + float2(blur, 0)).rgb * 0.16;
                    rs += SAMPLE_TEXTURE2D(_ReflectionTex, sampler_ReflectionTex, ruv - float2(blur, 0)).rgb * 0.16;
                    rs += SAMPLE_TEXTURE2D(_ReflectionTex, sampler_ReflectionTex, ruv + float2(0, blur * 2.5)).rgb * 0.16;
                    rs += SAMPLE_TEXTURE2D(_ReflectionTex, sampler_ReflectionTex, ruv - float2(0, blur * 2.5)).rgb * 0.16;
                    // the red frame stays the most saturated thing on screen (r1 decision): reflections give up a third of
                    // their colour, and the hot spots burn toward white rather than toward a deeper amber
                    half rl = dot(rs, half3(0.3, 0.59, 0.11));
                    rs = lerp(rs, rl.xxx, 0.4h);
                    half hot = max(rl - 0.55h, 0);
                    // candidate B: a soft knee on the hot spot - the 1/3-resolution, un-antialiased reflection pops thin
                    // bright edges on and off as they cross its texels and this term passes the pop on at full HDR
                    hot = ICE_DIAG(64) ? hot / (1 + 0.6h * hot) : hot;
                    hot = ICE_DIAG(256) ? 0 : hot;
                    half3 hi = hot * half3(1.0, 0.97, 0.92);
                    col += reflOn * _ReflectStrength * (rs * (0.04 + 0.22 * fres) * half3(0.82, 0.9, 1.0) + hi * 0.9);
                    col += _PondSheet * lerp(half3(0.070, 0.116, 0.18), half3(0.145, 0.23, 0.32), big);
                    float crackTint = ICE_DIAG(1) ? 0 : longCrack;
                    col = lerp(col, half3(0.93, 0.96, 1.0) * (lum + 0.3), saturate(halo * .2 + crackTint * .85));
                    float thickLine = smoothstep(0.1, 0.15, edge) * (1 - smoothstep(0.15, 0.24, edge));
                    // candidate A: at grazing angles the far rim's 5-9 cm ramps are under a pixel; widen them by one
                    float edgeSpan = fwidth(edge);
                    thickLine = ICE_DIAG(32) ? smoothstep(0.1 - edgeSpan, 0.15 + edgeSpan, edge)
                        * (1 - smoothstep(0.15 - edgeSpan, 0.24 + edgeSpan, edge)) : thickLine;
                    col *= 1 - thickLine * 0.25;
                    crack = 0;
                }
                // r7 steam direction (SnowInnSteamPresenter sets _HeatDir on the blocks the steam melts): the faces
                // turned toward the oncoming steam lose their frost first, go glassy and bead with sliding droplets
                // that catch the lamps - you see which block, and which side of it, the vapour is working on
                float heat = (1 - floorSheet) * saturate(_HeatDir.w) * saturate(dot(n, -_HeatDir.xyz) * 1.6 + 0.25);
                float drop = 0;
                if (heat > 0.001)
                {
                    float2 fp = an.y > 0.5 ? input.positionWS.xz : (an.x > 0.5 ? input.positionWS.zy : input.positionWS.xy);
                    float slide = an.y > 0.5 ? 0 : _Time.y * 0.06;
                    float2 g = fp * float2(13, 9) + float2(0, slide * 9);
                    float2 gi = floor(g), gf = frac(g);
                    float2 cpos = float2(Hash(gi), Hash(gi + 5.7)) * 0.6 + 0.2;
                    float rr = 0.12 + 0.16 * Hash(gi + 2.1);
                    drop = (1 - smoothstep(rr * 0.6, rr, length((gf - cpos) * float2(1, 1.35)))) * step(0.35, Hash(gi + 9.4));
                    frost *= 1 - heat * 0.9;
                    half3 hiLight = lit + spec * 4;
                    col = lerp(col, col * 0.9 + (spec + sheen) * 1.5, heat * 0.5);
                    col += drop * heat * (0.18 + 0.5 * hiLight);
                }
                // bit 8 drops only the colour; frost and cracks still raise the alpha below
                float frostTint = ICE_DIAG(8) ? 0 : frost;
                float crackTintAll = ICE_DIAG(8) ? 0 : crack;
                col = lerp(col, _Frost.rgb * (lit + 0.15), saturate(frostTint));
                col += crackTintAll * (floorSheet > 0.5 ? 0.06 : 0.22) * lit;
                half a = floorSheet > 0.5 ? 1.0 : lerp(_Opacity * 0.55, 1.0, saturate(absorb + fres * 0.4));
                a = saturate(max(a, frost * 0.95) + crack * 0.15 + dot(spec, 0.33) + dot(sheen, 0.1) * floorSheet + frameBand * 0.2 + cloud * 0.2);
                // candidate C: the sheet's long rims are near-horizontal polygon edges with frost-white against dark
                // wood; their stair steps crawl along the rim while the view turns. Fade the outermost pixel of each face
                // of the sheet (the 2 cm side faces end up roughly as opaque as the pixels they cover) so the blend does
                // the edge coverage the rasteriser does not
                float edgeCover = saturate(edge / max(fwidth(edge), 1e-5) + 0.5); // derivative outside the branch
                a = ICE_DIAG(512) && floorSheet > 0.5 ? a * edgeCover : a;
                // Fade inside the silhouette only. There is no fragment outside the sheet, so
                // start at zero coverage. Square the ramp for the linear-light blend over dark wood.
                // Leave the shared join to a visible side face opaque (the near edge of a slab).
                if ((ICE_DIAG(2048) || LIFT_RIM) && floorTop)
                {
                    float2 eye = TransformWorldToObject(GetCameraPositionWS()).xz;
                    // Between the two side planes both edges are silhouettes.
                    float2 farEdge = .5 + sign(eye) * input.positionOS.xz;
                    farEdge = lerp(.5 - abs(input.positionOS.xz), farEdge, smoothstep(.5, .55, abs(eye)));
                    float2 span = max(fwidth(input.positionOS.xz), 1e-7);
                    float2 dist = farEdge / span;
                    float cover = smoothstep(0, 1.8, min(dist.x, dist.y));
                    a *= cover * cover;
                }
                col = MixFog(col, input.fog);
                // IceBlock's solid alpha is 0.82: treat that as fully present so solid ice reads solid; its melt fade still scales it
                return half4(col, a * saturate(_BaseColor.a / 0.82));
            }
            ENDHLSL
        }
    }
}
