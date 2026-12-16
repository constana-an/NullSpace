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
 float _Ebb7,_Time6;
 struct V{float4 pos:SV_POSITION;float3 p:TEXCOORD0;float3 w:TEXCOORD1;};
 V vert(float3 p:POSITION){
    V o;p.xy*=4.6;o.p=p;o.w=TransformObjectToWorld(p);o.pos=TransformWorldToHClip(o.w);return o;
 }
 half4 frag(V i):SV_Target{
    // Distance to the axis in the plane normal to the view ray.
    float3 eye=TransformWorldToObject(_WorldSpaceCameraPos);
    float2 d=normalize(i.p.xy-eye.xy+float2(.00001,0));
    float r=abs(dot(i.p.xy,float2(d.y,-d.x)));
    float width=clamp(fwidth(r),.018,1.02);
    float core=1-smoothstep(.0,.24+.71*width,r);
    float shaft=exp(-r*r*1.19);
    float motes=sin(i.p.z*256-_Time6*3.3)*sin(i.p.z*57+_Time6*.94);
    float alpha=core*1.08/(1+2.9*width)+shaft*(.138+.043*motes)+.038*exp(-r*r*.57);
    alpha*=smoothstep(0,9,distance(i.w,_WorldSpaceCameraPos));
    float3 tint=lerp(_Hue.rgb*_Hue.rgb,_Hue.rgb,.46*core);
    return half4(tint,alpha*(1-smoothstep(.07,.98,_Ebb7*32)));
 }
 ENDHLSL
 }
 }
}
