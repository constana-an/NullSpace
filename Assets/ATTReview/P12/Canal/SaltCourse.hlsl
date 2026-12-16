#ifndef ATT_SALT_COURSE
#define ATT_SALT_COURSE
// Projection in metres, shared by old plaster, shop fronts and new masonry.
float2 tideStreet(float3 w){
    float2 v=w.xz-float2(240,70);
    return float2(dot(v,float2(-.51637416,.85636308)),dot(v,float2(-.85636308,-.51637416)));
}
float tideGrain(float2 p){return SAMPLE_TEXTURE2D(_Grain,sampler_Grain,p/256).r;}
float tideHash(float2 p){
    float3 v=frac(float3(p.xyx)*float3(.1031,.11369,.13787));
    v+=dot(v,v.yzx+19.19);return frac((v.x+v.y)*v.z);
}
// Two old high-water marks, flaked salt and rain shadows below the coping.
float3 brine(float3 c,float3 w,float3 n,float3 eye){
    float2 xz=tideStreet(w);
    float h=w.y+29+saturate((xz.y-370)/15);
    float2 q=float2(xz.y+xz.x*.817,h);
    float weather=tideGrain(q*1.268)*.65+tideGrain(q*4.4)*.35;
    float streak=tideGrain(q*float2(14,.75)+weather*.71);
    float chip=tideGrain(q*26.68);
    float fine=tideGrain(q*108);
    float run=smoothstep(.44,.75,streak+.35*(weather-.49));
    float broken=(weather-.5)*.42+.056*(chip-.5)+.024*(fine-.5);
    float saltEdge=h-1.034+broken+.13*(tideGrain(q*.38)-.5)+.066*sin(q.x*1.91)+.04*sin(q.x*.21);
    float damp=1-smoothstep(-.37,.37,saltEdge-.31*run);
    float salt=exp(-abs(saltEdge)*24)+.42*exp(-abs(h-3.21+broken)*15);
    float vertical=1-abs(n.y);
    float lower=1-smoothstep(1,9,h);
    float stain=saturate(damp*.83+.141*run+.12*weather)*vertical;
    float fr=pow(1-saturate(abs(dot(eye,n))),3);
    float grazing=saturate(dot(reflect(-eye,n),normalize(float3(-.79,.29,-.53))));
    float tide=1-smoothstep(-.3,1.85,w.y-_Water7+broken);
    float dark=1-smoothstep(.0,.32,h+broken*.19);
    float3 wet=c*(1.03+.34*(weather-.48)+.18*(fine-.49));
    wet*=lerp(1,float3(.49,.665,.653),stain);
    wet+=float3(.012,.046,.043)*stain*(.09+.84*weather)*(.4+.75*run);
    wet+=float3(.216,.17,.109)*salt*smoothstep(.1,.62,chip+.35*(fine-.5))*vertical;
    wet+=float3(.108,.073,.057)*smoothstep(.827,.96,chip*.64+fine*.36+.11*damp)*damp*vertical;
    wet+=float3(.83,.408,.182)*pow(grazing,44)*(.14+.43*stain+.3*tide)*fine;
    wet+=float3(.122,.189,.254)*fr*(.5*stain+.34*tide)*streak;
    // Thin dark ribbons collect under lime scale, with isolated mineral deposits.
    wet*=1-.61*dark-.16*vertical*exp(-abs(saltEdge+.087)*12)*(.34+weather);
    wet*=1-.19*vertical*run*smoothstep(.17,.41,weather)*(1-smoothstep(1.17,4.62,h));
    return lerp(c,wet,lower*smoothstep(74,87,xz.y));
}
#endif
