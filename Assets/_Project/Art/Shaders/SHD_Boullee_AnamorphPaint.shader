// Chapter 5 Boullée anamorph paint for a night bridge figure (C5M P7, Playtest_Ch5_ExpertReview_v1 §2: "big bright cyan
// fragments hang overhead in N5 and steal the attention from the mirror and the moonlight; close up they read as
// unfinished faces"). Replaces the shared flat unlit paint (MAT_Greybox_AnamorphPaint) on one figure's paint renderers
// (Rendering/BoulleePaintLook); the baked paint meshes, the figure's eye, its strokes and every alignment test are
// unchanged. Two things change, both computed from the figure itself (material properties set by the style):
//  * thinner lines: each fragment is mapped back through the eye onto the bridge's plane (the plane the strokes were
//    drawn in, AnamorphMath.BridgeStrokes): only a core of _Core x the bar's width along the middle of each rail and
//    plank is drawn at full strength, the rest of the bar as a faint fill. From the eye, the cores close into the
//    bridge's thin outline and rungs (the "correct spot" still reads); away from it the big projected bars become
//    slim lines with a ghost of their area.
//    A fragment on a surface farther from the eye than the bridge plane (the far ceiling, 3-10x) would magnify the core
//    as much: the core is kept a constant width on the surface there and its fill fades.
//  * dim at distance: the strength falls from 1 within _NearRadius metres of the eye to _FarDim beyond _FarRadius.
//  * the correct spot: _Glow (the figure's brightness, 1 when aligned) restores full strength and fills the bars in
//    (_FillNear), so the closing bridge reads as clearly as before.
// Colour: _BaseColor from the figure's property block (chalk / brightening / aligned pulse / flash: AnamorphFigure).
// Round 3 (c5-look2-r3, BoulleeBridgeState.hlsl): with _Broken = 1 (every bridge figure) the paint is the preview of a
// bridge not yet in force: the cores break into dashes along each rail and rung and the bars carry no fill, so from the
// pit's edge it never reads as a continuous ramp; the dashes lengthen (never close) as the eye nears the correct spot.
// c5-bridge-flush (user playtest 2026-12-02: "once the bridge is real the blue lines should go or turn grey"): _Settled
// (0..1, Rendering/BoulleePaintLook once the figure is real) turns the paint into a faint pale-grey (limestone) trace of its lines
// (_SettledColor at _SettledAlpha, dimmer by night) instead of the navy the figure writes; _Plain = 1 (door figures,
// settled only) draws the whole fragment, no bridge lines.
// Alpha blended over the surface, no depth write. Hand-written HLSL (project rule: no Shader Graph).
Shader "NullSpace/SHD_Boullee_AnamorphPaint"
{
    Properties
    {
        _BaseColor ("Colour (the figure's property block)", Color) = (0.16, 0.45, 0.5, 1)
        _Eye ("Figure eye (world)", Vector) = (0, 0, 0, 0)
        _From ("Bridge from (world)", Vector) = (0, 0, 0, 0)
        _Along ("Bridge along (world, to - from)", Vector) = (0, 0, 1, 0)
        _Side ("Bridge side (world, unit)", Vector) = (1, 0, 0, 0)
        _Bridge ("x = width, y = bar, z = planks (count), w = unused", Vector) = (1.6, 0.22, 6, 0)
        _Core ("Line core (fraction of the bar)", Range(0.05, 1)) = 0.35
        _Fill ("Strength of the rest of the bar", Range(0, 1)) = 0.12
        _NearRadius ("Full strength within (m of the eye)", Float) = 1.5
        _FarRadius ("Dimmest beyond (m of the eye)", Float) = 12
        _FarDim ("Strength far from the eye", Range(0, 1)) = 0.35
        _FillNear ("Fill strength at the correct spot", Range(0, 1)) = 0.55
        _Glow ("Closeness to the correct spot (Rendering/BoulleePaintLook: the figure's brightness, 1 aligned)", Range(0, 1)) = 0
        _Broken ("Round 3: preview as broken lines (0 / 1)", Float) = 0
        _DashMetres ("Round 3: dash period on the bridge plane (m)", Float) = 0.5
        _DashDuty ("Round 3: drawn share of a dash period far from the spot", Range(0.1, 0.9)) = 0.45
        _Settled ("Bridge in force: 0 = the preview, 1 = the settled trace (Rendering/BoulleePaintLook)", Range(0, 1)) = 0
        _SettledColor ("Settled trace colour (linear)", Color) = (0.80, 0.78, 0.71, 1)
        _SettledAlpha ("Settled trace opacity", Range(0, 1)) = 0.2
        _SettledNight ("Settled trace brightness by night (x)", Range(0, 1)) = 0.35
        _Plain ("Door figures: no bridge lines (0 / 1)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "BoulleeAnamorphPaint"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "BoulleeBridgeState.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float4 _Eye, _From, _Along, _Side, _Bridge;
                float _Core, _Fill, _NearRadius, _FarRadius, _FarDim, _FillNear, _Glow;
                float _Broken, _DashMetres, _DashDuty;
                half4 _SettledColor;
                float _Settled, _SettledAlpha, _SettledNight, _Plain;
            CBUFFER_END
            float _BoulleeNight;       // global (Rendering/BoulleeNightLight)
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 e = _Eye.xyz, f = _From.xyz, al = _Along.xyz, sd = _Side.xyz;
                float len = max(length(al), 1e-3);
                float3 an = al / len;
                float3 n = normalize(cross(an, sd));
                float3 d = input.positionWS - e;
                float dn = dot(d, n);
                bool broken = _Broken > 0.5;
                float fill = broken ? 0.0 : lerp(_Fill, _FillNear, _Glow * _Glow);
                float lineK = fill;
                if (_Plain > 0.5) lineK = 1.0;
                else if (abs(dn) > 1e-5)
                {
                    float tp = dot(f - e, n) / dn;          // the bridge plane's point is at tp x the fragment's distance
                    float3 q = e + d * tp - f;
                    // a fragment farther from the eye than the bridge plane magnifies the strokes by 1 / tp: keep the core
                    // a constant width on the surface (thin far fragments) and fade the magnified fill
                    float shrink = saturate(tp);
                    fill *= lerp(lerp(0.35, 1.0, shrink), 1.0, _Glow);
                    float s = dot(q, an), w = dot(q, sd);
                    float half_ = _Bridge.x * 0.5, bar = _Bridge.y, planks = max(_Bridge.z, 1.0);
                    float core = bar * _Core * 0.5 * lerp(shrink, 1.0, _Glow);
                    // rails: centre at +-(half - bar / 2)
                    float dr = abs(abs(w) - (half_ - bar * 0.5));
                    // planks: centre i L / planks clamped to [bar / 2, L - bar / 2]
                    float i = round(s / len * planks);
                    float pc = clamp(len * i / planks, bar * 0.5, len - bar * 0.5);
                    float dp = abs(s - pc);
                    float dmin = min(dr, dp);
                    float px = max(fwidth(dmin), 1e-4);
                    lineK = lerp(fill, 1.0, 1.0 - smoothstep(core - px, core + px, dmin));
                    // round 3: a rail breaks along the bridge, a rung across it; offset per line so the breaks never
                    // line up into a pattern of their own
                    if (broken)
                        lineK *= BridgeDash(dr < dp ? s + (w > 0.0 ? 0.21 : 0.0) : w + i * 0.17, _DashMetres, lerp(_DashDuty, 0.72, _Glow));
                }
                float dist = distance(_WorldSpaceCameraPos, e);
                float k = max(lerp(1.0, _FarDim, smoothstep(_NearRadius, _FarRadius, dist)), _Glow);
                // far away the colour dims too (alpha alone left the cyan readable as slabs on the dark stone)
                half3 rgb = _BaseColor.rgb * (half)lerp(0.55, 1.0, k);
                half a = (half)saturate(lineK * k);
                // the bridge in force: a faint pale-grey (limestone) trace of the same lines (dimmer by night: the paint is unlit)
                half settled = (half)saturate(_Settled);
                half3 trace = _SettledColor.rgb * lerp(1.0h, (half)_SettledNight, (half)saturate(_BoulleeNight));
                rgb = lerp(rgb, trace, settled);
                a = lerp(a, (half)(saturate(lineK) * _SettledAlpha), settled);
                return half4(rgb, a);
            }
            ENDHLSL
        }
    }
}
