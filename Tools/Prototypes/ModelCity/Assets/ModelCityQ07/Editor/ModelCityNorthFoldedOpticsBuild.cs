using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class ModelCityNorthFoldedOpticsBuild
{
    const string Scene="Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity", Prefix="Assets/ModelCityQ07/P4L ";
    static T[] All<T>(Scene s) where T:Component=>s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<T>(true)).ToArray();
    static Vector3 V(float x,float y,float z)=>new(x,y,z);
    static void Need(bool c,string why){if(!c)throw new InvalidOperationException(why);}
    static string C(Collider k)=>FormattableString.Invariant($"{k.GetInstanceID()}|{k.name}|{k.enabled}|{k.isTrigger}|{k.gameObject.layer}|{k.gameObject.activeInHierarchy}|{k.bounds.min:F6}|{k.bounds.max:F6}|{k.transform.localToWorldMatrix}");
    static string L(Light k)=>FormattableString.Invariant($"{k.GetInstanceID()}|{k.enabled}|{k.color}|{k.range:F6}|{k.intensity:F6}|{k.cullingMask}|{k.type}|{k.shadows}|{k.transform.localToWorldMatrix}");
    static int MeshKey(MeshRenderer r)=>r.TryGetComponent<MeshFilter>(out var f)&&f.sharedMesh?f.sharedMesh.GetInstanceID():0;
    static string R(MeshRenderer r)=>FormattableString.Invariant($"{r.GetInstanceID()}|{r.enabled}|{r.bounds.min:F6}|{r.bounds.max:F6}|{MeshKey(r)}|{string.Join(";",r.sharedMaterials.Select(m=>m?m.GetInstanceID():0))}");
    static Mesh Store(Mesh m,string n)
    {
        m.name=n;var path=Prefix+n+".asset";var o=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(!o){AssetDatabase.CreateAsset(m,path);return m;}
        EditorUtility.CopySerialized(m,o);UnityEngine.Object.DestroyImmediate(m);return o;
    }
    static Mesh Unit(float top,string n)
    {
        var m=new Mesh();
        m.vertices=new[]{V(-.5f,-.5f,0),V(.5f,-.5f,0),V(.5f,top,0),V(-.5f,top,0)};
        m.uv=new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up};
        m.triangles=new[]{0,2,1,0,3,2};m.RecalculateBounds();m.RecalculateNormals();return Store(m,n);
    }
    static Mesh Fold(Transform raw,Transform newPane,float oldBottom,float oldTop)
    {
        var pts=new List<Vector3>();var uv=new List<Vector2>();var tris=new List<int>();
        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d){
           foreach(var v in new[]{new[]{a,b,c,d},new[]{d,c,b,a}}){
               int i=pts.Count;pts.AddRange(v);uv.AddRange(v.Select(q=>new Vector2(q.z,q.y)));
               tris.AddRange(new[]{i,i+1,i+2,i,i+2,i+3});
           }
        }
        Vector3[] outside={raw.TransformPoint(V(-.495f,oldBottom,0)),raw.TransformPoint(V(.495f,oldBottom,0)),
                           raw.TransformPoint(V(.495f,oldTop,0)),raw.TransformPoint(V(-.495f,oldTop,0))};
        Vector3[] cut={newPane.TransformPoint(V(-.495f,-.495f,-.017f)),newPane.TransformPoint(V(.495f,-.495f,-.017f)),
                       newPane.TransformPoint(V(.495f,.495f,-.017f)),newPane.TransformPoint(V(-.495f,.495f,-.017f))};
        // Keep the new casing entirely behind the edge of the existing active deck;
        // the historic panes themselves are not moved by this clipping.
        Vector3 Clear(Vector3 v)=>V(Mathf.Max(v.x,125.666f),v.y,v.z);
        for(int i=0;i<4;i++){int j=(i+1)%4;Quad(Clear(outside[i]),Clear(outside[j]),Clear(cut[j]),Clear(cut[i]));}
        var m=new Mesh();m.SetVertices(pts);m.SetUVs(0,uv);m.SetTriangles(tris,0);m.RecalculateBounds();m.RecalculateNormals();
        return Store(m,"actual one faceted window casing receives the existing table mirror");
    }
    public static void Prepare()
    {
        var qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
        try{
            var s=EditorSceneManager.OpenScene(Scene);var l=All<ModelCityQ056>(s).Single();
            var old=l.northGallery.GetComponentInChildren<NorthInspectionGlass>(true);var lens=old.GetComponent<MeshRenderer>();
            var lamp=All<MeshRenderer>(s).Single(r=>r.name=="Sun Court turned enamel bowl, mounted on the original inclined arm");
            Need(old&&lens.enabled&&old.Source==l.Eyes&&lens.gameObject.layer==27&&lamp.enabled&&!lens.GetComponent<Collider>(),
                "original optical display, actual lamp and physically guarded far landing");
            Physics.SyncTransforms();
            var coll=All<Collider>(s).Select(C).ToArray();var lamps=All<Light>(s).Select(L).ToArray();
            var other=All<MeshRenderer>(s).Where(r=>r!=lens).ToArray();var hold=other.Select(R).ToArray();
            var original=old.GetComponent<MeshFilter>();var oldMesh=original.sharedMesh;
            const float seam=.185f;
            var body=new GameObject("P4L one existing inspection window folded toward the actual spent sun");
            var p=new GameObject("P4L upper polished fold reflects the original Q06 enamel bowl"){layer=27};p.transform.SetParent(body.transform,false);
            var center=old.transform.TransformPoint(V(.020f,.338f,0))+old.transform.forward*.115f+Vector3.right*.285f;
            var ordinary=V(124.30f,10.082f,74.40f);
            var target=lamp.bounds.center;
            var normal=((ordinary-center).normalized+(target-center).normalized).normalized;
            p.transform.SetPositionAndRotation(center,Quaternion.LookRotation(normal,Vector3.up));p.transform.localScale=V(1.52f,.522f,1);
            p.AddComponent<MeshFilter>().sharedMesh=Unit(.5f,"original-size-upper-facet");
            var mirror=p.AddComponent<MeshRenderer>();mirror.sharedMaterial=lens.sharedMaterial;mirror.shadowCastingMode=ShadowCastingMode.Off;mirror.receiveShadows=false;
            var optics=p.AddComponent<NorthInspectionGlass>();optics.gallery=l.northGallery;optics.Source=l.Eyes;optics.SmallBufferWidth=512;optics.SmallBufferHeight=288;
            var trim=new GameObject("P4L one nonreflecting section joins the two planes");trim.transform.SetParent(body.transform,false);
            trim.AddComponent<MeshFilter>().sharedMesh=Fold(old.transform,p.transform,seam,.5f);
            var rim=trim.AddComponent<MeshRenderer>();rim.shadowCastingMode=ShadowCastingMode.Off;
            rim.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/ModelCityQ07/P3X warm low plaster off the footway.mat");
            var proof=body.AddComponent<ModelCityNorthFoldedOptics>();
            proof.lower=original;proof.original=oldMesh;proof.cut=Unit(seam,"lower original optic keeps the same plane and actual table");
            proof.foldedFrame=rim;proof.upper=optics;proof.legacy=old;proof.ForReview(true);
            string Rays(Vector3 e){var hit=optics.ReflectsIntoPane(e,target,out var at);return FormattableString.Invariant($"{e:F4} hits actual lamp {hit}; plane intersection {at:F4}, local {p.transform.InverseTransformPoint(at):F4}");}
            File.WriteAllLines(Path.Combine(qa,"p4l-design-rays.txt"),new[]{Rays(ordinary),Rays(V(124.28f,10.082f,73.1f)),Rays(V(124.31f,10.082f,75.75f))});
            Physics.SyncTransforms();
            File.AppendAllText(Path.Combine(qa,"p4l-design-rays.txt"),FormattableString.Invariant($"\nNew pane x min {mirror.bounds.min.x:F4}; old-fold rim x min {rim.bounds.min.x:F4}; colliders {coll.Length}; original visual references match {hold.SequenceEqual(other.Select(R))}.\n"));
            Need(coll.Length==429&&coll.SequenceEqual(All<Collider>(s).Select(C))&&lamps.SequenceEqual(All<Light>(s).Select(L))&&
                hold.SequenceEqual(other.Select(R))&&mirror.bounds.min.x>125.655f&&rim.bounds.min.x>125.61f&&rim.sharedMaterial,
                "new real optical stock remains off the actual route, no other render, physics or light signatures changed");
            Need(EditorSceneManager.MarkSceneDirty(s)&&EditorSceneManager.SaveScene(s),"regenerate independent North optical cut");
            PlayerSettings.bundleVersion="0.88.0";AssetDatabase.SaveAssets();
            File.WriteAllText(Path.Combine(qa,"p4l-seal.txt"),
                $"{coll.Length} exact prior original collisions; {lamps.Length} original lights; {other.Length} other render signatures. One cut into original optical display; lower same position/plane, new actual upper facet reflects the original world (not a new lamp, light, projected photograph, moved camera, or trigger). Existing optics keeps its original target casing and old gameplay route.\n");
            EditorApplication.Exit(0);
        }catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(qa,"p4l-error.txt"),e.ToString());EditorApplication.Exit(96);}
    }
}
