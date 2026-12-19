using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// These are the visual working objects, not another route, prompt, inventory item, or gameplay rig.
public static class ModelCityWorkingEvidence
{
    const string Prefix = "Assets/ModelCityBeyond/P4B ";
    const string CanyonScene = "Assets/ModelCityP0/ModelCity_P0.unity";
    const string LinkedScene = "Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity";
    static Vector3 V(float x,float y,float z)=>new(x,y,z);
    static void Need(bool ok,string why) { if(!ok)throw new InvalidOperationException(why); }
    static T[] All<T>(Scene s) where T:Component=>s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<T>(true)).ToArray();
    static string PhysicsSeal(Collider c)=>FormattableString.Invariant($"{c.GetInstanceID()}:{c.enabled}:{c.isTrigger}:{c.gameObject.layer}:{c.gameObject.activeInHierarchy}:{c.bounds.min:F6}:{c.bounds.max:F6}:{c.transform.localToWorldMatrix}");
    static string LightSeal(Light l)=>FormattableString.Invariant($"{l.GetInstanceID()}:{l.enabled}:{l.shadows}:{l.cullingMask}:{l.intensity}:{l.color}:{l.range}:{l.spotAngle}:{l.transform.localToWorldMatrix}");
    static Material Tone(string name,string hex,string texture,float emission=0)
    {
        var path=Prefix+name+".mat";
        var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!m){m=new Material(Shader.Find("Standard")){name=name};AssetDatabase.CreateAsset(m,path);}
        Need(ColorUtility.TryParseHtmlString("#"+hex,out var c),"valid finish "+hex);
        m.color=c;
        m.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(texture);
        m.SetFloat("_Glossiness",.118f);
        if(emission>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",c*emission);}
        EditorUtility.SetDirty(m);
        return m;
    }
    static Transform Root(Transform p,string name,int layer)
    {
        var t=new GameObject(name){layer=layer}.transform;
        t.SetParent(p,false);t.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
        return t;
    }
    static MeshRenderer Put(Transform parent,string name,Mesh m,Material[] styles,Vector3 at,Quaternion rotation,float scale=1,bool local=false)
    {
        var r=new GameObject(name){layer=parent.gameObject.layer}.transform;
        r.SetParent(parent,false);
        if(local){r.localPosition=at;r.localRotation=rotation;}else r.SetPositionAndRotation(at,rotation);
        r.localScale=Vector3.one*scale;
        r.gameObject.AddComponent<MeshFilter>().sharedMesh=m;
        var mr=r.gameObject.AddComponent<MeshRenderer>();
        mr.sharedMaterials=styles; mr.shadowCastingMode=ShadowCastingMode.Off; mr.receiveShadows=true;
        return mr;
    }
    sealed class Stock
    {
        readonly List<Vector3> v=new();readonly List<Vector2> uv=new();readonly List<int>[] tris;
        public Stock(int n=7){tris=Enumerable.Range(0,n).Select(_=>new List<int>()).ToArray();}
        public void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 outward,int mat)
        {
            int i=v.Count;
            foreach(var p in new[]{a,b,c,d}){
                v.Add(p);uv.Add((Mathf.Abs(outward.y)>.63f?new Vector2(p.x,p.z):Mathf.Abs(outward.x)>.65f?new Vector2(p.z,p.y):new Vector2(p.x,p.y))*.41f);
            }
            tris[mat].AddRange(Vector3.Dot(Vector3.Cross(b-a,c-a),outward)>=0?new[]{i,i+1,i+2,i,i+2,i+3}:new[]{i,i+2,i+1,i,i+3,i+2});
        }
        public void B(float x,float y,float z,float X,float Y,float Z,int face,int edge=-1,int top=-1)
        {
            Need(x<X&&y<Y&&z<Z,"positive physical stock");
            if(edge<0)edge=face;if(top<0)top=face;
            var a=V(x,y,z);var b=V(X,y,z);var c=V(X,Y,z);var d=V(x,Y,z);
            var A=V(x,y,Z);var B=V(X,y,Z);var C=V(X,Y,Z);var D=V(x,Y,Z);
            Q(a,b,c,d,Vector3.back,face);Q(A,B,C,D,Vector3.forward,face);
            Q(a,A,D,d,Vector3.left,edge);Q(b,B,C,c,Vector3.right,edge);
            Q(d,c,C,D,Vector3.up,top);Q(a,b,B,A,Vector3.down,edge);
        }
        public void Rod(Vector3 a,Vector3 b,float width,float depth,int m)
        {
            var d=(b-a).normalized;var f=Vector3.Cross(d,Mathf.Abs(d.z)>.90f?Vector3.right:Vector3.forward).normalized*width*.5f;
            var g=Vector3.Cross(d,f).normalized*depth*.5f;
            Vector3 A(int u,int w)=>a+u*f+w*g;Vector3 B(int u,int w)=>b+u*f+w*g;
            Q(A(-1,-1),B(-1,-1),B(1,-1),A(1,-1),-g,m);
            Q(A(-1,1),B(-1,1),B(1,1),A(1,1),g,m);
            Q(A(-1,-1),B(-1,-1),B(-1,1),A(-1,1),-f,m);
            Q(A(1,-1),B(1,-1),B(1,1),A(1,1),f,m);
            Q(A(-1,-1),A(1,-1),A(1,1),A(-1,1),-d,m);
            Q(B(-1,-1),B(1,-1),B(1,1),B(-1,1),d,m);
        }
        public Mesh Save(string name)
        {
            var m=new Mesh{name=name};if(v.Count>=65535)m.indexFormat=IndexFormat.UInt32;
            m.SetVertices(v);m.SetUVs(0,uv);m.subMeshCount=tris.Length;
            for(int i=0;i<tris.Length;i++)m.SetTriangles(tris[i],i);
            m.RecalculateNormals();m.RecalculateBounds();
            var p=Prefix+name+".asset";var old=AssetDatabase.LoadAssetAtPath<Mesh>(p);
            if(old){EditorUtility.CopySerialized(m,old);UnityEngine.Object.DestroyImmediate(m);return old;}
            AssetDatabase.CreateAsset(m,p);return m;
        }
    }
    static void Canyon(Scene scene,Material[] m,List<string> report)
    {
        var a=All<MeshRenderer>(scene);
        MeshRenderer R(string n)=>a.Single(x=>x.name==n);
        var p=All<ModelCityP0>(scene).Single();
        var west=R("P3R in the torn street west");var east=R("P3R in the torn street east");
        var oldTower=a.Where(x=>x.name.StartsWith("SM_MC_L1_UnfinishedTower_",StringComparison.Ordinal)&&x.enabled).ToArray();
        Need(oldTower.Length>=8&&oldTower.All(t=>t.GetComponent<Collider>()),"author on the original structural jig, never replace its collision geometry");
        var graphite=west.sharedMaterials;var framing=R("Working desk cap on the workshop's independent floor");
        var draft=R("Raised drawing board supported by a wedge at real table scale");
        var obsolete=a.Where(x=>x==draft||x.name=="Dull metal clip pins the physical tracing paper to its board"||
           x.name=="Adjustable drafting stand bears the tilted drawing"||x.name=="Plane board foot holds its metal support").ToArray();
        Need(obsolete.Length==7&&obsolete.All(x=>!x.GetComponent<Collider>()&&x.transform.IsChildOf(framing.transform.parent)),
            "replace only the actual old drafting attachment; retain the table, window and chair");
        // Cut-down steel edge and genuine bearing around the old upper tower. Do not unrender
        // a collidable prism or cross a route. The tall volumes remain, but read as a carpentry clamp.
        var jig=Root(p.city,"P4B / real clamping jig on the old structural tower",west.gameObject.layer);
        foreach(var t in oldTower){
           t.sharedMaterial=t.name.EndsWith("_Screen")?m[2]:t.name.Contains("_Slab")?m[0]:m[1];
        }
        var fitting=new Stock();
        var westPost=R("SM_MC_L1_UnfinishedTower_P00").bounds;
        var outerPost=R("SM_MC_L1_UnfinishedTower_P01").bounds;
        foreach(var b in new[]{westPost,outerPost}){
            float z=b.center.z,x=b.min.x;
            for(int j=0;j<5;j++){
                float y=b.min.y+.395f+j*(b.size.y-.60f)/4.5f;
                fitting.B(x-.023f,y,z-.093f,x+.008f,y+.021f,z+.085f,j==2?5:3);
            }
        }
        fitting.B(85.796f,4.598f,32.245f,85.920f,4.733f,33.96f,2,3,0);
        fitting.Rod(V(85.833f,4.65f,32.35f),V(85.833f,5.07f,32.61f),.081f,.077f,0);
        fitting.Rod(V(85.833f,4.66f,33.89f),V(85.833f,5.07f,33.65f),.079f,.078f,0);
        // Two offcuts are pinched against the existing upper bay, outside the projected doorway.
        for(int j=0;j<2;j++){
            float z=32.73f+j*.494f;float h=1.185f-j*.27f;
            fitting.Q(V(85.79f,5.04f,z),V(85.78f,5.04f,z+.40f),V(85.79f,5.04f+h,z+.44f),V(85.81f,5.04f+h+.064f,z-.023f),Vector3.left,j==0?4:2);
            fitting.Q(V(85.781f,5.148f,z),V(85.773f,5.148f,z+.395f),V(85.78f,5.203f,z+.402f),V(85.8f,5.203f,z-.004f),Vector3.left,5);
            fitting.B(85.754f,5.322f,z+.017f,85.811f,5.405f,z+.102f,3);
        }
        var f=Put(jig,"P4B actual old tower clamps hold two edges over the miniature",fitting.Save("fitted tower jaws on original workshop struts"),m,Vector3.zero,Quaternion.identity);
        Need(f.bounds.min.z>32.10f&&f.bounds.min.y>-.001f,"never occlude or project into old free red-door route");
        // Replace the old incline on its exact table, not a billboard floating in the window.
        // The two actual mesh assets are tilted only here, independently clamped across a visible split.
        foreach(var it in obsolete)it.enabled=false;
        // The actual old rolls stay on the same desk, but clear the raised working surface.
        var rolls=a.Where(x=>x.name.StartsWith("Rolled old plan set aside in warm daylight ",StringComparison.Ordinal)||
           x.name.StartsWith("Short graphite core of rolled sheet ",StringComparison.Ordinal)).ToArray();
        Need(rolls.Length==6&&rolls.All(x=>!x.GetComponent<Collider>()&&x.transform.IsChildOf(framing.transform.parent)),"only reposition the six cosmetic tubes already on this desk");
        foreach(var r in rolls)r.transform.position+=V(0f,0f,22.25f);
        var work=Root(framing.transform.parent,"P4B / actual missing two sheets on the same raised drafting station",west.gameObject.layer);
        var origin=V(141.56f,7.95f,-15.25f);
        var dir=V(.5866f,.8099f,0).normalized; var up=V(-dir.y,dir.x,0);
        var rot=Quaternion.LookRotation(dir,up);
        Vector3 At(float x,float y,float z)=>origin+rot*V(x,y,z);
        var bDeck=new Stock();
        bDeck.B(-10.05f,-.28f,-8.77f,10.05f,-.061f,9.15f,0,1,1);
        bDeck.B(-9.97f,-.061f,-8.71f,9.97f,-.017f,9.09f,2,0,2);
        bDeck.B(-10.03f,-.31f,-8.76f,10.03f,-.034f,-8.49f,0,3,0);
        for(int j=-1;j<=1;j+=2){
            float x=j*7.91f;
            bDeck.B(x-.41f,-.023f,3.24f,x+.41f,.16f,3.94f,3,6,3);
            bDeck.B(x-.19f,.16f,3.48f,x+.19f,.28f,3.825f,6);
            bDeck.B(x-.53f,-.029f,3.87f,x+.53f,.059f,3.97f,0);
        }
        var deck=Put(work,"P4B raised stock on the original giant worktable",bDeck.Save("steep drafting board edge and two opposed press clips"),m,origin,rot);
        float sheetScale=1.75f;
        var dw=Put(work,"P4B the actual western half held under the window",west.GetComponent<MeshFilter>().sharedMesh,graphite,At(6.63f,.040f,-.12f),rot,sheetScale);
        var de=Put(work,"P4B the actual eastern half held under the window",east.GetComponent<MeshFilter>().sharedMesh,east.sharedMaterials,At(-6.63f,.040f,-.12f),rot,sheetScale);
        Need(dw.GetComponent<MeshFilter>().sharedMesh==west.GetComponent<MeshFilter>().sharedMesh&&de.GetComponent<MeshFilter>().sharedMesh==east.GetComponent<MeshFilter>().sharedMesh&&
          dw.transform != west.transform&&de.transform!=east.transform&&dw.sharedMaterials.SequenceEqual(west.sharedMaterials),"distant desk and walking halves are two exact cut meshes, not a generic image");
        // Actual table cap reaches y=.575. Treated square supports connect the board to it.
        var support=new Stock();
        foreach(int j in new[]{-1,1}){
            var low=At(j*8.35f,-.22f,-8.62f);
            var high=At(j*8.35f,-.23f,8.2f);
            support.B(low.x-.56f,.575f,low.z-.66f,low.x+.56f,.823f,low.z+.66f,0,3,1);
            support.Rod(V(low.x,.858f,low.z),low,.26f,.29f,0);
            support.Rod(V(high.x+5.21f,1.057f,high.z),high,.93f,1.29f,1);
            support.Rod(V(high.x+4.44f,.91f,high.z),Vector3.Lerp(low,high,.63f),.61f,.64f,3);
            support.B(high.x+4.7f,.575f,high.z-1.12f,high.x+5.87f,1.10f,high.z+1.12f,0,3,1);
        }
        var trestles=Put(work,"P4B ash braces actually sit on the old desk",support.Save("structural arms contact the real exterior table"),m,Vector3.zero,Quaternion.identity);
        Need(trestles.bounds.min.y>=framing.bounds.max.y-.007f&&trestles.bounds.min.x>framing.bounds.min.x&&trestles.bounds.max.x<framing.bounds.max.x&&
             trestles.bounds.min.z>framing.bounds.min.z&&trestles.bounds.max.z<framing.bounds.max.z,
             "fitted supports rest on actual tabletop extents "+trestles.bounds+" "+framing.bounds);
        Need(deck.bounds.min.x>130f&&!work.GetComponentsInChildren<Collider>(true).Any(),"remote scene shares no route or physics");
        // A continuous drying rail lives against the giant closed cheek, not across the old
        // active sash; the timber at the distant right joins the drawers to a real wall.
        var wall=R("Left exterior cheek ends exactly at the window opening");
        var w=wall.bounds;
        Need(w.min.x>185&&w.min.z<-70&&w.max.z<-17,"locate the actual closed cheek beside the existing window");
        var drying=new Stock();
        float wX=w.min.x;
        drying.B(wX-1.24f,13.42f,-73.21f,wX-.045f,14.63f,-20.72f,0,3,1);
        for(int k=0;k<11;k++){
            float z=-70.8f+k*4.76f;
            drying.B(wX-1.37f,13.69f,z,wX-.84f,14.05f,z+.34f,6,3,6);
        }
        // Thick plaster remains above. Paper-sized, softened sample folds hang from two of the real pegs.
        for(int s=0;s<2;s++){
            float z0=s==0?-55.9f:-67.86f,span=s==0?12.75f:7.42f;
            Vector3 P(float t,float h,float off=0) => V(wX-1.46f-.55f*h+.51f*Mathf.Sin(t*11.4f)*h+off,
                 13.75f-h*((s==0?7.05f:5.45f)+.88f*Mathf.Sin(t*4.5f)+.47f*t*t),z0+span*t+.235f*Mathf.Sin(t*8.3f)*h);
            for(int j=0;j<36;j++) for(int k=0;k<10;k++){
                float A=j/36f,B=(j+1f)/36f,C=k/10f,D=(k+1f)/10f;
                int n=(k==9&&s==0)?5:s==0?2:4;
                drying.Q(P(A,C),P(B,C),P(B,D),P(A,D),Vector3.left,n);
                drying.Q(P(A,C,.047f),P(B,C,.047f),P(B,D,.047f),P(A,D,.047f),Vector3.right,0);
            }
            foreach(float z in new[]{z0+.47f,z0+span-.49f})drying.B(wX-1.71f,13.33f,z-.16f,wX-.75f,14.15f,z+.16f,3,2,3);
        }
        var dryingTag=Put(work,"P4B drying rail meets the closed side of the original east sash",drying.Save("distant working rail with two supported scraps behind the drafting desk"),m,Vector3.zero,Quaternion.identity);
        Need(dryingTag.bounds.max.z<w.max.z&&dryingTag.bounds.max.x<=w.min.x&&dryingTag.bounds.min.x>181f,
            "far joinery between the actual side wall and old window cannot obstruct the real outside aperture");
        // The far exterior wall is interrupted by an actual open flat-file rack rather than
        // brighter paint or more objects elsewhere; the negative volumes let the old plaster be seen.
        var south=R("Outer south eraser-room wall").bounds;
        Need(Mathf.Abs(south.max.z+77.25f)<.25f&&south.max.y>60f,"fixed workshop south wall");
        var flat=new Stock();
        const float yF=-19.68f,wallBack=-77.18f,z1=-66.08f;
        float x0=99.4f,x1=170.6f;
        flat.B(x0,yF,-76.93f,x1,yF+1.23f,z1+.13f,0,3,1);
        flat.B(x0,yF+1.23f,wallBack,x1,15.09f,wallBack+.64f,2,1,0);
        foreach(float y in new[]{-14.56f,-5.95f,3.2f,13.23f,15.15f})
            flat.B(x0,y,-76.75f,x1,y+.75f,z1,0,3,1);
        foreach(float x in new[]{x0,x0+19.5f,x0+40.6f,x0+60.24f,x1-.71f})
            flat.B(x,yF,-76.93f,x+.71f,15.91f,z1+.09f,1,0,0);
        for(int i=0;i<11;i++){
            float x=x0+3.19f+i*4.35f,z=-72.40f+i%3*.55f;
            if(i==4||i==6)continue;
            flat.B(x,4.02f,z,x+2.35f,Mathf.Min(12.20f,9.1f+i%4*.94f),z+4.12f,i%3==0?4:i%3==1?0:1,0,2);
        }
        for(int k=0;k<4;k++){
            float x=146+k*3.34f;
            flat.B(x,-5.15f,-75.3f,x+2.53f,-.98f+k*.37f,-70.2f,k%2==0?2:4,0,1);
        }
        // One long actual fabric scrap hanging from the front rail hides a selected open bay.
        for(int i=0;i<48;i++){
            Vector3 P(float t,float h,float back=0) =>
               V(123.1f+16.8f*t+.6f*Mathf.Sin(t*9.5f)*h,14.46f-h*(20.9f+1.61f*Mathf.Sin(t*5.2f)),z1+.15f+back+.72f*Mathf.Sin(t*16f+.37f)*(h+.15f));
            for(int j=0;j<19;j++){
                float u=i/48f,g=(i+1f)/48f,h=j/19f,k=(j+1f)/19f;
                flat.Q(P(u,h),P(g,h),P(g,k),P(u,k),Vector3.forward,j==18?0:1);
                flat.Q(P(u,h,-.056f),P(g,h,-.056f),P(g,k,-.056f),P(u,k,-.056f),Vector3.back,2);
            }
        }
        flat.B(123.6f,14.16f,z1-.17f,124.36f,15.49f,z1+.37f,3,6,3);
        flat.B(138.95f,14.16f,z1-.17f,139.76f,15.49f,z1+.37f,3,6,3);
        var roomRack=Put(work,"P4B keyed south flat file with one cloth caught under the rail",flat.Save("supported workshop south flat file and open recesses"),m,Vector3.zero,Quaternion.identity);
        Need(roomRack.bounds.max.z<-64f&&roomRack.bounds.min.z>=south.max.z,"the quiet distant working wall should never meet a playable surface");
        report.Add("Q04: all original tower colliders and silhouettes retain physical bounds. A local fitted two-jaw assembly keeps the doorway clear; the old real giant table now carries the two exact Q04 assets under clips on a steeper, supported board. Fitted open south wall storage occupies the former blank wall without changing the window.");
    }
    static Mesh Proof()
    {
        var g=new Stock();
        g.B(-1.38f,-.095f,-.055f,1.36f,.012f,.065f,2,5,2);
        g.B(-1.28f,-.169f,-.034f,-1.14f,.079f,.189f,5,2,2);
        g.B(1.13f,-.164f,-.038f,1.28f,.082f,.188f,5,2,2);
        Vector3 P(float u,float t)
        {
            float x=Mathf.Lerp(-1.175f,1.155f,u);
            float notch=Mathf.SmoothStep(0,1,Mathf.Clamp01((u-.62f)/.30f));
            float y=Mathf.Lerp(-.113f,-1.515f+.45f*notch,t)+.028f*Mathf.Sin(u*9.2f)*t;
            float bow=(.078f*Mathf.Sin(u*14.1f)+.013f*Mathf.Sin(u*37.4f+t*1.4f))*t;
            float curl=.275f*notch*Mathf.SmoothStep(0,1,Mathf.Clamp01((t-.54f)/.46f));
            return V(x,y,-.080f-bow-curl);
        }
        float Hem(float u) => .682f-.275f*Mathf.SmoothStep(0,1,Mathf.Clamp01((u-.52f)/.36f))+.029f*Mathf.Sin(u*11f);
        const int W=53;
        for(int i=0;i<W;i++) {
            float u=i/(float)W,U=(i+1f)/W;
            void Slice(float a,float b,float c,float d,int colour)
            {
                var ax=P(u,a);var bx=P(U,b);var cx=P(U,c);var dx=P(u,d);
                var n=Vector3.forward*.014f;
                g.Q(ax,bx,cx,dx,Vector3.back,colour);
                g.Q(ax+n,bx+n,cx+n,dx+n,Vector3.forward,colour==1?1:4);
                if(i==0)g.Q(ax,dx,dx+n,ax+n,Vector3.left,4);
                if(i==W-1)g.Q(bx,cx,cx+n,bx+n,Vector3.right,4);
            }
            for(int j=0;j<14;j++)Slice(Hem(u)*j/14f,Hem(U)*j/14f,Hem(U)*(j+1f)/14f,Hem(u)*(j+1f)/14f,0);
            for(int j=0;j<7;j++)Slice(Mathf.Lerp(Hem(u),1,j/7f),Mathf.Lerp(Hem(U),1,j/7f),
              Mathf.Lerp(Hem(U),1,(j+1f)/7f),Mathf.Lerp(Hem(u),1,(j+1f)/7f),1);
            var A=P(u,1);var B=P(U,1);g.Q(A,B,B+Vector3.forward*.014f,A+Vector3.forward*.014f,Vector3.down,4);
        }
        // Actual strokes follow the curved surface. A diagonal pale paper mending strip crosses the rust.
        void Line(float a,float b,float c,float d,float w,int mat)
        {
            const int N=29;
            for(int j=0;j<N;j++){
                Vector3 At(float f,float v) =>P(Mathf.Lerp(a,c,f),Mathf.Lerp(b,d,f)+v)+Vector3.back*.012f;
                float l=j/(float)N,r=(j+1f)/N;g.Q(At(l,-w),At(r,-w),At(r,w),At(l,w),Vector3.back,mat);
            }
        }
        Line(.12f,.30f,.51f,.30f,.014f,6);Line(.14f,.359f,.43f,.359f,.012f,6);
        Line(.518f,.935f,.797f,.492f,.015f,4);Line(.553f,.94f,.817f,.514f,.008f,3);
        g.B(-.867f,-.228f,-.111f,-.730f,.008f,.005f,5,3,3);
        g.B(.647f,-.209f,-.113f,.722f,.019f,.006f,3,3,3);
        g.B(-.878f,-.206f,-.129f,-.730f,-.155f,-.111f,3,5,3);
        return g.Save("clean shared fold with physical repaired diagonal");
    }
    static void Cargo(Scene scene,Material[] m,List<string> report)
    {
        var a=All<MeshRenderer>(scene);
        MeshRenderer R(string n)=>a.Single(x=>x.name==n);
        var q=All<ModelCityQ056>(scene).Single().cargo;
        var mini=R("P3Z worn proof sheet clipped inside the original transportable room");
        var big=R("P3Z same worn proof sheet at the occupied room's real left wall");
        var cheek=R("P3Z miniature cheek really supports the shared hanger on the existing base");
        var roof=R("P3Z actual model roof has one true open side over the hanging sheet");
        var stencil=a.Single(x=>x.name=="Painted physical stencil / R09"&&x.transform.parent==q.shell);
        var full=big.GetComponent<MeshFilter>().sharedMesh;
        Need(full==mini.GetComponent<MeshFilter>().sharedMesh&&mini.transform.parent==q.shell&&roof.transform.parent==q.shell&&stencil.transform.parent==q.shell&&
           !mini.GetComponent<Collider>()&&!cheek.GetComponent<Collider>()&&!big.GetComponent<Collider>(),
           "continue the actual paired 50:1 proof inside the original one moving room");
        var paper=Proof();
        mini.GetComponent<MeshFilter>().sharedMesh=paper;big.GetComponent<MeshFilter>().sharedMesh=paper;
        mini.transform.localPosition=V(-.278f,.550f,-.171f);
        mini.transform.localRotation=Quaternion.Euler(63f,-11f,0);
        mini.transform.localScale*=1.23f;
        big.transform.localScale*=1.23f;
        // The shared hem still clears the actual floor; two new ash clips meet the original ledge.
        big.transform.position+=V(0,.425f,.078f);
        var bigProps=new Stock();
        foreach(int i in new[]{-1,1}){
           float x=big.transform.position.x+i*1.28f;
           bigProps.B(x-.11f,8.55f,58.058f,x+.105f,9.115f,58.312f,2,5,2);
           bigProps.B(x-.13f,9.08f,58.058f,x+.14f,9.162f,58.347f,5);
        }
        Put(big.transform.parent,"P4B old alcove brackets hold the same larger proof rail",bigProps.Save("two ash connections extend the real proof rail"),m,Vector3.zero,Quaternion.identity);
        var s=mini.sharedMaterials.ToArray();s[0]=m[4];s[1]=m[5];s[4]=m[0];
        mini.sharedMaterials=s;big.sharedMaterials=s;
        // Keep the left existing aperture and R09 label. The actual miniature wood cheeks now reach
        // the real raised rail above the hole, not the old hidden position behind the lintel.
        var stand=new Stock();
        var lower=V(-.279f,-.218f,-.119f);var top=mini.transform.localPosition;
        for(int i=-1;i<=1;i+=2){
            var tr=top+mini.transform.localRotation*V(i*.071f,-.005f,.007f);
            stand.Rod(lower+V(i*.051f,0,.06f),tr,.017f,.024f,i>0?5:2);
            stand.Rod(lower+V(i*.051f,0,.115f),Vector3.Lerp(lower+V(i*.041f,0,.06f),tr,.54f),.013f,.017f,2);
        }
        stand.B(-.357f,-.224f,-.135f,-.212f,-.204f,.051f,6,5,2);
        cheek.GetComponent<MeshFilter>().sharedMesh=stand.Save("miniature cutaway ash easel reaches both clips");
        cheek.transform.localPosition=Vector3.zero;
        var lens=mini.transform.localToWorldMatrix;var inv=q.shell.worldToLocalMatrix;
        var corners=paper.vertices.Select(v=>inv.MultiplyPoint3x4(lens.MultiplyPoint3x4(v))).ToArray();
        Need(corners.Min(v=>v.x)>-.435f&&corners.Max(v=>v.x)<-.063f&&corners.Min(v=>v.z)>-.28f&&corners.Max(v=>v.y)<.625f,
          "real oblique paper remains within its actual existing open side and below the old folded jaw");
        Need(Mathf.Abs(big.transform.lossyScale.x/mini.transform.lossyScale.x-50)<.002f&&big.bounds.min.y>6.55f&&big.bounds.max.z<59.11f&&
           roof.enabled&&stencil.enabled&&q.shell.GetComponentsInChildren<Collider>(true).All(c=>!c.name.StartsWith("P4B")),
           $"original wall, floor, rail, model ID, and two-scale prop geometry remain: {big.bounds.min:F4} to {big.bounds.max:F4}.");
        report.Add("Q09: one paired 50:1 mesh with an analytical hem and slanted repair, catches daylight through the actual miniature cutaway; existing shell/stencil/roof remain. No substitute model, new item, or camera mechanic.");
    }
    public static void Prepare()
    {
        var qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
        try{
            const string paper="Assets/ModelCityQ08/Fold atelier long matte paper fibre material.asset";
            const string timber="Assets/ModelCityBeyond/P3Q curled warm timber grain.asset";
            var m=new[]{
                Tone("oil darkens the actual cut ash","957251",timber,.083f),Tone("blue-grey ash uprights behind the frame","68706b",timber,.098f),
                Tone("quiet backing and old glue","5f594b",timber,.092f),Tone("worn blue-black clamps","4e585a",timber,.072f),
                Tone("offwhite proof showing pale fibres","ded0ad",paper,.145f),Tone("iron oxide edge repair","ba5844",paper,.178f),
                Tone("dull brass beneath the clamp","937755",timber,.11f)};
            var report=new List<string>();
            foreach(var path in new[]{CanyonScene,LinkedScene}){
                var s=EditorSceneManager.OpenScene(path);
                Physics.SyncTransforms();var cp=All<Collider>(s).Select(PhysicsSeal).ToArray();var lp=All<Light>(s).Select(LightSeal).ToArray();
                if(path==CanyonScene)Canyon(s,m,report);else Cargo(s,m,report);
                Physics.SyncTransforms();
                Need(cp.Length==(path==CanyonScene?547:429)&&cp.SequenceEqual(All<Collider>(s).Select(PhysicsSeal))&&lp.SequenceEqual(All<Light>(s).Select(LightSeal)),
                    "collision transforms, states and original authored illumination must be untouched");
                Need(EditorSceneManager.MarkSceneDirty(s)&&EditorSceneManager.SaveScene(s),"save generated visual scene");
                report.Add(path+": "+cp.Length+" original collider signatures and "+lp.Length+" original light signatures unchanged.");
            }
            PlayerSettings.bundleVersion="0.78.0";AssetDatabase.SaveAssets();
            File.WriteAllLines(Path.Combine(qa,"p4b-seal.txt"),report);
            EditorApplication.Exit(0);
        }catch(Exception e){File.WriteAllText(Path.Combine(qa,"p4b-fail.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(87);}
    }
}
