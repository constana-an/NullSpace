using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ModelCityExhibitBuild
{
    const string Dir="Assets/ModelCityQ10";
    static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
    static Transform G(string n,Transform t=null,Vector3 p=default){
        var o=new GameObject(n).transform;if(t)o.SetParent(t,false);o.localPosition=p;return o;
    }
    static Transform B(string n,Transform t,Vector3 p,Vector3 d,Material m,bool solid=true){
        var o=GameObject.CreatePrimitive(PrimitiveType.Cube);o.name=n;o.transform.SetParent(t,false);o.transform.localPosition=p;
        o.transform.localScale=d;o.GetComponent<Renderer>().sharedMaterial=m;
        if(!solid)UnityEngine.Object.DestroyImmediate(o.GetComponent<Collider>());
        return o.transform;
    }
    static Material M(string n,string hex,float gl){
        var f=Dir+"/"+n+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(f);
        if(!m){m=new Material(Shader.Find("Standard"));AssetDatabase.CreateAsset(m,f);}
        ColorUtility.TryParseHtmlString("#"+hex,out var c);m.color=c;m.SetFloat("_Glossiness",gl);EditorUtility.SetDirty(m);return m;
    }
    static string Seal(Collider c)=>FormattableString.Invariant(
        $"{c.name}|{c.GetType().Name}|{c.enabled}|{c.bounds.center:F5}|{c.bounds.size:F5}|{c.transform.rotation:F6}");
    static void Need(bool b,string why){if(!b)throw new Exception(why);}
    static void Door(string name,Transform t,Vector3 at,float yaw,Material surround,Material panel,bool solid=true){
        var f=G(name,t,at);f.localRotation=Quaternion.Euler(0,yaw,0);
        foreach(float x in new[]{-.74f,.74f})B("Paired jamb",f,V(x,1.13f,0),V(.12f,2.26f,.27f),surround,solid);
        B("Header",f,V(0,2.30f,0),V(1.59f,.18f,.27f),surround,solid);
        B("Physical door face allows explicit interaction; no invisible teleport strip",f,V(0,1.11f,.015f),V(1.37f,2.22f,.15f),panel,solid);
    }
    static int label;
    static void Label(string n,Transform t,Vector3 at,float yaw,Material ink){
        var f=G("Actual paint stencil / "+n,t,at);f.localRotation=Quaternion.Euler(0,yaw,0);
        ModelCityCargoStencil.Put(n,f,.047f,200+(++label),ink);
    }
    public static void Prepare()
    {
       string qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
       try{
          var s=EditorSceneManager.OpenScene("Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
          var link=s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<ModelCityQ056>(true)).Single();
          var archive=GameObject.Find("Q10 reserve only / doorway sample");
          var cap=GameObject.Find("Q10 placeholder behind real R09 traversal, not a playable puzzle");
          Need(link.cargo&&archive&&cap&&!link.exhibit,"use the actual shipped Q09 scene and original L2 specimen");
          var saved=s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Collider>(true)).Where(c=>!(c is CharacterController)&&c.gameObject!=cap).ToArray();
          Physics.SyncTransforms();var prior=saved.Select(Seal).ToArray();
          UnityEngine.Object.DestroyImmediate(cap);
          var root=G("Q10 / infinite exhibition on L1, physically separate from the R09 model");
          var q=root.gameObject.AddComponent<ModelCityExhibit>();link.exhibit=q;q.link=link;
          q.hallDoors=new Transform[3];q.remoteDoors=new Transform[3];q.remoteMarks=new Transform[3];
          q.itemFeet=new Transform[3];q.cases=new Transform[3];q.sockets=new Transform[3];q.item=new Transform[3];q.assembly=new Transform[3];
          var paper=M("Q10 cream board","d4c4a2",.22f);
          var wood=M("Q10 strata oak","94764e",.22f);
          var red=M("Q10 hard lacquer index","994b3f",.27f);
          var ink=M("Q10 oxide plate","344f52",.21f);
          var brass=M("Q10 naturally rubbed brass","c89c60",.28f);
          var cyan=M("Q10 bridge blue gray","3c7480",.24f);
          var chalk=M("Q10 printed bone","d5c5a5",.13f);
          label=0;
          Door("Pair from R09 to the assembly exhibit",root,V(160.05f,6.35f,59.55f),90f,ink,red);
          q.cargoDoor=G("R09 far landing interaction",root,V(159.47f,6.35f,59.55f));

          B("Exhibit entry deck",root,V(171.40f,6.16f,61.46f),V(8.92f,.38f,7.04f),wood);
          B("True west wall behind the onward entrance",root,V(166.91f,7.72f,61.46f),V(.25f,2.74f,7.14f),ink);
          foreach(float z in new[]{57.91f,65.02f})
             B("Hall low retaining bookend",root,V(171.39f,7.56f,z),V(8.92f,2.42f,.19f),paper);
          q.returnCargo=G("Return to R09 from inside exhibition",root,V(168.0f,6.35f,61.55f));
          Door("R09 return lintel",root,V(167.17f,6.35f,61.55f),-90f,ink,red);
          Label("R09",root,V(167.34f,8.74f,61.55f),-90f,chalk);
          float[] xs={170.38f,172.29f,174.20f};
          string[] names={"STAIR","BRIDGE","FRAME"};
          for(int j=0;j<3;j++){
             float x=xs[j];
             var m=j==0?wood:j==1?cyan:red;
             Door("Independent workroom link L"+j,root,V(x,6.35f,64.61f),0,ink,red);
             Label("L"+j,root,V(x,8.68f,64.455f),0,chalk);
             q.hallDoors[j]=G("Independent outbound door station "+j,root,V(x,6.35f,63.97f));
             q.cases[j]=G("Tray interaction / "+names[j],root,V(x,6.35f,59.23f));
             q.sockets[j]=G("Matching template seat / "+names[j],root,V(x,6.35f,60.95f));
             B("Template return cabinet "+j,root,V(x,6.75f,58.51f),V(1.27f,.80f,.76f),ink);
             B("Mounted recess plinth "+j,root,V(x,6.75f,60.27f),V(1.28f,.80f,.61f),paper);
             B("Deducible color and section on both matching footprints "+j,root,V(x,7.176f,60.43f),V(.63f,.050f,.24f),m,false);
             Label(names[j],root,V(x,6.81f,60.75f),180,ink);
          }
          // Physically attach the pickup markers to old rooms without touching their floors or doors.
          var rem0=G("L0 existing annex stair cabinet",root);
          var rem1=G("L1 north museum near low old display",root);
          var rem2=G("L2 already visited door sample",root);
          q.remoteMarks[0]=rem0;q.remoteMarks[1]=rem1;q.remoteMarks[2]=rem2;
          B("Existing annex supplementary low stair sample rest",rem0,V(139.22f,6.76f,57.15f),V(.80f,.82f,.60f),wood,false);
          B("Existing urban north shelf display bridge rest",rem1,V(106.26f,4.60f,67.46f),V(.71f,.80f,.49f),ink,false);
          var remote=new[]{V(141.76f,6.35f,57.46f),V(108.73f,4.2f,66.50f),V(124.57f,8.4f,77.16f)};
          var readings=new[]{V(139.25f,6.35f,57.98f),V(106.83f,4.2f,67.87f),V(124.26f,8.4f,80.06f)};
          for(int i=0;i<3;i++){
             Door("Visible short return sign frame only",q.remoteMarks[i],remote[i]+Vector3.back*.53f,180,ink,red,false);
             Label("EXHIBIT",q.remoteMarks[i],remote[i]+V(0,2.34f,-.395f),180,chalk);
             q.remoteDoors[i]=G("Short return / L"+i,root,remote[i]);
             q.itemFeet[i]=G("Actual existing room sample feet / L"+i,root,readings[i]);
          }
          q.item[0]=G("X10A only stair template",root,V(139.22f,7.27f,57.15f));
          for(int j=0;j<3;j++)B("Visible stair template",q.item[0],V(-.26f+j*.25f,j*.095f,0),V(.245f,.12f+j*.18f,.37f),wood,false);
          q.item[1]=G("X10B only bridge template",root,V(106.26f,5.15f,67.46f));
          B("Visible bridge template upper band",q.item[1],V(0,.03f,0),V(.79f,.12f,.38f),cyan,false);
          foreach(float x in new[]{-.30f,.30f})B("Bridge sample feet",q.item[1],V(x,-.06f,0),V(.16f,.13f,.40f),ink,false);
          q.item[2]=archive.transform;q.item[2].SetParent(root,true);q.item[2].name="X10C only door-frame template migrated from true L2 shelf";

          q.stairGuard=B("Visible sill prevents early walk off incomplete stair",root,V(175.80f,6.90f,61.55f),V(.132f,1.10f,2.53f),ink);
          var rise=G("Stair shall be a real 1.80 m climb",root);
          for(int k=0;k<10;k++){
             float top=6.35f+.18f*(k+1);
             B("Constructed stone stair riser "+k,rise,V(176.02f+k*.45f,(top+6.18f)*.5f,61.55f),V(.45f,top-6.18f,2.36f),wood);
          }
          q.assembly[0]=rise;
          B("Solid fixed upper landing",root,V(181.197f,7.96f,61.55f),V(1.806f,.38f,2.48f),paper);
          q.bridgeGuard=B("Embodied bridge latch when crossing is absent",root,V(182.0f,8.68f,61.55f),V(.126f,1.05f,2.45f),ink);
          var bridge=G("Only bridge supports the real 5.50 m gap when installed",root);
          B("Actual bridge across 5.50 m",bridge,V(184.85f,8.005f,61.55f),V(5.50f,.29f,2.10f),cyan);
          foreach(float z in new[]{60.50f,62.60f})B("Thin real edge lip",bridge,V(184.85f,8.235f,z),V(5.50f,.17f,.095f),ink);
          q.assembly[1]=bridge;
          B("Final red frame landing",root,V(191.92f,7.96f,61.55f),V(8.64f,.38f,3.10f),paper);
          foreach(float z in new[]{59.93f,63.17f})B("Hall turns give an honest edge, not invisible collision",root,V(191.92f,9.32f,z),V(8.62f,2.34f,.17f),ink);
          var frame=G("G1E physical gate frame installed by matching template",root);
          foreach(float z in new[]{60.60f,62.50f})B("Final frame jamb",frame,V(192.36f,9.34f,z),V(.33f,2.38f,.20f),red);
          B("G1E red lintel",frame,V(192.36f,10.59f,61.55f),V(.33f,.23f,2.16f),red);
          Label("G1E",frame,V(192.17f,10.595f,61.55f),90,chalk);
          q.assembly[2]=frame;
          B("Final west cheek A",root,V(192.36f,9.39f,60.12f),V(.29f,2.48f,.48f),paper);
          B("Final west cheek B",root,V(192.36f,9.39f,62.99f),V(.29f,2.48f,.49f),paper);
          q.redLeaf=B("G1E sealed until all templates and CONNECT",root,V(192.37f,9.31f,61.55f),V(.17f,2.32f,1.82f),red);
          q.exitFoot=G("Framed exit interaction",root,V(191.72f,8.15f,61.55f));
          B("Provisional workshop side of G1E without cinematic finale",root,V(196.10f,9.34f,61.55f),V(.19f,2.38f,3.18f),ink);
          Label("WORKSHOP",root,V(195.98f,9.62f,61.55f),90,chalk);
          q.Restore(new ModelCityExhibit.Record());
          Physics.SyncTransforms();Need(saved.Select(Seal).SequenceEqual(prior),"a previous collider moved beyond the intended Q09 placeholder");
          File.WriteAllText(Path.Combine(qa,"collision-seal.txt"),$"{saved.Length} earlier world colliders unchanged. Removed only Q09 terminal placeholder. All three template sources reuse actual earlier rooms.\n");
          EditorSceneManager.MarkSceneDirty(s);Need(EditorSceneManager.SaveScene(s),"isolated scene save");
          AssetDatabase.SaveAssets();
          EditorApplication.Exit(0);
       }catch(Exception e){File.WriteAllText(Path.Combine(qa,"prepare-failure.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(72);}
    }
}
