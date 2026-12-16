// Lane coordinates stay relative to the original arcade, in metres.
// After the turn +X is uphill and +Z is the town side.
#include <string>
constexpr float grade=17.7f/53;
float rise(float x){return clamp((x-65)*grade,0.f,17.7f);}
V east(V p){return {-p.z,p.y,p.x-47};}
void turn(size_t start,bool slope=false){
    for(size_t i=start;i<faces.size();i++){
        auto &f=faces[i];for(auto &p:f.q){
            p=east(p);if(slope)p.y+=rise(p.x);
        }
        V n=f.n;f.n=V{-n.z-(slope?grade*n.y:0),n.y,n.x}.unit();
    }
}
void shift(size_t start,V d){
    for(size_t i=start;i<faces.size();i++)for(auto &p:faces[i].q)p=p+d;
}
void lampPost(V p,float power,bool tall){
    // Stone foot, bronze neck and octagonal lantern.
    block(p+Y*.51,{.314,1.028,.392},stone,.014);
    block(p+Y*.148,{.35,.234,.436},slate,.014);
    block(p+Y*.882,{.346,.078,.416},tile,.006);
    block(p+Y*1.018,{.388,.104,.462},marble,.012);
    if(!power)return;
    float h=tall?2.39f:1.424f;
    rod(p+Y*1.067,p+Y*1.16,.129,iron,.089);
    rod(p+Y*1.158,p+Y*(h-.205f),.069,iron,.047);
    rod(p+Y*1.159,p+Y*1.201,.093,gold,.082);
    rod(p+Y*(h-.27f),p+Y*(h-.213f),.079,gold,.112);
    if(tall){
        rod(p+Y*1.257,p+Y*1.331,.084,brass,.054);
        rod(p+Y*1.92,p+Y*2.01,.062,gold,.093);
    }
    auto first=faces.size();
    lantern(p+Y*h,0,true);
    for(size_t i=first;i<faces.size();i++)for(auto &q:faces[i].q)
        if(q.y>p.y+h+.31f)q.y=p.y+h+.31f+(q.y-p.y-h-.31f)*.42f;
    lights.push_back({p+Y*h,power});
}
// Masonry is laid in running bond, with drainage slots at intervals.
enum class Road { Alley, Bend, East, Grade };
void road(float start,float end,Road axis){
    bool bend=axis==Road::Bend,hill=axis==Road::Grade;
    auto first=faces.size();
    float length=end-start;
    int rows=roundf(length*2);
    block({0,.002,-(start+end)/2},{2.72,.007,length},dark);
    for(int j=0;j<rows;j++){
        float z=-start-.25f-j*.5f;
        for(float x=-1.1f;x<1.09f;){
            float w=x< -1?(j%2?.37f:.77f):.73f+.17f*rnd();
            if(x+w>.79f)w=1.1f-x;
            block({x+w/2,-.004f+rnd()*.002f,z},{w-.006f,.046,.494},
                tint({0xd5bcaa,ROAD},.78f+.22f*rnd()),.009);
            x+=w;
        }
        for(float s:{-1.f,1.f}){
            bool drain=j%13==6;
            block({s*1.23f,.002,z},{.25,.038,.494},drain?iron:tint(stone,.79f+.2f*rnd()),.007);
            block({s*1.111f,.022,z},{.017,.005,.494},tile);
            if(drain){
                block({s*1.225f,.022,z},{.153,.003,.35},ink);
                for(int k=-3;k<=3;k++)block({s*1.226f,.025,z+.047f*k},{.158,.008,.017},gold);
            }
        }
    }
    for(float s:{-1.f,1.f}){
        float len=length-(bend&&s>0?3:0);
        block({s*1.45f,.423,-start-len/2},{.184,.85,len},dark);
        int steps=ceilf(len);
        float step=len/steps;
        for(int i=0;i<steps;i++){
            float z=-start-(i+.5f)*step;
            auto piece=[&](float y,float w,float h,Paint m,float b=.006f){
                block({s*1.45f,y,z},{w,h,step-.004f},m,b);
            };
            piece(.086,.254,.134,slate,.01);
            for(int j=0;j<3;j++){
                float dz=j==1?-.5f*step:0;
                float l=step;
                if(i==steps-1&&j==1){dz*=.5f;l*=.5f;}
                block({s*1.45f,.26f+.218f*j,z+dz},{.213f,.214f,l-.006f},tint(stone,.8f+.18f*rnd()),.006);
                if(i==0&&j==1)block({s*1.45f,.478,z+step*.25f},{.213,.214,step*.5f-.006f},stone,.005);
            }
            piece(.809,.227,.044,marble);
            piece(.862,.239,.084,tile);
            piece(.921,.267,.046,tint(marble,.92f+rnd()*.08f),.01);
            if(hill&&i%4==1){
                piece(.847,.243,.014,gold,.002);
                block({s*1.327f,.476,z},{.052,.272,.272},tile,.005,X,(Y+Z).unit(),(Z-Y).unit());
                block({s*1.296f,.476,z},{.017,.153,.153},marble,.004,X,(Y+Z).unit(),(Z-Y).unit());
                block({s*1.281f,.476,z},{.021,.093,.093},terra,.004);
            }
        }
    }
    if(axis==Road::East||hill)turn(first,hill);
}
void planter(V p,int count=12){
    rod(p,p+Y*.4,.19,terra,.302,14);
    rod(p+Y*.354,p+Y*.421,.319,tint(terra,1.28),.312,14);
    rod(p+Y*.42,p+Y*.431,.254,dark);
    flowers(p+Y*.399,count,.53);
}
void archway(float dist,bool across,bool green){
    auto first=faces.size();
    bridge(false);
    if(green){
        for(size_t i=first;i<faces.size();i++)if(faces[i].mat.rgb==terra.rgb)faces[i].mat=tile;
        for(int i=-2;i<=2;i++){
            float x=1.22f+i*.21f;
            V p{x,3.44f+sqrtf(5.45f-x*x),-3.91f};
            flowers(p,7,.46);
            for(int j=0;j<10;j++){
                V q=p+Z*.38-Y*(j*.093f);
                rod(q,q-Y*.101,.011,leaf,-1,4);
                V e{.115f*(j%2?1:-1),-.175f,.044f};
                quad(q,q+e*.18+Z*.056,q+e,q+e*.61-Z*.05,tint(leaf,.72f+rnd()*.62f),Z);
            }
        }
    }
    shift(first,{0,0,3.91f-dist});
    V light{0,3.74f,-dist};
    if(across){turn(first);light=east(light);}
    lights.push_back({light,1.04});
}
// Limestone returns, pitched terracotta eaves, and a shadow gap under the sill.
void house(int sign,float dist,float w,float offset,float ht,bool door,bool across,int style){
    float s=sign;
    auto first=faces.size();
    facade(sign,-dist,w,s*offset,1.744,ht,door);
    for(size_t i=first;i<faces.size();i++){
        auto &f=faces[i];
        if(f.mat.rgb==chalk.rgb||f.mat.rgb==tint(chalk,.96f).rgb)
            f.mat=style%3==1?peach:style%3==2?tint(chalk,.895):chalk;
        if(f.mat.kind==WOOD&&style%2==1&&f.mat.rgb!=ink.rgb)f.mat=tint(blue,.81f+rnd()*.5f);
    }
    block({s*(offset+1.14f),ht/2-3.29f,-dist},{2.227f,ht+6.56f,w-.04f},style%3==1?peach:chalk,.016);
    for(int k:{-1,1}){
        float z=-dist+(w*.5f-.015f)*k;
        block({s*(offset+1.14f),ht-.09f,z},{2.36,.18,.162},marble,.009);
        for(int i=0;i<int(ht/.35f);i++){
            float len=i%2?.257f:.396f;
            block({s*(offset+len*.5f-.018f),.17f+i*.35f,z},{len,.34,.125},stone,.008);
        }
        if(ht>3){
            V mid{s*(offset+1.19f),1.814f,z};
            block(mid,{1.04,1.68,.118},ink,.006);
            for(int u:{-1,1}){
                block(mid+X*(u*.568f),{.12,1.75,.17},stone,.008);
                block(mid+Y*(u*.86f),{1.43,.096,.362},marble,.009);
                for(int j=-1;j<=1;j++)block(mid+X*(u*.241f)+Y*(j*.526f)+Z*(k*.064f),{.446,.493,.02},tint(window,.47f+rnd()*.25f));
            }
        }
    }
    for(float z=-w/2+.11f;z<w/2;z+=.248f){
        V p{s*(offset-.213f),ht+.124f,z-dist};
        rod(p,p+X*(s*.64)+Y*.15,.125,tint(terra,.82f+.32f*rnd()),.11,8);
    }
    if(style%2==0){
        V p{s*(offset-.192f),-.63f,-dist+w*.5f-.277f};
        rod(p,p+Y*(ht+.51f),.049,iron);
        for(float y=.6;y<ht;y+=1.28f){
            rod(p+Y*y,p+Y*(y+.047f),.063,brass);
            block(p+Y*y+X*(s*.071f),{.163,.04,.05},iron);
        }
    }
    V p{s*(offset-1.12f),2.36f,-dist+(door?1.43f:0.f)};
    lantern(p,s*(offset-.088f));
    if(across){turn(first);p=east(p);}
    lights.push_back({p,door?1.f:.71f});
}
void sheet(float dist,float scale,float y,int color){
    auto first=faces.size();laundry();
    for(size_t i=first;i<faces.size();i++){
        auto &f=faces[i];
        if(f.mat.rgb==0xac3020)f.mat.rgb=color;
        for(auto &p:f.q){
            if(f.mat.kind==CLOTH||p.y<5.45)p.y=5.38+(p.y-5.38)*scale;
            p.y+=y;p.z+=1.42f-dist;
        }
    }
}
void quay(float d,bool high,int lit){
    for(int s:{-1,1}){
        V p=east({1.45f*s,0,-d});
        p.y=rise(d);
        lampPost(p,s==lit||lit==2?.73f:0,high);
    }
}
void ribbon(float d,float y){
    block({d,y+.018f,-47},{.153,.019,2.698},slate,.004);
    for(int s:{-1,1})block({d+s*.055f,y+.029f,-47},{.013,.006,2.675},brass);
    for(int k=-6;k<=6;k++)
        block({d,y+.029f,-47+k*.196f},{.054,.008,.054},marble,0,(X+Z).unit(),Y,(Z-X).unit());
}
void corner(){
    // Keep the original wayfinding post and sun mosaic visible at the turn.
    block({1.428,.009,-47},{.158,.019,2.738},stone,.006);
    auto first=faces.size();
    for(int i=0;i<3;i++){
        float z=-45.48f-i-.5f;
        block({0,.41f,z},{.224,.85,.994},stone,.01);
        block({0,.856f,z},{.241,.098,.994},tile,.005);
        block({0,.925f,z},{.272,.05,.994},marble,.008);
    }
    for(size_t i=first;i<faces.size();i++) {
        auto &f=faces[i];
        for(auto &p:f.q)p={-p.z-47,p.y,-48.45f+p.x};
        f.n={-f.n.z,f.n.y,f.n.x};
    }
    for(float s:{-1.f,1.f}){
        lampPost({1.45f*s,0,-48.45f},s<0?.67f:.45f,s<0);
        planter({1.45f*s,.954f,-44.2f});
    }
    lampPost({1.45f,0,-45.55f},0,false);
    // Two narrow tiled bands frame the turn without obscuring the marker.
    ribbon(3.08f,0);
    for(int i=0;i<2;i++){
        V p{.12f,.024f,-47};
        for(int j=0;j<32;j++){
            float a=j*pi/16;
            V radial{cosf(a),0,sinf(a)};
            block(p+radial*(.63f+i*.091f),{.087,.012,.117},i?tile:(j%2?terra:marble),.002,radial,Y,radial.cross(Y));
        }
    }
}
// Carved end stones and ironwork stay plumb on the climb.
void milestone(float d,int side){
    float s=side;
    V p{d,rise(d),-47+s*1.47f};
    block(p,{.692,2.72,.462},stone,.024);
    block(p+Y*.93,{.751,.161,.508},tile,.013);
    block(p+Y*1.061,{.798,.092,.545},marble,.013);
    block(p+Y*1.43,{.571,.651,.416},stone,.018);
    block(p+Y*1.777,{.687,.087,.526},gold,.012);
    block(p+Y*1.87,{.73,.11,.58},marble,.018);
    for(int i:{-1,1}){
        V c=p+Y*1.437+Z*(s*i*.207f);
        rod(c,c+Z*(s*i*.023f),.212,tile,-1,20);
        rod(c,c+Z*(s*i*.035f),.161,slate,-1,20);
        for(int j=0;j<12;j++){
            float a=j*pi/6;
            V r{cosf(a),sinf(a),0};
            block(c+r*.104+Z*(s*i*.038f),{.078,.019,.016},brass,.002,r,Z.cross(r),Z);
        }
        rod(c,c+Z*(s*i*.045f),.057,brass);
    }
    V q=p+Y*2.19;
    lantern(q,0,true);lights.push_back({q,.88});
    rod(q-Y*.26,q-Y*.19,.112,iron,.096);
}
// Window alcoves between the two doorways keep the plaster facades recessed.
void loggia(float dist,float w){
    float x=-4.36f;
    block({x-.47f,-.942f,-dist},{1.112,8.6,w},peach,.014);
    int bays=roundf(w/2.6f);
    for(int i=0;i<bays;i++){
        V p{x+.139f,1.671f,-dist+(i-(bays-1)*.5f)*(w/bays)};
        block(p,{.145,1.83,1.439},ink,.009);
        for(int k:{-1,1}){
            block(p+Z*(k*.77f),{.238,1.914,.139},stone,.009);
            block(p+Y*(k*.96f),{.36,.134,1.844},marble,.008);
            for(int l=-1;l<=1;l++)
                block(p+Y*(l*.577f)+Z*(k*.341f)+X*.082,{.045,.541,.626},tint(window,.5f+rnd()*.257f));
        }
        for(int j=-4;j<=4;j++)rod(p+X*.14+Z*(j*.153f)-Y*.91,p+X*.14+Z*(j*.153f)+Y*.91,.014,iron,-1,6);
        if(i%2==0){
            V q=p+X*.56+Y*.931;
            lights.push_back({q,.295f});
        }
    }
    block({x+.13f,3.36f,-dist},{.427,.213,w+.09f},stone,.011);
    block({x+.125f,3.52f,-dist},{.514,.107,w+.16f},terra,.01);
}
// The high arch halfway up frames the sunset on the way back.
void crown(float d){
    auto first=faces.size();
    arch(0);
    for(size_t i=first;i<faces.size();i++){
        auto &f=faces[i];
        for(auto &p:f.q)p={p.x*1.423f,p.y*1.281f+rise(d),p.z*1.26f-d};
        f.n=V{f.n.x/1.423f,f.n.y/1.281f,f.n.z/1.26f}.unit();
        if(f.mat.rgb==tile.rgb)f.mat=terra;
    }
    V hub{0,rise(d)+3.683f,-d};
    rod(hub+Y*.284,hub+Y*.908,.024,iron);
    hoop(hub,X,Y,.304,.022,brass,32);
    hoop(hub,X,Y,.357,.014,iron,32);
    for(int i=0;i<16;i++){
        V r{cosf(i*pi/8),sinf(i*pi/8),0};
        block(hub+r*.222,{i%2?.118f:.193f,.024,.041},gold,.003,r,Z.cross(r),Z);
    }
    rod(hub-Z*.042,hub+Z*.042,.124,glow,-1,24);
    for(float s:{-1.f,1.f}){
        V p=hub+X*(s*1.74f)-Y*3.87;
        block(p,{.572,1.107,.964},stone,.014);
        block(p+Y*.604,{.558,.188,.919},marble,.017);
    }
    turn(first);
    lights.push_back({east(hub),1.4f});
}
void ascent(const char* dest){
    vector<pair<string,int>> groups;
    auto finish=[&](string name){groups.emplace_back(name,faces.size());};
    // West alley. Carry the existing low lamps over the seam.
    lights={{{2.74,2.44,-6.52},1},{{1.45,1.255,-7.4},.425},{{-1.45,1.255,-7.4},.425}};
    density=31;road(10,28,Road::Alley);arch(-16);
    density=23;
    house(-1,11.62,6.26,3.59,6.48,false,false,1);
    house(1,19,6.31,3.78,8.68,false,false,0);
    house(-1,22,4.54,3.5,6.3,true,false,2);
    density=17;loggia(17.2,4.95);loggia(26.09,3.56);
    density=23;
    archway(20.7,false,true);
    for(float s:{-1.f,1.f}){
        lampPost({s*1.45f,0,-15.17f},s>0?.42f:0,false);
        lampPost({s*1.45f,0,-21.93f},0,false);
        lampPost({s*1.45f,0,-26.63f},.36,false);
    }
    density=14;sheet(12.42,1,0,0xac3020);sheet(23.42,.8,.14,0x1a7083);
    finish("Third");
    density=31;road(28,48.5,Road::Bend);
    density=23;
    house(1,29,6.31,3.78,6.7,false,false,2);
    house(-1,33,4.56,3.56,6.24,true,false,1);
    house(1,39,6.31,3.78,4.7,false,false,0);
    density=16;loggia(29.34,2.96);loggia(38.1,5.65);
    density=23;
    archway(27.9,false,false);archway(36.91,false,true);
    density=16;sheet(34.42,.96,.1,0xac3020);
    for(float s:{-1.f,1.f})for(float z:{-32.f,-37.9f,-43.f})
        lampPost({s*1.45f,0,z},s<0&&z< -40?.59f:0,false);
    corner();finish("Turn");
    for(int i=0;i<2;i++){
        density=27;
        road(i?33:1.5f,i?65:33,Road::East);
        density=20;
        for(int j=0;j<3;j++){
            int k=j+3*i;
            float d=9+11*k;
            house(1,d,6.39,3.44,k%2?6.28:3.29,false,true,k);
            // Flower troughs over the seaward rooftops.
            auto first=faces.size();
            block({-3.49,.957f,-d},{.46,.16,5.524},stone,.012);
            block({-3.75,-2.09f,-d},{.722,5.98,5.51},chalk,.013);
            for(int k:{-1,1}){
                block({-3.41,.18f,-d+2.57f*k},{.24,1.32,.302},stone,.014);
                block({-3.38,.73f,-d+2.57f*k},{.25,.09,.336},tile,.006);
            }
            if(k%2==0){
                for(int l:{-1,1})planter({-3.52,1.04f,-d+l*1.78f},12);
            }else{
                block({-3.52,1.163f,-d},{.401,.256,2.31},terra,.014);
                block({-3.52,1.278f,-d},{.443,.069,2.371},stone,.009);
                for(int l=-3;l<=3;l++)flowers({-3.53,1.29f,-d+l*.31f},5,.42f);
            }
            turn(first);
        }
        if(!i){archway(17,true,true);quay(6,true,-1);quay(12,false,0);quay(18.25,false,0);quay(23,true,1);quay(30,false,2);}
        else{archway(38,true,false);archway(58,true,true);quay(35,true,-1);quay(41,false,0);quay(47,true,1);quay(52,false,2);quay(60,true,-1);}
        finish(i?"Orchard":"Terrace");
    }
    density=23;
    road(65,118,Road::Grade);
    auto summit=faces.size();road(118,123,Road::East);shift(summit,Y*17.7);
    ribbon(64.83,0);ribbon(118.2,17.7);ribbon(122.91,17.7);
    for(float x:{65.46f,117.52f})for(int s:{-1,1})milestone(x,s);
    for(int i=1;i<=9;i++){
        float x=65.5f+5.21f*i;
        if(i==5){crown(x);}
        else quay(x,i%2==0,i%2==0?(i%4?-1:1):0);
    }
    quay(122.75,false,0);
    finish("Rise");
    // Validate coverage along both axes before spending time on light baking.
    for(int axis=0;axis<2;axis++){
        const int steps=axis?243:77;
        vector<bool> paved(steps);
        for(auto &f:faces)if(f.mat.kind==ROAD&&f.n.y>.91f){
            V c=(f.q[0]+f.q[2])*.5f;
            float along=axis?c.x-1.5f:-c.z-10.f,across=axis?c.z+47:c.x;
            int i=int(floorf(along*2));
            if(i>=0&&i<steps&&fabsf(across)<.72f&&fabsf(c.y-rise(c.x))<.04f)paved[i]=true;
        }
        if(find(paved.begin(),paved.end(),false)!=paved.end()){
            fprintf(stderr,"Missing paving on axis %d\n",axis);exit(4);
        }
    }
    prepare();
    int begin=0;
    for(auto &[name,end]:groups){
        fprintf(stderr,"%s: ",name.c_str());
        string filename=string(dest)+"/"+name+".bin";
        writeAtlas(filename.c_str(),begin,end);begin=end;
    }
}
