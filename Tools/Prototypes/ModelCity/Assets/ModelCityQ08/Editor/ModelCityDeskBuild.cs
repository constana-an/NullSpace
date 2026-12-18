using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ModelCityDeskBuild
{
    static string Folder=>"Assets/ModelCityQ08";
    static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
    static void Need(bool b,string msg){if(!b)throw new Exception(msg);}
    static Transform Root(string n,Transform p=null,Vector3 at=default){
        var o=new GameObject(n).transform;if(p)o.SetParent(p,false);o.localPosition=at;return o;
    }
    static Transform B(string n,Transform p,Vector3 at,Vector3 dims,Material m,bool solid=true){
        var o=GameObject.CreatePrimitive(PrimitiveType.Cube);o.name=n;o.transform.SetParent(p,false);
        o.transform.localPosition=at;o.transform.localScale=dims;
        o.GetComponent<Renderer>().sharedMaterial=m;if(!solid)UnityEngine.Object.DestroyImmediate(o.GetComponent<Collider>());
        return o.transform;
    }
    static Material M(string n,string hex,float s){
        var f=Folder+"/"+n+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(f);
        if(!m){m=new Material(Shader.Find("Standard"));AssetDatabase.CreateAsset(m,f);}
        ColorUtility.TryParseHtmlString("#"+hex,out var c);m.color=c;m.SetFloat("_Glossiness",s);EditorUtility.SetDirty(m);return m;
    }
    static Transform Ramp(string name,Transform p,Vector3 a,Vector3 b,float width,Material m)
    {
        var g=Root(name,p);var d=b-a;
        g.localRotation=Quaternion.LookRotation(d.normalized,Vector3.up);
        g.localPosition=(a+b)*.5f-g.localRotation*Vector3.up*.10f;
        B("Only the visible inclined solid supports feet",g,Vector3.zero,V(width,.20f,d.magnitude+.075f),m);
        return g;
    }
    static void WallPart(Transform p,float min,float max,float x,float y,float width,float tall,Material m) =>
        B("L1 retained wall outside the specified G1S aperture",p,V(x,y,(max+min)*.5f),V(width,tall,max-min),m);
    static string Seal(Collider c)=>FormattableString.Invariant(
        $"{c.name}|{c.GetType().Name}|{c.enabled}|{c.bounds.center:F5}|{c.bounds.size:F5}|{c.transform.rotation:F6}");

    public static void Prepare()
    {
        string q=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");
        Directory.CreateDirectory(q);
        try {
            var s=EditorSceneManager.OpenScene("Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
            var link=s.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<ModelCityQ056>(true)).Single();
            var north=link.northGallery;
            Need(north&&!link.desk,"start from the shipped Q07 scene");
            var cheek=GameObject.Find("L1 long east wall after the aperture");
            var sill=GameObject.Find("L1 east real observation sill, looking up to inner hinge");
            Need(cheek&&sill&&north.sideGate,"locate only the two previous North wall pieces and the provisional internal shutter");
            var before=s.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<Collider>(true))
                 .Where(c=>c.gameObject!=cheek&&c.gameObject!=sill&&!(c is CharacterController)).ToArray();
            Physics.SyncTransforms();var proof=before.Select(Seal).ToArray();
            var outerMat=cheek.GetComponent<Renderer>().sharedMaterial;var sillMat=sill.GetComponent<Renderer>().sharedMaterial;
            UnityEngine.Object.DestroyImmediate(cheek);UnityEngine.Object.DestroyImmediate(sill);
            var stage=Root("Q08 / directly walkable L1 tabletop, not a level load");
            var d=stage.gameObject.AddComponent<ModelCityDesk>();link.desk=d;d.link=link;
            WallPart(stage,69.795f,72.81f,112.58f,5.56f,.24f,2.72f,outerMat);
            WallPart(stage,74.57f,77.005f,112.58f,5.56f,.24f,2.72f,outerMat);
            WallPart(stage,64.85f,72.81f,112.58f,4.64f,.24f,.88f,sillMat);
            WallPart(stage,74.57f,76.85f,112.58f,4.64f,.24f,.88f,sillMat);
            var lbl=north.GetComponentsInChildren<TextMesh>(true).FirstOrDefault(x=>x.text=="G1S");
            if(lbl){lbl.text="EAST WINDOW";lbl.characterSize*=.72f;}
            var ply=M("Q08 thick laminated drawing board","a28868",.21f);
            var umber=M("Q08 drawing board cut edge","6b503c",.20f);
            var matte=M("Q08 white tan drafted card","eadfc7",.24f);
            var ruler=M("Q08 print tape brass yellow","c29a4d",.21f);
            var pink=M("Q08 dry registration oxblood","9e4134",.21f);
            var green=M("Q08 worn blue green folder","446b64",.25f);
            var ink=M("Q08 blue charcoal ink","42525a",.15f);
            foreach(float z in new[]{72.725f,74.65f})
                B("L1 G1S red jamb",stage,V(112.59f,5.41f,z),V(.32f,2.42f,.17f),pink);
            B("L1 G1S red head",stage,V(112.59f,6.67f,73.69f),V(.39f,.25f,2.10f),pink);
            d.sideDoor=B("Actual locked L1 side gate cleared by Q07 crossing",stage,V(112.59f,5.34f,73.69f),V(.18f,2.30f,1.766f),pink);
            B("Door sill continues into the board low route",stage,V(113.74f,4.01f,73.69f),V(2.62f,.38f,1.71f),ply);
            // Legibility: thick cut surfaces and slight drops, not invisible floor or false narrow balance routes.
            var tape=Ramp("Tape measure / controlled walkable ramp",stage,V(115.0f,4.2f,73.69f),V(121.37f,5.40f,73.69f),1.80f,ruler);
            float length=(V(121.37f,5.40f,73.69f)-V(115f,4.2f,73.69f)).magnitude;
            for(int j=0;j<13;j++){
                float z=(j-6)*.48f;
                float width=j%2==0?.40f:.21f;
                B("Graduation cut into the old tape edge",tape,V(-.876f+width*.50f,.103f,z),V(width,.006f,.034f),ink,false);
            }
            foreach(float x in new[]{-.91f,.91f})
                B("Raised edge of the tape",tape,V(x,.201f,0),V(.057f,.193f,length),umber,true);
            B("Old tape housing seen from the lower board",stage,V(114.72f,3.58f,75.22f),V(2.63f,1.84f,2.21f),ruler,false);
            B("Wear patch on the tape housing grip",stage,V(114.71f,4.51f,75.29f),V(1.87f,.040f,1.32f),ink,false);
            B("Turn on the low spool landing",stage,V(122.33f,5.20f,73.37f),V(1.99f,.40f,2.63f),ply);
            var binder=Ramp("File folder / signed lower-to-upper ridge",stage,V(122.37f,5.4f,72.1f),V(122.37f,6.35f,64.81f),1.84f,green);
            B("Folder hinge spine acts as a true low curb",binder,V(-.91f,.23f,0),V(.086f,.25f,7.38f),ink);
            B("Folder label slot",binder,V(.22f,.104f,-1.3f),V(.88f,.010f,.56f),matte,false);
            foreach(float x in new[]{121.7f,121.86f,122.22f})
                B("File paper layers below the usable strip",stage,V(x,5.34f,68.55f),V(.082f,.40f,4.86f),matte,false);
            // This landing sits south of the existing inner gallery's footprint. The player can stand without a ceiling collision.
            var drawing=Root("Q08 room at full standing clearance below and south of L2",stage,V(0,0,-1.57f));
            B("Plotter apron / turn toward the registration mark",drawing,V(124.59f,6.16f,65.29f),V(6.20f,.38f,2.82f),ply);
            B("Plotter long feeder behind the red registration bar",drawing,V(125.85f,6.75f,63.95f),V(2.28f,.80f,.52f),ink);
            B("Plotter gold pinch roller",drawing,V(125.78f,7.18f,64.12f),V(1.72f,.09f,.17f),ruler,false);
            B("Red triangular stop at the correct physical crease",drawing,V(126.68f,6.516f,64.34f),V(.21f,.324f,.28f),pink,false);
            B("Red register pointer",drawing,V(126.04f,6.388f,65.00f),V(.24f,.063f,.046f),pink,false);
            d.controlFoot=Root("Plotter interact at the red guide",drawing,V(125.88f,6.35f,65.29f));
            var flat=Root("L1 / paper card used as physical matte, not a plane overlay",drawing,V(127.3f,6.321f,65.29f));
            for(int j=0;j<7;j++)B("Traced edge before the page fold",flat,V(.07f,.035f,(j-3)*.252f),V(.30f,.008f,.025f),j%2==0?pink:ink,false);
            var fold=Root("Paper crease and folded room assembly",drawing,V(130.28f,6.35f,65.30f));
            d.paperDeck=Root("Aligned exposed paper floor",fold);
            d.floor=B("New walkable floor is identical to the fully settled drawing plane",d.paperDeck,
                      V(0,-.082f,0),V(5.18f,.164f,2.34f),matte).GetComponent<Collider>();
            d.goodFlap=Root("Red printed line becomes this same tall wall",fold,V(0,-.039f,-1.165f));
            d.wrongFlap=Root("Wrong opposite paper crease does not seat both edges",fold,V(0,-.112f,1.166f));
            B("Correct moving paper section",d.goodFlap,V(0,-.032f,-.90f),V(5.19f,.086f,1.8f),matte,false);
            B("Wrong moving sheet",d.wrongFlap,V(.48f,-.03f,-.74f),V(4.10f,.075f,1.48f),green,false);
            foreach(float z in new[]{.24f,.54f,1.08f,1.59f})
               B("The actual marked line carried by the moving card",d.goodFlap,V(0,.016f,-z),V(4.72f,.009f,z==.54f?.045f:.031f),z==.54f?pink:ink,false);
            foreach(float x in new[]{-1.4f,.24f,1.62f})
               B("Traced window line rises with its sheet",d.goodFlap,V(x,.016f,-.94f),V(.031f,.009f,1.25f),ink,false);
            d.roomWalls=Root("Secondary paper wall rises from the sheet",fold);
            B("Far wall face of the page fold",d.roomWalls,V(1.56f,.69f,1.13f),V(2.01f,1.38f,.135f),matte,false);
            B("Return trim on fold edge",d.roomWalls,V(.67f,.07f,1.1f),V(3.66f,.143f,.078f),umber,false);
            d.catchGate=B("Physical feed bar closes the opening until the fold has seated",drawing,V(127.53f,6.89f,65.29f),V(.12f,1.072f,2.46f),ink);
            B("Fixed room landing / stops short of the fold before alignment",drawing,V(134.99f,6.16f,65.30f),V(4.24f,.38f,2.57f),ply);
            foreach(float z in new[]{64.195f,66.405f})
               B("Same draft at real player scale",drawing,V(135.58f,7.26f,z),V(2.86f,1.82f,.18f),matte,true);
            d.endingGate=B("Reserved Q09 flange opens after the floor is crossed",drawing,V(136.0f,7.49f,65.30f),V(.17f,2.29f,2.02f),pink);
            foreach(float z in new[]{64.27f,66.33f})
               B("Two registration marks identify this exit",drawing,V(136.03f,7.55f,z),V(.28f,2.40f,.13f),pink);
            B("Framed drawing opening naturally retains the original lighting",drawing,V(136.03f,8.76f,65.3f),V(.28f,.22f,2.18f),pink);
            B("End of Q08, no playable cargo hatch",drawing,V(137.12f,7.47f,65.30f),V(.13f,2.30f,2.58f),ink);
            d.Restore(new ModelCityDesk.Record());
            Physics.SyncTransforms();
            Need(before.Select(Seal).SequenceEqual(proof),"an inherited collider changed outside the two scoped G1S wall pieces");
            File.WriteAllText(Path.Combine(q,"collision-seal.txt"),$"{before.Length} inherited world collider records unchanged. Only the two Q07 east-wall elements were split at the L1 G1S aperture. Q07 bridge and L2 operations are unchanged.\n");
            EditorSceneManager.MarkSceneDirty(s);Need(EditorSceneManager.SaveScene(s),"save isolated Q08 scene");
            AssetDatabase.SaveAssets();EditorApplication.Exit(0);
        }catch(Exception e){File.WriteAllText(Path.Combine(q,"prepare-failure.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(72);}
    }
}
