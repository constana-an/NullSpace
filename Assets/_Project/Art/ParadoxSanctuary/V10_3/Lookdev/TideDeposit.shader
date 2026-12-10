Shader "NullSpace/Paradox Walk/Tide Deposit"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-4" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Vertex { float3 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };
            Varyings Vert(Vertex v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            float Grain(float2 p)
            {
                p = frac(p * float2(.1031,.1137));
                p += dot(p,p.yx + 33.33);
                return frac((p.x+p.y)*p.x);
            }

            float Mottle(float2 p)
            {
                float2 q = floor(p), f = frac(p);
                f = f * f * (3.0-2.0*f);
                return lerp(lerp(Grain(q),Grain(q+float2(1,0)),f.x),
                            lerp(Grain(q+float2(0,1)),Grain(q+1),f.x),f.y);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 p = i.positionWS;
                float run = p.x + .68*p.z;
                float crest = -3.82 + .009*sin(run*19.0) + .004*sin(run*43.0);
                float height = p.y - crest;
                float broken = Mottle(float2(run*53.0, p.y*93.0));
                float mineral = (1.0-smoothstep(.003,.017,abs(height))) * (.32+.68*broken);
                float damp = (1.0-smoothstep(-.09,0,height)) * (.85 + .15*sin(run*8.6));
                // The pool is north of these piers. Feather the stain away on the dry side.
                float towardPool = 1.0-smoothstep(6.64,6.89,p.z);
                float opacity = max(mineral*.30, damp*.25) * towardPool;
                half3 tint = lerp(half3(.019,.031,.029), half3(.21,.20,.15), mineral);
                return half4(tint,opacity);
            }
            ENDHLSL
        }
    }
}
