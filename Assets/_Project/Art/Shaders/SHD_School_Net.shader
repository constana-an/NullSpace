// Chapter 4 playground: the goal net (Editor/SchoolExterior.cs builds the mesh, Rendering/SchoolGoalNet.cs drives _Hit).
// Mesh: TEXCOORD0 = net coordinates in metres (diamond mesh drawn procedurally, _Cell metres per diamond), COLOR.a =
// how free the vertex is (0 on the frame and the ground pegs, 1 in the middle of a panel), NORMAL = the panel's outward
// direction. Vertex: a slow wind sway along the normal (two sines with a per-position phase) plus a decaying bulge
// round _Hit.xyz (w = strength) when the ball lands in it. Fragment: anti-aliased cords (fwidth), two-sided, blended,
// lit by a simple sky + sun term so the far panel reads darker than the near one. Presentation only.
Shader "NullSpace/SHD_School_Net"
{
    Properties
    {
        _Color ("Cord colour", Color) = (0.93, 0.93, 0.90, 1)
        _Cell ("Diamond size (m)", Float) = 0.12
        _Cord ("Cord width (fraction of a cell)", Range(0.01, 0.5)) = 0.09
        _Sway ("Wind sway (m)", Float) = 0.035
        _SwaySpeed ("Wind speed", Float) = 1.3
        _Hit ("Ball hit (xyz world, w strength)", Vector) = (0, -100, 0, 0)
        _SunDir ("Direction toward the sun", Vector) = (-0.408, 0.816, -0.408, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "SchoolNet"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Cell;
                half _Cord;
                float _Sway;
                float _SwaySpeed;
                float4 _Hit;
                float4 _SunDir;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half shade : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(input.positionOS.xyz);
                float3 n = normalize(TransformObjectToWorldNormal(input.normalOS));
                float free = input.color.a;
                float t = _Time.y * _SwaySpeed;
                float phase = dot(p, float3(0.9, 0.35, 0.7));
                float wind = sin(t + phase) * 0.65 + sin(t * 2.3 + phase * 1.7 + 1.3) * 0.35;
                float gust = 0.6 + 0.4 * sin(t * 0.21 + 0.7);
                p += n * (wind * gust * _Sway * free);
                // ball: a bulge outward round the hit point, fading with distance
                float d = length(p - _Hit.xyz);
                p += n * (_Hit.w * 0.35 * free * saturate(1.0 - d / 1.1));
                o.positionWS = p;
                o.positionCS = TransformWorldToHClip(p);
                o.uv = input.uv;
                float3 toSun = normalize(_SunDir.xyz);
                o.shade = (half)(0.68 + 0.18 * abs(n.y) + 0.32 * abs(dot(n, toSun)));
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // diamonds: the cell grid turned 45 degrees
                float2 q = input.uv / _Cell;
                q = float2(q.x + q.y, q.x - q.y) * 0.70710678;
                float2 g = abs(frac(q) - 0.5);                      // 0.5 on a cord
                float2 w = fwidth(q);
                float2 cover = smoothstep(0.5 - _Cord - w, 0.5 - _Cord + w, g);
                half a = max(cover.x, cover.y);
                // far away the cords average out to a light veil, not a moire
                float dist = length(_WorldSpaceCameraPos - input.positionWS);
                a = lerp(a, _Cord * 1.6, smoothstep(14.0, 40.0, dist));
                half3 c = _Color.rgb * input.shade;
                return half4(c, a * _Color.a);
            }
            ENDHLSL
        }
    }
}
