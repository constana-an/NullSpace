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
            float _Strength, _Edge, _Solid, _JoinGlow, _InkProgress, _Turn;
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
                return fixed4(c,lerp(ghostAlpha,1,_Solid));
            }
            ENDCG
        }
    }
}
