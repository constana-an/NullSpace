Shader "NullSpace/Opera/SanctuaryCurtain"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Assets/_Project/Art/Shaders/OperaArrivalCurtain.hlsl"
            struct Input { float3 p : POSITION; float4 paint : COLOR; };
            struct Output { float4 pos : SV_POSITION; float3 local : TEXCOORD0; half4 paint : COLOR; };
            Output Vert(Input v)
            {
                Output o;
                float3 world = TransformObjectToWorld(v.p);
                if (v.paint.a < .5 && v.p.y > 2)
                {
                    float x = (world.x - 3.30) / 2.12;
                    world.y = 2.506 + 1.02 * sqrt(saturate(1-x*x));
                }
                o.pos = TransformWorldToHClip(world);
                o.local = v.p;
                o.local.y = world.y - .026;
                o.paint = v.paint;
                return o;
            }

            half4 Frag(Output i) : SV_Target
            {
                float x = abs(i.local.x), y = i.local.y;
                half3 c = i.paint.rgb;
                if (i.paint.a < .5)
                    return half4(ArrivalVelvet(x, y), 1);
                c *= (.65 + .47*saturate(y*.72)) * (1-.22*saturate(x*.48));
                return half4(SRGBToLinear(c), 1);
            }
            ENDHLSL
        }
    }
}
