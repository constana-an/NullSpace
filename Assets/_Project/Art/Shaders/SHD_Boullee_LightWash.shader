// Chapter 5 look pass 2 (c5-look2, 2026-11-29): a run-time light wash over baked stone. The compiled rooms are baked
// (SHD_Boullee_Compiled takes no additional real-time lights), so a light that comes on with the game state is drawn as
// a quad 1-2 cm in front of the lit stone that MULTIPLIES what is behind it: Blend DstColor One gives
// dst x (1 + src), i.e. the baked stone x (1 + wash), the same as more light on the same albedo (its joints and relief
// stay dark, a lit face stays a lit face). Never a collider; ZWrite off; queue after the opaque shell and before the
// membranes. Rendering/BoulleeLightWash sets _Wash (0..1 x _Gain) and, for the band mode, _LiftY.
// Masks in the quad's own space (uv 0..1 over the quad; _Size = metres):
//   _Mode 0 rect   soft-edged rectangle (N1-N3 lintel carvings), lit a little more from the top (a light from above)
//   _Mode 1 arc    one ring of a dial (W4): radius _Arc.x, width _Arc.y, angles _Arc.z.._Arc.w (degrees, 0 = +u)
//   _Mode 2 frame  a door surround: the rectangle minus the opening (_Hole = opening width, height; sill at the bottom)
//   _Mode 3 band   D1's lift: lit below world y = _LiftY (the stone the rising slab has passed), soft for _Band.x m
//                  above it, fading _Band.y m below it (a trail, not the whole shaft at once)
// Hand-written HLSL (project rule: no Shader Graph).
Shader "NullSpace/SHD_Boullee_LightWash"
{
    Properties
    {
        _Colour ("Light colour (linear, relative)", Color) = (1, 0.82, 0.6, 1)
        _Gain ("Gain at full wash (dst x (1 + gain))", Range(0, 8)) = 1.5
        _Wash ("Wash 0..1 (Rendering/BoulleeLightWash)", Range(0, 1)) = 0
        _Mode ("0 rect, 1 arc, 2 frame, 3 band", Float) = 0
        _Size ("Quad size (m): w, h", Vector) = (1, 1, 0, 0)
        _Soft ("Edge softness (m)", Float) = 0.08
        _Arc ("Arc: radius, width, a0, a1 (deg)", Vector) = (1, 0.05, 0, 180)
        _Hole ("Frame: opening width, height (m)", Vector) = (2.2, 2.2, 0, 0)
        _LiftY ("Band: world y of the rising slab", Float) = -10000
        _Band ("Band: soft above (m), trail below (m)", Vector) = (1.2, 9, 0, 0)
        _TopBias ("Rect: extra light at the top edge (0 = flat)", Range(0, 1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-60" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "BoulleeLightWash"
            Tags { "LightMode" = "UniversalForward" }
            Blend DstColor One
            ZWrite Off
            ZTest LEqual
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Colour;
                half _Gain, _Wash, _Mode, _Soft, _TopBias;
                float4 _Size, _Arc, _Hole, _Band;
                float _LiftY;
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

            float RectMask(float2 p, float2 half_, float soft)
            {
                float2 d = half_ - abs(p);
                return saturate(min(d.x, d.y) / max(soft, 1e-4));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = (input.uv - 0.5) * _Size.xy;          // metres from the quad's centre (u right, v up)
                float m = 0;
                if (_Mode < 0.5)
                {
                    m = RectMask(p, _Size.xy * 0.5, _Soft);
                    m *= lerp(1.0 - _TopBias, 1.0, saturate(input.uv.y));
                }
                else if (_Mode < 1.5)
                {
                    float r = length(p);
                    float a = degrees(atan2(p.y, p.x));
                    float ring = saturate((_Arc.y * 0.5 - abs(r - _Arc.x)) / max(_Soft, 1e-4) + 0.5);
                    float ang = saturate(min(a - _Arc.z, _Arc.w - a) / 6.0);
                    // a faint glow round the lit groove (the light lands on the stone, not only in the cut)
                    float halo = saturate(1.0 - abs(r - _Arc.x) / (_Arc.y * 4.0)) * 0.25;
                    m = max(ring, halo) * ang;
                }
                else if (_Mode < 2.5)
                {
                    float outer = RectMask(p, _Size.xy * 0.5, _Soft);
                    // the opening: centred in u, from the quad's bottom up to _Hole.y
                    float2 hc = float2(0, -_Size.y * 0.5 + _Hole.y * 0.5);
                    float inner = RectMask(p - hc, _Hole.xy * 0.5 + _Soft * 0.5, _Soft);
                    m = outer * (1.0 - inner);
                }
                else
                {
                    float dy = input.positionWS.y - _LiftY;      // > 0 above the slab (not yet passed)
                    float above = saturate(1.0 - dy / max(_Band.x, 1e-3));
                    float below = saturate(1.0 + dy / max(_Band.y, 1e-3));
                    m = dy > 0 ? above : below * below;
                    m *= RectMask(p, _Size.xy * 0.5, _Soft);
                }
                return half4(_Colour.rgb * (half)(m * _Wash * _Gain), 1);
            }
            ENDHLSL
        }
    }
}
