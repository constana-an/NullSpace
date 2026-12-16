Shader "NullSpace/Sanctuary/CourtSteps"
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
                // Each stone has its own texture offset. Tile bands match court_steps.py.
                int part=(int)floor(i.uv.x*.25);
                bool bronze=part==4;
                float3 p=i.world;
                float2 uv=i.uv;
                half3 stone=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv).rgb;
                half4 mask=SAMPLE_TEXTURE2D(_MetallicGlossMap,sampler_MetallicGlossMap,uv);
                float2 q=p.xz+float2(.18,.71)*p.y;
                half pool=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,q*.49).g;
                half speck=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,q*1.64).r;
                half facing=saturate(i.normal.y);
                half path=1-smoothstep(.4,1.43,abs(p.z-8.35));
                half edge=1-smoothstep(6.7,8.2,p.z);
                half low=1-smoothstep(-4.20,-1.45,p.y);
                half vault=smoothstep(17.75,19.75,-p.x);
                half runoff=1-smoothstep(.03,.55,abs(p.z-6.93));
                half raised=part>=8 ? 1 : 0;
                half blendOut=part==5 ? smoothstep(.1,1.3,abs(p.z-8.35)-1.4) : 0;
                half moisture=saturate(.10+.46*low+.38*edge-.22*path);
                moisture=lerp(moisture,.24+.34*low+.38*runoff-.106*path,vault);
                if(part==6) moisture=.31+.12*edge-.09*path;
                if(raised) moisture=.09+.38*low;
                half wet=smoothstep(.41,.73,moisture+(pool-.446)*3.8+(speck-.47)*1.2);
                wet*=1-.94*blendOut;
                half3 tint=half3(.61,.61,.56);
                if(part==1) tint=half3(.29,.38,.43);
                if(part==2) tint=half3(.38,.36,.30);
                if(part==3) tint=half3(.075,.078,.085);
                if(part==5) tint=half3(.46,.52,.52);

                if(part==6) tint=half3(.62,.602,.55);
                if(part==7) tint=half3(.53,.514,.46);
                if(part==8) tint=half3(.65,.615,.528);
                if(part==9) tint=half3(.77,.743,.645);
                if(part==10) tint=half3(.218,.29,.33);

                half3 n=normalize(i.normal);
                half3 t=normalize(i.tangent.xyz);
                half3 b=cross(n,t)*i.tangent.w;
                half strength=bronze?.15:lerp(.82,.29,wet)*lerp(1,.70,path);
                half3 micro=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,uv),strength);
                half3 N=normalize(t*micro.x+b*micro.y+n*micro.z);
                half3 V=GetWorldSpaceNormalizeViewDir(p);
                // Contact at the back of each tread and at the first riser.
                float depth=(p.x+13.03057)-floor((p.y+4.516)*35/6-1.0)*11.32/35;
                float wall=part==5 ? abs(p.x+13.03057) : max(0,.32343-depth);
                if(part==6) wall=min(abs(p.z-11.4),abs(length(p.xz-float2(-.95,6.63))-.29));
                if(part==7) wall=min(abs(p.z-6.79),abs(p.z-9.9));
                if(part>=8||bronze) wall=1;
                half contact=1-.66*facing*(1-smoothstep(.0,.084,wall));
                half nose=part<2 ? 1-smoothstep(.009,.045,abs(depth)) : 0;
                half worn=nose*facing*(.55+.45*path);
                half bevel=saturate(4.0*facing*(1-facing))*saturate(-n.x);
                // Thin dark joints remain visible through grazing light on the landings.
                if(part==5 || part==6 || part==7) {
                    float edgeZ = part==5 ? frac((p.z-5.875)/.875) :
                                  (part==6 ? frac((p.z-6.03)/.995) : frac((p.z-6.62)/.8625));
                    contact*=lerp(.47,1,smoothstep(.01,.05,min(edgeZ,1-edgeZ)));
                }
                half3 albedo=stone*tint*lerp(1,.72,wet)*contact;
                albedo*=lerp(1,clamp(1+1.4*(stone.g-.44)+.80*(speck-.46),.75,1.23),1-blendOut);
                albedo*=1+.32*worn;
                SurfaceData s=(SurfaceData)0;
                s.albedo=bronze?half3(.47,.235,.068)*(.85+.32*stone.r):albedo;
                s.metallic=bronze?.75:0;
                s.smoothness=bronze?.68:clamp(.16+.18*mask.a+.24*wet+.035*path+.03*worn,.2,.88);
                s.occlusion=mask.g*.28+.72;
                s.alpha=1;
                InputData d=(InputData)0;
                d.positionWS=p;
                d.normalWS=N;
                d.viewDirectionWS=V;
                d.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.clip);
                d.shadowMask=1;
                d.bakedGI=SampleSH(N);
                // Soft reflected skylight from the canal and light from the gallery across the steps.
                half blue=saturate(dot(N,normalize(half3(-.53,.52,-.74))));
                half amber=saturate(dot(N,normalize(half3(-.64,.52,.57))));
                d.bakedGI+=half3(.12,.25,.36)*blue*(.27+edge)+half3(.36,.21,.105)*amber*smoothstep(7.1,10.2,p.z);
                half3 R=reflect(-V,N);
                half sky=smoothstep(-.09,.46,R.y);
                half fresnel=.035+.31*pow(1-saturate(dot(V,N)),4);
                half3 reflected=lerp(half3(.10,.26,.39),half3(.28,.39,.54),sky);
                s.emission=contact*reflected*fresnel*wet*(.35+facing)*.50;
                if(bronze) s.emission=half3(.09,.044,.009)*(.45+amber);
                // The opening faces the covered lower arcade. Shade the landing into the existing floor.
                half landing=part==5?1:0;
                half shade=lerp(.385,.26,landing);
                if(part==6) shade=.48;
                if(part==7) shade=.43;
                if(part>=8) shade=.64;
                half3 rgb=UniversalFragmentPBR(d,s).rgb*lerp(shade,.85,bronze?1:.64*(1-facing));
                half3 glint=half3(1,.56,.24)*pow(saturate(dot(R,normalize(half3(.54,.42,.71)))),24);
                // Narrow, worn edges remain legible even from the downhill approach.
                half3 bounce=lerp(half3(.32,.57,.67),half3(.95,.64,.32),smoothstep(7.2,9.9,p.z));
                if(!bronze) {
                    // Stagger the warm pools directly under the three existing lamp brackets.
                    float lamp=min(abs(p.x+20.85),min(abs(p.x+24.56),abs(p.x+27.72)));
                    half lampGlow=exp2(-.83*lamp*lamp-.64*(p.z-9.6)*(p.z-9.6));
                    half3 warm=half3(1,.632,.298);
                    rgb+=glint*wet*lerp(.115,.028,vault)*contact;
                    rgb+=warm*(.019+.09*wet)*lampGlow*contact*(.36+facing);
                    rgb+=warm*.061*exp2(-.37*(p.x+.95)*(p.x+.95)-.74*(p.z-6.63)*(p.z-6.63))*contact;
                    rgb+=raised*stone.rgb*half3(.045,.047,.049)*saturate(.42+.58*n.y);
                    // View-dependent reflections break up into small pools near the vault entrance.
                    if (part==5 || part==7) {
                        float2 lampFoot = p.xz + R.xz*(1.84/max(.15,R.y));
                        float along = min(abs(lampFoot.x+20.85),min(abs(lampFoot.x+24.56),abs(lampFoot.x+27.72)));
                        float across = lampFoot.y-9.72;
                        half streak = exp2(-1.16*along*along-7.4*across*across);
                        float2 gate = (lampFoot+float2(19.2,-8.33))*float2(.72,1.1);
                        half portal=exp2(-dot(gate,gate));
                        rgb+=contact*facing*wet*warm*(.37*streak+.118*portal);
                        rgb+=.043*half3(.38,.67,.82)*contact*facing*wet*(1-vault);
                    }
                    rgb+=.017*half3(.41,.61,.71)*edge*low*facing*wet;
                    rgb+=bounce*(.076*bevel+.038*worn)*(.8+.4*stone.g);
                    rgb+=half3(.008,.017,.021)*blendOut;
                    rgb+=bounce*.018*(1-facing)*contact;
                }
                return half4(MixFog(rgb,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
