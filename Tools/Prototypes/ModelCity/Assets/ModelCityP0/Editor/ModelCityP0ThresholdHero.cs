using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static partial class ModelCityHeroArt {
   public static void ThresholdHero(ModelCityP0 p,string output){
      if(!bevel)bevel=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"/MC_Author_Chamfer.asset");
      if(!bevel)throw new Exception("The original bevel is unavailable.");
      Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);
      var wood=M("MC_P0U_Old_Cut_Studio_Oak","ac8862","775232",1,.55f,0,.23f,.46f);
      var foot=M("MC_P0U_Workbench_Dark_End","5d4b3d","3e3430",1,.46f,0,.20f,.77f);
      var cream=M("MC_P0U_Broken_Cut_Edge","c6ac86","917353",2,.40f,0,.19f,.56f);
      var iron=M("MC_P0U_Oxidized_Workbench_Fittings","49565a","2e3a43",2,.45f,.24f,.28f,.56f);
      var brass=M("MC_P0U_Seat_Of_Lamp","a8845d","75593d",5,.45f,.19f,.40f,.53f);
      var card=M("MC_P0U_Miniature_Dark_Cut","4b5861","313e48",2,.36f,0,.20f,.62f);
      var linen=M("MC_P0U_Workshop_Folio","d7c6aa","a7987c",2,.40f,0,.17f,.64f);
      var red=M("MC_P0U_Oxide_Working_Model","874c3e","633931",1,.40f,0,.20f,.62f);
      var green=M("MC_P0U_Cutting_Mat","638381","375351",2,.42f,0,.18f,.57f);
      var original=new[]{p.studio,p.city}.SelectMany(r=>r.GetComponentsInChildren<Collider>(true)).ToArray();
      string Seal(Collider a)=>FormattableString.Invariant($"{a.name}|{a.enabled}|{a.isTrigger}|{a.gameObject.activeInHierarchy}|{a.transform.position:F5}|{a.transform.rotation:F5}|{a.transform.lossyScale:F5}|{a.bounds.min:F5}|{a.bounds.max:F5}");
      Physics.SyncTransforms();var checksum=original.Select(Seal).ToArray();
      var work=Group("P0U / close full-scale workbench",p.studio,8);
      var desk=Group("P0U / supported 1:1 lamp and canopy sample",work,8);
      // Not a camera prop. Three actual supporting shapes leave the original central and side paths open.
      GameObject B(string n,Transform g,Vector3 c,Vector3 e,Material m,bool solid=false){
         var r=V(n,g,c,e,m,true);
         if(solid)r.AddComponent<BoxCollider>();
         return r;
      }
      const float X=-37.210f, Z=-2.119f, top=.828f;
      B("The actual reachable edge of the solid working table",desk,P(X,.772f,Z),P(1.285f,.112f,.486f),wood,true);
      B("Raked colour on the true cut, not on the open floor",desk,P(X,.782f,Z-.249f),P(1.253f,.039f,.017f),cream);
      B("Work-worn stretcher ends inside actual supports",desk,P(X,.465f,Z+.116f),P(1.081f,.13f,.103f),foot);
      foreach(float x in new[]{X-.515f,X+.515f}){
         B("Solid end bearer gives workbench real obstruction",desk,P(x,.355f,Z),P(.105f,.71f,.398f),foot,true);
         B("Real wider lower shoe follows the foot",desk,P(x,.118f,Z-.124f),P(.119f,.208f,.151f),iron);
      }
      B("Square oak apron beneath the top",desk,P(X,.676f,Z-.109f),P(1.201f,.120f,.235f),foot);
      B("One drawer front, intentionally closed",desk,P(X+.11f,.680f,Z-.238f),P(.46f,.083f,.021f),wood);
      Rod("Rail pull set into the actual drawer",desk,P(X+.072f,.680f,Z-.254f),P(X+.156f,.680f,Z-.254f),.014f,iron);
      B("Mat contacts the solid top, not a floating card",desk,P(X-.095f,top+.003f,Z-.011f),P(.716f,.006f,.321f),green);
      var plan=B("A single rough layout cut by the small model",desk,P(X-.035f,top+.0067f,Z-.037f),P(.270f,.0042f,.184f),linen);
      plan.transform.rotation=Quaternion.Euler(0,12.5f,0);
      // Sample dimensions correspond to the original 6.72 m × 5.79 m dark opening roof at 1:50.
      var cut=Group("Dark cut 1:50 sample before the actual passage",desk,8);
      const float mx=X-.304f,mz=Z+.036f;
      B("Close physical entrance sample plinth",cut,P(mx,top+.010f,mz),P(.214f,.016f,.154f),cream);
      B("The actual model roof at matching scale",cut,P(mx,top+.066f,mz),P(.1344f,.0088f,.1158f),card);
      foreach(float z in new[]{mz-.053f,mz+.053f})
         B("Small shoulder sample in dark painted card",cut,P(mx,top+.037f,z),P(.1344f,.049f,.010f),card);
      B("A witness red gate on the same sample",cut,P(mx+.046f,top+.044f,mz+.034f),P(.011f,.052f,.008f),red);
      B("Offcut stays flat on paper, not another prompt",desk,P(X-.070f,top+.010f,Z-.069f),P(.112f,.009f,.023f),cream);
      var lamp=p.studio.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="Witness / tabletop lamp at original anchor");
      var large=p.city.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="The same lamp now fills the sky");
      var cap=lamp.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="Same spun brass lamp at workshop scale");
      var lampFoot=lamp.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="L0 weighted lamp foot");
      // Move the same piece (not a duplicate). Scene lamp and macro lamp keep their built 50x scale.
      Vector3 at=P(X+.315f,top+.0105f,Z+.025f);
      lamp.position+=at-lampFoot.position;
      var ratio=large.lossyScale.x/cap.lossyScale.x;
      if(Mathf.Abs(ratio-50)>0.005f||Vector3.Distance(at,lampFoot.position)>.001f)throw new Exception("Lamp scale or mounting position changed.");
      B("Brass coaster actually supports the same body on the new workbench",desk,at-Vector3.up*.011f,P(.264f,.006f,.264f),brass);
      // Light beneath the lamp's visible opal diffuser, restricted to the immediate tabletop pocket.
      var practical=Key("P0U / actual close lamp spill",cap.position+P(0,-.028f,0),P(X-.31f,.80f,Z+.016f),Hex("ffe6c5"),1.24f,2.10f,59f,8,false);
      practical.transform.SetParent(lamp,true);
      Physics.SyncTransforms();
      var added=work.GetComponentsInChildren<Collider>(true);
      if(!checksum.SequenceEqual(original.Select(Seal))||added.Length!=3)
          throw new Exception("Only three freestanding table collider shapes may be added; all old colliders must stay.");
      File.WriteAllText(output,FormattableString.Invariant($"Original colliders intact: {original.Length}; only three new real desk colliders on studio layer; same lamp's physical model ratio {ratio:F3}x.\n"));
      AssetDatabase.SaveAssets();
   }
}

public static class ModelCityThresholdHeroBuild{
 const string World="Assets/ModelCityP0/ModelCity_P0.unity";
 public static void Prove(){
    var d=Directory.GetParent(Application.dataPath).FullName;var q=Path.Combine(d,"qa");
    try{
       var scene=EditorSceneManager.OpenScene(World);
       var p=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<ModelCityP0>(true)).Single();
       ModelCityHeroArt.ThresholdHero(p,Path.Combine(q,"threshold-collisions.txt"));
       EditorSceneManager.MarkSceneDirty(scene);if(!EditorSceneManager.SaveScene(scene))throw new Exception("Candidate scene save");
       ModelCityP0Build.Trial(p);
       ModelCityP0ContinuityProof.Review(p,d);
       var counts=File.ReadAllLines(Path.Combine(q,"continuity","same_eyes.csv"));
       int seed=int.Parse(counts[1].Split(',').Last());
       if(seed<145)throw new Exception("Small matching lamp should show more than twice v28's 61 silhouette pixels in the original player view.");
       File.WriteAllText(Path.Combine(q,"p0u-done.txt"),$"P0U_HERO_PASS; small lamp unoccluded screen mask: {seed} pixels at 640x380 (not player-attention data).\n");
       Debug.Log("P0U_HERO_PASS");EditorApplication.Exit(0);
    }catch(Exception e){File.WriteAllText(Path.Combine(q,"p0u-done.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(78);}
 }
}
