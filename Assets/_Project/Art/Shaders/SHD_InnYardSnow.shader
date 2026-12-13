// A thin modulation over the two YARD snow slabs. Multiply the actual lit surface
// so the dusk/night grade and the shadow of a moving object remain visible.
Shader "NullSpace/Inn/YardSnow"
{
    Properties
    {
        _Detail ("Snow swell and mottle", 2D) = "gray" {}
        _HalfSize ("Wall positions", Vector) = (10,10,0,0)
        _Lanterns ("Stone lanterns, room XZ", Vector) = (0,0,0,0)
        _Corner ("South-east lantern, room XZ", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-30" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            ColorMask RGB
            ZWrite Off
            Blend DstColor Zero
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _HalfSize, _Lanterns, _Corner;
            CBUFFER_END
            TEXTURE2D(_Detail);
            SAMPLER(sampler_Detail);

            struct Out { float4 position : SV_POSITION; float2 metres : TEXCOORD0; };
            Out Vert(float3 p : POSITION)
            {
                Out o;
                o.position = TransformObjectToHClip(p);
                o.metres = p.xz;
                return o;
            }

            // Low drift on the lee side, warmer underneath the hood, compacted at the stone foot.
            half3 Lantern(float2 d, float rough)
            {
                float radius = length(d);
                float lee = length((d - float2(.19,.13)) * float2(.84,1.16)) + rough * .11;
                half crest = 1 - smoothstep(.025,.28,abs(lee-.46));
                half contact = 1 - smoothstep(.22,.5,radius + rough*.04);
                half spill = 1 - smoothstep(.15,1.55,radius + rough*.14);
                return half3(.28,.105,-.065)*spill + half3(.11,.12,.15)*crest - half3(.43,.38,.28)*contact;
            }

            half4 Frag(Out i) : SV_Target
            {
                float2 p = i.metres;
                float aa = min(.85, 10*length(fwidth(p)));
                float4 grain = SAMPLE_TEXTURE2D(_Detail,sampler_Detail,p*.19);
                float rough = (grain.r-.5)*.55 + (grain.a-.5)*1.45;
                float2 wall = _HalfSize.xy - abs(p);
                float bank = min(wall.x,wall.y) + rough*.48 + .12*sin(p.x*1.7+p.y*1.2);
                half foot = 1 - smoothstep(.04,.78,bank);
                half lip = 1 - smoothstep(.03,.49,abs(bank-.88));
                half3 gain = half3(.91,.965,1.045) + rough*.067;
                gain += half3(.12,.115,.105)*lip - half3(.32,.26,.16)*foot;
                gain += Lantern(p-_Lanterns.xy,rough) + Lantern(p-_Lanterns.zw,rough)
                      + Lantern(p-_Corner.xy,rough);

                // Worn approach to the east face of the standing gate. Kept separate
                // from the playable lamp trails: shallow alternating scuffs, no glow.
                if (p.y < -2.6 && p.y > -9.35 && abs(p.x-1.4)<2)
                {
                    float k = (p.y+8.5)/.42;
                    float bend = saturate((k-9)/3);
                    float axis = .90 + .33*sin(.25*k) + 1.22*bend*bend;
                    float slope = .20*cos(.25*k)+1.94*bend;
                    float x = (p.x-axis)*rsqrt(1+slope*slope);
                    float edge = abs(x) + rough*.13;
                    float span = smoothstep(-1.9,.4,k)*(1-smoothstep(11.6,13.65,k));
                    float pressed = 1-smoothstep(.13,.58,edge);
                    float ridge = 1-smoothstep(.01,.19,abs(edge-.51));
                    float stepId = floor(k+.5);
                    float side = frac(stepId*.5)*4-1;
                    float2 q = float2(x-side*.118,(k-stepId)*.42);
                    q.x += q.y*side*.13 + .019*sin(stepId*4.7);
                    float sole = length(q*float2(10.4,5.8)) + rough*.43;
                    float scuff = 1-smoothstep(.47-aa,1.14+aa,sole);
                    float rim = 1-smoothstep(.02,.34+aa,abs(sole-1.04));
                    gain += span * (.075*ridge - half3(.155,.135,.11)*pressed
                                - half3(.32,.29,.245)*scuff + .13*rim*saturate(4*q.y+.5));
                }
                return half4(gain,1);
            }
            ENDHLSL
        }
    }
}
