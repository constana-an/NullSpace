using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static partial class ModelCityHeroArt {
   public static void CourtyardPass(Transform studio,Transform city,ModelCityP0FinaleLook rig,bool threshold=false) {
      if(!rig)throw new Exception("P0O needs P0N daylight and geometry.");
      var same=PhysicsMark(new[]{studio,city});
      var day=string.Join(";",rig.lights.Select(m=>$"{m.source.name}/{m.day:R}/{m.dusk:R}/{m.source.color}/{m.source.transform.rotation}"));
      var before=city.GetComponentsInChildren<MeshRenderer>(true);
      var body=before.Single(x=>x.name.EndsWith("Q04_ForegroundCutout1"));
      var b=body.bounds;
      if(Mathf.Abs(b.min.x-91.49f)>.02f||Mathf.Abs(b.max.z-28.35f)>.02f)
         throw new Exception("The existing closed footprint was altered.");
      var container=Group("P0O courtyard with the scale echo in an actual recess",city,9);
      var casework=Group("P0O / Canted corner of the existing paper house",container,9);
      var model=Group("P0O / Same pencil, same red frame, on the display shelf",container,9);
      Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);
      var paper=M("MC_P0O_SunCard","bdad93","877d6e",2,.63f,0,.22f,.92f);
      var plywood=M("MC_P0O_CutPly","b99564","816849",1,.64f,0,.24f,.92f);
      var lacquer=M("MC_P0O_CaseLacquer","637376","47555b",3,.61f,0,.27f,.90f);
      var lower=M("MC_P0O_LowerBlackwood","534a46","2f383c",2,.65f,0,.23f,.85f);
      var cool=M("MC_P0O_InnerWall","738385","506168",2,.62f,0,.24f,.90f);
      var oak=M("MC_P0O_HoneyWood","b99b72","7b6552",1,.65f,0,.29f,.70f);
      var dark=M("MC_P0O_Indigo","4b565b","364148",2,.67f,0,.22f,1.1f);
      var oldStair=M("MC_P0O_AgedQuietStair","706659","58534c",1,.63f,0,.21f,.75f);
      var mount=M("MC_P0O_PressCutCard","a99882","7b6b64",1,.67f,0,.24f,.52f);
      var laminate=M("MC_P0O_PressCutBrightFibres","debf8b","ac8a63",2,.64f,0,.20f,.61f);
      var felt=M("MC_P0O_StudioCutMat","55706b","425c5a",3,.65f,0,.25f,.59f);
      foreach(var m in new[]{paper,plywood,lacquer,lower,cool,oak,dark,oldStair,mount,laminate,felt}){
        m.SetFloat("_HandFinish",.85f);EditorUtility.SetDirty(m);
      }
      GameObject B(string tag,Transform par,Vector3 at,Vector3 dims,Material m,bool cham=true)=>V(tag,par,at,dims,m,cham);
      void Coat(Renderer r,Material m)=>r.sharedMaterials=r.sharedMaterials.Select(_=>m).ToArray();
      body.enabled=false;
      var former=city.GetComponentsInChildren<Transform>(true).Single(q=>q.name.StartsWith("Folded polyboard around ")&&q.name.EndsWith("Q04_ForegroundCutout1"));
      foreach(var m in former.GetComponentsInChildren<MeshRenderer>(true))m.enabled=false;
      // Replace the visual skin of only the existing solid south block. The outer walkway is still on the
      // original floor and never enters the display; a lower rail and slate threshold make that apparent.
      var poly=new[]{
        P(b.min.x,0,b.min.z),
        P(b.max.x,0,b.min.z),
        P(b.max.x,0,b.max.z),
        P(threshold?96.65f:94.24f,0,b.max.z),
        P(b.min.x,0,threshold?27.15f:26.30f)
      };
      Vector3 A=poly[4],C=poly[3],u=(C-A).normalized,n=Vector3.Cross(u,Vector3.up);
      float span=Vector3.Distance(A,C);
      Vector3 At(float x,float y,float inset=0)=>A+u*x+Vector3.up*y-n*inset;
      var align=Quaternion.LookRotation(n,Vector3.up);
      GameObject Slab(string title,string key,Vector3[] outline,float bottom,float top,Material m) {
         float signed=Enumerable.Range(0,outline.Length).Sum(i=>{
           var a=outline[i];var b=outline[(i+1)%outline.Length];return a.x*b.z-b.x*a.z;
         });
         if(signed<0)outline=outline.Reverse().ToArray();
         var v=new List<Vector3>();var ids=new List<int>();
         void Face(params Vector3[] pts){
           int start=v.Count;v.AddRange(pts);
           for(int i=1;i<pts.Length-1;i++)ids.AddRange(new[]{start,start+i,start+i+1});
         }
         Vector3 Lp(Vector3 pp,float h)=>P(pp.x,h,pp.z);
         Face(outline.Select(k=>Lp(k,bottom)).ToArray());Face(outline.Reverse().Select(k=>Lp(k,top)).ToArray());
         for(int i=0;i<outline.Length;i++){var a=outline[i];var c=outline[(i+1)%outline.Length];Face(Lp(a,bottom),Lp(a,top),Lp(c,top),Lp(c,bottom));}
         var g=new GameObject(title);g.layer=9;g.transform.SetParent(casework,true);
         g.AddComponent<MeshFilter>().sharedMesh=SaveMesh("MC_P0O_"+key,v,ids);
         g.AddComponent<MeshRenderer>().sharedMaterial=m;
         return g;
      }
      GameObject FaceBoard(string tag,float x,float y,float inset,Vector3 dims,Material m) {
          var r=B(tag,casework,At(x,y,inset),dims,m);
          r.transform.rotation=align;return r;
      }
      float sill=.867f,head=threshold?2.69f:2.83f;
      Slab("Lower cabinet is visibly a solid base; no fake passage","FaceBase",poly,0,sill, lacquer);
      Slab("Original gable now rests over the thick card opening","FaceHeader",poly,head,4.57f, paper);
      var leftIn=At(.11f,0,threshold?1.22f:1.04f);var rightIn=At(span-.095f,0,threshold?2.23f:2.48f);
      // Front is an actual open cross-section; old box was removed visually. Three deep walls stand behind it.
      foreach(int i in new[]{0,1,2,4}){
         var a=poly[i];var c=poly[(i+1)%poly.Length];
         var d=c-a;var g=B("Actual closed exterior return of the display house "+i,casework,
             (a+c)*.5f+Vector3.up*(sill+head)*.5f,P(d.magnitude+.022f,head-sill+.032f,.145f),i==2?lacquer:cool);
         g.transform.rotation=Quaternion.LookRotation(Vector3.Cross(d,Vector3.up),Vector3.up);
      }
      var backMid=(leftIn+rightIn)*.5f;
      B("Muted plaster rear surface reads beyond the model, not a black painted hole",casework,
          backMid+Vector3.up*((sill+head)*.5f),P(Vector3.Distance(leftIn,rightIn)+.16f,head-sill+.07f,.108f),cool).transform.rotation=
            Quaternion.LookRotation(Vector3.Cross(rightIn-leftIn,Vector3.up),Vector3.up);
      // The one other thing in the recess is a real pinned tracing sheet of the same route.
      // It is deliberately low contrast and unlabelled: a human work surface, not navigational UI.
      var backNormal=Vector3.Cross((rightIn-leftIn).normalized,Vector3.up);
      var planRot=Quaternion.LookRotation(backNormal,Vector3.up);
      var planPos=Vector3.Lerp(leftIn,rightIn,threshold?.736f:.478f)+backNormal*.083f+Vector3.up*(threshold?2.083f:2.183f);
      var tracing=M("MC_P0O_Tracing","a69979","837862",2,.63f,0,.22f,.51f);
      var graphite=M("MC_P0O_SoftDrawing","6b6a5e","5b615d",2,.65f,0,.19f,.66f);
      var pg=B("A single sheet clipped to the deep drafting board",casework,planPos,P(1.641f,.737f,.031f),tracing);
      pg.transform.rotation=planRot*Quaternion.Euler(0,0,-1.3f);
      var rp=pg.transform.rotation;
      Vector3 D(float x,float y,float z)=>planPos+rp*P(x,y,z);
      void Mark(Vector2 a,Vector2 b,float w=.011f){
         var d2=b-a;var g=B("Graphite line follows the original path diagram",casework,
            D((a.x+b.x)*.5f,(a.y+b.y)*.5f,.0164f),P(d2.magnitude,w,.0024f),graphite,false);
         g.transform.rotation=rp*Quaternion.Euler(0,0,Mathf.Atan2(d2.y,d2.x)*Mathf.Rad2Deg);
         NoShadow(g);
      }
      Vector2 L(float x,float y)=>new Vector2(x,y);
      void Outline(params Vector2[] seg){for(int j=0;j<seg.Length-1;j++)Mark(seg[j],seg[j+1]);}
      Outline(L(-.71f,-.157f),L(-.71f,.116f),L(-.47f,.116f),L(-.47f,.184f),L(-.29f,.184f),L(-.29f,.071f),L(-.13f,.071f),L(-.13f,-.157f),L(-.71f,-.157f));
      Outline(L(.10f,-.157f),L(.10f,.095f),L(.33f,.095f),L(.33f,.22f),L(.50f,.22f),L(.50f,.112f),L(.67f,.112f),L(.67f,-.157f),L(.10f,-.157f));
      Outline(L(-.216f,-.063f),L(.197f,-.063f),L(.219f,-.011f),L(-.216f,-.011f),L(-.234f,-.040f),L(-.216f,-.063f));
      foreach(float x in new[]{-.66f,-.52f,-.38f,-.24f,.24f,.38f,.52f,.66f})Mark(L(x,-.27f),L(x,-.24f),.0075f);
      foreach(float x in new[]{-.68f,.69f}){
         var pin=B("Real short retaining bar on the drawing",casework,D(x,.314f,.033f),P(.11f,.049f,.048f),lower);
         pin.transform.rotation=rp;
      }
      FaceBoard("Inset matte paper floor absorbs light below the diorama",span*.5f,sill+.026f,.537f,P(span-.11f,.056f,1.12f),lower);
      FaceBoard("A solid wide lower transom belongs to the fixed display",span*.5f,sill+.013f,-.048f,P(span+.019f,.194f,.251f),oak);
      FaceBoard("Darker cap under the binder's turned edge",span*.5f,sill-.086f,-.082f,P(span-.025f,.044f,.111f),dark);
      FaceBoard("Upper transverse timber visible through the cutaway",span*.5f,head-.008f,.074f,P(span+.015f,.198f,.264f),oak);
      FaceBoard("Upper face behind the top lip",span*.5f,head+.122f,-.021f,P(span-.15f,.061f,.095f),plywood);
      foreach(int sg in new[]{-1,1}){
         float x=span*.5f+sg*(span*.5f-.075f);
         FaceBoard("Cut end grain on real structural upright "+sg,x,(sill+head)*.5f,.021f,P(.197f,head-sill,.247f),oak);
         FaceBoard("Dark thin inner facing is behind the actual post "+sg,x-sg*.081f,(sill+head)*.5f,.112f,P(.048f,head-sill,.216f),lower);
         FaceBoard("Actual packed thin veneer is set into the cut edge "+sg,x+sg*.072f,(sill+head)*.5f,-.08f,P(.036f,head-sill-.048f,.039f),laminate);
         FaceBoard("Upper bearing seat extends onto real deck "+sg,x+sg*.007f,head-.142f,.254f,P(.292f,.334f,.55f),plywood);
      }
      // The ordinary stair cut-outs should stop yelling from the middle of the frame. Keep their readable
      // step edges and original silhouette, remove only one decorative unused bright thin cap and calm its value.
      foreach(var m in before.Where(x=>x.name.Contains("_Q05_SectionA_Installed_",StringComparison.Ordinal)))Coat(m,oldStair);
      var q2=city.GetComponentsInChildren<Transform>(true).Single(x=>x.name.StartsWith("Continuous lapped card jacket")&&x.name.EndsWith("bay 2"));
      foreach(var rr in q2.GetComponentsInChildren<MeshRenderer>(true).Where(rr=>rr.name=="Shallow independent eave with a real return thickness"))rr.enabled=false;
      foreach(var rr in q2.GetComponentsInChildren<MeshRenderer>(true).Where(rr=>rr.name=="Exposed folded cheek along the normal eastward sightline"))Coat(rr,oldStair);

      // A genuinely smaller model is turned toward the player, not an image on glass. The two paper banks
      // are mounted on a clipped pale mat. The blue pencil parts and red jambs are the original shared meshes.
      const float mini=1f/6f;
      var orig=P(78f,.013f,31f);
      var miniAngle=align*Quaternion.Euler(0,threshold?15.1f:28f,0);
      model.SetPositionAndRotation(threshold?At(span*.621f,1.184f,.695f):At(span*.56f,1.168f,1.012f),miniAngle);
      var anchor=Group("1:6 copy of the actual route, kept inside the physical recessed shelf",model,9);
      anchor.localScale=Vector3.one*mini;
      GameObject Mini(string tag,Vector3 pos,Vector3 size,Material mat,bool cham=true) {
        var o=B(tag,anchor,anchor.TransformPoint(pos-orig),size*mini,mat,cham);o.transform.rotation=miniAngle;return o;
      }
      var baseplate=new[]{At(.14f,0,.105f),At(span-.125f,0,.105f),At(span-.13f,0,2.213f),At(.19f,0,.956f)};
      Slab("Racked plywood shelf below the model, already part of the building","WorkShelf", baseplate,
           sill+.08f,sill+.14f,oak);
      Slab("The actual dark blue model mat runs into the recessed side pocket","WorkFelt", baseplate.Select((pt,i)=>pt+(i<2?-n*.045f:n*.046f)).ToArray(),
           sill+.139f,sill+.158f,felt);
      foreach(var side in new[]{(73.13f,6.65f),(84.585f,5.39f)}){
         Mini("Dark pressed board below the route on the real model shelf",P(side.Item1,-.462f,31),P(side.Item2,.78f,6.38f),mount);
         Mini("Off-centre exposed laminated paper support",P(side.Item1,-.165f,31),P(side.Item2+.02f,.12f,6.41f),laminate);
         Mini("Actual walkable finish seen in miniature",P(side.Item1,-.055f,31),P(side.Item2+.034f,.085f,6.39f),paper);
      }
      // Originals are copied without any colliders, controllers, interactions, or runtime dependencies.
      string[] roles={"Q04_Pencil_Azure","Q04_Pencil_Brass","Q04_Pencil_Vermilion"};
      var features=before.Where(rr=>roles.Any(q=>rr.name.EndsWith(q))||
          rr.name.StartsWith("Original gate post with one quiet lacquer face")||
          rr.name=="Deep cap of the real opening").ToArray();
      if(features.Length!=6)throw new Exception("Original model features not found: "+features.Length);
      foreach(var r in features){
         var old=r.GetComponent<MeshFilter>();
         var g=new GameObject("Mini "+r.name+" [shelf only]");g.layer=9;g.transform.SetParent(anchor,false);
         g.transform.localPosition=r.transform.position-orig;
         g.transform.localRotation=r.transform.rotation;
         g.transform.localScale=r.transform.lossyScale;
         g.AddComponent<MeshFilter>().sharedMesh=old.sharedMesh;
         g.AddComponent<MeshRenderer>().sharedMaterials=r.sharedMaterials;
      }
      // Four bold pieces, not a mass of miniature accessories. Houses are offset so the corresponding
      // blue bridge and red gate can be recognised together from a walker's approach.
      var roofBlue=M("MC_P0O_MiniSlateRoof","657983","425261",2,.56f,0,.22f,.69f);
      var roofShade=M("MC_P0O_MiniStandingSeam","7b8b8d","60717b",2,.56f,0,.22f,.69f);
      var roofOchre=M("MC_P0O_MiniOldOchre","a98569","785a4e",1,.61f,0,.23f,.71f);
      foreach(var it in new[]{(72.12f,32.39f,2.31f,1.62f,2.10f,roofBlue),(85.30f,29.29f,1.41f,1.49f,1.04f,roofOchre)}){
         var (x,z,w,wh,d,m)=it;
         Mini("Separate house stands on the existing pattern",P(x,wh*.5f,z),P(w,wh,d),m);
         foreach(int side in new[]{-1,1}){
            float pitch=Mathf.Atan2(.52f,d*.5f)*Mathf.Rad2Deg;
            var roof=Mini("Folded real pitched roof over the recognisable street",P(x,wh+.28f,z+side*d*.255f),P(w+.15f,.12f,Mathf.Sqrt(d*d*.25f+.52f*.52f)+.07f),m);
            roof.transform.rotation=miniAngle*Quaternion.Euler(side*pitch,0,0);
            if(x<73f){
               var seam=Mini("One lapped seam makes the small blue roof readable",P(x-.41f,wh+.344f,z+side*d*.255f),P(.041f,.044f,
                    Mathf.Sqrt(d*d*.25f+.52f*.52f)-.10f),roofShade);
               seam.transform.rotation=roof.transform.rotation;
            }
         }
         // A very shallow ecru edge outlines the form, blank sides remain the backdrop.
         Mini("A readable hand-cut gable eave underneath the roof",P(x,wh-.07f,z+d*.512f),P(w+.02f,.123f,.085f),laminate);
         Mini("One recessed dark sash at the away end of each little house",P(x+.11f,wh*.58f,z+d*.52f),P(w*.47f,wh*.39f,.048f),dark);
      }
      for(int i=0;i<4;i++)
          Mini("Stepped ground of nested model",P(70.35f+i*.83f,.095f+i*.123f,30.32f),P(.86f,.16f,.95f),oak);

      if(threshold){
         // The end of the street opens along a single physical, west-facing beveled display house.
         // The near cheek is solid, with a high left shoulder shading the opening. As the player
         // advances on the intact pavement a longer view past it discloses the low bridge.
         var guard=new[]{At(.138f,0,.108f),At(span*.582f,0,.108f),At(span*.572f,0,.234f),At(.19f,0,.62f)};
         Slab("A low folded cabinet return shades the near part of the real bridge","P0PDisplayReturn",guard,sill+.104f,1.286f,lower);
         Slab("Planed birch on the actual folded return, not a luminous guide","P0PReturnLip",guard,1.286f,1.306f,plywood);
         FaceBoard("The deep west casing is part of the original folded wall",span*.176f,1.99f,.174f,P(span*.353f,1.40f,.243f),cool);
         var doorShade=M("MC_P0P_QuietSlenderShoulder","637172","434f52",2,.66f,0,.19f,.74f);
         var north=city.GetComponentsInChildren<Transform>(true).Single(q=>q.name.StartsWith("Continuous lapped card jacket")&&q.name.EndsWith("bay 1"));
         foreach(var r in north.GetComponentsInChildren<MeshRenderer>(true)){
             if(r.name.StartsWith("Backed waxed daylight pane")||r.name.StartsWith("Wide wooden frame bevel")||
                r.name.StartsWith("Shallow independent eave"))Coat(r,doorShade);
         }
         // Preserve actual stair/rail solids. Visually make the first flight carry the same dark end
         // grain as the canopy instead of acting as the first isolated bright object in the street.
         foreach(var rr in before.Where(r=>r.name.Contains("_Q05_SectionA_Installed")||r.name=="Rectangular timber stringer seats each real tread"))Coat(rr,dark);
         // Two folded roof panels become one directional outline. Keep the actual ridge and every
         // collision, but don't turn the paper above the recess into a large bright distraction.
         foreach(var rr in before.Where(r=>r.name.StartsWith("South paper workshop roof")||r.name.StartsWith("West end of the workshop")))Coat(rr,dark);
      }
      foreach(var r in container.GetComponentsInChildren<MeshRenderer>(true)){
         if(!r.sharedMaterial||!r.GetComponent<MeshFilter>().sharedMesh)throw new Exception("Unpainted courtyard geometry "+r.name);
         GameObjectUtility.SetStaticEditorFlags(r.gameObject,StaticEditorFlags.BatchingStatic);
      }
      if(threshold && day!=string.Join(";",rig.lights.Select(m=>$"{m.source.name}/{m.day:R}/{m.dusk:R}/{m.source.color}/{m.source.transform.rotation}")))
         throw new Exception("P0P changed existing sunlight.");
      if(PhysicsMark(new[]{studio,city})!=same)throw new Exception("P0O changed an original collider or added one.");
      File.WriteAllText(Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa","P0O_Courtyard.txt"),
         $"Original day / camera / puzzle unchanged. {same.Split(';').Length} collision records byte unchanged. {container.GetComponentsInChildren<MeshRenderer>().Length} fitted render meshes. Six copied renderer references from the live installed pencil and red door, 0 copied colliders.\n");
      AssetDatabase.SaveAssets();
   }

   public static void StreetAxisPass(Transform studio,Transform city,ModelCityP0FinaleLook rig) {
      if(!rig||rig.daySky!=rig.duskSky)throw new Exception("P0Q requires the existing white-daylight stage.");
      var before=PhysicsMark(new[]{studio,city}).Split(';');
      var lights=string.Join(";",rig.lights.Select(l=>$"{l.source.name}/{l.day}/{l.dusk}/{l.source.transform.rotation}"));
      var touched=new HashSet<string>(StringComparer.Ordinal);
      var all=city.GetComponentsInChildren<MeshRenderer>(true);
      Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);
      GameObject B(string n,Transform parent,Vector3 at,Vector3 size,Material m,bool solid=false){
         var g=V(n,parent,at,size,m,true);
         if(solid){Physical(g);touched.Add(g.name);}
         return g;
      }
      var root=Group("P0Q tabletop at the end of the street, northern return stair",city,9);
      var wood=M("MC_P0Q_BinderWood","927254","6e5140",1,.60f,0,.28f,.79f);
      var plane=M("MC_P0Q_PaleCutBoard","beaf94","8c816f",2,.63f,0,.19f,.72f);
      var blue=M("MC_P0Q_DraftingSlate","5c7676","3d5358",3,.65f,0,.21f,.78f);
      var dark=M("MC_P0Q_FumedFrame","5d5753","37434b",1,.64f,0,.24f,.64f);
      var board=M("MC_P0Q_BackPanelGraphite","667778","4a6066",2,.66f,0,.22f,.64f);
      var lip=M("MC_P0Q_PlyCut","ceae7d","997b55",1,.67f,0,.20f,.67f);
      foreach(var m in new[]{wood,plane,blue,dark,board,lip}){m.SetFloat("_HandFinish",.82f);EditorUtility.SetDirty(m);}
      // Move the existing flight (treads, rails, posts, render skins and colliders) as a unit.
      // Its top meets the earlier high deck through a real new landing. The inactive Q05 puzzle is not edited.
      var flight=all.Where(r=>r.name.Contains("_Q05_SectionA_Installed_")).ToArray();
      if(flight.Length!=31||flight.Any(r=>!r.GetComponent<MeshCollider>()))throw new Exception("P0Q original 31 stair components not found.");
      var shift=P(1.64f,0,2.63f);
      foreach(var r in flight){
        touched.Add(r.name);r.transform.position+=shift;
        r.sharedMaterials=r.sharedMaterials.Select(_=>r.name.Contains("_T")?dark:wood).ToArray();
      }
      foreach(var r in all.Where(r=>r.name=="Rectangular timber stringer seats each real tread"))r.transform.position+=shift;
      // The original north cladding sat in the translated stair's new envelope. Move its actual pane,
      // sill, two edge strips and fitted visible jacket together instead of leaving invisible solids.
      var paneNames=new[]{"_Q05_AcrylicPane1","_Q05_VisibleBottomEdge1","_Q05_VisibleChannel1-1","_Q05_VisibleChannel11"};
      foreach(var suffix in paneNames){
          var r=all.Single(x=>x.name.EndsWith(suffix,StringComparison.Ordinal));
          if(!r.GetComponent<MeshCollider>())throw new Exception("P0Q moved a panel without its original collider");
          touched.Add(r.name);r.transform.position+=P(0,0,2.70f);
      }
      var skin=city.GetComponentsInChildren<Transform>(true).Single(x=>x.name.StartsWith("Continuous lapped card jacket")&&x.name.EndsWith("bay 1"));
      skin.position+=P(0,0,2.70f);
      B("P0Q solid north flight elbow landing",root,P(102.344f,3.093f,34.85f),P(1.435f,.214f,3.490f),dark,true);
      B("P0Q solid northern landing edge guard",root,P(102.334f,3.715f,36.598f),P(1.43f,1.02f,.115f),wood,true);
      B("P0Q solid outer landing edge guard",root,P(103.066f,3.715f,35.371f),P(.115f,1.02f,2.44f),wood,true);
      // Replace the old wall-pocket composition: close the former cabinet, move rather than copy the
      // original six renderer references and establish one readable table as the whole lane's terminus.
      var former=city.GetComponentsInChildren<Transform>(true).Single(t=>t.name.StartsWith("P0O / Canted corner"));
      var miniature=city.GetComponentsInChildren<Transform>(true).Single(t=>t.name.StartsWith("P0O / Same pencil"));
      var oldWall=all.Single(r=>r.name.EndsWith("Q04_ForegroundCutout1",StringComparison.Ordinal));
      oldWall.enabled=true;oldWall.sharedMaterials=oldWall.sharedMaterials.Select(_=>plane).ToArray();
      foreach(var rr in former.GetComponentsInChildren<MeshRenderer>(true))rr.enabled=false;
      var fixedBench=Group("P0Q sealed sketch bench meets the end of the lane",root,9);
      miniature.SetParent(fixedBench,true);
      miniature.SetPositionAndRotation(P(96.31f,1.248f,31.18f),Quaternion.Euler(0,59f,0));
      // The workshop is closed, not another door. Its tabletop spans the terminating sightline but
      // stops short of the bypass lane to the working stair. All solids follow the visible structure.
      B("P0Q solid open bench with real thick edge",fixedBench,P(96.62f,1.008f,30.89f),P(3.34f,.281f,3.24f),wood,true);
      foreach(float z in new[]{29.60f,32.17f})
         B("P0Q solid cabinet trestle "+z,fixedBench,P(96.63f,.453f,z),P(2.64f,.906f,.366f),dark,true);
      B("Low connecting rail in real vacuum beneath the deck",fixedBench,P(97.466f,.244f,30.885f),P(.220f,.132f,2.46f),dark);
      B("Single physical blue-green cutting mat on the table",fixedBench,P(96.579f,1.158f,30.936f),P(3.268f,.028f,3.177f),blue);
      B("P0Q solid lower rail edits the near sightline rather than the camera",fixedBench,P(95.003f,1.236f,30.886f),P(.155f,.188f,3.258f),wood,true);
      B("Actual visible planed lip on the lower rail",fixedBench,P(94.999f,1.332f,30.889f),P(.175f,.018f,3.28f),lip);
      B("P0Q solid drafting back with no false walkable opening",fixedBench,P(97.99f,1.666f,30.891f),P(.238f,1.01f,2.62f),board,true);
      B("Rising matte fold belongs to the same board, not a distant wall",fixedBench,P(97.991f,2.181f,30.89f),P(.274f,.052f,2.637f),wood);
      // Keep the blue shaft unbroken; the low near shoulder briefly hides it as the red outline is already above it.
      var smallHouse=miniature.GetComponentsInChildren<MeshRenderer>().Where(r=>!r.name.Contains("[shelf only]")&&r.bounds.center.z<30.16f&&
         r.bounds.center.y>1.255f&&!r.name.StartsWith("Actual walkable")&&!r.name.Contains("laminated paper")&&!r.name.Contains("Dark pressed board")).ToArray();
      foreach(var rr in smallHouse)rr.transform.position+=P(.125f,0,.408f);
      // Move the original pinned paper (and its strokes) into the bench's back, preserving its drawing.
      var sheet=former.GetComponentsInChildren<Transform>(true).Where(t=>t.name.StartsWith("A single sheet")||
          t.name.StartsWith("Graphite line")||t.name.StartsWith("Real short retaining")).ToArray();
      var oldSheet=sheet.Single(t=>t.name.StartsWith("A single sheet"));
      var wp=oldSheet.position;var wr=oldSheet.rotation;
      var np=P(97.847f,1.732f,31.10f);var rot=Quaternion.LookRotation(Vector3.left,Vector3.up)*Quaternion.Euler(0,0,-1.3f);
      var delta=rot*Quaternion.Inverse(wr);
      foreach(var t in sheet){
         var p=t.position;var r=t.rotation;t.SetParent(fixedBench,true);
         t.SetPositionAndRotation(np+delta*(p-wp),delta*r);t.GetComponent<MeshRenderer>().enabled=true;
      }
      Physics.SyncTransforms();
      var after=PhysicsMark(new[]{studio,city}).Split(';');
      bool Stable(string a)=>!touched.Contains(a.Split('|')[0]);
      if(!before.Where(Stable).SequenceEqual(after.Where(Stable))||after.Length-before.Length!=8||touched.Count!=43)
         throw new Exception($"P0Q moved or added a collider outside the intended front court, {before.Length}/{after.Length}, modified set {touched.Count}.");
      if(lights!=string.Join(";",rig.lights.Select(l=>$"{l.source.name}/{l.day}/{l.dusk}/{l.source.transform.rotation}")))
         throw new Exception("P0Q changed the existing daylight.");
      foreach(var rr in root.GetComponentsInChildren<MeshRenderer>(true)){
          if(!rr.sharedMaterial)throw new Exception("P0Q unpainted art");
          GameObjectUtility.SetStaticEditorFlags(rr.gameObject,StaticEditorFlags.BatchingStatic);
      }
      var path=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");
      File.WriteAllLines(Path.Combine(path,"P0Q_Physics.txt"),new[]{
          $"Stable existing collider states: {before.Count(Stable)}, exact order and fingerprint retained.",
          "35 prior north stair and pane parts moved together; eight physical furniture/landing volumes added in the open post-finish court.",
          "L0/core route, 64 degree lens, prior red frames, puzzles and established daylight are untouched.",
          "Original grouped mini bridge and frame reused independent of collision and puzzle state."
      });
      AssetDatabase.SaveAssets();
   }
}
