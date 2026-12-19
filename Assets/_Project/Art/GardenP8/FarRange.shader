Shader "NullSpace/C8/P8/FarRange"
{
    // The southern skyline seen from the fore courts, the lake plaza and through windows A, E and G
    // (P8 round 3, 2026-12-18). Three silhouette layers (vertex alpha 0 near, .5 middle, 1 far) keep their own
    // value instead of all fading into the fog colour, and each layer's foot sinks into a bank of mist.
    // _Detail 0 is the approved-for-review greybox: flat layer tones and mist only. 1 adds ridge light and
    // texture strokes (formal pass).
    Properties
    {
        [HideInInspector] _GardenGrid ("Garden lattice", 2D) = "gray" {}
        _Detail ("Ridge detail", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma shader_feature_local_fragment _GARDEN_GRID
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../GardenP5/C8Mist.hlsl"

            float _Detail;

            struct Varyings
            {
                float4 clip:SV_POSITION;
                float3 p:TEXCOORD0;
                half3 n:TEXCOORD1;
                half4 c:TEXCOORD2;
            };
            Varyings Vert(float3 p:POSITION,float3 n:NORMAL,half4 c:COLOR)
            {
                Varyings o;
                o.p=TransformObjectToWorld(p);
                o.clip=TransformWorldToHClip(o.p);
                o.n=TransformObjectToWorldNormal(n);
                o.c=c;
                return o;
            }

            half4 Frag(Varyings i):SV_Target
            {
                float3 p=i.p;
                half3 n=normalize(i.n);
                half layer=i.c.a;
                half3 sun=_MainLightPosition.xyz;
                half3 air=unity_FogColor.rgb;
                // Ink value per layer: the near scarp darkest and coolest, the far peaks close to the sky.
                // All three stay below the horizon value, so no layer reads as a cloud.
                half3 nearInk=half3(.12,.17,.19), midInk=half3(.22,.28,.32), farInk=half3(.28,.34,.40);
                half3 ink=layer<.5 ? lerp(nearInk,midInk,layer*2) : lerp(midInk,farInk,layer*2-1);
                ink=lerp(ink,air*.76,.06+.18*layer);
                // Sun side a little warmer, shade side cooler; contrast falls with distance.
                half ndl=dot(n,sun);
                half contrast=lerp(.5,.18,layer);
                half facing=saturate(.5+.5*ndl);
                half3 col=ink*lerp(1-.45*contrast,1+.5*contrast,facing);
                col+=half3(.17,.10,.04)*saturate(ndl)*contrast;
                if(_Detail>0)
                {
                    // Texture strokes down the faces (cun): long vertical gullies on the shade side, short
                    // broken ledges on the lit side. The vertex red channel carries the crest light.
                    float2 g=float2(p.x*.31+p.z*.17,p.y*.05);
                    float gully=CloudNoise(g+float2(0,CloudNoise(g*float2(.5,3.1))*.6));
                    float ledge=CloudNoise(float2(p.x*.12-p.z*.09,p.y*.52));
                    // Fine hemp-fibre strokes (披麻皴) ride inside the gullies, so the mid and far layers keep a
                    // drawn texture at distance instead of a flat wash.
                    float2 f=float2(p.x*.83+p.z*.47,p.y*.11);
                    float fibre=CloudNoise(f+float2(0,CloudNoise(f*float2(.4,2.3))*.8));
                    half shade=1-facing;
                    half strokes=smoothstep(.48,.78,gully)*(.55+.45*shade)-.6*smoothstep(.62,.86,ledge)*facing
                        +.45*smoothstep(.55,.8,fibre)*(.4+.6*shade);
                    half drawn=lerp(.62,.4,layer);
                    col*=1-_Detail*drawn*(.6*saturate(strokes)-.25*saturate(-strokes));
                    col*=lerp(1,.86+.28*i.c.r,_Detail*contrast*2);
                }
                // Mist banks at the foot of each layer, drifting slowly along the range. The far layer stands in
                // the deepest mist, so only its crest reads; the near scarp keeps more of its body.
                float lo=lerp(-6,6,layer), hi=lerp(7,24,layer);
                float drift=CloudNoise(float2(p.x*.045+_Time.y*.004,p.z*.05))*7-3.5
                    +CloudNoise(float2(p.x*.16,p.z*.1+layer*7))*2.5;
                half mist=1-smoothstep(lo,hi,p.y+drift);
                half3 bank=lerp(air*.86,air*half3(.98,.9,.8),.5*saturate(dot(normalize(float3(sun.x,0,sun.z)),
                    normalize(p-_WorldSpaceCameraPos))));
                col=lerp(col,bank,mist*lerp(.6,.82,layer));
                return half4(col,1);
            }
            ENDHLSL
        }
    }
}
