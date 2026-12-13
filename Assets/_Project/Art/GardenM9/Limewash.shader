Shader "NullSpace/C8/M9/Limewash" {
 Properties {
    _BaseMap("Lime plaster",2D)="white"{}
    _BaseColor("Lime",Color)=(1,1,1,1)
    [Normal]_BumpMap("Aggregate",2D)="bump"{}
    _BumpScale("Grain",Range(0,1))=.75
    _Smoothness("Smoothness",Range(0,1))=.22
    _Metallic("Metallic",Range(0,1))=0
    [HideInInspector]_Cull("Cull",Float)=2
    [HideInInspector]_Cutoff("Cutoff",Float)=.5
    [HideInInspector]_Surface("Surface",Float)=0
    [HideInInspector]_ZWrite("ZWrite",Float)=1
 }
 SubShader {
    Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
    Pass {
      Name "Limewash"
      Tags {"LightMode"="UniversalForwardOnly"}
      HLSLPROGRAM
      #pragma target 3.5
      #pragma vertex LitPassVertex
      #pragma fragment Plaster
      #define _NORMALMAP 1
      #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
      #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
      #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
      #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
      #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
      #pragma multi_compile _ LIGHTMAP_ON
      #pragma multi_compile _ DIRLIGHTMAP_COMBINED
      #pragma multi_compile _ USE_LEGACY_LIGHTMAPS
      #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
      #pragma multi_compile _ SHADOWS_SHADOWMASK
      #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
      #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
      #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

      float seed(float2 p) {
        float3 a=frac(p.xyx*float3(.184,.163,.169));
        a+=dot(a,a.zyx+19.03);
        return frac((a.x+a.y)*a.z);
      }
      float patch(float2 p) {
        float2 i=floor(p),u=frac(p);
        u=u*u*(3-2*u);
        return lerp(lerp(seed(i),seed(i+float2(1,0)),u.x),
                    lerp(seed(i+float2(0,1)),seed(i+1),u.x),u.y);
      }
      float mottling(float2 p) {
        float sum=0,w=.52;
        for(int k=0;k<5;k++){
           sum+=w*patch(p);w*=.49;
           p=mul(float2x2(1.89,.91,-.91,1.89),p)+1.94;
        }
        return sum;
      }
      half4 Plaster(Varyings i):SV_Target {
        UNITY_SETUP_INSTANCE_ID(i);
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
        SurfaceData sd;
        InitializeStandardLitSurfaceData(i.uv,sd);
        InputData lit;
        InitializeInputData(i,sd.normalTS,lit);
        InitializeBakedGIData(i,lit);
        float3 p=i.positionWS;
        // Use wall coordinates so stains cross UV seams, and suppress them on horizontal caps.
        float2 q=float2(p.x+p.z,p.y);
        float height=p.y;
        float grain=mottling(q*5.6);
        float mass=mottling(q*float2(.92,1.7));
        float pores=patch(q*78.1);
        float contour=mass+.43*(grain-.49)+.078*(pores-.5);
        float runoff=mottling(float2(q.x*12.5+.31*grain,q.y*1.3));
        float eave=1-smoothstep(.06,.64,abs(height-2.935)+.57*(.5-contour));
        float trails=smoothstep(.49,.72,runoff)*smoothstep(1.54,2.91,height+.65*(mass-.5));
        float damp=1-smoothstep(.29,.84,height+.94*(.47-contour));
        float bloom=smoothstep(.49,.74,contour+.14*runoff)*damp;
        float worn=smoothstep(.53,.71,contour)*(.42*eave+.54*damp+.16);
        float streaks=saturate(.81*damp+.61*eave+.53*trails+.3*worn);
        float3 lime=sd.albedo*float3(1.0,1.018,1.041)*(.93+.134*grain);
        lime=lerp(lime,lime*float3(.425,.477,.444),streaks);
        lime=lerp(lime,float3(.063,.109,.045)+.099*grain,saturate(.78*bloom));
        lime=lerp(lime,float3(.337,.307,.239)*(.36+grain),worn*.62);
        float flakes=smoothstep(.66,.81,grain+.26*(pores-.5));
        lime+=float3(.14,.136,.113)*flakes*(.42+streaks);
        sd.albedo=lerp(sd.albedo,lime,1-smoothstep(.48,.94,abs(i.normalWS.y)));
        sd.smoothness=.18+.17*damp;
        half4 c=UniversalFragmentPBR(lit,sd);
        return half4(MixFog(c.rgb,lit.fogCoord),1);
      }
      ENDHLSL
    }
    UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    UsePass "Universal Render Pipeline/Lit/DepthOnly"
    UsePass "Universal Render Pipeline/Lit/DepthNormals"
 }
}
