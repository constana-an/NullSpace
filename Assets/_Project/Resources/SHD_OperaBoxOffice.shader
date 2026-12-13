// Two draws sharing one material, vertex-painted iron, brass and lacquer. The street is baked:
// use its fixed lamp position instead of another realtime light.
Shader "NullSpace/Opera/BoxOffice"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 paint : COLOR; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 p : TEXCOORD0;
                half3 n : TEXCOORD1;
                half3 tint : COLOR;
            };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.p = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.p);
                o.n = TransformObjectToWorldNormal(i.normalOS);
                o.tint = SRGBToLinear(i.paint.rgb);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // Off-white paint is reserved for the two opal globes.
                if (i.tint.b > .48h)
                    return half4(2.6,1.62,.67,1);
                float3 toLamp = float3(-2.18,2.54,17.44) - i.p;
                half3 n = normalize(i.n);
                half3 v = GetWorldSpaceNormalizeViewDir(i.p);
                half3 l = normalize(toLamp);
                half glaze = saturate(2.6 * (i.tint.g - .12h));
                half edge = pow(saturate(1-dot(n,v)), 3);
                half3 sky = half3(.40,.55,.80)*(.72 + .35*n.y + .18*n.z);
                half3 lamp = half3(1,.63,.30) * (2.6 / (.55 + dot(toLamp,toLamp)));
                if (i.p.z < 0)
                {
                    float3 delta = float3(i.p.x < 0 ? -7.15 : 2.75,4.62,-9.54) - i.p;
                    l = SafeNormalize(delta);
                    lamp = half3(1,.56,.21) / (.34+dot(delta,delta));
                }
                half spec = pow(saturate(dot(n,SafeNormalize(l+v))), 18);
                half3 lit = i.tint * (sky + lamp * (.32 + saturate(dot(l,n))));
                lit += (.03 + glaze * .16) * (spec*lamp + edge*sky);
                // Aged lacquer and hammered metal. Broad variations fade with distance.
                float3 p = i.p;
                half wear = sin(18*p.y + sin(12*p.z)) * sin(8*(p.x+p.z)+2*p.y);
                half fade = 1-smoothstep(3,11,distance(p, GetCameraPositionWS()));
                lit *= .92h + .07h*wear*fade;
                return half4(lit,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
