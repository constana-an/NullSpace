Shader "NullSpace/Opening/Window light"
{
    Properties { _Breeze("Local time",Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-15" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Breeze;
            CBUFFER_END
            struct In { float3 pos : POSITION; float2 uv : TEXCOORD0; float2 seed : TEXCOORD1; half4 color : COLOR; };
            struct Out { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 tint : COLOR; half particle : TEXCOORD1; };
            Out Vert(In v)
            {
                Out o;
                float3 world = TransformObjectToWorld(v.pos);
                o.tint = v.color;
                o.particle = v.seed.x > 0;
                o.uv = v.uv;
                if (v.seed.x > 0)
                {
                    float phase = v.seed.y * 41 + _Breeze * (.35 + .17 * v.seed.y);
                    world += float3(.081 * cos(phase), .142 * sin(phase), .041 * sin(2 * phase));
                    float3 eye = TransformWorldToView(world);
                    eye.xy += (v.uv * 2 - 1) * v.seed.x;
                    o.pos = mul(UNITY_MATRIX_P, float4(eye, 1));
                    o.tint.a *= (.58 + .42 * sin(phase + v.seed.y * 17)) * smoothstep(.35, 1.1, -eye.z);
                }
                else
                {
                    // Only the tips of the leaf shadows move. Their stems stay on the sill.
                    if (v.seed.x < 0)
                        world.xz += v.uv.y * .044 * sin(v.seed.y + _Breeze * .67) * float2(.42, 1);
                    o.pos = TransformWorldToHClip(world);
                }
                return o;
            }
            half4 Frag(Out i) : SV_Target
            {
                half2 q = i.uv * 2 - 1;
                half mask = i.particle > .5 ? saturate(1 - dot(q,q)) : 1 - smoothstep(.90, 1., abs(q.x));
                return half4(i.tint.rgb, i.tint.a * mask);
            }
            ENDHLSL
        }
    }
}
