Shader "NullSpace/ModelCity/Shadow penumbra across two registers" {
 Properties{
   _Pigment("Diffused shade",Color)=(.12,.16,.17,1)
   _EdgePaper("Ambient in the optical penumbra",Color)=(.27,.30,.28,1)
   _Breath("Legacy continuous optical-feather control, 1 preserves feathered live shadow",Range(0,1))=1
   _Strength("Original lower afterprint",Range(0,1))=.94
   _Solid("Only the original solved surface",Range(0,1))=0
   _Veil("Retained view of lower cut",Range(0,1))=.25
   _Turn("Opposite earned receiver",Range(0,1))=0
   _JoinGlow("Original engaged light",Range(0,1))=0
   _InkProgress("Original optical easing",Range(0,1))=1
 }
 SubShader {
  Tags {"Queue"="Transparent+8" "RenderType"="Transparent" "IgnoreProjector"="True"}
  Pass {
    ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha Cull Back
    CGPROGRAM
    #pragma vertex vert
    #pragma fragment frag
    #include "UnityCG.cginc"
    float4 _Pigment,_EdgePaper;
    float _Strength,_Solid,_Veil,_Turn,_JoinGlow,_InkProgress,_Breath;
    struct A {float4 p:POSITION; float2 uv:TEXCOORD0;};
    struct B {float4 p:SV_POSITION; float2 uv:TEXCOORD0;};
    B vert(A i){B o;o.p=UnityObjectToClipPos(i.p);o.uv=i.uv;return o;}
    float littleWindow(float t,float a,float b,float s){
       return smoothstep(a-s,a+s,t)*(1-smoothstep(b-s,b+s,t));
    }
    fixed4 frag(B i):SV_Target{
       float y=saturate(i.uv.y);
       float reflected=lerp(_Turn,step(.5,y),_Solid);
       float t=lerp(y,1-y,reflected)*lerp(1,2,_Solid);
       float x=lerp(i.uv.x,1-i.uv.x,reflected);
       // Shared optical footprint measured from each real receiver. The longer
       // soft cut recurs when two separated prints become a supported span.
       float blade=.069*littleWindow(t,.31,.54,.073)+.023*littleWindow(t,.70,.84,.042);
       float side=min(1-x,x-blade);
       // The established true shadow-feather control is still meaningful:
       // 1 supplies the broad optical spread, 0 a narrow mechanical cut.
       float penumbra=smoothstep(lerp(.012,-.011,_Breath),lerp(.030,.120,_Breath),side);
       float core=smoothstep(.025,.172,side);
       float ends=smoothstep(0,.10,t)*lerp(1-smoothstep(.86,1,t),1,_Solid);
       float openAtActualBank=.97+.03*smoothstep(.11,.22,t);
       float thinContact=smoothstep(.00,.27,t)*(.035+.045*littleWindow(t,.295,.64,.16));
       float variation=.018*sin(31*y+8*x)+.012*cos(58*y-9*x);
       float opacity=lerp(_Strength*ends*penumbra*(.57+.43*core),
          lerp(.27, .986,core)*smoothstep(lerp(.009,-.019,_Breath),lerp(.030,.106,_Breath),side)*openAtActualBank,_Solid);
       // A traversable centre must not disappear into the lower well: hold
       // its denser optical core. Lateral contact still bleeds into the scene.
       opacity*=1-_Solid*_Veil*(.68+.32*core);
       if(_Solid>.5){
         float bank=(1-smoothstep(0,.14,t));
         opacity=lerp(opacity,.91*penumbra,bank*.74);
       }
       float briefBleed=_JoinGlow*.08*(1-core)*smoothstep(t-.12,t+.08,_InkProgress);
       fixed3 tone=lerp(_Pigment.rgb,_EdgePaper.rgb,.22*(1-core)+thinContact);
       float broadEdge=(1-core)*penumbra;
       tone+=variation*.32+briefBleed+_Solid*broadEdge*float3(.028,.022,.013);
       tone-=.008*littleWindow(t,.22,.68,.15)*core;
       return fixed4(tone,saturate(opacity));
    }
    ENDCG
  }
 }
}
