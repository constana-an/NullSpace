// Chapter 5 Boullée nameplate lettering (A4, Editor/BoulleeDoorStyle + Rendering/BoulleeLetters): gilt letters with a
// dark relief shadow on the polished plaque. Drawn on the nameplate's TextMesh lines (the gameplay text, unchanged:
// its vertex colour is ignored). Two passes over the same glyph mesh: SRPDefaultUnlit draws the relief (the glyphs
// pushed a few mm down-right and into the plaque, dark), UniversalForward the gilt face (a soft vertical sheen).
// Depth tested like SHD_WorldText. Hand-written HLSL (project rule: no Shader Graph).
Shader "NullSpace/SHD_Boullee_Letter"
{
    Properties
    {
        _MainTex ("Font Texture", 2D) = "white" {}
        _Gilt ("Gilt (HDR)", Color) = (1.05, 0.84, 0.50, 1)
        _Relief ("Relief shadow", Color) = (0.015, 0.013, 0.012, 0.85)
        _ReliefOffset ("Relief offset (m: right, down, in)", Vector) = (0.004, 0.004, 0.003, 0)
        _CutDepth ("A14 incised letters: metres of the cut's walls seen on the plaque (0 = A4 gilt + relief)", Float) = 0
        _CutFloor ("A14: the cut's floor (stone in its own shade)", Color) = (0.11, 0.105, 0.098, 1)
        _CutShadow ("A14: the cut's upper wall, in shadow", Color) = (0.025, 0.024, 0.022, 1)
        _CutLip ("A14: the cut's lower wall, catching the light from above", Color) = (0.42, 0.405, 0.38, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_MainTex);
        SAMPLER(sampler_MainTex);
        CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            half4 _Gilt;
            half4 _Relief;
            float4 _ReliefOffset;
            float _CutDepth;
            half4 _CutFloor;
            half4 _CutShadow;
            half4 _CutLip;
        CBUFFER_END
        struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
        struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 objectPos : TEXCOORD1; };
        ENDHLSL

        Pass
        {
            Name "Relief"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 right = normalize(unity_ObjectToWorld._m00_m10_m20);
                float3 up = normalize(unity_ObjectToWorld._m01_m11_m21);
                float3 fwd = normalize(unity_ObjectToWorld._m02_m12_m22);
                float3 ws = TransformObjectToWorld(input.positionOS.xyz) + right * _ReliefOffset.x - up * _ReliefOffset.y + fwd * _ReliefOffset.z;
                o.positionCS = TransformWorldToHClip(ws);
                o.uv = TRANSFORM_TEX(input.uv, _MainTex);
                o.objectPos = input.positionOS.xyz;
                return o;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                if (_CutDepth > 0.0) discard;     // A14: incised letters draw their walls inside the glyph (Gilt pass)
                half a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).a;
                return half4(_Relief.rgb, _Relief.a * a);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Gilt"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -2, -2
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = TRANSFORM_TEX(input.uv, _MainTex);
                o.objectPos = TransformObjectToWorld(input.positionOS.xyz);
                return o;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                half a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).a;
                [branch] if (_CutDepth > 0.0)
                {
                    // A14 (Ch5_A14_Plan P1.5): letters cut INTO the stone (V-cut lit from above): inside the glyph, the
                    // part near its top edge is the cut's upper wall in shadow, the part near its bottom edge the lower
                    // wall catching the light, the middle the cut's floor. "Near the edge" = the glyph sampled
                    // _CutDepth metres up / down the plaque: the font atlas's own orientation is found from the screen
                    // derivatives of the uv and of the position in the plaque's plane
                    float3 rightW = normalize(unity_ObjectToWorld._m00_m10_m20);
                    float3 upW = normalize(unity_ObjectToWorld._m01_m11_m21);
                    float2 pp = float2(dot(input.objectPos, rightW), dot(input.objectPos, upW));
                    float2 dpx = ddx(pp), dpy = ddy(pp);
                    float2 dux = ddx(input.uv), duy = ddy(input.uv);
                    float det = dpx.x * dpy.y - dpy.x * dpx.y;
                    // screen delta for one metre up the plaque, then the uv delta for it
                    float2 s = abs(det) > 1e-12 ? float2(-dpy.x, dpx.x) / det : float2(0, 0);
                    float2 uvUp = (dux * s.x + duy * s.y) * _CutDepth;
                    half aU = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv + uvUp).a;
                    half aD = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv - uvUp).a;
                    half topWall = saturate(a - aU), lowWall = saturate(a - aD);
                    half3 c = _CutFloor.rgb;
                    c = lerp(c, _CutShadow.rgb, saturate(topWall * 1.6h));
                    c = lerp(c, _CutLip.rgb, saturate(lowWall * 1.6h));
                    return half4(c, a);
                }
                // a soft sheen across the line (brighter towards the top, as if lit from the room's high light)
                half sheen = 0.82h + 0.30h * frac(input.objectPos.y * 6.0h);
                return half4(_Gilt.rgb * sheen, a);
            }
            ENDHLSL
        }
    }
}
