Shader "ATT/Archipelago/Tides" {
 Properties{ _Shelf("Western shore",2D)="black"{} _Mode("Plane",Float)=0 _View("Opposite bank",2D)="black"{} _Amplitude("Wakes",Float)=0}
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-30"}
 Pass {
 Cull Back ZWrite On
 Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma target 3.5
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "../P12/Riviera/Bay.hlsl"
 TEXTURE2D(_View);SAMPLER(sampler_View);
 float _Time6,_Day6,_Mode,_Amplitude;
 struct V{float4 pos:SV_POSITION;float3 w:TEXCOORD0;float3 n:TEXCOORD1;float3 local:TEXCOORD2;float4 uv:TEXCOORD3;};
 V vert(float3 v:POSITION,float3 n:NORMAL){
   V o;o.local=v;o.pos=TransformObjectToHClip(v);o.w=TransformObjectToWorld(v);o.n=TransformObjectToWorldNormal(n);
   o.uv=ComputeScreenPos(o.pos);return o;
 }
 half4 frag(V i):SV_Target{
   float3 v=normalize(_WorldSpaceCameraPos-i.w);
   float3 n=normalize(i.n);
   float up=abs(n.y);float t=_Time6;
   float2 p=up>.5?i.w.xz:float2(i.w.x+i.w.z,i.w.y);
   if(_Mode==3)p=float2(i.local.x,i.local.z*55-t*1.18);
   float2 q=p+float2(.089*cos(3.7*p.y+t),.125*sin(3.3*p.x-t));
   float e=sin(5*q.x+4.7*q.y+.76*t)+sin(6.1*q.y-3.86*q.x-t);
   float f=sin(18*q.x-16*q.y+t)+sin(22*q.y-9*q.x-1.44*t);
   float wave=exp(-6*abs(e+.24*f));
   float crest=pow(saturate(.407+.178*e+.124*f),8);
   float glint=pow(saturate(1-abs(dot(n,v))+.06*f+.039*e),4);
   float3 shallow=lerp(float3(.015,.115,.218),float3(.009,.448,.397),.35+.25*e+.08*f);
   float3 sky=lerp(float3(1,.413,.267),float3(.71,.85,1),_Day6);
   if(_Mode==2){
     float2 uv=i.uv.xy/i.uv.w;
     float2 d=float2(.4*e,.65*e+.35*f);
     float3 reflected=SAMPLE_TEXTURE2D(_View,sampler_View,saturate(uv+d*(.00154+.004*_Amplitude))).rgb;
     return half4(reflected*float3(.92,.94,1)+float3(.002,.033,.061)+sky*.14*crest,1);
   }
   if(_Mode==4){
     float stripe=sin(p.x*1.72+p.y*.61+e*.19+t*.21);
     return half4(lerp(float3(.003,.095,.177),float3(.065,.548,.589),.43+.26*stripe+.14*e)+wave*.36+crest*.46,1);
   }
   if(_Mode==5){
     float dis=distance(_WorldSpaceCameraPos,i.w);
     float fade=1-smoothstep(13,57,dis);
     float2 slow=p*.126;
     float strip=.5+.5*sin(slow.x*2+slow.y*5+sin(slow.y*2-t*.61)+.21*t);
     float sun=pow(saturate(dot(normalize(-v.xz),normalize(float2(-.92,-.398)))),95);
     float3 deep=lerp(float3(.024,.061,.132),float3(.018,.255,.319),_Day6);
     float3 basin=lerp(deep,sky,.055+.315*pow(1-abs(v.y),5));
     basin+=sky*(.047*strip+.33*sun*(.29+.93*strip)+.51*fade*crest);
     float mixBay=coastWeight();
     if(mixBay>0)basin=lerp(basin,bayLight(i.w,v,_Day6,t),mixBay);
     return half4(basin,1);
   }
   float rim=up>.5?0:smoothstep(.474,.499,i.local.y+.002*e);
   float3 c=shallow+float3(.31,.609,.588)*(.25*wave+.09*crest);
   if(up<.5)c*=.44+.68*(i.local.y+.5);
   c=lerp(c,sky,.62*glint)+sky*crest+.68*rim;
   return half4(c,_Mode==1?.59+.192*up+.13*wave+.17*rim:.96);
 }
 ENDHLSL
 }
 }
}
