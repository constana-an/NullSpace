using System;
using System.IO;
using System.Linq;
using UnityEngine;
public sealed partial class ModelCityQ056 {
   bool WorkingRoomProof=>Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p3v-film")>=0;
   void P3VWorkingRoom(string qa){
      if(!WorkingRoomProof)return;
      var oldPos=Body.position;var oldRot=Body.rotation;float oldPitch=pitch;int oldFalls=beyond.Falls;
      var openingRoom=beyond.exactStudio;
      var props=openingRoom.parent.GetComponentsInChildren<MeshRenderer>(true);
      MeshRenderer Inspect(string n)=>props.Single(r=>r.name==n);
      var seat=Inspect("Deep turned seat below the table height");
      var chair=Inspect("P3V bent oak back joins the single original turned seat");
      var floor=Inspect("P3V visible lower walking surface continues below the actual outside bench");
      var apron=Inspect("P3V actual desk transverse edge and entablature under the fold");
      var arch=Inspect("P3V continuous lower working aisle with an opening into the original south yard");
      var page=Inspect("One complete drawing folds over the actual worktable");
      var returnPage=Inspect("P3T return / P3R one foundation drawing across the actual three work stations");
      var door=Inspect("Original red lintel remains the way back");
      var tracing=P4AChapterMovie?Inspect("P4A one drawn line leaves the tabletop on the original page"):null;
      int paperFirst=0,chairFirst=0,paperLater=0,earlyGate=0,earlyExterior=0,returnGate=0,returnExterior=0,gateAngles=0;
      bool hardwareFilm=Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p4e-film")>=0;
      var handle=hardwareFilm?Inspect("P4E return working negative-space latch"):null;
      var outsideHandle=hardwareFilm?Inspect("P4E return exterior face of the same spindle"):null;
      EndTo(VEnd(-3.62f,-.24f,-8.27f));EndTo(VEnd(-1.62f,-.24f,-7.02f));EndTo(VEnd(-1.62f,0,-4.29f));
      using var f=new P3LSheetProofFrames(Eyes,Path.Combine(qa,"movie-p3v-depth"));
      float max=0;int first=0,seat0=0,a=0,b=0,d=0,ar=0,sy=0,offsetSeat=0,offsetFloor=0,sameDoor=0,samePaper=0;
      var txt=new System.Collections.Generic.List<string>{"stage,frames,feet,view_heading,view_tilt,drawing,seat,floor,arch"};
      string Log(string n,int mark,int se,int fl,int arch)=>FormattableString.Invariant($"{n},{f.Count},{Body.position:F4},{Body.eulerAngles.y:F2},{pitch:F2},{mark},{se},{fl},{arch}");
      void Walk(Vector3 to,float yaw,float el,float pace){
         const float tick=1f/48f;
         int g;
         for(g=0;g<1200;g++){
           Vector3 dir=to-Body.position;dir.y=0;
           if(dir.magnitude<.048f)break;
           var old=Body.position;
           Step(dir.normalized*Mathf.Min(pace,dir.magnitude*9f),tick);
           max=Mathf.Max(max,Vector3.Distance(old,Body.position));
           if(g%2==0){RegisterAim(Mathf.LerpAngle(Body.eulerAngles.y,yaw,.16f),Mathf.Lerp(pitch,el,.16f));f.Frame();}
         }
         EndNeed(g<1200&&max<.17f&&Mathf.Abs(Body.position.y-to.y)<.157f&&beyond.Falls==oldFalls,
           "cut leaves ordinary supported body at "+to.ToString("F2"));
      }
      void Hold(int n){for(int i=0;i<n;i++)f.Frame();}
      ModelCitySound.Begin("p3v-depth",24f);
      try{
         RegisterAim(180,7);
         Hold(11);
         Walk(VEnd(-1.57f,-.24f,-7.62f),180,10,.98f);
         Hold(9);first=f.Mask(page);seat0=f.Mask(seat);
         if(tracing){paperFirst=f.Mask(tracing);chairFirst=f.Mask(chair);}
         f.Still(Path.Combine(qa,"p3v-01-drawing-before-the-edge.jpg"));
         txt.Add(Log("drawing-before-edge",first,seat0,0,0));
         Walk(VEnd(-1.91f,-.24f,-16.14f),175,21.6f,.98f);
         Hold(16);a=f.Mask(chair);b=f.Mask(seat);d=f.Mask(floor);ar=f.Mask(arch);sy=f.Mask(apron);
         if(tracing)paperLater=f.Mask(tracing);
         f.Still(Path.Combine(qa,"p3v-02-straight-edge-and-chair.jpg"));
         txt.Add(Log("straight-edge",f.Mask(page),b,d,ar));
         Walk(VEnd(-7.21f,-.24f,-15.95f),153.6f,23.9f,.87f);
         Hold(13);offsetSeat=f.Mask(seat);offsetFloor=f.Mask(floor);
         int offsetChair=f.Mask(chair);
         bool matStillUnderfoot=Physics.Raycast(Body.position+Vector3.up*.75f,Vector3.down,out var physicalUnderfoot,.85f,1<<ModelCityBeyond.ArtLayer)&&
           physicalUnderfoot.transform==beyond.mat;
         EndNeed(matStillUnderfoot,"may see down into the room only from the original supported tabletop");
         f.Still(Path.Combine(qa,"p3v-03-offset-floor-and-chair.jpg"));
         if(P4HRhythmFilm)P4HOriginalEdgePair(qa,f);
         txt.Add(Log("offset-edge",f.Mask(page),offsetSeat,offsetFloor,f.Mask(arch)));
         int turnStart=f.Count;
         var aim=VEnd(-1.37f,1.04f,-1.7f)-Eyes.transform.position;
         float y0=Mathf.Atan2(aim.x,aim.z)*Mathf.Rad2Deg;
         float el0=-Mathf.Atan2(aim.y,new Vector2(aim.x,aim.z).magnitude)*Mathf.Rad2Deg;
         RegisterTurn(f,y0,el0,55);
         f.Still(Path.Combine(qa,"p3v-04-turn-onto-the-same-model.jpg"));
         if(P4FFacadeFilm)P4FFacadeView(qa,f,"01-first-turn");
         if(P4GDeskFilm)P4GDeskSilhouette(qa,f,"01-first-turn");
         if(handle){
            earlyGate=f.Mask(handle);
            earlyExterior=f.Mask(outsideHandle);
         }
         Walk(VEnd(-3.62f,-.24f,-8.27f),17,4,.90f);
         if(P4FFacadeFilm)P4FFacadeView(qa,f,"02-ordinary-return-path");
         if(P4GDeskFilm)P4GDeskSilhouette(qa,f,"02-ordinary-return-path");
         Walk(VEnd(-1.64f,-.24f,-8.71f),5,3,.80f);
         var proper=VEnd(-1.10f,1.06f,2.35f)-Eyes.transform.position;
         RegisterTurn(f,Mathf.Atan2(proper.x,proper.z)*Mathf.Rad2Deg,
             -Mathf.Atan2(proper.y,new Vector2(proper.x,proper.z).magnitude)*Mathf.Rad2Deg,19);
         Hold(19);sameDoor=f.Mask(door);samePaper=f.Mask(returnPage);
         f.Still(Path.Combine(qa,"p3v-05-the-opening-desk-through-the-original-door.jpg"));
         if(P4FFacadeFilm)P4FFacadeView(qa,f,"03-original-door-eye");
         if(P4GDeskFilm)P4GDeskSilhouette(qa,f,"03-original-door-eye");
         if(Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p4c-film")>=0){
           var vent=Inspect("P4C return / the actual repaired sash");
           var yard=Inspect("P4C return / three real depths beyond the actual sash");
           int square=f.Mask(vent),outdoor=f.Mask(yard);
           File.WriteAllText(Path.Combine(qa,"p4c-return-window.txt"),
             FormattableString.Invariant($"Real original doorway from same native feet {Body.position:F5} actual {Eyes.fieldOfView:F0} degrees: original repair vent {square}px and roof depth {outdoor}px; actual old lamp remains behind the same threshold.\n"));
           EndNeed(f.Fov==64&&square>24&&outdoor>800,"actual door opening must show the exact first workshop window, not background unrelated props "+square+"/"+outdoor);
         }
         if(!hardwareFilm&&Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p4d-film")>=0){
            var draft=Inspect("P4D return / unfinished sheet fixed to the original work table");
            var lamp=Inspect("Same spun brass lamp at workshop scale");
            int picture=f.Mask(draft),lp=f.Mask(lamp);
            File.WriteAllText(Path.Combine(qa,"p4d-return-sheet.txt"),FormattableString.Invariant(
             $"same original return floor {Body.position:F5}: open real red door {sameDoor}px, reading same lamp {lp}px, shared local P4D paper {picture}px.\n"));
            EndNeed(picture>=15&&lp>=100&&sameDoor>=800,"the same desk itself must remain behind the old open portal");
         }
         if(handle){
            returnGate=f.Mask(handle);returnExterior=f.Mask(outsideHandle);
            var blueNear=f.MaskSubmesh(handle,2);
            EndNeed(blueNear>70&&returnGate>850,"the fork and distinct wrapped tooth must both remain visible near the original doorway");
            EndNeed(handle.GetComponent<MeshFilter>().sharedMesh==outsideHandle.GetComponent<MeshFilter>().sharedMesh,
                 "one through spindle with the same two profiles on the actual old moving door");
            var eye=Eyes.transform.position;
            var baseRotation=Body.rotation;
            var lens=Eyes.transform.localRotation;
            // Two ordinary view headings +/- 5 degrees at the same reachable eye: no aiming at the handle.
            foreach(float dYaw in new[]{-5f,5f}){
                Body.rotation=Quaternion.Euler(0,baseRotation.eulerAngles.y+dYaw,0);
                int area=f.Mask(handle);
                if(area>400)gateAngles++;
            }
            Body.rotation=baseRotation;Eyes.transform.localRotation=lens;
            File.WriteAllText(Path.Combine(qa,"p4e-return-register.txt"),FormattableString.Invariant(
              $"Early wide look-back interior/exterior {earlyGate}/{earlyExterior}px; ordinary door return at eye {eye:F4}, yaw {baseRotation.eulerAngles.y:F2}, interior/exterior {returnGate}/{returnExterior}px, blue tooth {blueNear}px and two heading perturbations qualifying {gateAngles}/2. Original 64-degree view; door {sameDoor}px, original actual drawing {samePaper}px.\n"));
            if(returnGate<850||gateAngles<2)Debug.LogWarning("P4E review gate: mounted profile still too small or too dependent on exact view");
         }
         txt.Add(Log("same-paper-return",samePaper,0,0,0));
         EndNeed(first>1400&&b>Mathf.Max(100,seat0*2)&&a>160&&d>300&&ar>120&&
            offsetSeat>100&&offsetChair>160&&offsetFloor>300&&sameDoor>800&&samePaper>90,
            $"art does not read from ordinary feet: early {first}/{seat0}; straight {a}/{b}/{d}/{ar}/{sy}; offset {offsetChair}/{offsetSeat}/{offsetFloor}; same door/sheet {sameDoor}/{samePaper}");
         if(tracing){
           string marks=$"early drawing marks {paperFirst}px, chair back {chairFirst}px and seat {seat0}px; edge drawing marks {paperLater}px and real chair back {a}px; seat {b}/{offsetSeat}px; old red doorway and original drawing {sameDoor}/{samePaper}px.";
           File.WriteAllText(Path.Combine(qa,"p4a-finale-order.txt"),marks+"\n");
           EndNeed(paperFirst>45&&chairFirst<Math.Max(60,a/8)&&a>145&&paperLater>80,
              "separate the real paper from the later chair reveal without moving the source room: "+marks);
         }
         File.WriteAllText(Path.Combine(qa,"p3v-take-window.txt"),$"{turnStart}\n{f.Count}\n");
       }finally{ModelCitySound.End();}
       if(P4GDeskFilm)P4GStudyOrdinaryTablePositions(qa);
       if(P4HRhythmFilm)P4HPhysicalTwoBeatWalk(qa);
       EndTo(oldPos);Body.rotation=oldRot;pitch=oldPitch;Eyes.transform.localRotation=Quaternion.Euler(pitch,0,0);
       EndNeed(beyond.State.finished&&beyond.Falls==oldFalls,"same finish, original recovery");
       File.WriteAllLines(Path.Combine(qa,"p3v-working-room-path.csv"),txt);
       File.WriteAllText(Path.Combine(qa,"p3v-working-room-native.txt"),
          $"PASS: {f.Count} continuous 64 degree native frames, ordinary physical walking at max {max:F4}m per step. The original big laid drawing arrives first ({first}px), old actual chair seat revealed after the first line ({seat0}->{b}px), lower grounded floor visible at straight and offset paths ({d}/{offsetFloor}px). Single actual old chair seat visible {b}/{offsetSeat}px and its attached back {a}px from first line. Natural turn returns to same actual hinge and old opening drawing ({sameDoor}/{samePaper}px) without replacing or shifting the room.\n");
   }

   void P3VSameLight(string qa){
      if(!WorkingRoomProof)return;
      NorthNeed(northGallery.State.crossed&&sun.State.crossed&&sun.ActiveBridge&&sun.bridgeSurface.Length==1,
         "actual second-storey look after the supported shadow bridge and original Q07 downstream");
      var lamp=HighLight("Sun Court turned enamel bowl, mounted on the original inclined arm");
      var floor=(MeshRenderer)sun.bridgeSurface[0];
      var glass=northGallery.GetComponentInChildren<NorthInspectionGlass>(true);
      NorthNeed(glass&&glass.Source==Eyes&&sun.bridgeCollision[0].enabled&&Mathf.Approximately(floor.sharedMaterial.GetFloat("_Breath"),1f),
        "original camera/optics and supported shadow, not a cast cutout or an extra display mirror");
      var start=Body.position;var old=Body.rotation;float op=pitch;var rates=new int[3,2];
      using var cap=new P3LSheetProofFrames(Eyes,Path.Combine(qa,"movie-p3v-high-window"));
      Vector3[] feet={HL(123.86f,8.4f,75.43f),HL(122.92f,8.4f,76.55f),HL(123.23f,8.4f,77.31f)};
      var aim=HL(111.25f,6.45f,57.08f);
      ModelCitySound.Begin("p3v-window",50f/3f);
      try{
         MakingAim(HL(124.35f,9.48f,80.28f),1f);
         MakingHold(HL(124.35f,9.48f,80.28f),10,cap);
         for(int i=0;i<feet.Length;i++){
            var p=feet[i];MakingWalk(p.x,p.y,p.z,aim,cap,.68f);
            MakingHold(aim,i==1?34:25,cap);
            rates[i,0]=cap.Mask(lamp);rates[i,1]=cap.Mask(floor);
            cap.Still(Path.Combine(qa,"p3v-window-actual-"+(i+1)+".jpg"));
         }
      }finally{ModelCitySound.End();}
      NorthTo(start.x,8.4f,start.z);Body.rotation=old;pitch=op;Eyes.transform.localRotation=Quaternion.Euler(pitch,0,0);
      NorthNeed(rates[0,0]>260&&rates[1,0]>250&&rates[2,0]>215&&rates[0,1]>=480&&rates[1,1]>=431&&rates[2,1]>=380,
         $"the actual same equipment is not in the sight aperture {rates[0,0]}/{rates[1,0]}/{rates[2,0]} lamp; {rates[0,1]}/{rates[1,1]}/{rates[2,1]} physical bridge");
      File.WriteAllText(Path.Combine(qa,"p3v-same-light-native.txt"),
         $"PASS: same original Q06 lamp visible {rates[0,0]}/{rates[1,0]}/{rates[2,0]}px and its real active bridge visible {rates[0,1]}/{rates[1,1]}/{rates[2,1]}px from three original accessible upper positions. Original support and matched optics maintained, wired to the one raised Q07 route. No additional player camera or replacement object.\n");
   }
}
