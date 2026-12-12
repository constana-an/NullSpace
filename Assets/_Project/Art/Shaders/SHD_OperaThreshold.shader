Shader "NullSpace/Opera/Threshold"
{
    Properties { [HideInInspector] _Mood ("Street, exposure", Vector) = (0,0,0,0) }
    SubShader
    {
        Tags { "DisableBatching"="True" "Queue"="Transparent-16" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Mood;
            CBUFFER_END
            struct Varyings { float4 pos:SV_POSITION; float2 floor:TEXCOORD0; };
            Varyings Vert(float3 p:POSITION)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(p);
                o.floor = float2(p.x*4.9, (.5-p.y)*3.8);
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float2 p = i.floor;
                float z = p.y, x = abs(p.x);
                float falloff = 1 - smoothstep(.1, 3.75, z);
                float penumbra = .025 + z*.13;
                float edge = .65 + z*.21;
                float shaft = 1 - smoothstep(edge-penumbra,edge+penumbra,x);
                // A carpet edged in gilt, or two broken ribbons cast by the street lamps.
                float border = 1 - smoothstep(.012, .025+z*.038, abs(x-edge*.78));
                float grain = sin(p.x*86 + 2*sin(p.y*3)) * sin(31*p.x - p.y);
                float streak = abs(x - .34 - .12*z - grain*.021);
                float lamps = (1-smoothstep(.02,.14+z*.055,streak)) * (.72+.28*sin(36*z+grain*3));
                half3 warm = half3(.326,.044,.017) + border*half3(.195,.110,.027);
                half3 cold = half3(.023,.145,.312) + lamps*half3(.281,.257,.164);
                half3 spill = lerp(warm,cold,_Mood.x) * (shaft + .115*(1-smoothstep(.3,1.95,x)));
                // Contact below the plinths and door jambs is part of the same draw.
                float base = 1 - smoothstep(.30,.58,abs(x-1.86));
                float jamb = 1 - smoothstep(.055,.28,abs(x-.86));
                float contact = (base*.60+jamb*.39)*(1-smoothstep(.06,.43,z));
                return half4(spill * falloff * _Mood.y * (.85+.08*grain), contact * _Mood.y);
            }
            ENDHLSL
        }
    }
}
