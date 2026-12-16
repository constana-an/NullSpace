Shader "NullSpace/C8/P5/GardenInk"
{
    Properties
    {
        [HideInInspector] _GardenGrid ("Garden lattice", 2D) = "gray" {}
        [HideInInspector] _Bark ("Bark", Float) = 0
        _Stone ("Limestone", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma shader_feature_local_fragment _PINE_CLUMPS
            #pragma shader_feature_local_fragment _GARDEN_GRID
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "C8Mist.hlsl"
            #include "C8Daylight.hlsl"
            TEXTURE2D(_Stone); SAMPLER(sampler_Stone);
            half _Bark;
            struct Pigment
            {
                float4 clip:SV_POSITION;
                float3 world:TEXCOORD0;
                half3 normal:TEXCOORD1;
                half3 tint:COLOR;
                half4 pool:TEXCOORD2;
            };

            Pigment Vert(float3 p:POSITION,half3 n:NORMAL,half4 tint:COLOR,float4 uv:TEXCOORD0)
            {
                Pigment o;
                o.world=TransformObjectToWorld(p);
                o.clip=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(n);
                // H05 is an unpainted timber mesh. Supply bark pigment here
                // so that imported colour defaults cannot turn it into stone.
                o.tint=lerp(tint.rgb,half3(.37,.265,.195),_Bark);
                o.pool=half4(uv.x,saturate(-uv.y-1),uv.zw);
                return o;
            }

            half4 Frag(Pigment i):SV_Target
            {
                float3 p=i.world;
                half3 n=normalize(i.normal);
                float2 plane=float2(p.x+.48*p.z,p.y*1.83-.39*p.x+.33*p.z);
                half broad=CloudNoise(plane*2.8);
                half detail=CloudNoise(plane*float2(38,24)+broad*3);
                // Let a pixel integrate the fine flecks once they fall below
                // screen resolution. Preserve the bigger masses of foliage.
                half grain=lerp(detail,.5,saturate(14*length(fwidth(plane))));
                half3 t=pow(saturate(i.tint),2.2);
                #if defined(_PINE_CLUMPS)
                    t=lerp(half3(.013,.047,.048),half3(.151,.311,.078),smoothstep(.28,.84,broad+.18*n.y));
                #endif
                half rock=1-smoothstep(.07,.19,(max(t.r,max(t.g,t.b))-min(t.r,min(t.g,t.b)))/max(.03,t.g));
                UNITY_BRANCH if(rock<.01 && t.r>t.g*1.18 && t.g>t.b && i.tint.r<.58)
                {
                    float2 bark=float2((p.x+.83*p.z)*18,p.y*3.3);
                    float fracture=CloudNoise(bark+1.87*broad);
                    float groove=1-smoothstep(.014,.16,abs(fracture-.53));
                    t*=.73+.64*fracture+.26*grain-.49*groove;
                }
                UNITY_BRANCH if(rock>.001)
                {
                    half3 w=n*n;
                    half stone=SAMPLE_TEXTURE2D(_Stone,sampler_Stone,p.xy*.83).g*w.z+
                        SAMPLE_TEXTURE2D(_Stone,sampler_Stone,p.zy*.83).g*w.x+
                        SAMPLE_TEXTURE2D(_Stone,sampler_Stone,p.xz*.83).g*w.y;
                    half moss=smoothstep(.41,.77,.67*stone+.46*broad+.24*n.y);
                    half3 mineral=lerp(t*(.39+stone*1.65),half3(.078,.138,.048),moss*.76);
                    t=lerp(t,mineral,rock);
                }
                t*=.69+.45*broad+.18*grain;
                Light sun=GardenSun(p);
                half leaf=smoothstep(.012,.082,t.g-max(t.r,t.b));
                // Keep larger clusters readable after the fine needle texture
                // has filtered away. Warm light passes through the thin tips.
                half clump=CloudNoise(plane*.94+broad*.52);
                t*=lerp(1,.63+.69*clump+.29*(broad-.5),leaf);
                half facing=dot(n,sun.direction);
                half direct=saturate(.12+.88*facing)+leaf*.24*saturate(-facing);
                half3 c=t*(GardenSky(n)+sun.color*direct*sun.shadowAttenuation*.76);
                // Only the model pond writes the extra pair of UV components.
                // The wet line follows the local water plane at either scale.
                UNITY_BRANCH if(i.pool.z < -7.5)
                {
                    float2 q=i.pool.zw+float2(9,0);
                    float r=length(q);
                    float v=atan2(q.y,q.x+.00001)*5.5+.35*r;
                    half veins=pow(abs(cos(v)),23)*smoothstep(.02,.28,r);
                    half lip=smoothstep(.71,.98,r);
                    half wax=pow(saturate(dot(reflect(-GetWorldSpaceNormalizeViewDir(p),n),sun.direction)),54);
                    half3 blade=lerp(t,half3(.24,.41,.088),.26*veins+.19*lip);
                    blade*=.85+.21*grain+.14*lip;
                    c=blade*(GardenSky(n)+sun.color*(.18+.74*direct)*sun.shadowAttenuation);
                    c+=half3(.036,.049,.009)*veins+.021*lip+.19*wax*sun.shadowAttenuation;
                }
                else if(i.pool.z < -5.5)
                {
                    half h=i.pool.w;
                    half wet=1-smoothstep(.019,.137,h+.052*(broad-.5));
                    half toe=1-smoothstep(.013,.065,h);
                    half bevel=smoothstep(.23,.62,n.y)*(1-smoothstep(.77,.96,n.y));
                    half3 cut=pow(saturate(i.tint),2.2)*(.79+.23*grain+.17*broad);
                    half flake=CloudNoise(p.xz*74+grain);
                    half strata=SAMPLE_TEXTURE2D(_Stone,sampler_Stone,plane*2.16).r;
                    half moss=wet*smoothstep(.44,.73,broad+.34*grain);
                    cut*=.689+.24*flake+.51*strata-.45*wet;
                    cut=lerp(cut,half3(.067,.113,.035),moss*.69);
                    cut=lerp(cut,half3(.037,.089,.063),wet*.43);
                    half3 view=GetWorldSpaceNormalizeViewDir(p);
                    half sheen=pow(1-saturate(dot(n,view)),3);
                    c=cut*(GardenSky(n)+.87*sun.color*direct*sun.shadowAttenuation);
                    c*=1-.32*toe;
                    c+=half3(.065,.105,.121)*sheen*(.11+.76*wet);
                    c+=half3(.126,.137,.121)*bevel*(.23+.77*direct)*sun.shadowAttenuation;
                }
                else if(i.pool.y>.4 && i.tint.b>i.tint.r && i.tint.g>i.tint.r && n.y>.35)
                {
                    // The shelf and ripples live in model metres. Project the
                    // view through the surface before sampling the submerged bed.
                    float time=_Time.y;
                    float2 q=i.pool.zw;
                    float3 view=GetWorldSpaceNormalizeViewDir(p);
                    float3 eye=TransformWorldToObjectDir(view);
                    half depth=saturate(i.pool.x+.055*(broad-.5));
                    half shallow=1-smoothstep(.19,.76,depth);
                    half light=sun.shadowAttenuation;

                    // Wind streaks cross a sheltered patch. A single intermittent
                    // drop sheds a short arc from one pad, then dies away.
                    float swell=CloudNoise(q*float2(1.7,2.5)-time*float2(.05,.19));
                    half shelter=1-smoothstep(.31,1.3,length(q-float2(-.47,1.42)));
                    float u=dot(q,float2(6.7,19.1))-1.68*time+4*swell;
                    float v=dot(q,float2(11.7,-8.1))+1.07*time+2.5*broad;
                    float2 flow=float2(.031*cos(v)+.015*sin(u),.048*cos(u)-.023*sin(v));
                    float breeze=CloudNoise(q*float2(6.4,22.6)+float2(.43,-.71)*time);
                    flow+=float2(.029,.074)*(breeze-.5);
                    flow*=(.39+.89*swell)*(1-.72*shelter);
                    float2 delta=q-float2(.96,-.37);
                    float dist=length(delta);
                    float age=frac(time*.213)*4.695;
                    float crest=dist-age*.33+.013*sin(v);
                    half wake=smoothstep(.06,.21,dist)*(1-smoothstep(.46,.84,dist))
                        *(1-smoothstep(.016,.14,abs(crest)))*smoothstep(.17,.60,swell);
                    flow+=.052*wake*cos(crest*53)*delta/max(dist,.06);
                    float3 ripple=normalize(float3(flow.x,1,flow.y));
                    float3 ray=refract(-eye,ripple,.751);
                    float2 bed=q+ray.xz*((.078+.57*depth)/max(.52,-ray.y));

                    // Pebbles are stationary under the moving light. Only their
                    // refracted positions shift, and deep water hides the bed.
                    half mineral=SAMPLE_TEXTURE2D(_Stone,sampler_Stone,bed*1.74).g;
                    half gravel=CloudNoise(bed*14);
                    half drift=CloudNoise(bed*3.9);
                    float2 cells=bed*float2(8.2,10.8)+float2(gravel,drift)*.73;
                    cells.x+=.5*floor(cells.y);
                    float seed=CloudHash(floor(cells));
                    float2 pebble=frac(cells)-.5+.23*float2(seed-.5,frac(seed*8)-.5);
                    float radius=length(pebble)*(.94+.56*frac(seed*3.7));
                    half rockFace=(1-smoothstep(.26,.38,radius))*saturate(1-2*length(fwidth(bed*9)));
                    half3 sand=half3(.176,.226,.124)*(.22+.71*mineral+.58*gravel);
                    half3 flint=lerp(half3(.071,.113,.089),half3(.31,.29,.185),seed);
                    half shoal=smoothstep(.19,.58,drift+.21*gravel-.12*seed);
                    sand=lerp(sand,flint*(1.09+.65*pebble.y-.83*radius),rockFace*shoal);
                    sand*=.71+.43*drift+.24*CloudNoise(bed*57);
                    float2 lens=bed*float2(12.7,15.4);
                    lens+=1.3*sin(lens.yx*.67+time*.55)+3.1*swell;
                    half lace=1-smoothstep(.018,.19,abs(.49*sin(lens.x)+.51*cos(lens.y)));
                    sand+=half3(.156,.173,.103)*lace*(.23+.77*light)*(.21+.79*swell);
                    half3 water=lerp(half3(.009,.086,.091),sand,shallow);
                    water+=half3(.004,.035,.046)*smoothstep(.07,.44,depth);
                    water*=.63+.37*light;

                    // A higher, view-dependent layer catches broken strips of
                    // morning light. Keep the cast shadows visible underneath.
                    float3 mirror=TransformObjectToWorldDir(reflect(-eye,ripple));
                    float2 horizon=mirror.xz/max(.23,mirror.y);
                    half cloud=.66*CloudNoise(horizon*2.67)+.34*CloudNoise(horizon*7.4);
                    half ridge=smoothstep(.82,1.64,length(horizon)+.75*(cloud-.5));
                    half3 sky=lerp(half3(.14,.34,.47),half3(.87,.85,.73),smoothstep(.46,.79,cloud));
                    sky=lerp(sky,half3(.047,.107,.131)*(.58+.82*cloud),ridge);
                    half rim=1-saturate(dot(eye,ripple));
                    half fresnel=.076+.53*rim*rim;
                    water=lerp(water,sky,fresnel*(.53+.47*light));
                    half glint=smoothstep(.55,.79,cloud)*smoothstep(.047,.071,flow.y)
                        *smoothstep(.32,.74,breeze);
                    water+=half3(.65,.73,.71)*glint*(.17+.82*light);
                    water+=sun.color*pow(saturate(dot(mirror,sun.direction)),116)*.51*light;
                    water*=.26+.74*smoothstep(.031,.163,depth);
                    c=lerp(c,water,smoothstep(.41,.99,i.pool.y));
                }
                half amber=smoothstep(.88,.97,i.tint.r)*smoothstep(.58,.74,i.tint.g)*(1-smoothstep(.48,.56,i.tint.b));
                c+=amber*half3(1.41,.57,.13);
                return half4(GardenAir(c,p),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
