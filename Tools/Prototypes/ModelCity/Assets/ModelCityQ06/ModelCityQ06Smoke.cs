using System;
using System.IO;
using UnityEngine;

public sealed partial class ModelCityQ06
{
    void NativeSmoke(){
       scratchSave=Path.Combine(Application.temporaryCachePath,"isolated-q06-"+Guid.NewGuid().ToString("N")+".json");
       int exit=0;
       void Need(bool yes,string msg){if(!yes)throw new Exception("Q06 standalone: "+msg);}
       void To(float x,float y,float z){
          var goal=new Vector3(x,y,z);int n;var r=Recoveries;
          for(n=0;n<700;n++){
             var d=goal-Body.position;d.y=0;if(d.magnitude<.05f)break;
             Step(d.normalized*Mathf.Min(1,d.magnitude*9),.020f);
          }
          for(int j=0;j<8;j++)Step(Vector3.zero,.020f);
          Need(n<700&&Mathf.Abs(Body.position.y-y)<.12f&&Recoveries==r,"reach "+goal.ToString("F3")+" got "+Body.position.ToString("F3"));
       }
       void Wait(){for(int i=0;i<42;i++)Step(Vector3.zero,.02f);}
       try{
          Initialize(true);
          Need(!ActiveBridge&&State.angle==Detent.High,"initial and physically absent");
          To(109,4.2f,49.10f);To(110.87f,4.2f,50.39f);
          Need(Turn(1),"south high to middle");Wait();Need(State.angle==Detent.Middle&&!ActiveBridge,"middle is not solid");
          Need(Turn(1),"south middle to low");Wait();Need(State.angle==Detent.Low&&ActiveBridge,"both physical pins accepted");
          Need(TryLoad(File.ReadAllText(SavePath))&&ActiveBridge&&State.bank==0,"actual persisted low from west");
          To(109,4.2f,51.39f);To(109,4.2f,56.00f);
          Need(!Request(Detent.High)&&ActiveBridge,"occupied lock holds in native binary");
          To(109,4.2f,60.53f);To(109,4.2f,62.00f);To(110.57f,4.2f,62.15f);
          Need(State.crossed&&Turn(1),"north frame crossed and right station alters same assembly");Wait();
          Need(TryLoad(File.ReadAllText(SavePath))&&State.crossed&&State.bank==1&&State.angle==Detent.High&&!ActiveBridge,"actual north save reads after bridge has retracted");
          To(110.57f,4.2f,62.15f);Need(Turn(-1),"restore from north");Wait();Need(ActiveBridge,"north reopens");
          To(109,4.2f,60.42f);To(109,4.2f,52.00f);To(109,4.2f,49.84f);
          Need(TryLoad(File.ReadAllText(SavePath))&&State.bank==0&&State.crossed&&ActiveBridge,"real return and persisted completion");
          Debug.Log("Q06_NATIVE_PLAYER_SMOKE_PASS: actual compiled binary entrance ramp, three detents, physically blocked pull, north and south file roundtrip and recoverable opposite landing.");
       }catch(Exception e){exit=73;Debug.LogException(e);}
       finally{
          try{if(File.Exists(SavePath))File.Delete(SavePath);if(File.Exists(SavePath+".tmp"))File.Delete(SavePath+".tmp");}catch(IOException){}
          Application.Quit(exit);
       }
    }
}
