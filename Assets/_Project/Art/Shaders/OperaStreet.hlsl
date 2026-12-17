#ifndef NULLSPACE_OPERA_STREET
#define NULLSPACE_OPERA_STREET

#include "OperaArrivalCurtain.hlsl"

// The five views are shot from one station at 75 degrees vertical FOV, 16:9.
// Keep the full image aspect through import. The side views turn 68 degrees,
// the upper and lower views pitch 64. Do not interpolate clamped border texels.
float2 StreetUV(float3 ray)
{
    return clamp(.5 + float2(.36653213, .65161269) * ray.xy / max(.001, ray.z), .001, .999);
}

half4 StreetPlates(float3 r)
{
    float3 flank = float3(.3746066*r.x - sign(r.x)*.9271839*r.z, r.y,
                          .3746066*r.z + .9271839*abs(r.x));
    float3 cap = float3(r.x, .4383711*r.y - sign(r.y)*.8987940*r.z,
                        .4383711*r.z + .8987940*abs(r.y));
    // Blend only in the common field of view. Across the diagonal it is
    // the better-facing wall, not always the front, that meets the paving.
    float side = smoothstep(.74, 1.08, abs(r.x)/max(.001, r.z));
    float depth = max(.001, lerp(r.z, flank.z, side));
    float vertical = smoothstep(.58, .745, abs(r.y)/depth);
    float2 uv = StreetUV(flank);
    float2 capUV = StreetUV(cap);
    half4 front = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, StreetUV(r));
    half4 wall = r.x < 0 ? SAMPLE_TEXTURE2D(_LeftMap, sampler_BaseMap, uv)
                         : SAMPLE_TEXTURE2D(_RightMap, sampler_BaseMap, uv);
    half4 skyOrStone = r.y < 0 ? SAMPLE_TEXTURE2D(_PavingMap, sampler_BaseMap, capUV)
                               : SAMPLE_TEXTURE2D(_SkyMap, sampler_BaseMap, capUV);
    return lerp(lerp(front, wall, side), skyOrStone, vertical);
}

// Project onto the street beyond the painted flat, not the 6 m backstage
// volume. At the station the ray is unchanged. Away from it the flagstones
// stay underfoot while the more distant gate moves less than the side walls.
float3 StreetRay(float3 origin, float3 direction)
{
    float3 bounds = float3(direction.x < 0 ? -5.92 : 5.92,
                            direction.y < 0 ? -1.65 : 8.5, 14.6);
    float3 t = abs(bounds - origin) / max(abs(direction), .00001);
    return origin + direction * min(t.x, min(t.y, t.z));
}
// Optically continue the first 1.2 m of the real landing from the paired sill.
// The aperture is in destination metres, so lateral movement makes the seam slide
// across the lamplight. This is not a quad in the camera or an overlay on the door.
half3 StreetThroughArrivalCurtain(float3 p, float3 d)
{
    float t = (1.2 - p.z) / max(.001, d.z);
    float3 planeHit = p + d * t;
    float y = planeHit.y + 1.685;
    float x = -planeHit.x; // The real arrival faces south.
    float r = max(0., x - .269);
    float l = max(0., .141 - x);
    float clothX = r > 0. ? r*2.12/(2.12-.269) : l*2.12/(2.12+.141);
    t -= (.085*cos(clothX*19.99)) / max(.001,d.z);
    planeHit = p + d*t;
    x = -planeHit.x;
    y = planeHit.y + 1.685;
    float seam = max(.141-x, x-.269);
    clothX = x > .269 ? (x-.269)*2.12/(2.12-.269)
                      : (.141-x)*2.12/(2.12+.141);
    float arch = 2.506 + 1.02*sqrt(saturate(1.-(x/2.12)*(x/2.12)));
    if (y > arch || abs(x) > 2.12)
        return half3(.014,.010,.012); // The walnut and the shadow above the fold.
    half cloth = smoothstep(-.008, .008, seam)
              * smoothstep(-.008, .008, y-ArrivalClosedHem(max(0.,clothX)));
    half3 street = StreetPlates(StreetRay(p,d)).rgb;
    return lerp(street, ArrivalVelvet(max(0.,clothX),y), cloth);
}
#endif
