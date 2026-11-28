// Chapter 5 night hall: the Milky Way's diffuse glow in the open sky over the dome hall (A11, ArtBible/Ch5_A11_Plan.md
// P3.7). The A6 catalogue's band stars (SHD_Boullee_Stars _SkyMode) were a sprinkle; the band's unresolved light is
// drawn here: a sphere mesh whose vertices are re-placed at the camera + _SkyDistance along their direction (no parallax,
// the dome hides it by depth, like the sky stars), a soft gaussian in galactic latitude about _Pole (the same pole the
// Blender catalogue uses, in Unity axes) with a slow mottle and a dark rift on one side. Its strength follows the moon's
// global (_BoulleeDomeMoon.w / MoonPeak: on while the dome is open, 0 once closed). Additive, no depth write.
// Hand-written HLSL (project rule: no Shader Graph).
Shader "NullSpace/SHD_Boullee_MilkyWay"
{
    Properties
    {
        [HDR] _Color ("Band colour (HDR)", Color) = (0.050, 0.056, 0.072, 1)
        _Pole ("Galactic pole (world, Unity axes)", Vector) = (0.62, 0.26, -0.74, 0)
        _WidthDeg ("Band half-width (deg, gaussian sigma)", Range(2, 30)) = 9
        _SkyDistance ("Distance from the camera (m)", Float) = 150
        _MoonPeak ("BoulleeDomeReveal.MoonPeak", Float) = 0.10
        // C5M (H1 open dome, 2026-11-27): drawn only where the open-sky shell (SHD_Boullee_OpenSky) is the visible
        // surface: ref 64 + Equal + ZTest Always; the defaults (0, Always, LEqual) change nothing
        _StencilRef ("C5M: stencil ref (64 = the open-sky shell)", Float) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _StencilComp ("C5M: stencil comparison", Float) = 8
        [Enum(UnityEngine.Rendering.CompareFunction)] _SkyZTest ("C5M: ZTest", Float) = 4
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-12" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "BoulleeMilkyWay"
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
                half4 _Color;
                float4 _Pole;
                float _WidthDeg;
                float _SkyDistance;
                float _MoonPeak;
            CBUFFER_END
            float4 _BoulleeDomeMoon;

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; half k : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 d = normalize(input.positionOS.xyz);
                o.dir = d;
                o.positionCS = TransformWorldToHClip(_WorldSpaceCameraPos + d * _SkyDistance);
                o.k = (half)saturate(_BoulleeDomeMoon.w / max(_MoonPeak, 1e-4));
                return o;
            }

            float Hash(float3 p) { return frac(sin(dot(p, float3(127.1, 311.7, 74.7))) * 43758.5453); }
            float Noise(float3 p)
            {
                float3 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x), lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y);
                float b = lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x), lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y);
                return lerp(a, b, f.z);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                if (input.k <= 0.001h || input.dir.y < 0.0) discard;
                float3 d = normalize(input.dir);
                float3 pole = normalize(_Pole.xyz);
                float lat = degrees(asin(clamp(dot(d, pole), -1.0, 1.0)));
                float band = exp(-0.5 * (lat / _WidthDeg) * (lat / _WidthDeg));
                float mottle = 0.55 + 0.30 * Noise(d * 6.0) + 0.25 * Noise(d * 15.0);
                // the dark rift along one side of the band (as the Blender catalogue thins its stars)
                float rift = 1.0 - 0.7 * smoothstep(0.55, 0.75, Noise(d * 4.2 + 3.0)) * smoothstep(-0.4 * _WidthDeg, 0.6 * _WidthDeg, lat);
                half3 c = _Color.rgb * (half)(band * mottle * rift);
                return half4(c * input.k, 1);
            }
            ENDHLSL
        }
    }
}
