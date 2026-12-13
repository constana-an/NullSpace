Shader "NullSpace/C8/MoonPool" {
Properties { _Night ("Facade", 2D) = "black" {} }
SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
 Pass {
  HLSLPROGRAM
  #pragma vertex Vert
  #pragma fragment Frag
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  TEXTURE2D(_Night); SAMPLER(sampler_Night);
  struct Out {float4 clip:SV_POSITION; float3 ws:TEXCOORD0;};
  Out Vert(float3 pos:POSITION) {
    Out o; o.ws=TransformObjectToWorld(pos); o.clip=TransformWorldToHClip(o.ws);return o;
  }
  float4 Frag(Out i):SV_Target {
    float2 p=i.ws.xz;
    float t=_Time.y*.46;
    float wave=sin(p.y*33+sin(p.x*7+t)+t)*.53+sin(53*p.y-1.9*t+sin(p.x*3))*.26+sin(14*p.x+23*p.y-t)*.21;
    float3 lake=float3(.072,.224,.235)+wave*.018+pow(saturate(wave),9)*.19;
    float3 d=_WorldSpaceCameraPos-i.ws;
    float2 v=d.xy/max(d.z,.001);
    float2 uv=.5+v*.25;
    float2 rip=float2(wave*.0011,wave*.00158);
    float3 shade=SAMPLE_TEXTURE2D(_Night,sampler_Night,saturate(uv+rip)).rgb;
    float2 gate=(_WorldSpaceCameraPos.xy-float2(6.4,-.45))-v*(_WorldSpaceCameraPos.z+11.9);
    float r=length(gate)+wave*.035;
    float blend=smoothstep(0,.16,d.z)*smoothstep(-11.86,-11.28,p.y)*(1-smoothstep(-5.93,-2.26,p.y+wave*.24))*(1-smoothstep(2.81,6.93,abs(p.x-6.4)+wave*.14+.22*sin(p.y*1.48)));
    blend*=1-smoothstep(.44,.498,max(abs(uv.x-.5),abs(uv.y-.5)));
    float3 dark=shade*float3(.81,.87,.98)+float3(.006,.024,.064)+wave*.009;
    dark=lerp(dark,float3(.26,.36,.38),1-smoothstep(.057,.14,abs(r-1.81)));
    dark+=float3(.65,.32,.083)*(1-smoothstep(.016,.041,abs(r-1.728)));
    return float4(lerp(lake,dark,blend),1);
  }
  ENDHLSL
 }
}
}
