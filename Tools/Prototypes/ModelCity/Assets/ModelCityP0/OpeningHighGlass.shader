Shader "NullSpace/ModelCity/Opening high opal glazing" {
 Properties {
  _LowTone("Clear reflected workshop end",Color)=(.46,.49,.47,1)
  _HighTone("Opal air from the existing high windows",Color)=(.57,.61,.61,1)
 }
 SubShader {
  Tags {"RenderType"="Opaque" "Queue"="Geometry+2"}
  Pass {
   ZWrite On ZTest LEqual Cull Off
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   float4 _LowTone,_HighTone;
   struct A {float4 p:POSITION; float2 uv:TEXCOORD0;};
   struct B {float4 p:SV_POSITION; float2 uv:TEXCOORD0;};
   B vert(A i){ B o;o.p=UnityObjectToClipPos(i.p);o.uv=i.uv;return o; }
   fixed4 frag(B p):SV_Target{
      // Broad on-axis daylight through the fitted opal upper infill. No decals or fake role cues.
      float v=saturate(p.uv.y);
      float irreg=sin(p.uv.x*10.7+v*5.34)*.006+sin(2.9*p.uv.x-v*10.97)*.004;
      float wave=saturate(.11+.81*v+irreg);
      fixed3 tone=lerp(_LowTone.rgb,_HighTone.rgb,wave);
      tone+=.006*sin(52*p.uv.x+v*2.7)*saturate(1.0-fwidth(p.uv.x*52)*.45);
      return fixed4(tone,1);
   }
   ENDCG
  }
 }
}
