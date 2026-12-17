using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static partial class ModelCityHeroArt {
   public static void DaylightPass(Transform studio,Transform city,ModelCityP0FinaleLook rig,bool buildCanopy){
      if(!rig)throw new Exception("P0L requires the previous finale.");
      var physics=PhysicsMark(new[]{studio,city});
      // A daylight material hierarchy, not a separate exposure setting or a night-to-day effect.
      Color C(string hex)=>Hex(hex);
      rig.daySky=rig.duskSky=C("a3b9cb");rig.dayEquator=rig.duskEquator=C("7d827f");
      rig.dayGround=rig.duskGround=C("555a66");rig.dayClear=rig.duskClear=C("bac5c7");
      var win=rig.windows.ToArray();
      foreach(int i in Enumerable.Range(0,win.Length)){
         var r=win[i].panel;
         if(!r)continue;
         bool near=r.name.StartsWith("Studio"); var p=r.bounds.center;
         string tint=near?(r.name.StartsWith("Studio exterior")?"a9bdc4":"a7bec6"):
                      (p.x<0?"9ab4c3":p.z>95?"becacd":"b4c3c9");
         win[i].day=win[i].dusk=C(tint);
      }
      rig.windows=win;
      var mixes=rig.lights.ToArray();
      foreach(int i in Enumerable.Range(0,mixes.Length)){
         var l=mixes[i].source;
         if(!l)continue;
         var f=l.name;
         float amount=f switch{
            "P0 daylight"=>.87f,
            "Studio window late-afternoon sunlight"=>.83f,
            "Studio model table warm pool"=>.47f,
            "Studio weak bounce below glazed panel"=>.43f,
            "Macro drafting light reaches model near second gap"=>.31f,
            "Pencil cross section window bounce"=>.50f,
            "Actual desk lamp with cream beam"=>.79f,
            "Cool workshop window skims the physical pencil"=>.46f,
            "Warm side of the real red frame"=>.38f,
            "Evening roof and exterior stair surface"=>.47f,
            "Blue air behind the near bank"=>.41f,
            "Reflected cobalt on occupied frontages"=>.38f,
            "Small built-in work lamp shapes the bay edge"=>.18f,
            "Unfinished tower's opal lamp warms the sill"=>.14f,
            "Red roof reflects into the lower workshop floor"=>.21f,
            "P0K pale daylight falls across the distant quarter"=>.50f,
            "P0K real low light on near shop frame"=>.29f,
            "P0K soft sidelight at end of the arch bay"=>.26f,
            _=>mixes[i].day*.85f
         };
         if(f=="P0 daylight"){l.color=C("ffeacd");l.transform.rotation=Quaternion.Euler(39,145,0);l.shadowStrength=.82f;}
         if(f=="Studio window late-afternoon sunlight"){l.color=C("ffe8c6");l.transform.rotation=Quaternion.Euler(36,149,0);l.shadowStrength=.84f;}
         if(f=="Macro drafting light reaches model near second gap")l.color=C("ffeecc");
         if(f=="Cool workshop window skims the physical pencil")l.color=C("d7e8ee");
         if(f=="Evening roof and exterior stair surface")l.color=C("ffdbab");
         if(f=="Unfinished tower's opal lamp warms the sill"||f=="Small built-in work lamp shapes the bay edge")l.color=C("d1a774");
         mixes[i].day=mixes[i].dusk=amount;
      }
      rig.lights=mixes;
      var all=city.GetComponentsInChildren<MeshRenderer>(true);
      var studioAll=studio.GetComponentsInChildren<MeshRenderer>(true);
      var mutedLamp=SoftPanel("MC_P0L_TungstenInDaylight","cca989");
      foreach(var r in all.Where(q=>q.name=="Downward-facing opal under baffle"||q.name=="Shaded mica pane below the ceiling"))r.sharedMaterial=mutedLamp;
      var restingPaper=M("MC_P0L_ModelPaperInSun","d0b797","a58f73",2,.68f,0,.27f,.87f);
      var birch=M("MC_P0L_LaminatedBirch","b7a184","8f755e",1,.66f,0,.34f,.87f);
      var under=M("MC_P0L_ShadeDarkOak","7a6552","54473f",1,.72f,0,.32f,.85f);
      var cut=M("MC_P0L_UndyedCutCard","c6ab83","aa8868",1,.70f,0,.35f,.83f);
      var grain=M("MC_P0L_DeckOxide","8c755e","65594c",1,.66f,0,.39f,1.0f);
      var steel=M("MC_P0L_SquaringRulePewter","68797b","46555a",5,.64f,.2f,.28f,.84f);
      var canvas=M("MC_P0L_BrushShadowBlue","80979e","586e73",2,.60f,0,.25f,.735f);
      var edge=M("MC_P0L_JointBedCork","887061","5c4d49",2,.65f,0,.24f,1.0f);
      var felt=M("MC_P0L_CuttingMatSat","697e78","4a6763",2,.66f,0,.22f,.85f);
      var brass=M("MC_P0L_QuietPinBrass","ab8961","795f43",5,.62f,.23f,.37f,.74f);
      foreach(var m in new[]{restingPaper,birch,under,cut,grain,steel,canvas,edge,felt,brass}){
        m.SetFloat("_HandFinish",.90f);EditorUtility.SetDirty(m);
      }
      Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);
      void Coat(Renderer r,Material m)=>r.sharedMaterials=r.sharedMaterials.Select(_=>m).ToArray();
      GameObject B(string n,Transform root,Vector3 at,Vector3 size,Material m)=>V(n,root,at,size,m,true);
      void Inlay(string tag,Transform parent,Vector3 at,Vector3 size,Material mat)=>NoShadow(V(tag,parent,at,size,mat));
      foreach(var r in all.Where(r=>r.name.StartsWith("Whole layer exposed")||r.name.StartsWith("Model builders' varnished end"))){Coat(r,birch);}
      foreach(var r in all.Where(q=>q.name=="Full scale model desk - lowered presentation sheet"))Coat(r,grain);
      foreach(var r in all.Where(q=>q.name.StartsWith("Desk stack broken depth")||q.name.Contains("Mat kraft-triangle strip")))Coat(r,restingPaper);
      foreach(var r in studioAll.Where(q=>q.name=="Studio thick tiger oak model-table apron"))Coat(r,under);
      var cityRoot=Group("P0L / Workbench sunlight and clipped street",city,9);
      if(buildCanopy){
        // Two breaks of the motif in the same journey: the open cut at shoulder width, then shelter.
        // The setback starts on the existing east display platform. No decor is in the original walking lens below y=2.92.
        var hood=Group("P0L Shallow loading canopy over the actual forecourt path",cityRoot,9);
        const float front=83.92f,back=86.56f;
        const float zLow=29.11f,zHigh=34.15f;
        const float lower=3.035f,higher=3.56f;
        float span=zHigh-zLow;
        float dz=span/7f;
        float slope=-Mathf.Atan2(higher-lower,span)*Mathf.Rad2Deg;
        // Stagger actual shaped pale ply outside, dark underside inside. Leave two small real gaps to split the daylight.
        for(int i=0;i<7;i++){
           float z=zLow+dz*(i+.5f),y=Mathf.Lerp(lower,higher,(i+.5f)/7f);
           if(i==1||i==5){
              var slit=B("Short continuation leaves an honest narrow daylight slot "+i,hood,P((front+back)*.5f,y,z+.147f),
                        P(back-front+.13f,.108f,dz-.329f),birch);
              slit.transform.rotation=Quaternion.Euler(slope,0,0);
              continue;
           }
           var g=B("Real overlapping roof of the model workshop "+i,hood,P((front+back)*.5f,y,z),
                  P(back-front+.185f,.116f,dz-.024f),i%2==0?birch:restingPaper);
           g.transform.rotation=Quaternion.Euler(slope,0,0);
           var edge0=B("Visible end grain shadow before the loading door "+i,hood,P(front-.103f,y-.031f,z),
                  P(.086f,.119f,dz-.041f),cut);
           edge0.transform.rotation=g.transform.rotation;
           var line=B("Rolled weather edge of such sectional plywood "+i,hood,P(front-.141f,y+.012f,z),
                  P(.023f,.073f,dz-.064f),under);
           line.transform.rotation=g.transform.rotation;
        }
        foreach(var x in new[]{front+.06f,front+.66f,(front+back)*.5f,back-.65f,back-.15f}){
            Rod("Dark cantilever batten over actual path "+x,hood,P(x,lower-.060f,zLow-.093f),P(x,higher-.060f,zHigh+.03f),.095f,under);
        }
        B("Long brown stitched edge only on existing wall side",hood,P((front+back)*.5f,higher-.14f,zHigh),P(back-front+.06f,.166f,.176f),under);
        B("Bridge-facing drip profile pulled from cut geometry",hood,P((front+back)*.5f,lower-.051f,zLow-.02f),P(back-front+.11f,.163f,.118f),cut);
        foreach(var x in new[]{84.05f,85.81f}){
           // North supports have their base in the original high building, not the path.
           B("Short binder-wood outer post sits inside the north facade",hood,P(x,1.69f,34.53f),P(.171f,3.38f,.24f),under);
           Rod("Dark knees meet inside the same closed side",hood,P(x,2.59f,34.46f),P(x,3.36f,33.53f),.073f,birch);
           Cyl("Batten fastener with true pin face",hood,P(x,3.35f,34.386f),P(.081f,.024f,.081f),brass,Quaternion.Euler(90,0,0));
        }
        var benchSide=Group("P0L Visible layers of the display plinth",cityRoot,9);
        foreach(int s in new[]{-1,1}){
           float x=s<0?74.124f:81.877f;
           float q=s<0?-1:1;
           // Paper blocks below the actual walking plane, stop on either side of the original pencil notch.
           foreach(var z in new[]{27.69f,34.05f}){
              float w=z<31?3.57f:4.17f;
              B("Pierced dark oak substrate beside the actual clip",benchSide,P(x+q*.041f,-.458f,z),P(.065f,.885f,w),edge);
              B("Same angled paper laminate not paint on a far wall",benchSide,P(x+q*.013f,-.265f,z),P(.031f,.043f,w-.082f),cut);
              B("Hard pale lip from handling",benchSide,P(x+q*.0037f,-.046f,z),P(.013f,.053f,w-.092f),birch);
              B("Dark book-binder's fold between two sheets",benchSide,P(x+q*.014f,-.83f,z),P(.031f,.058f,w-.075f),under);
           }
        }
        // Outer courtyard bench is not one giant flat background; physical layered drawing sheets restore human scale.
        var spread=Group("P0L Overscale drafting objects around the model not on the main route",cityRoot,9);
        foreach(var t in new[]{(79.67f,42.24f,14.3f,6.45f,-7f),(87.9f,44.4f,11.3f,6.31f,11f),(98.49f,13.21f,17.1f,7.4f,-13f)}){
           var panel=B("Cut mat under the surrounding work",spread,P(t.Item1,-5.24f,t.Item2),P(t.Item3,.217f,t.Item4),t.Item2<30?felt:restingPaper);
           panel.transform.rotation=Quaternion.Euler(0,t.Item5,0);
           var edgeFold=B("Scrolled offset corner along a pass-through",spread,P(t.Item1+.18f,-5.104f,t.Item2+t.Item4*.439f),
                                     P(t.Item3*.79f,.082f,.21f),cut);
           edgeFold.transform.rotation=panel.transform.rotation;
        }
        var tube=Group("3D rolled plan rests on the table, daylight witness",spread,9);
        Cyl("Visible cardboard tube under its clamp",tube,P(91.5f,-4.62f,41.22f),P(1.98f,6.43f,1.65f),restingPaper,Quaternion.Euler(0,6,87));
        Cyl("Actual raised stopper at the end",tube,P(85.11f,-4.285f,41.27f),P(2.05f,.111f,1.89f),cut,Quaternion.Euler(0,6,87));
        Cyl("Interior spool concentric edge",tube,P(85.03f,-4.275f,41.24f),P(1.11f,.101f,1.05f),edge,Quaternion.Euler(0,6,87));
        foreach(var y in new[]{-4.53f,-4.40f})Inlay("Muted plan-registration mark",spread,P(88.2f,y,40.313f),P(1.33f,.012f,.027f),canvas);
        var folio=Group("P0L fat parchment portfolio beneath the distant city model",spread,9);
        for(int i=0;i<6;i++){
            var o=B("Visible broad folded section of tracing paper "+i,folio,P(92.52f+.39f*i,-5.207f+.194f*i,46.83f+i*.279f),
                 P(17.316f-i*.587f,.167f,14.27f-i*.481f),i==0?canvas:i==5?restingPaper:birch);
            o.transform.rotation=Quaternion.Euler(0,8.5f+i*.91f,0);
        }
        B("Wide portfolio clip resting outside the playable model",folio,P(97.29f,-4.160f,41.83f),P(4.92f,.411f,1.57f),steel);
        // Tactile joinery belongs to two already-solid ends of the covered court.
        // Layered butt ends remain out of the walking lane: x skins are thin, and z extents follow the mesh.
        var endBlock=Group("P0L two load-bearing end grain cheeks",cityRoot,9);
        var existingEnds=new[]{all.Single(r=>r.name.EndsWith("StreetMass09")),all.Single(r=>r.name.EndsWith("Q04_ForegroundCutout0"))};
        foreach(var rr in existingEnds){
           var bounds=rr.bounds;float x=bounds.min.x-.020f;
           var c=bounds.center;float z=bounds.size.z,y=bounds.size.y;
           V("Deep blue wooden cheeks fitted to real street wall",endBlock,P(x,y*.501f,c.z),P(.078f,y*.982f,z-.033f),c.z>31?canvas:felt,true);
           V("Plywood shoulder concave base behind new eave",endBlock,P(x-.011f,.174f,c.z),P(.113f,.325f,z-.041f),under,true);
           V("Bearing head joins to a daylight sheet",endBlock,P(x-.015f,y-.166f,c.z),P(.148f,.142f,z+.025f),birch,true);
           foreach(int edgeN in new[]{-1,1}){
              float ez=c.z+edgeN*(z*.411f);
              V("Side of the actual wall corner shows end grain",endBlock,P(x-.043f,y*.52f,ez),P(.063f,y*.836f,.077f),cut,true);
           }
           var sign=c.z>31?-1:1;
           Rod("Exposed wooden diagonal braces only on the closed end",endBlock,
               P(x-.074f,.43f,c.z-sign*z*.34f),P(x-.078f,y*.816f,c.z+sign*z*.37f),.064f,under);
           for(int slat=0;slat<5;slat++){
             float h=.48f+slat*.269f;
             if(h>y-.46f)break;
             Inlay("Quiet glue seams across fitted old ends "+slat,endBlock,P(x-.064f,h,c.z),P(.009f,.019f,z*.825f),under);
           }
        }
        // Two low shifted sheets rest on the off-route table. Visible in daylight as next scale cue,
        // without the sharp high profile that was rejected in the previous candidate.
        var fold=Group("P0L layered samples beside the assembled model",spread,9);
        for(int i=0;i<4;i++){
           var sample=B("Low neutral card sample with a touched edge "+i,fold,P(92.06f+i*.62f,-4.899f+i*.417f,20.88f+i*.29f),P(11.26f-i*.64f,.391f,8.11f-i*.44f),i%2==0?canvas:restingPaper);
           sample.transform.rotation=Quaternion.Euler(0,-12f+2.95f*i,0);
        }
        B("Clip holds the far lip of the model-paper stack",fold,P(97.14f,-3.164f,20.80f),P(.82f,.39f,2.16f),under);
        // Flush, open threshold band replaces cool patchwork. Pin holes placed along stable panel seams only.
        var cutmarks=Group("P0L Bench assembly responds with a real joined pavement",cityRoot,9);
        for(int i=0;i<7;i++){
           float x=82.48f+i*.507f;
           foreach(int zSide in new[]{-1,1}){
              float z=31+zSide*(.92f+(i%2)*.103f);
              V("Hand-cut lining follows real east path "+i+" "+zSide,cutmarks,
                  P(x,.011f,z),P(.493f,.017f,.146f),i%4==0?birch:edge,true);
              Cyl("Small tool pin in the board seam",cutmarks,P(x+.183f,.023f,z),P(.039f,.006f,.039f),brass,Quaternion.identity);
           }
        }
        foreach(var r in cityRoot.GetComponentsInChildren<MeshRenderer>(true))
           GameObjectUtility.SetStaticEditorFlags(r.gameObject,StaticEditorFlags.BatchingStatic);
      }
      rig.SetStage(0,true);
      // All runtime end states must have exactly the same sunlight; the stage still only animates the real pencil.
      if(rig.daySky!=rig.duskSky||rig.dayEquator!=rig.duskEquator||rig.dayGround!=rig.duskGround||
         rig.windows.Any(w=>w.day!=w.dusk)||rig.lights.Any(l=>l.day!=l.dusk))throw new Exception("P0L has a game-state lighting change.");
      if(PhysicsMark(new[]{studio,city})!=physics)throw new Exception("P0L changed original collider data.");
      var path=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa","P0L_Daylight.txt");
      File.WriteAllText(path,$"P0L same daylight before and after stage changes: {rig.windows.Length} actual window surfaces, {rig.lights.Length} calibrated light sources, all day/milestone values identical; pencil animation otherwise unchanged. Build canopy={buildCanopy}; {cityRoot.GetComponentsInChildren<MeshRenderer>().Length} new built details. Existing {physics.Split(';').Length} collision records unchanged. No grading overlay or camera override.\n");
      AssetDatabase.SaveAssets();
   }
}
