// Only used by -v24Ice on the HALL rail's frost submesh. Use the existing
// lit surface and integrate its projected cross-section, not the ice plane.
Shader "NullSpace/V24Frost"
{
    Properties
    {
        _BaseMap ("Base map", 2D) = "white" {}
        _BaseColor ("Frost", Color) = (1,1,1,1)
        _Smoothness ("Smoothness", Range(0,1)) = .6
        _Metallic ("Metallic", Range(0,1)) = 0
        _Cutoff ("Cutoff", Range(0,1)) = .5
        _Surface ("Surface", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-21" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            Cull Back
            ZWrite Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex RailVert
            #pragma fragment RailFrag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

            Varyings RailVert(Attributes v)
            {
                Varyings o = LitPassVertex(v);
                // build_mech.py: z=-2 +/- (.6+.035/2), y=.055+(.008-.004)/2.
                // Project the two bevelled strips along their hall-local X axis.
                float2 sizePx = GetScaledScreenParams().xy * .5;
                float3 p = v.positionOS.xyz;
                float3 centre = float3(p.x, .057, -2 + sign(p.z + 2)*.6175);
                float4 c = TransformObjectToHClip(centre);
                float4 s = o.positionCS;
                o.uv = float2(0,1);
                if (min(c.w,s.w) < .04) return o;
                float2 ndc = c.xy/c.w;
                float4 tx = TransformObjectToHClip(centre+float3(1,0,0))-c;
                float4 ty = TransformObjectToHClip(centre+float3(0,1,0))-c;
                float4 tz = TransformObjectToHClip(centre+float3(0,0,1))-c;
                float2 dx = (tx.xy - ndc * tx.w)*sizePx;
                float2 axis = float2(-dx.y,dx.x)/max(.0001,length(dx));
                float gy = abs(dot(axis, (ty.xy - ndc * ty.w)*sizePx/c.w));
                float gz = abs(dot(axis, (tz.xy - ndc * tz.w)*sizePx/c.w));
                // Support of a 35 x 12 mm rectangle with 4 mm corner chamfers.
                float extent = max(.01,.006*gy+.0175*gz-.004*min(gy,gz));
                float delta = dot(axis, (s.xy/s.w - ndc)*sizePx);
                float extension = clamp(delta / extent,-1,1) * .85;
                o.positionCS.xy += axis * (extension / sizePx) * s.w;
                // This material has a uniform white base map. Reuse its interpolator.
                o.uv = float2(delta + extension,extent);
                return o;
            }

            half4 RailFrag(Varyings input) : SV_Target
            {
                float2 strip = input.uv;
                input.uv = float2(.5,.5);
                half4 colour;
                LitPassFragment(input, colour);
                // Signed distance to both projected edges; even a subpixel strip
                // contributes its actual width instead of a whole white pixel.
                colour.a = saturate(strip.y-strip.x+.5)-saturate(-strip.y-strip.x+.5);
                return colour;
            }
            ENDHLSL
        }
    }
}
