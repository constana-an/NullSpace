// Chapter 5 night hall: the moon in the open sky over the dome hall (A11, ArtBible/Ch5_A11_Plan.md P3.7). Before and
// while the dome closes (A8, Rendering/BoulleeDomeReveal), the opening shows the real sky; the hall was lit by a moon
// that was never seen. This draws it at infinity like the sky stars (SHD_Boullee_Stars _SkyMode): a quad at the camera +
// _SkyDistance along the moon's direction (the global _BoulleeDomeMoon.xyz, set by BoulleeDomeReveal; w = its light,
// MoonPeak while open, 0 once closed), so it has no parallax and the dome hides it by depth. A small cool disc with a
// faint mare mottle and a wide soft glow (the "broad, soft moonlight" in the sky). Additive, no depth write.
// The quad's own vertex positions are ignored (UV0 = corner); the renderer is scaled up so it is never culled.
// Hand-written HLSL (project rule: no Shader Graph).
Shader "NullSpace/SHD_Boullee_Moon"
{
    Properties
    {
        [HDR] _Disc ("Disc (HDR)", Color) = (2.6, 2.75, 3.0, 1)
        [HDR] _Glow ("Glow (HDR)", Color) = (0.10, 0.13, 0.20, 1)
        _DiscDeg ("Disc angular radius (deg)", Range(0.2, 3)) = 1.1
        _GlowDeg ("Glow angular radius (deg)", Range(2, 40)) = 16
        // c5-look3: 0 / 1 = the A11 look; H1 (BoulleeLevelStyle.AddMoon) draws the maria and a tighter aureole
        _Mare ("c5-look3: maria (0 = a faint mottle, 1 = readable seas)", Range(0, 1)) = 0
        _Aureole ("c5-look3: width of the bright aureole (x disc radius / 1.6)", Range(0.2, 1)) = 1
        _SkyDistance ("Distance from the camera (m, inside the far plane)", Float) = 140
        _MoonPeak ("BoulleeDomeReveal.MoonPeak (w at full open)", Float) = 0.10
        // C5M (H1 open dome, 2026-11-27): drawn only where the open-sky shell (SHD_Boullee_OpenSky) is the visible
        // surface: ref 64 + Equal + ZTest Always; the defaults (0, Always, LEqual) change nothing
        _StencilRef ("C5M: stencil ref (64 = the open-sky shell)", Float) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _StencilComp ("C5M: stencil comparison", Float) = 8
        [Enum(UnityEngine.Rendering.CompareFunction)] _SkyZTest ("C5M: ZTest", Float) = 4
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-11" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "BoulleeMoon"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest [_SkyZTest]
            Cull Off
            Stencil { Ref [_StencilRef] ReadMask [_StencilRef] Comp [_StencilComp] }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Disc;
                half4 _Glow;
                float _DiscDeg;
                float _GlowDeg;
                float _SkyDistance;
                float _MoonPeak;
                float _Mare;
                float _Aureole;
            CBUFFER_END
            float4 _BoulleeDomeMoon;

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 q : TEXCOORD0; half k : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 d = _BoulleeDomeMoon.xyz;
                float len = length(d);
                d = len > 1e-4 ? d / len : float3(0, 1, 0);
                float3 t1 = normalize(abs(d.y) < 0.99 ? cross(d, float3(0, 1, 0)) : cross(d, float3(1, 0, 0)));
                float3 t2 = cross(d, t1);
                float2 corner = input.uv * 2.0 - 1.0;                         // the built-in quad's uv: 0..1
                float extent = tan(radians(_GlowDeg)) * _SkyDistance;
                float3 p = _WorldSpaceCameraPos + d * _SkyDistance + (t1 * corner.x + t2 * corner.y) * extent;
                o.positionCS = TransformWorldToHClip(p);
                o.q = corner * _GlowDeg;                                      // degrees from the moon's centre
                o.k = (half)saturate(_BoulleeDomeMoon.w / max(_MoonPeak, 1e-4));
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                if (input.k <= 0.001h) discard;
                float r = length(input.q);                                    // degrees
                float px = fwidth(r);
                half disc = (half)(1.0 - smoothstep(_DiscDeg - px, _DiscDeg + px, r));
                // maria: a soft mottle, darker toward one side (the disc is not a flat lamp)
                float2 u = input.q / _DiscDeg;
                half mare = (half)(0.78 + 0.22 * Noise(u * 2.3 + 7.1) - 0.10 * smoothstep(0.2, 1.0, Noise(u * 1.3 + 2.0)));
                // a few large seas with soft shores: they must survive at the ~25 px the disc has on screen
                half sea = (half)smoothstep(0.42, 0.62, 0.65 * Noise(u * 1.55 + 4.3) + 0.35 * Noise(u * 3.4 + 11.0));
                mare = lerp(mare, 1.0h - 0.52h * sea, (half)_Mare);
                half limb = (half)(0.85 + 0.15 * sqrt(saturate(1.0 - dot(u, u))));
                // the glow: a narrow bright aureole and a wide faint one
                float x = r / _GlowDeg;
                half glow = (half)(exp(-r / (_DiscDeg * 1.6 * _Aureole)) * 0.6 + exp(-x * x * 6.0) * 0.4) * (half)(1.0 - smoothstep(0.85, 1.0, x));
                half3 c = _Disc.rgb * disc * mare * limb + _Glow.rgb * glow * (1.0h - disc);
                return half4(c * input.k, 1);
            }
            ENDHLSL
        }
    }
}
