// Sides of the drum, top gallery and bevelled copper head of the shore light.
// Coordinates are relative to the original crown (240,36,70); +Y points up.
const Paint oxide{0xb64530,STONE},ruby{0xa73221,WOOD},lampglass{0xffae4c,14},
    bronze{0xa67944,METAL},black{0x26303a,METAL},patina{0x226168,METAL},blueglass{0x356277,GLAZE};
V rayAt(float a){return X*cosf(a)+Z*sinf(a);}
void drum(float y,float r,float top,float r2,Paint m,int n=56){
    for(int j=0;j<n;j++){
        V u=rayAt(2*pi*j/n),v=rayAt(2*pi*(j+1)/n);
        quad(u*r+Y*y,v*r+Y*y,v*r2+Y*top,u*r2+Y*top,m,u+v);
    }
}
void band(float y,float r,float R,Paint m,int n=56){
    for(int j=0;j<n;j++){
        V a=rayAt(2*pi*j/n),b=rayAt(2*pi*(j+1)/n);
        quad(Y*y+a*r,Y*y+a*R,Y*y+b*R,Y*y+b*r,m,Y);
    }
}
void collar(float y,float r,float height,Paint m){
    drum(y,r-.12,y+.04,r,m);drum(y+.04,r,y+height,r,m);
    band(y+height,r-.22,r,m);
}
void towerBody(int count){
    density=12;
    for(int j=0;j<26;j++){
        float y=j-26,r=4.54-j*.042;
        Paint mat=(j+3)%8<3?oxide:cut;
        drum(y,r,y+1,r-.042,tint(mat,.923+.076*rnd()));
        if(j%4!=1||j==25)continue;
        collar(y-.09,r+.133,.163,stone);
        for(int k=0;k<6;k++){
            V n=rayAt(k*pi/3+.51),x=Y.cross(n),p=n*(r-.016)+Y*(y+1.674);
            auto piece=[&](float a,float b,float c,float w,float h,float d,Paint m,float edge=0.f){
                block(p+x*a+Y*b+n*c,{w,h,d},m,edge,x,Y,n);
            };
            piece(0,0,0,.91,1.48,.155,black,.016);
            piece(0,0,.091,.582,1.26,.063,lampglass);
            for(int s:{-1,1}){
                piece(s*.43,0,.092,.14,1.486,.212,stone,.014);
                piece(s*.303,.006,.14,.062,1.327,.068,patina);
            }
            for(int i=-2;i<=2;i++)piece(0,.2*i,.141,.624,.031,.088,black);
            piece(0,-.747,.06,1.16,.156,.445,cut,.024);
            piece(0,-.868,.057,.94,.102,.292,patina,.01);
            for(int i=0;i<11;i++){
                float a=pi*(i+.5f)/11;
                V radial=x*cosf(a)+Y*sinf(a),tangent=Y*cosf(a)-x*sinf(a);
                block(p+Y*.667+n*.077+radial*.409,{.228,.114,.233},i==5?bronze:cut,.006,radial,tangent,n);
            }
            piece(0,.692,.11,.684,.129,.109,bronze);
        }
    }
    density=20;
    drum(-.66,3.53,-.334,4.32,stone);collar(-.36,4.37,.139,patina);
    drum(-.232,4.29,-.016,4.43,oxide);band(-.016,.015,4.43,bed);
    for(int j=0;j<56;j++){
        V a=rayAt(2*pi*j/56+.0015),b=rayAt(2*pi*(j+1)/56-.0015);
        for(int i=0;i<3;i++){
            float u=2.55+.624*i;
            quad(a*u,b*u,b*(u+.617),a*(u+.617),tint(i==2?stone:Paint{0xc4aa91,ROAD},.8+.2*rnd()),Y);
        }
    }
    band(.005,4.273,4.31,bronze);
    drum(0,2.53,2.17,2.53,black);
    for(int j=0;j<24;j++){
        V n=rayAt(j*pi/12),x=Y.cross(n),p=n*2.554;
        block(p+Y*1.15,{.54,1.712,.092},j%4==2?lampglass:blueglass,.019,x,Y,n);
        for(int k:{-1,1})block(p+x*(k*.272)+Y*1.105+n*.079,{.036,1.87,.148},bronze,.004,x,Y,n);
        for(float y:{.29f,1.643f,1.96f})block(p+Y*y+n*.049,{.596,.065,.134},black,.005,x,Y,n);
        V col=p+x*.337+n*.058;
        rod(col,col+Y*2.21,.062,patina,-1,8);
        for(float y:{.173f,.346f,1.918f})rod(col+Y*y,col+Y*(y+.087),.101,brass,.082);
        if(j%4==2)lights.push_back({p+Y*1.22+n*.29,.264});
    }
    collar(.026,2.806,.174,patina);collar(.179,2.712,.099,gold);
    collar(2.032,2.884,.18,black);collar(2.208,2.972,.108,bronze);
    drum(2.311,2.958,2.643,2.46,oxide);band(2.64,0,2.467,patina);
    for(int i=0;i<9;i++){
        float a=pi*i/18,b=pi*(i+1)/18;
        auto h=[](float a){return 2.63f+1.71f*sinf(a);};
        drum(h(a),2.43*cosf(a),h(b),max(.01f,2.43f*cosf(b)),patina);
        for(int k=0;k<16;k++){
            V n=rayAt(k*pi/8);
            rod(n*(2.445*cosf(a))+Y*h(a),n*(2.445*cosf(b))+Y*h(b),.032,bronze,-1,5);
        }
    }
    rod(Y*4.25,Y*4.58,.243,gold,.175);
    rod(Y*4.54,Y*5.9,.061,black,.037);
    rod(Y*5.4-X*.716,Y*5.4+X*.735,.043,gold);
    block(Y*5.4-X*.49,{.397,.34,.048},oxide,.008);
    // Match the existing tread and rail centres; stay outside the 2 m envelope.
    density=6;
    for(int i=0;i<count;i+=4){
        float a=atan2f(-202,-335)-4*pi*i/112;
        V n=rayAt(a),x=Y.cross(n);
        float y=-26.f*i/112;
        float r=3.51f-.042f*y;
        V p=n*r+Y*y;
        block(p+n*.245-Y*1.16,{.291,2.33,.428},stone,.016,x,Y,n);
        rod(p-Y*2.42,n*7.68+Y*(y-.465),.129,patina,.108,7);
        rod(p-Y*2.03,n*6.06+Y*(y-.534),.064,bronze,-1,6);
        V q=n*7.81+Y*(y-.4);
        block(q,{.328,.39,.289},patina,.021,x,Y,n);
        block(q+n*.144,{.211,.225,.06},gold,.01,x,Y,n);
    }
}

void pharos(){towerBody(112);}
// Fourth turn. +Z looks back along the suspended stream.
void wheel(V p,float r,Paint m){
    hoop(p,X,Y,r,.026,m,40);hoop(p,X,Y,r-.049,.012,brass,40);
    rod(p-Z*.092,p+Z*.078,.075,black);
    rod(p-Z*.102,p-Z*.09,.053,brass,-1,8);
    for(int j=0;j<12;j++){
        float a=j*pi/6;
        V n=X*cosf(a)+Y*sinf(a);
        rod(p+n*.054,p+n*(r-.017),j%3?.012:.023,m,-1,6);
        rod(p+n*r-Z*.029,p+n*r-Z*.02,.017,gold,-1,6);
    }
}
void sluice(){
    density=55;
    for(float side:{-1.f,1.f}){
        V p=X*(1.24*side);
        auto rung=[&](float y,float w,float h,float d,Paint m,float b=.01f){
            block(p+Y*y,{w,h,d},m,b);
        };
        rung(1.5,.249,3,.265,ruby,.023);
        rung(.15,.404,.32,.48,slate,.032);
        rung(.332,.377,.07,.392,bronze);
        rung(.51,.322,.302,.354,patina);
        for(float y:{.405f,.636f,.708f,2.338f,2.436f,2.8f})rung(y,.339,.035,.354,gold);
        rung(2.615,.308,.35,.328,oxide);
        rung(2.819,.473,.091,.437,black);
        for(int i:{-1,1}){
            block(p+X*(i*.097)+Y*1.524-Z*.139,{.022,1.645,.029},bronze,.005);
            block(p+X*(i*.127)+Y*1.524,{.013,1.636,.102},oxide,.004);
        }
        for(int i=0;i<9;i++){
            float y=.816+i*.176;
            V q=p+Y*y-Z*.132;
            block(q,{.062,.062,.021},i%2?gold:patina,.003,(X+Y).unit(),(Y-X).unit(),Z);
        }
        V hook=p+Y*2.827-Z*.619;
        block(hook+Z*.284,{.104,.103,.795},black,.01);
        rod(p+Y*2.398-Z*.125,hook+Z*.103,.028,bronze);
        hoop(p+Y*2.7-Z*.275,Y,Z,.104,.014,gold,16);
        lantern(hook-Y*.51,0,true);
        lights.push_back({hook-Y*.52,1.055});
        rung(3.206,.371,.163,.372,stone);
        rod(p+Y*3.28,p+Y*3.391,.203,patina,.087);
        rod(p+Y*3.377,p+Y*3.563,.078,gold,.008);
    }
    block(Y*3,{3.168,.316,.31},ruby,.026);
    for(float y:{2.869f,3.131f})block(Y*y,{3.22,.042,.382},bronze,.009);
    block(Y*3.166,{3.36,.081,.445},patina,.012);
    for(int i=-11;i<=11;i++){
        V q=X*(i*.114)+Y*3-Z*.164;
        block(q,{.079,.079,.023},i%4?bronze:brass,.004,(X+Y).unit(),(Y-X).unit(),Z);
    }
    rod(Y*3-Z*.182,Y*3-Z*.243,.273,black,-1,48);
    wheel(Y*3-Z*.254,.248,brass);
    rod(Y*3-Z*.364,Y*3-Z*.353,.049,glow,-1,16);
    // Left winch and vertical runners span both endpoints of the lifting mass.
    V q{-1.49f,2.98f,-.41f};
    rod(q+Z*.471,q-Z*.075,.174,bronze,-1,24);
    wheel(q-Z*.047,.289,patina);
    for(float x:{-1.737f,-1.25f}){
        block({x,1.43,-.4},{.043,2.89,.087},black,.007);
        rod({x,0,-.403},{x,.197,-.403},.082,gold,.051);
    }
    block({-1.49,.048,-.4},{.69,.119,.593},stone,.012);

    V from{.92,.16,.1},D=V{0,4,2.88}.unit(),N=D.cross(X);
    auto track=[&](float x,float y,float z,float w,float h,float l,Paint m,float b=.004f){
        block(from+X*x+N*y+D*z,{w,h,l},m,b,X,N,D);
    };
    track(0,-.168,2.46,.80,.104,4.98,wet);
    track(0,-.095,2.46,.734,.061,4.98,{0x31818b,13});
    for(float s:{-1.f,1.f}){
        track(s*.404,-.112,2.46,.093,.235,4.96,patina,.012);
        for(int j=0;j<18;j++){
            float z=.137+j*.274;
            track(s*.397,.006,z,.068,.043,.271,j%3?seaTile:bronze);
            if(j%3==0){
                track(s*.428,-.109,z,.113,.272,.057,gold);
                track(0,-.236,z,.949,.048,.062,bronze);
            }
        }
        track(s*.438,.019,2.46,.019,.033,4.96,brass);
    }
}
void bob(){
    lights.push_back({{.24,1.37,.28},.46});
    density=90;
    for(int i=0;i<7;i++){
        float y=(i-3)*.106;
        rod(Y*(y-.051),Y*(y+.051),i%3?.225:.245,i%3?bronze:patina,-1,16);
        hoop(Y*(y-.036),X,Z,.226,.013,gold,16);
    }
    rod(Y*.368,Y*.411,.192,gold,.106,16);
    hoop(Y*.456,X,Y,.069,.019,black);
    for(int i=0;i<8;i++){
        V n=rayAt(pi*i/4);
        rod(n*.18-Y*.364,n*.18+Y*.368,.024,brass,-1,6);
        rod(n*.203,n*.26,.043,brass,-1,8);
    }
}
void beacon(){
    lights.push_back({{.31,1.34,.16},.117});
    density=36;
    V c=X*(-.512);
    for(float r:{.824f,.884f,1.047f})hoop(c,Z,Y,r,.012,r>.88&&r<.9?glow:brass,80);
    for(int i=0;i<48;i++){
        float a=pi*i/24;
        V n=Y*cosf(a)+Z*sinf(a);
        rod(c+n*.913,c+n*(i%4==0?1.088:.982),i%4?.008:.016,i%4?brass:glow,-1,6);
    }
    for(int i:{-1,1}){
        rod(c+Z*(i*.211)-Y*.399,c+Z*(i*.125)+Y*.211,.016,glow);
        rod(c+Z*(i*.176)+Y*.208,c+Z*(i*.176)+Y*.397,.017,glow);
        rod(c+Z*(i*.197)+Y*.4,c+Y*.526,.019,glow);
        rod(c+Z*(i*.286)+Y*.317,c+Z*(i*.673)+Y*.424,.013,glow,.002);
    }
    for(float y:{-.412f,-.194f,.014f,.202f,.401f})block(c+Y*y,{.023,.022,.467f-.19f*y},glow);
    rod(c+Y*.308,c+Y*.376,.067,glow);
}

// Low flower boxes on the outside of the second bend, clear of the latch.
void garden(){
    lights.push_back({{1.59,2.35,.776},.628});
    density=38;
    for(int i=0;i<4;i++){
        V x=i<2?X:Z,z=x.cross(Y);
        V p=(i<2?Z:X)*1.746+x*(i%2?.778:-.642);
        auto plank=[&](float y,float w,float h,float d,Paint m){
            block(p+Y*y,{w,h,d},m,.012,x,Y,z);
        };
        plank(.712,1.347,.194,.368,terra);
        plank(.805,1.358,.069,.381,seaTile);
        plank(.846,1.393,.046,.414,cut);
        plank(.873,1.34,.013,.319,dark);
        for(float s:{-.45f,0.f,.45f}){
            V foot=p+x*s;
            block(foot+Y*.619,{.056,.066,.534},black,.007,x,Y,z);
            rod(foot-Y*.025,foot+Y*.589,.026,bronze);
            flowers(foot+Y*.86,23,(i==2?.129:.267)+.173*rnd());
        }
        for(int j=0;j<9;j++){
            V v=p+x*(1.27*(rnd()-.5))+Y*.922+(i<2?Z:X)*(-.206);
            for(int k=0;k<5+j%5;k++){
                V n=v-Y*.049+x*((rnd()-.52)*.082)-(i<2?Z:X)*.011;
                rod(v,n,.006,leaf,-1,4);
                V a=x*((k%2?.085:-.085)),b=(i<2?Z:X)*(-.026);
                quad(v,n+a*.72,n+a-Y*.044,v+a*.694+b,tint(leaf,.7+.43*rnd()),b);
                v=n;
            }
        }
    }
}
// Stone apron wrapping the first tread; deck coordinates follow Route4.Axis.
void chart(){
    lights.push_back({{-2.35,1.38,-1.37},.37});
    density=34;
    V z=V{-335,0,-202}.unit(),x=Y.cross(z),c=z*4.48;
    for(int i=-4;i<=4;i++){
        float u=i*.457;
        float from=sqrtf(4.44*4.44-u*u);
        for(int j=0;j<4;j++){
            float w=(6.44-from)/4;
            V q=x*u+z*(from+w*(j+.5f));
            block(q,{.453,.032,w-.006f},tint(stone,.73+.27*rnd()),.005,x,Y,z);
        }
        block(x*u+z*6.413+Y*.017,{.452,.014,.047},gold,.003,x,Y,z);
    }
    for(int i:{-1,1}){
        V p=c+x*(i*2)+z*1.7;
        block(p+Y*.485,{.271,1.01,.271},cut,.024,x,Y,z);
        for(float y:{.095f,.18f,.861f,1.002f})block(p+Y*y,{.353,.072,.353},y>.9?marble:patina,.011,x,Y,z);
        rod(p+Y*1.032,p+Y*1.098,.146,bronze,.08,12);
        rod(p+Y*1.088,p+Y*1.249,.081,brass,.008,12);
        V q=c+x*(i*1.67);
        block(q+z*.94+Y*.017,{.117,.015,1.909},patina,.003,x,Y,z);
        for(int j=0;j<7;j++)block(q+z*(.139+.251*j)+Y*.027,{.049,.014,.049},gold,0,(x+z).unit(),Y,(z-x).unit());
    }
    V p=c+z*.866+Y*.019;
    for(float r:{.414f,.725f,.771f})hoop(p,x,z,r,.009,bronze,48);
    for(int i=0;i<16;i++){
        V d=rayAt(i*pi/8),w=Y.cross(d);
        V u=p+d*.091,v=p+d*(i%2?.381:.685);
        quad(u,p+d*.252+w*.072,v,(u+v)*.5,patina,Y);
        quad(u,p+d*.252-w*.072,v,(u+v)*.5,gold,Y);
    }
}
