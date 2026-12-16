Shader "NullSpace/Paradox Walk/Water"
{
    Properties
    {
        _Shallow ("Shallow", Color) = (0.17, 0.30, 0.30, 1)
        _Deep ("Deep", Color) = (0.025, 0.093, 0.117, 1)
        _Mode ("Pool / cascade / damp / cloud / stream / rill", Float) = 0
        _Opacity ("Opacity", Range(0, 1)) = 0.8
        _DepthScale ("Depth colour distance", Float) = 1.0
        _IndoorWater ("Enclosed cistern", Range(0,1)) = 0
        _ChannelFlow ("Open channel current", Range(0,1)) = 0
        _Motion ("Flow direction xz and speed", Vector) = (0.08, 0.035, 0, 0)
        _Bounds ("Center xz / half extent xz", Vector) = (0, 0, 1, 1)
        [HideInInspector] _ReflectionTex ("Reflection", 2D) = "black" {}
        [HideInInspector] _ReflectionOn ("Reflection valid", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-12" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Water"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            TEXTURE2D(_ReflectionTex);
            SAMPLER(sampler_ReflectionTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow, _Deep;
                float _Mode, _Opacity, _DepthScale, _ReflectionOn, _ChannelFlow, _IndoorWater;
                float4 _Motion, _Bounds;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float4 screen : TEXCOORD2;
                half fog : TEXCOORD3;
                float2 flowUV : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.screen = ComputeScreenPos(p.positionCS);
                o.flowUV = input.uv;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            float Hash(float2 p)
            {
                float3 v = frac(float3(p.xyx) * .1031);
                v += dot(v, v.yzx + 33.33);
                return frac((v.x + v.y) * v.z);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f *= f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1,0)), f.x),
                            lerp(Hash(i + float2(0,1)), Hash(i+1), f.x), f.y);
            }

            half3 Glint(float3 n, float3 view, Light light, half exponent)
            {
                half shine = pow(saturate(dot(n, SafeNormalize(light.direction + view))), exponent);
                return shine * light.color * light.distanceAttenuation * light.shadowAttenuation;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float2 uv = i.screen.xy / i.screen.w;
                float2 world = i.positionWS.xz;
                float t = _Time.y;

                if (_Mode > 2.5 && _Mode < 3.5)
                {
                    float2 drift = world * float2(.024, .035) + float2(t * .012, 0);
                    float cloud = Noise(drift) * .58 + Noise(drift * 2.3) * .28 + Noise(drift * 5.7) * .14;
                    float edge = saturate(1 - length((world - _Bounds.xy) / _Bounds.zw));
                    half alpha = smoothstep(.30, .69, cloud) * smoothstep(0, .32, edge) * _Opacity;
                    return half4(lerp(_Deep.rgb, _Shallow.rgb, cloud), alpha);
                }

                float behind = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                float separation = max(0, behind - i.screen.w);
                if (_Mode > .5 && _Mode < 1.5)
                {
                    float x = i.positionWS.x, y = i.positionWS.y;
                    float fall = saturate((7.373-y)/12.485);
                    float width = (1.72 + .08*pow(fall,.34) + .23*pow(fall,2.3)) *
                                  (.841 + .159*exp(-fall*13) + .205*pow(fall,6));
                    // Thin threads merge into longer ribbons in the distance.
                    float fine = 1 - smoothstep(.008,.035,fwidth(x));
                    float ribbons = Noise(float2(x*3.8, y*.29 + t*1.38));
                    float streams = lerp(ribbons, Noise(float2(x*16, y*1.3 + t*4.4)), .42*fine);
                    float edge = saturate(1 - abs(x + 3.925) / width);
                    float white = smoothstep(.56,.92, streams);
                    float lip = 1 - smoothstep(0,.054,fall);
                    float impact = smoothstep(.90,1,fall);
                    float fingers = smoothstep(.015,.53,edge + (streams-.5)*.28);
                    half3 frost = _Shallow.rgb * (.82 + white*.32);
                    float sideLight = smoothstep(-.55,.85,(x+3.925)/width);
                    half3 col = lerp(_Deep.rgb, frost, saturate(.22 + white*.47 + lip*.51 + impact*.31));
                    col += half3(.11,.26,.28) * sideLight * (.32 + .68*streams);
                    col = lerp(col, half3(.46,.64,.64), lip * (.38 + .23*streams));
                    half alpha = _Opacity * fingers * saturate(.32 + streams*.43 + lip*.32 + impact*.20) *
                                 smoothstep(.005,.16,separation);
                    return half4(MixFog(col, i.fog), alpha);
                }

                if (_Mode > 4.5)
                {
                    // The strip's U follows the stone sill and both drops. Leave the stone visible between ripples.
                    float2 flow = i.flowUV;
                    float side = flow.y * 2 - 1;
                    float downstream = flow.x*4.6-t*1.2;
                    float drift = Noise(float2(downstream,side*2.2));
                    float threads = Noise(float2(downstream*1.65,side*5.3+drift*1.7));
                    float flecks = Noise(float2(downstream*4.2+threads,side*4.7));
                    float edge = 1-smoothstep(.54,.99,abs(side)+(drift-.5)*.27);
                    float catchLight = smoothstep(.53,.83,threads*.66+flecks*.34);
                    float lip = 1-smoothstep(0,.16,abs(flow.x-.44));
                    half3 stone = SampleSceneColor(saturate(uv+float2(drift-.5,threads-.5)*.003));
                    // Compress the grazing reflection over the two steps, retaining darker seams.
                    half3 wet = stone/(1+stone*2.9)*half3(.43,.66,.71)+half3(.006,.021,.026);
                    wet += half3(.070,.104,.100)*catchLight*(.51+.39*lip);
                    return half4(MixFog(wet,i.fog),edge*(.845+.11*catchLight));
                }

                if (_Mode > 3.5)
                {
                    if (_IndoorWater > .5)
                    {
                        float facing = dot(normalize(i.normalWS), view);
                        if (facing < 0) discard;
                        float run = Noise(float2(i.positionWS.y * 4.3 + t * 5.8, i.positionWS.x * 21));
                        float edge = pow(1 - saturate(facing), 1.8);
                        half3 background = SampleSceneColor(saturate(uv + i.normalWS.xz * .0025));
                        half3 jet = background * half3(.78,.89,.91) +
                            half3(.034,.061,.065) * (.30 + .62*edge + run*.58);
                        return half4(MixFog(jet,i.fog), (.51+.31*edge)*smoothstep(.004,.075,separation));
                    }
                    float strands = Noise(float2(i.positionWS.x*26 + i.positionWS.z*7, i.positionWS.y*2 + t*8));
                    half3 streak = lerp(_Deep.rgb, _Shallow.rgb, .44 + strands*.48);
                    return half4(MixFog(streak, i.fog), (.15 + strands*.39) * smoothstep(.005,.12,separation));
                }

                if (i.normalWS.y < .45)
                    discard; // FBX pools are shallow boxes; only their top surfaces are liquid.
                // At grazing angles a single pixel can cover several ripple
                // crests or wet stone grains. Filter the distortion in world space.
                float footprint = max(length(ddx(world)), length(ddy(world)));
                float2 p = world - t * _Motion.xy;
                float2 ripples = .044 * sin(p.x * 9.2 + p.y * 3.3 + t * 1.7) * float2(.94,.34)
                               + .025 * sin(p.y * 16.8 - p.x * 4.8 - 2.0 * t) * float2(-.26,.97);
                if (_Mode < .5 && _Bounds.w > .1)
                {
                    float2 radial = world - _Bounds.xy;
                    float radius = length(radial);
                    ripples += radial / max(radius,.01) * sin(radius*15-t*10) *
                        smoothstep(0,.19,radius) * exp(-radius/_Bounds.w) * .083;
                }
                if (_ChannelFlow > .5)
                {
                    // Long, uneven cross-crests travel west toward the court overflow.
                    float2 current = world - t * float2(.68, 0);
                    float drift = Noise(current * float2(.46, .89));
                    float crest = current.x * 4.5 + 1.8 * sin(current.y * 1.7) + 5.0 * drift;
                    ripples = ripples * .56 + float2(.085, .025) * cos(crest);
                }
                ripples *= 1 - smoothstep(.048,.18,footprint);
                float3 n = normalize(float3(ripples.x, 1, ripples.y));
                float ndv = saturate(dot(n, view));
                float fresnel = pow(1 - ndv, 4);
                float2 reflectedUV = float2(1-uv.x, uv.y) + ripples * .037;
                half3 mirror = SAMPLE_TEXTURE2D(_ReflectionTex, sampler_ReflectionTex, clamp(reflectedUV, .002, .998)).rgb;

                if (_Mode > 1.5)
                {
                    float2 q = (world - _Bounds.xy) / _Bounds.zw;
                    float border = 1 - smoothstep(.72, 1, max(abs(q.x), abs(q.y)));
                    // Wet stone stays put. Broad puddles follow the street, and the
                    // glints break up at the scale of the rough finish instead of
                    // oscillating with the water in the cistern.
                    float coverageNoise = Noise(world * float2(1.6,.78))*.64 + Noise(world*4.1)*.36;
                    float fine = 1 - smoothstep(.012,.044,footprint);
                    float grit = lerp(.5, Noise(world*16.0), fine);
                    float patches = smoothstep(.22,.69,coverageNoise + (grit-.5)*.12);
                    float rough = 1-patches*.78;
                    float2 slope = float2((Noise(world*float2(9,21))-.5)*fine,grit-.5);
                    float2 center = float2(1-uv.x,uv.y) + slope * float2(.007,.017)*rough;
                    float2 smear = float2(.0014,.009)*rough * (1.35 - .35*fine);
                    half3 image = SAMPLE_TEXTURE2D(_ReflectionTex,sampler_ReflectionTex,saturate(center)).rgb*.5;
                    image += SAMPLE_TEXTURE2D(_ReflectionTex,sampler_ReflectionTex,saturate(center+smear)).rgb*.25;
                    image += SAMPLE_TEXTURE2D(_ReflectionTex,sampler_ReflectionTex,saturate(center-smear)).rgb*.25;
                    image /= 1+max(image.r,max(image.g,image.b))*.38;
                    half3 wet = MixFog(_Deep.rgb*.19 + image*half3(.82,.91,1),i.fog);
                    return half4(wet,border * (.12+.88*patches) * (.24+.67*fresnel) * _Opacity * _ReflectionOn);
                }

                float thickness = separation * max(view.y,.18);
                float coverage = saturate(thickness / _DepthScale);
                half3 tint = lerp(_Shallow.rgb, _Deep.rgb, coverage);
                half3 behindColor = SampleSceneColor(saturate(uv + ripples * .022));
                half3 body = lerp(behindColor * (.57 + .17 * (1-coverage)), tint, .49 + coverage*.45);
                Light key = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half3 glint = Glint(n, view, key, 155) * .29;
                #if defined(_ADDITIONAL_LIGHTS) || USE_CLUSTER_LIGHT_LOOP
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.positionWS;
                    inputData.normalizedScreenSpaceUV = uv;
                    LIGHT_LOOP_BEGIN(GetAdditionalLightsCount())
                        glint += Glint(n, view, GetAdditionalLight(lightIndex, i.positionWS), 95) * .20;
                    LIGHT_LOOP_END
                #endif
                half3 reflected = lerp(_Shallow.rgb*.59, mirror*.82, _ReflectionOn);
                half3 color = lerp(body, reflected, .04 + fresnel * .52) + min(glint, .95);
                if (_ChannelFlow > .5)
                {
                    float nearReflection = 1.0 - smoothstep(8,12,distance(_WorldSpaceCameraPos,i.positionWS));
                    half3 sky = lerp(_Deep.rgb, _Shallow.rgb, .52);
                    half3 surface = lerp(sky, mirror, nearReflection * _ReflectionOn);
                    color = lerp(body, surface, .19 + .65 * pow(1-ndv, 2)) + min(glint, .62);
                    if (world.x < -49)
                    {
                        // Water approaches the court from the intake comb at the
                        // west end. Shadow the banks beneath the dry stone lip.
                        float intake=world.x+73.4;
                        float bank=1.454-abs(world.y+11.79);
                        float apron=smoothstep(49,54,-world.x);
                        float shade=1-smoothstep(.014,.49,bank);
                        float disturbed=exp2(-1.74*abs(intake));
                        float2 advect=world-float2(t*.68,0);
                        float swirl=Noise(advect*float2(2.7,5.4));
                        float wave=cos(advect.x*11.8+swirl*6.21+sin(world.y*7.1)*1.2);
                        float glimmer=smoothstep(.71,.98,wave)*smoothstep(.38,.73,swirl);
                        float comb=pow(abs(cos((world.y+10.551)*29.36)),5);
                        float foam=disturbed*smoothstep(.42,.8,swirl+.16*comb+.18*wave);
                        float fine=1-smoothstep(.028,.091,footprint);
                        half3 green=lerp(half3(.017,.092,.094),half3(.032,.154,.168),swirl);
                        half3 through=lerp(body*half3(.39,.81,.77),green,.42+.27*coverage);
                        half3 channel=lerp(through,surface*.84,.143+.58*pow(1-ndv,2));
                        channel*=1-.49*shade;
                        channel+=half3(.084,.149,.143)*glimmer*fine*(.29+disturbed);
                        channel+=half3(.29,.43,.42)*foam*fine+min(glint,.23);
                        return half4(MixFog(lerp(color,channel,apron),i.fog),
                            lerp((.39+coverage*.53+fresnel*.08)*_Opacity,.855+.115*coverage,apron));
                    }
                }
                if (_IndoorWater > .5)
                {
                    // In the dark hall, the pier feet show through the shallows. A low
                    // sightline picks up the reflected vault, broken only under the inlet.
                    float2 offset = world - _Bounds.xy;
                    float radius = length(offset);
                    float2 direction = offset / max(radius,.02);
                    float disturbance = Noise(offset*3.6 + float2(t*.34,-t*.2));
                    float phase = radius*16.0 - t*7.3 + (disturbance-.5)*2.5;
                    float reach = exp(-radius*2.1) * (1-smoothstep(1.35,1.85,radius));
                    float arc = Noise(direction*2.9 + offset*2.1 + float2(.18*t,.07*t));
                    float crest = smoothstep(.32,.94,cos(phase)) * reach * smoothstep(.18,.73,arc);
                    half3 transmission = behindColor * lerp(half3(.55,.68,.66),half3(.08,.18,.17),coverage)
                                       + tint * (.14 + .08*(1-coverage));
                    float reflectedLight = .26 + .58*pow(1-ndv,1.55);
                    half3 surface = lerp(transmission,mirror*.75,reflectedLight*_ReflectionOn);
                    float splash = (1-smoothstep(.02,.14,radius)) * (.63+.25*sin(t*9.2));
                    surface += half3(.057,.092,.087) * (crest + splash) + min(glint,.075);
                    // The basin is fed at the existing spout. Keep the contact wash
                    // below the stone coping and break the edge around immersed piers.
                    float edge = min(min(world.x+48.17,-world.x-33.19),min(world.y-.347,6.393-world.y));
                    float wash = exp2(-4.8*max(edge,0))*(.3+.7*Noise(world*4.3+t*.157));
                    float shallows = (1-smoothstep(.025,.42,thickness))*(.38+.62*disturbance);
                    surface += half3(.003,.012,.013)*(wash+shallows)*(.38+.62*disturbance);
                    surface += half3(.002,.008,.011)*coverage*(.48+.52*disturbance);
                    // Reflected light between the submerged pier rows.
                    // Break it up using the inlet disturbance already sampled.
                    float2 bay=world-float2(-39.5,3.86);
                    bay.x-=round(bay.x/4.4)*4.4;
                    bay.y=max(bay.y,-2.93-bay.y);
                    float pier=smoothstep(.43,1.24,max(abs(bay.x),abs(bay.y)));
                    float band=exp2(-.39*bay.y*bay.y)*pier;
                    surface+=half3(.003,.021,.027)*band*(.28+disturbance)*ndv;
                    return half4(MixFog(surface,i.fog),.91+.075*coverage);
                }
                if (_Bounds.w > .1 && _ChannelFlow < .5)
                {
                    // Diffuse light carried into the basin by the falling sheet.
                    float2 plume = (world - _Bounds.xy) / _Bounds.w * float2(1.12,.65);
                    color += half3(.044,.148,.155) * exp2(-dot(plume,plume)*1.8) * coverage;
                }
                // Soft rippled waterline where real scene geometry is just under the surface.
                float rim = exp(-thickness*18) * smoothstep(.52,.9,Noise(p*8.3));
                // Fade the broken edge into a soft waterline in the distance.
                rim = lerp(rim, exp(-thickness*18)*.26, smoothstep(.035,.11,footprint));
                color += _Shallow.rgb * rim * .16;
                return half4(MixFog(color, i.fog), (0.39 + coverage*.53 + fresnel*.08) * _Opacity);
            }
            ENDHLSL
        }
    }
}
