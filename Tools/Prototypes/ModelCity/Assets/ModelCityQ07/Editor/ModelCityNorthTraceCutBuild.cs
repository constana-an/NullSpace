using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class ModelCityNorthTraceCutBuild
{
    const string Scene="Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity", Prefix="Assets/ModelCityQ07/P4K ";
    static T[] All<T>(Scene s) where T:Component=>s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<T>(true)).ToArray();
    static Vector3 V(float x,float y,float z)=>new(x,y,z);
    static void Need(bool c,string why){if(!c)throw new InvalidOperationException(why);}
    static string C(Collider k)=>FormattableString.Invariant($"{k.GetInstanceID()}|{k.name}|{k.enabled}|{k.isTrigger}|{k.gameObject.layer}|{k.gameObject.activeInHierarchy}|{k.bounds.min:F6}|{k.bounds.max:F6}|{k.transform.localToWorldMatrix}");
    static string L(Light k)=>FormattableString.Invariant($"{k.GetInstanceID()}|{k.enabled}|{k.color}|{k.range:F6}|{k.intensity:F6}|{k.cullingMask}|{k.type}|{k.shadows}|{k.transform.localToWorldMatrix}");
    static int MeshKey(MeshRenderer r)=>r.TryGetComponent<MeshFilter>(out var f)&&f.sharedMesh?f.sharedMesh.GetInstanceID():0;
    static string R(MeshRenderer r)=>FormattableString.Invariant($"{r.GetInstanceID()}|{r.enabled}|{r.bounds.min:F6}|{r.bounds.max:F6}|{MeshKey(r)}|{string.Join(";",r.sharedMaterials.Select(m=>m?m.GetInstanceID():0))}");
    static Material Old(string n)
    {
        var a=AssetDatabase.LoadAssetAtPath<Material>("Assets/ModelCityQ07/"+n+".mat");
        Need(a,"required existing plaster and paper grades "+n);return a;
    }
    sealed class Stock {
        readonly List<Vector3> v=new();readonly List<Vector2> uv=new();readonly List<int>[] ix=Enumerable.Range(0,4).Select(_=>new List<int>()).ToArray();
        public void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 n,int k){
            int m=v.Count;
            foreach(var p in new[]{a,b,c,d}){
                v.Add(p);
                uv.Add((Mathf.Abs(n.y)>.6f?new Vector2(p.x,p.z):Mathf.Abs(n.z)>.6f?new Vector2(p.x,p.y):new Vector2(p.z,p.y))*.368f);
            }
            ix[k].AddRange(Vector3.Dot(Vector3.Cross(b-a,c-a),n)>0?new[]{m,m+1,m+2,m,m+2,m+3}:new[]{m,m+2,m+1,m,m+3,m+2});
        }
        public void Box(Vector3 a,Vector3 d,int k){
            Need(d.x>a.x&&d.y>a.y&&d.z>a.z,"positive volume");
            var b=V(d.x,a.y,a.z);var c=V(d.x,d.y,a.z);var e=V(a.x,d.y,a.z);
            var A=V(a.x,a.y,d.z);var B=V(d.x,a.y,d.z);var E=V(a.x,d.y,d.z);
            Q(a,b,c,e,Vector3.back,k);Q(A,B,d,E,Vector3.forward,k);Q(a,A,E,e,Vector3.left,k);Q(b,B,d,c,Vector3.right,k);
            Q(e,c,d,E,Vector3.up,k);Q(a,b,B,A,Vector3.down,k);
        }
        public Mesh Save(string n){
            var m=new Mesh{name=n};m.SetVertices(v);m.SetUVs(0,uv);m.subMeshCount=ix.Length;
            for(int k=0;k<ix.Length;k++)m.SetTriangles(ix[k],k);
            m.RecalculateNormals();m.RecalculateBounds();
            string p=Prefix+n+".asset";var o=AssetDatabase.LoadAssetAtPath<Mesh>(p);
            if(!o){AssetDatabase.CreateAsset(m,p);return m;}
            EditorUtility.CopySerialized(m,o);UnityEngine.Object.DestroyImmediate(m);return o;
        }
    }
    // Pare the actual currently visible first jamb. A previously retired P3L
    // backdrop remains retired: no old wall is restored across Q06.
    // The far original arch remains independently several metres farther away.
    static Mesh Open(Bounds b)
    {
        var f=new Stock();
        float xl=106.02f,xr=114.25f;
        float A=54.43f,Z=55.29f,t=12.475f;
        f.Box(V(b.min.x,1.09f,A),V(105.269f,11.97f,Z),0);
        f.Box(V(105.269f,7.25f,A),V(xl,12.475f,Z),0);
        f.Box(V(xr,3.10f,54.38f),V(114.58f,12.475f,55.43f),0);
        f.Box(V(114.58f,1.18f,54.46f),V(b.max.x,11.73f,55.34f),0);
        for(int i=0;i<46;i++){
            float u=i/46f,v=(i+1f)/46f;
            float x=Mathf.Lerp(xl,xr,u),X=Mathf.Lerp(xl,xr,v);
            float Crown(float q)=>8.68f+(3.09f)*Mathf.Pow(Mathf.Max(0,Mathf.Sin(Mathf.PI*q)),.71f)+.14f*q;
            float a=Crown(u),b1=Crown(v);
            f.Q(V(x,a,A),V(X,b1,A),V(X,t,A),V(x,t,A),Vector3.back,0);
            f.Q(V(x,a-.12f,Z),V(X,b1-.12f,Z),V(X,t,Z),V(x,t,Z),Vector3.forward,0);
            // An actual 0.86 m deep cut in several faces, with the inside return in light
            // at one edge instead of a new horizontal bar across the lamp.
            float yp=a-.047f,YP=b1-.047f,Z0=A+.28f;
            f.Q(V(x,a,A),V(X,b1,A),V(X,YP,Z0),V(x,yp,Z0),Vector3.down,1);
            f.Q(V(x,yp,Z0),V(X,YP,Z0),V(X,b1-.12f,Z),V(x,a-.12f,Z),Vector3.down,2);
            f.Q(V(x,t,A),V(X,t,A),V(X,t,Z),V(x,t,Z),Vector3.up,0);
        }
        f.Box(V(105.23f,12.475f,54.22f),V(114.83f,12.71f,55.39f),2);
        return f.Save("existing first jamb opens toward the separate true light court");
    }
    // A physical half-shutter is suspended behind the former bright side arcade,
    // deep in the existing splay. It does not fill or move the playable stone opening.
    static Mesh Shade()
    {
        var f=new Stock();
        float a=65.79f,b=69.37f;
        var z=new[]{a,a+.38f,a+1.24f,b-.22f,b};
        var foot=new[]{8.56f,8.57f,8.73f,9.03f,9.28f};
        var x=new[]{101.42f,101.12f,100.78f,100.39f,100.35f};
        var crown=new[]{11.72f,11.76f,11.81f,11.66f,11.61f};
        Vector3 P(int i,bool top,float shell=0)=>V(x[i]+shell,top?crown[i]:foot[i],z[i]);
        for(int i=0;i<z.Length-1;i++){
            int j=i+1;
            f.Q(P(i,false),P(j,false),P(j,true),P(i,true),Vector3.left,0);
            f.Q(P(i,false,.135f),P(j,false,.135f),P(j,true,.135f),P(i,true,.135f),Vector3.right,1);
            f.Q(P(i,true),P(j,true),P(j,true,.135f),P(i,true,.135f),Vector3.up,1);
            f.Q(P(i,false),P(j,false),P(j,false,.135f),P(i,false,.135f),Vector3.down,2);
        }
        foreach(int i in new[]{0,z.Length-1})
            f.Q(P(i,false),P(i,true),P(i,true,.135f),P(i,false,.135f),i==0?Vector3.back:Vector3.forward,2);
        f.Box(V(101.375f,11.578f,65.792f),V(103.335f,11.731f,65.959f),3);
        f.Box(V(101.395f,8.724f,65.793f),V(103.368f,8.793f,65.902f),3);
        return f.Save("real oblique half shutter gives the brighter side bay a quieter depth");
    }
    static Mesh Header(Bounds b)
    {
        // Keep the old ends seated outside the actual window and adjacent red door;
        // only the non-solid visual header crests along the real reveal.
        var f=new Stock();float xmin=b.min.x-.018f,xmax=b.max.x+.084f;
        for(int i=0;i<32;i++){
            float u=i/32f,v=(i+1f)/32f;
            float z=Mathf.Lerp(b.min.z,b.max.z,u),Z=Mathf.Lerp(b.min.z,b.max.z,v);
            float y=b.min.y+.345f*Mathf.Pow(Mathf.Sin(Mathf.PI*u),2),Y=b.min.y+.345f*Mathf.Pow(Mathf.Sin(Mathf.PI*v),2);
            float upper=y+.173f,Upper=Y+.173f;
            f.Q(V(xmin,y,z),V(xmin,Y,Z),V(xmin,Upper,Z),V(xmin,upper,z),Vector3.left,0);
            f.Q(V(xmax,y,z),V(xmax,Y,Z),V(xmax,Upper,Z),V(xmax,upper,z),Vector3.right,0);
            f.Q(V(xmin,y,z),V(xmax,y,z),V(xmax,Y,Z),V(xmin,Y,Z),Vector3.down,1);
            f.Q(V(xmin,upper,z),V(xmax,upper,z),V(xmax,Upper,Z),V(xmin,Upper,Z),Vector3.up,0);
        }
        foreach(float z in new[]{b.min.z,b.max.z})
            f.Q(V(xmin,b.min.y,z),V(xmax,b.min.y,z),V(xmax,b.min.y+.173f,z),V(xmin,b.min.y+.173f,z),z==b.min.z?Vector3.back:Vector3.forward,0);
        return f.Save("observation return lifts quietly over the lower paper table");
    }
    static MeshRenderer Put(Transform p,string n,Mesh m,Material[] a,MeshRenderer src)
    {
        var o=new GameObject(n){layer=src.gameObject.layer};o.transform.SetParent(p,false);
        o.AddComponent<MeshFilter>().sharedMesh=m;var r=o.AddComponent<MeshRenderer>();
        r.sharedMaterials=a;r.shadowCastingMode=src.shadowCastingMode;r.receiveShadows=src.receiveShadows;return r;
    }
    public static void Prepare()
    {
        var qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
        try{
            var s=EditorSceneManager.OpenScene(Scene);var all=All<MeshRenderer>(s);MeshRenderer R0(string n)=>all.Single(r=>r.name==n);
            var group=All<ModelCityQ056>(s).Single();
            var retired=R0("Q06 north office silhouette dies into a real south backdrop");
            var backing=R0("P3W the true first lightwell cut rises behind the same lamp");
            var shelf=R0("Bay upper west top separates Q06 sky from the museum");
            var head=R0("Top of observation opening is on original wall plane");
            var lamp=R0("Sun Court turned enamel bowl, mounted on the original inclined arm");
            var far=R0("P3W second stone opening frames actual light beyond the lamp");
            var exactHead=R0("L1 actual deep observation head");var glass=R0("Protected cut across original barrier, almost invisible glazing");
            var three=new[]{backing,head};
            File.WriteAllLines(Path.Combine(qa,"p4k-survey.txt"),new[]{backing,shelf,head,far,lamp,exactHead,glass}.Select(r=>
                $"{r.name} | {r.enabled} | {r.gameObject.activeInHierarchy} | collider={r.GetComponent<Collider>()} | min={r.bounds.min:F5} max={r.bounds.max:F5}"));
            Need(three.All(r=>r.enabled&&!r.GetComponent<Collider>())&&far.enabled&&lamp.enabled&&exactHead.GetComponent<BoxCollider>()&&glass.enabled&&
                !retired.enabled&&Mathf.Abs(backing.bounds.max.z-55.43f)<.02f&&Mathf.Abs(shelf.bounds.max.x-107.13f)<.01f&&
                head.bounds.min.y>6.72f&&head.bounds.min.z>69.79f&&group.sun.bridgeCollision.Length==1,
                "exact old noncolliding backing and unstacked shell, not the real lamp glazing or puzzle guard");
            var frozen=all.Where(r=>!three.Contains(r)).ToArray();var old=frozen.Select(R).ToArray();
            Physics.SyncTransforms();var b=All<Collider>(s).Select(C).ToArray();var l=All<Light>(s).Select(L).ToArray();
            var root=new GameObject("P4K true aperture beyond the existing apparatus and flatter real lower workroom");
            var wood=Old("P3X shade side of oiled pale oak");var earth=Old("P3X warm low plaster off the footway");
            var side=Old("P3W blue-green mineral shade between full depths");var paper=Old("P3W paper-white inner surface taking light");
            var orig=Open(backing.bounds);
            var h=Put(root.transform,"P4K existing north room opens onto the old true farther arch",orig,
                new[]{side,paper,earth,wood},backing);
            var shutterMesh=Shade();
            var f=Put(root.transform,"P4K one real recessed half shutter shades only the distant west bay",shutterMesh,
                new[]{side,earth,wood,Old("P3X thin browned iron at true join")},shelf);
            f.shadowCastingMode=ShadowCastingMode.Off;
            var w=Put(root.transform,"P4K small real observation bay crests toward the earlier lamp",Header(head.bounds),
                new[]{side,wood,earth,side},head);
            var optic=root.AddComponent<ModelCityNorthTraceCut>();
            optic.backing=backing;optic.head=head;optic.shapedBack=h;optic.shapedHead=w;optic.shutter=f;
            optic.shadeFilter=f.GetComponent<MeshFilter>();optic.halfShade=shutterMesh;optic.ForReview(true);
            Physics.SyncTransforms();
            Need(frozen.Select(R).SequenceEqual(old)&&b.Length==429&&b.SequenceEqual(All<Collider>(s).Select(C))&&l.SequenceEqual(All<Light>(s).Select(L))&&
                root.GetComponentsInChildren<Collider>(true).Length==0&&shelf.enabled&&f.bounds.max.x<103.40f&&f.bounds.min.y>8.50f&&w.bounds.max.y<7.28f&&
                h.bounds.max.z<=backing.bounds.max.z+.009f&&retired&&!retired.enabled,
                "all operating sights, red frame, guard glass, light, exact L1 real head, Q07 bridge, opening and finale unchanged");
            Need(EditorSceneManager.MarkSceneDirty(s)&&EditorSceneManager.SaveScene(s),"independent rebuilt candidate only");
            PlayerSettings.bundleVersion="0.87.0";AssetDatabase.SaveAssets();
            File.WriteAllText(Path.Combine(qa,"p4k-seal.txt"),
                $"{b.Length} exact linked colliders, {l.Length} unchanged original lights and {frozen.Length} other visual signatures. Two old render-only aperture pieces only and one real new side shade farther than the old arcade. No high brightness surface or camera overlay. The actual lower sill/rail and old roof stay in place. Authentic Q06 lamp, cloth, arm, fixed supports, real shadow plane, north actual stained window and lower table remain at their original poses.\n");
            EditorApplication.Exit(0);
        }catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(qa,"p4k-error.txt"),e.ToString());EditorApplication.Exit(94);}
    }
}
