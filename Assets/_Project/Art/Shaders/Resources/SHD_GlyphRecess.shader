// Chapter 5 flow marks (MonumentGlyphs.Recess): a groove cut into the stone, drawn on a flat quad lying on the wall face.
// The quad covers the motif's bounds; each pixel inside the motif marches its view ray into a height field (0 = the wall
// face, _Depth = the groove floor, _InlayDepth = the top of a brass strip set in the groove) and shades what it hits:
//  - stone (the groove's floor and side walls) = the wall's own Boullee stone: the compiled shell's albedo rule
//    (linear key tint x texture / _TexMean, the textures, _TexMean and _Exposure copied from the wall's material, metric
//    UVs in the wall plane at the key's module) x the wall's own baked light at this mark (_FillDay / _FillNight, measured
//    at scene generation by Editor/GlyphFillBake for the day and night shells; _NightMix picks), shaded by the groove:
//    the lip's shadow (marched through the same height field) from the bake's main direction (above, in front), the side
//    walls by their facing, contact darkening near the walls and with depth; plus the wall's own real-time main light
//    term (_RealtimeSun, its fades and _WallSun, copied from the wall's material), with the lip's shadow;
//  - brass = metallic PBR (_Metallic, perceptual roughness _Roughness): the same baked light as diffuse, plus URP's
//    main light and additional lights (with the lip's shadow) and the reflection probe, like the chapter's other props;
//  - _Glow adds _GlowColor (unlit): on a brass strip all over; on stone only the groove floor (softer near the walls).
// Outside the motif the pixel is discarded (the real wall shows). No outline, no depth write, no collider.
// Hand-written HLSL for URP (no Shader Graph); in a Resources folder so builds include it without a scene reference.
Shader "NullSpace/SHD_GlyphRecess"
{
    Properties
    {
        _Shape ("Shape (0 rect, 1 crescent, 2 ring, 3 five-point star, 4 bracket)", Float) = 0
        _Half ("Rect half size (xy); ring: x = half the groove's width; bracket: half width, half box (yz), lower end x (w)", Vector) = (0.04, 0.22, 0, 0)
        _Radius ("Crescent radius", Float) = 0.3
        _Bite ("Crescent bite (x radius); star: inner / outer radius; bracket: side of its upright (1 / -1)", Float) = 0.48
        _Depth ("Groove depth", Float) = 0.025
        _Inlay ("Brass strip (0/1)", Float) = 0
        _InlayMargin ("Strip margin in the groove", Float) = 0.006
        _InlayDepth ("Strip top below the face", Float) = 0.005
        _BrassColor ("Brass colour", Color) = (0.30, 0.21, 0.11, 1)
        _Metallic ("Metallic", Range(0, 1)) = 0.9
        _Roughness ("Perceptual roughness", Range(0, 1)) = 0.35
        _GlowColor ("Glow colour", Color) = (1, 1, 1, 1)
        _Glow ("Glow", Range(0, 1)) = 0
        [NoScaleOffset] _Tex0 ("Stone texture (the wall material's)", 2D) = "white" {}
        _TexMean ("Linear mean of the textures (the wall material's)", Float) = 0.62
        _StoneTint ("Stone key tint (linear; a Vector so it is not converted again)", Vector) = (0.402, 0.381, 0.342, 1)
        _StoneUnlit ("Stone tint while not glowing (linear): the stone right behind the mark; = _StoneTint unless it has its own backing", Vector) = (0.402, 0.381, 0.342, 1)
        _Tile ("Metres per texture repeat (u along the wall, v up)", Vector) = (4.8, 2.4, 0, 0)
        _UAxis ("World direction of u", Vector) = (1, 0, 0, 0)
        _Exposure ("Exposure (the wall material's)", Float) = 1
        _FillDay ("Wall light per unit albedo, day shell (generation-time; linear, a Vector)", Vector) = (0.9, 0.88, 0.84, 1)
        _FillNight ("Wall light per unit albedo, night shell (generation-time; linear, a Vector)", Vector) = (0.07, 0.075, 0.095, 1)
        _NightMix ("Night shell showing", Float) = 0
        _RealtimeSun ("Real-time main light (the wall material's)", Float) = 0
        _WallSun ("Real-time main light on vertical stone (the wall material's)", Vector) = (1, 0, 0, 0)
        _PitFade ("Real-time light fades (the wall material's)", Vector) = (-10000, 1, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-10" "IgnoreProjector" = "True" }
        Pass
        {
            Name "GlyphRecess"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Tex0); SAMPLER(sampler_Tex0);

            CBUFFER_START(UnityPerMaterial)
                float _Shape;
                float4 _Half;
                float _Radius;
                float _Bite;
                float _Depth;
                float _Inlay;
                float _InlayMargin;
                float _InlayDepth;
                half4 _BrassColor;
                half _Metallic;
                half _Roughness;
                half4 _GlowColor;
                half _Glow;
                half _TexMean;
                half4 _StoneTint;
                half4 _StoneUnlit;
                float4 _Tile;
                float4 _UAxis;
                half _Exposure;
                half4 _FillDay;
                half4 _FillNight;
                half _NightMix;
                half _RealtimeSun;
                float4 _WallSun;
                float4 _PitFade;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
            };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.positionOS = i.positionOS.xyz;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            float SdBox(float2 p, float2 b)
            {
                float2 q = abs(p) - b;
                return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0);
            }

            // A five-point star of outer radius r, inner radius rf * r, a point up (Inigo Quilez's sdStar5).
            float SdStar5(float2 p, float r, float rf)
            {
                const float2 k1 = float2(0.809016994375, -0.587785252292);
                const float2 k2 = float2(-k1.x, k1.y);
                p.x = abs(p.x);
                p -= 2.0 * max(dot(k1, p), 0.0) * k1;
                p -= 2.0 * max(dot(k2, p), 0.0) * k2;
                p.x = abs(p.x);
                p.y -= r;
                float2 ba = rf * float2(-k1.y, k1.x) - float2(0, 1);
                float h = clamp(dot(p, ba) / dot(ba, ba), 0.0, r);
                return length(p - ba * h) * sign(p.y * ba.x - p.x * ba.y);
            }

            // Three grooves in one piece (open corners): along the top of the box, down its +x side, back along the
            // bottom as far as x = _Half.w. _Bite = -1 mirrors it.
            float SdBracket(float2 p)
            {
                p.x *= _Bite;
                float w = _Half.x;
                float2 b = _Half.yz;
                float top = SdBox(p - float2(w * 0.5, b.y), float2(b.x + w * 0.5, w));
                float side = SdBox(p - float2(b.x, 0.0), float2(w, b.y + w));
                float bottom = SdBox(p - float2(0.5 * (_Half.w + b.x + w), -b.y), float2(0.5 * (b.x + w - _Half.w), w));
                return min(top, min(side, bottom));
            }

            float SdShape(float2 p)
            {
                if (_Shape < 0.5) return SdBox(p, _Half.xy);
                if (_Shape > 3.5) return SdBracket(p);
                if (_Shape > 2.5) return SdStar5(p, _Radius, _Bite);
                if (_Shape > 1.5) return abs(length(p) - _Radius) - _Half.x;
                float outer = length(p) - _Radius;
                float bite = length(p - float2(_Bite * _Radius, 0.0)) - _Radius;
                return max(outer, -bite);
            }

            float SdInlay(float2 p) { return SdBox(p, max(_Half.xy - _InlayMargin, 0.001)); }
            bool OnInlay(float2 p) { return _Inlay > 0.5 && _Shape < 0.5 && SdInlay(p) < 0.0; }

            // Depth of the surface below the wall face at p (object z points into the wall).
            float H(float2 p)
            {
                if (SdShape(p) > 0.0) return 0.0;
                return OnInlay(p) ? _InlayDepth : _Depth;
            }

            float2 Grad(float2 p, bool inlay)
            {
                const float e = 0.0015;
                float2 g = inlay
                    ? float2(SdInlay(p + float2(e, 0)) - SdInlay(p - float2(e, 0)), SdInlay(p + float2(0, e)) - SdInlay(p - float2(0, e)))
                    : float2(SdShape(p + float2(e, 0)) - SdShape(p - float2(e, 0)), SdShape(p + float2(0, e)) - SdShape(p - float2(0, e)));
                return g / max(length(g), 1e-5);
            }

            // 1 = lit, 0 = in the lip's shadow, marching from p towards the light (object space, pointing at the light).
            half Shadow(float3 p, float3 l)
            {
                if (l.z >= -0.02) return 0.0h; // light from inside the wall / grazing
                float tMax = p.z / -l.z;
                [loop] for (int i = 1; i <= 16; i++)
                {
                    float3 q = p + l * (tMax * i / 16.0);
                    if (q.z > H(q.xy) + 2e-4) return 0.0h;
                }
                return 1.0h;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p0 = input.positionOS;
                if (SdShape(p0.xy) > 0.0) discard;

                float3 camOS = TransformWorldToObject(_WorldSpaceCameraPos);
                float3 d = normalize(p0 - camOS);
                if (d.z <= 0.01) discard; // seen from inside the wall
                p0.z = 0.0;

                // March to the first point under the surface, then bisect.
                float tMax = (_Depth + 1e-4) / d.z;
                float ta = 0.0, tb = tMax;
                [loop] for (int i = 1; i <= 40; i++)
                {
                    float t = tMax * i / 40.0;
                    float3 q = p0 + d * t;
                    if (q.z >= H(q.xy)) { tb = t; break; }
                    ta = t;
                }
                [unroll] for (int k = 0; k < 7; k++)
                {
                    float tm = 0.5 * (ta + tb);
                    float3 q = p0 + d * tm;
                    if (q.z >= H(q.xy)) tb = tm; else ta = tm;
                }
                float3 hit = p0 + d * tb;
                float hHit = H(hit.xy);
                bool wall = hit.z - hHit > 0.0015;
                bool brass = OnInlay(hit.xy) && (wall || hHit < _Depth - 1e-4);
                float3 nOS;
                if (!wall) nOS = float3(0, 0, -1);
                else if (brass) nOS = float3(Grad(hit.xy, true), 0);          // the strip's side faces out of the strip
                else nOS = float3(-Grad(hit.xy, false), 0);                    // the groove's wall faces into the groove

                float3 faceWS = normalize(TransformObjectToWorldDir(float3(0, 0, -1)));
                float3 nWS = normalize(TransformObjectToWorldDir(nOS));
                float3 posWS = TransformObjectToWorld(hit);
                float2 uv = input.positionCS.xy / _ScaledScreenParams.xy;
                float3 vWS = -normalize(TransformObjectToWorldDir(d));

                // URP lights. The main light is also shadowed by the groove's own lip (marched in the height field).
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(posWS));
                float3 mainOS = normalize(TransformWorldToObjectDir(mainLight.direction));
                half lip = Shadow(hit + nOS * 3e-4 + float3(0, 0, -1e-4), mainOS);
                half3 mainRadiance = mainLight.color * (mainLight.shadowAttenuation * mainLight.distanceAttenuation * lip);
                half3 ambient = SampleSH(nWS);
                half3 lamps = 0;
                half3 lampSpecDir = 0;
                half3 lampRadiance = 0;
                #if defined(_ADDITIONAL_LIGHTS)
                {
                    InputData inputData = (InputData)0;
                    inputData.positionWS = posWS;
                    inputData.normalWS = nWS;
                    inputData.normalizedScreenSpaceUV = uv;
                    half4 shadowMask = half4(1, 1, 1, 1);
                    uint pixelLightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light l = GetAdditionalLight(lightIndex, posWS, shadowMask);
                        half3 radiance = l.color * (l.distanceAttenuation * l.shadowAttenuation);
                        // the lip shades a lamp too (a coarse march: lamps are not the key here)
                        half lampLip = Shadow(hit + nOS * 3e-4 + float3(0, 0, -1e-4), normalize(TransformWorldToObjectDir(l.direction)));
                        lamps += radiance * saturate(dot(nWS, l.direction)) * lampLip;
                        lampSpecDir += dot(radiance * lampLip, half3(0.3h, 0.5h, 0.2h)) * l.direction;
                        lampRadiance += radiance * lampLip;
                    LIGHT_LOOP_END
                }
                #endif
                // contact darkening near the groove's walls and with depth (the sky / room sees less of the groove)
                half contact = saturate(-SdShape(hit.xy) / (_Depth * 1.6));
                half depthFrac = saturate(hit.z / max(_Depth, 1e-4));
                half ao = (wall ? lerp(0.9h, 0.6h, depthFrac) : lerp(0.6h, 0.92h, contact));
                half3 colour;
                // the wall's own (baked) light at this mark, measured at scene generation for its day / night shell
                half3 fill = lerp(_FillDay.rgb, _FillNight.rgb, _NightMix);
                // the bake's light comes mostly from above and from the room in front: the lip shades the groove from it
                float3 keyWS = normalize(float3(0, 1, 0) + faceWS * 0.5);
                half keyLip = Shadow(hit + nOS * 3e-4 + float3(0, 0, -1e-4), normalize(TransformWorldToObjectDir(keyWS)));
                half keyShade = wall
                    ? (0.35h + 0.65h * saturate(dot(nWS, keyWS)) / max(dot(faceWS, keyWS), 0.3h))
                    : 1.0h;
                half bakedShade = ao * keyShade * lerp(0.55h, 1.0h, keyLip);
                if (!brass)
                {
                    // the compiled wall takes no URP light (its light is the bake), so neither does its groove
                    float2 uvStone = float2(dot(posWS, _UAxis.xyz), posWS.y) / max(_Tile.xy, 1e-3);
                    // a mark on its own backing stone: that stone's tint while unlit, the wall key's once lit (so the lit
                    // mark is as bright as on the plain wall). Equal tints (every other mark): a + t (a - a) = a.
                    half3 stone = lerp(_StoneUnlit.rgb, _StoneTint.rgb, saturate(_Glow));
                    half3 albedo = stone * SAMPLE_TEXTURE2D(_Tex0, sampler_Tex0, uvStone).rgb / max(_TexMean, 1e-3h);
                    // + the wall's own real-time main light term (SHD_Boullee_Compiled: x _RealtimeSun, its pit / ceiling
                    // fades and the vertical-stone gain), shaded by the groove's lip
                    half sunFade = saturate(1.0 - (_PitFade.x - posWS.y) / max(_PitFade.y, 1e-3));
                    sunFade *= _PitFade.w > 0.5 ? saturate(1.0 - (posWS.y - _PitFade.z) / 0.5) : 1.0h;
                    sunFade *= lerp(1.0h, _WallSun.x, 1.0h - saturate(abs(nWS.y) * 2.0h));
                    half3 sun = mainRadiance * (_RealtimeSun * sunFade * saturate(dot(nWS, mainLight.direction)));
                    colour = albedo * (fill * bakedShade + sun) * _Exposure;
                    half glowArea = wall ? 0.04h : (0.12h + 0.33h * contact); // soft: strongest mid-floor, the stone still shows
                    colour += _GlowColor.rgb * (_Glow * glowArea);
                }
                else
                {
                    half rough = max(_Roughness, 0.05h);
                    half a = rough * rough;
                    half a2 = a * a;
                    half nv = saturate(dot(nWS, vWS));
                    half3 f0 = lerp(half3(0.04h, 0.04h, 0.04h), _BrassColor.rgb, _Metallic);
                    half3 fres = f0 + (max(1.0h - rough, f0) - f0) * pow(1.0h - nv, 5.0h);
                    // main light GGX
                    float3 hWS = normalize(mainLight.direction + vWS);
                    half nh = saturate(dot(nWS, hWS));
                    half dd = nh * nh * (a2 - 1.0h) + 1.0h;
                    half ggx = a2 / max(PI * dd * dd, 1e-4h);
                    half ndl = saturate(dot(nWS, mainLight.direction));
                    half3 spec = f0 * (ggx * 0.25h * ndl) * mainRadiance;
                    // lamps: one GGX lobe towards their weighted direction
                    half lampAmount = length(lampSpecDir);
                    if (lampAmount > 1e-4h)
                    {
                        float3 ld = lampSpecDir / lampAmount;
                        float3 hl = normalize(ld + vWS);
                        half nhl = saturate(dot(nWS, hl));
                        half dl = nhl * nhl * (a2 - 1.0h) + 1.0h;
                        spec += f0 * (a2 / max(PI * dl * dl, 1e-4h) * 0.25h * saturate(dot(nWS, ld))) * lampRadiance;
                    }
                    half3 env = GlossyEnvironmentReflection(reflect(-vWS, nWS), posWS, rough, ao, uv);
                    half3 diffuse = _BrassColor.rgb * (1.0h - _Metallic) * (fill * bakedShade + mainRadiance * ndl + lamps);
                    colour = (diffuse + spec + env * fres) * _Exposure + _GlowColor.rgb * _Glow;
                }
                return half4(colour, 1.0h);
            }
            ENDHLSL
        }
    }
}
