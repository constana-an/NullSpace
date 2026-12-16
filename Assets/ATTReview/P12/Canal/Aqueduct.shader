Shader "ATT/Canal/Aqueduct" {
 Properties {
  _Grain("Limestone",2D)="gray"{}
  _Visibility("Baked visibility and lamps",2D)="white"{}
 }
 SubShader {
 Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
 Pass {
 Cull Off
 HLSLPROGRAM
 #pragma target 3.5
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "../Riviera/Estuary.hlsl"
 TEXTURE2D(_Grain);SAMPLER(sampler_Grain);
 TEXTURE2D(_Visibility);SAMPLER(sampler_Visibility);
 float _Day6,_Time6,_Cut7;
 #include "SaltCourse.hlsl"
 struct Data {
    float4 pos:SV_POSITION;
    float3 p:TEXCOORD0;
    float3 n:TEXCOORD1;
    float3 uv:TEXCOORD2;
    half3 alb:TEXCOORD3;
 };
 Data vert(float3 p:POSITION,float3 n:NORMAL,half4 col:COLOR,float2 uv:TEXCOORD0){
    Data o;o.p=p;o.n=n;o.pos=TransformObjectToHClip(p);
    o.alb=pow(max(.001,col.rgb),2.2);o.uv=float3(uv,round(col.a*255));return o;
 }
 float grain(float2 p){return SAMPLE_TEXTURE2D(_Grain,sampler_Grain,p/256).r-.5;}
 float3 stream(float3 p,float3 v,float ao,float energy,float t){
    float x=p.x-.926;
    float2 uv=float2(x*6,p.z*2.94-1.64*t);
    float wave=field(uv+field(uv*.41+t*.26));
    float swirl=field(uv*float2(2.3,4.6)-t*2+1.85*wave);
    float shimmer=field(uv*float2(2,9)-t*.59+swirl);
    float3 n=TransformObjectToWorldNormal(normalize(float3(.34*(wave-.5),1,(swirl-.5)*.26+.17*(shimmer-.5))));
    float3 r=reflect(-v,n);
    float fr=pow(1-saturate(dot(v,n)),3);
    float3 sky=lerp(float3(1,.467,.252),float3(.25,.28,.49),smoothstep(0,.66,r.y));
    float3 base=lerp(float3(.009,.082,.117),float3(.016,.274,.269),wave*.75+.31*swirl);
    float edge=smoothstep(.297,.39,abs(x)+.083*(swirl-.4));
    base*=ao*.66+.34;
    float3 c=lerp(base,sky,.074+fr*.72);
    c+=float3(.34,.72,.69)*(.11+.6*edge)*smoothstep(.59,.79,swirl+.144*shimmer);
    c+=float3(1,.57,.22)*(energy*(.62+.92*swirl)+2*pow(saturate(dot(r,shoreSun(_Day6))),78));
    return c;
 }
 half4 frag(Data i):SV_Target{
    int k=(int)round(i.uv.z);
    float3 p=i.p,w=TransformObjectToWorld(p),v=normalize(_WorldSpaceCameraPos-w);
    if(_Cut7 < -1)clip(w.y-_Cut7);
    float3 N=normalize(i.n);
    float4 vis=SAMPLE_TEXTURE2D_LOD(_Visibility,sampler_Visibility,i.uv.xy,0);
    float ao=.097+.903*vis.r*vis.r;
    float energy=vis.g*vis.g*2;
    float2 uv=float2(w.x+.68*w.z+.22*w.y,w.y+.66*w.z-.72*w.x);
    float grit=grain(uv*168),sand=grain(uv*53),vein=grain(uv*11.5);
    float stain=grain(uv*2.27)+.54*grain(uv*5.41)+.31*vein;
    float chip=smoothstep(.305,.521,stain+.53*sand+.35*grit);
    float3 base=i.alb*(1+.25*stain+.19*vein+.24*sand+.34*grit-.32*chip);
    float3 n=normalize(TransformObjectToWorldNormal(N)+float3(grit+.5*vein,sand+.47*grit,sand-grit)*(k==4?.022:.071));
    float3 l=normalize(float3(-.92,.27,-.398));
    float3 light=float3(1,.47,.203);
    float3 sky=float3(.136,.179,.319);
    float3 r=reflect(-v,n);
    float ndv=saturate(dot(n,v)),fr=pow(1-ndv,4);
    float polish=k==2?saturate(.93-abs(p.x+.36)*.74+.33*stain):0;
    float spec=k==2?.048+.37*polish*polish:k==4?.68:k==5?.48:k==11?.34:.041;
    float gloss=k==4?83:k==2?lerp(25,134,polish):54;
    if(k==12){
        float2 st=float2(abs(N.z)>.51?p.x:p.z,p.y)/float2(1.16,.557);
        st.x+=floor(st.y)*.5;
        float2 seam=smoothstep(.457,.499,abs(frac(st)-.5));
        base*=.82+.31*coastHash(floor(st))-.24*max(seam.x,seam.y);
    }
    if(k==11)base*=lerp(.37,1,smoothstep(.066,.131,p.y+.035*stain));
    // Cross-light falls through the gaps between the lantern posts.
    float sun=lerp(.26,1,smoothstep(-3.5,-.26,p.y))*(.56+.44*smoothstep(0,.31,p.y));
    sun*=.52+.48*smoothstep(.24,.81,field(w.xz*.093));
    float3 c=base*ao*(sky*(.67+.41*n.y)+light*(.083+.96*sun*saturate(dot(n,l))));
    c+=ao*spec*(.12+.68*fr)*lerp(float3(.83,.33,.154),sky,smoothstep(.06,.54,r.y));
    c+=light*pow(saturate(dot(r,l)),42)*spec*ao;
    float3 a=normalize(cross(N,abs(N.y)>.9?float3(1,0,0):float3(0,1,0)));
    float2 xy=(vis.ba*255-127)/127;
    float3 li=TransformObjectToWorldDir(a*xy.x+cross(N,a)*xy.y+N*sqrt(saturate(1-dot(xy,xy))));
    float shine=spec*pow(saturate(dot(n,normalize(li+v))),gloss);
    c+=float3(1,.533,.216)*2.86*(base*energy+shine*saturate(energy*3.6))*(.38+.62*ao);
    if(k==15||k==17){
        float crust=1-smoothstep(.012,.057,abs(w.y+3.71+.14*stain));
        float wet=1-smoothstep(-.22,2.7,w.y-_Water7+.27*stain);
        c=lerp(c,c*float3(.52,.711,.778)+.084*sky,wet);
        c+=float3(.16,.131,.08)*crust;
        c+=float3(.12,.093,.052)*pow(saturate(dot(r,l)),27)*(.37+wet);
    }
    if(k==16||k==18){
        float band=.5+.5*cos(32*dot(n,v)+9*dot(n,l));
        float facet=.13+.55*band+.6*fr+.15*dot(r,l);
        float3 glass=k==18?float3(.044,.68,.8):float3(1,.522,.094);
        c=glass*facet+float3(1,.64,.344)*pow(saturate(dot(r,l)),28)*1.13+sky*.12;
    }
    if(k==6)c=float3(4.3,1.94,.53);
    if(k==10)c=stream(p,v,ao,energy,_Time6);
    if(k==13){
        float s=dot(p.yz-float2(.16,.10),float2(.81153,.58430));
        float x=p.x-.92;
        float2 q=float2(x*13,(s-1.03*_Time6)*2.54);
        float tide=field(q*.45);
        float foam=field(q*float2(1.94,1.27)-_Time6*.41+tide*2.67);
        float glint=field(q*float2(3.7,5.99)+foam*2.4);
        float edge=smoothstep(.202,.392,abs(x)+.11*(foam-.32));
        float bubble=smoothstep(.67,.96,foam*.69+glint*.25+.19*edge);
        c=lerp(float3(.011,.094,.13),float3(.085,.48,.53),tide*.52+foam*.42);
        c*=.43+.57*ao;
        c+=float3(.33,.52,.56)*bubble+float3(.77,.52,.31)*pow(saturate(glint),9)*.79;
        c+=float3(.143,.097,.047)*energy*(.48+glint);
    }
    if(k==14)c=float3(2.24,1.087,.296)*(.78+.26*ao+.18*vein);
    if(w.y< -9 && k!=6){
        float2 here=tideStreet(w);
        float variation=tideHash(floor((here+float2(0,2))/float2(23,10.42)));
        if(k==9){
            float f=pow(1-abs(dot(n,v)),3);
            float2 glass=float2(p.x+.18*p.z,p.y);
            float cloud=grain(glass*2+r.xy*1.84);
            float reflection=smoothstep(-.13,.51,r.y+.19*cloud+.052*sin(glass.x*13));
            float3 glazing=lerp(float3(.014,.032,.048),float3(.336,.152,.097),reflection);
            float illuminated=smoothstep(.49,.81,variation)*smoothstep(-.31,.22,cloud);
            glazing+=float3(.66,.21,.039)*illuminated*(.6+.36*cos(23*p.x));
            c=lerp(c,glazing,.46+.43*f);
            c+=float3(.107,.087,.061)*energy;
        }
        if(k==7)c*=.73+.21*abs(dot(n,l));
        if(k==3){
            float wood=grain(float2((p.x+p.z)*122,p.y*4.4)+2*stain);
            c*=1+.39*wood;
        }
        // Door paint follows the moving leaf. The wet edge stays at world sea level.
        if(here.y>382 && abs(here.x)<4.6 && w.y< -26){
            float2 door=float2(p.x+.51*p.z,p.y);
            float curl=grain(door*float2(16,3))+.45*grain(door*float2(58,7));
            float fibers=grain(door*float2(186,5)+curl*2.3);
            if(k==3){
                float chipped=smoothstep(.47,.76,curl+.48*fibers+.33*grit);
                c*=1+.29*fibers+.18*curl;
                c=lerp(c,float3(.235,.115,.051),chipped*.86);
                c+=float3(.113,.062,.04)*pow(saturate(dot(r,l)),29)*(.68+curl);
            }
            if(k==4){
                float oxide=smoothstep(.16,.55,.61*stain+.43*sand+grit*.43);
                c=lerp(c*float3(.87,.71,.62),float3(.025,.083,.061),oxide*.81);
                c+=float3(.58,.364,.12)*pow(saturate(dot(r,normalize(float3(.44,.81,-.36)))),13);
            }
            if(k==8)c+=base*float3(.62,.31,.233);
        }
        if(here.y>130&&here.y<366){
            float wear=saturate(abs(here.x)-4);
            c*=lerp(1,lerp(float3(.76,.89,1),float3(1.19,.934,.78),variation),wear);
            if(k==0||k==1)c*=1-.17*exp(-abs(p.y-3.69)*2);
        }
        c=lerp(c,brine(c,w,n,v),k==4?.28:k==3?.68:1);
    }
    float d=distance(w,_WorldSpaceCameraPos);
    float fog=1-exp(-max(0,d-10)*.0053);
    float3 air=lerp(float3(.40,.295,.414),float3(.892,.426,.281),pow(saturate(dot(-v,shoreSun(_Day6))),8));
    return half4(lerp(c,air,fog),1);
 }
 ENDHLSL
 }
 }
}
