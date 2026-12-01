// Chapter 5 round 3 (c5-look2-r3, 2026-11-30; user: "make every bridge say the same three things"): the shared vocabulary
// of the chapter's bridges, used by SHD_Boullee_AnamorphPaint (the alignment figures' paint), SHD_Boullee_Bridge (their
// stone tread) and SHD_Boullee_ShadowSurface (H1's shadow bridge, D2's gold light band, N5's moon-white slabs):
//   preview / not in force   broken lines and fragments only, never a continuous walking surface (BridgeDash, BridgeChunk)
//   in force                 the continuous tread: slab, joints, the two lit edges (each shader's own look)
//   joined                   a light where the tread meets the bank (BridgeJoinGlow; _BridgeJoin from
//                            Rendering/BoulleeBridgeState: rises after the bridge comes into force, then settles)
// Hand-written HLSL (project rule: no Shader Graph).
#ifndef BOULLEE_BRIDGE_STATE_INCLUDED
#define BOULLEE_BRIDGE_STATE_INCLUDED

// 1 on the dashes of a line running along x (metres): dashes `period` long, `duty` of it drawn, anti-aliased
half BridgeDash(float x, float period, float duty)
{
    float u = x / period;
    float f = frac(u);
    float aa = clamp(fwidth(u), 1e-4, 0.25);
    return (half)(smoothstep(0.0, aa, f) * (1.0 - smoothstep(duty - aa, duty, f)));
}

float BridgeHash(float2 p) { return frac(sin(dot(p, float2(41.3, 289.1))) * 43758.5453); }

// 1 on the kept pieces of a surface broken into `cell`-metre chunks (about `keep` of them), each with a dark gap round it
half BridgeChunk(float2 xz, float cell, float keep)
{
    float2 g = xz / cell;
    float2 i = floor(g), f = frac(g);
    float2 aa = clamp(fwidth(g), 1e-4, 0.25);
    float2 gap = smoothstep(0.08, 0.08 + aa, f) * (1.0 - smoothstep(0.92 - aa, 0.92, f));
    return (half)(step(BridgeHash(i), keep) * gap.x * gap.y);
}

// the joined light at signed distance d (metres) from the bank edge: a bright seam on the edge and a short wash along
// the tread (len metres); 0 while not joined
half BridgeJoinGlow(float d, float len, half join)
{
    half seam = (half)exp(-abs(d) * 26.0);
    half band = (half)saturate(1.0 - abs(d) / max(len, 1e-3));
    return join * (seam * 0.9h + band * band * 0.4h);
}

#endif
