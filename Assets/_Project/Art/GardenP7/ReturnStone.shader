Shader "NullSpace/C8/Return stone"
{
    Properties
    {
        _BaseMap("Stone",2D)="white"{}
        [HideInInspector] _SkyNoise("Cloud lattice",2D)="grey"{}
        [HideInInspector] _Court("Open court",Float)=0
        [HideInInspector] _P32Light("Study sequence",Float)=0
        [HideInInspector] _TurnDressing("Turn flag stone dress",Float)=0
        _Polish("Stone smoothness (A)",2D)="black"{}
        [Normal] _BumpMap("Grain",2D)="bump"{}
        [HideInInspector] _Lamp0 ("Lamp",Vector)=(0,0,0,0)
        [HideInInspector] _Lamp1 ("Lamp",Vector)=(0,0,0,0)
        [HideInInspector] _Lamp2 ("Lamp",Vector)=(0,0,0,0)
        [HideInInspector] _Lamp3 ("Lamp",Vector)=(0,0,0,0)
        [HideInInspector] _Lamp4 ("Lamp",Vector)=(0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../GardenP5/C8Daylight.hlsl"
            #include "../GardenP5/C8Surface.hlsl"
            TEXTURE2D(_SkyNoise); SAMPLER(sampler_SkyNoise);
            TEXTURE2D(_Polish); SAMPLER(sampler_Polish);
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                float _Court, _P32Light, _TurnDressing;
                float4 _Lamp0, _Lamp1, _Lamp2, _Lamp3, _Lamp4;
            CBUFFER_END

            struct View
            {
                float4 clip:SV_POSITION;
                float3 p:TEXCOORD0;
                half3 n:TEXCOORD1;
                float2 uv:TEXCOORD2;
                half3 fill:TEXCOORD3;
                half3 dress:TEXCOORD4;
            };

            View Vert(float3 p:POSITION,half3 normal:NORMAL,float2 uv:TEXCOORD0,half4 dress:COLOR)
            {
                View o;
                o.p=TransformObjectToWorld(p);
                o.clip=TransformWorldToHClip(o.p);
                o.n=TransformObjectToWorldNormal(normal);
                o.uv=uv;
                o.fill=VertexLighting(o.p,o.n);
                o.dress=dress.rgb;
                return o;
            }

            half3 Direct(Light lamp,half3 base,half3 n,half3 view,half rough)
            {
                half3 spec=GardenHighlight(base,n,view,lamp.direction,0,rough);
                return (base*.89+spec)*lamp.color*saturate(dot(n,lamp.direction))*
                    lamp.shadowAttenuation*lamp.distanceAttenuation;
            }

            // Trace only the local joinery across the floor, to the first
            // wall. Broaden the silhouette with distance, including the
            // transoms. All dimensions are those of the P6 openings in metres.
            half Window(float u,float h,float spread)
            {
                float2 d=abs(float2(u,h-1.63));
                float pane=1-smoothstep(-spread,spread,max(d.x-.85,d.y-.57));
                float rail=1-smoothstep(.012,.022+spread,abs(d.y-.333));
                float post=1-smoothstep(.014,.019+spread,abs(frac(u/.292+.5)-.5)*.292);
                return pane*(1-.6*rail)*(1-.48*post);
            }

            half3 ReturnLight(float3 p,float3 ray,bool study)
            {
                // Use the lamp nearest the window as the local origin. The
                // cabinet side ends before the moving door and never mirrors it.
                float3 origin=study ? _Lamp2.xyz : _Lamp0.xyz;
                float across=study ? p.x-origin.x : origin.z-p.z;
                float along=study ? p.z-origin.z : p.x-origin.x;
                float side=study ? ray.x : -ray.z;
                float farSide=study ? -2.01 : -2.61;
                float t=((side>0 ? .39 : farSide)-across)/max(abs(side),.001)*sign(side);
                float u=along+t*(study ? ray.z : ray.x);
                float h=p.y-origin.y+1.864+t*ray.y;
                float blur=.033+.026*abs(t);
                half fade=smoothstep(.04,.23,abs(side))*(1-smoothstep(3.8,7.0,abs(t)));
                if (study && side<0)
                {
                    // Paired cabinet doors have a wider stile between cases.
                    // Clamp to the actual six panes so the doorway stays dark.
                    float bay=.41+2.412*clamp(round((u-.41)/2.412),0,2);
                    float dx=abs(abs(u-bay)-.568);
                    float frame=max(abs(h-1.664)-.602,dx-.506);
                    half pane=1-smoothstep(-blur,blur,frame);
                    half paper=pane*(.68+.32*smoothstep(-.01,.166,-frame));
                    float mullion=abs(frac(dx/.141+.5)-.5)*.141;
                    half timber=1-smoothstep(.012,.022+blur,mullion);
                    return half3(.32,.189,.073)*paper*fade*(1-.45*timber);
                }
                float center=study ? 1.73+3.54*clamp(round((u-1.73)/3.54),0,2)
                                   : -1.46+2.99*step(.03,u)*step(0,side);
                return half3(.27,.384,.48)*Window(u-center,h,blur)*fade;
            }

            // Reflect the paper shade (0.268 x 0.413 m) and its vertical stays.
            // A broad lobe survives glancing rays when the stays blur together.
            half Lantern(float3 lamp,float3 p,float3 ray)
            {
                float3 delta=lamp-p;
                float along=max(0,dot(delta,ray));
                float3 off=delta-ray*along;
                float u=length(off.xz);
                float v=abs(off.y);
                float blur=.022+.017*along;
                float edge=max(u-.134,v-.207);
                half core=1-smoothstep(-blur,blur,edge);
                half stay=1-smoothstep(.005,.01+blur,abs(u-.068));
                half glow=exp2(-dot(off,off)/(.081+.025*along));
                return (core*(1.17-.28*stay)+.32*glow)*(1-smoothstep(4,8,along));
            }

            // In the open walk only the gap between handrail and eaves sees
            // the sky. Intersect that opening in world space so the post
            // reflections move across individual flags without another camera.
            half GalleryOpening(float3 p,float3 ray)
            {
                float reach=(1.18-(p.z-8)*sign(ray.z))/max(.01,abs(ray.z));
                float h=reach*ray.y;
                float x=p.x+reach*ray.x;
                float post=abs(frac((x-29.6)/3.6+.5)-.5)*3.6;
                float blur=.045+.037*reach;
                float gap=min(post-.07,min(h-.79,2.7-h));
                return smoothstep(-blur,blur,gap)*smoothstep(29,30,x)*
                    (1-smoothstep(97.9,99.6,x))*(1-smoothstep(4.5,10,reach));
            }

            float SkyNoise(float2 p)
            {
                float2 f=frac(p);
                float2 uv=(floor(p)+f*f*(3-2*f)+64.5)/128;
                return SAMPLE_TEXTURE2D_LOD(_SkyNoise,sampler_SkyNoise,uv,0).r;
            }

            // Low frequencies of MorningSky. The wet surface filters the
            // smaller cloud octaves and the direct BRDF supplies the solar disc.
            half3 OpenSky(float3 ray)
            {
                float h=saturate(ray.y);
                float2 q=ray.xz/(.14+h)*float2(2.2,3.6)+_Time.y*.002;
                float rolls=SkyNoise(q);
                half cloud=.49*rolls+.28*SkyNoise(q*2.16+rolls)+.115;
                half3 blue=lerp(unity_FogColor.rgb,half3(.04,.18,.351),sqrt(h));
                half3 veil=lerp(half3(.39,.52,.63),half3(.99,.91,.77),smoothstep(.44,.80,cloud));
                return lerp(blue,veil,.83*smoothstep(.42,.75,cloud)*smoothstep(0,.22,h));
            }

            // Trace the gallery entrance on the incline, including both
            // piers, the underside of the crossbeam and the first dark bay.
            half3 Landing(float3 p,float3 ray)
            {
                half3 sky=OpenSky(ray);
                float t=(p.x-99.758)/max(.01,-ray.x);
                float2 hit=p.zy+t*ray.zy-8;
                float width=abs(hit.x);
                float blur=.026+.021*t;
                float gap=max(width-1.19,hit.y-2.64);
                float roof=max(width-1.57,abs(hit.y-3.05)-.42);
                float post=max(abs(width-1.268)-.08,abs(hit.y-1.43)-1.39);
                half shade=1-smoothstep(-blur,blur,min(roof,post));
                half inside=1-smoothstep(-blur,blur,gap);
                half3 gate=lerp(sky,half3(.101,.124,.133),inside*.83);
                gate=lerp(gate,half3(.124,.055,.028),shade);
                return lerp(sky,gate,(1-smoothstep(7,12,t))*smoothstep(.02,.18,-ray.x));
            }

            // The small contact footprint on the paving extends just past
            // the stone shoes and the raised drainage courses.
            half FootShade(float3 p)
            {
                float d=1;
                if (p.x<100 && p.z<9.201)
                {
                    float post=abs(frac((p.x-29.6)/3.6+.5)-.5)*3.6;
                    d=max(post-.113,1.074-abs(p.z-8));
                }
                else if (p.x<31)
                    d=min(29.48-p.x, p.x-27.19+smoothstep(16.5,16.72,p.z));
                else if (p.z<1.5)
                {
                    // The north wall stops on both sides of the opening.
                    float door=max(0,1.19-abs(p.x-111));
                    d=min(1.36+p.z,length(float2(door,max(0,1.36-p.z))));
                }
                else if (p.x<106)
                    d=.91-abs(p.z-8);
                else
                {
                    // L-shaped terrace. Do not continue a curb across the turn.
                    float2 inner=max(float2(p.x-109.8,p.z-6.8),0);
                    d=min(length(inner),min(112.2-p.x,9.2-p.z))-.20;
                }
                return .71+.29*smoothstep(0,.19,max(0,d));
            }

            half4 Frag(View i):SV_Target
            {
                half3 n=normalize(i.n);
                half3 view=GetWorldSpaceNormalizeViewDir(i.p);
                half top=smoothstep(.68,.9,n.y);
                // Continuous world grain on the incline and slab tops. Keep the
                // authored unwrap on risers, jambs and the sloping drip courses.
                float2 uv=lerp(i.uv,i.p.xz*.66,top);
                half3 base=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv).rgb;
                half pores=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv*3.21).g;
                half3 micro=UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,uv));
                half3 axis=normalize(cross(abs(n.y)>.75 ? half3(0,0,1) : half3(0,1,0),n));
                // The authored alpha distinguishes rough and polished patches.
                // Vary the coverage across several stones, independently of UV0.
                half polish=SAMPLE_TEXTURE2D(_Polish,sampler_Polish,uv*.57).a;
                half pools=smoothstep(.408,.716,polish);
                half damp=smoothstep(.158,.268,SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv*.241).g);
                pools=.67*pools+.33*damp;
                // Stone window sills, wall caps and post bases stay dry.
                half floorMask=1-smoothstep(.01,.04,abs(i.p.y-(i.p.x<100 ? 8 : 10.8)));
                if (i.p.x>=100 && i.p.x<=106 && i.p.z>6.79)
                    floorMask=1-smoothstep(.01,.04,abs(i.p.y-8-(i.p.x-100)*(2.8/6.0)));
                if (_Court>.5) floorMask=1;
                if(_Court<.5 && i.p.x<31 && i.p.z>9)
                {
                    float border=min(29.6-i.p.x,i.p.x-(i.p.z<16.7?27.2:26.76));
                    floorMask*=.42+.58*smoothstep(.01,.46,border);
                }
                half film=floorMask*top*(.51+.38*pools+.11*smoothstep(.14,.27,pores));
                // The outer gate is perpendicular to the direction of travel.
                // Tile drips collect beyond the eaves, not under the lanterns.
                float gateDist=abs(i.p.x+8);
                half gate=(_Court>.5 && i.p.x<0) ? 1-smoothstep(2.1,4.4,gateDist) : 0;
                half drips=smoothstep(.98,1.46,gateDist+.49*(pools-.5));
                film*=lerp(1,.32+.74*drips,gate);
                half wetPatch=smoothstep(.27,.77,pools+.53*(pores-.18));
                if(_Court>.5 || i.p.z<9.201) film*=lerp(.72,1.03,wetPatch);
                n=normalize(n+(.68-.45*film)*(micro.x*axis+micro.y*cross(n,axis)));
                if (_TurnDressing>.5)
                {
                    // Different dressing of the same rain-wet stone. Both
                    // differences are per block so they travel with their
                    // actual cut joints, not a screen decal or a new light.
                    base*=lerp(half3(.77,.835,.86),half3(1.265,1.19,1.055),i.dress.r);
                    film*=lerp(.38,1,i.dress.b);
                }
                half rough=.69-.445*film;
                base*=clamp(.67+1.45*pores,.71,1.34)*(1-.28*film);
                Light sun=GardenSun(i.p);
                half3 lit=base*(GardenSky(n)+i.fill)+Direct(sun,base,n,view,rough);
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData=(InputData)0;
                    inputData.positionWS=i.p;
                    inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.clip);
                    LIGHT_LOOP_BEGIN(GetAdditionalLightsCount())
                        lit+=Direct(GetAdditionalLight(lightIndex,i.p),base,n,view,rough);
                    LIGHT_LOOP_END
                #endif
                half fresnel=Pow4(1-saturate(dot(view,n)));
                // The wet skin is smoother than the underlying stone.
                float3 ray=reflect(-view,normalize(lerp(n,i.n,.31*film)));
                UNITY_BRANCH if (film>.1)
                {
                    half3 bounce;
                    UNITY_BRANCH if (_Court>.5)
                    {
                        // Less standing water on the approaches. Reflected
                        // skylight stays subdued in the lee of a wall or tree.
                        half coverage=film*(.085+.126*pools+.25*fresnel);
                        bounce=OpenSky(ray)*lerp(.34,.87,sun.shadowAttenuation);
                        if(_Court>1.5)
                        {
                            // The polished stones see the same octagonal rebate
                            // as the eye. Sample its sides in the reflected ray.
                            float travel=(22.02-i.p.z)/max(.03,ray.z);
                            float2 at=i.p.xy+travel*ray.xy-float2(23.4,9.52);
                            float2 a=abs(at);
                            float radial=max(max(a.x,a.y),.707107*(a.x+a.y));
                            float blur=.034+.028*max(0,travel)+.098*(1-film);
                            half north=smoothstep(.04,.21,ray.z)*step(0,travel);
                            half opening=(1-smoothstep(1.429-blur,1.429+blur,radial))*north;
                            half gilt=(1-smoothstep(.014,.064+blur,abs(radial-1.456)))*north;
                            half3 light=lerp(half3(.31,.506,.681),half3(1.44,.901,.391),
                                exp2(-5*length(ray.xy-float2(.17,.246))));
                            half3 dark=half3(.038,.021,.014);
                            bounce=lerp(dark,light,opening)+gilt*half3(.37,.168,.035);
                            // Attenuate any ray blocked by the desk at table height.
                            float2 atDesk=i.p.xz+ray.xz*(.78/max(.018,ray.y));
                            float2 cover=abs(atDesk-float2(21.31,20.857))-float2(.598,.799);
                            half clear=smoothstep(-.05,.084,max(cover.x,cover.y));
                            half deskLamp=Lantern(float3(21.103,9.28,21.442),i.p,ray);
                            half silk=Lantern(float3(21.52,10.21,22.04),i.p,ray)+
                                Lantern(float3(25.28,10.21,22.04),i.p,ray);
                            bounce+=half3(2.68,1.23,.337)*(deskLamp+.72*silk);
                            bounce=lerp(dark,bounce,clear);
                            float2 footprint=abs(i.p.xz-float2(21.31,20.857))-float2(.598,.799);
                            lit*=.42+.58*smoothstep(-.06,.36,max(footprint.x,footprint.y));
                            // On return the desk hides its wick. Rake across
                            // the exposed flag beside the table, not under it.
                            float2 spill=i.p.xz-float2(22.17,21.09);
                            spill.y-=.54*spill.x;
                            spill*=float2(1.18,2.34);
                            half reveal=smoothstep(21.82,22.08,i.p.x);
                            half ember=_P32Light*reveal*exp2(-1.76*dot(spill,spill));
                            half3 warm=half3(.308,.139,.041)*ember*
                                (.67+.34*wetPatch)*clamp(.54+2.2*pores,.63,1.26);
                            lit+=warm;
                            bounce+=warm*clear*.67;
                            half streak=SkyNoise(i.p.xz*float2(12.8,3.7)+.36*pores);
                            coverage*=.71+.44*wetPatch+.28*streak;
                            coverage*=.79+.21*smoothstep(.081,.224,pores);
                            // Let the window be brightest in the aperture,
                            // not copied as a second bright shape underfoot.
                            coverage*=1-_P32Light*.33*smoothstep(.041,.47,
                                length((i.p.xz-float2(21.12,21.44))*float2(.55,.58)));

                        }
                        if(gate>0)
                        {
                            float3 lamp=float3(-8.838,2.62,sign(i.p.z)*1.5);
                            half halo=Lantern(lamp,i.p,ray);
                            float2 d=i.p.xz-lamp.xz;
                            half shade=1-smoothstep(.17,.58,abs(abs(i.p.z)-1.5));
                            lit*=1-.52*shade*(1-smoothstep(.32,.81,gateDist));
                            lit+=half3(.116,.045,.009)*exp2(-1.71*dot(d,d));
                            bounce+=half3(1,.61,.24)*halo*2.3;
                            coverage*=lerp(1,.34+drips*(.28+1.18*wetPatch),gate);
                        }
                        // The two lamps on the upper landing are visible only
                        // over the cap. Their reflection is occluded by the wall.
                        if(i.p.x>81 && i.p.x<91.8 && i.p.y<4)
                        {
                            float bank=3-abs(i.p.z);
                            half shade=1-smoothstep(.03,.68,91.8-i.p.x);
                            lit*=1-.48*shade;
                            bounce=lerp(bounce,half3(.029,.052,.06),smoothstep(.03,.42,ray.x)*
                                (1-smoothstep(3.31,3.69,(91.8-i.p.x)*ray.y/max(.03,ray.x))));
                            coverage*=.89+.78*wetPatch+.52*(1-smoothstep(.0,.49,bank));
                        }
                        return half4(GardenAir(lerp(lit,bounce,coverage),i.p),1);
                    }
                    if (i.p.x<100 && i.p.z<9.201)
                    {
                        half opening=GalleryOpening(i.p,ray);
                        // The spray brightens the wet rail on the north side only.
                        half falls=1-smoothstep(1.8,7.2,abs(i.p.x-54.84));
                        half veil=falls*smoothstep(7.43,9.18,i.p.z);
                        half sprinkle=SkyNoise(i.p.xz*float2(2.13,6.27));
                        opening*=.51+.49*wetPatch;
                        film=lerp(film,min(1,film+.4*sprinkle),veil);
                        // Colour the opening by the landscape on the far
                        // side. The rail cuts the sky off above each plinth.
                        half lake=smoothstep(61,74,i.p.x);
                        half bamboo=1-smoothstep(36,46,i.p.x);
                        half3 tint=lerp(half3(.67,.87,.91),half3(.86,.81,.69),lake);
                        tint=lerp(tint,half3(.67,.8,.53),bamboo);
                        float bay=abs(frac((i.p.x-29.6)/3.6+.5)-.5)*3.6;
                        half throat=smoothstep(.015,.41,bay+.6*(1-abs(i.p.z-8)));
                        lit*=lerp(.64,1,throat)*lerp(half3(.76,.82,.89),tint+.19,lake+bamboo);
                        bounce=lerp(half3(.068,.047,.035),OpenSky(ray)*tint,opening);
                        float reach=(1.18-(i.p.z-8)*sign(ray.z))/max(.01,abs(ray.z));
                        half cap=1-smoothstep(.03,.094+reach*.044,abs(reach*ray.y-.76));
                        bounce=lerp(bounce,half3(.215,.087,.036),cap*.71);
                        // The two falls reflect in separate broken patches.
                        float2 flow=i.p.xz*float2(3.2,11.6)+float2(.36,-.83)*_Time.y;
                        float ripple=SkyNoise(flow+sprinkle);
                        float sheen=SkyNoise(flow*2.38+float2(0,1.76)*_Time.y);
                        half spray=1-smoothstep(.31,1.39,abs(abs(i.p.x-54.84)-1.24));
                        half glint=smoothstep(.55,.87,ripple*.64+sheen*.36);
                        lit*=lerp(1,half3(.43,.65,.71),veil*(.68+.31*sprinkle));
                        bounce+=half3(.326,.667,.79)*veil*(.14+spray*(.31+glint*1.69)+.33*sprinkle);
                        half leaf=SkyNoise(float2(i.p.x*2.61-i.p.z*1.71,i.p.z*6.39));
                        lit*=1-bamboo*.32*smoothstep(.35,.79,leaf);
                        bounce+=lake*half3(.14,.063,.018)*opening*smoothstep(.43,.73,leaf);
                        // Last two bays only. Shadow from the return's deep
                        // eave approaches along the stones; footsteps still
                        // have the dry centre course at either end.
                        float eave=_P32Light*(1-smoothstep(30.0,37.0,i.p.x));
                        half dry=smoothstep(.38,.94,abs(i.p.z-8)+.17*leaf);
                        // A wedge of original daylight from the open valley
                        // side survives at the last column before the turn.
                        // Its reflection stops at the dry run of shadowed flags.
                        float slant=abs((i.p.x-32.85)+1.42*(i.p.z-7.4));
                        half shaft=(1-smoothstep(.24,1.14,slant))*(1-smoothstep(7.39,8.87,i.p.z));
                        lit*=lerp(1,half3(.59,.67,.75),eave*(.82-.32*dry-.38*shaft));
                        lit+=half3(.10,.068,.035)*shaft*eave*sun.shadowAttenuation;
                        bounce=lerp(bounce,half3(.061,.077,.094),eave*(.59-.44*shaft));
                        film*=1-eave*(.22-.26*shaft);
                        // Every third bay has a hanging silk light. Select the
                        // one nearest the reflected ray at shade height.
                        float x=i.p.x+ray.x*2.53/max(.04,ray.y);
                        float k=clamp(round((x-29.6)/10.8),0,6);
                        float3 lamp=float3(29.6+10.8*k,10.53,9.03);
                        bounce+=half3(1,.61,.28)*Lantern(lamp,i.p,ray)*1.42;
                        float2 delta=i.p.xz-float2(29.6+10.8*round((i.p.x-29.6)/10.8),9.03);
                        lit+=half3(.14,.057,.013)*exp2(-.97*dot(delta,delta))*(.65+pools);
                    }
                    else if (i.p.x<31 || abs(i.p.z)<1.5)
                    {
                        bool study=i.p.x<31;
                        half lamps=study
                            ? Lantern(_Lamp2.xyz,i.p,ray)+Lantern(_Lamp3.xyz,i.p,ray)+Lantern(_Lamp4.xyz,i.p,ray)
                            : Lantern(_Lamp0.xyz,i.p,ray)+Lantern(_Lamp1.xyz,i.p,ray);
                        bounce=half3(.084,.073,.064)+ReturnLight(i.p,ray,study)*1.65;
                        bounce+=half3(1,.59,.24)*lamps*1.58;
                        if(study && _P32Light>.5)
                        {
                            // Quiet immediately inside; retain the pools
                            // below the three physical lanterns and let the
                            // closest one lead onto the shutter's track.
                            half interior=smoothstep(9.18,10.3,i.p.z);
                            float2 q=(i.p.xz-float2(29.202,20.66))*float2(1.1,.59);
                            half lead=exp2(-.84*dot(q,q));
                            lit*=1-interior*(.41-.23*lead);
                            lit+=half3(.069,.033,.012)*lead;
                            bounce=lerp(bounce,half3(.061,.069,.078),interior*(.34-.25*lead));
                        }
                        // Follow the open doorway onto the landing, including
                        // the lintel. A vertical wall still masks the other bays.
                        if (!study && ray.z>.01)
                        {
                            float reach=(1.5-i.p.z)/ray.z;
                            float x=i.p.x+reach*ray.x;
                            float aperture=max(abs(x-111)-1.11,reach*ray.y-2.52);
                            bounce=lerp(bounce,OpenSky(ray),1-smoothstep(-.09,.09,aperture));
                        }
                    }
                    else bounce=Landing(i.p,ray);
                    // The final high-gallery silk shade and the first study
                    // lamp share a floor. Keep a continuous falloff across
                    // the material change at z=9.2, clipped by the rail shoe.
                    if(_P32Light>.5 && i.p.x<30.8 && i.p.z>7.1 && i.p.z<11.35)
                    {
                        float2 d=i.p.xz-float2(29.6,9.03);
                        float2 q=float2((d.x+.68)+.34*d.y,d.y+.17)*float2(1.79,1.29);
                        float2 wall=(i.p.xz-_Lamp2.xz+float2(.47,.14))*float2(1.87,1.42);
                        half glow=exp2(-1.58*dot(q,q))+.68*exp2(-1.60*dot(wall,wall));
                        half edge=1-smoothstep(29.12,29.62,i.p.x);
                        half3 silk=half3(.253,.119,.037)*glow*edge*
                            clamp(.52+2.32*pores,.6,1.28)*(.73+.33*wetPatch);
                        lit+=silk;
                        bounce+=silk*(.47+.46*pools);
                    }
                    half sheen=film*(.20+.185*pools+.37*fresnel);
                    lit=lerp(lit,bounce,sheen)*FootShade(i.p);
                }
                return half4(GardenAir(lit,i.p),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
