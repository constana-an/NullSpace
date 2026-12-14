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
            struct Input { float3 p : POSITION; float4 paint : COLOR; };
            struct Output { float4 pos : SV_POSITION; float3 local : TEXCOORD0; half4 paint : COLOR; };
            Output Vert(Input v)
            {
                Output o;
                float3 world = TransformObjectToWorld(v.p);
                if (v.paint.a < .5 && v.p.y > 0)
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
                {
                    // Seven full pleats per leaf. Shading and trim follow the cloth as it gathers.
                    float fold = 19.99*x + .14*sin(y*3 + x*4);
                    float light = .37 + .21*cos(fold) + .2*pow(saturate(cos(fold-.85)), 4);
                    float edge = min(abs(x-.038), abs(y-.125));
                    float band = min(abs(edge-.044), abs(y-.202));
                    float hem = min(edge-.018, band-.005);
                    float braid = 1-smoothstep(-.002, max(.002, fwidth(hem)), hem);
                    float arc = abs(length(float2(x, y-1.56))-.34);
                    float star = abs(x-.13)*1.95 + abs(y-1.56);
                    float crest = min(arc-.007, min(abs(arc-.034)-.003, abs(star-.18)-.013));
                    braid = max(braid, 1-smoothstep(-.001, max(.002, fwidth(crest)), crest));
                    c = lerp(half3(.89,.105,.176), half3(1.6,1.19,.58), braid) * light;
                }
                c *= (.65 + .47*saturate(y*.72)) * (1-.22*saturate(x*.48));
                return half4(SRGBToLinear(c), 1);
            }
            ENDHLSL
        }
    }
}
