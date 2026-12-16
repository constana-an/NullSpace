Shader "ATT/Riviera/Headland" {
 Properties { _Rock ("Limestone",2D)="gray"{} }
 SubShader {
 Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
 Pass {
 Cull Off
 HLSLPROGRAM
 #pragma target 3.5
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Estuary.hlsl"
 TEXTURE2D(_Rock);SAMPLER(sampler_Rock);
 float _Day6,_Time6;
 struct V {float4 pos:SV_POSITION;float3 w:TEXCOORD0;float3 n:TEXCOORD1;float4 color:TEXCOORD2;float2 light:TEXCOORD3;};
 float panorama(){
    float3 e=_WorldSpaceCameraPos;
    float a=1-smoothstep(18,31,length(e.xz-float2(240,70)));
    a*=smoothstep(4,9,e.y);
    float b=1-smoothstep(24,38,length(e.xz-float2(-95,-132)));
    b*=smoothstep(-14,-6,e.y);
    float scope=1-smoothstep(2,7,length(e-float3(175.44,-6,24.06)));
    return max(coastWeight(),max(scope,max(a,b))*(1-smoothstep(-6.95,-5,_Water7)));
 }
 V vert(float3 p:POSITION,float3 n:NORMAL,float4 c:COLOR,float2 uv:TEXCOORD0){
    V o;
    o.w=TransformObjectToWorld(p);o.n=TransformObjectToWorldNormal(n);
    float k=round(c.a*255);
    float fall=min(0,_Water7+7);
    if(k>=64){o.w.y+=fall;c.a-=64.0/255;}
    else if(k>=32)c.a-=32.0/255;
    else if(k==22)o.w.y+=fall*(1-smoothstep(-9,4,o.w.y));
    else if(k==10||k==23)o.w.y+=fall*(1-smoothstep(-8,-3,o.w.y));
    o.pos=panorama()>0?TransformWorldToHClip(o.w):float4(0,0,0,1);
    o.color=c;o.light=uv;return o;
 }
 float chip(float2 p){return SAMPLE_TEXTURE2D(_Rock,sampler_Rock,p/256).r-.5;}
 half4 frag(V i):SV_Target{
    float weight=panorama();
    if(weight<1)clip(weight-coastHash(floor(i.pos.xy)));
    float3 w=i.w,n=normalize(i.n),v=normalize(_WorldSpaceCameraPos-w);
    float dist=distance(w,_WorldSpaceCameraPos);
    int kind=(int)round(i.color.a*255);
    float3 base=pow(max(i.color.rgb,.002),2.2);
    float2 uv=float2(w.x+.753*w.z,w.y+.17*w.x-.218*w.z);
    float broad=field(uv*.52)-.5,grain=chip(uv*4),speck=chip(uv*34);
    float detail=broad*.27+grain*.22+speck*.22;
    float ao=.11+.89*pow(saturate(i.light.x),1.35);
    float3 L=normalize(float3(-.88,.27,-.43));
    float3 sun=float3(1,.49,.226);
    float3 sky=float3(.266,.299,.419);
    if(kind==10){
        // Beds split on a common dip across neighbouring crags.
        float bed=w.y*.74+.105*w.x-.26*w.z+.45*broad+.166*grain;
        float width=max(.013,fwidth(bed));
        float vein=1-smoothstep(0,width+.028,abs(frac(bed)-.5));
        float strata=.13*sin(bed*2.39)+.084*sin(bed*5.67)+.116*chip(uv*1.29);
        float crack=vein*saturate(.18/width);
        float rift=abs(frac(.18*w.x+.27*w.z+.24*broad+.08*grain+.035*w.y)-.5);
        base*=1+strata-.39*crack+detail-.24*(1-smoothstep(.004,.057,rift));
        float moss=smoothstep(.38,.77,n.y+.6*broad+.18*grain);
        base=lerp(base,float3(.14,.166,.06),moss*.74);
        base*=lerp(float3(.24,.28,.36),1,smoothstep(-.02,3.7,w.y-_Water7+broad*.8));
        n=normalize(n+float3(grain,broad,speck)*.307);
    }else if(kind==12){
        float2 tile=float2(abs(n.x)>.5?w.z:w.x,w.y*1.7+w.z*.3);
        float ribs=sin(tile.x*23)*.08+sin(tile.y*12)*.07;
        base*=1+.55*detail+ribs*(1-smoothstep(18,62,dist));
    }else if(kind==23){
        float2 st=float2(abs(n.z)>.5?w.x:w.z,w.y)/float2(1.4,.65);
        st.x+=floor(st.y)*.5;
        float2 seam=smoothstep(.433,.5,abs(frac(st)-.5));
        base*=.85+.18*coastHash(floor(st))-.23*max(seam.x,seam.y)+detail;
    }else if(kind==16||kind==18){
        float fleck=field(uv*5.6);
        base*=.65+.83*fleck;ao=.53+.47*ao;
        sky*=1.22;
    }else base*=1+detail*.68;
    float back=pow(saturate(dot(-v,L)),6);
    float key=dot(n,L);
    float direct=(.19+.81*i.light.y)*saturate(key);
    float3 c=base*(sky*(.61+.4*n.y)*ao+sun*(.097*ao+1.23*direct));
    if(kind==11||kind==13||kind==19){
        c+=base*float3(.262,.159,.087)*(.33+.67*ao)*saturate(.86+.35*n.x);
    }
    if(kind==15)c=base*(1.03+.56*coastHash(floor(w.xz)))+.012;
    if(kind==21)c=float3(3.3,1.82,.48);
    if(kind==16||kind==18)c+=float3(.13,.075,.017)*back*saturate(n.y+.11)*i.light.y;
    if(kind==19||kind==20)c+=sun*pow(saturate(dot(n,normalize(L+v))),27)*1.35;
    if(kind==24)c+=base*sun*.66;
    float d=max(0,dist-14);
    float haze=1-exp(-d*(.0037+.0022*exp(-max(w.y,0)*.049)));
    float3 air=lerp(float3(.40,.295,.414),float3(.892,.426,.281),pow(saturate(dot(-v,shoreSun(_Day6))),8));
    if(kind==22){
        c=base*.41+float3(.042,.044,.109)+saturate(n.y)*float3(.074,.04,.019);
        haze=clamp(.612+(dist-247)*.00121,.37,.965);
        // Ease the foot of the far ridges into the marine haze.
        haze=lerp(.937,haze,smoothstep(-7,3.4,w.y-min(0,_Water7+7)));
        float toward=saturate(dot(normalize(-v.xz),normalize(float2(-.92,-.398))));
        float3 mist=lerp(float3(.528,.272,.369),float3(1,.449,.223),pow(toward,7));
        air=lerp(mist,air,smoothstep(-7,6,w.y-min(0,_Water7+7)));
    }
    return half4(lerp(c,air,haze),1);
 }
 ENDHLSL
 }
 }
}
