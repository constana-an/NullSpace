// P11 fixed accessories. The shell itself has Cycles illumination, so these
// pieces model the same local practicals instead of picking up the room sun.
// The helix uses arc length and the cross-section angle of each winding.
Shader "NullSpace/SHD_C7_Fittings"
{
    Properties
    {
        [HideInInspector] _Finish ("Application", Float) = 0
        [HideInInspector] _ScenicCheek ("Fly cheek side", Float) = 0
        [HideInInspector] _BaseColor ("Loft attenuation", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "SHD_C7_Daybreak.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _Finish;
                half _ScenicCheek;
                half4 _BaseColor;
            CBUFFER_END
            struct Input
            {
                float4 vertex : POSITION;
                half3 normal : NORMAL;
                float3 fibre : TEXCOORD0;
                half4 tint : COLOR;
            };
            struct Out
            {
                float4 clip : SV_POSITION;
                float3 p : TEXCOORD0;
                float3 n : TEXCOORD1;
                float3 fibre : TEXCOORD2;
                half4 tint : TEXCOORD3;
                half fog : TEXCOORD4;
            };
            Out Vert(Input v)
            {
                Out o;
                o.clip = TransformObjectToHClip(v.vertex.xyz);
                o.p = v.vertex.xyz;
                o.n = TransformObjectToWorldNormal(v.normal);
                o.fibre = v.fibre;
                o.tint = v.tint;
                o.fog = ComputeFogFactor(o.clip.z);
                return o;
            }
            // The wing and the exposed spare flat share the same profile and
            // paint edge. Pigment darkens where the preceding layer casts on it.
            float3 CutCloth(Out i, float id, float3 eye)
            {
                float3 p = i.p;
                float3 n = normalize(i.n);
                bool work = _Finish>2.5;
                float3 base = i.tint.rgb;
                float m = max(fwidth(i.fibre.x),.001);
                float edge = max(0,i.fibre.x);
                float2 tex = p.xy;
                float soft = C7Wash(tex*float2(2.6,3.7));
                float grit = C7Wash(tex*float2(36,101));
                float tin = 0;
                if (id < 4.5)
                {
                    float fall = exp2(-1.8*edge);
                    float stroke = C7Wash(tex*float2(.98,17.7));
                    base *= (.50+.52*fall+.16*soft+.16*stroke+.11*grit);
                    // Paired painted edges: dull silver on the blue flats, warm
                    // ochre on the ledge. Distance in metres from the sawn top.
                    float trimStroke = C7Rule(edge-.027,.014,m)+C7Rule(edge-.091,.005,m)*.76;
                    trimStroke += C7Rule(edge-.178,.004,m)*.31;
                    float3 trim = lerp(float3(.26,.365,.378),float3(.57,.334,.161),step(2.4,id));
                    base = lerp(base,trim*saturate(.72+.64*grit),saturate(trimStroke));
                    tin = trimStroke*.25;
                }
                else if (id<5.5)
                {
                    float weave = C7Wash(tex*89);
                    float mottling = C7Wash(tex*float2(3,8));
                    base *= .32+.26*soft+.29*weave+.29*mottling;
                    // Contact under the batten and the three raw wood stiles.
                    float x = p.x-5.29;
                    float v = min(abs(x-.059),min(abs(x-1.086),abs(x-2.635)));
                    float y = p.y-.636;
                    float bias = saturate((x-.04)*.959);
                    float slant = .16+1.35*bias;
                    if (x>1.086) slant = 1.51-1.36*saturate((x-1.086)*.638);
                    float shadow = exp2(-max(v-.043,0)*24)+exp2(-abs(y-slant+.056)*12);
                    base *= .94-.63*saturate(shadow);
                    base *= .82+.18*smoothstep(0,.21,edge);
                    // Draw from the corners of the stretcher. Tight fabric
                    // changes direction around the pins instead of reading
                    // as one solid piece of sawn wood.
                    float2 ray = float2(x-1.082,y-1.625);
                    float along = ray.x+.44*ray.y;
                    float fold = .11*sin(along*36+.27*soft)*exp2(-abs(along)*4.8)
                               + .14*sin((ray.x-.61*ray.y)*28+.6*soft)*exp2(-abs(ray.x-.61*ray.y)*5.2);
                    float hem = C7Rule(edge-.048,.003,m);
                    float stitch = C7Rule(edge-.035,.003,m);
                    base *= 1+fold-.36*hem+.26*stitch;
                    base *= 1-.22*exp2(-abs(x-1.621+.009*mottling)*111);
                    base *= 1+.15*exp2(-abs(x-1.637+.009*mottling)*131);
                }
                else
                {
                    float grain = C7Wash(tex*float2(123,7));
                    base *= .53+.29*soft+.49*grain+.21*grit;
                    if(work && id > 6.5 && (p.z > -1.26 || (p.z > -1.324 && p.z < -1.300)))
                        base = float3(.56,.301,.092)*(.69+.45*grit);
                    tin = .14;
                }
                float3 source = work ? float3(7.66,2.67,.975) : float3(.57,5.53,.8);
                float3 d = source-p;
                float3 l = normalize(d);
                float3 bounce = work ? float3(.11,.15,.21) : float3(.24,.28,.36);
                float3 cold = work ? float3(.68,.83,1.14) : float3(.94,1.07,1.31);
                float lobe = pow(saturate(dot(n,normalize(l+eye))),28);
                float a = work ? 1.77 : 26;
                float irradiance = a / (.76+dot(d,d));
                float3 color = (base*(.11+.88*saturate(dot(n,l)))+tin*lobe*.47)*cold*irradiance;
                color += base*bounce;
                if(work)
                {
                    float3 side = normalize(float3(4.28,2.68,-1.035)-p);
                    color += base*float3(.57,.61,.54)*saturate(dot(n,side))*.5;
                    color *= .48+.52*smoothstep(.50,1.43,p.y);
                    color *= 1-.23*smoothstep(2.12,2.68,p.y);
                }
                else
                {
                    color *= .31+.57*smoothstep(.0,.78,p.y);
                    float seam = abs(frac((abs(p.x)-2.47)/1.208)-.5)*1.208;
                    color *= 1-.24*C7Rule(seam,.004,max(.001,fwidth(p.x)));
                    color *= .76+.24*exp2(-7*edge);
                    color *= 1-.52*smoothstep(5.1,6.08,abs(p.x));
                }
                return color;
            }
            // A muted, warm-to-cool casein wash over opaque scenery faces.
            // The light term falls across the cheek, not a camera-relative veil.
            float3 ScenicCasein(Out i, float id)
            {
                float3 p = i.p;
                float2 weaveUV = float2(p.x + .47*p.z, p.y);
                float cloudy = C7Wash(weaveUV*float2(2.2,3.6));
                float tooth = C7Wash(weaveUV*float2(52,144));
                float strap = C7Wash(weaveUV*float2(13.5,4.2));
                float3 authored = i.tint.rgb;
                float3 key = float3(.85,4.1,2.42)-p;
                float grazing = saturate(dot(normalize(i.n),normalize(key)));
                float glow = (3.9/(3.0+dot(key,key))) * (.38+.82*grazing);
                float3 bounce = lerp(float3(.36,.41,.53),float3(.47,.47,.54),
                    smoothstep(4.67,4.99,p.z));
                float3 coating = authored*(.80+.24*cloudy+.15*strap+.11*tooth);
                if (id<4.5)
                {
                    float e = max(i.fibre.x,0);
                    float m = max(fwidth(e),.001);
                    float lip = C7Rule(e-.018,.008,m);
                    coating *= .79+.21*exp2(-3.3*e);
                    coating += float3(.085,.109,.128)*lip*(.19+.44*cloudy);
                }
                if (id>4.5 && id<5.5)
                    return coating * (.32+.54*cloudy);
                if (id>5.5)
                {
                    float grain=C7Wash(weaveUV*float2(87,3.2));
                    coating*=.71+.52*grain;
                }
                float3 result = coating*(bounce+glow*float3(.80,.965,1.16));
                result *= 1-.27*(1-smoothstep(.02,.82,p.y));
                return result;
            }
            // Light falls toward the edge of the painted drop. Close cloth
            // grain in the flats; one broad scumbling, not repeated silver lines.
            float3 FlyCasein(Out i, float id)
            {
                float3 p=i.p;
                float across=saturate((p.x*_ScenicCheek+1.80)/3.60);
                float wash=C7Wash(p.xy*float2(1.4,2.8));
                float uneven=C7Wash(p.xy*float2(4.2,22.0));
                float fibre=C7Wash(p.xy*float2(50,143));
                float3 dye=i.tint.rgb*(.73+.29*wash+.14*uneven+.10*fibre);
                float edge=max(i.fibre.x,0);
                if (id>0.5 && id<4.5)
                {
                    float m=max(fwidth(edge),.002);
                    float lead=C7Rule(edge-.019,.007,m);
                    dye*=.78+.22*exp2(-2.4*edge);
                    dye+=float3(.070,.099,.118)*lead*(.10+.27*wash);
                }
                // The vertical lift carries its light with the cloth only
                // at the surface level; the existing loft shade multiplies all.
                float3 light=lerp(float3(.76,.87,1.04),float3(.42,.53,.72),smoothstep(.02,.99,across));
                if (id>5.5)
                {
                    dye*=.74+.56*C7Wash(p.xy*float2(63.0,2.7));
                    light=lerp(float3(1.06,.92,.76),light,.48);
                }
                return dye*light*_BaseColor.rgb;
            }
            half4 Frag(Out i) : SV_Target
            {
                float3 n = normalize(i.n);
                float3 p = i.p;
                float3 eye = GetWorldSpaceNormalizeViewDir(TransformObjectToWorld(p));
                float id = round(i.tint.a*8);
                if (_Finish > 5.5) return half4(MixFog(FlyCasein(i,id),i.fog),1);
                if (_Finish > 4.5) return half4(MixFog(ScenicCasein(i,id),i.fog),1);
                if (_Finish > 3.5)
                {
                    float peak = p.z < -5 ? -7.85 : -2.32;
                    float3 l = normalize(float3(6.2,5.76,peak)-p);
                    float fibres = .90+.14*C7Wash(float2(p.z*79,p.y*111));
                    float fold = saturate(dot(n,l));
                    float3 amber = float3(1.16,.92,.69);
                    float rim = pow(saturate(1-dot(n,eye)),2);
                    float3 textile = i.tint.rgb*(.44+.66*amber*fold)*fibres
                        + i.tint.rgb*rim*.18;
                    if (id == 1) textile += amber*.065*pow(saturate(dot(n,normalize(l+eye))),17);
                    return half4(MixFog(textile,i.fog),1);
                }
                if (_Finish > 1.5) return half4(MixFog(CutCloth(i,id,eye),i.fog),1);
                bool backstage = _Finish > .5;
                bool rope = backstage && id >= 3;
                bool oak = backstage && id == 0;
                float3 offset = (backstage ? float3(13.11,2.67,1.045) : float3(-1.65,6.84,-2.23)) - p;
                float3 l = normalize(offset);
                float3 h = normalize(l+eye);
                float attenuation = backstage ? 1.84/(.87+dot(offset,offset)) : 1.11;
                float angle = saturate(dot(n,l));
                float3 lamp = backstage ? float3(.81,.947,1.18) : float3(1.46,1.05,.62);
                float3 base = i.tint.rgb;
                float spec = 1;
                if (rope)
                {
                    float winding = i.fibre.x * 56 + atan2(i.fibre.z,i.fibre.y)*.47746;
                    // Differentiate length, not the discontinuity in atan2.
                    float resolved = 1-smoothstep(.18,.55,fwidth(i.fibre.x)*56);
                    float twist = sin(winding*6.283);
                    base *= .91 + .32*twist*resolved;
                    base *= lerp(1.06,.49,smoothstep(1.244,1.366,p.z));
                    spec = .043;
                }
                else if (oak)
                {
                    base *= .62+.59*C7Wash(p.xy*float2(7,146));
                    spec = .12;
                }
                else
                {
                    float patina = C7Wash(p.xy*18);
                    base *= .73+.52*patina;
                    spec = .55+.71*patina;
                }
                float3 bounce = backstage ? float3(.22,.28,.39) : float3(.20,.21,.24);
                float gleam = pow(saturate(dot(n,h)),rope ? 19 : 41);
                float grazing = pow(1-saturate(dot(n,eye)),3);
                float3 color = base*(bounce + lamp*attenuation*(.105+.895*angle));
                color += spec*lamp*(.41*gleam*attenuation + grazing*.13);
                return half4(MixFog(color,i.fog),1);
            }
            ENDHLSL
        }
    }
}
