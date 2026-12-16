Shader "ATT/Vapour" {
 SubShader {
  Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
  Pass {
   Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   float _ATTSecond;
   struct V {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;};
   V vert(float3 p:POSITION,float2 uv:TEXCOORD0) {
     V o;float3 ws=TransformObjectToWorld(float3(0,0,0));
     ws+=UNITY_MATRIX_V[0].xyz*p.x*.287+float3(0,uv.y*.335,0);
     o.pos=TransformWorldToHClip(ws);o.uv=uv;return o;
   }
   half4 frag(V i):SV_Target{
     float y=i.uv.y;float t=y*9-_ATTSecond*2.3;
     float x=i.uv.x-.5-.124*sin(t)*y-.053*sin(3*t+y*11)*y;
     float a=exp(-abs(x+.071*sin(t*1.24))*25)+exp(-abs(x-.123*cos(t*.87))*17);
     return half4(1,.974,.899,a*.55*smoothstep(0,.09,y)*pow(saturate(1-y),1.47));
   }
   ENDHLSL
  }
 }
}
