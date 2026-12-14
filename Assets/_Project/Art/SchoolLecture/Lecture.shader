Shader "NullSpace/School/Lecture"
{
    Properties
    {
        [HideInInspector] _MeridianNightGain ("H1 floor brass", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _MeridianNightGain;
            CBUFFER_END
        ENDHLSL
        // The outline renderer reads a separate depth/normal prepass. Cover
        // the mullions behind the enamel there as well as in the colour pass.
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            struct In { float3 pos : POSITION; float3 normal : NORMAL; };
            struct Out { float4 pos : SV_POSITION; float3 normal : TEXCOORD0; float3 view : TEXCOORD1; };
            Out Vert(In v)
            {
                Out o;
                float3 world = TransformObjectToWorld(v.pos);
                o.pos = TransformWorldToHClip(world);
                o.view = GetWorldSpaceViewDir(world);
                o.normal = TransformObjectToWorldNormal(v.normal);
                return o;
            }
            half4 Frag(Out i) : SV_Target
            {
                half3 n = NormalizeNormalPerPixel(i.normal);
                return half4(dot(i.view, n) < 0 ? -n : n, .5);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Ink"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
// Lighting is attached to the classroom, including through both 90 degree turns.
            struct In { float3 position:POSITION; half4 tint:COLOR; float3 normal:NORMAL; float2 tag:TEXCOORD0; };
            struct Out { float4 clip:SV_POSITION; float3 pos:TEXCOORD0; half3 n:TEXCOORD1; half4 tint:TEXCOORD2; half fog:TEXCOORD3; };
            Out Vert(In v)
            {
                Out o;
                o.clip=TransformObjectToHClip(v.position);
                o.pos=v.position;
                o.n=v.normal;
                o.tint=half4(v.tint.rgb,v.tag.x);
                o.fog=ComputeFogFactor(o.clip.z);
                return o;
            }
            half4 Frag(Out i):SV_Target
            {
                float3 p=i.pos;
                half3 n=normalize(i.n);
                half3 base=i.tint.rgb;
                if (i.tint.w > 2.5h)
                    return half4(MixFog(base*(1.04h+.08h*saturate(p.y-4)),i.fog),1);
                half3 sun=half3(.239h,.666h,-.706h);
                half fill=.68h+.22h*n.y-.135h*n.z+.058h*n.x;
                // Grazing daylight from the left. Warm the upper timber away from riser joins.
                fill*=.88h+.19h*saturate(p.y*.46h)+.08h*saturate(.43h-.17h*p.z);
                if (i.tint.w > .5h && i.tint.w < 1.5h)
                {
                    float grain=p.z*.79+p.x+p.y*.24;
                    float t=lerp(p.y,p.x,abs(n.y))+.012*sin(7.2*grain)+.005*sin(24.6*grain);
                    float w=saturate(1-fwidth(t)*64);
                    base*=1+w*(.075*sin(173*t+sin(2.7*grain))+.046*sin(365*t));
                }
                float dist=p.z+3.85;
                float2 at=float2(p.x+dist*.365,p.y+dist*.91);
                float u=abs(at.x);
                float mullion=abs(frac((u-.87)/.47)-.5)*.47;
                float gap=min(min(u-.87,3.67-u),min(at.y-4.27,6.415-at.y));
                float light=smoothstep(-.07,.07,gap)*smoothstep(-.04,.05,.197-mullion)
                    *smoothstep(-.055,.065,abs(at.y-5.76)-.052);
                half3 c=base*(fill+half3(1.52,1.12,.64)*light*saturate(dot(n,sun)));
                return half4(MixFog(c,i.fog),1);
            }
            ENDHLSL
        }
    }
}
