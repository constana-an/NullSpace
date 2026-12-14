#ifndef C8_MIST_INCLUDED
#define C8_MIST_INCLUDED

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
    return lerp(lerp(CloudHash(g),CloudHash(g+float2(1,0)),t.x),
                lerp(CloudHash(g+float2(0,1)),CloudHash(g+1),t.x),t.y);
}

// Project the same two banks of vapour along the sightline on rock and sea.
// A silhouette crossing the sea has identical colour on both sides of the edge.
half3 GardenMist(float3 p)
{
    float3 eye=GetCameraPositionWS();
    float3 ray=normalize(p-eye);
    float depth=max(.5,eye.y+3.5)/max(.065,-ray.y);
    float2 drift=float2(.013,-.004)*_Time.y;
    float2 q=(eye.xz+depth*ray.xz)*float2(.060,.113)-drift;
    float rolls=CloudNoise(q*.61+drift*.25);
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
