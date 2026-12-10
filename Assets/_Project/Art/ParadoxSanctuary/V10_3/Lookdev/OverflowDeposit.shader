Shader "NullSpace/Paradox Walk/Overflow Deposit"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-3" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half fog : TEXCOORD1; };
            Varyings Vert(float4 position : POSITION)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(position.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                // The old spill ran down one shoulder of the arch and across the cap.
                float across = -i.positionWS.z;
                float h = i.positionWS.y + 4.5;
                float depth = -i.positionWS.x - 23.5;
                float grain = sin(h*27 + depth*13) * sin(across*32 + depth*19);
                float center = .61 + .30*smoothstep(.38, 1.64, h) + .055*sin(h*6 + depth);
                float width = .17 + .11*smoothstep(.25, 1.42, h);
                float d = abs(across-center) + .021*grain;
                float streak = 1 - smoothstep(width*.55, width, d);
                float rim = 1 - smoothstep(.018, .060, abs(d-width*.64));
                float opacity = (.49*streak + .35*rim) * smoothstep(.12,.45,h);
                half3 color = lerp(half3(.32,.31,.235),half3(.59,.56,.43),rim);
                return half4(MixFog(color,i.fog),opacity);
            }
            ENDHLSL
        }
    }
}
