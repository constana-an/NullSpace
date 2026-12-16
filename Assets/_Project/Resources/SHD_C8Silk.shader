Shader "NullSpace/C8/Silk"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" }
        Pass
        {
            Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            float4 _Dial; // aspect, source radius, night, orientation
            float4 _Scene;
            struct V { float4 p:SV_POSITION; float2 uv:TEXCOORD0; };
            V Vert(float3 p:POSITION)
            {
                V o;
                o.p=float4(p.xy*2,UNITY_RAW_FAR_CLIP_VALUE,1);
                o.p.y*=_ProjectionParams.x;
                o.uv=p.xy+.5;
                return o;
            }
            float hash(float2 p)
            {
                float3 v=frac(p.xyx*float3(.1031,.1030,.0973));
                v+=dot(v,v.yzx+33.33);
                return frac((v.x+v.y)*v.z);
            }
            float grain(float2 p)
            {
                float2 i=floor(p),f=frac(p); f=f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                            lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
            }
            float wash(float2 p)
            {
                float a=0;
                [unroll] for(int i=0;i<5;i++){
                    a+=grain(p)*exp2(-i-1.);
                    p=mul(float2x2(1.81,-.97,.97,1.81),p)+14;
                }
                return a;
            }
            float stroke(float x,float w){return 1-smoothstep(w,w+max(fwidth(x),.0009),abs(x));}
            float ridge(float x,float seed)
            {
                float n=wash(float2(x*6,seed));
                return .55*n+.27*wash(float2(x*14,n+seed))+.13*grain(float2(x*57,seed))+.05*grain(float2(x*231,seed));
            }
            float3 landscape(float2 p,float night)
            {
                float2 sun=p-float2(.817*_Dial.x,.777);
                float haze=wash(p*float2(3,14)+float2(_Time.y*.009,0));
                float halo=exp(-4.5*length(sun));
                float3 c=lerp(float3(.94,.78,.53),float3(.17,.31,.34),smoothstep(.48,1.06,p.y));
                c+=.31*(haze-.45)+float3(.62,.34,.07)*halo;
                c=lerp(c,float3(.10,.16,.25)+float3(.27,.34,.42)*(1.04-p.y+haze*.32+halo*.6),night);
                float disk=length(sun);
                c=lerp(c,lerp(float3(1.12,.94,.62),float3(.98,1,1),night),1-smoothstep(.064,.066,disk));
                c+=.16*stroke(disk-.076,.00032);
                [unroll] for(int j=0;j<4;j++){
                    float x=p.x+.031*_Scene.x;
                    float h=.745-.134*j+.36*(ridge(x,3.52+j*7)-.48)+.055*sin(x*11+j*3);
                    float d=h-p.y;
                    float cloud=wash(float2(x*3.2+_Time.y*.01,p.y*24+j));
                    float rock=wash(float2(x*47+3.1*cloud,p.y*9));
                    float3 ink=lerp(float3(.44,.54,.50),float3(.044,.165,.18),j*.32);
                    ink+=.105*(rock-.5)+.105*(cloud-.5);
                    ink*=lerp(1.,float3(.49,.66,.83),night);
                    c=lerp(c,ink,smoothstep(-.002,.003,d)*(.68+j*.09));
                    c+=float3(.18,.13,.058)*stroke(d,.0004)*smoothstep(.43,.77,rock);
                    c=lerp(c,lerp(float3(1,.90,.72),float3(.57,.73,.86),night),
                      saturate(1-abs(p.y-(.65-.128*j)+.099*(cloud-.5))*10)*(.31+.26*cloud));
                }
                float water=grain(float2(p.x*32,p.y*445-_Time.y*.35));
                float reflection=exp(-abs(sun.x)*11)*smoothstep(.55,.93,water);
                c=lerp(c,float3(.039,.131,.145)+.085*water+float3(.55,.39,.17)*reflection,
                       1-smoothstep(.12,.36,p.y));
                return c;
            }
            half4 Frag(V i):SV_Target
            {
                float2 uv=i.uv;
                float aspect=_Dial.x;
                float2 p=uv*float2(aspect,1);
                float fiber=hash(floor(p*1040))-.5;
                float3 gold=lerp(float3(.57,.35,.14),float3(1,.90,.57),.57+.26*cos(15*p.x+6*p.y)+.29*fiber);
                float3 c=landscape(p,_Dial.z);
                // The mirror lake catches a cooler wash than the rain court.
                if (_Scene.x==4) c=lerp(c,c.bgr*float3(.89,1.08,1.04),.54);
                float2 d=(uv-float2(.64,.5))*float2(aspect,1);
                c*=1-.44*exp(-dot(d*float2(1.8,4.8),d*float2(1.8,4.8)));
                float2 s=p-float2(.177*aspect,.51);
                float r=length(s),R=_Dial.y;
                float angle=atan2(s.y,s.x);
                // Recessed celadon, turned brass rim, incised divisions.
                c*=1-.46*exp(-24*max(0.,length(s+float2(.004,.019))-R));
                float3 inner=lerp(float3(.055,.168,.17),float3(.35,.54,.49),saturate(.86-.51*r/R+s.y));
                inner+=.035*grain(p*37)+.05*stroke(frac((s.x+s.y)*32)-.5,.006);
                float3 lacquer=float3(.077,.128,.131)+.024*grain(p*float2(38,590));
                float3 metal=gold*(.76+.18*sin(angle*3)+.15*cos(angle*7));
                c=lerp(c,lacquer,1-smoothstep(R+.014,R+.016,r));
                c=lerp(c,inner,1-smoothstep(R-.025,R-.022,r));
                c=lerp(c,metal,saturate(stroke(r-R,.0021)+stroke(r-R-.012,.0007)+stroke(r-R+.021,.0008)));
                float tick=abs(frac(angle*15.2789+.5)-.5);
                c=lerp(c,gold,step(tick,.078)*step(abs(r-R+.010),.003+.003*step(.9,cos(angle*8))));
                float2 needle=float2(cos(_Dial.w),sin(_Dial.w));
                c=lerp(c,float3(.97,.40,.19),1-smoothstep(.009,.011,length(s-needle*R)));
                c+=gold*.6*stroke(length(s-needle*R)-.013,.0006);
                // Silk margins, mitered gold rules and key-fret corners.
                float2 e=min(p,float2(aspect,1)-p);
                float edge=min(e.x,e.y);
                c*=.72+.28*smoothstep(0,.34,edge);
                c=lerp(c,lacquer,.95*(1-smoothstep(.097,.10,e.y)));
                c=lerp(c,lacquer,1-smoothstep(.018,.021,edge));
                float key=max(e.x,e.y);
                float bar=step(key,.092)*stroke(edge-.036,.001);
                bar+=step(key,.070)*stroke(abs(edge-.054)-.007,.001);
                bar+=step(key,.056)*stroke(key-.054,.001)*step(.029,edge);
                float rules=stroke(edge-.019,.00085)+stroke(edge-.012,.00025)+.73*stroke(e.y-.097,.0005)*step(.02,e.x);
                c=lerp(c,gold,saturate(bar+rules));
                float speck=hash(floor(p*410));
                c+=.029*fiber+.18*step(.997,speck)*gold;
                return half4(SRGBToLinear(saturate(c)),1);
            }
            ENDHLSL
        }
    }
}
