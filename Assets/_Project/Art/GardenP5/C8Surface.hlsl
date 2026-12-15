#ifndef C8_SURFACE_INCLUDED
#define C8_SURFACE_INCLUDED

// GGX distribution, Schlick Fresnel and Smith masking. The remaining
// dielectric diffuse and indirect terms come from the local sky and sun.
half3 GardenHighlight(half3 base,half3 n,half3 view,half3 sun,half metal,half roughness)
{
    float3 h=SafeNormalize(view+sun);
    float nl=saturate(dot(n,sun));
    float nv=max(.02,dot(n,view));
    float nh=saturate(dot(n,h));
    float a=max(.085,roughness*roughness);
    float a2=a*a;
    float d=nh*nh*(a2-1)+1;
    float distribution=a2/(PI*d*d);
    float mask=.5/max(.015,nl*lerp(nv,1,a)+nv*lerp(nl,1,a));
    half3 f0=lerp(half3(.038,.038,.038),base,metal);
    half f=1-saturate(dot(view,h));
    half3 fresnel=f0+(1-f0)*(f*f*f*f*f);
    return min(2.8,fresnel*(distribution*mask));
}

// Convert height changes on a face to a world-space gradient. Long fibres
// stay aligned with the member UV even when the borrowed piece is rotated.
half3 GrainNormal(float3 p,half3 n,float height)
{
    float3 dx=ddx(p),dy=ddy(p);
    float3 u=cross(dy,n),v=cross(n,dx);
    float det=dot(dx,u);
    float3 grad=(ddx(height)*u+ddy(height)*v)*sign(det)/max(1e-7,abs(det));
    return normalize(n-grad*rsqrt(1+32*dot(grad,grad)));
}
#endif
