Shader "NullSpace/C8/Study"
{
    Properties
    {
        _Finish ("Finish", Float) = 0
        [HideInInspector] _P32Light("Study sequence",Float)=0
        _Wash ("Brushwork", 2D) = "black" {}
        _GardenGrid ("Noise", 2D) = "gray" {}
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #define _GARDEN_GRID
            #include "C8Mist.hlsl"
            #include "C8Daylight.hlsl"
            #include "C8Surface.hlsl"
            TEXTURE2D(_Wash); SAMPLER(sampler_Wash);
            CBUFFER_START(UnityPerMaterial)
                float _Finish, _P32Light;
            CBUFFER_END
            struct View
            {
                float4 clip:SV_POSITION;
                float3 p:TEXCOORD0;
                float3 n:TEXCOORD1;
                float4 uv:TEXCOORD2;
                half4 tint:COLOR;
            };
            View Vert(float3 p:POSITION,float3 n:NORMAL,float4 uv:TEXCOORD0,half4 c:COLOR)
            {
                View o;
                o.p=TransformObjectToWorld(p);
                o.clip=TransformWorldToHClip(o.p);
                o.n=TransformObjectToWorldNormal(n);
                o.uv=uv;
                o.tint=c;
                return o;
            }
            float Square(float x) { return x*x; }
            half4 Frag(View i):SV_Target
            {
                float3 p=i.p;
                float3 n=normalize(i.n);
                float3 v=GetWorldSpaceNormalizeViewDir(p);
                float3 wick=float3(21.103,9.28,21.44155);
                float3 delta=p-wick;
                float3 lamp=SafeNormalize(-delta);
                float2 uv=i.uv.xy;
                half3 amber=half3(1,.461,.127);
                half3 sky=half3(.81,.92,1.22);
                float2 planar=float2(p.x+.89*p.y,p.z-.45*p.y);
                float fine=CloudNoise(planar*431);
                float weather=CloudNoise(planar*67+fine*.24);
                half3 albedo=half3(.21,.07,.024);
                half metal=0,rough=.44;
                float bump=0;
                if(_Finish==4)
                {
                    float2 ellipse=delta.xz*float2(1,1.4045);
                    float arc=atan2(ellipse.y,ellipse.x)*1.27324;
                    float gap=abs(frac(arc+.5)-.5);
                    float y=delta.y;
                    float2 silk=float2(arc*39,y*115);
                    half fibre=.51*CloudNoise(silk)+.49*CloudNoise(silk*float2(.28,3.18));
                    half rib=.29*pow(saturate(.5+.5*cos(362*y)),6);
                    float stripe=abs(abs(y)-.191);
                    float seam=smoothstep(.03,.21,gap)*smoothstep(0,.107,.245-abs(y));
                    half heat=exp2(-38*Square(y+.013)-2.33*Square(gap-.5));
                    half3 paper=lerp(half3(1.67,.47,.069),half3(4.66,2.14,.651),heat);
                    paper*=(.39+.61*seam)*(.82+.31*fibre-rib);
                    paper*=.59+.41*smoothstep(.002,.006,stripe);
                    return half4(GardenAir(paper,p),1);
                }
                if(_Finish==5)
                {
                    float edge=min(uv.x,1-uv.x);
                    float border=min(edge,min(uv.y,1-uv.y));
                    float stroke=SAMPLE_TEXTURE2D(_Wash,sampler_Wash,uv).r;
                    half fibre=CloudNoise(uv*float2(91,404));
                    half3 paper=half3(.902,.721,.474)*(.87+.137*fibre+.071*weather);
                    paper*=.69+.31*smoothstep(.012,.051,border);
                    float ruled=abs(border-.043);
                    paper*=.51+.49*smoothstep(.0008,.003,ruled);
                    float2 stamp=abs(uv-float2(.822,.218));
                    float box=max(stamp.x,stamp.y);
                    float seal=max(1-smoothstep(.001,.003,abs(box-.034)),
                        (1-smoothstep(.026,.028,box))*smoothstep(-.1,.4,cos(stamp.x*451)+cos(stamp.y*382)));
                    paper=lerp(paper,half3(.42,.024,.008),seal*(.6+.4*weather));
                    float sun=1-smoothstep(.044,.047,length(uv-float2(.354,.846)));
                    paper=lerp(paper,half3(.673,.146,.062),sun*.74);
                    paper=lerp(paper,half3(.011,.024,.029),saturate(stroke*1.44));
                    float light=1-smoothstep(.1,.45,abs(.53-uv.x+.28*(uv.y-.5)));
                    return half4(GardenAir(paper*(.38+.45*light+.14*uv.x),p),1);
                }
                if(_Finish==9)
                {
                    // Known physical lattice from the sliding leaf: every
                    // 0.32 m stile, two cross rails and the sill. Keep the
                    // width tied to this leaf, not to the art camera.
                    float2 panel=float2(p.z-19.53,p.y-9.55);
                    float stile=abs(panel.x-.32*clamp(round(panel.x/.32),-3.,3.));
                    float rail=abs(abs(panel.y)-.559);
                    float contact=smoothstep(.003,.041,min(stile,rail));
                    float jamb=smoothstep(.0,.125,1.19-abs(panel.x));
                    float sill=smoothstep(-.69,-.27,panel.y);
                    float2 warm=panel-float2(.53,.30);
                    float lobe=exp2(-2.07*dot(warm*float2(1,1.22),warm*float2(1,1.22)));
                    float2 fibre=panel*float2(138,75);
                    // Band-limit fine paper detail in a moving player camera.
                    float weave=lerp(.5,CloudNoise(fibre),
                        1-smoothstep(.27,.81,max(fwidth(fibre.x),fwidth(fibre.y))));
                    half3 cool=half3(.169,.161,.137);
                    half3 warmSilk=half3(.87,.49,.246);
                    half3 transmitting=lerp(cool,warmSilk,.87*lobe);
                    half3 paper=transmitting*(.68+.32*sill)*(.74+.26*jamb)*
                        (.73+.27*contact)*(.925+.15*weave);
                    return half4(GardenAir(paper,p),1);
                }
                if(_Finish==8)
                {
                    float2 q=float2(abs(p.x-23.4)-2.154,p.y-9.52);
                    float2 silk=q*float2(53,264);
                    float weave=.49*CloudNoise(silk)+.51*CloudNoise(silk.yx*float2(.21,5.41));
                    float side=min(.5-abs(q.x),1.43-abs(q.y));
                    // Backlight fades behind the vertical glazing bars.
                    float down=abs(frac((q.x+.13)/.173+.5)-.5)*.173;
                    float rail=abs(frac((q.y+.035)/.371+.5)-.5)*.371;
                    float shade=smoothstep(.006,.026,min(rail,down));
                    float spread=exp2(-3.4*dot(q-float2(-.231,.64),q-float2(-.231,.64)));
                    half3 paper=lerp(half3(.436,.235,.094),half3(1.81,.664,.162),spread);
                    paper*=(.66+.34*shade)*(.46+.54*smoothstep(.0,.12,side))*(.81+.34*weave);
                    return half4(GardenAir(paper,p),1);
                }
                // The study lamp is behind the jamb when looking back.
                // Its room-side spill catches one facet and dies inside the
                // rebate. Neither the outside face nor the far jamb glows.
                half sill=0;
                if(_P32Light>.5)
                {
                    float2 q=(delta.xy-float2(1.23,-.85))*float2(1.39,1.76);
                    half inside=1-smoothstep(.55,.97,delta.z);
                    half graze=.25+.66*saturate(n.y)+.28*saturate(-n.z);
                    sill=inside*graze*exp2(-1.42*dot(q,q))*(.78+.35*weather+.12*fine);
                }
                if(_Finish==7)
                {
                    half inset=step(.27,i.tint.a);
                    half3 lining=lerp(half3(.029,.012,.007),half3(.022,.01,.005),inset);
                    lining*=.51+.63*weather+.35*fine;
                    lining+=sill*amber*.17;
                    return half4(GardenAir(lining,p),1);
                }
                if(_Finish==6)
                {
                    metal=step(.2,i.tint.a);
                    albedo=i.tint.rgb*i.tint.rgb;
                    float along=uv.x;
                    float r=uv.y;
                    // Two fine chased lines with a broken wave between them.
                    float d=r-1.541;
                    float wave=abs(abs(d)-.012*sin(42*along));
                    float etch=min(wave,abs(abs(d)-.024));
                    float mark=(1-smoothstep(.0007,.0024+fwidth(d),etch))*step(abs(d),.028)*step(abs(along),.46);
                    albedo=lerp(albedo*.61,half3(.74,.383,.088),mark);
                    metal=max(metal,mark);
                    rough=lerp(.29,.276+.14*weather,metal);
                    bump=.00009*weather-.00054*mark;
                }
                else if(_Finish==1)
                {
                    // Long open pores, with a curl at the edge of the top.
                    float2 g=abs(n.y)>.69?p.xz:float2(p.z+p.x,p.y);
                    float knot=CloudNoise(g*float2(4.31,2.61));
                    float bend=g.x+.023*knot+.0026*sin(g.y*9);
                    float grain=CloudNoise(float2(bend*169,g.y*6));
                    float streak=CloudNoise(float2(496*bend,g.y*16));
                    albedo=lerp(half3(.023,.007,.005),half3(.17,.047,.018),grain*.67+streak*.33);
                    albedo*=.69+.51*knot+.12*fine;
                    bump=.00037*grain+.00013*streak;
                    rough=.31+.12*streak;
                }
                else if(_Finish==3)
                {
                    float h=p.y-8.777;
                    float rings=min(abs(h-.057),abs(h-.165));
                    float fluke=CloudNoise(float2(98*p.x,29*p.z+7*p.y));
                    half glaze=smoothstep(.002,.006,rings);
                    albedo=lerp(half3(.028,.072,.079),half3(.166,.372,.417),glaze);
                    albedo*=.63+.44*fluke+.12*fine;
                    rough=.21;
                    bump=.00024*fluke;
                }
                else
                {
                    metal=1;
                    rough=.32+.16*weather;
                    albedo=half3(.7,.327,.083)*(.59+.47*weather+.1*fine);
                    bump=.00017*fine;
                }
                n=GrainNormal(p,n,bump);
                half3 r=reflect(-v,n);
                float3 dawn=normalize(float3(.61,.33,.76));
                float dist2=dot(delta,delta);
                float amount=1.24/(.34+dist2*4.6);
                half3 direct=amber*amount;
                if(_Finish==2) albedo*=.68;
                float slant=p.x-.49*(p.z-20.73)+.68*(p.y-8.8);
                float aperture=1-smoothstep(.36,.82,abs(slant-21.35));
                float shine=pow(saturate(dot(r,dawn)),16);
                float nv=saturate(dot(n,v));
                float fresnel=pow(1-nv,4);
                half3 light=sky*(.091+.19*saturate(n.y));
                light+=direct*(.074+saturate(dot(lamp,n)));
                light+=half3(1,.73,.45)*saturate(dot(n,dawn))*(.19+.9*aperture);
                half3 c=albedo*light*(1-.64*metal);
                // Soft reflection of the paper cylinder in polished wood.
                float3 hit=delta+r*max(0,-dot(r,delta));
                float patch=exp2(-dot(hit,hit)*7.5);
                c+=amber*patch*(.039+.32*fresnel+.28*metal);
                c+=GardenHighlight(albedo,n,v,lamp,metal,rough)*direct*.42;
                float horizon=smoothstep(-.02,.27,r.y);
                c+=lerp(half3(.05,.032,.018),half3(.72,.87,.99),horizon)
                    *lerp(.022+.16*fresnel,albedo*.7,metal);
                c+=shine*half3(1,.663,.326)*(.086+.23*fresnel+1.04*metal);
                if(_Finish==1 && n.y>.75 && abs(p.y-8.78)<.02)
                {
                    float2 tray=abs(p.xz-float2(21.38,21.0229))-float2(.424,.207);
                    float contact=length(max(0,tray));
                    contact=min(contact,length(max(0,abs(p.xz-float2(21.55,20.444))-float2(.267,.245))));
                    contact=min(contact,max(0,length(p.xz-float2(20.947,20.47))-.061));
                    contact=min(contact,max(0,length(delta.xz*float2(1,1.4))-.166));
                    c*=.22+.78*smoothstep(0,.076,contact);
                }
                if(_Finish==6) c+=sill*amber*(.132+.124*metal);
                if(_Finish==2) c*=.61;
                if(_Finish==2 && p.y>8.81) c*=.51+.33*weather;
                if(_Finish==1 && p.y<8.73) c*=.52;
                return half4(GardenAir(c,p),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
