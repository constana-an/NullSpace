using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;

public static class ModelCityUnfinishedPlan
{
    const string Prefix="Assets/ModelCityP0/Hero/P3R ";
    const float West=-4.006f,East=4.008f;
    static Vector3 V(float x,float y,float z)=>new(x,y,z);
    static Vector2 X(float x,float z)=>new(x,z);
    static void Need(bool b,string why){if(!b)throw new InvalidOperationException(why);}
    static Transform Find(Transform r,string n)=>r.GetComponentsInChildren<Transform>(true).Single(o=>o.name==n);
    static Transform Root(Transform p,string n,int layer) {
        var a=new GameObject(n).transform;a.SetParent(p,true);a.gameObject.layer=layer;return a;
    }
    static Transform Set(Transform p,string n,Mesh m,Material[] paint,Vector3 at,float scale=1,bool casts=true){
        var a=Root(p,n,p.gameObject.layer);a.position=at;a.localScale=Vector3.one*scale;
        a.gameObject.AddComponent<MeshFilter>().sharedMesh=m;
        var rr=a.gameObject.AddComponent<MeshRenderer>();rr.sharedMaterials=paint;
        rr.shadowCastingMode=casts?ShadowCastingMode.On:ShadowCastingMode.Off;return a;
    }
    static Material Ink(string name,string tint,float emission,Texture2D grain=null){
        ColorUtility.TryParseHtmlString("#"+tint,out var c);
        var m=new Material(Shader.Find("Standard")){name=name,color=c,mainTexture=grain};
        m.SetFloat("_Glossiness",.065f);m.SetFloat("_Metallic",0);
        m.SetColor("_EmissionColor",c*emission);if(emission>0)m.EnableKeyword("_EMISSION");
        AssetDatabase.CreateAsset(m,Prefix+name+".mat");return m;
    }
    static Texture2D Grain(){
        var tex=new Texture2D(256,256,TextureFormat.RGB24,true,false){name="Cotton laid paper irregular threads",filterMode=FilterMode.Trilinear,anisoLevel=4};
        var px=new Color[256*256];for(int y=0;y<256;y++)for(int x=0;x<256;x++){
           float a=x/255f,b=y/255f;
           float c=.82f+.085f*Mathf.PerlinNoise(39*a+.32f,47*b)+.053f*Mathf.PerlinNoise(85*a+43*b,70*b)
               -.031f*Mathf.Pow(Mathf.Max(0,Mathf.Sin(b*32*Mathf.PI+.52f*Mathf.Sin(a*14))),8);
           px[y*256+x]=new Color(c,c,c);
        }
        tex.SetPixels(px);tex.Apply(true);AssetDatabase.CreateAsset(tex,Prefix+"laid cotton and wood pulp.asset");return tex;
    }
    sealed class Geo {
        readonly List<Vector3> vertices=new();readonly List<Vector2> uvs=new();
        readonly List<int>[] ix;
        public Geo(int materials){ix=Enumerable.Range(0,materials).Select(_=>new List<int>()).ToArray();}
        public void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int m,Vector3 facing,bool doubleSided=false,float uv=.75f){
            if(Vector3.Dot(Vector3.Cross(b-a,c-a),facing)<0){var s=b;b=d;d=s;}
            int n=vertices.Count;
            vertices.AddRange(new[]{a,b,c,d});
            var axis=Mathf.Abs(facing.y)>.9f?Vector3.forward:Vector3.up;
            var u=Mathf.Abs(facing.x)>.9f?Vector3.forward:Vector3.right;
            uvs.AddRange(new[]{a,b,c,d}.Select(v=>X(Vector3.Dot(v,u)*uv,Vector3.Dot(v,axis)*uv)));
            ix[m].AddRange(new[]{n,n+1,n+2,n,n+2,n+3});
            if(doubleSided){Q(a,d,c,b,m,-facing,false,uv);}
        }
        public void Draw(Vector2 a,Vector2 b,float width,int slot,Func<Vector2,Vector3> map){
            Vector2 d=b-a;if(d.sqrMagnitude<.00000001f)return;
            Vector2 ortho=X(-d.y,d.x).normalized*width*.5f;
            int n=Mathf.Clamp(Mathf.CeilToInt(d.magnitude*9),2,95);
            for(int i=0;i<n;i++){
                var k=Vector2.Lerp(a,b,i/(float)n);var l=Vector2.Lerp(a,b,(i+1)/(float)n);
                Q(map(k-ortho),map(k+ortho),map(l+ortho),map(l-ortho),slot,Vector3.up);
            }
        }
        public Mesh Save(string label){
           var m=new Mesh{name=label};
           if(vertices.Count>65534)m.indexFormat=IndexFormat.UInt32;
           m.SetVertices(vertices);m.SetUVs(0,uvs);m.subMeshCount=ix.Length;
           for(int i=0;i<ix.Length;i++)m.SetTriangles(ix[i],i);
           m.RecalculateBounds();m.RecalculateNormals();AssetDatabase.CreateAsset(m,Prefix+label+".asset");return m;
        }
    }
    // Shared geometry, not mirrored textures: use the exact same cut, contour, rust seam and exposed plies
    // on the bench and on both sides of the live canyon. The air between the papers remains genuinely empty.
    static float Lip(float z,int side) {
        float shoulder=.14f*Mathf.Pow(Mathf.Clamp01((Mathf.Abs(z)-.71f)/1.35f),1.5f);
        float rip=.012f+.038f*Mathf.Pow(Mathf.Sin(z*12.04f),2)+.021f*Mathf.Pow(Mathf.Sin(z*31.7f),2);
        return (side<0?West:East)+side*(shoulder+rip);
    }
    static float Face(float x,float z,int side){
        float u=side<0?Mathf.Clamp01((x+8.05f)/4f):Mathf.Clamp01((x-East)/4.12f);
        float w=Mathf.Clamp01((Mathf.Abs(z)-1.12f)/.92f);
        return .0185f+.0011f*Mathf.Sin(x*1.81f+z*4.56f)+w*w*(.068f+.149f*Mathf.Sin(u*2.86f+.14f));
    }
    static Vector3 At(float x,float z,int side,int ink=0)=>V(x,Face(x,z,side)+(ink>0?.0031f+ink*.0005f:0),z);
    static Mesh Cut(int side){
        var g=new Geo(7);
        float off=side<0?-8.06f:8.53f;
        Vector3 P(float u,float v){
            float z=Mathf.Lerp(-2.04f,2.02f,v)+.039f*Mathf.Sin(u*4.6f);
            float back=off+side*.03f*Mathf.Sin(z*10.5f);
            float x=Mathf.Lerp(Lip(z,side),back,u);
            return At(x,z,side);
        }
        const int nu=52,nv=66;
        for(int i=0;i<nu;i++)for(int j=0;j<nv;j++){
            float u=i/(float)nu,w=(i+1)/(float)nu,v=j/(float)nv,f=(j+1)/(float)nv;
            var a=P(u,v);var b=P(w,v);var c=P(w,f);var d=P(u,f);
            g.Q(a,b,c,d,0,Vector3.up);
            if(i==0||i==nu-1||j==0||j==nv-1) {
               var e=i==0?a:i==nu-1?b:j==0?a:d;
               var l=i==0?d:i==nu-1?c:j==0?b:c;
               var normal=i==0?V(-side,0,0):i==nu-1?V(side,0,0):j==0?Vector3.back:Vector3.forward;
               bool central=i==0;
               float tooth=central?.017f*Mathf.Sin(e.z*62f):0;
               var layers=central?new[]{0f,.028f,.068f,.109f,.184f,.244f+tooth}:new[]{0,.018f,.043f};
               for(int k=1;k<layers.Length;k++){
                  var m=k%2==0?2:1;
                  g.Q(e-Vector3.up*layers[k-1],l-Vector3.up*layers[k-1],l-Vector3.up*layers[k],e-Vector3.up*layers[k],m,normal,true);
               }
            }
        }
        void Line(float x0,float z0,float x1,float z1,float width,int k) =>
            g.Draw(X(x0,z0),X(x1,z1),width,k,a=>At(a.x,a.y,side,k));
        float end=side<0?West-.135f:East+.135f;
        float from=side<0?-7.89f:8.38f;
        // Negative space: all graphite and even the guide dashes stop short of the fibres.
        foreach(var z in new[]{-.64f,.64f}) {
            Line(from,z,end,z,.036f,3);Line(from,z+.078f,end,z+.078f,.015f,4);
        }
        // Broad paired clipped plots, asymmetrical one on each shore. These are drawing marks, not arrows.
        foreach(int s in new[]{-1,1}){
            float z=s*(s*side>0?.97f:1.23f);
            float rawZ=s*1.79f;
            float x0=end+side*.57f,x1=end+side*1.18f,x2=end+side*2.76f,x3=end+side*3.23f;
            Line(x0,z,x1,z,.116f,5);Line(x1,z,x1+side*.28f,z+s*.27f,.116f,5);
            Line(x1+side*.28f,z+s*.27f,x2,z+s*.27f,.116f,5);
            Line(x2,z+s*.27f,x2,rawZ,.053f,5);
            Line(x2,rawZ,x3,rawZ,.053f,5);Line(x3,rawZ,x3,z,.053f,5);
            Line(x3,z,x2+side*.06f,z,.038f,4);
            for(int i=0;i<7;i++){
                float x=end+side*(.51f+.42f*i);
                Line(x,rawZ,x-s*.11f,rawZ-s*(i%3==0?.18f:.096f),.025f,4);
            }
            for(int i=0;i<5;i++){
                float x=end+side*(1.55f+.16f*i),u=z+s*.37f;
                Line(x,u,x+side*.132f,u+s*.30f,.018f,4);
            }
        }
        int count=side<0?6:8;
        for(int i=0;i<count;i++){
            float x=end+side*(.33f+.46f*i);
            float tick=i%3==0?.16f:.087f;
            Line(x,-tick,x,tick,.021f,4);
            if(i<count-1)Line(x+.10f*side,0,x+.33f*side,0,.018f,4);
        }
        // A cropped corner kept in the sheet, rather than a separate prop. It leaves the walkable pencil axis clear
        // and turns down the outside of the existing bank. The original underside remains the physical backing.
        int face=side<0?-1:1;
        float edgeZ=face<0?-2.04f:2.02f;
        Vector3 Wing(float u,float progress){
            float x=Mathf.Lerp(end+side*.104f,end+side*2.87f,u);
            float e=edgeZ+.039f*Mathf.Sin(Mathf.InverseLerp(Lip(edgeZ,side),off,x)*4.6f);
            var y=Face(x,e,side);
            float a=progress*Mathf.PI*.48f;
            float flare=(.67f+.14f*Mathf.Sin(u*4.5f))*(1.13f+.17f*Mathf.Sin(u*58)*progress);
            float hanging= .27f+.83f*Mathf.Sin(u*Mathf.PI)*Mathf.Sin(u*Mathf.PI)+.33f*Mathf.Sin(4.2f*u);
            float dx=side*(.031f*Mathf.Sin(u*24)+.22f*(u-.3f)*progress)*progress;
            return V(x+dx,y+flare*Mathf.Sin(a)*.31f-hanging*progress*progress,e+face*flare*Mathf.Sin(a));
        }
        for(int i=0;i<53;i++)for(int j=0;j<21;j++){
            float a=i/53f,b=(i+1)/53f,c=j/21f,d=(j+1)/21f;
            var w=Wing(a,c);var x=Wing(b,c);var y=Wing(b,d);var z=Wing(a,d);
            int band=j<3?0:j>=19?1:i>6&&i<=9&&j>4?5:i>=30&&i<=33&&j>7?3:0;
            g.Q(w,x,y,z,band,Vector3.up,true);
            if(j==20)g.Q(z,y,y-Vector3.up*.072f,z-Vector3.up*.072f,i%3==0?2:1,V(0,0,face),true);
        }
        return g.Save(side<0?"the west half of the torn working plan":"the east half of the torn working plan");
    }
    static Mesh LongSheet(float left,float right,float edge,float y){
        var g=new Geo(7);
        Vector3 P(float u,float v){
            float x=Mathf.Lerp(left,right,u);
            float front=edge-.014f-.18f*Mathf.Pow(Mathf.Sin(u*Mathf.PI*.96f+.09f),1.52f);
            float paperEnd=2.623f+.078f*Mathf.Sin(u*3.72f)+.012f*Mathf.Sin(u*39.6f);
            float span=Mathf.Lerp(paperEnd,front,v);
            float delta=Mathf.Max(0,edge-span);
            float turn=delta<=.017f?delta: .0165f+.028f*(1-Mathf.Exp(-(delta-.017f)*23));
            float yd=delta<=.017f?-.35f*delta:-.0059f-(delta-.017f)*.94f;
            float z=delta>0?edge-turn:span;
            return V(x+.0062f*Mathf.Sin(7.8f*u)*v,y+yd+.0007f*Mathf.Sin(u*16),z);
        }
        for(int i=0;i<84;i++)for(int j=0;j<40;j++){
            float a=i/84f,b=(i+1)/84f,d=j/40f,e=(j+1)/40f;
            var w=P(a,d);var x=P(b,d);var z=P(b,e);var v=P(a,e);
            g.Q(w,x,z,v,i<2||i>=82?1:0,Vector3.up,true,33);
            if(j==39||i==0||i==83){
               var k=j==39?v:i==0?w:x;var t=j==39?z:i==0?v:z;
               g.Q(k,t,t-Vector3.up*.0011f,k-Vector3.up*.0011f,2,Vector3.back,true,33);
            }
        }
        Vector3 Mark(Vector2 q)=>P(q.x,q.y)+Vector3.up*.0014f+Vector3.back*(q.y>.86f?.0012f:0);
        void T(float a,float b,float c,float d,float w,int m)=>g.Draw(X(a,b),X(c,d),w,m,Mark);
        // The front furl ties the individual holders to a single work in progress.
        for(int i=0;i<3;i++) {
            float a=.052f+.335f*i,w=.273f;
            T(a,.626f,a+w,.626f,.007f,3);T(a,.754f,a+w,.754f,.004f,4);
            T(a,.596f,a,.82f,.006f,5);T(a+w,.597f,a+w,.792f,.004f,5);
            for(int j=0;j<12;j++){
                float xx=a+.021f+j*.020f;
                T(xx,.613f,xx,.626f+(j%5==0?.075f:.038f),.0028f,4);
            }
            for(int j=0;j<4;j++)T(a+.12f+j*.015f,.686f,a+.133f+j*.015f,.713f,.003f,4);
        }
        return g.Save("full-size unfinished master drawing hangs over the original table front");
    }
    static Mesh Arriving(RegisterBasis tune){
        // Tactile repeat of the twin iron-oxide pigment guides on the original apron. No icons or possible false support.
        var g=new Geo(7);
        Vector3 W(Vector2 q)=>V(q.x,tune.Y,q.y);
        void Draw(float a,float b,float x,float y,float w,int i)=>g.Draw(X(a,b),X(x,y),w,i,W);
        foreach(int s in new[]{-1,1}) {
            float z=18.0f+s*.94f;
            Draw(23.12f,z,24.33f,z,.078f,5);Draw(24.33f,z,24.63f,z+s*.26f,.078f,5);
            Draw(24.63f,z+s*.26f,28.80f,z+s*.26f,.078f,5);
            Draw(24.88f,z+s*.64f,29.38f,z+s*.64f,.022f,4);
            for(int n=0;n<12;n++){float x=24.89f+.386f*n;Draw(x,z+s*.64f,x-.054f,z+s*(.55f-(n%4==0?.08f:0)),.020f,4);}
        }
        return g.Save("two carried iron-oxide offset traces on the original square");
    }
    readonly struct RegisterBasis {public readonly float Y;public RegisterBasis(float y){Y=y;}}
    static Mesh ArchPaper(){
        var g=new Geo(7);
        // Follows the saved original gallery's elliptical timber arch. Nothing fills the true inner radius.
        // A jag on the left and an untrimmed woven binding preserve the original cut's identifiable shape.
        Vector3 P(float angle,float depth,float inset=0){
            float a=Mathf.Cos(angle),h=Mathf.Sin(angle);
            return V(Mathf.Lerp(1.947f,2.412f,depth)*a+.138f*h,
                    Mathf.Lerp(1.363f,1.877f,depth)*h+.115f*a,
                    .036f*a-inset);
        }
        const int n=45;
        for(int i=0;i<n;i++){
           float u=i/(float)n,v=(i+1)/(float)n;
           float a=Mathf.Lerp(1.28f,2.96f,u),b=Mathf.Lerp(1.28f,2.96f,v);
           float w(float f)=>.175f+.073f*Mathf.Sin(f*26f)+f*.09f;
           float t(float f)=>.87f-.12f*Mathf.Sin(f*16f)+.031f*Mathf.Sin(f*56f);
           g.Q(P(a,w(u),.012f),P(b,w(v),.012f),P(b,t(v),.012f),P(a,t(u),.012f),5,Vector3.back,true);
           g.Q(P(a,w(u),.013f),P(b,w(v),.013f),P(b,w(v)+.105f,.013f),P(a,w(u)+.105f,.013f),1,Vector3.back,true);
           if(i%3==1)g.Q(P(a,w(u)+.15f,.016f),P(a+.012f,w(u)+.15f,.016f),P(a+.013f,t(u)-.10f,.016f),P(a,t(u)-.10f,.016f),6,Vector3.back,true);
        }
        return g.Save("same patched stair cornice linen with one clipped end at both scales");
    }
    static string CS(Collider c)=>FormattableString.Invariant($"{c.GetInstanceID()}|{c.enabled}|{c.gameObject.activeInHierarchy}|{c.gameObject.layer}|{c.bounds.min:F6}|{c.bounds.max:F6}|{c.transform.rotation:F6}");
    static string LS(Light l)=>FormattableString.Invariant($"{l.GetInstanceID()}|{l.enabled}|{l.cullingMask}|{l.shadows}|{l.intensity:F6}|{l.color}|{l.range:F5}|{l.transform.position:F5}|{l.transform.rotation:F6}");
    public static void Prepare(){
        var qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
        try{
            var s=EditorSceneManager.OpenScene("Assets/ModelCityP0/ModelCity_P0.unity");
            var p=s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<ModelCityP0>(true)).Single();
            T[] All<T>() where T:Component=>s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<T>(true)).ToArray();
            Physics.SyncTransforms();
            var old=All<Collider>().Select(CS).ToArray();var lights=All<Light>().Select(LS).ToArray();
            var r0=Root(p.studio,"P3R / the original holders weigh one drawing down",8);
            var r1=Root(p.city,"P3R / step into the same torn drawing",9);
            var desk=Find(p.studio,"SM_MC_L0_ToolSideShelf_Main").GetComponent<MeshRenderer>().bounds;
            var felt=Find(p.studio,"Fitted glue-stained leather work surface").GetComponent<MeshRenderer>().bounds;
            Need(desk.min.x<-37.27f&&desk.max.x>-34.98f&&desk.min.z>1.868f&&desk.min.z<1.872f,"master plan needs exact original worktable underneath");
            Need(felt.max.y>=1.012f&&felt.max.y<=1.014f,"both halves must rest on the original fitted mat");
            var oldPaper=Find(p.city,"A single plan ripped where the gap physically starts").GetComponent<MeshRenderer>();
            var oldDrawing=Find(p.city,"Graphite stops at both ends of open space before the blue bridge").GetComponent<MeshRenderer>();
            var oldSmall=Find(p.studio,"A tiny copy of the original working proof beside the pencil").GetComponent<MeshRenderer>();
            foreach(var rr in new[]{oldPaper,oldDrawing,oldSmall}) {Need(rr.enabled&&!rr.GetComponent<Collider>(),"retire only verified decorative plan skins");rr.enabled=false;}
            var grain=Grain();
            var stock=Ink("warmed cotton stock under daylight","dec79b",.17f,grain);
            var cut=Ink("newly torn exposed pale fibres","e5c58f",.17f,grain);
            var core=Ink("dark binder beneath the gauze","775945",.10f,grain);
            var lead=Ink("used drafting lead","62625b",.12f);
            var ghost=Ink("unwiped guide and scoring marks","8e7c62",.12f);
            var oxide=Ink("dried iron oxide transfer registration","9b5039",.16f,grain);
            var stitch=Ink("warm tiny repairs in the binding","bd9163",.18f);
            var mats=new[]{stock,cut,core,lead,ghost,oxide,stitch};
            var sheet=Set(r0,"P3R one foundation drawing across the actual three work stations",
                LongSheet(-37.255f,-34.993f,desk.min.z,desk.max.y+.0022f),mats,Vector3.zero,1,false);
            var little=V(-35.316f,felt.max.y+.0272f,2.351f);
            var broad=V(78f,0,31.08f);
            // Shared small sheets are wrapped down over two real raised gauges, not hovering above the original mat.
        var cradle=new Geo(7);
        foreach(int sign in new[]{-1,1}) {
            float a=little.x+(sign<0?-8.12f:4.05f)*.02f,b=little.x+(sign<0?-4.04f:8.56f)*.02f;
            float c=little.z-.041f,d=little.z+.041f;
            float y=felt.max.y+.0006f,h=little.y-.0002f;
            cradle.Q(V(a,h,c),V(a,h,d),V(b,h,d),V(b,h,c),2,Vector3.up);
            cradle.Q(V(a,y,c),V(b,y,c),V(b,h,c),V(a,h,c),1,Vector3.back);
            cradle.Q(V(a,y,d),V(b,y,d),V(b,h,d),V(a,h,d),2,Vector3.forward);
            for(int j=0;j<4;j++){
                float yy=Mathf.Lerp(y,h,j/4f);float t=yy+.0006f;
                cradle.Q(V(a,yy,c-.0002f),V(b,yy,c-.0002f),V(b,t,c-.0002f),V(a,t,c-.0002f),j%2==0?2:1,Vector3.back);
            }
            float x=sign<0?b:a;
            cradle.Q(V(x,y,c),V(x,y,d),V(x,h,d),V(x,h,c),2,V(-sign,0,0));
        }
        Set(r0,"P3R solid gauge blocks resting on the felt under the torn miniature",
          cradle.Save("two low sized solid registration cradles"),mats,Vector3.zero,1,false);
        int parts=0;
            foreach(int side in new[]{-1,1}) {
                var real=Cut(side);string suffix=side<0?" west":" east";
                var small=Set(r0,"P3R torn desk original"+suffix,real,mats,little,.02f,false);
                var large=Set(r1,"P3R in the torn street"+suffix,real,mats,broad);
                var b=small.GetComponent<MeshRenderer>().bounds;
                Need(b.min.x>felt.min.x&&b.max.x<felt.max.x&&b.min.z>felt.min.z&&b.max.z<felt.max.z&&b.max.y>=felt.max.y+.0026f,"shared miniature must be framed by and supported by existing mat");
                var c=large.GetComponent<MeshRenderer>().bounds;
                Need(side<0?c.max.x<74f:c.min.x>82f,"new cut must have no painted bridge or false lip");
                parts++;
            }
            var oldArrival=Find(p.city,"P3J lower natural working plate ends on the original near saddle").GetComponent<MeshRenderer>();
            Need(Mathf.Abs(oldArrival.bounds.max.x-32f)<.001f,"re-use original entry plate; no obstacle added");
            var apron=Set(r1,"P3R the same broken double pigment on the street entry",
                Arriving(new RegisterBasis(.0047f)),mats,Vector3.zero,1,false);
            var gallery=Find(p.city,"P3K the carved gallery arch disclosed by the moving red roof").GetComponent<MeshRenderer>();
            var mt=gallery.sharedMaterials.ToArray();Need(mt.Length>=8,"original real arch lost materials");
            mt[2]=stock;mt[4]=cut;mt[7]=ghost;gallery.sharedMaterials=mt;
            var band=ArchPaper();
            Set(r1,"P3R repaired edge on the fixed gallery below the roof opening",band,mats,V(52.03f,6.78f,36.058f),1,false);
            var jig=Find(p.studio,"P3K original jig holds section sample back from moving parts").GetComponent<MeshRenderer>().bounds;
            var token=Set(r0,"P3R filed strip of the same repaired edge",band,mats,V(jig.min.x+.072f,jig.max.y-band.bounds.min.y*.02f,jig.min.z-.002f),.02f,false);
            Physics.SyncTransforms();
            Need(old.Length==547&&old.SequenceEqual(All<Collider>().Select(CS)),"one or more original P0 collision signatures changed");
            Need(lights.SequenceEqual(All<Light>().Select(LS)),"some of the original light signatures changed");
            EditorSceneManager.MarkSceneDirty(s);Need(EditorSceneManager.SaveScene(s),"failed to save staging scene");
            PlayerSettings.bundleVersion="0.68.0";AssetDatabase.SaveAssets();
            File.WriteAllText(Path.Combine(qa,"p3r-seal.txt"),FormattableString.Invariant(
              $"Existing 547 P0 colliders and {lights.Length} light signatures unchanged. Retired only three old rendering-only duplicate skins. {parts} exactly shared scene meshes, matching gap {East-West:F3} m / {(East-West)*.02f:F5} m. Main drafting sheet lies on real top y {desk.max.y:F5}; two small torn sheets rest on added solid gauges seated on true mat at y {felt.max.y:F5}. Live plan vertices stop outside the air at x74/82. Existing original pencil and moving roof do not change.\n"));
            EditorApplication.Exit(0);
        }catch(Exception e){File.WriteAllText(Path.Combine(qa,"p3r-prepare-fail.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(87);}
    }
}
