using System;
using System.IO;
using System.Linq;
using UnityEngine;

public sealed partial class ModelCityQ056
{
    bool P4RFilm=>Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p4r-film")>=0;
    void P4RWorkingView(string qa,P3LSheetProofFrames f,string tag){
       if(!P4RFilm)return;
       var v=beyond.exactStudio.parent.GetComponentsInChildren<ModelCityFinaleMatchedWorkshop>(true).Single();
       // Retest the old paper witness in isolation, then restore the actual new
       // registered vellum for the independently gated P4S photo.
       var newer=P4SFilm?P4SReal():null;
       if(newer)newer.PrintForQA(false);
       var a=P4HProps();var secondary=beyond.exactStudio.GetComponentsInChildren<MeshRenderer>(true).Where(g=>g.name.StartsWith("SM_MC_L0_G01_A_Jamb",StringComparison.Ordinal)||g.name=="SM_MC_L0_G01_A_Lintel").ToArray();
       EndNeed(secondary.Length==3,"P4R measures the retained real interior frame separately");var feet=Body.position;var eye=Eyes.transform.position;var r=Eyes.transform.rotation;
       try{
          for(int k=0;k<3;k++){
             v.Use(k);f.Still(Path.Combine(qa,$"p4r-finale-{tag}-{k}.jpg"));
             int roof=f.Mask(v.roof),small=f.Mask(v.small),rule=f.Mask(v.rule),paper=f.Mask(v.drawing),fold=f.Mask(v.fold);
             int exposed=f.Mask(v.cut),inner=f.MaskTogether(secondary);
             int chair=f.MaskTogether(new[]{a.seat,a.chair}),lower=f.Mask(a.floor),desk=f.MaskTogether(a.desk),door=f.MaskTogether(a.door);
             File.AppendAllText(Path.Combine(qa,"p4r-finale.txt"),FormattableString.Invariant(
                 $"{tag}|{k}|{feet:F5}|{eye:F5}|{Body.eulerAngles.y:F3}|{Eyes.transform.localEulerAngles.x:F3}|{chair}|{lower}|{desk}|{door}|{roof}|{small}|{rule}|{paper}|{fold}|{exposed}|{inner}\n"));
          }
       }finally{v.Use(1);if(newer)newer.PrintForQA(true);}
       EndNeed(f.Fov==64&&Vector3.Distance(feet,Body.position)<.00012f&&Vector3.Distance(eye,Eyes.transform.position)<.00012f&&Quaternion.Angle(r,Eyes.transform.rotation)<.003f,
          "P4R all variants sample the identical true 64 degree first person pose");
    }
    void P4RPhysicalContinuations(string qa,P3LSheetProofFrames film){
       if(!P4RFilm)return;
       const float dt=1f/48f;
       var start=Body.position;int falls=beyond.Falls,steps=0;float max=0,length=0f,ang=0f;
       var trace=new System.Collections.Generic.List<string>{"leg,step,body,yaw,pitch,advance,support"};
       string Support(){
          if(!Physics.Raycast(Body.position+Vector3.up*.74f,Vector3.down,out var h,1.12f,1<<ModelCityBeyond.ArtLayer,QueryTriggerInteraction.Ignore))return "none";
          if(h.transform==beyond.mat)return "outer-mat";
          var name=h.transform.name;
          if(name=="First traversable paper edge"||name=="Second traversable paper edge")return "old-threshold";
          if(name=="Ply edge top, exposed just below the original room floor"||name=="SM_MC_L0_StudioFloor")return "old-studio-floor";
          return name;
       }
       void Look(float yaw,float pitchGoal){
          var a=Body.eulerAngles.y;var t=Mathf.MoveTowardsAngle(a,yaw,96f*dt);ang=Mathf.Max(ang,Mathf.Abs(Mathf.DeltaAngle(a,t))/dt);
          RegisterAim(t,Mathf.MoveTowards(pitch,pitchGoal,62f*dt));
       }
       void Walk(string leg,Vector3 dst,float yaw,float down,bool video){
          int i=0;
          for(;i<1050;i++){
             var d=dst-Body.position;d.y=0;if(d.magnitude<.052f)break;
             var a=Body.position;Look(yaw,down);Step(d.normalized*Mathf.Min(.72f,d.magnitude*8.7f),dt);
             float delta=Vector3.Distance(a,Body.position);max=Mathf.Max(max,delta);length+=delta;steps++;
             string support=Support();EndNeed(support=="outer-mat"||((leg=="inside"||leg=="outside")&&(support=="old-threshold"||support=="old-studio-floor")),"P4R preserve original physical mat, threshold and workshop floor under ordinary step "+Body.position.ToString("F4")+" "+support);
             trace.Add(FormattableString.Invariant($"{leg},{steps},\"{Body.position:F5}\",{Body.eulerAngles.y:F3},{pitch:F3},{delta:F5},{support}"));
             if(video&&i%2==0)film.Frame();
          }
          EndNeed(i<1050&&max<.108f&&falls==beyond.Falls&&Mathf.Abs(Body.position.y-dst.y)<.14f,
             "P4R ordinary route no falling or replacement movement "+dst.ToString("F4")+" from final feet "+Body.position.ToString("F5")+" steps "+i);
       }
       // The old genuine two-beat capture is already recorded and written.
       // Continue on that exact walking sequence without replay, a cut or a snap.
       P4RWorkingView(qa,film,"return-starts-at-the-old-second-look");P4SReadExterior(qa,film,"old-second-look");
       if(P4SFilm){
           Walk("center",VEnd(-5.78f,-.24f,-12.13f),22f,14f,true);
           P4SReadExterior(qa,film,"center-still-outside-door");
       }
       Walk("center",VEnd(-5.18f,-.24f,-10.73f),22f,5f,true);
       P4RWorkingView(qa,film,"center-paper-becomes-a-seam");
       Walk("center",VEnd(-4.58f,-.24f,-8.80f),20f,4f,true);
       Walk("center",VEnd(-3.67f,-.24f,-6.60f),17f,3f,true);
       P4RWorkingView(qa,film,"center-the-actual-old-roof");
       // Follow the old genuine paper sill, walk through the existing hinged door,
       // and keep going far enough to see what is actually on the original table.
       Walk("inside",VEnd(-3.54f,-.24f,-8.10f),30f,5f,true);
       Walk("inside",VEnd(-1.61f,-.24f,-8.06f),5f,4f,true);
       Walk("inside",VEnd(-1.59f,-.24f,-6.42f),352f,6f,true);
       Walk("inside",VEnd(-1.61f,-.04f,-4.19f),347f,12f,true);
       Walk("inside",VEnd(-1.78f,-.04f,-2.89f),334f,26f,true);
       P4RWorkingView(qa,film,"inside-same-unfinished-work");P4SReadExterior(qa,film,"inside-after-the-old-red-door");
       for(int j=0;j<24;j++){Look(334,26);Step(Vector3.zero,dt);if(j%2==0)film.Frame();}
       ModelCitySound.End();
       // Independent supported westward approach to avoid selecting a single camera. The
       // same old mat supports every step back to the common divergence and forward again.
       Walk("outside",VEnd(-1.61f,-.04f,-4.19f),198f,9f,false);
       Walk("outside",VEnd(-1.61f,-.24f,-8.06f),210f,9f,false);
       Walk("outside",VEnd(-3.54f,-.24f,-8.10f),260f,6f,false);
       Walk("return-center",VEnd(-3.67f,-.24f,-6.60f),215f,4f,false);
       Walk("return-center",VEnd(-4.63f,-.24f,-8.86f),26f,5f,false);
       Walk("return-center",VEnd(-5.22f,-.24f,-10.75f),26f,5f,false);
       Walk("return-center",start,25f,6f,false);
       if(P4SFilm){
           Walk("west",VEnd(-6.17f,-.24f,-12.06f),24f,14f,false);
           P4SReadExterior(qa,film,"west-still-outside-door");
       }
       Walk("west",VEnd(-5.89f,-.24f,-10.67f),31f,6f,false);
       P4RWorkingView(qa,film,"offset-paper-becomes-a-seam");
       Walk("west",VEnd(-5.40f,-.24f,-8.79f),32f,5f,false);
       Walk("west",VEnd(-5.06f,-.24f,-6.81f),28f,4f,false);
       P4RWorkingView(qa,film,"offset-the-actual-old-roof");
       Walk("return-west",VEnd(-5.43f,-.24f,-8.84f),23f,6f,false);
       Walk("return-west",VEnd(-5.89f,-.24f,-10.67f),23f,6f,false);
       Walk("return-west",start,22f,6f,false);
       File.WriteAllLines(Path.Combine(qa,"p4r-continuous-supported-steps.csv"),trace);
       File.WriteAllText(Path.Combine(qa,"p4r-continuity.txt"),FormattableString.Invariant(
          $"PASS: {steps} ordinary supported solver steps across center and west approaches including true return, total {length:F3} m; dominant step {max:F5}m and ordinary head turn <= {ang:F2}deg/s. Same old mat and no changed falls. No player camera guide.\n"));
    }
}
