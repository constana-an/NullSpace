Shader "ATT/Meridian" {
 Properties {
   _Role("Surface",Float)=0
   _Salt("Noise",2D)="white"{}
   _Deep("Through the membrane",2D)="black"{}
 }
 SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
 Pass {
 Cull Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_Salt);SAMPLER(sampler_Salt);
 TEXTURE2D(_Deep);SAMPLER(sampler_Deep);
 float _NoonAdapt,_Role,_ATTSecond,_ATTTurn,_ATTLow,_Flow;
 struct Data{float4 pos:SV_POSITION;float3 w:TEXCOORD0;float3 n:TEXCOORD1;float3 c:TEXCOORD2;float4 uv:TEXCOORD3;};
 Data vert(float3 v:POSITION,float3 n:NORMAL,float4 c:COLOR){
   Data o;o.w=TransformObjectToWorld(v);o.pos=TransformWorldToHClip(o.w);
   o.uv=ComputeScreenPos(o.pos);o.n=TransformObjectToWorldNormal(n);o.c=c.rgb;return o;
 }
 float grain(float2 uv){return SAMPLE_TEXTURE2D(_Salt,sampler_Salt,uv/256).r-.5;}
 float2 swell(float2 p){
   float t=_ATTSecond;
   return float2(sin(p.x*6+p.y*3+t)+sin(9*p.y-4*p.x-t*.76),cos(8*p.x-5*p.y+t*.7)+cos(p.y*11+p.x*3-t));
 }
 float lace(float2 p){
   float2 a=swell(p);
   float s=abs(a.x+.56*a.y+.33*sin(15*p.x+10*p.y+a.x));
   return .52*exp(-7*s)+.3*exp(-12*abs(a.y+.3*a.x))+.18*exp(-7*abs(sin(11*p.y+13*p.x)+a.x));
 }
 float pane(float2 xy,float2 halfSize,float blur){
   float2 a=abs(xy)-halfSize;return 1-smoothstep(-blur,blur,max(a.x,a.y));
 }
 float3 shallows(float3 w,float3 v){
   float2 p=w.xz+float2(.04,-.06)*_ATTSecond*_Flow;
   float2 d=swell(p);
   float a=grain(p*3+.6*d)+.55*grain(p*12+d*.4)+.26*grain(p*42);
   float wave=lace(p*.92+d*.025);
   float rip=pow(saturate(1-abs(v.y)+.29*a+.023*d.x),5);
   float3 c=lerp(float3(.008,.43,.36),float3(.008,.143,.235),saturate(.64+a-.6*abs(v.y)));
   c+=wave*float3(.34,.51,.32)*saturate(abs(v.y)*1.85);
   return lerp(c,float3(.46,.779,.94),.66*rip)+float3(1,.93,.73)*pow(saturate(.51+a*.7+.066*d.x),14);
 }
 half4 frag(Data i):SV_Target {
   float3 v=normalize(_WorldSpaceCameraPos-i.w);
   float3 p=float3(4-i.w.z,i.w.y-3.3,i.w.x+198);
   if(_Role>1.5){
     float3 c=shallows(i.w,v);
     if(_Role>2.5){
       // Clip against the aperture at the inner jamb, also at grazing angles.
       if(_WorldSpaceCameraPos.x < -198.19 && _ATTTurn<.999){
          float u=(-198.19-_WorldSpaceCameraPos.x)/max(.0001,i.w.x-_WorldSpaceCameraPos.x);
          float3 cut=lerp(_WorldSpaceCameraPos,i.w,u);
          clip(1.103-abs(cut.z-4));
          clip(1.103-abs(cut.y-4.4));
       }
       float2 q=p.xy;
       float2 offset=swell(q*1.1)*lerp(.0019,.0003,_ATTLow);
       float2 screen=i.uv.xy/i.uv.w;
       float3 sub=SAMPLE_TEXTURE2D(_Deep,sampler_Deep,saturate(screen+offset)).rgb;
       float shore=smoothstep(1.91,2.26,p.y+.036*swell(q).x);
       float2 motes=q*float2(22,14)-float2(.23,.64)*_ATTSecond;
       float2 cell=floor(motes);
       float seed=grain(cell+.5)+.5;
       float2 shift=frac(motes)-.5+.27*sin(seed*float2(34,74)+.7*_ATTSecond);
       float sparkle=exp(-dot(shift,shift)*376)*smoothstep(.57,.92,seed);
       sub=lerp(sub*float3(.73,1.04,1.18),float3(.008,.168,.212),.14);
       sub+=float3(.24,.47,.46)*sparkle;
       float ray=q.x-.39*q.y+.032*sin(q.x*12+_ATTSecond*.5);
       float scatter=pow(.5+.5*sin(ray*8+sin(ray*18)+.4*_ATTSecond),4);
       float shafts=pow(saturate(.47+.53*cos(11*ray+.63*sin(4*ray+_ATTSecond*.45))),8);
       sub+=float3(.21,.57,.54)*shafts*.27*saturate(.23+.42*p.y);
       sub+=float3(.124,.35,.38)*((.022+.26*scatter)*saturate(.24+p.y*.31)+shore*(.15+.93*lace(q*float2(1,4))));
       float2 edge=abs(q-float2(0,1.1));
       sub+=float3(.07,.45,.39)*exp(-49*abs(max(edge.x,edge.y)-1.09));
       c=lerp(sub,c,smoothstep(.24,.78,_ATTTurn));
     }
     return half4(c*(1+.18*_NoonAdapt),1);
   }
   // Replace the angular placeholder trees on the near quay only.
   if(p.z>8&&p.z<10.59&&p.x< -2.21&&p.x> -4.56&&p.y>-.59&&i.c.g>1.14*i.c.r)discard;
   float3 n=normalize(i.n);
   float2 uv=float2(i.w.z+.64*i.w.x,i.w.y+.49*i.w.x-.15*i.w.z);
   float speck=.105*grain(uv*2)+.08*grain(uv*8)+.105*grain(uv*31)+.11*grain(uv*201);
   float3 pigment=pow(max(i.c,.01),2.1);
   float facing=saturate(dot(n,normalize(float3(.61,.69,.355))));
   if(_Role>.5){
     float depth=max(0,p.z);
     float l=lace(uv*1.52);
     float3 clear=(.13+.79*facing+l*1.08+speck)*pigment*float3(.29,.77,.62);
     float fog=saturate(1-exp(-depth*.19));
     return half4(lerp(clear,float3(.001,.112,.139),fog)+float3(.0,.12,.138)*saturate(p.y*.46),1);
   }
   float interior=step(p.z,-.19)*step(-8.1,p.z)*step(abs(p.x+1.2),5.2)*step(p.y,4.4);
   float2 proj=p.xy+p.z*float2(.46,-.92);
   float lit=pane(proj-float2(-2.65,2),float2(.965,1.12),.046)+pane(proj-float2(0,1.1),float2(1.068,1.085),.038);
   float wet=lace(uv*.86+.031*swell(uv));
   float3 day=float3(.443,.512,.593)+1.17*facing*float3(1,.88,.685);
   float rim=pow(saturate(dot(n,normalize(v+float3(.43,.61,.49)))),19);
   float caustic=saturate(1-abs(p.z)*.29)*saturate(.47+.23*p.y);
   float ao=.84+.16*saturate(3*p.y);
   ao*=.68+.32*saturate(-3.4*p.z-.56+abs(n.x));
   float contact=length((p.xz-float2(-2.49,-1.82))*float2(1,1.06));
   if(p.y<.04)ao*=.51+.49*smoothstep(.68,.96,contact);
   float2 shade=p.xz-float2(-1.52,-1.82);
   if(p.y<.042) {
     ao*=1-.52*pane(shade-float2(.19,-.36),float2(.255,.256),.037);
     ao*=1-.45*pane(shade-float2(-.01,-.86),float2(.071,.336),.078);
     ao*=.56+.44*smoothstep(.35,.82,length(p.xz-float2(-2.16,-2.46)));
   }
   if(abs(p.y-.86)<.01){
     ao*=.43+.57*smoothstep(.081,.202,length(p.xz-float2(-2.19,-2.03)));
   }
   if(lit>0 && proj.x< -1.54){
     lit*=1-.64*smoothstep(.5,.76,abs(proj.x+2.65))*(.45+.55*smoothstep(.1,.25,frac(proj.y*9.6)));
   }
   float3 room=ao*(float3(.304,.229,.179)+.094*n.y+.063*n.z+float3(1,.835,.51)*facing*lit*1.54);
   float d=length((p.xy-float2(-2.65,2))*float2(.65,.74));
   float bounce=exp(-.45*d-.62*abs(p.z));
   room+=float3(.057,.212,.25)*bounce+.117*saturate(.4+.6*n.y);
   room+=caustic*(.041+wet*.31)*float3(.59,.98,.95);
   if(interior>.5){
      float weather=grain(uv*1.23)+.52*grain(uv*4.1);
      room*=.96+.136*weather-.26*smoothstep(.49,.86,weather+speck);
      room*=.56+.44*smoothstep(.03,.94,p.y);
      room*=.61+.39*smoothstep(0,.68,abs(p.y-3.54));
   }
   float3 c=pigment*(lerp(day,room,interior)+speck);
   if(pigment.r>pigment.g*1.36){
     float timber=grain(uv*float2(129,6))+.32*grain(uv*float2(345,12));
     c*=1+timber*.22;
     c+=rim*float3(.49,.267,.089);
   }
   float scuff=grain(uv*29)+grain(uv*7)+.68*grain(uv*69);
   c*=1-.19*smoothstep(.4,.69,scuff);
   if(interior>.5 && n.x<-.98 && p.z>-.24){
     float df=length(max(abs(p.xy-float2(0,1.12))-float2(1.24,1.23),0));
     float wf=length(max(abs(p.xy-float2(-2.67,2.03))-float2(1.183,1.243),0));
     c*=.51+.49*smoothstep(.0,.198,min(df,wf)+.019*scuff);
   }
   c+=rim*.05;
   if(p.z>0 && p.z<3 && abs(p.x)<4 && p.y<3.5)
     c*=.63+.37*smoothstep(0,1.3,abs(p.z-1.21));
   if(p.z>0 && p.y<.14 && p.y>-.61 && abs(n.y)<.15)
     c*=lerp(float3(.34,.52,.46),float3(1,1,1),smoothstep(-.22,.04,p.y+speck));
   if(interior>.5){
      float nearWindow=exp(-.6*abs(p.x+2.65)-.46*abs(p.z));
      float softShade=.74+.26*saturate(.48*p.y)+.13*nearWindow;
      c*=softShade*(1+.18*_NoonAdapt);
      c+=nearWindow*float3(.083,.071,.057)*saturate(n.y+.5);
   }
   float haze=1-exp(-max(0,distance(i.w,_WorldSpaceCameraPos)-8)*.008);
   return half4(lerp(c,float3(.47,.74,.87),haze),1);
 }
 ENDHLSL
 }
 }
}
