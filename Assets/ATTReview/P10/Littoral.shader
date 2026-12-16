Shader "ATT/Saltwind/Littoral" {
 Properties { _Grain ("Aggregate",2D)="white"{} }
 SubShader {
 Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
 Pass {
 Cull Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_Grain);SAMPLER(sampler_Grain);
 float _Time6,_Day6,_Vault6,_Cut7,_Water7;
 #include "../P12/Canal/SaltCourse.hlsl"
 struct V {float4 p:SV_POSITION;float3 w:TEXCOORD0;float3 n:TEXCOORD1;half4 tint:TEXCOORD2;float2 uv:TEXCOORD3;float3 local:TEXCOORD4;};
 V vert(float3 v:POSITION,float3 n:NORMAL,half4 c:COLOR,float2 uv:TEXCOORD0){
   V o;o.local=v;o.w=TransformObjectToWorld(v);
   if(uv.x==2)o.w.xz+=float2(.064,.089)*uv.y*sin(1.67*_Time6+2.39*o.w.x+1.71*o.w.z+.75*o.w.y);
   o.p=TransformWorldToHClip(o.w);o.n=TransformObjectToWorldNormal(n);o.tint=c;o.uv=uv;return o;
 }
 half grain(float2 p){return SAMPLE_TEXTURE2D(_Grain,sampler_Grain,p/256).r-.5;}
 half4 frag(V i):SV_Target{
   float3 w=i.w;
   if(_Cut7< -1)clip(w.y-_Cut7);
   float day=_Day6,t=_Time6;
   half3 n=normalize(i.n),v=normalize(_WorldSpaceCameraPos-w);
   half3 L=normalize(half3(-.68,.29+day*.74,-.59));
   half3 base=pow(max(.001,i.tint.rgb),2.18);
   float2 p=w.xy+w.z*float2(.68,.43)+float2(0,w.x*.21);
   half broad=grain(p*.71),fine=grain(p*73.71),chip=grain(p*9.7);
   float tag=floor(i.uv.x+.5);
   half r=1+.22*broad+.155*chip+.135*fine;
   half3 sky=lerp(half3(.257,.196,.36),half3(.35,.51,.68),day);
   half3 sun=lerp(half3(.95,.41,.23),half3(1.12,.91,.65),day);
   half ndl=saturate(dot(n,L)*.88+.12);
   half spec=saturate(dot(n,normalize(L+v)));
   half3 c=base*r*(sky*(.76+.24*n.y)+sun*ndl);
   // Contact shade at the base, sill, balcony and eaves of a limewashed frontage.
   if(tag==0 && abs(n.y)<.25){
      float h=i.local.y;
      half wall=1-smoothstep(.03,.34,abs(i.local.z));
      half eaves=exp(-abs(h-7.95)*4)+exp(-abs(h-4.32)*3.8)+exp(-abs(h-2.97)*6);
      c*=1-wall*(.27*eaves+.23*exp(-abs(h)*1.87));
      c*=1-.108*smoothstep(.205,.48,broad+chip*.45+fine*.27);
   }
   if(tag==1)c+=half3(1,.73,.42)*pow(spec,29)*.49+sky*(.032+.12*pow(1-saturate(dot(v,n)),3));
   if(tag==3)c=lerp(c,half3(1,.55,.164),.9-.38*day);
   if(tag==5)c+=sky*(.08+.34*pow(spec,15));
   float old=w.y< -9?1:0;
   if(old>.5){
      float h=w.y+29+.22*broad+.085*chip;
      c*=1+.21*broad+.17*chip;
      if(tag==0)c*=lerp(half3(.56,.65,.61),half3(1,.91,.9),smoothstep(0,4.9,h+.69*broad));
      float salt=1-smoothstep(.68,1.17,h);
      c=lerp(c,c*half3(.32,.57,.54)+half3(.011,.04,.043),salt*.91);
      c+=half3(.092,.084,.06)*(1-smoothstep(.009,.084,abs(h-1.13)));
      c+=half3(.3,.21,.19)*pow(spec,12)*salt;
      float freeboard=w.y-_Water7+.144*broad+.043*chip;
      float drained=1-smoothstep(.02,2.32,freeboard+.37*grain(float2(p.x*6,p.y*.68)));
      c=lerp(c,c*half3(.35,.56,.66)+sun*.174*pow(spec,28),drained);
      c+=half3(.28,.33,.31)*exp(-abs(freeboard)*12)*(.57+fine);
      c*=1-.17*(1-smoothstep(-20,-8,w.y))*smoothstep(0,.8,abs(n.x)+abs(n.z));
   }
   if(w.y< -18 && tag==0)c=brine(c,w,n,v);
   if(_Vault6>.5 || tag==4){
      float2 q=p+.115*sin(p.yx*3.8+t);
      float a=sin(3*q.x+6*q.y+t)+cos(6.4*q.x-3.4*q.y-.72*t);
      half caustic=exp(-abs(a)*10);
      c=c*half3(.62,.81,.87)+base*half3(.17,.55,.5)*(.18+.85*caustic);
      if(tag==4)c+=half3(.14,.54,.58)*(.39+.44*caustic)+pow(spec,14);
   }
   half3 air=lerp(half3(.64,.28,.335),half3(.68,.84,.95),day);
   if(_Vault6>.5)air=half3(.046,.219,.253);
   float fog=1-exp(-max(0,distance(w,_WorldSpaceCameraPos)-11)*(.0056+.013*_Vault6));
   return half4(lerp(c,air,min(.87,fog)),1);
 }
 ENDHLSL
 }
 }
}
