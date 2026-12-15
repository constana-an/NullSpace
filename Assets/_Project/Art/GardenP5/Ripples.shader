Shader "NullSpace/C8/P5/Mirror Lake"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "C8Daylight.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "C8Mist.hlsl"

            struct Varyings { float4 clip:SV_POSITION; float3 world:TEXCOORD0; };
            Varyings Vert(float3 pos:POSITION)
            {
                Varyings o;
                o.world=TransformObjectToWorld(pos);
                o.clip=TransformWorldToHClip(o.world);
                return o;
            }

            // The reflected stairs and lanterns already have physical parallax below the
            // surface. No grab pass or second camera. The same surface works in the inset.
            half4 Surface(Varyings i,half3 water,half opacity,float2 slope,float shore)
            {
                water=GardenAir(water,i.world);
                // Orthographic puzzle cameras retain an exact view of the
                // reflected steps. Only refract the opaque layer below water.
                if(unity_OrthoParams.w>0 || _CameraOpaqueTexture_TexelSize.z<2)
                    return half4(water,saturate(opacity));
                float2 uv=GetNormalizedScreenSpaceUV(i.clip);
                float depth=-TransformWorldToView(i.world).z;
                float2 offset=slope*min(.014,.072/max(depth,.1))*smoothstep(.02,.42,shore);
                float2 shifted=uv+offset;
                float scene=LinearEyeDepth(SampleSceneDepth(shifted),_ZBufferParams);
                float fade=smoothstep(.04,.49,scene-depth);
                // Do not pull a post or a leaf from above the surface into it.
                half3 mirror=SampleSceneColor(shifted);
                half bend=.73*fade*(1-smoothstep(18,38,depth));
                half mixAlpha=saturate(opacity)+(1-saturate(opacity))*bend;
                half3 layer=lerp(mirror,water,saturate(opacity)/max(.01,mixAlpha));
                return half4(layer,mixAlpha);
            }

            half4 Frag(Varyings i):SV_Target
            {
                float2 p=i.world.xz;
                float t=_Time.y;
                float flow=sin(.89*p.x+.57*t)+.62*sin(2.7*p.y-.42*t);
                float eddy=CloudNoise(p*float2(.92,1.71)+float2(-.17,.11)*t);
                float2 q=float2(p.x*4+flow,p.y*21+flow*1.62+eddy*5);
                float wave=sin(q.y+t+sin(q.x*.7+t*.47)*2.2)*.41+
                    sin(q.y*1.43-t*1.53+q.x*.63)*.24+sin(q.x*.89+q.y*.42+t*.79)*.35;
                float r=length(p-float2(70,3));
                float ring=sin(r*25-t*3.6+wave*.44)*(1-smoothstep(.1,2.3,r));
                float sparkle=smoothstep(.85,.99,wave)*(.38+.24*flow)+.24*smoothstep(.63,.91,ring);
                // Open water faces the night landing. Shade the edges and the
                // fixed piers, leaving the submerged flight and lantern legible.
                float shore=min(length(max(abs(p-float2(65.5,7))-float2(1.5,4),0)),
                    length(max(abs(p-float2(86.4,0))-float2(5.4,3),0)));
                shore=min(shore,length(max(abs(p-float2(71.5,14))-float2(7.5,3),0)));
                shore=min(shore,length(max(abs(p-float2(65.75,0))-float2(2.25,3),0)));
                float pier=min(abs(p.x-63.46),abs(p.x-72.8));
                float shade=1-smoothstep(0,1.08,min(shore,length(float2(pier,max(0,abs(p.y-8)-.87))))+.09*wave);
                half3 view=GetWorldSpaceNormalizeViewDir(i.world);
                float grazing=1-saturate(view.y);
                float2 slope=float2(.43*flow+eddy-.5,wave+.32*ring);
                half fresnel=.025+.78*grazing*grazing*grazing*grazing*grazing;
                float3 lake=lerp(float3(.019,.105,.123),float3(.159,.414,.358),.42+.24*wave);
                lake*=1-.63*shade;
                float reflection=exp2(-.57*abs(p.x-72+.55*flow)) * smoothstep(2,10,p.y);
                lake+=sparkle*float3(.78,.79,.61)+reflection*smoothstep(.22,.82,wave)*float3(.52,.27,.044);
                lake+=smoothstep(.88,1,shade)*float3(.065,.083,.066);
                float opacity=.37+.16*fresnel+.22*sparkle+.25*shade;
                float lip=shore+.09*wave+.085*(eddy-.5);
                half meniscus=(1-smoothstep(.008,.075,abs(lip-.1)))*smoothstep(.22,.72,eddy);
                lake+=meniscus*half3(.13,.19,.15);
                // Keep the stair in the centre of the lake clear. A darker band
                // tucks the water under the west curb and the two gallery piers.
                float west=(1-smoothstep(67.5,75,p.x))*smoothstep(.1,3,p.y)*(1-smoothstep(11,14,p.y));
                Light sun=GardenSun(i.world);
                half3 n=normalize(half3(.042*flow,1,.112*wave));
                half glint=pow(saturate(dot(n,SafeNormalize(view+sun.direction))),150);
                lake*=lerp(half3(.42,.56,.65),half3(.88,.96,.91),sun.shadowAttenuation);
                lake+=sun.color*glint*sun.shadowAttenuation*.61;
                lake=lerp(lake,unity_FogColor.rgb,.48*fresnel*(1-shade));
                if(west<=0) return Surface(i,lake,opacity,slope,shore);
                float roof=1-smoothstep(1.07,2.14,abs(p.y-8+.09*wave));
                float edge=1-smoothstep(0,.83,shore+.045*wave);
                float caustic=1-smoothstep(.01,.14,abs(shore-.11-.043*wave));
                float3 eye=view;
                float3 reflected=reflect(-eye,normalize(float3(.015*flow,1,.027*wave)));
                float2 light=p+reflected.xz*(1.29/max(.08,reflected.y));
                float2 d=light-float2(64.22,3.54+1.29*clamp(round((light.y-3.54)/1.29),0,5));
                float lamp=exp2(-6*dot(d,d))*smoothstep(.07,.19,reflected.y);
                float3 deep=lerp(float3(.011,.076,.083),float3(.066,.194,.197),.54+wave*.35);
                deep*=1-.37*roof-.53*edge;
                deep+=float3(.16,.22,.19)*caustic*(.34+.29*wave)+sparkle*.22;
                deep+=float3(.98,.41,.085)*lamp*(.45+.35*wave);
                lake=lerp(lake,deep,west);
                return Surface(i,lake,opacity+west*(.12+.14*roof+.22*edge),slope,shore);
            }
            ENDHLSL
        }
    }
}
