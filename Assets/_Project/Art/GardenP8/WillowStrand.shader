Shader "NullSpace/C8/P8/WillowStrand"
{
    // Hanging willow strands (C8Willow.cs, P8 round 3). Alpha-clipped ribbon cards: uv.x across the strand,
    // uv.y down it (one texture tile per .6 m). Vertex colour: r = strand tone, g = 0 at the attachment, 1 at the tip.
    Properties { _MainTex ("Strand", 2D)="white"{} }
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
            half2 tone:COLOR;
        };
        SamplePoint Vert(float3 p:POSITION,half3 n:NORMAL,float2 uv:TEXCOORD0,half4 tint:COLOR)
        {
            SamplePoint o;
            o.p=TransformObjectToWorld(p);
            // Strands swing from the attachment: nothing at the top, most at the tip.
            float phase=dot(o.p.xz,float2(.71,.43))+tint.r*6.2;
            float sway=sin(phase+.93*_Time.y)+.37*sin(phase*2.3+2.1*_Time.y);
            float reach=tint.g*tint.g;
            o.p+=float3(.085,0,.05)*sway*reach;
            o.n=TransformObjectToWorldNormal(n);
            o.clip=TransformWorldToHClip(o.p);
            o.uv=uv;
            o.tone=tint.rg;
            return o;
        }
        half Leaves(float2 uv)
        {
            half4 s=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv);
            clip(s.a-.42h);
            return s.r;
        }
        ENDHLSL
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "../GardenP5/C8Mist.hlsl"
            #include "../GardenP5/C8Daylight.hlsl"
            half4 Frag(SamplePoint i,bool front:SV_IsFrontFace):SV_Target
            {
                half leaf=Leaves(i.uv);
                half3 n=normalize(i.n)*(front?1:-1);
                Light sun=GardenSun(i.p);
                half facing=dot(n,sun.direction);
                // Thin leaves: some light passes through to the far side.
                half direct=saturate(facing*.75h+.25h)+.45h*saturate(-facing);
                half3 young=half3(.20,.33,.10), old=half3(.055,.12,.05);
                half3 pigment=lerp(old,young,saturate(leaf*.9h+.35h*i.tone.x-.1h+.25h*i.tone.y));
                half3 c=pigment*(GardenSky(n)*.9h+sun.color*direct*(.18h+.62h*sun.shadowAttenuation));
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
                Leaves(i.uv);
                return 0;
            }
            ENDHLSL
        }
    }
}
