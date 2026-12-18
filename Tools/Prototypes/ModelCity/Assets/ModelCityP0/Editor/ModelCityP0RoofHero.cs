using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static partial class ModelCityHeroArt {
   // This standing building is on the far side of the real moving roof.
   // Materials stay in the day palette. No triggers, post effects or roof-dependent art switches.
   public static void RoofHero(ModelCityP0 p,string report){
      if(!bevel)bevel=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"/MC_Author_Chamfer.asset");
      if(!bevel)throw new Exception("missing bevel");
      Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);
      var cream=M("MC_P0T_Upper_Gallery_Raw_Card","bfae91","8f7d63",2,.42f,0,.26f,.53f);
      var rose=M("MC_P0T_Roof_Gallery_Walnut","9b7857","6b5140",1,.57f,0,.24f,.59f);
      var dark=M("MC_P0T_Bevel_Dark_Joint","414b51","293840",2,.41f,0,.20f,.72f);
      var pale=M("MC_P0T_Silt_On_Slab","ccb693","9b8969",2,.47f,0,.22f,.74f);
      var glass=M("MC_P0T_Cool_Painted_Inner_Volume","6a858a","41555e",2,.35f,0,.26f,.85f);
      var warm=M("MC_P0T_Deep_Wall_Catches_Light","98765c","6a5643",1,.51f,0,.20f,.71f);
      var roofTone=M("MC_P0T_The_Roof_Lifting_Scar","ad664d","653d32",1,.54f,0,.24f,.61f);
      var original=p.city.GetComponentsInChildren<Collider>(true);
      string C(Collider a)=>FormattableString.Invariant($"{a.name}|{a.enabled}|{a.isTrigger}|{a.gameObject.activeInHierarchy}|{a.transform.position:F5}|{a.transform.rotation:F5}|{a.transform.lossyScale:F5}|{a.bounds.min:F5}|{a.bounds.max:F5}");
      Physics.SyncTransforms();
      var seal=original.Select(C).ToArray();
      var hall=Group("P0T / North section seen only through the open roof",p.city,9);
      var newFace=Group("P0T / the roof's revealing deep cut",p.city,9);
      GameObject Box(string n,Transform parent,float x,float y,float z,float w,float h,float l,Material m,bool cham=true)
         =>V(n,parent,P(x,y,z),P(w,h,l),m,cham);
      // Streetside elevation is at z >= 37.8; cut-room second flight ends at z 33.2. It cannot be mistaken for the stairs.
      // The low shadow block disappears behind the original handrail. Only the top section takes the skylight.
      Box("North gallery's supporting foot finds the floor behind the court",hall,43.30f,2.83f,39.79f,7.73f,5.79f,3.16f,dark);
      Box("Ply gallery side return actually gives window depth",hall,40.54f,7.28f,40.03f,1.17f,4.13f,3.50f,rose);
      Box("Back wall in the deep cool recess",hall,43.91f,7.91f,40.61f,6.30f,4.31f,.29f,glass);
      Box("Back wall catches the shelf end not another aperture",hall,45.90f,7.80f,40.34f,2.09f,4.14f,.58f,warm);
      Box("Far closed door breaks the glowing window strip",hall,45.28f,7.47f,40.26f,.627f,2.34f,.12f,dark);
      Box("Short wood slab runs at the original courtyard height",hall,43.52f,5.888f,39.41f,7.31f,.411f,3.82f,cream);
      Box("Bright wall top faces the east window",hall,43.27f,6.178f,38.58f,7.41f,.169f,.48f,pale);
      // These three frames show progressively deeper returns in perspective and leave actual negative space.
      var posts=new[]{39.923f,41.984f,44.80f,46.94f};
      for(int i=0;i<posts.Length;i++){
         float x=posts[i],height=i<2?10.16f:9.47f;
         Box("Structural folded card upright / "+i,hall,x,(6.111f+height)*.5f,38.62f,i==0?.419f:.235f,height-6.111f,.62f,i==0?rose:cream);
         Box("Very narrow inward warm fold / "+i,hall,x+.127f,(6.22f+height)*.5f,38.324f,.045f,height-6.22f,.11f,rose);
      }
      Box("Higher west gallery section header",hall,41.076f,10.086f,39.57f,2.79f,.496f,2.63f,cream);
      Box("Lower east gallery stepped cantilever",hall,44.63f,9.604f,39.61f,5.20f,.395f,2.57f,rose);
      Box("Ply visible along the higher fold only",hall,41.115f,9.888f,38.184f,2.70f,.112f,.135f,pale);
      Box("Irregular roof range is cut, not decorated",hall,42.238f,9.898f,39.50f,.199f,1.09f,2.62f,glass);
      // The old lift panel stays animated as before. Dark underside leads the bright fixed frame by parallax.
      var old=p.city.GetComponentsInChildren<MeshRenderer>(true)
          .Where(r=>r.name.StartsWith("Matched overhead red wing",StringComparison.Ordinal)&&r.name.EndsWith("quarter exposed roof",StringComparison.Ordinal)).ToArray();
      if(old.Length!=2)throw new Exception("lost the paired real roof panels: "+old.Length);
      foreach(var rr in old){
         var b=rr.bounds;
         Box("Grain-cut moving mark immediately inside the red rim",rr.transform,b.center.x,b.min.y+.025f,b.max.z-.111f,b.size.x*.89f,.034f,.24f,roofTone);
      }
      // A single rounded cut, not a repeated shallow window. Visible slab edges have real thickness.
      // Third point of contrast: red moving soffit, dark cut to slate street, warmer daylight through the arch.
      var vv=new List<Vector3>(); var ii=new List<int>();
      const float cx=43.20f, cy=7.611f;const int n=30;
      Vector3 Arc(int step,bool inner,float z){
          float a=step*Mathf.PI/n,r=inner?1.04f:1.296f;
          return P(cx+r*Mathf.Cos(a),cy+r*Mathf.Sin(a),z);
      }
      void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d){
          int at=vv.Count;vv.AddRange(new[]{a,b,c,d});ii.AddRange(new[]{at,at+1,at+2,at,at+2,at+3});
      }
      for(int i=0;i<n;i++){
         // Face winds toward player (-Z). Interior face casts an ordinary line, independent of puzzle state.
         Quad(Arc(i+1,false,38.216f),Arc(i,false,38.216f),Arc(i,true,38.216f),Arc(i+1,true,38.216f));
         Quad(Arc(i,true,38.216f),Arc(i,true,38.773f),Arc(i+1,true,38.773f),Arc(i+1,true,38.216f));
         Quad(Arc(i+1,false,38.216f),Arc(i+1,false,38.773f),Arc(i,false,38.773f),Arc(i,false,38.216f));
      }
      var arc=new GameObject("A genuinely carved arch cut through the 56 cm card");
      arc.transform.SetParent(hall,true);arc.layer=9;
      arc.AddComponent<MeshFilter>().sharedMesh=SaveMesh("MC_P0T_Inner_Arch_Reveal",vv,ii);
      arc.AddComponent<MeshRenderer>().sharedMaterial=pale;
      Box("Supporting reveal on west arc spring",hall,cx-1.169f,6.861f,38.495f,.258f,1.50f,.562f,pale);
      Box("Supporting reveal on east arc spring",hall,cx+1.169f,6.861f,38.495f,.258f,1.50f,.562f,pale);
      Box("Single shaded bench sill supports the rounded frame",hall,cx,6.116f,38.586f,2.604f,.128f,.927f,rose);
      Box("Gold bounced inner paper catches a strip of day at the back",hall,cx-.47f,7.58f,40.281f,1.029f,2.56f,.094f,warm);
      hall.position+=P(-3.31f,0,-.64f);
      // Keep the original near white wall. The first dark decoration made the lower frame feel heavier, not deeper.
      Physics.SyncTransforms();
      if(!seal.SequenceEqual(original.Select(C))||original.Length!=p.city.GetComponentsInChildren<Collider>(true).Length)
         throw new Exception("geometry accidentally alters world collision");
      File.WriteAllText(report,$"P0T {original.Length} original city collider records are identical (bounds, pose, activation); art places no joint, key, lamp or renderer pivots in gameplay systems.\n");
      AssetDatabase.SaveAssets();
   }
}

public static class ModelCityRoofHeroBuild {
 const string ScenePath="Assets/ModelCityP0/ModelCity_P0.unity";
 public static void Prove(){
   var d=Directory.GetParent(Application.dataPath).FullName;var q=Path.Combine(d,"qa");
   try{
     var scene=EditorSceneManager.OpenScene(ScenePath);
     var p=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<ModelCityP0>(true)).Single();
     ModelCityHeroArt.RoofHero(p,Path.Combine(q,"roof-collisions.txt"));
     EditorSceneManager.MarkSceneDirty(scene);
     if(!EditorSceneManager.SaveScene(scene))throw new Exception("Roof candidate save");
     ModelCityP0ContinuityProof.Review(p,d);
     File.WriteAllText(Path.Combine(q,"p0t-done.txt"),"P0T_HERO_PASS");
     Debug.Log("P0T_HERO_PASS");EditorApplication.Exit(0);
   }catch(Exception e){File.WriteAllText(Path.Combine(q,"p0t-done.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(77);}
 }
}
