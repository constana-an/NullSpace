// Opera only. Keep the puzzle's traced prism and sensor colour. Evaluate the
// distance to the optical axis instead of outlining each side of the prism.
Shader "NullSpace/SHD_OperaBeam"
{
    Properties { _BaseColor ("Beam", Color) = (1,.92,.75,.25) }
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
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 local : TEXCOORD0;
                float2 perp : TEXCOORD1;
                float hit : TEXCOORD2;
            };
            Varyings Vert(float4 p : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(p.xyz);
                o.local = p.xyz;
                // All four vertices of the receiving quad have z=0; sides span z=-.5 to .5.
                o.hit = 1-abs(p.z)*2;
                float2 eye = TransformWorldToObject(GetCameraPositionWS()).xy;
                o.perp = float2(eye.y,-eye.x)*rsqrt(max(dot(eye,eye),1e-6));
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half3 tint = _BaseColor.rgb;
                half power = _BaseColor.a;
                if (i.hit>.5)
                {
                    // Distant cues. The gallery sill receives a real light.
                    float2 q = i.local.xy * (tint.b>.8 && tint.r>.8 ? 6.5 : 2.1);
                    float r2 = dot(q,q);
                    float pool = (1-smoothstep(.28,1.,r2))*(.47+.38*exp2(-5*r2));
                    return half4(tint,power*pool);
                }
                float axis = dot(i.perp,i.local.xy);
                float t = i.local.z+.5;
                float radial = axis / lerp(.26,.50,t);
                float haze = saturate(1-radial*radial);
                // Both intersections contribute. Feather the contact with the receiving surface.
                float lens = exp2(-12*t);
                float density = .36 + .58*lens - .16*t;
                return half4(tint,power*haze*haze*density*(1-smoothstep(.90,1.,t)));
            }
            ENDHLSL
        }
    }
}
