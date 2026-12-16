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

// Trace the same world-space volume on cloud and rock fragments. A cliff
// terminates the march at its surface, including in the gaps between banks.
#ifdef C8_VALLEY
TEXTURE3D(_Valley); SAMPLER(sampler_Valley);
half3 ValleyLight(float4 pixel, float limit, half3 background)
{
    float3 eye=GetCameraPositionWS();
    float2 uv=GetNormalizedScreenSpaceUV(pixel);
    float3 ray=normalize(ComputeWorldSpacePosition(uv,.5,UNITY_MATRIX_I_VP)-eye);
    float slope=max(.001,-ray.y);
    float start=max(0,eye.y-6.85)/slope;
    float end=min(limit,min(148.,max(.01,eye.y+9.54)/slope));
    UNITY_BRANCH if(end<=start || (ray.y>=0 && eye.y>=6.85)) return background;
    float2 wind=_Time.y*float2(-.097,.031);
    float rim=exp2(-4.3*length(ray-float3(.17,.19,.963)));
    float3 light=0;
    float trans=1;
    // Fixed intervals relative to the eye keep a silhouette from re-spacing
    // every sample in front of it. Shorten only the last step at a wall.
    float spacing=clamp(.143/(.25+slope),.164,.48);
    // Interleave neighbouring rays within a step to suppress regular bands.
    float phase=CloudNoise(floor(pixel.xy));

    float t=start;
    [loop] for(int j=0;j<112;j++)
    {
        // Preserve the fine step in the middle distance. A geometric
        // progression here stretches fine cloud features into visible bands.
        float stepSize=spacing*(1.+1.85*smoothstep(34.,109.,t));
        float width=min(stepSize,end-t);
        float sampleAt=phase;
        phase=frac(phase+.618033989);
        float3 p=eye+ray*(t+sampleAt*width);
        float h=p.y+6.47*(1-smoothstep(18.,38.,p.z));
        if(h<7.)
        {
            float3 coord=float3((p.x+wind.x)/80.,(h+3.)*.1,(p.z+wind.y)/80.);
            float2 cloud=SAMPLE_TEXTURE3D_LOD(_Valley,sampler_Valley,coord,0).rg;
            float density=cloud.x;
            if(density>.008)
            {
                // Shear with altitude so the fine structure rolls over the
                // crest. Filter out details smaller than one integration step.
                float2 q=p.xz+wind*.94+float2(.65,-.39)*h;
                float2 uvw=float2(.8*q.x+.6*q.y,.8*q.y-.6*q.x);
                float swell=CloudNoise(uvw*.69);
                float curl=CloudNoise(q*1.34+.73*swell);
                float ridge=(swell-.5)*.72+(curl-.5)*.47*saturate(1.43-stepSize);
                density=saturate(density+ridge*min(1.,density*4.)*(1.-density*.8));
                float sun=saturate(cloud.y+.26*ridge+.12*(swell-.5));
                sun=sun*sun*(.64+.36*sun);
                float top=saturate(.33+.121*h);
                half3 ambient=lerp(half3(.026,.057,.109),half3(.229,.377,.474),top);
                half3 scatter=ambient+(half3(.89,.663,.371)+half3(.74,.37,.109)*rim)*sun;
                scatter=lerp(scatter,unity_FogColor.rgb,smoothstep(32.,125.,t));
                float alpha=1-exp2(-1.22*density*width);
                light+=trans*alpha*scatter;
                trans*=1-alpha;
            }
        }
        t+=width;
        if(trans<.008 || t>=end) break;
    }
    return light+trans*background;
}
#endif
#endif
