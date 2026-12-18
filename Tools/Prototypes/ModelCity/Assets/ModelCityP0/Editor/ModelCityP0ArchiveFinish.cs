using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static partial class ModelCityHeroArt {
    public static void ArchiveFinish(ModelCityP0 p,string qa) {
       if(!bevel)bevel=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"/MC_Author_Chamfer.asset");
       if(!bevel)throw new Exception("Existing bevel not found");
       Vector3 U(float x,float y,float z)=>new Vector3(x,y,z);
       var sand=M("MC_P0V_Cut_Cream_Fibre","bfaf91","746555",2,.49f,0,.20f,.98f);
       var inner=M("MC_P0V_Paper_Shadow","4b5b61","303d45",2,.43f,0,.20f,.85f);
       var binder=M("MC_P0V_Binder_Walnut","926b4d","624737",1,.57f,0,.22f,.56f);
       var seam=M("MC_P0V_Deep_Folded_Card","3e484d","282f36",2,.36f,0,.16f,.80f);
       var blue=M("MC_P0V_City_Blue_Stone","687e84","40575f",2,.45f,0,.22f,.86f);
       var pearl=M("MC_P0V_Raw_Edge_Sun","cfb28a","8f785d",2,.44f,0,.21f,.68f);
       var world=new[]{p.studio,p.city}.SelectMany(x=>x.GetComponentsInChildren<Collider>(true)).ToArray();
       string Seal(Collider a)=>FormattableString.Invariant($"{a.name}|{a.enabled}|{a.isTrigger}|{a.gameObject.activeInHierarchy}|{a.transform.position:F5}|{a.transform.rotation:F5}|{a.transform.lossyScale:F5}|{a.bounds.min:F5}|{a.bounds.max:F5}");
       Physics.SyncTransforms();var seal=world.Select(Seal).ToArray();
       var opening=Group("P0V / street archive revealed from the original entrance",p.city,9);
       var house=Group("P0V / cut paper around the lifting room",p.city,9);
       GameObject B(string n,Transform g,Vector3 c,Vector3 e,Material m)=>V(n,g,c,e,m,true);
       var original=p.city.GetComponentsInChildren<Renderer>(true);
       var tower=original.Single(r=>r.name=="Tall rear bay quietly raises over the nearer roof");
       var hull=tower.bounds;
       if(hull.center.x<33f||hull.center.x>36f||hull.max.y<10f||tower.GetComponent<Collider>())
          throw new Exception("The old tall render-only mass has unexpected geometry");
       tower.enabled=false;
       B("Previous block still has a solid lower visual body",opening,U(hull.center.x,2.15f,hull.center.z),U(hull.size.x,3.68f,hull.size.z),blue);
       B("Street archive near cut contains the dark inset",opening,U(33.56f,7.49f,22.12f),U(.354f,7.22f,3.982f),seam);
       B("Setback board recessed behind the real layered frame",opening,U(34.223f,7.49f,22.12f),U(.385f,7.73f,3.728f),inner);
       B("Further cool paper storey catches a separate edge",opening,U(34.753f,6.63f,22.36f),U(1.247f,7.86f,3.489f),blue);
       B("Exposed raw fibre shoulder reaches up in sunlight",opening,U(33.370f,7.776f,20.429f),U(.228f,7.61f,.413f),sand);
       B("Near ply pier used as a sectional hinge",opening,U(33.37f,6.776f,23.825f),U(.289f,5.646f,.366f),sand);
       B("Short lateral step makes the frame asymmetric",opening,U(33.507f,7.496f,22.06f),U(.228f,7.18f,.301f),binder);
       B("Upper edge leaves the original monolithic silhouette",opening,U(34.19f,11.466f,21.19f),U(1.83f,.401f,2.11f),sand);
       B("Right cap lower by one unit",opening,U(34.31f,10.966f,23.23f),U(1.90f,.343f,1.927f),binder);
       B("Paper seam at the deliberate architrave cut",opening,U(33.26f,4.361f,22.12f),U(.103f,.194f,3.738f),pearl);
       B("Quiet base darkens the walking perimeter",opening,U(33.275f,.417f,22.09f),U(.133f,.278f,3.860f),seam);
       B("Single high balcony catches light from inside",opening,U(33.485f,9.191f,20.981f),U(.81f,.208f,1.249f),pearl);
       for(int i=0;i<3;i++){
          float y=5.60f+i*1.42f,z=i==2?21.09f:23.011f;
          B("Opaque deep card panel "+i,opening,U(33.676f,y,z),U(.202f,1.06f,1.056f),i%2==0?blue:inner);
          B("Visible ledge set into its own supporting seam "+i,opening,U(33.551f,y-.635f,z),U(.285f,.104f,1.242f),binder);
       }
       // Replace the dominant neighboring blue rectangle too, otherwise a trim on the tall tower leaves
       // the same programmer-art mass in the actual frame. Keep its existing roof and far dock.
       var bay=original.Single(r=>r.name=="Offset high left clay living storey");
       if(bay.GetComponent<Collider>()||!bay.enabled||Mathf.Abs(bay.bounds.min.x-32.875f)>.012f)
          throw new Exception("Unexpected existing left house geometry");
       bay.enabled=false;
       B("Solid low clay foundation aligns with the original house",opening,U(34.25f,2.08f,26.38f),U(2.74f,1.064f,6.51f),inner);
       B("The old top eave seats on a real solid plate",opening,U(34.25f,8.458f,26.38f),U(2.74f,.704f,6.51f),blue);
       B("Dark wood interior stands nearly a meter behind the cut",opening,U(34.163f,5.44f,26.38f),U(.316f,5.62f,6.38f),seam);
       foreach(float z in new[]{23.322f,26.483f,29.48f}){
          B("A structural vertical side not drawn on a face",opening,U(33.24f,5.413f,z),U(.82f,5.64f,.302f),blue);
          B("Slender parchment edge at the true west face",opening,U(32.86f,5.44f,z-.113f),U(.115f,5.58f,.110f),sand);
       }
       // The taller two-level opening and shallow side bay give imperfect repeated models one architectural rhythm.
       B("Shadowed transom above lower door frieze",opening,U(33.338f,4.402f,24.93f),U(1.04f,.227f,3.17f),binder);
       B("Deep window top tells the amount of material removed",opening,U(33.44f,7.60f,24.93f),U(1.210f,.286f,3.17f),sand);
       B("One high large window sits deep, lower half is closed card",opening,U(33.931f,6.235f,24.93f),U(.194f,2.48f,2.825f),blue);
       foreach(float z in new[]{24.235f,25.67f})
          B("True relief vertical, not painted grid",opening,U(33.728f,6.235f,z),U(.193f,2.48f,.087f),inner);
       B("Lower workshop bay matte closed front",opening,U(33.884f,3.526f,27.988f),U(.221f,1.77f,2.727f),blue);
       B("Upper asymmetric bay clear recessed face",opening,U(33.931f,6.168f,28.04f),U(.197f,2.46f,2.858f),inner);
       B("Timber rail only on lit bay at its actual support",opening,U(33.205f,4.21f,27.988f),U(.839f,.111f,2.827f),binder);
       B("Top well projects rather than painting more windows",opening,U(33.266f,7.652f,28.040f),U(.923f,.228f,2.872f),blue);
       var rim=original.Single(r=>r.name.EndsWith("House_NorthRim",StringComparison.Ordinal));
       if(Mathf.Abs(rim.bounds.min.z-35.635f)>.012f)throw new Exception("north interior rim moved");
       rim.sharedMaterials=rim.sharedMaterials.Select(_=>blue).ToArray();
       B("Pale main cut runs along the rooftop shelf",house,U(49.34f,5.27f,35.599f),U(13.01f,.355f,.123f),sand);
       B("Turned lip above broad matte wall",house,U(49.34f,5.12f,35.554f),U(13.01f,.055f,.121f),binder);
       B("Right interior member matches the archive's blue binder",house,U(53.1f,3.238f,35.589f),U(5.66f,3.483f,.109f),inner);
       var inherited=original.Single(r=>r.name=="Paired corner uses broad cut-lime and blue return");
       if(inherited.GetComponent<Collider>())throw new Exception("old lining was unexpectedly solid");
       inherited.enabled=false;
       B("Integrated matte return in the original lower rim",house,U(46.24f,2.69f,35.568f),U(5.71f,4.39f,.126f),blue);
       B("Front cut edge reaches an existing column",house,U(50.292f,3.245f,35.488f),U(.181f,3.446f,.102f),binder);
       B("Far quiet relief keeps its width back from the rail",house,U(46.80f,3.780f,35.528f),U(5.03f,1.732f,.132f),blue);
       var underside=original.OfType<MeshRenderer>().Where(r=>r.name.StartsWith("Matched overhead red wing",StringComparison.Ordinal)&&r.name.EndsWith("rolled underside facing player",StringComparison.Ordinal)).ToArray();
       if(underside.Length!=2)throw new Exception("cannot identify both true roof undersides");
       foreach(var rr in underside){var c=rr.bounds;
          B("Thick smoked edge on the moving paper roof",rr.transform,U(c.min.x+.126f,c.min.y+.03f,c.center.z),U(.159f,.071f,c.size.z*.96f),binder);
       }
       original.Single(r=>r.name=="A genuinely carved arch cut through the 56 cm card").sharedMaterial=sand;
       Physics.SyncTransforms();
       if(!seal.SequenceEqual(world.Select(Seal))||world.Length!=new[]{p.studio,p.city}.Sum(r=>r.GetComponentsInChildren<Collider>(true).Length))
           throw new Exception("Finish pass altered original world colliders");
       File.WriteAllText(Path.Combine(qa,"visual-seal.txt"),$"{world.Length} original collider records unchanged, including v29 real workbench. No gameplay lights or controls changed.\n");
       AssetDatabase.SaveAssets();
    }
}
public static class ModelCityP0ArchiveFinishBuild {
   const string ScenePath="Assets/ModelCityP0/ModelCity_P0.unity";
   public static void Run(){
      string root=Directory.GetParent(Application.dataPath).FullName,q=Path.Combine(root,"qa");
      try{
         var scene=EditorSceneManager.OpenScene(ScenePath);
         var p=scene.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<ModelCityP0>(true)).Single();
         if(Environment.GetCommandLineArgs().Contains("-scan-only")){
            var rr=p.city.GetComponentsInChildren<Renderer>(true);
            bool Bounds(Renderer r, float x,float X,float z,float Z,float y,float Y){
                var b=r.bounds; return b.min.x<X&&b.max.x>x&&b.min.z<Z&&b.max.z>z&&b.min.y<Y&&b.max.y>y;
            }
            var a=rr.Where(r=>r.enabled&&r.gameObject.activeInHierarchy&&Bounds(r,16,35,13,24,0,7)).ToArray();
            var b=rr.Where(r=>r.enabled&&r.gameObject.activeInHierarchy&&Bounds(r,40,56,26,36,2.2f,6.1f)).ToArray();
            string D(Renderer r)=>FormattableString.Invariant($"{r.name}|{r.bounds.min:F3}|{r.bounds.max:F3}|{r.bounds.center:F3}");
            File.WriteAllLines(Path.Combine(q,"scan.txt"),a.Select(D).Concat(new[]{"----- ROOF -----"}).Concat(b.Select(D)));
            EditorApplication.Exit(0);return;
         }
         ModelCityHeroArt.ArchiveFinish(p,q);
         EditorSceneManager.MarkSceneDirty(scene);
         if(!EditorSceneManager.SaveScene(scene))throw new Exception("save unified candidate");
         ModelCityP0ContinuityProof.Review(p,root);
         File.WriteAllText(Path.Combine(q,"result.txt"),"P0_ARCHIVE_ART_PASS");Debug.Log("P0_ARCHIVE_ART_PASS");EditorApplication.Exit(0);
      }catch(Exception e){File.WriteAllText(Path.Combine(q,"result.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(78);}
   }
}
