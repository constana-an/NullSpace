#include "Estuary.hlsl"
TEXTURE2D(_Shelf);SAMPLER(sampler_Shelf);
float2 shelfAt(float2 p){
    return SAMPLE_TEXTURE2D_LOD(_Shelf,sampler_Shelf,(p+float2(156,202))/512,0).rg*float2(31.875,85);
}
float3 bayLight(float3 w,float3 v,float day,float t){
    float d=distance(w,_WorldSpaceCameraPos);
    float2 p=w.xz;
    float2 axes=float2(dot(p,float2(-.398,.92)),dot(p,float2(.92,.398)));
    float flow=field(axes*.227+float2(t*.053,0));
    float2 q=axes*float2(.42,1.7)+flow*.89;
    float drift=field(q+float2(-t*.135,t*.33));
    float crest=field(q*float2(1.653,2.7)+float2(t*.177,-t*.69));
    float flicker=field(q*float2(3.1,5.3)-float2(.21,.55)*t);
    float wave=((drift-.5)*.48+(crest-.5)*.28+(flicker-.5)*.21)*lerp(1.,.69,smoothstep(33,153,d));
    float2 shelf=shelfAt(p+float2(wave,flow-.5)*1.1);
    float shore=shelf.x;
    float3 c=lerp(float3(.017,.084,.163),float3(.029,.269,.276),exp(-shore*.136));
    float3 view=normalize(-v);
    float2 bearing=normalize(view.xz);
    float toward=saturate(dot(bearing,normalize(float2(-.92,-.398))));
    float3 tint=lerp(float3(.528,.272,.369),float3(1,.449,.223),pow(toward,7));
    float fresnel=pow(1-saturate(v.y-.28*wave),3);
    c=lerp(c,tint,.032+.67*fresnel);
    // March the reflected view across the shelf height field, perturbed by ripples.
    float hit=0;
    if(d<250){
        float2 ray=bearing+float2(bearing.y,-bearing.x)*wave*.214;
        float grad=max(.018,v.y+wave*.36);
        float stepLen=.98;
        [unroll]for(int k=0;k<13;k++){
            float high=shelfAt(p+ray*stepLen).y;
            hit=max(hit,smoothstep(.17,1.35,high-stepLen*grad)*(1-stepLen*.004));
            stepLen*=1.474;
        }
    }
    c=lerp(c,float3(.029,.054,.096)+float3(.046,.041,.039)*flow,hit*.79);
    float glint=pow(toward,225)*smoothstep(.028,.303,wave+.107*(flow-.5));
    float disk=exp(-abs(dot(bearing,float2(-.398,.92)))*29)*smoothstep(-.09,.124,wave);
    float golden=(glint*1.45+disk*.94)*exp(-v.y*1.59);
    c+=float3(1,.574,.232)*golden*(1-hit);
    c+=float3(.119,.139,.173)*wave*(.61+.54*fresnel);
    float f=shore+wave*.87+sin(axes.x*1.3+t*.77)*.17;
    float foam=1-smoothstep(.32,1.1,f);
    foam+=.44*(1-smoothstep(.02,.39,abs(f-1.38-.5*sin(t*.96+flow*6))));
    c=lerp(c,float3(.87,.842,.767),saturate(foam*(.235+crest*.39)));
    return lerp(max(c,.005),tint,smoothstep(108,515,d)*.934);
}
