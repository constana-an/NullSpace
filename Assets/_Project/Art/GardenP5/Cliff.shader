Shader "NullSpace/C8/Cleft limestone"
{
    Properties { _Rock("Weathered stone", 2D)="white"{} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "C8Mist.hlsl"
            #include "C8Daylight.hlsl"
            TEXTURE2D(_Rock);
            SAMPLER(sampler_Rock);
            struct Varyings
            {
                float4 clip:SV_POSITION;
                float3 p:TEXCOORD0;
                half3 n:TEXCOORD1;
                half tone:TEXCOORD2;
            };
            Varyings Vert(float3 p:POSITION,float3 n:NORMAL,half4 c:COLOR)
            {
                Varyings o;
                o.p=TransformObjectToWorld(p);
                o.clip=TransformWorldToHClip(o.p);
                o.n=TransformObjectToWorldNormal(n);
                o.tone=c.r;
                return o;
            }

            half4 Frag(Varyings i):SV_Target
            {
                float3 p=i.p;
                half3 n=normalize(i.n);
                half3 w=abs(n);
                w*=w;
                // Erosion follows the grain on upright faces. On ledges use the top projection.
                float2 k=float2(.28,.091);
                half rock=SAMPLE_TEXTURE2D(_Rock,sampler_Rock,p.zy*k).g*w.x+
                    SAMPLE_TEXTURE2D(_Rock,sampler_Rock,p.xz*.32).g*w.y+
                    SAMPLE_TEXTURE2D(_Rock,sampler_Rock,p.xy*k).g*w.z;
                float2 joint=float2(.83*p.x+.63*p.z,p.y*.12+.046*p.x);
                half strata=SAMPLE_TEXTURE2D(_Rock,sampler_Rock,joint+.26*rock).g;
                half grit=SAMPLE_TEXTURE2D(_Rock,sampler_Rock,p.xz*.79+p.y*float2(.16,.52)).g;
                // Break up bedding planes with long vertical joints and patches of moss.
                float2 shear=float2(.27*p.x-.32*p.z,p.y*.19+.05*p.z);
                half pocket=SAMPLE_TEXTURE2D(_Rock,sampler_Rock,p.xz*.073+p.y*float2(.012,.048)).g;
                half detail=SAMPLE_TEXTURE2D(_Rock,sampler_Rock,shear+rock*.42).g;
                half edge=smoothstep(.21,.51,strata+.31*grit);
                half lichen=smoothstep(.36,.55,pocket+.22*n.y+.27*grit+.12*rock);
                half3 pigment=lerp(half3(.056,.109,.115),half3(.47,.45,.355),saturate(1.32*rock+.42*edge));
                pigment=lerp(pigment,half3(.105,.209,.055),lichen*.92);
                // Vertical joints and inclined beds continue over the entire
                // face. Use their height gradient for raking light, not dark
                // stripes painted down the rock irrespective of orientation.
                float2 wall=float2(.79*p.x+.67*p.z,p.y*.174);
                float split=CloudNoise(wall+float2(detail,.14*shear.x));
                float bed=CloudNoise(float2(.28*shear.x,p.y*.83+.21*p.z)+pocket);
                float seam=smoothstep(.02,.16,abs(split-.46)+.06*bed);
                float height=.135*split+.087*seam+.052*bed+.031*strata;
                float3 dx=ddx(p),dy=ddy(p);
                float3 u=cross(dy,n),v=cross(n,dx);
                float det=dot(dx,u);
                float3 gradient=(ddx(height)*u+ddy(height)*v)*sign(det)/max(1e-7,abs(det));
                float rough=1-smoothstep(18,56,distance(p,_WorldSpaceCameraPos));
                n=normalize(n-rough*gradient*rsqrt(1+dot(gradient,gradient)));
                pigment*=lerp(.54,1.08,seam)*(.71+.52*bed);
                Light sun=GardenSun(p);
                half diffuse=saturate(dot(n,sun.direction)*.88+.12)*sun.shadowAttenuation;
                half3 lit=pigment*(GardenSky(n)+sun.color*diffuse*.83);
                lit*=i.tone*(.55+1.52*rock+.63*grit+.28*edge);
                float bank=smoothstep(18,38,p.z);
                float fissure=abs(frac(shear.x+shear.y*.21+detail*.45+pocket*1.4)-.5);
                half broken=smoothstep(.18,.34,strata+.31*grit);
                half crevice=(1-smoothstep(.008,.042,fissure))*(1-broken);
                lit*=(1-.47*crevice)*(.51+1.32*detail+1.05*pocket);
                lit+=half3(.034,.028,.015)*smoothstep(.27,.39,grit+.42*detail);
                // Follow the rise of the cloud shelf beneath the study.
                float h=p.y+7.3*(1-bank);
                float wisps=sin(.65*p.x+.41*p.z+_Time.y*.13)+.43*sin(p.z*1.3-.07*_Time.y);
                half cloud=1-smoothstep(-.65,3.92+wisps+1.9*pocket,h);
                lit=GardenAir(lit,p);
                UNITY_BRANCH if (cloud>0) lit=lerp(lit,GardenMist(p),cloud);
                return half4(lit,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
