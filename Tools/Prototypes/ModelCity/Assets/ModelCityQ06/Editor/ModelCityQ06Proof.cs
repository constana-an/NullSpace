using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using T=ModelCityQ06.Detent;

public static partial class ModelCityQ06Build
{
    static void Proof(ModelCityQ06 q,string root){
       var report=new List<string>();
       var points=new List<string>{"frame,x,y,z,yaw,pitch,angle,active,near_residual,far_residual,bank"};
       var shots=new List<string>{"shot,x,y,z,yaw,pitch,lens,angle,active"};
       var stills=Path.Combine(root,"stills");Directory.CreateDirectory(stills);
       bool video=Environment.GetCommandLineArgs().Contains("-motion");
       var seq=Path.Combine(root,"replay");if(video)Directory.CreateDirectory(seq);
       int ticks=0,frame=0;bool filmed=false;const float dt=.020f;
       var large=new RenderTexture(1280,760,24,RenderTextureFormat.ARGB32);var img=new Texture2D(1280,760,TextureFormat.RGB24,false);
       var motion=new RenderTexture(880,522,24,RenderTextureFormat.ARGB32);var buf=new Texture2D(880,522,TextureFormat.RGB24,false);

       void Mark(string l){Debug.Log("Q06_STUDY "+l);report.Add(l);}
       bool Data(T a,int bank=0,bool crossed=false)=>q.TryLoad(JsonUtility.ToJson(new ModelCityQ06.Record{angle=a,bank=bank,crossed=crossed}));
       bool HasFloor(float x,float z,out RaycastHit h)=>Physics.Raycast(new Vector3(x,4.60f,z),Vector3.down,out h,.58f);
       void Render(RenderTexture rt,Texture2D tex,string name){
          var t=q.eyes.targetTexture;var a=RenderTexture.active;
          try{
             q.eyes.targetTexture=rt;q.eyes.Render();RenderTexture.active=rt;
             tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();
             if(name!=null)File.WriteAllBytes(name,name.EndsWith(".png")?tex.EncodeToPNG():tex.EncodeToJPG(92));
          }finally{q.eyes.targetTexture=t;RenderTexture.active=a;}
       }
       void Photo(string name){
          var p=q.eyes.transform.position;var a=q.eyes.transform.eulerAngles;
          shots.Add(FormattableString.Invariant($"{name},{p.x:F4},{p.y:F4},{p.z:F4},{a.y:F3},{a.x:F3},{q.eyes.fieldOfView:F1},{q.State.angle},{q.ActiveBridge}"));
          if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)return;
          Render(large,img,null);
          Render(large,img,Path.Combine(stills,name+".png"));
       }
       void Step(Vector3 w,float h,float p){
          q.Body.rotation=Quaternion.Euler(0,Mathf.MoveTowardsAngle(q.Body.eulerAngles.y,h,dt*70f),0);
          q.eyes.transform.localRotation=Quaternion.Euler(Mathf.MoveTowardsAngle(q.eyes.transform.localEulerAngles.x,p,dt*65f),0,0);
          q.Step(w,dt);
          if(video&&filmed&&ticks++%2==0) {
             var pos=q.Body.position;
             Render(motion,buf,Path.Combine(seq,$"{frame:D5}.jpg"));
             points.Add(FormattableString.Invariant($"{frame},{pos.x:F4},{pos.y:F4},{pos.z:F4},{q.Body.eulerAngles.y:F3},{q.eyes.transform.localEulerAngles.x:F3},{q.State.angle},{q.ActiveBridge},{q.nearRegister.residual:F4},{q.farRegister.residual:F4},{q.State.bank}"));
             frame++;
          }
       }
       void Wait(float sec,float h,float p=0){
          for(int i=0;i<Mathf.RoundToInt(sec/dt);i++)Step(Vector3.zero,h,p);
       }
       void Walk(float x,float y,float z,float? yaw=null,float pitch=0,float rate=.86f){
          var goal=P(x,y,z);var f=goal-q.Body.position;var r=q.Recoveries;
          float h=yaw??Mathf.Atan2(f.x,f.z)*Mathf.Rad2Deg;int j;
          for(j=0;j<700;j++){
              f=goal-q.Body.position;f.y=0;
              if(f.magnitude<=.050f)break;
              Step(f.normalized*Mathf.Min(rate,f.magnitude*9),h,pitch);
          }
          for(int k=0;k<7;k++)Step(Vector3.zero,h,pitch);
          Need(j<700&&q.Recoveries==r&&Mathf.Abs(q.Body.position.y-y)<.12f,"reached "+q.Body.position.ToString("F3")+" expecting "+goal.ToString("F3")+" recover "+q.Recoveries+"/"+r);
       }
       void SeatView(string name){
          Walk(109,4.2f,51.30f,0,24);Wait(.86f,0,24);Photo(name);
       }
       void CenterBoth(float off,bool shadowOff){
          float x=109f+off;
          Walk(x,4.2f,51.40f,0,7);Walk(x,4.2f,56.15f,0,11);
          if(shadowOff)Photo("10_NoShadows_OffsetOnSolidBridge");
          Need(!q.Request(T.Middle)&&q.ActiveBridge,"occupied deck shield at lateral offset");
          Walk(x,4.2f,60.52f,0,1);Walk(109.01f,4.2f,62.05f,0,0);
          Need(q.State.crossed&&q.State.bank==1,"north actually crossed");
          Walk(x,4.2f,60.40f,180,4);Walk(x,4.2f,52.0f,180,9);Walk(109f,4.2f,49.85f,180,2);
          Need(q.State.bank==0&&q.State.crossed,"crossing saved after return");
       }
       try{
          q.Initialize(true);
          Need(q.eyes.fieldOfView==64f&&q.player.stepOffset==.31f&&q.player.radius==.27f,"original P0 controller contract");
          var start=q.Body.position;
          Need(start.y>3.2f&&start.y<3.9f&&start.z<44f,"scene begins on actual entrance ramp, not in the plaza: "+start.ToString("F3"));
          foreach(T t in Enum.GetValues(typeof(T))){
              Need(Data(t),"decode a legitimate detent");
              bool low=t==T.Low;
              Need(q.ActiveBridge==low&&q.bridgeSurface.All(r=>r.enabled==low)&&q.bridgeCollision.All(c=>c.enabled==low),"visual and physics state "+t);
              Need(HasFloor(109,56,out var hit)==low,"only correct setting has foot support");
              if(low)Need(Math.Abs(hit.point.y-4.2f)<.006f,"fixed physical support plane");
              Need(q.highCast.All(r=>r.enabled==(t==T.High))&&q.midCast.All(r=>r.enabled==(t==T.Middle)),"two incorrect states show visibly nonwalkable shadows");
          }
          Need(!q.TryLoad("{\"angle\":9,\"bank\":0}")&&!q.TryLoad("{\"angle\":0,\"bank\":2}"),"malformed save rejected");
          var near=q.nearRegister.shoe.position;var far=q.farRegister.shoe.position;
          q.nearRegister.shoe.position+=P(.11f,0,0);Need(Data(T.Low)&&!q.ActiveBridge&&q.nearRegister.residual>.034f&&!HasFloor(109,56,out _),"near displaced shoe blocks bridge even on nominal low");q.nearRegister.shoe.position=near;
          q.farRegister.shoe.position+=P(0,0,-.11f);Need(Data(T.Low)&&!q.ActiveBridge&&q.farRegister.residual>.034f&&!HasFloor(109,56,out _),"far displaced shoe blocks bridge even on nominal low");q.farRegister.shoe.position=far;
          Need(Data(T.Low)&&q.ActiveBridge&&q.nearRegister.residual<.001f&&q.farRegister.residual<.001f,"two actual shoe positions determine support");
          var deck=q.bridgeCollision.Single().bounds;
          Need(Mathf.Abs(deck.max.y-4.2f)<.006f&&Mathf.Abs(deck.min.z-51.91f)<.015f&&Mathf.Abs(deck.max.z-60.09f)<.015f,"original physical span footprint");
          Mark("S15 original 8.00 m gap, 4.20 m landing heights, 8.18 m fixed walkable strip. Physical receivers: perturb either by 0.11 m and Low produces no support.");
          Mark("Three detents: separated casts can render without foot support. No call from pixel lighting into collision.");
          q.Initialize(true);
          filmed=true;Wait(.83f,4,-1);Photo("01_TheRedGateAboveTheGap");
          Walk(109,4.2f,49.09f,0,5);Wait(.77f,17,-9);Photo("01B_MacroLampAtTheCut");SeatView("02_High_NearCastOnly");
          Walk(110.87f,4.2f,50.39f,99,14);
          Wait(1.18f,97,23);Photo("03_DialThreeRealNotches");
          Need(q.AtConsole(out bool back)&&!back&&q.Turn(1),"front console moves high to middle");
          Wait(.26f,97,20);
          Need(q.Moving&&Math.Abs(q.VisualDegrees-52f)>1f&&!q.ActiveBridge&&!q.Turn(1)&&!HasFloor(109,56,out _),"no instant support and animations cannot be skipped by repeated toggle");
          Wait(.62f,97,19);Need(q.State.angle==T.Middle&&!q.ActiveBridge,"middle settles no bridge");
          SeatView("04_Middle_TwoCastsBelowTheWalkway");
          Walk(110.87f,4.2f,50.39f,93,13);Need(q.Turn(1),"front console moves middle to low");
          Wait(.30f,95,13);Need(!q.ActiveBridge&&q.Moving&&!HasFloor(109,56,out _),"low clip has feet only after both arrive");
          Wait(.54f,95,15);Need(q.State.angle==T.Low&&q.ActiveBridge,"low engages both receipts");
          SeatView("05_Low_ConnectedAcrossActualGap");
          // Active correct path, normal camera input, deliberate turn left after the near shadow shoe.
          Walk(109,4.2f,55.80f,1,9);Wait(.60f,346,8);Photo("06_PhysicalDarkWalkway_Underfoot");
          int saveBefore=q.State.bank;Need(q.BridgeProtected()&&!q.Request(T.High)&&q.State.angle==T.Low&&q.State.bank==saveBefore,"physical bridge cannot be withdrawn under player");
          Walk(109,4.2f,60.49f,5,2);Walk(109,4.2f,62.10f,1,0);
          Need(q.State.crossed&&q.State.bank==1,"physical passage through the north frame");
          Wait(2.34f,179,8);Photo("07_CrossedGateAndLookedBack");
          Walk(110.57f,4.2f,62.15f,89,13);
          Need(q.AtConsole(out back)&&back&&q.Turn(1),"north dial can change low to high once off bridge");
          Wait(.65f,88,9);Need(q.State.crossed&&q.State.bank==1&&!q.ActiveBridge,"north remains recoverable without connected bridge");
          Walk(109f,4.2f,60.65f,181,14);Wait(.68f,178,11);Photo("08_ReturnBankWithNoBridge");
          Walk(110.57f,4.2f,62.15f,112,17);Need(q.Turn(-1),"far dial reconnects both shoes");
          Wait(.70f,154,14);Need(q.ActiveBridge,"return bridge restored");
          Walk(109,4.2f,60.44f,179,8);Walk(109,4.2f,52.00f,180,12);Walk(109,4.2f,49.85f,177,5);Wait(.72f,357,8);
          Need(q.State.crossed&&q.State.bank==0&&q.Recoveries==0,"walked roundtrip before reloading");
          filmed=false;
          Mark("Continuous west-to-north-to-west CharacterController route via both dials; roofless gap never truncated; bridge occupied blocks withdrawal.");
          RequireMatchedEngagementShots(shots);
          Need(Data(T.Low),"offset save south");CenterBoth(-.21f,false);
          q.SetLowGraphics(true);
          Need(QualitySettings.shadows==ShadowQuality.Disable&&QualitySettings.pixelLightCount==0,"no shadows & no pixel lights mode");
          Need(Data(T.Low),"offset save");CenterBoth(.22f,true);
          q.SetLowGraphics(false);
          Mark("Normal −0.21 m and no shadows +0.22 m both cross and return. GPU setting changes do not affect support.");
          Need(Data(T.Middle,1,true)&&q.State.crossed&&!q.ActiveBridge&&q.State.bank==1&&q.Body.position.z>61.6f,"reload north with unsolved bridge stays safely on north");
          q.ResetHere();Need(q.State.angle==T.Middle&&q.State.bank==1&&q.State.crossed,"R preserves the unsolved angle and crossing");
          Walk(110.57f,4.2f,62.15f,82,12);Need(q.Turn(1),"north reopens after reload");
          Wait(.68f,90,10);Need(q.ActiveBridge,"north low after reloading");
          var normal=q.Encode();Need(q.TryLoad(normal)&&q.ActiveBridge&&q.State.crossed&&q.State.bank==1,"normal far-side persistence");
          Need(Data(T.High),"test safe fall on the near side");
          Walk(109,4.2f,51.52f);int prior=q.Recoveries;
          for(int i=0;i<200&&prior==q.Recoveries;i++)Step(Vector3.forward,0,10);
          Need(q.Recoveries==prior+1&&q.State.bank==0&&q.State.angle==T.High&&q.Body.position.z<50.0f,"bad angle free drop has real safe recovery");
          Mark("High near bank and Middle far bank recover and preserve the dial. Far save reload and return are independent of Q05 or the main campaign.");
          File.WriteAllLines(Path.Combine(root,"result.txt"),report);
          File.WriteAllLines(Path.Combine(root,"continuity.csv"),points);
          File.WriteAllLines(Path.Combine(root,"eyes.csv"),shots);
          Debug.Log($"Q06_STUDY_PASS: physical two-shoe detent gate, real floor, three ray presets, high/middle absence, occupation lock, recovery and no graphics dependency, {frame} continuous 25 fps frames.");
       }finally{
          large.Release();motion.Release();
          foreach(var t in new UnityEngine.Object[]{large,img,motion,buf})UnityEngine.Object.DestroyImmediate(t);
       }
    }
    static void RequireMatchedEngagementShots(List<string> records){
       var phase=records.Where(x=>x.StartsWith("02_")||x.StartsWith("04_")||x.StartsWith("05_")).Select(x=>x.Split(',')).ToArray();
       Need(phase.Length==3&&phase.All(r=>r[6]=="64.0"),"three detents photographed on the real route");
       for(int i=1;i<3;i++)
          for(int axis=1;axis<=5;axis++){
             float a=float.Parse(phase[0][axis],System.Globalization.CultureInfo.InvariantCulture);
             float b=float.Parse(phase[i][axis],System.Globalization.CultureInfo.InvariantCulture);
             Need(Math.Abs(a-b)<.07f,"same eye for all three sample angles "+phase[i][0]+" axis "+axis+" "+a+"/"+b);
          }
    }
}
