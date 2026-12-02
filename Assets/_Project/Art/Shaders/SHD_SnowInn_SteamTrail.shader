// Chapter 6 steam trail (SnowInn_v1, Ch6 §1 ①; ArtBible §17): a strip on the floor from a steaming door's sill to the
// ice block its steam melts (SnowInnSteamPresenter builds one per exit / block). It reads as hot vapour having passed:
// a darkened wet track with soft ragged edges, and thin pale chevrons that run along it toward the ice - the direction
// at a glance, even from the far side of the room. _Reveal (0..1 of the length) draws it out from the door when the
// steam starts; _Wet fades it as the floor dries after the steam stops. 2x multiply (0.5 = unchanged), so the strip has
// no visible quad edge on any floor and never glows. UV: x across (0..1), y along in metres; _Length = metres.
Shader "NullSpace/SHD_SnowInn_SteamTrail"
{
    Properties
    {
        _Darken ("Wet darkening", Range(0, 0.5)) = 0.32
        _Chevron ("Chevron brightening", Range(0, 0.5)) = 0.3
        _Speed ("Chevron speed (m/s)", Float) = 1.6
        [HideInInspector] _Length ("Length (m)", Float) = 2
        [HideInInspector] _Reveal ("Reveal (0..1)", Range(0, 1)) = 1
        [HideInInspector] _Wet ("Wet (0..1)", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-60" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "SteamTrail"
            Tags { "LightMode" = "UniversalForward" }
            Blend DstColor SrcColor
            ZWrite Off
            Offset -1, -1
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Darken;
                half _Chevron;
                float _Speed;
                float _Length;
                float _Reveal;
                float _Wet;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = input.uv;
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float VNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float across = input.uv.x, along = input.uv.y;            // 0..1, metres
                float t01 = along / max(_Length, 0.01);
                // ragged soft edges (wider wobble further from the door, where the vapour has spread)
                float wob = (VNoise(float2(along * 2.2, 3.1)) - 0.5) * 0.28 + (VNoise(input.positionWS.xz * 7.0) - 0.5) * 0.08;
                float c = abs(across - 0.5 + wob * 0.5) * 2.0;              // 0 centre .. 1 edge
                float body = 1.0 - smoothstep(0.45, 1.0, c);
                body *= smoothstep(0.0, 0.25, along) * (1.0 - smoothstep(0.82, 1.0, t01));
                body *= 1.0 - smoothstep(_Reveal - 0.08, _Reveal, t01);    // drawn out from the door
                float wet = saturate(_Wet) * body;
                // patchy wetness: not a painted stripe
                float patch = 0.7 + 0.3 * VNoise(input.positionWS.xz * 2.3);
                // chevrons pointing toward the ice, running along at _Speed
                float s = frac(along * 1.4 - _Time.y * _Speed * 1.4 - abs(across - 0.5) * 0.9);
                float chev = smoothstep(0.0, 0.05, s) * (1.0 - smoothstep(0.1, 0.22, s));
                chev *= (1.0 - smoothstep(0.2, 0.75, c)) * saturate(_Wet);
                half v = 0.5h - _Darken * wet * patch + _Chevron * chev * body;
                return half4(v, v, v * 1.02h, 1.0h);
            }
            ENDHLSL
        }
    }
}
