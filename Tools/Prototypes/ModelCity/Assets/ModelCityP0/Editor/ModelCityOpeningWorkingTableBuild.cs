using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class ModelCityOpeningWorkingTableBuild
{
    const string Scene="Assets/ModelCityP0/ModelCity_P0.unity", Prefix="Assets/ModelCityP0/Hero/P4M ";
    static T[] All<T>(Scene s) where T:Component=>s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<T>(true)).ToArray();
    static Vector3 V(float x,float y,float z)=>new(x,y,z);
    static void Need(bool c,string why){if(!c)throw new InvalidOperationException(why);}
    static string C(Collider k)=>FormattableString.Invariant($"{k.GetInstanceID()}|{k.name}|{k.enabled}|{k.isTrigger}|{k.gameObject.layer}|{k.gameObject.activeInHierarchy}|{k.bounds.min:F6}|{k.bounds.max:F6}|{k.transform.localToWorldMatrix}");
    static string L(Light k)=>FormattableString.Invariant($"{k.GetInstanceID()}|{k.enabled}|{k.color}|{k.range:F6}|{k.intensity:F6}|{k.cullingMask}|{k.type}|{k.shadows}|{k.transform.localToWorldMatrix}");
    static int Key(MeshRenderer r)=>r.TryGetComponent<MeshFilter>(out var f)&&f.sharedMesh?f.sharedMesh.GetInstanceID():0;
    static string R(MeshRenderer r)=>FormattableString.Invariant($"{r.GetInstanceID()}|{r.enabled}|{r.bounds.min:F6}|{r.bounds.max:F6}|{Key(r)}|{string.Join(";",r.sharedMaterials.Select(m=>m?m.GetInstanceID():0))}");
    static Material M(string n,string hex,float rough=.12f,float wax=0)
    {
        var path=Prefix+n+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!m){m=new Material(Shader.Find("Standard")){name=n};AssetDatabase.CreateAsset(m,path);}
        Need(ColorUtility.TryParseHtmlString("#"+hex,out var c),"local paper finish");
        c.a=wax>0?wax:1;m.color=c;
        m.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ModelCityBeyond/P3Q soft south dust in daylight.asset");
        m.SetFloat("_Glossiness",rough);
        if(wax>0){
           m.SetOverrideTag("RenderType","Transparent");m.SetFloat("_Mode",2);
           m.SetInt("_SrcBlend",(int)BlendMode.SrcAlpha);m.SetInt("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
           m.SetInt("_ZWrite",0);m.EnableKeyword("_ALPHABLEND_ON");m.renderQueue=2980;
        }
        EditorUtility.SetDirty(m);return m;
    }
    sealed class Stock{
        readonly List<Vector3> v=new();readonly List<Vector2> uv=new();readonly List<int>[] g=Enumerable.Range(0,5).Select(_=>new List<int>()).ToArray();
        public void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 n,int k,float scale=1f){
            int i=v.Count;
            foreach(var q in new[]{a,b,c,d}){
                v.Add(q);uv.Add((Mathf.Abs(n.y)>.53f?new Vector2(q.x,q.z):Mathf.Abs(n.z)>.53f?new Vector2(q.x,q.y):new Vector2(q.z,q.y))*scale);
            }
            g[k].AddRange(Vector3.Dot(Vector3.Cross(b-a,c-a),n)>0?new[]{i,i+1,i+2,i,i+2,i+3}:new[]{i,i+2,i+1,i,i+3,i+2});
        }
        public void B(Vector3 a,Vector3 d,int m)
        {
            Need(d.x>a.x&&d.y>a.y&&d.z>a.z,"positive actual support");
            var b=V(d.x,a.y,a.z);var c=V(d.x,d.y,a.z);var e=V(a.x,d.y,a.z);
            var A=V(a.x,a.y,d.z);var B=V(d.x,a.y,d.z);var E=V(a.x,d.y,d.z);
            Q(a,b,c,e,Vector3.back,m);Q(A,B,d,E,Vector3.forward,m);Q(a,A,E,e,Vector3.left,m);Q(b,B,d,c,Vector3.right,m);
            Q(e,c,d,E,Vector3.up,m);Q(a,b,B,A,Vector3.down,m);
        }
        public Mesh Save(string n)
        {
            var m=new Mesh{name=n};m.SetVertices(v);m.SetUVs(0,uv);m.subMeshCount=g.Length;
            for(int i=0;i<g.Length;i++)m.SetTriangles(g[i],i);
            m.RecalculateBounds();m.RecalculateNormals();
            string p=Prefix+n+".asset";var old=AssetDatabase.LoadAssetAtPath<Mesh>(p);
            if(!old){AssetDatabase.CreateAsset(m,p);return m;}
            EditorUtility.CopySerialized(m,old);UnityEngine.Object.DestroyImmediate(m);return old;
        }
    }
    static Mesh Page(Bounds bench,Bounds square)
    {
        var f=new Stock();
        // Same real top and folding square. Fresh working stock underneath the old square;
        // the unsupported front sheet crosses the actual apron with a small, soft bend.
        Vector3 P(float u,float t,float lift=0){
            float x=-37.740f+.712f*u+.005f*Mathf.Sin(t*6.6f+u*4.3f);
            float z=Mathf.Lerp(-2.175f,-2.404f,t)+.006f*Mathf.Sin(u*9.5f)*t*t;
            float dt=Mathf.Max(0,bench.min.z-z);
            float settled=Mathf.Min(square.min.y-.0023f,bench.max.y+.0105f);
            return V(x,settled+.0016f*Mathf.Sin(u*19f+t*.8f)*t-Mathf.Pow(dt/.044f,1.41f)*.077f+lift,z);
        }
        for(int x=0;x<37;x++)for(int k=0;k<30;k++){
            float a=x/37f,b=(x+1)/37f,t=k/30f,T=(k+1)/30f;
            f.Q(P(a,t),P(b,t),P(b,T),P(a,T),Vector3.up,k>=29?2:0,6f);
            f.Q(P(a,t,-.0016f),P(b,t,-.0016f),P(b,T,-.0016f),P(a,T,-.0016f),Vector3.down,1,6f);
        }
        for(int j=0;j<37;j++){
            float x=j/37f,X=(j+1)/37f;
            f.Q(P(x,1),P(X,1),P(X,1,-.0016f),P(x,1,-.0016f),Vector3.back,1,6f);
        }
        // Practical marks like a partly cut door blank, not instructional ink or a new prompt.
        void Line(float startU,float startT,float endU,float endT,float q,int slot){
            Vector2 s=new Vector2(startU,startT),e=new Vector2(endU,endT),d=e-s;
            var n=new Vector2(-d.y,d.x).normalized*q;
            Vector3 Q(float t,Vector2 off){var u=Vector2.Lerp(s,e,t)+off;return P(u.x,u.y,.00077f);}
            for(int i=0;i<14;i++){
                float t=i/14f,T=(i+1)/14f;
                f.Q(Q(t,-n),Q(T,-n),Q(T,n),Q(t,n),Vector3.up,slot,5f);
            }
        }
        Line(.09f,.27f,.38f,.29f,.0047f,3);Line(.38f,.29f,.38f,.53f,.0047f,3);
        Line(.38f,.53f,.53f,.53f,.0047f,3);Line(.55f,.53f,.70f,.53f,.0044f,3);
        Line(.12f,.71f,.39f,.70f,.0038f,3);
        // Two old reddish wood scraps and a low press weight; all clear of the actual grip.
        float y=bench.max.y+.0135f;
        f.B(V(-37.720f,y,-2.307f),V(-37.671f,y+.007f,-2.200f),2);
        f.B(V(-37.704f,y+.007f,-2.276f),V(-37.655f,y+.014f,-2.220f),1);
        f.B(V(-37.739f,y+.002f,-2.243f),V(-37.715f,y+.019f,-2.209f),4);
        // Unfinished stock curls back once at the left corner. It stays below
        // the actual lamp, does not imitate a display screen, and its end lies on oak.
        Vector3 Curl(float u,float t,float y=0)
        {
            float x=-37.836f+.205f*u+.004f*Mathf.Sin(u*10f)*t;
            float z=Mathf.Lerp(-2.094f,-1.920f,t);
            float h=.097f*Mathf.Pow(Mathf.Max(0,Mathf.Sin(t*Mathf.PI*.90f)),1.22f)*(1+.16f*Mathf.Sin(u*4.9f));
            return V(x,.835f+h+y,z);
        }
        for(int i=0;i<23;i++)for(int j=0;j<17;j++){
            float a=i/23f,A=(i+1)/23f,f0=j/17f,F=(j+1)/17f;
            if(i>18&&j>15-(i-18)/2)continue;
            f.Q(Curl(a,f0),Curl(A,f0),Curl(A,F),Curl(a,F),Vector3.up,j==16?1:0,6f);
            f.Q(Curl(a,f0,-.002f),Curl(A,f0,-.002f),Curl(A,F,-.002f),Curl(a,F,-.002f),Vector3.down,0,6f);
        }
        f.Q(Curl(0,0),Curl(1,0),Curl(1,0,-.002f),Curl(0,0,-.002f),Vector3.back,2,5f);
        return f.Save("same original worktable wears a single partly cut sheet and a low rolled offcut");
    }
    static Mesh Window(Bounds[] rails,out (float minx,float maxx,float z) site)
    {
        var f=new Stock();
        // Paper is carried by the actual fixed mullions, only in the two window bays behind the lamp.
        // The original repaired sash farther left and the continuous upper daylight are wholly open.
        float low=rails[0].center.x,hi=rails[^1].center.x;
        float z=rails.Min(a=>a.min.z)-.015f;
        site=(low,hi,z);
        for(int i=0;i<rails.Length-1;i++){
            float a=rails[i].center.x+.018f,b=rails[i+1].center.x-.018f;
            float baseY=1.10f+(i==1?.11f:0);
            float top=2.78f-(i==1?.15f:0);
            Vector3 P(float u,float t,float off=0){
                float x=Mathf.Lerp(a,b,u);float y=Mathf.Lerp(baseY,top,t)+.027f*Mathf.Sin(u*Mathf.PI)*(1-t);
                float depth=z+.020f*Mathf.Sin(u*7.4f)*Mathf.Sin(t*Mathf.PI)+off;
                return V(x,y,depth);
            }
            for(int j=0;j<22;j++)for(int k=0;k<10;k++){
                float u=j/22f,U=(j+1)/22f,t=k/10f,T=(k+1)/10f;
                f.Q(P(u,t),P(U,t),P(U,T),P(u,T),Vector3.back,0,.54f);
                f.Q(P(u,t,.008f),P(U,t,.008f),P(U,T,.008f),P(u,T,.008f),Vector3.forward,0,.54f);
            }
            f.B(V(a-.013f,top-.024f,z-.014f),V(b+.013f,top+.025f,z+.016f),1);
            f.B(V(a-.018f,baseY-.019f,z-.016f),V(b+.018f,baseY+.018f,z+.015f),1);
            foreach(float x in new[]{a+.055f,b-.054f})
                f.B(V(x-.010f,top-.048f,z-.025f),V(x+.011f,top+.070f,z+.004f),2);
        }
        return f.Save("only the fixed window behind the workbench holds actual wax paper");
    }
    static MeshRenderer Put(Transform parent,string n,Mesh m,Material[] mat)
    {
        var o=new GameObject(n){layer=8};o.transform.SetParent(parent,true);o.transform.position=Vector3.zero;
        o.AddComponent<MeshFilter>().sharedMesh=m;var r=o.AddComponent<MeshRenderer>();r.sharedMaterials=mat;
        r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=true;return r;
    }
    public static void Prepare()
    {
        var qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
        try{
            var s=EditorSceneManager.OpenScene(Scene);var p=All<ModelCityP0>(s).Single();
            var all=All<MeshRenderer>(s);MeshRenderer One(string n)=>all.Single(r=>r.name==n);
            var paper=One("A single rough layout cut by the small model");var tracing=One("Cut-away pen marks live on the actual workbench paper");
            var desk=One("The actual reachable edge of the solid working table");var square=One("P3H actual hand-size folding square");
            var lamp=One("Same spun brass lamp at workshop scale");var vent=One("P4C actual repaired sash before the red door");
            Physics.SyncTransforms();
            var mullions=p.studio.GetComponentsInChildren<Collider>(true).Where(k=>k.name.StartsWith("SM_MC_L0_NorthWindowMullion",StringComparison.Ordinal)).OrderBy(k=>k.bounds.center.x).ToArray();
            int i=Enumerable.Range(0,mullions.Length).OrderBy(j=>Mathf.Abs(mullions[j].bounds.center.x+33.4f)).First();
            var rails=mullions.Skip(i).Take(3).Select(r=>r.bounds).ToArray();
            File.WriteAllLines(Path.Combine(qa,"p4m-before-bounds.txt"),new[]{desk,square,lamp,paper,tracing,vent}.Select(r=>$"{r.name}: {r.bounds.min:F5} to {r.bounds.max:F5}").Concat(mullions.Select(r=>$"{r.name}: {r.bounds.min:F5} to {r.bounds.max:F5}")));
            Need(mullions.Length==9&&rails.Length==3&&rails[0].min.x>vent.bounds.max.x+2&&
                desk.GetComponent<Collider>()&&paper.enabled&&tracing.enabled&&square.enabled&&lamp.enabled&&
                !paper.GetComponent<Collider>()&&!tracing.GetComponent<Collider>(), "audited original moveable-free worktable and intact existing sash; paper lies off the operator's body");
            var old=all.Where(r=>r!=paper&&r!=tracing).ToArray();var stamp=old.Select(R).ToArray();
            var coll=All<Collider>(s).Select(C).ToArray();var lights=All<Light>(s).Select(L).ToArray();
            var root=new GameObject("P4M / original table already had a piece of work on it").transform;
            root.SetParent(p.studio,true);root.position=Vector3.zero;
            var a=M("stiff warm cutting paper not another sign","c9b58b",.10f);
            var ink=M("unpainted back side of the cut","a09071",.10f);
            var red=M("used almost rust-red edge, never a painted pointer","8e5244",.14f);
            var lines=M("old graphite from the actual trial cut","62665b",.13f);
            var dark=M("quiet steel on the wood face","535c54",.18f);
            var m=Put(root,"P4M work stopped against the actual old table edge",Page(desk.bounds,square.bounds),new[]{a,ink,red,lines,dark});
            var open=M("thin grey sage wax paper on the north workshop sash","a9ad90",.08f,.62f);
            var simple=M("existing window color at the fine held edge","817961",.13f);
            var w=Put(root,"P4M actual fixed bay casts no new pool of light",Window(rails,out var site),new[]{open,simple,dark,simple,dark});
            var visual=root.gameObject.AddComponent<ModelCityOpeningWorkingTable>();
            visual.oldPage=paper;visual.oldTracing=tracing;visual.newPage=m;visual.diffuser=w;
            visual.pale=w.sharedMaterials;
            visual.ForReview(true);
            Physics.SyncTransforms();
            Need(coll.Length==547&&coll.SequenceEqual(All<Collider>(s).Select(C))&&lights.SequenceEqual(All<Light>(s).Select(L))&&
                stamp.SequenceEqual(old.Select(R))&&!root.GetComponentInChildren<Collider>()&&
                m.bounds.min.x>=desk.bounds.min.x&&m.bounds.max.x<=desk.bounds.max.x&&m.bounds.min.z<desk.bounds.min.z&&m.bounds.max.y<1.115f&&w.bounds.min.z>4.9f&&
                w.bounds.min.x>vent.bounds.max.x+1.5f&&w.bounds.max.y<2.92f,
                 "existing lens, lights, desk, vent, actual geometry and finale untouched");
            Need(EditorSceneManager.MarkSceneDirty(s)&&EditorSceneManager.SaveScene(s),"independent candidate original opening only");
            PlayerSettings.bundleVersion="0.89.0";AssetDatabase.SaveAssets();
            File.WriteAllText(Path.Combine(qa,"p4m-seal.txt"),FormattableString.Invariant(
                $"{coll.Length} exact original colliders, {lights.Length} original lighting records, {old.Length} other original render stamps. Actual table, lamp, miniature, small and 50x squares, route, latch and repaired sash untouched. Existing material comes out of two bare window bays {site.minx:F3}..{site.maxx:F3}, and from the true table edge only. Linked midsection and finale scene never opened by this generator.\n"));
            EditorApplication.Exit(0);
        }catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(qa,"p4m-error.txt"),e.ToString());EditorApplication.Exit(97);}
    }
}
