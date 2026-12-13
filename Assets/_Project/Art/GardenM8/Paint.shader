Shader "NullSpace/C8/M8/Wash" {
Properties{_Stone("Limestone",2D)="white"{}}
SubShader{
 Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
 Pass{
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_Stone);SAMPLER(sampler_Stone);
 struct v2f {float4 clip:SV_POSITION;float3 pos:TEXCOORD0;float3 n:TEXCOORD1;float3 tint:TEXCOORD2;};
 v2f vert(float3 p:POSITION,float3 n:NORMAL,float4 c:COLOR){
    v2f o;o.pos=TransformObjectToWorld(p);o.clip=TransformWorldToHClip(o.pos);
    o.n=TransformObjectToWorldNormal(n);o.tint=c.rgb;return o;
 }

 float hashP(float2 p){
    float3 k=frac(p.xyx*float3(.137,.166,.193));
    k+=dot(k,k.yzx+17.71);return frac((k.x+k.z)*k.y);
 }
 float wash(float2 p) {
    float2 a=floor(p),b=frac(p);b=b*b*(3-2*b);
    return lerp(lerp(hashP(a),hashP(a+float2(1,0)),b.x),
         lerp(hashP(a+float2(0,1)),hashP(a+1),b.x),b.y);
 }
 float pigment(float2 p){
    float v=0,amp=.517;
    for(int k=0;k<5;k++){
        v+=amp*wash(p);amp*=.506;
        p=mul(float2x2(1.83,.62,-.62,1.83),p)+.89;
    }
    return v;
 }
 float4 frag(v2f i):SV_Target{
    float3 n=normalize(i.n);
    float3 t=pow(saturate(i.tint),2.2);
    float rock=1.-smoothstep(.07,.17,(max(t.r,max(t.g,t.b))-min(t.r,min(t.g,t.b)))/max(.03,t.g));
    float3 weights=abs(n);weights/=dot(weights,float3(1,1,1));
    float3 grain=SAMPLE_TEXTURE2D(_Stone,sampler_Stone,i.pos.xy*.826).rgb*weights.z+
        SAMPLE_TEXTURE2D(_Stone,sampler_Stone,i.pos.zy*.826).rgb*weights.x+
        SAMPLE_TEXTURE2D(_Stone,sampler_Stone,i.pos.xz*.826).rgb*weights.y;
    t*=lerp(1,clamp(.33+grain*1.53,.31,1.31),rock);
    t*=lerp(1.,float3(.72,.92,.595),rock*smoothstep(.2,.92,n.y)*smoothstep(.14,.39,grain.g));
    float2 ground=float2(i.pos.x*.87+i.pos.z,i.pos.y+dot(i.pos.xz,float2(.38,-.41)));
    float granules=pigment(ground*float2(5,3));
    float spots=wash(ground*28.3);
    float age=smoothstep(.46,.82,granules*.88+spots*.12);
    float3 stained=lerp(float3(.069,.098,.093),t*float3(1.6,1.61,1.57),smoothstep(.26,.77,granules));
    stained=lerp(stained,float3(.13,.197,.053),age*max(.18,n.y));
    t=lerp(t,stained,rock*.94);
    t*=.84+.38*granules;
    float petal=smoothstep(.05,.25,t.r-t.g)*smoothstep(.12,.29,t.b);
    t+=petal*smoothstep(.54,.88,spots)*float3(.14,.115,.098);
    float d=distance(i.pos,_WorldSpaceCameraPos);
    float lamp=smoothstep(.815,.93,t.r)*smoothstep(.39,.56,t.g)*(1-smoothstep(.208,.26,t.b));
    float day=smoothstep(.12,.44,unity_FogColor.r);
    float sun=saturate(.2+.82*dot(n,normalize(float3(.58,.68,-.46))));
    float3 light=lerp(float3(.23,.27,.46),float3(.394,.472,.434),day)+float3(1,.91,.641)*sun*lerp(.11,.62,day);
    float3 col=t*light+lamp*float3(1.45,.556,.119)*(1.52-day*.83);
    return float4(lerp(col,unity_FogColor.rgb,1-exp(-.008*d)),1);
 }
 ENDHLSL
 }
 UsePass "Universal Render Pipeline/Lit/ShadowCaster"
}
}
