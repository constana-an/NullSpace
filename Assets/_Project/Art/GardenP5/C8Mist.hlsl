#ifndef C8_MIST_INCLUDED
#define C8_MIST_INCLUDED

#ifdef _GARDEN_GRID
TEXTURE2D(_GardenGrid); SAMPLER(sampler_GardenGrid);
#endif

float CloudHash(float2 p)
{
    float3 q=frac(p.xyx*float3(.109,.137,.123));
    q+=dot(q,q.yzx+19.19);
    return frac((q.x+q.y)*q.z);
}

float CloudNoise(float2 p)
{
    float2 g=floor(p), t=frac(p);
    t=t*t*(3-2*t);
    #ifdef _GARDEN_GRID
    return SAMPLE_TEXTURE2D_LOD(_GardenGrid,sampler_GardenGrid,(g+t+.5)*(1.0/512),0).r;
    #else
    return lerp(lerp(CloudHash(g),CloudHash(g+float2(1,0)),t.x),
                lerp(CloudHash(g+float2(0,1)),CloudHash(g+1),t.x),t.y);
    #endif
}

// Reconstruct the ray from the pixel centre. Interpolating positions on
// two steep, intersecting meshes gives different results at grazing angles.
half3 GardenMist(float4 pixel)
{
    float3 eye=GetCameraPositionWS();
    float2 uv=GetNormalizedScreenSpaceUV(pixel);
    float3 rayPoint=ComputeWorldSpacePosition(uv,.5,UNITY_MATRIX_I_VP);
    float3 ray=normalize(rayPoint-eye);
    float depth=max(.5,eye.y+3.5)/max(.065,-ray.y);
    float2 drift=float2(.013,-.004)*_Time.y;
    float2 q=(eye.xz+depth*ray.xz)*float2(.060,.113)-drift;
    // Sample the lower layer at its own ray intersection for parallax
    // as the player steps sideways. Both surfaces share this projection.
    float farDepth=depth+3.85/max(.065,-ray.y);
    float2 lower=(eye.xz+farDepth*ray.xz)*float2(.0366,.069)-drift*.36;
    float rolls=CloudNoise(lower);
    float w=CloudNoise(q+rolls*1.35);
    q=mul(float2x2(1.69,-1.27,1.27,1.69),q)+.41;
    float r=CloudNoise(q+w*.6);
    float lobe=CloudNoise(q*2.09+r*.51+drift);
    float lace=CloudNoise(q*4.53+lobe*.55);
    float density=.21*rolls+.44*w+.22*r+.095*lobe+.035*lace;
    half3 sky=unity_FogColor.rgb;
    half3 shade=lerp(half3(.127,.238,.327),half3(.36,.546,.614),smoothstep(.19,.48,density));
    half3 sun=lerp(half3(.69,.777,.777),half3(.98,.866,.705),smoothstep(.55,.79,density));
    half3 bank=lerp(shade,sun,smoothstep(.38,.635,density));
    return lerp(bank,sky,smoothstep(62,177,depth));
}
#endif
