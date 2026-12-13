Shader "NullSpace/StudyStone"
{
 Properties { _Field ("Weather",2D)="gray" {} _Sun("Direction and intensity",Vector)=(0,0,1,1) _Mist("Haze",Vector)=(1,1,1,1) }
 SubShader
 {
  Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
  Cull Off
  Pass
  {
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.5
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_Field); SAMPLER(sampler_Field);
   CBUFFER_START(UnityPerMaterial)
    float4 _Sun, _Mist;
   CBUFFER_END
   struct A {float3 p:POSITION; float4 c:COLOR; float2 uv:TEXCOORD0;};
   struct V {float4 pos:SV_POSITION; float3 p:TEXCOORD0; float4 c:TEXCOORD1; float2 uv:TEXCOORD2;};
   V vert(A i){V o; o.pos=TransformObjectToHClip(i.p);o.p=i.p;o.c=i.c;o.uv=i.uv;return o;}
   float field(float2 q){return SAMPLE_TEXTURE2D(_Field,sampler_Field,q).r;}
   half4 frag(V i):SV_Target
   {
    float3 v=i.p-_WorldSpaceCameraPos.xyz;
    float dist=length(v);
    float h=i.p.y;
    float s=pow(saturate(dot(v/dist,normalize(_Sun.xyz))),5)*_Sun.w;
    float3 col=i.c.rgb;
    int kind=(int)round(i.c.a*255);
    float n=field(i.uv*float2(.033,.018))-.5;
    float grain=field(i.uv*float2(.243,.11))-.5;
    float streak=field(i.uv*float2(.21,.009))-.5;
    float wave=field(i.uv*float2(.18,.02)+float2(0,_Time.y*.11))-.5;
    float2 st=float2(i.p.x+i.p.z,i.p.y)*float2(1.17,2.28);
    float2 dw=max(fwidth(st),.001);
    float footprint=max(dw.x,dw.y);
    if (kind==0)
    {
     float course=floor(st.y);
     st.x+=.5*frac(course*.5)*2;
     float2 edge=abs(frac(st)-.5);
     float joints=max(smoothstep(.48-dw.x,.50+dw.x,edge.x),smoothstep(.462-dw.y,.50+dw.y,edge.y));
     float brick=frac(52.982*frac(dot(floor(st),float2(.06711,.005835))));
     col*=1+.22*n+.22*grain+.17*streak+(.92-smoothstep(.08,.47,footprint)*.92)*(.095*(brick-.5)-.225*joints);
    }
    if (kind==1) {
     float seam=abs(frac((h+n*.73)*.77)-.5);
     col*=1+.56*n+.34*grain+.28*streak-.145*(1-smoothstep(.0,.075+dw.y,seam))*(1-smoothstep(.1,.65,footprint));
    }
    if (kind==2) col*=1.38;
    if (kind==3) col*=.95+.84*wave+.47*streak;
    if (kind==4) col*=1+.27*grain+.22*n;
    if (kind==7) col*=1+.25*wave+.25*n;
    // World-anchored limestone, needles, and fractured rock. The same mip
    // chain serves every surface. Fade the fine bands before subpixel scale.
    if (kind==8)
    {
     col*=1+.40*n+.26*grain+.28*streak;
     col=lerp(col,col*float3(.67,.77,.83),smoothstep(.11,.43,streak-.25*n));
    }
    if (kind==9)
    {
     col*=1+.42*grain+.44*streak+.13*n;
    }
    if (kind==10)
    {
     float vein=h*.52+i.p.x*.092-i.p.z*.025+n*1.68+grain*.25;
     float crack=abs(frac(vein)-.5);
     float relief=1-smoothstep(.045,.32,footprint);
     col*=1+.57*n+.36*grain+.40*streak
        +relief*(.12*(frac(vein)-.5)-.24*(1-smoothstep(.008,.069,crack)));
     col=lerp(col,col*float3(.65,.76,.78),smoothstep(.08,.4,n+streak*.69));
    }
    if (kind==11) col*=1+.65*n+.36*grain+.44*streak;
    if (kind==12 || kind==13)
    {
     // The reveal, sill and shutters have geometry. Fade window bars with distance.
     float2 pane=abs(frac(i.uv*float2(2,3))-.5);
     float edge=max(pane.x,pane.y);
     float bars=smoothstep(.431,.482,edge)*(1-smoothstep(22,56,dist));
     col*=lerp(.53,1.08,smoothstep(0,.7,i.uv.y));
     col*=1-.78*bars;
     if (kind==12) col*=1.20;
    }
    float low=smoothstep(1,37,-h+6*n);
    float f=1-exp(-_Mist.x*max(dist-12,0)*(.60+.40*smoothstep(40,150,dist)));
    float3 fog=lerp(float3(.40,.50,.625),float3(.687,.543,.52),saturate(s*.9));
    fog+=.055*smoothstep(96,200,dist);
    col=lerp(col*_Mist.z,fog,saturate(f)*((kind==2 || kind==12) ? .57 : 1));
    col=lerp(col,float3(.306,.441,.532)+.08*s,saturate(low*_Mist.y));
    return half4(col*col,1);
   }
   ENDHLSL
  }
 }
}
