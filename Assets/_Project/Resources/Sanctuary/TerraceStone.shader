Shader "NullSpace/Sanctuary/TerraceStone"
{
 Properties { [NoScaleOffset] _Bank ("Distance to shore",2D)="white" {} _Field ("Weather",2D)="gray" {} _Sun("Direction and intensity",Vector)=(0,0,1,1) _Mist("Haze",Vector)=(1,1,1,1) }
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
   TEXTURE2D(_Bank); SAMPLER(sampler_Bank);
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
    // World-locked rock veins and damp run-off. Use the mip-filtered field and
    // attenuate the finest fissures before they become smaller than a pixel.
    UNITY_BRANCH if (kind==14)
    {
     float2 q=float2(i.p.x-.61*i.p.z,h+.19*i.p.z);
     float r=field(q*float2(.042,.103)+float2(.02*n,.018*grain))-.5;
     float g=field(q*float2(.41,.29))-.5;
     float relief=1-smoothstep(.065,.54,footprint);
     float fissure=abs(r+.23*n+.16*grain+.12*streak);
     float seam=(1-smoothstep(.008,.045,fissure))*(.35+smoothstep(.06,.3,n-grain)) * relief;
     float damp=smoothstep(.05,.39,streak+.67*r-.21*g);
     col*=1+.54*n+.36*grain+.53*streak+.59*r+.46*g-.33*seam;
     col*=lerp(float3(1.08,1.04,.99),float3(.69,.84,.81),damp);
     // The west outcrop turns through the view from the aqueduct to the nave.
     // Blend metre-scaled projections on its three faces, independent of the old strip UVs.
     float nearRock=(1-smoothstep(28,58,dist))*smoothstep(78,87,-i.p.x);
     if (nearRock>0)
     {
      float3 normal=abs(cross(ddx(i.p),ddy(i.p)));
      float3 w=normal/max(.000001,dot(normal,float3(1,1,1)));
      w*=w;
      w/=max(.001,w.x+w.y+w.z);
      float3 u=i.p*.137;
      float3 face=float3(field(u.zy),field(u.xz+.37),field(u.xy+.61));
      float bed=dot(w,face)-.5;
      float2 wall=float2(i.p.z+.42*i.p.x,h-.094*i.p.z+.042*i.p.x);
      float split=field(wall*float2(.087,.038)+.043*bed)-.5;
      float chip=field(wall*.67+bed*.11)-.5;
      float layer=wall.y*.81+.48*bed+.26*split+.074*chip;
      float cut=abs(frac(layer)-.5);
      float joint=(1-smoothstep(.009,.054,cut))*smoothstep(-.22,.21,split+chip);
      float occlusion=smoothstep(-.26,.12,bed+.47*split);
      float3 slate=lerp(float3(.68,.79,.84),float3(1.08,1.035,.965),occlusion);
      float band=1+.48*bed+.18*split+(.29*chip-.30*joint+.08*(frac(layer)-.5))*relief;
      col=lerp(col,i.c.rgb*slate*band,nearRock*.92);
     }
    }
    if (kind==15)
    {
     col*=.95+.42*grain+.27*n+.36*streak;
    }
    UNITY_BRANCH if (kind>=16 && kind<=19)
    {
     // A recessed sash. Leave the cornice, sill and shutters in geometry so
     // their silhouettes survive at grazing angles across the two bridges.
     float2 a=abs(i.uv-.5);
     float aa=clamp(max(fwidth(i.uv.x),fwidth(i.uv.y))*.48,.004,.093);
     if(kind==18)
     {
      col*=.92+.15*grain+.09*sin(i.uv.y*85)*(1-smoothstep(.02,.085,aa));
     }
     else
     {
      float arch=length(float2(a.x,max(0,i.uv.y-.74)*2.22));
      float edge=kind==19 ? max(arch,.5-i.uv.y) : max(a.x,a.y*1.05);
      float inside=1-smoothstep(.38-aa,.38+aa,edge);
      float bars=(1-smoothstep(.017,.029+aa,min(a.x,abs(i.uv.y-.61))))*(1-smoothstep(.045,.14,aa));
      float3 frame=lerp(float3(.17,.156,.15),float3(.59,.52,.43),smoothstep(.399-aa,.462+aa,edge));
      float3 light=col*(.81+.30*i.uv.y);
      if(kind==16) light+=float3(.07,.106,.13)*smoothstep(.5,.85,i.uv.y);
      col=lerp(frame,light*(1-.73*bars),inside);
     }
    }
    UNITY_BRANCH if(kind==20 || kind==21)
    {
     float2 q=i.p.xz;
     float2 uv=(q+float2(124,92))/160;
     float shore=SAMPLE_TEXTURE2D(_Bank,sampler_Bank,uv).r;
     float t=_Time.y;
     float2 current=float2(q.x+.76*sin(q.y*.38)+.37*cos(q.x*.47),q.y+t*.83);
     float eddy=field(current*.039+.072*n)-.5;
     float curl=field(current*float2(.15,.09)+.21*eddy+float2(.017*t,0));
     float chop=field(q*float2(.29,.73)+float2(-t*.037,t*.141)+.094*curl);
     float2 mouth=float2(q.x+64.88,q.y-23.85);
     mouth.x-=6.02*clamp(round(mouth.x/6.02),-1,1);
     float radius=length(mouth*float2(.86,1.09));
     float wash=1-smoothstep(1.08,4.83,radius+eddy*1.57+curl*.98);
     float stream=1-smoothstep(.24,2.98,abs(mouth.x+1.86*eddy)+.103*abs(mouth.y));
     float lace=field(current*.34+float2(.27*curl,.139*chop));
     float ripple=sin(radius*6-t*4.7+8*eddy);
     float foam=wash*smoothstep(.24,.81,.38*curl+.63*lace+.19*ripple+.49*wash);
     foam+=stream*smoothstep(.63,.88,lace+.45*eddy)*.67;
     float lip=1-smoothstep(.006,.156,shore+.113*(curl-.5)+.126*(chop-.5));
     foam+=lip*smoothstep(.24,.69,chop+.23*eddy)*.74;
     if(kind==21)foam=max(foam,.31+.64*lace);
     float3 deep=lerp(float3(.076,.19,.232),float3(.294,.526,.515),saturate(.42+.92*eddy+.32*(1-shore)+.19*stream));
     deep*=.62+.38*smoothstep(0,.6,shore);
     float glint=smoothstep(.54,.84,chop+.17*eddy);
     col=lerp(deep+.092*glint+.047*curl,float3(.804,.914,.87),saturate(foam));
    }

    if(kind==22)
    {
     float2 slate=float2(i.p.x*.71+i.p.z*1.35,i.p.y)*float2(3,5);
     float2 width=fwidth(slate);
     slate.x+=.5*fmod(floor(slate.y),2);
     float seam=smoothstep(.39,.49,max(abs(frac(slate.x)-.5),abs(frac(slate.y)-.5)));
     col*=1+.31*grain+.29*n+(.2*frac(slate.y)-.21*seam)*(1-smoothstep(.22,.83,max(width.x,width.y)));
    }
    if(kind==23)
    {
     float2 q=float2(i.p.x,i.p.y+_Time.y*3.4);
     float thread=field(q*float2(.42,.038)+float2(.032*n,0));
     float spray=smoothstep(4.7,10.42,-h);
     col=lerp(float3(.176,.39,.435),float3(.759,.893,.878),
       saturate(.13+.79*thread+.42*wave+.32*streak+.31*spray+.095*grain));
    }
    if (_Mist.w>.95 && kind!=2 && kind!=12)
    {
     // Warm falloff is tied to the two pendant lamps and the parapet lanterns.
     float3 lamp=i.p-float3(i.p.x < -13.18 ? -15.60 : -10.76,.38,17.78);
     float3 pier=i.p-float3(i.p.x < -8.625 ? -12.775 : -4.475,-1.61,16.42);
     float bounce=saturate(1-dot(lamp,lamp)*.25);
     float rim=saturate(1-dot(pier,pier)*.41);
     col+=float3(.275,.174,.069)*(bounce*bounce+rim*rim);
     if (kind==0 || kind==8)
     {
      float patina=smoothstep(.07,.43,streak+.42*n+.24*grain);
      col*=lerp(float3(1.06,1.02,.97),float3(.73,.79,.80),patina);
      col*=lerp(.81,1,smoothstep(-6,-2,h+.32*streak));
     }
     if (kind==4) col*=lerp(float3(1.02,.95,.93),float3(.76,1.08,1.03),smoothstep(-.13,.25,n+.43*grain));
    }
    if(kind==14 && h < -7) col*=lerp(float3(.46,.67,.66),float3(1,1,1),smoothstep(-10.4,-7.2,h+grain*.64));
    float low=smoothstep(1,37,-h+6*n);
    float f=1-exp(-_Mist.x*max(dist-12,0)*(.60+.40*smoothstep(40,150,dist)));
    float3 fog=lerp(float3(.40,.50,.625),float3(.687,.543,.52),saturate(s*.9));
    fog+=.055*smoothstep(96,200,dist);
    col=lerp(col*_Mist.z,fog,saturate(f)*((kind==2 || kind==12 || kind==17 || kind==19) ? .57 : 1));
    col=lerp(col,float3(.306,.441,.532)+.08*s,saturate(low*_Mist.y)*((kind==20 || kind==21) ? .28 : 1));
    return half4(col*col,1);
   }
   ENDHLSL
  }

  // Cinematic v2: the terrain joins the depth / normals prepass, so SSAO edges and the
  // Sanctuary atmosphere see it instead of the buildings behind it. Same vertex transform.
  Pass
  {
   Name "DepthOnly"
   Tags { "LightMode"="DepthOnly" }
   ZWrite On ColorMask R
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.5
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct A {float3 p:POSITION;};
   struct V {float4 pos:SV_POSITION;};
   V vert(A i){V o; o.pos=TransformObjectToHClip(i.p); return o;}
   half frag(V i):SV_Target { return i.pos.z; }
   ENDHLSL
  }
  Pass
  {
   Name "DepthNormals"
   Tags { "LightMode"="DepthNormals" }
   ZWrite On
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.5
   #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct A {float3 p:POSITION;};
   struct V {float4 pos:SV_POSITION; float3 w:TEXCOORD0;};
   V vert(A i){V o; o.pos=TransformObjectToHClip(i.p); o.w=TransformObjectToWorld(i.p); return o;}
   half4 frag(V i, bool front:SV_IsFrontFace):SV_Target
   {
    float3 n=normalize(cross(ddy(i.w),ddx(i.w)));
    if(dot(n,_WorldSpaceCameraPos.xyz-i.w)<0) n=-n;
   #if defined(_GBUFFER_NORMALS_OCT)
    float2 o=PackNormalOctQuadEncode(n); return half4(saturate(o*.5+.5),0,0);
   #else
    return half4(n,0);
   #endif
   }
   ENDHLSL
  }
 }
}
