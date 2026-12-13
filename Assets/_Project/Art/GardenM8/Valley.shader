Shader "NullSpace/C8/M8/Valley" {
Properties { _Rock("Limestone",2D)="white" {} _Mode("Surface",Float)=0 }
SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
 Pass {
  HLSLPROGRAM
  #pragma vertex Vert
  #pragma fragment Frag
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  TEXTURE2D(_Rock);SAMPLER(sampler_Rock);
  CBUFFER_START(UnityPerMaterial)
    float _Mode;
  CBUFFER_END
  struct Out {float4 clip:SV_POSITION;float3 p:TEXCOORD0;float3 n:TEXCOORD1;};
  Out Vert(float3 pos:POSITION,float3 norm:NORMAL){
    Out o;o.clip=TransformObjectToHClip(pos);o.p=TransformObjectToWorld(pos);o.n=TransformObjectToWorldNormal(norm);return o;
  }

 float hashP(float2 p){
    float3 k=frac(p.xyx*float3(.137,.166,.193));
    k+=dot(k,k.yzx+17.71);return frac((k.x+k.z)*k.y);
 }
 float wash(float2 p) {
    float2 a=floor(p),b=frac(p);b=b*b*(3-2*b);
    return lerp(lerp(hashP(a),hashP(a+float2(1,0)),b.x),
         lerp(hashP(a+float2(0,1)),hashP(a+1),b.x),b.y);
 }
 float pigment(float2 p){
    float v=0,amp=.517;
    for(int k=0;k<5;k++){
        v+=amp*wash(p);amp*=.506;
        p=mul(float2x2(1.83,.62,-.62,1.83),p)+.89;
    }
    return v;
 }
  float4 Frag(Out i):SV_Target {
    float3 p=i.p;float3 n=normalize(i.n);
    float3 a=abs(n);a/=dot(a,float3(1,1,1));
    float3 grain=SAMPLE_TEXTURE2D(_Rock,sampler_Rock,p.xy*float2(.23,.085)).rgb*a.z+
      SAMPLE_TEXTURE2D(_Rock,sampler_Rock,p.zy*float2(.23,.085)).rgb*a.x+
      SAMPLE_TEXTURE2D(_Rock,sampler_Rock,p.xz*.186).rgb*a.y;
    float light=saturate(dot(n,normalize(float3(.85,.62,-.32))));
    float3 c=lerp(float3(.011,.051,.064),float3(.297,.357,.241),light);
    float3 ridges=SAMPLE_TEXTURE2D(_Rock,sampler_Rock,float2((p.x+p.z)*.29,p.y*.057)).rgb;
    c*=clamp(.14+grain*1.12+ridges*.99,.31,1.62);
    float moss=smoothstep(.296,.42,ridges.g+.118*n.y+.042*sin(p.y));
    c+=float3(.112,.158,.009)*moss;
    c+=float3(.24,.175,.08)*pow(light,5)*smoothstep(.16,.36,grain.r);
    c+=smoothstep(.52,.87,n.y)*float3(.077,.126,.009);
    float3 fog=float3(.884,.869,.711);
    float haze=1-exp(-.0074*max(0,length(_WorldSpaceCameraPos-p)-8));
    float air=saturate(.32+.25*sin(p.x*.4+p.z*.16)+.097*sin(p.z*1.4))*exp(-.12*abs(p.y+3.1));
    if(_Mode>.5){
      float striation=sin(p.x*21+p.z*6+sin(2*p.y+_Time.y*5))*.042+sin(3*p.y+_Time.y*7+p.x*8)*.058;
      c=_Mode>1.5 ? lerp(float3(.42,.595,.65),fog,saturate(.34+n.y*.57)) : lerp(float3(.33,.614,.628),float3(.879,.902,.813),.53+.4*sin(p.x*35+p.z*4))+striation;
      if(_Mode>1.5 && p.y> -6.2)c+=striation;
    }
    float2 ink=float2(p.x*1.24+p.z*.92+.19*p.y,p.y*.342);
    float detail=pigment(ink+float2(.94*wash(ink*.83),0));
    float band=pigment(float2((p.x-p.z)*1.13+.12*p.y,p.y*.263+.12*p.x));
    if(_Mode<.5){
      float sun=saturate(.19+.65*dot(n,normalize(float3(-.87,.73,-.31))));
      float form=saturate(sun*.78+.73*(detail-.47));
      float3 rock=lerp(float3(.013,.062,.083),float3(.369,.431,.373),form);
      float veins=smoothstep(.43,.76,detail)*smoothstep(.16,.68,band);
      rock+=float3(.137,.128,.083)*veins;
      float cut=abs(.48-band+.072*sin(ink.y*9+ink.x*.61));
      float stain=pigment(ink*float2(2.7,5.9)+grain.xy);
      rock*=.76+.55*band+.26*(stain-.49)-.25*(1-smoothstep(.007,.041,cut));
      rock+=float3(.074,.087,.039)*smoothstep(.58,.77,stain+.21*n.y);
      float cover=smoothstep(.57,.835,band+.29*n.y+.18*(detail-.5));
      rock=lerp(rock,lerp(float3(.038,.126,.06),float3(.221,.311,.115),sun),cover*.73);
      c=lerp(c,rock,.91);
    }
    float3 brush=lerp(float3(.606,.748,.731),fog,smoothstep(.32,.68,band));
    float veil=exp(-.26*abs(p.y+2.3+band*2.1))*smoothstep(.08,.79,band);
    float mist=saturate(.33*veil+.84*haze+.36*air+.84*(1-smoothstep(-11,-1.5,p.y+detail*2)));
    fog=brush;
    return float4(lerp(c,fog,mist),1);
  }
  ENDHLSL
 }
}
}
