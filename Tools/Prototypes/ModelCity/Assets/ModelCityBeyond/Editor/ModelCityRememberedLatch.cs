using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class ModelCityRememberedLatch
{
    const string Path0="Assets/ModelCityP0/ModelCity_P0.unity", Path1="Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity";
    const string Dir="Assets/ModelCityBeyond/P4E ";
    static Vector3 V(float x,float y,float z)=>new(x,y,z);
    static T[] All<T>(Scene s) where T:Component=>s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<T>(true)).ToArray();
    static void Need(bool x,string why){if(!x)throw new InvalidOperationException(why);}
    static string Seal(Collider c)=>FormattableString.Invariant($"{c.GetInstanceID()}|{c.GetType().Name}|{c.bounds.min:F6}|{c.bounds.max:F6}|{c.transform.localToWorldMatrix}|{c.isTrigger}|{c.enabled}|{c.gameObject.layer}|{c.gameObject.activeInHierarchy}");
    static string LightSeal(Light l)=>FormattableString.Invariant($"{l.GetInstanceID()}|{l.transform.localToWorldMatrix}|{l.cullingMask}|{l.color}|{l.intensity:F6}|{l.range:F6}|{l.type}|{l.shadows}|{l.enabled}");
    static Material Paint(string name,string hex,float gloss,float glow)
    {
        var path=Dir+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!m){m=new Material(Shader.Find("Standard")){name=name};AssetDatabase.CreateAsset(m,path);}
        Need(ColorUtility.TryParseHtmlString("#"+hex,out var c),name);
        m.color=c;m.SetFloat("_Metallic",.14f);m.SetFloat("_Glossiness",gloss);
        if(glow>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",c*glow);}
        EditorUtility.SetDirty(m);return m;
    }
    sealed class Form
    {
        readonly List<Vector3> points=new();readonly List<int>[] index=Enumerable.Range(0,4).Select(_=>new List<int>()).ToArray();
        public void T(Vector3 a,Vector3 b,Vector3 c,int face,Vector3 normal)
        {
            int i=points.Count;points.AddRange(new[]{a,b,c});
            index[face].AddRange(Vector3.Dot(Vector3.Cross(b-a,c-a),normal)>=0?new[]{i,i+1,i+2}:new[]{i,i+2,i+1});
        }
        public void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int face,Vector3 normal){T(a,b,c,face,normal);T(a,c,d,face,normal);}
        public void Prism(Vector2[] ring,float a,float b,int front,int sides,float bevel=.075f){
            Need(ring.Length>=3&&b>a,"valid latch solid");
            float Cross(Vector2 u,Vector2 v)=>u.x*v.y-u.y*v.x;
            float ar=Enumerable.Range(0,ring.Length).Sum(i=>Cross(ring[i],ring[(i+1)%ring.Length]));
            if(ar<0)ring=ring.Reverse().ToArray();
            var center=ring.Aggregate(Vector2.zero,(u,v)=>u+v)/ring.Length;
            Vector3 Edge(Vector2 v,float z)=>new(v.x,v.y,z);
            Vector2 Lip(Vector2 x)=>x+(center-x)*bevel;
            var poly=Enumerable.Range(0,ring.Length).ToList();
            for(int pass=0;poly.Count>2&&pass<ring.Length*2;pass++){
                bool hit=false;
                for(int i=0;i<poly.Count;i++){
                    var k=poly[(i+poly.Count-1)%poly.Count];var j=poly[i];var h=poly[(i+1)%poly.Count];
                    var u=ring[k];var v=ring[j];var w=ring[h];
                    if(Cross(v-u,w-v)<.0000001f)continue;
                    bool Has(Vector2 t)=>Cross(v-u,t-u)>0&&Cross(w-v,t-v)>0&&Cross(u-w,t-w)>0;
                    if(poly.Any(n=>n!=k&&n!=j&&n!=h&&Has(ring[n])))continue;
                    T(Edge(Lip(u),b),Edge(Lip(v),b),Edge(Lip(w),b),front,Vector3.forward);
                    T(Edge(Lip(u),a),Edge(Lip(v),a),Edge(Lip(w),a),front,Vector3.back);
                    poly.RemoveAt(i);hit=true;break;
                }
                Need(hit,"non-self-intersecting cut profile must triangulate");
            }
            Need(poly.Count==2,"whole solid uses ear clipping");
            float cb=Mathf.Min(.005f,(b-a)*.19f);
            for(int i=0;i<ring.Length;i++){
                var u=ring[i];var v=ring[(i+1)%ring.Length];var n=V(v.y-u.y,u.x-v.x,0);
                Q(Edge(Lip(u),a),Edge(Lip(v),a),Edge(v,a+cb),Edge(u,a+cb),sides,n+Vector3.back);
                Q(Edge(u,a+cb),Edge(v,a+cb),Edge(v,b-cb),Edge(u,b-cb),sides,n);
                Q(Edge(u,b-cb),Edge(v,b-cb),Edge(Lip(v),b),Edge(Lip(u),b),sides,n+Vector3.forward);
            }
        }
        public Mesh Write(string name){
            var path=Dir+name+".asset";var m=new Mesh{name=name};
            m.SetVertices(points);m.subMeshCount=index.Length;
            for(int k=0;k<index.Length;k++)m.SetTriangles(index[k],k);
            m.RecalculateNormals();m.RecalculateBounds();
            var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(saved){EditorUtility.CopySerialized(m,saved);UnityEngine.Object.DestroyImmediate(m);return saved;}
            AssetDatabase.CreateAsset(m,path);return m;
        }
    }
    static Vector2[] X(params float[] a)=>Enumerable.Range(0,a.Length/2).Select(i=>new Vector2(a[i*2],a[i*2+1])).ToArray();
    static Vector2[] Circle(float x,float y,float r,int count)=>Enumerable.Range(0,count).Select(i=>new Vector2(x+r*Mathf.Cos(i*6.283185f/count),y+r*Mathf.Sin(i*6.283185f/count))).ToArray();
    static (Mesh arm,Mesh basePin,Mesh spindle) Shapes(){
        var body=new Form();
        // One long, pale tooth; one shorter blue-bound end. The notch is air, not a decal.
        body.Prism(X(.037f,-.059f,.036f,.064f,-.154f,.071f,-.234f,.139f,-.413f,.146f,-.496f,.098f,-.484f,.061f,
          -.344f,.062f,-.306f,.024f,-.340f,-.014f,-.430f,-.040f,-.449f,-.083f,-.416f,-.134f,-.349f,-.125f,-.243f,-.077f,-.148f,-.059f),-.025f,.025f,0,1,.040f);
        body.Prism(X(-.334f,-.020f,-.413f,-.044f,-.431f,-.082f,-.409f,-.119f,-.353f,-.115f,-.298f,-.090f),-.029f,.029f,2,3,.044f);
        var pin=new Form();
        pin.Prism(X(-.073f,-.225f,.063f,-.225f,.10f,-.174f,.10f,.180f,.058f,.224f,-.073f,.224f,-.103f,.182f,-.103f,-.178f),-.050f,.0f,2,3);
        for(int i=-1;i<=1;i+=2)pin.Prism(Circle(0,i*.169f,.028f,12),-.063f,.021f,1,3);
        pin.Prism(Circle(0,0,.064f,20),-.027f,.038f,1,3);
        pin.Prism(Circle(0,0,.030f,14),.038f,.047f,0,1);
        var axle=new Form();
        axle.Prism(Circle(0,0,.038f,20),-.162f,.162f,1,3);
        return (body.Write("same punched profile with an actual air notch"),
             pin.Write("steel bearing sunk into the old right-hand wood"),
             axle.Write("one continuous spindle across both faces of the real leaf"));
    }
    static Transform G(string n,Transform parent,Vector3 local)
    {
        var t=new GameObject(n).transform;t.SetParent(parent,false);t.localPosition=local;t.gameObject.layer=parent.gameObject.layer;return t;
    }
    static MeshRenderer AddMesh(Transform t,Mesh m,Material[] materials){
        t.gameObject.AddComponent<MeshFilter>().sharedMesh=m;var r=t.gameObject.AddComponent<MeshRenderer>();r.sharedMaterials=materials;
        r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=true;return r;
    }
    static ModelCityGateRegister Add(string id,Transform p,Vector3 local,Quaternion rotation,(Mesh arm,Mesh basePin,Mesh spindle) m,Material[] paint){
        var h=G("P4E "+id+" fixed bearing to the original wood",p,local);h.localRotation=rotation;
        AddMesh(h,m.basePin,paint);var a=G("P4E "+id+" working negative-space latch",h,Vector3.zero);AddMesh(a,m.arm,paint);
        var control=h.gameObject.AddComponent<ModelCityGateRegister>();control.arm=a;control.Pose(0);
        return control;
    }
    static void AttachFirst(Scene s,(Mesh arm,Mesh basePin,Mesh spindle)m,Material[] paint,List<string> report){
        var p=All<ModelCityP0>(s).Single();
        var right=All<MeshRenderer>(s).Single(r=>r.name=="L0 G01 split lacquer post 1");
        Need(!p.firstGateRegister&&right.transform.IsChildOf(p.studio)&&Mathf.Abs(right.bounds.center.x+39.977f)<.022f,"original G01 right post known");
        // At the inside/rear shoulder of the old post. On its near face the fork was clipped by
        // the normal camera when actually pressing E; moving the bearing to the other timber lip
        // exposes both unbroken prongs while still staying out of the traversable line.
        var f=Add("entry",right.transform.parent,V(0,0,0),Quaternion.identity,m,paint);
        var t=f.transform;t.position=V(-40.034f,1.535f,-2.615f);
        // Power and mounting use identical handed orientation on both dry-fitting surfaces.
        t.rotation=Quaternion.identity;
        Need(t.position.x>right.bounds.min.x&&t.position.x<right.bounds.max.x&&t.position.y<right.bounds.max.y&&t.position.z>right.bounds.max.z-.03f&&t.position.z<right.bounds.max.z+.048f,"actual bracket attaches to original right jamb");
        p.firstGateRegister=f;
        report.Add("G01: physical aired fork is mounted on the original right jamb. Existing E contact only; original warp, action, stage, save and collider remain.");
    }
    static void AttachLast(Scene s,(Mesh arm,Mesh basePin,Mesh spindle)m,Material[] paint,List<string> report){
        var b=All<ModelCityBeyond>(s).Single();
        var leaf=b.doorPivot.GetComponentsInChildren<MeshRenderer>(true).Single(r=>r.name=="Moving door leaf, not a camera effect");
        var old=b.doorPivot.GetComponentsInChildren<MeshRenderer>(true).Single(r=>r.name=="Small brass plate touched before looking outside");
        Need(leaf.GetComponent<Collider>()&&old.enabled&&!old.GetComponent<Collider>()&&!b.returnGateRegister,"old real hinged leaf, one previous visual finger plate");
        old.enabled=false;
        var returnCatch=Add("return",b.doorPivot,V(1.466f,1.385f,.128f),Quaternion.identity,m,paint);
        // The wide outside look sees the back of the leaf. Fit the other hand's copy on
        // that actual face and link both with one counter-rotating steel through-spindle.
        var far=G("P4E real exterior bearing on the opposite side of the one leaf",b.doorPivot,V(1.466f,1.385f,-.128f));
        far.localRotation=Quaternion.Euler(180,0,0);
        AddMesh(far,m.basePin,paint);
        var second=G("P4E return exterior face of the same spindle",far,Vector3.zero);
        AddMesh(second,m.arm,paint);returnCatch.otherSide=second;returnCatch.Pose(0);
        var shaft=G("P4E one spindle runs through both sides of old door",b.doorPivot,V(1.466f,1.385f,0));
        var pin=AddMesh(shaft,m.spindle,paint);
        Need(pin.bounds.min.z<leaf.bounds.min.z&&pin.bounds.max.z>leaf.bounds.max.z&&
             returnCatch.arm.GetComponent<MeshFilter>().sharedMesh==second.GetComponent<MeshFilter>().sharedMesh,
             "no front-only card or unjoined second lever");
        b.returnGateRegister=returnCatch;
        Need(leaf.transform.localPosition.x>0&&returnCatch.transform.localPosition.x<leaf.transform.localPosition.x+.80f,"real finger plate position on the original moving leaf");
        report.Add("G0E: this separate exit replay uses the very same asset and paint at 1:1, attached to both physical sides of the original moving leaf on the same spindle, not a painted plaque or a claim that this is G01.");
    }
    public static void Prepare(){
        var qa=System.IO.Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
        try{
            var mats=new[]{Paint("bare brass on the longer prong","ceb179",.25f,.091f),
                Paint("knocked brass edge","95815f",.26f,.07f),Paint("dark blue bound shorter prong","3d6062",.17f,.066f),Paint("forged inner wall","403d38",.128f,.059f)};
            var mesh=Shapes();var report=new List<string>();
            foreach(var path in new[]{Path0,Path1}){
                var s=EditorSceneManager.OpenScene(path);
                Physics.SyncTransforms();
                var before=All<Collider>(s).Select(Seal).ToArray();var light=All<Light>(s).Select(LightSeal).ToArray();
                if(path==Path0)AttachFirst(s,mesh,mats,report);else AttachLast(s,mesh,mats,report);
                Physics.SyncTransforms();
                Need(before.Length==(path==Path0?547:429)&&before.SequenceEqual(All<Collider>(s).Select(Seal))&&light.SequenceEqual(All<Light>(s).Select(LightSeal)),
                    "all actual boundaries and P4C lighting retained");
                report.Add(path+" : "+before.Length+" exact unchanged colliders and "+light.Length+" unchanged lights.");
                Need(EditorSceneManager.MarkSceneDirty(s)&&EditorSceneManager.SaveScene(s),"save generated independent candidate");
            }
            PlayerSettings.bundleVersion="0.81.0";AssetDatabase.SaveAssets();
            File.WriteAllLines(System.IO.Path.Combine(qa,"p4e-seal.txt"),report);EditorApplication.Exit(0);
        }catch(Exception e){Debug.LogException(e);File.WriteAllText(System.IO.Path.Combine(qa,"p4e-error.txt"),e.ToString());EditorApplication.Exit(86);}
    }
}
