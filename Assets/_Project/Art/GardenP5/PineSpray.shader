Shader "NullSpace/C8/P5/PineSpray"
{
    Properties { _MainTex ("Needles", 2D)="white"{} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
        struct SamplePoint
        {
            float4 clip:SV_POSITION;
            float2 uv:TEXCOORD0;
            float3 p:TEXCOORD1;
            half3 n:TEXCOORD2;
            half light:COLOR;
        };
        SamplePoint Vert(float3 p:POSITION,half3 n:NORMAL,float2 uv:TEXCOORD0,half4 tint:COLOR)
        {
            SamplePoint o;
            o.p=TransformObjectToWorld(p);
            float phase=dot(o.p,float3(.91,.54,.62));
            float gust=sin(phase+1.48*_Time.y)+.41*sin(phase*2.55+2.72*_Time.y);
            float size=saturate(length(TransformObjectToWorldDir(float3(1,0,0),false)));
            o.p+=float3(.024,-.006,.011)*(size*uv.y*uv.y*gust);
            o.n=TransformObjectToWorldNormal(n);
            o.clip=TransformWorldToHClip(o.p);
            o.uv=uv;
            o.light=tint.r;
            return o;
        }
        half Needles(float2 uv)
        {
            half4 shoot=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv);
            clip(shoot.a-.39h);
            return saturate(shoot.r/max(shoot.a,.55h));
        }
        ENDHLSL
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "C8Mist.hlsl"
            #include "C8Daylight.hlsl"
            half4 Frag(SamplePoint i):SV_Target
            {
                half fleck=Needles(i.uv);
                half3 n=normalize(i.n);
                Light sun=GardenSun(i.p);
                half facing=dot(n,sun.direction);
                half direct=saturate(facing*.8h+.2h)+.29h*saturate(-facing);
                half3 pigment=lerp(half3(.011,.042,.039),half3(.145,.281,.096),
                    saturate(fleck*.85h+i.light*.53h-.39h));
                half3 c=pigment*i.light*(GardenSky(n)+sun.color*direct*(.22h+.61h*sun.shadowAttenuation));
                return half4(GardenAir(c,i.p),1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment Shadow
            float3 _LightDirection;
            SamplePoint ShadowVert(float3 p:POSITION,half3 n:NORMAL,float2 uv:TEXCOORD0,half4 tint:COLOR)
            {
                SamplePoint o=Vert(p,n,uv,tint);
                o.clip=TransformWorldToHClip(ApplyShadowBias(o.p,o.n,_LightDirection));
                return o;
            }
            half4 Shadow(SamplePoint i):SV_Target
            {
                Needles(i.uv);
                return 0;
            }
            ENDHLSL
        }
    }
}
