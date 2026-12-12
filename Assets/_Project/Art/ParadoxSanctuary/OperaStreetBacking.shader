Shader "NullSpace/Opera/Street Backing"
{
    Properties
    {
        _BaseMap ("Street from the threshold", 2D) = "black" {}
        _PavingMap ("Paving, 64 degrees down", 2D) = "black" {}
        _SkyMap ("Rooftops, 64 degrees up", 2D) = "black" {}
        _LeftMap ("Left return, 68 degrees", 2D) = "black" {}
        _RightMap ("Right return, 68 degrees", 2D) = "black" {}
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
            TEXTURE2D(_SkyMap);
            TEXTURE2D(_LeftMap);
            TEXTURE2D(_RightMap);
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
                // The street is a shallow set. While looking through 113, use the sill
                // as the station. Inside the set keep the steps angularly stable until black.
                float3 sill = _Eye.xyz;
                float3 camera = GetCameraPositionWS();
                float3 travel = camera - sill;
                float3 origin = abs(travel.z)<2.1 && abs(travel.x)<2.0 && abs(travel.y)<1.45
                    ? camera : sill;
                output.sightline = positionWS - origin;
                return output;
            }
            float2 ProjectPlate(float3 ray)
            {
                float2 uv = 0.5 + ray.xy * _Projection.xy / max(.001, ray.z);
                return clamp(uv, .002, .998);
            }

            half4 frag(Varyings input) : SV_Target
            {
                // Five 75-degree vertical FOV frames from the very same landing. Blend
                // in ray space before either projection reaches the edge of its plate.
                float3 r = input.sightline;
                float3 side = float3(.3746066 * r.x - sign(r.x) * .9271839 * r.z,
                    r.y, .3746066 * r.z + .9271839 * abs(r.x));
                float3 vertical = float3(r.x, .4383711 * r.y - sign(r.y) * .8987940 * r.z,
                    .4383711 * r.z + .8987940 * abs(r.y));
                float2 sideUV = ProjectPlate(side);
                float2 upUV = ProjectPlate(vertical);
                half4 street = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, ProjectPlate(r));
                half4 flank = r.x < 0 ? SAMPLE_TEXTURE2D(_LeftMap, sampler_BaseMap, sideUV)
                                      : SAMPLE_TEXTURE2D(_RightMap, sampler_BaseMap, sideUV);
                half4 cap = r.y < 0 ? SAMPLE_TEXTURE2D(_PavingMap, sampler_BaseMap, upUV)
                                    : SAMPLE_TEXTURE2D(_SkyMap, sampler_BaseMap, upUV);
                half sideWeight = smoothstep(.79,1.13,abs(r.x)/max(.001,r.z));
                half capWeight = smoothstep(.56,.74,abs(r.y)/max(.001,max(r.z,side.z)));
                return lerp(lerp(street,flank,sideWeight),cap,capWeight);
            }
            ENDHLSL
        }
    }
}
