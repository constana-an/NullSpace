Shader "NullSpace/C8/M8/MoonPool" {
Properties { _Canopy("Canopy",2D)="black" {}  _Night ("Facade", 2D) = "black" {} }
SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
 Pass {
  HLSLPROGRAM
  #pragma vertex Vert
  #pragma fragment Frag
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  TEXTURE2D(_Night); SAMPLER(sampler_Night);
  TEXTURE2D(_Canopy); SAMPLER(sampler_Canopy);
  float4x4 _DayVP;
  struct Out {float4 clip:SV_POSITION; float3 ws:TEXCOORD0;};
  Out Vert(float3 pos:POSITION) {
    Out o; o.ws=TransformObjectToWorld(pos); o.clip=TransformWorldToHClip(o.ws);return o;
  }
  float hash21(float2 p){float3 r=frac(p.xyx*float3(.127,.163,.193));r+=dot(r,r.zxy+24.36);return frac((r.x+r.z)*r.y);}
  float noise(float2 p){
    float2 a=floor(p),b=frac(p);b=b*b*(3-2*b);
    return lerp(lerp(hash21(a),hash21(a+float2(1,0)),b.x),lerp(hash21(a+float2(0,1)),hash21(a+1),b.x),b.y);
  }
  float4 Frag(Out i):SV_Target {
    float2 p=i.ws.xz;
    float t=_Time.y*.46;
    float wave=sin(p.y*33+sin(p.x*7+t)+t)*.53+sin(53*p.y-1.9*t+sin(p.x*3))*.26+sin(14*p.x+23*p.y-t)*.21;
    float4 clip=mul(_DayVP,float4(i.ws,1));
    float2 st=.5+.5*clip.xy/max(.001,clip.w);
    #if UNITY_UV_STARTS_AT_TOP
    st.y=1-st.y;
    #endif
    float noiseA=noise(p*float2(1.92,6.1)-t*.47);
    float noiseB=noise(p*float2(3.2,11.7)+float2(0,t));
    float ripple=noiseA*.68+noiseB*.32-.48;
    float3 bank=SAMPLE_TEXTURE2D(_Canopy,sampler_Canopy,saturate(st+float2(wave*.0019,ripple*.026))).rgb;
    float3 lake=lerp(float3(.018,.146,.149),float3(.135,.37,.32),noise(.43*p+noiseA*.07));
    float fres=1-saturate(normalize(_WorldSpaceCameraPos-i.ws).y);
    lake=lerp(lake,bank*float3(.76,.944,.895),.32+.34*fres);
    lake+=ripple*.047+float3(.65,.64,.41)*smoothstep(.389,.53,ripple);
    float rings=length(p-float2(6.4,-5.61));
    lake+=.082*smoothstep(.86,1,sin(35*rings-t*6+noiseB))*(1-smoothstep(0,2.2,rings));
    float3 d=_WorldSpaceCameraPos-i.ws;
    float2 v=d.xy/max(d.z,.001);
    float2 uv=.5+v*.25;
    float2 rip=float2(wave*.0011,ripple*.008);
    float3 shade=SAMPLE_TEXTURE2D(_Night,sampler_Night,saturate(uv+rip)).rgb;
    float2 gate=(_WorldSpaceCameraPos.xy-float2(6.4,-.45))-v*(_WorldSpaceCameraPos.z+11.9);
    float r=length(gate)+wave*.035;
    float blend=smoothstep(0,.16,d.z)*smoothstep(-11.86,-11.28,p.y)*(1-smoothstep(-5.93,-2.26,p.y+wave*.24))*(1-smoothstep(2.81,6.93,abs(p.x-6.4)+wave*.14+.22*sin(p.y*1.48)));
    blend*=1-smoothstep(.44,.498,max(abs(uv.x-.5),abs(uv.y-.5)));
    float3 dark=shade*float3(.99,.94,.79)+float3(.005,.028,.058)+ripple*.029+bank*.067;
    dark=lerp(dark,float3(.26,.36,.38),1-smoothstep(.057,.14,abs(r-1.81)));
    dark+=float3(.65,.32,.083)*(1-smoothstep(.016,.041,abs(r-1.728)));
    return float4(lerp(lake,dark,blend),1);
  }
  ENDHLSL
 }
}
}
