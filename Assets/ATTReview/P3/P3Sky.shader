Shader "ATT/Dusk" {
 Properties { _Day("Day",Float)=1 }
 SubShader { Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Background" }
 Pass { Cull Off ZWrite Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct v2f {float4 pos:SV_POSITION;float3 w:TEXCOORD0;};
 float _Day;
 v2f vert(float3 p:POSITION){v2f o;o.pos=TransformObjectToHClip(p);o.w=TransformObjectToWorld(p);return o;}
 half4 frag(v2f i):SV_Target {
   float3 d=normalize(i.w-_WorldSpaceCameraPos);
   float h=saturate(d.y*2.6+.05);
   float3 noon=lerp(float3(.82,.91,1),float3(.18,.55,.81),sqrt(h));
   float3 dusk=lerp(float3(1,.52,.33),float3(.42,.23,.55),sqrt(h));
   float t=pow(saturate(dot(d,normalize(float3(-.98,.103,-.27)))),30);
   dusk+=float3(1,.62,.32)*(pow(t,145)*1.55+t*.30);
   return half4(lerp(dusk,noon,_Day),1);
 }
 ENDHLSL
 }
 }
}
