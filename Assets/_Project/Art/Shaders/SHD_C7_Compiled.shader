// Chapter 7 compiled opera room (Opera_v1: Tools/Blender/ch7/opera/compile_level.sh, Editor/OperaLevelStyle.cs,
// Documentation/Architecture/C7_Opera_Compiled_Contract.md). One material per FBX material slot, all sharing the
// room's light atlas.
// Vertex layout written by the Blender compiler:
//   TEXCOORD0  material UV (the slot's base / normal / mask maps)
//   TEXCOORD1  light atlas (Light.exr: linear HDR diffuse irradiance from Cycles, albedo NOT multiplied in)
// Surface: albedo = _BaseColor x _BaseMap; mask (URP convention) R metallic, G occlusion, A smoothness, each times the
// material's _Metallic / _Smoothness. Light = diffuse albedo x (1 - metallic) x atlas, plus the reflection probe at the
// surface's roughness, Fresnel-weighted and occluded by how lit the atlas says the point is (dark corners do not
// mirror the bright probe), plus GGX specular and a small diffuse share of URP's additional (gameplay) lights. Output
// is linear HDR x _Exposure, tone-mapped by the level Volume with everything else; fog as URP.
// Modes (_Mode): 0 baked shell; 1 emissive (bulbs, shades: albedo x _EmissiveGain, no atlas); 2 vista (unlit albedo x
// atlas-free _VistaLight, outside views); 3 glass (alpha from _BaseColor.a x map alpha, probe reflection only).
// The shell casts shadows so gameplay spot lights (follow spot) stay inside their room.
Shader "NullSpace/SHD_C7_Compiled"
{
    Properties
    {
        _BaseMap ("Base map (sRGB)", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _NormalMap ("Normal map", 2D) = "bump" {}
        [NoScaleOffset] _MaskMap ("Mask (R metal, G AO, A smooth)", 2D) = "white" {}
        [NoScaleOffset] _Light ("Light atlas (uv1, linear HDR)", 2D) = "white" {}
        _Metallic ("Metallic", Range(0, 1)) = 0
        _Smoothness ("Smoothness", Range(0, 1)) = 0.3
        _HasNormal ("Has normal map", Float) = 0
        _HasMask ("Has mask map", Float) = 0
        _NormalStrength ("Normal strength", Range(0, 2)) = 1
        _Exposure ("Exposure", Range(0.05, 8)) = 1
        [HideInInspector] _Finish ("Stone, timber, pile, brass", Vector) = (0,0,0,0)
        [HideInInspector] _WorkshopSurface ("Cube boards, guards, inlays, stone, service deck", Float) = 0
        [HideInInspector] _StageSurface ("1 stage deck, 2 pit paper", Float) = 0
        [HideInInspector] _SeatBounce ("Seat bounce RGB / stalls floor", Vector) = (0,0,0,0)
        [HideInInspector] _FoyerOrigin ("Foyer centre / active", Vector) = (0,0,0,0)
        _Mode ("Mode: 0 baked, 1 emissive, 2 vista, 3 glass", Float) = 0
        _EmissiveGain ("Emissive gain (mode 1)", Range(0, 50)) = 6
        _VistaLight ("Vista light (mode 2)", Range(0, 4)) = 0.6
        _RealtimeShare ("Additional lights: diffuse share on the baked shell", Range(0, 1)) = 0.35
        _EnvOcclusionKnee ("Atlas luminance at which the probe reflection is fully on", Range(0.01, 4)) = 0.6
        [HideInInspector] _SrcBlend ("Src", Float) = 1
        [HideInInspector] _DstBlend ("Dst", Float) = 0
        [HideInInspector] _ZWrite ("ZWrite", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _Metallic;
            half _Smoothness;
            half _HasNormal;
            half _HasMask;
            half _NormalStrength;
            half _Exposure;
            half4 _Finish;
            half _StageSurface;
            half _WorkshopSurface;
            float4 _SeatBounce;
            float4 _FoyerOrigin;
            half _Mode;
            half _EmissiveGain;
            half _VistaLight;
            half _RealtimeShare;
            half _EnvOcclusionKnee;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);   SAMPLER(sampler_BaseMap);
            TEXTURE2D(_NormalMap); SAMPLER(sampler_NormalMap);
            TEXTURE2D(_MaskMap);   SAMPLER(sampler_MaskMap);
            TEXTURE2D(_Light);     SAMPLER(sampler_Light);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv0        : TEXCOORD0;
                float2 uv1        : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv0        : TEXCOORD0;
                float2 uv1        : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                half3  normalWS   : TEXCOORD3;
                half4  tangentWS  : TEXCOORD4;
                half   fog        : TEXCOORD5;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(v.normalOS, v.tangentOS);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = n.normalWS;
                o.tangentWS = half4(n.tangentWS, v.tangentOS.w * GetOddNegativeScale());
                o.uv0 = TRANSFORM_TEX(v.uv0, _BaseMap);
                o.uv1 = v.uv1;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }


            // UVs stay with the shell through a quarter turn. Even the rubbed
            // edges and screw slots are measured in the tangent plane.
            void WorkshopJoinery(float2 uv, float3 tangent, float3 bitangent,
                                  inout half3 colour, inout half3 normal, inout half gloss)
            {
                float2 pixel = max(fwidth(uv), .0001);
                float footprint = max(pixel.x, pixel.y);
                bool stone = _WorkshopSurface == 4;
                bool guard = _WorkshopSurface == 2;
                bool steel = _WorkshopSurface == 3;
                float2 size = stone ? float2(1.24,.82) : guard ? float2(1,1) :
                              steel ? float2(.5,.5) : float2(.215,2);
                float lane = floor(uv.x / size.x);
                float2 cell = uv;
                if (stone) cell.x += floor(uv.y / size.y)*.62;
                else if (!guard && !steel) cell.y += frac(lane * .38197)*size.y;
                float2 d = (frac(cell / size + .5) - .5)*size;
                float2 edge = abs(d);
                if (steel || guard)
                {
                    // Follow the actual centres of the radial channels. At a
                    // crossing only the cross strap owns the fastener.
                    float2 a = abs(uv);
                    bool across = a.y > 3.57;
                    float inset = guard ? 3.816 : across ? 3.61 :
                                  a.x < 1 ? .885 : a.x < 3 ? 2.155 : 3.605;
                    float2 along = across ? a.yx : a;
                    float2 q = float2(along.x-inset, frac(along.y*2+.5)*.5-.25);
                    float r = length(q);
                    float head = saturate((.014-r)/footprint+.5)*saturate(.023/footprint);
                    float seat = saturate((.021-r)/footprint+.5)*saturate(.042/footprint);
                    float slot = saturate((.002-abs(q.x+.53*q.y))/footprint+.5);
                    float ridge = abs(q.x) - (guard ? .131 : .017);
                    float polished = saturate(1-abs(ridge)/(.004+footprint))*saturate(.009/footprint);
                    float gap = guard ? saturate((.004-abs(d.y))/pixel.y+.5)*saturate(.008/pixel.y) : 0;
                    colour *= 1-.71*seat-.42*gap+.35*polished;
                    colour += head * half3(.32,.225,.12)*(1-.87*slot);
                    gloss = saturate(gloss + .2*head + .1*polished);
                    float2 slope = clamp(q*64,-1,1) * (head-.45*seat);
                    slope = (across ? slope.yx : slope)*sign(uv);
                    normal = normalize(normal + .34*(tangent*slope.x+bitangent*slope.y));
                    return;
                }
                float w = stone ? .005 : .0025;
                float2 joint = saturate((w-edge)/pixel+.5)*saturate(2*w/pixel);
                float2 lip = saturate(1-abs(edge-w*1.75)/(w+pixel))*saturate(3*w/pixel);
                float seed = frac(dot(floor(cell/size),float2(.618,.413)))-.5;
                float wear = saturate(1-min(edge.x,edge.y)/(stone ? .046 : .022));
                float2 fastener = edge-float2(.036,.05);
                float pin = stone ? 0 : saturate((.006-length(fastener))/footprint+.5)*saturate(.012/footprint);
                colour *= (1+seed*half3(.205,.161,.128))*(1-.69*max(joint.x,joint.y)-.55*pin);
                colour *= 1 + wear*(stone ? -.15 : .09);
                gloss = saturate(gloss + .063*seed+.099*wear-.11*max(joint.x,joint.y));
                float2 slope = sign(d)*lip;
                normal = normalize(normal - .39*(tangent*slope.x + bitangent*slope.y));
            }

            // Deck UVs are metres, with V following the grain. Compute the footprint
            // before wrapping so that filtering survives a board end or atlas split.
            void StageBoards(float2 uv, inout half3 colour, inout half3 normal, inout half gloss)
            {
                float2 pixel = max(fwidth(uv), .0001);
                float row = floor(uv.x / .195);
                float span = 2.25 + .34 * floor(frac(row * .2561) * 4);
                float start = uv.y + span * frac(row * .413);
                float2 size = float2(.195, span);
                float2 d = (frac(float2(uv.x, start) / size + .5) - .5) * size;
                float2 edge = abs(d);
                float2 seam = saturate((.00265 - edge) / pixel + .5) * saturate(.0053 / pixel);
                float2 bevel = saturate(1 - abs(edge - .004) / (.003 + pixel)) * saturate(.007 / pixel);
                float joint = max(seam.x, seam.y);
                float variation = frac(row * .618 + floor(start / span) * .377) - .5;
                float2 peg = (edge - float2(.038,.049)) * float2(1,1.24);
                float nail = saturate((.005 - length(peg)) / max(pixel.x,pixel.y) + .5)
                           * saturate(.009 / max(pixel.x,pixel.y));
                colour *= (1 + variation * half3(.195,.16,.119)) * (1 - .67*joint - .44*nail);
                normal.xz -= sign(d) * bevel * .29;
                normal = normalize(normal);
                // Paired wheel runs from each wing stop short of the central arch.
                float path = abs(abs(uv.y - 3.57) - .35);
                float wear = (1 - smoothstep(.009,.042 + pixel.y,path)) * saturate(.058/pixel.y)
                           * smoothstep(1.8,3.1,abs(uv.x)) * (1 - smoothstep(10,11.4,abs(uv.x)));
                wear *= .63 + .22*sin(uv.x*4.1) + .15*sin(uv.x*17 + uv.y*72);
                colour *= 1 - .27*wear;
                gloss = saturate(gloss + .13*wear + .055*variation - .26*joint - .17*nail);
            }

            half ScoreInk(float2 uv)
            {
                // The open leaves have full 0..1 UVs. Keep a blank margin at the fold.
                float2 fw = fwidth(uv);
                float y = frac(uv.y * 5) - .5;
                float rule = abs(frac(y * 12 + .5) - .5);
                float staff = (1 - smoothstep(.05,.05 + fw.y*42,rule)) * step(abs(y),.20);
                float x = frac(uv.x * 11) - .5;
                float tone = floor(frac(floor(uv.x*11)*.369 + floor(uv.y*5)*.76)*9) - 4;
                float dy = y - tone/24;
                float note = 1 - smoothstep(.8,1.35,length(float2(x*6,dy*17)));
                float stem = step(abs(x-.124),.029) * step(abs(dy-.113),.126);
                float margin = step(abs(uv.x-.5),.428) * step(abs(uv.y-.5),.395);
                return margin * max(.32*staff,.88*max(note,stem)) * (1-smoothstep(.009,.038,fw.y));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // Stagger the grain as well as the joints. Preserve derivatives across
                // a board change so that filtering does not leave a blurred stripe.
                float2 sampleUV = i.uv0;
                float2 du = ddx(sampleUV), dv = ddy(sampleUV);
                if (_StageSurface == 1)
                    sampleUV.y += frac(floor(sampleUV.x / .195) * .38197);
                float2 workshopUV = i.uv0;
                if (_WorkshopSurface == 1 || _WorkshopSurface == 5)
                {
                    workshopUV *= _WorkshopSurface == 1 ? float2(1,2.8) : float2(1.2,2.8);
                    sampleUV.y += frac(floor(workshopUV.x/.215)*.38197);
                }
                half4 baseSample = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, sampleUV, du, dv);
                half3 albedo = baseSample.rgb * _BaseColor.rgb;
                half alpha = baseSample.a * _BaseColor.a;

                if (_Mode > 0.5h && _Mode < 1.5h)   // emissive
                {
                    half3 e = albedo * _EmissiveGain * _Exposure;
                    return half4(MixFog(e, i.fog), 1);
                }
                if (_Mode > 1.5h && _Mode < 2.5h)   // vista
                {
                    half3 c = albedo * _VistaLight * _Exposure;
                    return half4(MixFog(c, i.fog), 1);
                }

                half4 mask = _HasMask > 0.5h ? SAMPLE_TEXTURE2D_GRAD(_MaskMap, sampler_MaskMap, sampleUV, du, dv) : half4(1, 1, 1, 1);
                // BC4 slots store the original smoothness alpha in R. Their source
                // metal and ambient-occlusion channels are constant black and white.
                if (_HasMask > 1.5h) mask = half4(0, 1, 0, mask.r);
                half metallic = saturate(mask.r * _Metallic);
                half occlusion = mask.g;
                half smoothness = saturate(mask.a * _Smoothness);

                // Keep the authored wear mask. Tighten the highlight on polished
                // stone and varnished wood, leave the pile dry even at glancing angles.
                half stone = saturate(_Finish.x), timber = _Finish.y, pile = saturate(_Finish.z), brass = _Finish.w;
                // The foyer paving repeats two diamonds on each diagonal. Filter
                // the joints over a pixel so that they disappear at grazing angles.
                if (_Finish.x > 1.5h)
                {
                    float2 tile = float2(i.uv0.x+i.uv0.y, i.uv0.x-i.uv0.y)*2;
                    float2 d = frac(tile)-.5;
                    float joint = min(abs(d.x),abs(d.y));
                    float width = max(.001,max(fwidth(tile.x),fwidth(tile.y)));
                    half mortar = saturate((.005 + .5*width-joint)/width)*saturate(.014/width);
                    half lip = saturate((.012-joint)/width)*saturate(.025/width);
                    albedo *= 1 - .48h*mortar + .12h*lip*sign(abs(d.x)<abs(d.y)?d.x:d.y);
                    smoothness *= 1 - .77h*mortar;
                }
                if (_Finish.z > 1.5h)
                {
                    // Two fine selvedge threads follow the folded UV, including
                    // the risers. Suppress fibres below the camera's sampling limit.
                    float2 uv = i.uv0;
                    float2 fw = max(fwidth(uv),.0001);
                    float edgeDist = abs(frac(uv.x)-.5);
                    float stitch = abs(abs(edgeDist-.337)-.009);
                    half piping = saturate((.002+.5*fw.x-stitch)/fw.x)*saturate(.006/fw.x);
                    half nap = abs(frac(uv.y*185)-.5)-.25;
                    albedo *= 1 + nap*.52h*saturate(1-fw.y*340);
                    albedo = lerp(albedo,half3(.44h,.217h,.074h),piping*.67h);
                }
                if (_Finish.z > .5h && _Finish.z < 1.5h)
                {
                    // Fade the short crossing threads before they alias in motion.
                    float2 stitch = i.uv0*124;
                    float2 visibility = saturate(1 - 2*fwidth(stitch));
                    float2 warp = abs(frac(stitch)-.5) - .25;
                    albedo *= .83 + .48*dot(warp,visibility);
                }
                half polish = saturate(stone*.76h + timber*.54h + brass*.6h);
                smoothness = lerp(smoothness, .35h + .58h*smoothness, polish);
                smoothness = lerp(smoothness, min(.19h,smoothness), pile);
                // Lift the fine variation already present in the grain and gilt
                // thread. Tint stays multiplicative so the same carpet can be reused.
                half value = dot(baseSample.rgb,half3(.27h,.61h,.12h));
                albedo *= 1 + timber*(value-.16h)*.84h + pile*(value-.17h)*.73h;
                albedo *= 1 - .11h*pile;
                half3 n = normalize(i.normalWS);
                if (_HasNormal > 0.5h)
                {
                    half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(_NormalMap, sampler_NormalMap, sampleUV, du, dv), _NormalStrength);
                    half3 t = normalize(i.tangentWS.xyz);
                    half3 b = cross(n, t) * i.tangentWS.w;
                    n = normalize(mul(nTS, half3x3(t, b, n)));
                }

                if (_StageSurface == 1 && i.normalWS.y > .99)
                    StageBoards(i.uv0, albedo, n, smoothness);
                if (_StageSurface == 2)
                    albedo *= 1 - ScoreInk(i.uv0);

                if (_WorkshopSurface > 0 && (_WorkshopSurface != 4 || i.normalWS.y > .99))
                {
                    if (_WorkshopSurface == 4) workshopUV *= 1.2;
                    float3 axis = normalize(i.tangentWS.xyz);
                    WorkshopJoinery(workshopUV, axis, cross(normalize(i.normalWS),axis)*i.tangentWS.w,
                                     albedo, n, smoothness);
                }

                // Broaden highlights only where the normal varies across a pixel.
                float3 dx = ddx(n), dy = ddy(n);
                smoothness *= 1 - .34 * saturate((dot(dx,dx) + dot(dy,dy)) * .55);
                float3 viewWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half3 baked = SAMPLE_TEXTURE2D(_Light, sampler_Light, i.uv1).rgb;
                // A thin welt can be narrower than one LightUV texel. Use the
                // measured house bounce on the seats, tapering off at the feet.
                if (_SeatBounce.r > 0)
                {
                    float height = i.positionWS.y - _SeatBounce.w;
                    half weight = smoothstep(.1, .48, height) * (1 - smoothstep(.88, .97, height));
                    half sky = saturate(.74h + .26h * n.y);
                    baked = max(baked, (half3)_SeatBounce.rgb * (weight * sky));
                }
                half bakedLum = dot(baked, half3(0.2126h, 0.7152h, 0.0722h));

                // Preserve the warm key, letting low irradiance read as cooler bounce.
                half recess = 1 - smoothstep(.08h, .86h, bakedLum);
                baked *= 1 - recess*half3(.21h,.14h,.048h);
                BRDFData brdf;
                InitializeBRDFData(albedo, metallic, half3(0, 0, 0), smoothness, alpha, brdf);

                // diffuse: the Blender bake (incoming light) x albedo
                half3 color = (_Mode > 2.5h) ? half3(0, 0, 0) : brdf.diffuse * baked * occlusion;

                // specular from the probe, occluded where the bake says it is dark
                half envOcc = saturate(bakedLum / _EnvOcclusionKnee) * occlusion;
                half3 reflectVector = reflect(-viewWS, n);
                half NoV = saturate(dot(n, viewWS));
                half fresnelTerm = Pow4(1.0h - NoV);
                float2 screenUV = GetNormalizedScreenSpaceUV(i.positionCS);
                half3 env = GlossyEnvironmentReflection(reflectVector, i.positionWS, brdf.perceptualRoughness, 1.0h, screenUV);
                half3 reflected = EnvironmentBRDFSpecular(brdf, fresnelTerm) * env * envOcc;
                color += reflected * (1 + polish*.74h - pile*.85h);
                // Velvet retroreflection picks up the colour of the fibres. An
                // unlit recess cannot glow merely because it is viewed edge-on.
                half grazing = (1-NoV)*(1-NoV);
                color += baked * albedo * pile * grazing * .49h;
                color += baked * albedo * brass * (.075h + .16h*grazing);

                // gameplay (additional) lights: GGX specular plus a share of their diffuse (their wall light is baked)
                #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = screenUV;
                LIGHT_LOOP_BEGIN(count)
                    Light light = GetAdditionalLight(lightIndex, i.positionWS, half4(1, 1, 1, 1));
                    half3 radiance = light.color * (light.distanceAttenuation * light.shadowAttenuation) * saturate(dot(n, light.direction));
                    color += radiance * (brdf.diffuse * _RealtimeShare + brdf.specular * DirectBRDFSpecular(brdf, n, light.direction, viewWS));
                LIGHT_LOOP_END
                #endif

                color *= _Exposure;
                if (_FoyerOrigin.w > .5)
                {
                    float3 p = i.positionWS - _FoyerOrigin.xyz;
                    // Falloff from the chandelier across the runner, fading under
                    // the stairs. Work with the baked light so recesses stay dark.
                    float2 f = float2(p.x*.36, (p.z+.45)*.24);
                    float pool = exp2(-dot(f,f)*1.65);
                    float floorWeight = saturate(n.y) * (1-smoothstep(.25,1.6,abs(p.y)));
                    float side = smoothstep(1.75,4.8,abs(p.x));
                    color *= 1 - side * half3(.23,.20,.14) * (1-smoothstep(1,4,p.y));
                    color += color * pool * floorWeight * half3(.44,.26,.10);
                    // TicketGate plinth, 898 x 598 mm. A tight contact edge
                    // and a broader shadow stay on the floor as the eye moves.
                    float2 foot = abs(p.xz - float2(0,2.30)) - float2(.449,.299);
                    float gap = length(max(foot,0));
                    color *= 1 - floorWeight*(.55*exp2(-gap*28) + .31*exp2(-gap*5));
                    float2 caseDist = (p.xz-float2(0,2.3))*float2(1.3,1.8);
                    float counter = saturate(1-dot(caseDist,caseDist))*smoothstep(.03,.25,p.y);
                    color *= 1 + counter*half3(.95,.68,.38);
                    // Compress the north wall's hot bounce, keeping stone seams
                    // and the ticket cabinet legible beneath the chandelier.
                    float wall = smoothstep(3.95,4.79,p.z)*(1-smoothstep(3.4,5.6,p.y));
                    half lum = dot(color, half3(.2126,.7152,.0722));
                    color /= 1 + wall*(.24 + .74*lum);
                    // The chandelier is too small to survive the probe's rough
                    // mips. Model its broad reflected highlight on the ground tiles.
                    float3 toKey = float3(2,4.18,3.7)-p;
                    float alignment = saturate(dot(normalize(toKey),reflectVector));
                    half lobe = exp2((alignment-1)*lerp(34,108,smoothness));
                    color += half3(.47h,.29h,.14h)*lobe*floorWeight*stone*envOcc*(.36h+grazing);
                }
                half outAlpha = (_Mode > 2.5h) ? saturate(alpha + fresnelTerm * 0.5h) : 1.0h;
                return half4(MixFog(color, i.fog), outAlpha);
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
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };

            float4 ShadowVert(Attributes v) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(v.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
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
            struct Attributes { float4 positionOS : POSITION; };
            float4 DepthVert(Attributes v) : SV_POSITION { return TransformObjectToHClip(v.positionOS.xyz); }
            half DepthFrag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
