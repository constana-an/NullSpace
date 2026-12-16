Shader "NullSpace/Sanctuary/CisternGlaze"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-18" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Varyings { float4 clip:SV_POSITION; float3 world:TEXCOORD0; };
            Varyings Vert(float4 position:POSITION)
            {
                Varyings o;
                o.world=TransformObjectToWorld(position.xyz);
                o.clip=TransformWorldToHClip(o.world);
                return o;
            }

            float hash(float2 p)
            {
                float3 v=frac(p.xyx*float3(.1031,.103,.0973));
                v+=dot(v,v.yzx+31.32);
                return frac((v.x+v.y)*v.z);
            }
            float noise(float2 p)
            {
                float2 q=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(q),hash(q+float2(1,0)),f.x),
                            lerp(hash(q+float2(0,1)),hash(q+1),f.x),f.y);
            }

            // Intersect the reflected ray with the height of each row of glass.
            // Separate the narrow wet streak from the broad reflection of the shade.
            half lamp(float2 ray, float2 axis, float spread)
            {
                float2 d=float2(dot(ray,axis),dot(ray,float2(-axis.y,axis.x)));
                float2 q=d/float2(1.7,.56);
                return .68*exp2(-dot(q,q)*spread)+.32*exp2(-dot(ray,ray)*1.14);
            }
            half4 Frag(Varyings i):SV_Target
            {
                float2 p=i.world.xz;
                float3 v=GetWorldSpaceNormalizeViewDir(i.world);
                half fade=1-smoothstep(9,17,distance(i.world,_WorldSpaceCameraPos));
                float2 d=v.xz/max(.12,v.y);
                float2 axis=v.xz/max(.01,length(v.xz));
                float fine=1-smoothstep(.023,.085,max(length(ddx(p)),length(ddy(p))));
                float field=noise(p*float2(.86,1.33))*.54+noise(p*3.7)*.27+noise(p*8.7)*.19;
                float2 grain=float2(noise(p*float2(13,28)),noise(p*19.4))-.5;
                half wet=smoothstep(.34,.74,field+grain.x*.102*fine);
                float2 ripple=grain*(.54* fine+.05)*(1.19-wet)+.12*(field-.5);
                float spread=lerp(2.1,5.8,wet);
                half fresnel=pow(saturate(1-v.y),2.8);
                half3 sky=half3(.245,.424,.6);
                half3 amber=half3(1,.533,.185);
                half3 light;
                half ao=0;
                if(p.x>-29)
                {
                    float2 ray=p-d*1.25+ripple;
                    half lantern=lamp(ray+float2(23.93,2.61),axis,spread)
                                +lamp(ray+float2(22.32667,-5.04),axis,spread);
                    float2 gate=p-d*1.51+ripple+float2(28.565,0);
                    gate.y=abs(gate.y-3.43)-.99;
                    half blue=lamp(gate,axis,spread);
                    half opening=smoothstep(-1.4,.0,ray.y+2.8)*(1-smoothstep(26.5,29.1,-ray.x));
                    half rib=smoothstep(.06,.12,abs(frac((ray.x+24.225)/7.45+.5)-.5));
                    light=sky*(.067+.28*opening*rib)*(.45+field);
                    light+=amber*lantern*1.25+half3(.16,.67,.82)*blue*.456;
                    ao=.69*exp2(-9*abs(length(p+float2(23.822,-1.157))-.85))
                      +.72*exp2(-6*abs(length(p+float2(21.9,1.38))-.3))
                      +.66*exp2(-6*abs(length(p+float2(25.93,2.35))-.32));
                    float2 delta=max(abs(p+float2(23.19,1.38))-float2(.68,1.06),0);
                    ao+=.67*exp2(-dot(delta,delta)*17);
                }
                else
                {
                    float2 ray=p-d*2.28+ripple;
                    float x=clamp(round((-ray.x-31.5)/4.1),0,4);
                    half wall=lamp(ray+float2(31.5+x*4.1,-13.62),axis,spread);
                    wall+=lamp(ray+float2(49.7,-13.52),axis,spread);
                    half pool=1-smoothstep(6.5,9.5,ray.y);
                    half pier=smoothstep(.28,.52,abs(frac((ray.x+31.76)/4.09+.5)-.5)*4.09);
                    light=amber*wall*.46+sky*(.012+pool*.079*pier);
                    float2 delta=max(abs(float2(frac((p.x+31.76)/4.09+.5)-.5,p.y-6.73)
                                         *float2(4.09,1))-float2(.46,.27),0);
                    ao=.53*exp2(-dot(delta,delta)*14);
                }
                // Premultiplied film. Only dampen the old diffuse bounce where water collects.
                half strength=fade*(.12+.88*wet);
                return half4(light*strength*(.065+.69*fresnel)*(1-saturate(ao)),
                             saturate((.213*wet+ao)*fade));
            }
            ENDHLSL
        }
    }
}
