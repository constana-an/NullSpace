// Paper-level sky: the compiled vista panorama (equirectangular, linear HDR, Cycles) as a skybox with the same AgX
// display transform as the compiled rooms. Hand-written HLSL for URP (project rule: no Shader Graph).
Shader "NullSpace/SHD_PaperSky"
{
    Properties
    {
        _MainTex ("Panorama (equirect, linear HDR)", 2D) = "grey" {}
        _Rotation ("Rotation (deg, about Y)", Float) = 0
        _PaperLut ("Display LUT (Blender AgX MHC)", 2D) = "white" {}
        _LutEV ("Exposure (EV, = Blender view exposure)", Float) = 0.25
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/_Project/Art/Shaders/PaperLut.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float _Rotation;
                float _LutEV;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };
            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                float r = radians(_Rotation);
                float3 p = i.positionOS.xyz;
                o.dir = float3(p.x * cos(r) - p.z * sin(r), p.y, p.x * sin(r) + p.z * cos(r));
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float2 uv = float2(atan2(d.x, d.z) / (2 * PI) + 0.5, asin(clamp(d.y, -1, 1)) / PI + 0.5);
                half3 c = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 0).rgb;
                return half4(PaperLut(c, _LutEV), 1);
            }
            ENDHLSL
        }
    }
}
