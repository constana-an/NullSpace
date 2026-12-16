Shader "NullSpace/C8/P5/Cascade"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #include "C8Mist.hlsl"
            struct Varyings { float4 clip:SV_POSITION; float4 data:TEXCOORD0; float3 world:TEXCOORD1; };
            Varyings Vert(float3 p:POSITION, float4 c:COLOR)
            {
                Varyings o;
                o.world=TransformObjectToWorld(p);
                o.clip=TransformWorldToHClip(o.world);
                o.data=c;
                return o;
            }

            half4 Frag(Varyings i):SV_Target
            {
                // RG runs across and down the sheet. B selects water, foam or spray.
                float2 uv=i.data.xy;
                float t=_Time.y;
                float phase=i.data.w*27;
                half3 white=lerp(half3(.58,.83,.91),half3(1.07,1.125,.986),smoothstep(3.4,10,i.world.y));
                if(i.data.z>.78 && i.data.z<.87)
                {
                    float age=frac(i.data.w+t*(1.3+.36*i.data.w));
                    float bead=1-smoothstep(.014,.092,abs(uv.y-age));
                    return half4(white*1.6,bead*(1-age*age)*.87);
                }
                // The receiving rock bench is mid-fall. Do not touch the
                // lower pond wake or the soft fade at the spring above.
                float bench=smoothstep(1.02,2.27,i.world.y)*(1-smoothstep(3.64,4.98,i.world.y))*
                    smoothstep(7.16,8.29,i.world.z)*(1-smoothstep(10.13,10.97,i.world.z));
                if(i.data.z>.5)
                {
                    float2 p=uv*2-1;
                    float eddy=CloudNoise(i.world.xz*5+i.world.y*2+float2(t,-2*t));
                    float d=length(p)+.37*(eddy-.5);
                    float boil=sin(p.x*17+t*3.8)*cos(p.y*13-t*4.6)+.5*sin(p.x*35+p.y*17+t*6);
                    if(i.data.z>.9)
                    {
                        float haze=1-smoothstep(.06,.96,d+.061*boil);
                        // Keep just enough fleck at the actual shelf impact;
                        // the softer cloud no longer paints over the stone lip.
                        return half4(white,haze*(.22+.33*eddy+.088*boil)*lerp(1,.58+.22*eddy,bench));
                    }
                    float ring=sin(31*d-6.7*t+boil*.54);
                    float foam=(1-smoothstep(.19,.91,d+.11*boil))*(.52+.18*boil);
                    foam+=.167*smoothstep(.62,1,ring)*(1-smoothstep(.49,.99,d));
                    return half4(white,saturate(foam));
                }
                // Quadratically spaced rows follow the accelerating fall.
                float run=uv.y;
                float v=run-t*(.54+.09*sin(phase));
                float lower=step(.14,i.data.z);
                float strike=smoothstep(.67,.96,run);
                float scatter=.34*lower+.57*strike;
                float eddy=CloudNoise(float2(uv.x*4+phase,v*6));
                float u=uv.x+(eddy-.5)*(.089+.21*scatter)+.018*sin(run*17-phase-t*2);
                // Break up straight highlights without moving the water's
                // silhouette. The broad bend is stable in the stream's space.
                float shoulder=sin(run*13.7+phase*.63)*sin(run*4.7-phase*.29);
                float upperBend=(1-lower)*smoothstep(.11,.32,run)*(1-smoothstep(.87,.99,run));
                u+=.052*shoulder*upperBend+.025*bench*sin(run*19.3+phase*.73);
                float curl=CloudNoise(float2(7*u+phase,v*4+eddy));
                float thin=CloudNoise(float2(22*u+phase,v*9+curl));
                float thread=CloudNoise(float2(59*u+phase,v*12+thin));
                float crest=CloudNoise(float2(11*u+phase,v*28+2*curl));
                float stream=.53*curl+.32*thin+.15*thread;
                float bubble=CloudNoise(float2(31*u+phase,v*63+curl));
                float foam=saturate(.71*stream+.43*crest+.23*scatter+.13*thread+.13*bubble);
                // Two wet shoulders around each protruding rock. Reveal the
                // dark film on the shelf; reserve white for the side runnels
                // and their short broken turn over the front of the ledge.
                float wrap=0;
                float middle=(.76+.24*lower)*bench;
                foam*=1-.124*upperBend;
                UNITY_BRANCH if(middle>0)
                {
                    float side=sign(i.world.x-54.84);
                    float center=54.84+1.24*side+.085*side*smoothstep(8.08,9.48,i.world.z);
                    float dx=i.world.x-center+.082*(eddy-.5)+.04*sin(i.world.z*4.1+phase);
                    float margin=abs(dx)-(.43-.105*smoothstep(8.28,9.82,i.world.z));
                    wrap=exp2(-37*margin*margin);
                    float lace=smoothstep(.46,.79,.62*crest+.38*thin);
                    foam=lerp(foam,saturate(foam*(.47+.34*wrap)+.32*wrap*lace),middle);
                }
                float edge=smoothstep(.0,.21,min(uv.x,1-uv.x)+.19*(thin-.52));
                float coverage=smoothstep(.22,.54,stream+.21*(eddy-.5)+.087*strike);
                float fade=smoothstep(0,.095,run)*(1-smoothstep(.98,1,run));
                half3 body=lerp(half3(.016,.079,.095),half3(.145,.341,.369),thin);
                half3 wetRock=lerp(half3(.038,.118,.137),half3(.187,.364,.387),thin);
                body=lerp(body,wetRock,middle*.72);
                half3 water=lerp(body,white,smoothstep(.52,1.12,foam));
                // Nothing new at the basin; this opens small gaps over the
                // backed shelf so the existing rock occlusion reads.
                float backed=lerp(1,.75+.25*wrap,middle);
                // The generator tags just the right outer jet's head.
                // A zero-alpha perimeter avoids a transparent polygon
                // silhouette. Keep the core and let fine flow take over
                // only past the rock, without adding a spray layer.
                float seat=(1-lower)*saturate(i.data.z*12.23);
                UNITY_BRANCH if(seat>0)
                {
                    float leaving=smoothstep(.115,.34,run);
                    float fin=1-smoothstep(.29,.73,.63*thread+.27*thin+.10*crest);
                    float rim=smoothstep(.004,.114+.098*leaving*(.3+.7*fin),
                        min(uv.x,1-uv.x));
                    edge*=lerp(1,rim,seat);
                    float attached=seat*(1-leaving);
                    water=lerp(water,lerp(body,water,.71+.14*thin),attached*.45);
                    coverage*=lerp(1,.79+.19*thin,attached);
                    coverage*=lerp(1,.66+.34*(1-fin),seat*leaving);
                }
                return half4(water,edge*fade*coverage*(.28+.55*foam)*backed);
            }
            ENDHLSL
        }
    }
}
