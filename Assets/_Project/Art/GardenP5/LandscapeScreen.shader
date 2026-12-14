Shader "NullSpace/C8/P5/LandscapeScreen"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "C8Daylight.hlsl"
            #include "C8Mist.hlsl"

            struct Varyings { float4 clip:SV_POSITION; float3 world:TEXCOORD0; };
            Varyings Vert(float3 p:POSITION)
            {
                Varyings o;
                o.world=TransformObjectToWorld(p);
                o.clip=TransformWorldToHClip(o.world);
                return o;
            }

            float Peak(float x,float center,float width)
            {
                float v=(x-center)/width;
                return exp2(-v*v);
            }

            // Four washes of mineral pigment, from the far skyline to the near bank.
            float3 Scroll(float2 p,float fibre)
            {
                float3 ink=float3(.028,.092,.088);
                float3 mist=float3(.83,.77,.586);
                float3 sky=lerp(mist,float3(.209,.456,.482),smoothstep(1,2.37,p.y));
                float sun=length(p-float2(-.46,1.32));
                sky=lerp(sky,float3(.89,.31,.105),1-smoothstep(.255,.268,sun));
                float broken=CloudNoise(p*float2(10,2))+.42*CloudNoise(p*float2(42,7));
                for(int k=0;k<4;k++)
                {
                    float x=p.x+.085*broken+.078*sin(p.y*3+k);
                    float h=.47*Peak(x,.7*cos(k*7.8),.41)+.78*Peak(x,.85*sin(k*5+1),.24);
                    h+=.29*CloudNoise(float2(7*x,k*43))+.1*broken;
                    float d=p.y-(.49-.69*k+h);
                    float3 stone=lerp(float3(.34,.52,.465),ink,.31*k);
                    float3 ridge=lerp(stone*(.54+.43*broken),mist,smoothstep(.08,1.13,-d));
                    sky=lerp(sky,ridge,1-smoothstep(-.014,.014,d));
                }
                float glint=CloudNoise(p*float2(3,71));
                float water=1-smoothstep(-1.77,-1.69,p.y);
                return lerp(sky,lerp(ink,mist,.22+.55*glint),water)*(.87+.21*fibre);
            }

            half4 Frag(Varyings i):SV_Target
            {
                // Paint the existing stair stop. Its narrow walkable sides stay untouched.
                float2 p=i.world.zy-float2(0,6.38);
                float grain=CloudNoise(p*float2(91,28));
                float edge=min(1.10-abs(p.x),2.37-abs(p.y));
                float3 wood=float3(.176,.067,.036)*(.76+.42*grain);
                float3 color=wood;
                if(abs(i.world.x-83.6)>.211)
                {
                    if(edge>0) color=Scroll(p,grain);
                    else if(edge<-.16) color=float3(.61,.55,.432)*(.84+.3*grain);
                    else if(abs(edge+.03)<.013 || abs(edge+.12)<.008)
                        color=float3(.78,.475,.168);
                    else if(edge<-.049 && edge>-.09) color=float3(.054,.128,.118);
                }
                float shadow=MainLightRealtimeShadow(TransformWorldToShadowCoord(i.world));
                return half4(GardenAir(color*(.54+.46*shadow)*lerp(.72,1,smoothstep(3.6,5,i.world.y)),i.world),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
