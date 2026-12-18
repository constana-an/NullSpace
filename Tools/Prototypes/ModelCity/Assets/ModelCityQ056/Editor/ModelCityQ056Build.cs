using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;

public static partial class ModelCityQ056Build
{
    const string DirectoryPath="Assets/ModelCityQ056";
    const string ScenePath=DirectoryPath+"/Q05_Q06_LinkedStudy.unity";
    static readonly string Root=Directory.GetParent(Application.dataPath).FullName;
    static readonly string QA=Path.Combine(Root,"qa");
    static void Need(bool yes,string why){if(!yes)throw new Exception("Q05→Q06 link: "+why);}
    static Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);
    static GameObject Box(string n,Transform t,Vector3 where,Vector3 dim,Material m,bool solid=true){
        var b=GameObject.CreatePrimitive(PrimitiveType.Cube);b.name=n;b.transform.SetParent(t);b.transform.position=where;b.transform.localScale=dim;
        b.GetComponent<Renderer>().sharedMaterial=m;
        if(!solid)UnityEngine.Object.DestroyImmediate(b.GetComponent<Collider>());
        return b;
    }
    static Mesh Quad(){
        var path=DirectoryPath+"/Projection_MaterialPlane.asset";var m=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(!m){m=new Mesh();AssetDatabase.CreateAsset(m,path);}
        m.Clear();m.vertices=new[]{P(-.5f,0,-.5f),P(-.5f,0,.5f),P(.5f,0,.5f),P(.5f,0,-.5f)};
        m.uv=new[]{new Vector2(0,0),new Vector2(0,1),new Vector2(1,1),new Vector2(1,0)};
        m.triangles=new[]{0,1,2,0,2,3};m.RecalculateNormals();m.RecalculateBounds();EditorUtility.SetDirty(m);return m;
    }
    static Material Ink(string name,bool solid){
        var path=DirectoryPath+"/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!m){var s=Shader.Find("NullSpace/ModelCity/LinkedProjection");Need(s,"look shader compiles");m=new Material(s);AssetDatabase.CreateAsset(m,path);}
        m.SetColor("_Ink",solid?new Color(.123f,.187f,.226f):new Color(.117f,.174f,.218f));
        m.SetColor("_Bone",solid?new Color(.40f,.47f,.459f):new Color(.255f,.33f,.35f));
        m.SetFloat("_Strength",solid?1f:.82f);m.SetFloat("_Edge",solid?.14f:.19f);m.SetFloat("_Solid",solid?1f:0f);
        EditorUtility.SetDirty(m);return m;
    }
    static MeshRenderer Tone(string name,Transform parent,Mesh mesh,Material mat,Vector3 where,Vector3 scale){
        var o=new GameObject(name);o.transform.SetParent(parent);o.transform.position=where;o.transform.localScale=scale;o.AddComponent<MeshFilter>().sharedMesh=mesh;
        var r=o.AddComponent<MeshRenderer>();r.sharedMaterial=mat;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;return r;
    }
    static ModelCityQ056 Build(){
        var fine=EditorSceneManager.OpenScene("Assets/ModelCityQ05/Q05_SectionStudy.unity",OpenSceneMode.Single);
        var g=fine.GetRootGameObjects().SelectMany(t=>t.GetComponentsInChildren<ModelCityQ05>(true)).Single();
        var sunScene=EditorSceneManager.OpenScene("Assets/ModelCityQ06/Q06_ArtificialSun.unity",OpenSceneMode.Additive);
        var s=sunScene.GetRootGameObjects().SelectMany(t=>t.GetComponentsInChildren<ModelCityQ06>(true)).Single();
        foreach(var o in sunScene.GetRootGameObjects())SceneManager.MoveGameObjectToScene(o,fine);
        EditorSceneManager.CloseScene(sunScene,true);
        UnityEngine.Object.DestroyImmediate(s.player.gameObject);
        UnityEngine.Object.DestroyImmediate(g.sun.gameObject);
        g.sun=s.daylight;s.player=g.player;s.eyes=g.eyes;g.LinkedMode=s.LinkedMode=true;
        // Only the capped rear of the Q05 study opens in this new scene. Both source studies stay unchanged.
        var fence=GameObject.Find("Far edge rail after the playable door line");
        var full=GameObject.Find("Far continuous back plane instead of unbounded void");
        var reveal=GameObject.Find("Light grey face set inside the door's real reveal");
        var trim=GameObject.Find("Low observation slit behind north door proper sill");
        var returnBoard=GameObject.Find("Ply return behind the door, foot corridor open");
        Need(fence&&full&&reveal&&trim&&returnBoard,"five original prototype cappings");
        var longDeck=GameObject.Find("Real threshold balcony beyond the red frame");
        Need(longDeck,"source Q05 capped balcony located");
        var ramp=GameObject.Find("SM_MC_L1_Q06_LinkIntoCourt").GetComponent<MeshCollider>().bounds;
        Need(Mathf.Abs(ramp.min.z-41.1f)<.02f&&Mathf.Abs(ramp.max.y-4.2f)<.01f,"original Q06 ramp is not stretched");
        // Maintain solid side cheeks at either side of the head-clear opening. Central join uses the original ramp.
        var rail=fence.GetComponent<Renderer>().sharedMaterial;var built=full.GetComponent<Renderer>().sharedMaterial;
        var wood=longDeck.GetComponent<Renderer>().sharedMaterial;
        var edgeRoot=new GameObject("Link only / legal aperture around original ramp").transform;
        Box("Physically keep left rail end",edgeRoot,P(107.409f,3.755f,42.27f),P(1.16f,1.07f,.093f),rail);
        Box("Physically keep short right rail end",edgeRoot,P(110.250f,3.755f,42.27f),P(.59f,1.07f,.093f),rail);
        Box("Near paper wall terminates into left opening cheek",edgeRoot,P(103.245f,.65f,43.15f),P(9.43f,6.21f,.280f),built);
        Box("Far paper wall terminates into right opening cheek",edgeRoot,P(110.459f,.65f,43.15f),P(.931f,6.21f,.280f),built);
        Box("New header outside head clearance, bound into bulkhead",edgeRoot,P(108.99f,6.31f,42.30f),P(2.23f,.477f,.96f),wood);
        foreach(float x in new[]{107.99f,110.01f})
           Box("Visible layered cut trim, not an invisible blocker",edgeRoot,P(x,4.56f,42.93f),P(.109f,2.40f,.226f),wood);
        var capIDs=new[]{fence,full,reveal,trim,returnBoard}.SelectMany(x=>x.GetComponentsInChildren<Collider>(true)).Select(x=>x.GetInstanceID()).ToHashSet();
        var staticOriginal=fine.GetRootGameObjects().SelectMany(t=>t.GetComponentsInChildren<Collider>(true))
             .Where(t=>!(t is CharacterController)&&!capIDs.Contains(t.GetInstanceID())).ToArray();
        string ColliderSeal(Collider c)=>FormattableString.Invariant($"{c.enabled}/{c.isTrigger}/{c.transform.position:F5}/{c.transform.rotation:F5}/{c.transform.lossyScale:F5}/{c.bounds.center:F5}/{c.bounds.size:F5}");
        Physics.SyncTransforms();
        var seal=staticOriginal.Select(ColliderSeal).ToArray();
        foreach(var cap in new[]{fence,full,reveal,trim,returnBoard})UnityEngine.Object.DestroyImmediate(cap);
        var northJamb=fine.GetRootGameObjects().Single(x=>x.name=="Q05 S14 / independent section room")
              .GetComponentsInChildren<TextMesh>(true).Single(x=>x.text=="NORTH");
        northJamb.text="ACRYLIC";northJamb.characterSize*=.84f;
        var southRightRail=fine.GetRootGameObjects().Single(x=>x.name=="Q06 S15 independent live daylight plaza")
              .GetComponentsInChildren<MeshRenderer>(true).Single(o=>o.name=="Opaque south edge rail outside both receiver shoes"&&o.transform.position.x>110.9f);
        // Keep exactly the original obstruction. Its glass insert lets the player watch the two lower shadows from the dial.
        var pane=AssetDatabase.LoadAssetAtPath<Material>("Assets/ModelCityQ05/Mat_AcrylicInSection.mat");
        Need(pane,"share the acrylic reference material without changing its asset");
        var railFrame=southRightRail.sharedMaterial;
        southRightRail.sharedMaterial=pane;southRightRail.shadowCastingMode=ShadowCastingMode.Off;
        float rightX=southRightRail.bounds.center.x;
        foreach(float y in new[]{4.267f,4.949f})
          Box("Fine rail edge lets both footprints show through the existing glass",edgeRoot,P(rightX,y,51.86f),P(3.241f,y>4.5f?.022f:.079f,.133f),railFrame,false);
        foreach(float x in new[]{rightX-1.602f,rightX+1.602f})
          Box("Glazing stanchion within original obstacle silhouette",edgeRoot,P(x,4.61f,51.86f),P(.037f,.721f,.143f),railFrame,false);
        var art=new GameObject("Q05-Q06 shared rehearsal state and physical projection").AddComponent<ModelCityQ056>();
        art.glass=g;art.sun=s;
        var look=art.gameObject.AddComponent<LinkedShadowProof>();look.sun=s;art.shadowLook=look;
        var m=Quad();var ghost=Ink("Shadow_on_the_lower_paper",false);var final=Ink("Walkable_ink_between_real_shoes",true);
        look.nearInk=Tone("Near interim projection stays below the walking plane",art.transform,m,ghost,P(108.0f,.917f,53.4f),P(1.24f,1,2.85f));
        look.farInk=Tone("Far interim projection stays below the walking plane",art.transform,m,ghost,P(110.49f,.918f,58.5f),P(1.24f,1,2.85f));
        foreach(var rr in s.bridgeSurface)rr.enabled=false;
        foreach(var rr in s.midCast)rr.enabled=false;
        s.midCast=System.Array.Empty<Renderer>();
        var actual=s.bridgeCollision.Single();
        var skin=Tone("Final shadow skin has no collider; the original test bridge supports feet",art.transform,m,final,P(109,4.2043f,56),P(1.64f,1,8.18f));
        s.bridgeSurface=new Renderer[]{skin};
        look.nearInk.enabled=look.farInk.enabled=skin.enabled=false;
        if(Environment.GetCommandLineArgs().Contains("-hero-sequence"))ApplySequenceDirection(art,skin);
        Need(art.GetComponentsInChildren<Collider>(true).Length==0&&actual is MeshCollider,"no visual objects create abstract physical foot support");
        Physics.SyncTransforms();
        var now=staticOriginal.Select(ColliderSeal).ToArray();
        if(!now.SequenceEqual(seal)){
           File.WriteAllLines(Path.Combine(QA,"collision-diff.txt"),staticOriginal.Select((c,i)=>(c,i)).Where(t=>now[t.i]!=seal[t.i]).Select(t=>t.c.name+" before "+seal[t.i]+" after "+now[t.i]));
           Need(false,"original collision moved outside the five removed Q05 caps");
        }
        File.WriteAllText(Path.Combine(QA,"collision-audit.txt"),staticOriginal.Length+" existing world collider records unchanged outside the isolated capped aperture; Q06 bridge MeshCollider unchanged. New projected parts have no colliders.\n");
        RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.426f,.472f,.5f);
        RenderSettings.fog=false;
        EditorSceneManager.MarkSceneDirty(fine);Need(EditorSceneManager.SaveScene(fine,ScenePath),"linked scene saved only to new filename");
        AssetDatabase.SaveAssets();return art;
    }
    public static void Prepare(){
        Directory.CreateDirectory(QA);
        try{var stage=Build();Proof(stage,QA);EditorApplication.Exit(0);}
        catch(Exception e){File.AppendAllText(Path.Combine(QA,"result.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(34);}
    }
    public static void Pack(){
        try{
            Need(PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Standalone)=="com.nullspace.modelcity.seatedink","new artifact ID");
            var b=Path.Combine(Root,"Build");Directory.CreateDirectory(b);
            var scene=new BuildPlayerOptions{scenes=new[]{ScenePath},locationPathName=Path.Combine(b,"The Model City Seated Ink.app"),target=BuildTarget.StandaloneOSX};
            var result=BuildPipeline.BuildPlayer(scene);Need(result.summary.result==BuildResult.Succeeded,"compiled separate Mac study");
            AssetDatabase.ExportPackage(new[]{DirectoryPath,"Assets/ModelCityQ05/ModelCityQ05Smoke.cs","Assets/ModelCityQ06/ModelCityQ06Smoke.cs"},Path.Combine(b,"ModelCitySeatedInk_UnitySource.unitypackage"),ExportPackageOptions.Recurse | ExportPackageOptions.IncludeDependencies);
            Debug.Log("Q056_MAC_BUILD_PASS "+result.summary.totalSize+" bytes");EditorApplication.Exit(0);
        }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(35);}
    }
}
