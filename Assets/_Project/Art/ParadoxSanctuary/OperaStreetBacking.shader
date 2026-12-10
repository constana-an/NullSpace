Shader "NullSpace/Opera/Street Backing"
{
    Properties
    {
        _BaseMap ("Street from the threshold", 2D) = "black" {}
        _PavingMap ("Street from the threshold, pitched down 24 degrees", 2D) = "black" {}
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
            TEXTURE2D(_PavingMap);
            SAMPLER(sampler_PavingMap);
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
                half4 street = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, clamp(uv, 0.001, 0.999));
                // Below the horizontal photograph, reproject the same ray into the downward camera.
                // cos/sin of its 24-degree pitch. The overlap hides exposure changes between captures.
                const float c = 0.91354546, s = 0.40673664;
                float3 ray = input.sightline;
                float2 down = 0.5 + float2(ray.x, ray.y * c + ray.z * s) * _Projection.xy
                    / max(0.01, ray.z * c - ray.y * s);
                half4 paving = SAMPLE_TEXTURE2D(_PavingMap, sampler_PavingMap, clamp(down, 0.001, 0.999));
                return lerp(paving, street, smoothstep(0.005, 0.075, uv.y));
            }
            ENDHLSL
        }
    }
}
