using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using static ATT.Route4;
using Obj=UnityEngine.Object;
namespace ATT {
public static partial class ATTP10Build {
    const string Root="Assets/ATTReview/",Dir=Root+"P10/",Path=Root+"ATT_P10_Saltwind.unity";
    const int lime=0xffefd2, stone=0xd4b994, cream=0xfffaeb, sand=0xbc8962, tile=0xc75c39,
        vermilion=0xc83323, teal=0x097375, ink=0x112d37, blue=0x184966, brass=0xd79741,
        copper=0x90512f, green=0x346343, leaf=0x74973d, rose=0xda1f67, amber=0xffaf44;
    static readonly Vector3 O=Vector3.zero,U=Vector3.up,X=Vector3.right,Z=Vector3.forward;
    static readonly Quaternion Q=Quaternion.identity;
    static readonly int[] Both={-1,1};
    static Quaternion Y(float a)=>Quaternion.Euler(0,a,0);
    static Quaternion Angle(float a)=>Quaternion.Euler(0,0,a);
    static Quaternion CoastQ=>Quaternion.LookRotation(Axis);
    static Saltwind n;
    static ATTP4 c;
    static Material surface;
    static int tris;
    static List<Renderer> hidden;
    static readonly Dictionary<string,Mesh> library=new Dictionary<string,Mesh>();
    static Transform Group(Transform parent,string id,Vector3 p,Quaternion rot=default){
        var t=new GameObject(id).transform;t.SetParent(parent,false);t.localPosition=p;
        t.localRotation=rot==default?Q:rot;return t;
    }
    // One shared mesh per architectural kit or independently moving part.
    sealed class Form {
        readonly List<Vector3> vs=new List<Vector3>(),ns=new List<Vector3>();
        readonly List<Color32> cs=new List<Color32>();
        readonly List<Vector2> uv=new List<Vector2>();
        readonly List<int> ix=new List<int>();
        public Vector3 origin;
        public Quaternion basis=Quaternion.identity;
        public void Set(Vector3 pos,Quaternion dir=default){origin=pos;basis=dir==default?Q:dir;}
        public void Face(Vector3 a,Vector3 b,Vector3 d,Vector3 e,int h,int kind=0,float wave=0){
            var normal=basis*Vector3.Cross(b-a,d-a).normalized;
            if(normal.sqrMagnitude<.5f)return;
            int l=vs.Count;
            var col=new Color32((byte)(h>>16),(byte)(h>>8),(byte)h,255);
            void Push(Vector3 p){vs.Add(origin+basis*p);ns.Add(normal);cs.Add(col);uv.Add(new Vector2(kind,wave));}
            Push(a);Push(b);Push(d);Push(e);
            ix.Add(l);ix.Add(l+1);ix.Add(l+2);
            if(d!=e){ix.Add(l);ix.Add(l+2);ix.Add(l+3);}
        }
        public void B(Vector3 p,Vector3 wh,int col,int k=0,Quaternion q=default,float wind=0){
            if(q==default)q=Q;
            Vector3 x=q*X*(wh.x*.5f),y=q*U*(wh.y*.5f),z=q*Z*(wh.z*.5f);
            void Wall(Vector3 mid,Vector3 a,Vector3 b)=>Face(mid-a-b,mid+a-b,mid+a+b,mid-a+b,col,k,wind);
            Wall(p+z,x,y);Wall(p-z,y,x);Wall(p+x,y,z);Wall(p-x,z,y);Wall(p+y,z,x);Wall(p-y,x,z);
        }
        public void Tube(Vector3 a,Vector3 b,float r,int col,int k=0,int count=10,float end=-1){
            if(end<0)end=r;
            var v=(b-a).normalized;
            var x=Vector3.Cross(v,Mathf.Abs(v.y)>.98f?Z:U).normalized;
            var y=Vector3.Cross(v,x);
            Vector3 Rad(float f)=>x*Mathf.Cos(f)+y*Mathf.Sin(f);
            for(int j=0;j<count;j++){
                float step=Mathf.PI*2/count;
                var u=Rad(j*step);var w=Rad((j+1)*step);
                Face(a+u*r,a+w*r,b+w*end,b+u*end,col,k);
                Face(a,a+w*r,a+u*r,a+u*r,col,k);
                if(end>0)Face(b,b+u*end,b+w*end,b+w*end,col,k);
            }
        }
        public void Ring(Vector3 p,float r,float w,int col,int k=1,float start=0,float span=360,int count=24,float depth=0){
            for(int j=0;j<count;j++){
                var q=Angle(start+span*(j+.5f)/count);
                B(p+q*X*r,P(w,(r+w*.36f)*Mathf.Deg2Rad*span/count,depth>0?depth:w),col,k,q);
            }
        }
        public void Bead(Vector3 p,float radius,int col,int kind=1)=>Tube(p-Z*.023f,p+Z*.023f,radius,col,kind,10);
        public void Box(float x,float y,float z,float w,float h,float d,int col,int k=0)=>B(P(x,y,z),P(w,h,d),col,k);
        public Mesh Store(string id,string directory=Dir){
            var m=new Mesh{name=id,indexFormat=vs.Count>65000?IndexFormat.UInt32:IndexFormat.UInt16};
            m.SetVertices(vs);m.SetNormals(ns);m.SetColors(cs);m.SetUVs(0,uv);m.SetTriangles(ix,0);
            m.RecalculateBounds();var bounds=m.bounds;bounds.Expand(.32f);m.bounds=bounds;
            string path=directory+id+".asset";
            var asset=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(asset){EditorUtility.CopySerialized(m,asset);Obj.DestroyImmediate(m);EditorUtility.SetDirty(asset);}
            else{asset=m;AssetDatabase.CreateAsset(asset,path);}
            library.Add(id,asset);tris+=ix.Count/3;
            return asset;
        }
    }
    static Transform Put(string id,Transform root,Vector3 pos,Quaternion rot=default,bool old=false){
        var t=Group(root,id,pos,rot);
        t.gameObject.AddComponent<MeshFilter>().sharedMesh=library[id];
        var r=t.gameObject.AddComponent<MeshRenderer>();r.sharedMaterial=surface;
        r.shadowCastingMode=ShadowCastingMode.Off;
        if(old)t.gameObject.layer=18;
        return t;
    }
    static void Plant(Form f,Vector3 p,int seed,int count,float reach,bool blooms=true){
        var rnd=new System.Random(seed);
        float Rand()=>(float)rnd.NextDouble();
        for(int i=0;i<count;i++){
            float a=Rand()*Mathf.PI*2,r=Mathf.Sqrt(Rand());
            Vector3 pt=p+P(Mathf.Sin(a)*r*reach,.09f+r*.21f+Rand()*.26f,Mathf.Cos(a)*r*reach);
            if(i%4==0)f.Tube(p,pt,.018f,green,0,5);
            var q=Quaternion.Euler(Rand()*90,Rand()*180,Rand()*90);
            f.B(pt,P(.075f+Rand()*.09f,.177f,.049f),i%2==1?leaf:green,2,q,.58f);
            if(blooms&&i%3==0)for(int j=0;j<3;j++){
                var d=q*Angle(120*j);
                f.B(pt+U*.072f+d*X*.045f,P(.106f,.087f,.034f),j==0?0xff6f93:rose,2,d,.58f);
            }
        }
    }
    static void Pot(Form f,Vector3 p,float r,int seed){
        f.Tube(p,p+U*r*1.63f,r*.65f,tile,0,14,r);
        f.Tube(p+U*r*1.38f,p+U*r*1.67f,r*1.12f,sand,0,14);
        f.Tube(p+U*r*1.67f,p+U*r*1.69f,r*.91f,copper);
        Plant(f,p+U*r*1.64f,seed,31,r*1.55f);
    }
    static void Sun(Form f,Vector3 p,float r){
        f.Bead(p,r,cream,5);f.Ring(p-Z*.031f,r*.91f,r*.085f,blue,5);
        f.Bead(p-Z*.042f,r*.26f,vermilion,5);
        for(int j=0;j<12;j++){
            var q=Angle(j*30);
            f.B(p+q*X*(r*.57f)-Z*.058f,P(r*.35f,r*.1f,.012f),j%2==0?teal:brass,5,q);
        }
    }
    static void Candle(Form f,Vector3 p){
        f.Tube(p-U*.19f,p+U*.21f,.097f,amber,3,8,.146f);
        foreach(int s in Both){
            f.Tube(p+P(.1f*s,-.2f,-.065f),p+P(.136f*s,.21f,-.065f),.016f,ink,1,5);
            f.Tube(p+U*(.21f*s),p+U*(.25f*s),.164f,ink,1,8);
        }
        f.Tube(p+U*.25f,p+U*.35f,.175f,copper,1,8,.034f);
        f.Tube(p+U*.35f,p+U*.53f,.023f,ink,1);
    }

    static void Machinery(){
        var f=new Form();
        f.Box(0,.89f,.16f,1.29f,3.77f,.26f,ink);
        f.Box(0,1.24f,.007f,1.16f,2.58f,.08f,teal);
        f.Box(0,1.26f,-.065f,1.08f,2.25f,.082f,blue);
        foreach(int s in Both){
            float x=s*.236f;
            f.Box(s*.599f,1.29f,-.08f,.055f,2.68f,.11f,brass,1);
            f.Box(x,1.24f,-.14f,.282f,1.9f,.066f,ink);
            f.Box(x,1.24f,-.18f,.028f,1.83f,.043f,brass,1);
            for(int i=0;i<=12;i++){
                bool big=i%6==0;
                f.Box(s*(big?.446f:.49f),.42f+i*.1375f,-.188f,big?.19f:.079f,big?.04f:.021f,.031f,big?cream:stone);
            }
            for(int i=0;i<(s==1?2:1);i++)f.Box(x+(s==1?(i-.5f)*.072f:0),2.36f,-.153f,.043f,.164f,.072f,s<0?0xffad48:0x4bf6ff,5);
            f.Tube(P(.59f*s,-2.75f,.15f),P(.59f*s,.16f,.15f),.069f,copper,1);
        }
        f.Box(0,.11f,-.152f,1.31f,.088f,.122f,brass,1);
        f.Ring(P(0,2.58f,.12f),.622f,.105f,brass,1,0,180,18,.22f);
        f.Bead(P(0,2.6f,.076f),.348f,ink,1);
        f.Bead(P(0,2.63f,-.012f),.107f,brass);
        f.Store("Exchange");
        f=new Form();f.B(P(0,0,-.076f),P(.48f,.047f,.044f),cream);f.Store("Balance");
        n.gauges=Group(n.transform,"Transfer | witness",Pool+P(2.06f,3.05f,14.53f),Y(21));
        n.gauges.localScale=P(.96f,.78f,.94f);
        Put("Exchange",n.gauges,O);
        n.needle=Put("Balance",n.gauges,P(0,2.63f,0));
        n.needles=new Transform[2];
        for(int i=0;i<2;i++){
            f=new Form();
            int tint=i==0?0xff9f35:0x45fcf5;
            f.Box(0,0,-.22f,.323f,.17f,.08f,tint,5);
            f.Box(0,0,-.271f,.32f,.024f,.017f,cream);
            f.Bead(P(0,0,-.281f),.047f,brass);
            f.Store("Float"+i);n.needles[i]=Put("Float"+i,n.gauges,O);
        }
        f=new Form();
        foreach(int s in Both){
            f.Tube(P(s*4.1f,-1.2f,0),P(s*4.1f,3.69f,0),.123f,copper,1);
            f.Tube(P(s*4.1f,3.69f,0),P(s*3.56f,3.69f,0),.13f,teal,1);
            for(int j=0;j<7;j++){
                f.Tube(P(s*4.1f,j*.5f,0),P(s*4.1f,j*.5f+.075f,0),.164f,j%3==0?brass:cream,1);
            }
            f.Box(s*3.28f,3.71f,0,.56f,.17f,.22f,brass,1);
            f.Box(s*1.41f,1.26f,0,.079f,4.28f,.09f,teal);
            for(int j=0;j<=12;j++)f.Box(s*1.41f,.25f*j-.205f,-.062f,j%6==0?.22f:.104f,.04f,.048f,j%6==0?vermilion:cream);
        }
        f.Store("DraftPosts");
        foreach(float z in new[]{1.1f,6.41f,11.81f})Put("DraftPosts",n.transform,Pool+Z*z);
        for(int j=0;j<3;j++){
            f=new Form();
            foreach(int s in Both){
                f.Tube(P(s*1.167f,-.058f,-2.92f),P(s*1.167f,-.058f,2.92f),.045f,copper,1);
                for(int i=0;i<13;i++){
                    f.Box(s*1.08f,.01f,-2.79f+i*.46f,.165f,.017f,.427f,i%2==0?cream:j==0?amber:teal);
                    f.Bead(P(s*1.169f,.016f,-2.79f+i*.46f),.024f,copper);
                }
            }
            f.Box(0,.011f,1.5f,.87f,.016f,.44f,teal);
            for(int k=0;k<=j;k++)f.Box((k-j*.5f)*.117f,.026f,1.5f,.045f,.014f,.24f,j==0?amber:cream);
            f.Store("Bridge"+j);
            var t=Put("Bridge"+j,n.transform,Pool+P(0,3,3+j*6));
            if(j<2){
                // Keep the new deck trim in sync with the original colliders even when inactive.
                n.deck[j]=t;
            }else t.position+=Z*1.81f;
        }
        // The dry line is independent of the rotating bearing.
        n.harbor=Group(n.transform,"Plumb line",Port);
        f=new Form();
        foreach(int s in Both){
            f.Box(3.49f*s,1.15f,-.74f,2.47f,.064f,.072f,cream,5);
            f.Box(3.49f*s,1.08f,-.74f,2.47f,.059f,.084f,vermilion);
            f.Box(s*3.49f,.66f,-.7f,.154f,3.6f,.19f,blue);
            for(int j=0;j<=10;j++)f.Box(s*3.49f,.16f+.185f*j,-.82f,j%5==0?.49f:.249f,.037f,.06f,brass,1);
            f.Tube(P(s*4.72f,-.6f,0),P(s*4.72f,7.77f,0),.133f,copper,1);
            f.Ring(P(s*2.16f,7.6f,.3f),.238f,.089f,brass);
        }
        f.Ring(P(0,3.8f,.39f),4.41f,.118f,teal,1,0,360,72,.16f);
        for(int i=0;i<48;i++){
            var q=Angle(i*7.5f);var a=P(0,3.8f,.34f)+q*X*4.41f;
            f.B(a,P(i%6==0?.35f:.142f,.055f,.075f),i%6==0?cream:brass,1,q);
        }
        f.Store("FixedDatum");Put("FixedDatum",n.harbor,O);
        f=new Form();f.Box(0,-3.64f,-.32f,.193f,.46f,.105f,brass,1);
        f.Bead(P(0,-3.88f,-.4f),.157f,vermilion);
        f.Store("Gravity");n.plumb=Put("Gravity",n.harbor,P(0,3.8f,0));
        f=new Form();f.Tube(O,Z,.027f,brass,1,7);
        f.Store("Fall");n.lines=new[]{Put("Fall",n.harbor,O),Put("Fall",n.harbor,O)};
        f=new Form();f.Bead(O,.088f,0x8dffff,4);f.Store("Spray");
        f=new Form();f.Tube(-U*.06f,-U*.28f,.097f,brass,1,12,.136f);
        f.Store("Spout");n.release=Put("Spout",n.harbor,P(3.95f,3.85f,-.97f));
        n.drops=Enumerable.Range(0,4).Select(i=>Put("Spray",n.release,O)).ToArray();
    }

    static void Window(Form f,float x,float y,int color,bool broken=false){
        f.Box(x,y,-.075f,1.43f,2.12f,.15f,stone);
        f.Box(x,y,-.161f,1.26f,1.98f,.072f,ink);
        f.Box(x,y,-.214f,.96f,1.74f,.055f,blue);
        foreach(int s in Both){
            f.Box(x+s*.538f,y,-.25f,.099f,1.88f,.077f,color);
            f.Box(x,y+s*.915f,-.25f,1.15f,.084f,.077f,color);
            f.Box(x+s*.871f,y,-.16f,.53f,1.85f,.105f,color);
            for(int j=0;j<12;j++){
                if(broken&&s>0&&j>=5&&j<=7)continue;
                f.B(P(x+.87f*s,y-.778f+j*.14f,-.23f),P(.447f,.129f,.061f),j%2==0?color:teal,0,Quaternion.Euler(-17,0,0));
            }
            for(int j=0;j<2;j++)f.Box(x+.876f*s,y-.671f+j*1.34f,-.28f,.46f,.037f,.045f,brass,1);
        }
        f.Box(x,y,-.27f,.052f,1.83f,.05f,lime);
        f.Box(x,y+.146f,-.27f,1.1f,.055f,.05f,lime);
        f.Box(x,y-1.036f,-.18f,1.59f,.134f,.538f,cream);
        f.Box(x,y+1.128f,-.08f,1.65f,.121f,.436f,cream);
    }
    static void Tiles(Form f,float y,float width){
        f.Box(0,y,.97f,width,.185f,2.52f,tile);
        for(int j=0;j<32;j++){
            float x=(j-15.5f)*width/32;
            f.Tube(P(x,y,-.42f),P(x,y+.326f,1.96f),width/62,j%3==0?sand:tile,0,7);
        }
        f.Box(0,y-.17f,-.133f,width-.13f,.176f,.21f,lime);
    }
    static void Awning(Form f,int color){
        for(int i=0;i<13;i++){
            float x=(i-6)*.394f;int dye=i%2==0?color:cream;
            f.B(P(x,3.42f,-.94f),P(.398f,.047f,1.98f),dye,0,Quaternion.Euler(-18,0,0));
            f.Box(x,3.006f,-1.878f,.395f,.237f,.043f,dye);
            f.Bead(P(x,2.926f,-1.88f),.194f,dye,0);
        }
        foreach(int i in Both){
            f.Tube(P(2.376f*i,2.14f,-.15f),P(2.376f*i,3.058f,-1.86f),.038f,copper,1);
            f.Tube(P(i*2.376f,3.676f,-.15f),P(i*2.376f,3.058f,-1.86f),.038f,brass,1);
        }
    }
    static void Bistro(Form f,Vector3 p){
        f.Tube(p,p+.075f*U,.253f,ink,1,16,.18f);
        f.Tube(p,p+.691f*U,.06f,copper,1,14,.044f);
        f.Tube(p+.67f*U,p+.752f*U,.504f,brass,1,32);
        f.Tube(p+.749f*U,p+.769f*U,.472f,cream,5,32);
        var cup=p+P(.091f,.775f,-.146f);
        f.Tube(cup,cup+U*.016f,.133f,teal,5,18);
        f.Tube(cup+U*.016f,cup+U*.135f,.057f,lime,5,16,.082f);
        f.Tube(cup+U*.136f,cup+U*.138f,.069f,0x472919,0,14);
        f.Ring(cup+P(.092f,.081f,0),.035f,.012f,cream,5,0,360,12);
        f.B(cup+P(-.235f,.012f,-.041f),P(.13f,.016f,.198f),stone,0,Y(13));
        foreach(int s in Both){
            var a=p+X*.765f*s-Z*.09f;
            f.Tube(a+.39f*U,a+.44f*U,.217f,tile,0,16);
            foreach(int j in Both){
                f.Tube(a+P(s*.194f,0,j*.158f),a+P(s*.229f,.821f,j*.158f),.029f,teal);
                f.Tube(a+P(-s*.163f,0,j*.158f),a+P(-s*.128f,.403f,j*.132f),.025f,teal);
            }
            for(int k=0;k<2;k++)f.Box(a.x+.221f*s,.679f+k*.122f,a.z,.047f,.087f,.397f,teal);
        }
    }
    static void Linen(Form f,Vector3 p,bool tear){
        f.Tube(p-X*2.55f,p+X*2.55f,.018f,sand);
        for(int j=-14;j<=14;j++){
            var x=p+X*(j*.129f)+Z*(Mathf.Sin(j*.81f)*.071f);
            for(int i=0;i<12;i++){
                if(tear&&Mathf.Abs(j-3)<4&&i>=4&&i<=7)continue;
                var y=x-U*(.093f+i*.181f)+Z*(Mathf.Sin(.5f*i)*.09f);
                f.B(y,P(.154f,.211f,.126f),i==10?vermilion:j%5==0?lime:cream,2,Q,i/13f);
            }
            if(j%6==0)f.B(x-Z*.088f,P(.062f,.17f,.054f),copper);
        }
    }
    static void Row(int id){
        int color=id==0?teal:id==1?blue:0x348983;
        var f=new Form();
        f.Box(0,4.02f,1.924f,6.68f,8.16f,3.87f,id==1?0xf4d6ac:lime);
        for(int i=0;i<=2;i++)f.Box(0,3.64f*i+.226f,-.05f,6.77f,.183f,.18f,stone);
        foreach(int s in Both){
            Window(f,1.54f*s,5.61f,color,id==1&&s<0);
            f.Box(1.6f*s,4.45f,-.44f,2.82f,.179f,1.06f,cream);
            for(int j=-5;j<=5;j++)f.Box(1.6f*s+j*.239f,4.96f,-.89f,.036f,.98f,.036f,blue,1);
            f.Box(1.6f*s,5.423f,-.89f,2.52f,.069f,.089f,brass,1);
            f.Box(s*2.915f,1.61f,-.22f,.273f,3.29f,.37f,cream);
            f.Box(s*2.915f,.303f,-.26f,.455f,.62f,.48f,stone);
            f.Box(s*2.915f,3.18f,-.25f,.469f,.22f,.48f,stone);
            if(id!=1)Plant(f,P(s*1.99f,4.58f,-.91f),id*45+s,51,.684f);
        }
        Tiles(f,8.12f,7.01f);
        f.Box(0,1.351f,-.158f,1.741f,2.74f,.33f,ink);
        for(int j=-4;j<=4;j++)f.Box(.169f*j,1.34f,-.345f,.16f,2.656f,.076f,id==0?vermilion:color);
        f.Box(0,1.835f,-.403f,1.16f,1.17f,.079f,blue,5);
        foreach(int j in Both){
            f.Box(0,1.83f+j*.563f,-.45f,1.166f,.055f,.061f,stone);
            f.Box(j*.55f,1.835f,-.45f,.048f,1.14f,.061f,stone);
            f.Box(j*1.81f,1.69f,-.137f,1.43f,1.899f,.277f,color);
            for(int k=-1;k<=1;k++)f.Box(j*1.81f+.416f*k,1.69f,-.311f,.371f,1.627f,.082f,ink,5);
            f.Box(j*1.81f,.71f,-.31f,1.59f,.146f,.47f,cream);
        }
        f.Bead(P(.601f,1.027f,-.45f),.062f,brass);
        Sun(f,P(-1.033f,1.57f,-.421f),.185f);
        f.Box(2.621f,2.74f,-.614f,.073f,.067f,1.231f,copper,1);
        Candle(f,P(2.621f,2.217f,-1.108f));
        if(id==0){
            Awning(f,teal);Bistro(f,P(.91f,0,-1.46f));Pot(f,P(-2.24f,0,-.85f),.364f,54);
            Sun(f,P(-1.792f,1.76f,-.416f),.511f);
        }else if(id==1){
            Linen(f,P(0,6.736f,-1.02f),true);
            for(int i=0;i<3;i++)f.Box(-1.676f,.102f+i*.168f,-.86f,1.05f,.151f,.729f,i==1?teal:cream);
            f.Tube(P(1.6f,0,-1.05f),P(1.6f,.669f,-1.05f),.37f,sand,0,16,.52f);
            for(int i=0;i<6;i++)f.Tube(P(1.6f,.09f*i+.102f,-1.05f),P(1.6f,.09f*i+.139f,-1.05f),.408f+i*.021f,copper,0,16);
        }else{
            f.Box(0,10.56f,1.52f,3.81f,5.57f,3.93f,cream);
            f.Box(0,12.78f,1.52f,4.35f,.296f,4.42f,stone);
            for(int i=0;i<5;i++)f.Tube(P(0,13+i*.494f,1.52f),P(0,13.5f+i*.494f,1.52f),2.1f-i*.346f,teal,5,20,1.78f-i*.346f);
            f.Bead(P(0,10.46f,-.55f),1.51f,blue);f.Bead(P(0,10.46f,-.62f),1.3f,cream,5);
            for(int i=0;i<12;i++){
                var q=Angle(i*30);
                f.B(P(0,10.46f,-.669f)+q*X*1.114f,P(.21f,.065f,.056f),teal,0,q);
            }
            f.B(P(.338f,10.641f,-.72f),P(.913f,.077f,.071f),ink,1,Angle(28));
            f.B(P(-.346f,10.67f,-.739f),P(1.21f,.064f,.046f),ink,1,Angle(-31));
            f.Bead(P(0,10.46f,-.792f),.114f,brass);
            f.Ring(P(0,2.715f,-.178f),1.077f,.235f,stone,0,0,180,15,.55f);
            Pot(f,P(2.34f,0,-.915f),.41f,98);
        }
        f.Store("Rione"+id);
    }

    static void Street(){
        n.town=Group(n.transform,"Sea bed | the same three doors",O);
        for(int i=0;i<3;i++){
            Row(i);
            Put("Rione"+i,n.transform,P(-175+10*i,3.3f,.22f),Y(180));
            Put("Rione"+i,n.town,Coast(169.64f+i*10.42f,-29,-5.52f),CoastQ*Y(-90),true);
        }
        var f=new Form();
        f.Box(0,3,.36f,4.45f,6.69f,1,cream);
        Window(f,0,4.45f,teal,true);
        f.Box(0,2.611f,-.236f,4.51f,.161f,.28f,stone);
        f.Box(0,1.21f,-.26f,1.81f,2.57f,.29f,teal);
        for(int k=0;k<7;k++)f.Box((k-3)*.228f,1.21f,-.43f,.205f,2.48f,.068f,blue);
        Sun(f,P(1.191f,1.627f,-.231f),.243f);
        f.Box(-1.429f,2.84f,-.455f,.08f,.071f,1.041f,copper);
        Candle(f,P(-1.429f,2.313f,-.841f));
        Tiles(f,6.28f,4.77f);
        Pot(f,P(-1.03f,0,-.627f),.33f,210);
        f.Store("Portico");
        f=new Form();
        foreach(int s in Both){
            f.Box(2.06f*s,2.29f,0,.44f,5.4f,.559f,lime);
            f.Box(2.06f*s,3.194f,0,.591f,.238f,.693f,stone);
            f.Box(2.06f*s,1.1f,0,.516f,.221f,.641f,teal);
            f.Box(2.06f*s,.591f,0,.558f,1.022f,.655f,stone);
        }
        f.Ring(P(0,3.274f,0),2.06f,.422f,lime,0,0,180,21,.579f);
        f.Ring(P(0,3.274f,0),1.85f,.084f,tile,0,0,180,21,.613f);
        f.Box(0,5.34f,0,.39f,.62f,.733f,stone);
        Candle(f,P(0,4.606f,0));Plant(f,P(1.36f,4.938f,-.08f),7347,83,.994f);
        f.Store("LanternArch");
        f=new Form();
        Pot(f,O,.322f,140);Pot(f,P(.59f,0,.276f),.212f,8);
        f.Store("OrangeTree");
        f=new Form();Linen(f,O,false);f.Store("Drying");
        foreach(float x in new[]{-185,-145,-135})Put("Portico",n.transform,P(x,3.31f,.73f),Y(180));
        foreach(int i in new[]{0,1,2,3}){
            float z=131-i*11;
            Put(i==1?"Rione1":"Portico",n.transform,P(26.29f,6.3f,z),Y(-90));
            Put("LanternArch",n.transform,P(30,6.31f,z-3.91f),Y(180));
            Put("Drying",n.transform,P(28.24f,11.62f,z-1.422f),Y(181));
        }
        foreach(float x in new[]{47,68,88}){
            Put("LanternArch",n.transform,P(x,6.3f,84),Y(90));
            Put("OrangeTree",n.transform,P(x+.9f,6.3f,85.67f));
        }
        for(int j=0;j<6;j++){
            float z=85+j*9.7f;
            Put(j%3==1?"Rione0":"Portico",n.transform,P(-215.6f,3.3f,z),Y(-90));
            Put(j%2==1?"Rione1":"Portico",n.transform,P(-208.45f,3.3f,z-2),Y(90));
        }
        // Frames facing downhill are outside the 3.05 m promenade.
        foreach(float z in new[]{41,56,73}){
            Put("LanternArch",n.transform,P(-212,3.31f,z),Y(180));
            Put("Portico",n.transform,P(-215.59f,3.3f,z-.75f),Y(-90));
            Put("OrangeTree",n.transform,P(-210.29f,3.3f,z-.6f));
        }
        Put("OrangeTree",n.transform,Home+P(-1.376f,.014f,-1.301f));
        Put("OrangeTree",n.transform,P(-15.85f,6.31f,162.09f));
        Put("OrangeTree",n.transform,Bay+P(-3.01f,0,-1.22f));
        Put("OrangeTree",n.transform,Bay+P(3.47f,0,-1.017f));
        Put("Drying",n.transform,Home+P(-2.04f,3.98f,-4.44f),Y(162)).localScale=P(.82f,.94f,1);
        Put("LanternArch",n.transform,Home+P(0,-.22f,-2.6f),Y(180));
        Put("Rione2",n.transform,P(-219.3f,17.5f,126),Y(-68));
        f=new Form();
        foreach(int s in Both){
            f.Box(1.51f*s,2.57f,.091f,.079f,.066f,.99f,brass);
            Candle(f,P(1.51f*s,2.04f,.3f));
        }
        Sun(f,P(-1.566f,1.34f,.159f),.194f);
        f.Store("Porch");
        Put("Porch",n.transform,Home+P(0,0,-1.7f),Y(180));
        f=new Form();
        for(int j=0;j<16;j++){
            float x=j*.177f;
            f.Tube(P(x,0,0),P(x+.07f,.189f,0),.063f,0x6a7656,0,7,.034f);
            f.Tube(P(x,.179f,0),P(x,.25f,0),.086f,stone,0,7,.055f);
        }
        f.Store("Crust");
        for(int j=0;j<3;j++){
            var root=Group(n.town,"Silt",Coast(169.64f+j*10.42f,-29,-5.52f),CoastQ*Y(-90));
            Put("Crust",root,P(-2.78f,.016f,-.482f),Q,true);
        }
    }
    static void Quarter(){
        // Set back the second row behind the three addresses. Keep the original meshes and layers.
        var quay=Obj.FindFirstObjectByType<Harbour>().city.transform;
        var reflow=new List<Transform>();var sizes=new List<Vector3>();var revisions=new List<Vector3>();
        foreach(Transform t in quay){
            if(!t.name.StartsWith("Quay",StringComparison.Ordinal))continue;
            var pos=Quaternion.Inverse(CoastQ)*(t.position-Coast(0,0));
            if(Mathf.Abs(pos.x)>11.5f)continue;
            if(pos.x<0&&pos.z>163&&pos.z<197){
                var r=t.GetComponent<Renderer>();hidden.Add(r);r.enabled=false;
                continue;
            }
            float h=pos.z>119&&pos.z<135?.79f:pos.z>240&&pos.z<260?.86f:pos.z>311&&pos.z<331?.81f:1;
            if(h>.99f)continue;
            reflow.Add(t);sizes.Add(t.localScale);revisions.Add(Vector3.Scale(t.localScale,P(1,h,1)));
        }
        n.blocks=reflow.ToArray();n.former=sizes.ToArray();
        n.revised=revisions.ToArray();
        for(int i=0;i<n.blocks.Length;i++)n.blocks[i].localScale=n.revised[i];
        Debug.Log("ATT_P10_QUAY stepped="+n.blocks.Length);
        var side=new Form();
        side.Box(0,2.51f,1.5f,4.1f,5.32f,3.18f,lime);
        side.Box(0,1.13f,-.124f,2.39f,2.29f,.112f,blue);
        side.Bead(P(0,2.26f,-.162f),1.19f,blue,0);
        side.Ring(P(0,2.26f,-.231f),1.29f,.246f,stone,0,0,180,17,.385f);
        side.Ring(P(0,2.26f,-.246f),1.154f,.046f,teal,0,0,180,17,.39f);
        foreach(int i in Both){
            side.Box(1.271f*i,1.12f,-.267f,.262f,2.26f,.379f,stone);
            side.Box(1.271f*i,2.23f,-.253f,.359f,.163f,.502f,cream);
        }
        for(int j=-6;j<=6;j++){
            float height=2.24f+Mathf.Sqrt(1.30f-.028f*j*j);
            side.Box(j*.167f,height/2,-.258f,.028f,height,.064f,ink,1);
        }
        side.Box(0,.67f,-.279f,2.24f,.066f,.083f,copper,1);
        side.Box(0,2.24f,-.279f,2.24f,.073f,.083f,copper,1);
        side.Box(0,4.89f,-.21f,4.07f,.145f,.655f,stone);
        side.Box(0,5.19f,-.053f,4.06f,.206f,.83f,tile);
        for(int j=0;j<6;j++)Plant(side,P(-.94f+j*.072f,5.32f-.229f*j,-.57f),51+j,20,.31f);
        side.Store("SaltGate");
        for(int i=0;i<4;i++){
            float d=164.43f+10.42f*i;
            var gate=Put("SaltGate",n.town,Coast(d,-29,-6.72f),CoastQ*Y(-90),true);
            if(i==0||i==3)gate.localScale=P(1.03f,.919f,1);
        }
        // Low walls catch the sun. Staggered shutters stay clear of the promenade.
        var f=new Form();
        f.Box(0,1.45f,.21f,4.43f,3.12f,.4f,stone);
        f.Box(0,1.48f,-.063f,4.22f,2.75f,.157f,lime);
        f.Box(0,2.98f,-.051f,4.54f,.21f,.497f,cream);
        f.Box(0,.242f,-.136f,4.47f,.391f,.268f,sand);
        Window(f,.29f,1.684f,teal,true);
        f.Tube(P(-1.78f,0,-.22f),P(-1.78f,3.39f,-.22f),.072f,copper,1);
        for(int j=0;j<3;j++)f.Tube(P(-1.78f,.32f+j*1.1f,-.22f),P(-1.78f,.43f+j*1.1f,-.22f),.103f,brass,1);
        Plant(f,P(.084f,3.07f,-.132f),309,65,1.05f);
        for(int j=0;j<5;j++)Plant(f,P(-1.34f+j*.106f,2.71f-j*.23f,-.307f),15+j,13,.23f);
        f.Store("Garden");
        f=new Form();
        f.Box(0,-.175f,1.22f,10.35f,.329f,3.29f,stone);
        for(int j=0;j<17;j++){
            f.Box((j-8)*.606f,-.028f,1.22f,.591f,.036f,3.29f,j%2==0?lime:stone);
        }
        f.Store("TerraceFloor");
        for(int i=0;i<3;i++)Put("TerraceFloor",n.transform,P(-175+i*10,3.3f,.22f));
        f=new Form();
        foreach(int s in Both){
            f.Box(s*2.939f,-1.501f,0,2.92f,3.041f,9.875f,stone);
            f.Box(s*2.939f,.033f,0,2.92f,.086f,9.875f,lime);
        }
        f.Store("HomeShade");
        for(int j=0;j<6;j++){
            float z=65-j*9.71f;
            int s=j%2==0?1:-1;
            Put("Garden",n.transform,P(-212+s*2.84f,3.31f,z),Y(90*s));
            Put("HomeShade",n.transform,P(-212,3.31f,z),Q);
        }
        foreach(float z in new[]{137,115,96}){
            Put("Garden",n.transform,P(33.41f,6.3f,z),Y(90));
            Put("OrangeTree",n.transform,P(31.75f,6.3f,z+.76f));
        }
        foreach(int s in Both){
            Put("Garden",n.transform,P(-212+2.63f*s,32.96f,149.53f),Y(s*90));
            Put("Portico",n.transform,P(-212+3.8f*s,26.9f,142.8f),Y(s*90));
        }
        // A recurring hand-laid sun points toward each red threshold.
        f=new Form();
        for(int i=0;i<2;i++)for(int j=0;j<32;j++){
            var q=Y(360*j/32f);
            f.B(q*X*(.607f+i*.105f),P(.092f,.012f,.108f),i==0?teal:j%2==0?tile:stone,0,q);
        }
        for(int i=0;i<12;i++){
            var q=Y(30*i);
            f.B(q*X*.376f,P(.291f,.012f,.064f),i%2==0?teal:brass,0,q);
        }
        f.Tube(O,U*.016f,.143f,vermilion,5,18);
        f.Store("SunPath");
        foreach(var p in new[]{P(-212,3.329f,62),P(-208,3.329f,4.1f),P(-174.08f,3.329f,4),P(-128,3.329f,5.68f),
            P(0,6.334f,161.94f),P(30,6.334f,161.47f),P(31.92f,6.334f,84),P(165,24.034f,84)})
            Put("SunPath",n.transform,p);
        foreach(float d in new[]{169.64f,180.06f,190.48f})Put("SunPath",n.town,Coast(d,-28.974f,-1.3f),CoastQ,true);
        f=new Form();
        // Wall-mounted guidepost and mooring eye, readable in silhouette.
        f.Box(0,1.11f,0,.125f,2.44f,.113f,teal);
        f.Box(0,2.354f,0,.21f,.13f,.21f,brass,1);
        f.Box(0,1.943f,0,.628f,.579f,.093f,blue);
        Sun(f,P(0,1.943f,-.06f),.26f);
        f.Ring(P(0,.61f,-.135f),.14f,.042f,brass);
        f.Store("Bollard");
        Put("Bollard",n.transform,P(-209.54f,3.3f,4.4f),Y(180));
        Put("Bollard",n.transform,P(-129.33f,3.3f,5.73f),Y(90));
        Put("Bollard",n.transform,P(30.9f,6.3f,165.48f),Y(65));
        Put("Bollard",n.transform,P(28.67f,6.3f,83.8f),Y(180));
        // Terraces on the cliff above the mirror cove.
        f=new Form();f.Box(0,-8,0,8.99f,16.03f,4.23f,stone);f.Store("Outcrop");
        foreach(int s in Both){
            for(int j=0;j<4;j++){
                var pos=Bay+P(s*(14.62f+j*5.24f),j*1.749f+1.32f,39.4f+j*5.88f);
                Put("Outcrop",n.transform,pos+P(-s*2.01f,0,1.75f),Y(s*19));
                Put("Portico",n.transform,pos,Y(s*19));
                Put("Garden",n.transform,pos+P(-s*4.17f,.13f,0),Y(s*19));
            }
        }
    }
    static void Landing(){
        n.flight=Group(n.transform,"Twin galleries",O);
        var f=new Form();
        foreach(int s in Both){
            f.Box(1.24f*s,1.045f,0,.277f,2.143f,.36f,lime);
            f.Box(1.24f*s,.32f,0,.332f,.655f,.462f,stone);
            f.Box(1.24f*s,.646f,0,.35f,.062f,.484f,brass,1);
            f.Box(1.24f*s,1.933f,0,.33f,.194f,.46f,vermilion);
            f.Box(1.24f*s,2.069f,0,.36f,.096f,.484f,brass,1);
        }
        f.Ring(P(0,2.02f,0),1.24f,.206f,lime,0,0,180,21,.32f);
        f.Ring(P(0,2.02f,0),1.356f,.053f,brass,1,0,180,21,.365f);
        f.Box(0,3.264f,0,.264f,.331f,.411f,stone);
        Sun(f,P(0,3.246f,-.237f),.116f);
        f.Store("TwinArch");
        foreach(bool reverse in new[]{false,true})foreach(float u in new[]{.19f,.77f}){
            var a=reverse?Coast(381.12f,-3):Coast(10.28f,23);
            var b=reverse?Coast(374,-5.4f):Coast(16,25.4f);
            Put("TwinArch",n.flight,Vector3.Lerp(a,b,u),Quaternion.LookRotation(reverse?-Axis:Axis));
        }
        f=new Form();
        foreach(int s in Both){
            f.Box(1.153f*s,1.376f,0,.174f,2.8f,.245f,teal);
            f.Box(0,1.416f+s*1.193f,0,2.34f,.154f,.245f,teal);
            f.Box(.992f*s,1.386f,0,.037f,2.432f,.227f,brass,1);
        }
        Sun(f,P(0,1.635f,-.14f),.41f);
        f.Box(0,.54f,-.039f,1.965f,.052f,.141f,brass,1);
        f.Ring(P(.624f,1.025f,-.22f),.115f,.031f,brass);
        f.Store("SunDoor");
        Put("SunDoor",n.flight,Coast(18.105f,25.4f),CoastQ);
        Put("SunDoor",n.flight,Coast(384.64f,-3),CoastQ);
    }

    [MenuItem("ATT/P10/Generate Saltwind")]
    public static void Generate(){
        var scene=EditorSceneManager.OpenScene(Root+"ATT_P9_Tideglass.unity");
        if(!EditorSceneManager.SaveScene(scene,Path))throw new Exception(Path);
        c=Obj.FindFirstObjectByType<Harbour>().stage.coast.west.chapter;
        n=c.salt=new GameObject("Saltwind | B13").AddComponent<Saltwind>();
        hidden=new List<Renderer>();library.Clear();tris=0;
        var path=Dir+"Littoral.mat";
        var shader=AssetDatabase.LoadAssetAtPath<Shader>(Dir+"Littoral.shader");
        surface=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!surface){surface=new Material(shader);AssetDatabase.CreateAsset(surface,path);}
        surface.SetTexture("_Grain",AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"P5/Grain.asset"));
        EditorUtility.SetDirty(surface);
        foreach(var t in Obj.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include,FindObjectsSortMode.None)){
            if(!t.enabled)continue;
            var relative=Quaternion.Inverse(CoastQ)*(t.transform.position-Coast(0,0));
            bool clear=t.gameObject.layer==18&&relative.x<0&&relative.x> -12&&relative.z>163&&relative.z<197
                       &&(t.name=="Fluted"||t.name=="Amphora"||t.name=="Tangle"||t.name=="Limpets");
            if(t.name=="Bougainvillea"&&t.gameObject.layer==18&&Mathf.Abs(relative.x)<11.5f){
                float d=relative.z;
                if((relative.x<0&&d>163&&d<197)||(d>119&&d<135)||(d>240&&d<260)||(d>311&&d<331))clear=true;
            }
            if(clear||t.name=="Linen"&&(t.transform.position-Home).sqrMagnitude<46 ||
                t.transform.IsChildOf(c.nine.passage)&&(t.name=="Pier"||t.name=="Band"||t.name=="Rib"&&t.transform.parent.parent.name=="Twin windows")){
                t.enabled=false;hidden.Add(t);
            }
        }
        Machinery();Street();Landing();Quarter();
        n.replaced=hidden.ToArray();
        if(n.GetComponentsInChildren<Collider>(true).Length!=0)throw new Exception("Art collision");
        int count=n.GetComponentsInChildren<Renderer>(true).Length;
        AssetDatabase.SaveAssets();
        if(!EditorSceneManager.SaveScene(scene,Path))throw new Exception("Save");
        Debug.Log("ATT_P10_KIT meshes="+library.Count+" uniqueTris="+tris+" renderers="+count+" masked="+hidden.Count);
    }
    public static void Release(){
        var list=EditorBuildSettings.scenes.Select(s=>s.path).ToArray();
        Generate();EditorSceneManager.OpenScene(Path);
        var chapter=Obj.FindFirstObjectByType<Harbour>().stage.coast.west.chapter;
        if(!chapter.salt||chapter.salt.deck.Length!=2)throw new Exception("Missing view");
        chapter.Check4();
        var r=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
            target=BuildTarget.StandaloneOSX,scenes=new[]{Path},locationPathName="Builds/ATTReview/ATT_P10_Saltwind.app"});
        if(r.summary.result!=BuildResult.Succeeded||!list.SequenceEqual(EditorBuildSettings.scenes.Select(s=>s.path)))throw new Exception("Build "+r.summary.result);
        Debug.Log("ATT_P10_BUILD "+r.summary.totalSize);
    }
}
}
