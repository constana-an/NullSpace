using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class ModelCityPaperHandoffBuild
{
    const string Linked="Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity", Prefix="Assets/ModelCityBeyond/P4H ";
    const float Start=-15.70f, End=-11.43f;
    static Vector3 V(float x,float y,float z)=>new(x,y,z);
    static T[] All<T>(Scene s) where T:Component=>s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<T>(true)).ToArray();
    static void Need(bool x,string why){if(!x)throw new InvalidOperationException(why);}
    static string C(Collider k)=>FormattableString.Invariant($"{k.GetInstanceID()}|{k.name}|{k.enabled}|{k.isTrigger}|{k.gameObject.layer}|{k.gameObject.activeInHierarchy}|{k.bounds.min:F6}|{k.bounds.max:F6}|{k.transform.localToWorldMatrix}");
    static string L(Light k)=>FormattableString.Invariant($"{k.GetInstanceID()}|{k.enabled}|{k.color}|{k.range:F6}|{k.intensity:F6}|{k.cullingMask}|{k.type}|{k.shadows}|{k.transform.localToWorldMatrix}");
    static string R(MeshRenderer k)=>FormattableString.Invariant($"{k.GetInstanceID()}|{k.enabled}|{k.bounds.min:F6}|{k.bounds.max:F6}|{k.GetComponent<MeshFilter>().sharedMesh.GetInstanceID()}|{string.Join(";",k.sharedMaterials.Select(x=>x?x.GetInstanceID():0))}");
    static Mesh Save(Mesh m,string n)
    {
        m.name=n;string f=Prefix+n+".asset";var old=AssetDatabase.LoadAssetAtPath<Mesh>(f);
        if(!old){AssetDatabase.CreateAsset(m,f);return m;}
        EditorUtility.CopySerialized(m,old);UnityEngine.Object.DestroyImmediate(m);return old;
    }
    static Material Existing(string n)
    {
        var m=AssetDatabase.LoadAssetAtPath<Material>("Assets/ModelCityBeyond/"+n+".mat");
        Need(m,"missing actual previous paper finish "+n);return m;
    }
    static Material Ink(Material src,string name,string col)
    {
        string path=Prefix+name+".mat";
        var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!m){m=new Material(src){name=name};AssetDatabase.CreateAsset(m,path);}
        Need(ColorUtility.TryParseHtmlString("#"+col,out var c),"physical paper coating");
        m.color=c;m.SetFloat("_Glossiness",.12f);
        m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",c*.094f);
        EditorUtility.SetDirty(m);return m;
    }
    static float Center(float z)
    {
        float t=Mathf.InverseLerp(Start,End,z);
        return Mathf.Lerp(-7.21f,-4.92f,t)-.146f*Mathf.Sin(t*Mathf.PI);
    }
    static float EndFade(float z)=>Mathf.SmoothStep(0,1,Mathf.Clamp01((z-Start)/.37f))*Mathf.SmoothStep(0,1,Mathf.Clamp01((End-z)/.48f));
    static float Fold(float x,float z)
    {
        if(z<=Start||z>=End)return 0;
        float a=x-Center(z);
        if(Mathf.Abs(a)>.44f)return 0;
        // Fold the original sheet itself around the old graphite registration.
        // The low spot and side creases never become supports or obstacles.
        float below=-.045f*Mathf.Exp(-a*a/.0185f);
        float over=.026f*Mathf.Exp(-(a-.18f)*(a-.18f)/.013f);
        float dim=EndFade(z)*Mathf.SmoothStep(0,1,(.44f-Mathf.Abs(a))/.085f)*(below+over);
        // This measured strip is flat before the local fold; keep even the low lip above
        // the old mat. The underside can kiss the tabletop, but the visible face may not intersect it.
        float pageY=-.208f+.013f*Mathf.Sin(x*.65f+z*.24f);
        return Mathf.Max(dim,-.232f-pageY);
    }
    static Mesh Distort(MeshFilter f,Vector3 origin,string name,out (int count,float low,float high) info)
    {
        var src=f.sharedMesh;var m=UnityEngine.Object.Instantiate(src);var points=m.vertices;
        int count=0;float lo=0,hi=0;
        for(int j=0;j<points.Length;j++){
            var p=f.transform.TransformPoint(points[j]);float h=Fold(p.x-origin.x,p.z-origin.z);
            if(Mathf.Abs(h)>.00001f){
                count++;lo=Mathf.Min(lo,h);hi=Mathf.Max(hi,h);
                points[j]=f.transform.InverseTransformPoint(p+Vector3.up*h);
            }
        }
        m.vertices=points;m.RecalculateBounds();
        // Preserve intended the old normal seam classes away from the crease; recompute the
        // same flat surface for participating triangles, not texture or unrelated material slots.
        m.RecalculateNormals();
        Need(m.vertexCount==src.vertexCount&&m.subMeshCount==src.subMeshCount,"same sheet and genuine old ink subdivisions");
        info=(count,lo,hi);
        return Save(m,name);
    }
    sealed class ActualTop
    {
        readonly Vector3[] v;readonly int[] a;
        readonly Dictionary<(int,int),List<int>> cells=new();
        const float S=1.4f;
        static int Cell(float x)=>Mathf.FloorToInt(x/S);
        public ActualTop(MeshFilter f,Vector3 origin){
            var m=f.sharedMesh;v=m.vertices.Select(q=>f.transform.TransformPoint(q)-origin).ToArray();a=m.GetTriangles(0);
            for(int i=0;i<a.Length;i+=3){
                var x=v[a[i]];var y=v[a[i+1]];var z=v[a[i+2]];
                for(int u=Cell(Mathf.Min(x.x,y.x,z.x));u<=Cell(Mathf.Max(x.x,y.x,z.x));u++)
                for(int k=Cell(Mathf.Min(x.z,y.z,z.z));k<=Cell(Mathf.Max(x.z,y.z,z.z));k++){
                    if(!cells.TryGetValue((u,k),out var list))cells[(u,k)]=list=new List<int>();
                    list.Add(i);
                }
            }
        }
        public float Y(float x,float z)
        {
            bool has=cells.TryGetValue((Cell(x),Cell(z)),out var p);
            Need(has,"seam outside actual paper patch");
            foreach(int i in p){
                var A=v[a[i]];var B=v[a[i+1]];var C=v[a[i+2]];
                float d=(B.z-C.z)*(A.x-C.x)+(C.x-B.x)*(A.z-C.z);
                if(Mathf.Abs(d)<.000001f)continue;
                float u=((B.z-C.z)*(x-C.x)+(C.x-B.x)*(z-C.z))/d;
                float w=((C.z-A.z)*(x-C.x)+(A.x-C.x)*(z-C.z))/d;
                float t=1-u-w;
                if(u<-.0001f||w<-.0001f||t<-.0001f)continue;
                return A.y*u+B.y*w+C.y*t;
            }
            throw new InvalidOperationException($"seam misses actual top surface {x}/{z}");
        }
    }
    static Mesh Rim(ActualTop paper,bool strong,out float largest)
    {
        var v=new List<Vector3>();var uv=new List<Vector2>();var dark=new List<int>();var light=new List<int>();
        float gap=0;
        Vector3 P(float x,float z,float lift)
        {
            float y=paper.Y(x,z)+lift;gap=Mathf.Max(gap,lift);
            return V(x,y,z);
        }
        void Add(Vector3 a,Vector3 b,Vector3 c,Vector3 d,List<int> slots){
            int i=v.Count;v.AddRange(new[]{a,b,c,d});
            uv.AddRange(new[]{a,b,c,d}.Select(x=>new Vector2(x.x*.22f,x.z*.22f)));
            slots.AddRange(Vector3.Cross(b-a,c-a).y>0?new[]{i,i+1,i+2,i,i+2,i+3}:new[]{i,i+2,i+1,i,i+3,i+2});
        }
        for(int j=0;j<120;j++){
            float z=Mathf.Lerp(Start+.018f,End-.026f,j/120f),Z=Mathf.Lerp(Start+.018f,End-.026f,(j+1)/120f);
            // Unruled paper join: only overlapping fibre strips, no arrow, or pointer to a target.
            if(j is >=18 and <=19 or >=91 and <=92)continue;
            float x=Center(z),X=Center(Z);
            float peak=strong?.075f:.035f;
            float t=(.009f+peak*EndFade(z))*(1+.14f*Mathf.Sin(j*.43f));
            float u=(.009f+peak*EndFade(Z))*(1+.14f*Mathf.Sin((j+1)*.43f));
            Add(P(x-t,z,.0036f),P(x+t*.3f,z,.0036f),P(X+u*.3f,Z,.0036f),P(X-u,Z,.0036f),dark);
            Add(P(x+t*.33f,z,.004f),P(x+t*1.19f,z,.004f),P(X+u*1.19f,Z,.004f),P(X+u*.33f,Z,.004f),light);
        }
        var m=new Mesh();m.SetVertices(v);m.SetUVs(0,uv);m.subMeshCount=2;m.SetTriangles(dark,0);m.SetTriangles(light,1);
        m.RecalculateBounds();m.RecalculateNormals();largest=gap;
        return Save(m,strong?"trial dark registration at the existing working crease":"compressed rag fibres on the original left fold");
    }
    public static void Prepare()
    {
        string qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
        try{
            var s=EditorSceneManager.OpenScene(Linked);
            var b=All<ModelCityBeyond>(s).Single();var scopes=b.exactStudio.parent.GetComponentsInChildren<MeshRenderer>(true);
            MeshRenderer R0(string n)=>scopes.Single(x=>x.name==n);
            var page=R0("One complete drawing folds over the actual worktable");
            var oldInk=R0("Red door outline and graphite track from the actual nib");
            var marks=R0("P4A one drawn line leaves the tabletop on the original page");
            var pageMesh=page.GetComponent<MeshFilter>();var inkMesh=oldInk.GetComponent<MeshFilter>();var marksMesh=marks.GetComponent<MeshFilter>();
            Need(page.enabled&&oldInk.enabled&&marks.enabled&&new[]{page,oldInk,marks}.All(r=>!r.GetComponent<Collider>()),
                "the existing real paper and its two sets of rubbed marks, without touching real table");
            var original=pageMesh.sharedMesh;var originalInk=inkMesh.sharedMesh;var originalMarks=marksMesh.sharedMesh;
            var protectedRender=scopes.Where(r=>r!=page&&r!=oldInk&&r!=marks).ToArray();
            var stamp=protectedRender.Select(R).ToArray();
            Physics.SyncTransforms();var colliders=All<Collider>(s).Select(C).ToArray();var lights=All<Light>(s).Select(L).ToArray();
            var origin=ModelCityBeyond.StudioOrigin;
            var changed=Distort(pageMesh,origin,"actual former drawing lightly creased between both ordinary positions",out var pp);
            var joined=Distort(inkMesh,origin,"unchanged old door ink follows the registered paper join",out var ii);
            var rubbed=Distort(marksMesh,origin,"same three fitted marks follow the parent page",out var mm);
            Need(pp.count>70&&pp.low>-.061f&&pp.high<.035f,"bounded soft physical page deformation");
            pageMesh.sharedMesh=changed;inkMesh.sharedMesh=joined;marksMesh.sharedMesh=rubbed;
            var watch=new GameObject("P4H paper handoff only: no player or camera trigger"){layer=ModelCityBeyond.ArtLayer};
            watch.transform.SetParent(page.transform.parent,true);watch.transform.position=origin;
            bool highContrast=Array.IndexOf(Environment.GetCommandLineArgs(),"-p4h-darker-trial")>=0;
            var actual=new ActualTop(pageMesh,origin);
            var rim=Rim(actual,highContrast,out float measure);
            var physical=b.mat.GetComponent<Collider>();
            Need(physical&&Mathf.Abs(physical.bounds.max.y-(origin.y-.24f))<.017f,"original support remains under the measured plan");
            float floorGap=float.MaxValue;
            for(int j=1;j<136;j++){
                float z=Mathf.Lerp(Start,End,j/136f);
                for(int k=-5;k<=5;k++)floorGap=Mathf.Min(floorGap,origin.y+actual.Y(Center(z)+k*.035f,z)-physical.bounds.max.y);
            }
            Need(floorGap>.004f,"shallow paper weave must not push its actual upper face below the old cutting mat");
            var child=new GameObject("P4H real fold registration where the old paper overlaps"){layer=ModelCityBeyond.ArtLayer};
            child.transform.SetParent(watch.transform,false);
            child.AddComponent<MeshFilter>().sharedMesh=rim;
            var crease=child.AddComponent<MeshRenderer>();
            crease.sharedMaterials=new[]{Ink(Existing("P3A shadowed reverse of the rolled linen"),"unpainted worn paper crease",highContrast?"625b54":"918575"),
                  Ink(Existing("P3A torn paper cross-grain"),"same white stock catches the crease","cbbc9f")};
            crease.shadowCastingMode=ShadowCastingMode.Off;crease.receiveShadows=true;
            var record=watch.AddComponent<ModelCityPaperHandoffVisual>();
            record.page=pageMesh;record.elevation=inkMesh;record.fittedMarks=marksMesh;record.registration=crease;
            record.originalPage=original;record.originalElevation=originalInk;record.originalMarks=originalMarks;
            record.foldedPage=changed;record.foldedElevation=joined;record.foldedMarks=rubbed;
            Physics.SyncTransforms();
            Need(measure<=.005f&&colliders.Length==429&&colliders.SequenceEqual(All<Collider>(s).Select(C))&&lights.SequenceEqual(All<Light>(s).Select(L))&&
                stamp.SequenceEqual(protectedRender.Select(R))&&!watch.GetComponentInChildren<Collider>(true),
                "no collisions, light or earlier camera, studio, actual chair or mat have changed");
            Need(EditorSceneManager.MarkSceneDirty(s)&&EditorSceneManager.SaveScene(s),"independent regenerated scene");
            PlayerSettings.bundleVersion="0.84.0";AssetDatabase.SaveAssets();
            File.WriteAllLines(Path.Combine(qa,"p4h-seal.txt"),new[]{
                $"429 exact original linked colliders, {lights.Length} lights and {protectedRender.Length} other original rendering signatures unchanged.",
                $"Original paper's {pp.count} participating vertices move in {pp.low:F4}..{pp.high:F4}m. Same original elevation/marks follow the paper ({ii.count}/{mm.count} vertices). The actual joining fibre stays <= {measure:F4}m above the sampled original top triangles; the upper face is at least {floorGap:F4}m above the actual mat. No new support.",
                "No scripted turn, new gameplay state, zone, interactive hint, wall or change to the actual large table/chair. Fold remains on the exact original playable desk."});
            EditorApplication.Exit(0);
        }catch(Exception ex){File.WriteAllText(Path.Combine(qa,"p4h-error.txt"),ex.ToString());Debug.LogException(ex);EditorApplication.Exit(86);}
    }
}
