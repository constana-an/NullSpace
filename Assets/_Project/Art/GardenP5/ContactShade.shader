Shader "NullSpace/C8/P5/ContactShade"
{
    Properties
    {
        _Bounce ("Static sky and bounce", 3D) = "" {}
        _Origin ("Origin", Vector) = (0,0,0,0)
        _InvSize ("Inverse size", Vector) = (0,0,0,0)
    }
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

            TEXTURE3D(_Bounce); SAMPLER(sampler_Bounce);
            float4 _Origin, _InvSize;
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
                float raw=SampleSceneDepth(i.uv);
                float z=LinearEyeDepth(raw,_ZBufferParams);
                UNITY_BRANCH if (z>38) return 1;
                #if !UNITY_REVERSED_Z
                    raw=lerp(UNITY_NEAR_CLIP_VALUE,1,raw);
                #endif
                float3 p=ComputeWorldSpacePosition(i.uv,raw,UNITY_MATRIX_I_VP);
                // Cloud sheets have depth for occlusion but no contact shadow.
                half crossing=smoothstep(20,26,_WorldSpaceCameraPos.z);
                half strength=1-smoothstep(lerp(12,8,crossing),lerp(38,18,crossing),z);
                // Beyond the study only the upper stone, beams and pond can
                // cast contact shadows. Do not outline the cloud depth buffer.
                half aboveBank=max(crossing,smoothstep(22,28,p.z));
                strength*=lerp(1,smoothstep(2.8,4.2,p.y),aboveBank);
                UNITY_BRANCH if(strength<=0 || (p.y<-.38 && p.z>26)) return 1;
                float2 scale=abs(float2(UNITY_MATRIX_P._m00,UNITY_MATRIX_P._m11))*(.5/max(z,.35));
                float radius=clamp(.043+.004*z,.043,.134);
                float2 q=radius*scale;
                half narrow=Pair(i.uv,float2(q.x,0),z,radius)+Pair(i.uv,float2(0,q.y),z,radius);
                half broad=0;
                // Beyond the nearby bays the wide taps contribute less than
                // the baked field. Fade them before skipping the depth reads.
                UNITY_BRANCH if(z<19)
                    broad=(1-smoothstep(12,19,z))*(Pair(i.uv,q*1.73,z,radius*2.45)+
                        Pair(i.uv,q*float2(-1.73,1.73),z,radius*2.45));
                half shade=(narrow*.279+broad*.19)*strength;
                half3 field=2*SAMPLE_TEXTURE3D_LOD(_Bounce,sampler_Bounce,(p-_Origin.xyz)*_InvSize.xyz,0).rgb;
                half3 indirect=lerp(1,field,.64*strength*step(.001,_InvSize.x));
                // Keep an ambient floor even in the deepest inside corners.
                return half4(indirect*(1-min(.64,shade)*half3(.99,.94,.86)),1);
            }
            ENDHLSL
        }
    }
}
