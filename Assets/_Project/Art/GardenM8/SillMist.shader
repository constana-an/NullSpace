Shader "NullSpace/C8/M8/SillMist" {
 SubShader {
 Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
 Pass {
 Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_Opposite);SAMPLER(sampler_Opposite);
 float _Near, _Inside;
 struct Out {float4 screen:TEXCOORD1;float4 clip:SV_POSITION;float3 ws:TEXCOORD0;};
 Out Vert(float3 p:POSITION){Out o;o.ws=TransformObjectToWorld(p);o.clip=TransformWorldToHClip(o.ws);o.screen=ComputeScreenPos(o.clip);return o;}
 float hash(float2 p){
    float3 x=frac(p.xyx*float3(.174,.172,.246));
    x+=dot(x,x.zxy+21.23);
    return frac((x.x+x.z)*x.y);
 }
 float noise(float2 p){
    float2 i=floor(p),t=frac(p);t=t*t*(3.-2.*t);
    return lerp(lerp(hash(i),hash(i+float2(1,0)),t.x),lerp(hash(i+float2(0,1)),hash(i+1),t.x),t.y);
 }
 float4 Frag(Out i):SV_Target{
    float3 e=_WorldSpaceCameraPos;
    float z=e.z;
    float shore=smoothstep(19.15,20.47,z)*(1-smoothstep(20.91,22.22,z));
    shore*=smoothstep(8.2,9.06,e.y)*(1-smoothstep(1.05,1.88,abs(e.x-23.4)));
    float2 p=(i.ws.xy-float2(.055*_Time.y,0))*float2(2.3,6.8);
    float vapor=.53*noise(p)+.271*noise(p*2.1)+.13*noise(p*4.5)+.069*noise(p*9.3);
    float h=i.ws.y-9.65;
    float plume=noise(p*float2(.43,.15)+.24*_Time.y);
    float edge=(1-smoothstep(1.18,2.96,abs(i.ws.x-23.4)+.31*(plume-.5)))*smoothstep(6.74,8.29,i.ws.y);
    float crest=.37*(vapor-.5)+.26*(plume-.5);
    float mask=1-smoothstep(-.23,.632,h+crest);
    float3 haze=lerp(float3(.448,.594,.621),float3(.968,.935,.837),smoothstep(.06,.81,vapor));
    float3 other=SAMPLE_TEXTURE2D(_Opposite,sampler_Opposite,i.screen.xy/i.screen.w).rgb;
    // A rolling bank of mist crosses the sill. The crown emerges first, the paving last.
    float sweep=clamp(.48-.23*h+.24*crest,.26,.713);
    float amount=smoothstep(sweep-.23,sweep+.23,_Near);
    float opacity=lerp(amount,1-amount,_Inside);
    float overlap=4*amount*(1-amount);
    float mist=edge*shore*saturate(mask*(.31+.31*(vapor-.5))+overlap*(.16+.55*mask));
    float alpha=lerp(opacity,1,mist);
    return float4(lerp(other*opacity,haze,mist)/max(alpha,.0001),alpha);
 }
 ENDHLSL
 }
 }
}
