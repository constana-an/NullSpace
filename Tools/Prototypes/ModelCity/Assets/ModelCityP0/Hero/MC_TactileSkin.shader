Shader "NullSpace/ModelCity/TactileSkin" {
 Properties{
  _Color("Surface colour", Color)=(.6,.54,.47,1)
  _Secondary("Unglazed fibre", Color)=(.49,.42,.35,1)
  _Span("World metre relative to the same 1:1 part", Float)=1
  _Surface("Wood 0, ply end 1, metal 2, felt 3, paint 4", Float)=0
  _Metal("Conductor", Range(0,1))=0
  _Gloss("Approximate reflected roughness", Range(0,1))=.32
  _Axis("Direction of longest visible grain", Vector)=(1,0,0,0)
 }
 SubShader {
  Tags {"RenderType"="Opaque"}
  LOD 250
  CGPROGRAM
  #pragma surface surf Standard fullforwardshadows
  #pragma target 3.0
  struct Input {float3 worldPos;};
  half4 _Color,_Secondary;
  float _Span,_Surface,_Metal,_Gloss;
  float4 _Axis;
  float hash(float3 p) {
    p=frac(p*.3183099+.15)*23.17;
    return frac(p.x*p.y*p.z*(p.x+p.y+p.z));
  }
  float n(float3 w) {
    float3 p=floor(w),f=frac(w);f=f*f*(3.-2.*f);
    float a=lerp(lerp(hash(p),hash(p+float3(1,0,0)),f.x),lerp(hash(p+float3(0,1,0)),hash(p+float3(1,1,0)),f.x),f.y);
    float b=lerp(lerp(hash(p+float3(0,0,1)),hash(p+float3(1,0,1)),f.x),lerp(hash(p+float3(0,1,1)),hash(p+1),f.x),f.y);
    return lerp(a,b,f.z);
  }
  void surf(Input IN,inout SurfaceOutputStandard o) {
    float3 w=IN.worldPos*_Span;
    float t=dot(w,normalize(_Axis.xyz));
    float3 cross=w-t*normalize(_Axis.xyz);
    float spine=n(cross*9.1+t*.22);
    float late=n(cross*22.3+t*.53+spine*1.7);
    float blank=n(w*.92);
    float fine=n(w*62.51);
    float blend=0.18*blank+.55*spine+.21*late+.06*fine;
    float roughgrain=n(cross*35.0+t*.32);
    if(_Surface>0.5&&_Surface<1.5){
      float level=abs(frac(w.y*6.8+blank*.013)-.50);
      blend=.37*spine+.29*n(w*6.0)+.23*smoothstep(.30,.49,level)+.08*fine;
    }
    if(_Surface>1.5&&_Surface<2.5) blend=.73*n(cross*47.0+t*.54)+.22*blank+.05*fine;
    if(_Surface>2.5&&_Surface<3.5) blend=.51*n(w*13.17)+.29*blank+.20*fine;
    if(_Surface>3.5) {
      float scuff=smoothstep(.69,.90,n(cross*17.1+t*.89))*smoothstep(.36,.62,blank);
      blend=.25*blank+.38*late+.33*scuff+.04*fine;
    }
    float microFade=1-smoothstep(.006,.14,length(fwidth(w)));
    blend=lerp(.43,blend,microFade*.62+.37);
    o.Albedo=lerp(_Color.rgb,_Secondary.rgb,saturate(blend));
    o.Metallic=_Metal;
    o.Smoothness=saturate(_Gloss+(roughgrain-.5)*.15*microFade);
    o.Occlusion=lerp(.95,1,microFade*spine);
    o.Alpha=1;
  }
  ENDCG
 }
 Fallback "Diffuse"
}
