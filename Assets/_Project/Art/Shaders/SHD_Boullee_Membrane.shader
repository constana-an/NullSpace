// Chapter 5 Boullée door membrane (A4; Editor/BoulleeDoorStyle.cs sets the RoomGraphManager's membrane materials, the
// runtime swaps them by state as for every style, contract unchanged). Drawn on the gameplay membrane box (a unit cube
// scaled to the opening: the thin axis is found from the object's scale, "up" is the scaled axis closest to world up).
//   _State 0  open (connected), A5 (review ①, "glowing = walkable" for the whole chapter): self-lit warm alabaster,
//             2.5-4x the luminance of the walls beside it (3.9 anteroom, 2.6 hall), the centre over the 0.6 bloom threshold, falling
//             off to the rebate; very slow, low-frequency translucent folds (no thin veins: they read as water stains)
//   _State 1  sealed: a dark polished stone panel with an inset fielded border (a stone door, solid, value < 0.12)
//   _State 2  offline (connected but unpowered): a cool grey gauze, mid value, a fine weave, no glow
// The three states stay apart in a greyscale screenshot (bright / mid / near black).
// Hand-written HLSL (project rule: no Shader Graph). SRP Batcher compatible.
Shader "NullSpace/SHD_Boullee_Membrane"
{
    Properties
    {
        _State ("0 open, 1 sealed, 2 offline", Float) = 0
        [HDR] _Glow ("Open veil centre (HDR)", Color) = (0.43, 0.36, 0.265, 1)
        [HDR] _GlowEdge ("Open veil edge (HDR)", Color) = (0.17, 0.13, 0.085, 1)
        _Stone ("Sealed stone colour", Color) = (0.07, 0.064, 0.058, 1)
        _Offline ("Offline gauze colour", Color) = (0.52, 0.555, 0.62, 1)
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

            float _BoulleeNight;   // global (A6)
            CBUFFER_START(UnityPerMaterial)
                float _State;
                half4 _Glow;
                half4 _GlowEdge;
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
                    // folds: broad, soft vertical veils of light, drifting very slowly (a period of about a minute)
                    float folds = Fbm(float2(p.x * 1.1 + sin(p.y * 0.45 + t * 0.06) * 0.35, p.y * 0.22 - t * 0.018));
                    float2 q = p / max(half_, 1e-3);
                    float centre = saturate(1.0 - dot(q * float2(0.85, 0.7), q * float2(0.85, 0.7)));   // brightest in the middle
                    half3 glow = lerp(_GlowEdge.rgb, _Glow.rgb, centre * centre * (3.0 - 2.0 * centre));
                    glow *= 0.86 + 0.28 * folds;
                    c = glow * lerp(0.35, 1.0, rebate);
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
                    half3 env = GlossyEnvironmentReflection(reflect(-v, n), 0.6h, 1.0h);   // honed: the 128 px room probe at low roughness reads as a floating rectangle
                    c = albedo * ambient * (1.0 - groove * 0.6 + bevel * 0.35) * lerp(0.6, 1.0, rebate) + env * fres * 0.35;
                }
                else
                {
                    // a grey gauze: a fine weave (threads every ~1 cm, faded with distance) over slow cloudy density,
                    // lit by the room (no glow): it reads as cloth, neither a lit door nor stone
                    float3 n = normalize(i.normalWS) * (front ? 1.0 : -1.0);
                    float2 w = p * 95.0;
                    float2 fw = fwidth(w);
                    float weave = (abs(frac(w.x) - 0.5) + abs(frac(w.y) - 0.5));
                    weave = lerp(weave, 0.5, saturate(max(fw.x, fw.y) * 1.5));
                    float cloud = Fbm(float2(p.x * 1.6, p.y * 0.9 - _Time.y * 0.01));
                    // A6: in the night rooms (_BoulleeNight = 1, set by BoulleeNightLight) the gauze follows the dark room
                    half3 ambient = SampleSH(n) * 1.5 + lerp(0.35, 0.09, _BoulleeNight);
                    c = _Offline.rgb * ambient * (0.85 + 0.22 * cloud) * (0.9 + 0.2 * weave) * lerp(0.55, 1.0, rebate);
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
        Pass
        {
            // A5: the renderer's depth prepass uses DepthNormals; without it a sealed / offline membrane was missing
            // from _CameraDepthTexture and the hall's sun shaft (ZTest Always, clipped by scene depth) showed through it
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DNVert
            #pragma fragment DNFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Vd { float4 positionCS : SV_POSITION; float3 n : TEXCOORD0; };
            Vd DNVert(A i) { Vd o; UNITY_SETUP_INSTANCE_ID(i); o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.n = TransformObjectToWorldNormal(i.normalOS); return o; }
            half4 DNFrag(Vd i) : SV_Target { return half4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
}
