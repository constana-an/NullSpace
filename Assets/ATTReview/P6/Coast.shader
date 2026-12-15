Shader "ATT/Archipelago/Limewash" {
 Properties {
  _Pigment("Albedo",Color)=(1,1,1,1)
  _Grain("Aggregate",2D)="white"{}
  _Kind("Surface",Float)=0
 }
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
 Pass {
 Cull Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_Grain);SAMPLER(sampler_Grain);
 float4 _Pigment;float _Kind,_Day6,_Time6,_Vault6;
 struct V{float4 pos:SV_POSITION;float3 w:TEXCOORD0;float3 n:TEXCOORD1;float3 c:TEXCOORD2;};
 V vert(float3 v:POSITION,float4 c:COLOR,float3 n:NORMAL){
   V o;
   if(_Kind==1)v.z+=max(0,-v.y)*.054*sin(_Time6*2.6+v.x*4+v.y*1.8);
   o.w=TransformObjectToWorld(v);o.pos=TransformWorldToHClip(o.w);
   o.n=TransformObjectToWorldNormal(n);
   o.c=_Kind==2?_Pigment.rgb:pow(max(.001,c.rgb),2.12);
   return o;
 }
 float noise(float2 p){return SAMPLE_TEXTURE2D(_Grain,sampler_Grain,p/256).x-.5;}
 float glow(float2 q){
  float t=_Time6;
  q+=.08*sin(5*q.yx+t);
  return exp(-7*abs(sin(4*q.x+6*q.y+t)+cos(7*q.x-5*q.y-.64*t)+.36*sin(12*q.y+.8*t)));
 }
 half4 frag(V i):SV_Target{
   float day=_Kind==3?.09:_Day6;
   float3 n=normalize(i.n),w=i.w;
   float2 g=float2(w.x+.71*w.z,w.y+.46*w.z+.063*w.x);
   float rough=.083*noise(g*113)+.11*noise(g*21)+.089*noise(g*4.2)+.13*noise(g*.831);
   float3 L=normalize(float3(-.69,.25+day*.69,-.64));
   float sun=saturate(dot(n,L));
   float3 pigment=i.c;
   if(_Kind==2&&pigment.b>.59)pigment*=float3(.914,.881,.773);
   float3 shade=lerp(float3(.115,.102,.239),float3(.286,.418,.535),day);
   float3 light=lerp(float3(.788,.295,.18),float3(1.136,.914,.66),day);
   float3 rgb=pigment*(shade*(.81+.21*n.y)+light*sun)*(1+rough);
   float minDist=distance(w,_WorldSpaceCameraPos);
   float salt=1-smoothstep(-.1,.25,w.y-(w.x< -64?12:6)+rough*.91);
   if(_Kind==4 || _Vault6>.2){
     float c=glow(g*.82);
     float wall=saturate(.73+.45*noise(g*.26));
     rgb=rgb*(.45+.25*wall)+(.129+c)*pigment*float3(.133,.493,.481);
     if(_Kind==4)rgb=lerp(rgb,float3(.007,.197,.213),.32);
   }
   if(_Kind==5)rgb*=1-.39*salt;
   if(_Kind==6)rgb=lerp(rgb,float3(1,.68,.235),.62);
   if(_Kind!=2 && pigment.r>.94&&pigment.g>.43&&pigment.g<.58&&pigment.b<.1){
     rgb=lerp(rgb,float3(1,.63,.205)*(.91+.14*noise(floor(w.xz))),.95-.72*day);
   }
   if(_Kind==2 && abs(n.y)>.81 && minDist<52 && pigment.g>.38){
     float row=floor(w.z*1.44);
     float2 uv=abs(frac(float2(w.x*.93+.5*fmod(row,2),w.z*1.44))-.5);
     rgb*=1-.28*smoothstep(.48,.498,max(uv.x,uv.y));
   }
   if(day<.18 || _Kind==3){
     float lum=(pigment.r>.93&&pigment.g>.394&&pigment.g<.61&&pigment.b<.15)?1:0;
     float a=step(.8,abs(n.y));
     rgb=lerp(rgb*(.44+.18*a)+float3(.01,.021,.053),float3(1,.59,.135),lum);
   }
   float3 air=lerp(float3(.671,.294,.317),float3(.664,.839,.948),day);
   if(_Vault6>.2)air=float3(.032,.219,.257);
   float cap=_Kind==7?.24:.78;
   if(_Kind==7&&minDist>155&&pigment.r>pigment.g*2.5)rgb=float3(.76,.038,.011);
   return half4(lerp(rgb,air,min(cap,1-exp(-max(0,minDist-12)*(.004+.011*_Vault6)))),1);
 }
 ENDHLSL
 }
 }
}
