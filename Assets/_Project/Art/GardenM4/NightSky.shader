Shader "NullSpace/C8/NightSky" {
 SubShader {
 Tags {"Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox"}
 Cull Off ZWrite Off
 Pass {
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct Out {float4 clip:SV_POSITION;float3 ray:TEXCOORD0;};
 Out Vert(float3 p:POSITION){Out o;o.clip=TransformObjectToHClip(p);o.ray=p;return o;}
 float hash(float2 p){return frac(sin(dot(p,float2(63.31,14.73)))*8632.982);}
 float4 Frag(Out i):SV_Target{
   float3 d=normalize(i.ray);
   float2 p=float2(atan2(d.z,d.x),asin(d.y))*102;
   float3 sky=lerp(float3(.03,.089,.168),float3(.001,.004,.022),smoothstep(-.23,.83,d.y));
   float r=distance(d,normalize(float3(12.3,15.7,18.2)-_WorldSpaceCameraPos));
   float m=hash(floor(p));
   float star=smoothstep(.932,1,m)*(1-smoothstep(.014,.127,length(frac(p)-.5)));
   return float4(sky+float3(.48,.67,.95)*(.36*exp(-10*r)+.66*star),1);
 }
 ENDHLSL
 }
 }
}
