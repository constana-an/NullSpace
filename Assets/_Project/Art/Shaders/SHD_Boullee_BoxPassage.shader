// Chapter 5 look pass (2026-11-29): the part of a box that has already crossed a door, in the far room's light
// (Rendering/BoulleeBoxPassage, presentation only: no collider, the traversal rules are untouched).
// Only fragments past _Plane (world, keep dot(n, p) > w) are drawn. _Through 1 (on the near side) draws over the opaque
// film (ZTest Always) and keeps a pixel only where its view ray enters through the opening; front faces of a convex box
// never cover each other, so no depth test is needed there. _Sweep 1 = the door's bevel light passing over the whole box
// (additive). Hand-written HLSL.
Shader "NullSpace/SHD_Boullee_BoxPassage"
{
    Properties
    {
        _BaseColor ("Stone", Color) = (0.72, 0.70, 0.65, 1)
        _Plane ("Door plane (world n, offset)", Vector) = (0, 0, 1, 0)
        _DoorC ("Opening centre", Vector) = (0, 0, 0, 0)
        _DoorR ("Opening right (xyz), half width (w)", Vector) = (1, 0, 0, 1)
        _DoorU ("Opening up (xyz), half height (w)", Vector) = (0, 1, 0, 1)
        _LampDir ("Direction to the far room's lamp", Vector) = (0, 1, 0, 0)
        [HDR] _LampColor ("The far room's lamp", Color) = (1.25, 1.05, 0.80, 1)
        _Ambient ("The far room's ambient", Color) = (0.10, 0.10, 0.11, 1)
        _Through ("1 = seen through the opening", Float) = 0
        _Sweep ("1 = bevel light sweep", Float) = 0
        _Band ("Sweep: offset along the door normal, width", Vector) = (0, 0.06, 0, 0)
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst blend", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+20" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One [_DstBlend]
            ZWrite Off
            ZTest [_ZTest]
            Cull Back
            Offset -1, -1
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float4 _Plane;
                float4 _DoorC, _DoorR, _DoorU;
                float4 _LampDir;
                half4 _LampColor;
                half4 _Ambient;
                float4 _Band;
                float _Through;
                float _Sweep;
                float _ZTest;
                float _DstBlend;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; };
            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 p = i.positionWS;
                float side = dot(_Plane.xyz, p) - _Plane.w;
                if (_Sweep > 0.5)
                {
                    float x = (side - _Band.x) / max(_Band.y, 1e-3);
                    return half4(_LampColor.rgb * (half)(exp(-x * x * 2.0) * 0.8), 1);
                }
                clip(side);
                if (_Through > 0.5)
                {
                    float3 cam = _WorldSpaceCameraPos;
                    float3 v = p - cam;
                    float sc = dot(_Plane.xyz, cam) - _Plane.w;
                    clip(-sc);                                   // only from the near side
                    float3 q = cam + v * (-sc / max(dot(_Plane.xyz, v), 1e-5)) - _DoorC.xyz;
                    clip(_DoorR.w - abs(dot(q, _DoorR.xyz)));
                    clip(_DoorU.w - abs(dot(q, _DoorU.xyz)));
                }
                half3 n = normalize(i.normalWS);
                half nl = saturate(dot(n, normalize((half3)_LampDir.xyz)) * 0.85h + 0.15h);
                return half4(_BaseColor.rgb * (_Ambient.rgb + _LampColor.rgb * nl), 1);
            }
            ENDHLSL
        }
    }
}
