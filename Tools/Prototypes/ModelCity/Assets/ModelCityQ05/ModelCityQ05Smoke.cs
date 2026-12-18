using System;
using System.IO;
using UnityEngine;

public sealed partial class ModelCityQ05
{
    void NativeSmoke(){
       smokeSave=Path.Combine(Application.temporaryCachePath,"isolated-q05-"+Guid.NewGuid().ToString("N")+".json");
       int rc=0;
       void Need(bool ok,string reason){if(!ok)throw new Exception("Mac Q05 executable: "+reason);}
       void To(float x,float y,float z){
          var dst=new Vector3(x,y,z);int i;int saved=Recoveries;
          for(i=0;i<700;i++){
             var d=dst-Body.position;d.y=0;
             if(d.magnitude<.05f)break;
             Step(d.normalized*Mathf.Min(1,d.magnitude*9),.020f);
          }
          for(int j=0;j<8;j++)Step(Vector3.zero,.020f);
          Need(i<700&&Mathf.Abs(Body.position.y-y)<.12f&&Recoveries==saved,"walking to "+dst.ToString("F3")+" actual "+Body.position.ToString("F3"));
       }
       try{
          Initialize(true);
          Need(eyes.fieldOfView==64&&player.height==1.78f,"unchanged controller contract");
          To(94.06f,0,32.92f);Select(Plate.Offset);Need(NearbyCommand(false)&&State.left==Plate.Offset,"wrong C fits physically");
          Need(TryLoad(File.ReadAllText(SavePath))&&State.left==Plate.Offset,"read actual wrong-placement file");
          To(94.06f,0,32.92f);Need(NearbyCommand(true),"pull wrong part at rack");
          Select(Plate.Stair);Need(NearbyCommand(false),"fit left stair");To(92.95f,0,32.94f);
          Select(Plate.Span);Need(NearbyCommand(false)&&HasJoint,"fit right span");
          To(94.74f,0,34.56f);To(95.14f,0,35.41f);To(102.18f,3.2f,35.41f);
          To(102.13f,3.2f,33.64f);To(104.91f,3.2f,33.64f);
          Need(!Command(1,Plate.Empty,true)&&State.right==Plate.Span,"cannot pull while crossing");
          To(108.20f,3.2f,33.64f);To(108.28f,3.2f,40.15f);To(108.59f,3.2f,41.42f);
          Need(State.visitNorth&&State.lastBank==1,"real north frame crossing saved");
          Need(TryLoad(File.ReadAllText(SavePath))&&State.lastBank==1&&State.visitNorth&&HasJoint,"real far-side save file reload");
          To(108.38f,3.2f,33.64f);To(102.15f,3.2f,33.64f);To(102.14f,3.2f,35.41f);To(95.14f,0,35.41f);To(94.70f,0,33.62f);
          Need(TryLoad(File.ReadAllText(SavePath))&&State.lastBank==0&&State.visitNorth&&HasJoint,"real west-side save file reload");
          Debug.Log("Q05_NATIVE_PLAYER_SMOKE_PASS: built Mac binary; ordinary CharacterController all the way over and back; seat selection via nearest handles; occupancy lock; actual atomically written file reread on both banks.");
       }catch(Exception e){rc=71;Debug.LogException(e);}
       finally{
           try{if(File.Exists(SavePath))File.Delete(SavePath);if(File.Exists(SavePath+".tmp"))File.Delete(SavePath+".tmp");}catch(IOException){}
           Application.Quit(rc);
       }
    }
}
