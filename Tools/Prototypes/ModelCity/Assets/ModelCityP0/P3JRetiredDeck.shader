Shader "Hidden/ModelCity/P3J original renderer retired"
{
    SubShader
    {
        Tags { "Queue"="Geometry+10" "RenderType"="Opaque" "ForceNoShadowCasting"="True" }
        Pass
        {
            ZWrite Off
            ColorMask 0
            Cull Back
        }
    }
    Fallback Off
}
