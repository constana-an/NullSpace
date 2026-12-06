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
                return half4((c * (1 + _SnowInnSkyTint.rgb) + _SnowInnSkyAdd.rgb) * _Exposure, 1);
            }
            ENDHLSL
        }
    }
}
