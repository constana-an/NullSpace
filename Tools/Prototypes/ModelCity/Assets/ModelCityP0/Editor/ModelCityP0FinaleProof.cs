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
        if(readStreet&&new[]{"04_On","05_Original","06_After"}.Any(prefix=>n.StartsWith(prefix,StringComparison.Ordinal))){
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
         // Controller-compliant 70 deg/s manual-look equivalent, not a runtime cutscene.
         Hold(3.16f,west);
         Snap("07_Main_Return_View",west);CheckFrame("Main lookback");
         Hold(6f,west);Log("Last lookback held, end of continuous segment");
         int durationFrames=frame;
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
