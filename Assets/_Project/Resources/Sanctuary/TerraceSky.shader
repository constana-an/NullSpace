Shader "NullSpace/Sanctuary/TerraceSky"
{
 Properties { _Field ("Cloud field",2D)="gray" {} _Sun("Direction and intensity",Vector)=(0,0,1,1) _Mist("Haze",Vector)=(1,1,1,1) }
 SubShader
 {
  Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
  Cull Off ZWrite Off
  Pass
  {
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_Field); SAMPLER(sampler_Field);
   CBUFFER_START(UnityPerMaterial)
    float4 _Sun, _Mist;
   CBUFFER_END
   struct V { float4 pos:SV_POSITION; float3 dir:TEXCOORD0; };
   V vert(float3 p:POSITION) { V o; o.pos=TransformObjectToHClip(p);o.dir=p;return o; }
   float noise(float2 uv) {return SAMPLE_TEXTURE2D(_Field,sampler_Field,uv).r;}
   half4 frag(V i):SV_Target
   {
    float3 d=normalize(i.dir);
    float s=saturate(dot(d,normalize(_Sun.xyz)));
    float glow=pow(s,5)*_Sun.w;
    float h=max(d.y,0);
    float3 horizon=lerp(float3(.68,.68,.73),float3(1.0,.70,.48),saturate(glow));
    float3 color=lerp(horizon,float3(.32,.425,.565),smoothstep(-.02,.35,h));
    color=lerp(color,float3(.091,.168,.288),smoothstep(.18,.82,h));
    color+=float3(.30,.139,.055)*pow(s,36)*_Sun.w;
    float2 uv=d.xz*float2(.095,.157)/(h+.073)+float2(.21,.42);
    float n=noise(uv)+.22*(noise(uv*3.65)-.5);
    float cover=smoothstep(.455,.64,n)*smoothstep(.018,.145,h)*(1-smoothstep(.48,.98,h)*.84);
    float edge=saturate(.55+6*(n-noise(uv+float2(.003,.008))));
    float3 clouds=lerp(float3(.185,.242,.36),float3(.59,.57,.615),edge*(1-.7*h));
    clouds+=glow*float3(.48,.215,.085)*edge;
    color=lerp(color,clouds,cover*_Mist.w*.82);
    color+=_Sun.w*float3(1,.73,.42)*(.36*pow(s,340)+1.35*smoothstep(.99982,.99991,s));
    color=lerp(color,float3(.21,.312,.412),smoothstep(.0,.28,-d.y));
    return half4(color*color,1);
   }
   ENDHLSL
  }
 }
}
