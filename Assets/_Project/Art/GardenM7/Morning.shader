Shader "NullSpace/C8/M7/Morning" {
 SubShader{
 Tags{"Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox"}
 Cull Off ZWrite Off
 Pass{
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct Out {float4 clip:SV_POSITION;float3 ray:TEXCOORD0;};
 Out Vert(float3 p:POSITION){Out o;o.clip=TransformObjectToHClip(p);o.ray=p;return o;}
 float hash(float2 p){float3 a=frac(p.xyx*float3(.149,.173,.125));a+=dot(a,a.zyx+21.33);return frac((a.x+a.z)*a.y);}
 float noise(float2 p){
   float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);
   float4 a=float4(hash(i),hash(i+float2(1,0)),hash(i+float2(0,1)),hash(i+1));
   return lerp(lerp(a.x,a.y,f.x),lerp(a.z,a.w,f.x),f.y);
 }
 float4 Frag(Out i):SV_Target {
   float3 d=normalize(i.ray);float h=max(0,d.y);
   float2 p=d.xz/(.15+h)*float2(1.8,2.8)+_Time.y*.003;
   float cloud=.48*noise(p)+.28*noise(p*2.1)+.17*noise(p*4.3)+.07*noise(p*9);
   float sun=length(d-normalize(float3(-.325,.26,1)));
   float3 col=lerp(float3(.952,.857,.664),float3(.282,.537,.65),smoothstep(.006,.72,h));
   col=lerp(col,float3(.99,.938,.804),.77*smoothstep(.36,.79,cloud));
   col+=float3(.41,.24,.098)*exp(-4*sun)+.36*(1-smoothstep(.044,.047,sun));
   return float4(col,1);
 }
 ENDHLSL
 }
 }
}
