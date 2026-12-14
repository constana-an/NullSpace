Shader "NullSpace/C8/P5/Mirror Lake"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Varyings { float4 clip:SV_POSITION; float3 world:TEXCOORD0; };
            Varyings Vert(float3 pos:POSITION)
            {
                Varyings o;
                o.world=TransformObjectToWorld(pos);
                o.clip=TransformWorldToHClip(o.world);
                return o;
            }

            // The reflected stairs and lanterns already have physical parallax below the
            // surface. No grab pass or second camera. The same surface works in the inset.
            half4 Frag(Varyings i):SV_Target
            {
                float2 p=i.world.xz;
                float t=_Time.y;
                float2 q=float2(p.x*4,p.y*31);
                float wave=sin(q.y+t+sin(q.x*.7+t*.47)*2.2)*.41+
                    sin(q.y*1.43-t*1.53+q.x*.63)*.24+sin(q.x*.89+q.y*.42+t*.79)*.35;
                float r=length(p-float2(70,3));
                float ring=sin(r*25-t*3.6+wave*.44)*(1-smoothstep(.1,2.3,r));
                float sparkle=smoothstep(.81,.98,wave)+.4*smoothstep(.55,.88,ring);
                float grazing=1-saturate(normalize(GetWorldSpaceViewDir(i.world)).y);
                float3 lake=lerp(float3(.019,.144,.16),float3(.22,.49,.42),.48+.35*wave);
                lake+=sparkle*float3(.86,.76,.46);
                return half4(lake,saturate(.27+.25*grazing+.28*sparkle));
            }
            ENDHLSL
        }
    }
}
