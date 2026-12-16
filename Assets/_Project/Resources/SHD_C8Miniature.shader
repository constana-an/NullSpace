Shader "NullSpace/C8/Miniature"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            float4 _Ink; // sRGB albedo. Negative w uses baked artisan colours.
            float4 _Finish; // gilt, cube edge, cutaway, lantern
            float4 _Section;
            TEXTURE2D(_Sprays); SAMPLER(sampler_Sprays);
            float _Pine;
            struct V {
                float4 p:SV_POSITION;
                float3 world:TEXCOORD0;
                float3 n:TEXCOORD1;
                float3 local:TEXCOORD2;
                float3 tint:COLOR; float2 uv:TEXCOORD3;
            };
            V Vert(float3 p:POSITION, float3 n:NORMAL, float4 tint:COLOR, float2 uv:TEXCOORD0)
            {
                V o;
                o.world=TransformObjectToWorld(p);
                o.p=TransformWorldToHClip(o.world);
                o.n=TransformObjectToWorldNormal(n);
                o.local=p;
                o.tint=tint.rgb; o.uv=uv;
                return o;
            }
            float noise(float2 p)
            {
                float3 v=frac(p.xyx*float3(.1031,.1030,.0973));
                v+=dot(v,v.yzx+33.33);
                return frac((v.x+v.y)*v.z);
            }
            half4 Frag(V i):SV_Target
            {
                float3 pos=i.world;
                float3 n=normalize(i.n);
                if(_Finish.z>.5){
                    float3 q=pos-_Section.xyz;
                    if(q.x>.23 && q.x<9.77 && (q.y>2.84 || (q.z<0 && q.y>.19))) discard;
                }
                float3 v=GetWorldSpaceNormalizeViewDir(pos);
                n*=dot(n,v)<0?-1:1;
                float3 col=_Ink.w<0?i.tint:_Ink.rgb;
                if (_Pine>.5)
                {
                    half4 sprig=SAMPLE_TEXTURE2D(_Sprays,sampler_Sprays,i.uv);
                    clip(sprig.a-.37);
                    col*=.45+.48*sprig.r+.34*i.tint.r;
                }
                float2 st=(pos.xz+float2(.61,.83)*pos.y);
                float grit=noise(floor(st*128));
                float vein=sin(24*st.x+9*sin(st.y*6)+3*sin(st.x*19+st.y*22));
                float rim=pow(1-saturate(dot(n,v)),3);
                float3 light=normalize(float3(-.48,.84,-.29));
                float lambert=saturate(dot(n,light));
                float edge=0;
                if(_Finish.y>.5){
                    float3 sides=.5-abs(i.local);
                    float3 width=sides/max(fwidth(i.local),.00001);
                    float m=max(min(width.x,width.y),min(max(width.x,width.y),width.z));
                    edge=1-smoothstep(.05,1.4,m);
                }
                float shadow=MainLightRealtimeShadow(TransformWorldToShadowCoord(pos));
                float gloss=pow(saturate(dot(n,normalize(light+v))),14.);
                float3 lit=col*(float3(.47,.58,.62)+float3(.84,.66,.43)*lambert*(.24+.76*shadow));
                lit+=float3(1,.82,.53)*(.12*gloss+.12*rim+.12*edge);
                float shine=.5+.5*cos(2.4*pos.x+pos.z-_Time.y*1.24);
                lit=lerp(lit,lit*float3(1.2,1.02,.82)+float3(1,.66,.23)*(.063+.21*rim+.14*edge+.06*shine),_Finish.x);
                lit+=.037*(grit-.5)+.018*vein;
                lit*=.91+.09*shadow;
                lit=lerp(lit,float3(1.05,.81,.39)+.12*vein,_Finish.w);
                return half4(SRGBToLinear(saturate(lit)),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
