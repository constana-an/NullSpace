using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static partial class ModelCityHeroArt {
    public static void CanyonPass(Transform city) {
       // A workbench cut at giant scale. Use true layer thickness, negative space and two mirrored
       // fixture shapes instead of extra objective lights. Main sun, pencil and house remain as built.
       var proof=PhysicsMark(new[]{city});
       var root=Group("P0G / paired canyon saddles",city,9);
       var cut=Group("P0G cut skin below the real level of the floor",root,9);
       var near=Group("P0G Near registered fixture",root,9);
       var far=Group("P0G Far registered fixture",root,9);
       var alloy=M("MC_P0G_BurnishedClamps","b48759","76533b",5,.48f,.27f,.26f,.57f);
       var brassEdge=M("MC_P0G_ClampHonestEdges","d1ae7b","946c45",5,.42f,.21f,.26f,.51f);
       var heel=M("MC_P0G_ClampShoe","654c3a","403130",1,.46f,0,.24f,.60f);
       var ink=M("MC_P0G_OxidizedFeltSaddle","386167","263d45",3,.35f,0,.26f,.50f);
       var cast=M("MC_P0G_ScoredOakCut","967057","5e4b43",1,.42f,0,.27f,.59f);
       var lightLam=M("MC_P0G_RawPaperEdge","c3a880","927055",2,.53f,0,.24f,.76f);
       var darkLam=M("MC_P0G_CharredGlueLine","503f3b","302b2f",1,.43f,0,.25f,.62f);
       var core=M("MC_P0G_GreyFibreCut","78736e","564640",2,.48f,0,.26f,.73f);
       var deck=M("MC_P0G_MatteDrawersWorkbench","a9a398","887d70",2,.42f,0,.20f,.65f);
       Vector3 X(float x,float y,float z)=>new Vector3(x,y,z);
       var rr=city.GetComponentsInChildren<MeshRenderer>(true);
       void Surface(string n,Material m){
          var item=rr.Single(r=>r.name.EndsWith(n,StringComparison.Ordinal));
          item.sharedMaterials=item.sharedMaterials.Select(_=>m).ToArray();
       }
       Surface("S13_WLab",deck);Surface("S13_ELab",deck);
       var distantPaper=M("MC_P0G_DistantPaperFold","b3ab9f","92918a",0,.37f,0,.22f,.71f);
       // Only the wall flanking the far right bank; it used to win against a tiny clamp through sheer white area.
       Surface("StreetMass10",distantPaper);Surface("StreetCoping10",distantPaper);
       // Only replace the old canyon skin: its elements and all Blender collision remain in the scene.
       foreach(var r in rr.Where(r=>r.name.StartsWith("Cut visible board return ")||r.name.StartsWith("Cut strata ")||
             r.name.StartsWith("Canyon lower card shadow ")||r.name.StartsWith("Exposed corrugated core ")||
             r.name.StartsWith("Countersunk matching clamp foot ")||r.name.StartsWith("Clamp visible turning wheel ")||
             r.name.Contains("Q04_CutWall_")||r.name.Contains("Q04_Lamina_")))r.enabled=false;
       // Lower the visual value of one existing cliff-side white wall without adding new objects above the ground.
       // This side wall is not on the supported/return path. Keep the charged red frame easily identifiable.
       rr.Single(r=>r.name=="Pencil west wing concrete cove").sharedMaterial=deck;
       var sockets=rr.Where(r=>r.name.Contains("Q04_Socket0")||r.name.Contains("Q04_Socket1")).ToArray();
       if(sockets.Length!=4)throw new Exception("P0G: expected both pairs of original socket meshes; got "+sockets.Length);
       foreach(var r in sockets)r.enabled=false;
       var widths=new[]{25.69f,28.82f,30.29f,30.45f,30.515f,31.485f,31.55f,31.71f,33.33f,36.31f};
       var profile=new[]{-.034f,-.034f,-.034f,-.113f,-.445f,-.445f,-.113f,-.034f,-.034f,-.034f};
       // Split both cut faces from the same shape. Their recessed pencil section matches the long blue beam.
       // Extrude open air around the ends; all wood strata stay below the existing floor.
       void faceStrip(int hand,float baseX,string label,float[] high,float[] low,float ext,Material color) {
          var dirs=new System.Collections.Generic.List<Vector3>();var ids=new System.Collections.Generic.List<int>();
          for(int i=0;i<widths.Length;i++){dirs.Add(X(baseX+ext,high[i],widths[i]));dirs.Add(X(baseX+ext,low[i],widths[i]));}
          for(int i=0;i<widths.Length-1;i++){
             int j=i*2;
             if(hand>0)ids.AddRange(new[]{j,j+1,j+2,j+1,j+3,j+2});
             else ids.AddRange(new[]{j+2,j+1,j,j+2,j+3,j+1});
          }
          var g=new GameObject(label);g.transform.SetParent(cut,true);g.layer=9;
          g.AddComponent<MeshFilter>().sharedMesh=SaveMesh("MC_P0G_Section"+hand+"_"+label.Replace(" ","_"),dirs,ids);
          g.AddComponent<MeshRenderer>().sharedMaterial=color;
       }
       float[] Row(float y)=>widths.Select(_=>y).ToArray();
       foreach(int side in new[]{-1,1}){
          float bank=side==-1?74.125f:81.875f;
          float wall=bank-side*.014f;
          var mount=side==-1?near:far;
          faceStrip(side,wall,"raw plywood cut",profile,Row(-1.02f),0,cast);
          faceStrip(side,wall,"thick graphite seam",Row(-1.02f),Row(-1.19f),-side*.037f,darkLam);
          faceStrip(side,wall,"middle raw paper strata",Row(-1.19f),Row(-1.43f),-side*.019f,lightLam);
          faceStrip(side,wall,"lower fibre depth",Row(-1.43f),Row(-4.91f),side*.065f,core);
          faceStrip(side,wall,"recess back in cool material",Row(-.030f),Row(-.483f),side*.112f,ink);
          // A genuinely dark pocket, a matching pale bevel at each change of angle, and a center
          // join below foot level; these are geometry around the pencil axis, not painted arrows.
          for(int j=2;j<7;j++){
             var pa=X(wall-side*.02f,profile[j],widths[j]);
             var pb=X(wall-side*.02f,profile[j+1],widths[j+1]);
             Rod("Continuous bevel on the actual pencil cut "+side+"/"+j,cut,pa,pb,.047f,lightLam);
          }
          foreach(int flank in new[]{-1,1}){
             var collider=sockets.Single(r=>Mathf.Sign(r.bounds.center.x-78f)==side&&Mathf.Sign(r.bounds.center.z-31f)==flank);
             var b=collider.bounds;var c=b.center;
             // Tall sides have the silhouette of an open clamp rather than an undifferentiated cube.
             // Their highest point is within the original accessory collision, and the inside stops at pencil width.
             NoShadow(V("Burnished cast foot",mount,X(c.x,.033f,c.z+flank*.043f),X(b.size.x*.94f,.063f,.425f),heel,true));
             V("Old chamfered brass jaw aligned to pencil",mount,X(c.x,.102f,c.z+flank*.071f),X(b.size.x*.88f,.152f,.275f),alloy,true);
             V("Blue felt catch faces the actual pencil edge",mount,X(c.x-side*.029f,.079f,c.z-flank*.088f),X(b.size.x*.75f,.133f,.057f),ink,true);
             V("Beveled inner jaw picks up the rim light",mount,X(c.x,.147f,c.z-flank*.087f),X(b.size.x*.69f,.027f,.064f),brassEdge,true);
             V("Short dark spring seam under the jaw",mount,X(c.x,.064f,c.z+flank*.213f),X(b.size.x*.51f,.051f,.066f),darkLam,true);
             Rod("Exposed turned adjustment screw",mount,X(c.x,.099f,c.z+flank*.139f),X(c.x,.099f,c.z+flank*.262f),.062f,brassEdge);
             Cyl("Counter bored position stop",mount,X(c.x,.166f,c.z+flank*.095f),X(.063f,.007f,.063f),darkLam,Quaternion.identity);
          }
          V("End of the visible floor cut ends precisely at the actual cliff",mount,X(bank+side*.027f,-.028f,31),X(.126f,.031f,1.031f),ink,true);
       }
       if(proof!=PhysicsMark(new[]{city}))throw new Exception("P0G changes a collision/effective route.");
       Debug.Log("P0G_CANYON_ART four original fixtures retained under new skins; original collision and bridge geometry unchanged; no floating canyon cue.");
       AssetDatabase.SaveAssets();
    }
}
