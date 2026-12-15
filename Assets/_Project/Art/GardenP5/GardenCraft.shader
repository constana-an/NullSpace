Shader "NullSpace/C8/P5/GardenCraft"
{
    Properties
    {
        [HideInInspector] _GardenGrid ("Garden lattice", 2D) = "gray" {}
        _Wood ("Timber", 2D) = "white" {}
        _Stone ("Limestone", 2D) = "white" {}
        [Normal] _Bump ("Stone grain", 2D) = "bump" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma shader_feature_local_fragment _GARDEN_GRID
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "C8Mist.hlsl"
            #include "C8Daylight.hlsl"
            #include "C8Surface.hlsl"
            TEXTURE2D(_Wood); SAMPLER(sampler_Wood);
            TEXTURE2D(_Stone); SAMPLER(sampler_Stone);
            TEXTURE2D(_Bump); SAMPLER(sampler_Bump);

            struct View
            {
                float4 clip:SV_POSITION;
                float3 world:TEXCOORD0;
                float3 local:TEXCOORD1;
                half3 n:TEXCOORD2;
                float4 uv:TEXCOORD3;
                half4 tint:COLOR;
            };

            View Vert(float3 p:POSITION,half3 n:NORMAL,float4 uv:TEXCOORD0,half4 tint:COLOR)
            {
                View o;
                o.local=p;
                o.world=TransformObjectToWorld(p);
                o.clip=TransformWorldToHClip(o.world);
                o.n=TransformObjectToWorldNormal(n);
                o.uv=uv;
                o.tint=tint;
                return o;
            }

            // Finish codes live in vertex alpha so each movable piece needs one draw per pass.
            half4 Frag(View i):SV_Target
            {
                float2 uv=i.uv.xy;
                half3 n=normalize(i.n);
                half3 view=GetWorldSpaceNormalizeViewDir(i.world);
                half3 base=i.tint.rgb*i.tint.rgb;
                half kind=i.tint.a;
                half edge=smoothstep(.41,.50,max(abs(i.uv.z),abs(i.uv.w)));
                half grit=SAMPLE_TEXTURE2D(_Stone,sampler_Stone,uv*2.1).g;
                half weather=CloudNoise(uv*17)+.35*CloudNoise(uv*69);
                half metal=0,glaze=0,rough=.64;
                float relief=0;
                if(kind>.94)
                {
                    // Light fades at the edges of each silk panel and along its horizontal ribs.
                    half frame=smoothstep(.31,.5,abs(i.uv.w));
                    half glow=(.82+.18*cos(i.uv.z*4.7))*(1-.21*frame);
                    half rib=1-.12*smoothstep(.75,1,cos(uv.x*153));
                    return half4(GardenAir(base*(1.3-.39*edge)*glow*rib*(.96+.12*weather),i.world),1);
                }
                if(kind<.16)
                {
                    half fibre=SAMPLE_TEXTURE2D(_Wood,sampler_Wood,uv*float2(.55,1.74)).r;
                    base*=clamp(.49+fibre*2.74+grit*.34,.56,1.52)*(.78+.29*weather+.13*edge);
                    half wear=saturate(edge*.53+fibre*.27+.43*(1-weather));
                    half endGrain=smoothstep(.38,.5,abs(i.uv.z))*(1-fibre);
                    base*=1-.17*endGrain;
                    rough=.72-.34*wear+.13*endGrain;
                    relief=.0019*fibre+.00037*grit;
                    glaze=.11+.23*wear;
                }
                else if(kind<.48)
                {
                    half patina=smoothstep(.96,1.34,weather+grit)*(1-edge);
                    base=lerp(base,half3(.033,.125,.107),.82*patina);
                    metal=1-.9*patina;
                    rough=.49+.3*patina-.18*edge;
                    relief=.00072*(grit-patina);
                    base*=(.68+.58*edge)*(.67+.49*weather);
                    glaze=.47+.32*metal;
                }
                else if(kind<.79)
                {
                    half grain=SAMPLE_TEXTURE2D(_Stone,sampler_Stone,uv*.67).r;
                    half3 bump=UnpackNormal(SAMPLE_TEXTURE2D(_Bump,sampler_Bump,uv));
                    float3 axis=abs(n.y)>.94 ? float3(1,0,0) : normalize(cross(n,half3(0,1,0)));
                    n=normalize(n+.16*(bump.x*axis+bump.y*cross(axis,n)));
                    base*=(.28+grain*1.35+grit*.91)*(.62+.4*weather)*(1-.27*edge);
                    // Water remains at the mortar, but foot traffic wears
                    // the middle of an upward-facing slab pale and satin.
                    half top=smoothstep(.71,.99,n.y);
                    half border=smoothstep(.35,.5,max(abs(i.uv.z),abs(i.uv.w)));
                    half chip=smoothstep(.69,1.08,weather+.45*grain)*border;
                    half runoff=CloudNoise(i.world.xz*1.38+i.world.y*.085);
                    half damp=saturate(.45*border+.52*chip+(.18+.33*runoff)*(1-top));
                    half wear=top*(1-border)*smoothstep(.34,.96,weather);
                    base=lerp(base,half3(.092,.113,.085),damp*.26);
                    base*=(1-.35*damp+.15*wear);
                    n=normalize(n+.12*chip*(bump.x*axis+bump.y*cross(axis,n)));
                    glaze=.09+.19*wear+.23*damp;
                    rough=clamp(.81-.26*wear-.42*damp,.32,.83);
                }
                else
                {
                    // Speckled cuticle. Long cells follow the diagonal side veins.
                    float2 cell=float2(uv.x-.85*abs(uv.y),uv.y);
                    half tissue=CloudNoise(cell*float2(29,5));
                    base*=(.66+.36*tissue+.28*weather)*(1-.21*edge);
                    glaze=.32;
                }
                n=GrainNormal(i.world,n,relief);
                Light sun=GardenSun(i.world);
                half diffuse=saturate(dot(n,sun.direction))*sun.shadowAttenuation;
                half3 ambient=GardenSky(n)+.034*abs(n.z);
                half3 c=base*(ambient*(1-.42*metal)+sun.color*diffuse*(.82-.61*metal));
                half3 spec=GardenHighlight(base,n,view,sun.direction,metal,rough);
                half sky=smoothstep(-.1,.21,reflect(-view,n).y);
                half rim=pow(1-saturate(dot(n,view)),4);
                c+=sun.color*spec*diffuse*.78;
                c+=glaze*(.15*rim+sky*(.041+.083*metal)*(.5+.63*weather));
                c+=metal*base*lerp(half3(.23,.15,.10),half3(.49,.58,.65),sky);
                if(kind>.49 && kind<.58)
                {
                    // Six fixed lanterns above the wet paving. Confine the pool to
                    // their own stone course. No realtime lights or reflection pass.
                    float2 p=i.local.xz-float2(.22,.54);
                    p.y-=1.29*clamp(round(p.y/1.29),0,5);
                    float2 ray=p-float2(view.x,view.z)*min(2.1,1/max(.1,view.y));
                    half bloom=.28*exp2(-4*dot(p,p))+.78*exp2(-14*dot(ray,ray));
                    c+=half3(1,.53,.17)*bloom*(1-edge)*(.47+.6*weather);
                }
                c=GardenAir(c,i.world);
                return half4(c,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
