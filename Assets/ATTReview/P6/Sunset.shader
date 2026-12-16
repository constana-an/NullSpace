Shader "ATT/Archipelago/Afterglow"{
 Properties { _Day("Stage",Float)=1 }
 SubShader{
 Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Background"}
 Pass{ ZWrite Off Cull Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "../P12/Riviera/Estuary.hlsl"
 float _Day6,_Time6;
 struct V{float4 pos:SV_POSITION;float3 w:TEXCOORD0;};
 V vert(float3 p:POSITION){V o;o.pos=TransformObjectToHClip(p);o.w=TransformObjectToWorld(p);return o;}
 half4 frag(V i):SV_Target{
   float3 d=normalize(i.w-_WorldSpaceCameraPos);
   float y=saturate(d.y*2.1+.043);
   float3 noon=lerp(float3(.74,.878,.96),float3(.048,.372,.691),sqrt(y));
   float3 eve=lerp(float3(1,.527,.273),float3(.315,.254,.537),pow(y,.62));
   float3 twilight=lerp(float3(.869,.319,.394),float3(.074,.071,.227),sqrt(y));
   float3 sky=lerp(lerp(twilight,eve,smoothstep(.03,.32,_Day6)),noon,smoothstep(.32,.914,_Day6));
   float3 axis=normalize(float3(-.92,.044+.31*_Day6,-.398));
   float sun=saturate(dot(d,axis));
   sky+=float3(1,.562,.271)*(.53*pow(sun,21)+.55*pow(sun,370)+1.62*smoothstep(.99942,.99972,sun));
   float q=sin(d.x*18+d.z*11)+.62*sin(d.x*47-d.z*14)+.39*cos(d.y*122+d.x*117);
   float cloud=smoothstep(1,1.82,q+sin(d.y*143+d.z*5+_Time6*.008))*(1-smoothstep(.14,.39,d.y));
   sky=lerp(sky,float3(1,.838,.742),.18*cloud);
   float mixBay=coastWeight();
   if(mixBay>0)sky=lerp(sky,vespersSky(d,_Day6,_Time6),mixBay);
   return half4(sky,1);
 }
 ENDHLSL
 }
 }
}
