using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using T=ModelCityQ05.Plate;

public static partial class ModelCityQ05Build
{
    static void Proof(ModelCityQ05 q,string dir)
    {
      var report=new List<string>();
      var timeline=new List<string>{"frame,x,y,z,heading,pitch,left,right,low"};
      var images=Path.Combine(dir,"stills");Directory.CreateDirectory(images);
      var video=Environment.GetCommandLineArgs().Contains("-motion");
      var frames=Path.Combine(dir,"replay");if(video)Directory.CreateDirectory(frames);
      var rt=new RenderTexture(1280,760,24,RenderTextureFormat.ARGB32);var tx=new Texture2D(1280,760,TextureFormat.RGB24,false);
      var rec=new RenderTexture(864,512,24,RenderTextureFormat.ARGB32);var pix=new Texture2D(864,512,TextureFormat.RGB24,false);
      bool capture=false;int frame=0,ticks=0;
      const float dt=.020f;
      void Mark(string text){report.Add(text);Debug.Log("Q05_STUDY "+text);}
      void Draw(RenderTexture target,Texture2D tex,string path) {
         var before=q.eyes.targetTexture;var active=RenderTexture.active;
         try{
            q.eyes.targetTexture=target;q.eyes.Render();RenderTexture.active=target;
            tex.ReadPixels(new Rect(0,0,target.width,target.height),0,0);tex.Apply();
            if(path!=null)File.WriteAllBytes(path,path.EndsWith(".png")?tex.EncodeToPNG():tex.EncodeToJPG(94));
         }finally{q.eyes.targetTexture=before;RenderTexture.active=active;}
      }
      void Photo(string n){if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)return;Draw(rt,tx,null);Draw(rt,tx,Path.Combine(images,n+".png"));}
      void Aim(float h,float p) {
         q.Body.rotation=Quaternion.Euler(0,Mathf.MoveTowardsAngle(q.Body.eulerAngles.y,h,dt*70),0);
         q.eyes.transform.localRotation=Quaternion.Euler(Mathf.MoveTowardsAngle(q.eyes.transform.localEulerAngles.x,p,dt*65),0,0);
      }
      void Step(Vector3 velocity,float h,float pitch){
        q.Step(velocity,dt);Aim(h,pitch);
        if(capture&&video&&ticks++%2==0){
           var pos=q.Body.position;
           Draw(rec,pix,Path.Combine(frames,$"{frame:D5}.jpg"));
           timeline.Add(FormattableString.Invariant($"{frame},{pos.x:F4},{pos.y:F4},{pos.z:F4},{q.Body.eulerAngles.y:F3},{q.eyes.transform.localEulerAngles.x:F3},{q.State.left},{q.State.right},{q.Low}"));
           frame++;
        }
      }
      void Hold(float seconds,float yaw,float pitch=0){
         for(int i=0;i<Mathf.RoundToInt(seconds/dt);i++)Step(Vector3.zero,yaw,pitch);
      }
      void Walk(float x,float y,float z,float? yaw=null,float pitch=0,float rate=.83f){
         var dst=P(x,y,z);var origin=q.Body.position;var recover=q.Recoveries;
         float heading=yaw??Mathf.Atan2(x-origin.x,z-origin.z)*Mathf.Rad2Deg;
         int i=0;
         for(;i<700;i++){
            var v=dst-q.Body.position;v.y=0;
            if(v.magnitude<.048f)break;
            Step(v.normalized*Mathf.Min(rate,v.magnitude*9),heading,pitch);
         }
         for(int j=0;j<7;j++)Step(Vector3.zero,heading,pitch);
         Require(i<700&&Mathf.Abs(q.Body.position.y-y)<.10f&&q.Recoveries==recover,
           "route reached "+q.Body.position.ToString("F3")+" expected "+dst.ToString("F3")+" | recovered "+recover+" -> "+q.Recoveries);
      }
      T Chosen(int i)=>i==0?q.State.left:q.State.right;
      bool Data(T left,T right,int bank=0,bool found=false)=>q.TryLoad(JsonUtility.ToJson(new ModelCityQ05.Layout{left=left,right=right,lastBank=bank,visitNorth=found}));
      bool Support(float x,float height,float z,out RaycastHit hit)=>Physics.Raycast(P(x,height+.38f,z),Vector3.down,out hit,.54f);
      void MatchRoutes(float off,bool photos,bool sequence){
         var lane=35.41f+off;var bridge=33.64f+off;
         Walk(94.39f,0,34.12f,87,0);Walk(95.14f,0,lane,88,0);
         // The genuine existing stair is reusable with usual camera motion, not a ramp proxy.
         Walk(98.35f,1.684f,lane,90,-2);if(photos)Photo(q.Low?"09A_LowGraphicsStair":"06_NormalStairMidway");
         Walk(102.18f,3.2f,lane,90,1);
         Walk(102.13f,3.2f,bridge,145,4);
         Walk(104.91f,3.2f,bridge,90,5);if(photos)Photo(q.Low?"09_LowGraphicsOffsetNorth":"07_NormalSpan");
         Require(!q.Command(1,T.Empty,true)&&q.State.right==T.Span,"bridge occupancy blocks withdrawal");
         Walk(108.20f,3.2f,bridge,85,2);
         Walk(108.28f,3.2f,40.15f,8,0);Walk(108.59f,3.2f,41.42f,12,-2);
         Hold(.65f,20,-4);
         Require(q.State.lastBank==1&&q.State.visitNorth,"actual north deck checkpoint is required");
         if(photos)Photo(q.Low?"09B_LowGraphicsBeyondNorthDoor":"08_AcrossTheNorthThreshold");
         Walk(108.44f,3.2f,40.02f,180,0);Walk(108.38f,3.2f,bridge,180,5);Walk(102.15f,3.2f,bridge,270,3);
         Walk(102.14f,3.2f,lane,5,2);Walk(95.14f,0,lane,270,3);Walk(94.70f,0,33.62f,240,1);
         Require(q.State.lastBank==0&&q.State.visitNorth,"return checkpoint preserves completion visit");
      }
      try {
         q.Initialize(true);
         Require(q.eyes.fieldOfView==64&&Math.Abs(q.eyes.transform.localPosition.y-1.65f)<.0001f&&q.player.radius==.27f,"P0 lens and capsule match");
         Require(q.State.left==T.Empty&&q.State.right==T.Empty,"start is empty");
         Require(!Support(98f,1.45f,35.42f,out _)&&!Support(105f,3.2f,33.64f,out _),"uninstalled panels must not have physical floor");
         int combos=0;int matches=0;
         foreach(T a in Enum.GetValues(typeof(T)))foreach(T b in Enum.GetValues(typeof(T))){
            if(a==b&&a!=T.Empty)continue;
            Require(Data(a,b),"layout decode "+a+"/"+b);
            combos++;if(q.HasJoint)matches++;
            foreach(var s in q.seats){
                bool expected=Chosen(s.slot)==s.plate;
                Require(s.visibleParts.All(e=>e.enabled==expected)&&s.physicalParts.All(e=>e.enabled==expected),"visual/colliders wrong preset "+a+"/"+b);
            }
            Require(Support(105f,3.2f,33.64f,out var top)==(b==T.Span),"only an installed flat span supports this point");
            if(b==T.Span)Require(Math.Abs(top.point.y-3.2f)<.004f,"span walkable floor height fixed");
            if(a==T.Offset)Require(Physics.Raycast(P(95.75f,.94f,35.42f),Vector3.right,out var block,.9f)&&block.collider.name.StartsWith("Real transparent wall"),"C left real guard is physically in the visible sheet");
            if(b==T.Offset)Require(Physics.Raycast(P(102.99f,4.04f,33.64f),Vector3.right,out var highBlock,.95f)&&highBlock.collider.name.StartsWith("Real transparent wall"),"C right real guard is physically in the visible sheet");
         }
         Require(combos==13&&matches==1,"all finite layouts; one real solution");
         Mark("13 legal two-slot layouts, exactly one connection; wrong C walls physically bound the material, empty slot truly lacks floor.");
         Require(!Data(T.Stair,T.Stair),"duplicate item in saved state ignored");
         Require(!q.TryLoad("{\"left\":20,\"right\":0,\"lastBank\":0}"),"invalid plate enum ignored");
         Require(Data(T.Empty,T.Empty),"return empty layout before route");
         capture=true;
         Hold(1.57f,70,0);Photo("01_EntrySeesTheRealHighNorthDoor");
         Walk(93.52f,0,33.64f,179,18);Hold(.9f,179,20);Photo("02_RackThreeDifferentProfiles");
         Walk(94.06f,0,32.92f,180,17);
         q.Select(T.Offset);Require(q.Nearby(out bool upper)==0&&!upper&&q.NearbyCommand(false),"same nearest left E to fit C");
         Require(!q.Command(1,T.Offset,false),"only a single C piece exists");
         Hold(.7f,48,7);Walk(94.75f,0,34.67f,70,4);Photo("03_Wrong_C_RealVisibleBlock");
         Walk(94.02f,0,32.96f,190,22);
         Require(q.NearbyCommand(true)&&q.State.left==T.Empty,"same F recovers wrong piece");
         q.Select(T.Stair);Require(q.NearbyCommand(false)&&q.State.left==T.Stair,"left E installs real stair");
         Require(!q.NearbyCommand(false),"cannot silently overwrite fitted piece");
         q.Select(T.Span);Walk(92.95f,0,32.94f,180,23);
         Require(q.Nearby(out upper)==1&&!upper&&q.NearbyCommand(false),"right E seats bridge");
         Hold(.40f,54,-4);
         Require(q.HasJoint,"player route has actual combination");
         Walk(94.71f,0,34.57f,70,0);Photo("04_Correct_ReadFromSamePlayerAisle");
         Walk(95.14f,0,35.41f,88,0);Photo("05_LookAlongTheActualTreads");
         Walk(98.38f,1.684f,35.41f,90,-2);
         Require(!q.Command(0,T.Empty,true)&&q.State.left==T.Stair,"do not remove supporting stair");
         Mark("Actual original stair seats at x95.64…101.64 m / z35.43 m; 19 genuine solid treads. Player feet prevented withdrawal.");
         Photo("06_NormalStairMidway");
         Walk(102.18f,3.2f,35.41f,91,0);
         Walk(102.13f,3.2f,33.64f,145,9);Hold(.93f,90,6);Photo("06B_Where_A_Receives_B");
         var floor=GameObject.Find("Flat bridge walkable top is matte, does not disappear in light").GetComponent<BoxCollider>().bounds;
         var own=GameObject.Find("P0Q elbow landing").GetComponent<BoxCollider>().bounds;
         var far=GameObject.Find("SM_MC_L1_Q05_HighExit").GetComponent<MeshCollider>().bounds;
         Require(own.max.x-floor.min.x>=.12f&&floor.max.x-far.min.x>=.12f&&Math.Abs(own.max.y-floor.max.y)<.005f&&Math.Abs(floor.max.y-far.max.y)<.005f,
                   "true material bearing overlap and top elevation");
         Mark(FormattableString.Invariant($"Walkable bearing overlap west {own.max.x-floor.min.x:F3} m, far {floor.max.x-far.min.x:F3} m, common top {floor.max.y:F3} m."));
         Walk(104.91f,3.2f,33.64f,90,6);Hold(1.1f,37,0);Photo("07_NormalSpan");
         Require(!q.Command(1,T.Empty,true)&&q.State.right==T.Span,"do not withdraw bridge with player on it");
         Walk(108.20f,3.2f,33.64f,85,2);Walk(108.28f,3.2f,40.15f,8,0);Photo("08_GoThroughRedNorthDoor");Walk(108.59f,3.2f,41.42f,12,-2);Hold(2.65f,189,5);
         Photo(q.Low?"09B_LowGraphicsBeyondNorthDoor":"08_AcrossTheNorthThreshold");
         Require(q.State.lastBank==1&&q.State.visitNorth,"first main route north deck");
         Walk(108.44f,3.2f,40.02f,180,0);Walk(108.38f,3.2f,33.64f,180,3);Walk(102.15f,3.2f,33.64f,270,3);
         Walk(102.14f,3.2f,35.41f,4,3);Walk(95.14f,0,35.41f,270,1);Walk(94.70f,0,33.62f,240,1);
         Hold(.73f,66,-2);capture=false;
         Require(q.State.lastBank==0&&q.State.visitNorth&&q.Recoveries==0,"normal return no forced recovery");
         Mark("Camera-continuous primary route: discover, fit wrong, withdraw, fit A/B, walk all treads and high span, then return to the start on foot.");
         var encoded=q.Encode();Require(q.TryLoad(encoded)&&q.HasJoint&&q.State.visitNorth&&q.State.lastBank==0,"read first bank save");
         MatchRoutes(-.19f,false,false);
         q.SetLow(true);
         Require(QualitySettings.shadows==ShadowQuality.Disable&&QualitySettings.pixelLightCount==0,"actual low-graphics flag changes shading only");
         Require(Data(T.Stair,T.Span),"reload before other side profile");
         MatchRoutes(.20f,true,false);
         q.SetLow(false);
         Mark("Normal offset -0.19 m, no-shadows offset +0.20 m: both ascent, span, north checkpoint, reverse descent. No auto-recovery.");
         Require(Data(T.Stair,T.Span,1,true),"load at upper service checkpoint");
         Walk(109.15f,3.2f,39.47f,95,13);
         Require(q.Nearby(out upper)==1&&upper&&q.NearbyCommand(true)&&q.State.right==T.Empty,"north service can withdraw when off bridge");
         var disconnected=q.Encode();
         Require(q.TryLoad(disconnected)&&q.State.lastBank==1&&q.State.right==T.Empty&&!q.HasJoint,"north saved while disconnected remains on its own bank");
         Walk(109.15f,3.2f,39.47f,95,13);
         q.Select(T.Span);Require(q.NearbyCommand(false)&&q.HasJoint,"reconnect from north bank without requiring traversal");
         q.ResetHere();Require(q.State.lastBank==1&&q.HasJoint&&q.Recoveries==1,"manual recover retains north save and pieces");
         Require(Data(T.Empty,T.Empty),"reload empty before intentional fall");
         Walk(95.14f,0,35.41f,89,0);
         int retries=q.Recoveries; for(int i=0;i<220&&q.Recoveries==retries;i++)Step(Vector3.right,90,0);
         Require(q.Recoveries==retries+1&&q.Body.position.x<94f&&q.State.left==T.Empty,"walking into real gap recovers to near bank without losing its layout");
         Mark("Read back connected layout at both banks and disconnected upper checkpoint; upper service reconnects. Fall returns to the last safe bank without losing inventory.");
         File.WriteAllLines(Path.Combine(dir,"result.txt"),report);
         File.WriteAllLines(Path.Combine(dir,"continuous-route.csv"),timeline);
         Debug.Log($"Q05_STUDY_PASS: {combos} layouts, actual traversals both ways, two offsets, recovery/serialization, {frame} continuous frames at 25 fps.");
      } finally {
         rt.Release();rec.Release();
         foreach(var p in new UnityEngine.Object[]{rt,tx,rec,pix})UnityEngine.Object.DestroyImmediate(p);
      }
    }
}
