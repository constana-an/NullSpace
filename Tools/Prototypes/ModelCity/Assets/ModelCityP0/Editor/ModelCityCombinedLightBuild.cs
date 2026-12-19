using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class ModelCityCombinedLightBuild
{
    const string Opening="Assets/ModelCityP0/ModelCity_P0.unity", Linked="Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity";
    static IEnumerable<T> Find<T>(Scene s) where T:Component=>s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<T>(true));
    static Vector3 V(float x,float y,float z)=>new(x,y,z);
    static void Need(bool b,string s){if(!b)throw new InvalidOperationException(s);}
    static string C(Collider k)=>FormattableString.Invariant($"{k.GetInstanceID()}|{k.name}|{k.enabled}|{k.isTrigger}|{k.gameObject.layer}|{k.bounds.min:F6}|{k.bounds.max:F6}|{k.transform.localToWorldMatrix}");
    static string L(Light k)=>FormattableString.Invariant($"{k.GetInstanceID()}|{k.name}|{k.enabled}|{k.color}|{k.range:F6}|{k.intensity:F6}|{k.cullingMask}|{k.type}|{k.shadows}|{k.transform.localToWorldMatrix}");
    static string R(MeshRenderer r)=>FormattableString.Invariant($"{r.GetInstanceID()}|{r.enabled}|{r.bounds.min:F6}|{r.bounds.max:F6}|{string.Join(",",r.sharedMaterials.Select(m=>m?m.GetInstanceID():0))}|{(r.TryGetComponent<MeshFilter>(out var f)&&f.sharedMesh?f.sharedMesh.GetInstanceID():0)}");
    static Color K(string h){Need(ColorUtility.TryParseHtmlString("#"+h,out var c),h);return c;}
    static Material M(string folder,string n,string shader){
        var f=$"Assets/{folder}/P4O {n}.mat";var m=AssetDatabase.LoadAssetAtPath<Material>(f);
        if(!m){var s=Shader.Find(shader);Need(s,"available shader: "+shader);m=new Material(s){name=n};AssetDatabase.CreateAsset(m,f);}
        EditorUtility.SetDirty(m);return m;
    }
    sealed class Solid{
        readonly List<Vector3> pts=new();readonly List<Vector2> uv=new();readonly List<int> tri=new();
        public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 normal){
            int i=pts.Count;
            foreach(var p in new[]{a,b,c,d}){
              pts.Add(p);uv.Add(new Vector2((p.x+44f)*.362f,Mathf.InverseLerp(3.18f,5.46f,p.y)));
            }
            tri.AddRange(Vector3.Dot(Vector3.Cross(b-a,c-a),normal)>0?new[]{i,i+1,i+2,i,i+2,i+3}:new[]{i,i+2,i+1,i,i+3,i+2});
        }
        public void Box(Vector3 a,Vector3 b){
            var B=V(b.x,a.y,a.z);var C=V(b.x,b.y,a.z);var D=V(a.x,b.y,a.z);
            var u=V(a.x,a.y,b.z);var v=V(b.x,a.y,b.z);var w=V(a.x,b.y,b.z);
            Quad(a,B,C,D,Vector3.back);Quad(u,v,b,w,Vector3.forward);Quad(a,u,w,D,Vector3.left);
            Quad(B,v,b,C,Vector3.right);Quad(D,C,b,w,Vector3.up);Quad(a,B,v,u,Vector3.down);
        }
        public Mesh Save(string n){
            var path=$"Assets/ModelCityP0/P4O {n}.asset";
            var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);var m=new Mesh{name=n};
            m.SetVertices(pts);m.SetUVs(0,uv);m.SetTriangles(tri,0);m.RecalculateNormals();m.RecalculateBounds();
            if(!old){AssetDatabase.CreateAsset(m,path);return m;}
            EditorUtility.CopySerialized(m,old);UnityEngine.Object.DestroyImmediate(m);return old;
        }
    }
    static MeshRenderer Put(Transform parent,string n,Mesh mesh,Material m){
        var g=new GameObject(n){layer=8};g.transform.SetParent(parent,true);
        g.AddComponent<MeshFilter>().sharedMesh=mesh;var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=m;
        r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
        return r;
    }
    static void Studio(List<string> proof){
        var s=EditorSceneManager.OpenScene(Opening);
        var p=Find<ModelCityP0>(s).Single();
        var bench=Find<ModelCityOpeningWorkbenchSiting>(s).Single();
        var stars=Find<MeshRenderer>(s).ToArray();
        var repair=stars.Single(r=>r.name=="P4C actual repaired sash before the red door");
        Physics.SyncTransforms();
        var marks=Find<Collider>(s).Select(C).ToArray();var lights=Find<Light>(s).Select(L).ToArray();
        var visuals=stars.Select(R).ToArray();
        var rails=p.studio.GetComponentsInChildren<Collider>(true).Where(c=>c.name.StartsWith("SM_MC_L0_NorthWindowMullion",StringComparison.Ordinal)).OrderBy(c=>c.bounds.center.x).ToArray();
        Need(rails.Length==9&&bench.witnessRoots.Length==4,"start from P4N independent opal-window set beside the existing actual rotated workbench");
        const float lower=3.17f,upper=5.405f;
        var gl=new Solid();var wood=new Solid();
        int start=2; // two old west bays still open all the way with their real original sky.
        for(int i=start;i<rails.Length-1;i++){
            var left=rails[i].bounds;var right=rails[i+1].bounds;
            float a=left.center.x-.018f,b=right.center.x+.018f,z=Mathf.Min(left.min.z,right.min.z)+.003f;
            gl.Box(V(a,lower+.019f,z+.016f),V(b,upper,z+.060f));
            wood.Box(V(a-.015f,lower-.017f,z-.018f),V(b+.015f,lower+.022f,z+.037f));
        }
        var group=new GameObject("P4O / north upper glazing is now a fitted opal band, real open lower windows remain").transform;
        group.SetParent(p.studio,true);
        Material Opal(string n,string a,string b){
           var m=M("ModelCityP0",n,"NullSpace/ModelCity/Opening high opal glazing");
           m.SetColor("_LowTone",K(a));m.SetColor("_HighTone",K(b));return m;
        }
        var gear=group.gameObject.AddComponent<ModelCityOpeningHighGlass>();
        gear.diffusion=Opal("north high opal glass","878b81","a2a49b");
        gear.lighterRide=Opal("north high warmer lighter real pane baseline trial","96978c","b1b0a4");
        var existingRail=rails[start].GetComponent<Renderer>().sharedMaterial;
        gear.highGlass=Put(group,"Six existing upper window sockets hold actual opal panes",gl.Save("opal panels held entirely in upper existing sockets"),gear.diffusion);
        gear.thinRetainers=Put(group,"One continuous slim retaining rebate touches the original mullions",wood.Save("thin meeting rail between opal upper and clear lower"),existingRail);
        gear.Select(1);Physics.SyncTransforms();
        Need(marks.Length==547&&marks.SequenceEqual(Find<Collider>(s).Select(C))&&lights.SequenceEqual(Find<Light>(s).Select(L))&&visuals.SequenceEqual(stars.Select(R))&&
          gear.highGlass.bounds.min.y>repair.bounds.max.y+1.1f&&gear.highGlass.bounds.max.y<5.50f&&!group.GetComponentInChildren<Collider>(),
          "identical P4N physical studio, actual controls, repaired sash, low panorama, daylight state and wood table");
        Need(EditorSceneManager.MarkSceneDirty(s)&&EditorSceneManager.SaveScene(s),"save separate prototype opening scene");
        proof.Add($"{marks.Length} exact P4N studio colliders, {lights.Length} exact original lights, {stars.Length} unchanged existing renderers. True fitted upper opal panes only, above the old repaired sash and lower real open windows; original P4N table untouched.");
    }
    static void Shadow(List<string> proof){
        var s=EditorSceneManager.OpenScene(Linked);var p=Find<ModelCityQ056>(s).Single();
        var original=p.sun.bridgeSurface.Single() as MeshRenderer;
        var near=p.shadowLook.nearInk;var far=p.shadowLook.farInk;Need(original&&near&&far,"actual existing linked optical surfaces");
        var fixedRender=Find<MeshRenderer>(s).Where(r=>r!=original&&r!=near&&r!=far).ToArray();
        var preserve=fixedRender.Select(R).ToArray();var marks=Find<Collider>(s).Select(C).ToArray();var ls=Find<Light>(s).Select(L).ToArray();
        var skin=new[]{near,far,original};
        string Lens(MeshRenderer r)=>FormattableString.Invariant($"{r.transform.localToWorldMatrix}|{r.GetComponent<MeshFilter>().sharedMesh.GetInstanceID()}|{r.shadowCastingMode}|{r.enabled}");
        var transforms=skin.Select(Lens).ToArray();
        var mode=p.gameObject.AddComponent<ModelCityShadowPenumbra>();
        mode.near=near;mode.far=far;mode.walk=original;
        mode.nearPrevious=near.sharedMaterial;mode.farPrevious=far.sharedMaterial;mode.walkPrevious=original.sharedMaterial;
        Material S(string n,float solid,float veil,string tint,string air){
           var m=M("ModelCityQ056",n,"NullSpace/ModelCity/Shadow penumbra across two registers");
           m.SetColor("_Pigment",K(tint));m.SetColor("_EdgePaper",K(air));m.SetFloat("_Solid",solid);m.SetFloat("_Veil",veil);return m;
        }
        mode.lowerSpread=S("both receiver print edges softly break at the same optical notch",0,.0f,"465459","646d63");
        mode.softSpan=S("settled penumbra reveals parts of the cutting well and has one continuous shaded centre",1,.10f,"34434d","61706b");
        mode.clearSpan=S("lighter trial same footprint on physical bridge",1,.24f,"354451","66757a");
        mode.Select(1);
        Need(marks.Length==429&&marks.SequenceEqual(Find<Collider>(s).Select(C))&&ls.SequenceEqual(Find<Light>(s).Select(L))&&
          preserve.SequenceEqual(fixedRender.Select(R))&&transforms.SequenceEqual(skin.Select(Lens))&&p.sun.bridgeCollision.Length==1,
          "only three existing optical surface materials. All physics and mechanisms, gallery lens and ending remain.");
        Need(EditorSceneManager.MarkSceneDirty(s)&&EditorSceneManager.SaveScene(s),"save separate linked prototype scene");
        proof.Add($"{marks.Length} exact P4N linked colliders, {ls.Length} exact original lights, {fixedRender.Length} existing stationary renderers. Three named optical materials only, exact three original mesh and transform records. Original registered bridge sole support; North Gallery reflection and ending not authored.");
    }
    public static void Prepare() {
        var qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
        try{
          var p=new List<string>();Studio(p);Shadow(p);PlayerSettings.bundleVersion="0.91.0";AssetDatabase.SaveAssets();
          File.WriteAllLines(Path.Combine(qa,"p4o-seal.txt"),p);EditorApplication.Exit(0);
        }catch(Exception e){File.WriteAllText(Path.Combine(qa,"p4o-error.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(91);}
    }
}
