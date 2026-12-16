// Only the solid films in the opera. The graph swaps the entire material when
// a passage opens. No inset geometry can cover the view through a live portal.
Shader "NullSpace/SHD_OperaLeaf"
{
    Properties
    {
        _BaseMap ("Walnut", 2D) = "white" {}
        _BaseColor ("Stain", Color) = (.25,.13,.09,1)
        _Inlay ("Inlay", Color) = (.73,.53,.30,1)
        _Offline ("Blue lacquer", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _Inlay;
                half _Offline;
            CBUFFER_END
            struct Input { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 p : TEXCOORD0; float3 view : TEXCOORD1; };
            Varyings Vert(Input v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                float3 s = float3(length(UNITY_MATRIX_M._m00_m10_m20), length(UNITY_MATRIX_M._m01_m11_m21), length(UNITY_MATRIX_M._m02_m12_m22));
                float3 p = v.positionOS.xyz * s;
                float3 view = TransformWorldToObjectDir(GetWorldSpaceViewDir(TransformObjectToWorld(v.positionOS.xyz)),false) * s;
                // Project on the broad face of the 2.2 m square. The hatch lies in XZ.
                float3 n = abs(v.normalOS);
                o.p = (n.x>.5 ? p.zy : n.y>.5 ? p.xz : p.xy)/1.1;
                o.view = n.x>.5 ? view.zyx : n.y>.5 ? view.xzy : view;
                return o;
            }
            float stroke(float d, float width, float aa)
            {
                return saturate((width + aa*.5 - abs(d))/aa);
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.p, a = abs(p);
                float3 v = normalize(i.view);
                float aa = max(max(fwidth(p.x),fwidth(p.y)),.0004);
                float border = 1-max(a.x,a.y);
                float reveal = min(border, (1.825-a.x-a.y)*.707);
                // Bookmatched grain, a recessed field and a pair of stepped brass fillets.
                half3 wood = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,lerp(float2(a.x*.88,p.y*.5+.5),float2(a.y*.88,p.x*.5+.5),step(a.x,a.y)*step(.85,a.y))).rgb;
                half grain = dot(wood,half3(.33,.54,.13));
                half3 color = _BaseColor.rgb * (.62h + grain*8.0h);
                float rail = smoothstep(.006,.018,reveal)* (1-smoothstep(.102,.122,reveal));
                float edge = stroke(reveal-.114,.009,aa);
                color *= (.59+.52*smoothstep(0,.18,border)+rail*.39)*(1-edge*.56);
                // Stepped apron and recessed octagonal field. End grain runs
                // across the rails, vertical on stiles. Key the bevel from above.
                float key = a.y > a.x ? -sign(p.y) : -.44*sign(p.x);
                float bevel = stroke(reveal-.165,.018,aa) - stroke(reveal-.062,.017,aa);
                float recess = smoothstep(.145,.195,reveal);
                color *= 1 + key*bevel*.68 - .34*recess;
                color *= .36 + .64*smoothstep(0,.065,border);
                color *= .38 + .62*smoothstep(-1.,-.64,p.y);
                float2 sheen = p - float2(v.x*.48,.58+v.y*.18);
                color *= .70 + .89*exp2(-dot(sheen,sheen)*2.35) + .26*p.y;
                color += half3(.034,.032,.031)*pow(1-saturate(abs(v.z)),3);
                // Fan and five strings echo the lyre on the ticket desk.
                float2 h = float2(a.x,p.y);
                float r = length(p);
                float ring = max(stroke(r-.226,.004,aa),stroke(r-.248,.002,aa));
                float harp = abs(length((h-float2(0,.038))*float2(1.1,.91))-.121);
                float strings = abs(h.x-.032*min(2.,floor(h.x/.032+.5)));
                float lyre = max(stroke(harp,.009,aa)*step(h.y,.075),
                                 stroke(strings,.0026,aa)*step(-.080,h.y)*step(h.y,.057));
                lyre = max(lyre,stroke(h.y-.064,.006,aa)*step(h.x,.127));
                lyre = max(lyre,stroke(h.y+.119,.007,aa)*step(h.x,.068));
                lyre = max(lyre,stroke(length(h-float2(.113,.081))-.019,.008,aa));
                float band = max(stroke(reveal-.087,.006,aa),stroke(reveal-.147,.0025,aa));
                float diamond = stroke(abs(a.x-.81)+abs(a.y-.81)-.043,.006,aa);
                float wings = stroke(a.x-.82,.0028,aa)*smoothstep(.29,.36,a.y)*step(a.y,.744);
                float detail = max(max(ring,lyre),max(band,max(diamond,wings)));
                half gleam = .32h+.33h*saturate(.55+p.y*.55)+.27h*saturate(dot(v.xy,p));
                float medallion = 1-smoothstep(.229,.249,r);
                float rim = stroke(r-.237,.010,aa);
                color *= 1 - .22*medallion + rim*p.y*2.6;
                gleam *= .68 + .64*smoothstep(-.86,.54,p.y) + .34*rim;
                color = lerp(color, _Inlay.rgb*gleam, saturate(detail)*.88);
                // Blue unpowered leaves keep the diagonal code distinct from the walnut seal.
                float stripe = abs(frac((p.x+p.y)*6)-.5);
                color *= 1-_Offline*.14*(1-smoothstep(.085,.085+aa*7,stripe));
                return half4(color,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
