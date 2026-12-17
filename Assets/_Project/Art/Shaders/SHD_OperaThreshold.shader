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
                float pixel = max(fwidth(p.x), fwidth(p.y));
                float penumbra = max(pixel, .035 + z*.13);
                float edge = .93 + z*.16;
                float shaft = 1 - smoothstep(edge-penumbra,edge+penumbra,x);
                // First GO: the red carpet still reaches 113. Second GO: a closed curtain cannot
                // cast the former door-wide shaft; only the hem and the off-centre seam let light out.
                float border = 1 - smoothstep(.012, .036+z*.038+pixel, abs(x-edge*.78));
                float grain = sin(p.x*86 + 2*sin(p.y*3)) * sin(31*p.x - p.y)
                            * (1-smoothstep(.012,.035,pixel));
                float folds = .86 + .14*cos(8*p.x - 1.4*z);
                half3 warm = half3(.423,.043,.022)*folds + border*half3(.26,.14,.035);
                float hem = shaft * exp(-z*3.75) * (.89 + .11*cos(19.99*p.x));
                float seamX = p.x+.205 + .12*z + grain*.005;
                float seamPenumbra = max(pixel, .028+z*.063);
                float seam = 1-smoothstep(.043, .043+seamPenumbra,abs(seamX));
                seam *= exp(-z*1.08);
                half3 cold = half3(.070,.142,.249)*hem + half3(.115,.181,.296)*seam;
                half3 spill = lerp(warm*(shaft + .115*(1-smoothstep(.3,1.95,x))),cold,_Mood.x);
                // Contact below the plinths and door jambs is part of the same draw.
                float base = 1 - smoothstep(.30,.58,abs(x-1.86));
                float jamb = 1 - smoothstep(.085,.27,abs(x-1.20));
                // A narrow warm reflection from the worn metal lip in both states.
                spill += half3(.188,.10,.036) * exp(-abs(z-.18)*8) * (1-smoothstep(.92,1.11,x));
                float contact = (base*.67+jamb*.49)*(1-smoothstep(.06,.57,z));
                return half4(spill * falloff * _Mood.y * (.85+.08*grain), contact * _Mood.y);
            }
            ENDHLSL
        }
    }
}
