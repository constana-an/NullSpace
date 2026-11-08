#ifndef NULLSPACE_PAPER_LUT_INCLUDED
#define NULLSPACE_PAPER_LUT_INCLUDED
// Blender's exact display transform (AgX, "Medium High Contrast") as a 32^3 LUT (Tools/Blender/hero/tools/agx_lut.py,
// Art/Textures/TEX_PaperAgX_LUT.png; checked: 0.15 % mean / 0.8 % p99 against Blender on a Unity HDR frame).
// URP tonemapping is off in the compiled paper volume; the compiled shaders end with PaperLut(). The LUT is imported
// as sRGB, so the result is linear and goes straight to the sRGB target.
TEXTURE2D(_PaperLut);
SAMPLER(sampler_PaperLut);

float3 PaperLut(float3 c, float ev)
{
    const float N = 32.0, MIN_EV = -12.0, MAX_EV = 6.0;
    float3 x = saturate((log2(max(c * exp2(ev), 1e-12)) - MIN_EV) / (MAX_EV - MIN_EV)) * (N - 1.0);
    float b0 = floor(x.b);
    float b1 = min(b0 + 1.0, N - 1.0);
    float2 uv0 = float2((x.r + 0.5 + b0 * N) / (N * N), (x.g + 0.5) / N);
    float2 uv1 = float2((x.r + 0.5 + b1 * N) / (N * N), (x.g + 0.5) / N);
    float3 s0 = SAMPLE_TEXTURE2D_LOD(_PaperLut, sampler_PaperLut, uv0, 0).rgb;
    float3 s1 = SAMPLE_TEXTURE2D_LOD(_PaperLut, sampler_PaperLut, uv1, 0).rgb;
    return lerp(s0, s1, x.b - b0);
}
#endif
