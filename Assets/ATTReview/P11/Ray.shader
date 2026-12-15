Shader "ATT/Beacon" {
 Properties { _Hue("Glass",Color)=(1,.7,.25,1) }
 SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
 Pass {
 Blend SrcAlpha One
 ZWrite Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 float4 _Hue;
 float _Ebb7;
 struct V{float4 pos:SV_POSITION;float3 p:TEXCOORD0;float3 w:TEXCOORD1;};
 V vert(float3 p:POSITION){
    V o;o.p=p;o.w=TransformObjectToWorld(p);o.pos=TransformWorldToHClip(o.w);return o;
 }
 half4 frag(V i):SV_Target{
    float h=min(abs(i.p.x),abs(i.p.y));
    float core=exp(-14*h);
    float alpha=(.14+.79*core)*smoothstep(0,6,distance(i.w,_WorldSpaceCameraPos));
    return half4(_Hue.rgb,alpha*(1-smoothstep(.07,.98,_Ebb7*32)));
 }
 ENDHLSL
 }
 }
}
