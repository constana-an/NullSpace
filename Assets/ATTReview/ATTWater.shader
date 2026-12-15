Shader "ATT/CafeWater"
{
 Properties { _Clock("Local seconds",Float)=0 }
 SubShader {
  Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
  Pass {
   Cull Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   float _Clock;
   struct v2f { float4 pos:SV_POSITION; float2 p:TEXCOORD0; };
   v2f vert(float3 v:POSITION) {
    v2f o; o.pos=TransformObjectToHClip(v); o.p=float2(-v.z*2.8,3.0-v.x*6.0); return o;
   }
   float fish(float2 p,float size) {
    p/=size;
    float m=length(p*float2(1,2.8));
    float tail=max(abs(p.x+1.09)-.31,abs(p.y)+.68*(p.x+.86));
    return (1-smoothstep(-.03,.03,min(m-1,tail)))*smoothstep(.04,.09,length(p-float2(.54,.05)));
   }
   half4 frag(v2f i):SV_Target {
    float t=_Clock;
    float2 p=i.p;
    float a=sin(9*p.x+2*p.y+t)+cos(12*p.y-4*p.x-t*.65);
    float b=cos(15*p.x+4*p.y+.8*t)+sin(16*p.y+8*p.x+.6*t);
    float s=p.x-.36*p.y+.04*a;
    float rays=pow(.5+.5*cos(8*s+t*.37+sin(s*13)),5);
    float r=saturate(.04+p.y*.37+.022*a);
    float3 c=lerp(float3(.004,.044,.12),float3(.035,.69,.67),r);
    c+=float3(.08,.21,.18)*(rays*.65+.38*pow(saturate(1-abs(a+.47*b)),6)+.1*b);
    float stripe=abs(frac(2*p.y+.018*a+.016*b)-.5);
    c+=float3(.12,.24,.20)*(1-smoothstep(.002,.022,stripe));
    float f=fish(p-float2(-.44+.19*sin(t*.7),1.32+.04*cos(t)),.20);
    f+=fish(p-float2(.19+.25*sin(t*.7-.2),1.07+.04*cos(t+.5)),.14);
    f+=fish(p-float2(.4+.23*sin(t*.7+.2),1.55+.04*cos(t+1)),.11);
    return half4(lerp(c,float3(.006,.047,.09),saturate(f)),1);
   }
   ENDHLSL
  }
 }
}
