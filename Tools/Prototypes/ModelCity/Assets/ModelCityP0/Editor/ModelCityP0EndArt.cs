using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static partial class ModelCityHeroArt {
    public static void EndFramePass(Transform city) {
       // The red gate and the old building frame stay on their actual original anchors.
       // Foreground deliberately darker than red roof: workshop tool, not a brightly lit objective.
       var physics=PhysicsMark(new[]{city});
       var ornament=Group("P0H / the last red frame",city,9);
       var jamb=Group("P0H double-sided lacquered section frame",ornament,9);
       var inside=Group("P0H unfinished tower now reads as a timber jig",ornament,9);
       var wood=M("MC_P0H_Frame_FumedOak","635042","3b302d",1,.58f,0,.24f,.71f);
       var end=M("MC_P0H_Cut_edge","c2a174","916e4f",1,.36f,0,.20f,.62f);
       var rubbed=M("MC_P0H_Rubbed_Oxide","985740","614132",3,.41f,0,.22f,.76f);
       var ox=M("MC_P0H_Two_Matte_Oxide_Wings","7e4135","49282a",3,.46f,0,.18f,.72f);
       var light=M("MC_P0H_Old_Brass","b69a69","7d6243",5,.45f,.21f,.25f,.60f);
       var steel=M("MC_P0H_Quiet_Carbon","4c4541","343435",2,.48f,0,.17f,.70f);
       var sisal=M("MC_P0H_Jig_Unbleached","a49584","73695f",0,.32f,0,.21f,.83f);
       Vector3 V3(float x,float y,float z)=>new Vector3(x,y,z);
       var all=city.GetComponentsInChildren<MeshRenderer>(true);
       // Real geometry revision: shorten the closest platform on its route-facing edge and move
       // its two supporting posts with it. These are the only three changed original colliders.
       // A hidden blocking slab or invisible post would fail at both the center and side lookback.
       var shelf=all.Single(r=>r.name.EndsWith("UnfinishedTower_Slab0"));
       var posts=new[]{all.Single(r=>r.name.EndsWith("UnfinishedTower_P00")),all.Single(r=>r.name.EndsWith("UnfinishedTower_P10"))};
       var revised=posts.Select(r=>r.name).Append(shelf.name).ToHashSet(StringComparer.Ordinal);
       string WithoutLocalShell(string signature)=>string.Join(";",signature.Split(';').Where(x=>!revised.Contains(x.Split('|')[0])));
       var hull=shelf.bounds;
       var basis=new[]{Vector3.right,Vector3.up,Vector3.forward};
       var sx=shelf.transform;
       int axis=Enumerable.Range(0,3).OrderByDescending(i=>Mathf.Abs(Vector3.Dot(sx.TransformDirection(basis[i]),Vector3.forward))).First();
       if(Mathf.Abs(Vector3.Dot(sx.TransformDirection(basis[axis]),Vector3.forward))<.9999f||hull.min.z>31.58f||hull.max.z<33.4f)
          throw new Exception("P0H: original finish tower geometry changed.");
       const float newEdge=32.075f;
       var size=sx.localScale;size[axis]*=(hull.max.z-newEdge)/hull.size.z;sx.localScale=size;
       sx.position+=Vector3.forward*((hull.max.z+newEdge)*.5f-shelf.bounds.center.z);
       if(Mathf.Abs(shelf.bounds.min.z-newEdge)>.007f||Mathf.Abs(shelf.bounds.max.z-hull.max.z)>.007f)
          throw new Exception("P0H: bevel must stay inside the existing support envelope.");
       foreach(var r in posts)r.transform.position+=Vector3.forward*.730f;
       Physics.SyncTransforms();
       Debug.Log($"P0H END_SHELL trim lower shelf real z-edge {hull.min.z:F3} -> {shelf.bounds.min.z:F3}, two near posts moved .730 m; other original pieces intact.");
       // This is a replacement skin on the finished original frame, not a false portal nearby.
       var old=all.Where(r=>r.name.StartsWith("Pencil target red",StringComparison.Ordinal)||
                                 r.name.Contains("Q04_EastApproach")).ToArray();
       if(old.Length<5)throw new Exception("P0H: previous terminal frame cannot be identified.");
       foreach(var r in old)r.enabled=false;
       const float x0=86.78f,z0=31f;
       foreach(int side in new[]{-1,1}){
          float z=z0+side*.967f;
          V("Original gate post with one quiet lacquer face "+side,jamb,V3(x0,1.151f,z),V3(.368f,2.302f,.352f),ox,true);
          V("Full-width visible hand-rubbed return "+side,jamb,V3(x0+.018f,1.142f,z-side*.139f),V3(.365f,2.27f,.066f),wood,true);
          V("Cut wood reveal on inside of actual post "+side,jamb,V3(x0+.041f,1.145f,z-side*.162f),V3(.290f,2.248f,.040f),end,true);
          // A few mechanical clamps, read on walking past, never a bright false button.
          V("Closed cast shoe on original jamb "+side,jamb,V3(x0,.115f,z),V3(.385f,.222f,.354f),steel,true);
          V("Red joinery reads before crossing",jamb,V3(x0-.195f,.994f,z-side*.046f),V3(.039f,1.744f,.218f),rubbed,true);
          V("Far-side warm lacquer scarf joint "+side,jamb,V3(x0+.196f,1.51f,z+side*.031f),V3(.044f,1.534f,.23f),rubbed,true);
          for(int q=0;q<2;q++){
             Cyl("One brass rivet in the mortise "+side+"/"+q,jamb,V3(x0+.222f,1.05f+q*.111f,z+side*.078f),V3(.049f,.012f,.049f),light,Quaternion.Euler(0,0,90));
          }
       }
       V("Deep cap of the real opening",jamb,V3(x0,2.453f,z0),V3(.395f,.260f,2.346f),ox,true);
       V("Dark lower lintel visible when looking back",jamb,V3(x0+.043f,2.323f,z0),V3(.313f,.100f,1.858f),wood,true);
       V("A single pale plywood line rather than a golden crown",jamb,V3(x0+.201f,2.384f,z0),V3(.023f,.035f,2.239f),end,true);
       V("Restrained center joint on the red doorway",jamb,V3(x0+.215f,2.470f,z0),V3(.049f,.070f,.257f),steel,true);

       // The pale tower is used as a wooden drafting jig. Its new open edge is visually and
       // physically the same; the remaining members still occupy their original envelopes.
       var jig=all.Where(r=>r.name.Contains("UnfinishedTower_")&&r.bounds.center.x<90f&&r.bounds.center.y<4.85f).ToArray();
       if(jig.Length<6)throw new Exception("P0H: end jig no longer matches the original support.");
       foreach(var r in jig){
          bool slab=r.name.Contains("_Slab")||r.name.Contains("_Pad");
          r.sharedMaterials=r.sharedMaterials.Select(_=>slab?sisal:wood).ToArray();
          if(!r.name.Contains("_P")||r.bounds.size.y<2.0f)continue;
          var b=r.bounds;
          V("Mortise collars read as a furniture jig, not masonry "+r.name,inside,V3(b.center.x,.198f,b.center.z),V3(b.size.x+.029f,.381f,b.size.z+.029f),steel,true);
          V("Short marked grain strip on an actual upright "+r.name,inside,V3(b.center.x,b.max.y-.198f,b.min.z-.007f),V3(b.size.x*.68f,.052f,.017f),end,true);
       }
       foreach(var r in all.Where(r=>r.name.StartsWith("Tower west riser with cut-ply edge ",StringComparison.Ordinal))){
          if(r.bounds.center.y>2.0f){r.sharedMaterial=wood;continue;}
          r.enabled=false;
       }
       // Fit the render-only brace to the three real pieces already moved, not floating across the old edge.
       foreach(var r in all.Where(r=>r.name=="Tower cross-cut thin bracing"))r.enabled=false;
       var sb=shelf.bounds;
       V("Actual shortened panel has an honest narrow edge",inside,V3(sb.min.x-.027f,1.856f,sb.center.z),V3(.060f,.079f,sb.size.z-.047f),wood,true);
       Rod("Shifted brace now begins at the inboard joint",inside,V3(86.15f,1.948f,32.288f),V3(86.15f,3.398f,33.863f),.046f,wood);
       foreach(var i in all.Where(r=>r.name.StartsWith("Tower pencil-level brass guard",StringComparison.Ordinal)))i.sharedMaterial=wood;
       var shadedPaper=M("MC_P0H_Dim_Display_Wall","928574","6e6559",0,.37f,0,.17f,.73f);
       foreach(var r in all.Where(r=>r.name.EndsWith("StreetMass10")||r.name.EndsWith("StreetCoping10")))r.sharedMaterial=shadedPaper;
       // A floor inset that belongs to the red frame. It runs across, stopping clearly at both original jambs.
       // It marks a threshold in the actual bank floor rather than a luminous path or a false step.
       NoShadow(V("Felt strip beneath the old opening",ornament,V3(x0+.023f,.006f,z0),V3(.589f,.014f,1.668f),steel,true));
       NoShadow(V("Small bronze registration fold",ornament,V3(x0+.311f,.009f,z0),V3(.032f,.012f,1.571f),light,true));
       // Near side of the stop, a genuine clean area to stand on. The last look should be through the opening,
       // not an apparent staircase to the unused construction beyond. Keep all existing walkable geometry.
       for(int i=0;i<3;i++){
          V("Join of the existing same-level display floor "+i,ornament,V3(87.275f+i*.341f,.005f,z0-.345f),V3(.020f,.009f,.615f),wood,true).GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
       }
       // Keep the daylight from the old room; a quiet timber-coating value is the foreground backdrop, not a new sky.
       string after=PhysicsMark(new[]{city});
       if(WithoutLocalShell(after)!=WithoutLocalShell(physics)||
             physics.Split(';').Count(x=>revised.Contains(x.Split('|')[0]))!=3||
             after.Split(';').Count(x=>revised.Contains(x.Split('|')[0]))!=3)
          throw new Exception("P0H altered something beyond the three localized original colliders.");
       Debug.Log("P0H_END_ART real local opening, only tower shelf and two posts changed collision; red gate and main route unchanged.");
       AssetDatabase.SaveAssets();
    }
}
