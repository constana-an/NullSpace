Shader "NullSpace/Opera/Light motes"
{
    Properties { [HideInInspector] _Mood ("Street, exposure", Vector) = (0,0,0,0) }
    SubShader
    {
        Tags { "Queue"="Transparent+2" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "DisableBatching"="True" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Mood;
            CBUFFER_END
            struct Varyings { float4 pos:SV_POSITION; float2 corner:TEXCOORD0; float gain:TEXCOORD1; };
            Varyings Vert(float3 p:POSITION, float2 uv:TEXCOORD0, float2 seed:TEXCOORD1)
            {
                Varyings o;
                float phase = _Time.y*(.56+seed.x*.28)+seed.y*37;
                p.xz += float2(sin(phase),cos(phase*.61)) * .114;
                p.y += sin(phase*.42) * .19;
                float3 eye = TransformWorldToView(TransformObjectToWorld(p));
                float size = (.0025+.004*seed.x)*clamp(-eye.z*.34,1,2.5);
                o.corner=uv*2-1;
                eye.xy += o.corner*size;
                o.pos=mul(UNITY_MATRIX_P,float4(eye,1));
                // Follow the expanding pool of light, leaving the unlit stage clear.
                float radius = lerp(.13,1.5,_Mood.y) * (1.12-.20*p.y);
                float lit = 1-smoothstep(.35*radius,radius,length(float2(p.x,(p.z-3.14)*.76)));
                o.gain = lit * smoothstep(.45,1.4,-eye.z) * (1-smoothstep(7,12,-eye.z))
                       * (.28+.25*sin(phase*1.3)) * _Mood.y;
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                half alpha = saturate(1-dot(i.corner,i.corner));
                return half4(lerp(half3(1,.75,.36),half3(.52,.8,1),_Mood.x)*alpha*alpha*i.gain,0);
            }
            ENDHLSL
        }
    }
}
