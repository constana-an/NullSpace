Shader "NullSpace/Opera/Street Backing"
{
    Properties
    {
        _BaseMap ("Street from the threshold", 2D) = "black" {}
        _Eye ("Painted viewpoint", Vector) = (0,1.6,0,1)
        _Projection ("Horizontal and vertical projection scale", Vector) = (0.367,0.652,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _Eye;
            float4 _Projection;
            CBUFFER_END
            struct Varyings { float4 clipPosition : SV_POSITION; float3 sightline : TEXCOORD0; };
            Varyings vert(float3 positionOS : POSITION)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(positionOS);
                output.clipPosition = TransformWorldToHClip(positionWS);
                output.sightline = positionWS - _Eye.xyz;
                return output;
            }
            half4 frag(Varyings input) : SV_Target
            {
                float2 uv = 0.5 + input.sightline.xy * _Projection.xy / max(0.01, input.sightline.z);
                return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, clamp(uv, 0.001, 0.999));
            }
            ENDHLSL
        }
    }
}
