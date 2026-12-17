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
        [HideInInspector] _TheatreOrigin ("Room centre / lighting rig", Vector) = (0,0,0,0)
        [HideInInspector] _FoyerOrigin ("Foyer centre / active", Vector) = (0,0,0,0)
        [HideInInspector] _ReflectionTex ("Polished stone", 2D) = "black" {}
        [HideInInspector] _ReflectionOn ("Reflection weight", Float) = 0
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
            float _ReflectionOn;
            half _StageSurface;
            half _WorkshopSurface;
            float4 _SeatBounce;
            float4 _FoyerOrigin;
            float4 _TheatreOrigin;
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
            #include "SHD_C7_Daybreak.hlsl"
            TEXTURE2D(_ReflectionTex); SAMPLER(sampler_ReflectionTex);
            float4 _ReflectionTex_TexelSize;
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

            // Brushed stone, not a second wet street. The image shears slightly at
            // tile joints; a wide vertical lobe leaves lamps visible, text illegible.
            half3 C7TileImage(float2 screen, float2 tile, float2 norm)
            {
                float2 centre = floor(tile+.5);
                float2 jitter = float2(C7Hash(centre),C7Hash(centre.yx+37))-.5;
                float2 uv = float2(1-screen.x,screen.y) + jitter*.005 + clamp(norm,-.3,.3)*.026;
                float2 s = max(abs(_ReflectionTex_TexelSize.xy),float2(.0013,.0024))*float2(1.36,2.04);
                half3 image = 0;
                [unroll] for (int j=-1; j<=1; j++)
                [unroll] for (int k=-1; k<=1; k++)
                {
                    float2 pos = saturate(uv + float2(j,k)*s);
                    half3 tap = SAMPLE_TEXTURE2D_LOD(_ReflectionTex,sampler_ReflectionTex,pos,0).rgb;
                    image += min(tap,3.7) * ((2-abs(j))*(2-abs(k))*.0625);
                }
                return image;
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

                float3 roomPosition = i.positionWS - _TheatreOrigin.xyz;
                bool bonded = _WorkshopSurface >= 6 && abs(i.normalWS.z) > .98 && abs(roomPosition.z) > 1.38;
                if (bonded)
                    C7Brick(roomPosition,normalize(i.normalWS),_WorkshopSurface == 7,albedo,n,smoothness);
                if (_WorkshopSurface > 0 && _WorkshopSurface < 6 && (_WorkshopSurface != 4 || i.normalWS.y > .99))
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
                // Local irradiance of fixed practicals, on opaque architecture only.
                // The two moving scenes, cue lamps, windows and clues retain their own light.
                if (_TheatreOrigin.w == 1)
                {
                    float3 p = i.positionWS - _TheatreOrigin.xyz;
                    float x = abs(p.x);
                    float wall = smoothstep(5.6,7.36,x);
                    float z = p.z;
                    // Nearest sconce, including the wider bay either side of the house centre.
                    float lampZ = z < -5.60 ? -7.25 : z < -1.525 ? -3.95 :
                                  z < 2.70 ? .90 : z < 6.15 ? 4.50 : z < 9.45 ? 7.80 : 11.10;
                    float2 wash = float2((z-lampZ)*1.13,(p.y-2.69)*.83);
                    float pool = exp2(-dot(wash,wash));
                    float2 key = float2(p.x*.30,(p.z-.8)*.21);
                    float aisle = exp2(-dot(key,key));
                    float front = smoothstep(7.5,12.8,z);
                    float lower = 1-smoothstep(1.5,4.0,p.y);
                    float under = exp2(-abs(p.y-3.27)*5)*wall;
                    color *= lerp(half3(.57,.56,.65),half3(1.04,.96,.91),front);
                    // Grazing light along the seat backs separates the ten rows.
                    float seat = lower*smoothstep(.12,.72,p.y)*(1-smoothstep(1.06,1.45,p.y));
                    color *= 1 + seat*pile*half3(1.38,.69,.42)*(.65+grazing);
                    color *= 1 - .46*under;
                    color *= 1 + wall*pool*half3(1.96,1.20,.54)
                               + lower*aisle*half3(1.15,.74,.38);
                    // Cross-light catches the folds and the piping without lifting the black stage.
                    float2 beam = float2((x-3.95)*.55,(p.y-4.4)*.35);
                    float rake = exp2(-dot(beam,beam))*front;
                    color += (color + .018*albedo)*rake*half3(1.42,.75,.39)*(.75+.55*abs(n.x));
                    color += envOcc*brass*half3(.18,.095,.031)*(.28+grazing)*(rake+pool*wall+aisle);
                }
                else if (_TheatreOrigin.w == 2)
                {
                    float3 p = i.positionWS - _TheatreOrigin.xyz;
                    float2 offset = (p.xz-float2(.1,.9))*float2(.31,.41);
                    float key = exp2(-dot(offset,offset));
                    float2 arch = float2(p.x*.32,(p.y-2.5)*.47);
                    float moon = exp2(-dot(arch,arch))*smoothstep(1,4.8,p.z);
                    float floorMask = saturate(n.y)*(1-smoothstep(.05,.45,p.y));
                    float apron = 1-smoothstep(-4.8,-2,p.z);
                    color *= half3(.43,.49,.65) + key*half3(1.55,.99,.55)
                           + moon*half3(.46,.78,1.48) + apron*half3(.59,.43,.31);
                    float3 lampDir = normalize(float3(-1.9,6.31,-2.5)-p);
                    float sheen = exp2(36*(saturate(dot(reflectVector,lampDir))-1));
                    // The fixed blue cross-light grazes the boards. Follow the
                    // normal and roughness of the oak so seams break up the streak.
                    float3 toBorder = float3(0,2.35,4.9)-p;
                    float2 err = normalize(toBorder).xy-reflectVector.xy;
                    float glint = exp2(-dot(err*float2(125,38),err)) * saturate(reflectVector.z);
                    float edge = smoothstep(2.1,4.4,p.z);
                    color *= 1 - floorMask*edge*.48;
                    color += floorMask*envOcc*glint*half3(.13,.22,.42)*(.25+smoothness);
                    color += floorMask*envOcc*(sheen*half3(.24,.135,.064)
                           + moon*half3(.027,.056,.115)*(.35+grazing));
                    if (_StageSurface == 1 && floorMask > .05)
                    {
                        // Walk the real floor: the gold under 108 leaves a
                        // narrow diagonal field, followed by an unlit interval.
                        // The moon only gives the apron a return farther upstage.
                        float reach = max(0,p.z+5);
                        float u = saturate(reach / 3.5);
                        float warmAxis = abs(p.x - (4.24 - reach*.46));
                        float warm = (1-smoothstep(.39+.42*u, .95+.59*u, warmAxis))
                                   * (1-smoothstep(1.34,4.26,reach));
                        float coolReach = smoothstep(-.78,4.03,p.z);
                        float coldAxis = p.x - (.31+.79*pow(1-coolReach,2));
                        float cool = exp2(-coldAxis*coldAxis/(.52+.60*coolReach))
                                   * coolReach;
                        float quiet = (1-max(warm,cool)) * (1-smoothstep(5.2,11.5,abs(p.x)));
                        color *= 1 - floorMask * .37 * quiet;
                        // Broad returns are anchored to scene coordinates, not
                        // the camera. Grain and seams modulate both reflections.
                        half3 amber = half3(.49,.198,.047)*(albedo*.84+.10)*warm;
                        half3 silver = half3(.090,.214,.400)*(.46+albedo*.94)*cool
                                     * (.74+.26*smoothness);
                        color += floorMask*envOcc*(amber+silver);
                    }
                    if (_StageSurface == 3 && i.normalWS.z > .96 && p.z < -4.91 && abs(p.x)<5.25)
                    {
                        float crown = 5.28+1.80*sqrt(saturate(1-p.x*p.x/30.8));
                        if (p.y < crown && p.y > .112) C7Daybreak(p.xy,p.z,viewWS,color);
                    }
                }
                else if (_TheatreOrigin.w == 3)
                {
                    float3 p = i.positionWS - _TheatreOrigin.xyz;
                    // The stair loses the pale overhead wash. One score is lit
                    // near the landing; down the aisle the podium and then the
                    // shaft borrow the focus in that order.
                    float3 sheet = (p-float3(-4.68,1.13,.91))*float3(1.00,1.38,1.6);
                    float score = exp2(-dot(sheet,sheet)*2.5);
                    float3 tread = (p-float3(-4.89,.07,-.76))*float3(.63,1.22,.70);
                    float railReturn = exp2(-dot(tread,tread)*1.5);
                    float3 desk = (p-float3(.8,1.0,1.249))*float3(.58,1.0,1.05);
                    float call = exp2(-dot(desk,desk)*1.15);
                    float3 door = (p-float3(4.35,3.10,1.70))*float3(.72,.86,.85);
                    float throat = exp2(-dot(door,door)*1.08);
                    color *= half3(.48,.53,.63) + score*half3(.78,.48,.18)
                        + railReturn*half3(.28,.18,.09) + call*half3(.60,.43,.21)
                        + throat*half3(.34,.51,.72);
                    if (_StageSurface == 2)
                        color += score*(albedo*.23)*half3(1,.77,.48);

                }
                else if (_TheatreOrigin.w == 4 || _TheatreOrigin.w == 5)
                {
                    float3 p = i.positionWS - _TheatreOrigin.xyz;
                    bool store = _TheatreOrigin.w == 5;
                    float x = p.x;
                    // Alternate sides of the catwalk, using the authored work lamps.
                    float2 nearLamp = x < -13.53 ? float2(-16.2,1.045) :
                                      x < -8.965 ? float2(-10.86,1.015) :
                                      x < -4.035 ? float2(-7.07,-1.015) :
                                      x < 1.64 ? float2(-1,.975) :
                                      x < 5.97 ? float2(4.28,-1.035) :
                                      x < 10.385 ? float2(7.66,.975) :
                                      x < 15.02 ? float2(13.11,1.055) : float2(16.93,1.005);
                    if (store) nearLamp = x < 0 ? float2(-4.0,p.z<.49?-.76:1.746)
                                               : float2(4.2,p.z<-.14?-1.54:1.251);
                    float2 q = (p.xz-nearLamp)*float2(.69,.81);
                    float blend = store ? smoothstep(.01,.32,abs(p.z-(x<0?.49:-.14))) :
                                  1-smoothstep(1.28,1.68,abs(p.x-nearLamp.x));
                    float pool = exp2(-dot(q,q))*blend;
                    float2 target = store ? float2(0,2.48) : float2(-7.25,1.42);
                    float2 jamb = (p.xz-target)*float2(.65,.89);
                    float spill = exp2(-dot(jamb,jamb));
                    float warm = store ? 1-smoothstep(-3,0,p.x) : 1-smoothstep(.8,2.8,abs(x+10.86));
                    half3 tint = lerp(half3(.77,.99,1.32),half3(1.49,1.03,.58),warm);
                    color *= half3(.52,.60,.71) + pool*tint + spill*half3(1.42,.85,.36);
                    color *= .65+.35*smoothstep(.0,.26,p.y) + .30*saturate(n.y);
                    if (!store && (_WorkshopSurface == 5 || bonded))
                    {
                        // Amber spill through the two real wing doors, drawn across
                        // the deck at an angle. The cool cart and the distant warm
                        // loading bay form two separate planes behind the pin rail.
                        float reach = max(0,p.z+1.425);
                        float offset = abs(abs(p.x)-15.5+reach*.61);
                        float width = 1.066 + reach*.052;
                        float sweep = 1-smoothstep(width-.14,width+.13+reach*.11,offset);
                        float lintel = 1-smoothstep(1.38,2.18,p.y+.27*reach);
                        float strength = sweep*lintel*exp2(-reach*.54);
                        if (bonded && p.z > 0)
                        {
                            float packing = abs(p.x-13.29);
                            strength *= max(smoothstep(.45,.67,packing),smoothstep(.36,.65,p.y));
                        }
                        color += (albedo+.064)*half3(.90,.41,.133)*strength;
                    }
                    if (bonded)
                    {
                        float panel = C7WallShade(p);
                        // Pools fall away between real work lights. Keep a dark
                        // reveal at the ceiling and around the load-bearing knees.
                        float dx = p.x-nearLamp.x;
                        float y = p.y - (2.14-.12*min(2,abs(dx)));
                        float cone = exp2(-dx*dx*(.38+.83*saturate(y+.25)) - y*y*.58);
                        float direct = saturate(p.z*nearLamp.y);
                        float passageGlow = saturate(1 - abs(p.x + 7.25)*.61);
                        color *= panel * (.76 + .48*direct*cone + .20*passageGlow);
                        color += .035*direct*cone*panel*tint*saturate(.5+n.y);
                        // Soft cross-bounce from the north practical above the
                        // cart. Retain the relief in the former dead black bay.
                        float2 bounce = float2((p.x-6.71)*.49,(p.y-1.39)*.84);
                        float raking = exp2(-dot(bounce,bounce))*saturate(-p.z);
                        color += albedo*panel*half3(.073,.092,.132)*raking;
                        color *= 1 - .12*smoothstep(2.11,3.17,p.y);
                    }
                    if (_WorkshopSurface == 5)
                    {
                        float3 dir = normalize(float3(nearLamp.x,2.77,nearLamp.y)-p);
                        float lobe = exp2((saturate(dot(dir,reflectVector))-1)*64);
                        float gap = store ? 4.75-abs(p.x) : 1.425-abs(p.z);
                        color += .21*envOcc*smoothness*lobe*tint*blend;
                        color *= 1-.59*exp2(-max(gap,0)*4);
                    }
                }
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
                    // The two stair cheeks are flush marble. Inlay follows the six
                    // individual panels and stops below the slanting handrail.
                    float along = p.z;
                    float bay = along < .22 ? -.15 : along < 1.18 ? .70 :
                                along < 2.14 ? 1.66 : along < 3.10 ? 2.62 :
                                along < 3.984 ? 3.542 : 4.412;
                    float halfSpan = bay < 0 ? .37 : bay < 3 ? .48 : bay < 4 ? .442 : .428;
                    float top = min(3.055,.625*(along+1.05)-.091);
                    float margin = min(halfSpan-abs(along-bay),min(p.y-.137,top-p.y));
                    float2 local = float2(along-bay,p.y-.5*(min(3.055,.625*(bay+1.05)-.091)+.137));
                    float diamond = abs(local.x)+abs(local.y)*.65;
                    float fillet = min(abs(diamond-.15),abs(margin-.11));
                    float aa = max(.001,fwidth(fillet));
                    float gilt = saturate((.008+.5*aa-fillet)/aa)*saturate(.032/aa);
                    float cheek = (1-smoothstep(.006,.014,abs(abs(p.x)-4.934)))*smoothstep(.05,.08,margin);
                    float enamel = 1-smoothstep(.11,.12,diamond);
                    color *= 1 - cheek*(.33*exp2(-abs(margin-.07)*21)+.09);
                    color = lerp(color,color*half3(.045,.23,.214),cheek*enamel);
                    color = lerp(color,half3(.54,.29,.078)*(.62+grazing),cheek*gilt);
                    // Ring of lamplight reflected in polished paving. Keep the
                    // runner matte. Normal variation and grout interrupt the glint.
                    if (_Finish.x > 1.5 && floorWeight > .01)
                    {
                        float2 q = p.xz-float2(2,3.7);
                        float2 lowerRing = q+reflectVector.xz*(4.8/max(.08,reflectVector.y));
                        float2 upperRing = q+reflectVector.xz*(5.3/max(.08,reflectVector.y));
                        float a = length(lowerRing)-1;
                        float b = length(upperRing)-.54;
                        float bloom = exp2(-a*a*2.7)+.52*exp2(-b*b*4.5);
                        float2 gleam = abs(p.xz)-float2(3.27,4.65);
                        float3 lamp = normalize(float3(3.27,2.71,4.74)-float3(abs(p.x),p.y,p.z));
                        float3 reflectedRay = float3(sign(p.x)*reflectVector.x,reflectVector.yz);
                        float2 delta = lamp.xy-reflectedRay.xy;
                        float streak = exp2(-dot(delta*float2(210,52),delta))*saturate(reflectVector.z);
                        // Fade to the authored gleam before OperaMarbleView stops rendering.
                        float reach = abs(GetCameraPositionWS().z - _FoyerOrigin.z);
                        float mirror = saturate(_ReflectionOn) * (1 - smoothstep(8.0,9.22,reach));
                        color += (1-.73*mirror)*floorWeight*envOcc*half3(.58,.33,.135)*streak*smoothness;
                        float reflectedWall = exp2(-dot(gleam,gleam)*.41);
                        color += (1-.82*mirror)*envOcc*floorWeight*smoothness*half3(.64,.39,.17)*
                                 (bloom*(.18+grazing) + .18*reflectedWall);
                        color *= 1-.41*smoothstep(3.5,4.98,abs(p.x));
                        if (mirror > 0)
                        {
                            float2 tile = float2(i.uv0.x+i.uv0.y,i.uv0.x-i.uv0.y)*2;
                            float2 d = abs(frac(tile)-.5);
                            float joint = min(d.x,d.y);
                            float seam = C7Rule(joint,.008,max(.001,fwidth(joint)));
                            half3 image = C7TileImage(screenUV,tile,n.xz);
                            float stroke = C7Wash(p.xz*float2(4,12));
                            float tilePolish = .74+.19*C7Hash(floor(tile+.5))+.17*stroke;
                            float sheen = (.105+.268*grazing)*tilePolish*(1-.87*seam);
                            color = lerp(color,image,mirror*sheen*floorWeight);
                        }
                    }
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
