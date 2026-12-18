using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ModelCityCargoBuild
{
    static string Base=>"Assets/ModelCityQ09";
    static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
    static Transform G(string n,Transform p=null,Vector3 at=default){
        var t=new GameObject(n).transform;if(p)t.SetParent(p,false);t.localPosition=at;return t;
    }
    static Transform B(string n,Transform parent,Vector3 p,Vector3 s,Material m,bool solid=true)
    {
        var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=n;g.transform.SetParent(parent,false);g.transform.localPosition=p;g.transform.localScale=s;
        g.GetComponent<Renderer>().sharedMaterial=m;
        if(!solid)UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>());
        return g.transform;
    }
    static Material M(string n,string hex,float sh)
    {
        var path=Base+"/"+n+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!m){m=new Material(Shader.Find("Standard"));AssetDatabase.CreateAsset(m,path);}
        ColorUtility.TryParseHtmlString("#"+hex,out var c);m.color=c;m.SetFloat("_Glossiness",sh);EditorUtility.SetDirty(m);return m;
    }
    static int stencilIndex;
    static void T(string n,Transform t,Vector3 p,float scale,float yaw)
    {
        var g=G("Painted physical stencil / "+n,t,p);g.localRotation=Quaternion.Euler(0,yaw,0);
        ModelCityCargoStencil.Put(n,g,scale,++stencilIndex,M("Q09 pale stencil paint","e4cba2",.14f));
    }
    static void Need(bool b,string s){if(!b)throw new Exception(s);}
    static string Seal(Collider c)=>FormattableString.Invariant(
        $"{c.name}|{c.GetType().Name}|{c.enabled}|{c.bounds.center:F5}|{c.bounds.size:F5}|{c.transform.rotation:F6}");
    public static void Prepare(){
        string qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
        try{
            var scene=EditorSceneManager.OpenScene("Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
            var l=scene.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<ModelCityQ056>(true)).Single();
            var old=GameObject.Find("End of Q08, no playable cargo hatch");
            Need(l.desk&&!l.cargo&&old&&old.GetComponents<Collider>().Length==1,"Use the clean shipped v33 source.");
            var solids=scene.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<Collider>(true))
                            .Where(c=>c.gameObject!=old&&!(c is CharacterController)).ToArray();
            Physics.SyncTransforms();var before=solids.Select(Seal).ToArray();
            UnityEngine.Object.DestroyImmediate(old);
            // Original TextMesh shader draws over walls. Leave their previous rooms unchanged;
            // hide the inherited label layer only while the shared camera is inside Q09.
            foreach(var tag in scene.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<TextMesh>(true)))
                tag.gameObject.layer=30;
            stencilIndex=0;
            var root=G("Q09 / scale lock, one R09 item and the matching static interior");
            var q=root.gameObject.AddComponent<ModelCityCargo>();l.cargo=q;q.link=l;
            var plank=M("Q09 layered oak","9e7b53",.23f);
            var pale=M("Q09 built paper plaster","d7c9ad",.18f);
            var carbon=M("Q09 inked housing","3f4b50",.18f);
            var red=M("Q09 index vermilion","a24d3c",.23f);
            var gold=M("Q09 fine brass","c49a52",.31f);
            var blue=M("Q09 matching blue gray recess","426365",.24f);
            var clear=AssetDatabase.LoadAssetAtPath<Material>("Assets/ModelCityQ05/Mat_AcrylicInSection.mat");
            Need(clear,"inherit the actual translucent sample material");

            var a=G("L0 source annex / matching furniture at the player's real scale",root);
            var b=G("L1 close receiving shelf with continuous corridor",root);
            var c=G("L2 fixed R09 interior with aligned triangular index",root);
            B("L1 floor exactly meets the Q08 room cap plane",b,V(143.14f,6.16f,63.85f),V(12.07f,.38f,4.42f),plank);
            B("L1 north model wall",b,V(143.13f,7.59f,66.12f),V(12.05f,2.48f,.25f),pale);
            B("L1 rear separation left",b,V(138.39f,7.59f,61.55f),V(2.46f,2.48f,.28f),carbon);
            B("L1 rear opaque strip outside glass and frame",b,V(146.75f,7.59f,61.55f),V(4.87f,2.48f,.28f),carbon);
            B("L1 end cap viewed through the prepared room threshold",b,V(149.24f,7.60f,63.82f),V(.18f,2.50f,4.37f),blue);
            B("L0 continuous source deck",a,V(142.44f,6.15f,58.98f),V(8.49f,.40f,4.42f),plank);
            B("L0 back wall with borrowed daylight",a,V(142.40f,7.57f,56.70f),V(8.51f,2.44f,.16f),pale);
            foreach(float x in new[]{138.14f,146.72f})
                B("Source annex side wall keeps doorway path defined",a,V(x,7.57f,58.92f),V(.18f,2.44f,4.45f),pale);
            B("L0 service passage face at same axis",a,V(140.7f,7.53f,61.45f),V(1.91f,2.36f,.23f),red);
            foreach(float x in new[]{139.68f,141.72f})
                B("Matched service-frame posts visible on both faces",root,V(x,7.52f,61.48f),V(.16f,2.34f,.58f),blue);
            B("Service-frame headers",root,V(140.7f,8.78f,61.48f),V(2.17f,.25f,.58f),blue);
            B("Separator window lower apron solid",root,V(143.01f,6.80f,61.41f),V(2.75f,.90f,.24f),plank);
            B("Separator window upper crossbar",root,V(143.01f,8.35f,61.41f),V(2.75f,.74f,.24f),plank);
            foreach(float x in new[]{141.78f,144.24f})
                B("Fixed vertical separator mullion",root,V(x,7.58f,61.41f),V(.16f,.92f,.22f),carbon);
            B("See real train through the mid-layer guide",root,V(143.01f,7.59f,61.41f),V(2.33f,.78f,.04f),clear,false);
            T("SOURCE    L0",root,V(140.69f,8.47f,61.315f),.044f,0);
            T("WORKBENCH",root,V(140.69f,8.47f,61.605f),.043f,180);
            q.l0Door=G("L0 door feet",root,V(140.7f,6.35f,60.53f));
            q.l1Door=G("L1 door feet",root,V(140.7f,6.35f,62.48f));

            B("Direct aperture gauge nominal 0.90 m",b,V(138.99f,6.80f,65.45f),V(1.00f,.90f,.75f),blue);
            B("Gauge actual comparison sign",b,V(138.99f,7.49f,65.41f),V(1.5f,.45f,.10f),carbon,false);
            T("30 m > 0.90 m",b,V(138.99f,7.49f,65.35f),.036f,0);
            q.scaleStick=G("Physical stuck gauge arm",b,V(138.99f,7.23f,65.0f));
            B("Reject arm",q.scaleStick,V(.17f,.06f,0),V(.37f,.066f,.083f),red,false);
            q.checkFoot=G("Gauge interaction stand",b,V(138.99f,6.35f,64.22f));
            B("Workshop source plinth",a,V(143,6.72f,59.25f),V(1.43f,.74f,.87f),plank);
            B("R09 full-size source catch tray",a,V(143,7.125f,59.2f),V(.73f,.067f,.76f),blue,false);
            T("R09  /  0.60 m",a,V(143,6.94f,58.79f),.035f,0);
            q.sourceFoot=G("Source feed interaction",a,V(143,6.35f,58.06f));
            q.compareLever=G("Feed reversal latch",a,V(143.77f,7.11f,58.94f));
            B("Latch handle",q.compareLever,V(.09f,.10f,0),V(.25f,.071f,.11f),gold,false);
            foreach(float x in new[]{142.90f,143.10f})
                B("Two uninterrupted guide rails cross the physical partition",root,V(x,7.553f,61.42f),V(.037f,.043f,3.23f),gold,false);
            B("Sealed clear top above the reduced-size run",root,V(143,7.707f,61.42f),V(.36f,.037f,3.26f),clear,false);
            foreach(float z in new[]{59.92f,60.69f,61.40f,62.14f,62.91f}){
                B("Carrier reference station stamped under the fine rail",root,V(143,7.525f,z),V(.31f,.038f,.096f),carbon,false);
                B("Sealed lock outer sight marks",root,V(143.23f,7.64f,z),V(.027f,.12f,.062f),red,false);
            }
            B("Stamp plate fastened to the guide",root,V(143,7.83f,59.847f),V(1.61f,.21f,.049f),carbon,false);
            T("1 : 50 / 12 MM",root,V(143,7.84f,59.811f),.043f,0);
            q.bearing=G("Noncollectable transport carriage points at the actual tiny shell",root,V(143,7.60f,59.9f));
            B("Rail carrier base",q.bearing,V(0,0,0),V(.182f,.064f,.139f),gold,false);
            foreach(float x in new[]{-.061f,.061f})
                B("Carrier marks leave the real 12 mm roof between them",q.bearing,V(x,.051f,0),V(.024f,.076f,.094f),red,false);

            B("L1 receiving housing",b,V(143,6.72f,65.19f),V(1.44f,.74f,.89f),plank);
            B("L1 supporting tray at exactly the same active width",b,V(143,7.135f,65.06f),V(.76f,.062f,.74f),blue,false);
            T("R09 / RECEIVER",b,V(143,7.036f,64.73f),.034f,0);
            q.receiveFoot=G("Receiver foot",b,V(143,6.35f,63.72f));
            B("R09 recess plinth",b,V(145.62f,6.72f,65.16f),V(1.49f,.74f,.98f),plank);
            foreach(float x in new[]{145.105f,146.135f})
                B("Matching recess shoulder; the gap is 0.90 m",b,V(x,7.58f,65.04f),V(.13f,.77f,.68f),blue,false);
            B("Recess floor",b,V(145.62f,7.125f,65.04f),V(.9f,.072f,.70f),carbon,false);
            B("Off-center red receiver key matches the carried side",b,V(146.03f,7.53f,64.68f),V(.073f,.17f,.083f),red,false);
            T("R09  /  0.90 m",b,V(145.62f,7.026f,64.65f),.035f,0);
            q.mountFoot=G("Keyed recess interaction",b,V(145.58f,6.35f,63.73f));

            q.shell=G("R09 — the only transportable shell instance",root,V(143,7.33f,59.20f));
            B("Same paper specimen base, at nominal width = 1 model unit",q.shell,V(0,-.30f,0),V(1,.16f,.92f),pale,false);
            foreach(float x in new[]{-.44f,.44f})
                B("One actual shell side",q.shell,V(x,.03f,.04f),V(.12f,.68f,.86f),blue,false);
            B("Cut lintel leaves the specimen open at the front",q.shell,V(0,.36f,.04f),V(1,.12f,.86f),pale,false);
            B("Shared off-centre red bearer / preserved in L2",q.shell,V(.34f,.09f,-.408f),V(.096f,.34f,.07f),red,false);
            T("R09",q.shell,V(-.10f,.34f,-.397f),.056f,0);

            // Two real matching entrance frames; no visual asset here can be taken a second time.
            foreach(float z in new[]{62.80f,64.67f})
                B("L1 R09 frame jamb",b,V(148.02f,7.53f,z),V(.31f,2.36f,.185f),blue);
            B("L1 shell opening lintel",b,V(148.02f,8.71f,63.73f),V(.31f,.24f,2.04f),pale);
            B("L1 R09 matching index",b,V(147.84f,7.51f,64.62f),V(.052f,.45f,.088f),red,false);
            B("Closed frame left structural cheek / no side bypass",b,V(148.025f,7.60f,62.15f),V(.31f,2.50f,1.14f),pale);
            B("Closed frame right structural cheek / no side bypass",b,V(148.025f,7.60f,65.411f),V(.31f,2.50f,1.40f),pale);
            q.frontShutter=B("R09 actual locked face",b,V(148.01f,7.53f,63.73f),V(.155f,2.36f,1.68f),carbon);
            T("R09",b,V(147.825f,8.715f,63.73f),.067f,90);
            q.surfaceFoot=G("Use R09 surface doorway",b,V(147.40f,6.35f,63.73f));

            B("L2 continuous fixed floor (not part of the scaled cargo object)",c,V(155.97f,6.16f,59.56f),V(8.18f,.38f,3.42f),plank);
            B("L2 matching left side",c,V(155.94f,7.62f,57.80f),V(8.14f,2.54f,.23f),blue);
            B("L2 matching right side",c,V(155.94f,7.62f,61.32f),V(8.14f,2.54f,.23f),blue);
            B("L2 fixed right ceiling lip",c,V(155.8f,8.90f,60.93f),V(7.90f,.21f,.79f),pale);
            B("L2 matching back face behind the entry arch",c,V(151.82f,7.61f,59.56f),V(.17f,2.52f,3.55f),carbon);
            foreach(float z in new[]{58.62f,60.49f})
                B("L2 replica of the entrance jamb",c,V(152.13f,7.53f,z),V(.31f,2.36f,.185f),blue);
            B("L2 matching lintel",c,V(152.13f,8.71f,59.55f),V(.31f,.24f,2.04f),pale);
            B("Identical off-centre red index on the L2 frame",c,V(152.30f,7.51f,60.44f),V(.052f,.45f,.088f),red,false);
            T("R09",c,V(152.31f,8.715f,59.55f),.067f,-90);
            q.insideDoor=G("Reverse same R09 doorway",c,V(152.63f,6.35f,59.55f));
            B("Short return panel beyond the R09 after-section",c,V(158.21f,7.54f,58.025f),V(1.50f,2.37f,.16f),red);
            T("NORTH RETURN",c,V(158.21f,8.30f,58.118f),.042f,180);
            q.shortDoor=G("Return to North after actual room traversal",c,V(158.16f,6.35f,58.71f));
            q.gateCap=B("Small after-section gate opens only after entering far end",c,V(158.98f,7.51f,59.65f),V(.14f,2.32f,2.47f),pale);
            B("Q10 placeholder behind real R09 traversal, not a playable puzzle",c,V(160.10f,7.62f,59.56f),V(.18f,2.54f,3.55f),carbon);
            q.Restore(new ModelCityCargo.Record());
            Physics.SyncTransforms();
            Need(solids.Select(Seal).SequenceEqual(before),"Inherited collision unexpectedly moved outside the old Q08 cap.");
            File.WriteAllText(Path.Combine(qa,"collision-seal.txt"),$"{solids.Length} world colliders unchanged. Only the terminal blocker behind the completed Q08 folded room was removed; the fold, earlier gates and route remained unchanged.\n");
            EditorSceneManager.MarkSceneDirty(scene);Need(EditorSceneManager.SaveScene(scene),"isolated Q09 saved");
            AssetDatabase.SaveAssets();EditorApplication.Exit(0);
        }catch(Exception e){File.WriteAllText(Path.Combine(qa,"prepare-failure.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(72);}
    }
}
