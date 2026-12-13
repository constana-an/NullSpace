Shader "NullSpace/Opening/Enamel"
{
    Properties
    {
        [HideInInspector] _MeridianNightGain ("H1 floor brass", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _MeridianNightGain;
            CBUFFER_END
        ENDHLSL
        // The outline renderer reads a separate depth/normal prepass. Cover
        // the mullions behind the enamel there as well as in the colour pass.
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            struct In { float3 pos : POSITION; float3 normal : NORMAL; };
            struct Out { float4 pos : SV_POSITION; float3 normal : TEXCOORD0; float3 view : TEXCOORD1; };
            Out Vert(In v)
            {
                Out o;
                float3 world = TransformObjectToWorld(v.pos);
                o.pos = TransformWorldToHClip(world);
                o.view = GetWorldSpaceViewDir(world);
                o.normal = TransformObjectToWorldNormal(v.normal);
                return o;
            }
            half4 Frag(Out i) : SV_Target
            {
                half3 n = NormalizeNormalPerPixel(i.normal);
                return half4(dot(i.view, n) < 0 ? -n : n, .5);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Ink"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            float4 _BoulleePoolColour;
            struct In { float3 position : POSITION; half4 tint : COLOR; };
            struct Out { float4 position : SV_POSITION; half3 tint : TEXCOORD0; half fog : TEXCOORD1; };
            Out Vert(In v)
            {
                Out o;
                o.position = TransformObjectToHClip(v.position);
                o.tint = v.tint.rgb;
                if (_MeridianNightGain > 0 && _BoulleePoolColour.a > 0.5)
                {
                    float3 p = TransformObjectToWorld(v.position);
                    half floorMark = step(abs(p.y), 0.04);
                    half bridge = smoothstep(4.7, 5.0, -p.z);
                    o.tint *= 1.0h + _MeridianNightGain * floorMark * lerp(0.36h, 1.0h, bridge);
                }
                o.fog = ComputeFogFactor(o.position.z);
                return o;
            }
            half4 Frag(Out i) : SV_Target { return half4(MixFog(i.tint, i.fog), 1); }
            ENDHLSL
        }
    }
}
