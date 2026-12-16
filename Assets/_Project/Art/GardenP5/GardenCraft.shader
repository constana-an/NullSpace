Shader "NullSpace/C8/P5/GardenCraft"
{
    Properties
    {
        [HideInInspector] _GardenGrid ("Garden lattice", 2D) = "gray" {}
        [HideInInspector] _P32Light ("Study sequence", Float) = 0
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
            #pragma shader_feature_local_fragment _C8_RETURN_BEND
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
            CBUFFER_START(UnityPerMaterial)
                float _P32Light;
            CBUFFER_END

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
                half film=0;
                half borrowedFlags=0, standingWater=0, dampRim=0;
                half enclosure=1;
                half3 bounce=0;
                half3 reflectedSilk=0;
                if(abs(kind-233.0/255)<.0019)
                {
                    // Six silk screens. The lattice casts a short, soft shadow
                    // on the paper behind it, independent of shadow map LOD.
                    float2 p=float2(i.uv.w*1.067,i.uv.z*1.327);
                    float cut=abs(p.x-clamp(round(p.x/.141),-3,3)*.141);
                    float rail=min(abs(abs(p.y-.004)-.3985),abs(abs(p.y-.006)-.58));
                    float jamb=min(.534-abs(p.x),.663-abs(p.y));
                    half contact=smoothstep(.005,.049,min(cut,rail));
                    half fibre=CloudNoise(uv*float2(49,221));
                    half warm=(.69+.21*contact)*(.56+.44*smoothstep(0,.146,jamb));
                    warm*=.908+.11*fibre+.073*weather-.165*dot(p,p);
                    #if defined(_C8_RETURN_BEND)
                    // Keep the first sheltered paper panels subordinate to
                    // the doorway, leaving the far gallery and screen alone.
                    float settle=1-smoothstep(11.4,14.7,i.world.z);
                    float nearShade=max(0,dot(n,normalize(float3(29.6,10.53,9.03)-i.world)));
                    float2 reveal=(i.world.yz-float2(9.88,10.40))*float2(1.3,.87);
                    half lobe=nearShade*exp2(-1.52*dot(reveal,reveal));
                    warm*=1-settle*(.40-.23*lobe);
                    #endif
                    return half4(GardenAir(base*warm,i.world),1);
                }
                if(abs(kind-230.0/255)<.0019)
                {
                    half pearl=(1-.54*edge)*(.94+.12*weather);
                    return half4(GardenAir(base*half3(3.4,2.36,1.48)*pearl,i.world),1);
                }
                if(kind>.94)
                {
                    // Light fades at the edges of each silk panel and along its horizontal ribs.
                    half frame=smoothstep(.31,.5,abs(i.uv.w));
                    half glow=(.82+.18*cos(i.uv.z*4.7))*(1-.21*frame);
                    half rib=1-.12*smoothstep(.75,1,cos(uv.x*153));
                    return half4(GardenAir(base*(1.3-.39*edge)*glow*rib*(.96+.12*weather),i.world),1);
                }
                if(abs(kind-226.0/255)<.0019)
                {
                    // Cured lacquer. A brighter cut rim reveals the colour below the top coats.
                    half pores=CloudNoise(uv*float2(117,364));
                    half stroke=CloudNoise(uv*float2(28,202));
                    half polished=edge*smoothstep(.37,.81,weather);
                    base*=.76+.19*pores+.16*stroke+.13*weather;
                    base=lerp(base,half3(.53,.207,.045),.215*polished);
                    rough=.29+.13*pores-.07*edge;
                    glaze=.62+.23*stroke;
                    relief=.00012*pores+.00007*stroke-.00024*edge;
                    bounce=base*half3(.31,.20,.16);
                }
                else if(kind<.16)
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
                else if(abs(kind-101.0/255)<.0019)
                {
                    // Only the copper soffit has metric seam UVs. Trap moisture
                    // in the folded lip, cut ends and the chased pin surround.
                    float endDist=max(0,min(i.uv.z,i.uv.w));
                    float side=abs(uv.y);
                    float lip=max(0,.063-side);
                    float aa=clamp(.5*fwidth(uv.y),.0005,.009);
                    float2 socket=float2(endDist-.094,uv.y);
                    float lozenge=abs(socket.x)*.60+side;
                    half seat=1-smoothstep(.014,.031,length(socket));
                    half engraving=1-smoothstep(.001,.003+aa,abs(lozenge-.038));
                    half groove=1-smoothstep(.001,.003+aa,abs(lip-.011));
                    half folded=1-smoothstep(.001,.004+aa,lip);
                    half overlap=1-smoothstep(.008,.12,endDist);
                    half run=CloudNoise(float2(uv.x*36,uv.y*86));
                    half trap=max(max(groove,seat),max(engraving,overlap));
                    half seep=1-smoothstep(.006,.04,lip+.012*(.65-weather));
                    half oxide=saturate(trap*(.63+.46*weather)+seep*run*.91);
                    half patina=oxide*smoothstep(.36,1.05,.61*weather+.59*run+.32*grit);
                    half polish=folded*(1-.62*overlap)*saturate(-n.y);
                    half hammer=CloudNoise(uv*149);
                    half brush=CloudNoise(uv*float2(21,373));
                    half tooth=lerp(.57*hammer+.43*brush,.5,smoothstep(.003,.014,fwidth(uv.y)));
                    base*=.49+.19*weather+.14*grit+.46*tooth+.49*polish;
                    base*=1-.48*trap;
                    base=lerp(base,half3(.031,.125,.095),.86*patina);
                    metal=1-.88*patina;
                    rough=.44+.37*oxide-.15*polish;
                    relief=.00019*grit+.00047*tooth-.0012*max(engraving,groove)+.00065*folded;
                    glaze=.38+.31*metal;
                }
                else if(abs(kind-107.5/255)<.003)
                {
                    float r=i.uv.z;
                    float bevel=min(abs(r-.919),abs(r-.998));
                    float mitre=.414214*r-abs(frac(uv.x+.5)-.5);
                    half chase=1-smoothstep(.002,.005+fwidth(r),abs(r-.975));
                    half trap=max(1-smoothstep(.004,.025,bevel),1-smoothstep(.002,.037,mitre));
                    half run=CloudNoise(uv*float2(19,77));
                    half patina=smoothstep(.64,1.11,.50*weather+.32*grit+.38*run+.47*trap);
                    half polish=(1-smoothstep(.002,.015,abs(r-.898)))*(1-patina);
                    half lathe=CloudNoise(uv*float2(31,406));
                    base*=.73+.13*weather+.29*lathe+.41*polish;
                    base=lerp(base,half3(.036,.119,.091),.87*patina)*(1-.32*trap-.38*chase);
                    metal=1-.84*patina;
                    rough=.45+.33*patina-.126*polish;
                    glaze=.23+.27*metal;
                    relief=.00014*lathe+.00025*grit-.00072*chase;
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
                else if(kind>150.5/255 && kind<156.5/255)
                {
                    // Cut ashlar, paving, infill and voussoirs. Local metres
                    // travel with the borrowed flight and miniature tunnel.
                    bool vault=abs(kind-153.5/255)<.003;
                    bool rib=abs(kind-154.0/255)<.0019;
                    bool tread=kind>154.5/255;
                    float3 p=i.local;
                    float across=vault ? p.x : p.z;
                    half3 micro=UnpackNormal(SAMPLE_TEXTURE2D(_Bump,sampler_Bump,uv*1.24));
                    half grain=SAMPLE_TEXTURE2D(_Stone,sampler_Stone,uv*.69).r;
                    half pores=CloudNoise(uv*67+.31*grit);
                    half vein=CloudNoise(uv*float2(5,13)+.48*pores);
                    float joint=max(abs(i.uv.z),abs(i.uv.w));
                    half seam=smoothstep(.433,.498,joint);
                    half wear=smoothstep(.78,.992,n.y);
                    float ribDist=abs(frac((p.x-.13)/1.948+.5)-.5)*1.948;
                    half foot=1-smoothstep(.12,.38,ribDist);
                    half leak=CloudNoise(float2(across*4.3,p.y*1.57)+.48*vein);
                    float tide=.042+.29*leak+.109*pores+.091*grit;
                    if(vault) tide+=.221*foot;
                    half wet=(vault || kind<151.5/255) ? 1-smoothstep(tide-.106,tide+.17,p.y) : 0;
                    if(tread) wet=.59*wear*smoothstep(.38,.90,leak+.16*grit+.21*seam);
                    half chip=smoothstep(.7,1.16,pores+.43*weather);
                    half3 axis=abs(n.y)>.94 ? half3(1,0,0) : normalize(cross(n,half3(0,1,0)));
                    n=normalize(n+(.25-.14*wet)*(micro.x*axis+micro.y*cross(axis,n)));
                    half speckle=lerp(CloudNoise(uv*131),.5,smoothstep(.003,.016,length(fwidth(uv))));
                    half mineral=.338+.78*grain+.61*grit+.22*pores+.26*vein+.23*(speckle-.5);
                    base*=clamp(mineral,.58,1.45)*(1-(.318+.24*chip)*seam);
                    base*=lerp(half3(1,1,1),half3(.47,.62,.59),wet);
                    rough=.83-.45*wet-.132*wear;
                    relief=(.00093*grit+.00073*pores+.00019*weather)*(1-.68*wet);
                    glaze=.048+.217*wet+.061*wear;
                    bool passage=vault || kind>155.5/255;
                    if(passage)
                    {
                        half inLight=exp2(-.59*max(0,p.x));
                        half outLight=exp2(-.51*max(0,10-p.x));
                        // The three borrowed orientations share this local portal axis.
                        float3 localN=TransformWorldToObjectDir(i.n);
                        half skylight=inLight*(1-.87*localN.x)+outLight*(1+.87*localN.x);
                        half occlusion=rib ? 1 : .54+.46*smoothstep(.123,.306,ribDist);
                        half opening=saturate(inLight+outLight);
                        half channel=1-smoothstep(.06,.47,abs(abs(p.z)-1.075));
                        half floorShade=lerp(.58,1.0,smoothstep(.0,.41,1.28-abs(p.z)));
                        half lip=smoothstep(.21,.72,abs(localN.x));
                        enclosure=(.19+.57*opening)*lerp(.72,1.0,saturate(.5+.5*localN.y));
                        enclosure*=floorShade;
                        half fill=.009+.012*saturate(p.z*.74);
                        // One diagonal shaft crosses the first two courses.
                        // The returning side of each rib stays in shade.
                        float reach=p.x-.72*p.z+.44*p.y;
                        half beam=(1-smoothstep(.84,1.42,abs(reach-1.08)))*saturate(.66+.47*localN.y-.41*localN.x);
                        half side=saturate(.5-.43*p.z);
                        enclosure*=.34+.32*opening+.19*side;
                        half wrap=skylight*(.25+.22*lip)*(rib ? 1.32 : .66)*(.45+.87*side);
                        half dampLight=channel*(1-smoothstep(.02,.91,p.y))*(.35+.65*opening);
                        glaze*=.38+.62*opening;
                        // Nearest sconce, in local metres. Light cannot bleed
                        // through the next rib or remain behind on withdrawal.
                        float along=abs(p.x-5)-1.948;
                        float3 toLamp=float3(along,1.22-p.y,sign(p.z)*1.235-p.z);
                        half falloff=exp2(-3.6*dot(toLamp,toLamp));
                        half reflectedPool=exp2(-2.1*along*along-6.3*pow(abs(abs(p.z)-.94),2))*saturate(localN.y);
                        half grazing=saturate(.28+dot(normalize(toLamp),localN));
                        half3 warm=half3(1,.327,.063);
                        half poolLight=(falloff*(.44+.9*grazing)+.078*reflectedPool)*(p.x<5 ? 1.42 : .85);
                        if(kind>155.5/255)
                        {
                            float3 r=TransformWorldToObjectDir(reflect(-view,n));
                            float3 h=p+r*1.22/max(.11,r.y);
                            float2 d=float2(abs(h.x-5)-1.948,abs(h.z)-1.235);
                            d+=float2(.15,.031)*(grit-.36);
                            d*=float2(.53,1.16);
                            reflectedSilk=warm*(.84*exp2(-11*dot(d,d))+1.24*exp2(-73*dot(d,d)));
                        }
                        // Pressure darkening at the springing and where
                        // the pilaster returns onto the coursed wall.
                        occlusion*=.72+.28*smoothstep(.014,.127,abs(p.y-1.785));
                        base*=occlusion;
                        bounce=base*(half3(.57,.78,1.06)*fill+
                            lerp(half3(.65,.84,1.04),half3(1.31,1.04,.69),saturate(.51+.39*p.z))*wrap+
                            half3(.048,.13,.18)*dampLight+warm*poolLight*2.94+
                            half3(1.09,.75,.391)*beam*occlusion);
                    }
                    else
                    {
                        half cap=1-smoothstep(.168,.302,abs(p.y-(p.x>100?10.435:3.28)));
                        if(kind<151.5/255 && p.x>19) base*=1-.56*cap;
                        bounce=base*(.048+.065*wear);
                    }
                }
                else if(kind>.74 && kind<.78)
                {
                    // Only the summit flags use finishes 194 and 196. Follow the grain and
                    // limit the dark joint to a narrow strip of each bevel.
                    half stone=SAMPLE_TEXTURE2D(_Stone,sampler_Stone,uv*.83).r;
                    half3 bump=UnpackNormal(SAMPLE_TEXTURE2D(_Bump,sampler_Bump,uv*1.38));
                    float footprint=length(fwidth(uv));
                    half fleck=lerp(CloudNoise(uv*103),.5,smoothstep(.005,.019,footprint));
                    half seam=smoothstep(.425,.5,max(abs(i.uv.z),abs(i.uv.w)));
                    half face=smoothstep(.73,.985,n.y);
                    // A dry strip under the roof, patches of water at the
                    // drip line and a rough, darker outer course. Work in
                    // gallery metres so turning the loan also turns the film.
                    float2 plan=i.local.xz;
                    float lateral=abs(plan.x);
                    if(kind<195.0/255)
                    {
                        float elbow=abs(abs(plan.y-19.6)-9.6);
                        lateral=abs(plan.x-clamp(round(plan.x/6),0,1)*6);
                        if(plan.x>.8 && plan.x<5.2) lateral=elbow;
                        else if(elbow<.8) lateral=max(lateral,elbow);
                    }
                    half kerb=smoothstep(.644,.685,lateral);
                    half drip=smoothstep(.15,.54,lateral)*(1-kerb);
                    half pores=CloudNoise(uv*49+.6*grit);
                    half vein=CloudNoise(uv*float2(5.4,11.7)+.41*pores);
                    float2 runoff=float2(plan.x+.33*plan.y,plan.y-.33*plan.x);
                    half stain=CloudNoise(runoff*2.91+.39*vein)+.35*vein+.24*grit+.085*pores;
                    film=smoothstep(.73,1.09,stain+.30*drip-.068)*(1-.87*kerb);
                    half damp=saturate(.05+.69*film+.23*drip+.25*seam);
                    // Only the two entry bays of the real, long H loan.
                    // A world-space gate excludes the tabletop and previews;
                    // water shapes themselves travel in gallery-local metres.
                    if(_P32Light>.5 && kind<195.0/255 && i.world.z>22.52 && i.world.z<28.35
                        && abs(i.world.x-23.4)<.84 && abs(i.world.y-8)<.115)
                    {
                        borrowedFlags=face*smoothstep(22.52,23.12,i.world.z)*
                            (1-smoothstep(26.87,28.35,i.world.z))*
                            (1-smoothstep(.738,.84,abs(i.world.x-23.4)));
                        // Broken runnels at the drip line, with a granular
                        // damp margin; don't print a highlight on each flag.
                        half breakup=CloudNoise(plan*float2(4.28,3.39)+float2(5.1,7.6));
                        float2 creep=(breakup-.5)*float2(.132,.212);
                        float2 a=plan-float2(-.392,1.42)+creep;
                        float2 b=plan-float2(.377,2.98)-creep*.83;
                        float2 f=plan-float2(-.282,4.18)+creep*.61;
                        a=float2(a.x+.23*a.y,a.y)*float2(4.6,1.38);
                        b=float2(b.x-.39*b.y,b.y)*float2(3.89,2.04);
                        f=float2(f.x+.11*f.y,f.y)*float2(5.14,1.43);
                        half pockets=max(.95*exp2(-1.53*dot(a,a)),
                            max(exp2(-1.45*dot(b,b)),.78*exp2(-1.51*dot(f,f))));
                        half basin=pockets*(.68+.49*breakup)+.09*drip;
                        dampRim=smoothstep(.16,.58,basin);
                        standingWater=smoothstep(.375,.75,basin)*(1-.84*seam)*(1-.87*kerb);
                        damp=lerp(damp,saturate(.13+.33*dampRim+.16*standingWater+.19*seam+.05*drip),
                            borrowedFlags);
                        film=lerp(film,standingWater,borrowedFlags);
                    }
                    half3 axis=abs(n.y)>.94 ? half3(1,0,0) : normalize(cross(n,half3(0,1,0)));
                    n=normalize(n+(.16-.12*film)*(bump.x*axis+bump.y*cross(axis,n)));
                    half mineral=.458+.43*stone+.37*grit+.11*pores+.13*vein+.25*(fleck-.5);
                    half joint=smoothstep(.47,.5,max(abs(i.uv.z),abs(i.uv.w)));
                    base*=min(1.27,lerp(mineral,.92,.31))*(1-.36*seam-.29*joint-.17*damp);
                    // Copper barely catches the light under the overhang.
                    base*=1-.23*kerb*(1-smoothstep(.0,.06,abs(lateral-.757)));
                    base=lerp(base,base*half3(.75,.88,.96),damp);
                    // The porous shoulder goes a little darker than the
                    // grain around it; water does not erase the slate's body.
                    half body=.943+.137*vein+.051*stone-.116*dampRim;
                    base*=lerp(1,body,borrowedFlags);
                    weather=.37+.17*stone+.12*fleck;
                    glaze=face*lerp(.046+.29*damp,.026+.19*standingWater,borrowedFlags);
                    rough=lerp(lerp(.85,.23,damp),lerp(.80,.29,standingWater),borrowedFlags);
                    relief=(.00079*grit+.00034*pores+.00023*fleck)*(1-.8*film);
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
                else if(abs(kind-216.5/255)<.003)
                {
                    // Continuous lamina coordinates in metres. Wrinkles turn
                    // outwards with the ribs, including on the borrowed copy.
                    float d=abs(uv.y);
                    float u=uv.x-.43*d-.32*d*d;
                    float tissue=CloudNoise(float2(u*4.5,d*1.87));
                    float cell=CloudNoise(float2(36*u+tissue,8*d));
                    float pore=CloudNoise(float2(101*u,45*d));
                    float fold=sin(6.3*u+1.12*tissue);
                    float capillary=(1-smoothstep(.019,.14,abs(cell-.56)))*(1-smoothstep(.006,.034,fwidth(u)));
                    half core=exp2(-11*d);
                    half stain=smoothstep(.69,.95,tissue+.19*pore)*smoothstep(.5,1.18,d);
                    base=lerp(half3(.014,.104,.059),half3(.165,.354,.068),saturate(.54*tissue+.29*d-.21*core));
                    base=lerp(base,half3(.232,.188,.044),stain*.62);
                    base*=.57+.32*cell+.25*pore+.17*fold+.18*capillary+.16*weather;
                    base*=1-.44*core;
                    relief=.0019*cell+.00038*pore+.008*fold;
                    rough=.32+.25*tissue;
                    glaze=.26+.21*cell;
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
                half3 c=bounce+base*(enclosure*ambient*(1-.42*metal)+sun.color*diffuse*(.82-.61*metal));
                half3 spec=GardenHighlight(base,n,view,sun.direction,metal,rough);
                half sky=smoothstep(-.1,.21,reflect(-view,n).y);
                half rim=pow(1-saturate(dot(n,view)),4);
                c+=sun.color*spec*diffuse*.78;
                c+=glaze*(.15*rim+sky*(.041+.083*metal)*(.5+.63*weather));
                c+=metal*base*lerp(half3(.23,.15,.10),half3(.49,.58,.65),sky);
                // Warm light reaches the projecting crossheads. Under the
                // rail the reflected colour follows the valley, not the eye.
                if(i.world.x>28.9 && i.world.x<99.6 && abs(i.world.z-8)<1.48 && i.world.y>7.94 && i.world.y<11.34)
                {
                    float3 p=i.world-float3(29.6,10.53,9.03);
                    p.x-=10.8*clamp(round(p.x/10.8),0,6);
                    half lightPool=exp2(-1.85*dot(p,p));
                    half jade=1-smoothstep(36,47,i.world.x);
                    half amber=smoothstep(61,73,i.world.x);
                    half3 tint=lerp(half3(.64,.826,.97),half3(.79,.92,.68),jade);
                    tint=lerp(tint,half3(1.12,.92,.73),amber);
                    c*=lerp(tint,half3(1,1,1),.49*diffuse);
                    c+=lightPool*(base+.036)*half3(1.82,.74,.18);
                }
                if(kind>150.5/255 && kind<156.5/255 && (abs(kind-153.5/255)<.003 || kind>155.5/255))
                {
                    // Preserve a low, cool penumbra where a buttress meets the wall.
                    float3 v=i.local;
                    float rx=abs(frac((v.x-.13)/1.948+.5)-.5)*1.948;
                    half corner=smoothstep(1.248,1.29,abs(v.z))*(1-smoothstep(.10,.32,rx));
                    c*=1-.52*corner;
                }
                // Recessed wall behind the borrowed stair. Catch the spill
                // from the two fixed lanterns at the upper landing.
                if(abs(i.world.x-91.8)<.38 && abs(i.world.z)<3 && i.world.y<7.201)
                {
                    float2 d=float2(abs(i.world.z)-1.2,7.15-i.world.y);
                    half light=exp2(-1.18*d.x*d.x-1.64*d.y*d.y);
                    c+=half3(1,.52,.18)*(base+.043)*light*.92;
                    c*=.66+.34*smoothstep(3.61,4.16,i.world.y);
                }
                // Contact beneath the tower sill and the falloff from the
                // pair of paper panels onto the recessed door and threshold.
                if(i.world.z>66.36 && i.world.z<67.86 && abs(i.world.x-23.4)<1.82)
                {
                    float3 q=i.world-float3(23.4,8.42,67.58);
                    float shadow=smoothstep(.0,.15,abs(q.y)+.48*abs(q.z));
                    float glow=exp2(-1.6*q.x*q.x-2.7*(q.y-.82)*(q.y-.82));
                    c*=.42+.58*shadow;
                    float pull=abs(q.x)-.32;
                    half stud=exp2(-29*pull*pull-22*(q.y-1.06)*(q.y-1.06));
                    half reveal=exp2(-4.7*(q.y-2.54)*(q.y-2.54));
                    c+=(glow+.32*stud+.27*reveal)*(base+.022)*half3(.52,.207,.054);
                    if(abs(kind-94.0/255)<.0019)
                    {
                        half3 r=reflect(-view,n);
                        half clear=smoothstep(-.36,.48,r.y);
                        half strip=exp2(-56*(r.y-.39)*(r.y-.39));
                        half glint=pow(saturate(dot(r,normalize(half3(.51,.56,-.65)))),39);
                        half3 bronze=half3(.96,.55,.174)*(.83+.26*weather);
                        c=bronze*(.056+.53*clear+1.06*strip+2.38*glint)+half3(.065,.042,.021)*rim;
                    }
                }
                if(abs(kind-156.0/255)<.0019 && n.y>.74)
                {
                    // On the damp floor only the two arched openings admit
                    // sky. Trace to the nearer end in the reflected direction.
                    float3 ray=TransformWorldToObjectDir(reflect(-view,normalize(lerp(n,i.n,.63))));
                    float t=(ray.x>0 ? 10-i.local.x : i.local.x)/max(.015,abs(ray.x));
                    float2 hit=i.local.zy+ray.zy*t;
                    float2 q=float2(hit.x/1.23,max(0,hit.y-1.85)/.91);
                    half light=1-smoothstep(.78,1.16,length(q));
                    half pool=smoothstep(.42,1.02,.61*weather+.54*grit+.24*CloudNoise(uv*2.9));
                    half sheen=(.018+.18*pool*pool+.295*rim)*(1-.98*edge);
                    sheen*=.51+.49*smoothstep(.03,.75,abs(i.local.z)+pool*.34);
                    half3 reflected=lerp(half3(.023,.039,.056),half3(.37,.499,.61),light);
                    c=lerp(c,reflected+reflectedSilk,sheen);
                }
                if(kind>.74 && kind<.78 && n.y>.72)
                {
                    // Intersect the reflected ray with the eaves in model metres.
                    // The short gallery ends at 19.2. The long one turns twice
                    // onto, then twice off, the parallel 6 m offset run.
                    // The water surface does not copy every pore's normal.
                    half3 reflectNormal=n;
                    if(borrowedFlags>0)
                        reflectNormal=normalize(lerp(n,i.n,.72*borrowedFlags*standingWater));
                    float3 ray=TransformWorldToObjectDir(reflect(-view,reflectNormal));
                    float2 at=i.local.xz+ray.xz*(2.36/max(.14,ray.y));
                    bool single=kind>195.0/255;
                    float width=max(abs(at.x),abs(at.y-9.6)-9.6);
                    float along=at.y;
                    if(!single)
                    {
                        float ends=max(abs(at.x),abs(abs(at.y-19.6)-14.6)-5);
                        float middle=max(abs(at.x-6),abs(at.y-19.6)-9.6);
                        float crossway=max(abs(at.x-3)-3,abs(abs(at.y-19.6)-9.6));
                        width=min(min(ends,middle),crossway);
                        if(width==crossway) along=at.x;
                    }
                    half blur=lerp(.195-.086*film,lerp(.28,.156,standingWater),borrowedFlags);
                    half openSky=smoothstep(.91-blur,.92+blur,width+.10*(grit-.5));
                    half rail=1-smoothstep(.059,.084+blur,abs(width-.56));
                    half board=.5+.5*cos(along*20.53)*saturate(1-fwidth(along)*4);
                    half3 timber=lerp(half3(.11,.059,.033)*(.61+.49*board),half3(.218,.064,.032),rail);
                    half3 scene=lerp(timber,half3(.426,.507,.57)+.09*sun.color*diffuse,openSky);
                    half fresnel=pow(1-saturate(dot(view,n)),3);
                    half oldShine=.022+.235*film+(.072+.37*film)*fresnel;
                    half wetShine=.012+.023*fresnel+standingWater*(.195+.237*fresnel);
                    half shine=lerp(oldShine,wetShine,borrowedFlags)*(1-.93*edge);
                    c=lerp(c,scene,shine);
                }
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
                // First borrowed span only: shade the bearing at the
                // threshold and let the visible boards emerge into daylight.
                // The small source on the desk and the late galleries keep
                // their original finish, as do all non-stone surface codes.
                if(_P32Light>.5 && abs(kind-194.0/255)<.0019)
                {
                    float outset=i.world.z-22.1;
                    float span=smoothstep(-.12,.02,outset)*(1-smoothstep(1.76,3.9,outset));
                    float throat=(1-smoothstep(.10,1.26,outset))*span;
                    float lane=1-smoothstep(.745,.94,abs(i.world.x-23.4));
                    float grade=(1-smoothstep(.02,.36,abs(i.world.y-8)));
                    c*=lerp(1,half3(.61,.69,.80),throat*lane*grade);
                    // Cool the daylight end just enough to clear the plank
                    // joints; do not lighten the landscape or the puzzle.
                    c+=half3(.048,.052,.053)*span*lane*grade*(1-.82*throat)*(1-.84*edge);
                }
                c=GardenAir(c,i.world);
                return half4(c,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
