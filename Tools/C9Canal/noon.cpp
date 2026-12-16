// Sill coordinates in metres. +X to the right, +Z out of the window.
// Reuse the chapter's visibility charts, with a soft sun through the open shutters.
#include <string>
#define VESPERS_LIBRARY
#include "../C9Vespers/lane.cpp"
const Paint cream{0xfff0cd,GLAZE}, jade{0x147475,GLAZE}, lapis{0x164367,GLAZE},
    walnut{0x743e25,WOOD}, oak{0xc58747,WOOD}, enamel{0x155456,WOOD}, rouge{0xac3625,WOOD},
    petrol{0x13383e,METAL}, rose{0xd64565,LEAF}, milk{0xfbe2bf,LIME}, straw{0xe7b975,CLOTH};
const float tau=2*pi;
void solar(V p,V n,Texel &t){
    // The window and the water aperture are separate sources. Trace furniture
    // against the former. Keep the moving caustic from the latter in the shader.
    int sun=0,open=0;
    for(int i=0;i<12;i++){
        float a=i*2.39996f,r=.024f*sqrtf((i+.5f)/12);
        V d={-.274f+r*cosf(a),.868f+r*sinf(a),1};
        V h=p+d*(-.225f-p.z);
        if(p.z<-.2f && h.x>-3.62f&&h.x< -1.67f&&h.y>.94f&&h.y<3.1f&&n.dot(d)>0)
            sun+=clear(p,d.unit(),(-.22f-p.z)*d.len());
        V w=V{-2.66f+cosf(a)*.89f,2+sinf(a)*.99f,-.21f}-p;
        open+=clear(p,w.unit(),w.len()-.04f);
    }
    t[1]=roundf(255*sun/12.f);t[2]=roundf(255*open/12.f);t[3]=255;
}
V radial(float a){return X*cosf(a)+Z*sinf(a);}
void turn(V o,float h,float r,float H,float R,Paint m,int k=48){
    for(int i=0;i<k;i++){
        V a=radial(i*tau/k),b=radial((i+1)*tau/k);
        quad(o+Y*h+a*r,o+Y*h+b*r,o+Y*H+b*R,o+Y*H+a*R,m,(a+b)*(.5f*(H-h))+Y*(r-R));
    }
}
void profile(V o,Paint m,initializer_list<pair<float,float>> list,int k=48){
    auto a=*list.begin();
    for(auto b:list){if(a!=b)turn(o,a.first,a.second,b.first,b.second,m,k);a=b;}
}
void arc(V o,V u,V v,float r,float w,float a,float b,Paint m,int k){
    auto end=[&](float t){return o+(u*cosf(t)+v*sinf(t))*r;};
    for(int j=0;j<k;j++)rod(end(a+(b-a)*j/k),end(a+(b-a)*(j+1)/k),w,m,-1,6);
}
void sprig(V stem,float size,int count,bool petals){
    for(int i=0;i<count;i++){
        float a=rnd()*tau;
        V u=radial(a),v=Y*(.65f-rnd()*.67f)+u,w=Y.cross(u);
        V p=stem+Y*((rnd()-.5f)*size*.7f),tip=p+v*size,mid=(tip+p)*.5f+Y*size*.21;
        Paint green=tint({0x50753e,LEAF},.52f+.81f*rnd());
        for(float s:{-1.f,1.f}){
            V l=p+u*size*.29+w*size*.21*s+Y*(tip.y-p.y)*.46;
            V q=l+v*size*.37;
            quad(p,l,q,mid,green,Y+w*s);quad(mid,q,tip,tip+(mid-tip)*.51,green,Y+w*s);
        }
        if(!petals||i%2)continue;
        V c=tip+Y*size*.06;
        for(int j=0;j<4;j++){
            V t=radial(a+j*pi*.5),f=t.cross(Y);
            Paint m=tint(rnd()>.48?rose:Paint{0xfe8296,LEAF},.74+.41*rnd());
            V k=c+(t+Y*(.64+rnd()))*size*.26;
            quad(c,k-f*.19*size,k+Y*.14*size,k+f*.19*size,m,Y+t);
        }
        rod(c,c+Y*size*.38,.038*size,brass,.014*size,5);
    }
}
void doppio(){
    V o{-2.49,0,-1.82},c{-2.25,0,-1.95};
    density=78;
    profile(o,petrol,{{.015,.324},{.064,.32},{.093,.237},{.104,.16},{.18,.09},{.64,.061},{.75,.24}});
    for(float y:{.072f,.166f,.25f,.585f,.677f})
        turn(o,y,y<.1?.304:y<.2?.129:.087,y+.019,y<.1?.241:y<.2?.1:.079,brass);
    for(int i=0;i<4;i++){
        V u=radial(i*pi*.5);
        arc(o+u*.219+Y*.539,u,Y,.145,.016,1.5,3.15,petrol,9);
        rod(o+Y*.737+u*.285,o+Y*.09+u*.094,.016,petrol);
    }
    profile(o,walnut,{{.73,.001},{.73,.66},{.766,.736},{.79,.78}},96);
    profile(o,cream,{{.79,.782},{.796,.798},{.846,.798},{.86,.777},{.86,.0002}},112);
    profile(o,gold,{{.781,.776},{.801,.803},{.811,.803},{.818,.798}},96);
    turn(o,.841,.799,.85,.799,brass,96);
    for(int sign:{-1,1}){
        V seat=o+X*(sign*.97f);
        for(int i:{-1,1}){
            for(int j:{-1,1}){
                V a=seat+X*(.206*i)+Z*(.21*j),b=seat+X*(.174*i)+Z*(.178*j);
                rod(a+Y*.014,b+Y*.461,.019,enamel,.032,10);
                rod(a+Y*.014,a+Y*.059,.023,gold,.021);
            }
            rod(seat+X*(.19*i)-Z*.19+Y*.235,seat+X*(.19*i)+Z*.19+Y*.235,.013,enamel);
            V foot=seat+X*(sign*.172)+Z*(i*.18)+Y*.44;
            rod(foot,foot+X*(sign*.076)+Y*.51,.026,enamel,.023);
            rod(foot+X*(sign*.072)+Y*.49,foot+X*(sign*.077)+Y*.526,.027,brass);
        }
        rod(seat+Y*.21-X*.195,seat+Y*.21+X*.195,.016,walnut);
        block(seat+Y*.44,{.426,.052,.488},enamel,.009);
        block(seat+Y*.479,{.428,.046,.482},straw,.019);
        arc(seat+Y*.956+X*(sign*.25),Z,Y,.181,.025,0,pi,enamel,18);
        for(int j=-3;j<=3;j++){
            float z=.044*j;
            rod(seat+Y*.739+X*(sign*.22)+Z*z,seat+Y*(.955+sqrtf(.0328f-z*z))+X*(sign*.25)+Z*z,.009,oak);
        }
        block(seat+X*(sign*.217)+Y*.731,{.05,.074,.384},enamel,.011);
        for(float y:{.714f,.754f})block(seat+X*(sign*.217)+Y*y,{.052,.005,.384},gold);
    }
    // Use a Cartesian receiver for the flat tabletop. A radial chart
    // would create wedges in the shadows of the cup and the spoon.
    density=520;
    quad(o+V{-.78,.861,-.78},o+V{.78,.861,-.78},o+V{.78,.861,.78},o+V{-.78,.861,.78},{0xe7c594,15},Y);
    density=270;
    profile(c,cream,{{.861,.086},{.865,.106},{.882,.144},{.887,.144},{.889,.14},{.874,.078},{.874,.001}});
    turn(c,.887,.144,.889,.14,brass);
    turn(c,.884,.128,.885,.133,jade);
    profile(c,cream,{{.875,.046},{.88,.047},{.89,.044},{.9,.06},{.925,.074},{.96,.082},{.987,.086},{.99,.082},{.987,.08},{.967,.077}},64);
    for(float y:{.893f,.954f,.982f})turn(c,y,y<.91?.052:y<.97?.0815:.086,y+.003,y<.91?.056:y<.97?.082:.0865,gold,64);
    turn(c,.965,.0835,.979,.0856,jade,64);
    turn(c,.972,.0795,.972,.00001,{0x56210f,10},72);
    rod(c+Y*.968,c+Y*.972,.003,{0x56210f,10});
    // A continuous porcelain handle without internal cap faces at each joint.
    auto handle=[&](int i,int j){
        float a=-2.39f+i*(4.61f/36),b=tau*j/12;
        return c+Y*.934+X*.09+(X*cosf(a)+Y*sinf(a))*(.031f+.008f*cosf(b))+Z*.008f*sinf(b);
    };
    for(int i=0;i<36;i++)for(int j=0;j<12;j++){
        float a=-2.39f+(i+.5f)*(4.61f/36),b=tau*(j+.5f)/12;
        V normal=(X*cosf(a)+Y*sinf(a))*cosf(b)+Z*sinf(b);
        quad(handle(i,j),handle(i+1,j),handle(i+1,j+1),handle(i,j+1),cream,normal);
    }
    rod(c+Y*.88-Z*.105-X*.111,c+Y*.888-Z*.107+X*.097,.004,brass);
    for(int j=0;j<14;j++){
        float a=tau*j/14,b=tau*(j+1)/14;
        V v=c+X*.1+Y*.887-Z*.107;
        auto d=[](float f){return V{.023f*cosf(f),.005,.013f*sinf(f)};};
        quad(v,v+d(a),v+(d(a)+d(b))*.5,v+d(b),brass,Y);
    }
    V paper=o-X*.223-Z*.281;
    block(paper+Y*.871,{.386,.02,.264},walnut,.003);
    block(paper+Y*.883,{.378,.012,.257},{0xffebbf,11},.002);
    for(int j=0;j<7;j++)block(paper+Y*.89+X*(.077+.01*rnd())+Z*(j*.022-.065),{.09+.042*rnd(),.001,.0025},ink);
    V vase=o-X*.264+Z*.351;
    profile(vase,jade,{{.86,.07},{.88,.082},{.96,.093},{1.01,.08},{1.05,.041},{1.094,.035},{1.106,.045},{1.116,.043},{1.116,.029}},32);
    for(float y:{.895f,.99f,1.102f})turn(vase,y,y>1?.043:.089,y+.007,y>1?.046:.089,brass,32);
    for(int i=0;i<5;i++){
        V end=vase+Y*(1.23+.152*rnd())+radial(1.26*i)*.071;
        rod(vase+Y*1.04,end,.0027,leaf);sprig(end,.091,12,true);
    }
}
void salon(){
    density=110;
    // An uninterrupted floor chart receives shadows from both seats and the window.
    quad({-6.155,.013,-7.77},{3.54,.013,-7.77},{3.54,.013,-.226},{-6.155,.013,-.226},{0xe5cba9,ROAD},Y);
    density=38;
    for(float x:{-6.14f,3.52f}){
        block({x,.505,-4},{.054,1,7.55},enamel);
        for(float y:{.09f,.864f,1.013f})block({x,y,-4},{.136,.07,7.55},walnut,.009);
        for(int j=0;j<26;j++)block({x,.488,-.41-j*.286},{.095,.77,.258},jade,.008);
        block({x,1.049,-4},{.141,.013,7.55},brass);
        block({x,3.62,-4},{.18,.14,7.55},oak,.02);
    }
    block({-2.59,.473,-7.751},{7.04,.95,.07},enamel);
    for(float y:{.07f,.894f,.99f})block({-2.59,y,-7.707},{7.04,.059,.11},oak,.007);
    for(int j=0;j<19;j++)block({-6.f+.377*j,.482,-7.696},{.306,.7,.065},teal,.01);
    for(int j=0;j<3;j++){
        V p{-4.41f+1.78f*j,1.977,-7.566};
        block(p,{1.012,1.388,.016},{0xede5cf,12+j});
        for(float side:{-1.f,1.f}){
            block(p+X*(.53*side),{.036,1.44,.055},gold,.006);
            block(p+Y*(.71*side),{1.08,.043,.055},gold,.006);
        }
    }
    // Scagliola frieze and a brass sun over the water aperture.
    for(int j=0;j<2;j++){
        float h=j?3.4f:3.62f;
        block({-1.24,h,-.265},{9.47,.053,.13},j?gold:walnut,.007);
    }
    block({-1.24,3.513,-.287},{9.47,.164,.052},jade);
    for(int j=0;j<44;j++){
        V u=(X+Y).unit();
        block({-5.9+j*.218,3.511,-.325},{.084,.084,.024},cream,0,u,Z.cross(u),Z);
    }
    V sun{0,2.481,-.256};
    for(int j=0;j<40;j++){
        float a=pi*j/40,b=pi*(j+1)/40;
        V u=X*cosf(a)+Y*sinf(a),v=X*cosf(b)+Y*sinf(b);
        quad(sun+u*.118,sun+u*.868,sun+v*.868,sun+v*.118,j%2?lapis:jade,Z*(-1));
        if(j%2==0)rod(sun+u*.21-Z*.024,sun+u*(j%4?.62:.815)-Z*.024,.022,brass,.004,6);
    }
    for(float r:{.247f,.842f,.891f})arc(sun-Z*.025,X,Y,r,.017,0,pi,gold,32);
    rod(sun,sun-Z*.076,.17,gold,.142,36);
    for(int s:{-1,1}){
        block({s*1.188f,1.18,-.348},{.103,2.312,.043},rouge,.009);
        for(int j=0;j<9;j++)rod({s*1.186f,.243f+.237f*j,-.367},{s*1.186f,.243f+.237f*j,-.389},.016,brass,.008,8);
        block({s*1.18f,.141,-.379},{.182,.244,.043},gold,.011);
        float x=-2.65f+1.282f*s;
        for(int j=0;j<24;j++){
            V v={0,.86,-.51};
            block({x,1.084+j*.082,-.78},{.25,.062,.033},tint(teal,.69+.36*rnd()),0,X,v,X.cross(v));
        }
        for(float a:{-.142f,.142f})block({x+a,2,-.772},{.042,2.177,.074},enamel,.005);
        for(float y:{1.014f,2.016f,3.013f}){
            block({x,y,-.791},{.304,.062,.047},enamel,.006);
            for(int k:{-1,1})rod({x+k*.11f,y,-.824},{x+k*.11f,y,-.837},.012,brass,.007,8);
        }
    }
    for(int j=0;j<14;j++)block({-3.694+j*.16,.835,-.469},{.157,.119,.057},j%2?jade:lapis,.006);
    block({-2.65,.93,-.291},{2.341,.042,.504},cream,.008);
    block({-2.65,.909,-.546},{2.361,.029,.03},brass,.004);
    for(int j=0;j<3;j++){
        float y=1.32+j*.64;
        block({-4.948,y,-.651},{2.141,.044,.044},walnut,.004);
        rod({-5.981f,y+.136f,-.67},{-3.947f,y+.136f,-.67},.009,brass);
        for(int k=0;k<9;k++){
            float x=-5.966+k*.25;
            if(k%2==0)rod({x,y,-.667},{x,y+.146f,-.667},.011,gold);
            block({x,y+.204,-.567},{.118,.094,.008},k%3?cream:lapis);
        }
    }
    for(int i=0;i<3;i++){
        float x=-5.06+i*2.33;
        V top{x,4.38,-2.87},p=top-Y*(1.43+i*.13);
        rod(top,p,.009,petrol);
        rod(p,p-Y*.13,.068,brass,.045);
        rod(p-Y*.078,p-Y*.262,.062,enamel,.224,32);
        rod(p-Y*.249,p-Y*.274,.226,brass,.232,32);
        rod(p-Y*.271,p-Y*.31,.197,glow,.048,32);
    }
    for(int wall:{-1,1}){
        float x=wall<0?-6.04f:3.414f;
        for(int j=0;j<3;j++){
            V o{x,2.238f,-2.42f-j*1.97f};
            float r=j==1?.673f:.472f;
            // Framed ceramic medallions on the return walls.
            rod(o,o-X*.084*wall,r,walnut,r,42);
            o=o-X*.087*wall;
            rod(o,o-X*.021*wall,r*.957,brass,r*.94,42);
            rod(o,o-X*.029*wall,r*.906,lapis,-1,42);
            o=o-X*.036*wall;
            rod(o,o-X*.027*wall,.21*r,brass,.141*r,18);
            for(int a=0;a<24;a++){
                V v=Z*cosf(a*pi/12)+Y*sinf(a*pi/12);
                rod(o+v*(r*.241),o+v*r*(a%2?.764:.862),.019,a%2?jade:cream,.004,6);
            }
        }
    }
    density=24;
    for(int j=0;j<9;j++){
        V p{-3.98f+.206f*j,3.57,-.86};
        rod({p.x,p.y,-.241},p,.018,walnut);
        int count=j<3?10-j:8-j;
        for(int k=0;k<=count;k++){
            V end=p+V{.11f*(rnd()-.4f),-.088f,.07f*(rnd()-.5f)};
            rod(p,end,.009,leaf,.006,5);sprig(p,.106,6,true);p=end;
        }
    }
    for(int j=0;j<7;j++)sprig({-3.351f+.147f*rnd(),.959,-.298f+.16f*rnd()},.05,4,true);
    for(int j=0;j<12;j++){
        float x=-3.52+1.54*rnd();
        block({x,.955,-.339+.193*rnd()},{.037,.004,.017},rose);
    }
}
void cerniera(){
    // Local to each moving leaf. The right handed leaf mirrors the whole assembly.
    density=47;
    for(int i=0;i<8;i++){
        float x=.095f+i*.191f;
        block({x,1.97,-.031},{.19,3.869,.16},tint(rouge,.67+.29*rnd()),.007);
    }
    for(float x:{.081f,1.447f}){
        block({x,1.96,.067},{.136,3.88,.092},walnut,.011);
        block({x,1.96,.119},{.017,3.8,.019},brass);
    }
    for(float y:{.19f,1.066f,2.96f,3.722f}){
        block({.764,y,.062},{1.46,.142,.111},walnut,.009);
        block({.764,y,.123},{1.415,.021,.025},gold);
        for(float x:{.082f,.34f,1.155f,1.43f})rod({x,y,.116f},{x,y,.151f},.028,brass,.014,8);
    }
    for(float y:{.555f,3.319f}){
        rod({.036f,y-.19f,-.282f},{.036f,y+.19f,-.282f},.044,brass,-1,16);
        for(int s:{-1,1})rod({.036f,y+s*.153f,-.282f},{.036f,y+s*.18f,-.282f},.054,petrol);
    }
    for(int j=0;j<12;j++){
        float a=tau*j/12;
        V u=X*cosf(a)+Y*sinf(a),p=V{1.181,1.912,-.219}+u*.205;
        rod(p,p-Z*.041,.027,brass,.014,8);
    }
    block({1.512,1.81,-.034},{.04,.394,.346},petrol,.012);
    for(int s:{-1,1})block({1.532,1.81,-.034+s*.141},{.006,.354,.007},brass);
    block({1.533,1.81,-.05},{.012,.082,.133},brass,.005);
    V p{1.512,1.81,-.048};
    for(float y:{-.147f,.147f})rod(p+Y*y,p+Y*y+X*.027,.018,iron,.009,6);
    block({1.175,1.812,.118},{.162,.551,.091},petrol,.013);
    rod({1.175,1.63,.11},{1.175,1.63,.262},.029,brass);
    rod({1.175,1.98,.11},{1.175,1.98,.262},.029,brass);
    rod({1.175,1.63,.262},{1.175,1.98,.262},.031,brass);
    lights.push_back({{.28,2.7,-1.84},1.72});
}
void scoglio(){
    density=19;
    // Dress the near house with its existing two openings. Leave the path on
    // the opposite side of the quay clear of foliage.
    for(float x:{-4.53f,-2.77f}){
        block({x,1.67,11.23},{1.13,1.94,.14},enamel,.021);
        for(int j=0;j<16;j++)block({x,.85+.108*j,11.132},{1.01,.061,.085},teal);
        for(int s:{-1,1})block({x+s*.55f,1.67,11.13},{.09,2.13,.095},cream,.013);
        for(float y:{.638f,2.697f})block({x,y,11.127},{1.36,.129,.292},cream,.02);
        for(int k=-5;k<=5;k++)rod({x+k*.108f,.72,10.94},{x+k*.108f,1.328,10.94},.013,petrol);
        block({x,1.334,10.94},{1.317,.054,.05},oak);
        for(int s:{-1,1})block({x+s*.625f,1.33,11.104},{.046,.047,.363},petrol);
        for(int k=-2;k<=2;k++)sprig({x+.196f*k,.739,10.98},.211,11,true);
    }
    for(int i=-9;i<=9;i++){
        block({-3.8+i*.227,3.417,11.24},{.223,.11,.55},tint(terra,.87+.18*rnd()),.032);
        block({-3.8+i*.227,3.322,11.347},{.07,.197,.392},walnut);
    }
    block({-3.844,.038,11.253},{4.09,.23,.282},stone,.028);
    block({-3.844,-.28,11.11},{4.24,.458,.51},slate);
    for(int i=-5;i<=5;i++){
        V p{-3.79f+.38f*i,-.1f,10.82f};
        rod(p-Y*.88,p+Y*.295,.086,walnut,.082);
        rod(p+Y*.147,p+Y*.201,.088,petrol);
        if(i<5)rod(p+Y*.115,p+Y*.115+X*.38,.027,oak);
    }
    // Low coastal scrub. Irregular crowns replace the old angular silhouettes.
    for(int i=0;i<7;i++){
        V p{-3.6f+.198f*i,-.63,9.01f+.39f*rnd()};
        rod(p,p+Y*.864,.071,walnut,.045);
        for(int k=0;k<4;k++)sprig(p+Y*(.628+.189*k),.391-.037*k,16,k==3);
        rod(p-Y*.28,p+Y*.655,.312,tint(stone,.6+.42*rnd()),.19,8);
    }
    // The existing cape lies beyond the quay. Leave its original red lantern
    // visible from every arrival angle. Break the shoreline with irregular rocks.
    for(int j=0;j<22;j++){
        V o{-16.48f+j*.446f,-1.77f,16.67f+.66f*rnd()};
        float h=.42f+.59f*rnd(),r=.25f+.47f*rnd();
        rod(o,o+V{.23f*(rnd()-.5f),h,.144f},r,tint(stone,.43+.47*rnd()),r*.59f,7);
        if(j%3==0)sprig(o+Y*h,.36,10,false);
    }
}
void soglia(){
    density=48;
    for(int j=-3;j<=3;j++){
        block({j*.561f,.046,-.48},{.554,.096,1.34},tint(stone,.59+.28*rnd()),.009);
        block({j*.561f,.099,-.872},{.553,.013,.096},jade);
        for(int s:{-1,1})block({j*.561f,.098,-.872+s*.062},{.553,.013,.014},brass);
    }
    for(int s:{-1,1}){
        V p{s*1.986f,3.204f,-.569f};
        for(int j=0;j<21;j++){
            V end=p+V{.026f*(rnd()-.34f)*s,-.078f,.048f*(rnd()-.41f)};
            rod(p,end,.011,leaf);sprig(p,.17,10,true);p=end;
        }
        lights.push_back({{s*2.48f,2.55,-1.241},2.08});
    }
}
int main(int argc,char **argv){
    if(argc!=4)return 1;
    samples=atoi(argv[2]);if(samples<1)return 2;
    string path=string(argv[1])+"/",part=argv[3];
    if(part=="all"||part=="Salon"||part=="Demitasse"){
        seed=317;doppio();int table=faces.size();salon();
        // Both charts share a BVH so the table and the chairs cast onto the tiles.
        prepare();lightPass=solar;
        writeAtlas((path+"Demitasse.bin").c_str(),0,table);
        writeAtlas((path+"Salon.bin").c_str(),table,faces.size());
    }
    if(part=="all"||part=="Scoglio"){
        faces.clear();ids.clear();tree.clear();seed=2711;lightPass=solar;
        scoglio();bake((path+"Scoglio.bin").c_str());
    }
    if(part=="all"||part=="Soglia"){
        faces.clear();ids.clear();tree.clear();seed=440;lightPass=nullptr;
        soglia();bake((path+"Soglia.bin").c_str());
    }
    if(part=="all"||part=="Cerniera"){
        lightPass=nullptr;lights.clear();faces.clear();ids.clear();tree.clear();seed=620;
        cerniera();bake((path+"Cerniera.bin").c_str());
    }
}
