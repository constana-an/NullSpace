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
                float flow=sin(.89*p.x+.57*t)+.62*sin(2.7*p.y-.42*t);
                float2 q=float2(p.x*4+flow,p.y*23+flow*1.62);
                float wave=sin(q.y+t+sin(q.x*.7+t*.47)*2.2)*.41+
                    sin(q.y*1.43-t*1.53+q.x*.63)*.24+sin(q.x*.89+q.y*.42+t*.79)*.35;
                float r=length(p-float2(70,3));
                float ring=sin(r*25-t*3.6+wave*.44)*(1-smoothstep(.1,2.3,r));
                float sparkle=smoothstep(.85,.99,wave)*(.38+.24*flow)+.24*smoothstep(.63,.91,ring);
                // Open water faces the night landing. Shade the edges and the
                // fixed piers, leaving the submerged flight and lantern legible.
                float shore=min(length(max(abs(p-float2(65.5,7))-float2(1.5,4),0)),
                    length(max(abs(p-float2(86.4,0))-float2(5.4,3),0)));
                shore=min(shore,length(max(abs(p-float2(71.5,14))-float2(7.5,3),0)));
                shore=min(shore,length(max(abs(p-float2(65.75,0))-float2(2.25,3),0)));
                float pier=min(abs(p.x-63.46),abs(p.x-72.8));
                float shade=1-smoothstep(0,1.08,min(shore,length(float2(pier,max(0,abs(p.y-8)-.87))))+.09*wave);
                float grazing=1-saturate(normalize(GetWorldSpaceViewDir(i.world)).y);
                float3 lake=lerp(float3(.019,.105,.123),float3(.159,.414,.358),.42+.24*wave);
                lake*=1-.63*shade;
                float reflection=exp2(-.57*abs(p.x-72+.55*flow)) * smoothstep(2,10,p.y);
                lake+=sparkle*float3(.78,.79,.61)+reflection*smoothstep(.22,.82,wave)*float3(.52,.27,.044);
                lake+=smoothstep(.88,1,shade)*float3(.065,.083,.066);
                return half4(lake,saturate(.32+.18*grazing+.27*sparkle+.25*shade));
            }
            ENDHLSL
        }
    }
}
