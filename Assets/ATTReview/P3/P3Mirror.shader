Shader "ATT/MirrorBay" {
 Properties { _View("Reflected shore",2D)="black" {} _Simple("No capture",Float)=0 _Amplitude("Ripples",Float)=0 }
 SubShader { Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
 Pass {
 ZWrite Off
 Blend SrcAlpha OneMinusSrcAlpha
 Cull Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_View); SAMPLER(sampler_View);
 float _Simple,_Amplitude;
 struct v2f {float4 pos:SV_POSITION; float4 uv:TEXCOORD0; float3 ws:TEXCOORD1;};
 v2f vert(float3 p:POSITION) {
  v2f o; o.pos=TransformObjectToHClip(p);o.uv=ComputeScreenPos(o.pos);o.ws=TransformObjectToWorld(p);return o;
 }
 half4 frag(v2f i):SV_Target{
  float2 q=i.uv.xy/i.uv.w;
  float2 p=i.ws.xz;
  float v=sin(15*p.y+3*p.x+_Time.y*1.5)+cos(10*p.y-2*p.x-_Time.y*.9);
  float w=pow(saturate(v*.51),10);
  float3 ink=float3(.022,.19,.28)+.08*w;
  if(_Simple>.5)return half4(ink,.30);
  float3 c=SAMPLE_TEXTURE2D(_View,sampler_View,q+float2(.0005,.001+_Amplitude*.007)*v).rgb;
  return half4(c*float3(.69,.87,1)+ink*.29+(.012+.14*_Amplitude)*w,1);
 }
 ENDHLSL
 }
 }
}
