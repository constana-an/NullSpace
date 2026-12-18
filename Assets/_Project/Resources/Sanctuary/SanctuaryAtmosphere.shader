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
            Blend One OneMinusSrcAlpha   // premultiplied: haze over, sun shafts added
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float4 _AtmoCool, _AtmoWarm, _AtmoSun, _AtmoParams, _AtmoParams2;
            // Sun shafts: x strength, y max march distance (m), z forward-scatter power, w march distance over sky pixels;
            // rgb of _AtmoShaftColor = sun colour.
            float4 _AtmoShaft, _AtmoShaftColor;

            // Light that reaches the air along the view ray: march the main-light shadow map. Lit air through windows
            // and gaps reads as shafts; fully shadowed interiors stay clear. Dithered so 16 steps do not band.
            float3 Shafts(float2 pixel, float3 dir, float d)
            {
                if (_AtmoShaft.x <= 0) return 0;
                const int steps = 16;
                float len = min(d, _AtmoShaft.y);
                float stepLen = len / steps;
                float jitter = InterleavedGradientNoise(pixel, 0);
                float lit = 0;
                [loop] for (int k = 0; k < steps; k++)
                {
                    float3 pos = _WorldSpaceCameraPos + dir * ((k + jitter) * stepLen);
                    lit += MainLightRealtimeShadow(TransformWorldToShadowCoord(pos));
                }
                float phase = .25 + .75 * pow(saturate(dot(dir, _AtmoSun.xyz)), _AtmoShaft.z);
                return _AtmoShaftColor.rgb * (lit / steps) * (len / max(_AtmoShaft.y, 1e-3)) * phase * _AtmoShaft.x;
            }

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
                bool sky = raw <= 1e-7;
                if (sky) raw = 1e-6;
            #else
                raw = lerp(UNITY_NEAR_CLIP_VALUE, 1, raw);
                bool sky = raw >= 1 - 1e-7;
                if (sky) raw = 1 - 1e-6;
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
                float a = sky ? 0 : saturate(f * maxA);
                // Over the sky only the near air counts: a full-length march there turns the whole sunset into a glow.
                float3 shaft = Shafts(i.positionCS.xy, dir, sky ? min(_AtmoShaft.w, _AtmoShaft.y) : d);
                return half4(col * a + shaft, a);
            }
            ENDHLSL
        }
    }
}
