using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class ModelCityWorkingLight
{
    const string Prefix="Assets/ModelCityBeyond/P4D ";
    const string L0="Assets/ModelCityP0/ModelCity_P0.unity";
    const string LINK="Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity";
    static readonly Vector3 Return=V(265f,4.2f,180f);
    static readonly Vector3 Shaft=V(-40.06f,4.75f,5.27f);
    static readonly Vector3 Selected=V(-37.23f,.831f,-2.052f);
    static Vector3 V(float x,float y,float z)=>new(x,y,z);
    static void Need(bool b,string x){if(!b)throw new InvalidOperationException(x);}
    static T[] All<T>(Scene s) where T:Component=>s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<T>(true)).ToArray();
    static string C(Collider k)=>FormattableString.Invariant($"{k.GetInstanceID()}|{k.enabled}|{k.isTrigger}|{k.gameObject.activeInHierarchy}|{k.gameObject.layer}|{k.transform.localToWorldMatrix}|{k.bounds.min:F6}|{k.bounds.max:F6}");
    static string L(Light l)=>FormattableString.Invariant($"{l.GetInstanceID()}|{l.enabled}|{l.cullingMask}|{l.type}|{l.color}|{l.range:F5}|{l.intensity:F6}|{l.spotAngle:F4}|{l.innerSpotAngle:F4}|{l.shadows}|{l.transform.localToWorldMatrix}");
    static Color Tint(string h){Need(ColorUtility.TryParseHtmlString("#"+h,out var c),h);return c;}
    static Material Finish(string n,string h,string src="",float em=0)
    {
        var f=Prefix+n+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(f);
        if(!m){m=new Material(Shader.Find("Standard")){name=n};AssetDatabase.CreateAsset(m,f);}
        m.color=Tint(h);m.mainTexture=src.Length==0?null:AssetDatabase.LoadAssetAtPath<Texture2D>(src);
        m.SetFloat("_Glossiness",.13f);
        if(em>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",m.color*em);}
        EditorUtility.SetDirty(m);return m;
    }
    sealed class Form
    {
        readonly List<Vector3> p=new();readonly List<Vector2> uv=new();readonly List<int>[] ix;
        public Form(int capacity){ix=Enumerable.Range(0,capacity).Select(_=>new List<int>()).ToArray();}
        public void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 n,int m)
        {
            int i=p.Count;
            foreach(var w in new[]{a,b,c,d}){
                p.Add(w);uv.Add((Mathf.Abs(n.y)>.55f?new Vector2(w.x,w.z):Mathf.Abs(n.z)>.55f?new Vector2(w.x,w.y):new Vector2(w.z,w.y))*.76f);
            }
            ix[m].AddRange(Vector3.Dot(Vector3.Cross(b-a,c-a),n)>=0?new[]{i,i+1,i+2,i,i+2,i+3}:new[]{i,i+2,i+1,i,i+3,i+2});
        }
        public void Tri(Vector3 a,Vector3 b,Vector3 c,Vector3 n,int m)
        {
            int i=p.Count;foreach(var w in new[]{a,b,c}){p.Add(w);uv.Add(new Vector2(w.x,w.z)*.76f);}
            ix[m].AddRange(Vector3.Dot(Vector3.Cross(b-a,c-a),n)>=0?new[]{i,i+1,i+2}:new[]{i,i+2,i+1});
        }
        public void Box(Vector3 a,Vector3 d,int m,int edge=-1)
        {
            Need(d.x>a.x&&d.y>a.y&&d.z>a.z,"closed positive solid");if(edge<0)edge=m;
            var b=V(d.x,a.y,a.z);var c=V(d.x,d.y,a.z);var e=V(a.x,d.y,a.z);
            var A=V(a.x,a.y,d.z);var B=V(d.x,a.y,d.z);var E=V(a.x,d.y,d.z);
            Q(a,b,c,e,Vector3.back,m);Q(A,B,d,E,Vector3.forward,m);
            Q(a,A,E,e,Vector3.left,edge);Q(b,B,d,c,Vector3.right,edge);
            Q(e,c,d,E,Vector3.up,m);Q(a,b,B,A,Vector3.down,edge);
        }
        public void Beam(Vector3 a,Vector3 b,float width,int m)
        {
            var d=(b-a).normalized;
            var x=Vector3.Cross(d,Mathf.Abs(d.z)>.919f?Vector3.right:Vector3.forward).normalized*width*.5f;
            var y=Vector3.Cross(d,x).normalized*width*.5f;
            Q(a-x-y,b-x-y,b+x-y,a+x-y,-y,m);Q(a-x+y,b-x+y,b+x+y,a+x+y,y,m);
            Q(a-x-y,b-x-y,b-x+y,a-x+y,-x,m);Q(a+x-y,b+x-y,b+x+y,a+x+y,x,m);
            Q(a-x-y,a+x-y,a+x+y,a-x+y,-d,m);Q(b-x-y,b+x-y,b+x+y,b-x+y,d,m);
        }
        public Mesh Save(string n)
        {
            var m=new Mesh{name=n};if(p.Count>=65535)m.indexFormat=IndexFormat.UInt32;
            m.SetVertices(p);m.SetUVs(0,uv);m.subMeshCount=ix.Length;
            for(int i=0;i<ix.Length;i++)m.SetTriangles(ix[i],i);
            m.RecalculateNormals();m.RecalculateBounds();
            string path=Prefix+n+".asset";var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!old){AssetDatabase.CreateAsset(m,path);return m;}
            EditorUtility.CopySerialized(m,old);UnityEngine.Object.DestroyImmediate(m);return old;
        }
    }
    static Transform Group(string name,Transform parent,int layer,Vector3 at)
    {
        var g=new GameObject(name){layer=layer}.transform;g.SetParent(parent,true);g.position=at;return g;
    }
    static MeshRenderer Put(Transform parent,string name,Mesh mesh,Material[] paints,Vector3 pos,Quaternion yaw,float scale=1,bool shadow=false)
    {
        var g=Group(name,parent,parent.gameObject.layer,pos);g.rotation=yaw;g.localScale=Vector3.one*scale;
        g.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;var r=g.gameObject.AddComponent<MeshRenderer>();
        r.sharedMaterials=paints;r.shadowCastingMode=shadow?ShadowCastingMode.TwoSided:ShadowCastingMode.Off;
        r.receiveShadows=true;return r;
    }
    static Mesh Blind()
    {
        var f=new Form(6);
        f.Box(V(-43.716f,5.459f,5.144f),V(-26.402f,5.56f,5.256f),1,3);
        // Unevenly rolled cloth leaves the real window and its low repair visible. The original
        // sun comes through a full open sash at x=-40.7..-39.15, not a point light under the desk.
        var clothWidths=new[]{(-43.62f,-40.77f),(-39.18f,-35.12f),(-34.9f,-30.832f),(-30.6f,-26.54f)};
        var rolledLength=new[]{2.14f,1.35f,1.78f,1.09f};
        for(int s=0;s<clothWidths.Length;s++){
            var r=clothWidths[s];
            Vector3 D(float u,float v,float thick=0){
                float width=r.Item2-r.Item1;
                return V(r.Item1+width*u+.018f*Mathf.Sin(u*8.4f)*v,
                    5.493f-v*(rolledLength[s]+.085f*Mathf.Sin(u*2.6f+s*.51f)),5.23f+thick-.032f*Mathf.Sin(u*20f+s)*v);
            }
            for(int i=0;i<18;i++)for(int j=0;j<10;j++){
                float a=i/18f,b=(i+1f)/18f,c=j/10f,d=(j+1f)/10f;
                int tone=j==9?1:3;
                f.Q(D(a,c),D(b,c),D(b,d),D(a,d),Vector3.back,tone);
                f.Q(D(a,c,.014f),D(b,c,.014f),D(b,d,.014f),D(a,d,.014f),Vector3.forward,tone);
            }
            f.Beam(D(.002f,1)+V(0,.012f,.003f),D(.999f,1)+V(0,.012f,.003f),.030f,1);
            for(int i=0;i<4;i++){
                var x=Mathf.Lerp(r.Item1+.10f,r.Item2-.10f,i/3f);
                f.Box(V(x-.021f,5.426f,5.173f),V(x+.021f,5.545f,5.262f),2);
            }
        }
        return f.Save("one genuinely open bay between rolled north workshop blinds");
    }
    static Mesh Draft()
    {
        var f=new Form(6);
        Vector3 P(float u,float v,float extra=0){
            float x=-37.828f+.218f*u+.0094f*Mathf.Sin(v*4.5f);
            float z=Mathf.Lerp(-2.174f,-2.398f,v)+.005f*Mathf.Sin(u*7f);
            float falling=Mathf.Pow(Mathf.Max(0,(v-.79f)/.21f),1.52f);
            float y=.834f+.0013f*Mathf.Sin(u*16.6f+v*6)*v-.061f*falling+extra;
            return V(x,y,z);
        }
        for(int i=0;i<35;i++)for(int j=0;j<23;j++){
            float a=i/35f,b=(i+1f)/35f,c=j/23f,d=(j+1f)/23f;
            int color=j>=21?5:j==20?1:0;
            f.Q(P(a,c),P(b,c),P(b,d),P(a,d),Vector3.up,color);
            f.Q(P(a,c,-.0018f),P(b,c,-.0018f),P(b,d,-.0018f),P(a,d,-.0018f),Vector3.down,1);
        }
        void Line(float a,float b,float c,float d,float w,int mat){
            var u=new Vector2(a,b);var v=new Vector2(c,d);var p=v-u;var t=new Vector2(-p.y,p.x).normalized*w;
            Vector3 Lay(float x,Vector2 j){var q=Vector2.Lerp(u,v,x)+j;return P(q.x,q.y,.00087f);}
            for(int i=0;i<17;i++){
                float x=i/17f,y=(i+1f)/17f;
                f.Q(Lay(x,-t),Lay(y,-t),Lay(y,t),Lay(x,t),Vector3.up,mat);
            }
        }
        Line(.145f,.70f,.145f,.33f,.009f,2);Line(.145f,.33f,.43f,.33f,.009f,2);
        Line(.43f,.33f,.43f,.501f,.009f,2);Line(.43f,.501f,.611f,.501f,.009f,2);
        Line(.72f,.501f,.871f,.501f,.009f,2); // the worker has not finished the torn line
        Line(.21f,.276f,.708f,.276f,.011f,5);
        for(int i=0;i<7;i++)Line(.19f+.092f*i,.267f,.19f+.092f*i,.230f,.005f,2);
        f.Box(V(-37.807f,.8355f,-2.266f),V(-37.789f,.8430f,-2.248f),4,2);
        return f.Save("halted tracing on the actual table where the same work stopped");
    }
    static void Studio(Transform studio,Scene scene,Mesh blind,Mesh paper,Material[] m,ModelCityBeyond b,List<string> report,List<Light> permitted)
    {
        bool later=b;var d=later?Return:Vector3.zero;int layer=later?ModelCityBeyond.ArtLayer:8;
        var old=studio.GetComponentsInChildren<MeshRenderer>(true);
        var bench=old.Single(r=>r.name=="The actual reachable edge of the solid working table");
        Need(bench.GetComponent<Collider>()&&Vector3.Distance(bench.bounds.max-d,V(-36.5675f,.828f,-1.8760f))<.003f,"exact old real lamp table at both ends");
        var brackets=Group(later?"P4D same work left on the desk behind the actual red frame":"P4D first desk still holds an unfinished tracing",studio,layer,d);
        var wing=Put(brackets,later?"P4D returned original window keeps the same apertured blinds":"P4D aperture leaves one broad path of actual sunlight",blind,m,d,Quaternion.identity,1,true);
        var draft=Put(brackets,later?"P4D return / unfinished sheet fixed to the original work table":"P4D unfinished sheet fixed to the original work table",paper,m,d,Quaternion.identity,1);
        Need(wing.bounds.min.y-d.y>2.40f&&Math.Abs(draft.bounds.max.y-d.y-bench.bounds.max.y+d.y)<.08f
             &&draft.bounds.min.z<bench.bounds.min.z&&draft.bounds.min.x>bench.bounds.min.x
             &&draft.bounds.max.x<d.x-37.586f&&draft.bounds.max.z<bench.bounds.max.z,
             "only the real raised sample and its overhanging paper, no fake floor or newly occluded scale tool");
        Light chosen;var r=Quaternion.LookRotation(Selected-Shaft,Vector3.up);
        if(!later){
            var all=All<Light>(scene);
            chosen=all.Single(l=>l.name=="Studio window late-afternoon sunlight");
            var rim=all.Single(l=>l.name=="Studio model table warm pool");
            var diffuse=all.Single(l=>l.name=="Studio weak bounce below glazed panel");
            var rig=All<ModelCityP0FinaleLook>(scene).Single();
            permitted.Add(chosen);permitted.Add(rim);permitted.Add(diffuse);
            var mix=rig.lights.ToArray();
            foreach(int i in Enumerable.Range(0,mix.Length)){
                var l=mix[i].source;
                if(l==chosen){mix[i].day=1.03f;mix[i].dusk=.79f;}
                if(l==rim){mix[i].day=.20f;mix[i].dusk=.20f;}
                if(l==diffuse){mix[i].day=.265f;mix[i].dusk=.265f;}
            }
            rig.lights=mix;chosen.intensity=1.03f;rim.intensity=.20f;diffuse.intensity=.265f;
        }else{
            // Same ray in the real model. Existing runtime still owns the parent daylight intensity
            // when the player crosses the mat. Do not add a new camera-responsive light.
            chosen=b.lateWindow;permitted.Add(chosen);
            var fill=All<Light>(scene).Single(l=>l.name=="Small diffuse warm pool retained inside the open model section");
            permitted.Add(fill);fill.intensity=.31f;
        }
        Need(chosen.type==LightType.Directional&&chosen.shadows==LightShadows.Soft&&chosen.cullingMask==(1<<layer),"works on existing local daylight only");
        chosen.transform.rotation=r;chosen.color=Tint("ffe7c2");
        report.Add((later?"Return":"Opening")+": old daylight passes a real slit at "+(Shaft+d).ToString("F3")+" onto the original tabletop's unfinished (shared) paper. No light follows the camera.");
    }
    static Material Ink(Material from,string label,bool upper)
    {
       var path=Prefix+label+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
       var ink=new Material(from){name=label};
       Need(ink.HasProperty("_Study"),"linked ink must import optional local study branch");
       ink.SetFloat("_Study",1);ink.SetColor("_Ink",Tint(upper?"4a5350":"404846"));ink.SetColor("_Bone",Tint("797964"));
       if(!m){m=ink;AssetDatabase.CreateAsset(m,path);}else{EditorUtility.CopySerialized(ink,m);UnityEngine.Object.DestroyImmediate(ink);}
       EditorUtility.SetDirty(m);return m;
    }
    static void Middle(Scene s,ModelCityQ056 link,Material[] m,List<string> report,List<Light> permitted)
    {
        var a=All<MeshRenderer>(s);
        MeshRenderer R(string n)=>a.Single(t=>t.name==n);
        var layer=0;
        var root=Group("P4D new sections reveal the unchanged real shadow and bench",null,layer,Vector3.zero);
        var veil=R("P3L vellum laid under the two existing lower shadows");
        var original=veil.GetComponent<MeshFilter>().sharedMesh;
        Need(veil.bounds.max.y>.921f&&!veil.GetComponent<Collider>()&&link.shadowLook.nearInk&&link.shadowLook.farInk&&
           link.sun.bridgeCollision.Single() is MeshCollider,"real drawing below a protected showable path");
        // The apparent overlap was checked against the actual mesh: the raised turnovers are at
        // its sides, not inside the two working footprints. Keep the original vellum geometry.
        link.shadowLook.workingLightPrint=true;
        var vmat=veil.sharedMaterials.ToArray();vmat[0]=m[0];veil.sharedMaterials=vmat;
        var near=link.shadowLook.nearInk;var far=link.shadowLook.farInk;var span=link.sun.bridgeSurface.Single();
        var shared=Ink(near.sharedMaterial,"both true lower shadows repeat the same soft edges",false);
        near.sharedMaterial=shared;far.sharedMaterial=shared;
        span.sharedMaterial=Ink(span.sharedMaterial,"only the original joined bridge carries the raised wet ink",true);
        // Only the top visual bead is narrowed. The opaque/transparent gameplay rail's BOX is original.
        var top=a.Single(r=>r.name=="Fine rail edge lets both footprints show through the existing glass"&&r.bounds.min.y>4.9f);
        var rail=a.Single(r=>r.name=="Opaque south edge rail outside both receiver shoes"&&r.bounds.center.x>110);
        var border=rail.GetComponent<BoxCollider>();Need(top.enabled&&!top.GetComponent<Collider>()&&border&&border.enabled,"actual south barrier must survive");
        var box=top.bounds;top.enabled=false;
        var n=new Form(6);
        n.Box(V(box.min.x,4.949f,51.844f),V(box.max.x,4.974f,51.894f),2,1);
        var trim=Put(root,"P4D new chamfer spans the old glass top rather than blocking the well",n.Save("new thin glass top over the unchanged south barrier"),m,Vector3.zero,Quaternion.identity);
        Need(trim.bounds.min.z>=border.bounds.min.z&&trim.bounds.max.z<=border.bounds.max.z&&trim.bounds.max.y<=border.bounds.max.y,"bead fits inside the intact original barrier");
        // Add real working paper to the existing lower binding bench, not suspended over a traversable surface.
        var bench=R("P3W grounded binding bench visibly beneath the actual scale workstation");
        Need(bench.bounds.max.y>3.83f&&bench.bounds.max.y<3.88f&&!bench.GetComponent<Collider>(),"known stationary used furniture below existing walkway");
        var f=new Form(6);
        Vector3 P(float u,float v,float extra=0)=>V(113.48f+4.20f*u+.073f*Mathf.Sin(v*4.4f),3.868f+extra-.17f*Mathf.Pow(Mathf.Max(0,(v-.89f)/.11f),1.57f),
             72.99f-2.655f*v+.046f*Mathf.Sin(u*7.2f));
        for(int i=0;i<38;i++)for(int j=0;j<27;j++){
            float u=i/38f,U=(i+1f)/38f,v=j/27f,W=(j+1f)/27f;
            f.Q(P(u,v),P(U,v),P(U,W),P(u,W),Vector3.up,j>23?1:0);
        }
        void Stroke(float x,float y,float a0,float b0,float w,int mat){
           var u=new Vector2(x,y);var v=new Vector2(a0,b0);var delta=v-u;var n=new Vector2(-delta.y,delta.x).normalized*w;
           Vector3 Pt(Vector2 k)=>P(k.x,k.y,.0069f);
           for(int i=0;i<31;i++){
                var a=Vector2.Lerp(u,v,i/31f);var b=Vector2.Lerp(u,v,(i+1)/31f);
                f.Q(Pt(a-n),Pt(b-n),Pt(b+n),Pt(a+n),Vector3.up,mat);
           }
        }
        Stroke(.12f,.19f,.12f,.65f,.008f,2);Stroke(.12f,.65f,.39f,.65f,.008f,2);
        Stroke(.39f,.65f,.39f,.48f,.008f,2);Stroke(.39f,.48f,.52f,.48f,.008f,2);
        Stroke(.63f,.48f,.87f,.48f,.008f,2);Stroke(.26f,.24f,.82f,.24f,.012f,5);
        for(int i=0;i<7;i++)Stroke(.21f+i*.088f,.72f,.21f+i*.088f,.77f,.003f,2);
        var draw=Put(root,"P4D real working print set on the same far lower table",f.Save("original lower bench paper echoes the unfinished workshop drawing"),m,Vector3.zero,Quaternion.identity);
        Need(draw.bounds.min.x>bench.bounds.min.x&&draw.bounds.max.x<bench.bounds.max.x&&draw.bounds.min.z>bench.bounds.min.z&&draw.bounds.max.z<bench.bounds.max.z,
           "no extra solid table, placement kept on the top of the exact lower desk");
        var r=R("P3W second stone opening frames actual light beyond the lamp");
        Need(r.bounds.max.y>14&&!r.GetComponent<Collider>(),"real third height rock window remains open");
        var light=All<Light>(s).Single(t=>t.name=="P3X real worktable catches reflected paper daylight through the opened sill");
        permitted.Add(light);
        light.intensity=1.67f;
        // Baseline arch lighting and original moving master light remain exactly as authored.
        report.Add($"Middle: retained original vellum. Actual low print shifts closer to the previously blind optical path in Middle only; the original caster drive, final mesh and collider state are untouched. Rail cap fits inside earlier barrier; working lamps remain. A real unfinished drawing is grounded on the old lower bench, not added to the upper route.");
    }
    public static void Prepare()
    {
        var qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
        try{
            string felt="Assets/ModelCityQ08/Fold atelier long matte paper fibre material.asset";
            string ash="Assets/ModelCityBeyond/P3Q curled warm timber grain.asset";
            var m=new[]{Finish("matte pale tracing stock catches the single cut of daylight","c6b696",felt,.054f),
              Finish("quiet smoked inner hem and old timber","716451",ash,.035f),
              Finish("graphite inside an unclosed construction line","555c54",felt,.06f),
              Finish("dull flax cloth blocks incidental glare","a89f8b",felt,.093f),
              Finish("age-browned brass hand weight","9b7957",ash,.06f),
              Finish("spent red pigment where a worker stopped","a35c46",felt,.052f)};
            bool keepStudio=Array.IndexOf(Environment.GetCommandLineArgs(),"-p4e-p4c-studio-light")>=0;
            var blind=keepStudio?null:Blind();var paper=keepStudio?null:Draft();var report=new List<string>();
            if(keepStudio)report.Add("This branch preserves P4C source studio and return light, intact; only the proven P4D middle assembly is rebuilt.");
            foreach(string path in new[]{L0,LINK}){
                var s=EditorSceneManager.OpenScene(path);
                Physics.SyncTransforms();var c=All<Collider>(s).Select(C).ToArray();
                var holders=All<Light>(s);var seals=holders.ToDictionary(l=>l,L);
                var permit=new List<Light>();
                if(path==L0){var p=All<ModelCityP0>(s).Single();if(!keepStudio)Studio(p.studio,s,blind,paper,m,null,report,permit);}
                else {var p=All<ModelCityQ056>(s).Single();Middle(s,p,m,report,permit);if(!keepStudio)Studio(p.beyond.exactStudio,s,blind,paper,m,p.beyond,report,permit);}
                Physics.SyncTransforms();
                Need(c.Length==(path==L0?547:429)&&c.SequenceEqual(All<Collider>(s).Select(C))&&holders.Length==All<Light>(s).Length&&
                    seals.Where(x=>!permit.Contains(x.Key)).All(x=>x.Value==L(x.Key)), "all original geometry contacts, mechanisms and non-scoped lights must remain identical");
                report.Add(s.path+": "+c.Length+" exact collision signatures. Intentional lighting edits limited to "+string.Join(", ",permit.Select(l=>l.name)));
                Need(EditorSceneManager.MarkSceneDirty(s)&&EditorSceneManager.SaveScene(s),"save generation in independent prototype");
            }
            PlayerSettings.bundleVersion="0.80.0";AssetDatabase.SaveAssets();File.WriteAllLines(Path.Combine(qa,"p4d-seal.txt"),report);EditorApplication.Exit(0);
        }catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(qa,"p4d-fail.txt"),e.ToString());EditorApplication.Exit(82);}
    }
}
