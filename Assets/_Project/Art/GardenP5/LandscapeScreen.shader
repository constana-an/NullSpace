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
                    // Broken hemp-fibre strokes below the crest. Follow the rock
                    // face and wash the fine ink out towards the foot of each peak.
                    float rake=x+.072*sin(5*d+k)+.036*broken;
                    float dry=CloudNoise(float2(89*rake,9*d+27*k));
                    float stroke=smoothstep(.53,.86,dry)*(1-smoothstep(.045,.72,-d));
                    float outline=(1-smoothstep(.004,.029,abs(d)))*saturate(broken);
                    ridge=lerp(ridge,ink,(.14+.047*k)*stroke+.34*outline);
                    sky=lerp(sky,ridge,1-smoothstep(-.014,.014,d));
                }
                float glint=CloudNoise(p*float2(3,71));
                float water=1-smoothstep(-1.77,-1.69,p.y);
                float3 paint=lerp(sky,lerp(ink,mist,.22+.55*glint),water);
                float aa=max(fwidth(p.y),.002);
                // A flight across the unpainted sky. Broken brush tips and three
                // different spans keep the silhouette clear at the lake entrance.
                for(int j=0;j<3;j++)
                {
                    float2 q=(p-float2(.42-.19*j,1.73-.13*j))*(1+.31*j);
                    float wing=abs(q.y-.39*abs(q.x)+.0016*sin(q.x*91)+2.1*q.x*q.x);
                    float mask=(1-smoothstep(.004,.008+aa,wing))*(1-smoothstep(.078,.119,abs(q.x)));
                    paint=lerp(paint,ink,mask*.92);
                }
                // Narrow red seal cut into the lower bank, above the brocade.
                float2 seal=abs(p-float2(-.79,-1.91));
                float border=max(seal.x-.074,seal.y-.162);
                float cut=min(abs(border+.018),abs(max(seal.x-.032,abs(seal.y-.064)-.044)));
                float vermilion=(1-smoothstep(0,aa,border))*smoothstep(.003,.008+aa,cut);
                paint=lerp(paint,float3(.64,.082,.036),vermilion*(.76+.24*fibre));
                // A single skiff in the reserve below the mountain.
                float2 boat=p-float2(.39,-2.03);
                float hull=abs(boat.y-.91*boat.x*boat.x);
                float cabin=abs(length(boat*float2(.78,1))-.057);
                float hullInk=(1-smoothstep(.006,.016+aa,hull))*(1-smoothstep(.115,.167,abs(boat.x)));
                float roofInk=(1-smoothstep(.004,.009+aa,cabin))*smoothstep(0,.009,boat.y);
                paint=lerp(paint,ink,saturate(hullInk+roofInk)*.94);
                float horizon=saturate(1-abs(p.y+1.76)*2.7);
                float gilt=smoothstep(.67,.83,glint)*horizon*exp(-4*abs(p.x+.46));
                paint+=float3(.62,.30,.06)*gilt;
                float weave=sin(630*p.x)*sin(480*p.y)*(1-saturate(aa*132));
                return paint*(.86+.23*fibre+.045*weave);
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
