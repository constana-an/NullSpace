Shader "NullSpace/C8/P5/Shallows"
{
    Properties
    {
        // 1 = P8 round 3 entry-pool water (depth, Fresnel sky). 0 = the old mint surface, for A/B captures only.
        _Court ("Entry pool depth and sky", Float) = 1
    }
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
            float _Court;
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
                // P8 round 3 (2026-12-18): the entry pool read as an opaque mint floor. Depth tone from the
                // coping inward, a Fresnel sky reflection instead of the mint wash, rain rings as slope only, and
                // cast shadows that dim only the reflected sun and a little scattered light.
                UNITY_BRANCH if(court && _Court>0)
                {
                    float deep=smoothstep(.06,2.4,edge+.18*(eddy-.5));
                    half3 bed=lerp(half3(.13,.25,.21),half3(.10,.21,.18),saturate(eddy));
                    half3 body=lerp(bed,half3(.022,.105,.112),deep);
                    // Ripple and ring slope: the rings bend the reflection, they are not painted on.
                    float2 slope=float2(.05*(eddy-.5),.045*ripple)+float2(.6,.8)*rings*.09;
                    half3 nn=normalize(half3(slope.x,1,slope.y));
                    half3 ray=reflect(-v,nn);
                    half up=saturate(ray.y);
                    half3 flatSun=normalize(half3(sun.direction.x,0,sun.direction.z));
                    half toward=saturate(dot(normalize(half3(ray.x,0,ray.z)),flatSun));
                    half3 sky=lerp(unity_FogColor.rgb*1.1,half3(.40,.56,.74),smoothstep(.02,.55,up));
                    sky=lerp(sky,half3(1.25,.80,.46),toward*toward*toward*(1-smoothstep(.05,.4,up))*.8);
                    float2 cp=ray.xz/(.16+up)*1.9+t*.003;
                    half cloud=smoothstep(.42,.72,CloudNoise(cp)*.6+CloudNoise(cp*2.3)*.4);
                    sky=lerp(sky,half3(.82,.80,.76)*(.8+.3*toward),cloud*.55*smoothstep(.04,.3,up));
                    half fres=.025+.975*pow(1-saturate(dot(nn,v)),5);
                    fres=min(fres,.82);
                    half3 c=lerp(body*(.82+.18*shadow),sky,fres*(.78+.22*shadow));
                    // Wet coping line, and the low sun on the ripples.
                    float d=edge+.048*ripple+.06*(eddy-.5);
                    c*=1-.42*(1-smoothstep(.005,.30,d));
                    half spec=pow(saturate(dot(ray,sun.direction)),700);
                    c+=sun.color*shadow*min(.35,spec*1.2)*nearby;
                    c+=half3(.05,.06,.055)*smoothstep(.5,.9,rings)*nearby*.5;
                    return half4(GardenAir(c,i.world),1);
                }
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
