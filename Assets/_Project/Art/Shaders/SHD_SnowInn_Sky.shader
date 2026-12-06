// Chapter 6 dusk sky (SnowInn_v1, ArtBible/Chapter6_SnowInn_Direction.md §2): rose horizon -> mauve -> violet zenith,
// Navy below the horizon. Same ramp as the Blender bake world (Tools/Blender/ch6/inn/igeom.py SKY_STOPS), so the baked
// light and the visible sky agree. Skybox material (RenderSettings.skybox); a faint warm glow toward the sunset side.
Shader "NullSpace/SHD_SnowInn_Sky"
{
    Properties
    {
        _Below ("Below horizon", Color) = (0.1216, 0.1647, 0.2353, 1)
        _Ground ("Just below horizon", Color) = (0.1725, 0.1451, 0.2745, 1)
        _Horizon ("Horizon (rose)", Color) = (0.9333, 0.5647, 0.502, 1)
        _Low ("Low sky", Color) = (0.8706, 0.4941, 0.5725, 1)
        _Mid ("Mid sky (mauve)", Color) = (0.6588, 0.3922, 0.6039, 1)
        _Zenith ("Zenith (violet)", Color) = (0.3373, 0.2353, 0.4863, 1)
        _Exposure ("Exposure", Float) = 1
        _GlowDir ("Sunset glow direction (world)", Vector) = (0.35, 0, 1, 0)
        _Glow ("Sunset glow strength", Float) = 0.25
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Below, _Ground, _Horizon, _Low, _Mid, _Zenith;
                half _Exposure;
                float4 _GlowDir;
                half _Glow;
            CBUFFER_END

            // C6-L1 act look (Rendering/SnowInnActLook.cs), global: gain - 1 (unset = no change) and a linear add
            half4 _SnowInnSkyTint;
            half4 _SnowInnSkyAdd;
            // per-act replacement ramp (linear colours; w of _SnowInnSkyActZenith = blend 0..1, unset = authored dusk ramp):
            // night = deep blue near black with stars, dawn = pale blue-white with a thin warm band at the horizon
            half4 _SnowInnSkyActHorizon, _SnowInnSkyActLow, _SnowInnSkyActZenith, _SnowInnSkyActBand;
            half _SnowInnSkyStars;

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.dir = input.positionOS.xyz;
                return o;
            }

            // colours are sRGB (as in the Blender ramp); the ramp is interpolated in linear space like Blender's
            half3 L(half4 c) { return SRGBToLinear(c.rgb); }

            float Hash3(float3 p) { return frac(sin(dot(p, float3(127.1, 311.7, 74.7))) * 43758.5453); }

            // sparse point stars on a direction grid, fading out toward the horizon
            half Stars(float3 d)
            {
                float3 g = d * 140.0;
                float3 cell = floor(g);
                float h = Hash3(cell);
                if (h < 0.985) return 0;
                float3 centre = cell + 0.5 + (float3(Hash3(cell + 1.7), Hash3(cell + 3.1), Hash3(cell + 5.3)) - 0.5) * 0.6;
                float r = length(g - centre);
                float twinkle = 0.75 + 0.25 * sin(_Time.y * (1.3 + 2.0 * h) + h * 40.0);
                return saturate(1.0 - r / 0.22) * (h - 0.985) / 0.015 * twinkle * saturate((d.y - 0.06) * 4.0);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 d = normalize(input.dir);
                float f = d.y * 0.5 + 0.5;   // Blender ramp position (direction z in [-1, 1] -> [0, 1])
                half3 c;
                if (f < 0.495) c = lerp(L(_Below), L(_Ground), saturate(f / 0.495));
                else if (f < 0.502) c = lerp(L(_Ground), L(_Horizon), saturate((f - 0.495) / 0.007));
                else if (f < 0.62) c = lerp(L(_Horizon), L(_Low), saturate((f - 0.502) / 0.118));
                else if (f < 0.78) c = lerp(L(_Low), L(_Mid), saturate((f - 0.62) / 0.16));
                else c = lerp(L(_Mid), L(_Zenith), saturate((f - 0.78) / 0.22));
                float glow = pow(saturate(dot(d, normalize(_GlowDir.xyz)) * 0.5 + 0.5), 6) * saturate(1 - abs(d.y) * 3);
                c += L(_Horizon) * glow * _Glow;
                half blend = saturate(_SnowInnSkyActZenith.w);
                if (blend > 0)
                {
                    float up = saturate(d.y);
                    half3 a = d.y < 0 ? lerp(_SnowInnSkyActHorizon.rgb, _SnowInnSkyActHorizon.rgb * 0.35, saturate(-d.y * 6.0))
                        : up < 0.25 ? lerp(_SnowInnSkyActHorizon.rgb, _SnowInnSkyActLow.rgb, up / 0.25)
                        : lerp(_SnowInnSkyActLow.rgb, _SnowInnSkyActZenith.rgb, saturate((up - 0.25) / 0.75));
                    // a thin band hugging the horizon, stronger toward the glow side (dawn's first warmth)
                    float side = saturate(dot(normalize(d.xz + 1e-4), normalize(_GlowDir.xz)) * 0.5 + 0.5);
                    a += _SnowInnSkyActBand.rgb * exp(-abs(d.y) * 22.0) * (0.35 + 0.65 * side * side);
                    a += _SnowInnSkyStars * Stars(d);
                    c = lerp(c, a, blend);
                }
                return half4((c * (1 + _SnowInnSkyTint.rgb) + _SnowInnSkyAdd.rgb) * _Exposure, 1);
            }
            ENDHLSL
        }
    }
}
