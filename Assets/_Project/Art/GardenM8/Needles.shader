Shader "NullSpace/C8/M8/Needles" {

SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
 Pass {
  HLSLPROGRAM
  #pragma vertex Vert
  #pragma fragment Frag
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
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
    float3 p=i.p,n=normalize(i.n);
    float2 q=float2(p.x+.48*p.z,p.y*1.83-.39*p.x+.33*p.z);
    float clump=pigment(q*3.27);
    float tuft=wash(q*float2(39,17)+clump*6);
    float dist=distance(p,_WorldSpaceCameraPos);
    float fine=lerp(tuft,.5,smoothstep(11,27,dist));
    float sun=saturate(.32+.45*dot(n,normalize(float3(-.81,.93,-.45)))+.28*n.y);
    float light=saturate(sun+.78*(clump-.5)+.37*(fine-.5));
    float3 green=lerp(float3(.009,.039,.039),float3(.069,.181,.082),light);
    green=lerp(green,float3(.289,.389,.119),smoothstep(.65,1,light)*(.55+.42*fine));
    float haze=1-exp(-.009*max(0,dist-8));
    return float4(lerp(green,float3(.713,.804,.729),haze),1);
  }
  ENDHLSL
 }
}
}
