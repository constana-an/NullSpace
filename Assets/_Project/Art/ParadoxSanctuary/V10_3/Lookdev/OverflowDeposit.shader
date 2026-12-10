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

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half fog : TEXCOORD1;
                half pavement : TEXCOORD2;
            };

            Varyings Vert(float4 position : POSITION, half4 color : COLOR)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(position.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                o.pavement = color.r;
                return o;
            }

            float MineralGrain(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f*f*(3-2*f);
                float4 corners = float4(0, 1, 57, 58) + dot(cell, float2(1, 57));
                float4 samples = frac(sin(corners)*43758.5453);
                return lerp(lerp(samples.x, samples.y, f.x), lerp(samples.z, samples.w, f.x), f.y);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // Survey axes in metres. The spill crosses the left shoulder, pools at
                // the foot and bends back towards the existing drain in the paving.
                float along = -i.positionWS.x - 23.5;
                float across = -i.positionWS.z;
                float height = i.positionWS.y + 4.5;
                float2 surface = float2(across, height + along);
                float patches = MineralGrain(surface * float2(8, 5));
                float detailFade = 1-smoothstep(.25, .9, max(fwidth(surface.x), fwidth(surface.y))*32);
                float grain = (patches-.5) + detailFade * (MineralGrain(surface*32)-.5)*.48;
                float shoulder = .51 + .51*smoothstep(.32, 1.78, height);
                float archWidth = .20 + .17*smoothstep(.2, 1.4, height);
                float bend = smoothstep(.25, 2.16, along);
                float pavementCenter = .42 + .84*bend - .26*sin(bend*PI);
                float pavementWidth = lerp(.41, .12, bend) + .1*sin(bend*PI);
                float width = lerp(archWidth, pavementWidth, i.pavement);
                float center = lerp(shoulder, pavementCenter, i.pavement);
                float taper = lerp(1, smoothstep(-.29, .20, along) * (1-smoothstep(1.72, 2.25, along)), i.pavement);
                float signedDistance = across - center + .10*grain;
                float fraction = abs(signedDistance)/width;
                float coverage = (1-smoothstep(.74, 1.06, fraction)) * taper;
                // A wet centre leaves more of the original masonry exposed. Salt gathers
                // in broken tide lines where the spill dried, including around the pool.
                float rim = 1-smoothstep(.035, .17, abs(fraction-.72));
                float innerRim = 1-smoothstep(.02, .09, abs(fraction-.39));
                float brokenSalt = (rim + .48*innerRim) * smoothstep(.22,.75,patches);
                float archBody = lerp(.34, .68, patches);
                float floorBody = lerp(.17, .48, patches);
                float opacity = coverage*saturate(lerp(archBody, floorBody, i.pavement) + .36*brokenSalt);
                half3 ochre = half3(.35, .205, .105);
                half3 calcite = half3(.62, .54, .37);
                half3 mineral = lerp(ochre, calcite, saturate(brokenSalt+.18*patches));
                return half4(MixFog(mineral, i.fog), opacity);
            }
            ENDHLSL
        }
    }
}
