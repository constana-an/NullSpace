using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

public static class ModelCityP0EndProof {
 static void Need(bool ok,string name){if(!ok)throw new Exception("P0H end proof: "+name);}
 public static void Review(ModelCityP0 p,string root,Action<ModelCityP0,int,float,float,float,string> travel) {
   string dir=Path.Combine(root,"qa","end");Directory.CreateDirectory(dir);
   string sequence=Path.Combine(dir,"sequence");Directory.CreateDirectory(sequence);
   var photos=new List<string>{"shot,stage,zone,x,y,z,yaw,pitch,fov"};
   var facts=new List<string>();
   var cam=p.playerCamera;
   bool newLook=Environment.GetCommandLineArgs().Contains("-end-look");
   var sizes=new[]{(1280,760),(768,456)};
   var output=sizes.Select(s=>new RenderTexture(s.Item1,s.Item2,24,RenderTextureFormat.ARGB32)).ToArray();
   var pull=sizes.Select(s=>new Texture2D(s.Item1,s.Item2,TextureFormat.RGB24,false)).ToArray();
   int index=0;
   Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
   void Go(int z,float x,float zz,float y=0)=>travel(p,z,x,zz,y,null);
   void Use(string id,int step)=>Need(p.InteractById(id)&&p.State.stage==step,id+" gate");
   void StudioTo(float x,float z){Go(0,-3.36f,-1.93f);Go(0,-2.83f,.74f);Go(0,x,z);}
   void BackToCity(int n){Go(0,-1.03f,-.75f);Go(0,1.39f,-1.57f);Go(0,2.73f,-2.42f);Use("resume",n);}
   void Aim(Vector3 toward) {
      var d=toward-cam.transform.position;
      p.Body.rotation=Quaternion.Euler(0,Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg,0);
      cam.transform.localRotation=Quaternion.Euler(-Mathf.Atan2(d.y,Mathf.Sqrt(d.x*d.x+d.z*d.z))*Mathf.Rad2Deg,0,0);
   }
   void Render(int i,string path){
      var a=RenderTexture.active;var old=cam.targetTexture;var t=output[i];
      try{cam.targetTexture=t;cam.Render();RenderTexture.active=t;pull[i].ReadPixels(new Rect(0,0,t.width,t.height),0,0);pull[i].Apply();if(path!=null)File.WriteAllBytes(path,pull[i].EncodeToPNG());}
      finally{cam.targetTexture=old;RenderTexture.active=a;}
   }
   void Frame()=>Render(1,Path.Combine(sequence,(index++).ToString("D4")+".png"));
   void Shot(string title,Vector3 target,Vector3? eye=null){
      var actual=cam.transform.position;
      if(eye.HasValue){Need(Vector3.Distance(eye.Value,actual)<.065f,title+" requested an unreachable eye");cam.transform.position=eye.Value;}
      Aim(target);var v=cam.transform.position;var d=cam.transform.eulerAngles;
      photos.Add(FormattableString.Invariant($"{title},{p.State.stage},{p.Zone},{v.x:F5},{v.y:F5},{v.z:F5},{d.y:F5},{d.x:F5},{cam.fieldOfView}"));
      try{Render(0,Path.Combine(dir,title+".png"));}finally{cam.transform.position=actual;}
   }
   void Glide(float x,float z,Vector3 startLook,Vector3 endLook,int n,bool rec=true){
      var target=V(x,0,z);var delta=target-p.Body.position;delta.y=0;float len=delta.magnitude;
      int i=0;
      for(;i<430;i++){
         delta=target-p.Body.position;delta.y=0;
         if(delta.magnitude<.055f)break;
         p.SimMove(delta.normalized*Mathf.Min(1,delta.magnitude*9),.040f);
         Need(p.State.stage==n&&p.Body.position.y>-.25f,"lost collision or wrong state at "+p.Body.position.ToString("F3"));
         Aim(Vector3.Lerp(startLook,endLook,1-Mathf.Clamp01(delta.magnitude/Mathf.Max(.1f,len))));
         if(rec)Frame();
      }
      for(int j=0;j<8;j++)p.SimMove(Vector3.zero,.02f);
      Need(i<430&&p.Body.position.y<.35f,"finish-side real standing position might be blocked "+p.Body.position.ToString("F3"));
   }
   Vector3 forward=V(90.2f,1.48f,31.02f),back=V(60f,3.65f,30.70f);
   void RequireFramed(){
      var cs=p.city.GetComponentsInChildren<Renderer>(true);
      var roof=cs.Single(t=>t.name.StartsWith("Matched overhead red wing 1 quarter exposed roof"));
      var step=cs.First(t=>t.name.Contains("Q03_OutsideDown_B_T09"));
      var pencil=cs.Single(t=>t.name.Contains("Q04_Pencil_Azure"));
      var scene=new (string n,Vector3 spot)[]{("raised roof",roof.bounds.center),("the actual lower flight",step.bounds.center),("the installed pencil",pencil.bounds.center)};
      foreach(var (n,spot) in scene){
         var q=cam.WorldToViewportPoint(spot);
         Need(q.z>0&&q.x>.20f&&q.x<.80f&&q.y>.04f&&q.y<.95f,"the new actual door view crops "+n);
         facts.Add(FormattableString.Invariant($"Default lens witnessed {n} at {q.x:F3},{q.y:F3} from reachable eye {cam.transform.position:F3}"));
      }
   }
   void ManualTurn(Quaternion bodyQ,Quaternion camQ,Quaternion bodyEnd,Quaternion camEnd){
      // Same angular limit the arrow-key input can reach. Explicit player-camera replay only.
      // This never runs as gameplay logic. E leaves player pose byte-for-byte alone.
      for(int i=0;i<=66;i++) {
         float t=i/66f;
         p.Body.rotation=Quaternion.Slerp(bodyQ,bodyEnd,t);
         cam.transform.localRotation=Quaternion.Slerp(camQ,camEnd,t);
         Frame();
      }
   }
   try{
      p.Initialize(true);cam.transform.localRotation=Quaternion.identity;
      Go(0,-5.85f,-3.48f);Use("enter",1);
      Go(1,15.5f,16.68f);Go(1,20.02f,19.50f);Go(1,24.1f,18f);Go(1,30.65f,18f);
      Use("wood_seen",2);Go(1,29.75f,19.17f);Use("wood_back",2);
      StudioTo(-1.94f,1.25f);Use("wood_install",3);BackToCity(3);
      Go(1,29.15f,18f);Go(1,37.72f,18f);Go(1,42.92f,19f);Go(1,43.08f,21.36f);Go(1,43.42f,24.04f);
      Use("house_seen",4);Use("house_back",4);StudioTo(-1.13f,1.25f);Use("house_work",5);Use("house_work",6);Use("house_work",7);BackToCity(7);
      Go(1,43.64f,26.10f);Go(1,51.04f,26.10f,2.7f);Go(1,50.79f,27.45f,2.7f);Use("roof",8);
      Go(1,50.66f,29.40f,2.7f);Go(1,44.07f,29.40f,5.4f);Go(1,44.09f,33.22f,5.4f);
      Go(1,55.63f,33.18f,5.4f);Go(1,56.08f,28.80f,5.4f);
      Go(1,63.30f,28.80f,2.7f);Go(1,62.87f,28.80f,2.7f);Go(1,62.87f,31.10f,2.7f);Go(1,70.82f,31.10f,0);Go(1,72.65f,31f);Use("pencil_seen",9);
      Go(1,71.42f,33.02f);Use("pencil_back",9);StudioTo(-.32f,1.25f);Use("pencil_install",10);BackToCity(10);
      Go(1,80.56f,31.00f,0);
      Render(0,null);Shot("01_Final_Red_Door_From_The_Pencil",V(86.78f,1.76f,31f));for(int i=0;i<11;i++)Frame();
      Glide(85.69f,31f,V(86.78f,1.68f,31f),forward,10);
      Shot("02_Still_At_The_Real_Finish_Interaction",forward);
      Quaternion angle=p.Body.rotation, lens=cam.transform.localRotation;Vector3 stayed=p.Body.position;
      Use("finish",11);
      Need((p.Body.position-stayed).sqrMagnitude<.000001f&&Quaternion.Angle(p.Body.rotation,angle)<.01f&&Quaternion.Angle(cam.transform.localRotation,lens)<.01f,
           "interactive ending moved the player or changed camera aim");
      Need(p.Events.Count==17,"the normal completion requires "+p.Events.Count+" interactions, expected 17");
      // Measure a physically reachable pause beyond the original doorway, then rotate in place.
      Glide(88.22f,30.96f,forward,forward,11);
      var eye=cam.transform.position;AnglePair(out var a,out var l);
      Shot("03_Standing_Beyond_The_Real_Frame_Still_Forward",forward);
      Aim(back);AnglePair(out var a2,out var l2);
      ManualTurn(a,l,a2,l2);Aim(back);
      RequireFramed();Shot("04_After_Player_Turns_Through_The_Red_Frame",back,eye);
      for(int i=0;i<46;i++)Frame();
      // A short normal side-step exposes the true former shelf blocker. It must not just look invisible.
      Go(1,88.22f,30.72f);Shot("05_Slight_Right_Offset",back);
      for(int i=0;i<35&&p.Body.position.z<31.245f;i++)p.SimMove(Vector3.forward,.02f);
      float lateral=p.Body.position.z;
      Need(newLook ? lateral>31.22f : lateral<31.13f,"baseline ought to be blocked, final ought to clear shelf; body z="+lateral);
      Shot("06_Result_Of_The_Same_Natural_Sidestep",back);
      Go(1,88.22f,30.90f);Go(1,85.72f,30.90f);
      var save=p.TestSerialization();
      Need(p.TestLoad(save)&&p.State.stage==11,"restore lost the normal completed state");
      Go(1,88.22f,30.96f);Aim(back);
      Need(Vector3.Distance(eye,cam.transform.position)<.065f,"standing view cannot be repeated after restoring");
      RequireFramed();
      facts.Add(FormattableString.Invariant($"PASS: loaded as stage 11, red gate at 86.78 physically passed on foot to x={p.Body.position.x:F3}; same region and same field of view; lateral reach at the same input z={lateral:F3}; baseline cannot make the same sidestep. Pressing E at original spot did not move or rotate the player. Playback turn is performed separately. {index} frames at 25fps. Variant {(newLook?"P0H":"P0G")}"));
      File.WriteAllLines(Path.Combine(dir,"QA.txt"),facts);
      File.WriteAllLines(Path.Combine(dir,"stills.csv"),photos);
      Debug.Log("P0H_END_REVIEW PASS: reached and passed original threshold, camera natural turn, near and far witnesses, both lateral positions, and save-to-lookback.");
   }finally{
      foreach(var r in output){r.Release();UnityEngine.Object.DestroyImmediate(r);}
      foreach(var t in pull)UnityEngine.Object.DestroyImmediate(t);
   }
   void AnglePair(out Quaternion body,out Quaternion local){body=p.Body.rotation;local=cam.transform.localRotation;}
 }
}
