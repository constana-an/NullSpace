// Chapter 5 sun shaft through an oculus (Boullee_v1, Editor/BoulleeLevelStyle.cs): real-time, presentation only.
// Drawn on the back faces of a capped cylinder around the shaft (Cull Front, ZTest Always) so it works from inside the
// shaft as well; every pixel solves the view ray against the infinite cylinder (_Top, _Axis, _Radius), clips the hit
// interval to the shaft's length and to the scene depth (_CameraDepthTexture), then marches it in a few steps:
// a soft radial profile (bright core, feathered edge), a gentle fade near the oculus, slow streaks round the axis and
// sparse drifting dust motes. Additive, no depth write. The baked floor patch is in the room's light map.
Shader "NullSpace/SHD_Boullee_Shaft"
{
    Properties
    {
        _Color ("Sun colour", Color) = (1.0, 0.93, 0.80, 1)
        _Intensity ("Intensity", Range(0, 4)) = 1
        _Density ("Scattering per metre", Range(0, 0.2)) = 0.03
        _Top ("Top centre (world)", Vector) = (0, 48, 0, 0)
        _Axis ("Axis = light travel (world, unit)", Vector) = (0, -1, 0, 0)
        _Length ("Length (m)", Float) = 48
        _Radius ("Radius (m)", Float) = 2.5
        _Edge ("Soft edge (fraction of radius)", Range(0.02, 0.8)) = 0.35
        _Dust ("Dust motes", Range(0, 2)) = 0.6
        [HideInInspector] _ShaftSamples ("Ray samples", Float) = 14
        _Streaks ("Streaks", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "BoulleeShaft"
            Tags { "LightMode" = "UniversalForward" }
            Cull Front
            ZWrite Off
            ZTest Always
            Blend One One

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Intensity;
                half _Density;
                float4 _Top;
                float4 _Axis;
                float _Length;
                float _Radius;
                half _Edge;
                half _Dust;
                float _ShaftSamples;
                half _Streaks;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float4 screen : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.screen = ComputeScreenPos(o.positionCS);
                return o;
            }

            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            float Noise3(float3 p)
            {
                float3 i = floor(p), f = frac(p);
                float3 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash31(i), Hash31(i + float3(1, 0, 0)), u.x), lerp(Hash31(i + float3(0, 1, 0)), Hash31(i + float3(1, 1, 0)), u.x), u.y),
                            lerp(lerp(Hash31(i + float3(0, 0, 1)), Hash31(i + float3(1, 0, 1)), u.x), lerp(Hash31(i + float3(0, 1, 1)), Hash31(i + float3(1, 1, 1)), u.x), u.y), u.z);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 o = _WorldSpaceCameraPos;
                float3 d = normalize(input.positionWS - o);
                float3 a = normalize(_Axis.xyz);
                float3 w = o - _Top.xyz;
                float3 dp = d - a * dot(d, a);
                float3 wp = w - a * dot(w, a);
                float A = max(dot(dp, dp), 1e-6);
                float B = 2.0 * dot(dp, wp);
                float C = dot(wp, wp) - _Radius * _Radius;
                float disc = B * B - 4.0 * A * C;
                if (disc <= 0.0) discard;
                float sq = sqrt(disc);
                float t0 = (-B - sq) / (2.0 * A), t1 = (-B + sq) / (2.0 * A);
                // along the axis: 0 (oculus) .. _Length (floor)
                float da = dot(d, a), wa = dot(w, a);
                if (abs(da) > 1e-5)
                {
                    float s0 = (0.0 - wa) / da, s1 = (_Length - wa) / da;
                    t0 = max(t0, min(s0, s1));
                    t1 = min(t1, max(s0, s1));
                }
                else if (wa < 0.0 || wa > _Length) discard;
                t0 = max(t0, 0.0);
                // scene depth: eye depth -> distance along the ray
                float2 uv = input.screen.xy / input.screen.w;
                float eye = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                float3 fwd = -UNITY_MATRIX_V[2].xyz;
                t1 = min(t1, eye / max(dot(d, fwd), 1e-4));
                if (t1 <= t0) discard;
                int steps = clamp((int)_ShaftSamples, 10, 20);
                float dt = (t1 - t0) / steps;
                // The authored look keeps the original pattern. Other tiers use a stationary
                // sampling pattern so the marching itself cannot introduce a temporal sparkle.
                float jitter = steps == 14 ? Hash31(float3(input.positionCS.xy, _Time.y * 60.0))
                                          : 0.35 + 0.3 * Hash31(float3(input.positionCS.xy, 0.0));
                float sum = 0.0;
                [loop] for (int i = 0; i < steps; i++)
                {
                    float t = t0 + (i + jitter) * dt;
                    float3 p = o + d * t;
                    float3 q = p - _Top.xyz;
                    float s = dot(q, a);
                    float3 rv = q - a * s;
                    float r = length(rv) / _Radius;
                    float prof = 1.0 - smoothstep(1.0 - _Edge, 1.0, r);
                    prof *= 0.75 + 0.25 * (1.0 - r * r);
                    float along = smoothstep(0.0, 4.0, s) * lerp(0.55, 1.0, saturate(s / _Length));
                    // streaks: slow variation round the axis (as if the oculus rim shaped the light)
                    float3 side = normalize(cross(a, abs(a.y) < 0.9 ? float3(0, 1, 0) : float3(1, 0, 0)));
                    float ang = atan2(dot(rv, cross(a, side)), dot(rv, side));
                    float streak = 1.0 + _Streaks * (Noise3(float3(ang * 2.5, s * 0.04, _Time.y * 0.03)) - 0.5) * 2.0;
                    // Skip the two high-frequency noise fields in performance mode.
                    float mote = 0.0;
                    [branch] if (steps >= 14)
                    {
                        float3 dpos = p * 9.0 + float3(0.0, _Time.y * 0.25, _Time.y * 0.07);
                        mote = smoothstep(0.82, 0.95, Noise3(dpos)) * smoothstep(0.4, 0.9, Noise3(p * 0.7 + _Time.y * 0.05));
                    }
                    sum += prof * along * (streak + _Dust * mote * 6.0);
                }
                float light = sum * dt * _Density * _Intensity;
                return half4(_Color.rgb * light, 0);
            }
            ENDHLSL
        }
    }
}
