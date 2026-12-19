using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class ModelCityPaperFrontFold
{
    const string Linked="Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity", Prefix="Assets/ModelCityBeyond/P4F ";
    static Vector3 V(float x,float y,float z)=>new(x,y,z);
    static T[] All<T>(Scene s) where T:Component=>s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<T>(true)).ToArray();
    static void Need(bool x,string m){if(!x)throw new InvalidOperationException(m);}
    static string C(Collider k)=>FormattableString.Invariant($"{k.GetInstanceID()}|{k.name}|{k.enabled}|{k.isTrigger}|{k.gameObject.layer}|{k.gameObject.activeInHierarchy}|{k.bounds.min:F6}|{k.bounds.max:F6}|{k.transform.localToWorldMatrix}");
    static string L(Light k)=>FormattableString.Invariant($"{k.GetInstanceID()}|{k.enabled}|{k.color}|{k.range:F6}|{k.intensity:F6}|{k.cullingMask}|{k.type}|{k.shadows}|{k.transform.localToWorldMatrix}");
    static string R(MeshRenderer r)=>FormattableString.Invariant($"{r.GetInstanceID()}|{r.enabled}|{r.bounds.min:F6}|{r.bounds.max:F6}|{r.GetComponent<MeshFilter>().sharedMesh.GetInstanceID()}|{string.Join(";",r.sharedMaterials.Select(m=>m?m.GetInstanceID():0))}");
    static Material Paint(string n,string hex,Texture2D fibre,float gloss=.16f)
    {
        string f=Prefix+n+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(f);
        if(!m){m=new Material(Shader.Find("Standard")){name=n};AssetDatabase.CreateAsset(m,f);}
        Need(ColorUtility.TryParseHtmlString("#"+hex,out var c),"board pigment "+n);
        m.color=c; m.mainTexture=fibre;m.SetFloat("_Glossiness",gloss);
        EditorUtility.SetDirty(m);return m;
    }
    sealed class Board
    {
        readonly List<Vector3> v=new();readonly List<Vector2> uv=new();readonly List<int>[] sets=Enumerable.Range(0,6).Select(_=>new List<int>()).ToArray();
        public void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int k,Vector3 n){
            int s=v.Count;
            foreach(var x in new[]{a,b,c,d}){
                v.Add(x);uv.Add((Mathf.Abs(n.y)>.57f?new Vector2(x.x,x.z):Mathf.Abs(n.x)>.57f?new Vector2(x.z,x.y):new Vector2(x.x,x.y))*.42f);
            }
            sets[k].AddRange(Vector3.Dot(Vector3.Cross(b-a,c-a),n)>=0?new[]{s,s+1,s+2,s,s+2,s+3}:new[]{s,s+2,s+1,s,s+3,s+2});
        }
        public void Box(Vector3 a,Vector3 d,int face,int rim){
            Need(d.x>a.x&&d.y>a.y&&d.z>a.z,"board section requires positive thickness");
            var b=V(d.x,a.y,a.z);var c=V(d.x,d.y,a.z);var e=V(a.x,d.y,a.z);
            var A=V(a.x,a.y,d.z);var B=V(d.x,a.y,d.z);var E=V(a.x,d.y,d.z);
            Q(a,b,c,e,face,Vector3.back);Q(A,B,d,E,face,Vector3.forward);
            Q(a,A,E,e,rim,Vector3.left);Q(b,B,d,c,rim,Vector3.right);
            Q(e,c,d,E,rim,Vector3.up);Q(a,b,B,A,rim,Vector3.down);
        }
        public Mesh Save(string n){
            var m=new Mesh{name=n};m.SetVertices(v);m.SetUVs(0,uv);m.subMeshCount=sets.Length;
            for(int i=0;i<sets.Length;i++)m.SetTriangles(sets[i],i);
            m.RecalculateNormals();m.RecalculateBounds();
            string path=Prefix+n+".asset";var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!old){AssetDatabase.CreateAsset(m,path);return m;}
            EditorUtility.CopySerialized(m,old);UnityEngine.Object.DestroyImmediate(m);return old;
        }
    }
    static Mesh Skin(bool west)
    {
        var f=new Board();
        // Coordinate sections are from the recorded old glazing, not from a newly positioned camera.
        // This is one closed skin with two genuine cut faces, not a stack of scenery cards.
        if(west){
            var xs=new[]{221.64f,222.04f,223.63f,224.18f,224.97f,225.48f};
            var ys=new[]{8.123f,8.068f,7.553f,7.578f,7.698f,8.001f};
            var zs=new[]{174.477f,174.471f,174.463f,174.493f,174.444f,174.22f};
            var edge=new[]{(225.21f,4.799f),(225.26f,5.091f),(225.11f,5.418f),
                (225.23f,5.742f),(225.18f,6.08f),(225.25f,6.358f),(225.21f,6.639f),
                (225.39f,6.918f),(225.34f,7.178f),(225.44f,7.662f),(225.48f,8.001f)};
            float EdgeAt(float x){
                for(int j=1;j<edge.Length;j++)if(x<=edge[j].Item2){
                    float i=Mathf.InverseLerp(edge[j-1].Item2,edge[j].Item2,x);
                    return Mathf.Lerp(edge[j-1].Item1,edge[j].Item1,i);
                }
                return edge[^1].Item1;
            }
            Vector3 P(int i,float t,float depth){
                float y=Mathf.Lerp(4.799f,ys[i],t);
                float x=i==xs.Length-1?EdgeAt(y):xs[i];
                float k=i/(float)(xs.Length-1);
                return V(x,y,zs[i]+.014f*Mathf.Sin(t*Mathf.PI*2.16f+i*.3f)*k+depth);
            }
            for(int i=0;i<xs.Length-1;i++){
               for(int j=0;j<44;j++){
                  float a=j/44f,b=(j+1f)/44f;
                  f.Q(P(i,a,0),P(i+1,a,0),P(i+1,b,0),P(i,b,0),i==0?1:0,Vector3.back);
                  f.Q(P(i,a,.14f),P(i+1,a,.14f),P(i+1,b,.14f),P(i,b,.14f),2,Vector3.forward);
               }
               f.Q(P(i,0,0),P(i+1,0,0),P(i+1,0,.14f),P(i,0,.14f),2,Vector3.down);
               f.Q(P(i,1,0),P(i+1,1,0),P(i+1,1,.14f),P(i,1,.14f),3,Vector3.up);
            }
            foreach(int k in new[]{0,xs.Length-1})for(int j=0;j<44;j++){
                float a=j/44f,b=(j+1f)/44f;
                foreach((float d,float e,int mat) in new[]{(0f,.024f,3),(.024f,.060f,2),(.060f,.091f,4),(.091f,.114f,2),(.114f,.14f,3)})
                    f.Q(P(k,a,d),P(k,b,d),P(k,b,e),P(k,a,e),mat,k==0?Vector3.left:Vector3.right);
            }
        }else{
            var xs=new[]{229.545f,230.525f,231.159f,232.298f,233.198f,233.779f,234.249f,234.664f,235.392f,236.739f,237.688f};
            var ys=new[]{8.552f,8.447f,8.108f,7.636f,7.91f,7.842f,7.276f,6.732f,6.621f,6.639f,6.610f};
            var ds=new[]{174.441f,174.437f,174.46f,174.57f,174.611f,174.423f,174.352f,174.293f,174.271f,174.494f,174.620f};
            Vector3 P(int i,float t,float zz)=>V(xs[i],Mathf.Lerp(4.628f,ys[i],t),ds[i]+zz+.024f*Mathf.Sin(i*.76f+t*4.6f)*t*(1-t));
            for(int i=0;i<xs.Length-1;i++){
                for(int j=0;j<21;j++){
                    float a=j/21f,b=(j+1f)/21f;
                    f.Q(P(i,a,0),P(i+1,a,0),P(i+1,b,0),P(i,b,0),i<2?0:1,Vector3.back);
                    f.Q(P(i,a,.16f),P(i+1,a,.16f),P(i+1,b,.16f),P(i,b,.16f),2,Vector3.forward);
                }
                f.Q(P(i,0,0),P(i+1,0,0),P(i+1,0,.16f),P(i,0,.16f),2,Vector3.down);
                foreach((float d,float e,int mat) in new[]{(0f,.025f,3),(.025f,.066f,2),(.066f,.10f,4),(.10f,.129f,2),(.129f,.16f,3)})
                    f.Q(P(i,1,d),P(i+1,1,d),P(i+1,1,e),P(i,1,e),mat,Vector3.up);
            }
            foreach(int k in new[]{0,xs.Length-1})f.Q(P(k,0,0),P(k,1,0),P(k,1,.16f),P(k,0,.16f),2,k==0?Vector3.left:Vector3.right);
        }
        return f.Save(west?"the re-cut west panel exposes exactly the original desk":"one attached folded east side retains daylight at the top");
    }
    static Mesh Heel()
    {
        var f=new Board();
        // A slightly lifted lip outside the old aperture. Its flat end registers to the old vellum
        // at z=172.64; it never bridges or changes the threshold/CharacterController paths.
        Vector3 P(float u,float v,float lift=0){
            float y=3.982f+.304f*Mathf.Pow(v,5f)+.013f*Mathf.Sin(u*8f+v*.8f)*v+lift;
            float x=Mathf.Lerp(229.736f+.121f*(1-v),232.84f-.08f*v,u);
            float z=Mathf.Lerp(172.580f,174.470f,v)+.042f*Mathf.Sin(u*5.4f)*(1-v);
            return V(x,y,z);
        }
        for(int i=0;i<20;i++)for(int j=0;j<20;j++){
            float a=i/20f,b=(i+1f)/20f,c=j/20f,d=(j+1f)/20f;
            f.Q(P(a,c),P(b,c),P(b,d),P(a,d),j<6?5:0,Vector3.up);
            f.Q(P(a,c,-.026f),P(b,c,-.026f),P(b,d,-.026f),P(a,d,-.026f),2,Vector3.down);
        }
        foreach(float z in new[]{0f,1f})f.Q(P(0,z),P(1,z),P(1,z,-.026f),P(0,z,-.026f),3,z==0?Vector3.back:Vector3.forward);
        foreach(float x in new[]{0f,1f})for(int j=0;j<20;j++){
            float a=j/20f,b=(j+1f)/20f;
            f.Q(P(x,a),P(x,b),P(x,b,-.026f),P(x,a,-.026f),j>14?3:2,x==0?Vector3.left:Vector3.right);
        }
        return f.Save("one folded mounting heel meets the existing large drawing edge");
    }
    static Mesh Cap()
    {
        var f=new Board();
        // The old header ran straight across three similarly sized red openings. This single
        // thick folded upper skin leaves lit air above the side returns and reaches down only
        // to the actual door. Its free underside is visibly a cut paper edge, not a fourth frame.
        var x=new[]{221.09f,222.175f,224.29f,225.61f,226.76f,227.148f,227.505f,228.002f,
            228.866f,229.254f,229.658f,230.388f,232.441f,234.886f,237.701f,239.0f};
        var y=new[]{8.693f,8.816f,8.832f,8.919f,8.530f,8.185f,6.815f,6.772f,6.798f,6.815f,
            8.092f,8.696f,8.863f,8.925f,8.911f,8.743f};
        var z=new[]{174.471f,174.444f,174.493f,174.497f,174.449f,174.435f,174.427f,174.438f,
            174.444f,174.489f,174.344f,174.318f,174.416f,174.523f,174.505f,174.479f};
        Vector3 Pt(int i,float t,float d)=>V(x[i],Mathf.Lerp(y[i],9.892f+.017f*Mathf.Sin(i*1.55f),t),z[i]+d+.053f*t);
        for(int i=0;i<x.Length-1;i++){
           f.Q(Pt(i,0,0),Pt(i+1,0,0),Pt(i+1,1,0),Pt(i,1,0),i<5||i>9?0:1,Vector3.back);
           f.Q(Pt(i,0,.197f),Pt(i+1,0,.197f),Pt(i+1,1,.197f),Pt(i,1,.197f),2,Vector3.forward);
           f.Q(Pt(i,1,0),Pt(i+1,1,0),Pt(i+1,1,.197f),Pt(i,1,.197f),3,Vector3.up);
           foreach((float a,float b,int m) in new[]{(0f,.034f,3),(.034f,.078f,2),(.078f,.104f,4),(.104f,.152f,2),(.152f,.197f,3)})
              f.Q(Pt(i,0,a),Pt(i+1,0,a),Pt(i+1,0,b),Pt(i,0,b),m,Vector3.down);
        }
        foreach(int k in new[]{0,x.Length-1})f.Q(Pt(k,0,0),Pt(k,1,0),Pt(k,1,.197f),Pt(k,0,.197f),2,k==0?Vector3.left:Vector3.right);
        return f.Save("one scored outer edge hangs lower only at the actual red door");
    }
    static Mesh Trim(){
        var f=new Board();
        f.Box(V(225.16f,4.830f,174.248f),V(227.298f,4.942f,174.60f),3,2);
        f.Box(V(225.43f,7.991f,174.235f),V(226.973f,8.084f,174.64f),2,3);
        f.Box(V(235.011f,6.602f,174.293f),V(237.708f,6.709f,174.561f),2,3);
        return f.Save("three short cut ends stay fitted to the actual thin stock");
    }
    static MeshRenderer Put(Transform parent,string n,Mesh m,Material[] palette)
    {
        var g=new GameObject(n){layer=parent.gameObject.layer};g.transform.SetParent(parent,true);g.transform.position=Vector3.zero;
        g.AddComponent<MeshFilter>().sharedMesh=m;var r=g.AddComponent<MeshRenderer>();r.sharedMaterials=palette;
        r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=true;return r;
    }
    public static void Prepare()
    {
        string qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
        try{
            var s=EditorSceneManager.OpenScene(Linked);var b=All<ModelCityBeyond>(s).Single();
            var scope=b.exactStudio.parent.GetComponentsInChildren<MeshRenderer>(true);
            MeshRenderer One(string n)=>scope.Single(r=>r.name==n);
            var originalDoor=b.doorPivot.GetComponentsInChildren<Collider>(true).Single(c=>c.name=="Moving door leaf, not a camera effect");
            var helpers=scope.Where(r=>r.name is "Left hardwood model sill frames old furniture" or "Left roof header shows old plywood grain" or
                "East roof undercut interrupts the plain facade" or "Heavy cream roof strip still belongs to the door" or
                "Partial original long canopy, left side laid open" or "Exposed oblique west wing retains a continuous roof edge").ToArray();
            var realLeft=b.exactStudio.GetComponentsInChildren<Collider>(true).Single(c=>c.name=="SM_MC_L0_StudioSouth_L");
            var realRight=b.exactStudio.GetComponentsInChildren<Collider>(true).Single(c=>c.name=="Returned studio / south panel ends at existing right jamb");
            Need(helpers.Length==6&&helpers.All(r=>r.enabled&&!r.GetComponent<Collider>())&&originalDoor.enabled&&
                realLeft.enabled&&realRight.enabled,"only audited render strips may be retired; both invisible real south walls and door retained");
            var locked=scope.Where(r=>r.transform.IsChildOf(b.exactStudio)||r.transform.IsChildOf(b.doorPivot)||
                r.name is "Original red lintel remains the way back" or "The same red gate casing alongside the original hinge" or
                 "One complete drawing folds over the actual worktable" or "P3N same three-bore seat at 50x holds the real studio board" or
                 "Near face of the western removable display pane" or "East removable pane protects the real large cutout").ToArray();
            var guards=locked.Select(R).ToArray();Physics.SyncTransforms();
            var colliders=All<Collider>(s).Select(C).ToArray();var lights=All<Light>(s).Select(L).ToArray();
            var site=One("Original red lintel remains the way back").transform.parent;
            var g=new GameObject("P4F / a single folded section has just one exterior entrance"){layer=ModelCityBeyond.ArtLayer};
            g.transform.SetParent(site,true);
            var grain=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ModelCityBeyond/P3Q soft south dust in daylight.asset");
            var ply=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ModelCityBeyond/P3Q curled warm timber grain.asset");
            Need(grain&&ply&&b.returnGateRegister,"confirmed prior P4E and real stock");
            var mat=new[]{Paint("quiet oat cut stock facings","b09d80",grain),Paint("muted cool rag board after the fold","7c8072",grain),
                Paint("compressed fold backing","554e43",grain),Paint("unpainted fibre exposed in cross section","bd9d74",ply),
                Paint("old blue paper line inside the backing","4e6968",grain),Paint("rolled, warm mounting heel at the old plan","bfae92",grain)};
            var west=Put(g.transform,"P4F narrowed west shell leaves the actual table and lamp in view",Skin(true),mat);
            var east=Put(g.transform,"P4F folded right wing screens the inner secondary red frame",Skin(false),mat);
            var roof=Put(g.transform,"P4F same upper cut drops only toward the real gate",Cap(),mat);
            var heel=Put(g.transform,"P4F folded heel meets the actually drawn base edge",Heel(),mat);
            var trim=Put(g.transform,"P4F shortened real sill and header on the old shelf",Trim(),mat);
            foreach(var h in helpers)h.enabled=false;
            var paper=One("One complete drawing folds over the actual worktable");
            Need(west.bounds.max.x<227.18f&&east.bounds.min.x>229.38f&&heel.bounds.min.x>229.65f&&
                heel.bounds.min.z<paper.bounds.max.z&&heel.bounds.max.z>paper.bounds.max.z&&heel.bounds.max.y<4.32f&&
                west.bounds.max.y<8.30f&&east.bounds.max.y<8.73f&&g.GetComponentsInChildren<Collider>(true).Length==0&&
                trim.bounds.min.x>225.0f&&roof.bounds.min.y>=6.77f&&roof.bounds.max.y<9.96f,"both folds and the drawing heel stay clear of the traversable historic aperture and below existing roof");
            Physics.SyncTransforms();
            Need(colliders.Length==429&&colliders.SequenceEqual(All<Collider>(s).Select(C))&&lights.SequenceEqual(All<Light>(s).Select(L))&&guards.SequenceEqual(locked.Select(R)),
                "original actual room, coexisting red frames, face panes, real hinges and untouched scales geometry and lights");
            Need(EditorSceneManager.MarkSceneDirty(s)&&EditorSceneManager.SaveScene(s),"save generated candidate only");
            PlayerSettings.bundleVersion="0.82.0";AssetDatabase.SaveAssets();
            File.WriteAllText(Path.Combine(qa,"p4f-seal.txt"),FormattableString.Invariant(
                $"Rebuilt surfaces within original west/east protection walls. {colliders.Length} unchanged exact colliders; {lights.Length} unchanged lights; {locked.Length} original protected renderers and materials unchanged. Six audited exterior visual pieces only; original inside left/right actual doors untouched. No forced camera or puzzle changes.\\nNew floor heel minimum x={heel.bounds.min.x:F3}, first z={heel.bounds.min.z:F3} versus prior drawing last z={paper.bounds.max.z:F3}. Actual guard planes {realLeft.bounds}, {realRight.bounds}. Door remains actual original hinge and 108 degree leaf.\\n").Replace("\\n","\n"));
            EditorApplication.Exit(0);
        }catch(Exception e){File.WriteAllText(Path.Combine(qa,"p4f-error.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(88);}
    }
}
