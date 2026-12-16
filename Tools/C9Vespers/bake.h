// Static light visibility for the church lane. All coordinates in metres.
// Each quad owns its chart. Sample the endpoints at pixel centres without mip bleed.
#include <algorithm>
#include <array>
#include <atomic>
#include <cmath>
#include <cstdio>
#include <cstdlib>
#include <thread>
#include <vector>
using namespace std;
constexpr float pi=3.14159265359f;
struct V {
    float x,y,z;
    V operator+(V b)const{return {x+b.x,y+b.y,z+b.z};}
    V operator-(V b)const{return {x-b.x,y-b.y,z-b.z};}
    V operator*(float s)const{return {x*s,y*s,z*s};}
    float dot(V b)const{return x*b.x+y*b.y+z*b.z;}
    V cross(V b)const{return {y*b.z-z*b.y,z*b.x-x*b.z,x*b.y-y*b.x};}
    float len()const{return sqrtf(dot(*this));}
    V unit()const{return *this*(1.f/max(.000001f,len()));}
    float operator[](int i)const{return i==0?x:i==1?y:z;}
};
const V X{1,0,0},Y{0,1,0},Z{0,0,1};
const V lamps[]={{-2.38,2.36,1.43},{2.74,2.44,-6.52},{2.78,2.71,3.67}};
enum {LIME,STONE,ROAD,WOOD,METAL,GLAZE,FLAME,CLOTH,LEAF,GLASS};
struct Paint {int rgb,kind;};
struct Face {V q[4],n;Paint mat;int w,h,x,y;};
vector<Face> faces;
float density=37;
void quad(V a,V b,V c,V d,Paint m,V out){
    V n=(b-a).cross(d-a).unit();
    if(n.dot(out)<0){swap(b,d);n=n*(-1);}
    if(n.len()<.9)return;
    auto pixels=[](float len){return len<.046f?1:1+int(ceilf(len*density));};
    faces.push_back({{a,b,c,d},n,m,pixels(max((a-b).len(),(d-c).len())),pixels(max((a-d).len(),(b-c).len())),0,0});
}
struct Box {
    V lo{1e6,1e6,1e6},hi{-1e6,-1e6,-1e6};
    void add(V p){
        lo={min(lo.x,p.x),min(lo.y,p.y),min(lo.z,p.z)};
        hi={max(hi.x,p.x),max(hi.y,p.y),max(hi.z,p.z)};
    }
    bool hit(V p,V inv,float t)const{
        V a=lo-p,b=hi-p;
        float u=a.x*inv.x,v=b.x*inv.x,l=max(0.f,min(u,v)),h=min(t,max(u,v));
        u=a.y*inv.y;v=b.y*inv.y;l=max(l,min(u,v));h=min(h,max(u,v));
        u=a.z*inv.z;v=b.z*inv.z;return max(l,min(u,v))<=min(h,max(u,v));
    }
};
struct Node {Box box;int begin,end,left=-1,right=-1;};
vector<Node> tree;
vector<int> ids;
int build(int start,int end){
    int k=tree.size();tree.push_back({{},start,end});
    for(int i=start;i<end;i++)for(auto p:faces[ids[i]].q)tree[k].box.add(p);
    if(end-start>6){
        auto size=tree[k].box.hi-tree[k].box.lo;
        int axis=size.x>size.y?0:1;if(size.z>size[axis])axis=2;
        int mid=(start+end)/2;
        auto key=[axis](int i){auto q=faces[i].q;return q[0][axis]+q[2][axis];};
        nth_element(ids.begin()+start,ids.begin()+mid,ids.begin()+end,[&](int a,int b){return key(a)<key(b);});
        tree[k].left=build(start,mid);tree[k].right=build(mid,end);
    }
    return k;
}
bool blocked(int k,V p,V d,V inv,float t){
    const auto &node=tree[k];
    if(!node.box.hit(p,inv,t))return false;
    if(node.left>=0)return blocked(node.left,p,d,inv,t)||blocked(node.right,p,d,inv,t);
    for(int i=node.begin;i<node.end;i++){
        const Face &f=faces[ids[i]];
        V a=f.q[0],e=f.q[2]-a,s=p-a,h=d.cross(e);
        for(int j:{1,3}){
            V b=f.q[j]-a;
            float det=b.dot(h);
            if(fabsf(det)<1e-9f)continue;
            float u=s.dot(h)/det;
            if(u<0||u>1)continue;
            V q=s.cross(b);
            float v=d.dot(q)/det;
            if(v<0||u+v>1)continue;
            float l=e.dot(q)/det;
            if(l>0.0006f&&l<t)return true;
        }
    }
    return false;
}
bool clear(V p,V d,float dist){
    auto r=[](float v){return fabsf(v)<1e-8f?1e8f:1.f/v;};
    return !blocked(0,p,d,{r(d.x),r(d.y),r(d.z)},dist);
}
constexpr int side=2048;
using Texel=array<unsigned char,4>;
vector<Texel> atlas(side*side);
int samples=12;
// Further along the road store total irradiance and its dominant direction.
// Shared emitters and occluders span chart and renderer boundaries.
struct Emitter {V pos;float power;};
vector<Emitter> lights;
void streetLight(V p,V n,Texel& t){
    V dir{};float total=0;
    for(auto &light:lights){
        V d=light.pos-p;float r2=d.dot(d);
        if(r2>=43)continue;
        float r=sqrtf(r2),u=clamp((6.55f-r)/3.15f,0.f,1.f);
        V l=d.unit();
        float w=light.power*u*u*(3-2*u)/(r2+.21f);
        float ndl=max(0.f,l.dot(n));
        float sum=0;
        if(ndl>0){
            int count=r>4?3:7;
            for(int j=0;j<count;j++){
                float a=j*2.39996f;
                V delta=V{cosf(a),sinf(a),cosf(2*a)}*(.096f*sqrtf(float(j)/count));
                sum+=clear(p,(d+delta).unit(),r-.35f);
            }
            sum*=ndl/count;
        }
        float energy=w*(.087f+sum);
        total+=energy;dir=dir+l*energy;
    }
    t[1]=roundf(255*sqrtf(min(1.f,total*.5f)));
    // Project onto the two tangent axes. The third component faces out.
    V a=n.cross(fabsf(n.y)>.9f?X:Y).unit(),b=n.cross(a);
    dir=dir.unit();
    t[2]=roundf(127+127*dir.dot(a));
    t[3]=roundf(127+127*dir.dot(b));
}
// A scene may supply its own directional light pass after ambient visibility.
void (*lightPass)(V,V,Texel&)=nullptr;
void shade(const Face &f){
    auto q=f.q; V n=f.n,a=n.cross(fabsf(n.y)>.9f?X:Y).unit(),b=n.cross(a);
    for(int j=0;j<f.h;j++)for(int i=0;i<f.w;i++){
        float u=(i+.19f)/(f.w-.62f),v=(j+.19f)/(f.h-.62f);
        V p=(q[0]*(1-u)+q[1]*u)*(1-v)+(q[3]*(1-u)+q[2]*u)*v+n*.003f;
        Texel &t=atlas[(j+f.y)*side+i+f.x];
        int sky=0;
        for(int s=0;s<samples;s++){
            float r=(s+.5f)/samples,angle=s*2.39996f;
            V ray=(a*cosf(angle)+b*sinf(angle))*sqrtf(r)+n*sqrtf(1-r);
            sky+=clear(p,ray,s%2==0?.48f:1.55f);
        }
        t[0]=roundf(255.f*sky/samples);
        if(lightPass){lightPass(p,n,t);continue;}
        if(!lights.empty()){streetLight(p,n,t);continue;}
        for(int l=0;l<3;l++){
            V d=lamps[l]-p;
            float dist=d.len();
            if(dist>6.6f||n.dot(d)<-.12f){t[l+1]=0;continue;}
            int lit=0,count=dist>4?3:7;
            for(int s=0;s<count;s++){
                float angle=s*2.39996f;
                V jitter=V{cosf(angle),sinf(angle),cosf(2*angle)}*(.115f*sqrtf(float(s)/count));
                lit+=clear(p,(d+jitter).unit(),dist-.4f);
            }
            t[l+1]=roundf(255.f*lit/count);
        }
    }
}
void prepare(){
    for(int i=0;i<(int)faces.size();i++){
        auto &f=faces[i];
        if(f.mat.kind!=FLAME&&f.mat.kind!=CLOTH&&f.mat.kind!=LEAF)ids.push_back(i);
    }
    build(0,ids.size());
}
void writeAtlas(const char* file,int first,int last){
    fill(atlas.begin(),atlas.end(),Texel{});
    vector<int> order;
    for(int i=first;i<last;i++)order.push_back(i);
    stable_sort(order.begin(),order.end(),[](int i,int j){return faces[i].h>faces[j].h;});
    int x=0,y=0,h=0;
    for(int k:order){
        auto &f=faces[k];
        if(x+f.w>side){x=0;y+=h;h=0;}
        h=max(h,f.h);f.x=x;f.y=y;x+=f.w;
    }
    fprintf(stderr,"%zu quads, atlas rows %d/%d\n",order.size(),y+h,side);
    if(y+h>side)exit(2);
    atomic<int> idx(first);
    auto worker=[&](){for(;;){int i=idx++;if(i>=last)break;shade(faces[i]);}};
    vector<thread> pool;
    for(int i=0;i<6;i++)pool.emplace_back(worker);
    for(auto &t:pool)t.join();
    FILE* out=fopen(file,"wb");if(!out)exit(3);
    int count=last-first;fwrite(&count,4,1,out);
    for(int i=first;i<last;i++){
        auto &f=faces[i];
        fwrite(f.q,sizeof(V),4,out);fwrite(&f.n,sizeof(V),1,out);
        int data[]={f.mat.rgb,f.mat.kind,f.x,f.y,f.w,f.h};
        fwrite(data,sizeof(data),1,out);
    }
    fwrite(atlas.data(),4,atlas.size(),out);fclose(out);
}

void bake(const char* file){prepare();writeAtlas(file,0,faces.size());}
