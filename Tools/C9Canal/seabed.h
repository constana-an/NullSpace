const Paint paving{0xd6b693,ROAD}, basalt{0x655a58,STONE}, lichen{0x487264,STONE},
    green{0x246368,WOOD},madder{0x923e2a,WOOD},reed{0xba8347,WOOD},
    silk{0xe5bc93,CLOTH},indigo{0x274866,CLOTH},panes{0x273b47,GLASS},shell{0xebe1bb,STONE};

// Each stair is centred about the collision slope. Leave the walking axis continuous.
void mole(){
    density=16;
    auto flat=[](float start,float end,float height,float hw){
        int n=ceilf((end-start)*1.84f);
        for(int i=0;i<n;i++){
            float l=(end-start)/n,z=start+(i+.5f)*l;
            for(int j=-2;j<=2;j++){
                block({j*hw*.4f,height-.09f,z},{hw*.4f-.005f,.205,l-.005f},
                      tint(abs(j)==2?basalt:paving,.82+.19*rnd()),.013);
            }
        }
    };
    flat(6.83,8.1,10,.953);flat(8.1,12,10,2.385);
    for(int k=0;k<5;k++){
        float a=12+k*15,y=10-7.8*k;
        float run=13.f/39;
        for(int j=0;j<39;j++){
            float b=a+run*(j+.5f),h=y-.2f*(j+.5f);
            float start=-1.81f;
            for(int m=0;m<4;m++){
                float end=m==3?1.81f:-1.81f+.905f*(m+1)+.49f*(rnd()-.5f);
                block({(end+start)*.5f,h-.119f,b},{end-start-.004f,.244,run+.002f},
                      tint(paving,.68+.31*rnd()),.013);
                start=end;
            }
            for(int s:{-1,1}){
                block({s*1.423f,h+.008f,b},{.092,.019,run-.004f},tile);
                block({s*1.341f,h+.007f,b},{.023,.014,run-.004f},brass);
            }
            block({0,h+.004f,b+.108f},{2.61,.009,.017},basalt);
            if(j%3==1)for(int s:{-1,1}){
                V u=V{1,0,1}.unit();block({s*1.423f,h+.019f,b},{.06,.007,.06},cut,0,u,Y,u.cross(Y));
            }
        }
        flat(a+13,a+15,y-7.8,1.803);
        V f=V{0,-.6,1}.unit(),n=V{0,1,.6}.unit();
        block({0,y-1.23f-3.9f,a+6.5f},{3.59,1.682,15.64},basalt,0,X,n,f);
        for(int s:{-1,1}){
            V p{s*1.723f,y,a};
            for(int j=0;j<13;j++){
                V c=p+V{0,-.6,1}*(j+.5f);
                block(c+Y*.086,{.255,.452,1.166},tint(stone,.673+.22*rnd()),.011,X,n,f);
                block(c+Y*.39,{.293,.084,1.159},tile,.011,X,n,f);
                block(c+Y*.476,{.305,.072,1.16},cut,.009,X,n,f);
                for(float h:{.597f,.905f,.976f})rod(c+Y*h-f*.604,c+Y*h+f*.604,h>.95?.048:.024,h>.95?gold:iron,-1,8);
                for(int i=-1;i<2;i++){
                    V q=c+f*(i*.389f);
                    rod(q+Y*.46,q+Y*.96,.021,copper,-1,6);
                    if(!i)hoop(q+Y*.751f,f,n,.119,.013,gold,12);
                }
            }
            for(int j=0;j<=4;j++){
                V b=p+V{0,-.6,1}*(3.12f*j+.254f);
                block(b+Y*.444,{.396,1.116,.441},stone,.02);
                block(b+Y*1.002,{.451,.094,.499},copper,.014);
                block(b+Y*1.106,{.5,.122,.537},cut,.014);
                if(j==0||j==4)for(int u=0;u<5;u++)
                    block(b-Y*(.64f+.79f*u),{.58,.785,.668},tint(basalt,.7+.48*rnd()),.018);
                bool tall=(j==0&&s==(k%2?1:-1));
                if(tall||j==4){
                    V tip=b+Y*(tall?2.82:1.781);
                    rod(b+Y*1.153,tip,.079,iron,.056);
                    rod(b+Y*1.161,b+Y*1.33,.149,gold,.093);
                    if(tall){
                        rod(tip,tip-X*(s*.618f),.041,copper);
                        hoop(tip-Y*.15f-X*(s*.157f),X,Y,.148,.022,gold,16);
                        tip=tip-X*(s*.575f)-Y*.505;
                    }else tip=tip+Y*.235;
                    lantern(tip,0,true);
                    lights.push_back({tip,1.78});
                }else rod(b+Y*1.15,b+Y*1.245,.127,gold,.04);
            }
            block({s*1.694f,y-7.42f,a+14},{.305,.837,2.08},basalt,.015);
            block({s*1.694f,y-6.96f,a+14},{.356,.123,2.061},cut,.012);
        }
    }
    flat(87,91.89,-29,2.141);
    for(int s:{-1,1}){
        for(int j=0;j<5;j++)block({s*2,-28.645f,87.5f+j},{.313,.758,.992},basalt,.014);
        block({s*2,-28.234f,89.5},{.389,.116,5.037},cut,.016);
        // Add the foot lanterns in the local frame of the lower landing.
        size_t first=faces.size();
        beacon(s*2,90.78,2.38,true);
        shift(first,Y*(-29));lights.back().pos.y-=29;
    }
}

// The front of each shop looks down local -Z. The four variants share a 10.42 m bay.
void archBand(V c,float radius,float depth,float width,Paint m,int steps=19){
    for(int j=0;j<steps;j++){
        float a=pi*(j+.5f)/steps;
        V u{cosf(a),sinf(a),0},v{-sinf(a),cosf(a),0};
        float h=width*(j==steps/2?1.25:1);
        block(c+u*(radius+h*.5),{h,2*(radius+width*.43f)*tanf(pi*.5f/steps)-.008f,depth},
              tint(m,.87+.17*rnd()),.007,u,v,Z);
    }
}
void fanlight(V p,float r,Paint frame){
    for(int j=0;j<20;j++){
        float a=pi*j/20,b=a+pi/20;
        V u{cosf(a),sinf(a),0},v{cosf(b),sinf(b),0};
        quad(p+u*.018,p+u*r,p+v*r,p+v*.018,panes,Z*(-1));
        if(!(j%2))rod(p-Z*.035,p+u*r-Z*.035,.021,frame,-1,6);
    }
    rod(p-Z*.09,p,.131,gold,.125,12);
    archBand(p-Z*.051,r,.158,.103,frame,17);
    archBand(p-Z*.016,r+.106,.231,.212,cut,17);
    block(p-Z*.054,{2*r+.57f,.127,.27},marble,.01);
}
void shutter(V p,float w,float h,Paint coat){
    block(p,{w,h,.089},ink);
    for(int j=0;j<6;j++){
        block(p+X*((j-2.5f)*w/6)-Z*.051,{w/6-.007f,h-.04f,.041},tint(coat,.78+.26*rnd()));
    }
    for(int j:{-1,1}){
        block(p+X*(j*(w/2-.05))-Z*.088,{.1,h,.073},coat,.011);
        block(p+Y*(j*(h/2-.075))-Z*.086,{w,.134,.084},coat,.009);
        block(p+Y*(j*h*.326)-Z*.098,{w-.132f,.052,.066},copper);
    }
    block(p-Z*.091,{w,.116,.082},coat,.006);
}
void canopy(V p,float w,Paint color,float extension){
    int n=2*int(w/.57)+1;
    for(int j=0;j<n;j++){
        Paint m=j%2?silk:color;
        float x=(j-n*.5f)*w/n;
        auto at=[&](float t,float u){
            return p+V{x+u*w/n,-.51f*t-.125f*sinf(t*pi),-t*extension};
        };
        for(int k=0;k<7;k++){
            float a=k/7.f,b=(k+1)/7.f;
            quad(at(a,0),at(a,1),at(b,1),at(b,0),m,Y);
        }
        for(int k=0;k<5;k++){
            float a=k/5.f,b=(k+1)/5.f;
            auto hem=[&](float t){return at(1,t)-Y*(.105+.081*sinf(pi*t));};
            quad(at(1,a),hem(a),hem(b),at(1,b),m,Z*(-1));
            rod(hem(a),hem(b),.008,reed,-1,4);
        }
    }
    for(int s:{-1,1}){
        V a=p+X*(s*(w/2-.056)),b=a-Z*extension-Y*.54;
        rod(a,b,.03,iron);rod(a-Y*1.24,b,.021,copper);rod(b,b-X*(s*.082),.061,gold);
    }
    rod(p-X*(w*.5)-Y*.54-Z*extension,p+X*(w*.5)-Y*.54-Z*extension,.028,iron);
}
void bracketLamp(V p){
    block(p,{.174,.631,.132},iron,.009);
    rod(p+Y*.238,p+Y*.238-Z*.75,.039,iron);
    rod(p-Y*.26,p+Y*.236-Z*.61,.022,copper);
    hoop(p+Y*.096-Z*.147,Z,Y,.137,.017,gold,13);
    V lamp=p-Z*.701-Y*.28;lantern(lamp,0,true);
    lights.push_back({lamp,2.78});
}
void frontage(int kind){
    density=19;
    Paint coat[]={green,madder,blue,umber};
    Paint plaster[]={peach,chalk,{0xc0b49a,LIME},{0xc67a54,LIME}};
    Paint base=coat[kind],lime=plaster[kind];
    // Projecting stone portico with individual rusticated jambs, transoms and half-round lights.
    block({0,2.11,.445},{10.396,4.34,.891},lime);
    for(int j=-2;j<=2;j++){
        if(j==0)continue;
        float x=(abs(j)==2?4.87:1.626)*(j<0?-1:1);
        for(int k=0;k<9;k++)
            block({x,.216f+k*.446f,-.115},{.538,.439,.336},tint(k<2?basalt:stone,.81+.198*rnd()),.017);
        block({x,.13,-.194},{.705,.283,.541},basalt,.022);
        block({x,2.239,-.174},{.703,.151,.46},cut,.015);
        block({x,2.11,-.169},{.633,.089,.405},tile,.007);
        if((j==-1&&kind%2==0)||(j==2&&kind%2))bracketLamp({x,2.94,-.32});
    }
    for(int j=-1;j<=1;j++){
        float x=3.245*j;
        V p{x,0,-.092};
        block(p+Y*1.106,{2.631,2.224,.17},ink);
        bool glass=kind==0?j==0:kind==1?j!=1:kind==2?j==1:j!=0;
        if(kind!=3||j==0)fanlight(p+Y*2.26-Z*.05,1.134,base);
        else{
            block(p+Y*2.894,{2.537,1.09,.18},panes);
            for(int s=-4;s<=4;s++)block(p+Y*2.894+X*(s*.284)-Z*.142,{.047,1.12,.065},iron);
            block(p+Y*3.51-Z*.019,{2.76,.179,.41},stone,.014);
        }
        for(int s:{-1,1}){
            V q=p+X*(s*.594f)+Y*1.106-Z*.098;
            if(glass){
                block(q,{1.17,2.164,.081},base,.009);
                block(q+Y*.257-Z*.061,{.971,1.32,.045},panes);
                for(int b=-1;b<2;b++)
                    block(q+Y*(.255+.64*b)-Z*.092,{1,.05,.047},gold);
                for(int b:{-1,1})
                    block(q+X*(b*.171)+Y*.25-Z*.09,{.031,1.29,.048},copper);
                block(q-Y*.711-Z*.056,{.946,.436,.078},tint(base,.69),.016);
                block(q-Y*.708-Z*.112,{.765,.286,.046},base,.012);
            }else shutter(q,1.173,2.16,base);
            V pin=q-X*(s*.431f)-Y*.076-Z*.192;
            rod(pin,pin+Z*.081,.088,gold,.082,12);
            hoop(pin-Y*.086-Z*.024,X,Y,.103,.021,brass,16);
            block(q+X*(.61*s)-Z*.05,{.129,2.244,.211},base,.013);
        }
        block(p-Z*.296+Y*.059,{2.78,.164,.702},tint(stone,.77),.018);
        block(p-Z*.446+Y*.159,{2.521,.066,.376},cut,.008);
        if((kind==0&&j==-1)||(kind==1&&j==0)||(kind==3&&j==1))
            canopy(p+Y*3.635-Z*.227,3.147,kind==3?indigo:base,1.21);
    }
    for(int i=0;i<12;i++){
        float x=(i-5.5f)*.864f;
        block({x,4.074,-.26},{.858,.158,.701},tint(cut,.78+.23*rnd()),.015);
        block({x,3.877,-.077},{.854,.159,.408},base);
        block({x,4.182,-.176},{.857,.073,.64},tile);
        block({x,3.92,-.315},{.153,.153,.076},gold,0,(X+Y).unit(),(Y-X).unit(),Z);
    }
    // Weathered upper gallery with alternating shade cloth, mullions, flower boxes and drain pipes.
    if(kind==2||kind==0){
        for(int j=-5;j<=5;j++){
            float x=.85*j;
            block({x,4.234,-.42},{.844,.118,1.095},tint(cut,.76+.23*rnd()));
            rod({x,3.417,-.28},{x,4.191,-.924},.052,iron,-1,6);
            rod({x,4.26,-.946},{x,5.21,-.946},.033,copper,-1,6);
            for(int b:{-1,1})hoop({x+b*.207f,4.706,-.945},X,Y,.198,.019,iron,12);
        }
        for(float y:{4.36f,5.003f,5.179f})block({0,y,-.946},{8.58,.066,.068},y>5.1?gold:iron);
    }
    for(int j=-1;j<2;j++){
        float x=j*3.196;
        block({x,5.788,.256},{3.16,3.126,.531},tint(lime,.921));
        block({x,5.791,-.087},{1.618,2.396,.172},basalt);
        block({x,5.788,-.19},{1.446,2.22,.067},panes);
        for(float y:{4.69f,5.43f,6.17f,6.91f})block({x,y,-.245},{1.5,.073,.058},base);
        block({x,5.812,-.252},{.068,2.22,.067},gold);
        block({x,7.045,-.177},{1.92,.146,.59},cut,.014);
        for(int s:{-1,1})shutter({x+s*1.131f,5.8,-.146},.693,2.331,base);
        if((j+kind)%3==0){
            block({x,4.701,-.455},{1.28,.253,.394},terra,.028);
            flowers({x,4.798,-.452},15,.521);
        }
    }
    block({0,7.334,-.065},{9.714,.153,.628},stone,.018);
    rod({-5.079,.32,-.41},{-5.079,7.458,-.41},.085,copper);
    for(int i=0;i<5;i++)rod({-5.079,i*1.55f+.517f,-.41},{-5.079,i*1.55f+.601f,-.41},.112,gold);
}
void pescheria(){frontage(0);}
void cereria(){frontage(1);}
void sottoportico(){frontage(2);}
void fondaco(){frontage(3);}

// Scattered shell deposits, wrack and the grates where residual water drains away.
// The patch can be rotated a half turn, preserving the centreline.
void rubble(){
    density=16;
    for(int s:{-1,1}){
        float z0=s>0?-2.98:2.91;
        V q{3.061f*s,.024,z0};
        block(q,{.32,.019,.706},ink);
        for(int j=-6;j<=6;j++)block(q+Y*.012+Z*(j*.051),{.312,.012,.021},copper);
        for(int i:{-1,1})block(q+Y*.01+X*(i*.156),{.019,.022,.735},bronze);
        for(int j=0;j<15;j++){
            V a{s*(3.24f+1.34f*rnd()),.018f,-5.03f+10.04f*rnd()};
            for(int k=0;k<11;k++){
                V b=a+Z*(.63f*(rnd()-.5))+X*(.45f*(rnd()-.5));
                float r=.008f+.047f*rnd();
                rod(b,b+Y*(r*.51),r,tint(k%3?stone:slate,.49+.54*rnd()),r*.46,5);
            }
            if(j%3==1){
                for(int b=0;b<7;b++){
                    V u=V{rnd()-.5f,.18f+rnd()*.74f,rnd()-.5f}.unit();
                    V v=Y.cross(u).unit()*(.023+.027*rnd());
                    V p=a;
                    Paint m=tint(b%2?lichen:umber,.47+.441*rnd());
                    for(int l=0;l<4;l++){
                        V next=p+u*.122f+v*(sinf(b+l*2.5)*.7);
                        quad(p-v,p+v,next+v,next-v,m,Y);
                        p=next;u.y*=.55;v=v*.83f;
                    }
                }
            }
        }
    }
    lights.push_back({{0,120,0},0});
}
void harbourPost(V c,bool tall){
    block(c+Y*.161,{.697,.324,.697},basalt,.029);
    block(c+Y*.609,{.506,.624,.506},stone,.014);
    block(c+Y*.929,{.589,.072,.589},tile,.007);
    block(c+Y*1.023,{.674,.127,.674},cut,.019);
    rod(c+Y*1.079,c+Y*1.263,.171,iron,.097,12);
    if(!tall)return;
    rod(c+Y*1.22,c+Y*3.359,.084,iron,.051,12);
    for(float h:{1.32f,1.435f,2.83f,3.308f})rod(c+Y*h,c+Y*(h+.059),.116,gold,.109,10);
    rod(c+Y*3.365-X*.895,c+Y*3.365+X*.895,.036,copper);
    for(int j:{-1,1}){
        V a=c+X*(.745*j)+Y*2.863;
        lantern(a,0,true);
        hoop(c+Y*3.129+X*(j*.267),X,Y,.221,.027,bronze);
        lights.push_back({a,3.4});
    }
}
void riva(){
    density=16;
    // Broad low steps and a compass rose, inset at the foot of the suspended boat.
    for(int s:{-1,1}){
        for(int j=0;j<24;j++){
            float z=91.26+j*1.837;
            block({s*3.801f,.061f,z},{.496,.101,1.824},tint(stone,.77+.22*rnd()),.018);
            block({s*3.526f,.043f,z},{.041,.063,1.824},tile);
            if(j%4==2){
                block({s*3.807f,.114,z},{.237,.014,.237},tile,0,(X+Z).unit(),Y,(Z-X).unit());
                block({s*3.807f,.123,z},{.128,.011,.128},cut);
            }
        }
        for(int j=0;j<6;j++){
            float z=92.829f+j*7.348f;
            if(j==3&&s<0)continue;
            harbourPost({s*4.46f,0,z},(j+(s>0?1:0))%2==0);
        }
    }
    V c{0,.027,114.5};
    auto radial=[](float t){return X*cosf(t)+Z*sinf(t);};
    for(int i=0;i<96;i++){
        V a=radial(i*pi/48),b=radial((i+1)*pi/48);
        for(int j=0;j<4;j++){
            float r=1.979f+j*.116f,R=r+.109f;
            quad(c+a*r,c+a*R,c+b*R,c+b*r,j==0||j==3?gold:(j+i)%2?tile:cut,Y);
        }
    }
    for(int i=0;i<16;i++){
        float t=i*pi/8;
        V a=c+radial(t)*.26,b=c+radial(t)*(i%2?1.22f:1.872f);
        for(int s:{-1,1}){
            V p=c+radial(t+s*.192)*.627;
            quad(a,p,b,a+(b-a)*.045,s<0?tile:stone,Y);
        }
    }
    rod(c,c+Y*.012,.269,bronze,.261,24);
}
void prow(){
    density=23;
    for(int s:{-1,1}){
        for(int j=0;j<7;j++){
            float t=j*.444f;
            block({s*2.412f,t+.217,-.307},{.649,.437,.706},tint(stone,.74+.26*rnd()),.016);
            block({s*2.069f,t+.216,-.524},{.092,.443,.294},green,.009);
        }
        block({s*2.42f,.154,-.443},{.87,.308,.871},basalt,.019);
        block({s*2.42f,3.18f,-.413},{.932,.216,.863},cut,.024);
        bracketLamp({s*2.481f,2.559,-.659});
        for(int j=0;j<13;j++){
            float z=-1.1-j*1.1;
            float y=(-z-.51f)/15;
            block({s*3.765f,y+.129f,z},{.534,.327,1.09},tint(basalt,.72+.34*rnd()),.012);
            if(j%3==1)harbourPost({s*3.731f,y+.234f,z},false);
        }
    }
    block({0,3.412,-.367},{5.84,.233,.963},tile,.032);
    block({0,3.624,-.382},{6.09,.172,1.15},stone,.019);
    for(int j=-12;j<=12;j++){
        block({j*.223f,3.409,-.855},{.112,.112,.035},tint(gold,.85+.124*rnd()),0,(X+Y).unit(),(Y-X).unit(),Z);
    }
    archBand({0,3.741,-.53},1.877,.482,.297,stone,23);
    for(int i=0;i<=24;i++){
        float t=i*pi/24;
        rod({0,3.716,-.686},{cosf(t)*1.895f,3.716f+sinf(t)*1.895f,-.686},i%2?.025:.044,i%2?copper:gold,-1,7);
    }
    hoop({0,3.706,-.79},X,Y,.719,.047,gold,32);
}
void leafTrim(){
    // The two leaves inherit their original hinge, handedness and reveal.
    density=28;
    for(int i=0;i<8;i++)
        block({.095f+i*.191f,1.97,-.151},{.185,3.864,.095},tint(madder,.78+.238*rnd()),.007);
    for(int s:{-1,1}){
        block({.764f+s*.683f,1.967,-.22},{.137,3.832,.101},ruby,.012);
        for(int j=0;j<8;j++)rod({.764f+s*.688f,.221f+j*.482f,-.281},{.764f+s*.688f,.221f+j*.482f,-.311},.03,brass,.018,7);
    }
    for(float y:{.167f,1.041f,3.757f}){
        block({.763f,y,-.223},{1.48,.136,.104},bronze,.011);
        block({.763f,y,-.281},{1.465,.027,.024},brass);
    }
    for(float y:{.56f,3.317f}){
        block({.481f,y,-.272},{.941,.13,.11},iron,.014);
        for(int j=0;j<5;j++)rod({.124f+j*.174f,y,-.315},{.124f+j*.174f,y,-.349},.031,gold,.012,8);
    }
    V p{1.181,1.912,-.239};
    rod(p,p-Z*.102,.194,bronze,.171,36);
    rod(p-Z*.102,p-Z*.118,.165,gold,.146,36);
    rod(p-Z*.118,p-Z*.136,.117,bronze,.096,32);
    // Continuous torus, with a chased band around its outside edge.
    V center=p-Y*.172-Z*.143;
    auto ringPoint=[&](int i,int j){
        float a=i*pi/32,b=j*pi/8;
        return center+(X*cosf(a)+Y*sinf(a))*(.154f+.035f*cosf(b))+Z*.035f*sinf(b);
    };
    for(int i=0;i<64;i++)for(int j=0;j<16;j++){
        float a=(i+.5f)*pi/32,b=(j+.5f)*pi/8;
        V n=(X*cosf(a)+Y*sinf(a))*cosf(b)+Z*sinf(b);
        quad(ringPoint(i,j),ringPoint(i+1,j),ringPoint(i+1,j+1),ringPoint(i,j+1),
             j==15&&i%2?bronze:brass,n);
    }
    lights.push_back({{1,3,-2},1.02});
}
void seaward(){
    // Stop the decorative spiral on the right-hand buttress, clear of the moving red door.
    spiralSteps(102);
    V p=bearing(101.55)*6.831;
    block(p-Y*25.54,{1.778,4.16,1.517},basalt,.021);
    block(p-Y*23.89,{2.084,.257,1.79},cut,.024);
}

void southLight(){
    towerBody(102);
    density=7;
    drum(-30.22,5.078,-26.14,4.68,basalt);
    collar(-26.21,4.75,.321,stone);
    collar(-26.02,4.67,.105,copper);
}

// A mooring court. Peeling gable, abandoned net floats, cistern with a windlass,
// open timber crates and two arcaded returns. The axis stays clear for the player.
void wellhead(){
    density=21;
    for(int i=0;i<18;i++){
        float a=2*pi*(i+.5)/18;
        V n{cosf(a),0,sinf(a)},u=Y.cross(n);
        auto course=[&](float y,float r,float h,float w,Paint m){
            block(n*r+Y*y,{2*r*tanf(pi/18)-.009f,h,w},m,.014,u,Y,n);
        };
        course(.119,1.618,.238,.84,basalt);
        course(.319,1.428,.154,.62,stone);
        course(.721,1.25,.668,.353,tint(cut,.65+.32*rnd()));
        course(1.063,1.246,.111,.383,tile);
        course(1.187,1.27,.171,.536,stone);
        if(i%2)block(n*1.443+Y*.729,{.225,.225,.059},tile,.004,(u+Y).unit(),(Y-u).unit(),n);
    }
    rod(Y*.47,Y*.494,1.255,panes,-1,20);
    for(int s:{-1,1}){
        V q=X*(s*1.277);
        rod(q+Y*1.232,q+Y*3.591,.091,iron,.071,10);
        for(float y:{1.28f,2.39f,3.47f})rod(q+Y*y,q+Y*(y+.126f),.146,bronze);
        hoop(q-X*(s*.363f)+Y*3.261,X,Y,.341,.035,copper);
    }
    rod(Y*3.614-X*1.476,Y*3.614+X*1.476,.085,iron);
    rod(Y*2.477-X*1.641,Y*2.477+X*1.567,.078,umber);
    for(int j=-8;j<=8;j++)hoop(Y*2.477+X*(j*.041f),Y,Z,.142,.022,reed,16);
    rod({.31,.54,.151},{.31,2.45,.151},.022,reed);
    hoop(Y*2.477-X*1.518,Y,Z,.481,.042,bronze,32);
    for(int j=0;j<8;j++)rod(Y*2.477-X*1.52,Y*2.477-X*1.52+Y*(.47*cosf(j*pi/4))+Z*(.47*sinf(j*pi/4)),.021,iron);
    lantern(Y*3.076,0,true);lights.push_back({Y*3.061,2.67});
    for(int j=0;j<3;j++){
        V p{2.463f+j*.486f,.03f,j*.85f};
        for(int s:{-1,1})for(int k:{-1,1})
            block(p+X*(s*.54f)+Z*(k*.328f)+Y*.332,{.079,.643,.079},umber,.007);
        for(int s:{-1,1})for(int k=0;k<4;k++){
            V q=p+Y*(.121+k*.152);
            block(q+X*(s*.601f),{.056,.127,.738},tint(reed,.51+.33*rnd()),.007);
            block(q+Z*(s*.39f),{1.24,.126,.066},tint(umber,.72+.35*rnd()),.006);
        }
        for(int k=0;k<5;k++)hoop(p+Y*(.39+.071*k),X,Z,.32f-.013f*k,.035,reed,22);
    }
}
void gable(){
    density=13;
    block({0,6.77,.41},{5.94,13.62,1.058},peach);
    for(int j=0;j<3;j++){
        float y=4.51+j*3.713;
        block({0,y-.192,-.248},{6.136,.179,.615},stone,.014);
        block({0,y-.31,-.226},{6.012,.061,.43},tile);
        for(int s:{-1,1}){
            V p{s*1.353f,y+1.02f,-.155};
            block(p,{1.667,2.256,.261},cut,.023);
            block(p-Z*.156,{1.436,2.021,.098},panes);
            block(p-Y*1.12-Z*.107,{1.864,.179,.494},marble,.014);
            for(int k:{-1,1})shutter(p-Z*.28+X*(k*.362f),.703,2.011,j==1?blue:green);
            if(j==0||s<0){
                block(p-Y*.858-Z*.459,{1.317,.336,.422},terra,.031);
                flowers(p-Y*.746-Z*.478,26,.798);
            }
        }
    }
    for(int s:{-1,1})for(int i=0;i<21;i++)
        block({s*2.787f,i*.643f+.3f,-.131},{i%2?.591:.443,.63,.342},tint(cut,.762+.235*rnd()),.012);
    fanlight({0,2.316,-.286},1.15,green);
    for(int i:{-1,1}){
        shutter({i*.604f,1.146,-.346},1.19,2.271,green);
        bracketLamp({i*1.845f,2.674,-.251});
    }
    canopy({0,3.75,-.376},3.217,oxide,1.273);
}
