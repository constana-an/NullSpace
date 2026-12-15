Shader "NullSpace/C8/P5/MorningSky"
{
    Properties { [HideInInspector] _GardenGrid ("Garden lattice", 2D) = "gray" {} }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma shader_feature_local_fragment _GARDEN_GRID
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "C8Mist.hlsl"

            struct Sky { float4 clip:SV_POSITION; float3 ray:TEXCOORD0; };
            Sky Vert(float3 p:POSITION)
            {
                Sky o;
                o.clip=TransformObjectToHClip(p);
                o.ray=p;
                return o;
            }

            half4 Frag(Sky i):SV_Target
            {
                float3 d=normalize(i.ray);
                Light sun=GetMainLight();
                float h=saturate(d.y);
                float angle=length(d-sun.direction);
                half3 blue=lerp(unity_FogColor.rgb,half3(.04,.18,.351),sqrt(h));
                float2 p=d.xz/(.14+h)*float2(2.2,3.6)+_Time.y*.002;
                float rolls=CloudNoise(p);
                float cloud=.49*rolls+.28*CloudNoise(p*2.16+rolls)+.16*CloudNoise(p*4.5)+.07*CloudNoise(p*9);
                half3 veil=lerp(half3(.39,.52,.63),half3(.99,.91,.77),smoothstep(.44,.80,cloud));
                blue=lerp(blue,veil,.83*smoothstep(.42,.75,cloud)*smoothstep(0,.22,h));
                blue+=sun.color*(.46*exp2(-6*angle)+.74*exp2(-28*angle)+1-smoothstep(.022,.024,angle));
                return half4(blue,1);
            }
            ENDHLSL
        }
    }
}
