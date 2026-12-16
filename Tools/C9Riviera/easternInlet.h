// World-space terrain for the two east-facing arms and the foot of the shore light.
void sail(V o,float yaw,float size,int index){
    V x=rot(yaw),z=x.cross(Y);
    auto at=[&](float u,float v,float w=0.f){return o+(x*u+Y*v+z*w)*size;};
    for(int s:{-1,1}){
        V a=at(-3.7,.77),b=at(-2.45,.8,s*.97),c=at(2.23,.8,s*.97),d=at(3.71,1);
        for(int j=0;j<3;j++){
            V u=j==0?a:j==1?b:c,v=j==0?b:j==1?c:d;
            quad(u,v,v-Y*size,u-Y*size,index%2?ink:ochre,z*s);
            rib(u,v,.078*size,trim);
            quad(u,v,(v+o)*.5+Y*(.47*size),o+Y*(.78*size),sand,Y);
        }
        V top=at(0,s==1?8.22:6.96),foot=at(0,1.3),end=at(s*2.96,1.44);
        rib(foot,end,.05*size,ink);rib(top,end,.018*size,trim);
        rib(top,at(s*3.35,.96),.018*size,ink);
        V prev=foot,tip=end;
        for(int i=1;i<=6;i++){
            float t=i/6.f;
            V next=foot*(1-t)+top*t+z*(.27*size*sinf(t*pi));
            V q=end*(1-t)+top*t;
            M color{i==2&&index%3==1?0xac4f36:s<0?0xffecd0:0xf4bd83,CANVAS};
            quad(prev,tip,q,next,color,z);prev=next;tip=q;
        }
    }
    rib(o,at(0,8.7),.053*size,ink);
    box(at(-1.18,.98),1.53*size,.53*size,1.28*size,trim,x);
}
void inlet(){
    seed=73911;
    auto reef=[](float x,float z,float w,float h){
        crag({x,-12,z},w,w*.84,h+12,stone,12,6,.16);
        for(int j=0;j<16;j++){
            V a=rot(j*.392699f);
            float k=w*range(.18,.434);
            crag(V{x,-10,z}+a*range(.71*w,1.11*w),k,k*1.17,3+range(.67,1.39)*k,tint(stone,range(.57,.89)),7,3);
        }
    };
    // The white town follows the descending rock, leaving the channel clear.
    for(int i=0;i<7;i++){
        for(int j=0;j<3;j++){
            float x=249+i*7.78+range(-.7,.7),z=153+j*6.95-i*.58;
            float y=16.5+3.15*j-2.37*i+3.63*sin(i*.87)+range(-1.1,1.1);
            V p{x,y,z};
            reef(x,z,6.28,y-.17);
            box(p-Y*2.39,8.34,5.34,7.5,sand);
            box(p+Y*.27,8.64,.24,7.79,trim);
            if(!(i==1&&j==1))villa(p+Y*.34,range(5.77,6.94),5.37,1+(i+j)%3,8*i+j,true,range(-.13,.2));
            for(int m=0;m<2;m++)cypress(p+V{-3.54,.35,-2.83+m*2.24},range(4.56,9.43),i%3==2&&m==0);
            for(int m=0;m<5;m++){
                V q=p+V{-3+m*1.4,.59,-3.55};
                bush(q,.94,1.13,tint(grass,.8));bush(q-Z*.387+Y*.32,.57,.69,{m%2?0xd2505e:0xc12f58,BRUSH});
            }
        }
    }
    // A glazed cupola and a smaller loggia on the sea terrace.
    V centre{255,26.6,159};
    box(centre-Y*3.17,7.91,6.41,7.8,chalk);
    box(centre,8.41,.45,8.14,trim);
    tube(centre,2.68,3.53,3.51,trim,32);
    for(int j=0;j<20;j++){
        V n=rot(j*pi/10),x=n.cross(Y),p=centre+n*3.5;
        box(p+Y*1.32,.53,1.91,.096,ink,x);
        box(p+Y*1.28+n*.048,.293,1.61,.074,{0xffbc64,PANE},x);
        rib(p+x*.47,p+x*.47+Y*2.67,.089,trim);
    }
    tube(centre+Y*2.68,.32,3.76,3.79,sand,36);
    for(int j=0;j<12;j++){
        float a=j*pi/24,b=(j+1)*pi/24;
        auto c=centre+Y*3;
        tube(c+Y*(4.2*sinf(a)),4.2*(sinf(b)-sinf(a)),3.68*cosf(a),max(.017f,3.68f*cosf(b)),{0x206b8c,DOME},48);
        for(int k=0;k<16;k++){
            V u=rot(k*pi/8)*3.69;
            rib(c+Y*(4.2*sinf(a))+u*cosf(a),c+Y*(4.2*sinf(b))+u*cosf(b),.053,gold);
        }
    }
    tube(centre+Y*7.14,.57,.33,.196,gold);rib(centre+Y*7.3,centre+Y*8.75,.054,gold);
    for(int i=0;i<6;i++){
        float x=250.46+i*5.83,z=140-4.52f*sinf(i*.93),y=19.5f-2.42f*i;
        V p{x,y,z};reef(x,z,5.17,y);
        box(p-Y*3.09,6.28,6.43,6.6,sand);
        box(p+Y*.14,6.57,.269,6.86,trim);
        villa(p+Y*.25,4.78,4.8,1+i%2,i+32,true,-.17);
        cypress(p+V{2.72,.22,-2.78},5.75,i%2);
    }
    for(int i=0;i<5;i++)reef(308+7.4*i,125-i*4.22,8,1.3+4*cosf(i));
    tower({309,3.58,124},9.54,true);
    size_t fleet=faces.size();
    for(int i=0;i<5;i++)sail({260+10.43f*i,tide,113-12.3f*i},.71f+i*.31,range(.77,1.36),i);
    for(int i=0;i<3;i++)sail({216-21.76f*i,tide,51-i*9.68f},.6f+i*.5,range(.88,1.19),i+2);
    for(size_t i=fleet;i<faces.size();i++)faces[i].mat.kind+=64;
    // A sloping plinth carries the helical stair; keep the lower exits clear.
    reef(240,70,11.53,5.33);
    for(int j=0;j<14;j++){
        float a=2*pi*j/14;V p=V{240,-10,70}+rot(a)*range(7,9);
        crag(p,range(2,4),range(3,4.8),range(8.6,15.41),tint(stone,range(.65,1.09)),9,4);
    }
    tube({240,1.7,70},7.64,8.21,6.35,sand,40);
    tube({240,9.34,70},.65,6.49,6.58,trim,40);
    for(int i=0;i<7;i++){
        V p{263+i*7.1,-10,26+7.22*sinf(i*.85)};
        reef(p.x,p.z,6.7,range(-3.4,.76));
    }
    // Distant islands break the empty eastern horizon and recede toward the beam.
    for(int k=0;k<3;k++){
        V prev[4];
        for(int i=0;i<=292;i++){
            float a=-1.66f+.01f*i;
            float h=(17+11*sinf(a*9+2*k)+6.3*cosf(a*19-k)+2.4*sinf(a*57)+range(-1,1)+8*k);
            h*=clamp((a+1.66f)*6,0.f,1.f)*clamp((1.26f-a)*6,0.f,1.f);
            V v=rot(a);V q[4];
            for(int j=0;j<4;j++){
                float t=j/3.f;
                q[j]=V{237,-8,89}+v*(269+124*k+19*cosf(a*7+k)+t*14)+Y*(t*h);
                if(i&&j)quad(prev[j-1],prev[j],q[j],q[j-1],{k==0?0x73536a:k==1?0x9c7687:0xc19393,DISTANT},v*(-1));
            }
            copy(q,q+4,prev);
        }
    }
}
