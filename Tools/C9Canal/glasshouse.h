// Local +Z runs from shore to sea. Match Route4.Turn (112 stations and two turns).
const Paint salt{0xd9b992,15}, verdigris{0x26616a,4}, rail{0x193741,4}, wick{0xffed9b,16},
    travertine{0xf2d6ac,15}, lapis{0x206071,5}, mosaic{0x216b76,17}, lensBlue{0x5adaef,18};
V bearing(float i){float a=i*pi/28;return X*sinf(a)+Z*cosf(a);}
void stud(V p,V n,float r,Paint m=gold){rod(p,p+n*(r*.66),r,m,r*.78,8);}
void railPin(V p,float h,Paint m){
    rod(p,p+Y*h,.038,m,.031,8);
    rod(p-Y*.044,p+Y*.108,.076,rail,.059,8);
    for(float y:{.127f,h-.104f})rod(p+Y*(y-.022),p+Y*y,.052,brass,.049,8);
    rod(p+Y*(h-.083),p+Y*h,.043,bronze,.062,8);
}
void spiralSteps(int count){
    density=18;
    for(int k=0;k<count;k++){
        float rise=26/112.f;
        auto q=[&](float t,float r,float y){return bearing(k+t)*r+Y*(y-k*rise);};
        auto strip=[&](float a,float b,float r,float R,float y,Paint m){
            quad(q(a,r,y),q(a,R,y),q(b,R,y),q(b,r,y),m,Y);
        };
        auto wall=[&](float t,float r,float R,float y,float h,Paint m){
            V u=bearing(k+t);
            quad(q(t,r,y),q(t,R,y),q(t,R,h),q(t,r,h),m,Y.cross(u));
        };
        // Wedge-shaped pavers. The narrow brass anti-slip band follows the actual edge.
        strip(.0,1,5.826,7.874,-.144,slate);
        for(int j=0;j<3;j++){
            float r=5.831+.68*j;
            strip(.004,.996,r,r+.675,-.104,tint(salt,.785+.22*rnd()));
            wall(.998,r,r+.675,-.397,-.105,tint(stone,.77+.152*rnd()));
        }
        strip(.932,.987,5.83,7.87,-.099,bronze);
        strip(.896,.907,5.83,7.87,-.1,slate);
        for(int s:{-1,1}){
            float r=6.85+s*1.023f;
            strip(.006,.988,r-.178*s,r,-.097,lapis);
            strip(.006,.988,r-.18*s,r-.209*s,-.093,brass);
            V n=bearing(k+.5),u=Y.cross(n);
            V p=q(.5,r-.091*s,-.092);
            block(p,{.074,.012,.074},marble,0,(n+u).unit(),Y,(n-u).unit());
            quad(q(0,r,-.411),q(1,r,-.411),q(1,r,-.099),q(0,r,-.099),stone,n*s);
            quad(q(0,r+.01*s,-.348),q(1,r+.01*s,-.348),q(1,r+.01*s,-.29),q(0,r+.01*s,-.29),verdigris,n*s);
            if(s==1&&(k<3||k>108||abs(k-56)<3))continue;
            r=6.85+s*.934;
            auto point=[&](float f,float y){return q(f,r,y-rise*f);};
            railPin(point(.5,-.082),.957,verdigris);
            for(float h:{.238f,.719f,.854f}){
                rod(point(-.018,h),point(1.018,h),h>.8?.057:.019,h>.8?verdigris:bronze,-1,8);
            }
            rod(point(-.01,.909),point(1.01,.909),.018,brass,-1,7);
            if(k%3==1)hoop(point(0,.47),u,Y,.173,.019,bronze,14);
            else rod(point(0,.24),point(0,.718),.017,verdigris,-1,7);
            if(s==-1&&k%8==4){
                V base=point(.5,.89);
                V lamp=base-n*.251+Y*.642;
                rod(base,base+Y*.443,.036,rail);
                rod(base+Y*.443,lamp-Y*.267,.042,bronze);
                lantern(lamp,0,true);
                rod(lamp+Y*.267,lamp+Y*.54,.036,verdigris,.013);
                lights.push_back({lamp+n*.185,.784});
            }
        }
        quad(q(0,5.826,-.409),q(1,5.826,-.409),q(1,7.874,-.409),q(0,7.874,-.409),stone,Y*(-1));
    }
    // The outside rail opens at the foot, red door and crown.
    for(int j:{3,54,59,109}){
        if(j>count)continue;
        V p=bearing(j)*7.784-Y*(j*26/112.f);
        rod(p-Y*.16,p+Y*.94,.059,verdigris);
        rod(p+Y*.94,p+Y*1.06,.088,gold,.026);
    }
    for(int j:{56,112}){
        if(j>count)continue;
        float y=-26.f*j/112;
        for(int i=0;i<6;i++){
            V p{0,y-.13f,7.877f+(i+.5f)*.406f};
            block(p,{2.416,.258,.403},tint(salt,.81+.17*rnd()),.011);
            block(p+Y*.134,{2.417,.018,.031},bronze);
        }
    }
}
void spiral(){spiralSteps(112);}
void compass(V p,float r,bool lit){
    rod(p+Z*.053,p,r,rail,-1,40);
    hoop(p,X,Y,r,.017,brass,40);
    hoop(p-Z*.007,X,Y,r*.757,.009,bronze,32);
    for(int j=0;j<16;j++){
        float a=j*pi/8;
        V n=X*cosf(a)+Y*sinf(a),x=Y.cross(Z)*(-sinf(a))+Y*cosf(a);
        V v=p-Z*.018+n*(r*.194),tip=p-Z*.018+n*(r*(j%2?.646:.888));
        V m=p-Z*.034+n*(r*.418);
        quad(v,m+x*(r*.071),tip,m,brass,Z*(-1));
        quad(v,m,tip,m-x*(r*.071),j%2?patina:stone,Z*(-1));
    }
    rod(p-Z*.045,p-Z*.013,r*.155,lit?glow:oxide,r*.242,16);
}
void galleryArch(V p,bool red,bool marine){
    for(int s:{-1,1}){
        V q=p+X*(1.24*s);
        for(int j=0;j<8;j++){
            block(q+Y*(.126+j*.252),{.276,.247,.39},tint(red?oxide:travertine,.8+.205*rnd()),.009);
        }
        for(int j:{-1,1}){
            V shaft=q+Z*(.203*j);
            rod(shaft+Y*.29,shaft+Y*1.831,.07,red?bronze:stone,-1,10);
            for(float y:{.291f,1.762f})rod(shaft+Y*y,shaft+Y*(y+.067),.094,brass,.083);
        }
        for(float y:{.074f,.179f,1.833f,1.941f,2.022f})
            block(q+Y*y,{.39,.087,.53},y<.1||y>2?slate:y<1.9?patina:bronze,.009);
        block(q+Y*1.888,{.311,.234,.446},ruby,.01);
    }
    for(int i=0;i<25;i++){
        float a=(i+.5f)*pi/25;
        V n=X*cosf(a)+Y*sinf(a),x=Z.cross(n),o=p+Y*2.02;
        block(o+n*1.246,{.156,.259,.412},tint(red?oxide:travertine,.78+.226*rnd()),.008,x,n,Z);
        block(o+n*1.388,{.177,.053,.438},red?rail:patina,.005,x,n,Z);
        block(o+n*1.425,{.18,.024,.45},brass,.004,x,n,Z);
        block(o+n*1.105,{.14,.043,.447},bronze,.004,x,n,Z);
        if(i%3==0){
            for(int side:{-1,1})stud(o+n*1.24+Z*(side*.206),Z*side,.039);
        }
    }
    V cap=p+Y*3.294;
    block(cap,{.347,.436,.514},red?ruby:cut,.024);
    compass(cap-Z*.278,.143,false);
    V lamp=p+Y*2.686;
    lantern(lamp,0,true);
    lights.push_back({lamp,marine?.921f:1.23f});
}
void sunDoor(V o,bool sea){
    Paint m=sea?teal:ruby;
    auto panel=[&](float x,float y,float z,float w,float h,float d,Paint paint,float b=.006f){
        block(o+V{x,y,z},{w,h,d},paint,b);
    };
    panel(0,1.406,.05,2.26,2.828,.121,ink);
    for(int i=-5;i<=5;i++){
        panel(i*.182,1.402,-.039,.179,2.75,.067,tint(m,.77+.27*rnd()),.005);
        for(float y:{.319f,2.444f})stud(o+V{i*.182f,y,-.142f},Z*(-1),.017);
    }
    for(int s:{-1,1}){
        panel(s*1.129,1.401,0,.262,2.81,.32,rail,.022);
        panel(s*1.038,1.431,-.169,.043,2.644,.052,brass);
        panel(s*.941,1.363,-.089,.104,2.73,.062,m);
        for(float h:{.128f,.226f,2.48f,2.71f})panel(s*1.133,h,0,.314,.067,.358,bronze);
        for(float h:{.545f,2.152f}){
            panel(s*.786,h,-.127,.437,.084,.052,black);
            stud(o+V{s*.61f,h,-.151f},Z*(-1),.028);
        }
    }
    for(float y:{.13f,.319f,2.444f,2.63f})panel(0,y,-.093,2,.112,.095,y<.16?patina:bronze,.011);
    for(int i=-8;i<=8;i++){
        V q=o+X*(i*.111)+Y*.79-Z*.078;
        block(q,{.066,.066,.022},i%2?gold:patina,.003,(X+Y).unit(),(Y-X).unit(),Z);
    }
    panel(0,2.799,.0,2.683,.171,.383,patina);
    panel(0,2.891,.0,2.786,.064,.421,brass);
    compass(o+Y*1.638-Z*.142,.492,true);
    V handle=o+V{.642,1.122,-.098};
    block(handle,{.123,.334,.067},black,.018);
    stud(handle-Z*.056,Z*(-1),.078,brass);
    hoop(handle-Y*.109-Z*.117,X,Y,.126,.023,brass,32);
    panel(0,.036,-.193,2.19,.071,.386,stone);
    lights.push_back({o+Y*2.234-Z*.786,.365});
}
void crossing(bool sea){
    density=29;
    float f=sea?7.12f:5.72f,h=sea?-2.4f:2.4f,len=sea?3.8f:2.29f;
    V end=Z*f+Y*h;
    auto step=[&](V p,float l,int j){
        block(p-Y*.224,{2.58,.357,l+.003f},stone,.011);
        for(int i=-1;i<=1;i++){
            block(p+X*(.739*i)-Y*.052,{.732,.101,l-.004f},tint(salt,.77+.21*rnd()),.009);
        }
        for(int s:{-1,1}){
            block(p+X*(1.205*s)-Y*.041,{.188,.088,l-.004f},lapis,.006);
            stud(p+X*(1.146*s)+Y*.004,Y,.019);
        }
        float sign=sea?1:-1;
        block(p+Z*(sign*(l*.5f-.042f)),{2.572,.015,.042},brass,.004);
        block(p+Z*(sign*(l*.5f-.09f)),{2.148,.013,.017},slate,.003);
        if(j%4==0){
            V a=p+X*.19+Y*.011;
            block(a,{.102,.011,.102},mosaic,.002,(X+Z).unit(),Y,(Z-X).unit());
        }
    };
    for(int i=0;i<16;i++)step(end*((i+.5f)/16),f/16,i);
    for(int i=0;i<6;i++)step(end+Z*((i+.5f)*len/6),len/6,i);
    V dir=end.unit(),nn=dir.cross(X);
    for(int s:{-1,1}){
        V q=X*(s*1.206f);
        for(int j=0;j<=16;j++){
            V p=q+end*(j/16.f);
            if(j%2==0){
                railPin(p,1,patina);
                rod(p-Y*.278,p+Y*.144,.077,bronze,.065,8);
                rod(p+Y*.978,p+Y*1.102,.073,brass,.059,10);
            }else{
                hoop(p+Y*.532,dir,nn,.222,.019,bronze,20);
                hoop(p+Y*.532,dir,nn,.138,.013,patina,16);
                rod(p+Y*.218,p+Y*.852,.015,bronze);
            }
        }
        for(float y:{-.354f,-.22f,.194f,.802f,.988f,1.062f})
            block(q+Y*y+end*.5,{y<0?.25f:.106f,y<0?.131f:.068f,end.len()+.112f},y<-.24||y>.9&&y<1?rail:bronze,.013,X,nn,dir);
        for(int i=0;i<5;i++){
            V p=q+end+Z*(len*(i+.5f)/5);
            block(p+Y*.458,{.172,.937,len/5-.005f},i%2?patina:verdigris,.012);
            block(p+Y*.96,{.217,.089,len/5-.003f},stone,.012);
            block(p+Y*.892,{.195,.036,len/5-.003f},brass);
            V a=p+Y*.597-X*(s*.092);
            block(a,{.024,.194,.194},gold,.003,X,(Y+Z).unit(),(Z-Y).unit());
            stud(a-X*(s*.02),X*(-s),.052,patina);
        }
    }
    for(float u:{.19f,.77f})galleryArch(end*u,false,sea);
    if(sea){
        galleryArch(Z*(-3.50),true,true);
        // Face the player returning from the lens.
        int at=faces.size();
        sunDoor({},true);
        for(size_t j=at;j<faces.size();j++){
            auto &b=faces[j];for(auto &p:b.q)p={-p.x,p.y,-p.z-3.52f};
            b.n={-b.n.x,b.n.y,-b.n.z};
        }
        lights.back().pos={0,2.234f,-2.734f};
        for(int j=0;j<8;j++)step(Z*(-.23-.46*j),.46,j);
        V post=end+Z*3.098;
        block(post+Y*2.404,{1.089,.644,.099},rail,.019);
        for(int s:{-1,1}){
            block(post+Y*(2.405+s*.318),{1.18,.066,.227},bronze,.009);
            block(post+X*(s*.52)+Y*2.407,{.058,.627,.196},gold,.008);
            rod(post+X*(s*.443)+Y*.076,post+X*(s*.443)+Y*2.112,.047,patina);
        }
        for(int s:{-1,1})lights.push_back({post+Y*1.418+X*(s*.604)-Z*.582,.21});
    }else{
        galleryArch(Z*(-.78),true,false);
        sunDoor(end+Z*(len-.179),false);
    }
}
void flood(){crossing(false);}
void seaCrust();
void ebb(){crossing(true);seaCrust();}
// The six indicator meshes remain under control of Tideglass.Paint.
void optic(bool offshore){
    density=53;
    float scale=offshore?1:.873;
    auto facet=[&](float a,float h){return V{cosf(a),sinf(a),h};};
    auto ring=[&](float r,float z,float r2,float z2,Paint m){
        for(int i=0;i<64;i++){
            V a=facet(pi*i/32,0),b=facet(pi*(i+1)/32,0);
            V n=(a+b)*(z2-z)-Z*(2*(r2-r));
            quad((a*r+Z*z)*scale,(b*r+Z*z)*scale,(b*r2+Z*z2)*scale,(a*r2+Z*z2)*scale,m,n);
        }
    };
    ring(.596,-.132,.655,-.076,gold);
    ring(.655,-.076,.655,.124,rail);
    ring(.655,.124,.58,.176,bronze);
    ring(.025,.19,.61,.153,patina);
    ring(.548,-.095,.607,-.132,verdigris);
    for(int i=0;i<9;i++){
        float r=.097+i*.051,h=-.222+r*r*.382;
        ring(r,h-.042,r+.046,h,offshore?lensBlue:wick);
        ring(r+.046,h,r+.051,h-.038,blueglass);
    }
    for(int i=0;i<36;i++){
        float a=i*pi/18;
        V v=facet(a,0),p=v*(.633*scale);
        rod(p-Z*.103,p-Z*.067,.014,brass,-1,6);
        if(i%3==0)block(p,{.095,.062,.238},bronze,.012,v,Z.cross(v),Z);
        if(i%9==0)stud(v*(.608*scale)-Z*.132,Z*(-1),.034,brass);
    }
    hoop(Z*(-.133)*scale,X,Y,.577*scale,.018,brass,48);
    rod(Z*(-.298)*scale,Z*.179,.085,glow,.114,32);
    for(int s:{-1,1}){
        V q=X*(s*.709*scale);
        rod(q*1.07,q*.854,.081,gold,-1,12);
        rod(q,q-Y*.669,.044,patina,-1,10);
        rod(q-Y*.659,Y*(-.916),.051,bronze);
    }
    float h=offshore?1.37f:2.28f;
    rod(Y*(-.744),Y*(-h),.138,verdigris,.16,20);
    for(float y:{.798f,.894f,h-.15f,h-.041f})rod(Y*(-y),Y*(-y-.05),.212,gold,.218,20);
    lights.push_back({Z*(-.47),.114});
}
void lampSea(){optic(true);}
void lampShore(){optic(false);}
void signal(bool centre){
    density=12;
    drum(-.69,1.52,.328,2.44,oxide,28);
    drum(.328,2.44,.859,2.47,centre?oxide:patina,28);
    band(.863,.348,2.48,slate,28);
    for(float y:{.426f,.779f})hoop(Y*y,X,Z,2.451,.069,stone,28);
    rod(Y*.818,Y*1.673,1.146,bronze,.694,16);
    for(int i=0;i<8;i++){
        V n=rayAt(i*pi/4);
        rod(n*1.55+Y*.81,n*.532+Y*3.996,.068,patina);
        rod(n*2.367+Y*.812,n*2.367+Y*1.623,.042,bronze);
    }
    hoop(Y*1.584,X,Z,2.367,.052,bronze);
    rod(Y*1.55,Y*4.716,.521,centre?oxide:patina,.397,16);
    for(int i=0;i<4;i++)rod(Y*(1.772+.78*i),Y*(2.104+.78*i),.542-.024*i,stone,-1,16);
    rod(Y*4.57,Y*4.824,1.12,bronze,-1,16);
    rod(Y*4.826,Y*6.371,.841,centre?glow:lensBlue,-1,16);
    for(int j=0;j<8;j++){
        V v=rayAt(pi*j/4)*.858;
        rod(v+Y*4.77,v+Y*6.49,.051,rail);
    }
    rod(Y*6.369,Y*6.99,1.095,rail,.135,16);
    rod(Y*6.982,Y*7.61,.1,brass,.036);
    lights.push_back({Y*5.375,.929});
}
void middleMark(){signal(true);}
void outerMark(){signal(false);}

// Peripheral details on the old quay. Keep the rope path and clock face clear.
void windlass(){
    density=17;
    for(int s:{-1,1}){
        V p{4.22f*s,17.5f,-4.55f};
        V wall=p+Z*4.6;
        block(wall,{.477,2.18,.411},patina,.031);
        block(wall-Z*2.327,{.316,.347,5.084},umber,.038);
        rod(wall-Y*1.38-Z*.1,p+Z*.72-Y*.16,.132,bronze,.113,8);
        for(int i=0;i<5;i++)block(p+Z*(.21+i*1.013),{.375,.389,.139},i%2?bronze:black,.013);
        for(int j:{-1,1}){
            V q=p+X*(j*.22);
            rod(q,q-Y*.32,.077,rail);
            hoop(q-Y*.178,Y,Z,.313,.044,bronze,22);
            rod(q-X*.069-Y*.177,q+X*.069-Y*.177,.092,brass);
        }
        rod(p-X*.17-Y*.179,p+X*.17-Y*.179,.206,black);
        rod(wall+Y*.86-Z*.25,p+Y*.099,.042,iron);
        V lamp=p+Z*2.62-Y*.611;
        lantern(lamp,0,true);lights.push_back({lamp,1.047});
        // Copper gutters and ornamental scuppers at the two outside corners.
        V e{7.916f*s,0,-.43};
        rod(e,e+Y*19.21,.104,patina);
        for(int j=1;j<13;j++)rod(e+Y*(1.48*j),e+Y*(1.48*j+.103),.146,bronze);
    }
    for(int j=-6;j<=6;j++){
        V p{1.186f*j,19.26,-.309};
        block(p,{1.172,.183,.368},tint(stone,.77+.179*rnd()),.022);
        block(p-Y*.222,{.215,.32,.32},bronze,.027);
    }
}
void seaCrust(){
    density=19;
    for(int j=0;j<85;j++){
        float x=(j%2?1:-1)*(1.135+.147*rnd()),z=7.4+3.61*rnd();
        for(int k=0;k<4;k++){
            V q{x+.103f*(rnd()-.5f),-2.39f+.055f*rnd(),z+.105f*rnd()};
            V axis=V{rnd()-.5f,.79f,rnd()-.5f}.unit();
            float r=.015f+.029f*rnd();
            rod(q,q+axis*r*1.31,r,tint(cut,.574+.414*rnd()),r*.67,6);
            rod(q+axis*r*1.31,q+axis*r*1.36,r*.46,ink,r*.42,6);
        }
    }
}
void crown(bool dome){
    density=8;
    block(Y*(-.658),{3.72,2.618,3.754},tint(cut,dome?.92:.79),.04);
    for(int j=0;j<4;j++){
        V n=rayAt(j*pi*.5),x=Y.cross(n);
        for(int k=-1;k<=1;k++){
            V p=n*1.89+x*(1.03*k);
            block(p,{.78,1.24,.073},ink,.016,x,Y,n);
            block(p+n*.048,{.493,1.031,.041},dome?lampglass:patina,.016,x,Y,n);
            for(int i=-2;i<=2;i++)block(p+n*.103+Y*(i*.18),{.649,.064,.09},patina,.0,x,Y,n);
        }
        block(n*1.959-Y*.671,{3.902,.104,.27},marble,.015,x,Y,n);
    }
    block(Y*.655,{4.23,.136,4.23},patina,.014);
    block(Y*.782,{4.035,.142,4.035},marble,.023);
    if(dome){
        drum(.82,1.939,1.132,1.847,bronze,24);
        for(int j=0;j<6;j++){
            float a=j*pi/12,b=(j+1)*pi/12;
            drum(1.13+1.792*sinf(a),1.891*cosf(a),1.13+1.792*sinf(b),max(.02f,1.891f*cosf(b)),verdigris,24);
            for(int i=0;i<8;i++){
                V v=rayAt(pi*i/4)*1.906;
                rod(v*cosf(a)+Y*(1.13+1.792*sinf(a)),v*cosf(b)+Y*(1.13+1.792*sinf(b)),.044,bronze,-1,5);
            }
        }
        rod(Y*2.94,Y*3.848,.13,brass,.037);
    }else{
        for(int j=0;j<4;j++){
            V n=rayAt(j*pi*.5),x=Y.cross(n);
            quad(n*2.267+Y*.818-x*2.267,n*2.267+Y*.818+x*2.267,Y*2.313+x*.143,Y*2.313-x*.143,oxide,n+Y);
            rod(n*2.267+Y*.818-x*2.267,Y*2.331,.086,stone);
        }
    }
    lights.push_back({Y*2,.29});
}
void belvedere(){crown(true);}
void loggia(){crown(false);}
void matchRing(){
    density=3;
    for(float r:{7.8f,8.56f,9.39f})hoop({},X,Y,r,r==8.56f?.186:.063,r==8.56f?glow:brass,72);
    for(int i=0;i<32;i++){
        float a=pi*i/16;
        V n=X*cosf(a)+Y*sinf(a);
        rod(n*8.789,n*(i%4==0?10.107:9.247),.118,i%4==0?glow:bronze,-1,6);
    }
    lights.push_back({Z*4,.65});
}
