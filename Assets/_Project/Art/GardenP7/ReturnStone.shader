Shader "NullSpace/C8/Return stone"
{
    Properties
    {
        _BaseMap("Stone",2D)="white"{}
        [HideInInspector] _SkyNoise("Cloud lattice",2D)="grey"{}
        [HideInInspector] _Court("Open court",Float)=0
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
                float _Court;
                float4 _Lamp0, _Lamp1, _Lamp2, _Lamp3, _Lamp4;
            CBUFFER_END

            struct View
            {
                float4 clip:SV_POSITION;
                float3 p:TEXCOORD0;
                half3 n:TEXCOORD1;
                float2 uv:TEXCOORD2;
                half3 fill:TEXCOORD3;
            };

            View Vert(float3 p:POSITION,half3 normal:NORMAL,float2 uv:TEXCOORD0)
            {
                View o;
                o.p=TransformObjectToWorld(p);
                o.clip=TransformWorldToHClip(o.p);
                o.n=TransformObjectToWorldNormal(normal);
                o.uv=uv;
                o.fill=VertexLighting(o.p,o.n);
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
                    float dx=abs(frac((u-.41)/1.206)*1.206-.603);
                    float frame=max(abs(h-1.664)-.602,dx-.506);
                    half pane=1-smoothstep(-blur,blur,frame);
                    half paper=pane*(1-smoothstep(3.52,3.66,abs(u-2.82)));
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
                float gap=min(post-.07,min(h-.71,2.73-h));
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
                half film=floorMask*top*(.51+.38*pools+.11*smoothstep(.14,.27,pores));
                n=normalize(n+(.68-.45*film)*(micro.x*axis+micro.y*cross(n,axis)));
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
                        return half4(GardenAir(lerp(lit,bounce,coverage),i.p),1);
                    }
                    if (i.p.x<100 && i.p.z<9.201)
                    {
                        half opening=GalleryOpening(i.p,ray);
                        bounce=lerp(half3(.076,.069,.059),GardenSky(ray)*1.55,opening);
                        // Every third bay has a hanging silk light. Select the
                        // one nearest the reflected ray at shade height.
                        float x=i.p.x+ray.x*2.53/max(.04,ray.y);
                        float k=clamp(round((x-29.6)/10.8),0,6);
                        float3 lamp=float3(29.6+10.8*k,10.53,9.03);
                        bounce+=half3(1,.61,.28)*Lantern(lamp,i.p,ray)*.96;
                    }
                    else if (i.p.x<31 || abs(i.p.z)<1.5)
                    {
                        bool study=i.p.x<31;
                        half lamps=study
                            ? Lantern(_Lamp2.xyz,i.p,ray)+Lantern(_Lamp3.xyz,i.p,ray)+Lantern(_Lamp4.xyz,i.p,ray)
                            : Lantern(_Lamp0.xyz,i.p,ray)+Lantern(_Lamp1.xyz,i.p,ray);
                        bounce=half3(.084,.073,.064)+ReturnLight(i.p,ray,study)*1.65;
                        bounce+=half3(1,.59,.24)*lamps*1.58;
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
