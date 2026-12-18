Shader "NullSpace/C8/Cleft limestone"
{
    Properties { [HideInInspector] _Valley ("Density and sunlight", 3D) = "" {}  [HideInInspector] _GardenGrid ("Garden lattice", 2D) = "gray" {}  _Rock("Weathered stone", 2D)="white"{}  _RockN("Scan normal (near)", 2D)="bump"{} }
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
            #pragma target 3.5
            #define C8_VALLEY
            #include "C8Mist.hlsl"
            #include "C8Daylight.hlsl"
            TEXTURE2D(_Rock);
            SAMPLER(sampler_Rock);
            TEXTURE2D(_RockN);
            SAMPLER(sampler_RockN);
            // Near-range scan detail (P8, 2026-12-18): triplanar rock_surface normal (whiteout blend) and the scan's
            // own light and dark from _Rock.r. One repeat per 2.2 m. Fades out by 24 m, where the far branch takes over.
            #define SCAN_K .455
            half3 ScanNormal(float3 p,half3 n,half3 w)
            {
                half3 tx=UnpackNormal(SAMPLE_TEXTURE2D(_RockN,sampler_RockN,p.zy*SCAN_K));
                half3 ty=UnpackNormal(SAMPLE_TEXTURE2D(_RockN,sampler_RockN,p.xz*SCAN_K));
                half3 tz=UnpackNormal(SAMPLE_TEXTURE2D(_RockN,sampler_RockN,p.xy*SCAN_K));
                tx=half3(tx.xy+n.zy,abs(tx.z)*n.x);
                ty=half3(ty.xy+n.xz,abs(ty.z)*n.y);
                tz=half3(tz.xy+n.xy,abs(tz.z)*n.z);
                return normalize(tx.zyx*w.x+ty.xzy*w.y+tz.xyz*w.z);
            }
            half ScanShade(float3 p,half3 w)
            {
                return SAMPLE_TEXTURE2D(_Rock,sampler_Rock,p.zy*SCAN_K).r*w.x+
                    SAMPLE_TEXTURE2D(_Rock,sampler_Rock,p.xz*SCAN_K).r*w.y+
                    SAMPLE_TEXTURE2D(_Rock,sampler_Rock,p.xy*SCAN_K).r*w.z;
            }
            struct Varyings
            {
                float4 clip:SV_POSITION;
                float3 p:TEXCOORD0;
                half3 n:TEXCOORD1;
                half tone:TEXCOORD2;
                half2 bedding:TEXCOORD3;
            };
            Varyings Vert(float3 p:POSITION,float3 n:NORMAL,half4 c:COLOR)
            {
                Varyings o;
                o.p=TransformObjectToWorld(p);
                o.clip=TransformWorldToHClip(o.p);
                o.n=TransformObjectToWorldNormal(n);
                o.tone=c.r;
                o.bedding=c.gb;
                return o;
            }

            half4 Frag(Varyings i):SV_Target
            {
                float3 p=i.p;
                float h=p.y+6.47*(1-smoothstep(18,38,p.z));
                float reach=distance(p,_WorldSpaceCameraPos);
                // Rock under the clear Mirror Lake (surface 3.35, Ripples plane x 60.5..93.5, z -15..17) is seen
                // through the water: give it the deep lake tone, not the valley cloud sea, which showed as white
                // stepped shapes in the lake (playtest 2026-12-18).
                UNITY_BRANCH if(p.y<3.3 && p.x>60.5 && p.x<93.5 && p.z>-15 && p.z<17)
                    return half4(lerp(half3(.024,.083,.098),half3(.011,.038,.06),saturate((3.3-p.y)/9)),1);
                UNITY_BRANCH if(h< -1.4) return half4(ValleyLight(i.clip,reach,unity_FogColor.rgb),1);
                half3 n=normalize(i.n);
                half3 w=abs(n);
                w*=w;
                // Erosion follows the grain on upright faces. On ledges use the top projection.
                float2 k=float2(.28,.091);
                half rock=SAMPLE_TEXTURE2D(_Rock,sampler_Rock,p.zy*k).g*w.x+
                    SAMPLE_TEXTURE2D(_Rock,sampler_Rock,p.xz*.32).g*w.y+
                    SAMPLE_TEXTURE2D(_Rock,sampler_Rock,p.xy*k).g*w.z;
                // The two spare vertex channels carry the strike and bed
                // thickness of a whole outcrop, including its upper cap.
                float dip=i.bedding.x-.5;
                float scale=.56+i.bedding.y;
                float strike=(.83+.49*dip)*p.x+(.63-.72*dip)*p.z+dip*p.y*.74;
                float fold=sin(strike*.43+.11*p.y)+.42*sin(.82*p.z-.16*p.y);
                float2 joint=float2(strike*scale+.094*fold,p.y*.12*scale+.046*p.x+.082*fold);
                half strata=SAMPLE_TEXTURE2D(_Rock,sampler_Rock,joint+.26*rock).g;
                // Detail follows physical distance, not the view axis. A
                // pan across the landing must not re-shade a stationary ridge.
                float2 grainUV=float2(p.x*.69+p.z*.53,p.y*.71+p.z*.34-p.x*.15);
                float grainWidth=max(length(ddx(grainUV)),length(ddy(grainUV)));
                half3 distant=lerp(half3(.075,.122,.131),half3(.38,.36,.29),saturate(rock*1.8+strata*.35));
                half band=smoothstep(.21,.57,strata+.64*rock);
                distant*=lerp(half3(.56,.67,.79),half3(1.23,1.18,1.03),band);
                half sunlit=saturate(dot(n,_MainLightPosition.xyz)*.84+.16);
                // Broad strokes still read on the ridgeline after the close
                // grain disappears. Their direction follows each inclined bed.
                float2 faceUV=float2(strike*.55,p.y*.146+dip*strike*.17);
                float faultMask=CloudNoise(faceUV+.31*fold);
                float ledges=CloudNoise(float2(.28*strike,.67*p.y+.13*strike)+faultMask);
                float chisel=CloudNoise(3.3*faceUV+float2(ledges,.44*faultMask));
                float scarp=smoothstep(.27,.74,.55*faultMask+.32*chisel+.13*ledges);
                float growth=smoothstep(.46,.73,.56*ledges+.44*faultMask+.29*n.y);
                distant*=lerp(half3(.34,.49,.63),half3(1.21,1.12,.94),scarp);
                distant=lerp(distant,half3(.036,.094,.081),growth*.76);
                half3 grazing=half3(1.36,.86,.41)*saturate(dot(n,normalize(float3(.86,.44,.12))))*scarp;
                half3 farLit=GardenAir(distant*i.tone*(GardenSky(n)+_MainLightColor.rgb*sunlit*.8+grazing),p);
                float cool=smoothstep(18.,42.,reach)*(1.-smoothstep(70.,125.,reach));
                farLit=lerp(farLit,half3(.076,.186,.268),.48*cool*(1.-.84*sunlit));
                half pocket=SAMPLE_TEXTURE2D(_Rock,sampler_Rock,p.xz*.073+p.y*float2(.012,.048)).g;
                half gorge=smoothstep(25,43,p.z);
                bool cloud=min(p.y,_WorldSpaceCameraPos.y)<6.85;
                half face=smoothstep(2.5,7.3,h)*gorge*(1-smoothstep(60,93,reach));
                half3 sides=lerp(half3(.29,.43,.52),half3(.89,.89,.81),sunlit*.84+.16*rock);
                farLit*=lerp(1,sides,face);
                // No fine erosion or shadow lookup on the far skyline.
                UNITY_BRANCH if(reach>65)
                {
                    UNITY_BRANCH if(cloud) farLit=ValleyLight(i.clip,reach,farLit);
                    return half4(farLit,1);
                }
                half grit=SAMPLE_TEXTURE2D(_Rock,sampler_Rock,p.xz*.79+p.y*float2(.16,.52)).g;
                // Break up bedding planes with long vertical joints and patches of moss.
                float2 shear=float2(.27*p.x-.32*p.z,p.y*.19+.05*p.z);
                half detail=SAMPLE_TEXTURE2D(_Rock,sampler_Rock,shear+rock*.42).g;
                half edge=smoothstep(.21,.51,strata+.31*grit);
                // Rain cuts channels through softer strata. Moss gathers in
                // broken pockets on the upper shoulders and on narrow ledges.
                float2 ledge=float2(.71*p.x+.49*p.z,p.y*1.91+.24*p.x-.13*p.z);
                float strataNoise=CloudNoise(ledge*float2(.37,.57)+detail*.49);
                float vein=abs(strataNoise+.19*detail+.083*grit-.56);
                float footprint=max(fwidth(ledge.y),fwidth(ledge.x));
                half weather=1-smoothstep(.15,.91,footprint);
                half bedding=(1-smoothstep(.004,.044,vein))*weather*smoothstep(.16,.36,grit+.37*rock);
                half streak=smoothstep(.22,.72,CloudNoise(float2(shear.x*15,p.y*.39)+detail*.4));
                // Fine limestone chips leave holes in the moss. Suppress
                // them before the projected grain falls below a few pixels.
                half nearGrain=(1-smoothstep(8,24,reach))*(1-smoothstep(.026,.095,grainWidth));
                half chips=0;
                UNITY_BRANCH if(nearGrain>0)
                    chips=nearGrain*clamp((SAMPLE_TEXTURE2D_LOD(_Rock,sampler_Rock,grainUV,
                        max(0,log2(max(.001,grainWidth)*1024))).g-.218)*11,-1,1);
                half lichen=smoothstep(.42,.585,pocket+.19*n.y+.24*grit+.21*rock+.074*streak+.14*chips);
                half3 pigment=lerp(half3(.056,.109,.115),half3(.47,.45,.355),saturate(1.32*rock+.42*edge));
                pigment=lerp(pigment,half3(.082,.145,.062),lichen*.82);
                // Vertical joints and inclined beds continue over the entire
                // face. Use their height gradient for raking light, not dark
                // stripes painted down the rock irrespective of orientation.
                // The bed terminates at a fault. Warp its height in metres before
                // taking the slope so a pan never reveals a lattice of equal courses.
                float2 fault=float2(.31*strike+.17*shear.x,p.y*.22-.12*shear.x);
                float slip=CloudNoise(fault+.23*fold);
                float flank=CloudNoise(float2(.49*p.z-.32*p.x,.14*p.y)+.39*slip);
                float2 wall=float2(strike*scale*.67,p.y*.21+dip*.18*strike);
                float split=CloudNoise(wall+float2(.57*slip+.15*detail,.11*shear.x+.34*flank));
                float across=p.y*scale+.16*strike-.17*p.z+1.31*slip+.25*fold;
                float bed=CloudNoise(float2(.42*shear.x+.28*flank,.51*across+.19*detail));
                float jointLine=abs(bed+.086*split-.54);
                float breakage=(1-smoothstep(.003,.056,jointLine))*smoothstep(.46,.78,flank)*weather;
                float seam=smoothstep(.009,.131,abs(split-.5)+.069*bed);
                float height=.148*split+.061*seam+.128*bed+.024*strata+.0018*chips
                    +weather*(.018*streak+.019*grit)-.009*bedding-.028*breakage;
                // Exfoliation across the steep faces. Two skewed coordinates
                // keep the runs from collapsing on walls parallel to the strike.
                float2 plane=float2(.78*p.x-.68*p.z,.59*p.y+.14*p.z+.17*dip*p.x);
                float ribs=CloudNoise(plane*float2(2.1,.67)+.92*slip+.53*bed);
                float cracks=CloudNoise(float2(2.72*strike,1.14*p.y)+.55*ribs+1.12*slip);
                float gully=smoothstep(.013,.153,abs(cracks+.28*ribs-.61));
                float frost=CloudNoise(plane*float2(9.5,3.4)+float2(.67*ribs,cracks));
                float erosion=CloudNoise(plane*float2(20.6,12.4)+.95*frost+.55*ribs);
                float weathering=(1-smoothstep(.041,.16,fwidth(plane.x)+fwidth(plane.y)));
                height+=.119*ribs+.089*cracks+.035*gully+.014*frost+.005*weathering*erosion;
                float3 dx=ddx(p),dy=ddy(p);
                float3 u=cross(dy,n),v=cross(n,dx);
                float det=dot(dx,u);
                float3 gradient=(ddx(height)*u+ddy(height)*v)*sign(det)/max(1e-7,abs(det));
                float rough=1-smoothstep(32,67,reach);
                n=normalize(n-rough*gradient*rsqrt(1+dot(gradient,gradient)));
                half near=1-smoothstep(9,24,reach);
                half scan=.5;
                UNITY_BRANCH if(near>0)
                {
                    half3 wn=pow(abs(n),4);
                    wn/=wn.x+wn.y+wn.z;
                    n=normalize(lerp(n,ScanNormal(p,n,wn),.85*near));
                    scan=lerp(.5,ScanShade(p,wn),near);
                }
                half runoff=streak*(1-abs(n.y))*(1-lichen);
                half ledgeMoss=smoothstep(.54,.8,slip+.19*n.y+.12*chips)*smoothstep(.48,.83,flank);
                pigment=lerp(pigment,half3(.089,.135,.064),.58*ledgeMoss);
                pigment*=(1+.26*chips)*lerp(.62,1.085,seam)*(.64+.57*bed+.16*slip)
                    *(1-.25*bedding-.18*runoff);
                pigment+=half3(.083,.074,.051)*smoothstep(.63,.88,strataNoise)*seam*(1-lichen);
                Light sun=GardenSun(p);
                half diffuse=saturate(dot(n,sun.direction)*.88+.12)*sun.shadowAttenuation;
                half3 lit=pigment*(GardenSky(n)+sun.color*diffuse*.83);
                float wash=(1-smoothstep(1.7,3.6,abs(p.x-54.84)))*smoothstep(4,9,p.z)
                    *(1-smoothstep(10,14,p.z))*(1-smoothstep(2,5,p.y+streak));
                lit*=lerp(half3(1,1,1),half3(.39,.54,.6),wash)*(1-.51*breakage);
                lit*=i.tone*(.55+1.52*rock+.63*grit+.28*edge);
                float fissure=abs(flank+.21*slip+.15*detail-.62);
                half broken=smoothstep(.18,.34,strata+.31*grit);
                half crevice=(1-smoothstep(.008,.042,fissure))*(1-broken);
                lit*=(1-.38*crevice*weather)*(.51+1.32*detail+1.05*pocket);
                lit+=half3(.034,.028,.015)*smoothstep(.27,.39,grit+.42*detail);
                half patina=smoothstep(.51,.88,ribs*.61+frost*.39+n.y*.31+.16*i.bedding.x);
                // Moss holds on ledges and shoulders; steep faces show bare limestone.
                patina*=lerp(.4,1,smoothstep(.15,.65,n.y));
                lit*=.4+1.2*scan;
                half mineral=lerp(.56,1.46,ribs)*lerp(.81,1.19,frost)*lerp(.73,1.27,lerp(.5,erosion,weathering));
                lit*=mineral*lerp(.61,1.06,gully);
                lit*=lerp(half3(.74,.91,1.09),half3(1.11,1.04,.89),saturate(.28+diffuse+.36*ribs));
                lit=lerp(lit,half3(.048,.095,.038)*(.43+1.43*diffuse+.4*erosion),.71*patina);
                lit=lerp(GardenAir(lit,p)*lerp(1,sides,face),farLit,smoothstep(24,65,reach));
                UNITY_BRANCH if(cloud) lit=ValleyLight(i.clip,reach,lit);
                return half4(lit,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
