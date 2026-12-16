// West-facing coast, in Unity world metres. Reuse the lane's ray hierarchy.
#include "../C9Vespers/bake.h"
#include <cstdint>
constexpr float tide=-7.f;
enum Kind{ROCK=10,STUCCO,ROOF,TRIM,SHADE,PANE,TREE,BARK,BRUSH,DOME,BRONZE,BEACON,DISTANT,QUAY,CANVAS};
using M=Paint;
M stone{0xc6a488,ROCK},chalk{0xffefcf,STUCCO},trim{0xffe7c3,TRIM},ochre{0xd77a47,ROOF},
 teal{0x296360,SHADE},ink{0x273442,SHADE},green{0x284f42,TREE},grass{0x697142,BRUSH},
 gold{0xffb75e,BRONZE},lamp{0xffc062,BEACON},sand{0xd8bf9b,QUAY},sea{0x277683,DOME};
unsigned seed=293603;
float r(){seed=seed*1664525+1013904223;return (seed>>8)/16777216.f;}
float range(float a,float b){return a+(b-a)*r();}
M tint(M m,float a){
 int c=0;for(int i:{0,8,16})c|=int(min(255.f,((m.rgb>>i)&255)*a))<<i;
 return {c,m.kind};
}
V rot(float angle){return {cosf(angle),0,sinf(angle)};}
void box(V p,float w,float h,float d,M m,V x=X){
 V axis[]={x,Y,x.cross(Y)};float size[]={w/2,h/2,d/2};
 for(int i=0;i<3;i++)for(int k:{-1,1}){
  int j=(i+1)%3,l=(i+2)%3;
  V q=p+axis[i]*(k*size[i]),a=axis[j]*size[j],b=axis[l]*size[l];
  quad(q-a-b,q+a-b,q+a+b,q-a+b,m,axis[i]*k);
 }
}
void tube(V p,float h,float base,float top,M m,int n=10){
 for(int i=0;i<n;i++){
  V a=rot(2*pi*i/n),b=rot(2*pi*(i+1)/n),q=p+Y*h;
  quad(p+a*base,p+b*base,q+b*top,q+a*top,m,a+b);
  if(top>0)quad(q+a*top,q+b*top,q,q+a*(top*.5),m,Y);
 }
}
void rib(V p,V q,float radius,M m,int n=6){
 V axis=(q-p).unit(),a=axis.cross(fabsf(axis.y)<.9?Y:X).unit(),b=a.cross(axis);
 for(int i=0;i<n;i++){
  auto ring=[&](float t){return (a*cosf(t)+b*sinf(t))*radius;};
  V u=ring(i*2*pi/n),v=ring((i+1)*2*pi/n);
  quad(p+u,q+u,q+v,p+v,m,u+v);
 }
}
// Broken strata lean towards the water. Stagger both beds and vertical fractures.
void crag(V o,float w,float d,float h,M m,int n=10,int layers=3,float jag=.18){
 float angle=range(-.4,.4),lean=range(-.18,.21),pitch=range(-.15,.13);
 V x=rot(angle),z=x.cross(Y);
 vector<V> radial(n),last(n);
 for(int j=0;j<n;j++){
  V u=rot(2*pi*(j+range(-.19,.19))/n);
  radial[j]=(x*(u.x*w)+z*(u.z*d))*range(.81,1.15);
  last[j]=o+radial[j]*1.15;
 }
 V top=o+Y*h+X*(lean*w);
 for(int k=1;k<=layers;k++){
  float f=float(k)/layers;vector<V> next(n);
  for(int j=0;j<n;j++){
   V u=radial[j]*(1-.24f*f+range(-jag,jag));
   next[j]=o+X*(lean*w*f)+u+Y*(h*f+u.x*pitch+range(-.38,.38)*h/layers);
  }
  for(int j=0;j<n;j++){
   int b=(j+1)%n;
   M col=tint(m,range(.86,1.09));
   V a=last[j],e=last[b],c=next[b],l=next[j];
   quad(a,e,c,l,col,radial[j]+radial[b]);
   if(k==layers)quad(l,c,top,top+(l-top)*.47,tint(m,range(.89,1.12)),Y);
  }
  last=next;
 }
}
void bush(V p,float w,float h,M m,int n=6){
 vector<V> a(n),b(n);
 for(int j=0;j<n;j++){
  V u=rot(2*pi*j/n);a[j]=p+u*(w*range(.67,1.12))+Y*(h*range(-.31,.14));
  b[j]=p+u*(w*range(.35,.81))+Y*(h*range(.24,.56));
 }
 for(int j=0;j<n;j++){
  int k=(j+1)%n;V dir=(a[j]+a[k])*.5-p;
  quad(a[j],a[k],b[k],b[j],tint(m,range(.74,1.18)),dir);
  V q=p+Y*(h*.58);
  quad(b[j],b[k],q,(q+b[j])*.5,tint(m,range(.95,1.23)),Y);
  q=p-Y*(h*.48);
  quad(a[j],a[k],q,(q+a[j])*.5,m,Y*(-1));
 }
}
void cypress(V p,float h,bool pine=false){
 M trunk{0x614335,BARK},col=tint(green,range(.75,1.27));
 V top=p+V{range(-.045,.045),1,range(-.05,.05)}*h;
 rib(p-Y*.27,p+(top-p)*.88,h*.021,trunk);
 if(pine){
  for(int j=0;j<8;j++){
   V d=rot(2.4*j)*range(.11,.37),q=top+d*h-Y*(d.len()*.4*h);
   rib(p+(top-p)*range(.34,.68),q,h*.013,trunk,5);
   bush(q,h*range(.17,.29),h*range(.16,.32),tint(grass,range(.55,.93)),8);
  }
 }else{
  for(int j=0;j<13;j++){
   float u=(j+.5f)/13,t=.19f+.8f*u;
   float w=h*(.035f+.077f*(1-u))*sqrtf(max(.02f,1-u*u));
   V q=p+(top-p)*t+rot(2.4*j)*(w*.34);
   bush(q,w*range(.85,1.19),h*(.259-.18*u),tint(col,range(.78,1.25)),5);
  }
 }
}
void villa(V p,float w,float depth,int floors,int style,bool detail=true,float angle=0){
 V x=rot(angle),z=x.cross(Y);
 auto place=[&](float a,float b,float c){return p+x*a+Y*b+z*c;};
 float H=2.83f*floors+.38f;
 int walls[]={0xffefdb,0xffedce,0xf1c89c,0xfedcb8,0xf8e2ce,0xfff6df,0xe39a78};
 M wall{walls[style%7],STUCCO},roof=tint(ochre,range(.72,1.17));
 box(place(0,H*.5f-1.35f,0),w,H+2.7,depth,wall,x);
 box(place(0,H-.08,0),w+.214,.204,depth+.214,tint(trim,.92),x);
 box(place(0,H+.072,0),w+.37,.133,depth+.37,trim,x);
 if(style%4!=0){
  for(int k:{-1,1}){
   V a=place(-w*.5-.23,H+.17,k*(depth*.5+.231)),b=a+x*(w+.46);
   V d=place(-w*.5-.23,H+1.18,0),c=d+x*(w+.46);
   quad(a,b,c,d,roof,Y);
   V e=place(-w*.5-.23,H+.17,0);
   for(float dx:{0.f,w+.46f}){
    V v=x*dx;
    quad(a+v,d+v,e+v,(a+e)*.5+v,wall,x*(dx>0?1:-1));
   }
   rib(a,b,.115,roof,5);
  }
  rib(place(-w*.5-.24,H+1.18,0),place(w*.5+.24,H+1.18,0),.135,tint(roof,1.11));
 }else{
  box(place(0,H+.182,0),w+.08,.102,depth+.08,tint(sand,.94),x);
  box(place(.5,H+.51,.36),w*.46,.79,depth*.47,wall,x);
 }
 if(style%3!=0){
  V flue=place(-w*.32,H+1,.84);
  box(flue,.62,1.58,.66,wall,x);box(flue+Y*.83,.77,.149,.8,roof,x);
 }
 for(int f=0;f<4;f++){
  if(!detail&&f>1)continue;
  V u=f%2?z:x,n=(f%2?x:z*(-1))*(f>1?-1:1);
  float span=f%2?depth:w,offset=(f%2?w:depth)*.5f;
  int count=max(1,int(span/2.32));
  for(int j=0;j<floors;j++)for(int k=0;k<count;k++){
   V q=p+n*(offset+.024)+u*((k+.5f-count*.5f)*span/count)+Y*(1.57+j*2.83);
   bool lit=r()<.243f;
   M panel=lit?M{0xffb355,PANE}:tint(ink,range(.65,1.37));
   auto piece=[&](float a,float b,float c,float sx,float sy,float sz,M m){
    box(q+u*a+Y*b+n*c,sx,sy,sz,m,u);
   };
   piece(0,0,0,.884,1.436,.111,ink);piece(0,0,.06,.683,1.206,.055,panel);
   piece(0,-.757,.05,1.23,.126,.372,trim);
   if(detail){
    M shutter=style%3?tint(teal,range(.71,1.12)):M{0x334b68,SHADE};
    for(float s:{-1.f,1.f})piece(.646*s,0,.06,.356,1.417,.101,shutter);
    piece(0,.782,.03,1.137,.102,.216,trim);
    if(lit){piece(0,0,.094,.041,1.19,.023,ink);piece(0,.16,.094,.68,.044,.022,ink);}
    if(j>0&&k==0&&style%2){
     piece(0,-.941,.371,2.02,.152,.88,trim);
     piece(0,-.125,.774,1.992,.055,.053,ink);
     for(int l=-4;l<=4;l++)piece(l*.237,-.51,.774,.037,.786,.037,ink);
     for(float s:{-1.f,1.f})bush(q+u*(s*.713)+n*.562-Y*.578,.286,.45,grass);
    }
   }
  }
 }
}
void tower(V p,float h,bool beacon=false){
 float w=beacon?3.8f:5.12f;
 if(beacon){
  tube(p,h,w*.66,w*.413,trim,16);
  tube(p+Y*(h*.67),h*.119,w*.524,w*.49,ochre,16);
 }else{
  box(p+Y*(h*.5),w,h,w,chalk);
  for(float k:{.05f,.58f,.898f})box(p+Y*(h*k),w+.41,.298,w+.41,sand);
  for(float s:{-1.f,1.f})for(float t:{-1.f,1.f})
   box(p+V{s*.48f*w,h*.5f,t*.48f*w},.48,h,.48,trim);
  for(int j=0;j<4;j++){
   V n=rot(j*pi/2),u=n.cross(Y);
   V a=p+Y*(h*.739)+n*(w*.504);
   box(a,1.63,2.16,.186,ink,u);
   for(float k:{-1.f,1.f})box(a+u*(k*.95),.226,2.68,.28,trim,u);
   for(int i=0;i<11;i++){
    float t=(i+.5f)*pi/11;
    V unit=u*cosf(t)+Y*sinf(t);
    rib(a+Y+unit*.75,a+Y+unit*1.057,.157,trim);
    rib(a+Y,a+Y+unit*.816,.137,ink);
   }
   V dial=p+Y*(h*.428)+n*(w*.506);
   rib(dial,dial+n*.14,1.238,gold,24);
   rib(dial,dial+n*.173,1.08,ink,24);
   for(int k=0;k<32;k++){
    float a=k*pi/16,b=(k+1)*pi/16;
    V origin=dial+n*.181;
    V A=u*cosf(a)+Y*sinf(a),B=u*cosf(b)+Y*sinf(b);
    quad(origin+A*1.28,origin+B*1.28,origin+B*1.097,origin+A*1.097,gold,n);
    quad(origin+A*1.097,origin+B*1.097,origin,origin+A*.529,ink,n);
   }
   rib(dial+n*.242,dial+n*.242+Y*.75+u*.25,.082,lamp);
   rib(dial+n*.242,dial+n*.242-Y*.12-u*.633,.068,lamp);
   for(int i=0;i<12;i++){
    V axis=u*cosf(i*pi/6)+Y*sinf(i*pi/6);
    rib(dial+n*.197+axis*.846,dial+n*.197+axis*.967,.041,gold);
   }
  }
 }
 V c=p+Y*h;
 tube(c,.31,w*.69,w*.723,trim,16);
 if(beacon){
  tube(c+Y*.31,.268,1.598,1.48,ink,16);
  tube(c+Y*.58,1.952,1.21,1.205,lamp,16);
  for(int j=0;j<12;j++){
   V q=c+rot(j*pi/6)*1.248;rib(q,q+Y*2.6,.079,ink);
   V a=c+rot(j*pi/6)*2.5+Y*1.11;
   rib(a,a-Y*.88,.057,ink);
   rib(a,c+rot((j+1)*pi/6)*2.5+Y*1.11,.05,ink);
  }
  tube(c+Y*2.53,1.182,1.701,.152,ochre,16);rib(c+Y*3.6,c+Y*4.6,.071,gold);
 }else{
  tube(c+Y*.32,2.1,2.35,2.36,trim,20);
  for(int j=0;j<16;j++){
   V q=c+rot(j*pi/8)*2.36;rib(q+Y*.61,q+Y*2.14,.158,teal);
  }
  tube(c+Y*2.414,.295,2.62,2.62,sand,20);
  V base=c+Y*2.7;
  for(int i=0;i<9;i++){
   float a=i*pi/18,b=(i+1)*pi/18;
   tube(base+Y*(3.15*sinf(a)),3.15*(sinf(b)-sinf(a)),2.51*cosf(a),max(.014f,2.51f*cosf(b)),sea,24);
   for(int j=0;j<12;j++){
    V v=rot(j*pi/6)*2.54;
    rib(base+Y*(3.15*sinf(a))+v*cosf(a),base+Y*(3.15*sinf(b))+v*cosf(b),.059,gold);
   }
  }
  rib(base+Y*3,base+Y*4.99,.092,gold);
  tube(base+Y*3.17,.45,.345,.193,trim);
 }
}
#include "folds.h"
void cliff(){
 // The escarpment alternates projecting headlands with recessed shelves.
 for(int i=-14;i<=26;i++){
  float x=i*8.2f,coast=133+8*sin(x*.077)+7*cos(x*.133);
  float crest=45+10*sinf(x*.103)+5*sinf(x*.284)+range(-3,4);
  if(x<57)crest*=.74;
  crag({x,tide-9,coast+24},range(12,19),22,crest+17,tint(stone,range(.74,1.04)),12,6,.12);
  crag({x,tide-5,coast+8},range(9,15),16,crest*.832+12,tint(stone,range(.86,1.15)),11,6,.15);
  for(int k=0;k<4;k++){
   float z=coast-range(2,11),height=range(.27,.72)*crest+6;
   V p{x+range(-6,6),tide-4,z};
   crag(p,range(4,8),range(6,11),height+4,tint(stone,range(.79,1.12)),8,5,.213);
   V q=p+Y*(height+2.7f);
   bush(q,3.71,2.72,tint(grass,range(.56,1.1)),9);
   if(r()<.33)cypress(q-Y*.57,range(3,7),r()<.31);
  }
  for(int k=0;k<24;k++){
   V p{x+range(-5,5),tide-3,coast-range(9,21)};
   float w=range(.71,4.525);
   crag(p,w,w*1.24,w*range(.82,2.3)+2.3,tint(stone,range(.53,.96)),7,2);
  }
 }
 // Three continuous headlands, with a saddle opening out to sea at sunset.
 for(int layer=0;layer<3;layer++){
  V prev[5];
  for(int j=0;j<=540;j++){
   float angle=1.12f+j*.0094f;
   float a=angle+layer*.53f;
   float d=232+137*layer+24*sinf(13*a)+11*sinf(42*a);
   // Keep the old southern ridges beyond the inlet, even at low tide.
   float east=clamp((angle-2.69f)*1.21f,0.f,1.f);
   d+=east*east*(3-2*east)*246;
   float ridge=18+layer*10+11*sinf(a*7)+7*sinf(a*16)+3.6f*sinf(a*36)+2*sinf(a*91)+range(-1,1);
   float seaGap=clamp((fabsf(angle-3.55f)-.097f)*3.2f,0.f,1.f);
   float h=max(1.f,ridge)*seaGap;
   if(angle>3.15f)h*=.46f;
   V ray=rot(angle);
   V band[5];
   for(int k=0;k<5;k++){
    float t=k*.25f;
    V p=V{105,-8.5f,84}+ray*(d-6*(1-t)+2*sinf(a*47+4*t))+Y*(t*h);
    band[k]=p;
    if(j&&k){
     M m{layer==0?0x604866:layer==1?0x987089:0xb89096,DISTANT};
     quad(prev[k-1],prev[k],p,band[k-1],m,ray*(-1));
    }
   }
   copy(band,band+5,prev);
  }
 }
}
void town(){
 // Terraces fall away from the bell tower towards the waterfront.
 for(int i=-5;i<=10;i++){
  if(i==3)continue; // The approach from the bay runs along x = 30.
  float x=10*i+(i==2?-1:2);
  int count=i>=9?2:4;
  for(int j=0;j<count;j++){
   float z=94.9f+8.32f*j+range(-1,1);
   float y=(i<3?5:1.1)+range(-.85,1.35)+j*(i>0?5.21f:3.9f)+3.46f*sinf(i*.63f+j*.281f);
   if(i>=9)y-=5;
   if(i==7&&j==1)y=9.6;
   V p{x+range(-1.24,1.24),y,z};
   float h=y-tide+3;
   box(p-Y*(h*.5),10.665,h,9.38,sand);
   box(p-Y*.223,10.8,.405,9.71,trim);
   crag({p.x,tide-4,p.z},8,6,h-1,tint(stone,.87f),9,3);
   if(i==7&&j==1)tower(p,20.73);
   else if(i==2&&j==2)tower(p,16.41);
   else villa(p,range(5.52,8.21),range(4.63,6.23),1+int(r()*2.73),j*13+i+9,true,range(-.22,.18));
   V side=p+V{4.17f,0,range(-3,2)};
   cypress(side,range(4.3,10.21),r()<.24);
   for(int k=0;k<4;k++)bush(side+Z*(k*.79-1.08),range(.72,1.57),range(.9,2.15),tint(grass,range(.69,1.14)));
   if(j==0){
    for(int k=0;k<5;k++){
     V q={p.x+range(-5.3,5.3),tide-2,p.z-5+range(-1.6,1.3)};
     crag(q,2.33,2.1,range(3,7),tint(stone,range(.64,.97)),7,2);
    }
   }
  }
 }
 // Houses on the far breakwater, with a clear view to the mouth of the bay.
 for(int i=-9;i<4;i++)for(int j=0;j<3;j++){
  V p{9.5f*i,range(-1,3)+3.12f*j,range(46,50)+9*j};
  float h=p.y-tide+3;
  crag(p-Y*h,9,8,h+.62f,stone);
  box(p-Y*1.84,9.22,3.76,7.86,sand);
  villa(p,range(5.91,8.24),6,1+int(r()*2.65),j*9+i+12,i>=0,range(-.12,.14));
  if(i%2)cypress(p+X*4,range(4.3,7.62));
 }
 // Terraced ridge along the far side of the inlet.
 for(int j=0;j<11;j++){
  V c{-61+j*6.82f,8.7f+4*sinf(j*.44f),37.7f+4.91f*cosf(j*.58f)};
  crag({c.x,-10,c.z},9.41,9.57,c.y+10,stone,10,5);
  box(c-Y*2.14,7.52,4.34,6.95,sand);
  villa(c,5.89,5.21,1+j%3,j,false,.136f*j);
  cypress(c+X*3.22,6.7,j%4==0);
 }
 // Facing the observer over the tops of the existing arcade buildings.
 for(int i=0;i<=5;i++){
  float x=39+11*i;
  V p{x,2.7f+2.4f*r(),68+range(-1,1)};
  crag({x,-11,p.z+3},9,8,p.y+10.7,tint(stone,.927),10,4);
  box(p-Y*2,10.72,4.17,8.54,sand);
  villa(p,7.4,6.43,i==5?1:2,i+2,true,.125f*sinf(i));
  cypress(p+V{4.3,0,.2},range(4.7,8.2),i%3==0);
  for(int j=0;j<12;j++){
   V q{x+range(-5.2,5.2),tide-2.85,range(58,66)};
   float w=range(.9,3.85);
   crag(q,w,w*range(.88,1.52),w*1.524+1.69,tint(stone,range(.68,.91)),7,3);
  }
 }
}
void harbour(){
 // A low rocky point marks the entrance. Preserve an open channel to the sun.
 for(int i=0;i<10;i++){
  float a=i/9.f;
  V p{43+38*a,-12.f,51.f-17*a+4*sin(5*a)};
  crag(p,9.73,9,10.72+4.1*cosf(i),stone,10,4);
  for(int j=0;j<14;j++){
   float w=range(.83,3.56);
   V q=p+rot(range(0,2*pi))*range(6.5,12);
   crag(q,w,w*1.34,4+w*range(.71,1.69),tint(stone,range(.62,.916)),8,2);
  }
 }
 V p{79,3.4f,31};
 crag(p-Y*15,9.4,7.4,14.8,stone,12,5);
 tube(p-Y*3,3.14,6.61,5.8,sand,16);
 tube(p,.31,6.07,6.07,trim,16);
 tower(p,10.5,true);
 for(int j=0;j<6;j++)cypress({51+j*2.5f,-1.47f,49-j*1.8f},4.9+j*.44,j%3==0);
 // Ragged low islets, accent pines and clusters of rocks below the climb.
 for(int j=0;j<6;j++){
  V base{107+j*10.f,tide-2,range(99,107)};
  crag(base,7,5.34,range(5,10),stone);
  for(int k=0;k<17;k++){
   float w=range(.47,2.98);
   crag(base+rot(range(0,2*pi))*range(3,9),w,w,1.91+w*1.42,tint(stone,range(.63,.96)),7,2);
  }
 }
 // Trees along the back of the final house, attached to its retaining wall.
 for(int j=0;j<7;j++){
  V q{98+j*1.35f,4.1f-j*.78f,92+1.1f*sinf(j)};
  crag({q.x,-10,q.z},3.7,4,9+q.y,stone,9,4);
  bush(q,2.3,2.6,grass);
  if(j%2==0)cypress(q-Y*.66,range(5.21,7.81),false);
 }
 for(int k=0;k<21;k++){
  float a=k*pi/10;
  crag({78+8*cosf(a),-10,31+5.2f*sinf(a)},3.82,3.36,range(6.37,10.4),tint(stone,range(.72,1.12)),7,4);
 }
 size_t boats=faces.size();
 for(int i=0;i<4;i++){
  V o{139-i*25.f,tide,40-i*17.f};
  float angle=-.54f+.137f*i;
  V u=rot(angle),v=u.cross(Y);
  box(o+Y*.23,5.7,.89,1.66,tint(teal,1.1f),u);
  box(o+Y*.68,5.85,.13,1.75,trim,u);
  rib(o,o+Y*7.45,.061,ink);
  for(int k:{-1,1}){
   V a=o+Y*(k<0?6.95:5.77),b=o+Y*1.28,c=b+u*(k<0?-2.65:2.14);
   quad(a,b,c,(c+a)*.5,k<0?M{0xffedd0,CANVAS}:M{0xdc8751,CANVAS},v);
  }
 }
 // Bit 6 marks a rigid sailboat whose draught follows the falling tide.
 for(size_t i=boats;i<faces.size();i++)faces[i].mat.kind+=64;
}
constexpr int res=1024;
vector<float> elevation(res*res,-20);
void triangle(V a,V b,V c){
 auto pixel=[](V v){return V{(v.x+156)*2-.5f,v.y,(v.z+202)*2-.5f};};
 a=pixel(a);b=pixel(b);c=pixel(c);
 V u=b-a,v=c-a;float det=u.x*v.z-u.z*v.x;
 if(fabsf(det)<.00001)return;
 for(int z=max(0,(int)floorf(min({a.z,b.z,c.z})));z<=min(res-1,(int)ceilf(max({a.z,b.z,c.z})));z++)
 for(int x=max(0,(int)floorf(min({a.x,b.x,c.x})));x<=min(res-1,(int)ceilf(max({a.x,b.x,c.x})));x++){
  float s=((x-a.x)*v.z-(z-a.z)*v.x)/det,t=((z-a.z)*u.x-(x-a.x)*u.z)/det;
  if(s>=0&&t>=0&&s+t<=1){
   float &entry=elevation[z*res+x];entry=max(entry,a.y+s*u.y+t*v.y);
  }
 }
}
void mapCoast(FILE* out){
 for(auto &f:faces)if(f.mat.kind!=DISTANT){
  triangle(f.q[0],f.q[1],f.q[2]);triangle(f.q[0],f.q[2],f.q[3]);
 }
 vector<float> dist(res*res,125.f);
 for(int i=0;i<res*res;i++)if(elevation[i]>=tide)dist[i]=0;
 for(int sign:{1,-1,1,-1})for(int a=0;a<res*res;a++){
  int i=sign==1?a:res*res-1-a;
  if(i%res==0||i%res==res-1||i<res||i>=res*(res-1))continue;
  dist[i]=min({dist[i],dist[i-sign]+.5f,dist[i-res*sign]+.5f,
      dist[i-(res+1)*sign]+.7071f,dist[i-(res-1)*sign]+.7071f});
 }
 for(int i=0;i<res*res;i++){
  uint8_t bytes[2]={(uint8_t)clamp(int(roundf(dist[i]*8)),0,255),(uint8_t)clamp(int(roundf((elevation[i]+7)*3)),0,255)};
  fwrite(bytes,1,2,out);
 }
}
struct VertexLight{uint8_t ao,sun;};
void writeMesh(const char *file,int samples){
 // Reject intrusions into the elevated path and its inside corner.
 for(auto &f:faces)for(auto p:f.q){
  if(p.y<5.8f)continue;
  if((fabsf(p.x-30)<2.2&&p.z>81.8&&p.z<111)||(p.x>30&&p.x<164&&fabsf(p.z-84)<2.2)){
   fprintf(stderr,"Road clearance violated at %f %f %f\n",p.x,p.y,p.z);exit(6);
  }
 }
 prepare();
 vector<array<VertexLight,4>> illumination(faces.size());
 atomic<int> idx(0);
 auto worker=[&](){
  for(;;){
   int i=idx++;if(i>=(int)faces.size())break;
   const auto &f=faces[i];V n=f.n,a=n.cross(fabsf(n.y)<.9?Y:X).unit(),b=n.cross(a);
   V mid=(f.q[0]+f.q[1]+f.q[2]+f.q[3])*.25;
   for(int j=0;j<4;j++){
    V p=f.q[j]*.91f+mid*.09f+n*.026;int pass=0,sun=0;
    for(int k=0;k<samples;k++){
     float t=(k+.5f)/samples;
     V ray=(a*cosf(k*2.39996f)+b*sinf(k*2.39996f))*sqrtf(t)+n*sqrtf(1-t);
     pass+=clear(p,ray, k%2==0?2.4f:7.5f);
    }
    for(int k=0;k<3;k++)sun+=clear(p,V{-.92f,.208f+.037f*k,-.398f}.unit(),113.f);
    illumination[i][j]={(uint8_t)(255*pass/samples),(uint8_t)(sun*85)};
   }
  }
 };
 vector<thread> threads;for(int i=0;i<6;i++)threads.emplace_back(worker);
 for(auto &t:threads)t.join();
 FILE* out=fopen(file,"wb");if(!out)exit(4);
 int count=faces.size();fwrite(&count,4,1,out);
 for(int i=0;i<count;i++){
  auto &f=faces[i];fwrite(f.q,sizeof(V),4,out);fwrite(&f.n,sizeof(V),1,out);
  int mat=f.mat.rgb|(f.mat.kind<<24);fwrite(&mat,4,1,out);
  fwrite(illumination[i].data(),2,4,out);
 }
 mapCoast(out);if(fclose(out))exit(5);
}
#include "north.h"
#include "easternInlet.h"
#include "soundings.h"
int main(int argc,char**argv){
 if(argc!=3||atoi(argv[2])<1)return 2;
 density=1;cliff();town();harbour();escarpment();north(!getenv("CLOSED_SADDLE"));inlet();soundings();
 fprintf(stderr,"%zu faces\n",faces.size());writeMesh(argv[1],atoi(argv[2]));
}
