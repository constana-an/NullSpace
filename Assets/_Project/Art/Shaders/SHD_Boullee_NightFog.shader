// Chapter 5 Boullée look of a shadow / light-rule surface that is FOG (Ch5_Night_Amendment §2.3: its mirror catches no
// light at night: no collider, not walkable). Replaces the greybox fog (Puzzles/ShadowSurface.FogMaterial, a flat 22 %
// pale sheet that read as a lit floor: expert review B2) on Boullee_v1 levels; swapped in by Rendering/BoulleeNightFog.
// One rule for every such surface (D2, H1, N5): the fog reads as DEPTH, never as a floor:
//   abyss   the view ray's run below the surface plane, from the camera depth texture (the compiled pit behind it),
//           absorbs into near-black with vertical depth: the pit walls fade out downwards, nothing flat and light
//   mist    a thin, low-contrast cool veil just under the rim, broken into slow drifting wisps, thinner with distance
//           and at the banks (it starts where the drop starts), always darker than any walkable stone
//   layers  (c5-night-polish) slow drifting veils of mist hanging at several depths below the rim (_LayerDepths), each
//           its own flow direction: their parallax as the view moves is the "it goes down" cue; each deeper veil is
//           dimmer and thinner, every one far darker than any walkable stone (the grey-scale rule: walkable > pit)
//   motes   faint pale specks on layers 0.5-4 m below the rim, drawn only in front of the pit's surfaces: their parallax
//           is the depth cue; dimmer the deeper they hang
// Same per-renderer inputs as SHD_Boullee_ShadowSurface (_ShadowMask B = chasm cell; set by Puzzles/ShadowSurface).
// Premultiplied alpha, no depth write. Hand-written HLSL (project rule: no Shader Graph).
Shader "NullSpace/SHD_Boullee_NightFog"
{
    Properties
    {
        _ShadowMask ("Cell mask (set per renderer)", 2D) = "black" {}
        _ShadowMaskRect ("Mask rect x0 z0 width depth", Vector) = (0, 0, 1, 1)
        _ShadowMaskSize ("Mask size nx nz 1/nx 1/nz", Vector) = (1, 1, 1, 1)
        _AbyssColor ("Abyss (linear)", Color) = (0.003, 0.0035, 0.006, 1)
        _AbyssMetres ("Vertical depth for 63 % absorption (m)", Float) = 1.6
        _MistColor ("Mist under the rim (linear, before exposure)", Color) = (0.040, 0.048, 0.066, 1)
        _MistAlpha ("Mist opacity (peak of a wisp)", Range(0, 1)) = 0.42
        _MistScale ("Wisp size (1/m)", Float) = 0.32
        _EdgeMetres ("Mist fade-in from the banks (m)", Float) = 0.9
        _MoteColor ("Motes (linear, HDR)", Color) = (0.55, 0.62, 0.78, 1)
        _LayerColor ("Deep veils (linear, before exposure)", Color) = (0.16, 0.19, 0.26, 1)
        _LayerAlpha ("Deep veil opacity (peak, top veil)", Range(0, 1)) = 0.65
        _LayerDepths ("Deep veil depths below the rim (m)", Vector) = (0.8, 1.9, 3.3, 5.0)
        _LayerScale ("Deep veil wisp size (1/m)", Float) = 0.16
        _LayerFlow ("Deep veil drift (m/s)", Float) = 0.07
        _Exposure ("Exposure", Float) = 1.45
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-20" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_ShadowMask);
            SAMPLER(sampler_linear_clamp);
            CBUFFER_START(UnityPerMaterial)
                float4 _ShadowMask_ST;
                float4 _ShadowMaskRect;
                float4 _ShadowMaskSize;
                half4 _AbyssColor;
                float _AbyssMetres;
                half4 _MistColor;
                half _MistAlpha;
                float _MistScale;
                float _EdgeMetres;
                half4 _MoteColor;
                half4 _LayerColor;
                half _LayerAlpha;
                float4 _LayerDepths;
                float _LayerScale;
                float _LayerFlow;
                half _Exposure;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            float2 ToUV(float2 xz) { return (xz - _ShadowMaskRect.xy) / _ShadowMaskRect.zw; }
            float Chasm(float2 xz)
            {
                float2 uv = ToUV(xz);
                if (any(uv < 0.0) || any(uv > 1.0)) return 0.0;
                return SAMPLE_TEXTURE2D_LOD(_ShadowMask, sampler_linear_clamp, uv, 0).b;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }

            // motes on a horizontal layer `depth` metres below the plane, seen along the view ray; only in front of the
            // pit's opaque surfaces (ray length < `limit`)
            half Motes(float3 cam, float3 view, float y, float depth, float limit, float seed)
            {
                float ly = y - depth;
                float s = (ly - cam.y) / (abs(view.y) > 1e-4 ? view.y : -1e-4);
                if (s <= 0.0 || s > limit) return 0;
                float3 q = cam + view * s;
                float2 drift = _Time.y * float2(0.03, -0.018) * (1.0 + seed * 0.25);
                float2 g = q.xz * 1.9 + seed * 17.0 + drift;
                float2 cell = floor(g), f = frac(g) - 0.5;
                float r = Hash(cell + seed);
                float2 o = (float2(Hash(cell + 3.1), Hash(cell + 7.7)) - 0.5) * 0.6;
                float d = length(f - o);
                float size = 0.012 + 0.010 * r;
                float soft = max(size, length(fwidth(q.xz * 1.9)) * 1.2);
                half mote = (r > 0.93 ? 1.0h : 0.0h) * saturate(1.0 - d / soft) * saturate(size / soft);
                half twinkle = 0.55h + 0.45h * sin(_Time.y * (0.6 + r) + r * 40.0);
                return mote * twinkle * saturate(1.0 - s / 30.0) * Chasm(q.xz);
            }

            // a veil of mist on a horizontal layer `depth` metres below the plane, where the view ray crosses it in front of
            // the pit's surfaces: slow wisps drifting along `dir`; returns the veil's opacity there (0 outside the chasm)
            half Veil(float3 cam, float3 view, float y, float depth, float limit, float2 dir, float seed)
            {
                float ly = y - depth;
                float s = (ly - cam.y) / (abs(view.y) > 1e-4 ? view.y : -1e-4);
                if (s <= 0.0 || s > limit) return 0;
                float3 q = cam + view * s;
                float t = _Time.y * _LayerFlow;
                float2 w = q.xz * _LayerScale * (1.0 + seed * 0.18) + seed * 5.3;
                float n = Noise(w + dir * t * _LayerScale * 6.0) * 0.65 + Noise(w * 2.1 - dir.yx * t * _LayerScale * 9.0 + 2.7) * 0.35;
                half wisp = (half)smoothstep(0.32, 0.85, n);
                half far = (half)saturate(1.0 - s / 34.0);
                return wisp * far * (half)Chasm(q.xz);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 local = (i.positionWS.xz - _ShadowMaskRect.xy) / _ShadowMaskRect.zw * _ShadowMaskSize.xy;
                int2 c = int2(floor(local));
                int2 size = int2(_ShadowMaskSize.xy);
                half4 m = (c.x < 0 || c.y < 0 || c.x >= size.x || c.y >= size.y) ? half4(0, 0, 0, 0) : LOAD_TEXTURE2D(_ShadowMask, c);
                clip(m.b - 0.5h);   // platforms are drawn by the level, not here

                float3 p = i.positionWS;
                float3 cam = _WorldSpaceCameraPos;
                float3 dv = p - cam;
                float dist = length(dv);
                float3 view = dv / max(dist, 1e-4);

                // the ray's run below the plane, up to the pit's surfaces (camera depth texture)
                float2 suv = GetNormalizedScreenSpaceUV(i.positionCS);
                float sceneEye = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                float fragEye = max(i.positionCS.w, 1e-4);
                float behind = max(sceneEye - fragEye, 0.0) * dist / fragEye;
                float down = behind * abs(view.y);

                // the banks: the mist starts where the drop starts (soft field of the chasm cells, ~_EdgeMetres)
                float e = _EdgeMetres;
                float rim = (Chasm(p.xz + float2(e, 0)) + Chasm(p.xz - float2(e, 0)) + Chasm(p.xz + float2(0, e)) + Chasm(p.xz - float2(0, e))) * 0.25;
                float rim2 = (Chasm(p.xz + float2(e, e) * 0.5) + Chasm(p.xz - float2(e, e) * 0.5) + Chasm(p.xz + float2(e, -e) * 0.5) + Chasm(p.xz - float2(e, -e) * 0.5)) * 0.25;
                half edge = (half)smoothstep(0.35, 1.0, min(rim, rim2));

                // abyss: absorption with vertical depth (nothing absorbs right at a wall: no hard rim line)
                half abyssA = (half)(1.0 - exp(-down / _AbyssMetres));
                half3 rgb = _AbyssColor.rgb * abyssA;
                half a = abyssA;

                // mist: slow wisps just under the rim, low contrast, thinner far away and at grazing angles
                float2 w = p.xz * _MistScale;
                float t = _Time.y;
                float n = Noise(w + float2(t * 0.045, t * 0.02)) * 0.6 + Noise(w * 2.3 - float2(t * 0.03, -t * 0.05)) * 0.4;
                half wisp = (half)smoothstep(0.35, 0.85, n);
                half mistA = _MistAlpha * wisp * edge;
                mistA *= (half)saturate(down / 0.6);                    // a veil over depth, never a sheet on a ledge
                mistA *= (half)lerp(1.0, 0.35, saturate(dist / 28.0));   // no bright plane receding to the far wall
                mistA *= (half)saturate(abs(view.y) * 2.5 + 0.25);
                rgb = _MistColor.rgb * mistA + rgb * (1.0h - mistA);
                a = mistA + a * (1.0h - mistA);

                // deep veils: each crossed in front of the pit's surfaces, shallow first; a deeper veil is dimmer (it is
                // seen through the dark above it) and thinner, so the eye reads layers falling away, not a floor
                float limit = dist + behind;
                half v0 = Veil(cam, view, p.y, _LayerDepths.x, limit, float2(0.8, 0.6), 1.0);
                half v1 = Veil(cam, view, p.y, _LayerDepths.y, limit, float2(-0.5, 0.86), 2.0);
                half v2 = Veil(cam, view, p.y, _LayerDepths.z, limit, float2(0.2, -0.98), 3.0);
                half v3 = Veil(cam, view, p.y, _LayerDepths.w, limit, float2(-0.94, -0.34), 4.0);
                half la0 = _LayerAlpha * v0, la1 = _LayerAlpha * 0.75h * v1, la2 = _LayerAlpha * 0.55h * v2, la3 = _LayerAlpha * 0.4h * v3;
                half3 lrgb = _LayerColor.rgb;
                // composite under the rim mist (front to back): what is already in front hides the veils behind it
                half3 veils = lrgb * (la0 + (1.0h - la0) * (la1 * 0.72h + (1.0h - la1) * (la2 * 0.5h + (1.0h - la2) * la3 * 0.34h)));
                half veilA = 1.0h - (1.0h - la0) * (1.0h - la1) * (1.0h - la2) * (1.0h - la3);
                half underMist = 1.0h - mistA;
                rgb += veils * underMist;
                a = max(a, mistA + veilA * underMist);

                // motes hanging at several depths (parallax)
                half motes = Motes(cam, view, p.y, 0.5, limit, 1.0) * 1.0h
                           + Motes(cam, view, p.y, 1.4, limit, 2.0) * 0.7h
                           + Motes(cam, view, p.y, 2.6, limit, 3.0) * 0.45h
                           + Motes(cam, view, p.y, 4.0, limit, 4.0) * 0.3h;
                rgb += _MoteColor.rgb * motes;

                return half4(rgb * _Exposure, a);
            }
            ENDHLSL
        }
    }
}
