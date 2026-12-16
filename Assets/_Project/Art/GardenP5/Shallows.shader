Shader "NullSpace/C8/P5/Shallows"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "C8Daylight.hlsl"
            #include "C8Mist.hlsl"
            struct Varyings { float4 clip:SV_POSITION; float3 world:TEXCOORD0; };
            Varyings Vert(float3 p:POSITION)
            {
                Varyings o;
                o.world=TransformObjectToWorld(p);
                o.clip=TransformWorldToHClip(o.world);
                return o;
            }

            float Rain(float2 p,float time)
            {
                float2 g=floor(p);
                float2 offset=frac(p)-.5;
                float seed=frac(dot(g,float2(.317,.693)));
                float age=frac(.31*time+seed);
                float d=length(offset+float2(.09*sin(seed*37),.09*cos(seed*41)));
                float dist=d-age*.37;
                float pulse=sin(dist*119)*exp2(-715*dist*dist);
                return pulse*(1-age)*smoothstep(0,.08,age)*(1-smoothstep(.30,.39,d));
            }

            half4 Frag(Varyings i):SV_Target
            {
                float2 p=i.world.xz;
                float t=_Time.y;
                bool court=p.x<25 || p.y<-3 && p.x<27;
                float edge=court ? min(min(p.x,13-p.x),min(5-p.y,p.y+3)) : min(18-abs(p.x-47),9.5-abs(p.y));
                if(court && p.y<-3.01) edge=1.83;
                float eddy=CloudNoise(p*.84+t*float2(.09,-.14));
                float ripple=.53*sin(14*p.y+sin(3.2*p.x+.45*t)+eddy*4+t)+.28*sin(23*p.y-1.3*t+3*p.x)
                    +.19*sin(34*p.y+8*p.x+sin(5*p.x)-.87*t);
                float3 v=normalize(GetWorldSpaceViewDir(i.world));
                float nearby=1-smoothstep(9,27,distance(i.world,_WorldSpaceCameraPos));
                // Let the far side of the entry pool settle into broad
                // strokes. Keep individual rain impacts by the player's feet.
                if(court)
                {
                    float chop=lerp(.074,.64,smoothstep(.07,.51,v.y)*nearby);
                    ripple=chop*ripple+.31*(eddy-.5);
                }
                float rings=Rain(p*.54,t)*nearby*.75;
                // Two impact points, drifting outward from the feet of the falls.
                float2 d=p-float2(54.84,5.19);
                float radius=min(length(d-float2(1.10,.23)),length(d+float2(1.10,.23)));
                float surge=(1-smoothstep(.48,4.3,radius))*(.83+.17*sin(t*2.7));
                float crest=sin(10.5*radius-3.62*t+eddy*2.2);
                rings+=surge*crest;
                ripple+=.31*surge*crest;
                Light sun=GardenSun(i.world);
                float shadow=sun.shadowAttenuation;
                float bank=smoothstep(.04,1.64,edge+ripple*.13);
                float3 jade=lerp(float3(.016,.066,.064),float3(.054,.221,.226),bank);
                float facing=pow(1-saturate(v.y),3);
                float wash=saturate(.09+.085*ripple+.13*rings+.41*facing);
                float3 water=lerp(jade,float3(.54,.726,.68),wash*bank)*(.57+.43*shadow);
                float light=smoothstep(.76,.96,ripple+.21*rings)*nearby*shadow;
                water+=float3(.74,.68,.415)*(.14*light+.12*max(0,rings));
                // Break up repeated wave bands at the stones. Reflect a cooler
                // sky at grazing angles, warmer light near the sun.
                half3 n=normalize(half3(.084*(eddy-.5+rings),1,.103*ripple+.052*rings));
                half3 ray=reflect(-v,n);
                half rim=1-saturate(dot(n,v));
                float foam=surge*smoothstep(.54,.91,eddy+.34*crest)+(1-smoothstep(.015,.12,abs(edge-.17+.078*ripple)))*smoothstep(.28,.74,eddy);
                if(surge>0)
                {
                    float swirl=CloudNoise(p*4.9+float2(.61,.81)*t+eddy*2.6);
                    float froth=smoothstep(.28,.93,swirl+.26*crest+.23*ripple);
                    float lace=1-smoothstep(.023,.141,abs(swirl+.16*crest-.57));
                    water=lerp(water,half3(.79,.91,.81),surge*surge*(.61*froth+.24*lace));
                }
                half sparkle=pow(saturate(dot(ray,sun.direction)),86);
                water=lerp(water,unity_FogColor.rgb,.48*rim*rim*rim*bank*(.34+.66*shadow));
                if(court)
                {
                    // The coping casts a short, broken dark line into the water.
                    float d=edge+.048*ripple+.06*(eddy-.5);
                    half wet=1-smoothstep(.005,.37,d);
                    water*=1-.52*wet;
                    half glint=(1-smoothstep(.02,.076,abs(d-.21)))*smoothstep(.38,.71,eddy);
                    water+=half3(.13,.164,.127)*glint*nearby;
                }
                water+=sun.color*shadow*min(.62,sparkle)+foam*half3(.06,.11,.10);
                return half4(GardenAir(water,i.world),1);
            }
            ENDHLSL
        }
    }
}
