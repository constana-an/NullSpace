using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ModelCityNorthBuild
{
    static string Base=>"Assets/ModelCityQ07";
    static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
    static Transform Root(string n,Transform p=null,float x=0,float y=0,float z=0)
    {
        var t=new GameObject(n).transform;if(p)t.SetParent(p,false);t.localPosition=V(x,y,z);return t;
    }
    static Material M(string n,string h,float sheen)
    {
        var f=Base+"/"+n+".mat";
        var m=AssetDatabase.LoadAssetAtPath<Material>(f);
        if(!m){m=new Material(Shader.Find("Standard"));AssetDatabase.CreateAsset(m,f);}
        ColorUtility.TryParseHtmlString("#"+h,out var c);m.color=c;m.SetFloat("_Glossiness",sheen);EditorUtility.SetDirty(m);return m;
    }
    static Transform Box(string n,Transform p,Vector3 at,Vector3 s,Material m,bool solid=true)
    {
        var o=GameObject.CreatePrimitive(PrimitiveType.Cube);o.name=n;o.transform.SetParent(p,false);o.transform.localPosition=at;
        o.transform.localScale=s;o.GetComponent<Renderer>().sharedMaterial=m;
        if(!solid)UnityEngine.Object.DestroyImmediate(o.GetComponent<Collider>());
        return o.transform;
    }
    static void Text(string text,Transform p,Vector3 at,float s,float yaw)
    {
        var g=Root(text,p,at.x,at.y,at.z);g.localRotation=Quaternion.Euler(0,yaw,0);
        var a=g.gameObject.AddComponent<TextMesh>();a.text=text;a.anchor=TextAnchor.MiddleCenter;a.alignment=TextAlignment.Center;
        a.characterSize=s;a.fontSize=64;a.color=new Color(.90f,.86f,.72f);
    }
    static string Seal(Collider c)=>FormattableString.Invariant(
        $"{c.name}|{c.GetType().Name}|{c.enabled}|{c.isTrigger}|{c.bounds.center:F5}|{c.bounds.size:F5}|{c.transform.rotation:F6}");
    static void Need(bool ok,string msg){if(!ok)throw new Exception(msg);}
    static Transform Door(Transform p,Vector3 where,Material red,Material gold)
    {
        var f=Root("G12 / matching recessed hinge frame",p,where.x,where.y,where.z);
        foreach(float x in new[]{-.89f,.89f})
           Box("Oxide upright",f,V(x,1.22f,0),V(.19f,2.44f,.39f),red);
        Box("Oxide lintel",f,V(0,2.48f,0),V(1.97f,.24f,.39f),red);
        Box("Same five-to-one offset brass keeper",f,V(.63f,2.51f,-.214f),V(.25f,.064f,.051f),gold,false);
        return f;
    }

    public static void Prepare()
    {
        string r=Directory.GetParent(Application.dataPath).FullName;string qa=Path.Combine(r,"qa");
        Directory.CreateDirectory(qa);
        try
        {
            var scene=EditorSceneManager.OpenScene("Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
            var link=scene.GetRootGameObjects().SelectMany(t=>t.GetComponentsInChildren<ModelCityQ056>(true)).Single();
            Need(!link.northGallery,"Only generate from a fresh copy of v31.");
            var cap=GameObject.Find("Solid end closure at rear of the isolate");
            Need(cap&&cap.GetComponents<Collider>().Length==1,"find the original Q06 prototype cap only");
            var kept=scene.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Collider>(true))
                         .Where(c=>c.gameObject!=cap&&!(c is CharacterController)).ToArray();
            Physics.SyncTransforms();var before=kept.Select(Seal).ToArray();
            UnityEngine.Object.DestroyImmediate(cap);

            var n=Root("Q07 / north museum and nested inner gallery");
            var q=n.gameObject.AddComponent<ModelCityNorthGallery>();q.link=link;link.northGallery=q;
            var l=Root("L1 / exterior museum and table",n);
            var i=Root("L2 / offset section through the inner gallery",n);
            var paper=M("N07 Paper plaster","d8c9ab",.17f);var ash=M("N07 Laminated ash","ad8660",.20f);
            var wood=M("N07 Routed wood edge","5d4031",.25f);var cool=M("N07 Ink blue structure","364c55",.20f);
            var red=M("N07 Door vermilion","953f33",.23f);var gold=M("N07 Worn bronze","ad8750",.26f);
            var blue=M("N07 Under-glaze cyan","3b777d",.28f);var slate=M("N07 Cut paper dark","3e4038",.15f);

            Box("L1 walkable slab, 12cm seated against Q06 threshold",l,V(109,4.005f,70.80f),V(7.02f,.39f,12.0f),paper);
            Box("L1 laminated courtyard south reveal",l,V(105.64f,3.575f,69.9f),V(.18f,.47f,10.35f),wood,false);
            Box("L1 west wall",l,V(105.42f,5.63f,70.83f),V(.24f,2.86f,12.05f),paper);
            Box("L1 far wall behind the paired frame",l,V(109,5.63f,76.93f),V(7.3f,2.86f,.29f),cool);
            Box("L1 east real observation sill, looking up to inner hinge",l,V(112.58f,4.64f,70.85f),V(.24f,.88f,12.0f),wood);
            Box("L1 near east end",l,V(112.58f,5.69f,65.74f),V(.24f,2.9f,1.78f),paper);
            Box("L1 long east wall after the aperture",l,V(112.58f,5.56f,73.4f),V(.24f,2.72f,7.21f),paper);
            Box("L1 actual deep observation head",l,V(112.58f,6.89f,68.15f),V(.49f,.41f,3.08f),ash);
            foreach(float z in new[]{66.96f,69.57f})
                Box("Observation cut jamb in the near wall",l,V(112.58f,5.73f,z),V(.48f,2.04f,.12f),ash);
            var outer=Door(l,V(109,4.2f,76.07f),red,gold);
            Text("G12",outer,V(0,2.487f,-.206f),.046f,0);
            q.outerDoor=Root("L1 interaction feet",l,109,4.2f,75.38f);
            var table=Root("Rebuilt workshop table / laminated top, four simple legs",l,110.85f,4.2f,71.56f);
            foreach(float x in new[]{-.90f,.90f})foreach(float z in new[]{-.55f,.55f})
                Box("Tab leg",table,V(x,.43f,z),V(.12f,.86f,.12f),wood);
            Box("Solid table top",table,V(0,.91f,0),V(2.31f,.11f,1.53f),ash);
            Box("Section model lower wall",table,V(0,1.04f,.11f),V(2.13f,.17f,1.02f),paper,false);
            foreach(float x in new[]{-.68f,0f,.68f}){
                Box("Three real wood notches",table,V(x,1.153f,.37f),V(.24f,.10f,.15f),gold,false);
                Box("Three rear seats",table,V(x,1.153f,-.19f),V(.24f,.10f,.15f),gold,false);
            }
            q.scaleBeam=Root("Same-index table beam",table,0,1.20f,.09f);
            Box("Mini blue beam",q.scaleBeam,V(0,0,0),V(.25f,.16f,.80f),blue,false);
            q.witness=Root("Companion clamp beside the same numbered rail",table,-.87f,1.31f,.37f);
            Box("Visible clamp witness",q.witness,V(.09f,0,0),V(.23f,.071f,.14f),gold,false);
            q.modelFoot=Root("Model rail interaction feet",l,109.35f,4.2f,71.56f);
            foreach(var z in new[]{69.90f,73.06f}){
                Box("Plain setback plinth makes a readable table recess",l,V(111.78f,4.47f,z),V(1.04f,.54f,.41f),slate);
            }

            Box("Inner entry deck",i,V(124,8.20f,67.55f),V(2.50f,.40f,5.00f),paper);       // 65.05 to 70.05
            Box("Inner far deck",i,V(124,8.20f,78.37f),V(3.25f,.40f,6.87f),paper);       // 74.935 to 81.805
            Box("Visible below-grade catch basin / do not walk it",i,V(124,6.79f,72.49f),V(5.32f,.2f,6.35f),slate,false);
            Box("Blocking rear wall behind L2 reference doorway",i,V(124,9.74f,65.01f),V(2.54f,2.69f,.19f),cool);
            var inner=Door(i,V(124,8.4f,65.56f),red,gold);
            Text("G12",inner,V(0,2.487f,.207f),.046f,180);
            q.innerDoor=Root("L2 interaction feet",i,124,8.4f,66.10f);

            foreach(var bounds in new[]{(a:65.04f,b:70.02f,w:1.24f),(a:74.92f,b:81.82f,w:1.625f)}){
                foreach(float k in new[]{-1f,1f}){
                    var x=124+k*bounds.w;float z=(bounds.a+bounds.b)*.5f,len=bounds.b-bounds.a;
                    Box("True low railing around the floor",i,V(x,8.82f,z),V(.093f,.84f,len),cool);
                    Box("Layered window sill",i,V(x,9.265f,z),V(.181f,.059f,len),wood,false);
                    foreach(float at in new[]{bounds.a+.1f,bounds.b-.1f})
                        Box("High opening end columns",i,V(x,10.14f,at),V(.217f,2.61f,.229f),paper);
                }
            }
            Box("Open roof header keeps the high west window readable",i,V(124,11.14f,78.35f),V(3.7f,.22f,6.88f),ash);
            Box("Thin east cut returns toward the frame",i,V(125.64f,9.98f,77.24f),V(.144f,1.33f,4.60f),paper);
            Box("West window physical transom shows parallax",i,V(122.41f,10.85f,77.72f),V(.28f,.18f,5.2f),ash);
            Box("Back display below later Q10 door-frame sample",i,V(123.05f,8.86f,80.2f),V(.93f,.92f,1.41f),wood);
            var sample=Root("Q10 reserve only / doorway sample",i,123.05f,9.32f,80.20f);
            Box("Display post A",sample,V(-.26f,.35f,0),V(.07f,.7f,.12f),red,false);
            Box("Display post B",sample,V(.26f,.35f,0),V(.07f,.7f,.12f),red,false);
            Box("Display header",sample,V(0,.71f,0),V(.59f,.09f,.12f),red,false);

            q.latchFoot=Root("Release reachable from original L2 bank",i,123.52f,8.4f,68.48f);
            var jaw=Root("Real inner clamp visible through exterior observation slit",i,122.60f,8.81f,68.4f);
            Box("Bracket connects to the near bank",i,V(122.69f,8.56f,68.40f),V(.69f,.24f,.46f),wood,false);
            q.clamp=jaw;
            Box("Visible moved jaw",jaw,V(.05f,.23f,0),V(.17f,.53f,.225f),gold,false);
            Box("Latch trunnion",jaw,V(.04f,0,0),V(.23f,.18f,.42f),cool,false);

            foreach(var z in new[]{70.06f,74.94f}){
                var deck=Root("Full scale labelled bridge seat",i,124,8.4f,z);
                foreach(float x in new[]{-.92f,.92f})
                    Box("Bronze receiving end",deck,V(x,-.075f,0),V(.22f,.15f,.34f),gold,false);
            }
            var bridgeParent=Root("Beam guide pivot / aligned feet datum",i,124,8.4f,72.5f);
            q.upperBeam=Root("A single physical beam in three positions",bridgeParent);
            q.bridge=Box("L2 floor collider exactly follows the visible beam",q.upperBeam,V(0,-.11f,0),V(2.39f,.22f,4.99f),blue).GetComponent<Collider>();
            foreach(float x in new[]{-1.15f,1.15f})
                Box("Walkable member side laminate",q.upperBeam,V(x,-.16f,0),V(.084f,.13f,4.99f),wood,false);
            q.trackGate=Box("Real wrong-detent blocker, not invisible collision",i,V(124,8.94f,70.02f),V(2.47f,1.07f,.13f),cool);
            q.farGate=Box("Opposite cut rail",i,V(124,8.94f,74.96f),V(3.13f,1.07f,.13f),cool);
            q.sideGate=Box("G1S / short red gate opens only after L2 has been traversed",i,V(124.42f,9.56f,80.72f),V(1.57f,2.32f,.17f),red);
            Box("Q08 isolated greybox terminus behind G1S",i,V(124,9.72f,81.85f),V(3.251f,2.64f,.20f),cool);
            Text("G1S",i,V(124.41f,10.95f,80.65f),.052f,0);
            q.Restore(new ModelCityNorthGallery.Record());
            Physics.SyncTransforms();
            Need(kept.Select(Seal).SequenceEqual(before),"An inherited Q05/Q06 collider changed outside the far cap.");
            File.WriteAllText(Path.Combine(qa,"collision-seal.txt"),$"Inherited world collision records unchanged: {kept.Length}. Only Q06 terminal cap removed; left/right jambs, route ramp, shoe bridge and platform unchanged.\n");
            EditorSceneManager.MarkSceneDirty(scene);Need(EditorSceneManager.SaveScene(scene),"save isolated scene");
            AssetDatabase.SaveAssets();
            EditorApplication.Exit(0);
        }
        catch(Exception ex){File.WriteAllText(Path.Combine(qa,"prepare-failure.txt"),ex.ToString());Debug.LogException(ex);EditorApplication.Exit(72);}
    }
}
