using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

public static class ModelCityP0ExteriorProof {
 static void Need(bool yes,string detail){if(!yes)throw new Exception("P0F: "+detail);}
 public static void Review(ModelCityP0 p,string root,Action<ModelCityP0,int,float,float,float,string> travel) {
   string dir=Path.Combine(root,"qa","exterior");Directory.CreateDirectory(dir);
   string frames=Path.Combine(dir,"sequence");Directory.CreateDirectory(frames);
   var poses=new List<string>{"shot,stage,zone,x,y,z,yaw,pitch,fov"};
   var telemetry=new List<string>();
   var sizes=new[]{(1280,760),(768,456)};
   var rt=sizes.Select(s=>new RenderTexture(s.Item1,s.Item2,24,RenderTextureFormat.ARGB32)).ToArray();
   var rgb=sizes.Select(s=>new Texture2D(s.Item1,s.Item2,TextureFormat.RGB24,false)).ToArray();
   var c=p.playerCamera;
   bool newLook=Environment.GetCommandLineArgs().Contains("-exterior-look");
   int frame=0;
   Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
   void Go(int z,float x,float zz,float y=0)=>travel(p,z,x,zz,y,null);
   void Use(string id,int stage,bool a=false)=>Need(p.InteractById(id,a)&&p.State.stage==stage,id+" state or not reachable");
   void ToBench(){Go(0,-3.36f,-1.93f);Go(0,-2.83f,.74f);Go(0,-1.04f,1.53f);}
   void BackToHouse(int stage){Go(0,-1.03f,-.75f);Go(0,1.39f,-1.57f);Go(0,2.73f,-2.42f);Use("resume",stage);}
   void Middle(){Go(1,43.64f,26.1f);Go(1,51.04f,26.1f,2.7f);Go(1,50.94f,26.62f,2.7f);}
   void Aim(Vector3 toward){
      var d=toward-c.transform.position;
      p.Body.rotation=Quaternion.Euler(0,Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg,0);
      c.transform.localRotation=Quaternion.Euler(-Mathf.Atan2(d.y,Mathf.Sqrt(d.x*d.x+d.z*d.z))*Mathf.Rad2Deg,0,0);
   }
   void Render(int i,string path){
      var a=RenderTexture.active;var old=c.targetTexture;var r=rt[i];var t=rgb[i];
      try{c.targetTexture=r;c.Render();RenderTexture.active=r;t.ReadPixels(new Rect(0,0,r.width,r.height),0,0);t.Apply();if(path!=null)File.WriteAllBytes(path,t.EncodeToPNG());}
      finally{c.targetTexture=old;RenderTexture.active=a;}
   }
   void Shot(string tag,Vector3 toward,Vector3? paired=null){
      Vector3 old=c.transform.position;
      if(paired.HasValue){Need(Vector3.Distance(old,paired.Value)<.065f,"paired eye does not match a reachable position");c.transform.position=paired.Value;}
      Aim(toward);var v=c.transform.position;var d=c.transform.eulerAngles;
      poses.Add(FormattableString.Invariant($"{tag},{p.State.stage},{p.Zone},{v.x:F6},{v.y:F6},{v.z:F6},{d.y:F6},{d.x:F6},{c.fieldOfView}"));
      try{Render(0,Path.Combine(dir,tag+".png"));}finally{c.transform.position=old;}
   }
   void Frames(int n,Vector3 goal) {Aim(goal);for(int i=0;i<n;i++)Render(1,Path.Combine(frames,(frame++).ToString("D4")+".png"));}
   void Glide(float x,float z,float y,Vector3 start,Vector3 end,bool record,string tag) {
      // Replay through the actual CharacterController; only camera aim changes, no collision bypass.
      int ticks=0;var source=p.Body.position;var goal=V(x,0,z);float dist=Vector2.Distance(new Vector2(x,z),new Vector2(source.x,source.z));
      for(;ticks<500;ticks++){
         Vector3 d=goal-p.Body.position;d.y=0;
         if(d.magnitude<.055f)break;
         var mid=Vector3.Lerp(start,end,Mathf.Clamp01(1f-d.magnitude/Mathf.Max(.1f,dist)));
         p.SimMove(d.normalized*Mathf.Min(1,d.magnitude*9),.04f);
         Need(p.Body.position.y>-.35f,"actual descent fell "+tag);
         Aim(mid);if(record)Render(1,Path.Combine(frames,(frame++).ToString("D4")+".png"));
      }
      for(int i=0;i<8;i++)p.SimMove(Vector3.zero,.02f);
      Need(ticks<500&&Mathf.Abs(p.Body.position.y-y)<.19f,"actual descent path wrong at "+p.Body.position.ToString("F3")+" "+tag);
      telemetry.Add(FormattableString.Invariant($"{tag}: eye at {c.transform.position:F3}; feet y={p.Body.position.y:F4} m, {ticks} movement frames at 25 fps"));
   }
   var a=V(60.0f,4.08f,28.80f);var turnForward=V(65.4f,2.33f,31.06f);var pen=V(75.0f,.67f,31.00f);
   try{
      p.Initialize(true);c.transform.localRotation=Quaternion.identity;Go(0,-5.85f,-3.48f);Use("enter",1);
      Go(1,15.5f,16.68f);Go(1,20.02f,19.50f);Go(1,24.1f,18f);Go(1,30.65f,18f);
      Use("wood_seen",2);Go(1,29.75f,19.17f);Use("wood_back",2);
      Go(0,-3.36f,-1.93f);Go(0,-2.83f,.74f);Go(0,-1.94f,1.25f);Use("wood_install",3);
      Go(0,-1.03f,-.75f);Go(0,1.39f,-1.57f);Go(0,2.73f,-2.42f);Use("resume",3);
      Go(1,29.15f,18f);Go(1,37.72f,18f);Go(1,42.92f,19f);Go(1,43.08f,21.36f);Go(1,43.42f,24.04f);
      Use("house_seen",4);Use("house_back",4);ToBench();Use("house_work",5);Use("house_work",6);
      var cube=p.studio.GetComponentsInChildren<Transform>(true).SingleOrDefault(x=>x.name=="P0F_Work_Exterior_Cassette");
      var body=p.city.GetComponentsInChildren<Transform>(true);
      var enabled=body.Where(x=>x.name.Contains("Q03_OutsideDown_")).ToArray();
      var trim=body.Where(x=>x.name.StartsWith("P0F_City_")).ToArray();
      bool Support(float x,float z,string flight)=>Physics.Raycast(V(x,7.0f,z),Vector3.down,out var hit,7.15f,1<<9)&&hit.collider.name.Contains(flight);
      void Supports(bool state) {
         Need(enabled.All(x=>x.gameObject.activeInHierarchy==state),"outside flights wrong active state");
         Need(Support(60.9f,28.80f,"Q03_OutsideDown_A") == state && Support(66.7f,31.10f,"Q03_OutsideDown_B")==state,"outside flights real tread support wrong");
         if(newLook)Need(cube&&trim.Length==2&&trim.All(x=>x.gameObject.activeInHierarchy==state),"P0F kit or cosmetic seats out of sync");
      }
      Supports(false);
      Render(0,null);var eyeBench=c.transform.position;
      var benchAim=ModelCityP0.At(0,-.926f,2.277f,1.036f);
      Shot("01_Workbench_Pieces_Aligned_Stair_Loose",benchAim);
      Vector3 loose=newLook?cube.position:p.deskStair.position;
      BackToHouse(6);Middle();var eyeMid=c.transform.position;var midAim=V(58.4f,4.4f,28.80f);
      Shot("03_Closed_Roof_Real_Middle_Floor_Before_Fit",midAim);
      p.ResetHere();Go(1,43.46f,23.98f);Use("house_back",6);ToBench();
      Aim(benchAim);Frames(14,benchAim);Use("house_work",7,true);Supports(true);
      if(newLook)Need(Vector3.Distance(loose,cube.position)<.0001f,"same player input skipped cassette motion");
      float apex=loose.y;
      for(int i=0;i<34;i++){
         if(newLook)apex=Mathf.Max(apex,cube.position.y);
         Render(1,Path.Combine(frames,(frame++).ToString("D4")+".png"));
         p.AdvanceExteriorMotion(.04f);
      }
      var dock=newLook?cube.position:p.deskStair.position;
      if(newLook)Need(apex-dock.y>.050f&&Vector3.Distance(loose,dock)>.12f,"model movement too small / never reaches the receiving slot");
      Shot("02_Workbench_Same_Eye_Stair_Seated",benchAim,eyeBench);
      string saved=p.TestSerialization();Need(p.TestLoad(saved)&&p.State.stage==7,"stage seven save restore");
      if(newLook)Need(Vector3.Distance(dock,cube.position)<.00001f,"saved model does not remain in the locked pose");
      Supports(true);
      BackToHouse(7);Middle();
      Shot("04_Closed_Roof_Real_Middle_Floor_After_Fit",midAim,eyeMid);
      Go(1,50.66f,29.4f,2.7f);
      float highest=p.Body.position.y;
      for(int i=0;i<155;i++){p.SimMove(Vector3.left,.020f);highest=Mathf.Max(highest,p.Body.position.y);}
      Need(highest<5.18f&&p.Body.position.x>44.55f,"installing exterior opened the roof / skipped climb");
      Go(1,50.77f,29.4f,2.7f);Go(1,50.79f,27.45f,2.7f);Use("roof",8);
      Supports(true);
      Go(1,50.66f,29.4f,2.7f);Go(1,44.07f,29.4f,5.4f);Go(1,44.09f,33.22f,5.4f);
      Go(1,55.63f,33.18f,5.4f);
      Shot("05_Upper_Turn_Looks_To_Real_Exit",V(56.0f,5.83f,28.8f));
      Go(1,56.08f,28.8f,5.4f);
      Shot("06_First_Exterior_Drop",a);
      Frames(16,a);
      Glide(62.87f,28.80f,2.70f,a,V(65.4f,2.45f,30.75f),true,"first open-air descent");
      Shot("07_Lower_Stair_Comes_Into_View",turnForward);
      Glide(62.87f,31.10f,2.70f,V(65.4f,2.45f,30.75f),turnForward,true,"change of axis on the only landing");
      Glide(70.82f,31.10f,0f,turnForward,pen,true,"second descent ends on the canyon side");
      Shot("08_Canyon_Clamps_After_Walking_Down",pen);
      Shot("09_Look_Back_Both_Flights",V(62.62f,4.02f,29.55f));
      var at8=p.TestSerialization();
      Need(p.TestLoad(at8)&&p.State.stage==8,"restore after roof");
      Supports(true);
      File.WriteAllLines(Path.Combine(dir,"stills.csv"),poses);
      telemetry.Add(FormattableString.Invariant($"PASS: stage 6: no physical outside treads; stage 7: both flights have support and closed interior climb reaches no more than {highest:F3} m; stage 8: reaches outside approach at 5.4 m, descends via 2.7 m to ground and returns correct support after save. Cassette loose to lock distance {Vector3.Distance(loose,dock):F4} m, apex above dock {apex-dock.y:F4} m. Capture is controller replay, not blind user testing."));
      File.WriteAllLines(Path.Combine(dir,"QA.txt"),telemetry);
      Debug.Log("P0F_EXTERIOR_REVIEW PASS: original interactions, both physical descending flights, closed then open roof, no collision changes, valid reload.");
   }finally{
      foreach(var r in rt){r.Release();UnityEngine.Object.DestroyImmediate(r);}
      foreach(var t in rgb)UnityEngine.Object.DestroyImmediate(t);
   }
 }
}
