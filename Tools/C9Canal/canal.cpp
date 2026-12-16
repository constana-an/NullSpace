// Shared lane fixtures, geometry helpers and ray-traced per-face atlas.
#define VESPERS_LIBRARY
#include "../C9Vespers/lane.cpp"
const Paint bed{0x595563,STONE},copper{0x52726b,METAL},seaTile{0x2f727b,GLAZE},
    cut{0xeacda5,STONE},water{0x137b83,10},wet{0x607e76,11},mortar{0xa17a68,12};
void landing(){
    density=24;
    // Use the same coordinates and light field as the top of the climb.
    road(123,148.5,Road::East);
    archway(134,true,false);
    for(auto &f:faces)if(f.mat.rgb==tile.rgb&&f.q[0].y>1.26f)f.mat=terra;
    shift(0,Y*17.7);
    for(auto &l:lights)l.pos.y+=17.7f;
    for(int j=0;j<5;j++)quay(127.26+5.12*j,j==2||j==4,j==4?2:(j%2?1:-1));
    ribbon(133.63,17.7);ribbon(134.37,17.7);
}
// Each side drops one metre. Transform from a horizontal, 60 m template.
void rim(float x,float z,float len,bool inside){
    block({x,.342,z},{.186,.708,len},bed);
    int n=ceilf(len/1.21f);float l=len/n;
    for(int i=0;i<n;i++){
        float a=z-len*.5f+(i+.5f)*l;
        auto run=[&](float y,float w,float h,Paint m,float b=.007f){
            block({x,y,a},{w,h,l-.006f},m,b);
        };
        run(.097,.247,.16,inside?wet:slate);
        for(int j=0;j<2;j++)run(.304+j*.239,.216,.235,tint(cut,.69+.23*rnd()));
        run(.644,.227,.052,seaTile);
        run(.692,.261,.043,stone);
        run(.758,.294,.093,tint(marble,.88+.12*rnd()),.014);
        if(i%3==1){
            float sign=inside?-1:1;
            V o{x+sign*.114f,.425,a};
            block(o,{.029,.226,.226},seaTile,.004,X,(Y+Z).unit(),(Z-Y).unit());
            block(o+X*(sign*.019),{.014,.145,.145},marble,.003,X,(Y+Z).unit(),(Z-Y).unit());
            block(o+X*(sign*.03),{.014,.079,.079},copper,.002);
        }
    }
}
// A dark bronze crook carries a suspended, faceted glass lantern.
void beacon(float x,float z,float h,bool arch){
    float dir=x>0?-1:1;
    V p{x,0,z};
    block(p+Y*.46,{.338,.945,.404},stone,.01);
    block(p+Y*.134,{.386,.202,.464},slate,.01);
    block(p+Y*.817,{.378,.075,.445},seaTile,.008);
    block(p+Y*.923,{.414,.107,.491},marble,.014);
    if(h==0)return;
    rod(p+Y*.97,p+Y*1.057,.135,iron,.11);
    rod(p+Y*1.057,p+Y*1.106,.105,copper,.079);
    rod(p+Y*1.106,p+Y*h,.069,iron,.045);
    rod(p+Y*1.122,p+Y*1.151,.075,brass);
    V lamp=p+Y*h;
    if(arch){
        V a=p+Y*h;
        for(int k=1;k<=14;k++){
            float angle=k*pi/14;
            V b=p+Y*(h+.407f*sinf(angle))+X*(dir*.407f*(1-cosf(angle)));
            rod(a,b,.034,iron,-1,7);a=b;
        }
        rod(a,a-Y*.17,.026,gold);
        lamp=a-Y*.49;
        hoop(p+Y*(h-.014)+X*(dir*.24),X,Y,.23,.018,copper,18);
        rod(p+Y*(h-.18),p+Y*(h-.105),.072,gold);
    }else{
        rod(lamp-Y*.043,lamp+Y*.016,.098,gold,.136);
        lamp=lamp+Y*.259;
    }
    lantern(lamp,0,true);lights.push_back({lamp,arch?1.38f:.82f});
}
void channel(){
    density=24;
    // Buff limestone, staggered joints, narrow return against the wetted lip.
    block({0,-.151,30},{3.4,.30,60},bed);
    for(int i=0;i<120;i++){
        float z=(i+.5f)*.5f;
        float a=-1.27;
        for(int j=0;j<3;j++){
            float b=j==0?((i%2?-.94f:-.61f)+.094f*rnd()):j==1?(i%2?-.28f:.05f)+.10f*rnd():.410f;
            block({(a+b)*.5f,-.006f+.002f*rnd(),z},{b-a-.006f,.042,.494},
                  tint({0xdec8ac,ROAD},.76+.218*rnd()),.008);
            a=b;
        }
        block({-1.37,.003,z},{.198,.031,.493},tint(stone,.81+.15*rnd()),.006);
        block({-1.267,.014,z},{.017,.012,.49},seaTile);
        if(i%12==4){
            block({-1.37,.021,z},{.132,.013,.33},ink);
            for(int k=-3;k<=3;k++)block({-1.37,.029,z+k*.043f},{.137,.007,.018},copper);
        }
        if(i<2||i>=118)continue;
        block({.484,.051,z},{.139,.133,.496},wet,.007);
        block({.484,.117,z},{.167,.044,.496},tint(cut,.79+.17*rnd()),.009);
        block({.434,.142,z},{.026,.009,.48},seaTile);
        if(i==2||i==117)continue;
        block({1.399,.052,z},{.166,.135,.496},wet,.007);
        block({1.412,.135,z},{.143,.051,.496},seaTile,.006);
    }
    density=13;
    block({.924,.046,30},{.82,.086,57.9},water);
    density=21;
    for(int s:{-1,1})rim(1.59*s,30,56.4,s>0);
    for(int i=0;i<=8;i++){
        float z=2.12f+6.97f*i;
        for(int s:{-1,1}){
            bool tall=(i==1||i==7)&&s<0;
            float h=tall?2.96f:(s==(i%3==1?-1:1)&&i%3!=2?1.214f:0.f);
            beacon(s*1.59,z,h,tall);
        }
    }
}
void vault(){
    density=5;
    // Six bays per arm. The haunches fill the gap between the extrados and deck.
    block({0,-.42,5},{3.56,.247,9.999},stone);
    block({0,-.57,5},{3.76,.11,9.999},cut);
    block({0,-.672,5},{3.61,.095,9.999},slate);
    for(int e:{-1,1}){
        float z=e>0?9.54:.46;
        block({0,-18.95,z},{3.39,25.44,.918},mortar);
        block({0,-6.36,z},{3.74,.42,.961},cut);
        block({0,-6.639,z},{3.58,.145,.974},copper);
        block({0,-16.07,z},{3.64,.373,.951},stone);
        block({0,-28,z},{3.86,6,.992},bed);
        block({0,-24.907,z},{3.93,.264,1.014},stone);
    }
    for(int i=0;i<25;i++){
        auto q=[](float a,float r){return V{0,-6.18f+sinf(a)*r,5+cosf(a)*r};};
        float a=pi*i/25,b=pi*(i+1)/25;
        auto fill=[&](float a,float b,float r,float R,float w,Paint m){
            V A=q(a,r),B=q(b,r),C=q(b,R),D=q(a,R);
            if(R==0){C=B;C.y=-.71;D=A;D.y=-.71;}
            for(int s:{-1,1}){
                V f=X*(w*s);
                quad(A+f,B+f,C+f,D+f,m,f);
            }
            V l=X*w;
            quad(A+l,A-l,B-l,B+l,m,V{0,-6.18f,5}-A);
            if(R>0){
                quad(C+l,C-l,D-l,D+l,m,D-V{0,-6.18f,5});
                quad(A+l,A-l,D-l,D+l,m,A-B);quad(B+l,B-l,C-l,C+l,m,B-A);
            }
        };
        fill(a,b,4.061,0,1.586,mortar);
        fill(a+.001,b-.001,i==12?3.904:4.015,i==12?4.953:4.62,i==12?1.79:1.71,tint(cut,.7+.24*rnd()));
        fill(a,b,4.62,4.724,1.659,stone);
    }
    lights.push_back({{0,120,0},0});
}
void cornerPlate(){
    density=27;
    // Local origin at the pressure plate. Keep the moving central latch clear.
    rim(-1.59,-.163,3.274,false);
    auto start=faces.size();
    rim(-1.59,0,3.6,false);
    for(size_t i=start;i<faces.size();i++){
        auto &f=faces[i];
        for(auto &p:f.q)p={p.z,p.y,-p.x};
        f.n={f.n.z,f.n.y,-f.n.x};
    }
    beacon(-1.59,1.59,2.84,true);
    for(int j=0;j<4;j++){
        V x{cosf(j*pi*.5f),0,sinf(j*pi*.5f)},z=x.cross(Y);
        V p=z*1.111;
        block(p+Y*.026,{2.355,.039,.13},iron,.008,x,Y,z);
        block(p+Y*.048,{2.341,.009,.017},gold,0,x,Y,z);
        for(int k=-4;k<=4;k++){
            V q=p+x*(k*.238)+Y*.051;
            block(q,{.076,.01,.076},k==0?brass:copper,0,(x+z).unit(),Y,(z-x).unit());
        }
        for(int k=-2;k<=2;k++){
            V q=z*1.328+x*(k*.49);
            block(q+Y*.009,{.484,.026,.292},tint(cut,.71+.22*rnd()),.006,x,Y,z);
        }
    }
    for(int i=0;i<4;i++){
        float a=i*pi*.5;
        V p{.943f*cosf(a)+.942f*sinf(a),.052f,.943f*cosf(a)-.942f*sinf(a)};
        rod(p,p+Y*.009,.065,iron,-1,12);
        rod(p,p+Y*.017,.043,brass,-1,8);
    }
    // A round end to the inner retaining wall, behind the turn of the water.
    V toe{1.584,0,-1.584};
    rod(toe,toe+Y*.126,.265,wet,-1,16);
    rod(toe+Y*.126,toe+Y*.165,.258,seaTile,-1,16);
    block(toe+Y*.454,{.399,.582,.399},stone,.029);
    block(toe+Y*.673,{.432,.067,.432},seaTile,.006);
    block(toe+Y*.774,{.457,.136,.457},cut,.018);
    // Embossed compass on the surface of the copper plate. The active latch
    // sits above all of these details and covers them when the plate is pressed.
    rod(Y*.0502,Y*.052,.682,{0xab632f,METAL},-1,48);
    for(float r:{.622f,.537f,.193f})hoop(Y*.056,X,Z,r,.009,r>.6?iron:gold,48);
    for(int i=0;i<16;i++){
        float a=i*pi/8;
        V x{cosf(a),0,sinf(a)},z=x.cross(Y),q=Y*.057;
        V tip=q+x*(i%2?.351:.512);
        for(int sign:{-1,1}){
            V flank=q+x*.157+z*(.057f*sign);
            quad(q,flank,tip,(q+tip)*.5f,sign>0?brass:copper,Y);
        }
        block(q+x*.58,{.033,.006,.033},brass,0,x,Y,z);
    }
    rod(Y*.057,Y*.064,.127,copper,-1,24);
    rod(Y*.064,Y*.07,.096,brass,-1,24);
    // The water crosses just the inner corner of the plate.
    block({.934,.065,-.934},{.792,.068,.792},water);
}
void intake(){
    density=25;
    // Leave both pairs of red stripes, the notch and the white start line visible.
    V p{1.41,0,1.84};
    block(p-Y*1.49,{.431,5.8,.479},cut,.021);
    for(float y:{-2.66f,.94f}){
        for(int s:{-1,1}){
            block(p+Y*(y+.183*s),{.474,.037,.532},copper,.004);
            block(p+Y*(y+.212*s),{.467,.017,.52},gold,.003);
        }
    }
    block(p+Y*1.57+Z*.072,{.43,.32,.336},stone,.011);
    block(p+Y*1.732,{.513,.087,.521},seaTile,.009);
    block(p+Y*1.841,{.641,.152,.657},marble,.018);
    block(p+Y*1.925,{.54,.037,.55},gold,.007);
    block(p+Y*.31,{.468,.212,.535},slate,.008);
    block(p+Y*.446,{.479,.06,.543},stone,.01);
    // The abutment on the seaward edge is also the physical head stop.
    auto first=faces.size();
    rim(1.612,0,3.52,true);
    for(size_t i=first;i<faces.size();i++){
        auto &f=faces[i];for(auto &q:f.q)q={q.z,q.y*1.18f,-q.x};
        f.n={f.n.z,f.n.y,-f.n.x};
    }
    beacon(1.516,-1.616,1.33,false);
    beacon(-1.562,1.663,0,false);
    for(int j=0;j<3;j++)for(int k=-2;k<=2;k++){
        block({k*.666f,-.008f,-.36f-.417f*j},{.659,.049,.411},tint({0xd5bcaa,ROAD},.78+.21*rnd()),.009);
    }
    for(int k:{-1,1}){
        block({0,.025,k*.167f},{3.12,.036,.055},slate,.005);
        block({0,.045,k*.158f},{3.12,.009,.013},brass);
    }
    block({.92,.045,.676},{.806,.091,1.066},water);
    block({.48,.065,.653},{.146,.132,.953},stone,.009);
    block({.432,.136,.645},{.024,.012,.924},seaTile);
    block({1.407,.065,.304},{.18,.135,.276},wet,.008);
    // Corbels frame the channel returning from below without crossing the flow.
    block({0,-.367,0},{3.51,.097,3.54},slate,.013);
    block({0,-.479,0},{3.72,.123,3.61},stone,.017);
    for(int j=-1;j<=1;j++){
        block({1.516,-.686,j*1.3f},{.588,.313,.299},cut,.019);
        block({1.38,-.928,j*1.3f},{.457,.203,.247},stone,.018);
    }
}
#include "tideworks.h"
#ifndef GLASSHOUSE_LIBRARY
int main(int argc,char **argv){
    if(argc!=3&&argc!=4)return 1;
    samples=atoi(argv[2]);if(samples<1)return 2;
    auto part=[&](const char *name,void (*fn)()){
        faces.clear();lights.clear();tree.clear();ids.clear();fn();
        fprintf(stderr,"%s ",name);
        bake((string(argv[1])+"/"+name+".bin").c_str());
    };
    if(argc==4){part("Pharos",pharos);part("Sluice",sluice);part("Bob",bob);part("Beacon",beacon);part("Garden",garden);part("Chart",chart);return 0;}
    part("Intake",intake);part("Landing",landing);part("Channel",channel);part("Vault",vault);part("Corner",cornerPlate);
}
#endif
