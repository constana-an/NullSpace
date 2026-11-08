// Connected membrane with a through-view (no portal rendering, GDD 11.1): the partner room is a pre-captured cubemap,
// sampled with box projection after mapping the view ray through the door pair (this socket -> partner socket, 180 deg
// flip, = the traversal map). Per-membrane data comes from MembraneThroughView via MaterialPropertyBlock; without it
// the film is plain glowing vellum. Vellum tint, fresnel sheen and glowing edges on top.
// Hand-written HLSL for URP (project rule: no Shader Graph).
Shader "NullSpace/SHD_PaperMembraneView"
{
    Properties
    {
        _ViewCube ("Partner room (cubemap)", Cube) = "" {}
        _Vellum ("Vellum colour", Color) = (0.86, 0.92, 1, 1)
        _See ("See-through", Range(0, 1)) = 0.82
        _ViewExposure ("View exposure", Float) = 1
        _EdgeColor ("Edge glow", Color) = (0.85, 0.92, 1, 1)
        _EdgeGlow ("Edge glow strength", Float) = 2.5
        _EdgeWidth ("Edge width (m)", Float) = 0.035
        _Alpha ("Alpha", Range(0, 1)) = 0.96
        _HasView ("Has view (set per membrane)", Float) = 0
        _HalfExtents ("Half extents in object space (xyz)", Vector) = (0.5, 0.5, 0.5, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Name "MembraneView"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURECUBE(_ViewCube); SAMPLER(sampler_ViewCube);
            CBUFFER_START(UnityPerMaterial)
                half4 _Vellum;
                half _See;
                half _ViewExposure;
                half4 _EdgeColor;
                half _EdgeGlow;
                float _EdgeWidth;
                half _Alpha;
                float _HasView;
                float4 _HalfExtents;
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
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.positionOS = i.positionOS.xyz;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 cam = GetCameraPositionWS();
                float3 v = normalize(i.positionWS - cam);
                half3 col = _Vellum.rgb;
                if (_HasView > 0.5)
                {
                    float3 p = mul(_Remap, float4(i.positionWS, 1)).xyz;
                    float3 d = normalize(mul((float3x3)_Remap, v));
                    float3 t1 = (_BoxMax.xyz - p) / d;
                    float3 t2 = (_BoxMin.xyz - p) / d;
                    float3 tf = max(t1, t2);
                    float t = min(min(tf.x, tf.y), tf.z);
                    float3 hit = p + d * max(t, 0);
                    half3 room = SAMPLE_TEXTURECUBE_LOD(_ViewCube, sampler_ViewCube, hit - _CapturePos.xyz, 0).rgb;
                    col = lerp(_Vellum.rgb, room * _ViewExposure * lerp(1, _Vellum.rgb, 0.35h), _See);
                }
                // world-size edge distance in the membrane plane (object space scaled by the object's scale)
                float3 s = float3(length(UNITY_MATRIX_M._m00_m10_m20), length(UNITY_MATRIX_M._m01_m11_m21),
                                  length(UNITY_MATRIX_M._m02_m12_m22));
                float3 e = (_HalfExtents.xyz - abs(i.positionOS)) * s;
                float3 ext = _HalfExtents.xyz * s;
                // ignore the thin axis
                float edge = ext.x < ext.y && ext.x < ext.z ? min(e.y, e.z) : (ext.y < ext.z ? min(e.x, e.z) : min(e.x, e.y));
                half glow = exp(-max(edge, 0) / max(_EdgeWidth, 1e-3));
                half fres = pow(1 - saturate(abs(dot(normalize(i.normalWS), -v))), 4);
                col += _EdgeColor.rgb * glow * _EdgeGlow + fres * 0.15h * _Vellum.rgb;
                return half4(col, _Alpha);
            }
            ENDHLSL
        }
    }
}
