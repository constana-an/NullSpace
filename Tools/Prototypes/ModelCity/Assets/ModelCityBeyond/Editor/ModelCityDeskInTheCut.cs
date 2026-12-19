using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class ModelCityDeskInTheCut
{
    const string L0="Assets/ModelCityP0/ModelCity_P0.unity";
    const string Linked="Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity", Prefix="Assets/ModelCityBeyond/P4G ";
    static Vector3 V(float x,float y,float z)=>new(x,y,z);
    static T[] All<T>(Scene s) where T:Component=>s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<T>(true)).ToArray();
    static void Need(bool b,string m){if(!b)throw new InvalidOperationException(m);}
    static string C(Collider k)=>FormattableString.Invariant($"{k.GetInstanceID()}|{k.name}|{k.enabled}|{k.isTrigger}|{k.gameObject.layer}|{k.gameObject.activeInHierarchy}|{k.bounds.min:F6}|{k.bounds.max:F6}|{k.transform.localToWorldMatrix}");
    static string L(Light k)=>FormattableString.Invariant($"{k.GetInstanceID()}|{k.enabled}|{k.color}|{k.range:F6}|{k.intensity:F6}|{k.cullingMask}|{k.type}|{k.shadows}|{k.transform.localToWorldMatrix}");
    static string R(MeshRenderer k)=>FormattableString.Invariant($"{k.GetInstanceID()}|{k.enabled}|{k.bounds.min:F6}|{k.bounds.max:F6}|{k.GetComponent<MeshFilter>().sharedMesh.GetInstanceID()}|{string.Join(";",k.sharedMaterials.Select(x=>x?x.GetInstanceID():0))}");
    static Material Existing(string n)
    {
        var m=AssetDatabase.LoadAssetAtPath<Material>("Assets/ModelCityBeyond/"+n+".mat");
        Need(m,"previous actual grade "+n);return m;
    }
    sealed class Stock
    {
        readonly List<Vector3> verts=new();readonly List<Vector2> uv=new();readonly List<int>[] idx=Enumerable.Range(0,6).Select(_=>new List<int>()).ToArray();
        public void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int face,Vector3 n){
            int f=verts.Count;
            foreach(var x in new[]{a,b,c,d}){
                verts.Add(x);
                uv.Add((Mathf.Abs(n.y)>.55f?new Vector2(x.x,x.z):Mathf.Abs(n.x)>.55f?new Vector2(x.z,x.y):new Vector2(x.x,x.y))*.42f);
            }
            idx[face].AddRange(Vector3.Dot(Vector3.Cross(b-a,c-a),n)>=0?new[]{f,f+1,f+2,f,f+2,f+3}:new[]{f,f+2,f+1,f,f+3,f+2});
        }
        public void B(Vector3 a,Vector3 d,int face,int rim)
        {
            Need(a.x<d.x&&a.y<d.y&&a.z<d.z,"cut around real positive solid");
            var b=V(d.x,a.y,a.z);var c=V(d.x,d.y,a.z);var e=V(a.x,d.y,a.z);
            var A=V(a.x,a.y,d.z);var B=V(d.x,a.y,d.z);var E=V(a.x,d.y,d.z);
            Q(a,b,c,e,face,Vector3.back);Q(A,B,d,E,face,Vector3.forward);
            Q(a,A,E,e,rim,Vector3.left);Q(b,B,d,c,rim,Vector3.right);Q(e,c,d,E,rim,Vector3.up);Q(a,b,B,A,rim,Vector3.down);
        }
        public Mesh Save(string n){
            var m=new Mesh{name=n};m.SetVertices(verts);m.SetUVs(0,uv);m.subMeshCount=idx.Length;
            for(int i=0;i<idx.Length;i++)m.SetTriangles(idx[i],i);
            m.RecalculateNormals();m.RecalculateBounds();
            var path=Prefix+n+".asset";var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!old){AssetDatabase.CreateAsset(m,path);return m;}
            EditorUtility.CopySerialized(m,old);UnityEngine.Object.DestroyImmediate(m);return old;
        }
    }
    static Mesh Reveal()
    {
        var f=new Stock();
        // A real cut dips to the prior floor around the projected legs from the actual first turn.
        // The ramps here are within the old solid pane guard, not on the tabletop footpath.
        var x=new[]{221.12f,223.25f,225.27f,225.43f,225.60f,225.80f,225.888f,226.27f,226.79f,227.187f,
            227.302f,227.392f,227.508f};
        var y=new[]{4.835f,4.831f,4.832f,4.821f,4.66f,4.401f,4.248f,4.244f,4.235f,4.250f,4.287f,4.386f,4.461f};
        var z=new[]{174.46f,174.466f,174.461f,174.421f,174.414f,174.402f,174.401f,174.428f,174.441f,174.440f,174.422f,174.415f,174.419f};
        Vector3 P(int i,float t,float depth)=>V(x[i],Mathf.Lerp(4.202f,y[i],t),z[i]+depth);
        for(int i=0;i<x.Length-1;i++){
            // The edge is real stacked cut fibres, shown on the notch and the outside face.
            float[] band={0f,.25f,.48f,.68f,.83f,1f};
            for(int j=0;j<band.Length-1;j++)
                f.Q(P(i,band[j],0),P(i+1,band[j],0),P(i+1,band[j+1],0),P(i,band[j+1],0),j==1||j==3?3:0,Vector3.back);
            f.Q(P(i,0,.218f),P(i+1,0,.218f),P(i+1,1,.218f),P(i,1,.218f),2,Vector3.forward);
            f.Q(P(i,0,0),P(i+1,0,0),P(i+1,0,.218f),P(i,0,.218f),2,Vector3.down);
            foreach((float a,float b,int face) in new[]{(0f,.041f,4),(.041f,.107f,2),(.107f,.167f,3),(.167f,.218f,4)})
                f.Q(P(i,1,a),P(i+1,1,a),P(i+1,1,b),P(i,1,b),face,Vector3.up);
        }
        foreach(int i in new[]{0,x.Length-1})f.Q(P(i,0,0),P(i,1,0),P(i,1,.218f),P(i,0,.218f),3,i==0?Vector3.left:Vector3.right);
        return f.Save("left cut falls below both feet of the real desk");
    }
    static Mesh Bearing()
    {
        var f=new Stock();
        // The external cheek stayed structurally solid in the old game. We pare only the skin
        // at seated desk height; above that window the same broad header remains physically dressed.
        var ys=new[]{4.206f,4.45f,4.80f,5.48f,5.93f,6.29f,6.46f,6.68f,7.036f,8.184f};
        var aa=new[]{227.374f,227.385f,227.379f,227.384f,227.374f,227.375f,
            227.364f,227.269f,227.132f,227.12f};
        float SkinZ(int i)=>174.512f+.025f*Mathf.Sin(i*.68f);
        for(int i=0;i<ys.Length-1;i++){
            var a=V(aa[i],ys[i],SkinZ(i));var b=V(227.507f,ys[i],174.485f);
            var c=V(227.507f,ys[i+1],174.485f);var d=V(aa[i+1],ys[i+1],SkinZ(i+1));
            f.Q(a,b,c,d,0,Vector3.back);
            var delta=V(0,0,.18f);f.Q(a+delta,b+delta,c+delta,d+delta,1,Vector3.forward);
            foreach((float u,float v,int slot) in new[]{(0f,.044f,4),(.044f,.085f,3),(.085f,.121f,2),(.121f,.18f,4)})
                f.Q(a+V(0,0,u),d+V(0,0,u),d+V(0,0,v),a+V(0,0,v),slot,Vector3.left);
            f.Q(b,b+delta,c+delta,c,1,Vector3.right);
            if(i==0)f.Q(a,b,b+delta,a+delta,3,Vector3.down);
            if(i==ys.Length-2)f.Q(d,c,c+delta,d+delta,4,Vector3.up);
        }
        // Exact untouched placement of the upper left sill and the east hinge sill from P4F.
        f.B(V(225.43f,7.991f,174.235f),V(226.973f,8.084f,174.64f),2,4);
        f.B(V(235.011f,6.602f,174.293f),V(237.708f,6.709f,174.561f),2,4);
        return f.Save("three dimensional cut jamb leaves the full shade and desk outline");
    }
    static Mesh Glaze()
    {
        var f=new Stock();
        f.B(V(225.42f,4.238f,174.609f),V(227.383f,4.838f,174.632f),5,5);
        f.B(V(227.001f,4.831f,174.611f),V(227.383f,6.675f,174.631f),5,5);
        return f.Save("the small original protective pane continues to its descended cut");
    }
    static MeshRenderer Put(Transform parent,string n,Mesh shape,Material[] m)
    {
        var o=new GameObject(n){layer=ModelCityBeyond.ArtLayer};o.transform.SetParent(parent,true);o.transform.position=Vector3.zero;
        o.AddComponent<MeshFilter>().sharedMesh=shape;var r=o.AddComponent<MeshRenderer>();
        r.sharedMaterials=m;r.shadowCastingMode=ShadowCastingMode.Off;return r;
    }
    static string CheckOriginalPair(Scene linked,Transform returnStudio)
    {
        string[] names={"Same spun brass lamp at workshop scale","L0 mast","L0 hinged arm","L0 weighted lamp foot",
            "The actual reachable edge of the solid working table","One drawer front, intentionally closed","Work-worn stretcher ends inside actual supports"};
        var original=EditorSceneManager.OpenScene(L0,OpenSceneMode.Additive);
        var p=All<ModelCityP0>(original).Single();
        var rr=returnStudio.GetComponentsInChildren<MeshRenderer>(true);
        var ss=p.studio.GetComponentsInChildren<MeshRenderer>(true);
        var drift=V(265f,4.2f,180f);
        try{
            foreach(string name in names){
                var a=ss.Single(r=>r.name==name);var b=rr.Single(r=>r.name==name);
                Need(a.GetComponent<MeshFilter>().sharedMesh==b.GetComponent<MeshFilter>().sharedMesh&&
                     Vector3.Distance(a.bounds.center+drift,b.bounds.center)<.0012f&&
                     Vector3.Distance(a.bounds.size,b.bounds.size)<.0022f,
                     "exact original desk/lamp/legs, not a new matched silhouette: "+name);
            }
        }finally{EditorSceneManager.CloseScene(original,true);SceneManager.SetActiveScene(linked);}
        return names.Length+" physically matched opening room mesh/position pairs, after adding existing established workshop translation only.";
    }
    public static void Prepare()
    {
        string qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
        try{
            var s=EditorSceneManager.OpenScene(Linked);var b=All<ModelCityBeyond>(s).Single();
            var room=b.exactStudio.parent.GetComponentsInChildren<MeshRenderer>(true);
            MeshRenderer One(string n)=>room.Single(r=>r.name==n);
            var old=room.Where(r=>r.name.StartsWith("Model face west true endgrain strip ",StringComparison.Ordinal)||r.name is
                "Lower model cut at seated desk height on the left" or "Full inner left door pier of the south model wall" or
                "P4F shortened real sill and header on the old shelf"||r.name=="Revealed thick blade edge, darker than the cut sheet"&&r.bounds.center.x>227.05f&&r.bounds.center.x<227.18f).ToArray();
            var provenance=CheckOriginalPair(s,b.exactStudio);
            Need(old.Length==8&&old.All(r=>r.enabled&&!r.GetComponent<Collider>()&&!r.transform.IsChildOf(b.exactStudio)),
                "only eight surveyed old visual strips are trimmed; no original studio parts may move");
            var light=All<Light>(s).Select(L).ToArray();Physics.SyncTransforms();
            var phys=All<Collider>(s).Select(C).ToArray();
            var keep=room.Where(r=>r.transform.IsChildOf(b.exactStudio)||r.transform.IsChildOf(b.doorPivot)||r.name.StartsWith("P4F ",StringComparison.Ordinal)&&!old.Contains(r)||r.name is "One complete drawing folds over the actual worktable" or
                 "Near face of the western removable display pane" or "Original red lintel remains the way back").ToArray();
            var locked=keep.Select(R).ToArray();
            var actualWall=b.exactStudio.GetComponentsInChildren<Collider>(true).Where(c=>c.name is "SM_MC_L0_StudioSouth_L" or "Returned studio / left cheek beneath the original jamb").ToArray();
            Need(actualWall.Length==2&&actualWall.All(c=>c.enabled),"the two physical pane guard segments survive even at the lower window cut");
            var site=One("Original red lintel remains the way back").transform.parent;
            var g=new GameObject("P4G / a deep reveal overlooks the actual original desk"){layer=ModelCityBeyond.ArtLayer};
            g.transform.SetParent(site,true);
            var clear=One("Near face of the western removable display pane").sharedMaterial;
            var m=new[]{Existing("P4F quiet oat cut stock facings"),Existing("P4F muted cool rag board after the fold"),
                Existing("P4F compressed fold backing"),Existing("P4F old blue paper line inside the backing"),
                Existing("P4F unpainted fibre exposed in cross section"),clear};
            var a=Put(g.transform,"P4G lowered section shows the feet of the original table",Reveal(),m);
            var c=Put(g.transform,"P4G slanted cheek reads around both old table legs and lamp arm",Bearing(),m);
            var d=Put(g.transform,"P4G protective pane reaches the original low frame",Glaze(),m);
            foreach(var r in old)r.enabled=false;
            Physics.SyncTransforms();
            Need(a.bounds.max.x<227.52f&&c.bounds.max.x<237.72f&&d.bounds.max.x<227.398f&&
                Array.TrueForAll(new[]{a,c,d},r=>r.bounds.min.z>174.23f)&&g.GetComponentsInChildren<Collider>(true).Length==0&&
                phys.Length==429&&phys.SequenceEqual(All<Collider>(s).Select(C))&&light.SequenceEqual(All<Light>(s).Select(L))&&
                locked.SequenceEqual(keep.Select(R)),
                "no player collision, physical red doors, actual old art or cameras/light altered");
            Need(EditorSceneManager.MarkSceneDirty(s)&&EditorSceneManager.SaveScene(s),"save in candidate only");
            PlayerSettings.bundleVersion="0.83.0";AssetDatabase.SaveAssets();
            File.WriteAllLines(Path.Combine(qa,"p4g-seal.txt"),new[]{provenance,
                $"{phys.Length} exact original colliders; {light.Length} old lights; {locked.Length} original visual signatures protected; no prop moved or added in the room.",
                "Changed only eight exterior pieces below the old left slot and its opening edge, plus an extension of the existing nonwalking pane. P4F roof, folded right panel, sole true door, real room and scale content remain.",
                $"The outside desk or lamp now seen through a real low reveal. Original protective planes: {actualWall[0].bounds}; {actualWall[1].bounds}. The slot is not a new traversable door."});
            EditorApplication.Exit(0);
        }catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(qa,"p4g-error.txt"),e.ToString());EditorApplication.Exit(84);}
    }
}
