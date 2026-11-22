// Chapter 5 Boullée door membrane (A4; Editor/BoulleeDoorStyle.cs sets the RoomGraphManager's membrane materials, the
// runtime swaps them by state as for every style, contract unchanged). Drawn on the gameplay membrane box (a unit cube
// scaled to the opening: the thin axis is found from the object's scale, "up" is the scaled axis closest to world up).
//   _State 0  open (connected): a luminous alabaster veil — warm light through thin stone, slow drifting folds and
//             faint veins, brightest in the middle; its edge darkens where it is seated in the bronze frame's rebate
//   _State 1  sealed: a dark polished stone panel with an inset fielded border (a stone door, solid)
//   _State 2  offline (connected but unpowered): a dim, cold veil
// Hand-written HLSL (project rule: no Shader Graph). SRP Batcher compatible.
Shader "NullSpace/SHD_Boullee_Membrane"
{
    Properties
    {
        _State ("0 open, 1 sealed, 2 offline", Float) = 0
        _Glow ("Open veil colour (HDR)", Color) = (0.66, 0.58, 0.46, 1)
        _Vein ("Open veil vein colour", Color) = (0.95, 0.78, 0.60, 1)
        _Stone ("Sealed stone colour", Color) = (0.045, 0.041, 0.037, 1)
        _Offline ("Offline veil colour", Color) = (0.10, 0.11, 0.13, 1)
        _Rebate ("Rebate shadow width (m)", Float) = 0.11
        _Exposure ("Exposure", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Name "BoulleeMembrane"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _State;
                half4 _Glow;
                half4 _Vein;
                half4 _Stone;
                half4 _Offline;
                float _Rebate;
                half _Exposure;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 face : TEXCOORD0;      // xy = metres across / up from the centre, zw = half width / height
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                float3 c0 = unity_ObjectToWorld._m00_m10_m20, c1 = unity_ObjectToWorld._m01_m11_m21, c2 = unity_ObjectToWorld._m02_m12_m22;
                float3 len = float3(length(c0), length(c1), length(c2));
                float3 upness = float3(abs(c0.y) / len.x, abs(c1.y) / len.y, abs(c2.y) / len.z);
                // thin axis = smallest scale; up = the remaining axis closest to world up; across = the other
                int thin = len.x <= len.y && len.x <= len.z ? 0 : (len.y <= len.z ? 1 : 2);
                int a = thin == 0 ? 1 : 0, b = thin == 2 ? 1 : 2;
                int up = upness[a] >= upness[b] ? a : b;
                int across = up == a ? b : a;
                o.face = float4(input.positionOS[across] * len[across], input.positionOS[up] * len[up], len[across] * 0.5, len[up] * 0.5);
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }
            float Fbm(float2 p) { return Noise(p) * 0.55 + Noise(p * 2.07 + 3.1) * 0.28 + Noise(p * 4.3 + 7.7) * 0.17; }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float2 p = i.face.xy;
                float2 half_ = i.face.zw;
                float edge = min(half_.x - abs(p.x), half_.y - abs(p.y));        // metres to the nearest frame edge
                float rebate = smoothstep(0.0, _Rebate, edge);                    // 0 at the rebate, 1 inside
                half3 c;
                [branch] if (_State < 0.5)
                {
                    float t = _Time.y;
                    // folds: soft vertical veils drifting slowly upward; veins: thin pale contours of a slow fbm
                    float folds = Fbm(float2(p.x * 2.2 + sin(p.y * 0.7 + t * 0.15) * 0.3, p.y * 0.35 - t * 0.05));
                    float v = Fbm(p * 0.9 + float2(0.0, t * 0.02));
                    float vein = 1.0 - smoothstep(0.0, 0.025, abs(v - 0.5));
                    float2 q = p / max(half_, 1e-3);
                    float centre = 1.0 - saturate(dot(q, q) * 0.35);              // brightest in the middle
                    half3 glow = _Glow.rgb * (0.70 + 0.30 * centre) * (0.78 + 0.44 * folds);
                    glow = lerp(glow, _Vein.rgb * _Glow.rgb, vein * 0.22);
                    c = glow * lerp(0.42, 1.0, rebate);
                }
                else if (_State < 1.5)
                {
                    float3 n = normalize(i.normalWS) * (front ? 1.0 : -1.0);
                    float3 v = normalize(_WorldSpaceCameraPos - i.positionWS);
                    half grain = Fbm(p * 7.0) - 0.5;
                    half3 albedo = _Stone.rgb * (1.0 + grain * 0.25);
                    // a fielded panel: a fine groove 0.16 m in, lighter bevel just inside it
                    float groove = 1.0 - smoothstep(0.004, 0.012, abs(edge - 0.16));
                    float bevel = smoothstep(0.16, 0.19, edge) * (1.0 - smoothstep(0.19, 0.24, edge));
                    half3 ambient = SampleSH(n) * 1.6;
                    half fres = 0.045h + 0.955h * pow(1.0h - saturate(dot(n, v)), 5.0h);
                    half3 env = GlossyEnvironmentReflection(reflect(-v, n), 0.15h, 1.0h);
                    c = albedo * ambient * (1.0 - groove * 0.6 + bevel * 0.35) * lerp(0.6, 1.0, rebate) + env * fres * 0.8;
                }
                else
                {
                    float folds = Fbm(float2(p.x * 2.2, p.y * 0.35 - _Time.y * 0.03));
                    c = _Offline.rgb * (0.85 + 0.3 * folds) * lerp(0.5, 1.0, rebate);
                }
                return half4(c * _Exposure, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Vd { float4 positionCS : SV_POSITION; };
            Vd DepthVert(A i) { Vd o; UNITY_SETUP_INSTANCE_ID(i); o.positionCS = TransformObjectToHClip(i.positionOS.xyz); return o; }
            half DepthFrag(Vd i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
