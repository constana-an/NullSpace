// Chapter 5 dome hall (c5-look3): the joint round the dome's last ring (Rendering/BoulleeDomeSeat). UV0 = (share of the
// circumference, across the band 0..1). Where u < _Arc the light is still in the joint: a bright line with a hotter
// head; elsewhere only a fine dark joint (the middle third of the band) is drawn. Opaque + clip.
// Hand-written HLSL (project rule: no Shader Graph).
Shader "NullSpace/SHD_Boullee_DomeSeam"
{
    Properties
    {
        [HDR] _Line ("Light in the joint (HDR)", Color) = (1.6, 1.75, 2.0, 1)
        _Joint ("Closed joint", Color) = (0.006, 0.006, 0.007, 1)
        _Arc ("Share of the circumference still lit", Range(0, 1)) = 0
        _Glow ("Gain (the day moment's dark grade)", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "BoulleeDomeSeam"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Line;
                half4 _Joint;
                float _Arc;
                float _Glow;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.uv = i.uv;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                bool lit = _Arc > 0.0 && i.uv.x < _Arc;
                float v = abs(i.uv.y * 2.0 - 1.0);
                clip((lit ? 1.0 : 0.34) - v);
                if (!lit) return half4(_Joint.rgb, 1);
                half head = (half)(_Arc < 0.999 ? exp(-(_Arc - i.uv.x) * 60.0) : 0.0);
                return half4(_Line.rgb * ((1.0h + 2.0h * head) * (half)(1.0 - 0.6 * v * v)) * _Glow, 1);
            }
            ENDHLSL
        }
    }
}
