using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

public static class ModelCityP0JointProof {
  static void Need(bool ok,string n){if(!ok)throw new Exception("P0E review: "+n);}
  public static void Review(ModelCityP0 p,string root,Action<ModelCityP0,int,float,float,float,string> travel) {
    string dir=Path.Combine(root,"qa","joint");Directory.CreateDirectory(dir);
    var frameFolder=Path.Combine(dir,"swap");Directory.CreateDirectory(frameFolder);
    var poses=new List<string>{"shot,stage,zone,x,y,z,yaw,pitch,fov"};
    var motion=new List<string>{"t,cyanX,cyanY,cyanZ,birchX,birchY,birchZ,seamM"};
    var c=p.playerCamera;
    bool newLook=Environment.GetCommandLineArgs().Contains("-joint-look");
    var full=new RenderTexture(1280,760,24,RenderTextureFormat.ARGB32);
    var clip=new RenderTexture(768,456,24,RenderTextureFormat.ARGB32);
    var img=new Texture2D(1280,760,TextureFormat.RGB24,false);
    var ci=new Texture2D(768,456,TextureFormat.RGB24,false);
    void Render(RenderTexture rt,Texture2D t,string path) {
      var a=RenderTexture.active;var old=c.targetTexture;
      try {c.targetTexture=rt;c.Render();RenderTexture.active=rt;t.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);t.Apply();if(path!=null)File.WriteAllBytes(path,t.EncodeToPNG());}
      finally{c.targetTexture=old;RenderTexture.active=a;}
    }
    Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
    void Go(int z,float x,float zz,float y=0)=>travel(p,z,x,zz,y,null);
    void Use(string id,int stage,bool animated=false)=>Need(p.InteractById(id,animated)&&p.State.stage==stage,id+" original control or stage");
    void Aim(Vector3 v) {
      var d=v-c.transform.position;
      p.Body.rotation=Quaternion.Euler(0,Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg,0);
      c.transform.localRotation=Quaternion.Euler(-Mathf.Atan2(d.y,Mathf.Sqrt(d.x*d.x+d.z*d.z))*Mathf.Rad2Deg,0,0);
    }
    void Photo(string s,Vector3 toward,Vector3? paired=null){
      var before=c.transform.position;
      if(paired.HasValue){
         Need(Vector3.Distance(before,paired.Value)<.065f,"comparison eye unreachable "+s);
         c.transform.position=paired.Value;
      }
      Aim(toward);
      var q=c.transform.position;var d=c.transform.eulerAngles;
      poses.Add(FormattableString.Invariant($"{s},{p.State.stage},{p.Zone},{q.x:F4},{q.y:F4},{q.z:F4},{d.y:F4},{d.x:F4},{c.fieldOfView}"));
      try{Render(full,img,Path.Combine(dir,s+".png"));}finally{c.transform.position=before;}
    }
    void StudioTo(float x,float z){Go(0,-3.36f,-1.93f);Go(0,-2.83f,.74f);Go(0,x,z);}
    void StudioReturn(){Go(0,-1.03f,-.75f);Go(0,1.39f,-1.57f);Go(0,2.73f,-2.42f);}
    void ToLanding(int stage){
       StudioReturn();Use("resume",stage);
       Go(1,43.64f,26.10f);Go(1,51.04f,26.10f,2.7f);
       Go(1,50.77f,26.57f,2.7f);
    }
    void BackToBench(int stage){
       p.ResetHere();Need(p.Zone==1&&p.State.stage==stage,"normal recovery action did not preserve stage");
       Go(1,43.46f,23.98f);
       Use("house_back",stage);StudioTo(-1.13f,1.53f);
    }
    Transform Find(Transform t,string n)=>t.GetComponentsInChildren<Transform>(true).SingleOrDefault(v=>v.name==n);
    bool HasFlight()=>p.city.GetComponentsInChildren<Transform>(true).Any(r=>r.name.Contains("Q02_DetentSlotAB_Installed")&&r.gameObject.activeInHierarchy);
    bool HasActualSecondSupport()=>Physics.Raycast(V(47.70f,4.72f,29.40f),Vector3.down,1.40f,1<<9);
    try{
      p.Initialize(true);c.transform.localRotation=Quaternion.identity;Go(0,-5.85f,-3.48f);Use("enter",1);
      Go(1,15.5f,16.68f);Go(1,20.02f,19.50f);Go(1,24.1f,18f);Go(1,30.65f,18f);
      Use("wood_seen",2);Go(1,29.75f,19.17f);Use("wood_back",2);StudioTo(-1.94f,1.25f);Use("wood_install",3);
      StudioReturn();Use("resume",3);Go(1,29.15f,18f);Go(1,37.72f,18f);
      Go(1,42.92f,19f);Go(1,43.08f,21.36f);Go(1,43.42f,24.04f);Use("house_seen",4);Use("house_back",4);
      StudioTo(-1.13f,1.53f);Use("house_work",5);
      Transform cyan=Find(p.studio,"P0E_Work_Key_A"),birch=Find(p.studio,"P0E_Work_Key_B");
      Transform ap=Find(p.studio,"P0E_BlueSeam_A"),bp=Find(p.studio,"P0E_BlueSeam_B");
      var wrong=Find(p.city,"P0E_City_Path_Wrong");var joined=Find(p.city,"P0E_City_Path_Joined");
      if(newLook)Need(cyan&&birch&&ap&&bp&&wrong&&joined,"missing real companion geometry");
      float seamWrong=newLook?Vector3.Distance(ap.position,bp.position):0f;
      var target=ModelCityP0.At(0,-1.038f,2.403f,1.043f);
      Render(full,img,null);
      var benchEye=c.transform.position;
      Photo("01_Bench_Wrong_Order",target);
      if(newLook)Need(wrong.gameObject.activeSelf&&!joined.gameObject.activeSelf&&seamWrong>.12f,"wrong order shows a false connection");
      ToLanding(5);
      var cityEye=c.transform.position;
      var landAim=V(50.60f,2.715f,28.52f);
      Photo("03_Landing_Broken_At_Playable_Height",landAim);
      Photo("06_Wrong_Landing_Normal_Gaze",V(50.55f,3.24f,29.7f));
      Need(!HasFlight()&&!HasActualSecondSupport(),"blocked return flight had support before key swap");
      BackToBench(5);
      Need(Vector3.Distance(benchEye,c.transform.position)<.065f,"bench eye route changed");
      Aim(target);
      Vector3 a0=newLook?cyan.position:p.deskA.position,b0=newLook?birch.position:p.deskB.position;
      Use("house_work",6,true);
      Need(HasFlight()&&HasActualSecondSupport(),"swapping the real keys didn't install the second flight");
      if(newLook)Need((cyan.position-a0).sqrMagnitude<.000001f&&joined.gameObject.activeSelf&&!wrong.gameObject.activeSelf,"visual skipped exchange or city didn't switch");
      int frame=0;float apex=0;
      for(int tick=0;tick<=27;tick++) {
         var a=newLook?cyan.position:p.deskA.position;
         var b=newLook?birch.position:p.deskB.position;
         float close=newLook?Vector3.Distance(ap.position,bp.position):0;
         motion.Add(FormattableString.Invariant($"{tick*.02f:F3},{a.x:F5},{a.y:F5},{a.z:F5},{b.x:F5},{b.y:F5},{b.z:F5},{close:F6}"));
         apex=Mathf.Max(apex,a.y-a0.y);
         if(tick%2==0)Render(clip,ci,Path.Combine(frameFolder,(frame++).ToString("D4")+".png"));
         p.AdvanceJointMotion(.02f);
      }
      float final=newLook?Vector3.Distance(ap.position,bp.position):0;
      if(newLook)Need(apex>.027f&&final<.00015f&&(cyan.position-b0).sqrMagnitude<.000001f&&(birch.position-a0).sqrMagnitude<.000001f,"animated key exchange failed to align the drawing");
      Photo("02_Bench_Closed_Seam",target,benchEye);
      ToLanding(6);Photo("04_Landing_Connected_At_Playable_Height",landAim,cityEye);
      Photo("07_Right_Landing_Normal_Gaze",V(50.55f,3.24f,29.7f),cityEye);
      Go(1,50.66f,29.40f,2.7f);
      Photo("05_New_Flight_Reverse_View",V(46.0f,5.02f,29.45f));
      var saved=p.TestSerialization();
      Need(p.TestLoad(saved)&&p.State.stage==6&&HasActualSecondSupport(),"restored turn was not locked");
      if(newLook)Need(Vector3.Distance(ap.position,bp.position)<.00015f&&!wrong.gameObject.activeSelf&&joined.gameObject.activeSelf,"restoring the save left it partially swapped");
      File.WriteAllLines(Path.Combine(dir,"stills.csv"),poses);
      File.WriteAllLines(Path.Combine(dir,"swap_motion.csv"),motion);
      File.WriteAllText(Path.Combine(dir,"QA.txt"),FormattableString.Invariant($"PASS: exact same reachable poses before and after; stage 5 has no return-flight support, stage 6 has it; normal recovery and saved state preserve it. Before: intended ports apart {seamWrong:F4} m; after: {final:F6} m; actual lifted animation apex {apex:F4} m. This proves state and geometry, not player comprehension."));
      Debug.Log("P0E_JOINT_REVIEW PASS: real swap/route, no support before, same-spot matching inlays, exact lock and restore.");
    }finally{
      foreach(var r in new[]{full,clip}){r.Release();UnityEngine.Object.DestroyImmediate(r);}
      foreach(var t in new[]{img,ci})UnityEngine.Object.DestroyImmediate(t);
    }
  }
}
