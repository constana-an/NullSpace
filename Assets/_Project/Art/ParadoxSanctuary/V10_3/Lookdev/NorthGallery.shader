Shader "NullSpace/Sanctuary/NorthGallery"
{
    Properties
    {
        _BaseMap("Stone",2D)="white"{}
        [Normal] _BumpMap("Honed grain",2D)="bump"{}
        _MetallicGlossMap("Stone mask",2D)="white"{}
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
            #pragma multi_compile_fog
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);

            struct Attributes { float4 vertex:POSITION; float3 normal:NORMAL; float4 tangent:TANGENT; float2 uv:TEXCOORD0; };
            struct Varyings
            {
                float4 clip:SV_POSITION;
                float3 world:TEXCOORD0;
                half3 normal:TEXCOORD1;
                half4 tangent:TEXCOORD2;
                float2 uv:TEXCOORD3;
                half fog:TEXCOORD4;
            };
            Varyings Vert(Attributes a)
            {
                Varyings o;
                o.world=TransformObjectToWorld(a.vertex.xyz);
                o.clip=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(a.normal);
                o.tangent=half4(TransformObjectToWorldDir(a.tangent.xyz),a.tangent.w*GetOddNegativeScale());
                o.uv=a.uv;
                o.fog=ComputeFogFactor(o.clip.z);
                return o;
            }

            half4 Frag(Varyings i):SV_Target
            {
                // Material IDs are packed in UV bands by north_gallery.py.
                int part=(int)floor(i.uv.x*.25);
                float3 p=i.world;
                half3 n=normalize(i.normal);
                half3 v=GetWorldSpaceNormalizeViewDir(p);
                float2 anchor=p.xz+float2(34.30,33.12);
                float radius=length(anchor);
                if(part==6)
                {
                    if (p.y < 12.5)
                    {
                        // Frosted amber panels behind the original lamp frames.
                        half glow=.67+.23*abs(dot(n,v))+.1*abs(n.x);
                        half stipple=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv*2).r;
                        return half4(MixFog(half3(1.42,.91,.395)*glow*(.83+.32*stipple),i.fog),1);
                    }
                    // A brighter core stays visible through both sets of recessed panes from the roof.
                    float2 plane=float2(anchor.x,abs(anchor.y)-.54);
                    float height=p.y-13.8075-(anchor.y>0?.37:0);
                    half edge=saturate(1-length(float2(dot(abs(plane),abs(n.zx))/.211,height/.3)));
                    half3 fire=lerp(half3(.96,.428,.114),half3(3.6,2.67,1.38),edge);
                    return half4(MixFog(fire,i.fog),1);
                }

                half3 stone=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                half4 mask=SAMPLE_TEXTURE2D(_MetallicGlossMap,sampler_MetallicGlossMap,i.uv);
                half grain=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,(p.xz+.39*p.y)*.68).g;
                half up=saturate(n.y);
                half lamp=exp2(-.54*radius*radius);
                half door=exp2(-.27*(p.x+13)*(p.x+13)-.20*(p.z+33.69)*(p.z+33.69));
                // Two flights run in opposite directions. Confine the contact lines to their treads.
                half stair=step(-11,p.x)*step(p.x,-7)*step(33.49,-p.z)*step(-p.z,41.08)*step(p.y,13.5);
                half upper=step(.77,p.x)*step(p.x,4.21)*step(32.98,-p.z)*step(-p.z,39.47)*step(p.y,16.505);
                half tower=step(12.59,p.y)*step(-12.8,p.x)*(1-stair);
                half roof=tower*smoothstep(15.6,16.49,p.y);
                half bridge=smoothstep(12.75,13.5,-p.x);
                half path=1-smoothstep(.26,1.38,abs(p.z+34.03));
                half worn=saturate(.31*bridge*path+.56*lamp+.32*door);
                half sheen=(1-tower)*smoothstep(.28,.65,worn+2.84*(grain-.43)+.88*(stone.r-.52));
                bool metal=part==3||part==4||part==7||part==10;
                half3 tint=half3(.50,.544,.55);
                if(part==1) tint=half3(.735,.66,.54);
                if(part==2) tint=half3(.423,.379,.323);
                if(part==3) tint=half3(.049,.065,.08);
                if(part==4) tint=half3(.54,.277,.067);
                if(part==5) tint=half3(.575,.54,.45);
                if(part==7) tint=half3(.076,.153,.163);
                if(part==8) tint=half3(.627,.555,.436);
                if(part==9) tint=half3(.22,.275,.30);
                if(part==10) tint=half3(.315,.154,.047);

                half3 T=normalize(i.tangent.xyz);
                half3 B=cross(n,T)*i.tangent.w;
                half3 micro=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,i.uv),
                    metal?.12:lerp(.765,.31,sheen));
                half3 N=normalize(micro.x*T+micro.y*B+micro.z*n);
                half3 R=reflect(-v,N);
                half contact=lerp(1,.42,(1-smoothstep(.22,.42,radius))*up*step(p.y,10.51));
                if((stair+upper)>0 && part<3)
                {
                    float run=frac(upper>0 ? (39.47+p.z)/.360556 : (-p.z-33.5)/.421111);
                    contact*=1-.57*up*smoothstep(.82,1,run);
                }
                if(part==0 && bridge>0)
                    contact*=.71+.29*smoothstep(.01,.085,abs(frac((p.z+35.53)/.9275+.5)-.5));

                SurfaceData s=(SurfaceData)0;
                s.albedo=tint*(metal?.75+.48*stone:stone*lerp(1,.78,sheen))*contact;
                s.metallic=metal?.72:0;
                s.smoothness=metal?.62:tower>0?.145+.102*mask.a:clamp(.18+.22*mask.a+.18*sheen+.09*worn,.2,.73);
                s.occlusion=.74+.26*mask.g;
                s.alpha=1;
                InputData d=(InputData)0;
                d.positionWS=p;
                d.normalWS=N;
                d.viewDirectionWS=v;
                d.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.clip);
                d.shadowMask=1;
                d.bakedGI=SampleSH(N)+half3(.118,.151,.186)*(.48+.52*up);
                half3 rgb=UniversalFragmentPBR(d,s).rgb;
                // Preserve the original warm entry spot, with a softer shoulder across the stair.
                half exposure=lerp(.48,.31,stair)+.083*tower;
                rgb*=metal?.94:exposure;
                rgb=rgb/(1+rgb*.43);
                half3 amber=half3(1,.568,.211);
                half3 sky=half3(.40,.67,.89);
                half field=saturate(.5+.48*N.y);
                half rim=pow(1-saturate(dot(v,N)),3);
                if(metal)
                {
                    half glint=pow(saturate(dot(R,normalize(half3(-.45,.51,.63)))),12);
                    rgb+=tint*(.18+.37*field+.77*glint+.18*rim);
                    rgb+=sky*(.018+.118*rim)*saturate(R.y+.26);
                    half heat=lamp*saturate(p.y-12.54)*saturate(14.9-p.y);
                    rgb+=amber*heat*(.026+.21*abs(n.y));
                }
                else
                {
                    half bevel=4*up*(1-up);
                    rgb+=stone*tint*(.087+.112*field);
                    rgb+=sky*(.022*bridge*up+.027*bevel);
                    rgb+=amber*contact*lamp*(.04+.132*up+.031*sheen);
                    rgb+=amber*door*(.041+.057*up);
                    rgb+=amber*stair*(.022+.062*bevel);
                    float2 ray=anchor+R.xz*3.45/max(.12,R.y);
                    ray.y=abs(ray.y)-.54;
                    half puddle=exp2(-.83*ray.x*ray.x-3.1*ray.y*ray.y);
                    rgb+=up*sheen*contact*(amber*.179*puddle+.056*sky*rim*bridge);
                }
                if(tower>0)
                {
                    // Dry stone under the open belfry, cool fill under its cornice.
                    float2 toDoor=p.xz+float2(9.6,46.91);
                    float2 toLamp=p.xz+float2(7.81,32.94);
                    half sunset=exp2(-.29*dot(toDoor,toDoor));
                    half turn=exp2(-.66*dot(toLamp,toLamp))*roof;
                    half bounce=saturate(-n.y+.28)*(1-up);
                    half shadow=1-.28*up*smoothstep(10.24,11.14,-p.x);
                    half3 wash=sky*(.018+.051*bounce+.026*roof*up)+amber*(.123*sunset+.054*turn);
                    rgb=rgb*shadow+wash*(metal?.62:.53+.77*stone)*contact;
                    // Match the diagonal of the old baked belfry shadow, with a soft penumbra.
                    half shade=smoothstep(2.01,3.31,p.x+.211*(p.z+39.47));
                    half overhang=smoothstep(43.1,44.95,-p.z)+smoothstep(6.97,8.49,-p.x);
                    half middle=(1-smoothstep(13.51,15.65,p.y))*(1-upper);
                    half edgeShade=1-smoothstep(.05,.48,abs(p.x+7.78));
                    half rail=step(33.15,-p.z)*step(-p.z,44.36)*edgeShade;
                    half shelter=(1-smoothstep(31.2,32.5,-p.z))*step(p.y,19.53);
                    half occlusion=.33*upper*shade+middle*(.235+.294*saturate(overhang))+
                        roof*(.29*shelter+.28*rail*up+.21*smoothstep(45.63,47.02,-p.z));
                    rgb*=1-saturate(occlusion)*(metal?.63:1);
                    rgb+=metal ? amber*(.055*sunset+.032*turn) : .032*up*upper*stone;
                }
                // Sunset walk. Let the recessed field pick up the sky and
                // keep the return under the bevel in the shade of the arch.
                if(p.x < -11.6 && p.x > -12.16 && p.z < -33 && p.z > -46.98 && p.y > 16.09)
                {
                    float dz=abs(frac((-p.z-33.25)/2.25)-.5)*2.25;
                    float radius=length(float2(dz,max(0,p.y-18.255)/.923));
                    half inner=1-smoothstep(11.91,12.015,-p.x);
                    half reveal=smoothstep(.61,.938,radius);
                    half soot=smoothstep(18.77,19.33,p.y);
                    half light=saturate(.47+.46*N.y+.42*N.z);
                    half veins=saturate(.41+2.5*(grain-.43)+1.78*(stone.g-.44));
                    half3 stoneLight=lerp(sky,half3(1,.833,.61),light);
                    half3 direct=stoneLight*(.016+.088*light)*(.48+veins);
                    rgb=(rgb+direct*(metal?.34:1))*(.69+.43*veins);
                    rgb*=lerp(.66-.43*reveal,.89,inner)*(1-.44*soot);
                    if(part==9) rgb+=sky*stone*(.031+.065*(1-reveal));
                    // Shade the inset below the dial and the projecting sill.
                    float2 dial=float2(abs(frac((-p.z-34.375)/4.5+.5)-.5)*4.5,p.y-18.064);
                    half shadow=exp2(-14*abs(length(dial+float2(0,.067))-.401));
                    half drip=exp2(-13*abs(p.y-16.883));
                    rgb*=1-(1-inner)*(.51*shadow+.49*drip);
                    if(metal)
                    {
                        half oxide=smoothstep(.51,.96,veins)*(.29+.71*(1-up));
                        rgb=lerp(rgb,half3(.032,.107,.094),oxide*.48);
                        rgb+=amber*pow(saturate(dot(R,normalize(half3(.6,.29,-.61)))),13)*.21;
                    }
                    rgb+=amber*.041*smoothstep(43,47,-p.z)*saturate(-N.z);
                }
                // Keep the sun on the dry rail, with a narrow mineral line
                // on the wet bank. The gate lantern is on the left spring.
                if (p.x < -49 && p.z > -19.61 && p.z < -2.4 && p.y < 12.21)
                {
                    half tide=1-smoothstep(7.391,7.551,p.y+.092*(grain-.45));
                    half bank=1-smoothstep(1.49,1.82,abs(p.z+11.79));
                    half stain=saturate(.37+2.6*(grain-.41)+1.86*(stone.r-.46));
                    half sun=saturate(.43+.54*N.y+.26*N.x);
                    half gate=smoothstep(15.5,17.7,-p.z);
                    float3 toFlame=p+float3(74.06,-9.16,17.35);
                    half glow=exp2(-.52*dot(toFlame,toFlame));
                    half lip=exp2(-32*abs(p.y-7.536+.081*(grain-.425)));
                    half damp=tide*bank;
                    rgb*=lerp(.71,1.06,stain)*(1-.42*damp)*(1-.24*gate);
                    rgb+=half3(.016,.071,.068)*damp*(.5+rim+lip);
                    rgb+=amber*glow*(metal?.083:.24)*(.39+stain);
                    if(metal)
                    {
                        half patina=saturate(.68-stain+.52*damp);
                        rgb=lerp(rgb,half3(.018,.072,.069),patina*.62);
                        rgb+=sky*.046*rim*sun;
                    }
                    else
                    {
                        rgb+=stone*lerp(sky,half3(.97,.83,.57),sun)*(.041+.107*sun)*(1-damp);
                        rgb*=1-.4*(1-up)*exp2(-18*abs(p.y-7.629));
                    }
                }
                if (p.x < -68 && p.z < -19 && p.z > -36.21)
                {
                    // Light from the paired slots glances across the ribs.
                    float window=frac((-p.z-20.58)/1.976+.5)-.5;
                    half shaft=1-smoothstep(.12,.49,abs(window));
                    half sill=smoothstep(85.8,89.1,-p.x);
                    half arch=smoothstep(8.24,12.3,p.y)*smoothstep(74,86,-p.x);
                    half slit=exp2(-.096*(p.x+84.2)*(p.x+84.2));
                    half gleam=saturate(.42+2.3*(grain-.43)+2.14*(stone.g-.46));
                    half diffuse=saturate(.5+.44*N.y+.21*N.x+.21*N.z);
                    float3 local=p+float3(85.4,-11.34,31.74);
                    half pool=exp2(-.225*dot(local,local));
                    half edge=4*up*(1-up);
                    half halo=sill*shaft*(.42+.58*diffuse);
                    half reveal=sill*(1-smoothstep(.21,1.53,abs(p.y-9.03)));
                    half lampBay=smoothstep(83.15,83.56,-p.x)*smoothstep(29.81,30.27,-p.z)*
                        (1-smoothstep(10.63,11.14,p.y));
                    rgb*=.46+.19*slit+.13*gleam;
                    rgb+=(sky*(.012+.056*arch+.083*halo)+amber*(.024+.112*pool))*
                         (metal?.46:.41+.57*stone)*(.43+gleam);
                    if(metal)
                    {
                        half oxide=saturate(.52-gleam+.19*(1-up));
                        rgb=lerp(rgb,half3(.013,.056,.063),oxide*.72);
                        rgb+=amber*(part==4?.116:.036)*diffuse;
                    }
                    // Shadow beneath the lamp balcony and inside the low reveals.
                    rgb*=1-.42*lampBay*(1-smoothstep(9.32,10.39,p.y))-.25*reveal;
                    if(p.x > -70)
                    {
                        // Wear follows the rotated aisle, not world up.
                        half wornBand=1-smoothstep(.29,1.91,abs(p.y-14.93+.09*sin(p.z)));
                        half mottled=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,p.zy*float2(.38,2.7)).g;
                        half scuff=saturate(.37+2.4*(mottled-.41)+.36*gleam);
                        rgb*=.55+.22*gleam+.23*wornBand;
                        rgb+=half3(.021,.052,.06)*scuff*wornBand;
                        if(part==8)
                        {
                            half ends=smoothstep(19.59,21.61,-p.z)*(1-smoothstep(31.04,33.03,-p.z));
                            half wear=wornBand*ends*(.46+.54*scuff);
                            rgb=lerp(half3(.024,.044,.048)*(.57+.52*gleam),rgb*half3(.41,.57,.61),wear);
                        }
                    }
                    if(p.x < -79.1 && p.x > -83.42 && p.z < -27.91 && p.z > -33.16 && p.y < 10.52)
                    {
                        float run=-p.z-27.976;
                        float phase=frac((run+.042)*18/5.18);
                        half trail=1-smoothstep(.37,1.84,abs(p.x+81.21+.11*sin(run*1.24)));
                        half heel=smoothstep(.59,.97,phase);
                        half nosing=1-smoothstep(.015,.23,phase);
                        half vein=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv*4.97).r;
                        half polish=saturate(.29*trail+.83*gleam+1.19*(vein-.46));
                        if(!metal)
                        {
                            rgb+=stone*(sky*(.018+.098*slit)+amber*(.034+.048*trail))*
                                 (.53+polish)*(.29+.74*up+.52*edge);
                            half riser=part==9?.41:(part==5?.6:1);
                            half skyward=saturate(dot(v,N));
                            rgb*=riser*(.41+.24*polish)*(.84+.11*skyward);
                            rgb*=1-.72*heel*up;
                            rgb+=amber*nosing*(.024+.043*edge)*polish;
                            rgb+=sky*rim*trail*up*.021*polish;
                        }
                    }
                }
                if (p.x < -52 && p.x > -60 && p.z > 1 && p.y < 8.5)
                {
                    // Origins and pitch from passage_finish.switchback. Run in
                    // metres from the nosing so the joints survive both turns.
                    float center=p.x>-55 ? 53.75 : (p.x>-57.3 ? 56.075 : 58.455);
                    float pitch=p.x<-57.3 ? .3 : 6.4/23;
                    float run=p.x>-55 ? 9.344-p.z : (p.x>-57.3 ? p.z-2.966 : 9.354-p.z);
                    float along=frac((run+.034)/pitch)*pitch-.034;
                    half traffic=1-smoothstep(.13,.84,abs(p.x+center+.075*sin(run*1.5)));
                    half day=smoothstep(-3.9,7.4,p.y);
                    half foot=1-smoothstep(-4.49,-.18,p.y);
                    half grain2=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv*4.9).r;
                    half vein=saturate(.45+2.35*(grain-.43)+1.6*(stone.r-.48)+.88*(grain2-.45));
                    half wet=foot*saturate(1.26*vein-.24+.21*(1-traffic));
                    half heel=smoothstep(.12,pitch-.037,along);
                    half bevel=saturate(4*up*(1-up));
                    if(metal)
                    {
                        half3 oxide=half3(.018,.065,.063);
                        half polish=saturate(.32+.79*vein-.18*foot);
                        rgb=lerp(oxide,rgb*(part==7?.135:.33),.31+.69*polish);
                        rgb+=amber*(part==4?.059:.008)*polish;
                    }
                    else
                    {
                        half face=part==2 ? .51 : (part==8 ? .88 : 1);
                        half occlusion=1-.59*heel*up;
                        if(part==2) occlusion*=.53+.47*saturate(1-abs(frac((p.y+4.5)*5.75)-.29)*3.6);
                        half pale=traffic*(.7+.3*vein);
                        half3 limestone=lerp(half3(.67,.78,.84),half3(1,.906,.742),pale);
                        rgb=rgb*limestone*(.38+.132*day+.072*pale)*face;
                        rgb+=stone*(.036+.054*up+.031*day)*limestone;
                        rgb*=occlusion*(.68+.48*vein)*(1-.35*wet);
                        // Diagonal bedding in the cut stone and warmer light at the half landing.
                        half bed=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,
                            float2(p.x*1.72,(p.x*.78-p.y+along*.41)*4.71)).g;
                        half3 reflected=lerp(sky,half3(1,.597,.31),saturate(.46+(p.x+center)*.67));
                        half strata=clamp(1+2.8*(bed-.44),.69,1.36);
                        half nose=(part==8 || part==5) ? 1-smoothstep(-.016,.015,along) : 0;
                        half lampPool=exp2(-.41*(p.z-3.22)*(p.z-3.22));
                        rgb*=lerp(1,strata,.7-.51*up);
                        rgb+=reflected*(.078*bevel+.036*nose+.11*up*rim*wet)*(.38+.62*vein);
                        rgb+=stone*amber*.066*lampPool*occlusion*(.46+up);
                        if(part==2) rgb*=.52+.33*day;
                    }
                }
                else if (p.y < 1.5 && p.x < -10) rgb*=.46;
                return half4(MixFog(rgb,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
