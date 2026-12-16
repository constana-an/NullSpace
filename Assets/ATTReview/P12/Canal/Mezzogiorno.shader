Shader "ATT/Canal/Mezzogiorno" {
 Properties {
    _Grain("Plaster",2D)="gray"{}
    _Visibility("Ambient, sun and window",2D)="white"{}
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
 TEXTURE2D(_Grain);SAMPLER(sampler_Grain);
 TEXTURE2D(_Visibility);SAMPLER(sampler_Visibility);
 float _ATTSecond,_ATTTurn,_NoonAdapt;
 struct Data{
    float4 pos:SV_POSITION;
    float3 p:TEXCOORD0;
    float3 n:TEXCOORD1;
    float3 atlas:TEXCOORD2;
    half3 pigment:TEXCOORD3;
 };
 Data vert(float3 p:POSITION,float3 normal:NORMAL,float4 color:COLOR,float2 uv:TEXCOORD0){
    Data o;
    o.pos=TransformObjectToHClip(p);o.p=p;o.n=normal;
    o.atlas=float3(uv,round(color.a*255));o.pigment=pow(max(color.rgb,.002),2.2);
    return o;
 }
 float grain(float2 q){return SAMPLE_TEXTURE2D(_Grain,sampler_Grain,q/256).r-.5;}
 float stripe(float q,float width){float aa=max(.0001,fwidth(q)*.6);return 1-smoothstep(width-aa,width+aa,abs(q));}
 float3 faience(float2 q,float wear){
    float2 a=frac(q)-.5;
    float2 b=abs(a);
    float edge=max(b.x,b.y);
    float r=length(a);
    float2 u=float2(abs(a.x+a.y),abs(a.x-a.y))*.7071;
    float leaf=length(float2(4.65*(max(u.x,u.y)-.249),13*min(u.x,u.y)));
    float3 ochre=float3(.73,.34,.097),bone=float3(.84,.705,.478),blue=float3(.021,.11,.16);
    float3 c=lerp(bone,blue,smoothstep(.398,.423,b.x+b.y));
    c=lerp(c,bone,1-smoothstep(.81,1.02,leaf));
    c=lerp(c,ochre,stripe(r-.16,.02)+stripe(edge-.454,.011));
    c=lerp(c,blue,1-smoothstep(.116,.133,r));
    c=lerp(c,ochre,1-smoothstep(.043,.058,r));
    return lerp(c,bone,.21+.25*wear);
 }
 float3 printView(float2 q,float offset){
    float3 ink=float3(.022,.113,.147),paper=float3(.92,.756,.51);
    float2 a=q;a.x+=offset*.12;
    float3 c=lerp(float3(.059,.305,.355),paper,saturate(1.08-1.36*q.y));
    c=lerp(c,float3(.89,.357,.106),1-smoothstep(.125,.129,length(a-float2(.154,.18))));
    if(q.y<-.098)c=lerp(ink,float3(.046,.44,.42),.48+.32*sin(91*q.y+6*q.x));
    float h=q.y+.14;
    if(h>0&&h<.427&&abs(a.x+.097)<.084-.083*h)c=frac(h*10)<.45?paper:float3(.63,.12,.036);
    if(abs(a.x+.097)<.085&&abs(h-.43)<.032)c=ink;
    if(abs(a.x+.097)<.063&&abs(h-.47)<.068-abs(a.x+.097)*.94)c=ink;
    if(q.y<-.1+.058*cos(q.x*8)&&q.y>-.219+.106*sin(q.x*5))c=ink;
    if(max(abs(q.x),abs(q.y))>.435)c=paper;
    return c;
 }
 half4 frag(Data i):SV_Target{
    float3 p=i.p,n=normalize(i.n),v=normalize(TransformWorldToObject(_WorldSpaceCameraPos)-p);
    int k=(int)round(i.atlas.z);
    float3 shade=SAMPLE_TEXTURE2D_LOD(_Visibility,sampler_Visibility,i.atlas.xy,0).rgb;
    float2 uv=float2(p.x+p.z*.68,p.y+p.z-.22*p.x);
    float a=grain(uv*5.1),b=grain(uv*49),g=grain(uv*213);
    float3 c=i.pigment;
    float gloss=.038;
    if(p.z>4){
        float3 sunlit=float3(.94,.798,.604)*saturate(dot(n,normalize(float3(-.47,.81,-.4))));
        float3 outside=c*(float3(.321,.409,.541)+sunlit)*(.46+.54*shade.r)*(.93+.2*b+.19*g);
        if(k==6)outside=float3(2.6,1.65,.58);
        return half4(lerp(outside,float3(.52,.733,.831),saturate(.013*p.z)),1);
    }
    if(k==2){
        float2 q=(p.xz+float2(.275,.032))/.404;
        float2 cell=abs(frac(q)-.5);
        float edge=max(cell.x,cell.y);
        float2 margin=abs(p.xz-float2(-2.49,-1.82));
        float rim=max(margin.x/1.61,margin.y/1.205);
        float inset=1-smoothstep(.96,1.03,rim);
        c=lerp(c,faience(q,a),.75*inset);
        if(rim>1.03)c=lerp(c,float3(.039,.184,.179),smoothstep(.828,.89,cell.x+cell.y));
        c*=.93+.22*grain(floor(q)+.5)-.31*smoothstep(.463,.49,edge+.014*g);
        c=lerp(c,float3(.147,.102,.073),smoothstep(.484,.497,edge+.006*b));
        n=normalize(n+float3(b,0,g)*.095);
        gloss=.093;
    }
    if(k==3)c*=1+.57*grain(float2((p.x+p.z)*94,p.y*5)+1.2*a)+.17*b;
    if(k==4)gloss=.82;
    if(k==5||k==15){
        gloss=.24;
        float2 st=p.xz-float2(-2.49,-1.82);
        float radius=length(st);
        if(k==15)clip(.775-radius);
        if(k==15){
            float3 sea=float3(.009,.161,.187);
            float vein=grain(st*float2(4,18)+a*.81);
            c*=.85+.23*vein+.13*grain(st*18+vein);
            c+=float3(.06,.097,.104)*stripe(radius-.592,.002);
            c=lerp(c,sea,stripe(radius-.638,.005)+stripe(radius-.751,.012));
            if(radius>.65&&radius<.739){
                float2 f=normalize(st);
                for(int j=0;j<5;j++)f=float2(f.x*f.x-f.y*f.y,2*f.x*f.y);
                float t=(radius-.693)*24;
                c=lerp(sea,c,smoothstep(.55,.78,abs(t+.55*f.x)));
                c=lerp(c,float3(.82,.404,.092),1-smoothstep(.31,.46,length(float2(f.y,t))));
            }
        }
        float2 cup=p.xz-float2(-2.25,-1.95);
        if(length(cup)<.095&&p.y>.903&&p.y<.958){
            float2 f=normalize(cup);
            for(int j=0;j<3;j++)f=float2(f.x*f.x-f.y*f.y,2*f.x*f.y);
            c=lerp(c,float3(.014,.216,.22),1-smoothstep(.73,.93,length(float2(f.x,(p.y-.932)*44))));
        }
    }
    if(k==7){
        float2 weave=sin(p.xz*413);
        c*=.74+.21*weave.x*weave.y;
    }
    if(k==8)c*=1.21+.36*b;
    if(k==10){
        float2 q=(p.xz-float2(-2.25,-1.95))*12.55;
        float r=length(q),crema=smoothstep(.58,.93,r+.16*b+.16*a);
        c=lerp(float3(.068,.013,.003),float3(.665,.246,.049),crema)*(.92+.45*g);
        float ripple=sin(22*r+1.3*a+1.15*_ATTSecond);
        n=normalize(n+float3(q.x,0,q.y)*(.033*ripple+.33*smoothstep(.87,1,r)));
        gloss=.6;
    }
    if(k==11&&n.y>.9&&p.x< -2.734)c=printView((p.xz-float2(-2.799,-2.101))*float2(5.51,4.23),0);
    if(k>=12&&k<=14)c=printView((p.xy-float2(-4.41+1.78*(k-12),1.977))*float2(.987,.719),k-13);
    float3 l=normalize(float3(-.274,.868,1));
    float3 sun=float3(1,.798,.49);
    float ao=.19+.81*shade.r;
    float3 win=normalize(float3(-2.65,2.1,-.22)-p);
    float3 light=float3(.162,.124,.105)+float3(.047,.103,.142)*(.5+.5*n.y);
    light+=float3(.206,.405,.522)*shade.b*saturate(dot(win,n));
    float3 lamp=float3(-2.73,1.96,-2.87)-p;
    light+=float3(.61,.289,.085)*saturate(dot(normalize(lamp),n))/(.48+dot(lamp,lamp));
    float3 r=reflect(-v,n);
    float3 w=p+r*(-.22-p.z)/max(.001,r.z);
    float windowLight=step(.01,r.z)*(1-smoothstep(.89,1,max(abs(w.x+2.65),abs(w.y-2)*.91)));
    float3 projected=p+float3(-.274,.868,1)*(-p.z-.22);
    // The folded shutter throws narrow softer bands onto the far edge of the table.
    float slats=smoothstep(.18,.78,abs(projected.x+2.61))*smoothstep(.33,.63,.5+.5*cos(projected.y*51));
    float direct=shade.g*(1-.6*slats);
    float3 color=c*(ao*light+sun*(1.07*direct))*(1+.06*a+.1*b+.095*g);
    float3 sky=lerp(float3(.081,.212,.226),float3(.92,.898,.743),smoothstep(1.39,1.68,w.y));
    color+=gloss*(sky*windowLight*(.24+.76*pow(1-abs(dot(v,n)),3))*shade.b+
            sun*pow(saturate(dot(l,r)),49)*shade.g*2.6);
    if(k==4)color+=c*(.22+.77*abs(r.y))*ao;
    if(k==10)color*=float3(.53,.366,.24);
    if(k==15)color*=float3(1.014,1.09,1.14);
    color=color/(1+.31*color);
    // Blue fill at the foot of the water wall, warm spill from the window.
    float fill=exp(-.47*dot(p.xz,p.xz));
    color+=c*float3(.029,.18,.194)*fill;
    if(k==2){
        // Project the moving surface onto the dry tile, bounded by both jambs.
        float2 st=p.xz;
        float dist=max(0,-st.y-.22);
        float pool=(1-smoothstep(1.06,1.12+.039*dist,abs(st.x+.176*st.y)))*
                   (1-smoothstep(2.39,2.74,dist))*(1-smoothstep(.09,.82,_ATTTurn));
        float2 q=st*float2(7,10);
        float t=_ATTSecond*.59;
        q+=.65*sin(q.yx+float2(t,-t))+.38*sin(1.39*q.xy+t);
        float caustic=exp(-14*abs(sin(q.x+.5*t)+.63*cos(q.y-t)));
        float caustic2=exp(-11*abs(sin(q.y+.38*t)+.59*cos(q.x+t)));
        color+=pool*(c*float3(.29,.49,.52)+float3(.069,.17,.172)*(caustic+caustic2)*exp(-.64*dist));
        color*=.65+.35*smoothstep(0,.44,dist);
    }
    color*=.85+.15*smoothstep(.015,.46,p.y)+.16*shade.b+.18*_NoonAdapt;
    if(k==6)color=float3(2.8,1.5,.56);
    return half4(color,1);
 }
 ENDHLSL
 }
 }
}
