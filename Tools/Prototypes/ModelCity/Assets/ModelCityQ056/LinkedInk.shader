Shader "NullSpace/ModelCity/LinkedProjection"
{
    Properties
    {
        _Ink ("Cold Ink", Color) = (0.12,0.18,0.21,1)
        _Bone ("Raw ink edge", Color) = (0.4,0.47,0.46,1)
        _Strength ("Opacity", Range(0,1)) = .94
        _Edge ("Feather width", Range(.01,.35)) = .14
        _Solid ("Physical surface only after real support", Range(0,1)) = 0
        _JoinGlow ("Brief raking sheen after engagement", Range(0,1)) = 0
        _InkProgress ("Print settles from both shoes", Range(0,1)) = 1
        _Turn ("Projection orientation", Range(0,1)) = 0
        _Breath ("Alternate soft linked ink", Range(0,1)) = 0
        _Study ("Opt in tonal print study", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent+8" "RenderType"="Transparent" "IgnoreProjector"="True" }
        LOD 100
        Pass
        {
            ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha Cull Back
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata { float4 vertex:POSITION; float2 uv:TEXCOORD0; };
            struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            float4 _Ink, _Bone;
            float _Strength, _Edge, _Solid, _JoinGlow, _InkProgress, _Turn, _Breath, _Study;
            v2f vert(appdata v) { v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.uv;return o; }
            float hash(float2 h) {
                h=frac(h*float2(.1031,.11369));h+=dot(h,h.yx+19.19);
                return frac(h.x*h.y);
            }
            fixed4 frag(v2f i):SV_Target
            {
                float2 uv=saturate(i.uv);
                float x=lerp(uv.x,1-uv.x,_Turn);
                float halfx=lerp(x,1-x,step(.5,uv.y)*_Solid);
                float tip=2*min(uv.y,1-uv.y);
                float outer=2*min(x,1-x);
                float aa=max(.0015,fwidth(halfx));
                float sideline=smoothstep(.089-aa,.095+aa,halfx)*(1-smoothstep(.102-aa,.121+aa,halfx));
                // Same asymmetric coarse fold in the two ink pieces and the supported plane. It stops short of center.
                float foldLength=lerp(1-uv.y,abs(uv.y-.5)*2,_Solid);
                float shoulder=sideline*smoothstep(.15,.33,foldLength);
                float edge=1-smoothstep(.06,.18,outer);
                float dither=hash(floor(uv*float2(129,486)))-.55;
                float broad=sin(9*uv.y+3.5*halfx)*.007+sin(16*halfx+5*uv.y)*.003;
                float seam=(1-smoothstep(.001,.022,abs(uv.y-.5)))*_Solid;
                float arrival=smoothstep(_InkProgress-.13,_InkProgress+.03,tip);
                fixed3 c=_Ink.rgb+broad+dither*.012;
                c=lerp(c,_Bone.rgb,.22*edge+.20*shoulder);
                c+=float3(.08,.068,.045)*shoulder*_JoinGlow*arrival*_Solid;
                c-=float3(.018,.023,.026)*seam;
                // Walking support is seen immediately at full width. Only the fine sheen settles; never the geometry.
                float ghostAlpha=_Strength*smoothstep(0,_Edge,outer)*smoothstep(0,.13,tip);
                // The cloned study materials opt into the same bent shade footprint on both planes.
                // Its inner band still reads as an unbroken walkable surface after the mechanical join.
                // No new projection or physics object is created by the shade.
                float edgeOffset=.018*sin(37*uv.y)+.012*sin(89*uv.y+6*x);
                float edgeDistance=min(x,1-x);
                float feather=smoothstep(.002,.057,edgeDistance+edgeOffset);
                float fold=1-smoothstep(.015,.044,abs(halfx-(.089+.014*sin(19*foldLength))));
                float trace=fold*smoothstep(.05,.16,foldLength)*(1-smoothstep(.54,.85,foldLength));
                float colorGrain=(.0025*cos(31*uv.y+18*halfx)+.007*dither);
                fixed3 softInk=lerp(_Ink.rgb,_Bone.rgb,(1-feather)*.12+trace*.094)+colorGrain;
                float oldAlpha=lerp(ghostAlpha,1,_Solid);
                float newAlpha=lerp(_Strength*feather*smoothstep(0,.12,tip),(.61+.37*feather),_Solid);
                // The new optical material removes the card-like bowed edge. Lower traces soak
                // into their real sheet, while only the original raised, supported span has a dense core.
                float wideFeather=smoothstep(.002,.104,min(x,1-x)+edgeOffset*.26);
                float ends=smoothstep(0,.075,tip);
                float diffuse=_Strength * wideFeather * ends;
                float core=.60+.382*wideFeather;
                float band=.012*trace+.0045*dither;
                fixed3 paperPrint=lerp(_Ink.rgb,_Bone.rgb,.18*(1-wideFeather)+.045*trace)+band;
                return fixed4(lerp(lerp(c,softInk,_Breath),paperPrint,_Study),
                              lerp(lerp(oldAlpha,newAlpha,_Breath),lerp(diffuse,core,_Solid),_Study));
            }
            ENDCG
        }
    }
}
