Shader "NullSpace/C8/P5/GardenInk"
{
    Properties
    {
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
            };

            Pigment Vert(float3 p:POSITION,half3 n:NORMAL,half4 tint:COLOR)
            {
                Pigment o;
                o.world=TransformObjectToWorld(p);
                o.clip=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(n);
                // H05 is an unpainted timber mesh. Supply bark pigment here
                // so that imported colour defaults cannot turn it into stone.
                o.tint=lerp(tint.rgb,half3(.37,.265,.195),_Bark);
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
                half amber=smoothstep(.88,.97,i.tint.r)*smoothstep(.58,.74,i.tint.g)*(1-smoothstep(.48,.56,i.tint.b));
                c+=amber*half3(1.41,.57,.13);
                return half4(GardenAir(c,p),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
