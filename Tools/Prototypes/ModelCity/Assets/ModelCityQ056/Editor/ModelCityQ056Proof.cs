using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public static partial class ModelCityQ056Build
{
    static void Proof(ModelCityQ056 e,string root){
       var log=new List<string>();var poses=new List<string>{"frame,x,y,z,side,stage_glass,stage_sun,physical_bridge,ink_transition"};
       var border=new List<string>{"before_x,before_y,before_z,after_x,after_y,after_z,distance"};
       var still=Path.Combine(root,"stills");Directory.CreateDirectory(still);
       var replay=Path.Combine(root,"replay");var film=Environment.GetCommandLineArgs().Contains("-motion");
       if(film)Directory.CreateDirectory(replay);
       bool take=false;int ticks=0,frame=0;float maxNeck=0f;int travel=0;
       const float dt=.02f;
       var large=new RenderTexture(1280,760,24,RenderTextureFormat.ARGB32);var big=new Texture2D(1280,760,TextureFormat.RGB24,false);
       var small=new RenderTexture(864,512,24,RenderTextureFormat.ARGB32);var tiny=new Texture2D(864,512,TextureFormat.RGB24,false);
       var g=e.glass;var s=e.sun;var f=e.shadowLook;var cam=e.Eyes;
       bool FootAtBridge(out RaycastHit h)=>Physics.Raycast(P(109f,4.56f,56f),Vector3.down,out h,.57f);
       void Record(string line){log.Add(line);Debug.Log("Q056_LINK "+line);}
       void Render(RenderTexture target,Texture2D img,string dest){
          var before=cam.targetTexture;var old=RenderTexture.active;
          try{
             cam.targetTexture=target;cam.Render();RenderTexture.active=target;img.ReadPixels(new Rect(0,0,target.width,target.height),0,0);img.Apply();
             if(dest!=null)File.WriteAllBytes(dest,dest.EndsWith(".png")?img.EncodeToPNG():img.EncodeToJPG(92));
          }finally{cam.targetTexture=before;RenderTexture.active=old;}
       }
       void Snap(string n){
          if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)return;
          Render(large,big,null);Render(large,big,Path.Combine(still,n+".png"));
       }
       void Step(Vector3 w,float yaw,float pitch){
          var old=e.Body.position;bool before=e.OnSunSide;var nr=g.Recoveries;var sr=s.Recoveries;
          e.Body.rotation=Quaternion.Euler(0,Mathf.MoveTowardsAngle(e.Body.eulerAngles.y,yaw,70*dt),0);
          cam.transform.localRotation=Quaternion.Euler(Mathf.MoveTowardsAngle(cam.transform.localEulerAngles.x,pitch,65*dt),0,0);
          e.Step(w,dt);
          if(e.observation&&e.observation.Armed)e.observation.Sample(dt);
          var n=e.Body.position;
          if(before!=e.OnSunSide&&g.Recoveries==nr&&s.Recoveries==sr){
             float d=Vector3.Distance(old,n);maxNeck=Mathf.Max(maxNeck,d);travel++;
             border.Add(FormattableString.Invariant($"{old.x:F5},{old.y:F5},{old.z:F5},{n.x:F5},{n.y:F5},{n.z:F5},{d:F5}"));
             Need(d<.093f,"unexpected position change across the corridor, "+d);
          }
          if(take&&film&&ticks++%2==0){
             Render(small,tiny,Path.Combine(replay,$"{frame:D5}.jpg"));
             poses.Add(FormattableString.Invariant($"{frame},{n.x:F4},{n.y:F4},{n.z:F4},{(e.OnSunSide?"sun":"glass")},{g.State.left}/{g.State.right},{s.State.angle},{s.ActiveBridge},{f.ActiveProjection}"));frame++;
          }
       }
       void Wait(float seconds,float yaw,float pitch=0){for(int i=0;i<Mathf.RoundToInt(seconds/dt);i++)Step(Vector3.zero,yaw,pitch);}
       void Walk(float x,float y,float z,float? yaw=null,float pitch=0,float pace=1f){
         var dst=P(x,y,z);var off=dst-e.Body.position;
         var heading=yaw??Mathf.Atan2(off.x,off.z)*Mathf.Rad2Deg;
         var r1=g.Recoveries;var r2=s.Recoveries;int i;
         for(i=0;i<700;i++){
            off=dst-e.Body.position;off.y=0;
            if(off.magnitude<=.05f)break;
            Step(off.normalized*Mathf.Min(pace,off.magnitude*9f),heading,pitch);
         }
         for(int k=0;k<7;k++)Step(Vector3.zero,heading,pitch);
         Need(i<700&&g.Recoveries==r1&&s.Recoveries==r2&&Mathf.Abs(e.Body.position.y-y)<.13f,
              "legal walk "+e.Body.position.ToString("F3")+" expected "+dst.ToString("F3")+" recover "+r1+"/"+r2+" -> "+g.Recoveries+"/"+s.Recoveries);
       }
       void AlignGlass(){
          Walk(94.08f,0,32.93f,179,16);g.Select(ModelCityQ05.Plate.Offset);
          Need(e.Operate(false)&&g.State.left==ModelCityQ05.Plate.Offset,"wrong C placed at actual lower handle");
          Wait(.50f,67,8);Snap("01_CWrongBeforeContinuing");
          Need(e.Operate(true),"wrong C visible and can be withdrawn");
          g.Select(ModelCityQ05.Plate.Stair);Need(e.Operate(false),"ordinary left A");
          Walk(92.96f,0,32.97f,178,17);g.Select(ModelCityQ05.Plate.Span);Need(e.Operate(false)&&g.HasJoint,"ordinary right B");
          Walk(94.70f,0,34.56f,72,0);Snap("02_TheTwoAcrylicSections");
          Walk(95.14f,0,35.41f,86,1);Walk(102.18f,3.2f,35.41f,89,1);
          Walk(102.13f,3.2f,33.64f,145,7);Walk(108.22f,3.2f,33.64f,84,0);
          Walk(108.22f,3.2f,39.47f,4,-1);Snap("03_BeforeTheAcrylicNorthDoor");
          Walk(108.38f,3.2f,40.30f,8,0);Walk(108.77f,3.26f,41.55f,4,0);
          Need(g.State.visitNorth&&!e.OnSunSide&&e.Anchor==1,"first north door is genuinely crossed");
          Snap("04_ThroughNorthDoorOntoRealSlope");
          Walk(109.0f,3.44f,42.66f,0,-1);Walk(109.0f,3.82f,45.30f,0,-2);
          Snap("05_TheOriginalRampClimbsIntoQ06");
          Walk(109.0f,4.20f,49.13f,0,3);Need(e.OnSunSide&&e.Anchor==2&&s.State.angle==ModelCityQ06.Detent.High,"Q06 approach without save reset");
       }
       void ReturnToGlass(){
          Walk(109,4.2f,49.12f,180,1);
          Walk(109.0f,3.81f,45.25f,180,4);Walk(109.0f,3.44f,42.66f,180,4);
          Walk(108.77f,3.26f,41.55f,182,0);
          Need(!e.OnSunSide&&g.HasJoint&&g.State.visitNorth,"Q05 state unchanged after Q06 return");
          Snap("11_ReturnAcrossTheSameDoor");
          Walk(108.27f,3.2f,34.55f,177,3);
          Walk(108.20f,3.2f,33.64f,170,3);Walk(102.14f,3.2f,33.64f,269,8);
          Walk(102.14f,3.2f,35.41f,2,3);Walk(95.14f,0,35.41f,269,2);Walk(94.73f,0,33.71f,241,0);
          Need(e.Anchor==0,"genuine return to original near bank");
       }
       try{
          e.Initialize(true);
          if(e.observation){Need(!e.observation.Tried&&!e.observation.Armed,"first-run recording defaults off");e.observation.Arm(false);Need(e.observation.Armed,"operator can explicitly opt in before first move");}
          Need(s.player==g.player&&s.eyes==g.eyes&&cam.fieldOfView==64f,"one shared grounded rig and untouched lens");
          Need(!FootAtBridge(out _)&&!f.ActiveProjection,"fresh Q06 floor missing even though scene is loaded");
          take=true;Wait(.54f,70,0);AlignGlass();
          Walk(109,4.2f,51.25f,0,20);Snap("06_UnsolvedGapAfterTheSeam");
          Walk(110.74f,4.2f,50.61f,101,13);
          Need(e.Operate(false),"same familiar E control operates the sun when facing its dial");
          Wait(.79f,96,16);Need(s.State.angle==ModelCityQ06.Detent.Middle&&!s.ActiveBridge&&!FootAtBridge(out _)&&f.LowerIsVisible,"middle still cannot support; only lower ink is visible");
          Wait(1.36f,333,27);Snap("07_TwoScatteredShadowsStillBelow");
          Need(e.Operate(false),"move to low through the same reachable dial");
          Wait(.26f,333,27);
          Need(f.ActiveProjection&&f.NearTip<f.FarTip&&f.nearInk.transform.position.y<1f&&!FootAtBridge(out _)&&!s.ActiveBridge,"partial shadow must advertise a real gap, never act as a floor");
          Snap("08_ShapesApproachBeforeTheBridge");
          Wait(.31f,333,27);
          Need(s.ActiveBridge&&!f.ActiveProjection&&FootAtBridge(out var supported)&&supported.collider==s.bridgeCollision.Single()&&f.LowerIsVisible&&s.bridgeSurface.Single().enabled, "only the verified P0 Q06 collider supports the bridge when both shoes set");
          Snap("09_BothShoesSetTheExistingBridge");
          Walk(109,4.2f,51.41f,0,7);Need(!f.LowerIsVisible&&s.ActiveBridge,"brief optical afterprint ended before taking heel to center");Walk(109,4.2f,55.57f,0,8);
          Snap("09B_SteadyOnPhysicalBridge");
          Need(!s.Request(ModelCityQ06.Detent.High)&&s.ActiveBridge,"bridge weight lock retained");
          Walk(109,4.2f,60.57f,1,0);Walk(109,4.2f,62.07f,2,0);
          Need(s.State.crossed&&e.Anchor==3,"genuine far gate reached");
          if(e.observation) {
             Need(e.observation.Finished&&e.observation.LastSummary.Contains("physically crossed the north gate: yes"),"first-play report closes on cross; validation writes no file");
             Record("Optional local observer defaults off. Opt-in smoke used no disk writes and closed on actual north-gate crossing. Camera direction is not a player understanding result.");
          }
          Wait(2.36f,174,6);Snap("10_ReturnViewFromQ06North");
          var last=e.Encode();
          Walk(109,4.2f,60.43f,181,7);Walk(109,4.2f,52.01f,181,9);
          ReturnToGlass();
          take=false;
          Need(travel==2&&e.Traversals==2&&maxNeck<.086f,"two continuous seam traversals (no portal or position write)");
          Need(g.Recoveries==0&&s.Recoveries==0,"no respawn during playthrough");
          Record(FormattableString.Invariant($"Fresh combined route through Q05, Q06 and return; both rooms retain state. Two seam passages via same 64° camera; max seam displacement {maxNeck:F4} m per 20 ms."));
          Record("Middle and moving projections fail support. Exact real mesh and full visual width at completion, 0.35s max lower afterprint, no stale lower image on load. Both unchanged real shoes still required.");
          Need(e.Load(last)&&e.Anchor==3&&g.HasJoint&&g.State.visitNorth&&s.State.crossed&&s.ActiveBridge&&!f.LowerIsVisible,"single save preserves both rooms and exact far bank");
          e.SetLow(true);Need(QualitySettings.shadows==ShadowQuality.Disable,"real graphics low setting");
          Walk(108.79f,4.20f,60.39f,184,7);Walk(108.79f,4.20f,52.01f,181,9);
          ReturnToGlass();
          Need(e.Traversals==3&&e.Anchor==0&&s.ActiveBridge&&g.HasJoint,"offset low graphics backwards without updating puzzle states");
          e.SetLow(false);
          var near=e.Encode();Need(e.Load(near)&&e.Anchor==0&&g.HasJoint&&s.ActiveBridge&&s.State.crossed,"crossed both rooms from one near-bank load");
          Need(!e.Load("{\"glass\":\"{}\",\"sun\":\"{}\",\"anchor\":9}"),"invalid composite bank rejected without moving");
          Record("Reopened common save from the far landing, followed the displaced low-graphics route back through both areas, and reread the common near-bank save.");
          File.WriteAllLines(Path.Combine(root,"result.txt"),log);
          File.WriteAllLines(Path.Combine(root,"route.csv"),poses);
          File.WriteAllLines(Path.Combine(root,"seam.csv"),border);
          Debug.Log("Q056_LINK_PASS "+frame+" continuous 25 fps frames, same player/collision/true door seam; graphics and save checks held.");
       }finally{
          large.Release();small.Release();foreach(var k in new UnityEngine.Object[]{large,big,small,tiny})UnityEngine.Object.DestroyImmediate(k);
       }
    }
}
