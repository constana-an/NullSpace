// Chapter 6 (SnowInn_v1) see-through film: SHD_MembraneView (same properties, so MembraneThroughView drives it
// unchanged) plus a shoji lattice in the film plane: from a distance the partner room shows through an amber paper
// veil with dark kumiko bars; the bars and the veil fade within _ClearNear so the crossing is still clear. Warm thin
// edge, never a white glow. Hand-written HLSL for URP.
Shader "NullSpace/SHD_SnowInn_MembraneView"
{
    Properties
    {
        _BaseColor ("Film colour", Color) = (0.96, 0.85, 0.72, 1)
        _See ("See-through at a distance", Range(0, 1)) = 0.72
        _Tint ("Room tint at a distance", Range(0, 1)) = 0.3
        _ClearNear ("Fully clear within (m)", Float) = 1.6
        _ClearFar ("Full tint beyond (m)", Float) = 4.5
        _ViewExposure ("View exposure", Float) = 1
        _EdgeColor ("Edge glow", Color) = (0.99, 0.80, 0.62, 1)
        _EdgeGlow ("Edge glow strength", Float) = 1.6
        _EdgeWidth ("Edge width (m)", Float) = 0.06
        _Sheen ("Fresnel sheen", Float) = 0.25
        _EdgeMode ("Edge: 0 glow, 1 flat rim band + ring", Float) = 0
        _RingColor ("Ring line (edge mode 1)", Color) = (0.56, 0.84, 0.84, 1)
        _HasView ("Has view (set per membrane)", Float) = 0
        _HalfExtents ("Half extents in object space (xyz)", Vector) = (0.5, 0.5, 0.5, 0)
        _Fold ("Outward axis (object, xyz) and outer-face offset (object, w)", Vector) = (0, 0, 1, 0)
        _Lattice ("Kumiko bar colour", Color) = (0.23, 0.16, 0.13, 1)
        _LatticeCell ("Kumiko cell (m)", Float) = 0.34
        _PlaneWS ("Film centre plane: outward normal (world, xyz), -dot(n, centre) (w)", Vector) = (0, 0, 1, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Name "MembraneView"
            Tags { "LightMode" = "UniversalForward" }
            Blend One Zero
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURECUBE(_ViewCube); SAMPLER(sampler_ViewCube);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _See;
                half _Tint;
                float _ClearNear;
                float _ClearFar;
                half _ViewExposure;
                half4 _EdgeColor;
                half _EdgeGlow;
                float _EdgeWidth;
                half _Sheen;
                float _EdgeMode;
                half4 _RingColor;
                float _HasView;
                float4 _HalfExtents;
                float4 _Fold;
                float4 _PlaneWS;
                float4x4 _Remap;          // this side world -> partner side world
                float4 _BoxMin;
                float4 _BoxMax;
                float4 _CapturePos;
                half4 _Lattice;
                float _LatticeCell;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
            };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                float3 p = i.positionOS.xyz;
                o.positionOS = p;
                if (_HasView > 0.5 && _Fold.w > 0)
                {
                    // Fold the box onto the outer face: the outward half lands on it, the room-facing half 2 mm beyond,
                    // so from the room only the room-facing side (front faces, Cull Back) shows, on the outer face.
                    float3 axis = _Fold.xyz;
                    float along = dot(p, axis);
                    p += axis * ((along > 0 ? _Fold.w : _Fold.w + 0.002) - along);
                }
                o.positionWS = TransformObjectToWorld(p);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 cam = GetCameraPositionWS();
                float3 v = normalize(i.positionWS - cam);
                half3 col = _BaseColor.rgb;
                // 0 within _ClearNear of the film's centre plane, 1 beyond _ClearFar (eye distance, not body)
                float dist = abs(dot(_PlaneWS.xyz, cam) + _PlaneWS.w);
                half far = 1;
                if (_HasView > 0.5)
                {
                    far = smoothstep(_ClearNear, _ClearFar, dist);
                    float3 p = mul(_Remap, float4(i.positionWS, 1)).xyz;
                    float3 d = normalize(mul((float3x3)_Remap, v));
                    float3 t1 = (_BoxMax.xyz - p) / d;
                    float3 t2 = (_BoxMin.xyz - p) / d;
                    float3 tf = max(t1, t2);
                    float t = min(min(tf.x, tf.y), tf.z);
                    float3 hit = p + d * max(t, 0);
                    half3 room = SAMPLE_TEXTURECUBE(_ViewCube, sampler_ViewCube, hit - _CapturePos.xyz).rgb * _ViewExposure;
                    room *= lerp(1, _BaseColor.rgb, _Tint * far);
                    col = lerp(_BaseColor.rgb, room, lerp(1, _See, far));
                }
                // world-size edge distance in the membrane plane (object space scaled by the object's scale)
                float3 s = float3(length(UNITY_MATRIX_M._m00_m10_m20), length(UNITY_MATRIX_M._m01_m11_m21),
                                  length(UNITY_MATRIX_M._m02_m12_m22));
                float3 e = (_HalfExtents.xyz - abs(i.positionOS)) * s;
                float3 ext = _HalfExtents.xyz * s;
                // ignore the thin axis
                float edge = ext.x < ext.y && ext.x < ext.z ? min(e.y, e.z) : (ext.y < ext.z ? min(e.x, e.z) : min(e.x, e.y));
                half fres = pow(1 - saturate(abs(dot(normalize(i.normalWS), -v))), 3);
                if (_EdgeMode > 0.5)
                {
                    // flat rim band, narrowing with distance (gone at the crossing), one ring line on its inner edge
                    float rim = _EdgeWidth * far;
                    float fw = max(fwidth(edge), 1e-5);
                    if (rim > fw)
                    {
                        if (edge < rim) col = _EdgeColor.rgb;
                        if (abs(edge - rim) < fw * 1.2) col = _RingColor.rgb;
                    }
                    col += fres * _Sheen * _BaseColor.rgb * far;
                    return half4(col, 1);
                }
                // shoji lattice: in-plane coordinates (metres) of the two long axes, bars every _LatticeCell
                {
                    float3 q = i.positionOS * s;
                    float2 uv = ext.x < ext.y && ext.x < ext.z ? q.yz : (ext.y < ext.z ? q.xz : q.xy);
                    float2 g = abs(frac(uv / _LatticeCell + 0.5) - 0.5) * _LatticeCell;   // metres to the nearest bar
                    float bar = 1 - smoothstep(0.012, 0.012 + max(fwidth(uv.x), 1e-4) * 1.5, min(g.x, g.y));
                    col = lerp(col, _Lattice.rgb, bar * far * _Lattice.a);
                }
                half glow = exp(-max(edge, 0) / max(_EdgeWidth, 1e-3));
                col += (_EdgeColor.rgb * glow * _EdgeGlow + fres * _Sheen * _BaseColor.rgb) * far;
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
