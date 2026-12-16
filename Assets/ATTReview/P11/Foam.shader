Shader "ATT/Undertow" {
 Properties { _Kind("Surface",Float)=0 _Grain("Noise",2D)="gray"{} }
 SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
 Pass {
 Cull Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_Grain);SAMPLER(sampler_Grain);
 TEXTURE2D(_Glass7);SAMPLER(sampler_Glass7);
 TEXTURE2D(_Noon7);SAMPLER(sampler_Noon7);
 float4 _Hull11;
 float _Kind,_Time6,_Day6,_Water7,_Cut7,_Ebb7;
 struct V{float4 pos:SV_POSITION;float3 w:TEXCOORD0;float3 n:TEXCOORD1;float3 color:TEXCOORD2;float4 screen:TEXCOORD3;float2 uv:TEXCOORD4;};
 V vert(float3 p:POSITION,float4 c:COLOR,float3 normal:NORMAL,float2 uv:TEXCOORD0){
    V o;
    if(_Kind==6)p.z+=max(0,-p.y)*.052*sin(p.x*5.6+_Time6*1.48);
    o.w=TransformObjectToWorld(p);o.pos=TransformWorldToHClip(o.w);
    o.n=TransformObjectToWorldNormal(normal);o.color=pow(max(.0003,c.rgb),2.12);
    o.screen=ComputeScreenPos(o.pos);o.uv=uv;return o;
 }
 float noise(float2 p){return SAMPLE_TEXTURE2D(_Grain,sampler_Grain,p/256).x;}
 float fb(float2 p){return .52*noise(p)+.27*noise(2.07*p)+.14*noise(4.17*p)+.07*noise(8.14*p);}
 float waveNoise(float2 p){
    return noise(p)*.52+noise(p*2.17+13)*.29+noise(p*4.51)*.19;
 }
 float3 dome(float3 d){
    float t=_Time6;
    float h=saturate(d.y*2.68);
    float3 sun=normalize(float3(-.82,.042-.028*_Ebb7,-.57));
    float a=saturate(dot(d,sun));
    float3 c=lerp(float3(.98,.346,.211),float3(.094,.069,.332),sqrt(h));
    c=lerp(c,float3(.963,.194,.332),.55*exp(-abs(h-.331)*5));
    float2 q=d.xz*float2(3.55,6.86)/(.118+max(0,d.y))+float2(.016*t,0);
    float g=fb(q+fb(q*.42)*2);
    float cloud=smoothstep(.44,.68,g)*smoothstep(.006,.097,d.y);
    c=lerp(c,lerp(float3(1.54,.497,.328),float3(.185,.074,.246),smoothstep(.46,.68,g)),cloud*.83);
    c+=float3(1,.412,.113)*(.48*pow(a,10)+.84*pow(a,186)+.4*pow(a,922));
    c+=float3(2.5,2.2,1.34)*smoothstep(.99974,.99981,a);
    return c;
 }
 half4 frag(V i):SV_Target{
    float3 w=i.w,d=normalize(w-_WorldSpaceCameraPos);
    if(_Kind==3)return half4(dome(d),1);
    if(_Kind==10){
       clip(w.y-_Cut7);
       float ridge=sin(w.y*37+dot(w.xz,float2(16,15)));
       return half4(float3(1.15,.588,.18)*(.84+.16*ridge)*(.52+.48*abs(dot(normalize(i.n),float3(.55,.32,.78)))),1);
    }
    if(_Kind==9){
       float2 face=float2(w.x*.47+w.z*.91,w.y);
       float a=fb(face*.29);
       float b=fb(face*float2(.85,3)+a*2);
       float layer=frac(w.y*.53+.24*a+.036*face.x);
       float3 stone=lerp(float3(.097,.068,.096),float3(.85,.53,.378),smoothstep(.23,.78,.6*a+.4*b));
       stone*=.69+.36*saturate(dot(normalize(i.n),float3(.65,.44,-.59)));
       stone*=.66+.33*smoothstep(.02,.23,layer);
       stone*=.52+.47*smoothstep(-3,2,w.y-_Water7+a);
       return half4(lerp(stone,float3(.66,.234,.287),saturate(distance(w,_WorldSpaceCameraPos)*.0018)),1);
    }
    float2 p=w.xz-_Hull11.xy;
    float2 x=_Hull11.zw,y=float2(-x.y,x.x);
    float2 s=float2(dot(p,x),dot(p,y));
    // Long swell carries the reflected street. Short capillary waves break up the sun.
    float2 phase=float2(.15,-.24)*_Time6;
    float swell=waveNoise(s*float2(.22,.62)+phase*.53);
    float2 rip=float2(waveNoise(s*float2(.62,2.7)+phase+swell),
                     waveNoise(s*float2(.35,2.91)-phase+1.81*swell))-.5;
    float comb=waveNoise(s*float2(2.51,11.63)+swell*3.55+phase*1.81);
    rip.y+=.33*(comb-.5);
    float2 uv=i.screen.xy/i.screen.w+rip*.026;
    float4 r=SAMPLE_TEXTURE2D(_Glass7,sampler_Glass7,saturate(uv));
    float3 v=reflect(d,float3(0,1,0));
    v.xz+=rip*.06;v.y+=rip.y*.18;
    float3 ink=lerp(float3(.008,.159,.205),float3(.04,.049,.129),_Ebb7);
    float3 c=lerp(lerp(dome(normalize(v)),r.rgb,r.a)*.79,ink,saturate(.27+.77*abs(d.y)));
    float sun=pow(saturate(dot(normalize(v.xz),normalize(float2(-.82,-.57)))),117);
    float dist=distance(w,_WorldSpaceCameraPos);
    float sunlane=pow(sun,2.4)*smoothstep(.35,.82,comb+.68*rip.y);
    c+=float3(1,.52,.29)*(sun*(.108+pow(saturate(rip.y*1.87+.41),6))+.93*sunlane);
    float foamline=length(s/float2(6.21,1.62));
    float contact=saturate(1-abs(foamline-1)*2.3);
    c=lerp(c,c*float3(.24,.4,.49),contact*(1-smoothstep(12,12.9,_Ebb7*32)));
    float horizon=smoothstep(139,511,dist);
    c=lerp(c,float3(.467,.234,.319)+float3(.488,.207,.083)*pow(sun,.071),horizon*.79);
    float age=max(0,_Ebb7*32-12);
    float front=length(s/float2(6.61,1.88))-.93-age*.59+rip.x*.13;
    float froth=exp(-abs(front)*8)+.4*exp(-abs(front-.39)*14);
    float lace=smoothstep(.32,.77,comb+.41*swell);
    c+=float3(.64,.907,1)*froth*(.33+lace*.64)*(1-smoothstep(.3,3.9,age));
    // Two spreading, broken wakes remain on the surface after the hull stops.
    float wake=length(s/float2(1.71,1))-.9*age-.51*(swell-.5);
    float decay=smoothstep(0,.41,age)*(1-smoothstep(1.1,6.8,age));
    c+=float3(.235,.48,.52)*lace*decay*(exp(-abs(wake-2.03)*3.67)+.56*exp(-abs(wake-2.7)*4));
    return half4(c,1);
 }
 ENDHLSL
 }
 }
}
