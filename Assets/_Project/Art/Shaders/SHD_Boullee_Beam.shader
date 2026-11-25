// Chapter 5 Boullée reflected sunbeam (A10, ArtBible/Ch5_A10_Plan.md P0.3). Replaces SHD_LightBeam on the mirror's
// reflected shaft in Boullee levels. The greybox sheet ignored the pier, so its glow lay over the shadow bridge and the
// bridge read as a glass walkway in the light. Here the volume carries the casters' shadow: a fragment is dark when
// the ray back toward the light (-_BeamDir, the mirror's current reflected direction, set per frame by
// Rendering/BoulleeMirrorArt) crosses one of the casters' boxes (the same boxes the shadow surface uses). The gap in the
// beam IS the bridge, seen in the air. The glow also fades out within _SurfaceFade metres above the walkway, so it never
// lies on the bridge or on the banks as a haze.
// Additive, no depth write. Hand-written HLSL (project rule: no Shader Graph).
Shader "NullSpace/SHD_Boullee_Beam"
{
    Properties
    {
        _BaseColor ("Warm tint, alpha = strength", Color) = (1, 0.82, 0.6, 0.05)
        _BeamDir ("Light travel direction (world, per renderer)", Vector) = (0, -1, 0, 0)
        _SurfaceY ("Walkway height (world y)", Float) = -10000
        _SurfaceFade ("Fade over this height above the walkway (m)", Float) = 0.5
        _CasterMin0 ("Caster 0 min (w = 1 if used)", Vector) = (0, 0, 0, 0)
        _CasterMax0 ("Caster 0 max", Vector) = (0, 0, 0, 0)
        _CasterMin1 ("Caster 1 min", Vector) = (0, 0, 0, 0)
        _CasterMax1 ("Caster 1 max", Vector) = (0, 0, 0, 0)
        _CasterMin2 ("Caster 2 min", Vector) = (0, 0, 0, 0)
        _CasterMax2 ("Caster 2 max", Vector) = (0, 0, 0, 0)
        _CasterMin3 ("Caster 3 min", Vector) = (0, 0, 0, 0)
        _CasterMax3 ("Caster 3 max", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float4 _BeamDir;
                float _SurfaceY;
                float _SurfaceFade;
                float4 _CasterMin0, _CasterMax0, _CasterMin1, _CasterMax1, _CasterMin2, _CasterMax2, _CasterMin3, _CasterMax3;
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

            // 1 when the ray p + t d (t > 0) crosses the box (slab test); 0 for an unused caster (w = 0)
            float Blocked(float3 p, float3 d, float4 bmin, float4 bmax)
            {
                if (bmin.w < 0.5) return 0;
                float3 inv = 1.0 / (abs(d) > 1e-5 ? d : (d >= 0 ? 1e-5 : -1e-5));
                float3 t0 = (bmin.xyz - p) * inv, t1 = (bmax.xyz - p) * inv;
                float3 lo = min(t0, t1), hi = max(t0, t1);
                float tn = max(max(lo.x, lo.y), lo.z), tf = min(min(hi.x, hi.y), hi.z);
                return (tf > max(tn, 0.0)) ? 1 : 0;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half2 edge = smoothstep(0.0, 0.2, input.uv) * smoothstep(0.0, 0.2, 1.0 - input.uv);
                float3 p = input.positionWS;
                float3 back = -normalize(_BeamDir.xyz);
                float shade = max(max(Blocked(p, back, _CasterMin0, _CasterMax0), Blocked(p, back, _CasterMin1, _CasterMax1)),
                                  max(Blocked(p, back, _CasterMin2, _CasterMax2), Blocked(p, back, _CasterMin3, _CasterMax3)));
                half above = saturate((p.y - _SurfaceY) / max(_SurfaceFade, 1e-3));
                return half4(_BaseColor.rgb, _BaseColor.a * edge.x * edge.y * (1.0h - shade) * above);
            }
            ENDHLSL
        }
    }
}
