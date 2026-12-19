using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ModelCityReturnFoldBuild
{
    const string Linked="Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity", Prefix="Assets/ModelCityBeyond/P4I ";
    static T[] All<T>(Scene s) where T:Component=>s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<T>(true)).ToArray();
    static void Need(bool b,string m){if(!b)throw new InvalidOperationException(m);}
    static string C(Collider k)=>FormattableString.Invariant($"{k.GetInstanceID()}|{k.name}|{k.enabled}|{k.isTrigger}|{k.gameObject.layer}|{k.gameObject.activeInHierarchy}|{k.bounds.min:F6}|{k.bounds.max:F6}|{k.transform.localToWorldMatrix}");
    static string L(Light k)=>FormattableString.Invariant($"{k.GetInstanceID()}|{k.enabled}|{k.color}|{k.range:F6}|{k.intensity:F6}|{k.cullingMask}|{k.type}|{k.shadows}|{k.transform.localToWorldMatrix}");
    static string R(MeshRenderer r)=>FormattableString.Invariant($"{r.GetInstanceID()}|{r.enabled}|{r.bounds.min:F6}|{r.bounds.max:F6}|{r.GetComponent<MeshFilter>().sharedMesh.GetInstanceID()}|{string.Join(";",r.sharedMaterials.Select(m=>m?m.GetInstanceID():0))}");
    static Mesh Save(Mesh m,string name)
    {
        m.name=name;var path=Prefix+name+".asset";var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(!old){AssetDatabase.CreateAsset(m,path);return m;}
        EditorUtility.CopySerialized(m,old);UnityEngine.Object.DestroyImmediate(m);return old;
    }

    static Mesh Heel(MeshFilter old,out (float clearance,float height,float width) measure)
    {
        var mesh=new Mesh();
        var v=new List<Vector3>();var uv=new List<Vector2>();
        var slot=Enumerable.Range(0,old.GetComponent<MeshRenderer>().sharedMaterials.Length).Select(_=>new List<int>()).ToArray();
        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 n,int color){
            int f=v.Count;
            foreach(var x in new[]{a,b,c,d}){
                v.Add(old.transform.InverseTransformPoint(x));uv.Add(new Vector2(x.x*.42f,x.z*.42f));
            }
            slot[color].AddRange(Vector3.Dot(Vector3.Cross(b-a,c-a),n)>0?new[]{f,f+1,f+2,f,f+2,f+3}:new[]{f,f+2,f+1,f,f+3,f+2});
        }
        // The same single mounting leaf touches its original three metre wide glued edge.
        // Loose side widens into the actual mat beside the real pencil; not a line drawn on the table.
        // The flatter near edge contacts the mat. Only the far edge is curled up as it leaves the side.
        Vector3 P(float u,float t,float ply=0){
            float spread=(1-t)*(1-t);
            float x=Mathf.Lerp(229.736f+.121f*(1-t)+1.43f*spread,232.84f-.08f*t+4.60f*spread,u);
            float z=Mathf.Lerp(172.580f,174.470f,t)+.042f*Mathf.Sin(u*5.4f)*(1-t)-2.63f*spread
                +u*.54f*spread-.42f*Mathf.Sin(u*2.52f)*spread;
            float curl=(.169f)*Mathf.Pow(u,3.3f)*Mathf.Sin(Mathf.PI*.88f*t)*(1-t)*1.82f;
            float y=3.985f+.299f*Mathf.Pow(t,5f)+.013f*Mathf.Sin(u*8f+t*.8f)*t+curl+ply;
            return new Vector3(x,y,z);
        }
        float min=float.MaxValue,max=float.MinValue,minX=max,maxX=min;
        const int N=38,T=36;
        for(int i=0;i<N;i++)for(int j=0;j<T;j++){
            float a=i/(float)N,b=(i+1f)/N,c=j/(float)T,d=(j+1f)/T;
            var q=P(a,c);min=Mathf.Min(min,q.y);max=Mathf.Max(max,q.y);minX=Mathf.Min(minX,q.x);maxX=Mathf.Max(maxX,q.x);
            Quad(q,P(b,c),P(b,d),P(a,d),Vector3.up,j<14?5:0);
            Quad(P(a,c,-.032f),P(b,c,-.032f),P(b,d,-.032f),P(a,d,-.032f),Vector3.down,2);
        }
        foreach(float t in new[]{0f,1f})
        for(int i=0;i<N;i++){
            float a=i/(float)N,b=(i+1f)/N;
            Quad(P(a,t),P(b,t),P(b,t,-.032f),P(a,t,-.032f),t==0?Vector3.back:Vector3.forward,3);
        }
        foreach(float u in new[]{0f,1f})
        for(int i=0;i<T;i++){
            float a=i/(float)T,b=(i+1f)/T;
            Quad(P(u,a),P(u,b),P(u,b,-.024f),P(u,a,-.024f),u==0?Vector3.left:Vector3.right,3);
            Quad(P(u,a,-.024f),P(u,b,-.024f),P(u,b,-.032f),P(u,a,-.032f),u==0?Vector3.left:Vector3.right,2);
        }
        mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.subMeshCount=slot.Length;
        for(int i=0;i<slot.Length;i++)mesh.SetTriangles(slot[i],i);
        mesh.RecalculateNormals();mesh.RecalculateBounds();
        measure=(min,max, maxX-minX);
        return Save(mesh,"one real mounting sheet unfolds toward the supporting pencil");
    }
    public static void Prepare(){
        var qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
        try{
            var s=EditorSceneManager.OpenScene(Linked);var b=All<ModelCityBeyond>(s).Single();
            var scoped=b.exactStudio.parent.GetComponentsInChildren<MeshRenderer>(true);
            MeshRenderer One(string n)=>scoped.Single(r=>r.name==n);
            var band=One("P4F folded heel meets the actually drawn base edge");
            var paper=One("One complete drawing folds over the actual worktable");
            var old=band.GetComponent<MeshFilter>();
            var oldMat=b.mat.GetComponent<Collider>();Physics.SyncTransforms();
            var p=All<Transform>(s).Single(t=>t.name=="Outer carpenter pencil (same six opening meshes at 50x)");
            var pencil=p.GetComponentsInChildren<MeshRenderer>(true);
            Need(old&&oldMat&&pencil.Length==6&&band.enabled&&!band.GetComponent<Collider>()&&!band.transform.IsChildOf(b.exactStudio),
                 "only original external folded mounting paper; real original mat and pencil");
            var rest=scoped.Where(r=>r!=band).ToArray();
            var stamp=rest.Select(R).ToArray();var oc=All<Collider>(s).Select(C).ToArray();var ol=All<Light>(s).Select(L).ToArray();
            var before=old.sharedMesh;
            var after=Heel(old,out var facts);
            var rec=old.gameObject.AddComponent<ModelCityReturnFoldVisual>();
            rec.fold=old;rec.before=before;rec.after=after;
            rec.ForReview(true);
            Physics.SyncTransforms();
            var physicalMat=oldMat.bounds;
            Need(facts.clearance>physicalMat.max.y+.012f&&facts.height<4.335f&&band.bounds.min.x>229.64f&&
                band.bounds.min.z>169.1f&&band.bounds.max.z>paper.bounds.max.z&&facts.width>6.3f&&
                band.bounds.max.z<174.55f&&
                oc.Length==429&&oc.SequenceEqual(All<Collider>(s).Select(C))&&ol.SequenceEqual(All<Light>(s).Select(L))&&
                stamp.SequenceEqual(rest.Select(R)),"the page touches existing mounting edge; paper remains on its existing mat, without replacing a collider, lighting, desk, roof or original pencil parts");
            // Conservatively reject a triangle whose entire axis-aligned envelope even
            // intersects an original pencil envelope; this also covers edges between vertices.
            var points=after.vertices.Select(old.transform.TransformPoint).ToArray();float gap=float.MaxValue;
            for(int k=0;k<after.subMeshCount;k++){
                var t=after.GetTriangles(k);
                for(int j=0;j<t.Length;j+=3){
                    var a=points[t[j]];var bb=new Bounds(a,Vector3.zero);
                    bb.Encapsulate(points[t[j+1]]);bb.Encapsulate(points[t[j+2]]);
                    foreach(var r in pencil){
                        var pp=r.bounds;float dx=Mathf.Max(pp.min.x-bb.max.x,bb.min.x-pp.max.x,0);
                        float dy=Mathf.Max(pp.min.y-bb.max.y,bb.min.y-pp.max.y,0);
                        float dz=Mathf.Max(pp.min.z-bb.max.z,bb.min.z-pp.max.z,0);
                        gap=Mathf.Min(gap,new Vector3(dx,dy,dz).magnitude);
                    }
                }
            }
            Need(gap>.012f,"whole paper mesh must leave room for actual original pencil, not merely sampled vertices: "+gap);
            Need(EditorSceneManager.MarkSceneDirty(s)&&EditorSceneManager.SaveScene(s),"independent regenerated worktop");
            PlayerSettings.bundleVersion="0.85.0";AssetDatabase.SaveAssets();
            File.WriteAllText(Path.Combine(qa,"p4i-seal.txt"),FormattableString.Invariant(
                 $"429 exact old linked colliders; {ol.Length} lights and {rest.Length} other room, chair, shell, pencil and workshop render signatures unchanged. Reformed the one real model mounting leaf. Same attachments. Bottom-top fit on actual mat; x/spread {band.bounds.min.x:F4}..{band.bounds.max.x:F4}; height {facts.clearance:F4}..{facts.height:F4}; all triangle envelopes remain >= {gap:F4}m from the six unmoved original pencil bounds. Only visual paper; no new camera/view behavior.\n"));
            EditorApplication.Exit(0);
        }catch(Exception e){File.WriteAllText(Path.Combine(qa,"p4i-error.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(92);}
    }
}
