Shader "ATT/Vespers" {
 Properties {
  _Grain("Stone aggregate",2D)="gray"{}
  _Visibility("Ambient and lantern masks",2D)="white"{}
  _Warmth("Lantern power",Float)=1
  _Street("Outdoor light field",Float)=0
  _Relief("Material relief",Float)=1
 }
 SubShader {
 Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
 Pass {
 Cull Off
 HLSLPROGRAM
 #pragma target 3.5
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_Grain);SAMPLER(sampler_Grain);
 TEXTURE2D(_Visibility);SAMPLER(sampler_Visibility);
 CBUFFER_START(UnityPerMaterial)
 float _Warmth,_Relief,_Street;
 CBUFFER_END
 float _Day6,_Time6;
 struct Data {
    float4 pos:SV_POSITION;
    float3 w:TEXCOORD0;
    float3 n:TEXCOORD1;
    float3 uv:TEXCOORD2;
    half3 alb:TEXCOORD3;
 };
 Data vert(float3 p:POSITION,float3 n:NORMAL,half4 col:COLOR,float2 uv:TEXCOORD0){
    Data o;
    float kind=round(col.a*255);
    if(kind==7){
        float edge=saturate((5.36-p.y)*.48);
        p.z+=edge*(.107*sin(_Time6*1.5+2.66*p.x+p.y)+.044*sin(3*_Time6+5*p.x));
    }
    o.w=p;o.n=n;o.pos=TransformObjectToHClip(p);
    o.alb=pow(max(.001,col.rgb),2.2);o.uv=float3(uv,kind);return o;
 }
 float grain(float2 p){return SAMPLE_TEXTURE2D(_Grain,sampler_Grain,p/256).r-.5;}
 float3 lamp(float3 at,float3 p,float3 n,float3 v,float3 base,float mask,float gloss,float shine){
    float3 delta=at-p;
    float d2=max(.025,dot(delta,delta)),d=sqrt(d2);
    float3 l=delta/d,h=normalize(l+v);
    float fade=1-smoothstep(3.4,6.55,d);
    float f=fade/(d2+.21);
    float ndl=saturate(dot(n,l));
    float spec=pow(saturate(dot(h,n)),gloss)*shine;
    float3 bounce=base*float3(.13,.049,.025)*(1+max(0,-n.y));
    float direct=mask*(.72+.28*saturate(-l.y+.5));
    float3 light=f*(bounce+direct*(base*ndl+spec)*float3(1,.531,.216));
    float along=max(0,dot(delta,v));
    float3 r=delta-v*along;
    float glow=exp(-dot(r,r)*12)*.145*step(0,dot(delta,v))*fade;
    return light*2.22+glow*float3(1,.44,.105);
 }
 half4 frag(Data i, bool front:SV_IsFrontFace):SV_Target{
    float3 p=i.w,w=TransformObjectToWorld(p),n=normalize(i.n);
    float3 v=normalize(_WorldSpaceCameraPos-w);
    int k=(int)round(i.uv.z);
    if(!front&&(k==7||k==8))n=-n;
    float4 vis=SAMPLE_TEXTURE2D_LOD(_Visibility,sampler_Visibility,i.uv.xy,0);
    float ao=.105+.895*vis.x*vis.x;
    float climb=saturate((p.x-65)/53)*17.7;
    float crossStreet=smoothstep(41,46,-p.z)*smoothstep(0,3.2,p.x);
    float openSky=smoothstep(32,48,-p.z);
    float side=lerp(p.x,p.z+47,crossStreet);
    float2 uv=float2(p.x+.64*p.z+.16*p.y,p.y+.72*p.z-.56*p.x);
    float2 wood=float2(p.z+p.x*.8,p.y*.095+p.z*.026);
    float2 uv0=k==3?wood:uv;
    float grit=grain(uv0*162),sand=grain(uv0*49),vein=grain(uv0*10.6);
    float stain=grain(uv*2.43)+.54*grain(uv*5.8)+.32*vein;
    float chip=smoothstep(.286,.515,stain+.61*sand+.37*grit);
    float wear=_Relief*(.22*stain+.18*vein+.24*sand+.34*grit-.28*chip);
    float3 base=i.alb*(1+wear*(k==4||k==5?.31:1));
    if(k<3)base*=lerp(float3(.63,.56,.49),1,smoothstep(.025,.6,p.y-climb+.18*stain));
    float3 uneven=float3(grit+.5*vein,sand+.47*grit,sand-grit);
    n=normalize(n+uneven*_Relief*(k==2?.053:k==4||k==5?.02:.067));
    float ndv=saturate(dot(v,n));
    float fresnel=pow(1-ndv,4);
    float polish=k==2?saturate(.79-.31*abs(side)+stain*.33+vein*.226):0;
    float gloss=k==2?lerp(24,139,polish):k==4?76:k==5?109:25;
    float shine=k==2?.034+.42*polish*polish:k==4?1.1:k==5?.54:k==3?.092:.035;
    float day=saturate((_Day6-.05)*1.13);
    float3 sky=lerp(float3(.083,.114,.225),float3(.335,.47,.649),day);
    float3 sunset=float3(1,.428,.202);
    float3 L=normalize(float3(-.78,.29+.55*day,-.47));
    float rim=smoothstep(1.96,4.3,p.y+.26*p.z);
    if(_Street>.5){
        rim=lerp(smoothstep(1.92,5.6,p.y),.62+.22*smoothstep(55,104,p.x),openSky);
        sky+=openSky*float3(.053,.047,.038);
    }
    float daylight=lerp(.042,.55,rim)+.46*day;
    float3 c=base*ao*(sky*(.6+.44*n.y)+sunset*daylight*saturate(dot(n,L)));
    float3 refl=reflect(-v,n);
    float top=smoothstep(.06,.44,refl.y);
    float3 env=lerp(float3(.65,.218,.158),float3(.192,.272,.58),top);
    c+=ao*env*(.15+.61*fresnel)*shine;
    c+=ao*sunset*shine*pow(saturate(dot(refl,L)),26);
    float3 lights;
    float3 foot=float3(p.x<0?-1.45:1.45,1.255,-7.4);
    if(_Street>.5){
        float3 N=normalize(i.n);
        float3 tangent=normalize(cross(N,abs(N.y)>.9?float3(1,0,0):float3(0,1,0)));
        float2 slope=(vis.ba*255-127)/127;
        float3 incident=tangent*slope.x+cross(N,tangent)*slope.y+N*sqrt(saturate(1-dot(slope,slope)));
        float spec=pow(saturate(dot(n,normalize(incident+v))),gloss)*shine;
        float energy=vis.g*vis.g*2;
        lights=2.22*float3(1,.531,.216)*(base*energy+spec*min(1.,energy*2.45));
        if(k==2){
            float glint=pow(saturate(dot(refl,incident)),38);
            lights+=float3(1,.55,.24)*glint*polish*polish*min(1.,energy*4);
        }
        // Match the two existing lanterns on the far side of the brass joint.
        // Fade to the baked field across three rows of flags.
        if(p.z>-11.5&&p.z<=-10&&abs(p.x)<1.6){
            float3 spill=lamp(float3(2.74,2.44,-6.52),p,n,v,base,1,gloss,shine)
                        +lamp(foot,p,n,v,base,0,gloss,shine)*.425
                        +lamp(float3(0,3.74,-3.91),p,n,v,base,1,gloss,shine);
            lights=lerp(spill,lights,smoothstep(10,11.5,-p.z));
        }
    }else{
        lights=lamp(float3(-2.38,2.36,1.43),p,n,v,base,vis.g,gloss,shine)
                     +lamp(float3(2.74,2.44,-6.52),p,n,v,base,vis.b,gloss,shine)
                     +lamp(float3(2.78,2.71,3.67),p,n,v,base,vis.a,gloss,shine)*.52;
        // Rail lights, shaded glass pendant and bounced light from the casement.
        float below=smoothstep(-8.28,-7.82,p.z);
        lights+=lamp(foot,p,n,v,base,below,gloss,shine)*.425;
        lights+=lamp(float3(0,3.74,-3.91),p,n,v,base,1,gloss,shine)*lerp(1.02,.16,smoothstep(3.5,4.24,p.y));
        lights+=lamp(float3(3.59,1.69,-.5),p,n,v,base,1,gloss,shine)*.21;
    }
    c+=lights*(.27+.73*ao)*_Warmth*(1-.84*day);
    if(k==4){
        c+=base*ao*.116;
        c*=lerp(.26,1,smoothstep(.055,.31,max(base.r,base.g)));
    }
    if(k==8)c+=base*(.24+.23*abs(n.z));
    if(k==2&&_Street<.5){
        // An elongated grazing highlight on worn flags, broken by joints and roughness.
        float3 r=normalize(refl);
        float sparkle=pow(saturate(dot(r,normalize(foot-p))),42);
        float high=pow(saturate(dot(r,normalize(float3(0,3.74,-3.91)-p))),56);
        c+=float3(1,.61,.32)*(sparkle*.46+high*.255)*polish*polish*_Warmth;
    }
    if(k==6)c=float3(3.8,1.91,.67)*(1-.44*day);
    if(k==7)c+=base*float3(.19,.074,.052)*(.65+.35*n.z);
    if(k==9){
        // Vary the transmitted warmth with height.
        float gradient=.71+.17*sin(p.y*2.62-1)+.18*vein;
        c+=base*float3(1.62,1.56,1.2)*gradient*(1-.66*day);
    }
    float dist=distance(w,_WorldSpaceCameraPos);
    float fog=1-exp(-max(0,dist-9)*.005);
    return half4(lerp(c,lerp(float3(.62,.258,.311),float3(.68,.84,.95),day),fog),1);
 }
 ENDHLSL
 }
 }
}
