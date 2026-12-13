// Chapter 5 compiled Boullee room (Boullee_v1: Tools/Blender/ch5/boullee/compile_boullee_room.py, Editor/BoulleeLevelStyle.cs).
// Vertex layout written by the Blender compiler (bgeom.py):
//   COLOR      tint, sRGB bytes (linearised here)
//   TEXCOORD0  texture coordinates in repeats
//   TEXCOORD1  light-map atlas (Light.exr: linear half-float irradiance from Cycles) | mode 4: red, green of the corner light
//   TEXCOORD2  x = texture id (0..6 = _Tex0.._Tex6, 7 = none), y = surface mode
//   TEXCOORD3  x = blue of the per-corner light (mode 4), y = finish (A4): 0 matte limestone, 1 polished dark stone,
//              2 honed.
// A4 surface model (Documentation/ArtBible/Ch5_A4_Blender_Lookdev_Rules.md §1): each texture's alpha is roughness
// (ashlar ~0.69-0.88, smooth 0.52-0.76, floors 0.42-0.72, dark 0.24-0.39); every stone is a dielectric (F0 0.035,
// polished 0.045) with roughness-aware Fresnel: the room's reflection probe at that roughness plus GGX specular of the
// real-time main light. Polished dark stone therefore reads glossy, limestone matte, floors in between.
// Modes: 0 baked = albedo x light map; 1 emissive = tint x _Emissive (star holes: HDR, bloom picks them up);
//        2 unlit = tint x _UnlitLight (the sky seen through the oculus); 4 vertex-lit = albedo x per-corner light.
// Albedo = tint x texture / _TexMean (the Blender textures are normalised to that linear mean, so the tint is the
// surface's average colour). Output is linear HDR x _Exposure: the level's Volume (ACES, bloom) tone-maps it together
// with the real-time gameplay objects. Rooms are baked; a shadow hall (manifest realtimeSun) also adds the scene's main
// light x its real-time shadows x _RealtimeSun: the mirror's reflected sun (Rendering/BoulleeMirrorLight), so the
// piers' real shadows on the banks continue the bridge the shadow surface draws. _RealtimeSun 0 = fully baked (every
// other room). The shell itself casts no shadow (no ShadowCaster pass). SRP Batcher compatible.
// C5M (2026-11-27) run-time rooms (_RtRoom 1: the scaling rooms and the rotatable cube, compile_dynamic_room.py): the
// light map / per-corner light hold ambient OCCLUSION, and the light is computed here in the renderer's OBJECT space
// from up to six lamps (_RtLampP = position, range; _RtLampC = colour x intensity, softness^2; _RtLampD = direction,
// spot mix; all in object units, BoulleeLevelStyle.ConfigureRealtimeLamps), so it scales / turns with the shell; plus
// an ambient and a bounce from the room's current floor (world down). _RtRoom 0 (every baked room): unchanged.
// A5 (Ch5_A4_Review ① ③): _Tex5 Brick (lower pit walls); _Nrm* trim maps (normal + micro AO baked in Blender from the
// textures' height: 1-2 cm bevels and sunk joints without geometry), lit by a tangent frame from screen derivatives;
// finish 3 = pit stone (rough >= 0.9, no probe reflection: no wet look); below walkway - 1 m (_PitFade.x - 1) the
// surface darkens to _PitDark.x over _PitDark.y metres.
Shader "NullSpace/SHD_Boullee_Compiled"
{
    Properties
    {
        [NoScaleOffset] _Light ("Light map (linear HDR)", 2D) = "white" {}
        [NoScaleOffset] _Tex0 ("Ashlar", 2D) = "white" {}
        [NoScaleOffset] _Tex1 ("Smooth", 2D) = "white" {}
        [NoScaleOffset] _Tex2 ("Hall floor", 2D) = "white" {}
        [NoScaleOffset] _Tex3 ("Slab", 2D) = "white" {}
        [NoScaleOffset] _Tex4 ("Dark stone", 2D) = "white" {}
        [NoScaleOffset] _Tex5 ("Brick (lower pit walls, A5)", 2D) = "white" {}
        [NoScaleOffset] _Tex6 ("Books (C5M W2 library: the colour is the texture's own)", 2D) = "white" {}
        [NoScaleOffset] _Nrm0 ("Ashlar trim (RG normal, B AO; linear)", 2D) = "bump" {}
        [NoScaleOffset] _Nrm1 ("Smooth trim", 2D) = "bump" {}
        [NoScaleOffset] _Nrm2 ("Hall floor trim", 2D) = "bump" {}
        [NoScaleOffset] _Nrm3 ("Slab trim", 2D) = "bump" {}
        [NoScaleOffset] _Nrm5 ("Brick trim", 2D) = "bump" {}
        [NoScaleOffset] _Nrm6 ("Books trim", 2D) = "bump" {}
        [HideInInspector] _SouthWalk ("H1: half span, island edge, south wall, walk height", Vector) = (0,0,0,0)
        [HideInInspector] _SouthDoors ("H1: S and D centre, half width, height", Vector) = (0,0,0,0)
        _BevelLight ("Bevel catch-light from the trim normal", Range(0, 2)) = 0.55
        _NormalStrength ("Trim normal strength", Range(0, 2)) = 1
        _PitDark ("Pit: value at depth (x), metres to reach it (y), below walkway - 1 m", Vector) = (0.45, 7, 0, 0)
        _PitBands ("Pit stone: top value (A11: the top courses darkened to x, not lifted), top band depth (m), dark from (m), bottom value", Vector) = (0.5, 3.0, 11, 0.05)
        _PitFloor ("A14 pit: floor gain (x, replaces the bottom band for up-facing stone), haze at the bottom (y), haze from depth (z, m), pit depth (w, m); 0 = off", Vector) = (0, 0, 0, 0)
        _PitHaze ("A14 pit: colour the depths fade into (linear, before exposure)", Color) = (0, 0, 0, 0)
        _WallSun ("A14: real-time main light on vertical stone (x, 1 = as floors)", Vector) = (1, 0, 0, 0)
        _Polish ("Polished stone reflection", Range(0, 2)) = 1
        _PolishRoughness ("Polished stone roughness floor", Range(0, 1)) = 0.12
        _PitFade ("Real-time light fade below y (x = world y, y = metres); A13: none above z when w > 0", Vector) = (-10000, 1, 0, 0)
        _TexMean ("Linear mean of the textures", Float) = 0.62
        _Exposure ("Exposure", Range(0.1, 8)) = 1
        _Emissive ("Emissive multiplier (mode 1)", Range(0, 100)) = 24
        _UnlitLight ("Light for unlit surfaces (mode 2)", Range(0, 8)) = 1.5
        _SkyYieldsToMoon ("A11: the oculus sky disc (mode 2) gives way to the open sky while the moon is up (dome hall)", Float) = 0
        _RealtimeSun ("Real-time main light (shadow halls)", Range(0, 4)) = 0
        _EnvFloor ("Probe reflection floor in the dark (A6 night: 0.04)", Range(0, 1)) = 0.25
        _RtRoom ("C5M run-time room: light map = AO, lit by the lamps below in object space", Float) = 0
        _RtLampCount ("C5M run-time lamps used", Float) = 0
        _RtAmbient ("C5M run-time ambient (linear rgb)", Vector) = (0, 0, 0, 0)
        _RtBounce ("C5M run-time bounce from the current floor (linear rgb)", Vector) = (0, 0, 0, 0)
        _RtExtSun ("C5M look pass: run-time room's outside, direction to its sun (world)", Vector) = (0, 1, 0, 0)
        _RtExtSunC ("C5M look pass: outside sun radiance (linear rgb)", Vector) = (0, 0, 0, 0)
        _RtExtSky ("C5M look pass: outside sky (linear rgb)", Vector) = (0, 0, 0, 0)
        _RtLampP0 ("Lamp 0 position (object), range", Vector) = (0, 0, 0, 1)
        _RtLampC0 ("Lamp 0 colour x intensity, softness^2", Vector) = (0, 0, 0, 0)
        _RtLampD0 ("Lamp 0 direction (object), spot", Vector) = (0, -1, 0, 0)
        _RtLampP1 ("Lamp 1 position (object), range", Vector) = (0, 0, 0, 1)
        _RtLampC1 ("Lamp 1 colour x intensity, softness^2", Vector) = (0, 0, 0, 0)
        _RtLampD1 ("Lamp 1 direction (object), spot", Vector) = (0, -1, 0, 0)
        _RtLampP2 ("Lamp 2 position (object), range", Vector) = (0, 0, 0, 1)
        _RtLampC2 ("Lamp 2 colour x intensity, softness^2", Vector) = (0, 0, 0, 0)
        _RtLampD2 ("Lamp 2 direction (object), spot", Vector) = (0, -1, 0, 0)
        _RtLampP3 ("Lamp 3 position (object), range", Vector) = (0, 0, 0, 1)
        _RtLampC3 ("Lamp 3 colour x intensity, softness^2", Vector) = (0, 0, 0, 0)
        _RtLampD3 ("Lamp 3 direction (object), spot", Vector) = (0, -1, 0, 0)
        _RtLampP4 ("Lamp 4 position (object), range", Vector) = (0, 0, 0, 1)
        _RtLampC4 ("Lamp 4 colour x intensity, softness^2", Vector) = (0, 0, 0, 0)
        _RtLampD4 ("Lamp 4 direction (object), spot", Vector) = (0, -1, 0, 0)
        _RtLampP5 ("Lamp 5 position (object), range", Vector) = (0, 0, 0, 1)
        _RtLampC5 ("Lamp 5 colour x intensity, softness^2", Vector) = (0, 0, 0, 0)
        _RtLampD5 ("Lamp 5 direction (object), spot", Vector) = (0, -1, 0, 0)
        _Coffer ("c5-look3 coffer depth: dome radius, coffer depth (object units), amount (0 = off)", Vector) = (0, 1, 0, 0)
        _CofferWell ("c5-look3: the coffers' backs (x albedo)", Color) = (1, 1, 1, 1)
        _CofferKey ("c5-look3: direction of the sun's coffer from the dome centre (object), cosine of the reach", Vector) = (0, 1, 0, 1)
        [HDR] _CofferGlint ("c5-look3: the light the coffers near it bounce", Color) = (0, 0, 0, 1)
        _RingClip ("C5M #58: dome ring throat clip radius (object units, per renderer while the dome is open; 0 = off)", Float) = 0
        _RingThroatO ("C5M #58: throat footprint centre (object), w = dome radius", Vector) = (0, 0, 0, 0)
        _RingThroatA ("C5M #58: throat axis a / half extent", Vector) = (0, 0, 0, 0)
        _RingThroatB ("C5M #58: throat axis b / half extent", Vector) = (0, 0, 0, 0)
        _RingThroatU ("C5M #58: throat direction (object; 0 = no throat)", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        // A8 (Ch5_A8_Plan P0) globals, set by Rendering/BoulleeDomeReveal while the dome is open or closing (all zero =
        // closed / every other room): the moon through the current opening (an analytic disc at height y, not a shadow
        // map: a fragment is moonlit when the ray to the moon crosses that height inside the disc), and the open sky's
        // cool ambient
        float4 _BoulleeDomeHole;    // world x, world z, y, radius
        float4 _BoulleeDomeMoon;    // direction to the moon (xyz), intensity
        float4 _BoulleeDomeMoonColour;
        float4 _BoulleeDomeSky;     // rgb = sky ambient (already x the open amount)
        // c5-look r3: the night ending's light (BoulleeNightFinale): the star map becomes the hall's lamp; a point light
        // (xyz, intensity) whose reach grows outward (x = radius reached, y = soft edge, z = the bright front's gain,
        // w = falloff k in 1 / (1 + k r^2))
        float4 _BoulleeFinale;
        float4 _BoulleeFinaleColour;
        float4 _BoulleeFinaleReach;
        float4 _BoulleeFinaleArc;   // x = the lit arc's top (sine of the elevation seen from the lamp), y = its soft edge, z = light left above it
        // A8 for C5M H1 (2026-11-27): emissive faces with TEXCOORD3.x > 0.5 (the dome_moat star holes / moon, written as
        // 1 + their reveal time in seconds into the star phase) light one by one: 0 = no reveal in the level (every
        // star on); otherwise the star clock + 2 (1 = before the stars, a huge value = the end state)
        float _BoulleeHoleClock;
        // C5M #57: the day look's dark phase (BoulleeDomeReveal): the star holes (TEXCOORD3.x > 0.5) glow x (1 + this) so
        // the small day holes read through the darkening grade and bloom (0 = off: every other moment / room)
        float _BoulleeHoleBoost;
        // c5-look3 (Rendering/BoulleeHallAccents): one analytic, unshadowed spot on the shell (H1 at night: the moon on
        // the north-west landing); colour.a = 0: off
        float4 _BoulleePoolPos;      // world
        float4 _BoulleePoolDir;      // direction the light travels, cosine of the outer angle
        float4 _BoulleePoolColour;   // received light, on
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half _TexMean;
            half _Exposure;
            half _Emissive;
            half _UnlitLight;
            half _SkyYieldsToMoon;
            half _RealtimeSun;
            half _EnvFloor;
            half _Polish;
            half _PolishRoughness;
            float4 _PitFade;
            float4 _SouthWalk, _SouthDoors;
            half _BevelLight;
            half _NormalStrength;
            float4 _PitDark;
            float4 _PitBands;
            float4 _PitFloor;
            half4 _PitHaze;
            float4 _WallSun;
            half _RtRoom;
            half _RtLampCount;
            float4 _RtAmbient;
            float4 _RtBounce;
            float4 _RtExtSun;
            float4 _RtExtSunC;
            float4 _RtExtSky;
            float4 _RtLampP0, _RtLampC0, _RtLampD0;
            float4 _RtLampP1, _RtLampC1, _RtLampD1;
            float4 _RtLampP2, _RtLampC2, _RtLampD2;
            float4 _RtLampP3, _RtLampC3, _RtLampD3;
            float4 _RtLampP4, _RtLampC4, _RtLampD4;
            float4 _RtLampP5, _RtLampC5, _RtLampD5;
            float4 _Coffer;
            half4 _CofferWell;
            float4 _CofferKey;
            half4 _CofferGlint;
            float _RingClip;
            float4 _RingThroatO, _RingThroatA, _RingThroatB, _RingThroatU;
        CBUFFER_END

        // C5M #58 (Rendering/BoulleeDomeReveal): while the dome is open, a ring renderer (pivot on the dome centre) drops
        // everything farther than _RingClip from its origin: the sun / moon coffer's throat, which would hang out of the
        // folded ring and cut through the open-sky shell. Object space, so the ring's fold scale does not matter.
        // The sun / moon coffer's throat (a square prism along the light through the opening) is dropped as a whole,
        // its collar between the dome and the clip radius too (a stray edge-on strip over the cornice otherwise).
        // C5M P4 (Playtest_Ch5_ExpertReview_v1, the thin dashed lines in the open day sky): the throat is sheared along the
        // sun, so its walls start a little INSIDE the dome's inner radius (the coffer frame's opening); those pieces
        // (r in [R - 0.5, R]) survived the clip and, with the ring folded flat, read as edge-on dashed slivers against the
        // open-sky shell. The throat footprint is now dropped from R - 0.5 m (only while the dome is open).
        void RingClip(float3 positionOS)
        {
            if (_RingClip <= 0.0) return;
            float r2 = dot(positionOS, positionOS);
            if (r2 > _RingClip * _RingClip) discard;
            if (dot(_RingThroatU.xyz, _RingThroatU.xyz) > 0.5)
            {
                float3 q = positionOS - _RingThroatO.xyz;
                float rr = _RingThroatO.w - 0.5;
                if (dot(positionOS, _RingThroatU.xyz) > 0.0 && r2 > rr * rr
                    && abs(dot(q, _RingThroatA.xyz)) <= 1.0 && abs(dot(q, _RingThroatB.xyz)) <= 1.0) discard;
            }
        }

        // C5M run-time room lamp (object space): colour x n.l / (d^2 + soft^2) x a smooth window to 0 at range, mixed
        // with a cosine lobe round the lamp's direction by its spot weight
        float3 RtLamp(float4 p, float4 c, float4 d, float3 pos, float3 n, float3 ng)
        {
            float3 L = p.xyz - pos;
            float d2 = max(dot(L, L), 1e-6);
            L *= rsqrt(d2);
            float ndl = saturate(min(dot(n, L), dot(ng, L) + 0.15));
            float w = saturate(1.0 - (d2 * d2) / (p.w * p.w * p.w * p.w));
            float lobe = lerp(1.0, saturate(dot(-L, d.xyz)) * 1.6, d.w);
            return c.rgb * (ndl * w * w * lobe / (d2 + c.w));
        }

        // A15 measurement only (BoulleePerfToggles -perfoff strip:<bits>, global, 0 in normal play): 1 = no probe
        // reflection, 2 = geometric normal (no trim normal), 4 = no real-time sun, 8 = flat albedo (no stone texture)
        float _BoulleePerfStrip;
        TEXTURE2D(_Light); SAMPLER(sampler_Light);
        TEXTURE2D(_Tex0); SAMPLER(sampler_Tex0);
        TEXTURE2D(_Tex1);
        TEXTURE2D(_Tex2); SAMPLER(sampler_Tex2);
        TEXTURE2D(_Tex3);
        TEXTURE2D(_Tex4);
        TEXTURE2D(_Tex5);
        TEXTURE2D(_Tex6);
        TEXTURE2D(_Nrm0);
        TEXTURE2D(_Nrm1);
        TEXTURE2D(_Nrm2);
        TEXTURE2D(_Nrm3);
        TEXTURE2D(_Nrm5);
        TEXTURE2D(_Nrm6);
        ENDHLSL

        Pass
        {
            Name "BoulleeCompiledForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            // A10 (Ch5_A10_Plan P0.1): Forward+ reaches the room probes only through the cluster loop (unity_SpecCube0
            // is the sky there); the probes are filled at run time by Rendering/BoulleeProbeCapture
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                float2 uv0 : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
                float2 uv2 : TEXCOORD2;
                float2 uv3 : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uvTex : TEXCOORD0;      // z = blue of the corner light, w = finish
                float2 uvLight : TEXCOORD1;
                nointerpolation float2 id : TEXCOORD2;
                half3 tint : TEXCOORD3;
                float3 positionWS : TEXCOORD4;
                float3 normalWS : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uvTex = float4(input.uv0, input.uv3.x, input.uv3.y);
                o.uvLight = input.uv1;
                o.id = input.uv2;
                #if UNITY_COLORSPACE_GAMMA
                o.tint = input.color.rgb;
                #else
                o.tint = SRGBToLinear(input.color.rgb);
                #endif
                return o;
            }

            // rgb = stone value (sRGB-encoded, normalised to _TexMean), a = roughness (linear data, A4)
            half4 Texture(float id, float2 uv)
            {
                float2 gradX = ddx(uv), gradY = ddy(uv);
                half4 result = half4(_TexMean.xxx, 0.8h);
                [branch] if (id < 0.5) result = SAMPLE_TEXTURE2D_GRAD(_Tex0, sampler_Tex0, uv, gradX, gradY);
                else if (id < 1.5) result = SAMPLE_TEXTURE2D_GRAD(_Tex1, sampler_Tex0, uv, gradX, gradY);
                else if (id < 2.5) result = SAMPLE_TEXTURE2D_GRAD(_Tex2, sampler_Tex2, uv, gradX, gradY);   // clamped, not tiling
                else if (id < 3.5) result = SAMPLE_TEXTURE2D_GRAD(_Tex3, sampler_Tex0, uv, gradX, gradY);
                else if (id < 4.5) result = SAMPLE_TEXTURE2D_GRAD(_Tex4, sampler_Tex0, uv, gradX, gradY);
                else if (id < 5.5) result = SAMPLE_TEXTURE2D_GRAD(_Tex5, sampler_Tex0, uv, gradX, gradY);
                else if (id < 6.5) result = SAMPLE_TEXTURE2D_GRAD(_Tex6, sampler_Tex0, uv, gradX, gradY);
                return result;
            }

            // A5 trim map (gen_textures.py TRIM): rg = tangent-space normal (OpenGL), b = micro AO; flat for dark stone
            half4 Trim(float id, float2 uv)
            {
                float2 gradX = ddx(uv), gradY = ddy(uv);
                half4 result = half4(0.5h, 0.5h, 1.0h, 1.0h);
                [branch] if (id < 0.5) result = SAMPLE_TEXTURE2D_GRAD(_Nrm0, sampler_Tex0, uv, gradX, gradY);
                else if (id < 1.5) result = SAMPLE_TEXTURE2D_GRAD(_Nrm1, sampler_Tex0, uv, gradX, gradY);
                else if (id < 2.5) result = SAMPLE_TEXTURE2D_GRAD(_Nrm2, sampler_Tex2, uv, gradX, gradY);
                else if (id < 3.5) result = SAMPLE_TEXTURE2D_GRAD(_Nrm3, sampler_Tex0, uv, gradX, gradY);
                else if (id > 4.5 && id < 5.5) result = SAMPLE_TEXTURE2D_GRAD(_Nrm5, sampler_Tex0, uv, gradX, gradY);
                else if (id > 5.5 && id < 6.5) result = SAMPLE_TEXTURE2D_GRAD(_Nrm6, sampler_Tex0, uv, gradX, gradY);
                return result;
            }

            // the trim normal in world space: tangent frame from screen derivatives of position and texture coordinates
            // (the compiled shell has no tangents; per-face UV directions and mirrored faces come out right)
            float3 TrimNormal(float3 n, float3 p, float2 uv, half2 rg)
            {
                float3 dp1 = ddx(p), dp2 = ddy(p);
                float2 du1 = ddx(uv), du2 = ddy(uv);
                float3 dp2perp = cross(dp2, n), dp1perp = cross(n, dp1);
                float3 t = dp2perp * du1.x + dp1perp * du2.x;
                float3 b = dp2perp * du1.y + dp1perp * du2.y;
                float inv = rsqrt(max(max(dot(t, t), dot(b, b)), 1e-20));
                float2 xy = (rg * 2.0 - 1.0) * _NormalStrength;
                float z = sqrt(saturate(1.0 - dot(xy, xy)));
                return normalize(t * inv * xy.x + b * inv * xy.y + n * z);
            }

            // GGX / Smith (height-correlated, approximated) specular for the real-time main light
            half GGXSpec(half3 n, half3 v, half3 l, half rough)
            {
                half3 h = SafeNormalize(v + l);
                half a = max(rough * rough, 0.002h);
                half a2 = a * a;
                half nh = saturate(dot(n, h)), nv = saturate(dot(n, v)) + 1e-4h, nl = saturate(dot(n, l));
                half d = nh * nh * (a2 - 1.0h) + 1.0h;
                half D = a2 / (PI * d * d + 1e-5h);
                half Vis = 0.5h / (nl * (nv * (1.0h - a) + a) + nv * (nl * (1.0h - a) + a) + 1e-5h);
                return D * Vis * nl;
            }

            // Night H1. Rake the edges of the existing paving and door rebates. The trim AO still
            // darkens the recessed joints. Do not cast light over the void or onto puzzle surfaces.
            half3 SouthBounce(float3 p, half3 normal)
            {
                float h = p.y - _SouthWalk.w;
                float z = p.z - _SouthWalk.z;
                float door = min(abs(p.x - _SouthDoors.x), abs(p.x - _SouthDoors.y));
                half3 bounce = 0;
                if (abs(h) < 0.04 && p.z <= _SouthWalk.y && normal.y > 0.8h)
                {
                    float x = abs(p.x - _SouthDoors.x);
                    half edge = 1.0h - smoothstep(0.025, 0.42, abs(x - _SouthWalk.x));
                    half joint = 1.0h - smoothstep(0.0, 0.23, min(x, abs(frac(p.z * 0.5 + 0.5) - 0.5) * 2.0));
                    half path = 1.0h - smoothstep(_SouthWalk.x, _SouthWalk.x + 0.12, x);
                    half sill = (1.0h - smoothstep(0.2, 3.6, z)) * (1.0h - smoothstep(0.0, 1.7, door));
                    bounce = half3(0.48h, 0.65h, 1.0h) * (0.105h * edge + 0.045h * joint * path)
                           + half3(0.07h, 0.045h, 0.02h) * sill;
                }
                else if (abs(z) < 0.65 && h >= 0.0 && h < _SouthDoors.w + 0.6)
                {
                    float frame = max(door - _SouthDoors.z, h - _SouthDoors.w);
                    half rim = 1.0h - smoothstep(0.04, 0.42, abs(frame));
                    bounce = half3(0.105h, 0.082h, 0.05h) * rim;
                }
                return bounce;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                [branch] if (_RingClip > 0.0) RingClip(TransformWorldToObject(input.positionWS));
                float mode = input.id.y;
                [branch] if (mode > 0.5 && mode < 1.5)
                {
                    half lit = 1.0h;
                    if (input.uvTex.z > 0.5 && _BoulleeHoleClock > 0.5)
                        lit = (half)saturate((_BoulleeHoleClock - 2.0 - (input.uvTex.z - 1.0)) / 0.3);
                    if (input.uvTex.z > 0.5) lit *= (half)(1.0 + _BoulleeHoleBoost);
                    return half4(input.tint * (_Emissive * lit), 1);
                }
                [branch] if (mode > 1.5 && mode < 2.5)
                {
                    // A11 (Ch5_A11_Plan P3.7): while the dome is open the oculus disc (opaque, at 36 m) hid the moon's
                    // glow and the Milky Way drawn at infinity behind it as a dark disc; the open sky shows the same stars
                    if (_SkyYieldsToMoon > 0.5 && _BoulleeDomeMoon.w > 0.002) discard;
                    // C5M look pass (W3): the sky in a turning room's slit is dim until the slit faces the light outside
                    // (_RtExtSun, fixed in the world); the bright line round its outer edge is a plain unlit key
                    half facing = 1.0h;
                    if (_RtRoom > 0.5 && input.uvTex.w > 4.5)
                        facing = lerp(0.16h, 1.0h, (half)smoothstep(0.60, 0.78, dot(-normalize(input.normalWS), normalize(_RtExtSun.xyz))));
                    return half4(input.tint * (_UnlitLight * facing), 1);
                }
                uint strip = (uint)_BoulleePerfStrip;
                half4 tex = (strip & 8u) ? half4(_TexMean.xxx, 0.7h) : Texture(input.id.x, input.uvTex.xy);
                half3 albedo = input.tint * tex.rgb / _TexMean;
                half rough = tex.a;
                float finish = input.uvTex.w;
                bool polished = finish > 0.5 && finish < 1.5;
                bool pit = finish > 2.5 && finish < 3.5;                                   // A5: rough, no reflection
                bool outside = finish > 3.5 && finish < 4.5;
                bool slit = finish > 4.5;                                                  // C5M look pass: W3's slit reveals
                //                                              // C5M look pass: a run-time room's outside
                if (polished) rough = min(rough, _PolishRoughness + tex.a * 0.5h);
                else if (pit) rough = max(rough, 0.9h);
                else if (finish > 1.5) rough *= 0.85h;                                    // honed
                half f0 = polished ? 0.045h : 0.035h;                                      // dielectric stone
                half3 light = mode > 3.5 ? half3(input.uvLight, input.uvTex.z)
                                         : SAMPLE_TEXTURE2D(_Light, sampler_Light, input.uvLight).rgb;
                // pit stone: the baked light down there is many warm bounces deep and comes out orange; keep a third of
                // its colour so the pit reads as neutral dark stone (#2A2622-ish), not brown water
                // A7 (P3.3): fully neutral, with a faint cool cast (the sky far above), not warm-brown
                if (pit) light = dot(light, half3(0.3h, 0.5h, 0.2h)) * half3(0.92h, 0.97h, 1.06h);
                float3 ng = normalize(input.normalWS);
                half4 trim = Trim(input.id.x, input.uvTex.xy);
                float3 n = (strip & 2u) ? ng : TrimNormal(ng, input.positionWS, input.uvTex.xy, trim.rg);
                [branch] if (_RtRoom > 0.5)
                {
                    // C5M run-time room: the "light" baked is ambient occlusion; the lamps move with the renderer
                    half ao = saturate(dot(light, half3(0.3333h, 0.3333h, 0.3334h)));
                    float4x4 w2o = GetWorldToObjectMatrix();
                    float3 po = mul(w2o, float4(input.positionWS, 1.0)).xyz;
                    float3 no = normalize(mul((float3x3)w2o, n));
                    float3 ngo = normalize(mul((float3x3)w2o, ng));
                    float3 lit = _RtAmbient.rgb + _RtBounce.rgb * saturate(0.5 - 0.5 * ng.y);
                    int count = (int)_RtLampCount;
                    if (count > 0) lit += RtLamp(_RtLampP0, _RtLampC0, _RtLampD0, po, no, ngo);
                    if (count > 1) lit += RtLamp(_RtLampP1, _RtLampC1, _RtLampD1, po, no, ngo);
                    if (count > 2) lit += RtLamp(_RtLampP2, _RtLampC2, _RtLampD2, po, no, ngo);
                    if (count > 3) lit += RtLamp(_RtLampP3, _RtLampC3, _RtLampD3, po, no, ngo);
                    if (count > 4) lit += RtLamp(_RtLampP4, _RtLampC4, _RtLampD4, po, no, ngo);
                    if (count > 5) lit += RtLamp(_RtLampP5, _RtLampC5, _RtLampD5, po, no, ngo);
                    // C5M look pass: the pavilion's outside takes its own sun and sky (the room's lamps are inside)
                    if (outside)
                    {
                        float3 Ls = normalize(_RtExtSun.xyz);
                        float sdl = saturate(min(dot(n, Ls), dot(ng, Ls) + 0.15));
                        lit = _RtExtSky.rgb * (0.62 + 0.38 * saturate(ng.y)) + _RtExtSunC.rgb * sdl;
                    }
                    // the slit's reveals also take the light outside, which stays put while the room (and its edge) turns
                    if (slit) lit += _RtExtSunC.rgb * saturate(dot(ng, normalize(_RtExtSun.xyz)));
                    light = (half3)(lit * ao);
                }
                // baked light has no direction: the bevel catches light as if from above (oculus / skylight / lamp),
                // so the top arris of a block brightens and the bottom one darkens (review ③: bevel highlights);
                // micro AO darkens the joints a little
                // A7 (Ch5_A7_Plan P3.1): the catch-light is capped low (+8 %): a 1.5 cm lit arris is sub-pixel at a few
                // metres and A5's +45 % made every joint read as a LIGHT line; the joint (micro AO, darker texture) wins
                half bevel = clamp(1.0h + _BevelLight * dot(n - ng, float3(0, 1, 0)), 0.55h, 1.08h);
                albedo *= trim.b * bevel;
                float3 v = normalize(_WorldSpaceCameraPos - input.positionWS);
                // A7 (P3.1): reflections and the real-time light use the GEOMETRIC normal for their strength; the trim
                // normal may only darken. A joint's tilted bevel normal caught the probe at grazing Fresnel and the
                // mirror's sun at a better angle than its face, so every joint read as a light line in the shadow hall
                half nv = saturate(dot(ng, v));
                // Filter the specular lobe where trim normals change faster than one pixel.
                // The probe and GGX sun use the same roughness. Broad stone faces are unchanged.
                float3 nx = ddx(n), ny = ddy(n);
                float slopeVariance = min(0.018, (dot(nx, nx) + dot(ny, ny)) * (1.0 / 12.0));
                float alpha = rough * rough;
                rough = (half)sqrt(sqrt(saturate(alpha * alpha + slopeVariance)));
                // Fresnel with roughness (rough stone barely brightens at grazing angles)
                half fres = f0 + (max(1.0h - rough, f0) - f0) * pow(1.0h - nv, 5.0h);
                half3 spec = 0;
                [branch] if (_RealtimeSun > 0.001 && !(strip & 4u))
                {
                    Light ml = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                    half ndl = saturate(min(dot(n, ml.direction), dot(ng, ml.direction)));
                    // the mirror's light reaches only the top of a deep pit: it fades out below the shadow surface
                    half depthFade = saturate(1.0 - (_PitFade.x - input.positionWS.y) / max(_PitFade.y, 1e-3));
                    // A13: the mirror sits below the hall's ceiling and its light only goes down: nothing above the
                    // ceiling height (the barrel vault; the shell casts no shadow, so its coffers caught the light)
                    half ceilFade = _PitFade.w > 0.5 ? saturate(1.0 - (input.positionWS.y - _PitFade.z) / 0.5) : 1.0h;
                    // A14 (Ch5_A14_Plan P0.2): the mirror's light on the walls / pilasters read as bright stripes that
                    // out-shouted the bridge seen from above; vertical stone takes less of it than the floors (the
                    // shadow bridge continues on the banks' floor, which keeps the full light)
                    half vert = 1.0h - saturate(abs(ng.y) * 2.0h);
                    half wallGain = lerp(1.0h, _WallSun.x, vert);
                    half3 radiance = ml.color * (ml.shadowAttenuation * _RealtimeSun * depthFade * ceilFade * wallGain);
                    light += radiance * ndl;
                    spec += radiance * GGXSpec(n, v, ml.direction, rough) * f0;
                }
                [branch] if (_BoulleeFinale.w > 1e-4)
                {
                    float3 d = _BoulleeFinale.xyz - input.positionWS;
                    float r = max(length(d), 1e-3);
                    half reach = (half)saturate((_BoulleeFinaleReach.x - r) / max(_BoulleeFinaleReach.y, 1e-3));
                    float q = (r - _BoulleeFinaleReach.x) / max(_BoulleeFinaleReach.y, 1e-3);
                    half front = (half)exp(-q * q);
                    half fall = (half)(1.0 / (1.0 + _BoulleeFinaleReach.w * r * r));
                    half ndl = (half)saturate(dot(ng, d / r) * 0.85 + 0.15);
                    // the lamp is near the sphere's centre, so distance alone lights the whole wall at once: the arc's top
                    // edge climbs from the horizon and stops below the crown, which keeps its dark and its stars
                    half arc = lerp(1.0h, (half)_BoulleeFinaleArc.z, (half)smoothstep(_BoulleeFinaleArc.x, _BoulleeFinaleArc.x + max(_BoulleeFinaleArc.y, 1e-3), -d.y / r));
                    light += _BoulleeFinaleColour.rgb * (_BoulleeFinale.w * fall * ndl * arc * (reach + front * _BoulleeFinaleReach.z));
                }
                [branch] if (_BoulleeDomeMoon.w > 1e-4)
                {
                    float3 L = _BoulleeDomeMoon.xyz;
                    float t = (_BoulleeDomeHole.z - input.positionWS.y) / max(L.y, 1e-3);
                    float2 hit = input.positionWS.xz + L.xz * t - _BoulleeDomeHole.xy;
                    half inside = t > 0.0 ? saturate((_BoulleeDomeHole.w - length(hit)) * 4.0 + 0.5) : 1.0h;
                    light += _BoulleeDomeMoonColour.rgb * (_BoulleeDomeMoon.w * inside * saturate(dot(ng, L)));
                    light += _BoulleeDomeSky.rgb * saturate(ng.y * 0.5 + 0.5);
                }
                // c5-look3: a coffered ring in the round (pivot = the dome centre, object space, so the closing does not
                // matter): the rib arrises stay pale, the steps fall off into a warm grey back; only the coffers near the
                // sun's opening bounce its light, on the faces turned toward it
                [branch] if (_Coffer.z > 0.0)
                {
                    float3 po = TransformWorldToObject(input.positionWS);
                    float rr = max(length(po), 1e-3);
                    half d = (half)saturate((rr - _Coffer.x) / _Coffer.y);
                    albedo *= lerp(half3(1.08h, 1.07h, 1.05h), _CofferWell.rgb, smoothstep(0.02h, 0.85h, d) * (half)_Coffer.z);
                    half near = (half)smoothstep(_CofferKey.w, lerp(_CofferKey.w, 1.0, 0.7), dot(po / rr, _CofferKey.xyz));
                    half facing = (half)saturate(dot(normalize(TransformWorldToObjectDir(ng)), normalize(_CofferKey.xyz * _Coffer.x - po)));
                    light += _CofferGlint.rgb * (near * facing * facing * step(0.02h, d) * (half)_Coffer.z);
                }
                [branch] if (_BoulleePoolColour.a > 0.5)
                {
                    float3 L = _BoulleePoolPos.xyz - input.positionWS;
                    L *= rsqrt(max(dot(L, L), 1e-4));
                    half cone = (half)smoothstep(_BoulleePoolDir.w, 1.0, dot(-L, _BoulleePoolDir.xyz));
                    cone *= cone;
                    light += _BoulleePoolColour.rgb * (cone * saturate(dot(ng, L) * 0.8 + 0.2));
                    // Night hall only. A cool bounce traces upward-facing treads and landings
                    // outside the moon pool. Preserve the dark crown, the pits and the star holes.
                    half tread = saturate(ng.y * 0.86h + 0.14h);
                    half dark = 1.0h - smoothstep(0.02h, 0.28h, dot(light, half3(0.3h, 0.5h, 0.2h)));
                    if (!pit)
                        light += _BoulleePoolColour.rgb * (0.068h * tread * dark * (1.0h - cone));
                }
                [branch] if (_SouthWalk.x > 0.0 && !pit)
                    light += SouthBounce(input.positionWS, ng);
                half3 c = albedo * light * (1.0h - fres);
                // probe reflection of the room for every stone, by its own roughness; the probe sees a baked room, so
                // it is scaled by this surface's own light (a sill in shadow does not mirror the sunlit hall)
                half lum = dot(light, half3(0.3h, 0.5h, 0.2h));
                half3 env = 0;
                [branch] if (!(strip & 1u))
                    env = GlossyEnvironmentReflection(reflect(-v, n), input.positionWS, rough, 1.0h, GetNormalizedScreenSpaceUV(input.positionCS));
                // A6 night rooms: _EnvFloor 0.04 (a dark wall must not mirror the probe's glow strips at 25 %)
                c += env * fres * saturate(_EnvFloor + lum) * (polished ? _Polish : 1.0h) * (pit ? 0.0h : 1.0h);
                c += spec;
                // A5 (review ①): everything below walkway - 1 m darkens with depth (cheap height darkening, not fog):
                // the pit floor reads deeper and farther than the bridge
                // A10 (Ch5_A10_Plan P0.2): the pit's own walls read in three bands: the top courses catch the light
                // from above (a lift that fades out over _PitBands.y m), the middle falls off, the bottom is near
                // black (x _PitBands.w from _PitBands.z m down); A5's single gradient left the whole wall one flat
                // dark brown and the floor far below a lit tile field (the "empty pool" read)
                float depth = _PitFade.x - input.positionWS.y;
                if (pit)
                {
                    // A11 (Ch5_A11_Plan P0.1): the bake lights the top courses under the far bank; seen steeply from
                    // above they were a pale strip at the bank's edge (a pool's rim). They are held at _PitBands.x of
                    // their light (no lift) and fall off from there
                    half top = saturate(1.0 - depth / max(_PitBands.y, 1e-3));
                    half bottom = _PitBands.w;
                    // A14 (Ch5_A14_Plan P0.1): the floor far below keeps more of its (faint, cool) baked light than the
                    // walls, so seen from above the pit has a bottom with an outline, not a black rectangle
                    if (_PitFloor.x > 0.0 && ng.y > 0.7) bottom = _PitFloor.x;
                    c *= lerp(1.0h, _PitBands.x, top) * lerp(1.0h, bottom, smoothstep(_PitBands.y * 0.6, _PitBands.z, depth));
                }
                else
                {
                    float below = depth - 1.0;
                    c *= lerp(1.0h, _PitDark.x, saturate(below / max(_PitDark.y, 1e-3)));
                }
                // A14: aerial perspective down the pit: stone fades into a dim cool haze with depth (the giant
                // pilasters recede into it instead of staying lit to the bottom); never brighter than the haze
                [branch] if (_PitFloor.y > 0.0 && depth > _PitFloor.z)
                {
                    half h = _PitFloor.y * smoothstep(_PitFloor.z, max(_PitFloor.w, _PitFloor.z + 1.0), depth);
                    c = lerp(c, _PitHaze.rgb, h);
                }
                return half4(c * _Exposure, 1);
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
            struct A { float4 positionOS : POSITION; };
            struct Vd { float4 positionCS : SV_POSITION; float3 os : TEXCOORD0; };
            Vd DepthVert(A i) { Vd o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.os = i.positionOS.xyz; return o; }
            half DepthFrag(Vd i) : SV_Target { RingClip(i.os); return 0; }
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
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Vd { float4 positionCS : SV_POSITION; float3 n : TEXCOORD0; float3 os : TEXCOORD1; };
            Vd DNVert(A i) { Vd o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.n = TransformObjectToWorldNormal(i.normalOS); o.os = i.positionOS.xyz; return o; }
            half4 DNFrag(Vd i) : SV_Target { RingClip(i.os); return half4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
}
