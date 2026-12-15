Shader "ATT/LockView" {
 Properties { _Across("Across", 2D)="black" {} }
 SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
 Pass {
 Cull Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_Across); SAMPLER(sampler_Across);
 struct v2f {float4 pos:SV_POSITION; float4 uv:TEXCOORD0;};
 v2f vert(float3 v:POSITION){
   v2f o;o.pos=TransformObjectToHClip(v);o.uv=ComputeScreenPos(o.pos);return o;
 }
 half4 frag(v2f i):SV_Target {
   return SAMPLE_TEXTURE2D(_Across,sampler_Across,i.uv.xy/i.uv.w);
 }
 ENDHLSL
 }
 }
}
