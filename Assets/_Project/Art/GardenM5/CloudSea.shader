Shader "NullSpace/C8/CloudSea" {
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
    float3 sky=float3(.63,.705,.68);
    float3 cloud=lerp(float3(.33,.495,.491),white,smoothstep(.21,.645,mist));
    cloud+=float3(.128,.089,.043)*smoothstep(.53,.78,mist);
    if(_Mode<.5)return float4(lerp(cloud,sky,smoothstep(60,155,d)),1);
    float3 n=normalize(i.n);
    float streak=Mist(float2(.37*(p.x+p.z),p.y*.081));
    float sun=saturate(dot(n,normalize(float3(-.75,.63,-.27))));
    float3 col=lerp(float3(.044,.133,.158),float3(.396,.402,.287),sun)*(.64+.59*streak);
    col+=smoothstep(.26,.82,n.y)*float3(.023,.066,.001);
    float band=smoothstep(.28,.64,Mist(float2((p.x+p.z)*.079,p.y*.41)+.13*q));
    float haze=saturate(1-smoothstep(-3,10,p.y+2.7*mist)+.36*band*(1-smoothstep(6,19,p.y)));
    col=lerp(col,cloud,haze);
    return float4(lerp(col,sky,1-exp(-max(d-6,0)*.0123)),1);
  }
  ENDHLSL
 }
}
}
