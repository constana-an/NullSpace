// Chapter 6 particles (SnowInn_v1): falling snow (world down) and hot-spring steam (world up). Texture alpha x
// vertex colour x _BaseColor, alpha blended, no depth write, fogged. SRP Batcher compatible.
// Review r1 P1-9: soft particles - alpha fades where the sprite meets the scene depth (_SoftFade metres, the camera depth
// texture is on in PC_RPAsset), so steam puffs no longer cut hard lines into floors, walls and films. P2: _FarFade fades
// sprites beyond _FarStart metres (the falling snow's far flakes went sub-pixel and twinkled).
Shader "NullSpace/SHD_SnowInn_Particle"
{
    Properties
    {
        _BaseMap ("Sprite (alpha)", 2D) = "white" {}
        _BaseColor ("Tint (HDR, alpha = opacity)", Color) = (1, 1, 1, 1)
        _SoftFade ("Soft particle fade (m, 0 = off)", Float) = 0.6
        _FarStart ("Distance fade start (m)", Float) = 1000
        _FarFade ("Distance fade length (m)", Float) = 10
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "SnowInnParticle"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                float _SoftFade;
                float _FarStart;
                float _FarFade;
            CBUFFER_END
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; half fog : TEXCOORD1; float4 screen : TEXCOORD2; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.color = input.color;
                o.uv = input.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                o.screen = ComputeScreenPos(o.positionCS);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a;
                half4 c = input.color * _BaseColor;
                c.a *= a;
                float eye = input.screen.w;                               // this fragment's eye depth
                if (_SoftFade > 0)
                {
                    float2 uv = input.screen.xy / input.screen.w;
                    float scene = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                    c.a *= saturate((scene - eye) / _SoftFade);
                }
                c.a *= 1 - saturate((eye - _FarStart) / max(_FarFade, 0.01));
                c.rgb = MixFog(c.rgb, input.fog);
                return c;
            }
            ENDHLSL
        }
    }
}
