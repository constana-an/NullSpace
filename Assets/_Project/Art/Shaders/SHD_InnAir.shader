Shader "NullSpace/Inn/Air"
{
    Properties
    {
        _Puff ("Steam", 2D) = "white" {}
        [HideInInspector] _BathScreens ("Window centre and spacing", Vector) = (0,0,0,1.5)
        _Breeze ("Local clock", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+12" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Puff);
            SAMPLER(sampler_Puff);
            CBUFFER_START(UnityPerMaterial)
                float4 _BathScreens;
                float _Breeze;
            CBUFFER_END
            half4 _SnowInnActSnowTint, _SnowInnActWarm;
            struct V { float3 p : POSITION; float2 uv : TEXCOORD0; float2 seed : TEXCOORD1; };
            struct F { float4 p : SV_POSITION; float3 tex : TEXCOORD0; half4 tint : COLOR; };

            F Vert(V v)
            {
                F o;
                float3 p = TransformObjectToWorld(v.p);
                float2 q = 2 * v.uv - 1;
                float n = frac(v.seed.x), phase = v.seed.y, t = _Breeze;
                float kind = floor(v.seed.x);
                float angle = phase * 6.283 + t * (.69 + .25 * n);
                float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz;
                half3 ice = lerp(half3(.81,.9,1), _SnowInnActSnowTint.rgb, .36 * _SnowInnActSnowTint.a);
                if (kind < .5)
                {
                    float life = frac(phase + t * (.115 + .11 * n));
                    float gust = sin(t * .98 + p.z * .45);
                    p.y += (0.5 - life) * 5.96;
                    p.xz += float2((life - .5) * .94 + gust * .32, .21 * sin(angle * 1.9));
                    float radius = .010 + .017 * n * n;
                    p += radius * (right * (q.x - q.y * .22) + up * q.y * 1.23);
                    o.tint = half4(ice, .78 * saturate(min(life, 1 - life) * 11));
                }
                else if (kind < 1.5)
                {
                    float life = frac(phase + t * .28);
                    p.x += 2.5 * life - 1.25;
                    p.y += .06 * sin(angle);
                    p += right * q.x * .93 + up * q.y * .19;
                    o.tint = half4(ice, .123 * sin(3.14159 * life));
                }
                else if (kind < 2.5)
                {
                    float life = frac(phase + t * (.18 + n * .12));
                    float radius = .32 + .54 * life;
                    p.y += -.045 + life * (.91 + .45 * n);
                    p.xz += life * float2(.38 * sin(angle * 1.4) + .12, .22 * cos(angle));
                    p += radius * (right * (q.x * (1.38 - .86 * n) + .45 * q.y * sin(angle)) + up * q.y * (.77 + n));
                    half3 vapour = lerp(half3(1,.75,.49) * (1 + _SnowInnActWarm.rgb), ice, life);
                    o.tint = half4(vapour, .095 * smoothstep(0,.13,life) * (1 - smoothstep(.22,1,life)));
                }
                else
                {
                    // Confine the moving glints to rays reflected into the five south windows.
                    float3 ray = p - GetCameraPositionWS();
                    float travel = max(0, p.z - _BathScreens.z) / max(.18, -ray.z);
                    float2 pane = p.xy - _BathScreens.xy + float2(ray.x, -ray.y) * travel;
                    float pitch = max(.1, _BathScreens.w);
                    float bay = abs(frac(pane.x / pitch + .5) - .5) * pitch;
                    float window = (1 - smoothstep(.36,.67,bay)) * (1 - smoothstep(.32,.71,abs(pane.y)))
                                 * (1 - smoothstep(3.32,3.72,abs(pane.x))) * smoothstep(.1,.55,-ray.z);
                    p.xz += float2(q.x * (.13 + .12 * n), .064 * q.y + .024 * sin(angle * 2));
                    p.y += .012;
                    o.tint = half4(1,.67,.31,window * (.045 + .03 * sin(angle * 2)));
                }
                float distanceToEye = distance(p, GetCameraPositionWS());
                o.tint.a *= smoothstep(.52, 1.65, distanceToEye) * (1 - smoothstep(17, 27, distanceToEye));
                o.p = TransformWorldToHClip(p);
                o.tex = float3(v.uv, kind);
                return o;
            }

            half4 Frag(F i) : SV_Target
            {
                float2 v = 2 * i.tex.xy - 1;
                half a = 1 - smoothstep(.18, 1, dot(v,v));
                if (i.tex.z > .5 && i.tex.z < 2.5)
                {
                    half density = SAMPLE_TEXTURE2D(_Puff,sampler_Puff,i.tex.xy).a;
                    a *= (.27 + .73 * density) * (1 - saturate(dot(v,v)));
                }
                return half4(i.tint.rgb, i.tint.a * a);
            }
            ENDHLSL
        }
    }
}
