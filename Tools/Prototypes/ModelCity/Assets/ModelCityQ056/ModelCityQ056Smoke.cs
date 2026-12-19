using System;
using System.IO;
using UnityEngine;

public sealed partial class ModelCityQ056
{
    void NativeSmoke(bool stitch=false){
       if(!stitch)scratchSave=Path.Combine(Application.temporaryCachePath,"isolated-q056-"+Guid.NewGuid().ToString("N")+".json");
       int rc=0;
       void Need(bool ok,string note){if(!ok)throw new Exception("linked native binary: "+note);}
       void To(float x,float y,float z){
          var v=new Vector3(x,y,z);int i;int a=glass.Recoveries,b=sun.Recoveries;
          for(i=0;i<700;i++){
             var d=v-Body.position;d.y=0;if(d.magnitude<=.05f)break;
             Step(d.normalized*Mathf.Min(1,d.magnitude*9f),.02f);
          }
          for(int k=0;k<8;k++)Step(Vector3.zero,.02f);
          Need(i<700&&Mathf.Abs(Body.position.y-y)<.13f&&glass.Recoveries==a&&sun.Recoveries==b,"walk "+v.ToString("F3")+" actual "+Body.position.ToString("F3"));
       }
       void Wait(){for(int j=0;j<42;j++)Step(Vector3.zero,.02f);}
       try{
          Initialize(true);
          if(stitch){Need(Anchor==0&&!glass.HasJoint&&!sun.ActiveBridge,"Q05 arrived at a pre-solved or wrong anchor");ModelCityChapterStitch.ProfileFixture("glass");}
          if(!stitch||!P3LSheetFlow(Path.GetDirectoryName(ModelCityChapterStitch.Report),stitch)){
             To(94.08f,0,32.93f);
             glass.Select(ModelCityQ05.Plate.Stair);Need(Operate(false),"ordinary lower A");
             To(92.96f,0,32.97f);glass.Select(ModelCityQ05.Plate.Span);Need(Operate(false),"ordinary upper B");
             To(94.70f,0,34.56f);To(95.14f,0,35.41f);To(102.18f,3.2f,35.41f);To(102.13f,3.2f,33.64f);
             To(108.22f,3.2f,33.64f);To(108.22f,3.2f,39.47f);To(108.38f,3.2f,40.30f);To(108.77f,3.26f,41.55f);
             To(109,3.44f,42.66f);To(109,3.82f,45.30f);To(109,4.20f,49.13f);
             Need(Traversals==1&&OnSunSide&&Anchor==2&&glass.HasJoint&&glass.State.visitNorth&&!sun.ActiveBridge,"single actual continuous seam");
             To(110.74f,4.2f,50.61f);Need(Operate(false),"middle detent");Wait();
             Need(!sun.ActiveBridge&&shadowLook.LowerIsVisible,"middle only has the lower print, no floor");Need(Operate(false),"low detent");
             for(int j=0;j<13;j++)Step(Vector3.zero,.02f);
             Need(shadowLook.ActiveProjection&&!sun.ActiveBridge,"transition is visual only");
             // Capture the actual state-change tick, not an approximate decimal duration rounded to 28 ticks.
             for(int j=0;j<17&&sun.Moving;j++)Step(Vector3.zero,.02f);
             Need(sun.ActiveBridge&&shadowLook.LowerIsVisible&&sun.bridgeSurface[0].enabled,"supported and completely visible at real closure, lower afterprint separately visible");
             Wait();Need(sun.ActiveBridge&&glass.HasJoint&&!shadowLook.LowerIsVisible,"both rooms retain state without lingering lower illusion");
             To(109,4.2f,51.41f);To(109,4.2f,55.57f);Need(!sun.Request(ModelCityQ06.Detent.High),"original occupied lock");
             To(109,4.2f,60.57f);To(109,4.2f,62.07f);
          }
          var saved=stitch?ModelCityChapterStitch.PairJson:File.ReadAllText(FilePath);
          Need(Load(saved)&&Anchor==3&&sun.State.crossed&&sun.ActiveBridge&&glass.HasJoint&&!shadowLook.LowerIsVisible,"actual composite file rereads both completions on far bank");
          ModelCityChapterStitch.ProfileFixture("sun");
          if(stitch&&(ModelCityChapterStitch.Phase=="north"||ModelCityChapterStitch.Phase=="desk"||ModelCityChapterStitch.Phase=="cargo"||ModelCityChapterStitch.Phase=="exhibit"||ModelCityChapterStitch.Phase=="beyond")){ProveNorthNative();return;}
          if(stitch){
             Need(!ModelCityChapterStitch.Back(this),"return was available from the sun bridge's far bank");
             ModelCityChapterStitch.Finish(0,"PASS: started Q05 unsolved; built its joint; walked the original Q05–Q06 seam; aligned the two lower pins; crossed the supported bridge; persisted both solves at safe anchor 3.");
             return;
          }
          To(109,4.2f,60.43f);To(109,4.2f,52.01f);To(109,4.2f,49.12f);To(109,3.81f,45.25f);To(109,3.44f,42.66f);To(108.77f,3.26f,41.55f);
          To(108.27f,3.2f,34.55f);To(108.20f,3.2f,33.64f);To(102.14f,3.2f,33.64f);To(102.14f,3.2f,35.41f);
          To(95.14f,0,35.41f);To(94.73f,0,33.71f);
          Need(Traversals==2&&Load(File.ReadAllText(FilePath))&&Anchor==0&&glass.HasJoint&&sun.State.crossed,"normal return and shared checkpoint retained");
          Debug.Log("Q056_NATIVE_PLAYER_SMOKE_PASS: real Mac binary; Q05-to-Q06 and back, lower projection without floor, both rooms in one actual save file.");
       }catch(Exception ex){rc=74;Debug.LogException(ex);}
       finally{
          if(!stitch)
             try{if(File.Exists(FilePath))File.Delete(FilePath);if(File.Exists(FilePath+".tmp"))File.Delete(FilePath+".tmp");}catch(IOException){}
          if(stitch&&rc!=0)ModelCityChapterStitch.Finish(rc,"FAIL: Q05–Q06 fresh route. See player log.");
          else Application.Quit(rc);
       }
    }
}
