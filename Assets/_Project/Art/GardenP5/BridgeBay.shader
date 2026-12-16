Shader "NullSpace/C8/P5/BridgeBay"
{
    Properties
    {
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

            half4 Frag(View i):SV_Target
            {
                float3 p=i.local;
                half3 n=normalize(i.n);
                half3 view=GetWorldSpaceNormalizeViewDir(i.world);
                half3 eye=TransformWorldToObjectDir(view);
                half3 base=i.tint.rgb*i.tint.rgb;
                float2 uv=i.uv.xy;
                half edge=max(abs(i.uv.z),abs(i.uv.w));
                half rim=smoothstep(.425,.497,edge);
                half grit=SAMPLE_TEXTURE2D(_Stone,sampler_Stone,uv*1.34).g;
                half broad=SAMPLE_TEXTURE2D(_Stone,sampler_Stone,uv*.49).g;
                // Keep grain in the near field without crawling across distant boards.
                float footprint=length(fwidth(uv));
                half coarse=lerp(CloudNoise(uv*23.7),.5,smoothstep(.016,.042,footprint));
                half mottling=coarse+.46*lerp(CloudNoise(uv*92),.5,smoothstep(.004,.011,footprint));
                half fine=lerp(CloudNoise(uv*265),.5,smoothstep(.002,.005,footprint));
                float bayX=clamp(round(p.x/2.5),-2,2)*2.5;
                float localX=p.x-bayX;
                half wet=0;
                half metal=0;
                half rough=.72;
                float relief=0;
                half contact=1;
                half sky=0;
                if(i.tint.a<.16)
                {
                    half streak=SAMPLE_TEXTURE2D(_Wood,sampler_Wood,uv*float2(.46,1.52)).r;
                    base*=clamp(.53+streak*2.7+grit*.36,.62,1.38);
                    base*=(.78+.26*mottling+.07*fine)*(.89+.24*rim);
                    half varnish=saturate(.31+.63*rim+.37*streak-.25*mottling);
                    rough=lerp(.72,.34,varnish);
                    relief=.0018*streak+.00048*fine;
                    contact=1-.18*smoothstep(.397,.5,abs(i.uv.z));
                    contact*=1-.38*smoothstep(2.83,3.18,p.y);
                    // Soft contact just beneath each brass collar and rafter.
                    float collar=min(abs(p.y-.45),min(abs(p.y-1),abs(p.y-2.54)));
                    contact*=.62+.38*smoothstep(.034,.176,collar);
                    float joist=abs(frac(localX/.24+.5)-.5);
                    if(p.y>3.10) contact*=.55+.45*smoothstep(.14,.38,joist);
                    if(abs(p.z)>1.05 && abs(p.y-1.05)<.066)
                        contact*=.6+.4*smoothstep(.03,.126,abs(frac(p.x*2)-.5)*.5);
                }
                else if(i.tint.a<.5)
                {
                    metal=1;
                    half patina=smoothstep(.92,1.36,mottling+.59*grit+.13*fine)*(1-rim);
                    base=lerp(base,half3(.041,.135,.112),patina*.86);
                    metal=1-.88*patina;
                    rough=clamp(.48+.31*patina-.17*rim+.055*fine,.28,.86);
                    relief=.0007*(grit-patina);
                    base*=(.61+rim*.65)*(.68+.4*mottling+.14*fine);
                }
                else
                {
                    base*=(.17+1.12*broad+.93*grit)*(.58+.34*mottling+.23*fine);
                    if(i.tint.a>.9)
                    {
                        // Rain catches the outer courses and settles in the joints.
                        half3 bump=UnpackNormal(SAMPLE_TEXTURE2D(_Bump,sampler_Bump,uv*1.34));
                        // Wind pushes rain into each mouth. The centre lane is
                        // burnished by feet, the narrow verge holds standing water.
                        half endRain=smoothstep(4.68,6.5,abs(p.x));
                        half damp=smoothstep(.31,.98,abs(p.z)+.28*(broad-.28));
                        half edgeWater=smoothstep(.415,.485,edge);
                        wet=saturate(.16+.66*damp+.18*endRain+.21*rim+
                            .27*(coarse-.5)+.48*(grit-.4));
                        // A raised stone nosing sheds the film at each abutment.
                        half endStone=smoothstep(5.64,6.31,abs(p.x));
                        wet*=1-.71*endStone;
                        base*=lerp(half3(1,1,1),half3(1.18,1.08,.96),endStone);
                        base*=1-.39*wet;
                        base*=1-.23*edgeWater;
                        rough=lerp(.78,.32,wet);
                        n=normalize(n+TransformObjectToWorldDir(float3(bump.x,0,bump.y),false)*.15);
                        contact=(1-.31*rim)*(1-.32*smoothstep(.84,1.0,abs(p.z)));
                        // A reflected ray can see daylight through the side openings,
                        // but not through the roof. No capture camera or extra pass.
                        half3 ray=reflect(-eye,TransformWorldToObjectDir(n));
                        float side=ray.z>0 ? 1.15 : -1.15;
                        float travel=abs(side-p.z)/max(.001,abs(ray.z));
                        float2 exitPoint=p.xy+travel*ray.xy;
                        // Trace the actual post pitch and the red-marked
                        // opening. At grazing angles the ray leaves via an end.
                        float distanceToEnd=6.5-abs(exitPoint.x);
                        float blur=.018+min(.12,travel*.024);
                        float postGap=abs(frac(exitPoint.x/2.5)-.5)*2.5;
                        float barGap=abs(frac(exitPoint.x*2)-.5)*.5;
                        half clear=smoothstep(.085,.115+blur,postGap);
                        half slot=smoothstep(.014,.032+blur,barGap);
                        half rail=smoothstep(.06,.107+blur,abs(exitPoint.y-1));
                        if (side>0 && exitPoint.x > -3.75 && exitPoint.x < -1.25) slot=rail=1;
                        half open=smoothstep(.14,.32,exitPoint.y)*(1-smoothstep(2.27,2.68,exitPoint.y));
                        open*=clear*lerp(.16,1,rail*slot);
                        float endHeight=p.y+ray.y*(6.5-sign(ray.x)*p.x)/max(.001,abs(ray.x));
                        half mouth=1-smoothstep(2.42,2.96,endHeight);
                        open=lerp(mouth*.82,open,smoothstep(-.12,.12,distanceToEnd));
                        sky=(.045+.955*open)*wet*(1-.73*rim)*(.21+.48*pow(1-saturate(dot(n,view)),3));
                    }
                }
                // Darken the foot of each post and the underside of its collars.
                float2 foot=abs(abs(float2(localX,p.z))-float2(1.25,1.15));
                half post=1-smoothstep(.15,.28,max(foot.x,foot.y));
                contact*=1-.29*post*(1-smoothstep(0,.15,p.y));
                n=GrainNormal(i.world,n,relief);
                Light sun=GardenSun(i.world);
                half direct=saturate(dot(n,sun.direction))*sun.shadowAttenuation;
                half facing=saturate(dot(n,view));
                half gloss=pow(1-facing,4);
                half3 spec=GardenHighlight(base,n,view,sun.direction,metal,rough);
                half3 ambient=GardenSky(n);
                half3 r=reflect(-view,n);
                half band=smoothstep(-.18,.01,r.y)*(1-smoothstep(.38,.86,r.y));
                half shine=band*(.35+.65*abs(r.z))*(.35+.65*mottling);
                half top=smoothstep(2.4,3.05,p.y);
                // Openings at both sides light the wood across its grain.
                ambient+=half3(.16,.18,.19)*abs(n.z)*(.45+.55*top);
                ambient*=1-.42*metal;
                ambient+=half3(.15,.063,.018)*smoothstep(2.33,2.95,p.y);
                half3 c=base*(ambient+sun.color*direct*(.84-.59*metal))*contact;
                c+=sun.color*spec*direct*(.69+.19*wet);
                if (i.tint.a<.5)
                    c+=contact*shine*lerp(half3(.034,.032,.03),base*1.08+.067,metal);
                c+=gloss*(.064+.18*metal+.039*wet);
                c+=sky*half3(.73,.91,1);
                c=GardenAir(c,i.world);
                return half4(c,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
