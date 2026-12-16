#ifndef RIVIERA_ESTUARY
#define RIVIERA_ESTUARY
float _Water7;
// Confine the shelf to the approach between the bend and the canal.
// Use the first water level only. Mirror and finale cameras retain the existing view.
float coastWeight(){
    float3 e=_WorldSpaceCameraPos;
    float zone=smoothstep(13,24,e.x)*(1-smoothstep(168,179,e.x));
    zone*=1-smoothstep(15,26,abs(e.z-84));
    // Keep the western sky in view for the full elevated loop.
    float high=smoothstep(134,148,e.x)*(1-smoothstep(244,255,e.x));
    high*=smoothstep(73,80,e.z)*(1-smoothstep(148,162,e.z));
    float landing=1-smoothstep(13,23,length(e.xz-float2(240,70)));
    high=max(high,landing);
    zone=max(zone,high*smoothstep(16,20,e.y));
    return zone*smoothstep(5,7.6,e.y)*(1-smoothstep(.01,.12,abs(_Water7+7)));
}
float coastHash(float2 p){
    float3 v=frac(float3(p.xyx)*float3(.1031,.103,.0973));
    v+=dot(v,v.yzx+33.33);
    return frac((v.x+v.y)*v.z);
}
float field(float2 p){
    float2 i=floor(p),f=frac(p);
    f=f*f*(3-2*f);
    return lerp(lerp(coastHash(i),coastHash(i+float2(1,0)),f.x),
                lerp(coastHash(i+float2(0,1)),coastHash(i+1),f.x),f.y);
}
float skyNoise(float2 p){
    float f=0,k=.54;
    for(int i=0;i<5;i++){
        f+=field(p)*k;
        p=mul(float2x2(1.73,-1.16,1.16,1.73),p)+11.32;k*=.506;
    }
    return f;
}
float3 shoreSun(float day){return normalize(float3(-.92,.044+.31*day,-.398));}
float3 vespersSky(float3 d,float day,float t){
    float sun=saturate(dot(d,shoreSun(day)));
    float y=max(0,d.y);
    float horizon=exp(-y*6.6);
    float3 sky=lerp(float3(.093,.103,.259),float3(.68,.314,.318),exp(-y*3.23));
    sky=lerp(sky,float3(1.04,.513,.274),horizon*.96);
    sky+=float3(.73,.335,.122)*pow(sun,13);
    // Sloping bands of cirrus catching the last light from below.
    float2 p=float2(atan2(d.z,-d.x)*3.5,y*15.5)+float2(t*.004,1.3);
    float f=skyNoise(p+float2(0,field(p*.74)*1.28));
    // Blend to a continuous projection across the eastward atan2 seam.
    if(d.x>.68){
        float2 east=float2(d.z*3.5,y*15.5)+float2(t*.004,1.3);
        f=lerp(f,skyNoise(east+float2(0,field(east*.74)*1.28)),smoothstep(.68,.944,d.x));
    }
    float wisp=smoothstep(.508,.705,f)*smoothstep(.006,.14,y);
    float3 silver=lerp(float3(1.36,.742,.408),float3(.412,.243,.353),smoothstep(.535,.764,f));
    sky=lerp(sky,silver,wisp*.64);
    float glow=pow(sun,196)*.53+pow(sun,730)*.75;
    sky+=float3(1,.61,.238)*glow+float3(3.7,2.55,1.84)*smoothstep(.99942,.99972,sun);
    return sky;
}
#endif
