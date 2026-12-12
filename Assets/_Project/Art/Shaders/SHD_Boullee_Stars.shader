// Chapter 5 A6 night dome: the star catalog compiled in Blender (bshapes.night_sky -> Room.fbx object "Stars",
// Editor/BoulleeLevelStyle.cs). Every star is a 2 cm quad on the vault (a pierced shell: holes on the ribs, slopes and
// backs of the coffers, or in the oculus sky); this shader re-sizes it on screen to a few pixels whatever the
// distance, so stars stay points (a 1-3 px core) instead of lamps that grow as the player walks closer.
// Vertex data: COLOR = star colour (sRGB), UV0 = corner (+-1, +-1), UV1 = (flux, m = 0 -> 1; twinkle phase),
// UV3.x = kind (0 field, 1 Milky Way, 2 cluster).
// Brightness = _Gain x flux^_Gamma (a compressed magnitude scale: many faint, a few bright) on a gaussian core of
// _CoreSigma px; stars brighter than about m = 1.5 get a faint wider halo (bloom does the rest). Additive, depth
// tested against the vault (a coffer rib in front hides a star behind it), no depth write. Presentation only.
// A8 (Ch5_A8_Plan P0, the dome closing over the hall, Rendering/BoulleeDomeReveal): UV3.y = reveal time (seconds into the
// star phase; < 0 = always on): a star fades in over _RevealFade s once the global _BoulleeStarClock passes it.
// _SkyMode 1 (Room.fbx "SkyStars"): the real sky over the open hall, drawn at infinity: each star at the camera +
// _SkyDistance along its direction from _DomeCentre (no parallax as the player walks); the dome hides it by depth.
Shader "NullSpace/SHD_Boullee_Stars"
{
    Properties
    {
        _Gain ("Gain (HDR peak of an m = 0 star)", Range(0, 40)) = 8
        _Gamma ("Flux exponent (magnitude compression)", Range(0.2, 1)) = 0.55
        _Floor ("Faintest drawn peak (dimmer stars are skipped)", Range(0, 0.2)) = 0.012
        _CoreSigma ("Core sigma (px)", Range(0.3, 1.5)) = 0.55
        _HaloSigma ("Halo sigma (px)", Range(0.5, 3)) = 1.25
        _Halo ("Halo amplitude for the brightest", Range(0, 1)) = 0.18
        _Twinkle ("Twinkle depth", Range(0, 0.5)) = 0.08
        _BandTint ("Milky Way tint", Color) = (0.92, 0.94, 1.0, 1)
        _RevealFade ("A8: seconds a star takes to fade in", Range(0.01, 2)) = 0.3
        _SkyMode ("A8: draw at infinity (sky stars)", Float) = 0
        _SkyDistance ("A8: sky distance from the camera (m, inside the far plane)", Float) = 120
        _DomeCentre ("A8: dome centre (world)", Vector) = (0, 0, 0, 0)
        _CentreOcclusion ("A14: occlusion tested at the star's centre only (scene depth), the halo is not cut by the coffer ribs", Float) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _StarZTest ("A14: ZTest (Always with centre occlusion)", Float) = 4
        // C5M (H1 open dome, 2026-11-27): drawn only where the open-sky shell (SHD_Boullee_OpenSky) is the visible
        // surface: ref 64 + Equal + ZTest Always; the defaults (0, Always, LEqual) change nothing
        _StencilRef ("C5M: stencil ref (64 = the open-sky shell)", Float) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _StencilComp ("C5M: stencil comparison", Float) = 8
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "BoulleeStars"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            ZTest [_StarZTest]
            Stencil { Ref [_StencilRef] ReadMask [_StencilRef] Comp [_StencilComp] }
            Blend One One

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Gain;
                half _Gamma;
                half _Floor;
                half _CoreSigma;
                half _HaloSigma;
                half _Halo;
                half _Twinkle;
                half4 _BandTint;
                half _RevealFade;
                float _SkyMode;
                float _SkyDistance;
                float4 _DomeCentre;
                float _CentreOcclusion;
                float _StarZTest;
            CBUFFER_END
            float _BoulleeStarClock;   // A8 global (BoulleeDomeReveal): seconds into the star phase

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv0 : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
                float2 uv3 : TEXCOORD3;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 px : TEXCOORD0;               // offset from the star centre in pixels
                nointerpolation half4 star : TEXCOORD1;   // rgb = colour x peak, a = halo amplitude
                nointerpolation half haloSigma : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float flux = max(input.uv1.x, 1e-6);
                half peak = _Gain * pow(flux, _Gamma);
                // slow scintillation, stronger for the bright ones (they are the ones the eye follows)
                half tw = 1.0 + _Twinkle * saturate(flux * 4.0) * sin(_Time.y * (1.1 + input.uv1.y * 2.3) + input.uv1.y * 6.2831);
                peak *= tw;
                // A8: one by one (a star with reveal time >= 0 waits for the global clock)
                if (input.uv3.y >= 0.0) peak *= saturate((_BoulleeStarClock - input.uv3.y) / _RevealFade);
                // A14 review: the bright stars were identical hard balls (LEDs); the halo now grows with the flux and
                // each star gets its own size (0.75-1.25x from its twinkle phase)
                half halo = _Halo * saturate((flux - 0.2) * 0.9);
                half hs = _HaloSigma * (0.7 + 0.5 * saturate(flux)) * (0.75 + 0.5 * frac(input.uv1.y * 7.31));
                half3 col = input.color.rgb;
                col = input.uv3.x > 0.5 && input.uv3.x < 1.5 ? col * _BandTint.rgb : col;
                // quad half-size in pixels: the core needs 3 sigma; a halo widens it
                float coreSigma = sqrt(_CoreSigma * _CoreSigma + 1.0 / 12.0);
                float half_px = 3.0 * (halo > 0.001 ? max(hs, coreSigma) : coreSigma) + 0.5;
                float3 ws = TransformObjectToWorld(input.positionOS.xyz);
                if (_SkyMode > 0.5) ws = _WorldSpaceCameraPos + normalize(ws - _DomeCentre.xyz) * _SkyDistance;
                float4 cs = TransformWorldToHClip(ws);
                // A14 (Ch5_A14_Plan P1.4): a star 8 cm inside a coffer had its halo quad depth-tested against the rib
                // in front of it, cut to a half disc. Test the centre against the scene depth once, here, and draw the
                // quad without a depth test (glare over the rib edge is what an eye sees)
                if (_CentreOcclusion > 0.5 && cs.w > 0.0)
                {
                    float2 suv = cs.xy / cs.w * 0.5 + 0.5;
                    if (_ProjectionParams.x < 0.0) suv.y = 1.0 - suv.y;
                    if (all(suv > 0.0) && all(suv < 1.0))
                    {
                        float raw = SAMPLE_TEXTURE2D_LOD(_CameraDepthTexture, sampler_CameraDepthTexture, UnityStereoTransformScreenSpaceTex(suv), 0).r;
                        float sceneEye = LinearEyeDepth(raw, _ZBufferParams);
                        if (cs.w > sceneEye + 0.05 + 0.002 * sceneEye) cs = float4(0, 0, -1, 1);
                    }
                }
                float2 dir = input.uv0;
                cs.xy += dir * half_px * (2.0 / _ScreenParams.xy) * cs.w;
                o.positionCS = cs;
                o.px = dir * half_px;
                if (peak < _Floor) o.positionCS = float4(0, 0, -1, 1);   // culled: below the faintest drawn star
                // Ease in the faintest stars rather than popping as twinkle crosses the floor.
                peak *= saturate((peak - _Floor) / max(_Floor * 0.5h, 1e-4h));
                o.star = half4(col * peak, halo);
                o.haloSigma = hs;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float r2 = dot(i.px, i.px);
                // Approximate the pixel box by its variance. Normalise the broadened
                // Gaussian so subpixel motion changes neither total flux nor halo strength.
                float core2 = _CoreSigma * _CoreSigma;
                float pixel2 = core2 + 1.0 / 12.0;
                half core = (core2 / pixel2) * exp(-r2 / (2.0 * pixel2));
                half halo = i.star.a * exp(-r2 / (2.0 * i.haloSigma * i.haloSigma));
                return half4(i.star.rgb * (core + halo), 0);
            }
            ENDHLSL
        }
    }
}
