using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class ModelCityNorthClearSectionBuild
{
    const string Scene="Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity", Prefix="Assets/ModelCityQ07/P4J ";
    static T[] All<T>(Scene s) where T:Component=>s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<T>(true)).ToArray();
    static Vector3 V(float x,float y,float z)=>new(x,y,z);
    static void Need(bool c,string why){if(!c)throw new InvalidOperationException(why);}
    static string C(Collider k)=>FormattableString.Invariant($"{k.GetInstanceID()}|{k.name}|{k.enabled}|{k.isTrigger}|{k.gameObject.layer}|{k.gameObject.activeInHierarchy}|{k.bounds.min:F6}|{k.bounds.max:F6}|{k.transform.localToWorldMatrix}");
    static string L(Light k)=>FormattableString.Invariant($"{k.GetInstanceID()}|{k.enabled}|{k.color}|{k.range:F6}|{k.intensity:F6}|{k.cullingMask}|{k.type}|{k.shadows}|{k.transform.localToWorldMatrix}");
    static int MeshKey(MeshRenderer r)=>r.TryGetComponent<MeshFilter>(out var f)&&f.sharedMesh?f.sharedMesh.GetInstanceID():0;
    static string R(MeshRenderer r)=>FormattableString.Invariant($"{r.GetInstanceID()}|{r.enabled}|{r.bounds.min:F6}|{r.bounds.max:F6}|{MeshKey(r)}|{string.Join(";",r.sharedMaterials.Select(m=>m?m.GetInstanceID():0))}");
    static Material Existing(string name)
    {
        var x=AssetDatabase.LoadAssetAtPath<Material>("Assets/ModelCityQ07/"+name+".mat");
        Need(x,"existing original corridor palette "+name);return x;
    }
    static Material DarkIron(Material source)
    {
        string f=Prefix+"browned iron with one worn rounded upper edge.mat";
        var m=AssetDatabase.LoadAssetAtPath<Material>(f);
        if(!m){m=new Material(source);m.name="browned iron with one worn rounded upper edge";AssetDatabase.CreateAsset(m,f);}
        Need(ColorUtility.TryParseHtmlString("#514e43",out var c),"dark iron recipe");
        m.color=c;m.SetFloat("_Glossiness",.16f);m.DisableKeyword("_EMISSION");
        EditorUtility.SetDirty(m);return m;
    }
    sealed class Stock
    {
        readonly List<Vector3> v=new();readonly List<Vector2> uv=new();readonly List<int>[] t=Enumerable.Range(0,4).Select(_=>new List<int>()).ToArray();
        public void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 n,int m){
            int j=v.Count;
            foreach(var s in new[]{a,b,c,d}){
                uv.Add((Mathf.Abs(n.y)>.52f?new Vector2(s.x,s.z):Mathf.Abs(n.z)>.52f?new Vector2(s.x,s.y):new Vector2(s.z,s.y))*.37f);v.Add(s);
            }
            t[m].AddRange(Vector3.Dot(Vector3.Cross(b-a,c-a),n)>0?new[]{j,j+1,j+2,j,j+2,j+3}:new[]{j,j+2,j+1,j,j+3,j+2});
        }
        public void Tri(Vector3 a,Vector3 b,Vector3 c,Vector3 n,int m){
            int j=v.Count;foreach(var p in new[]{a,b,c}){v.Add(p);uv.Add(new Vector2(p.x,p.y)*.37f);}
            t[m].AddRange(Vector3.Dot(Vector3.Cross(b-a,c-a),n)>0?new[]{j,j+1,j+2}:new[]{j,j+2,j+1});
        }
        public void Box(Vector3 a,Vector3 d,int m,int edge)
        {
            Need(d.x>a.x&&d.y>a.y&&d.z>a.z,"positive actual join");
            var b=V(d.x,a.y,a.z);var c=V(d.x,d.y,a.z);var e=V(a.x,d.y,a.z);
            var A=V(a.x,a.y,d.z);var B=V(d.x,a.y,d.z);var E=V(a.x,d.y,d.z);
            Q(a,b,c,e,Vector3.back,edge);Q(A,B,d,E,Vector3.forward,edge);
            Q(a,A,E,e,Vector3.left,m);Q(b,B,d,c,Vector3.right,m);
            Q(e,c,d,E,Vector3.up,edge);Q(a,b,B,A,Vector3.down,m);
        }
        public void Tube(float x,float y,float z,float Z,float span,float rise,int side,int rolled){
            var a=new Vector3[12];var b=new Vector3[12];
            for(int i=0;i<12;i++){
                float r=i*Mathf.PI/6f;a[i]=V(x+Mathf.Cos(r)*span*.5f,y+Mathf.Sin(r)*rise*.5f,z);b[i]=V(a[i].x,a[i].y,Z);
            }
            for(int i=0;i<12;i++){
                int j=(i+1)%12;Q(a[i],a[j],b[j],b[i],(a[i]+a[j])*.5f-V(x,y,z),i>=1&&i<=4?rolled:side);
                Tri(a[i],a[j],V(x,y,z),Vector3.back,side);
                Tri(b[i],b[j],V(x,y,Z),Vector3.forward,side);
            }
        }
        public Mesh Save(string n){
            var m=new Mesh{name=n};m.SetVertices(v);m.SetUVs(0,uv);m.subMeshCount=t.Length;
            for(int i=0;i<t.Length;i++)m.SetTriangles(t[i],i);
            m.RecalculateNormals();m.RecalculateBounds();
            string file=Prefix+n+".asset";var old=AssetDatabase.LoadAssetAtPath<Mesh>(file);
            if(!old){AssetDatabase.CreateAsset(m,file);return m;}
            EditorUtility.CopySerialized(m,old);UnityEngine.Object.DestroyImmediate(m);return old;
        }
    }
    static Mesh Grip(Bounds b,Bounds g)
    {
        var f=new Stock();float x=b.center.x,z=b.min.z,Z=b.max.z;
        // A single handhold follows the exact existing barrier, not a renderer-disabled wall.
        // Its dark rounded crown is visible from the path; beneath, glass sits in a true floor shoe.
        float y=Mathf.Max(b.max.y+.018f,g.max.y-.014f);
        f.Tube(x,y,z,Z,.053f,.045f,0,1);
        f.Box(V(x-.038f,8.401f,z),V(x+.039f,8.455f,Z),0,2);
        foreach(float fz in new[]{z+.081f,77.85f,Z-.083f}){
            f.Box(V(x-.015f,8.440f,fz-.014f),V(x+.015f,y-.010f,fz+.014f),0,2);
            f.Box(V(x-.028f,8.434f,fz-.036f),V(x+.027f,8.497f,fz+.036f),2,0);
        }
        return f.Save("one round iron edge and three clips hold original glass");
    }
    static Mesh Vault()
    {
        var f=new Stock();
        // Rebuild the two stacked cross-heads as one volume over the actual upper stone route.
        // Side shoulders keep the near stair roof connected, while the central soffit climbs
        // toward the existing larger hall. The south ceiling stays supported and closed.
        var z=new[]{64.735f,65.220f,66.48f,67.45f,68.37f,69.34f,70.03f,70.595f};
        var y=new[]{11.34f,11.36f,11.42f,11.48f,11.56f,11.78f,12.02f,12.25f};
        var x=new[]{122.04f,122.222f,122.51f,123.10f,123.87f,124.56f,125.17f,125.67f,125.94f};
        Vector3 P(int i,int k,float top=0){
            float u=(x[k]-122.04f)/3.9f;
            float arch=Mathf.Sin(u*Mathf.PI)*Mathf.Sin(Mathf.InverseLerp(64.7f,70.7f,z[i])*Mathf.PI*.77f);
            return V(x[k],y[i]+(.255f)*arch+top,z[i]);
        }
        for(int i=0;i<z.Length-1;i++)for(int k=0;k<x.Length-1;k++){
            f.Q(P(i,k),P(i,k+1),P(i+1,k+1),P(i+1,k),Vector3.down,k==0||k==x.Length-2?0:2);
            f.Q(P(i,k,.19f),P(i,k+1,.19f),P(i+1,k+1,.19f),P(i+1,k,.19f),Vector3.up,3);
        }
        foreach(int k in new[]{0,x.Length-1})for(int i=0;i<z.Length-1;i++)
            f.Q(P(i,k),P(i+1,k),P(i+1,k,.19f),P(i,k,.19f),k==0?Vector3.left:Vector3.right,0);
        foreach(int i in new[]{0,z.Length-1})for(int k=0;k<x.Length-1;k++)
            f.Q(P(i,k),P(i,k+1),P(i,k+1,.19f),P(i,k,.19f),i==0?Vector3.back:Vector3.forward,2);
        // The spare suspended horizontal member is re-used at its two wall bearings rather
        // than dangling across the real shaft. Its original middle is now open air.
        f.Box(V(104.64f,12.301f,73.986f),V(105.68f,12.684f,74.423f),3,2);
        f.Box(V(126.081f,12.301f,73.986f),V(127.334f,12.684f,74.423f),3,2);
        // Two small bearings replace the oversailing bright front cap at the north bay.
        f.Box(V(122.648f,11.386f,80.605f),V(122.880f,11.704f,80.963f),0,2);
        f.Box(V(125.551f,11.386f,80.605f),V(125.785f,11.704f,80.963f),0,2);
        return f.Save("one rising soffit has two wood bearings and an open view");
    }
    static MeshRenderer Put(Transform p,string n,Mesh m,Material[] mat,ShadowCastingMode casts)
    {
        var o=new GameObject(n);o.transform.SetParent(p,false);var f=o.AddComponent<MeshFilter>();f.sharedMesh=m;
        var r=o.AddComponent<MeshRenderer>();r.sharedMaterials=mat;r.shadowCastingMode=casts;r.receiveShadows=true;return r;
    }
    public static void Prepare()
    {
        var qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
        try{
            var s=EditorSceneManager.OpenScene(Scene);var all=All<MeshRenderer>(s);MeshRenderer One(string n)=>all.Single(r=>r.name==n);
            var group=All<ModelCityQ056>(s).Single();var north=group.northGallery;
            var rail=One("P3X single oak and iron topping on the full original north guard");
            var ash=One("Top ash cap over the far retained opening");
            var overhead=One("Only structural fallen grid member directs gaze into the light");
            var cap=One("Actual near winding stair has a cap overhead");
            var approach=One("Approach a single solid shadow head before the gap");
            var transom=One("West window physical transom shows parallax");
            var glass=One("Actual protective glass exactly over the original wall");
            var actual=all.Where(r=>r.name=="True low railing around the floor"&&r.bounds.center.x<122.5f&&r.bounds.center.z>75).Single();
            var cb=actual.GetComponent<BoxCollider>();
            var prior=new[]{rail,ash,overhead,cap,approach};
            Need(prior.All(o=>o.enabled&&!o.GetComponent<Collider>())&&transom.GetComponent<Collider>()&&transom.enabled&&
                cb&&cb.enabled&&!actual.enabled&&glass.enabled&&north.bridge,"only redundant checked render hardware; real glass barrier and window head are untouched");
            Physics.SyncTransforms();
            var signatures=All<Collider>(s).Select(C).ToArray();var lights=All<Light>(s).Select(L).ToArray();
            var fixedNorth=all.Where(x=>!prior.Contains(x)).ToArray();var old=fixedNorth.Select(R).ToArray();
            var oldLens=north.GetComponentInChildren<NorthInspectionGlass>(true);
            Need(oldLens&&group.sun.bridgeCollision.Length==1&&group.sun.bridgeSurface.Length==1,"original bridge, Q06 optical causality and actual live mirror");
            var root=new GameObject("P4J real guard and single lifted north hall soffit");
            var baseMat=Existing("P3X thin browned iron at true join");
            var palette=new[]{baseMat,DarkIron(baseMat),Existing("P3X shade side of oiled pale oak"),Existing("P3X warm low plaster off the footway")};
            var r=Put(root.transform,"P4J old pane is supported by one slender rolled guard edge",Grip(cb.bounds,glass.bounds),palette,ShadowCastingMode.Off);
            var mesh=Vault();
            var roof=Put(root.transform,"P4J quiet continuous overhang ends at the real roof shoulders",mesh,palette,approach.shadowCastingMode);
            var visual=root.AddComponent<ModelCityNorthClearSection>();
            visual.oldRail=rail;visual.oldAsh=ash;visual.oldGrid=overhead;visual.oldCap=cap;visual.oldApproach=approach;
            visual.rail=r;visual.roof=roof;visual.roofMesh=roof.GetComponent<MeshFilter>();visual.fitted=mesh;
            visual.ForReview(true);
            Physics.SyncTransforms();
            Need(signatures.Length==429&&signatures.SequenceEqual(All<Collider>(s).Select(C))&&lights.SequenceEqual(All<Light>(s).Select(L))&&
                 old.SequenceEqual(fixedNorth.Select(R))&&r.bounds.min.y<8.410f&&r.bounds.max.y>=cb.bounds.max.y&&
                 r.bounds.max.y<9.32f&&Mathf.Abs(r.bounds.size.z-cb.bounds.size.z)<.005f&&roof.bounds.min.y>=11.33f&&
                 root.GetComponentsInChildren<Collider>(true).Length==0,
                 "fixed old actual optics, lighting and barrier; no collision, route, original lamp, paper, footway or transit changes");
            Need(EditorSceneManager.MarkSceneDirty(s)&&EditorSceneManager.SaveScene(s),"independent regenerated north hall candidate");
            PlayerSettings.bundleVersion="0.86.0";AssetDatabase.SaveAssets();
            File.WriteAllLines(Path.Combine(qa,"p4j-seal.txt"),new[]{
                $"{signatures.Length} exact old linked collision bodies, {lights.Length} old lights and {fixedNorth.Length} other whole-scene visual signatures. Five audited old artefacts retired only; no lamps or triggers.",
                $"New iron guard has spine {r.bounds}, same barrier {cb.bounds} and real visual glass {glass.bounds}. Its cap is continuous across the whole unchanged protected segment. Actual window transom still visible and collidable.",
                "Two overlapping noncolliding stair caps become one rising soffit and two wall bearings. Existing physical shadow bridge and blue hall bridge, Q06 dial setup, lower scale table, mirror, and aperture unchanged."});
            EditorApplication.Exit(0);
        }catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(qa,"p4j-error.txt"),e.ToString());EditorApplication.Exit(83);}
    }
}
