Shader "NullSpace/C8/P5/CloudBank"
{
    Properties { [HideInInspector] _Valley ("Density and sunlight", 3D) = "" {}  [HideInInspector] _GardenGrid ("Garden lattice", 2D) = "gray" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma shader_feature_local_fragment _GARDEN_GRID
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #pragma target 3.5
            #define C8_VALLEY
            #include "C8Mist.hlsl"
            struct Varyings { float4 clip:SV_POSITION; float3 world:TEXCOORD0; };
            Varyings Vert(float3 p:POSITION)
            {
                Varyings o;
                o.world=TransformObjectToWorld(p);
                o.clip=TransformWorldToHClip(o.world);
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                return half4(ValleyLight(i.clip,150.,unity_FogColor.rgb),1);
            }
            ENDHLSL
        }
    }
}
