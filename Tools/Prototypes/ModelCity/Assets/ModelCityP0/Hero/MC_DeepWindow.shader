Shader "NullSpace/ModelCity/DeepWorkshopWindow" {
  Properties { _Color("Panel tint", Color)=(.30,.40,.48,1) }
  SubShader {
    Tags { "RenderType"="Opaque" "Queue"="Geometry" }
    Pass {
      CGPROGRAM
      #pragma vertex vert
      #pragma fragment frag
      #include "UnityCG.cginc"
      struct Datum {float4 clip:SV_POSITION; float3 at:TEXCOORD0;};
      float4 _Color;
      Datum vert(appdata_base v) {
        Datum o;o.clip=UnityObjectToClipPos(v.vertex);o.at=mul(unity_ObjectToWorld,v.vertex).xyz;return o;
      }
      half4 frag(Datum i):SV_Target {
        float y=saturate((i.at.y-8)/42);
        float z=1.0 - smoothstep(0.0,58.0,abs(i.at.z-25.5));
        half f=.56+.33*exp(-pow((y-.34)*2.3,2))+.10*z;
        half3 tint=lerp(half3(1.05,1.05,1.0),half3(.75,.93,1.15),y);
        return half4(_Color.rgb*tint*f,1);
      }
      ENDCG
    }
  }
}
