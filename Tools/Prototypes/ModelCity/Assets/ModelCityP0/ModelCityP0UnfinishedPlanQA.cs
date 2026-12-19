using System;
using System.IO;
using UnityEngine;

public sealed partial class ModelCityP0 {
    bool P3RDayOneProof=>Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p3r-film")>=0;
    static MeshRenderer P3RMesh(string n)=>GameObject.Find(n).GetComponent<MeshRenderer>();
    static Vector3 P3R(float x,float y,float z)=>new(x,y,z);
    static void P3RNeed(bool a,string why){if(!a)throw new InvalidOperationException("P3R same torn plan: "+why);}
    void P3RAim(Vector3 forward,float fraction=1){
       var direction=forward-playerCamera.transform.position;
       var yaw=Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg;
       var tilt=-Mathf.Atan2(direction.y,new Vector2(direction.x,direction.z).magnitude)*Mathf.Rad2Deg;
       Body.rotation=Quaternion.Euler(0,Mathf.LerpAngle(Body.rotation.eulerAngles.y,yaw,fraction),0);
       playerCamera.transform.localRotation=Quaternion.Euler(Mathf.LerpAngle(playerCamera.transform.localEulerAngles.x,Mathf.Clamp(tilt,-64,62),fraction),0,0);
    }
    void P3RDeskFilm(string folder,Action install){
       if(!P3RDayOneProof){install();return;}
       float playerY=Body.position.y;
       var rot=Body.rotation;var eye=playerCamera.transform.localRotation;
       var a=P3RMesh("P3R torn desk original west");var b=P3RMesh("P3R torn desk original east");
       var aa=P3RMesh("P3R in the torn street west");var bb=P3RMesh("P3R in the torn street east");
       var paper=P3RMesh("P3R one foundation drawing across the actual three work stations");
       bool Matched(MeshRenderer small,MeshRenderer large)=>
           small.GetComponent<MeshFilter>().sharedMesh==large.GetComponent<MeshFilter>().sharedMesh&&
           small.sharedMaterials[0]==large.sharedMaterials[0]&&
           Mathf.Abs(large.transform.lossyScale.x/small.transform.lossyScale.x-50f)<.003f;
       P3RNeed(Zone==0&&State.stage==9&&Matched(a,aa)&&Matched(b,bb),"bench and both canyon halves must use actual same mesh, materials and exact 1:50");
       var at=Body.position;ModelCitySound.Begin("p3r-desk",24);
       using(var cap=new P3LSheetProofFrames(playerCamera,Path.Combine(folder,"movie-p3r-desk"))){
         try{
           P3RAim(P3R(-36.15f,1.01f,2.32f));
           int ps=cap.Mask(paper);
           cap.Still(Path.Combine(folder,"p3r-native-one-worktable.jpg"));
           for(int i=0;i<20;i++)cap.Frame();
           var aim=P3R(-35.316f,1.027f,2.343f);
           for(int i=0;i<24;i++){P3RAim(aim,.15f);cap.Frame();}
           P3RAim(aim);
           int wa=cap.Mask(a),eb=cap.Mask(b);
           cap.Still(Path.Combine(folder,"p3r-native-desk-cut.jpg"));
           for(int i=0;i<13;i++)cap.Frame();
           install();
           for(int i=0;i<16;i++)cap.Frame();
           P3RNeed(Body.position==at&&Body.position.y==playerY&&State.stage==10&&ps>=1400&&wa>=40&&eb>=40,
              $"must see real desk and both miniature banks from natural reach {ps} / {wa} / {eb}");
           File.WriteAllText(Path.Combine(folder,"p3r-desk-native.txt"),$"PASS: exact common meshes and surface materials, west and east, at 1:50. At the true stage-9 workbench standing position paper {ps} px, torn west {wa} px, east {eb} px after ordinary look. Same original pencil install succeeds at stage 10; no change to feet or camera options.\n");
         } finally {
           Body.rotation=rot;playerCamera.transform.localRotation=eye;ModelCitySound.End();
         }
       }
    }
    void P4ABanks(string folder,P3LSheetProofFrames cap,string name)
    {
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p4a-film")<0)return;
        int west=cap.Mask(P3RMesh("P4A real west torn card core with continued graphite"))+cap.Mask(P3RMesh("P4A west original lead trace"));
        int east=cap.Mask(P3RMesh("P4A real east torn card core with continued graphite"))+cap.Mask(P3RMesh("P4A east original lead trace"));
        cap.Still(Path.Combine(folder,"p4a-canyon-"+name+".jpg"));
        File.AppendAllText(Path.Combine(folder,"p4a-canyon-eyes.txt"),$"{name}: real cut and graphite {west}/{east}px at {Body.position:F4}.\n");
        if(name=="without-pencil")P3RNeed(east>140&&west>120,"discrete markings show both actual separate banks without support: "+west+"/"+east);
        if(name=="look-back")P3RNeed(west>140,"still actual western replacement visible across the real bridge.");
    }
    bool P4BWorkingProof=>Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p4b-film")>=0;
    bool P4BWorkingBaseline=>Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p4b-baseline")>=0;
    void P4BWorkingSight(string folder,P3LSheetProofFrames cap,string label,Vector3 target)
    {
        if(!P4BWorkingProof&&!P4BWorkingBaseline)return;
        var yaw=Body.rotation;var pitch=playerCamera.transform.localRotation;
        try{
            P3RAim(target);var observer=playerCamera.transform.position;
            cap.Still(Path.Combine(folder,"p4b-"+label+".jpg"));
            if(!P4BWorkingBaseline){
               var west=P3RMesh("P4B the actual western half held under the window");
               var east=P3RMesh("P4B the actual eastern half held under the window");
               var clamp=P3RMesh("P4B actual old tower clamps hold two edges over the miniature");
               int a=cap.Mask(west),b=cap.Mask(east),jig=cap.Mask(clamp);
               var gate=GameObject.Find("P0H double-sided lacquered section frame");
               int doorway=cap.Mask(gate.GetComponentsInChildren<MeshRenderer>(true)[0]);
               File.AppendAllText(Path.Combine(folder,"p4b-q04-natural-depth.txt"),FormattableString.Invariant(
                  $"{label} {observer:F4} {playerCamera.transform.eulerAngles:F3} FOV={cap.Fov}: two distant physical torn sheets {a}/{b}, existing model jig fittings {jig}, existing red frame sample {doorway} px.\n"));
               if(label=="workbench-eye")
                 P3RNeed(cap.Fov==64&&a>100&&b>100,"the two exact parts must genuinely read beyond the original player approach: "+a+"/"+b);
               if(label=="walking-pencil")
                 P3RNeed(doorway>10,"the original red door remains readable from the real bridge, not just a rescaled screenshot");
            }
        }finally{Body.rotation=yaw;playerCamera.transform.localRotation=pitch;}
    }
    void P3RAbsent(string folder)
    {
       if(!P3RDayOneProof)return;
       var rot=Body.rotation;var tilt=playerCamera.transform.localRotation;
       var w=P3RMesh("P3R in the torn street west");var e=P3RMesh("P3R in the torn street east");
       using(var cap=new P3LSheetProofFrames(playerCamera,Path.Combine(folder,"p3r-masks"))){
         try{
           P3RAim(P3R(78.64f,-2.12f,31.12f));P2DCanyonSupport(false);
           int a=cap.Mask(w),b=cap.Mask(e);
           cap.Still(Path.Combine(folder,"p3r-native-empty.jpg"));P4ABanks(folder,cap,"without-pencil");
           P3RNeed(a>300&&b>300,"oblique ordinary tilt should reveal both physical halves across real empty air "+a+"/"+b);
           File.WriteAllText(Path.Combine(folder,"p3r-empty.txt"),$"PASS: blank gap in actual stage 8 without physics support. Registered paired paper halves were visibly separate at original reach: west {a} px / east {b} px.\n");
         }finally {Body.rotation=rot;playerCamera.transform.localRotation=tilt;}
       }
    }
    void P3RCanyonWalk(string folder)
    {
       if(!P3RDayOneProof)return;
       var original=Body.position;var oldRotation=Body.rotation;var oldEyes=playerCamera.transform.localRotation;
       var WEST=P3RMesh("P3R in the torn street west");var EAST=P3RMesh("P3R in the torn street east");
       var blue=P3RMesh("SM_MC_L1_Q04_Pencil_Azure");
       float delta=0;int steps=0;int west0,east0,blue0,west1,east1,blue1,west2,east2,blue2;
       const float dt=1f/48f;
       ModelCitySound.Begin("p3r-crossing",24);
       using(var cap=new P3LSheetProofFrames(playerCamera,Path.Combine(folder,"movie-p3r-crossing"))){
         void Move(float x,float z,Vector3 aim,float speed,bool show=true){
           var at=P3R(x,0,z);
           int i;
           for(i=0;i<2300;i++){
             var d=at-Body.position;d.y=0;if(d.magnitude<.045f)break;
             Vector3 old=Body.position;SimMove(d.normalized*Mathf.Min(speed,d.magnitude*10),dt);Physics.SyncTransforms();
             delta=Mathf.Max(delta,Vector3.Distance(Body.position,old));steps++;
             P3RNeed(delta<.20f&&Mathf.Abs(Body.position.y)<.156f,"actual body fell or jumped on the pencil");
             if(show&&i%2==0){P3RAim(aim,.115f);cap.Frame();}
           }
           P3RNeed(i<2300,"real traversal timed out at "+at);
           for(int j=0;j<6;j++)SimMove(Vector3.zero,dt);
         }
         void Hold(Vector3 t,int n){
           for(int i=0;i<n;i++){P3RAim(t,i==n-1?1f:.18f);cap.Frame();}
         }
         (int,int,int) Counts()=>(cap.Mask(WEST),cap.Mask(EAST),cap.Mask(blue));
         try{
           P3RNeed(Zone==1&&State.stage==10,"native test must install the real pencil beforehand");
           P2DCanyonSupport(true);
           var first=P3R(79.12f,-3.14f,31.06f);
           P3RAim(first);
           Hold(first,20);(west0,east0,blue0)=Counts();
           Move(76.91f,30.95f,P3R(86.9f,1.10f,31.02f),1.16f);P4ABanks(folder,cap,"on-pencil");
           P4BWorkingSight(folder,cap,"walking-pencil",P3R(86.9f,1.10f,31.02f));
           P4BWorkingSight(folder,cap,"workbench-eye",P3R(140.0f,7.6f,-14.76f));
           Move(81.87f,31.13f,P3R(86.9f,1.10f,31.02f),1.16f);
           Move(84.68f,31.01f,P3R(86.9f,1.10f,31.02f),1.13f);
           cap.Still(Path.Combine(folder,"p3r-native-far-threshold.jpg"));
           P4BWorkingSight(folder,cap,"red-threshold",P3R(87.4f,1.45f,31.12f));
           var pivot=Body.position;var west=P3R(75.9f,-2.05f,31.10f);
           // Follow right on the natural turn. The proof camera is opt-in only and keeps the body still.
           float h=Body.rotation.eulerAngles.y;
           for(int i=0;i<37;i++){
             float t=Mathf.SmoothStep(0,1,(i+1)/37f);
             Body.rotation=Quaternion.Euler(0,h+180*t,0);
             playerCamera.transform.localRotation=Quaternion.Euler(Mathf.Lerp(3,12,t),0,0);
             cap.Frame();
           }
           Hold(west,14);(west1,east1,blue1)=Counts();
           cap.Still(Path.Combine(folder,"p3r-native-far-lookback.jpg"));P4ABanks(folder,cap,"look-back");
           P3RNeed(Body.position==pivot,"ordinary turning cannot translate the body");
           Move(84.50f,30.65f,P3R(77.18f,-1.76f,31.21f),.8f);
           Hold(P3R(77.18f,-1.76f,31.21f),20);(west2,east2,blue2)=Counts();
           cap.Still(Path.Combine(folder,"p3r-native-offset-lookback.jpg"));
         }finally {ModelCitySound.End();}
         P3RNeed(west0>180&&east0>180&&blue0>150&&west1>180&&east1>180&&blue1>150&&west2>180&&east2>180&&blue2>150,
            $"all three must be actually visible approach/return/offset {west0},{east0},{blue0} / {west1},{east1},{blue1} / {west2},{east2},{blue2}");
         Move(81.79f,30.75f,P3R(72,0,31),1.36f,false);
         Move(78.01f,30.79f,P3R(72,0,31),1.36f,false);
         Move(73.12f,30.87f,P3R(72,0,31),1.36f,false);
         Move(original.x,original.z,P3R(72,0,31),1.2f,false);
         Body.rotation=oldRotation;playerCamera.transform.localRotation=oldEyes;
         P3RNeed(Vector3.Distance(original,Body.position)<.116f,"offset return missed the original bank");
         File.WriteAllText(Path.Combine(folder,"p3r-crossing-native.txt"),FormattableString.Invariant(
            $"PASS: {cap.Count} native 64-degree review frames, original first-person controller supported by the real pencil. Forward and offset return at z30.75-31.13. {steps} controller steps, max {delta:F5} m per 1/48 s. Visible raster pixels west/east/pencil approach {west0}/{east0}/{blue0}, real far bank looking back {west1}/{east1}/{blue1}, standing offset {west2}/{east2}/{blue2}. Unchanged freely controlled view during normal play.\n"));
       }
    }
}
