// Chapter 5 Boullée door membrane (A4; Editor/BoulleeDoorStyle.cs sets the RoomGraphManager's membrane materials, the
// runtime swaps them by state as for every style, contract unchanged). Drawn on the gameplay membrane box (a unit cube
// scaled to the opening: the thin axis is found from the object's scale, "up" is the scaled axis closest to world up).
//   _State 0  open (connected), A5 (review ①, "glowing = walkable" for the whole chapter): self-lit warm alabaster,
//             2.5-4x the luminance of the walls beside it (3.9 anteroom, 2.6 hall), the centre over the 0.6 bloom threshold, falling
//             off to the rebate; very slow, low-frequency translucent folds (no thin veins: they read as water stains)
//   _State 1  sealed: a dark polished stone panel with an inset fielded border (a stone door, solid, value < 0.12)
//   _State 2  offline (connected but unpowered): a cool grey gauze, mid value, a fine weave, no glow
// The three states stay apart in a greyscale screenshot (bright / mid / near black).
// A7 (Ch5_A7_Plan P2.2-2.3): open = a lit veil with depth: 15-25 % centre-to-edge falloff, two slow parallax haze
// layers (sampled behind the membrane plane along the view ray, so the haze slides against the frame as the player
// moves: "there is space behind it"), tinted by the room it leads to (_Far, a per-renderer property block set by
// Rendering/BoulleeMembraneTint: warm white daylight from the shadow hall, cool night from the dome). Sealed = a
// dressed stone slab (value 0.10-0.15): coursed joints darker than the face, chamfered edges, no gloss panel.
// A9 (Ch5_A9_Plan P0): through-view. With a cube from Rendering/MembraneThroughView (PartnerDoor; _HasView = 1, set
// per renderer with the fold / remap / box data) the open state shows the room on the other side, box-projected through
// the door pair as SHD_MembraneView does, folded onto the wall's outer face in every pass (the camera swaps rooms on the
// centre plane and must never clip into the film; the depth passes fold too, or the shaft would be clipped by the
// unfolded depth). The chapter's veil stays: from beyond _ClearFar the alabaster glow (folds, parallax haze, centre to
// edge falloff, the dark rebate) lies over the view at _Veil opacity; it fades with the eye's distance to the door and is
// gone within _ClearNear, where the film is clear glass and the crossing lines up with the real room. The view keeps
// its own room's grade: x 2^(view EV - eye EV) and saturation x view / eye (_ViewGrade per film, _BoulleeEyeGrade global;
// Rendering/BoulleeThroughViewRig; the camera's grade then applies the eye's on top), so the sunlit shadow hall seen
// from the night hall is its daylight, not burnt white or greyed by the night grade.
// Hand-written HLSL (project rule: no Shader Graph). SRP Batcher compatible.
Shader "NullSpace/SHD_Boullee_Membrane"
{
    Properties
    {
        _State ("0 open, 1 sealed, 2 offline", Float) = 0
        [HDR] _Glow ("Open veil centre (HDR)", Color) = (0.43, 0.36, 0.265, 1)
        [HDR] _GlowEdge ("Open veil edge (HDR)", Color) = (0.17, 0.13, 0.085, 1)
        _Stone ("Sealed stone colour", Color) = (0.21, 0.20, 0.19, 1)
        _Offline ("Offline gauze colour (A11: neutral linen, not the fixed door's navy)", Color) = (0.60, 0.565, 0.51, 1)
        _Rebate ("Rebate shadow width (m)", Float) = 0.11
        [HDR] _Far ("Open: the colour of the room behind (per renderer)", Color) = (0.43, 0.36, 0.265, 1)
        _Haze ("Open: parallax haze depth (m)", Float) = 1.6
        _Exposure ("Exposure", Float) = 1
        _Veil ("View: veil opacity at a distance", Range(0, 1)) = 0.32
        _VeilBlur ("View: cube mip at a distance (frosted)", Range(0, 6)) = 3.2
        _ClearNear ("View: fully clear within (m)", Float) = 1.6
        _ClearFar ("View: full veil beyond (m)", Float) = 5
        _HasView ("Has view (set per membrane)", Float) = 0
        _ViewGrade ("View: partner room grade (EV, saturation factor; per membrane)", Vector) = (0, 1, 0, 0)
        _Fold ("Outward axis (object, xyz) and outer-face offset (object, w)", Vector) = (0, 0, 1, 0)
        _PlaneWS ("Film centre plane (world)", Vector) = (0, 0, 1, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        float _BoulleeNight;   // global (A6)
        float4 _BoulleeEyeGrade;   // global (A9, BoulleeThroughViewRig): the camera's grade (EV, saturation factor)
        TEXTURECUBE(_ViewCube); SAMPLER(sampler_ViewCube);
        CBUFFER_START(UnityPerMaterial)
            float _State;
            half4 _Glow;
            half4 _GlowEdge;
            half4 _Stone;
            half4 _Offline;
            float _Rebate;
            half _Exposure;
            half4 _Far;
            float _Haze;
            half _Veil;
            half _VeilBlur;
            float _ClearNear;
            float _ClearFar;
            float _HasView;
            float4 _ViewGrade;
            float4 _Fold;
            float4 _PlaneWS;
            float4x4 _Remap;          // this side world -> partner side world
            float4 _BoxMin;
            float4 _BoxMax;
            float4 _CapturePos;
        CBUFFER_END

        // with a view, fold the box onto the wall's outer face (as SHD_MembraneView): the outward half lands on it, the
        // room-facing half 2 mm beyond
        float3 FoldOS(float3 p)
        {
            if (_HasView > 0.5 && _Fold.w > 0)
            {
                float along = dot(p, _Fold.xyz);
                p += _Fold.xyz * ((along > 0 ? _Fold.w : _Fold.w + 0.002) - along);
            }
            return p;
        }
        ENDHLSL
        Pass
        {
            Name "BoulleeMembrane"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"



            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 face : TEXCOORD0;      // xy = metres across / up from the centre, zw = half width / height
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 axisAcross : TEXCOORD3; // world directions of the face's across / up axes (parallax)
                float3 axisUp : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                float3 c0 = unity_ObjectToWorld._m00_m10_m20, c1 = unity_ObjectToWorld._m01_m11_m21, c2 = unity_ObjectToWorld._m02_m12_m22;
                float3 len = float3(length(c0), length(c1), length(c2));
                float3 upness = float3(abs(c0.y) / len.x, abs(c1.y) / len.y, abs(c2.y) / len.z);
                // thin axis = smallest scale; up = the remaining axis closest to world up; across = the other
                int thin = len.x <= len.y && len.x <= len.z ? 0 : (len.y <= len.z ? 1 : 2);
                int a = thin == 0 ? 1 : 0, b = thin == 2 ? 1 : 2;
                int up = upness[a] >= upness[b] ? a : b;
                int across = up == a ? b : a;
                o.face = float4(input.positionOS[across] * len[across], input.positionOS[up] * len[up], len[across] * 0.5, len[up] * 0.5);
                o.axisAcross = (across == 0 ? c0 : (across == 1 ? c1 : c2)) / len[across];
                o.axisUp = (up == 0 ? c0 : (up == 1 ? c1 : c2)) / len[up];
                o.positionWS = TransformObjectToWorld(FoldOS(input.positionOS.xyz));
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }
            float Fbm(float2 p) { return Noise(p) * 0.55 + Noise(p * 2.07 + 3.1) * 0.28 + Noise(p * 4.3 + 7.7) * 0.17; }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float2 p = i.face.xy;
                float2 half_ = i.face.zw;
                float edge = min(half_.x - abs(p.x), half_.y - abs(p.y));        // metres to the nearest frame edge
                float rebate = smoothstep(0.0, _Rebate, edge);                    // 0 at the rebate, 1 inside
                half3 c;
                [branch] if (_State < 0.5)
                {
                    float t = _Time.y;
                    // folds: broad, soft vertical veils of light, drifting very slowly (a period of about a minute)
                    float folds = Fbm(float2(p.x * 1.1 + sin(p.y * 0.45 + t * 0.06) * 0.35, p.y * 0.22 - t * 0.018));
                    float2 q = p / max(half_, 1e-3);
                    // A7: an even 15-25 % centre-to-edge falloff (A5's steep vignette read as a lit white card)
                    float r2 = saturate(dot(q * float2(0.9, 0.8), q * float2(0.9, 0.8)));
                    half fall = 1.0 - 0.22 * r2;
                    // parallax haze: two layers behind the plane (depths 0.35 and 1 x _Haze) along the view ray
                    float3 vdir = normalize(i.positionWS - _WorldSpaceCameraPos);
                    float3 nrm = normalize(i.normalWS);
                    float into = max(abs(dot(vdir, nrm)), 0.2);
                    float2 slide = float2(dot(vdir, i.axisAcross), dot(vdir, i.axisUp)) / into;
                    float2 p1 = p + slide * (_Haze * 0.35), p2 = p + slide * _Haze;
                    float h1 = Fbm(float2(p1.x * 0.9 + t * 0.010, p1.y * 0.55 - t * 0.014));
                    float h2 = Fbm(float2(p2.x * 0.55 - t * 0.006, p2.y * 0.35 + t * 0.008) + 11.3);
                    half haze = 0.55h * h1 + 0.45h * h2;
                    half3 far = _Far.rgb;
                    // the room behind shows through as a hue (luminance kept: an open door always glows)
                    half3 lw = half3(0.2126h, 0.7152h, 0.0722h);
                    half3 veil = lerp(_Glow.rgb, far / max(dot(far, lw), 1e-3h) * dot(_Glow.rgb, lw), 0.6h);
                    half3 glow = veil * fall * (0.62h + 0.62h * haze) * (0.93h + 0.14h * folds);
                    c = glow * lerp(0.55, 1.0, rebate);
                    [branch] if (_HasView > 0.5)
                    {
                        // A9: the room behind (box projection through the door pair), in its own exposure
                        float3 cam = _WorldSpaceCameraPos;
                        half far = smoothstep(_ClearNear, _ClearFar, abs(dot(_PlaneWS.xyz, cam) + _PlaneWS.w));
                        float3 rp = mul(_Remap, float4(i.positionWS, 1)).xyz;
                        float3 rd = normalize(mul((float3x3)_Remap, vdir));
                        float3 tf = max((_BoxMax.xyz - rp) / rd, (_BoxMin.xyz - rp) / rd);
                        float tt = min(min(tf.x, tf.y), tf.z);
                        float3 hit = rp + rd * max(tt, 0);
                        // A10 (Ch5_A10_Plan P1.5): from a distance the room is seen through frosted alabaster: a blurred
                        // mip of the cube (_VeilBlur), so a bright room behind still reads as a veil (A9's 20 % glow
                        // alone vanished over the sunlit hall) and sharpens as the eye comes within _ClearNear
                        half3 room = SAMPLE_TEXTURECUBE_LOD(_ViewCube, sampler_ViewCube, hit - _CapturePos.xyz, far * _VeilBlur).rgb
                                     * exp2(_ViewGrade.x - _BoulleeEyeGrade.x);
                        half luma = dot(room, half3(0.2126h, 0.7152h, 0.0722h));
                        room = max(luma + (room - luma) * (_ViewGrade.y / max(_BoulleeEyeGrade.y, 0.05)), 0);
                        // A10 (Ch5_A10_Plan P1.4): contrast (URP's is a power about mid grey) and, near the door, the
                        // vignette, so the film at the crossing is the room in its own grade in every part (z / w;
                        // z = 0 = no information: off)
                        if (_ViewGrade.z > 0 && _BoulleeEyeGrade.z > 0)
                            room = 0.18 * pow(max(room / 0.18, 0), _ViewGrade.z / _BoulleeEyeGrade.z);
                        float2 suv = GetNormalizedScreenSpaceUV(i.positionCS) - 0.5;
                        half vv = saturate(1.0 - 9.0 * _ViewGrade.w * _ViewGrade.w * dot(suv, suv));
                        half ve = saturate(1.0 - 9.0 * _BoulleeEyeGrade.w * _BoulleeEyeGrade.w * dot(suv, suv));
                        room *= lerp(1.0h, vv / max(ve, 0.05h), 1.0h - far);
                        // the veil: the glow over the view, thicker where the haze is (depth), gone near the door;
                        // without the glow's own veil hue (the room behind gives the hue now)
                        half3 own = _Glow.rgb * fall * (0.62h + 0.62h * haze) * (0.93h + 0.14h * folds);
                        half a = far * _Veil * (0.75h + 0.5h * haze);
                        half3 v = lerp(room, own * (_Exposure * 0.7), a);
                        // the dark rebate into the frame's groove: only from a distance (at the crossing it would be a
                        // dark frame round the screen)
                        v *= lerp(1.0, lerp(0.55, 1.0, rebate), far);
                        return half4(v, 1);
                    }
                }
                else if (_State < 1.5)
                {
                    float3 n = normalize(i.normalWS) * (front ? 1.0 : -1.0);
                    float3 v = normalize(_WorldSpaceCameraPos - i.positionWS);
                    // A7 (P2.3): a dressed stone slab: three courses with staggered vertical joints (joints 35 % darker
                    // than the face, 1 cm), a 2 cm chamfer at the frame (light on top, dark below), per-block value
                    // +-6 %, matte; final value about 0.10-0.15 whatever the room's light (an ambient floor keeps it
                    // from being a black hole in the dark rooms)
                    float2 bp = p + half_;                                         // metres from the bottom-left corner
                    float courseH = half_.y * 2.0 / 3.0;
                    float row = floor(bp.y / courseH);
                    float bw = half_.x;                                            // two blocks per course
                    float bx = bp.x + (fmod(row, 2.0) > 0.5 ? bw * 0.5 : 0.0);
                    float col = floor(bx / bw);
                    float jx = abs(frac(bx / bw) - 0.5) * bw, jy = abs(frac(bp.y / courseH) - 0.5) * courseH;
                    float dj = min(bw * 0.5 - jx, courseH * 0.5 - jy);
                    float joint = 1.0 - smoothstep(0.004, 0.011, dj);
                    half tone = 1.0h + (Hash(float2(col, row) + 3.7) - 0.5h) * 0.12h;
                    half grain = Fbm(p * 7.0) - 0.5;
                    half3 albedo = _Stone.rgb * tone * (1.0 + grain * 0.2);
                    float cham = 1.0 - smoothstep(0.0, 0.025, edge);
                    half3 ambient = max(SampleSH(n) * 1.6, half3(0.55h, 0.57h, 0.62h) * (0.6h + 0.4h * _BoulleeNight));
                    half shade = 1.0h - joint * 0.35h;
                    // the chamfer: top edge catches light, bottom and sides fall off
                    float topEdge = step(half_.y - abs(p.y), half_.x - abs(p.x)) * step(0.0, p.y);
                    shade *= lerp(1.0h, topEdge > 0.5 ? 1.35h : 0.6h, cham);
                    c = albedo * ambient * shade * lerp(0.7, 1.0, rebate);
                }
                else
                {
                    // a grey gauze: a fine weave (threads every ~1 cm, faded with distance) over slow cloudy density,
                    // lit by the room (no glow): it reads as cloth, neither a lit door nor stone
                    float3 n = normalize(i.normalWS) * (front ? 1.0 : -1.0);
                    float2 w = p * 95.0;
                    float2 fw = fwidth(w);
                    float weave = (abs(frac(w.x) - 0.5) + abs(frac(w.y) - 0.5));
                    weave = lerp(weave, 0.5, saturate(max(fw.x, fw.y) * 1.5));
                    float cloud = Fbm(float2(p.x * 1.6, p.y * 0.9 - _Time.y * 0.01));
                    // A6: in the night rooms (_BoulleeNight = 1, set by BoulleeNightLight) the gauze follows the dark room
                    half3 ambient = SampleSH(n) * 1.5 + lerp(0.35, 0.09, _BoulleeNight);
                    // A11 (Ch5_A11_Plan P2.6): the night rooms' blue ambient made the cool gauze read as a navy panel,
                    // the same colour as a fixed door's lining; the gauze takes only the light's brightness
                    ambient = dot(ambient, half3(0.2126h, 0.7152h, 0.0722h)).xxx;
                    c = _Offline.rgb * ambient * (0.85 + 0.22 * cloud) * (0.9 + 0.2 * weave) * lerp(0.55, 1.0, rebate);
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
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Vd { float4 positionCS : SV_POSITION; };
            Vd DepthVert(A i) { Vd o; UNITY_SETUP_INSTANCE_ID(i); o.positionCS = TransformObjectToHClip(FoldOS(i.positionOS.xyz)); return o; }
            half DepthFrag(Vd i) : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            // A5: the renderer's depth prepass uses DepthNormals; without it a sealed / offline membrane was missing
            // from _CameraDepthTexture and the hall's sun shaft (ZTest Always, clipped by scene depth) showed through it
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DNVert
            #pragma fragment DNFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Vd { float4 positionCS : SV_POSITION; float3 n : TEXCOORD0; };
            Vd DNVert(A i) { Vd o; UNITY_SETUP_INSTANCE_ID(i); o.positionCS = TransformObjectToHClip(FoldOS(i.positionOS.xyz)); o.n = TransformObjectToWorldNormal(i.normalOS); return o; }
            half4 DNFrag(Vd i) : SV_Target { return half4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
}
