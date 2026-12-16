#include "bake.h"
// Local origin is the centre of the first crossing, +Z faces the mirror bay.
const Paint chalk{0xf5e0ba,LIME},peach{0xe6ad84,LIME},stone{0xd5b896,STONE},
    marble{0xf6dfbf,STONE},dark{0x544843,STONE},slate{0x374657,STONE},
    tile{0x226274,GLAZE},blue{0x13465b,WOOD},teal{0x197576,WOOD},
    gold{0xc08339,METAL},brass{0xf2b655,METAL},iron{0x343337,METAL},
    terra{0xb55230,STONE},umber{0x784630,WOOD},ink{0x172526,WOOD},
    glow{0xffdb86,FLAME},window{0xe98c3a,GLASS},leaf{0x395c36,LEAF};
unsigned seed=9013;
float rnd(){seed=1664525*seed+1013904223;return (seed>>8)/16777216.f;}
Paint tint(Paint m,float q){
    int c=0;for(int i:{0,8,16})c|=min(255,int(q*((m.rgb>>i)&255)))<<i;
    return {c,m.kind};
}
void block(V c,V dim,Paint m,float bevel=0,V x=X,V y=Y,V z=Z){
    V axis[]={x,y,z};float b=min(bevel,.42f*min({dim.x,dim.y,dim.z}));
    for(int i=0;i<3;i++){
        int j=(i+1)%3,k=(i+2)%3;
        V a=axis[i],l=axis[j],u=axis[k],s=l*(dim[j]*.5f-b),t=u*(dim[k]*.5f-b);
        for(int side:{-1,1}){
            V n=a*side,p=c+n*(dim[i]*.5f);
            quad(p-s-t,p+s-t,p+s+t,p-s+t,m,n);
            if(b>0)for(int sign:{-1,1}){
                V r=p+s*sign,d=(l*sign-n)*b;
                quad(r-t,r+t,r+t+d,r-t+d,m,n+l*sign);
                // Close each bevel corner once.
                if(i==0)for(int top:{-1,1}){
                    V v=r+t*top,w=v+(u*top-n)*b;
                    quad(v,v+d,(w+v+d)*.5f,w,m,n+l*sign+u*top);
                }
            }
        }
    }
}
void rod(V p,V q,float r,Paint m,float end=-1,int count=10){
    if(end<0)end=r;
    V n=(q-p).unit(),u=n.cross(fabsf(n.y)<.8?Y:X).unit(),v=n.cross(u);
    auto dir=[&](int k){float a=2*pi*k/count;return u*cosf(a)+v*sinf(a);};
    for(int i=0;i<count;i++){
        V a=dir(i),b=dir(i+1);
        quad(p+a*r,p+b*r,q+b*end,q+a*end,m,a+b);
        for(int j:{0,1}){
            V c=j?q:p,s=a*(j?end:r),t=b*(j?end:r);
            quad(c,c+s,c+(s+t)*.5f,c+t,m,j?n:n*(-1));
        }
    }
}
void hoop(V p,V u,V v,float r,float w,Paint m,int count=24){
    auto dot=[&](int k){float a=2*pi*k/count;return p+(u*cosf(a)+v*sinf(a))*r;};
    for(int i=0;i<count;i++)rod(dot(i),dot(i+1),w,m,-1,6);
}
void arch(float z){
    for(float s:{-1.f,1.f}){
        auto pier=[&](float a,float b,float w,float depth,Paint m,float cut=.009f){
            block({s*1.24f,(a+b)/2,z},{w,b-a,depth},m,cut);
        };
        pier(.008,.12,.428,.56,slate);pier(.12,.17,.397,.528,stone);
        pier(.17,.49,.366,.485,stone);pier(.49,.52,.397,.516,marble);
        pier(.52,.59,.36,.47,tile);pier(.59,.627,.335,.458,marble);
        pier(.627,2.26,.272,.398,dark);
        for(int j=0;j<6;j++){
            float y=.627f+j*.272f;
            pier(y+.003f,y+.27f,.29f,.416f,tint(marble,.83f+.15f*rnd()));
        }
        pier(2.26,2.305,.307,.44,stone);pier(2.305,2.334,.34,.48,marble);
        pier(2.334,2.417,.343,.478,tile);pier(2.417,2.442,.362,.489,gold,.004);
        pier(2.442,2.515,.405,.517,marble);
        for(float front:{-1.f,1.f}){
            V p{s*1.24f,2.375f,z+.242f*front};
            block(p,{.054,.054,.013},brass,.003,(X+Y).unit(),(Y-X).unit());
        }
    }
    V o{0,2.515f,z};
    auto voussoir=[&](float a,float b,float inner,float outer,float depth,Paint m){
        V u{cosf(a),sinf(a),0},v{cosf(b),sinf(b),0},w=Z*(depth*.5f);
        V A=o+u*inner,B=o+u*outer,C=o+v*outer,D=o+v*inner;
        for(int s:{-1,1})quad(A+w*s,B+w*s,C+w*s,D+w*s,m,Z*s);
        quad(A-w,A+w,D+w,D-w,m,(u+v)*(-1));quad(B-w,C-w,C+w,B+w,m,u+v);
        quad(A-w,B-w,B+w,A+w,m,u-v);quad(D-w,C-w,C+w,D+w,m,v-u);
    };
    for(int i=0;i<19;i++){
        float a=i*pi/19,b=(i+1)*pi/19;
        bool key=i==9;
        voussoir(a,b,1.113,1.384,.349,dark);
        voussoir(a+.0026f,b-.0026f,key?1.044f:1.10f,key?1.511f:1.394f,
            key?.494f:.396f+.021f*rnd(),key?marble:tint(stone,.87f+.22f*rnd()));
        voussoir(a+.001,b-.001,1.089,1.135,.444,tile);
        voussoir(a+.002,b-.002,1.137,1.155,.45,marble);
        voussoir(a+.002,b-.002,1.358,1.412,.44,marble);
    }
    for(int side:{-1,1}){
        V p=o+Y*1.278f+Z*(side*.248f);
        rod(p,p+Z*(side*.016f),.097,tile,-1,20);
        for(int i=0;i<8;i++){
            float a=i*pi/4;
            block(p+V{cosf(a),sinf(a),0}*.054+Z*(side*.019f),{.041,.009,.008},brass,0,
                {cosf(a),sinf(a),0},{-sinf(a),cosf(a),0});
        }
        rod(p,p+Z*(side*.026f),.026,brass);
    }
}
void walk(){
    for(float z:{-9.965f,5.965f}){
        block({0,.009f,z},{2.72,.031,.068},slate,.004);
        block({0,.025f,z},{2.69,.004,.011},gold);
    }
    block({0,.003,-2},{2.72,.004,16.01},dark);
    for(int j=0;j<32;j++){
        float z=5.75f-j*.5f;
        float x=-1.1f;
        while(x<1.09f){
            float w=x< -1?(j%2?.37f:.77f):.73f+.17f*rnd();
            if(x+w>.79f)w=1.1f-x;
            block({x+w/2,-.004f+rnd()*.002f,z},{w-.006f,.046,.494},
                tint({0xd5bcaa,ROAD},.78f+.22f*rnd()),.009);
            x+=w;
        }
        for(float s:{-1.f,1.f}){
            block({s*1.23f,.002,z},{.25,.038,.494},tint(stone,.79f+.2f*rnd()),.007);
            block({s*1.111f,.022,z},{.017,.005,.494},tile);
        }
    }
    for(int side:{-1,1}){
        float s=side;
        block({s*1.45f,.423,-2},{.184,.85,16},dark);
        for(int i=0;i<16;i++){
            float z=5.5f-i;
            block({s*1.45f,.086,z},{.254,.134,.994},slate,.01);
            for(int j=0;j<3;j++){
                float len=(j==1&&i==15)?.5f:1;
                float dz=j==1?-.5f:0;
                if(i==15&&j==1)dz=-.25f;
                block({s*1.45f,.26f+.218f*j,z+dz},{.213f,.214f,len-.006f},tint(stone,.8f+.18f*rnd()),.006);
                if(i==0&&j==1)block({s*1.45f,.478,z+.25f},{.213,.214,.494},stone,.005);
            }
            block({s*1.45f,.809,z},{.227,.044,.997},marble,.006);
            block({s*1.45f,.862,z},{.239,.084,.997},tile,.006);
            block({s*1.45f,.921,z},{.267,.046,.995},tint(marble,.92f+rnd()*.08f),.01);
        }
        for(float z:{2.6f,-2.4f,-7.4f}){
            block({s*1.45f,.516,z},{.29,.975,.315},stone,.014);
            block({s*1.45f,.945,z},{.315,.055,.34},tile,.006);
            block({s*1.45f,1.009,z},{.362,.08,.38},marble,.012);
        }
    }
}
void lantern(V p,float xwall,bool hanging=false){
    if(!hanging){
    float s=p.x>0?1:-1;
    V foot{xwall,p.y+.38f,p.z};
    block(foot,{.082,.55,.16},iron,.009);
    for(int i:{-1,1})rod(foot+Y*(i*.189f),foot+Y*(i*.189f)-X*(s*.056f),.024,gold);
    rod(foot+Y*.134,p+Y*.514,.031,iron);
    rod(foot-Y*.185,p+Y*.514+X*(s*.29f),.021,iron);
    hoop(foot-X*(s*.21f)+Y*.029,X,Y,.095,.013,gold,16);
    }
    auto lathe=[&](float a,float b,float r,float r2,Paint m){
        rod(p+Y*a,p+Y*b,r,m,r2,8);
    };
    lathe(.294,.52,.021,.021,iron);lathe(.31,.355,.046,.037,brass);
    lathe(.188,.3,.208,.045,iron);lathe(.177,.201,.215,.214,gold);
    lathe(.146,.177,.177,.189,iron);
    lathe(-.174,.146,.122,.165,glow);
    lathe(-.2,-.174,.142,.143,gold);lathe(-.247,-.2,.046,.141,iron);
    lathe(-.298,-.24,.029,.052,gold);
    for(int i=0;i<8;i++){
        V d{cosf(i*pi/4),0,sinf(i*pi/4)};
        rod(p-Y*.183+d*.125,p+Y*.172+d*.17,.012,iron,-1,6);
    }
}
void flowers(V p,int count,float spread){
    for(int i=0;i<count;i++){
        V d{rnd()-.5f,.25f+rnd(),rnd()-.5f};
        V top=p+d*spread;
        rod(p,top,.006,leaf,.002,4);
        for(int j=1;j<=6;j++){
            float a=i*1.67f+j*2.4f;
            V stem=p+d*(spread*(j/6.f));
            V s{cosf(a),.45f+sinf(4*a),sinf(a)},t{-sinf(a),.36f,cosf(a)};
            quad(stem,stem+s*.074+t*.045,stem+s*.159,stem+s*.074-t*.045,
                tint(leaf,.54f+.77f*rnd()),Y);
        }
        if(i%3==0)continue;
        for(int j=0;j<6;j++){
            float a=i+j*1.047f;
            V s{cosf(a),rnd(),sinf(a)},t{-sinf(a),.12f,cosf(a)};
            Paint petal=tint({i%4==0?0xff9782:0xe52460,LEAF},.68f+rnd()*.47f);
            V st=top+s*.043f,mid=st+Y*.007f,tip=top+s*.071f+Y*.026f;
            for(float side:{-1.f,1.f}){
                V edge=t*(side*.029f);
                quad(top,st+edge,tip+edge*.77f,mid,petal,Y);
                quad(mid,tip+edge*.77f,tip,st+Y*.018f,tint(petal,1.19f),Y);
            }
        }
    }
}
void facade(int side,float center,float width,float wall,float base,float height,bool door){
    // depth is measured towards the lane, from the face of the existing wall.
    float s=side;
    auto pt=[&](float h,float z,float d){return V{wall-s*d,h,center+z};};
    auto trim=[&](float h,float z,float d,float w,float y,float depth,Paint m,float b=.006f){
        block(pt(h,z,d),{depth,y,w},m,b);
    };
    float h=height;
    trim((h-1.2f)*.5,0,0,width,h+1.2,.12,door?chalk:tint(chalk,.96f),.018);
    trim(h-.05,0,.061,width+.055f,.127,.243,stone);
    trim(h+.05,0,.061,width+.15f,.098,.341,marble);
    for(int k:{-1,1})for(int i=0;i<h/.35f;i++){
        float w=i%2?.258f:.386f;
        trim(.17f+.35f*i,k*(width-w)*.5f,.068,w,.341,.085,tint(stone,.95f+.1f*rnd()));
    }
    for(float z=-width*.5f;z<width*.5f-.01;z+=.74f){
        float l=min(.74f,width*.5f-z);
        trim(.29f,z+l*.5f,.086,l-.007f,.58,.104,stone);
    }
    if(door){
        trim(1.28,0,.07,1.93,2.56,.05,ink);
        for(int k:{-1,1}){
            for(int i=0;i<5;i++)trim(.245f+i*.49f,k*.991f,.182,.20,.484,.312,tint(stone,.87f+.22f*rnd()),.013);
            trim(.19,k*.991f,.196,.26,.38,.35,slate);
            trim(2.411,k*.991f,.205,.267,.146,.356,marble);
            trim(1.217,.859f*k,.175,.066,2.425,.141,tile);
            trim(1.22,.415f*k,.117,.813,2.38,.084,blue);
            for(int i=0;i<5;i++)trim(1.221,.415f*k+(i-2)*.154f,.167,.149,2.261,.036,tint(teal,.61f+.19f*rnd()));
            for(int edge:{-1,1})trim(1.23,.415f*k+.344f*edge,.201,.115,2.331,.061,blue);
            for(float y:{.16f,.75f,2.28f})trim(y,.415f*k,.201,.616,.134,.06,blue);
            for(float y:{.39f,1.5f}){
                float ht=y<1?.31f:1.285f;
                for(int j:{-1,1}){
                    trim(y,.415f*k+.266f*j,.195,.034,ht,.037,tile);
                    trim(y+j*ht*.5f,.415f*k,.195,.557,.034,.037,tile);
                }
            }
            V p=pt(1.16,.157f*k,.222);
            rod(p,p-X*(s*.045),.061,gold);hoop(p-X*(s*.061)-Y*.068,Z,Y,.069,.011,brass,16);
        }
        trim(2.568,0,.173,2.31,.178,.346,stone,.014);
        trim(2.681,0,.182,2.49,.077,.49,marble);
        trim(2.766,0,.128,2.42,.076,.415,terra);
        trim(.052,0,.209,1.89,.105,.5,marble);
        V p=pt(1.64,-1.47,.075);
        rod(p,p-X*(s*.069f),.247,tile,-1,32);
        rod(p,p-X*(s*.078f),.213,marble,-1,32);
        for(int i=0;i<12;i++){
            float a=i*pi/6;
            V ray=Y*sinf(a)+Z*cosf(a);
            block(p-X*(s*.083f)+ray*.136,{.015,.064,.095},i%2?tile:terra,.004,X,X.cross(ray),ray);
        }
        rod(p,p-X*(s*.099f),.072,terra,-1,20);
    }
    auto windowAt=[&](float y,float z,bool open,bool garden){
        trim(y,z,.08,1.165,1.676,.071,ink);
        for(int k:{-1,1}){
            trim(y,z+.621f*k,.112,.126,1.822,.28,stone);
            trim(y,z+.542f*k,.143,.038,1.655,.135,marble);
            float offset=z+k*(open?.926f:.26f);
            trim(y,offset,.142,.513,1.572,.083,ink);
            for(int j:{-1,1}){
                trim(y,offset+.223f*j,.204,.071,1.598,.104,teal);
                trim(y+.762f*j,offset,.202,.448,.083,.107,teal);
                trim(y+.537f*j,offset+.144f*j,.273,.188,.049,.025,iron);
                V p=pt(y+.537f*j,offset+.214f*j,.268);
                rod(p,p-X*(s*.031),.016,brass,-1,6);
                trim(y+.501f*j,z+.553f*k,.234,.037,.158,.058,gold);
            }
            for(int i=-6;i<=6;i++){
                V tilt=(Y+X*(s*.38f)).unit();
                block(pt(y+i*.11f,offset,.201),{.034,.118,.389},tint(teal,.85f+.15f*rnd()),.003,Y.cross(Z)*.935f-Y*(s*.355f),tilt,Z);
            }
            trim(y,offset,.235,.428,.057,.056,teal);
            if(open)for(int j=0;j<3;j++)trim(y+(j-1)*.515f,z+k*.259f,.141,.459,.466,.037,tint(window,.68f+.3f*rnd()));
            trim(y-.986f,z+k*.468f,.153,.123,.277,.275,stone);
        }
        trim(y+.908f,z,.149,1.534,.164,.316,marble,.013);
        trim(y+1.01f,z,.158,1.666,.059,.378,stone);
        trim(y-.861f,z,.175,1.585,.111,.425,marble,.014);
        if(garden){
            trim(y-.676f,z,.447,1.109,.208,.245,terra);
            trim(y-.576f,z,.446,1.152,.052,.284,tint(terra,1.3f));
            for(int k:{-1,1})trim(y-.794f,z+.403f*k,.32,.051,.074,.545,iron);
            for(int i=-1;i<=1;i++)flowers(pt(y-.56f,z+i*.32f,.44),10,.347);
        }
    };
    if(door)windowAt(4.35,0,false,true);
    else for(int j:{-1,1}){
        windowAt(base,1.5f*j,j<0,j<0);
        if(base+4.21f<h)windowAt(base+3.26f,1.5f*j,false,false);
    }
}
void laundry(){
    // Curve the red hem with the cloth. Signed vertex height drives wind in the shader.
    auto top=[](float x){return 5.38f+.054f*(x+1.1f)*(x+1.1f);};
    for(int j=0;j<32;j++){
        float x=-3.48f+j*.16f;
        rod({x,top(x),-1.42},{x+.16f,top(x+.16f),-1.42},.012,umber,-1,6);
    }
    for(float x:{-3.48f,1.64f}){
        if(x<0)rod({x,top(x),-1.42},{-3.65,top(x),-1.42},.025,iron);
        rod({x,top(x)-.1f,-1.42},{x,top(x)+.16f,-1.42},.025,iron);
        if(x>0)rod({x,top(x),-1.42},{3.91,5.94,-1.42},.012,umber);
    }
    auto cloth=[&](int k,int j){
        float u=k/60.f,t=j/36.f,x=-3.27f+3.09f*u;
        float wave=sinf(x*8.8f+t*1.4f)+.49f*sinf(x*19-t)+.2f*sinf(x*31+4*t);
        return V{x+.06f*t*t,top(x)-t*(2.012f+.034f*wave)+.022f*sinf(u*pi*8),
            -1.42f+(.046f+t*.044f)*wave+.21f*t*t};
    };
    for(int k=0;k<60;k++){
        if(k%10==0||k==59)block(cloth(k,0)+Z*.052,{.045,.139,.05},umber,.004);
        for(int j=0;j<36;j++){
            auto m=Paint{j==30||j==31||j==33?0xac3020:0xffedce,CLOTH};
            quad(cloth(k,j),cloth(k+1,j),cloth(k+1,j+1),cloth(k,j+1),m,Z);
        }
    }
}
void drainage(){
    // Aged rain leaders and rosettes on the blind returns. Keep moving parts untouched.
    for(int i=0;i<2;i++){
        float x=i?3.71f:-3.336f,z=i?-1.74f:-1.997f;
        float h=i?6.42f:6.02f;
        rod({x,-1.01,z},{x,h,z},.051,iron,-1,12);
        rod({x,h,z},{x,h+.224f,z},.061,gold,.112,12);
        rod({x,h+.173f,z},{x,h+.214f,z},.124,iron,-1,12);
        block({x+(i?.092f:-.092f),h+.226f,z},{.239,.052,.179},iron,.006);
        for(float y:{.81f,1.98f,3.89f,5.6f}){
            block({x+(i?.097f:-.097f),y,z},{.188,.061,.031},iron);
            rod({x,y-.029f,z},{x,y+.029f,z},.067,gold,-1,12);
            rod({x,y+.03f,z},{x,y+.041f,z},.072,iron,-1,12);
        }
    }
    for(float z:{-1.969f,1.969f}){
        for(int i=0;i<5;i++){
            V c{-3.458f,3.62f+i*.41f,z};
            block(c,{.106,.395,.161},stone,.005);
        }
    }
    for(float z:{-9.99f,5.99f}){
        for(float x:{-1.45f,1.45f}){
            block({x,.49f,z},{.296,.971,.205},stone,.009);
            block({x,.988f,z},{.329,.076,.241},tile,.009);
            block({x,1.045f,z},{.336,.062,.257},marble,.009);
        }
    }
}
void bridge(bool withFeet=true){
    // The broad cross-arch is the support between the two smaller gateways.
    auto first=faces.size();
    arch(0);
    for(size_t i=first;i<faces.size();++i){
        auto &f=faces[i];
        for(auto &p:f.q)p={p.x*1.665f,p.y*1.37f,p.z*1.53f-3.91f};
        f.n=V{f.n.x/1.665f,f.n.y/1.37f,f.n.z/1.53f}.unit();
        if(f.mat.rgb==tile.rgb)f.mat=terra;
    }
    rod({0,4.01,-3.91},{0,5,-3.91},.019,iron);
    lantern({0,3.74,-3.91},0,true);
    if(!withFeet)return;
    for(float s:{-1.f,1.f}){
        V p{s*1.45f,1.255,-7.4};
        rod(p-Y*.213,p-Y*.175,.132,slate,.124,12);
        rod(p-Y*.176,p-Y*.12,.103,gold,.065,12);
        rod(p-Y*.135,p-Y*.089,.073,iron,.109,8);
        rod(p-Y*.095,p+Y*.113,.089,glow,.116,8);
        rod(p+Y*.111,p+Y*.14,.14,iron,.14,8);
        rod(p+Y*.139,p+Y*.21,.139,gold,.028,8);
        rod(p+Y*.21,p+Y*.254,.027,brass,.008);
        for(int i=0;i<8;i++){
            V d{cosf(i*pi/4),0,sinf(i*pi/4)};
            rod(p-Y*.106+d*.092,p+Y*.129+d*.118,.009,iron,-1,5);
        }
    }
}
void returns(){
    // Turn the plaster around the street corners, including the two exposed gables.
    block({-4.18,2.468,0},{1.19,7.59,4.449},chalk,.016);
    block({-4.18,6.31,0},{1.27,.102,4.61},stone,.009);
    for(int s:{-1,1}){
        block({-3.964,3.17,2.244f*s},{.87,.122,.13},stone);
        for(int j=0;j<18;j++){
            float w=j%2?.266f:.38f;
            block({-3.515f-w/2,.17f+j*.35f,2.238f*s},{w,.34,.065},stone,.008);
        }
        for(int j=0;j<4;j++)block({-3.7f-j*.29f,6.392,2.22f*s},{.285,.087,.31},terra,.013);
    }
    density=18;
    // Short screened bay and pilaster between portico and laundry.
    block({-4.77,1.7,-4.978},{.38,6.6,5.37},stone,.018);
    for(int j=0;j<4;j++){
        block({-4.54f,2.76f-j*.221f,-4.978f},{.16,.205,5.36},tint(stone,.85f+j*.034f),.007f);
    }
    for(int i=0;i<2;i++){
        V p{-4.53f,1.566f,-3.61f-i*2.63f};
        block(p,{.322,2.33,1.28},slate,.017);
        for(int j:{-1,1}){
            block(p+Z*(.721f*j),{.415,2.33,.167},marble,.01);
            block(p+Y*(1.196f*j),{.474,.141,1.717},marble,.01);
            for(int k=0;k<3;k++)block(p+X*.171+Z*(.303f*j)+Y*((k-1)*.72f),{.037,.653,.53},tint(window,.49f+.21f*rnd()));
        }
        for(int j=-5;j<=5;j++)rod(p+X*.208+Z*(j*.109f)-Y*1.12,p+X*.208+Z*(j*.109f)+Y*1.12,.015,iron,-1,6);
    }
    block({-4.62,5.01,-4.978},{.653,.157,5.511},stone,.012);
    // Rear return of the east housing block. The garden gap stays open at the top.
    for(float z:{-2.155f,-5.845f}){
        float s=z< -4?1:-1,h=s<0?6.68f:4.69f;
        block({5.46f,(h-1.4f)*.5f,z+.023f*s},{3.21f,h+1.4f,.098},chalk);
        block({5.46f,h-.12f,z+.072f*s},{3.23,.133,.192},stone);
        for(int j=0;j<h/.35f;j++)
            block({4,.17f+j*.35f,z+.082f*s},{j%2?.406f:.296f,.34,.092},stone,.007);
        block({5.24,2.04,z+.116f*s},{1.226,1.79,.178},stone);
        block({5.24,2.04,z+.218f*s},{1.056,1.58,.047},ink);
        for(int i:{-1,1})for(int j=0;j<3;j++)
            block({5.24f+i*.254f,1.534f+j*.503f,z+.248f*s},{.464,.453,.024},tint(window,.53f+.27f*rnd()));
        block({5.24,1.12,z+.169f*s},{1.406,.126,.402},marble,.008);
        block({5.24,3,z+.169f*s},{1.406,.115,.37},marble,.008);
        for(int j=0;j<12;j++)rod({3.94f+.273f*j,h-.022f,z-.15f*s},{3.94f+.273f*j,h-.036f,z+.237f*s},.136,terra,.128,8);
        for(int j=0;j<4;j++)flowers({4.28f+.26f*j,1.117f,z+.347f*s},6,.374);
        block({4.68f,1.091f,z+.331f*s},{1.103,.195,.26},terra,.014);
    }
    // Keep a recognizable planter below the old wall light.
    V pot{-2.96,.736,1.109};
    block(pot-Y*.231,{.721,.093,.81},stone,.011);
    block(pot-X*.301-Y*.18,{.64,.104,.81},stone,.009);
    rod(pot-Y*.205,pot+Y*.128,.173,terra,.269,16);
    rod(pot+Y*.119,pot+Y*.192,.283,tint(terra,1.17f),.281,16);
    flowers(pot+Y*.155,25,.459);
}
#include "ascent.h"
#ifndef VESPERS_LIBRARY
int main(int argc,char **argv){
    if(argc<2)return 1;
    if(argc>2)samples=atoi(argv[2]);
    if(argc>3){ascent(argv[1]);return 0;}
    walk();arch(0);arch(-8);
    density=27;
    facade(-1,0,4.46,-3.56,0,6.28,true);
    facade(1,1,6.31,3.94,1.75,6.7,false);
    facade(1,-9,6.31,3.94,1.75,4.7,false);
    returns();bridge();drainage();
    lantern(lamps[0],-3.46);lantern(lamps[1],3.84);lantern(lamps[2],3.84);
    density=15;
    laundry();
    bake(argv[1]);
}
#endif
