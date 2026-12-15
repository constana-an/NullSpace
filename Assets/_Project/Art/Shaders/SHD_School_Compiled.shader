// Chapter 4 compiled school room (School_v1: Tools/Blender/school/compile_school_room.py, Editor/SchoolLevelStyle.cs).
// Vertex layout written by the Blender compiler (sgeom.py):
//   COLOR      tint, sRGB bytes (FBX vertex colours are not converted by Unity: linearised here)
//   TEXCOORD0  metric texture coordinates (already divided by the texture's metres per repeat)
//   TEXCOORD1  light-map atlas (Light.exr: linear half-float irradiance from Cycles: sun, sky, room lamps, bounce)
//   TEXCOORD2  x = texture id (0..6 = _Tex0.._Tex6, 7 = none), y = surface mode
//   TEXCOORD3  x = blue of the per-vertex light (mode 4; its red and green are in TEXCOORD1)
// Modes: 0 baked = albedo x light map; 1 emissive = albedo x _Emissive (lamp tubes, EXIT boxes);
//        2 unlit = albedo x _UnlitLight (far exterior: its tint already carries a simple sun term);
//        3 sky = the dome's vertex colour + a warm glow toward the sun (no haze);
//        4 vertex-lit = albedo x light baked per vertex (fine parts: furniture, window bars, lamps, frames; their faces
//          are smaller than a light-map texel).
// Texture detail: albedo = lerp(texture average (lowest mip), texture, _Detail[id]) so plaster / paint mottling can be
// toned down without regenerating the textures. The dado paint (id 2) gets a small grazing-angle sheen (semi-gloss
// oil paint) scaled by its baked light. Distance haze (modes 0 and 2, beyond _HazeStart) pales the far field, warmer
// toward the sun.
// Albedo = texture x tint (both linear). The room is fully baked: no real-time light or shadow is read (contract §3),
// so the result is the same whichever rooms are culled. A filmic curve (Narkowicz ACES fit) maps the HDR result
// after _Exposure; real-time gameplay objects keep their own (untonemapped) look.
// Outdoor surfaces of a room (facade tile, texture id 3) are scaled by _FacadeLight = exterior exposure / the room's.
// Weathering (2026-11-19, exterior polish; all off at 0, so rooms keep their look unless set): _FacadeWeather darkens
// outdoor walls (facade tile in rooms, every vertical face of the exterior) with grime at the foot, a shadow line under
// each 4 m floor line and rain streaks running down from it; _GroundWeather breaks up the open ground (unlit far ground,
// track, grass: patches, mowing stripes, wear) and dapples the unlit tree crowns; _SkyLayers adds a deeper zenith, a
// brighter horizon band and thin high cirrus to the dome (never to the cumulus puffs). World-space value noise only.
// SRP Batcher compatible.
Shader "NullSpace/SHD_School_Compiled"
{
    Properties
    {
        [NoScaleOffset] _Light ("Light map (linear HDR)", 2D) = "white" {}
        [NoScaleOffset] _Tex0 ("Terrazzo", 2D) = "white" {}
        [NoScaleOffset] _Tex1 ("Plaster", 2D) = "white" {}
        [NoScaleOffset] _Tex2 ("Dado paint", 2D) = "white" {}
        [NoScaleOffset] _Tex3 ("Facade tile", 2D) = "white" {}
        [NoScaleOffset] _Tex4 ("Ceiling", 2D) = "white" {}
        [NoScaleOffset] _Tex5 ("Desk wood", 2D) = "white" {}
        [NoScaleOffset] _Tex6 ("Blackboard", 2D) = "white" {}
        _Exposure ("Exposure", Range(0.1, 8)) = 1.6
        [HideInInspector] _LTKeep ("Lecture shell", Float) = 0
        _ClipMin ("Hidden box min (world; keyword _CLIPBOX)", Vector) = (0, 0, 0, 0)
        _ClipMax ("Hidden box max (world; keyword _CLIPBOX)", Vector) = (0, 0, 0, 0)
        _Emissive ("Emissive multiplier (mode 1)", Range(0, 20)) = 4
        _UnlitLight ("Light for unlit surfaces (mode 2)", Range(0, 4)) = 1
        _Saturation ("Saturation after the curve", Range(0, 2)) = 1
        _FacadeLight ("Light scale of facade tile (texture id 3)", Range(0.05, 2)) = 1
        _Detail0 ("Texture detail ids 0-3", Vector) = (1, 0.35, 0.3, 1)
        _Detail1 ("Texture detail ids 4-6", Vector) = (0.5, 1, 1, 1)
        _Sheen ("Dado sheen", Range(0, 1)) = 0.35
        _SunDir ("Direction toward the sun (world)", Vector) = (-0.408, 0.816, -0.408, 0)
        _HazeColor ("Haze colour", Color) = (0.80, 0.84, 0.88, 1)
        _HazeSunColor ("Haze colour toward the sun", Color) = (1.0, 0.92, 0.80, 1)
        _HazeStart ("Haze start (m)", Float) = 40
        _HazeDistance ("Haze distance (m)", Float) = 260
        _FacadeWeather ("Facade grime / rain streaks", Range(0, 1)) = 0
        _GroundWeather ("Ground patches / tree dapple", Range(0, 1)) = 0
        _SkyLayers ("Sky gradient / cirrus", Range(0, 1)) = 0
        _GroundY ("Ground level (m)", Float) = -0.15
        [NoScaleOffset] _ShadeMask ("Unlit-ground shade (R: 1 lit, 0 shade; Editor/SchoolExterior.cs)", 2D) = "white" {}
        _ShadeRect ("Shade mask rect (world x, z min; x, z size)", Vector) = (0, 0, 1, 1)
        _ShadeColor ("Shade colour on unlit ground", Color) = (0.56, 0.60, 0.72, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half _LTKeep;
            half _Exposure;
            float4 _ClipMin;
            float4 _ClipMax;
            half _Emissive;
            half _UnlitLight;
            half _Saturation;
            half _FacadeLight;
            float4 _Detail0;
            float4 _Detail1;
            half _Sheen;
            float4 _SunDir;
            half4 _HazeColor;
            half4 _HazeSunColor;
            float _HazeStart;
            float _HazeDistance;
            half _FacadeWeather;
            half _GroundWeather;
            half _SkyLayers;
            float _GroundY;
            float4 _ShadeRect;
            half4 _ShadeColor;
            float4 _Light_TexelSize;
        CBUFFER_END

    // Static neighbouring masonry can enter the cube's corners mid-turn.
    // Leave the rotating shell, its openings and the rest of the campus intact.
    float4x4 _LTWorldToRoom;
    float4 _LTBox;
    void ClipLecture(float3 positionWS)
    {
        UNITY_BRANCH if (_LTBox.w > 0 && _LTKeep < 0.5)
        {
            float3 local = mul(_LTWorldToRoom, float4(positionWS,1)).xyz - _LTBox.xyz;
            if (all(abs(local) < _LTBox.w)) discard;
        }
    }
        TEXTURE2D(_Light); SAMPLER(sampler_Light);
        TEXTURE2D(_ShadeMask);
        TEXTURE2D(_Tex0); SAMPLER(sampler_Tex0);
        TEXTURE2D(_Tex1);
        TEXTURE2D(_Tex2);
        TEXTURE2D(_Tex3);
        TEXTURE2D(_Tex4);
        TEXTURE2D(_Tex5);
        TEXTURE2D(_Tex6);
        // Chapter 4 props (Editor/SchoolProps.cs): one world box of the compiled room is not drawn (an interactive copy
        // of what was there takes its place: 501's eraser, a specimen-cabinet cell in N302). Off unless the keyword is on.
        #if defined(_CLIPBOX)
            #define SCHOOL_CLIPBOX(p) if (all((p) > _ClipMin.xyz) && all((p) < _ClipMax.xyz)) discard
        #else
            #define SCHOOL_CLIPBOX(p)
        #endif
        ENDHLSL

        Pass
        {
            Name "SchoolCompiledForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma shader_feature_local _CLIPBOX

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
                float3 uvTex : TEXCOORD0;     // z = blue of the vertex light
                float2 uvLight : TEXCOORD1;
                nointerpolation float2 id : TEXCOORD2;
                half3 tint : TEXCOORD3;
                half fog : TEXCOORD4;
                float3 positionWS : TEXCOORD5;
                float3 normalWS : TEXCOORD6;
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
                o.uvTex = float3(input.uv0, input.uv3.x);
                o.uvLight = input.uv1;
                o.id = input.uv2;
                #if UNITY_COLORSPACE_GAMMA
                o.tint = input.color.rgb;
                #else
                o.tint = SRGBToLinear(input.color.rgb);
                #endif
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            #define SCHOOL_TEX(T, uv, k, gx, gy) lerp(SAMPLE_TEXTURE2D_LOD(T, sampler_Tex0, uv, 12).rgb, SAMPLE_TEXTURE2D_GRAD(T, sampler_Tex0, uv, gx, gy).rgb, k)

            half3 Albedo(float id, float2 uv)
            {
                // one texture per face (the id is constant over a face): a branch, not seven samples
                float2 gradX = ddx(uv), gradY = ddy(uv);
                half3 result = half3(1, 1, 1);
                [branch] if (id < 0.5) result = SCHOOL_TEX(_Tex0, uv, _Detail0.x, gradX, gradY);
                else if (id < 1.5) result = SCHOOL_TEX(_Tex1, uv, _Detail0.y, gradX, gradY);
                else if (id < 2.5) result = SCHOOL_TEX(_Tex2, uv, _Detail0.z, gradX, gradY);
                else if (id < 3.5) result = SCHOOL_TEX(_Tex3, uv, _Detail0.w, gradX, gradY);
                else if (id < 4.5) result = SCHOOL_TEX(_Tex4, uv, _Detail1.x, gradX, gradY);
                else if (id < 5.5) result = SCHOOL_TEX(_Tex5, uv, _Detail1.y, gradX, gradY);
                else if (id < 6.5) result = SCHOOL_TEX(_Tex6, uv, _Detail1.z, gradX, gradY);
                return result;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise2(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), u.x), lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), u.x), u.y);
            }

            float Fbm2(float2 p)
            {
                return Noise2(p) * 0.55 + Noise2(p * 2.07 + 17.1) * 0.3 + Noise2(p * 4.13 + 41.7) * 0.15;
            }

            // multiplier for an outdoor wall: grime at the foot, a dark line under each floor line, rain streaks below it
            half FacadeWeather(float3 pos, float3 n)
            {
                float2 t = normalize(float2(-n.z, n.x) + 1e-5);
                float along = dot(pos.xz, t);
                float h = pos.y - _GroundY;
                float foot = (1.0 - smoothstep(0.0, 0.9 + 0.5 * Noise2(float2(along * 0.7, 3.1)), h)) * (0.55 + 0.45 * Noise2(float2(along * 2.3, 7.7)));
                float lineY = ceil((pos.y - 0.02) / 4.0) * 4.0;          // the floor line above this point
                float below = lineY - pos.y;
                float storey = lineY / 4.0;
                float col = Noise2(float2(along * 2.6, storey * 7.3));
                float len = 0.5 + 1.9 * Noise2(float2(along * 0.9, storey * 3.1 + 5.0));
                float streak = saturate(col * 2.2 - 1.1) * (1.0 - smoothstep(0.0, len, below)) * (0.6 + 0.4 * Noise2(float2(along * 21.0, pos.y * 1.3)));
                float under = 1.0 - smoothstep(0.0, 0.22, below);
                float mottle = Fbm2(float2(along, pos.y) * 0.45) - 0.5;
                return (half)(1.0 - _FacadeWeather * saturate(0.20 * foot + 0.16 * streak + 0.10 * under + 0.10 * mottle));
            }

            half3 Filmic(half3 x)
            {
                // Narkowicz 2015 ACES fit, linear in / linear out
                const half a = 2.51, b = 0.03, c = 2.43, d = 0.59, e = 0.14;
                return saturate((x * (a * x + b)) / (x * (c * x + d) + e));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                SCHOOL_CLIPBOX(input.positionWS);
                ClipLecture(input.positionWS);
                float3 toCam = _WorldSpaceCameraPos - input.positionWS;
                float dist = length(toCam);
                float3 view = toCam / max(dist, 1e-4);
                float3 toSun = normalize(_SunDir.xyz);
                if (input.id.y > 2.5 && input.id.y < 3.5)
                {
                    // sky dome: vertex colour + a soft warm glow round the sun
                    half glow = pow(saturate(dot(-view, toSun)), 6.0);
                    half3 sky = input.tint * _UnlitLight + _HazeSunColor.rgb * glow * 0.35;
                    if (_SkyLayers > 0.0)
                    {
                        float3 d = -view;
                        half blue = saturate((input.tint.b - input.tint.r) * 6.0);      // the dome, not the cloud puffs
                        float el = saturate(d.y);
                        // deeper blue overhead, a pale band along the horizon
                        sky *= lerp(1.0, lerp(1.06, 0.82, smoothstep(0.15, 0.85, el)), _SkyLayers * blue);
                        sky = lerp(sky, half3(0.86, 0.89, 0.92), _SkyLayers * blue * 0.35 * (1.0 - smoothstep(0.0, 0.12, el)));
                        // thin cirrus, stretched along one wind direction, in the middle of the sky
                        float2 q = d.xz / (d.y + 0.25);
                        q = float2(q.x * 0.8 + q.y * 0.6, -q.x * 0.6 + q.y * 0.8) * float2(1.2, 5.5);
                        float c = saturate(Fbm2(q + 3.7) * 1.9 - 1.0);
                        c *= smoothstep(0.12, 0.35, el) * (1.0 - smoothstep(0.75, 0.97, el));
                        sky = lerp(sky, half3(0.95, 0.96, 0.98) * _UnlitLight, c * 0.55 * _SkyLayers * blue);

                        // sculpted warm afternoon cumulus bands near the horizon and mid-sky
                        float2 cq = d.xz / (max(el, 0.04) + 0.14) * float2(0.85, 1.15) + float2(4.2, -1.9);
                        float baseN = Fbm2(cq * 1.35) * 0.72 + Noise2(cq * 3.9 + 5.1) * 0.28;
                        float cumulus = smoothstep(0.46, 0.72, baseN) * smoothstep(0.03, 0.14, el) * (1.0 - smoothstep(0.28, 0.58, el));
                        float rim = saturate(dot(-view, toSun) * 0.5 + 0.5);
                        half3 cloudShade = lerp(half3(0.76, 0.80, 0.87), half3(0.97, 0.95, 0.91), smoothstep(0.48, 0.78, baseN + el * 0.22));
                        cloudShade = lerp(cloudShade, _HazeSunColor.rgb, rim * 0.32);
                        sky = lerp(sky, cloudShade * _UnlitLight, cumulus * 0.78 * _SkyLayers * blue);
                    }
                    return half4(Filmic(sky * _Exposure), 1);
                }
                half3 albedo = Albedo(input.id.x, input.uvTex.xy) * input.tint;
                half3 lit;
                if (input.id.y < 0.5)
                {
                    half3 light = SAMPLE_TEXTURE2D(_Light, sampler_Light, input.uvLight).rgb;
                    if (_GroundWeather > 0.0 && input.normalWS.y > 0.7 && input.positionWS.y < _GroundY + 0.2)
                    {
                        // open ground of the exterior: its light map is 6.4 texels per metre, so tree and wall shadows
                        // came out stair-stepped; a small tent filter softens the steps into a penumbra
                        float2 o = _Light_TexelSize.xy * 1.25;
                        light = light * 0.28 + 0.18 * (SAMPLE_TEXTURE2D(_Light, sampler_Light, input.uvLight + float2(o.x, o.y)).rgb
                              + SAMPLE_TEXTURE2D(_Light, sampler_Light, input.uvLight + float2(-o.x, o.y)).rgb
                              + SAMPLE_TEXTURE2D(_Light, sampler_Light, input.uvLight + float2(o.x, -o.y)).rgb
                              + SAMPLE_TEXTURE2D(_Light, sampler_Light, input.uvLight + float2(-o.x, -o.y)).rgb);
                    }
                    lit = albedo * light;
                    // facade tile is only ever outdoors: a room's outside faces are exposed like the exterior, not
                    // like its interior (white tile in the sun saturates at the interior exposure)
                    if (input.id.x > 2.5 && input.id.x < 3.5) lit *= _FacadeLight;
                    if (input.id.x > 1.5 && input.id.x < 2.5)
                    {
                        half f = pow(1.0 - saturate(dot(normalize(input.normalWS), view)), 4.0);
                        lit += f * _Sheen * light * 0.25;
                    }
                }
                else if (input.id.y > 3.5)
                    lit = albedo * max(half3(input.uvLight.x, input.uvLight.y, input.uvTex.z), 0.0);
                else if (input.id.y < 1.5)
                    lit = albedo * _Emissive;
                else
                    lit = albedo * _UnlitLight;
                float3 nW = normalize(input.normalWS);
                if (_FacadeWeather > 0.0 && input.id.y < 2.5 && abs(input.id.y - 1.0) > 0.5 && abs(nW.y) < 0.35)
                {
                    // rooms: their outdoor faces only (facade tile); the exterior (its id 3 too, and every unlit wall)
                    if ((input.id.x > 2.5 && input.id.x < 3.5) || _GroundWeather > 0.0) lit *= FacadeWeather(input.positionWS, nW);
                }
                if (_GroundWeather > 0.0 && input.id.y > 1.5 && input.id.y < 2.5)
                {
                    float3 p = input.positionWS;
                    half3 t = input.tint;
                    bool green = t.g > t.r * 1.12 && t.g > t.b * 1.1;
                    if (nW.y > 0.7 && p.y < _GroundY + 0.2)
                    {
                        // open ground: broad patches, finer grain; grass gets mowing stripes, the track lane wear
                        float m = (Fbm2(p.xz * 0.06) - 0.5) * 0.16 + (Noise2(p.xz * 1.7) - 0.5) * 0.06;
                        if (green) m += (frac(p.x / 6.0) < 0.5 ? 0.045 : -0.035) + (Fbm2(p.xz * 0.35 + 9.0) - 0.5) * 0.10;
                        else if (t.r > t.g * 1.5) m += (Fbm2(float2(p.x * 0.12, p.z * 0.9)) - 0.5) * 0.12;
                        lit *= 1.0 + m * _GroundWeather;
                        // trees' and the perimeter wall's shade on ground the bake never saw (unlit: track, pitch, court,
                        // the ground beyond the baked patch): a soft mask drawn at generation time
                        float2 su = (p.xz - _ShadeRect.xy) / _ShadeRect.zw;
                        if (all(su > 0.0) && all(su < 1.0))
                        {
                            half lightK = SAMPLE_TEXTURE2D(_ShadeMask, sampler_Light, su).r;
                            lit *= lerp(_ShadeColor.rgb, half3(1, 1, 1), lightK);
                        }
                    }
                    else if (green && p.y > _GroundY + 1.5)
                    {
                        // tree crowns: leafy clumps over the flat facets, darker underneath
                        float clump = Noise2(p.xz * 1.9 + p.y * 1.3) * 0.6 + Noise2(p.xy * 3.7 + p.z) * 0.4;
                        lit *= 1.0 + _GroundWeather * ((clump - 0.5) * 0.34 - 0.18 * saturate(-nW.y));
                    }
                }
                half3 c = Filmic(lit * _Exposure);
                half haze = 1.0 - exp(-max(0.0, dist - _HazeStart) / _HazeDistance);
                half sunward = pow(saturate(dot(-view, toSun) * 0.5 + 0.5), 3.0);
                c = lerp(c, lerp(_HazeColor.rgb, _HazeSunColor.rgb, sunward), haze);
                half l = dot(c, half3(0.2126, 0.7152, 0.0722));
                c = lerp(l.xxx, c, _Saturation);
                c = MixFog(c, input.fog);
                return half4(c, 1);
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
            #pragma shader_feature_local _CLIPBOX

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            DepthVaryings DepthVert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                DepthVaryings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            half DepthFrag(DepthVaryings input) : SV_Target
            {
                SCHOOL_CLIPBOX(input.positionWS);
                ClipLecture(input.positionWS);
                return 0;
            }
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
            #pragma shader_feature_local _CLIPBOX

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
                float3 positionWS : TEXCOORD1;
            };

            Varyings NormalsVert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half4 NormalsFrag(Varyings input) : SV_Target
            {
                SCHOOL_CLIPBOX(input.positionWS);
                ClipLecture(input.positionWS);
                return half4(NormalizeNormalPerPixel(input.normalWS), 0);
            }
            ENDHLSL
        }
    }
}
