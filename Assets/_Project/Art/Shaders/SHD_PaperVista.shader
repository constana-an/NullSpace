// Paper-level vista, near / mid layer (Tools/Blender/hero/vista_compile.py Near.fbx): open cube rooms lit like the
// Cycles panorama they sit in front of: albedo (vertex colour, sRGB) x (sun with wrap + hemispheric sky), then the same
// camera-distance haze as the panorama (d0 / k / colour). Units match the Cycles bake (sun 9 W/m^2 -> 9/pi).
// Baked path (_Baked = 1, vista_compile.py NearLight.exr on UV0): light = baked + _AmbientAdd instead of the analytic
// sun / sky (the bake has the sun shadows inside the open cubes; the add lifts the backlit faces and the enclosed box
// rims that bake to 0).
// Hand-written HLSL for URP (project rule: no Shader Graph).
Shader "NullSpace/SHD_PaperVista"
{
    Properties
    {
        _SunRadiance ("Sun radiance (W/m^2 / pi)", Float) = 2.86
        _SunColor ("Sun colour", Color) = (1, 0.93, 0.87, 1)
        _SkyAmbient ("Sky ambient (zenith side)", Color) = (0.68, 0.74, 0.84, 1)
        _GroundAmbient ("Ambient (below)", Color) = (0.56, 0.6, 0.66, 1)
        _Wrap ("Wrap lighting", Range(0, 1)) = 0.25
        _HazeColor ("Haze colour", Color) = (0.761, 0.843, 0.949, 1)
        _HazeStart ("Haze start (m)", Float) = 15
        _HazeK ("Haze distance (m)", Float) = 430
        _Exposure ("Exposure", Float) = 1
        _LightMap ("Baked light (linear HDR, UV0)", 2D) = "white" {}
        _Baked ("Use baked light (0/1)", Float) = 0
        _AmbientAdd ("Baked path: added sky fill (linear)", Vector) = (0.30, 0.33, 0.38, 1)
        _PaperLut ("Display LUT (Blender AgX MHC)", 2D) = "white" {}
        _LutEV ("Exposure (EV, = Blender view exposure)", Float) = 0.25
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Name "PaperVista"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/_Project/Art/Shaders/PaperLut.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _SunRadiance;
                half4 _SunColor;
                half4 _SkyAmbient;
                half4 _GroundAmbient;
                half _Wrap;
                half4 _HazeColor;
                float _HazeStart;
                float _HazeK;
                half _Exposure;
                float _LutEV;
                float4 _LightMap_ST;
                float _Baked;
                half4 _AmbientAdd;
            CBUFFER_END
            TEXTURE2D(_LightMap); SAMPLER(sampler_LightMap);
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half3 albedo : TEXCOORD2;
                float2 uv : TEXCOORD3;
            };
            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.albedo = SRGBToLinear(i.color.rgb);
                o.uv = i.uv;
                return o;
            }
            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 n = normalize(i.normalWS) * (front ? 1 : -1);
                float3 l = _MainLightPosition.xyz;
                half ndl = saturate((dot(n, l) + _Wrap) / (1 + _Wrap));
                half3 amb = lerp(_GroundAmbient.rgb, _SkyAmbient.rgb, n.y * 0.5h + 0.5h);
                half3 c = i.albedo * (_SunColor.rgb * _SunRadiance * ndl + amb);
                if (_Baked > 0.5)
                    c = i.albedo * (SAMPLE_TEXTURE2D(_LightMap, sampler_LightMap, i.uv).rgb + _AmbientAdd.rgb);
                float d = distance(i.positionWS, GetCameraPositionWS());
                half f = 1 - exp(-max(d - _HazeStart, 0) / _HazeK);
                c = lerp(c, _HazeColor.rgb, f) * _Exposure;
                c = PaperLut(c, _LutEV);   // display transform (URP tonemapping is off)
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
