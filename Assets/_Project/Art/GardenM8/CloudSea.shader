Shader "NullSpace/C8/M8/CloudSea" {
Properties { _Mode("Surface",Float)=0 }
SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
 Pass {
  HLSLPROGRAM
  #pragma vertex Vert
  #pragma fragment Frag
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  CBUFFER_START(UnityPerMaterial)
  float _Mode;
  CBUFFER_END
  struct Out {float4 clip:SV_POSITION; float3 p:TEXCOORD0; float3 n:TEXCOORD1;};
  Out Vert(float3 pos:POSITION,float3 n:NORMAL){
    Out o;o.clip=TransformObjectToHClip(pos);o.p=TransformObjectToWorld(pos);o.n=TransformObjectToWorldNormal(n);return o;
  }
  float Hash(float2 p){
    float3 v=frac(p.xyx*float3(.137,.117,.183));v+=dot(v,v.yzx+19.19);
    return frac((v.x+v.z)*v.y);
  }
  float Noise(float2 p) {
    float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);
    return lerp(lerp(Hash(i),Hash(i+float2(1,0)),f.x),
                lerp(Hash(i+float2(0,1)),Hash(i+1),f.x),f.y);
  }
  float Mist(float2 p) {
    float val=0,amp=.53;
    for(int j=0;j<5;j++){val+=Noise(p)*amp;p=mul(float2x2(1.67,-1.09,1.09,1.67),p)+.65;amp*=.49;}
    return val;
  }
  float4 Frag(Out i):SV_Target{
    float3 p=i.p;
    float d=distance(p,_WorldSpaceCameraPos);
    float2 q=(p.xz-float2(.36*_Time.y,0))*float2(.065,.148);
    float mist=Mist(q);
    float3 white=float3(.854,.868,.797);
    float3 sky=float3(.904,.852,.734);
    float3 cloud=lerp(float3(.258,.382,.461),white,smoothstep(.274,.642,mist));
    cloud+=float3(.128,.089,.043)*smoothstep(.53,.78,mist);
    if(_Mode<.5)return float4(lerp(cloud,sky,smoothstep(60,155,d)),1);
    float3 n=normalize(i.n);
    float streak=Mist(float2(.37*(p.x+p.z),p.y*.081));
    float sun=saturate(dot(n,normalize(float3(-.75,.63,-.27))));
    float3 col=lerp(float3(.019,.095,.117),float3(.282,.334,.201),sun)*(.36+1.09*streak);
    col+=float3(.162,.165,.081)*smoothstep(.605,.801,streak)*sun;
    col+=float3(.12,.182,.021)*smoothstep(.61,.77,Mist(p.xz*.187))*(.35+sun);
    col+=smoothstep(.26,.82,n.y)*float3(.023,.066,.001);
    float2 face=float2((p.x+p.z)*.929,p.y*.228+.091*p.x);
    float brush=Mist(face+.63*streak);
    float stone=Mist(float2((p.x-p.z)*1.29+p.y*.33,p.y*.55)+brush*.61);
    float seam=abs(.524-stone+.08*sin(p.y*3.8+.57*p.z));
    float ledge=smoothstep(.57,.765,stone+.19*n.y+.072*brush);
    float ridges=smoothstep(.21,.69,streak+brush*.24-.11);
    col+=float3(.193,.214,.156)*ridges*(.42+sun);
    col*=.46+.85*brush+.50*(stone-.48)-.24*(1-smoothstep(.002,.04,seam));
    col=lerp(col,float3(.022,.104,.068)+float3(.13,.18,.04)*sun,.54*ledge);
    col+=float3(.074,.099,.026)*smoothstep(.58,.76,brush+.18*n.y);
    float band=smoothstep(.28,.64,Mist(float2((p.x+p.z)*.348,p.y*.155)+.13*q));
    float haze=saturate(1-smoothstep(-3,10,p.y+4.6*mist)+.36*band*(1-smoothstep(6,19,p.y)));
    col=lerp(col,cloud,haze);
    return float4(lerp(col,sky,1-exp(-max(d-6,0)*.0064)),1);
  }
  ENDHLSL
 }
}
}
