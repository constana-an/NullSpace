// Screen-space Navy outline (OutlineRendererFeature). Pass 0: edges from the depth + normals prepass, alpha-blended
// onto the camera colour. Pass 1: writes 1 into the exclusion mask (override material for glass / membranes).
// Edges: depth second difference across +-r (creases and silhouettes, flat slopes cancel) relative to eye depth, and
// normal difference above a threshold (45° panel bevels stay below it, so coplanar seams are not lined). Line width
// is 2r, r scaled to the target height; beyond _OutlineFade.x lines thin and fade towards _OutlineFade.z.
Shader "NullSpace/SHD_Stylized_Outline"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "OutlineEdges"
            ZTest Always
            ZWrite Off
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

            float4 _OutlineParams; // x: half width px, y: relative depth threshold, z: cos(normal threshold)
            float4 _OutlineFade;   // x: start m, y: end m, z: far strength
            half4 _OutlineColor;
            TEXTURE2D(_OutlineMask);

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(uint vertexID : SV_VertexID)
            {
                Varyings o;
                o.positionCS = GetFullScreenTriangleVertexPosition(vertexID);
                o.uv = GetFullScreenTriangleTexCoord(vertexID);
                return o;
            }

            struct Sample
            {
                float depth;
                float3 normal;
            };

            float MaskAt(float2 uv)
            {
                return SAMPLE_TEXTURE2D_LOD(_OutlineMask, sampler_PointClamp, uv, 0).r;
            }

            Sample Fetch(float2 uv, Sample center)
            {
                Sample s;
                if (MaskAt(uv) > 0.5)
                    return center; // excluded neighbours never create an edge
                s.depth = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                s.normal = SampleSceneNormals(uv);
                return s;
            }

            float EdgeAcross(Sample a, Sample b, Sample c, float threshold, float cosThreshold)
            {
                float nearest = min(c.depth, min(a.depth, b.depth));
                float second = abs(a.depth + b.depth - 2.0 * c.depth);
                float jump = max(abs(a.depth - c.depth), abs(b.depth - c.depth));
                float depthEdge = step(threshold * nearest, second) * step(threshold * 0.5 * nearest, jump);
                float normalEdge = step(dot(a.normal, b.normal), cosThreshold);
                // Normals of sky pixels are undefined: only trust the normal test where both sides are geometry.
                normalEdge *= step(a.depth, 900.0) * step(b.depth, 900.0);
                return max(depthEdge, normalEdge);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                if (MaskAt(uv) > 0.5) return 0;

                Sample c;
                c.depth = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                c.normal = SampleSceneNormals(uv);

                float fade = saturate((c.depth - _OutlineFade.x) / (_OutlineFade.y - _OutlineFade.x));
                float strength = lerp(1.0, _OutlineFade.z, fade);
                float r = max(0.5, _OutlineParams.x * lerp(1.0, max(_OutlineFade.z, 0.5), fade));
                float2 texel = _ScreenSize.zw * r;

                Sample l = Fetch(uv - float2(texel.x, 0), c);
                Sample rr = Fetch(uv + float2(texel.x, 0), c);
                Sample d = Fetch(uv - float2(0, texel.y), c);
                Sample u = Fetch(uv + float2(0, texel.y), c);

                float edge = max(EdgeAcross(l, rr, c, _OutlineParams.y, _OutlineParams.z),
                                 EdgeAcross(d, u, c, _OutlineParams.y, _OutlineParams.z));
                // A pixel of open sky only gets the line when the edge is a silhouette of nearer geometry.
                return half4(_OutlineColor.rgb, edge * strength * _OutlineColor.a);
            }
            ENDHLSL
        }

        Pass
        {
            Name "OutlineMask"
            ZTest LEqual
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 Vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return TransformObjectToHClip(input.positionOS.xyz);
            }

            half4 Frag() : SV_Target { return 1; }
            ENDHLSL
        }
    }
}
