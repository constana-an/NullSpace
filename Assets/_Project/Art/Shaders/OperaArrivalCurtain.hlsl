#ifndef NULLSPACE_OPERA_ARRIVAL_CURTAIN
#define NULLSPACE_OPERA_ARRIVAL_CURTAIN

#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

// Shared dressing for the curtain seen through 113 and the real draw curtain at the far threshold.
// Coordinates are the sewn-in metres of each leaf; the fold shading and braid stay with the cloth.
half3 ArrivalVelvet(float x, float y)
{
    float fold = 19.99*x + .14*sin(y*3 + x*4);
    float light = .48 + .21*cos(fold) + .14*pow(saturate(cos(fold-.85)), 6);
    float edge = abs(x-.052);
    float sideBraid = min(edge-.010, abs(x-.095)-.004);
    float bottomBraid = min(abs(y-.190)-.008, abs(y-.225)-.004);
    float arc = abs(length(float2(x+.062, (y-1.43)*.94))-.30);
    float crest = min(arc-.005, abs(arc-.031)-.003);
    float hem = min(min(sideBraid, bottomBraid), crest);
    float braid = 1-smoothstep(-.001, max(.001, fwidth(hem)), hem);
    half3 c = lerp(half3(.60,.134,.222), half3(.97,.69,.42), braid) * light;
    c *= (.63 + .44*saturate(y*.72)) * (1-.20*saturate(x*.48));
    return SRGBToLinear(c);
}

// The near hem carries the thread of street light; the grazing rays expose damp flagstones,
// not the distant arch. Both leaves still block the path until the actual curtain is drawn.
float ArrivalClosedHem(float x)
{
    return .071 + .028*pow(saturate(1-x/2.12), 2) + .013*cos(x*19.99);
}
#endif
