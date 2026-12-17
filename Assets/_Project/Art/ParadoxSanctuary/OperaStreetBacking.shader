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
            CBUFFER_END
            struct Varyings { float4 clipPosition : SV_POSITION; float3 sightline : TEXCOORD0; };
            Varyings vert(float3 positionOS : POSITION)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(positionOS);
                output.clipPosition = TransformWorldToHClip(positionWS);
                output.sightline = positionWS - GetCameraPositionWS();
                return output;
            }
            #include "../Shaders/OperaStreet.hlsl"
            half4 frag(Varyings input) : SV_Target
            {
                float3 offset = GetCameraPositionWS() - _Eye.xyz;
                float3 ray = normalize(input.sightline);
                // Crossing the membrane briefly puts the player inside Room_STREET while the
                // existing fade runs. Keep the curtain there too, until the real scene takes over.
                return half4(ray.z > .001 ? StreetThroughArrivalCurtain(offset, ray)
                                         : StreetPlates(StreetRay(offset, ray)).rgb, 1);
            }
            ENDHLSL
        }
    }
}
