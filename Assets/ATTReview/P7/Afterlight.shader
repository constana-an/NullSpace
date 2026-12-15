Shader "ATT/Afterlight" {
 Properties { _Kind("Surface",Float)=0 _Grain("Noise",2D)="gray"{} }
 SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
 Pass {
 Cull Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_Grain);SAMPLER(sampler_Grain);
 TEXTURE2D(_Glass7);SAMPLER(sampler_Glass7);
 TEXTURE2D(_Noon7);SAMPLER(sampler_Noon7);
 float _Kind,_Time6,_Day6,_Water7,_Cut7,_Ebb7;
 struct V{float4 pos:SV_POSITION;float3 w:TEXCOORD0;float3 n:TEXCOORD1;float3 color:TEXCOORD2;float4 screen:TEXCOORD3;float2 uv:TEXCOORD4;};
 V vert(float3 p:POSITION,float4 c:COLOR,float3 normal:NORMAL,float2 uv:TEXCOORD0){
    V o;
    if(_Kind==6)p.z+=max(0,-p.y)*.052*sin(p.x*5.6+_Time6*1.48);
    o.w=TransformObjectToWorld(p);o.pos=TransformWorldToHClip(o.w);
    o.n=TransformObjectToWorldNormal(normal);o.color=pow(max(.0003,c.rgb),2.12);
    o.screen=ComputeScreenPos(o.pos);o.uv=uv;return o;
 }
 float noise(float2 p){return SAMPLE_TEXTURE2D(_Grain,sampler_Grain,p/256).x;}
 float fb(float2 p){return .52*noise(p)+.27*noise(2.07*p)+.14*noise(4.17*p)+.07*noise(8.14*p);}
 float3 dome(float3 d){
    float t=_Time6;
    float h=saturate(d.y*2.68);
    float3 sun=normalize(float3(-.82,.086-.048*_Ebb7,-.57));
    float a=saturate(dot(d,sun));
    float3 c=lerp(float3(1,.432,.313),float3(.155,.099,.403),sqrt(h));
    c=lerp(c,float3(.963,.194,.332),.55*exp(-abs(h-.331)*5));
    float2 q=float2(dot(d,float3(-.52,0,.86))*11.8+.013*t,d.y*92+3*d.x);
    float g=fb(q+fb(q*.42)*2);
    float cloud=smoothstep(.44,.68,g)*smoothstep(.003,.082,d.y);
    c=lerp(c,lerp(float3(1.54,.497,.328),float3(.185,.074,.246),smoothstep(.46,.68,g)),cloud*.83);
    c+=float3(1,.412,.113)*(.48*pow(a,10)+.84*pow(a,186)+.4*pow(a,922));
    c+=float3(2.5,2.2,1.34)*smoothstep(.99974,.99981,a);
    return c;
 }
 half4 frag(V i):SV_Target{
    float3 w=i.w,d=normalize(w-_WorldSpaceCameraPos);
    if(_Kind==3)return half4(dome(d),1);
    if(_Kind==4)return half4(SAMPLE_TEXTURE2D(_Noon7,sampler_Noon7,i.uv).rgb,1);
    clip(w.y-_Cut7);
    float dist=distance(w,_WorldSpaceCameraPos);
    float3 n=normalize(i.n);
    float2 p=float2(dot(w.xz,float2(-.5164,.8564)),dot(w.xz,float2(-.8564,-.5164)))+float2(64,242);
    float3 fog=float3(.582,.193,.272);
    float haze=1-exp(-dist*.00174);
    float t=_Time6;
    if(_Kind==1||_Kind==2){
       bool cobbles=_Kind==1;
       float2 j=p*float2(1.14,1.87);
       j.x+=frac(floor(j.y)*.619);
       float2 edge=abs(frac(j)-.5);
       float bevel=smoothstep(.413,.5,max(edge.x,edge.y))*(1-smoothstep(9,29,dist));
       float grain=fb(p*2.91);
       float2 rip=float2(noise(p*float2(1.3,6)+t*.183),noise(p*float2(.54,2.81)-t*.161))-.5;
       float3 v=reflect(d,float3(0,1,0));
       v.xz+=rip*.034;v.y+=rip.y*.123;
       float2 uv=i.screen.xy/i.screen.w+rip*(cobbles?.018:.039);
       float4 r=SAMPLE_TEXTURE2D(_Glass7,sampler_Glass7,saturate(uv));
       float3 sky=dome(normalize(v));
       float3 wet=lerp(sky,r.rgb,r.a);
       float sun=pow(saturate(dot(normalize(v.xz),normalize(float2(-.82,-.57)))),96);
       float sparkle=pow(saturate(rip.y*1.8+.35),5)*sun;
       float3 c=wet*(cobbles?.71:.62)+float3(.022,.042,.069)+float3(1,.49,.172)*sparkle;
       if(cobbles){
         float3 rock=float3(.39,.238,.217)*(.45+.48*noise(floor(j)*17)+grain*.65-bevel*.43);
         rock*=.49+.59*(1-smoothstep(1.5,7,abs(p.x-0.1)));
         float pool=smoothstep(.44,.58,fb(p*float2(.543,.932))+.137*(grain-.5)-bevel*.208);
         c=lerp(rock*(.84+.25*noise(p*84)),c,pool*.78+.146);
       }else{
         c=lerp(c,float3(.008,.092,.166),saturate(.49+.63*abs(d.y)));
         c+=float3(.79,.323,.177)*.25*sun*(.76+rip.x);
       }
       return half4(lerp(c,fog,haze*.41),1);
    }
    if(_Kind==5)return half4(3.1,1.58,.49,1);
    float2 uv=float2(p.x+p.y*.91,w.y+.214*p.x);
    float grit=fb(uv*6.4);
    float fine=noise(uv*92);
    float blot=fb(uv*.86);
    float streak=fb(float2(uv.x*12,w.y*.79));
    float runoff=smoothstep(.1,.49,blot)*(.29+.46*streak);
    float sun=saturate(dot(n,normalize(float3(-.49,.48,-.74))));
    float3 light=lerp(float3(.292,.201,.324),float3(1.36,.658,.398),sun);
    float3 pigment=i.color;
    float stain=1-smoothstep(-28.9,-23.7,w.y+1.75*runoff);
    float gray=smoothstep(.45,.71,blot+.13*(streak-.5));
    float3 c=pigment*light*(.712+.49*grit+.17*fine-.24*gray);
    c*=1-.4*stain-.184*runoff;
    c*=.78+.22*smoothstep(-29,-20,w.y);
    float salt=abs(w.y+22.4+blot*.31);
    c+=float3(.13,.084,.074)*exp(-salt*3)*grit;
    if(_Kind==7||_Kind==0)c*=1+.41*grit-.21;
    c=lerp(c,c*float3(.23,.375,.39),stain*gray);
    c+=.074*pigment*float3(.334,.429,.74);
    if(w.y<_Water7+.59+grit*.61)c*=.68;
    if(_Kind==7)c=c*1.44+.027;
    if(_Kind==8)c*=.43;
    return half4(lerp(c,fog,min(.53,haze)),1);
 }
 ENDHLSL
 }
 }
}
