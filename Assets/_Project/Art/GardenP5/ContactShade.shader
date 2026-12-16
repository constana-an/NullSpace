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

            // Project a pair of forked bamboo sprays across the retaining
            // wall and treads in the same oblique light.
            half Frond(float2 q)
            {
                float stem=abs(q.x-.15*q.y);
                half d=1-smoothstep(.013,.052,stem);
                float k=round(q.y*1.37);
                float side=frac(k*.5)<.25?1:-1;
                float2 twig=float2(side*(q.x-.15*q.y),q.y-k*.73);
                float h=twig.y-.36*twig.x;
                d=max(d,(1-smoothstep(.004,.034,abs(h)))*step(0,twig.x)*(1-smoothstep(.43,.69,twig.x)));
                [unroll] for(int j=0;j<4;j++)
                {
                    float2 v=twig-float2(.14,.05)*(j+1);
                    float f=(j%2==0?.74:-.57)+.22*sin(k*7.2+j);
                    float along=v.x+v.y*f;
                    float width=.053*saturate(1-24*(along-.208)*(along-.208));
                    d=max(d,(1-smoothstep(width,width+.038,abs(v.y-v.x*f+.37*v.x*v.x)))*saturate(width*119));
                }
                return d;
            }

            // Broad sky occlusion on the structures shared by imported Lit
            // materials and carved joinery. Evaluate in world metres before
            // transparents, never on a framing camera or a screen-space mask.
            half3 GardenLight(float3 p,float z)
            {
                half3 light=1;
                float u=p.x-23.4;
                if(p.x>14 && p.x<22 && abs(p.z)<3.45 && p.y<4)
                {
                    half mask=smoothstep(14,16,p.x)*(1-smoothstep(20,22,p.x))*
                        (1-smoothstep(2.56,3.45,abs(p.z)))*(1-smoothstep(3.6,4,p.y));
                    float2 q=float2(p.z+.41*p.y-.19*(p.x-19.8),p.y+.32*(p.x-19.8));
                    half sun=1-smoothstep(.27,1.61,abs(q.x-.55));
                    half leaves=max(Frond(q+float2(.17,.38)),Frond(float2(1.62-q.x,q.y*.87+.19)));
                    half3 cast=lerp(half3(.56,.65,.76),half3(3.47,2.55,1.46),sun*(1-.86*leaves));
                    light*=lerp(1,cast,mask);
                }
                if(p.z>15 && p.z<25 && abs(u)<4.3)
                {
                    half room=(1-smoothstep(2.95,4.25,abs(p.z-19.68)))*(1-smoothstep(2.9,4.28,abs(u)));
                    half sill=smoothstep(20.45,22.47,p.z);
                    half lamp=exp2(-2.6*dot(p-float3(21.45,9.77,21.86),p-float3(21.45,9.77,21.86)));
                    // Side light reaches the desk but not the whole lattice.
                    half floorLight=1-smoothstep(8.07,9.1,p.y);
                    float3 paperPos=(p-float3(21.38,9.01,21))*float3(1.26,2,1.35);
                    half desk=exp2(-1.7*dot(paperPos,paperPos));
                    half band=1-smoothstep(.67,1.37,abs(u+.75-(p.z-21)*.6));
                    half3 shade=half3(.46,.506,.57)+sill*half3(.104,.09,.067);
                    shade+=half3(.54,.32,.11)*lamp+half3(.74,.55,.3)*band*floorLight;
                    shade+=half3(.71,.43,.24)*desk;
                    // Cool skylight through the window. Leave the desk in
                    // its own amber pool and the slab under it in shadow.
                    float2 floorDelta=p.xz-float2(21.31,20.857);
                    half feet=1-smoothstep(-.18,.31,max(abs(floorDelta.x)-.59,abs(floorDelta.y)-.81));
                    half gap=1-smoothstep(.012,.078,abs(p.y-8));
                    half cut=1-smoothstep(.51,.75,abs(u+.98-.48*(p.z-20)));
                    half flare=gap*cut*smoothstep(18.2,22,p.z);
                    shade=shade*half3(.785,.858,.948)+flare*half3(2.6,2.02,1.18);
                    shade*=1-.66*feet*gap;
                    light*=lerp(1,shade,room);
                }
                // West jamb of the return window catches the same low light
                // as the first gate. Leave the live view on the quad untouched.
                if(abs(p.z-61.84)<1.74 && abs(p.x-20.62)<2.62 && p.y>7.92)
                {
                    float2 q=float2(p.x-20.62,p.z-61.84);
                    half mask=(1-smoothstep(1.14,1.73,abs(q.y)))*(1-smoothstep(1.75,2.61,abs(q.x)));
                    if(p.z<61.714) light*=lerp(1,half3(.36,.38,.43),mask*smoothstep(12,36,z));
                    half rim=smoothstep(1.21,1.45,length(float2(q.x,p.y-9.52)));
                    half strip=1-smoothstep(.17,.82,abs(q.x+1.3-.51*(p.y-8.6)+.71*q.y));
                    half damp=1-smoothstep(.02,.46,p.y-8);
                    half3 cast=half3(.68,.74,.83)+half3(1.74,.96,.31)*strip;
                    light*=lerp(1,cast,mask*max(rim,damp));
                }
                float footprint=length(float2(u,p.z-71));
                if(footprint<5 && p.y>7.8)
                {
                    half mask=(1-smoothstep(3.45,4.85,footprint))*smoothstep(7.8,8.36,p.y);
                    half distant=smoothstep(12,46,z);
                    // Keep the overhanging silhouette separated from the
                    // bright sky. Lit window insets sit inside the roof radius.
                    half rim=smoothstep(1.35,2.88,footprint+.046*(p.y-10));
                    half3 tower=lerp(half3(1,.96,.89),half3(.64,.68,.75),rim);
                    tower*=lerp(1,half3(.76,.67,.59)-rim*.31,distant);
                    // The paper behind the mullions sits inside the roofline.
                    half lantern=(1-smoothstep(1.71,2.55,footprint))*smoothstep(10.8,12.2,p.y);
                    tower+=half3(.58,.27,.051)*lantern*distant;
                    if(p.z<68 && abs(u)<1.25 && p.y<11.6)
                    {
                        float2 delta=float2(abs(u)-.32,p.y-9.43);
                        half behind=smoothstep(67.68,67.755,p.z);
                        half under=1-smoothstep(10.55,11.28,p.y);
                        half paper=(1-smoothstep(.57,.79,abs(u)))*under;
                        half pullShade=exp2(-12*dot(delta,delta));
                        tower+=half3(.41,.125,.029)*paper*behind;
                        tower*=1-behind*(.31*paper+.52*pullShade);
                        tower*=1-.39*smoothstep(10.34,10.84,p.y);
                    }
                    light*=lerp(1,tower,mask);
                }
                // Give the far gate its own dark silhouette against the lake.
                float2 gate=abs(p.xz-float2(62.2,0));
                half edge=(1-smoothstep(1.17,2.23,gate.x))*(1-smoothstep(1.75,2.92,gate.y));
                light*=1-.41*edge*smoothstep(3.63,4.36,p.y)*smoothstep(8,30,z);
                return light;
            }

            half4 Frag(Screen i):SV_Target
            {
                float raw=SampleSceneDepth(i.uv);
                float z=LinearEyeDepth(raw,_ZBufferParams);
                UNITY_BRANCH if (z>82) return 1;
                #if !UNITY_REVERSED_Z
                    raw=lerp(UNITY_NEAR_CLIP_VALUE,1,raw);
                #endif
                float3 p=ComputeWorldSpacePosition(i.uv,raw,UNITY_MATRIX_I_VP);
                half3 lighting=GardenLight(p,z);
                UNITY_BRANCH if(z>38) return half4(lighting,1);
                // Cloud sheets have depth for occlusion but no contact shadow.
                half crossing=smoothstep(20,26,_WorldSpaceCameraPos.z);
                half strength=1-smoothstep(lerp(12,8,crossing),lerp(38,18,crossing),z);
                // Beyond the study only the upper stone, beams and pond can
                // cast contact shadows. Do not outline the cloud depth buffer.
                half aboveBank=max(crossing,smoothstep(22,28,p.z));
                strength*=lerp(1,smoothstep(2.8,4.2,p.y),aboveBank);
                UNITY_BRANCH if(strength<=0 || (p.y<-.38 && p.z>26)) return half4(lighting,1);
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
                return half4(lighting*indirect*(1-min(.64,shade)*half3(.99,.94,.86)),1);
            }
            ENDHLSL
        }
        // Scatter only along the visible portion of the ray in the study.
        Pass
        {
            Name "Study air"
            Cull Off ZWrite Off ZTest Always
            Blend One One
            ColorMask RGB
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Air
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
            float Pool(float3 at,float3 ray,float end)
            {
                float t=clamp(dot(at,ray),0,end);
                float3 d=at-ray*t;
                d.y*=.79;
                float r2=dot(d,d);
                return (.131*exp2(-16*r2)+.013*exp2(-3.2*r2))*saturate(t*3);
            }
            half4 Air(Screen i):SV_Target
            {
                float3 eye=GetCameraPositionWS();
                float3 ray=normalize(ComputeWorldSpacePosition(i.uv,.5,UNITY_MATRIX_I_VP)-eye);
                float z=LinearEyeDepth(SampleSceneDepth(i.uv),_ZBufferParams);
                float end=z/max(.05,-TransformWorldToViewDir(ray).z);
                float3 offset=abs(eye-float3(23.4,9.86,19.7));
                float weight=(1-smoothstep(3.1,4.84,max(offset.x,offset.z)))*(1-smoothstep(1.5,1.86,offset.y));
                float glow=Pool(float3(21.103,9.28,21.442)-eye,ray,end);
                glow+=.67*Pool(float3(21.52,10.21,22.04)-eye,ray,end);
                glow+=.67*Pool(float3(25.28,10.21,22.04)-eye,ray,end);
                // Project the octagonal aperture onto the viewing ray. The
                // frontmost wall, tabletop or beam terminates the interval.
                float facing=saturate(dot(ray,normalize(float3(.43,.37,1))));
                float beam=0;
                float stepSize=min(5.2,end)/12;
                [unroll] for(int j=0;j<12;j++)
                {
                    float3 p=eye+ray*((j+.5)*stepSize);
                    float depth=21.96-p.z;
                    float2 q=p.xy-float2(23.4,9.52)+depth*float2(.43,.37);
                    float2 d=abs(q);
                    float border=max(max(d.x,d.y),.707107*(d.x+d.y));
                    float gap=smoothstep(.0,.29,depth)*(1-smoothstep(1.17,1.49,border));
                    float holes=1-smoothstep(.038,.112,abs(q.x+.63+.24*q.y));
                    beam+=gap*(1-.81*holes)*stepSize;
                }
                half3 c=half3(1,.362,.067)*glow+half3(1,.698,.374)*beam*(.0025+.014*pow(facing,6));
                return half4(c*weight,0);
            }
            ENDHLSL
        }
    }
}
