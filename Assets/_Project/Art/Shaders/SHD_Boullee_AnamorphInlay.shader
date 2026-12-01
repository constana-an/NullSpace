// Chapter 5 look pass 2 (c5-look2, 2026-11-29; user item 5): an anamorph bridge figure's paint drawn as a mineral inlay
// set into the stone instead of bright cyan chalk (W2: "the cyan fragments beat the bookcases and the stonework").
// Same idea and maths as SHD_Boullee_AnamorphPaint (each fragment mapped back through the eye onto the bridge's plane,
// AnamorphMath.BridgeStrokes): only a thin core along each rail and plank is drawn, so from anywhere but the eye the
// figure is a few slim veins in the floor / walls / shelves. What changes is the material:
//  * away from the eye (_Glow 0): a dark slate-green vein (_Mineral) with a polished pale thread down its middle
//    (_Thread) - an inlay of another stone, darker than the limestone, never a light;
//  * nearing the correct spot (_Glow -> 1: the figure's brightness, 1 when aligned): the veins kindle from inside,
//    towards the chalk-light cyan (_Lit, HDR: the bloom picks it up only when aligned) and fill in;
//  * the reveal (_Sweep 0 -> 1 once, Rendering/BoulleeInlayLook, the moment the figure becomes real): a bright band runs
//    along the whole figure from its first plank to its last, then the inlay rests dark again under the real bridge.
// Alpha blended over the surface, no depth write. Hand-written HLSL (project rule: no Shader Graph).
Shader "NullSpace/SHD_Boullee_AnamorphInlay"
{
    Properties
    {
        _BaseColor ("(the figure's property block; unused: the inlay keeps its own colours)", Color) = (0.16, 0.45, 0.5, 1)
        _Eye ("Figure eye (world)", Vector) = (0, 0, 0, 0)
        _From ("Bridge from (world)", Vector) = (0, 0, 0, 0)
        _Along ("Bridge along (world, to - from)", Vector) = (0, 0, 1, 0)
        _Side ("Bridge side (world, unit)", Vector) = (1, 0, 0, 0)
        _Bridge ("x = width, y = bar, z = planks (count), w = unused", Vector) = (1.6, 0.22, 6, 0)
        _Core ("Vein width (fraction of the bar)", Range(0.05, 1)) = 0.22
        _Mineral ("Vein stone (linear)", Color) = (0.055, 0.085, 0.085, 1)
        _Thread ("Polished thread down the vein (linear)", Color) = (0.30, 0.38, 0.37, 1)
        _Lit ("Kindled colour (linear HDR)", Color) = (0.55, 1.6, 1.9, 1)
        _VeinAlpha ("Vein opacity at rest", Range(0, 1)) = 0.78
        _FillNear ("Fill of the bars at the correct spot", Range(0, 1)) = 0.35
        _NearRadius ("Kindling starts within (m of the eye)", Float) = 9
        _Glow ("Closeness to the correct spot (Rendering/BoulleeInlayLook)", Range(0, 1)) = 0
        _Sweep ("Reveal sweep 0..1 (Rendering/BoulleeInlayLook; < 0 = none)", Float) = -1
        _Broken ("Preview: broken veins (Rendering/BoulleeBridgeState, 1 while the bridge is not real)", Float) = 0
        _BrokenTint ("Preview vein colour (linear)", Color) = (0.2, 0.62, 0.7, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "BoulleeAnamorphInlay"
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
                half4 _BaseColor, _Mineral, _Thread, _Lit, _BrokenTint;
                float4 _Eye, _From, _Along, _Side, _Bridge;
                float _Core, _VeinAlpha, _FillNear, _NearRadius, _Glow, _Sweep, _Broken;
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

            half4 Frag(Varyings input) : SV_Target
            {
                float3 e = _Eye.xyz, f = _From.xyz, al = _Along.xyz, sd = _Side.xyz;
                float len = max(length(al), 1e-3);
                float3 an = al / len;
                float3 n = normalize(cross(an, sd));
                float3 d = input.positionWS - e;
                float dn = dot(d, n);
                float g = saturate(_Glow);
                float vein = 0, thread = 0, fill = 0, along = 0.5;
                bool broken = _Broken > 0.5;
                if (abs(dn) > 1e-5)
                {
                    float tp = dot(f - e, n) / dn;
                    float3 q = e + d * tp - f;
                    float shrink = saturate(tp);
                    float s = dot(q, an), w = dot(q, sd);
                    along = saturate(s / len);
                    float half_ = _Bridge.x * 0.5, bar = _Bridge.y, planks = max(_Bridge.z, 1.0);
                    float core = bar * _Core * 0.5 * lerp(shrink, 1.0, g) * (broken ? 1.7 : 1.0);
                    float dr = abs(abs(w) - (half_ - bar * 0.5));
                    float i = round(s / len * planks);
                    float pc = clamp(len * i / planks, bar * 0.5, len - bar * 0.5);
                    float dp = abs(s - pc);
                    float dmin = min(dr, dp);
                    float px = max(fwidth(dmin), 1e-4);
                    vein = 1.0 - smoothstep(core - px, core + px, dmin);
                    thread = 1.0 - smoothstep(core * 0.28 - px, core * 0.28 + px, dmin);
                    fill = lerp(0.0, _FillNear, g * g) * (1.0 - vein);
                    // round 3 (first-time player: "a thin dark wireframe ... easy to miss"): while the bridge is not real
                    // the veins are broken dashes, wider and in a pale mineral blue, with no fill: a preview, not a path
                    if (broken)
                    {
                        half dash = BridgeDash(dr < dp ? s + (w > 0 ? 0.21 : 0) : w + i * 0.17, 0.5, lerp(0.5, 0.72, g));
                        vein *= dash;
                        thread *= dash;
                        fill = 0;
                    }
                }
                // kindling: only near the eye (the inlay does not glow across the hall), then with the figure's closeness
                float near = 1.0 - smoothstep(_NearRadius * 0.4, _NearRadius, distance(_WorldSpaceCameraPos, e));
                float k = g * near;
                half3 rest = broken ? lerp(_BrokenTint.rgb, _BrokenTint.rgb * 1.6h, (half)thread)
                                    : lerp(_Mineral.rgb, _Thread.rgb, (half)thread);
                half3 col = lerp(rest, _Lit.rgb * (half)lerp(0.35, 1.0, k * k), (half)smoothstep(0.0, 1.0, k));
                float a = vein * lerp(broken ? 0.95 : _VeinAlpha, 1.0, k) + fill;
                // the reveal: a bright band runs along the whole figure once
                if (_Sweep >= 0.0)
                {
                    float band = saturate(1.0 - abs(along - _Sweep * 1.2 + 0.1) / 0.12);
                    float passed = saturate((_Sweep * 1.2 - 0.1 - along) / 0.4);
                    float lift = band * band + passed * 0.25 * (1.0 - _Sweep);
                    col = lerp(col, _Lit.rgb * 2.2, (half)saturate(band * band));
                    col += _Lit.rgb * (half)(passed * 0.25 * (1.0 - _Sweep));
                    a = max(a, vein * saturate(lift + _VeinAlpha));
                }
                return half4(col, (half)saturate(a));
            }
            ENDHLSL
        }
    }
}
