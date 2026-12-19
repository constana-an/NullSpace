Shader "NullSpace/C8/P5/MorningSky"
{
    Properties
    {
        [HideInInspector] _GardenGrid ("Garden lattice", 2D) = "gray" {}
        // 1 (approved 2026-12-17) turns the warm band and glow about Y so the glow sits under the real sun's
        // azimuth, keeping their authored spacing. 0 is the old fixed glow near +z, used only for A/B captures.
        [HideInInspector] _FollowSun ("Glow follows sun", Float) = 1
        // 1 (P8 round 3) keeps high clouds from streaking; 0 only for A/B captures.
        [HideInInspector] _Zenith ("High cloud fix", Float) = 1
    }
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

            float _FollowSun;
            float _Zenith;

            // Rotation about Y taking the authored glow azimuth to the sun's, blended in by _FollowSun.
            float3 SkyTurn(float3 v,float3 toSun)
            {
                float2 a=normalize(float2(.169,.955));
                float2 s=toSun.xz;
                s=dot(s,s)>1e-6 ? normalize(s) : a;
                float c=dot(a,s), k=a.x*s.y-a.y*s.x;
                float3 turned=float3(c*v.x-k*v.z,v.y,k*v.x+c*v.z);
                return normalize(lerp(v,turned,_FollowSun));
            }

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
                // A band of low sun on the eastern horizon and a cooler clear zenith.
                // The colour stays in sky space when the player turns to look back.
                float east=saturate(dot(d,SkyTurn(normalize(float3(.57,.18,.81)),sun.direction)));
                float bank=exp2(-4.6*(1-east)-8.5*(h-.18)*(h-.18));
                half3 horizon=lerp(unity_FogColor.rgb,half3(1.74,.73,.281),.89*bank);
                half3 blue=lerp(horizon,half3(.028,.091,.155),smoothstep(.0,.51,h));
                float2 p=d.xz/(.18+h)*float2(3.31,2.3)+_Time.y*.0017;
                float warp=CloudNoise(p*1.24);
                // P8 round 3: the one-axis shear smeared the clouds into streaks when they are seen high
                // overhead (playtest frames 04380, 06120). Above ~25 degrees it turns into a weaker two-axis warp and
                // a finer octave takes over, so magnified clouds keep a broken edge instead of brushed lines.
                float high=_Zenith*smoothstep(.22,.62,h);
                float across=CloudNoise(p*1.24+float2(5.2,1.3));
                p+=lerp(float2(.33,-.17)*warp,.3*float2(warp-.5,across-.5),high);
                float cloud=.47*CloudNoise(p)+.24*CloudNoise(p*2.17+warp)+.16*CloudNoise(p*4.85)
                            +lerp(.08*CloudNoise(p*10.2)+.05*CloudNoise(p*21.4),
                                  .09*CloudNoise(p*10.2+across)+.07*CloudNoise(p*23.1)+.04*CloudNoise(p*47.3),high);
                float glow=length(d-SkyTurn(normalize(float3(.169,.246,.955)),sun.direction));
                half silvery=smoothstep(.36,.53,cloud)*(1-smoothstep(.48,.66,cloud));
                half3 veil=lerp(half3(.196,.309,.42),half3(.846,.53,.37),bank);
                veil+=half3(.51,.361,.252)*silvery;
                float opacity=.94*smoothstep(.404,.659,cloud)*smoothstep(.05,.17,h);
                blue=lerp(blue,veil,opacity);
                blue+=sun.color*(.28*exp2(-6*angle)+.69*exp2(-28*angle)+1-smoothstep(.022,.024,angle));
                // Warm break in the overcast east of the tower.
                blue+=half3(2.21,1.06,.41)*exp2(-9*glow)*(1-.71*opacity);
                blue+=half3(.86,.534,.22)*exp2(-19*glow)*silvery;
                // A weaker second break stays where the glow was first painted, behind the cloud-gallery pagoda and
                // outside the study's octagon window (P8_R2_Pavilion.md). Only when the main glow follows the sun.
                float held=length(d-normalize(float3(.169,.246,.955)));
                blue+=_FollowSun*.45*(half3(2.21,1.06,.41)*exp2(-9*held)*(1-.71*opacity)+half3(.86,.534,.22)*exp2(-19*held)*silvery);
                return half4(blue,1);
            }
            ENDHLSL
        }
    }
}
