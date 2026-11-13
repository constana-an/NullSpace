// Screen-space Navy outline (OutlineRendererFeature). Pass 0: edges from the depth + normals prepass, alpha-blended
// onto the camera colour. Pass 1: writes 1 into the exclusion mask (override material for glass / membranes).
// Edges: depth second difference across +-r (creases and silhouettes, flat slopes cancel) relative to eye depth, and
// normal difference above a threshold (45° panel bevels stay below it, so coplanar seams are not lined). Line width
// is 2r, r scaled to the target height; beyond _OutlineFade.x lines thin and fade towards _OutlineFade.z.
// _COMIC_EDGES (chapter 3 Comic_v1, NullSpaceOutline.comicEdges): every crease is a line (not only between parts, one
// side wins so the width stays r), every change of the normals-alpha id at equal depth is a line (colour / material
// boundaries, ids from SHD_Comic_Toon), and the boundary of the ink mask (_InkMask: the light shaft) is a line.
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
            #pragma multi_compile_local_fragment _ _COMIC_EDGES
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

            float4 _OutlineParams; // x: width px, y: relative depth threshold, z: cos(normal threshold)
            float4 _OutlineFade;   // x: start m, y: end m, z: far strength
            half4 _OutlineColor;
            TEXTURE2D(_OutlineMask);
            #if defined(_COMIC_EDGES)
            TEXTURE2D(_InkMask);
            #endif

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
                float id;
            };

            void ReadNormal(float2 uv, out float3 n, out float id)
            {
                float4 raw = SAMPLE_TEXTURE2D_X_LOD(_CameraNormalsTexture, sampler_PointClamp, UnityStereoTransformScreenSpaceTex(uv), 0);
                n = normalize(raw.xyz);
                id = raw.w;
            }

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
                ReadNormal(uv, s.normal, s.id);
                return s;
            }

            // One-sided edge test against one neighbour: the line lands on the near side of a silhouette and on the
            // higher-id side of a crease between parts, so its width equals the sampling offset.
            float EdgeTo(Sample c, Sample n, float threshold, float cosThreshold)
            {
                float depthEdge = step(threshold * c.depth, n.depth - c.depth);
                #if defined(_COMIC_EDGES)
                float idDiff = c.id - n.id;
                // One side of each crease draws it: the higher id, or for one part the side whose normal is "lower"
                // along a fixed skew axis, so a line is r wide either way.
                float wins = abs(idDiff) > 0.004 ? step(0.0, idDiff) : step(dot(n.normal - c.normal, float3(0.31, 0.57, 0.76)), 0.0);
                float crease = step(dot(c.normal, n.normal), cosThreshold) * wins;
                float idEdge = step(0.012, idDiff);
                float sameSurface = step(abs(n.depth - c.depth), threshold * c.depth);
                float near = step(c.depth, 900.0) * step(n.depth, 900.0);
                return max(depthEdge, max(crease, idEdge * sameSurface) * near);
                #else
                float crease = step(dot(c.normal, n.normal), cosThreshold) * step(0.004, c.id - n.id);
                crease *= step(c.depth, 900.0) * step(n.depth, 900.0);
                return max(depthEdge, crease);
                #endif
            }

            #if defined(_COMIC_EDGES)
            float InkAt(float2 uv)
            {
                return SAMPLE_TEXTURE2D_LOD(_InkMask, sampler_PointClamp, uv, 0).r;
            }

            // Inside edge of the ink mask (r px wide, on the masked side).
            float InkEdgeAt(float2 uv, float r)
            {
                if (InkAt(uv) < 0.5) return 0;
                float2 t = _ScreenSize.zw * r;
                float outside = min(min(InkAt(uv + float2(t.x, 0)), InkAt(uv - float2(t.x, 0))),
                                    min(InkAt(uv + float2(0, t.y)), InkAt(uv - float2(0, t.y))));
                return step(outside, 0.5);
            }
            #endif

            float EdgeAt(float2 uv, Sample c, float r)
            {
                float2 t = _ScreenSize.zw * r;
                float e = EdgeTo(c, Fetch(uv + float2(t.x, 0), c), _OutlineParams.y, _OutlineParams.z);
                e = max(e, EdgeTo(c, Fetch(uv - float2(t.x, 0), c), _OutlineParams.y, _OutlineParams.z));
                e = max(e, EdgeTo(c, Fetch(uv + float2(0, t.y), c), _OutlineParams.y, _OutlineParams.z));
                e = max(e, EdgeTo(c, Fetch(uv - float2(0, t.y), c), _OutlineParams.y, _OutlineParams.z));
                return e;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                if (MaskAt(uv) > 0.5) return 0;

                Sample c;
                c.depth = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                ReadNormal(uv, c.normal, c.id);

                float fade = saturate((c.depth - _OutlineFade.x) / (_OutlineFade.y - _OutlineFade.x));
                float strength = lerp(1.0, _OutlineFade.z, fade);
                // Width in pixels (already scaled to the target height), thinner with distance. Fractional widths:
                // full coverage up to floor(w), the remainder as partial coverage of the next pixel ring.
                float w = max(1.0, _OutlineParams.x * lerp(1.0, max(_OutlineFade.z, 0.5), fade));
                float lo = floor(w);
                float edge = EdgeAt(uv, c, lo);
                if (w - lo > 0.01) edge = max(edge, (w - lo) * EdgeAt(uv, c, lo + 1.0));
                #if defined(_COMIC_EDGES)
                edge = max(edge, InkEdgeAt(uv, lo));
                if (w - lo > 0.01) edge = max(edge, (w - lo) * InkEdgeAt(uv, lo + 1.0));
                #endif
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
