Shader "NullSpace/C8/P5/Twilight"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Varyings { float4 clip:SV_POSITION; float2 facade:TEXCOORD0; };
            Varyings Vert(float3 p:POSITION)
            {
                Varyings o;
                o.clip=TransformObjectToHClip(p);
                // Use facade coordinates so the inverted night garden inherits the light.
                o.facade=float2(p.x*20,8+p.y*12);
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float2 p=i.facade;
                float x=abs(p.x);
                float height=smoothstep(3.6,14,p.y);
                float3 ink=lerp(float3(.064,.121,.148),float3(.023,.032,.070),height);
                float2 bay=float2(x-3.94,p.y-8.8);
                float2 q=float2(bay.x,frac(bay.y/3.2+.5)*3.2-1.6);
                float eaves=smoothstep(1.13,1.6,abs(q.y));
                ink*=1-.45*eaves;
                float2 edge=abs(q)-float2(1.14,.83);
                float paper=1-smoothstep(-.012,.012,max(edge.x,edge.y));
                float glow=exp2(-2.9*dot(max(edge,0),max(edge,0)));
                float lit=.56+.27*cos(floor((p.y-4)/3.2)*2.6+sign(p.x));
                float light=lit*(1-.38*abs(q.y))*(1+.065*sin(p.x*12));
                float3 amber=float3(.88,.375,.113);
                float wash=exp2(-.19*(p.x*p.x+.34*(p.y-6)*(p.y-6)));
                float3 color=ink+amber*(.31*wash+.12*glow*light);
                if (p.y>4 && p.y<13.6)
                    color=lerp(color,amber*light+float3(.08,.047,.024),paper);
                return half4(color,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
