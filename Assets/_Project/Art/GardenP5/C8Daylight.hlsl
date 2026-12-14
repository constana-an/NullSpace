#ifndef C8_DAYLIGHT_INCLUDED
#define C8_DAYLIGHT_INCLUDED

// URP Lit fades its cascades out near the shadow distance. Hand-painted
// meshes must do this too, especially when looking back from the tower.
Light GardenSun(float3 p)
{
    Light light=GetMainLight(TransformWorldToShadowCoord(p));
    light.shadowAttenuation=lerp(light.shadowAttenuation,1,GetMainLightShadowFade(p));
    return light;
}

half3 GardenSky(half3 n)
{
    // SampleSH also carries the sky/equator/ground ramp used by Lit stone.
    return max(SampleSH(n),half3(.052,.058,.071));
}

// Match the exponential-squared optical depth on Lit architecture. A small
// extra bank collects at the bottom of the gorge, below the walking planes.
half3 GardenAir(half3 c,float3 p)
{
    float z=max(0,-TransformWorldToView(p).z);
    float depth=unity_FogParams.x*z;
    // High ridges emerge above the low cloud instead of disappearing
    // at exactly the same distance as their foot.
    depth*=1-.23*smoothstep(9,23,p.y)*smoothstep(45,86,z);
    half low=(1-smoothstep(-4,3,p.y))*smoothstep(9,38,z);
    half transmission=exp2(-depth*depth-.46*low);
    return lerp(unity_FogColor.rgb,c,transmission);
}
#endif
