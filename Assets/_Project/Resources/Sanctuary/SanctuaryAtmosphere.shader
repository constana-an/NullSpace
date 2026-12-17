// Cinematic v2: sun-aware aerial perspective for the Paradox Sanctuary campaign camera.
// Full-screen triangle, alpha-blended onto camera colour after opaques and sky; sky pixels untouched.
// Haze is cool away from the sun and warm toward it, thins with height, and starts past a near distance
// so the path at the player's feet keeps its contrast.
Shader "Hidden/NullSpace/SanctuaryAtmosphere"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Atmosphere"
            ZWrite Off ZTest Always Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float4 _AtmoCool, _AtmoWarm, _AtmoSun, _AtmoParams, _AtmoParams2;

            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(uint vertexID : SV_VertexID)
            {
                Varyings o;
                o.positionCS = GetFullScreenTriangleVertexPosition(vertexID);
                o.uv = GetFullScreenTriangleTexCoord(vertexID);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float raw = SampleSceneDepth(i.uv);
            #if UNITY_REVERSED_Z
                if (raw <= 1e-7) return 0;
            #else
                raw = lerp(UNITY_NEAR_CLIP_VALUE, 1, raw);
                if (raw >= 1 - 1e-7) return 0;
            #endif
                float3 wp = ComputeWorldSpacePosition(i.uv, raw, UNITY_MATRIX_I_VP);
                float3 v = wp - _WorldSpaceCameraPos;
                float d = max(length(v), 1e-3);
                float3 dir = v / d;
                float start = _AtmoParams.x, density = _AtmoParams.y, maxA = _AtmoParams.z, h0 = _AtmoParams.w;
                float falloff = _AtmoParams2.x, sunPower = _AtmoParams2.y;
                float hAvg = .5 * (_WorldSpaceCameraPos.y + wp.y);
                float hf = exp(-max(hAvg - h0, 0) * falloff);
                float f = (1 - exp(-density * max(d - start, 0))) * hf;
                float s = pow(saturate(dot(dir, _AtmoSun.xyz)), sunPower);
                float3 col = lerp(_AtmoCool.rgb, _AtmoWarm.rgb, s);
                return half4(col, saturate(f * maxA));
            }
            ENDHLSL
        }
    }
}
