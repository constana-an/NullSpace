// SYS-22 recursive membrane: the film of a self-loop door (a floor hatch linked to the ceiling hatch above it) drawn as
// a shaft that goes on for ever. Not portal rendering: a fake depth, ray-cast per pixel against an endless square tube
// the size of the opening (interior-mapping style), with a door-frame ring every _Period metres, depth fog into Navy
// and a Peach light at the vanishing point.
//
// Works in world space, so it needs nothing from the mesh but its faces: the shaft runs away from the viewer behind
// whichever face of the (thin, axis-aligned) membrane box is being drawn, i.e. along −faceNormal. Its centre line goes
// through the renderer's origin (= the opening centre for both the greybox cube and the Art_v2 baked box); the tube's
// half width is _HalfSize (every door is a 2.2 m square, v1.1 Q3). The box's thin edge faces are drawn as flat ring
// colour. Unlit, opaque, both faces seen from their own side.
Shader "NullSpace/SHD_RecursiveShaft"
{
    Properties
    {
        _WallColor ("Shaft wall (lit)", Color) = (0.96, 0.94, 0.906, 1)
        _WallShade ("Shaft wall (shade)", Color) = (0.94, 0.71, 0.643, 1)
        _RingColor ("Door-frame ring", Color) = (0.125, 0.141, 0.227, 1)
        _StripColor ("Light strip between rings", Color) = (0.914, 0.627, 0.557, 1)
        _FogColor ("Depth fog", Color) = (0.125, 0.141, 0.227, 1)
        _GlowColor ("Vanishing-point light", Color) = (0.914, 0.627, 0.557, 1)
        _FilmColor ("Film tint (a = amount)", Color) = (0.94, 0.80, 0.74, 0.08)
        _EdgeColor ("Opening rim", Color) = (0.96, 0.94, 0.906, 1)
        _HalfSize ("Opening half size (m)", Float) = 1.1
        _Period ("Ring spacing (m)", Float) = 2.2
        _RingWidth ("Ring width (m)", Float) = 0.18
        _StripWidth ("Strip width (m)", Float) = 0.05
        _FogDistance ("Fog distance (m)", Float) = 9
        _GlowPower ("Vanishing-point tightness", Range(1, 128)) = 40
        _ScrollSpeed ("Ring drift (m/s, + = away)", Float) = 0.6
        _EdgeWidth ("Opening rim width (m)", Float) = 0.05
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _WallColor;
            half4 _WallShade;
            half4 _RingColor;
            half4 _StripColor;
            half4 _FogColor;
            half4 _GlowColor;
            half4 _FilmColor;
            half4 _EdgeColor;
            float _HalfSize;
            float _Period;
            float _RingWidth;
            float _StripWidth;
            float _FogDistance;
            float _GlowPower;
            float _ScrollSpeed;
            float _EdgeWidth;
        CBUFFER_END

        // Same per-renderer id as SHD_Stylized_Flat (outline normals alpha).
        half ObjectId()
        {
            float3 p = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
            p = frac(p * 0.1031 + 0.37);
            p += dot(p, p.yzx + 33.33);
            return frac((p.x + p.y) * p.z) * 0.9 + 0.05;
        }
        ENDHLSL

        Pass
        {
            Name "RecursiveShaft"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            // Distance (m) from x to the nearest multiple of period.
            float RingDistance(float x, float period)
            {
                float f = frac(x / period);
                return min(f, 1.0 - f) * period;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 centre = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
                float3 n = normalize(input.normalWS);
                float3 rel = input.positionWS - centre;

                // Thin edge faces of the film box (their normal lies in the opening plane): flat frame colour. Blended at
                // the end rather than returned early, so fwidth stays out of divergent flow.
                half edgeFace = step(0.2, abs(dot(rel, n)));

                // Opening basis: the two world axes across the face (rooms only turn in 90° steps).
                float3 an = abs(n);
                float3 U, W;
                if (an.y >= an.x && an.y >= an.z) { U = float3(1, 0, 0); W = float3(0, 0, 1); }
                else if (an.x >= an.z)            { U = float3(0, 0, 1); W = float3(0, 1, 0); }
                else                              { U = float3(1, 0, 0); W = float3(0, 1, 0); }

                float h = _HalfSize;
                float u0 = clamp(dot(rel, U), -h, h);
                float w0 = clamp(dot(rel, W), -h, h);
                float3 v = normalize(input.positionWS - _WorldSpaceCameraPos);
                float du = dot(v, U), dw = dot(v, W);
                float dd = max(dot(v, -n), 1e-4); // into the shaft

                // Ray from the film point to the tube's walls (u = ±h or w = ±h).
                float tu = abs(du) > 1e-5 ? (sign(du) * h - u0) / du : 1e6;
                float tw = abs(dw) > 1e-5 ? (sign(dw) * h - w0) / dw : 1e6;
                bool hitsU = tu < tw;
                float t = min(tu, tw);
                float depth = t * dd; // metres down the shaft

                // Four wall tones (two lit, two in shade) so the tube reads as a box section.
                half side = hitsU ? (du > 0 ? 0.0h : 0.55h) : (dw > 0 ? 0.25h : 0.8h);
                half3 col = lerp(_WallColor.rgb, _WallShade.rgb, side);

                // Door-frame rings (Navy) and a thin Peach light strip halfway between them, drifting away.
                float z = depth - _Time.y * _ScrollSpeed;
                float aa = max(fwidth(depth), 1e-4);
                half fade = saturate(1.0 - aa * 3.0 / max(_RingWidth, 1e-3)); // rings melt into fog before they alias
                half ring = (1.0h - smoothstep(_RingWidth * 0.5 - aa, _RingWidth * 0.5 + aa, RingDistance(z, _Period))) * fade;
                half strip = (1.0h - smoothstep(_StripWidth * 0.5 - aa, _StripWidth * 0.5 + aa,
                    RingDistance(z + _Period * 0.5, _Period))) * fade;
                col = lerp(col, _StripColor.rgb, strip);
                col = lerp(col, _RingColor.rgb, ring);

                // Depth fog into Navy, and the light at the far end along the shaft's axis.
                half fog = 1.0h - exp(-depth / max(_FogDistance, 0.1));
                col = lerp(col, _FogColor.rgb, fog);
                col = lerp(col, _GlowColor.rgb, pow(saturate(dd), _GlowPower) * fog);

                // The film itself: a faint tint and a rim at the opening's edge, so it reads as a membrane.
                col = lerp(col, _FilmColor.rgb, _FilmColor.a);
                half rim = step(h - _EdgeWidth, max(abs(u0), abs(w0)));
                col = lerp(col, _EdgeColor.rgb, rim);
                col = lerp(col, _RingColor.rgb, edgeFace);
                return half4(col, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 DepthVert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return TransformObjectToHClip(input.positionOS.xyz);
            }

            half DepthFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex NormalsVert
            #pragma fragment NormalsFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            Varyings NormalsVert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half4 NormalsFrag(Varyings input) : SV_Target
            {
                return half4(NormalizeNormalPerPixel(input.normalWS), ObjectId());
            }
            ENDHLSL
        }
    }
}
