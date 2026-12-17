Shader "NullSpace/ModelCity/BurnishedModel"
{
 Properties{
  _Color ("Base",Color)=(.7,.65,.56,1)
  _Secondary ("Natural colour variation",Color)=(.61,.54,.45,1)
  _Mode ("Plaster 0; wood 1; paper 2; paint 3; acrylic 4; brass 5",Float)=0
  _Grain ("Variation",Range(0,1))=.42
  _GrainScale ("World-scale compensation",Float)=1
  _Metal ("Metallic",Range(0,1))=0
  _Gloss ("Smoothness",Range(0,1))=.23
  _HandFinish ("Fine natural finish, existing materials use zero",Range(0,1))=0
 }
 SubShader {
  Tags{"RenderType"="Opaque" "Queue"="Geometry"}
  LOD 200
  CGPROGRAM
  #pragma target 3.0
  #pragma surface surf Standard fullforwardshadows
  struct Input {float3 worldPos;};
  fixed4 _Color,_Secondary;
  half _Mode,_Grain,_Metal,_Gloss,_GrainScale,_HandFinish;
  float h(float3 p) { p=frac(p*.3183099+.11);p*=21.;return frac(p.x*p.y*p.z*(p.x+p.y+p.z)); }
  float n(float3 p) {
   float3 i=floor(p),f=frac(p);f=f*f*(3.-2.*f);
   float a=lerp(h(i),h(i+float3(1,0,0)),f.x),b=lerp(h(i+float3(0,1,0)),h(i+float3(1,1,0)),f.x);
   float c=lerp(h(i+float3(0,0,1)),h(i+float3(1,0,1)),f.x),d=lerp(h(i+float3(0,1,1)),h(i+float3(1,1,1)),f.x);
   return lerp(lerp(a,b,f.y),lerp(c,d,f.y),f.z);
  }
  void surf(Input i,inout SurfaceOutputStandard o) {
   float3 P=i.worldPos*_GrainScale;
   float broad=n(P*.91);
   float medium=n(P*4.9);
   float v=saturate(broad*.65+medium*.35);
   if(_Mode>.5&&_Mode<1.5){
     float grain=n(P*float3(.27,15.0,15.0)+n(P*.39)*2.7);
     v=saturate(grain*.71+broad*.29);
   } else if(_Mode>1.5&&_Mode<2.5) {
     float pulp=n(P*float3(2.0,7.1,12.0));
     v=saturate(broad*.53+pulp*.47);
   } else if(_Mode>2.5&&_Mode<3.5) {
     float paint=n(P*float3(.4,5.0,6.8));
     v=saturate(broad*.35+paint*.65);
   } else if(_Mode>3.5){v=saturate(broad*.6+medium*.4);}
   o.Albedo=lerp(_Color.rgb,_Secondary.rgb,v*_Grain);
   if(_HandFinish>0.001){
     float3 longWave=P*((_Mode>.5&&_Mode<1.5)?float3(1.8,13.0,15.0):float3(6.4,7.7,6.1));
     float fibres=n(longWave+(broad-.5)*2.2);
     float flecks=n(P*42.9);
     float band=abs(fibres*.76+flecks*.24-.43);
     float filaments=smoothstep(.012,.155,band);
     float glancingFibre=n(P*float3(3.,8.1,4.9));
     o.Albedo*=lerp(1.0,.94+.085*filaments+.025*glancingFibre,_HandFinish);
     medium=lerp(medium,saturate(filaments*.17+glancingFibre*.83),_HandFinish*.65);
   }
   o.Metallic=_Metal;
   o.Smoothness=saturate(_Gloss+(medium-.5)*.055*_Grain);
   o.Alpha=1;
  }
  ENDCG
 }
 FallBack "Diffuse"
}
