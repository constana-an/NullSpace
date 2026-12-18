// Campaign-only opaque masonry. The original URP packed maps, lightmaps,
// cast shadows, SSAO, and fog remain in use. No screen colour or depth taps.
Shader "NullSpace/Opera/CourtMasonry"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Colour", Color) = (1,1,1,1)
        [Normal] _BumpMap("Normal", 2D) = "bump" {}
        _BumpScale("Strength", Float) = 1
        _MetallicGlossMap("Metallic and gloss", 2D) = "white" {}
        _OcclusionMap("Occlusion", 2D) = "white" {}
        _OcclusionStrength("Occlusion strength", Range(0,1)) = 1
        _Smoothness("Smoothness", Range(0,1)) = .5
        [HideInInspector] _Metallic("Metallic", Float) = 0
        [HideInInspector] _Cull("Cull", Float) = 2
        [HideInInspector] _ZWrite("Z write", Float) = 1
        [HideInInspector] _Surface("Surface", Float) = 0
        [HideInInspector] _Cutoff("Cutoff", Float) = .5
        [HideInInspector] _AlphaToMask("Coverage", Float) = 0
        [HideInInspector] _DetailAlbedoMap("Detail", 2D) = "linearGrey" {}
        [HideInInspector] _Parallax("Parallax", Float) = 0
        [HideInInspector] _SpecColor("Specular", Color) = (.2,.2,.2,1)
        [HideInInspector] _EmissionColor("Emission", Color) = (0,0,0,0)
        [HideInInspector] _ClearCoatMask("Coat", Float) = 0
        [HideInInspector] _ClearCoatSmoothness("Coat gloss", Float) = 0
        [HideInInspector] _DetailAlbedoMapScale("Albedo scale", Float) = 1
        [HideInInspector] _DetailNormalMapScale("Normal scale", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "CourtForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex LitPassVertex
            #pragma fragment CourtFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            // All selected stone surfaces carry this same set of maps.
            #define _NORMALMAP 1
            #define _METALLICSPECGLOSSMAP 1
            #define _OCCLUSIONMAP 1
            // Match SanctuaryPipeline's clustered reflection probes.
            #if defined(_CLUSTER_LIGHT_LOOP)
                #define _REFLECTION_PROBE_BLENDING 1
                #define _REFLECTION_PROBE_BOX_PROJECTION 1
            #endif
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

            // Cinematic v2 (SanctuaryLook sets these globals; 0 in every other context = the old look).
            float _SanctuaryV2Masonry, _SanctuaryV2Haze, _SanctuaryV2Detail;
            // Scupper spouts on the court street wall (SanctuaryCourtWall): x west, x east, spout soffit y, wall z.
            float4 _SanctuaryV2Scuppers;
            float _SanctuaryV2Rain;   // streak/puddle gain from Look.json (masonryRain)
            // Packed CC0 detail (ambientCG Concrete012): R albedo ratio, G roughness offset, BA normal XY. Linear.
            TEXTURE2D(_SanctuaryV2DetailMap); SAMPLER(sampler_SanctuaryV2DetailMap);

            half4 DetailTap(float2 uv)
            {
                // Two incommensurate scales so the 1.7 m tile never repeats visibly across an ashlar field.
                half4 a = SAMPLE_TEXTURE2D(_SanctuaryV2DetailMap,sampler_SanctuaryV2DetailMap,uv*.59);
                half4 b = SAMPLE_TEXTURE2D(_SanctuaryV2DetailMap,sampler_SanctuaryV2DetailMap,float2(uv.y,-uv.x)*1.83+.37);
                return lerp(a,b,.38h);
            }

            // Triplanar detail: returns R/G in xy and a world-space normal offset in zw/w via out param.
            half2 Detail(float3 p, half3 n, out half3 dn)
            {
                half3 w = pow(abs(n),4); w /= w.x+w.y+w.z;
                half4 x = DetailTap(p.zy), y = DetailTap(p.xz), z = DetailTap(p.xy);
                half2 nx = x.zw*2-1, ny = y.zw*2-1, nz = z.zw*2-1;
                dn = half3(0,nx.y,nx.x)*w.x + half3(ny.x,0,ny.y)*w.y + half3(nz.x,nz.y,0)*w.z;
                return x.xy*w.x + y.xy*w.y + z.xy*w.z;
            }

            float Hash3(float3 c)
            {
                c = frac(c*float3(.1031,.1030,.0973));
                c += dot(c,c.yxz+33.33);
                return frac((c.x+c.y)*c.z);
            }

            float ValueNoise(float3 x)
            {
                float3 i = floor(x), f = frac(x);
                f = f*f*(3-2*f);
                return lerp(lerp(lerp(Hash3(i),Hash3(i+float3(1,0,0)),f.x),
                                 lerp(Hash3(i+float3(0,1,0)),Hash3(i+float3(1,1,0)),f.x),f.y),
                            lerp(lerp(Hash3(i+float3(0,0,1)),Hash3(i+float3(1,0,1)),f.x),
                                 lerp(Hash3(i+float3(0,1,1)),Hash3(i+float3(1,1,1)),f.x),f.y),f.z);
            }

            // Weathering for the water court only (z below the street arch): broad tonal patches so
            // large ashlar fields stop reading as one flat colour, rain streaks under ledges, and a
            // darker, damper band above each walking level. Albedo and gloss only; geometry untouched.
            void Weather(float3 p, half3 n, inout SurfaceData stone)
            {
                half amount = _SanctuaryV2Masonry * (1-smoothstep(11.5,13.5,p.z));
                if (amount <= 0) return;
                half wall = 1-abs(n.y);
                if (_SanctuaryV2Detail > 0)
                {
                    half3 unused;
                    half2 d = Detail(p,n,unused);
                    half k = amount*_SanctuaryV2Detail;
                    stone.albedo *= 1 + k*(d.x-.5h)*4.2h;          // grain std ≈ ±15 %
                    stone.smoothness = saturate(stone.smoothness - k*(d.y-.5h)*1.1h);
                }
                float broad = ValueNoise(p*.31) * .62 + ValueNoise(p*.93+7.1) * .38;
                half tone = lerp(.84h,1.09h,broad);
                stone.albedo *= lerp(1,tone,amount);
                // Streaks: stretched noise, strongest on walls a little below each coping line.
                float streakN = ValueNoise(float3(p.x*2.3+p.z*2.3,p.y*.22,p.z*.4+p.x*.4));
                half streak = smoothstep(.52,.86,streakN) * wall;
                stone.albedo *= 1 - amount*.22h*streak;
                stone.smoothness = lerp(stone.smoothness, stone.smoothness*.75h, amount*streak);
                // Soiled foot of each wall above the court paving (y≈-4.5), the stair landing (1.5) and the upper deck (7.4).
                float foot = min(min(abs(p.y+4.45),abs(p.y-1.55)),abs(p.y-7.45));
                half grime = (1-smoothstep(.05,.85,foot)) * wall * (.6+.4*ValueNoise(p*1.7));
                stone.albedo *= lerp(half3(1,1,1),half3(.74,.76,.75),amount*grime);
                // Trodden centres of horizontal surfaces are slightly polished, edges matte.
                half up = saturate(n.y);
                // Rain from the two scuppers: a dark, glossier streak that widens and fades down the ashlar, and a
                // shallow puddle where the east spout lands on the landing (the west one falls into the slot).
                float4 sc = _SanctuaryV2Scuppers;
                if (sc.w != 0)
                {
                    float onWall = smoothstep(.6,.9,-(float)n.z) * (1-smoothstep(.12,.45,abs(p.z-sc.w)));
                    float below = sc.z - p.y;
                    // fine vertical runnels: high-contrast stretched noise, so the streak has edges the eye can hold
                    float runnel = ValueNoise(float3(p.x*26.0, p.y*.18, 3.1))*.65 + ValueNoise(float3(p.x*9.0, p.y*.4, 5.7))*.35;
                    float stripes = smoothstep(.28,.62,runnel);
                    float w = .06 + .032*max(below,0.0);
                    float fall = smoothstep(0.0,.25,below) * (1-smoothstep(3.5,7.5,below));
                    float dxW = (p.x - sc.x)/w, dxE = (p.x - sc.y)/w;
                    float wet = saturate(max(exp(-dxW*dxW), exp(-dxE*dxE)) * fall * onWall * stripes * (float)amount * _SanctuaryV2Rain);
                    // Darken the diffuse firmly and raise gloss only a little: at the grazing angles this wall is seen
                    // from, a glossy streak mirrors the bright sky and cancels its own darkening.
                    // pale calcite fringe just outside the wet core
                    float coreW = exp(-dxW*dxW*.45), coreE = exp(-dxE*dxE*.45);
                    float fringe = saturate((max(coreW,coreE) - max(exp(-dxW*dxW*1.6), exp(-dxE*dxE*1.6))) * fall * onWall
                                            * (float)amount * _SanctuaryV2Rain * .35);
                    stone.albedo = stone.albedo * (half3)lerp(float3(1,1,1),float3(.42,.46,.49),wet);
                    stone.albedo = (half3)lerp((float3)stone.albedo, float3(.86,.84,.78), fringe*.45);
                    stone.smoothness = (half)lerp((float)stone.smoothness,.6,wet*.45);
                    // puddle under the east spout tip (spout reaches .62 m out, falls ~.25 m further)
                    float2 q = float2(p.x-sc.y, p.z-(sc.w-.86));
                    half pool = smoothstep(.75h,.95h,up) * (1-smoothstep(1.2,1.9,abs(p.y-1.5)*10+1.2))
                              * (1-smoothstep(.35,.85,length(q*float2(.8,1.15)) + .18*ValueNoise(float3(p.xz*2.3,7))));
                    pool = saturate(pool*amount*_SanctuaryV2Rain);
                    stone.albedo *= lerp(half3(1,1,1),half3(.55,.6,.64),pool);
                    stone.smoothness = lerp(stone.smoothness,.88h,pool);
                }
                // SanctuaryLook tags the dark substructure stone with _Parallax = 2 (this pass has no parallax map).
                // Its walls stay dark, but where it was laid as court paving it reads as a hole in the floor once the
                // low sun shades it: warm it to the pale limestone of the neighbouring flags.
                // Honed wall faces under the detail normals break the sky reflection into cold sparkle (portal piers).
                stone.smoothness = lerp(stone.smoothness, min(stone.smoothness,.55h), amount*smoothstep(.6h,.9h,wall));
                if (_Parallax > 1.5h)
                {
                    half pave = amount*smoothstep(.75h,.95h,up);
                    half3 lift = _Parallax > 2.5h ? half3(1.42,1.32,1.16) : half3(1.62,1.42,1.16);
                    stone.albedo *= lerp(half3(1,1,1),lift,pave);
                    // Terrace soffits over the court arcades (approved arcade round): the substructure seen from
                    // below only gets ambient light, so lift it a little toward the coping stone of the new beams.
                    if (_Parallax < 2.5h)
                    {
                        half soffit = amount*smoothstep(.75h,.95h,-n.y);
                        stone.albedo *= lerp(half3(1,1,1),half3(1.95,1.82,1.6),soffit);
                    }
                }
                stone.smoothness = lerp(stone.smoothness, saturate(stone.smoothness+.08h*(ValueNoise(p*.6)-.3h)), amount*up);
            }

            float Pool(float2 delta)
            {
                return exp2(-dot(delta,delta));
            }

            half3 MasonryBounce(float3 p, half3 n)
            {
                half up = saturate(n.y);
                half wall = 1-abs(n.y);
                half3 bounce = 0;
                // Three storeys of the water court. Sky grazes the exposed side of
                // the voussoirs, while the reflected water reaches the spring line.
                float court = (1-smoothstep(10,14,p.z)) * smoothstep(-19,-13,p.x);
                if (court > 0)
                {
                    half high = smoothstep(2.2,11,p.y);
                    half face = saturate(dot(n,half3(.79,.49,.36)));
                    half back = saturate(dot(n,half3(-.83,.31,.47)));
                    float openSky = .55 + .45*smoothstep(-9,4,p.x+.54*p.y);
                    half3 sky = half3(.126,.191,.285)*face*(.41+.91*high)*openSky;
                    sky += half3(.134,.094,.064)*back*high;
                    float2 basin = (p.xz-float2(-3.925,-8.26))*float2(.083,.087);
                    half reflected = Pool(basin)*(1-smoothstep(-3,6.4,p.y));
                    half3 water = half3(.044,.196,.219)*reflected*saturate(.58-.47*n.y+.19*n.z);
                    // The broken cornices at each landing catch a thin cold edge.
                    half ledge = (1-smoothstep(.04,.59,min(abs(p.y-1.5),abs(p.y-7.4))));
                    float2 gate = float2(abs(p.x-3.34)-4.29,p.z-6.82);
                    half landing = Pool(gate*float2(.82,.54)) * (1-smoothstep(.17,2.6,abs(p.y-1.5)));
                    // Pick out the headgate above the spillway and separate its
                    // spring line from the darker, lower crossing.
                    half beacon = Pool((p.xz-float2(-8.6,-10.44))*float2(.29,.39))
                                  * Pool(float2(.38*(p.y-8.7),0));
                    half caustic = Pool((p.xz-float2(-3.925,-8.26))*float2(.14,.14))
                                   * (1-smoothstep(-2,4,p.y));
                    // The two pendants hang from the outer face of the middle bridge.
                    float2 pier = float2(abs(p.x+2.2)-4.95, p.y-4.6);
                    half enamel = Pool(pier*float2(.83,.69)) * Pool(float2((p.z+10.22)*.81,0));
                    bounce += court * half3(1.6,.65,.16)*enamel*saturate(.58+.42*n.z);
                    bounce += court * (half3(.85,.42,.135)*beacon*(.35+.65*face)
                                      +half3(.028,.31,.38)*caustic*(.4+.6*wall));
                    bounce += court*(sky+water+half3(.085,.117,.151)*ledge*up
                                    +half3(.197,.089,.028)*landing*(up+.31*wall));
                }

                // Broad penumbrae beneath the two iron standards and wall lamps.
                // Their centres are the campaign light transforms projected to the paving.
                float street = smoothstep(11.5,14,p.z)*(1-smoothstep(29,31,p.z));
                if (street > 0)
                {
                    float2 foot = float2(abs(p.x-3.41)-2.86,p.z-15.53);
                    float2 east = float2(p.x+2.18,abs(p.z-20.215)-2.775);
                    float2 west = float2(p.x-7.89,abs(p.z-22.315)-2.775);
                    half pool = Pool(foot*float2(.75,.48)) + .74*Pool(east*float2(.52,.62))
                              + .88*Pool(west*float2(.52,.62));
                    half pavement = up*(1-smoothstep(.1,1.1,abs(p.y)));
                    half brick = wall*(1-smoothstep(.38,2.9,abs(p.y-1.2)));
                    bounce += half3(.382,.176,.056)*pool*street*(pavement+.42*brick);
                }

                // The side passage has a sequence of lamps on one wall.
                if (p.x < -11)
                {
                    float passage = Pool((p.xz-float2(-24,8.4))*float2(.16,.46));
                    float lamp = min(abs(p.x+24.56),min(abs(p.x+20.85),abs(p.x+27.72)));
                    half graze = saturate(.58*n.z+.43*n.y+.32);
                    bounce += half3(.29,.166,.063)*passage*graze*(1-smoothstep(-3,1,p.y))
                            * (.21+.79*exp2(-lamp*lamp));
                }
                return bounce;
            }

            half4 CourtFragment(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                SurfaceData stone;
                InitializeStandardLitSurfaceData(i.uv, stone);
                float3 p = i.positionWS;
                half3 n = normalize(i.normalWS);
                float distanceWS = length(p-GetCameraPositionWS());
                // Thin roughness detail gives way to the cut of the masonry at distance.
                half distant = smoothstep(5,24,distanceWS);
                stone.normalTS.xy *= .83-.47*distant;
                stone.normalTS = normalize(stone.normalTS);
                stone.smoothness *= .93-.18*distant;
                InputData data;
                Weather(p,n,stone);
                InitializeInputData(i,stone.normalTS,data);
                half detailN = _SanctuaryV2Masonry*_SanctuaryV2Detail*(1-smoothstep(11.5,13.5,p.z))*(1-.6h*distant);
                if (detailN > 0)
                {
                    half3 dn; Detail(p,n,dn);
                    data.normalWS = normalize(data.normalWS + dn*(.3h*detailN)); // stronger tilts trade raking sun for sky reflection
                }
                InitializeBakedGIData(i,data);
                // Vary the stone along the damp base. No animated or sub-pixel grain.
                float dry = smoothstep(-5,-.45,p.y+.31*sin(p.x*1.8+p.z*.91));
                stone.albedo *= lerp(half3(.68,.85,.92),half3(1.03,1.01,.99),dry);
                // Rain from the leader runs across the gutter. Keep the stone
                // joints and the dry centre of the steps legible at grazing angles.
                if (p.z > 15 && p.z < 29 && p.y < 3.6)
                {
                    float2 q = p.xz - float2(-2.41,20.55);
                    half wetFoot = 1-smoothstep(.04,.76,p.y+.12*sin(p.z*3.8));
                    half edge = 1-smoothstep(.25,1.85,min(abs(q.x),abs(p.x-8.21)));
                    half runoff = Pool(q*float2(.61,1.07));
                    half streak = Pool(q*float2(1.6,4.1));
                    half band = smoothstep(15,16,p.z)*(1-smoothstep(27,29,p.z));
                    half damp = saturate(edge*wetFoot*.7+runoff*.76+streak*.45)*band;
                    stone.albedo *= lerp(half3(1,1,1),half3(.43,.54,.59),damp);
                    stone.smoothness = lerp(stone.smoothness,.81h,damp*.64h);
                    float2 foot = float2(abs(p.x-3.41)-2.86,p.z-15.53);
                    half contact = Pool(foot*2.9)*saturate(n.y);
                    stone.albedo *= 1-.62h*contact;
                }
                data.bakedGI += MasonryBounce(p,n);
                half4 lit = UniversalFragmentPBR(data,stone);
                // Aerial separation increases behind the nearer arcade.
                half haze = .16*smoothstep(23,52,distanceWS);
                // Blue air between the arches, fading before the indoor route.
                half veil = smoothstep(14,35,distanceWS)*(1-smoothstep(9,14,p.z))
                            * smoothstep(-29,-15,p.x) * smoothstep(-40,-27,p.z);
                // v2: the screen-space Sanctuary atmosphere takes over the hand-placed blue veil.
                half oldHaze = 1-_SanctuaryV2Haze;
                lit.rgb = lerp(lit.rgb,half3(.076,.135,.225),.29h*veil*oldHaze);
                lit.rgb = lerp(lit.rgb,half3(.084,.136,.213),haze*oldHaze);
                return half4(MixFog(lit.rgb,data.fogCoord),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
    FallBack "Universal Render Pipeline/Lit"
}
