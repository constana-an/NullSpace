using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

public static class ModelCityP0CanyonProof {
 static void Need(bool yes,string detail){if(!yes)throw new Exception("P0G: "+detail);}
 public static void Review(ModelCityP0 p,string root,Action<ModelCityP0,int,float,float,float,string> travel){
   string dir=Path.Combine(root,"qa","canyon");Directory.CreateDirectory(dir);
   string sequence=Path.Combine(dir,"sequence");Directory.CreateDirectory(sequence);
   var poses=new List<string>{"shot,stage,zone,x,y,z,yaw,pitch,fov"};
   var facts=new List<string>();
   var c=p.playerCamera;
   bool newLook=Environment.GetCommandLineArgs().Contains("-canyon-look");
   var sizes=new[]{(1280,760),(768,456)};
   var RT=sizes.Select(s=>new RenderTexture(s.Item1,s.Item2,24,RenderTextureFormat.ARGB32)).ToArray();
   var tex=sizes.Select(s=>new Texture2D(s.Item1,s.Item2,TextureFormat.RGB24,false)).ToArray();
   int frame=0;
   void Render(int i,string path){
      var previous=c.targetTexture;var a=RenderTexture.active;var r=RT[i];var t=tex[i];
      try{c.targetTexture=r;c.Render();RenderTexture.active=r;t.ReadPixels(new Rect(0,0,r.width,r.height),0,0);t.Apply();if(path!=null)File.WriteAllBytes(path,t.EncodeToPNG());}
      finally{c.targetTexture=previous;RenderTexture.active=a;}
   }
   Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
   void Go(int z,float x,float zz,float y=0)=>travel(p,z,x,zz,y,null);
   void Use(string id,int state)=>Need(p.InteractById(id)&&p.State.stage==state,$"{id} could not reach/trigger expected stage {state}");
   void StudioTo(float x,float z){Go(0,-3.36f,-1.93f);Go(0,-2.83f,.74f);Go(0,x,z);}
   void Return(int stage){Go(0,-1.03f,-.75f);Go(0,1.39f,-1.57f);Go(0,2.73f,-2.42f);Use("resume",stage);}
   void Aim(Vector3 target){
      var d=target-c.transform.position;
      p.Body.rotation=Quaternion.Euler(0,Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg,0);
      c.transform.localRotation=Quaternion.Euler(-Mathf.Atan2(d.y,Mathf.Sqrt(d.x*d.x+d.z*d.z))*Mathf.Rad2Deg,0,0);
   }
   void Photo(string name,Vector3 target,Vector3? paired=null){
      Vector3 old=c.transform.position;
      if(paired.HasValue){
        Need(Vector3.Distance(paired.Value,old)<.065f,"paired eye position must be reachable "+name);
        c.transform.position=paired.Value;
      }
      Aim(target);var eye=c.transform.position;var d=c.transform.eulerAngles;
      poses.Add(FormattableString.Invariant($"{name},{p.State.stage},{p.Zone},{eye.x:F5},{eye.y:F5},{eye.z:F5},{d.y:F5},{d.x:F5},{c.fieldOfView}"));
      try{Render(0,Path.Combine(dir,name+".png"));}finally{c.transform.position=old;}
   }
   void Frame(){Render(1,Path.Combine(sequence,(frame++).ToString("D4")+".png"));}
   void Glide(float x,float z,float y,Vector3 a,Vector3 b,int expected,string label) {
      Vector3 target=V(x,0,z);
      var start=p.Body.position;float len=Vector2.Distance(new Vector2(start.x,start.z),new Vector2(x,z));
      var low=start.y;int ticks=0;
      for(;ticks<600;ticks++){
         var delta=target-p.Body.position;delta.y=0;if(delta.magnitude<.055f)break;
         var aim=Vector3.Lerp(a,b,Mathf.Clamp01(1-delta.magnitude/Mathf.Max(.1f,len)));
         p.SimMove(delta.normalized*Mathf.Min(1,delta.magnitude*9),.04f);
         low=Mathf.Min(low,p.Body.position.y);Need(low>-.31f&&p.State.stage==expected,"unexpected drop or unexpected puzzle advancement "+label);
         Aim(aim);Frame();
      }
      for(int i=0;i<6;i++)p.SimMove(Vector3.zero,.02f);
      Need(ticks<600&&Mathf.Abs(p.Body.position.y-y)<.13f,label+" stuck / off expected foot height");
      facts.Add(FormattableString.Invariant($"{label}: {ticks} ticks through actual player controller, feet at {p.Body.position:F4}"));
   }
   bool Floor(float y,out RaycastHit hit)=>Physics.Raycast(V(78f,1f,31f),Vector3.down,out hit,y,1<<9);
   try{
      p.Initialize(true);c.transform.localRotation=Quaternion.identity;
      Go(0,-5.85f,-3.48f);Use("enter",1);
      Go(1,15.5f,16.68f);Go(1,20.02f,19.50f);Go(1,24.1f,18f);Go(1,30.65f,18);
      Use("wood_seen",2);Go(1,29.75f,19.17f);Use("wood_back",2);
      StudioTo(-1.94f,1.25f);Use("wood_install",3);Return(3);
      Go(1,29.15f,18f);Go(1,37.72f,18f);Go(1,42.92f,19f);Go(1,43.08f,21.36f);Go(1,43.42f,24.04f);
      Use("house_seen",4);Use("house_back",4);StudioTo(-1.13f,1.25f);Use("house_work",5);Use("house_work",6);Use("house_work",7);Return(7);
      Go(1,43.64f,26.10f);Go(1,51.04f,26.10f,2.7f);Go(1,50.79f,27.45f,2.7f);Use("roof",8);
      Go(1,50.66f,29.40f,2.7f);Go(1,44.07f,29.40f,5.4f);Go(1,44.09f,33.22f,5.4f);Go(1,55.63f,33.18f,5.4f);Go(1,56.08f,28.80f,5.4f);
      Go(1,63.30f,28.80f,2.7f);Go(1,62.87f,28.80f,2.7f);Go(1,62.87f,31.10f,2.7f);
      Need(!Floor(1.18f,out _),"gap had floor too early");
      var markers=UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None);
      Need(markers.Count(x=>x.name=="Interact marker pencil_seen")== (newLook?0:1),"camera cue visibility incorrect");
      var ju=p.city.GetComponentsInChildren<Transform>(true).Where(x=>x.name.StartsWith("P0G Near ")||x.name.StartsWith("P0G Far ")).ToArray();
      if(newLook)Need(ju.Length==2&&ju.All(g=>g.gameObject.activeInHierarchy&&g.childCount>=14),"paired physical saddles not present at both banks");
      var glance=V(78.9f,2.40f,31.10f);var ground=V(79.80f,1.20f,31.10f);var opening=V(79.78f,-.28f,31.08f);var inspect=V(78.44f,-2.24f,31.00f);
      Render(0,null);Photo("01_Second_Flight_Approach",glance);
      for(int i=0;i<10;i++)Frame();
      Glide(70.82f,31.10f,0,glance,ground,8,"original second flight to ground");
      Photo("02_At_The_Foot_No_Pencil",ground);
      Go(1,71.58f,31.64f);Photo("03A_Offset_Foot_First_Find",V(79.2f,.68f,31.13f));
      Go(1,71.58f,30.45f);Photo("03B_Other_Side_Foot_First_Find",V(79.2f,.68f,31.13f));
      Go(1,70.82f,31.10f);
      Glide(72.80f,31.02f,0,ground,opening,8,"approach first matching pencil seat");
      var emptyEye=c.transform.position;
      Photo("04_Real_Approach_Empty_Clamp_Pairs",opening);
      Photo("05_Real_Approach_Empty_Look_Down",inspect);
      Aim(opening);for(int i=0;i<24;i++)Frame();
      Use("pencil_seen",9);Go(1,71.42f,33.02f);Use("pencil_back",9);
      StudioTo(-.32f,1.25f);Photo("06_The_Name_Matches_The_Workbench_Pencil",ModelCityP0.At(0,-.32f,2.40f,1.025f));
      Use("pencil_install",10);
      Need(Floor(1.18f,out var on)&&on.collider.name.Contains("Q04_Pencil_"),"pencil central walking support failed to install");
      string saved=p.TestSerialization();Need(p.TestLoad(saved)&&p.State.stage==10&&Floor(1.18f,out _),"installed pencil did not persist");
      Return(10);Go(1,72.80f,31.02f,0);
      Photo("07_Real_Approach_Seated_Same_Eye",opening,emptyEye);
      Photo("08_Real_Approach_Seated_Look_Down_Same_Eye",inspect,emptyEye);
      Aim(opening);for(int i=0;i<24;i++)Frame();
      Glide(83.70f,31.0f,0,opening,V(86.8f,.85f,31.0f),10,"traversal full length by existing CharacterController");
      Photo("09_Reverse_View_Exterior_Stair_Retained",V(64.39f,2.41f,29.88f));
      Go(1,85.69f,31f);Use("finish",11);
      Need(p.TestLoad(p.TestSerialization())&&p.State.stage==11,"finish restored wrong");
      facts.Add($"PASS: 2 opposite-side checks, 2 paired eye positions. Gap remains physically open at stage 8, the same pencil creates physical support at stage 10 including after restoring, normal gameplay finish stage 11. New visual cue removed only the old floating orange pencil_seen cube. Evidence uses controller replay, not a blind human playtest. {frame} continuous reviewed captures interrupted only by explicitly labelled cut between states.");
      File.WriteAllLines(Path.Combine(dir,"QA.txt"),facts);
      File.WriteAllLines(Path.Combine(dir,"stills.csv"),poses);
      Debug.Log("P0G_CANYON_REVIEW PASS: legible pairs at reachable shots before install, existing gap and both return gates, identical eye, restore and whole pencil traversal.");
   }finally{
      foreach(var r in RT){r.Release();UnityEngine.Object.DestroyImmediate(r);}
      foreach(var t in tex)UnityEngine.Object.DestroyImmediate(t);
   }
 }
}
