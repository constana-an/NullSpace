Shader "NullSpace/Sanctuary/CisternDetail"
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
                // Packed UV bands follow cistern_detail.py. World metres share the V10.3 datum.
                int part=(int)floor(i.uv.x*.25);
                float3 p=i.world;
                half3 n=normalize(i.normal);
                half3 v=GetWorldSpaceNormalizeViewDir(p);
                bool metal=part==8||part==3||part==4||part==7||part==10;
                if(part==5 || part==6)
                {
                    half lampHeight=part==5 ? (p.x>-29 ? -3.25 : -2.20) : -2.99;
                    half core=exp2(-126*(p.y-lampHeight)*(p.y-lampHeight));
                    half3 glass=part==5 ? lerp(half3(.76,.258,.045),half3(2.57,1.55,.552),core)
                                        : lerp(half3(.053,.225,.247),half3(.392,1.062,1.22),core);
                    return half4(MixFog(glass*(.72+.38*abs(dot(n,v))),i.fog),1);
                }
                half3 stone=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                half4 mask=SAMPLE_TEXTURE2D(_MetallicGlossMap,sampler_MetallicGlossMap,i.uv);
                half grain=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,
                    p.xz*float2(.87,.75)+p.y*float2(.135,.096)).g;
                half indoor=smoothstep(28.85,29.62,-p.x);
                half up=saturate(n.y);
                // Narrow mineral runs follow gravity rather than each island's UV origin.
                float2 wall=float2(dot(p.xz,float2(.821,.971)),p.y);
                half streak=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,wall*float2(2.6,.165)).g;
                half fleck=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv*5.78).r;
                half wear=saturate(.51+2.21*(grain-.42)+1.46*(streak-.42)+1.2*(fleck-.45));
                half patina=smoothstep(.21,.8,wear+1.64*(stone.g-.431));
                half pool=indoor*(1-smoothstep(6.77,10.12,p.z));
                half tide=p.y+5.09+.21*(grain-.43)+.115*(streak-.45)+.06*(fleck-.45);
                half wet=pool*(1-smoothstep(.04,.75,tide));
                half damp=wet+(1-wet)*patina*up*saturate(-p.y-3.35);
                half3 tint=half3(.54,.565,.57);
                if(part==1) tint=half3(.76,.689,.552);
                if(part==2) tint=half3(.304,.354,.365);
                if(part==3) tint=half3(.042,.064,.079);
                if(part==4) tint=half3(.642,.353,.102);
                if(part==7) tint=half3(.039,.111,.11);
                if(part==8) tint=half3(.037,.136,.173);
                if(part==9) tint=half3(.191,.242,.261);
                if(part==10) tint=lerp(half3(.452,.202,.067),half3(.087,.17,.138),.46*patina);
                half ox=patina*(1-.46*up);
                if(part==4) tint=lerp(half3(.53,.256,.059),half3(.287,.141,.051),ox);
                if(part==3) tint*=.61+.85*wear;
                if(part==7 || part==10) tint=lerp(tint,half3(.043,.151,.128),ox*.58);
                if(part==8) tint=lerp(half3(.035,.084,.142),half3(.038,.132,.143),ox);
                half salt=pool*(1-smoothstep(.012,.075,abs(tide-.191)))*(.39+.61*wear);
                half seep=pool*(1-smoothstep(.16,1.21,tide))*saturate(.37+2.2*(streak-.41));
                if(!metal)
                {
                    tint*=1-.53*seep;
                    tint=lerp(tint,half3(.499,.513,.404),salt*.63);
                }
                half3 T=normalize(i.tangent.xyz);
                half3 B=cross(n,T)*i.tangent.w;
                half3 micro=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,i.uv),
                    metal?lerp(.09,.42,ox):lerp(.84,.34,damp));
                half3 N=normalize(micro.x*T+micro.y*B+micro.z*n);
                half3 R=reflect(-v,N);
                SurfaceData s=(SurfaceData)0;
                s.albedo=tint*(metal?.71+.59*stone:stone*(1-.29*damp));
                s.metallic=metal?lerp(.81,.37,ox):0;
                s.smoothness=metal?.725-.316*ox+.056*mask.a:.15+.21*mask.a+.29*damp;
                s.occlusion=.73+.27*mask.g;
                s.alpha=1;
                InputData d=(InputData)0;
                d.positionWS=p;
                d.normalWS=N;
                d.viewDirectionWS=v;
                d.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.clip);
                d.shadowMask=1;
                d.bakedGI=SampleSH(N)+half3(.09,.136,.163)*(.46+.54*up);
                half3 rgb=UniversalFragmentPBR(d,s).rgb;
                half3 amber=half3(1,.614,.288);
                half3 sky=half3(.4,.676,.94);
                half3 aqua=half3(.195,.772,.769);
                half field=saturate(.5+.5*N.y);
                half rim=pow(1-saturate(dot(v,N)),3);
                half warm=indoor*smoothstep(7,13.65,p.z);
                half3 light=lerp(sky,amber,warm);
                // Reflected light below the arcade, warm falloff on the opposite bank.
                rgb*=lerp(metal?.73:.41,metal?.316:.196,indoor);
                rgb=rgb/(1+rgb*.54);
                if(metal)
                {
                    half glint=pow(saturate(dot(R,normalize(half3(-.45,.51,.63)))),13);
                    half env=pow(saturate(R.y+.07),3);
                    half varnish=1-.64*ox;
                    rgb+=tint*(.092+.216*field+varnish*(.87*glint+.167*rim+.24*env))*(1-.46*indoor);
                    rgb+=sky*varnish*(.039*env+.014*rim);
                    rgb+=light*(.014+.083*rim)*saturate(R.y+.24);
                }
                else
                {
                    half bevel=4*up*(1-up);
                    rgb+=stone*tint*(.073+.096*field)*(1-.37*indoor);
                    rgb+=light*(.018*bevel+.032*rim*damp);
                    rgb+=aqua*wet*.024*(1-smoothstep(.01,.09,abs(tide-.16)));
                }
                rgb+=aqua*pool*(.011+.025*wet+.011*saturate(-N.y))*(.52+grain);
                rgb+=amber*warm*(.036+.053*up)*(.45+stone);
                rgb*=1-.45*pool*(1-smoothstep(-.14,.076,tide));
                // The room exposure volume lifts diffuse surfaces strongly. Seat the
                // new work in the baked shadow between the warm wall and the basin.
                half wallLight=smoothstep(9.2,13.6,p.z);
                half capital=smoothstep(-2.15,-1.42,p.y);
                half floorTrim=(1-pool)*(1-smoothstep(-4.47,-4.31,p.y));
                half bounce=.255+.119*wallLight+.039*capital;
                if(part==4) bounce+=.208;
                if(part==9 || part==2 || part==3) bounce*=.72;
                if(part==7) bounce+=.095;
                half speckle=saturate(.57+1.38*(grain-.41)+.96*(stone.r-.53));
                half age=lerp(.69,1.07,speckle);
                rgb*=lerp(.83,bounce*(1-.37*floorTrim),indoor)*age;
                rgb*=1-.28*wet;
                // Contact shadow under the abacus, plinth and overhanging pool stones.
                half recess=exp2(-64*abs(p.y+1.87))+exp2(-43*abs(p.y+4.47));
                rgb*=1-.39*indoor*recess*(1-up);
                // The two warm deck lights and cool water bounce share a world-space
                // datum with the wet paving. Keep the masonry under the aqueduct in shade.
                float3 da=p+float3(23.93,3.25,2.61);
                float3 db=p+float3(22.32667,3.25,-5.04);
                float3 delta=dot(da,da)<dot(db,db) ? da : db;
                half falloff=exp2(-.37*dot(delta,delta));
                half3 L=normalize(-delta);
                half beam=pow(saturate(dot(R,L)),lerp(48,11,ox));
                rgb+=amber*falloff*(.017+.126*saturate(dot(N,L))+.33*beam)*(metal?.96:.54);
                if(pool>.01)
                {
                    float2 q=wall*float2(2.36,3.8);
                    float t=_Time.y*.83;
                    half ripple=sin(q.x+sin(q.y+t)*.93+t)+cos(q.y+sin(q.x*.68-t)*1.05);
                    half caustic=pow(saturate(1-abs(ripple)*.76),4);
                    half splash=pool*(1-smoothstep(.07,1.64,tide));
                    rgb+=aqua*splash*(.003+.014*caustic)*(.32+.68*wear);
                    rgb+=half3(.009,.01,.007)*salt;
                }
                // Bounce from the pool only reaches the water-side arcade.
                // Direct the warm return towards the lamps on the dry bank.
                if(p.x < -29 && p.z < 9.5)
                {
                    half poolSide=1-smoothstep(6.88,8.21,p.z);
                    half front=smoothstep(5.82,6.76,p.z);
                    half soft=saturate(.52+.45*N.x-.37*N.z-.27*N.y);
                    half low=1-smoothstep(-4.67,-1.56,p.y);
                    half cove=smoothstep(-4.69,-4.24,p.y)*(1-smoothstep(-2.11,-1.48,p.y));
                    half focus=saturate(.41+.58*N.z+.24*N.x);
                    half recessShade=1-.57*exp2(-8.6*abs(p.y+2.143))-.44*exp2(-11*abs(p.y+4.086));
                    half patinaLight=(.42+.82*wear)*recessShade*lerp(.56,.36,front);
                    if(metal && part!=4) patinaLight*=.59;
                    half3 bounceLight=half3(.19,.49,.58)*(.024+.103*low)*(.17+.83*soft);
                    bounceLight+=half3(1,.649,.355)*(.009+.052*focus)*front*(.24+.76*cove);
                    half3 diffuse=stone*tint*2.34;
                    rgb+=poolSide*patinaLight*(bounceLight*(metal ? tint*1.71 : diffuse));
                    if(metal)
                        rgb+=poolSide*(.007+.054*rim+.035*up)*(.38+.62*wear)*recessShade*lerp(aqua,amber,front);
                    if(front>.5 && !metal)
                    {
                        half floodMark=p.y+3.82-.035*(streak-.45)-.048*(fleck-.46);
                        rgb*=.71+.29*smoothstep(-.17,0,floodMark);
                        rgb+=half3(.019,.016,.013)*(1-smoothstep(.001,.015,abs(floodMark)))*wear;
                    }
                }
                half outside=1-smoothstep(-6.13,-3.12,p.z);
                half abyss=smoothstep(-10.29,-2.01,p.y);
                rgb=lerp(rgb,rgb*(.18+.515*abyss)+sky*.011,outside);
                return half4(MixFog(rgb,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
