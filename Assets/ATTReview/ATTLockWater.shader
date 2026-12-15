Shader "ATT/LockWater" {
 Properties { _Flow ("Flow",Float)=0 }
 SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
 Pass {
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct v2f {float4 pos:SV_POSITION; float3 world:TEXCOORD0;};
 v2f vert(float3 v:POSITION){v2f o;o.world=TransformObjectToWorld(v);o.pos=TransformWorldToHClip(o.world);return o;}
 float _Flow;
 half4 frag(v2f i):SV_Target {
   float2 p=i.world.xz;
   float t=_Time.y*.56;
   float a=sin(3*p.x+1.6*p.y+t)+cos(4*p.y-1.8*p.x-t*.77);
   float b=sin(9*p.x-3*p.y+t*.7)+cos(7*p.y-4*p.x+t+.54*a);
   float3 v=normalize(_WorldSpaceCameraPos-i.world);
   float f=pow(1-saturate(v.y),3);
   float3 c=lerp(float3(.016,.29,.32),float3(.05,.65,.58),.54+.16*a+.08*b);
   c+=.17*pow(1-saturate(abs(a+.32*b)),8)+.26*f;
   c+=abs(_Flow)*.16*pow(saturate(cos(8*p.y-_Flow*t*11+a)),10);
   return half4(c,1);
 }
 ENDHLSL
 }
 }
}
