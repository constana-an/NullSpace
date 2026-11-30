// Chapter 5 dome hall (C5M Level_C5_Monument H1, 2026-11-27): the sky over the dome while it is open (A8 dome reveal,
// Rendering/BoulleeDomeReveal). An opaque hemisphere just outside the dome (Editor/BoulleeLevelStyle: radius = dome +
// 1.2 m, on the springing), switched on by the reveal only while the dome is open and the camera is in the hall. It is
// the sky the opening shows and it hides the rest of the level behind it (other rooms' outsides, the court's sky). It
// writes stencil bit 64 where it is the visible surface: the night sky's stars, moon and Milky Way (SHD_Boullee_Stars /
// _Moon / _MilkyWay with _StencilRef 64, Equal, ZTest Always) are drawn only there, at infinity, never over the rings.
// Day (_Night 0): a pale horizon to a deeper blue zenith and the sun (a hot disc with a soft aureole along the global
// _BoulleeDomeMoon.xyz, the reveal's light; strength _BoulleeDomeMoon.w / _SunPeak fades it as the dome closes).
// Night (_Night 1): a deep blue-black ground for the stars. Colour from the view direction (no parallax).
// Hand-written HLSL (project rule: no Shader Graph).
Shader "NullSpace/SHD_Boullee_OpenSky"
{
    Properties
    {
        [HDR] _Horizon ("Horizon (HDR, linear)", Color) = (0.45, 0.52, 0.60, 1)
        [HDR] _Zenith ("Zenith (HDR, linear)", Color) = (0.16, 0.28, 0.52, 1)
        [HDR] _Sun ("Sun disc (HDR)", Color) = (20, 18, 14, 1)
        [HDR] _Aureole ("Aureole (HDR)", Color) = (0.9, 0.8, 0.62, 1)
        _SunDeg ("Sun disc angular radius (deg)", Range(0.2, 16)) = 0.8
        _AureoleDeg ("Aureole angular radius (deg)", Range(2, 50)) = 12
        _SunPeak ("BoulleeDomeReveal.DaySunPeak", Float) = 0.6
        _Night ("Night (no sun, no fade)", Float) = 0
        [HDR] _Halo ("c5-look3: wide glow round the sun (HDR; 0 = off)", Color) = (0, 0, 0, 1)
        _HaloDeg ("c5-look3: its angular radius (deg)", Range(5, 90)) = 45
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "BoulleeOpenSky"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Off
            Stencil { Ref 64 WriteMask 64 Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Horizon;
                half4 _Zenith;
                half4 _Sun;
                half4 _Aureole;
                float _SunDeg;
                float _AureoleDeg;
                float _SunPeak;
                float _Night;
                half4 _Halo;
                float _HaloDeg;
            CBUFFER_END
            float4 _BoulleeDomeMoon;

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
                float3 d = normalize(input.positionWS - _WorldSpaceCameraPos);
                half3 c = lerp(_Horizon.rgb, _Zenith.rgb, (half)pow(saturate(d.y), 0.6));
                if (_Night > 0.5) return half4(c, 1);
                float3 s = _BoulleeDomeMoon.xyz;
                float sl = length(s);
                if (sl > 1e-4)
                {
                    float a = degrees(acos(clamp(dot(d, s / sl), -1.0, 1.0)));
                    float px = max(fwidth(a), 1e-4);
                    half disc = (half)(1.0 - smoothstep(_SunDeg - px, _SunDeg + px, a));
                    // Measure the aureole from the sun's limb so a huge solar disc still keeps a soft fiery rim.
                    float edge = max(0.0, a - _SunDeg * 0.85);
                    float x = edge / max(_AureoleDeg, 1e-3);
                    half limb = (half)exp(-edge * 0.55);
                    half aureole = (half)(exp(-x * x * 3.5) + 0.35 * exp(-x * 1.4) + 0.65 * limb);
                    c += _Sun.rgb * disc + _Aureole.rgb * aureole;
                    float hx = a / max(_HaloDeg, 1e-3);
                    c += _Halo.rgb * (half)exp(-hx * hx);
                }
                half k = (half)saturate(_BoulleeDomeMoon.w / max(_SunPeak, 1e-4));
                return half4(c * k, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings Vert(Attributes input) { Varyings o; o.positionCS = TransformObjectToHClip(input.positionOS.xyz); return o; }
            half Frag(Varyings input) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
