// NULL SPACE sky (SYS-31 v1, VerticalSlice_v0.2_Plan §4.2): flat graphic-novel dusk. Vertical gradient
// Peach (zenith) -> Salmon (horizon band) -> Navy (below the horizon), a flat sun disc with a hard halo ring, and two
// flat cloud layers (hard-edged value-noise bands, no soft gradients) drifting slowly. No lighting, no textures.
Shader "NullSpace/SHD_Sky"
{
    Properties
    {
        _ZenithColor ("Zenith", Color) = (0.914, 0.627, 0.557, 1)
        _HorizonColor ("Horizon", Color) = (0.941, 0.710, 0.643, 1)
        _GroundColor ("Below horizon", Color) = (0.125, 0.141, 0.227, 1)
        _HorizonHeight ("Horizon band height", Range(0.01, 0.6)) = 0.22
        _GroundBlend ("Horizon -> ground blend width", Range(0.01, 0.5)) = 0.12
        _SunColor ("Sun", Color) = (0.961, 0.941, 0.906, 1)
        _SunDirection ("Sun direction (towards the sun)", Vector) = (0.3, 0.47, -0.83, 0)
        _SunSize ("Sun angular radius (cos)", Range(0.99, 0.99999)) = 0.9985
        _HaloSize ("Halo ring (cos)", Range(0.95, 0.9999)) = 0.996
        _HaloStrength ("Halo blend", Range(0, 1)) = 0.35
        _CloudColorA ("Cloud layer A", Color) = (0.961, 0.941, 0.906, 1)
        _CloudColorB ("Cloud layer B", Color) = (0.83, 0.54, 0.52, 1)
        _CloudCoverA ("Cloud cover A", Range(0, 1)) = 0.42
        _CloudCoverB ("Cloud cover B", Range(0, 1)) = 0.5
        _CloudScaleA ("Cloud scale A", Float) = 1.6
        _CloudScaleB ("Cloud scale B", Float) = 3.1
        _CloudSpeed ("Cloud drift", Float) = 0.004
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor, _HorizonColor, _GroundColor, _SunColor, _CloudColorA, _CloudColorB;
                float4 _SunDirection;
                half _HorizonHeight, _GroundBlend, _SunSize, _HaloSize, _HaloStrength;
                half _CloudCoverA, _CloudCoverB;
                float _CloudScaleA, _CloudScaleB, _CloudSpeed;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            float Hash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash12(i), Hash12(i + float2(1, 0)), f.x),
                            lerp(Hash12(i + float2(0, 1)), Hash12(i + float2(1, 1)), f.x), f.y);
            }

            float Fbm(float2 p)
            {
                return Noise(p) * 0.6 + Noise(p * 2.07 + 13.1) * 0.3 + Noise(p * 4.13 + 7.7) * 0.1;
            }

            // Flat cloud layer on a plane above the viewer, stretched horizontally (long bands like C-1 / C-5).
            float CloudLayer(float3 d, float scale, float cover, float offset)
            {
                float2 p = d.xz / max(d.y + 0.08, 0.02);
                p *= float2(0.35, 1.0) / scale;
                p.x += _Time.y * _CloudSpeed * (1.0 + offset);
                float n = Fbm(p + offset * 17.0);
                float horizon = smoothstep(0.0, 0.06, d.y) * (1.0 - smoothstep(0.55, 0.9, d.y));
                return step(1.0 - cover, n) * horizon;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                half3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, smoothstep(0.0, _HorizonHeight, d.y));
                half3 color = lerp(sky, _GroundColor.rgb, smoothstep(0.0, _GroundBlend, -d.y));

                float3 sunDir = normalize(_SunDirection.xyz);
                float cosSun = dot(d, sunDir);
                color = lerp(color, lerp(color, _SunColor.rgb, _HaloStrength), step(_HaloSize, cosSun));
                color = lerp(color, _SunColor.rgb, step(_SunSize, cosSun));

                color = lerp(color, _CloudColorB.rgb, CloudLayer(d, _CloudScaleB, _CloudCoverB, 0.37));
                color = lerp(color, _CloudColorA.rgb, CloudLayer(d, _CloudScaleA, _CloudCoverA, 0.0));
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
