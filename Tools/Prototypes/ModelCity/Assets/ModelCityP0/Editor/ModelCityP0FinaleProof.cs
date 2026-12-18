using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

public static class ModelCityP0FinaleProof {
   const float step=.04f;
   static void Need(bool a,string what){if(!a)throw new Exception("P0J finale proof: "+what);}
   public static void Review(ModelCityP0 p,string root,Action<ModelCityP0,int,float,float,float,string> go) {
      var queue=new List<string>();
      var samples=new List<string>{"shot,stage,zone,x,y,z,yaw,pitch,fov"};
      var dir=Path.Combine(root,"qa","finale");var sequence=Path.Combine(dir,"replay"); Directory.CreateDirectory(sequence);
      var wide=new RenderTexture(1280,760,24,RenderTextureFormat.ARGB32);var narrow=new RenderTexture(1024,608,24,RenderTextureFormat.ARGB32);
      var image=new Texture2D(wide.width,wide.height,TextureFormat.RGB24,false);var motion=new Texture2D(narrow.width,narrow.height,TextureFormat.RGB24,false);
      var cam=p.playerCamera;
      bool readStreet=Environment.GetCommandLineArgs().Contains("-street-look");
      int onPencil=0, underCanopy=0, exitCourt=0;
      bool readCourtyard=Environment.GetCommandLineArgs().Contains("-courtyard-look");
      bool readAxis=Environment.GetCommandLineArgs().Contains("-street-axis-look");
      bool readThreshold=readAxis||Environment.GetCommandLineArgs().Contains("-threshold-look");
      int filmedFrames=0;
      int frame=0;bool capture=true, stillOnly=Environment.GetCommandLineArgs().Contains("-finale-stills");
      Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);
      void To(int z,float x,float zz,float y=0)=>go(p,z,x,zz,y,null);
      void Use(string id,int n,bool animate=false)=>Need(p.InteractById(id,animate)&&p.State.stage==n,id+" normal proximity");
      void Aim(Vector3 at,bool gradual=false){
        var d=at-cam.transform.position;
        float endYaw=Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg, endPitch=-Mathf.Atan2(d.y,Mathf.Sqrt(d.x*d.x+d.z*d.z))*Mathf.Rad2Deg;
        if(gradual){
          endYaw=Mathf.MoveTowardsAngle(p.Body.eulerAngles.y,endYaw,step*70);
          endPitch=Mathf.MoveTowardsAngle(cam.transform.localEulerAngles.x,endPitch,step*65);
        }
        p.Body.rotation=Quaternion.Euler(0,endYaw,0);cam.transform.localRotation=Quaternion.Euler(endPitch,0,0);
      }
      void Render(RenderTexture rt,Texture2D texture,string file,bool jpeg){
         var o=RenderTexture.active;var t=cam.targetTexture;
         try{
           cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
           texture.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);texture.Apply();
           if(file!=null)File.WriteAllBytes(file,jpeg?texture.EncodeToJPG(96):texture.EncodeToPNG());
         }finally{cam.targetTexture=t;RenderTexture.active=o;}
      }
      void Snap(string n,Vector3 target) {
        Aim(target);
        var v=cam.transform.position;var q=cam.transform.eulerAngles;
        samples.Add(FormattableString.Invariant($"{n},{p.State.stage},{p.Zone},{v.x:F5},{v.y:F5},{v.z:F5},{q.y:F5},{q.x:F5},{cam.fieldOfView}"));
        Render(wide,image,null,false);
        Render(wide,image,Path.Combine(dir,n+".png"),false);
        if(readStreet&&!readAxis&&new[]{"04_On","05_Original","06_After"}.Any(prefix=>n.StartsWith(prefix,StringComparison.Ordinal))){
            int measure=ModelCityP0NVisibility.CourtVisible(p);
            if(n.StartsWith("04_On"))onPencil=measure;
            if(n.StartsWith("05_Original"))underCanopy=measure;
            if(n.StartsWith("06_After")){
                exitCourt=measure;
                Need(onPencil>0&&underCanopy>onPencil&&exitCourt>underCanopy*1.15f,
                      $"in-scene depth visibility of far court should grow over walking sightlines {onPencil}/{underCanopy}/{exitCourt}");
                queue.Add($"Far court real depth-tested surface coverage at 640×380: bridge {onPencil}, under the original red frame {underCanopy}, out of the canopy {exitCourt} pixels. Normal fixed field of view. This only measures visibility, not artistic quality.");
            }
        }
      }
      void Log(string end){
        var a=cam.transform.position;queue.Add(FormattableString.Invariant($"{frame/25f:F2}	{end}	stage {p.State.stage}	{a:F4}"));
      }
      void Step(Vector3 movement,Vector3 look,int zone,int stage) {
        p.SimMove(movement,step);
        Need(p.Zone==zone&&p.State.stage==stage&&p.Body.position.y>-.21f,"no invalid state or falls at "+p.Body.position.ToString("F3"));
        if(p.finaleLook)p.finaleLook.Advance(step);
        Aim(look,true);
        if(capture&&!stillOnly)Render(narrow,motion,Path.Combine(sequence,$"{frame:D5}.jpg"),true);
        frame++;
      }
      void Hold(float seconds,Vector3 look) {
         int z=p.Zone,b=p.State.stage;
         for(int j=0;j<Mathf.RoundToInt(seconds/step);++j) Step(Vector3.zero,look,z,b);
      }
      void Walk(int zone,float x,float z,float rate,Vector3 look,Vector3? easeFrom=null){
        var target=ModelCityP0.At(zone,x,z);var delta=target-p.Body.position;delta.y=0;
        float len=delta.magnitude;int j=0,stage=p.State.stage;
        for(;j<590;j++){
           delta=target-p.Body.position;delta.y=0;
           if(delta.magnitude<.053f)break;
           var u=easeFrom.HasValue?Vector3.Lerp(easeFrom.Value,look,1-Mathf.Clamp01(delta.magnitude/Mathf.Max(.1f,len))):look;
           Step(delta.normalized*Mathf.Min(rate,delta.magnitude*7.5f),u,zone,stage);
        }
        Need(j<590,"existing route cannot reach "+target.ToString("F3")+" from "+p.Body.position.ToString("F3"));
      }
      var bench=P(-35.322f,1.029f,2.396f);
      var lip=P(76.2f,-.15f,31.02f);
      var gate=P(86.78f,1.82f,31f);
      var east=P(94f,1.68f,31.04f);
      var west=P(63.65f,3.89f,30.92f);
      Vector3 eastBay(float z)=>P(92f,1.65f,z);
      void CheckFrame(string at){
         var all=p.city.GetComponentsInChildren<Renderer>(true);
         foreach(var w in new[]{
            ("roof",all.Single(r=>r.name=="Matched overhead red wing 1 quarter exposed roof").bounds.center),
            ("first-flight",all.Single(r=>r.name.EndsWith("Q03_OutsideDown_A_T09")).bounds.center),
            ("second-flight",all.Single(r=>r.name.EndsWith("Q03_OutsideDown_B_T09")).bounds.center),
            ("pencil",all.Single(r=>r.name.EndsWith("Q04_Pencil_Azure")).bounds.center)
         }){
           var q=cam.WorldToViewportPoint(w.Item2);
           Need(q.z>0&&q.x>.16f&&q.x<.84f&&q.y>.055f&&q.y<.94f,"crops "+w.Item1+" in "+at+" "+q.ToString("F4"));
           queue.Add(FormattableString.Invariant($"{at} {w.Item1}: {q.x:F3},{q.y:F3} in the original {cam.fieldOfView} degree lens."));
         }
         if(Environment.GetCommandLineArgs().Contains("-depth-look")||Environment.GetCommandLineArgs().Contains("-daylight-look")||Environment.GetCommandLineArgs().Contains("-joinery-look")){
            var record=ModelCityP0DepthProof.VisibleSurfaces(p);
            queue.Add(at+" new architecture visible with real depth-tested surfaces: "+record);
         }
      }
      void Finish(){
          var keep=p.Body.position; var ch=cam.transform.rotation;
          Use("finish",11);
          Need(Vector3.Distance(keep,p.Body.position)<.0002f&&Quaternion.Angle(ch,cam.transform.rotation)<.02f,"press E at the original red door moved the player or forced view");
      }
      try{
         p.Initialize(true);cam.transform.localRotation=Quaternion.identity;
         To(0,-5.85f,-3.48f);Use("enter",1);
         To(1,15.50f,16.68f);To(1,20.02f,19.50f);To(1,24.10f,18f);To(1,30.65f,18f);Use("wood_seen",2);
         To(1,29.75f,19.17f);Use("wood_back",2);To(0,-3.36f,-1.93f);To(0,-2.83f,.74f);To(0,-1.94f,1.25f);Use("wood_install",3);
         To(0,-1.03f,-.75f);To(0,1.39f,-1.57f);To(0,2.73f,-2.42f);Use("resume",3);
         To(1,29.15f,18f);To(1,37.72f,18f);To(1,42.92f,19f);To(1,43.08f,21.36f);To(1,43.42f,24.04f);
         Use("house_seen",4);Use("house_back",4);To(0,-3.36f,-1.93f);To(0,-2.83f,.74f);To(0,-1.13f,1.25f);
         Use("house_work",5);Use("house_work",6);Use("house_work",7);To(0,-1.03f,-.75f);To(0,1.39f,-1.57f);To(0,2.73f,-2.42f);Use("resume",7);
         To(1,43.64f,26.10f);To(1,51.04f,26.10f,2.7f);To(1,50.79f,27.45f,2.7f);Use("roof",8);
         To(1,50.66f,29.40f,2.7f);To(1,44.07f,29.40f,5.4f);To(1,44.09f,33.22f,5.4f);
         To(1,55.63f,33.18f,5.4f);To(1,56.08f,28.80f,5.4f);To(1,63.30f,28.80f,2.7f);To(1,62.87f,28.80f,2.7f);
         To(1,62.87f,31.10f,2.7f);To(1,70.82f,31.10f,0);To(1,72.65f,31f);Use("pencil_seen",9);
         To(1,71.42f,33.02f);Use("pencil_back",9);To(0,-3.36f,-1.93f);To(0,-2.83f,.74f);To(0,-.32f,1.47f);
         Snap("01_Real_Bench_Pencil_Waiting",bench);Log("Pencil above physical felt seat");
         Hold(3.40f,bench);
         Use("pencil_install",10,true);
         Hold(.32f,bench);
         if(p.finaleLook)Need(p.finaleLook.Seat>.36f&&p.finaleLook.Seat<.61f,"pencil should move through genuine intermediate pose");
         Hold(3.16f,bench);
         if(p.finaleLook)Need(p.finaleLook.Seat==1f&&Vector3.Distance(p.finaleLook.pencil.position,p.finaleLook.pencilSeated)<.001f,"placed pencil endpoint");
         Snap("02_Same_Tabletop_Seated",bench);Log("Pencil seated");
         Walk(0,-1.03f,-.75f,.76f,ModelCityP0.At(0,1.1f,-.75f,1.05f));
         Walk(0,1.39f,-1.57f,.78f,ModelCityP0.At(0,3.60f,-2.47f,1.43f));
         Walk(0,2.73f,-2.42f,.68f,ModelCityP0.At(0,3.60f,-2.47f,1.43f));
         Hold(.92f,ModelCityP0.At(0,3.60f,-2.47f,1.43f));Log("Existing scale transfer E");
         Use("resume",10);
         var alternate=p.TestSerialization();
         Aim(lip);Hold(1.16f,lip);
         Walk(1,73.37f,31,.57f,lip);Snap("03_Canyon_Edge_And_City",P(80.0f,.23f,31.0f));Log("At the canyon edge, then crossing");
         Hold(2.76f,lip);
         Walk(1,77.64f,31,.35f,gate,lip);
         Snap("04_On_The_Original_Installed_Pencil",gate);
         if(Environment.GetCommandLineArgs().Contains("-joinery-look")){
            Hold(1.86f,P(81.83f,-.48f,33.28f));Hold(1.59f,gate);
         }else Hold(3.45f,gate);
         Walk(1,82.98f,31,.37f,gate);
         Walk(1,85.69f,31,.52f,gate);Snap("05_Original_Red_Frame_Forward",gate);Hold(.84f,gate);
         Finish();Log("Finish E keeps player/camera still");
         Walk(1,88.22f,30.96f,.52f,east,gate);
         Snap("06_After_Threshold_Still_Facing_Forward",east);Hold(1.56f,east);
         if(readThreshold&&!stillOnly){
             // Record a legal route whose center stays east until the shelf is in view.
             // A short glance follows the parallax beat; nothing in the shipped player drives the view.
             var eastAhead=P(160f,1.704f,31f);
             Walk(1,89.25f,30.99f,.59f,eastAhead);
             Walk(1,90.60f,30.99f,.49f,eastAhead);
             Hold(.68f,eastAhead);
             var near=readAxis?P(96.22f,1.38f,31.12f):P(95.43f,1.29f,27.59f);
             if(readAxis){
                Walk(1,92.74f,30.99f,.55f,eastAhead);
                Walk(1,93.55f,31.01f,.42f,near,eastAhead);
             }else Walk(1,92.40f,30.12f,.38f,near,eastAhead);
             Hold(2.9f,near);
             Log((readAxis?"P0Q":"P0P")+" same two originals in depth: gate first, then miniature pencil on the safe pavement");
             filmedFrames=frame;capture=false;
             Walk(1,88.22f,30.96f,.71f,east);
         }else if(readCourtyard&&!stillOnly){
             var aim1=P(93.16f,1.62f,27.22f);
             Hold(1.86f,aim1);
             Walk(1,90.55f,30.82f,.58f,aim1);
             Walk(1,92.40f,30.09f,.51f,P(93.16f,1.27f,27.22f));
             Hold(3.0f,P(93.16f,1.27f,27.22f));
             Log("The smaller real bridge and red frame are seen from the original legal sidewalk");
             filmedFrames=frame;capture=false;
             Walk(1,88.22f,30.96f,.71f,east);
         }
         // Controller-compliant 70 deg/s manual-look equivalent, not a runtime cutscene.
         Hold(3.16f,west);
         Snap("07_Main_Return_View",west);CheckFrame("Main lookback");
         Hold(6f,west);Log("Last lookback held, end of continuous segment");
         int durationFrames=filmedFrames>0?filmedFrames:frame;
         Need(p.Events.Count==17,"whole route did not have the exact 17 normal interactions");
         // Replay same ordinary control path faster, and with a side bias inside the actual pencil edges.
         capture=false;
         for(int v=0;v<2;v++){
            Need(p.TestLoad(alternate)&&p.State.stage==10,"stage-10 reload at legitimate approach");
            var z=v==0?31f:31.14f;
            Walk(1,73.67f,z,1f,gate);Walk(1,82.90f,z,1f,gate);Walk(1,85.70f,z,1f,gate);Finish();
            Walk(1,88.20f,v==0?31.116f:31.238f,1f,eastBay(z));
            Hold(3.2f,west);
            Snap(v==0?"08_Native_Speed_Center_Replay":"09_Native_Speed_Side_Replay",west);CheckFrame(v==0?"Full speed":"Full speed plus side bias");
         }
         var save=p.TestSerialization();Need(p.TestLoad(save)&&p.State.stage==11,"saved finish lost");
         To(1,88.20f,30.96f);Aim(west);CheckFrame("Reload");
         if(Environment.GetCommandLineArgs().Contains("-review-joinery")){
            Need(p.TestLoad(alternate)&&p.State.stage==10,"normal approach for material witness");
            To(1,73.37f,31.06f);
            Snap("10_Witness_At_The_Existing_Bridge_Lip",P(74.95f,-.23f,31.55f));
            To(1,78.07f,31.06f);
            Snap("11_North_Board_From_The_Actual_Pencil",P(81.83f,-.48f,33.28f));
            if(readStreet||Environment.GetCommandLineArgs().Contains("-joinery-look"))queue.Add(ModelCityP0MVisibility.OpenSectionActuallyVisible(p));
            To(1,84.84f,31.08f);
            Snap("12_Gate_Joinery_From_Within_The_Daylight_Shed",P(86.421f,1.71f,31.10f));
            queue.Add("Close material witnesses at three physically reachable ground points; no collision, temporary stage or camera-position change for those photographs.");
         }
         if(Environment.GetCommandLineArgs().Contains("-review-courtyard")){
            Need(p.TestLoad(save)&&p.State.stage==11,"normal stage plan for courtyard");
            To(1,88.20f,31f);
            Snap("13_At_The_End_Of_The_Canopy_With_A_Slight_Glance",P(93.16f,1.57f,27.22f));
            Walk(1,90.62f,30.96f,.52f,P(96.45f,1.67f,30.52f));
            Snap("14_Approach_Still_Along_The_Street",P(97.13f,1.54f,30.18f));
            Walk(1,92.49f,30.067f,.46f,P(93.16f,1.29f,27.22f));
            Snap("15_Cutaway_From_The_Actual_Paving",readAxis?P(96.22f,1.38f,31.12f):readThreshold?P(95.38f,1.43f,27.60f):P(93.16f,1.17f,27.22f));
            if(readCourtyard&&!readAxis){
               var visible=ModelCityP0OVisibility.BothVisible(p);
               Need(visible.pencil>185&&visible.frame>95,"miniature parts are hidden or illegible at the real eye level "+visible);
               queue.Add($"Same-view visible mesh fragments with depth at 640x380: shared miniature pencil {visible.pencil}px and original miniature red frame {visible.frame}px. Their overlap is checked on the real original pavement.");
            }
            queue.Add("Courtyard witness follows the original, unobstructed player controller on the post-finish sidewalk.");
         }
         if(Environment.GetCommandLineArgs().Contains("-review-threshold")){
            Need(p.TestLoad(alternate)&&p.State.stage==10,"real pre-finish save for threshold");
            var tsv=new List<string>{"shot,stage,x,y,z,yaw,pitch,pencil,small_gate"};
            var counts=new List<(int pencil,int frame)>();
            var eastAim=P(160f,1.72736f,31f);
            Walk(1,73.67f,31f,1f,eastAim);Walk(1,85.69f,31f,1f,eastAim);
            void Field(string name,Vector3 aim){
               Snap(name,aim);
               var v=ModelCityP0OVisibility.BothVisible(p);
               counts.Add(v);
               var q=cam.transform.position;var ang=cam.transform.eulerAngles;
               tsv.Add(FormattableString.Invariant($"{name},{p.State.stage},{q.x:F5},{q.y:F5},{q.z:F5},{ang.y:F3},{ang.x:F3},{v.pencil},{v.frame}"));
            }
            Field("P01_Before_Red_Frame_Forward",eastAim);
            Finish();
            foreach(var t in new[]{(87.42f,"P02_Through_Red_Frame_Forward"),(88.21f,"P03_Clear_Of_Frame_Forward"),(89.20f,"P04_Walking_Forward"),(90.6f,"P05_Four_Metres_Later_Forward")}){
               Walk(1,t.Item1,31f,.76f,eastAim);
               Field(t.Item2,eastAim);
            }
            Walk(1,91.12f,30.85f,.64f,P(96f,1.60f,28.00f));
            Field("P06_Slight_Turn_After_Walking",P(96f,1.60f,28.00f));
            Walk(1,92.40f,30.12f,.54f,P(95.38f,1.42f,27.59f));
            Field("P07_Nearby_Recognition",P(95.38f,1.42f,27.59f));
            Walk(1,92.98f,30.97f,.65f,eastAim);
            Field("P08_Near_From_Same_Street_No_Turn",eastAim);
            Walk(1,93.73f,31.02f,.56f,P(96.10f,1.35f,31.13f));
            Field("P09_Reading_the_Two_Banks_From_Street",P(96.10f,1.35f,31.13f));
            if(readThreshold&&!readAxis){
               Need(counts[0].pencil<=8&&counts[1].pencil<=18&&counts[1].frame>=57&&
                    counts[2].pencil<=23&&counts[2].frame>=68&&counts[4].pencil>=120&&
                    counts[4].frame>=156&&counts[6].pencil>=187&&counts[6].frame>=165,
                    "bracket motion should show the red frame before the low bridge on the unturned route; sees both close");
               queue.Add($"P0P depth test from a forward walk with unchanged lens: through gate {counts[1].frame} red / {counts[1].pencil} pencil pixels; four metres after the gate {counts[4].frame} / {counts[4].pencil}; near glance {counts[6].frame} / {counts[6].pencil}. Not a gaze or art-quality metric.");
               foreach(float z in new[]{30.85f,31.15f}){
                  Need(p.TestLoad(alternate)&&p.State.stage==10,"pre-finish save for offset threshold");
                  var aim=P(160,1.72736f,z);
                  Walk(1,73.66f,z,1f,aim);Walk(1,85.69f,z,1f,aim);Finish();
                  Walk(1,88.20f,z,.91f,aim);Aim(aim);
                  var first=ModelCityP0OVisibility.BothVisible(p);
                  Walk(1,90.62f,z,.91f,aim);Aim(aim);
                  var late=ModelCityP0OVisibility.BothVisible(p);
                  Need(first.frame>=45&&late.pencil>first.pencil+60&&late.frame>first.frame,"offset walk also sees the real frame and then more pencil "+z+" "+first+" -> "+late);
                  queue.Add($"P0P offset z={z:F2}: gate-forward {first.frame} red / {first.pencil} pencil; later {late.frame} / {late.pencil}.");
               }
            }
            if(readAxis){
               Need(counts[2].frame>=47&&counts[2].pencil<=12&&counts[7].pencil>=435&&counts[7].frame>=230&&
                  counts[8].pencil>=750&&counts[8].frame>=425,"P0Q unforced framed scale echo is not legible: "+string.Join(";",counts));
               foreach(float zz in new[]{30.85f,31.15f}){
                  Need(p.TestLoad(alternate)&&p.State.stage==10,"P0Q legal pre-finish offset save");
                  var center=P(160f,1.72736f,zz);
                  Walk(1,73.67f,zz,1f,center);Walk(1,85.69f,zz,1f,center);Finish();
                  Walk(1,88.20f,zz,.80f,center);Aim(center);var early=ModelCityP0OVisibility.BothVisible(p);
                  Walk(1,92.96f,zz,.80f,center);Aim(center);var late=ModelCityP0OVisibility.BothVisible(p);
                  Need(early.frame>=35&&early.pencil<20&&late.pencil>=240&&late.frame>=200,"P0Q offset walk no longer gets red before bridge "+zz+" "+early+" "+late);
                  queue.Add($"P0Q offset {zz:F2} centred aim shows red {early.frame}/blue {early.pencil}, then red {late.frame}/blue {late.pencil}.");
               }
               var floor=P(95.10f,1.42f,35.41f);
               Walk(1,93.65f,33.65f,.56f,floor);
               Walk(1,95.14f,34.91f,.61f,floor);
               Walk(1,95.14f,35.41f,.54f,P(102.23f,3.4f,35.41f));
               Walk(1,102.18f,35.41f,.65f,P(103.76f,4.03f,35.42f));
               Need(Mathf.Abs(p.Body.position.y-3.2f)<.10f,"P0Q first stair should actually get the player to +3.2m: "+p.Body.position);
               Snap("P10_Original_Stair_Continuous_To_Far_Landing",P(103.50f,3.64f,33.60f));
               Walk(1,102.13f,33.63f,.55f,P(102.21f,3.31f,32.72f));
               Walk(1,108.16f,33.61f,.70f,P(109.3f,3.71f,34.27f));
               Need(Mathf.Abs(p.Body.position.y-3.2f)<.10f,"P0Q no gap across new elbow and old high deck");
               Walk(1,102.13f,33.63f,.68f,P(101.16f,3.79f,33.63f));
               Walk(1,102.14f,35.40f,.57f,P(103.1f,3.83f,37f));
               Walk(1,95.15f,35.40f,.62f,P(94.33f,1.32f,35.4f));
               Walk(1,94.70f,33.62f,.56f,P(93.1f,1.49f,32.29f));
               Need(p.Body.position.y<.10f,"Full return via the same executable stairs");
               var cast=new Ray(P(94.50f,.96f,31.04f),Vector3.right);
               Need(Physics.Raycast(cast,out var stopper,2f)&&stopper.collider.name=="P0Q solid open bench with real thick edge","open bench interval is not an invisible blocker");
               queue.Add($"P0Q red-then-blue at the same normal forward lens: crossing {counts[2].frame}/{counts[2].pencil}, near after seven metres {counts[7].frame}/{counts[7].pencil}, close {counts[8].frame}/{counts[8].pencil}; blue shaft physical parallax, not eye tracking.");
               queue.Add("P0Q side stair is physically attached to original high deck: verified ascend, east join, and reverse descent at unchanged 3.20 m height. New front bench has actual edge collider.");
            }
            File.WriteAllLines(Path.Combine(dir,"threshold.csv"),tsv);
            var bound=p.city.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.enabled&&r.bounds.min.x>85f&&r.bounds.min.x<94f&&r.bounds.max.z>25.8f&&r.bounds.min.z<33f&&r.bounds.min.y<2.4f&&r.bounds.max.y>.3f&&r.bounds.size.y>.19f)
                .Select(r=>$"{r.name} / {r.bounds.min:F3} / {r.bounds.max:F3}");
            File.WriteAllLines(Path.Combine(dir,"threshold_near_geometry.txt"),bound);
         }
         File.WriteAllLines(Path.Combine(dir,"stills.csv"),samples);
         queue.Add($"PASS: full original 17 interactions, route from table to final, {durationFrames} continuous frames at 25 fps ({durationFrames/25f:F2}s); no programmed action during standalone play. Fast/side offset real body tests from same loaded pre-return state. Same end position after E and optional return pose test on reload.");
         File.WriteAllLines(Path.Combine(dir,"QA.txt"),queue);
         Debug.Log("P0J_FINISH_REPLAY PASS: "+queue.Last());
      }finally{
         wide.Release();narrow.Release();UnityEngine.Object.DestroyImmediate(wide);UnityEngine.Object.DestroyImmediate(narrow);
         UnityEngine.Object.DestroyImmediate(image);UnityEngine.Object.DestroyImmediate(motion);
      }
   }
}
