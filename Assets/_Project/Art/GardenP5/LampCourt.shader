Shader "NullSpace/C8/P5/LampCourt"
{
    Properties
    {
        [HideInInspector] _Hall ("Hall paper", Float) = 0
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
            TEXTURE2D(_Wood); SAMPLER(sampler_Wood);
            TEXTURE2D(_Stone); SAMPLER(sampler_Stone);
            TEXTURE2D(_Bump); SAMPLER(sampler_Bump);

            CBUFFER_START(UnityPerMaterial)
                float _Hall;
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

            // Six immovable lanterns. Express light, shade and the reflected
            // silhouette in metres from the near end of the paving.
            static const float3 amber = float3(1,.396,.105);

            float3 Paper(float3 p, float2 uv, half3 n, half3 v, float fibre)
            {
                float h=abs(p.y-1.04);
                float az=uv.y*(6.283185/.38);
                float rib=abs(sin(az*4));
                float bands=smoothstep(.70,.99,cos(p.y*201));
                float density=(.70+.37*fibre)*(1-.22*bands)*(.56+.44*smoothstep(0,.39,rib));
                float core=exp2(-66*h*h);
                float transmission=(1-.65*smoothstep(.135,.275,h))*(.73+.27*abs(dot(n,v)));
                return lerp(float3(1.18,.37,.061),float3(2.52,1.10,.33),core)*transmission*density;
            }

            half4 Frag(View i):SV_Target
            {
                // The underwater originals share the head mesh. Reconstruct the
                // same lighting above the 3.35 m mirror, without another pass.
                bool image=GetOddNegativeScale()<0;
                float3 p=i.world-float3(64,3.6,3);
                if(image) p.y=-.5-p.y;
                if(_Hall>.5)
                {
                    // Frosted paper in the fixed three-storey hall. The mirror
                    // shares the same interior lights and mullion shadows.
                    float2 st=float2(p.x+.93*(p.z-11.29),p.y);
                    float room=floor((st.x-5.51)/.98);
                    float level=floor((p.y-.31)/1.95);
                    float2 panel=frac((st-float2(5.51,.31))/float2(.98,1.95))-.5;
                    float light=CloudHash(float2(room,level));
                    float lamp=exp2(-dot(panel*float2(4,6),panel));
                    float grain=CloudNoise(st*float2(54,82));
                    float3 tint=lerp(float3(.31,.113,.032),float3(1.29,.657,.202),lamp);
                    tint*=lerp(.48,1.32,light)*(.85+.24*grain);
                    return half4(GardenAir(tint,i.world),1);
                }
                float3 n=normalize(i.n);
                float3 v=GetWorldSpaceNormalizeViewDir(i.world);
                if(image) { n.y=-n.y; v.y=-v.y; }
                float2 uv=i.uv.xy;
                float kind=i.tint.a;
                float edge=smoothstep(.445,.504,max(abs(i.uv.z),abs(i.uv.w)));
                float fold=CloudNoise(uv*10.3);
                float fine=CloudNoise(uv*98.5);
                half3 albedo=i.tint.rgb*i.tint.rgb;
                float metal=0,wet=0;
                float turn=0,turnLight=0;
                float3 micro=n;
                if(kind>.94)
                    return half4(GardenAir(Paper(p,uv,n,v,fine),i.world),1);
                if(kind<.16)
                {
                    float wood=SAMPLE_TEXTURE2D(_Wood,sampler_Wood,uv*float2(.61,1.23)).r;
                    float streak=CloudNoise(uv*float2(3.7,110));
                    albedo*=clamp(.48+wood*2.12,.44,1.35)*(.68+streak*.35+.21*fold+.19*fine);
                    albedo+=float3(.076,.046,.021)*edge*max(0,2*fold-.69);
                }
                else if(kind<.48)
                {

                    float patina=smoothstep(.46,.84,.74*fold+.26*fine)*(1-.78*edge);
                    metal=1-.88*patina;
                    albedo=lerp(albedo,float3(.024,.079,.067),patina)*(.64+.76*edge+.16*fine);
                }
                else
                {
                    float2 stoneUV=uv*.53+p.xz*.19;
                    float grain=SAMPLE_TEXTURE2D(_Stone,sampler_Stone,stoneUV).r;
                    float3 bump=UnpackNormal(SAMPLE_TEXTURE2D(_Bump,sampler_Bump,stoneUV*1.34));
                    float3 tx=abs(n.y)>.95 ? float3(1,0,0) : normalize(cross(n,float3(0,1,0)));
                    float3 relief=bump.x*tx+bump.y*cross(tx,n);
                    float paving=smoothstep(.72,.99,n.y)*(1-smoothstep(.024,.049,abs(p.y)));
                    float2 w=p.xz*float2(1.36,1.62);
                    float rain=.69*CloudNoise(w)+.19*CloudNoise(4*w)+.12*fold;
                    wet=paving*(.28+.72*smoothstep(.34,.60,rain))*(1-.55*edge);
                    // Fixed F court only: the walk rounds the pool after
                    // the terminal paper lantern. Leave the rim wet; exposed
                    // flag faces inside the bend are a little less reflective.
                    if(!image && abs(kind-135.0/255)<.0019 && paving>.01)
                    {
                        float2 turnUV=(p.xz-float2(2.33,8.38))*float2(.54,.82);
                        float tread=1-smoothstep(.48,1.52,length(turnUV));
                        float outsideLip=max(1-smoothstep(2.40,2.98,p.x),smoothstep(8.12,8.63,p.z));
                        turn=paving*tread*outsideLip*smoothstep(.71,1.17,p.x);
                        float dry=turn*(.58+.42*smoothstep(.26,.72,grain+.24*fold));
                        wet*=1-.61*dry;
                        // Fold a soft downward lobe from the last existing
                        // shade at (.22,1.04,6.99) into the approach. No
                        // light component, spill into water, or screen glow.
                        float3 fromShade=float3(.22,1.04,6.99)-p;
                        float dist=dot(fromShade,fromShade);
                        float forward=smoothstep(6.93,7.78,p.z);
                        turnLight=turn*forward*4.5*(1-smoothstep(5.1,11.6,dist))
                            *saturate(dot(n,fromShade)*rsqrt(max(.01,dist)))/(.56+dist);
                    }
                    micro=normalize(n+relief*(.19-.16*wet));
                    n=normalize(n+.24*relief);
                    albedo*=clamp(.47+1.58*grain,.42,1.28)*(.64+.31*fold+.25*fine);
                    albedo*=(1-.41*wet)*(1-.28*edge);
                    float moss=1-smoothstep(-.22,.16,p.y+.14*(fold-.5));
                    albedo=lerp(albedo,albedo*float3(.32,.49,.27),moss);
                }

                float shade=1-smoothstep(1.04,1.73,abs(p.z-5));
                float west=smoothstep(.08,1.68,p.x);
                float cover=lerp(1-.52*shade,.32,1-west);
                float gap=abs(p.x+.015);
                float lamp=clamp(round((p.z-.54)/1.29),0,5);
                float2 feet=p.xz-float2(.22,.54+lamp*1.29);
                float ao=(.29+.71*smoothstep(0,.32,gap))*(1-.74*exp2(-38*dot(feet,feet)));
                ao=lerp(ao,.63+.37*smoothstep(0,.12,abs(p.y)),smoothstep(.02,.20,p.y));
                ao*=1-.45*smoothstep(2.48,2.98,p.y)*(1-west);
                ao*=1-.36*smoothstep(3.52,4,p.y);
                float3 r=reflect(-v,micro);
                float3 sky=float3(.27,.344,.46)*(.67+.33*n.y)*cover;
                Light sun=GardenSun(i.world);
                float3 direct=sun.color*saturate(dot(n,sun.direction))*sun.shadowAttenuation*west*(1-.95*shade);
                float diffuse=0,spec=0;
                // Area source approximation with inverse-square roll-off. The
                // fixture itself occludes the thin core at the lamp axis.
                [unroll] for(int j=0;j<6;j++)
                {
                    float3 d=float3(.22,1.04,.54+1.29*j)-p;
                    float dist2=dot(d,d);
                    float3 l=d*rsqrt(max(.001,dist2));
                    float energy=saturate(1-dist2*.071)/(.22+dist2);
                    diffuse+=(.086+.914*saturate(dot(n,l)))*energy;
                    float rd=dot(r,l);
                    float cone=exp2((rd-1)*(lerp(27,131,wet)+metal*64));
                    spec+=cone*energy*saturate(dot(n,l)*5);
                }
                float fresnel=pow(1-saturate(dot(v,n)),4);
                // The hall front sits 14.03 m north of world zero. Window light
                // fades across the landing and is occluded below the fixed stairs.
                float hall=smoothstep(7.0,8.9,p.z);
                float row=exp2(-.52*abs(p.z-11.25))*smoothstep(4.0,5.93,p.x)*(1-smoothstep(10.0,11.9,p.x));
                float falloff=exp2(-.61*abs(p.z-13.78));
                float ribbon=.67+.33*cos((p.x-.12)*4.9);
                float bottom=length(max(0,abs(p.xz-float2(8.16,11.93))-float2(2.63,1.08)));
                float stair=smoothstep(6.5,7.12,p.x)*(1-smoothstep(11.9,12.4,p.x))*(1-smoothstep(.69,1.04,abs(p.z-9)));
                float sunlit=1-.87*stair;
                ao*=1-hall*(.76*exp2(-6*bottom));
                ao*=1-.68*stair;
                sky+=hall*float3(.063,.11,.147);
                sky+=smoothstep(6,8,p.x)*shade*float3(.095,.113,.15);
                direct*=sunlit;
                diffuse+=hall*(row*1.16+falloff*.97)*ribbon;
                float openEnd=(1-smoothstep(.06,1.51,p.z))*smoothstep(.1,1,p.x);
                sky+=float3(.44,.54,.61)*openEnd*saturate(n.y);
                // The raised sill keeps a thin contact shadow under the wood.
                float sill=1-smoothstep(.0,.093,abs(p.y-.915));
                ao*=1-.62*sill*(1-smoothstep(0,.19,abs(p.x)));
                float3 lit=albedo*(sky+(direct*.61+amber*diffuse*1.35)*(1-.52*metal))*ao;
                lit+=float3(1,.57,.25)*turnLight*albedo*ao;
                lit+=float3(.029,.019,.009)*albedo*smoothstep(1.5,3,p.y);
                lit+=amber*spec*(.048+metal*(.21+albedo)+wet*.55)*(.53+.47*fresnel);
                lit+=float3(.26,.34,.41)*saturate(.42+r.y)*fresnel*(.09+metal*.42);

                if(wet>.001)
                {
                    // Intersect the reflected ray with the plane of the shades.
                    // Break the image at bevels, in dry patches and in stone pits.
                    float s=(1.04-p.y)/max(.045,r.y);
                    float2 q=p.xz+r.xz*s;
                    float index=clamp(round((q.y-.54)/1.29),0,5);
                    float2 delta=q-float2(.22,.54+1.29*index);
                    delta.y*=max(.30,r.y);
                    float glow=exp2(-9*dot(delta,delta));
                    float bulb=1-smoothstep(.075,.30,length(delta)+.024*s*(fine-.5));
                    float3 reflected=amber*(2.36*bulb+.55*glow)*smoothstep(.025,.18,r.y);
                    // Lit windows across the water beyond the open edge.
                    float3 wall=p+r*max(0,(13.85-p.z)/max(.033,r.z));
                    float3 front=p+r*max(0,(11.28-p.z)/max(.033,r.z));
                    float center=smoothstep(5.0,5.6,front.x)*(1-smoothstep(10.4,11,front.x));
                    center*=1-smoothstep(11.20,11.28,p.z);
                    wall=lerp(wall,front,center);
                    float2 course=lerp(float2(.46,3.25),float2(.32,1.96),center);
                    float2 pane=abs(frac((wall.xy-float2(1.1,1.02))/course)-.5);
                    float windows=smoothstep(.02,.17,r.z)*(1-smoothstep(12,16,wall.y));
                    windows*=1-smoothstep(.18,.39,pane.y);
                    windows*=1-smoothstep(.30,.49,pane.x);
                    windows*=smoothstep(-2,0,wall.x)*(1-smoothstep(16,18,wall.x));
                    windows*=smoothstep(.31,1.07,wall.y)*(1-smoothstep(5.6,6.6,front.y)*center);
                    reflected+=amber*windows*(.28+hall*.51)*(1-.73*turn);
                    float skyView=saturate(.62+.51*r.x)*(.26+.74*west)*(1-.74*shade);
                    reflected+=float3(.23,.34,.52)*skyView;
                    lit+=reflected*(.115+.62*fresnel)*wet*ao*sunlit;
                    lit*=1-.35*edge;
                }
                return half4(GardenAir(lit,i.world),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
