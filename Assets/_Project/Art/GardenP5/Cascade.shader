Shader "NullSpace/C8/P5/Cascade"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #include "C8Mist.hlsl"
            struct Varyings { float4 clip:SV_POSITION; float4 data:TEXCOORD0; };
            Varyings Vert(float3 p:POSITION, float4 c:COLOR)
            {
                Varyings o;
                o.clip=TransformObjectToHClip(p);
                o.data=c;
                return o;
            }

            half4 Frag(Varyings i):SV_Target
            {
                // RG runs across and down the sheet. B selects water, foam or spray.
                float2 uv=i.data.xy;
                float t=_Time.y;
                float phase=i.data.w*27;
                float3 white=float3(.89,.965,.911);
                if(i.data.z>.5)
                {
                    float2 p=uv*2-1;
                    float d=length(p);
                    float boil=sin(p.x*17+t*3.8)*cos(p.y*13-t*4.6)+.5*sin(p.x*35+p.y*17+t*6);
                    if(i.data.z>.9)
                    {
                        float haze=1-smoothstep(.06,.96,d+.061*boil);
                        return half4(white,haze*(.34+.11*boil));
                    }
                    float ring=sin(31*d-6.7*t+boil*.54);
                    float foam=(1-smoothstep(.19,.91,d+.11*boil))*(.52+.18*boil);
                    foam+=.167*smoothstep(.62,1,ring)*(1-smoothstep(.49,.99,d));
                    return half4(white,saturate(foam));
                }
                // Quadratically spaced rows follow the accelerating fall.
                float u=uv.x+.011*sin(phase+uv.y*14-t*3)+.008*sin(uv.y*51-t*7);
                float v=uv.y-t*.53;
                float rivulet=CloudNoise(float2(21*u+phase,v*4));
                float thread=(rivulet-.5)*2.8+.41*cos(u*103-v*6)+.22*sin(u*177+v*26);
                float beads=sin(v*25+phase+3*sin(15*u))*.5+.5;
                float edge=smoothstep(.0,.19,min(uv.x,1-uv.x)+.053*thread);
                float air=saturate(.28+.29*thread+.29*beads+.19*uv.y);
                float fade=smoothstep(0,.085,uv.y)*(1-smoothstep(.985,1,uv.y));
                return half4(lerp(float3(.052,.214,.234),white,air),edge*fade*(.28+.64*air));
            }
            ENDHLSL
        }
    }
}
