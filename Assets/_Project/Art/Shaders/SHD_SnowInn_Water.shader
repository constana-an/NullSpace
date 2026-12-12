// Chapter 6 hot-spring water (SnowInn_v1, Ch6 P2 §9 ③). Drawn on the pool's "_Mirror" pane (the greybox unit cube,
// flattened to 2 mm; only its top face draws). NullSpace.Rendering.PlanarMirror renders the room from the eye mirrored
// in the water plane into _ReflectionTex (a proper camera: x flipped back here, as SHD_School_Mirror), and
// SnowInnWaterPresenter feeds the gameplay state through a property block:
//   _Disturb  0 = calm mirror (WaterRules.IsCalm), 1 = rippling (inlet running / level moving); in between = dying down
//   _Level    depth of water above the pool bottom (m) - the same number the solid water and the float use
//   _Inlet    xz of the inlet's splash in pane-local metres, w = 1 while it pours
// The reflection is distorted by the ripple normal: calm = sharp enough to read a door frame through a window slit;
// rippling = broken into wobbling streaks (nothing readable), which is the rule the reflection discovery uses. Body:
// light passing down and back through `level / cos` metres of water (Beer-Lambert): a shallow pool shows its stone
// bottom, a full one only a dark teal depth. A thin frost / meniscus line where the water meets the pool walls (from
// the pane's own edge and from the depth buffer, so the float and the wainscot get it too). Premultiplied alpha.
Shader "NullSpace/SHD_SnowInn_Water"
{
    Properties
    {
        _ReflectionTex ("Reflection (set by PlanarMirror)", 2D) = "black" {}
        _ShallowColor ("Shallow water", Color) = (0.30, 0.56, 0.58, 1)
        _DeepColor ("Deep water", Color) = (0.07, 0.19, 0.23, 1)
        _Absorb ("Absorption per metre", Float) = 1.9
        _ReflectMin ("Reflectance looking straight down", Range(0, 1)) = 0.26
        _ReflectTint ("Reflection tint", Color) = (0.82, 0.93, 0.95, 1)
        _FallbackSky ("Without a reflection: up / horizon", Color) = (0.22, 0.2, 0.3, 1)
        _ChopGlare ("Broken-water glare control", Range(0, 1)) = 0
        _FrostColor ("Rim frost", Color) = (0.9, 0.93, 1.0, 1)
        _FrostWidth ("Rim frost width (m)", Float) = 0.035
        [HideInInspector] _ClueLook ("Dawn observation pocket", Vector) = (0, 0, 0, 0)
        _RippleScale ("Ripple distortion", Float) = 0.055
        _CalmReflect ("Reflectance floor when calm", Range(0, 1)) = 0.62
        [HideInInspector] _ReflectionOn ("Reflection valid", Float) = 0
        [HideInInspector] _Disturb ("Disturbance", Range(0, 1)) = 1
        [HideInInspector] _Level ("Depth (m)", Float) = 0.8
        [HideInInspector] _Inlet ("Inlet splash (xz local m, w on)", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-30" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "SnowInnWater"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_ReflectionTex);
            SAMPLER(sampler_ReflectionTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                float _Absorb;
                half _ReflectMin;
                half4 _ReflectTint;
                half4 _FallbackSky;
                half4 _FrostColor;
                float _FrostWidth;
                float _RippleScale;
                float4 _ClueLook;
                half _CalmReflect;
                float _ReflectionOn;
                float _Disturb;
                float _Level;
                float4 _Inlet;
                half _ChopGlare;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
                float3 normalOS : TEXCOORD2;
                float4 screen : TEXCOORD3;
                half fog : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.positionOS = input.positionOS.xyz;
                o.normalOS = input.normalOS;
                o.screen = ComputeScreenPos(p.positionCS);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            // slope (dh/dx, dh/dz) of one travelling wave A sin(k (d.p) - w t)
            float2 Wave(float2 p, float2 dir, float k, float w, float a, float t)
            {
                return dir * (a * k * cos(k * dot(dir, p) - w * t));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                if (input.normalOS.y < 0.5) discard;             // the pane's 2 mm sides and bottom never draw
                float3 scale = float3(length(GetObjectToWorldMatrix()._m00_m10_m20), 1,
                                      length(GetObjectToWorldMatrix()._m02_m12_m22));
                float2 p = input.positionOS.xz * scale.xz;     // pane-local metres from the pool centre
                float2 half_ = scale.xz * 0.5;
                float t = _Time.y;
                float disturb = saturate(_Disturb);

                // ---- surface slope: calm = a barely-there breathing; disturbed = choppy cross waves; inlet = rings
                float2 g = Wave(p, float2(0.8, 0.6), 1.7, 0.9, 0.0012, t) + Wave(p, float2(-0.5, 0.86), 2.3, 1.1, 0.0009, t);
                float chop = disturb * disturb;
                float brokenGlare = _ChopGlare * chop;
                g += chop * (Wave(p, float2(0.96, 0.28), 7.0, 4.1, 0.012, t) + Wave(p, float2(-0.6, 0.8), 9.5, 4.9, 0.009, t)
                           + Wave(p, float2(0.2, -0.98), 13.0, 6.3, 0.006, t) + Wave(p, float2(-0.9, -0.43), 21.0, 8.7, 0.003, t));
                if (_Inlet.w > 0.5)
                {
                    float2 d = p - _Inlet.xz;
                    float r = max(length(d), 1e-3);
                    float k = 11.0, fall = exp(-r * 0.55);
                    g += (d / r) * (0.02 * k * cos(k * r - 9.0 * t)) * fall;
                    g += (d / r) * (0.004 * 25.0 * cos(25.0 * r - 15.0 * t + 1.3)) * exp(-r * 1.4);
                }
                float3 n = normalize(float3(-g.x, 1, -g.y));
                float3 v = normalize(GetWorldSpaceViewDir(input.positionWS));
                float ndv = saturate(dot(n, v));
                float ndvFlat = saturate(v.y);

                // Integrate the narrow specular lobe over the pixel footprint. Keep its energy as
                // it broadens, and leave the still-water clue completely unchanged.
                float3 dx = ddx(n), dy = ddy(n);
                float variance = min(0.12, (dot(dx, dx) + dot(dy, dy)) * (1.0 / 12.0)) * chop;
                float sunFocus = rcp(1.0 + 400.0 * variance);
                float lampFocus = rcp(1.0 + 300.0 * variance);

                // ---- reflection: the mirrored camera's image at this pixel, pushed sideways by the slope
                float2 uv = input.screen.xy / input.screen.w;
                float2 offs = g * _RippleScale * (1.0 + 3.5 * chop) * (1.0 - 0.22 * brokenGlare) / max(ndvFlat * 2.0 + 0.3, 0.3);
                float2 ruv = float2(1.0 - uv.x, uv.y) + float2(-offs.x, offs.y);
                half3 refl = SAMPLE_TEXTURE2D(_ReflectionTex, sampler_ReflectionTex, saturate(ruv)).rgb;
                // Sample along the most stretched axis of the reflected image. Retain the torn
                // image of moving water without isolated, blinking amber pixels at grazing angles.
                float2 du = ddx(ruv), dv = ddy(ruv);
                float2 span = dot(du,du) > dot(dv,dv) ? du : dv;
                span = clamp(span * 0.4, -0.028, 0.028);
                [branch] if (chop > 0.0)
                {
                    float2 smear = float2(-offs.y, offs.x) * 0.85;
                    half3 streak = SAMPLE_TEXTURE2D(_ReflectionTex, sampler_ReflectionTex, saturate(ruv + smear + span)).rgb
                                 + SAMPLE_TEXTURE2D(_ReflectionTex, sampler_ReflectionTex, saturate(ruv - smear - span)).rgb;
                    refl = lerp(refl, (refl + streak) * (1.0h / 3.0h), chop);
                }
                float3 r = reflect(-v, n);
                half3 sky = lerp(_FallbackSky.rgb * 0.35, _FallbackSky.rgb, saturate(r.y * 2.0));
                // calm water is a mirror: the tint goes neutral and the reflectance gets a floor, so a door frame seen
                // through a window slit keeps its colour and contrast (review v1 §2.3); broken water keeps the teal glaze
                half calm = 1.0h - smoothstep(0.0h, 0.35h, disturb);
                half3 tint = lerp(_ReflectTint.rgb, half3(0.97h, 0.98h, 0.98h), calm);
                refl = lerp(sky, refl * tint, saturate(_ReflectionOn));
                half fres = _ReflectMin + (1.0h - _ReflectMin) * pow(1.0h - ndv, 3.0h);
                fres = lerp(fres, max(fres, _CalmReflect), calm);

                // ---- body: down to the bottom and back up through level / cos metres
                float path = max(_Level, 0.0) / max(ndvFlat, 0.18);
                half trans = exp(-_Absorb * path);
                Light main = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 amb = SampleSH(float3(0, 1, 0));
                half3 lightIn = amb * 1.4 + main.color * main.shadowAttenuation * 0.35;
                half3 spec = main.color * main.shadowAttenuation * pow(saturate(dot(n, SafeNormalize(main.direction + v))), 400.0 * sunFocus) * (2.0 * sunFocus);
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light l = GetAdditionalLight(lightIndex, input.positionWS);
                    half3 c = l.color * l.distanceAttenuation;
                    lightIn += c * 0.35;
                    // glints only where the surface moves (a calm pool's lamp is in the reflection already)
                    spec += c * pow(saturate(dot(n, SafeNormalize(l.direction + v))), 300.0 * lampFocus) * (0.3 + 2.5 * chop) * lampFocus;
                LIGHT_LOOP_END
                #endif
                half3 bodyCol = lerp(_DeepColor.rgb, _ShallowColor.rgb, trans) * lightIn;

                // ---- where the water meets the walls: rim frost from the pane edge, and from the depth buffer
                float edge = min(half_.x - abs(p.x), half_.y - abs(p.y));
                float sceneZ = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                // how far below the surface (vertically) the thing behind this pixel is; the pool bottom is _Level
                // down, a wall or the float's side rises to the surface: only those get the frost line
                float cosF = max(dot(-v, -UNITY_MATRIX_V[2].xyz), 0.2);
                float drop = max(sceneZ - input.screen.w, 0.0) / cosF * ndvFlat;
                float meet = min(edge, drop < _Level - 0.04 ? drop : 1e3);
                float2 rimCell = input.positionWS.xz * 41.0;
                float2 rimWidth = fwidth(rimCell);
                float rimDetail = 1.0 - smoothstep(0.2, 0.85, max(rimWidth.x, rimWidth.y));
                float jag = 1.0 + 0.5 * (Hash(floor(rimCell)) - 0.5) * rimDetail;
                float frost = 1.0 - smoothstep(0.0, _FrostWidth * jag, meet);
                float seam = (1.0 - smoothstep(_FrostWidth, _FrostWidth * 3.0, meet)) * (1.0 - frost);

                half one = 1.0h;
                // Keep the calm, clue-bearing reflection untouched. Suppress bright, broken amber peaks.
                half reflectLum = dot(refl, half3(0.2126h, 0.7152h, 0.0722h));
                // Only the pond overrides _ChopGlare. The indoor bath also needs a gentle
                // shoulder for its lamps, retaining their amber hue against the teal water.
                half glare = max(.36h, _ChopGlare) * (1.0h - calm) * smoothstep(0.16h, 0.75h, reflectLum);
                refl = lerp(refl, lerp(refl, reflectLum.xxx, 0.48h) * 0.57h, glare);
                float3 eyeFromSlit = GetCameraPositionWS() - _ClueLook.xyz;
                half clue = _ClueLook.w * calm * smoothstep(0.72, 0.92, v.x)
                    * (1.0 - smoothstep(0.45, 1.12, length(eyeFromSlit)));
                // Tone down only the neutral peak of bright reflections here; preserve the red frame's colour.
                half chromaRed = max(0.0h, refl.r - max(refl.g, refl.b));
                half neutralPeak = smoothstep(.46h, .94h, reflectLum) * (1.0h - smoothstep(.015h, .13h, chromaRed));
                refl *= 1.0h - .25h * clue * neutralPeak;
                half3 col = refl * fres + bodyCol * (one - trans) * (one - fres)
                    + spec * (1.0h - glare * 0.55h) * (1.0h - 0.84h * clue);
                half alpha = one - trans * (one - fres);
                col *= one - seam * 0.25;
                half3 frostCol = _FrostColor.rgb * (lightIn + 0.12);
                col = lerp(col, frostCol, frost * 0.85);
                alpha = lerp(alpha, one, frost * 0.85);
                col = MixFog(col, input.fog);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
