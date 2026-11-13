// Chapter 3 comic exterior (Comic_v1 trial): the skybox seen through windows. A flat two-tone sky with a few flat
// outlined clouds, flat sand below the horizon and stepped mesas (two tiers, a lighter cap stripe on each tier, far
// lavender mesas behind the near orange ones), all drawn as flat shapes with ink contours of constant screen width
// (the same width as the outline pass: _LineWidth px at 1080p, scaled with the target height).
// Colours are written in display (sRGB) values and converted once at the end.
Shader "NullSpace/SHD_Comic_Sky"
{
    Properties
    {
        _LineWidth ("Ink width (px at 1080p)", Float) = 1.75
        _Ink ("Ink", Color) = (0.114, 0.106, 0.125, 1)
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _LineWidth;
                half4 _Ink;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            static const half3 SkyHigh = half3(0.475, 0.776, 0.886);   // #79C6E2
            static const half3 SkyLow = half3(0.965, 0.886, 0.690);    // #F6E2B0
            static const half3 Band = half3(0.976, 0.929, 0.800);      // #F9EDCC
            static const half3 Cloud = half3(1.0, 0.984, 0.941);       // #FFFBF0
            static const half3 Sand = half3(0.945, 0.710, 0.478);      // #F1B57A
            static const half3 Mesa = half3(0.851, 0.451, 0.247);      // #D9733F
            static const half3 MesaB = half3(0.788, 0.376, 0.227);     // #C9603A
            static const half3 MesaCap = half3(0.914, 0.627, 0.416);   // #E9A06A
            static const half3 MesaFar = half3(0.780, 0.635, 0.761);   // #C7A2C2

            // azimuth centre (rad), half width (rad), height (sin elevation), kind (0 near, 1 near B, 2 far)
            static const float4 Mesas[12] =
            {
                float4(-2.95, 0.30, 0.050, 2), float4(-1.30, 0.42, 0.058, 2), float4(0.55, 0.36, 0.046, 2), float4(2.20, 0.40, 0.055, 2),
                float4(-2.55, 0.11, 0.072, 0), float4(-1.85, 0.07, 0.040, 1), float4(-0.95, 0.13, 0.085, 0), float4(-0.20, 0.06, 0.035, 1),
                float4(0.35, 0.12, 0.070, 0), float4(1.20, 0.08, 0.050, 1), float4(1.85, 0.14, 0.080, 0), float4(2.75, 0.09, 0.060, 1),
            };

            static const float4 Clouds[5] =
            {
                float4(-2.70, 0.30, 0.16, 0.030), float4(-0.60, 0.36, 0.11, 0.022), float4(0.80, 0.26, 0.14, 0.026),
                float4(2.10, 0.33, 0.10, 0.020), float4(3.00, 0.22, 0.12, 0.024),
            };

            float WrapAngle(float a) { return a - 6.2831853 * floor((a + 3.14159265) / 6.2831853); }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float el = d.y;
                float az = atan2(d.z, d.x);
                float az2 = atan2(-d.z, -d.x);
                float pxEl = max(fwidth(el), 1e-6);
                float pxAz = max(min(fwidth(az), fwidth(az2)), 1e-6);
                float lw = max(1.0, _LineWidth * _ScreenParams.y / 1080.0);

                half3 c = el < 0.0 ? Sand : (el < 0.115 ? SkyLow : SkyHigh);
                if (el > 0.045 && el < 0.062) c = Band;
                float ink = 0;

                // clouds: flat outlined ellipses
                [unroll] for (int k = 0; k < 5; k++)
                {
                    float4 cl = Clouds[k];
                    float da = WrapAngle(az - cl.x) / cl.z, de = (el - cl.y) / cl.w;
                    float q = da * da + de * de;
                    if (q < 1.0)
                    {
                        c = Cloud;
                        float pxq = max(fwidth(q), 1e-6);
                        if ((1.0 - q) / pxq < lw) ink = 1;
                    }
                }

                // horizon line
                if (el < 0.0 && -el / pxEl < lw) ink = 1;

                // mesas, far ones first; two tiers each, a cap stripe on each tier
                [unroll] for (int m = 0; m < 12; m++)
                {
                    float4 me = Mesas[m];
                    float da = abs(WrapAngle(az - me.x));
                    half3 body = me.w > 1.5 ? MesaFar : (me.w > 0.5 ? MesaB : Mesa);
                    half3 cap = me.w > 1.5 ? MesaFar : MesaCap;
                    [unroll] for (int t = 0; t < 2; t++)
                    {
                        float hw = t == 0 ? me.y : me.y * 0.62;
                        float top = t == 0 ? me.z * 0.62 : me.z;
                        float bottom = t == 0 ? -0.004 : me.z * 0.62 - 0.002;
                        if (da < hw && el < top && el > bottom)
                        {
                            float capY = top - (top - max(bottom, 0.0)) * 0.22;
                            c = el > capY ? cap : body;
                            ink = 0;
                            float edgePx = min((top - el) / pxEl, (hw - da) / pxAz);
                            if (edgePx < lw) ink = 1;
                            if (me.w < 1.5 && abs(el - capY) / pxEl < lw * 0.5) ink = 1;
                        }
                    }
                }

                c = lerp(c, half3(0.114, 0.106, 0.125), ink);   // ink #1D1B20 (display value)
                #if !UNITY_COLORSPACE_GAMMA
                c = SRGBToLinear(c);
                #endif
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
