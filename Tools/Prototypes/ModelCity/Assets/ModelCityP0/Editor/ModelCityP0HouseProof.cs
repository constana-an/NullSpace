using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

public static class ModelCityP0HouseProof {
  static void Need(bool ok,string name){if(!ok)throw new Exception("P0D review: "+name);}
  public static void Review(ModelCityP0 p,string root,Action<ModelCityP0,int,float,float,float,string> travel) {
    string dir=Path.Combine(root,"qa","house");
    Directory.CreateDirectory(dir);Directory.CreateDirectory(Path.Combine(dir,"lift"));
    var photos=new List<string>{"name,stage,zone,x,y,z,yaw,pitch,fov"};
    var time=new List<string>{"tick,seconds,lift,miniLift,ratioError"};
    var full=new RenderTexture(1280,760,24,RenderTextureFormat.ARGB32);
    var movie=new RenderTexture(768,456,24,RenderTextureFormat.ARGB32);
    var img=new Texture2D(1280,760,TextureFormat.RGB24,false);
    var mImg=new Texture2D(768,456,TextureFormat.RGB24,false);
    var c=p.playerCamera;
    bool hero=Environment.GetCommandLineArgs().Contains("-house-look");
    void Go(int z,float x,float yy,float h=0,string k=null)=>travel(p,z,x,yy,h,k);
    void Use(string id,int stage,bool animated=false)=>Need(p.InteractById(id,animated)&&p.State.stage==stage,id+" gate or incorrect state");
    void StudioTo(float x,float z){Go(0,-3.36f,-1.93f);Go(0,-2.83f,.74f);Go(0,x,z);}
    void StudioReturn(){Go(0,-1.03f,-.75f);Go(0,1.39f,-1.57f);Go(0,2.73f,-2.42f);}
    void Render(RenderTexture rt,Texture2D tex,string file){
      var old=c.targetTexture;var a=RenderTexture.active;
      try {c.targetTexture=rt;c.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();
        if(file!=null)File.WriteAllBytes(file,tex.EncodeToPNG());
      }finally{c.targetTexture=old;RenderTexture.active=a;}
    }
    Vector3 X(float a,float b,float d)=>new Vector3(a,b,d);
    void Aim(Vector3 toward) {
      var delta=toward-c.transform.position;
      p.Body.rotation=Quaternion.Euler(0,Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg,0);
      c.transform.localRotation=Quaternion.Euler(-Mathf.Atan2(delta.y,Mathf.Sqrt(delta.x*delta.x+delta.z*delta.z))*Mathf.Rad2Deg,0,0);
    }
    void Shot(string name,Vector3 toward,Vector3? fixedEye=null) {
      var old=c.transform.position;
      if(fixedEye.HasValue){
         Need(Vector3.Distance(fixedEye.Value,old)<.065f,"same camera foot anchor not reachable "+name);
         c.transform.position=fixedEye.Value;
      }
      Aim(toward);
      var q=c.transform.position;var d=c.transform.eulerAngles;
      photos.Add(FormattableString.Invariant($"{name},{p.State.stage},{p.Zone},{q.x:F4},{q.y:F4},{q.z:F4},{d.y:F4},{d.x:F4},{c.fieldOfView}"));
      try{Render(full,img,Path.Combine(dir,name+".png"));}finally{c.transform.position=old;}
    }
    try{
      p.Initialize(true);c.transform.localRotation=Quaternion.identity;
      Go(0,-5.85f,-3.48f);Use("enter",1);
      Go(1,15.5f,16.68f);Go(1,20.02f,19.50f);Go(1,24.1f,18.0f);Go(1,30.65f,18.0f);
      Use("wood_seen",2);Go(1,29.75f,19.17f);Use("wood_back",2);
      StudioTo(-1.94f,1.25f);Use("wood_install",3);StudioReturn();Use("resume",3);
      Go(1,29.15f,18f);Go(1,37.72f,18f);Go(1,42.92f,19f);Go(1,43.08f,21.36f);Go(1,43.42f,24.04f);
      Render(full,img,null);
      Vector3 front=c.transform.position;
      var frontAim=X(49.31f,1.20f,28.18f);
      Shot("00_House_First_Read_Empty",frontAim);
      Use("house_seen",4);Use("house_back",4);
      var city=p.city.GetComponentsInChildren<Transform>(true);
      Func<string,Transform[]> find=t=>city.Where(a=>a.name.Contains(t)).ToArray();
      var first=find("Q02_StairCore_Installed");
      var second=find("Q02_DetentSlotAB_Installed");
      var third=find("Q03_OutsideDown_");
      void PairState(bool f,bool s,bool t,string n) {
         Need(first.All(x=>x.gameObject.activeInHierarchy==f)&&second.All(x=>x.gameObject.activeInHierarchy==s)&&third.All(x=>x.gameObject.activeInHierarchy==t),n);
      }
      StudioTo(-1.13f,1.48f);var jig=ModelCityP0.At(0,-1.15f,2.424f,1.033f);
      Shot("01_Jig_Pieces_Misaligned",jig);
      PairState(false,false,false,"a disconnected house started with stairs");
      var a0=p.deskA.position;var b0=p.deskB.position;
      var beforeRot=p.deskTurn.localRotation;
      Use("house_work",5);
      Need(Mathf.Abs(Quaternion.Angle(p.deskTurn.localRotation,beforeRot)-90)<.05f,"core did not turn one quarter");
      PairState(true,false,false,"first edit did not isolate first flight");
      Shot("02_Jig_Flight_Rotated",jig);
      Use("house_work",6);
      Need((p.deskA.position-b0).sqrMagnitude<.000001f&&(p.deskB.position-a0).sqrMagnitude<.000001f,"paired keys failed to swap");
      PairState(true,true,false,"second edit did not isolate return flight");
      Shot("03_Jig_Two_Keys_Swapped",jig);
      Use("house_work",7);
      PairState(true,true,true,"exterior flight did not fit");
      Shot("04_Jig_Exterior_Flight_In_Seat",jig);
      StudioReturn();Use("resume",7);
      Go(1,43.42f,24.04f);
      Shot("05_House_First_Read_Fitted",frontAim,front);
      Go(1,43.64f,26.1f);Go(1,51.04f,26.10f,2.7f,"first flight actual");
      Go(1,50.66f,29.40f,2.7f);
      float highest=p.Body.position.y;
      for(int i=0;i<155;i++){p.SimMove(Vector3.left,.020f);highest=Mathf.Max(highest,p.Body.position.y);}
      Need(highest<5.18f&&p.Body.position.x>44.55f,"closed roof let avatar reach upper landing: "+p.Body.position.ToString("F2"));
      Go(1,50.77f,29.40f,2.7f);Go(1,50.71f,26.65f,2.7f);
      Vector3 floorEye=c.transform.position;
      var roofAim=X(51.84f,4.18f,29.34f);
      var up=find("Q03_LiftedRoofPanel0").Single();
      var up2=find("Q03_LiftedRoofPanel1").Single();
      var mini=find("Q03_SelfModel_TrackedRoof").Single();
      float start=up.position.y,start2=up2.position.y,miniStart=mini.position.y;
      if(hero)Need(mini.childCount>=8&&up.childCount>=4&&up2.childCount>=4,"paired red skins not on real moving transforms");
      Shot("06_Small_And_Real_Shut",roofAim);
      Use("roof",8,true);
      Need(Mathf.Abs(up.position.y-start)<.001f,"review skipped the native physical animation");
      Aim(roofAim);int frame=0;float prev=-.001f,err=0;
      for(int i=0;i<=54;i++){
         float dv=up.position.y-start,dv2=up2.position.y-start2,dm=mini.position.y-miniStart;
         float delta=Mathf.Abs(dv-dm*50f);err=Mathf.Max(err,delta);
         Need(delta<.001f&&Mathf.Abs(dv-dv2)<.001f&&dv>=prev-.00005f,"roof pair disagreed during animation");
         time.Add(FormattableString.Invariant($"{i},{i*.02f:F3},{dv:F5},{dm:F6},{delta:F6}"));
         prev=dv;
         if(i%2==0)Render(movie,mImg,Path.Combine(dir,"lift",(frame++).ToString("D4")+".png"));
         p.AdvanceRoofMotion(.020f);Physics.SyncTransforms(); // Manually drive the physics sync that a normal player frame provides.
      }
      Need(Mathf.Abs(up.position.y-start-2.4f)<.001f&&Mathf.Abs(mini.position.y-miniStart-.048f)<.0001f,"exact 50x lift travel");
      Shot("07_Small_And_Real_Lifted",roofAim,floorEye);
      Go(1,50.79f,27.45f,2.7f);
      Shot("08_Open_Stair_From_Landing",X(46.10f,5.37f,30.20f));
      Go(1,50.66f,29.40f,2.7f);Go(1,44.07f,29.40f,5.4f,"actual second flight after roof clear");
      Go(1,44.09f,33.22f,5.4f);Shot("09_Sunlit_Upper_Landing",X(57.22f,5.47f,33.24f));
      Go(1,55.63f,33.18f,5.4f);Go(1,56.08f,28.80f,5.4f);
      Go(1,63.30f,28.8f,2.7f);Go(1,62.87f,28.80f,2.7f);Go(1,62.87f,31.10f,2.7f);Go(1,70.82f,31.10f,0,"one continuous route to second puzzle");
      var saved=p.TestSerialization();
      Need(p.TestLoad(saved)&&p.State.stage==8&&Mathf.Abs(up.position.y-start-2.4f)<.001f,"reopening after saved state lost raised roof");
      File.WriteAllLines(Path.Combine(dir,"stills.csv"),photos);
      File.WriteAllLines(Path.Combine(dir,"roof_motion.csv"),time);
      File.WriteAllText(Path.Combine(dir,"QA.txt"),FormattableString.Invariant($"PASS: three unchanged edits (90-degree core rotation; A/B positions swapped; exterior stair on); closed second climb stops with feet at or below {highest:F3} m; after lifting actual second-climb feet at 5.4 m and outside route to pencil. Native roof motion per tick preserved both full panels and miniature; 2.400 m / .048 m, max paired-world error {err:F6} m. Reload retains raised roof."));
      Debug.Log("P0D_HOUSE_REVIEW PASS: all three fits; physically blocked then open; native animation 50:1; exterior return; reload.");
    }finally{
      foreach(var r in new[]{full,movie}){r.Release();UnityEngine.Object.DestroyImmediate(r);}
      foreach(var t in new[]{img,mImg})UnityEngine.Object.DestroyImmediate(t);
    }
  }
}
