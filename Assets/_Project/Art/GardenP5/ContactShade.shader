Shader "NullSpace/C8/P5/ContactShade"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            Blend DstColor Zero
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct Screen { float4 clip:SV_POSITION; float2 uv:TEXCOORD0; };
            Screen Vert(uint id:SV_VertexID)
            {
                Screen o;
                o.clip=GetFullScreenTriangleVertexPosition(id);
                o.uv=GetFullScreenTriangleTexCoord(id);
                return o;
            }

            float EyeDepth(float2 uv)
            {
                return LinearEyeDepth(SampleSceneDepth(uv),_ZBufferParams);
            }

            // Opposed slopes cancel on a plane. Reject discontinuities larger
            // than the local search radius to keep sky and distant silhouettes clean.
            half Pair(float2 uv,float2 delta,float z,float span)
            {
                float2 dz=z-float2(EyeDepth(uv+delta),EyeDepth(uv-delta));
                float2 slope=dz*rsqrt(dz*dz+span*span);
                float fade=1-smoothstep(.20,.53,max(abs(dz.x),abs(dz.y)));
                return saturate(slope.x+slope.y-.09)*fade;
            }

            half4 Frag(Screen i):SV_Target
            {
                float z=EyeDepth(i.uv);
                UNITY_BRANCH if (z>38) return 1;
                float2 scale=abs(float2(UNITY_MATRIX_P._m00,UNITY_MATRIX_P._m11))*(.5/max(z,.35));
                float radius=clamp(.043+.004*z,.043,.134);
                float2 q=radius*scale;
                half narrow=Pair(i.uv,float2(q.x,0),z,radius)+Pair(i.uv,float2(0,q.y),z,radius);
                half broad=Pair(i.uv,q*1.73,z,radius*2.45)+Pair(i.uv,q*float2(-1.73,1.73),z,radius*2.45);
                half shade=(narrow*.25+broad*.18)*(1-smoothstep(12,38,z));
                return half4(1-shade*half3(.96,.92,.86),1);
            }
            ENDHLSL
        }
    }
}
