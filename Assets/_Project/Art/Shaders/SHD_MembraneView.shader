// Step 1: connected + passable membrane with a through-view, Art style (no portal rendering, GDD 11.1). The partner
// room is a cubemap captured at the partner door (MembraneThroughView, PartnerDoor mode), sampled with box projection
// after mapping the view ray through the door pair (this socket -> partner socket, 180 deg flip = the traversal map).
// The film is drawn on the wall's OUTER face, not its centre plane: the vertex shader folds the membrane box onto that
// face (room-facing side front-facing), so the camera, which swaps rooms on the centre plane, is always more than a
// near-clip distance in front of it and never clips into it; once across, the partner film is behind the camera.
// Readability at a distance: Peach tint, glowing Peach edge, fresnel sheen; all fade out as the eye comes within
// ~1.6 m, so at the crossing the film is clear glass and the view matches the room on the other side.
// Without per-membrane data (_HasView = 0) it is the plain glowing open film on the unfolded box.
// _EdgeMode 1 (chapter 3 comic, Comic_v2): instead of the glow, a flat rim band of _EdgeWidth in _EdgeColor with one
// thin _RingColor line on its inner edge (the old toon film's pale-cyan rim); with a view the band narrows with the
// same distance term and is gone within _ClearNear, so the crossing is still clear glass. _EdgeMode 0 = chapters 1, 2
// and 4 (glow edge, colours per style).
// Hand-written HLSL for URP (project rule: no Shader Graph).
Shader "NullSpace/SHD_MembraneView"
{
    Properties
    {
        [HideInInspector][NoScaleOffset] _StreetBaseMap ("Opera Base", 2D) = "black" {}
        [HideInInspector][NoScaleOffset] _StreetLeftMap ("Opera Left", 2D) = "black" {}
        [HideInInspector][NoScaleOffset] _StreetRightMap ("Opera Right", 2D) = "black" {}
        [HideInInspector][NoScaleOffset] _StreetPavingMap ("Opera Paving", 2D) = "black" {}
        [HideInInspector][NoScaleOffset] _StreetSkyMap ("Opera Sky", 2D) = "black" {}
        [HideInInspector] _StreetLanding ("Opera landing", Float) = 0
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
            #pragma shader_feature_local_fragment _OPERA_STREET
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURECUBE(_ViewCube); SAMPLER(sampler_ViewCube);
            #if defined(_OPERA_STREET)
                #define _BaseMap _StreetBaseMap
                #define _LeftMap _StreetLeftMap
                #define _RightMap _StreetRightMap
                #define _PavingMap _StreetPavingMap
                #define _SkyMap _StreetSkyMap
                #define sampler_BaseMap sampler_StreetBaseMap
                TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
                TEXTURE2D(_LeftMap); TEXTURE2D(_RightMap);
                TEXTURE2D(_SkyMap); TEXTURE2D(_PavingMap);
                #include "OperaStreet.hlsl"
            #endif
            CBUFFER_START(UnityPerMaterial)
                float _StreetLanding;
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
                    #if defined(_OPERA_STREET)
                    // Only 113 -> 114. Sample the original street views directly
                    // instead of passing through a second 512 px cube filter.
                    UNITY_BRANCH if (_StreetLanding > .5)
                        room = StreetPlates(StreetRay(p - _CapturePos.xyz, d)).rgb * _ViewExposure;
                    #endif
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
                half glow = exp(-max(edge, 0) / max(_EdgeWidth, 1e-3));
                col += (_EdgeColor.rgb * glow * _EdgeGlow + fres * _Sheen * _BaseColor.rgb) * far;
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
