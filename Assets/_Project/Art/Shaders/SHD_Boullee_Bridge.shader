// Chapter 5 Boullée look of the alignment-figure bridges (AnamorphBridge_<id>_Visual: the gameplay plank's unit cube,
// scaled width x 0.25 m x length; collider and shadow shape unchanged). Expert review B2 / P1 (Playtest_Ch5_ExpertReview_v1):
// a walkable bridge must read as a stone slab at a glance from the eye, by day and by night:
//   top        dressed stone (the banks' ashlar texture) with sunk joints every metre along and one down the middle
//   lip        the two long top arrises catch the light: a bright 4-6 cm edge (by night a moon-white lip)
//   thickness  the side faces darken toward the bottom, a dark shadow line under the lower arris, a near-black soffit
//   night      (_BoulleeNight, set by Rendering/BoulleeNightLight in the night rooms / at level night) the stone takes a
//              moon-white floor of light of its own, so the walkway is never a black crack in the dark
// _BaseColor is still written by Puzzles/AnamorphFigure (Navy; blink / reveal flash toward chalk / white): read here only
// as the flash amount (its departure from Navy), so the reveal feedback survives. Lit by the main light (with shadows),
// the room's SH ambient and the lamps. Hand-written HLSL (project rule: no Shader Graph).
// Round 3 (c5-look2-r3, BoulleeBridgeState.hlsl): this is the tread of a bridge in force; joined (_BridgeJoin, set per
// renderer by Rendering/BoulleeBridgeState) lights the seam where each end meets its bank and a short wash along it.
Shader "NullSpace/SHD_Boullee_Bridge"
{
    Properties
    {
        [NoScaleOffset] _Tex0 ("Stone (TEX_Boullee_Ashlar)", 2D) = "grey" {}
        _StoneColor ("Stone albedo (linear)", Color) = (0.56, 0.53, 0.48, 1)
        _TexMean ("Linear mean of the texture", Float) = 0.62
        _Tile ("Metres per texture repeat", Float) = 2.4
        _JointStep ("Joint spacing along the bridge (m)", Float) = 1.0
        _JointWidth ("Joint width (m)", Float) = 0.018
        _JointDark ("Joint value", Range(0, 1)) = 0.45
        _LipMetres ("Lit lip width (m)", Float) = 0.05
        _LipGain ("Lip brightness (x the top)", Float) = 1.9
        _SideTop ("Side face value at the top arris", Range(0, 1)) = 0.78
        _SideBottom ("Side face value at the bottom", Range(0, 1)) = 0.30
        _Soffit ("Soffit value", Range(0, 1)) = 0.10
        _Ambient ("Ambient (SH) multiplier", Range(0, 4)) = 1.4
        _Sun ("Main light multiplier", Range(0, 4)) = 1
        _Lamps ("Lamp share", Range(0, 1)) = 1
        _NightStone ("Night: moon-white light on the top (linear radiance, before exposure)", Color) = (0.26, 0.28, 0.34, 1)
        _NightLip ("Night: lip radiance", Color) = (0.55, 0.60, 0.72, 1)
        _NightEnds ("Night (C5M look pass): lit head length m, lit landing length m, middle level, landing cool share", Vector) = (0, 0, 1, 0)
        _NightLanding ("Night: the landing's cool light (linear radiance)", Color) = (0.20, 0.27, 0.42, 1)
        _FlashColor ("Reveal flash (chalk white, HDR)", Color) = (0.55, 0.85, 0.95, 1)
        _Exposure ("Exposure", Range(0.1, 8)) = 1.45
        _BaseColor ("Written by AnamorphFigure (flash amount only)", Color) = (0, 0, 0, 0)
        _BridgeJoin ("Round 3: joined light (Rendering/BoulleeBridgeState)", Range(0, 1)) = 0
        [HDR] _JoinColour ("Round 3: joined light colour (linear, before exposure)", Color) = (1.5, 1.15, 0.7, 1)
        _JoinSeam ("Round 3: the bank edge, metres in from each end (the plank's overhang / 2)", Float) = 0.3
        _JoinMetres ("Round 3: the wash along the tread (m)", Float) = 1.1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _StoneColor;
            half _TexMean;
            float _Tile;
            float _JointStep;
            float _JointWidth;
            half _JointDark;
            float _LipMetres;
            half _LipGain;
            half _SideTop;
            half _SideBottom;
            half _Soffit;
            half _Ambient;
            half _Sun;
            half _Lamps;
            half4 _NightStone;
            half4 _NightLip;
            float4 _NightEnds;
            half4 _NightLanding;
            half4 _FlashColor;
            half _Exposure;
            half4 _BaseColor;
            half _BridgeJoin;
            half4 _JoinColour;
            float _JoinSeam;
            float _JoinMetres;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "BoulleeBridgeForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "BoulleeBridgeState.hlsl"

            TEXTURE2D(_Tex0); SAMPLER(sampler_Tex0);
            float _BoulleeNight;       // global (Rendering/BoulleeNightLight)
            float _BoulleeCapturing;   // global (Rendering/BoulleeThroughViewRig): no sub-texel lines in a film capture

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
                float3 local : TEXCOORD2;             // object position in metres (x across, y up, z along)
                nointerpolation float3 size : TEXCOORD3;
                nointerpolation float3 normalOS : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                float3 size = float3(length(UNITY_MATRIX_M._m00_m10_m20), length(UNITY_MATRIX_M._m01_m11_m21), length(UNITY_MATRIX_M._m02_m12_m22));
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.local = input.positionOS.xyz * size;
                o.size = size;
                o.normalOS = input.normalOS;
                return o;
            }

            // 1 on a joint line of width w (metres) at multiples of step, softened by the pixel footprint
            half Joint(float x, float step, float w)
            {
                float d = abs(frac(x / step + 0.5) - 0.5) * step;
                float aa = max(fwidth(x), 1e-4);
                return (half)(1.0 - smoothstep(w * 0.5, w * 0.5 + aa, d));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 n = normalize(input.normalWS);
                float3 lp = input.local, hs = input.size * 0.5;
                float3 no = input.normalOS;
                half night = (half)saturate(_BoulleeNight);
                half lines = 1.0h - (half)saturate(_BoulleeCapturing);

                // face value (the slab's own form shading) and the texture coordinates on that face
                float2 uv;
                half form = 1.0h, lip = 0.0h, joint = 0.0h;
                bool top = no.y > 0.5;
                if (top)
                {
                    uv = lp.xz;
                    // sunk joints: across every metre (counted from the bridge's midpoint) and down the middle of a wide slab
                    joint = Joint(lp.z, _JointStep, _JointWidth);
                    if (input.size.x > 1.2) joint = max(joint, Joint(lp.x + _JointStep * 0.5, _JointStep, _JointWidth));
                    // the lit lip along both long arrises
                    float d = hs.x - abs(lp.x);
                    float lw = max(_LipMetres, fwidth(lp.x) * 1.5);
                    lip = (half)(1.0 - smoothstep(lw * 0.45, lw, d));
                }
                else if (no.y < -0.5)
                {
                    uv = lp.xz;
                    form = _Soffit;
                }
                else
                {
                    uv = abs(no.x) > 0.5 ? lp.zy : lp.xy;
                    float h01 = saturate((lp.y + hs.y) / max(input.size.y, 1e-3));
                    form = lerp(_SideBottom, _SideTop, (half)h01);
                    // the top arris (a thin bright line) and the dark shadow line under the lower arris
                    float aa = max(fwidth(lp.y), 1e-4);
                    half arris = (half)(1.0 - smoothstep(0.012, 0.012 + aa * 1.5, hs.y - lp.y));
                    half under = (half)(1.0 - smoothstep(0.02, 0.02 + aa * 1.5, lp.y + hs.y));
                    form = lerp(form, _SideTop * 1.6h, arris * lines);
                    form = lerp(form, _Soffit * 0.5h, under * lines);
                }

                half4 tex = SAMPLE_TEXTURE2D(_Tex0, sampler_Tex0, uv / _Tile);
                half value = lerp(1.0h, tex.r / _TexMean, 0.6h);
                half3 albedo = _StoneColor.rgb * value * lerp(1.0h, _JointDark, joint * lines);

                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half ndl = saturate(dot(n, sun.direction));
                half3 direct = sun.color * (sun.shadowAttenuation * sun.distanceAttenuation * ndl) * _Sun;
                half3 ambient = SampleSH(n) * _Ambient;
                half3 lamps = 0;
                #if defined(_ADDITIONAL_LIGHTS)
                {
                    InputData inputData = (InputData)0;
                    inputData.positionWS = input.positionWS;
                    inputData.normalWS = n;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                    half4 shadowMask = half4(1, 1, 1, 1);
                    uint pixelLightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light l = GetAdditionalLight(lightIndex, input.positionWS, shadowMask);
                        lamps += l.color * (l.distanceAttenuation * saturate(dot(n, l.direction) * 0.75h + 0.25h));
                    LIGHT_LOOP_END
                }
                #endif
                half3 light = ambient + direct + lamps * _Lamps;
                // C5M look pass (user 2026-11-29: "spend the light where you step off and where you land"): by night the
                // first _NightEnds.x metres from the bridge's start keep the full moon-white, the middle falls to
                // _NightEnds.z of it, the last _NightEnds.y metres take a small cool light of their own (_NightLanding)
                float along = lp.z + hs.z, toEnd = hs.z - lp.z;
                half head = _NightEnds.x > 0.0 ? (half)(1.0 - smoothstep(_NightEnds.x * 0.45, _NightEnds.x, along)) : 0.0h;
                half land = _NightEnds.y > 0.0 ? (half)(1.0 - smoothstep(_NightEnds.y * 0.45, _NightEnds.y, toEnd)) : 0.0h;
                half level = lerp((half)_NightEnds.z, 1.0h, max(head, land * (1.0h - (half)_NightEnds.w)));
                // night: the moon-white stone's own floor of light (the form shading still separates top, sides, soffit)
                half lum = max(dot(_StoneColor.rgb, half3(0.3h, 0.5h, 0.2h)), 1e-3h);
                light += (_NightStone.rgb * level + _NightLanding.rgb * (land * (half)_NightEnds.w)) / lum * night;
                half3 c = albedo * light * form;
                // the lip: the top's own stone, brighter; by night a moon-white edge of its own
                half3 lipC = c * _LipGain + _NightLip.rgb * night * lerp(0.35h, 1.0h, saturate(level));
                c = lerp(c, lipC, lip * lines);

                // reveal / blink feedback from AnamorphFigure's _BaseColor (Navy = none)
                half flash = (half)saturate((max(max(_BaseColor.r, _BaseColor.g), _BaseColor.b) - 0.06h) / 0.6h);
                c = lerp(c, _FlashColor.rgb, flash * 0.7h);
                // round 3, joined: the seam over each bank edge and a short wash onto the tread (top strongest, the
                // side faces a little so the slab's thickness shows the join too; never the soffit)
                if (_BridgeJoin > 0.001h && no.y > -0.5)
                {
                    float dEnd = min(along, toEnd) - _JoinSeam;
                    half g = BridgeJoinGlow(dEnd, _JoinMetres, _BridgeJoin) * (top ? 1.0h : 0.45h);
                    c += _JoinColour.rgb * g;
                }
                return half4(c * _Exposure, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 ShadowVert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                float3 lightDirectionWS = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                positionCS = ApplyShadowClamping(positionCS);
                return positionCS;
            }

            half4 ShadowFrag() : SV_Target { return 0; }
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
            struct A { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Vd { float4 positionCS : SV_POSITION; };
            Vd DepthVert(A i) { Vd o; UNITY_SETUP_INSTANCE_ID(i); o.positionCS = TransformObjectToHClip(i.positionOS.xyz); return o; }
            half DepthFrag(Vd i) : SV_Target { return 0; }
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
            #pragma vertex DNVert
            #pragma fragment DNFrag
            #pragma multi_compile_instancing
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Vd { float4 positionCS : SV_POSITION; float3 n : TEXCOORD0; };
            Vd DNVert(A i) { Vd o; UNITY_SETUP_INSTANCE_ID(i); o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.n = TransformObjectToWorldNormal(i.normalOS); return o; }
            half4 DNFrag(Vd i) : SV_Target { return half4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
}
