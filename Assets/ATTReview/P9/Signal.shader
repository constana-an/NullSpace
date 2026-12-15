Shader "ATT/Tideglass/Signal" {
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+80"}
 Pass {
 ZTest Always ZWrite Off Cull Back
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 float4 vert(float3 v:POSITION):SV_POSITION {return TransformObjectToHClip(v);}
 half4 frag():SV_Target {return half4(1,.69,.19,1);}
 ENDHLSL
 }
 }
}
