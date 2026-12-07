// Chapter 6 light shafts (C6-L2): the dusk sun / dawn sky through a window or clerestory, drawn as crossed soft slices
// from the pane to the floor patch (Tools/Blender/ch6/inn/compile_inn_room.py shaft_mesh, object "LightShafts" in
// Room.fbx; Editor/SnowInnLevelStyle.cs). Additive in HDR, so it keeps its colour under the Neutral tonemapper instead of
// greying the room the way an alpha-blended card does.
//   UV0 = (across the slice 0..1, along the beam 0..1 from the pane), UV1 = (beam length m, slice width m)
// Fades: soft across both edges, in from the pane, out toward the floor; slices seen edge-on fade (no lines); within
// 2.4 m of the camera it fades out (never a wall in the player's face); soft against the scene depth (no hard cut
// where it meets a prop or the floor). Colour = the act's shaft colour (_SnowInnShaftColour, linear, w = 1 when set;
// unset = the dusk default) x _Strength. No collider, no shadows, not in the bake.
Shader "NullSpace/SHD_SnowInn_Shaft"
{
    Properties
    {
        _Strength ("Strength", Float) = 1
        _NearFade ("Near fade (m: start, end)", Vector) = (0.9, 2.4, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "SnowInnShaft"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Strength;
                float4 _NearFade;
            CBUFFER_END
            half4 _SnowInnShaftColour;
            static const half3 SnowInnDuskShaft = half3(0.060, 0.034, 0.017);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv0 : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 dims : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float3 normalWS : TEXCOORD3;
                float eye : TEXCOORD4;
                half fog : TEXCOORD5;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = input.uv0;
                o.dims = input.uv1;
                o.eye = -p.positionVS.z;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float u = input.uv.x, v = input.uv.y;
                // soft across (a wide plateau: the slices overlap into a body, not a set of stripes)
                half across = smoothstep(0.0, 0.42, u) * smoothstep(1.0, 0.58, u);
                // in from the pane, out toward the floor (the floor patch is the bake's job)
                half along = smoothstep(0.0, 0.10, v) * (1 - 0.80 * smoothstep(0.55, 1.0, v));
                // faint dust streaks along the beam (still, so they read as light, not as smoke)
                half streak = 0.80 + 0.12 * sin(u * 23.0 + 1.7) + 0.08 * sin(u * 57.0 + v * 2.0);
                float3 view = normalize(GetWorldSpaceViewDir(input.positionWS));
                half edgeOn = smoothstep(0.08, 0.45, abs(dot(normalize(input.normalWS), view)));
                float dist = distance(GetCameraPositionWS(), input.positionWS);
                half nearFade = smoothstep(_NearFade.x, _NearFade.y, dist);
                float2 suv = GetNormalizedScreenSpaceUV(input.positionCS);
                float scene = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                half soft = saturate((scene - input.eye) / 0.4);
                half3 col = _SnowInnShaftColour.w > 0.5 ? _SnowInnShaftColour.rgb : SnowInnDuskShaft;
                half3 c = col * (_Strength * across * along * streak * edgeOn * nearFade * soft);
                c = MixFogColor(c, half3(0, 0, 0), input.fog);
                return half4(c, 0);
            }
            ENDHLSL
        }
    }
}
