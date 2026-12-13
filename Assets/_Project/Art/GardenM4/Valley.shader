Shader "NullSpace/C8/Valley" {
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
  float4 Frag(Out i):SV_Target {
    float3 p=i.p;float3 n=normalize(i.n);
    float3 a=abs(n);a/=dot(a,float3(1,1,1));
    float3 grain=SAMPLE_TEXTURE2D(_Rock,sampler_Rock,p.xy*float2(.23,.085)).rgb*a.z+
      SAMPLE_TEXTURE2D(_Rock,sampler_Rock,p.zy*float2(.23,.085)).rgb*a.x+
      SAMPLE_TEXTURE2D(_Rock,sampler_Rock,p.xz*.186).rgb*a.y;
    float light=saturate(dot(n,normalize(float3(.85,.62,-.32))));
    float3 c=lerp(float3(.019,.073,.082),float3(.24,.358,.299),light);
    c*=clamp(.43+grain*1.34,.52,1.5);
    c+=smoothstep(.52,.87,n.y)*float3(.077,.126,.009);
    float3 fog=float3(.76,.827,.735);
    float haze=1-exp(-.015*max(0,length(_WorldSpaceCameraPos-p)-8));
    float air=saturate(.32+.25*sin(p.x*.4+p.z*.16)+.097*sin(p.z*1.4))*exp(-.12*abs(p.y+3.1));
    if(_Mode>.5){
      float striation=sin(p.x*21+p.z*6+sin(2*p.y+_Time.y*5))*.042+sin(3*p.y+_Time.y*7+p.x*8)*.058;
      c=_Mode>1.5 ? lerp(float3(.42,.595,.65),fog,saturate(.34+n.y*.57)) : float3(.36,.72,.732)+striation;
      if(_Mode>1.5 && p.y> -6.2)c+=striation;
    }
    float mist=saturate(haze+air+.7*(1-smoothstep(-10,-1,p.y)));
    return float4(lerp(c,fog,mist),1);
  }
  ENDHLSL
 }
}
}
