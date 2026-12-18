using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static partial class ModelCityHeroArt {
    // One reveal, two scales: the worktop's scribed edge becomes the hollow below the original pencil.
    // A thin 1:1 chip showing its cross section becomes a real nested drawer at 1:50.
    public static void CanyonHero(ModelCityP0 p,string output) {
       if(!bevel)bevel=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"/MC_Author_Chamfer.asset");
       if(!bevel)throw new Exception("Existing cut-edge mesh missing.");
       Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);
       var day=M("MC_P0S_Quartered_Drawer_Oak","a28363","6d523d",1,.54f,0,.25f,.63f);
       var inner=M("MC_P0S_Inside_Unfinished_Drawer","71665b","393935",1,.49f,0,.20f,.46f);
       var charcoal=M("MC_P0S_Shadow_Under_Desk","494a46","313638",2,.39f,0,.19f,.8f);
       var unback=M("MC_P0S_Drawer_PaperStack","b8ad93","8d816e",2,.41f,0,.19f,.51f);
       var navy=M("MC_P0S_Workshop_Registration_Blue","3e646b","2b454c",2,.34f,0,.25f,.64f);
       var warm=M("MC_P0S_Worn_Brass_Handle","ad8b5e","796043",5,.45f,.22f,.29f,.7f);
       var cream=M("MC_P0S_Raw_Endgrain","d2b48e","a08864",2,.52f,0,.23f,.7f);
       Collider[] Original(Transform a,Transform b)=>new[]{a,b}.SelectMany(x=>x.GetComponentsInChildren<Collider>(true)).ToArray();
       string Seal(Collider c)=>FormattableString.Invariant($"{c.GetType().Name}|{c.name}|{c.enabled}|{c.isTrigger}|{c.gameObject.activeInHierarchy}|{c.transform.position:F5}|{c.transform.rotation:F5}|{c.transform.lossyScale:F5}|{c.bounds.center:F5}|{c.bounds.size:F5}");
       Physics.SyncTransforms();
       var all=Original(p.studio,p.city);var baseline=all.Select(Seal).ToArray();
       var root=Group("P0S / an open drawer under the section",p.city,9);
       var src=Group("P0S / scribed prototype beside the resting pencil",p.studio,8);
       // Deliberate structure: shifted lower mass on the right only, leaving an oblique passage of daylight.
       // Far wall used to look like one shallow flat face. Mount an ACTUAL cut-away wooden drawer below it.
       // Lowest walking surface (0m) remains untouched at both landing edges.
       GameObject Box(string n,Transform g,float x,float y,float z,float w,float h,float l,Material m,bool edge=true)
         =>V(n,g,P(x,y,z),P(w,h,l),m,edge);
       foreach(int end in new[]{0,1}){
         float x=end==0?74.055f:81.945f;
         Box("Existing worktop laminated nose / "+end,root,x,-.395f,28.56f,.134f,.70f,3.02f,day);
         Box("Bright exposed lip under the existing walking plane / "+end,root,x+(end==0?.05f:-.05f),-.132f,28.63f,.088f,.099f,2.86f,cream);
         Box("Black gap reveals worktop thickness / "+end,root,x+(end==0?.03f:-.03f),-.897f,28.62f,.099f,.202f,2.91f,charcoal);
         Box("Pier projects under original fascia not into path / "+end,root,x+(end==0?-.58f:.58f),-2.81f,27.69f,1.07f,3.82f,.89f,inner);
       }
       // One deep, visibly open section interrupting the far face. Its upper cut stays below cloth top.
       // The first take had an overlong, sunlit paper part that resembled a second route; remove it.
       // With a short asymmetrical drawer only the two true brass pencil seats connect the two sides.
       Box("Dark far desk opening exposes the hollow",root,81.619f,-2.767f,28.65f,.283f,3.655f,4.494f,charcoal,false);
       Box("Strong thick bottom closes the drawer shadow",root,81.389f,-4.57f,28.65f,.994f,.277f,4.653f,day);
       Box("Plywood header just below far floor level",root,81.731f,-.688f,28.65f,.359f,.37f,4.653f,day);
       Box("Sun catches one raw underside",root,81.526f,-.699f,28.64f,.036f,.081f,4.29f,cream);
       foreach(float z in new[]{26.36f,30.94f})
          Box("Thick unpainted reveal at end of open bay",root,81.506f,-2.64f,z,.432f,3.74f,.193f,day);
       Box("Uncut mass intentionally below the original bridge foot",root,81.283f,-3.10f,30.91f,.98f,2.69f,.155f,inner);
       // A drawer pulled a little away from its frame, leaving an honest dark pocket above it.
       Box("Open drawer bottom, a recessed volume not a plank",root,80.629f,-3.316f,28.58f,2.285f,.171f,3.547f,inner);
       Box("Heavy hand-made drawer front",root,79.499f,-2.963f,28.58f,.225f,.769f,3.61f,day);
       Box("Light-catching drawer front rebate",root,79.374f,-2.607f,28.58f,.056f,.082f,3.46f,cream);
       foreach(float z in new[]{26.834f,30.326f})
          Box("Inner open drawer side",root,80.647f,-3.022f,z,2.142f,.54f,.126f,day);
       Box("Stored set of drawing boards sits on the bottom",root,80.973f,-3.138f,28.83f,1.28f,.220f,2.25f,unback);
       var blue=Box("Only the corner of a blue backing sheet shows",root,80.887f,-3.004f,28.61f,1.334f,.038f,2.33f,navy);
       blue.transform.rotation=Quaternion.Euler(0,11,0);
       foreach(float z in new[]{28.270f,28.870f})
          Rod("Old curved pull foot bites into the drawer",root,P(79.364f,-2.973f,z),P(79.145f,-2.973f,z),.092f,warm);
       Rod("Broad drawer pull ends before the real canyon",root,P(79.145f,-2.973f,28.270f),P(79.145f,-2.973f,28.870f),.094f,warm);
       // Matched workbench object, 1:50 scale; quietly sits to left of pencil, no objective marker.
       const float x0=-35.52f,z0=2.388f,top=1.026f;
       Box("Small released drawer section on the cut mat",src,x0,top+.011f,z0,.124f,.020f,.049f,day);
       Box("Visible blue paper inside framing, same proportions",src,x0+.011f,top+.022f,z0,.054f,.004f,.029f,navy);
       foreach(float z in new[]{z0-.0235f,z0+.0235f})
          Box("Small drawer side outline",src,x0+.005f,top+.023f,z,.121f,.021f,.004f,day);
       Rod("Small broad brass pull shows the same pair spacing",src,P(x0-.059f,top+.017f,z0-.006f),P(x0-.059f,top+.017f,z0+.006f),.0024f,warm);
       // Keep BOTH walkable end impressions and all original navigation and puzzle parts byte-preserved.
       Physics.SyncTransforms();
       if(!baseline.SequenceEqual(all.Select(Seal))||Original(p.studio,p.city).Length!=all.Length
          ||root.GetComponentsInChildren<Collider>(true).Length!=0||src.GetComponentsInChildren<Collider>(true).Length!=0)
          throw new Exception("Hero geometry changed a reachable collider");
       File.WriteAllText(output,$"PASS: {all.Length} collider transforms, rotations, sizes, positions, active flags and bounds were unchanged. New drawer/bench shapes do not provide support.\n");
       AssetDatabase.SaveAssets();
    }
}

public static class ModelCityCanyonHeroBuild {
   const string PathWorld="Assets/ModelCityP0/ModelCity_P0.unity";
   public static void Prove() {
      var d=Directory.GetParent(Application.dataPath).FullName;var q=Path.Combine(d,"qa");
      try{
       var scene=EditorSceneManager.OpenScene(PathWorld);
       var p=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<ModelCityP0>(true)).Single();
       ModelCityHeroArt.CanyonHero(p,Path.Combine(q,"collisions.txt"));
       EditorSceneManager.MarkSceneDirty(scene);
       if(!EditorSceneManager.SaveScene(scene))throw new Exception("save candidate");
       ModelCityP0ContinuityProof.Review(p,d);
       File.WriteAllText(Path.Combine(q,"p0s-done.txt"),"P0S_HERO_PASS");
       Debug.Log("P0S_HERO_PASS");EditorApplication.Exit(0);
      }catch(Exception e){File.WriteAllText(Path.Combine(q,"p0s-done.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(77);}
   }
}
