// A sealed door that reads as a lit room behind it (decision 2026-12-11, ch1 finale review v2: 06's shed doors with the
// warm hall of 1-02 inside). Interior mapping: the view ray continues through the door plane into an imagined box room
// (floor, side walls, back wall, ceiling) lit warm from low down: the floor brightest and most saturated near the door,
// walls fading towards the top, plus the open membrane's warm edge glow round the opening. Unlit, HDR (the floor peaks
// well above a sunlit wall). Door frame per material: centre, outward normal (towards the viewer side), half extents.
// Hand-written HLSL for URP (no Shader Graph).
Shader "NullSpace/SHD_DoorGlow"
{
    Properties
    {
        _DoorCenter ("Opening centre (world)", Vector) = (0, 1.1, 0, 0)
        _DoorOut ("Outward normal: towards the viewer (world)", Vector) = (0, 0, -1, 0)
        _DoorHalf ("Opening half width / half height (m)", Vector) = (1.1, 1.1, 0, 0)
        _RoomWidth ("Room half width / door half width", Float) = 2.2
        _RoomHeight ("Room height / opening height", Float) = 1.5
        _RoomDepth ("Room depth (m)", Float) = 5
        _FloorNear ("Floor at the door", Color) = (1.0, 0.70, 0.46, 1)
        _FloorFar ("Floor far back", Color) = (0.86, 0.52, 0.36, 1)
        _WallLow ("Walls at the floor", Color) = (0.98, 0.66, 0.47, 1)
        _WallHigh ("Walls at the top", Color) = (0.55, 0.36, 0.33, 1)
        _Ceiling ("Ceiling", Color) = (0.42, 0.29, 0.30, 1)
        _Exposure ("Exposure (HDR)", Float) = 1.6
        _EdgeColor ("Edge glow", Color) = (0.99, 0.80, 0.62, 1)
        _EdgeGlow ("Edge glow strength", Float) = 1.4
        _EdgeWidth ("Edge width (m)", Float) = 0.08
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Name "DoorGlow"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _DoorCenter;
                float4 _DoorOut;
                float4 _DoorHalf;
                float _RoomWidth;
                float _RoomHeight;
                float _RoomDepth;
                half4 _FloorNear;
                half4 _FloorFar;
                half4 _WallLow;
                half4 _WallHigh;
                half4 _Ceiling;
                half _Exposure;
                half4 _EdgeColor;
                half _EdgeGlow;
                float _EdgeWidth;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(_DoorOut.xyz);
                float3 up = float3(0, 1, 0);
                float3 t = normalize(cross(up, n));
                float3 rel = i.positionWS - _DoorCenter.xyz;
                float2 half2 = _DoorHalf.xy;
                // door-plane coordinates (x across, y up, origin = opening centre); room depth runs along -n
                float2 p = float2(dot(rel, t), dot(rel, up));
                float3 v = normalize(i.positionWS - GetCameraPositionWS());
                float3 d = float3(dot(v, t), dot(v, up), max(-dot(v, n), 1e-3));
                float w = half2.x * _RoomWidth;
                float floorY = -half2.y, ceilY = -half2.y + 2.0 * half2.y * _RoomHeight;
                float tx = ((d.x > 0 ? w : -w) - p.x) / (abs(d.x) > 1e-4 ? d.x : 1e-4);
                float ty = d.y < 0 ? (floorY - p.y) / d.y : (ceilY - p.y) / max(d.y, 1e-4);
                float tz = _RoomDepth / d.z;
                float hit = min(tx, min(ty, tz));
                float3 h = float3(p + d.xy * hit, d.z * hit); // hit point: across, up, depth
                float hu = saturate((h.y - floorY) / (ceilY - floorY)); // 0 floor .. 1 ceiling
                float depth = saturate(h.z / _RoomDepth);
                half3 col;
                if (hit == ty && d.y < 0)
                {
                    // floor: a warm pool brightest just inside the door, fading back and towards the sides
                    float pool = exp(-h.z * 0.45) * (1.0 - 0.35 * saturate(abs(h.x) / w));
                    col = lerp(_FloorFar.rgb, _FloorNear.rgb, pool) * (0.75 + 0.65 * pool);
                }
                else if (hit == ty)
                    col = _Ceiling.rgb * (1.0 - 0.3 * depth);
                else
                {
                    half3 wall = lerp(_WallLow.rgb, _WallHigh.rgb, smoothstep(0.0, 0.85, hu));
                    // side walls a little darker than the back wall, darker further back
                    col = hit == tx ? wall * (0.82 - 0.25 * depth) : wall * 0.95;
                }
                col *= _Exposure;
                // the open membrane's warm edge glow round the opening (not along the sill)
                float edge = min(half2.x - abs(p.x), half2.y - p.y);
                col += _EdgeColor.rgb * _EdgeGlow * exp(-max(edge, 0) / max(_EdgeWidth, 1e-3));
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
