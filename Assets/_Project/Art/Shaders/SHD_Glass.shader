// Window pane (GDD v1.1 Q7, Sprint 6A A5): faint tint that thickens at grazing angles so the glass reads as a
// surface, plus two flat Ivory diagonal highlight streaks (graphic-novel glass) so the window never reads as a grey
// frame. The room or sky behind stays clearly visible. Unlit, alpha blended, both faces (seen from either room).
// Streaks are in the pane's object space: _StreakParams = (direction slope, width, gap, offset).
Shader "NullSpace/SHD_Glass"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (0.96, 0.94, 0.91, 0.08)
        _RimColor ("Rim", Color) = (0.96, 0.94, 0.91, 0.45)
        _RimPower ("Rim Power", Range(0.5, 8)) = 3
        _StreakColor ("Highlight streak", Color) = (0.96, 0.94, 0.91, 0)
        _StreakParams ("Streak (slope, width, gap, offset)", Vector) = (0.8, 0.07, 0.16, 0.0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Glass"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _RimColor;
                half _RimPower;
                half4 _StreakColor;
                float4 _StreakParams;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                float3 normalOS : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewWS = GetWorldSpaceViewDir(positionWS);
                output.positionOS = input.positionOS.xyz;
                output.normalOS = input.normalOS;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half facing = abs(dot(normalize(input.normalWS), normalize(input.viewWS)));
                half rim = pow(max(1e-5h, 1.0h - facing), _RimPower);
                half4 color = lerp(_BaseColor, _RimColor, rim);

                // Along-pane coordinate: the horizontal object axis the pane's normal is not on.
                float3 p = input.positionOS;
                float along = abs(input.normalOS.x) > 0.5 ? p.z : p.x;
                float diag = along + p.y * _StreakParams.x + _StreakParams.w;
                float w = _StreakParams.y, gap = _StreakParams.z;
                // Average each painted stripe over the pixel footprint. At a grazing
                // angle both sides of a thin stripe can land inside the same pixel.
                float pixel = max(fwidth(diag), 1e-5);
                float2 centre = float2(diag, diag - (1.5 * w + gap));
                float2 radius = w * float2(1, .45);
                float2 right = min(centre + pixel * .5, radius);
                float2 left = max(centre - pixel * .5, -radius);
                float2 coverage = saturate((right - left) / pixel);
                float streak = coverage.x + coverage.y;
                color = lerp(color, _StreakColor, saturate(streak) * _StreakColor.a);
                return color;
            }
            ENDHLSL
        }
    }
}
