Shader "Model City/North Inspection Silvered Glass" {
 Properties { _MirrorTex ("Live Reflection", 2D) = "black" {} _Tint ("Glass tint", Color) = (0.89,0.98,0.94,1) _Silver ("Aged silver", Color) = (0.085,0.115,0.111,1) _ProofMask ("QA pane silhouette", Float) = 0 }
 SubShader {
  Tags { "Queue"="Geometry+10" "RenderType"="Opaque" }
  Pass {
   Cull Off
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   sampler2D _MirrorTex;
   float4 _MirrorTex_TexelSize;
   float4 _Tint,_Silver;
   float _ProofMask;
   struct app {float4 vertex:POSITION;float2 uv:TEXCOORD0;};
   struct v2f {float4 pos:SV_POSITION;float4 scr:TEXCOORD0;float2 uv:TEXCOORD1;};
   v2f vert(app i){ v2f o;o.pos=UnityObjectToClipPos(i.vertex);o.scr=ComputeScreenPos(o.pos);o.uv=i.uv;return o; }
   fixed4 frag(v2f i):SV_Target {
     if(_ProofMask>0.5) return fixed4(1,0,1,1);
     float2 uv=i.scr.xy/i.scr.w;
     #if UNITY_UV_STARTS_AT_TOP
     if(_MirrorTex_TexelSize.y<0)uv.y=1-uv.y;
     #endif
     float4 m=tex2D(_MirrorTex,uv)*_Tint;
     float e=min(min(i.uv.x,1-i.uv.x),min(i.uv.y,1-i.uv.y));
     m.rgb=lerp(_Silver.rgb,m.rgb,0.91*smoothstep(.0,.014,e));
     return float4(m.rgb,1);
   }
   ENDCG
  }
 }
}
