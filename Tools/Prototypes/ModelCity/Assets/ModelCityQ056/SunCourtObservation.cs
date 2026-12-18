using System;
using System.IO;
using UnityEngine;

// Opt-in first-play observation. We summarize simple camera-direction proxies; we never record users or inputs.
public sealed class SunCourtObservation : MonoBehaviour
{
    public ModelCityQ056 study;
    public Transform lampWitness;
    public bool Armed {get;private set;}
    public bool Finished {get;private set;}
    public bool Tried {get;private set;}
    float lampSeen,darkGap,turning;
    bool approach,firstGap,clip,crossed,writeLocal;
    public string LastSummary {get;private set;}
    public void Arm(bool saveLocal=true){
       if(Tried||study.OnSunSide||study.glass.HasJoint)return;
       Tried=true;Armed=true;Finished=false;writeLocal=saveLocal;lampSeen=darkGap=turning=0;
       approach=firstGap=clip=crossed=false;
    }
    public bool Toggle(){
       if(Finished)return false;
       if(Armed){Armed=false;return false;}
       Arm();return Armed;
    }
    bool InFront(Vector3 target,float radius){
       var p=study.Eyes.WorldToViewportPoint(target);
       return p.z>0&&Mathf.Abs(p.x-.5f)<radius&&Mathf.Abs(p.y-.5f)<radius;
    }
    bool InView(Vector3 target,float radius){
       if(!InFront(target,radius))return false;
       var eye=study.Eyes.transform.position;
       if(!Physics.Linecast(eye,target,out var hit,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return true;
       return (hit.point-target).sqrMagnitude<.24f;
    }
    public void Sample(float dt){
       if(!Armed||Finished)return;
       var pos=study.Body.position;
       var s=study.sun;
       if(pos.z>39.1f&&pos.z<51.55f&&!approach){
           lampSeen=InView(lampWitness.position,.34f)?lampSeen+dt:0;
           approach=lampSeen>=.34f;
       }
       if(study.OnSunSide&&pos.z<52.3f&&!firstGap&&!s.ActiveBridge&&!s.Moving){
           darkGap=InView(new Vector3(109.2f,.915f,56.52f),.34f)?darkGap+dt:0;
           firstGap=darkGap>=.30f;
       }
       if(study.OnSunSide&&s.Moving&&s.Target==ModelCityQ06.Detent.Low&&!clip){
           turning=InView(new Vector3(109.2f,.915f,56.52f),.39f)?turning+dt:0;
           clip=turning>=.24f;
       }
       if(study.OnSunSide&&s.State.crossed&&pos.z>61.56f){
           crossed=true;WriteOnce();
       }
    }
    void OnApplicationQuit(){if(Armed&&!Finished)WriteOnce();}
    void WriteOnce(){
       if(!Armed||Finished)return;
       Finished=true;Armed=false;
       // No timestamp or person identifier is written in the report itself.
       string body="Sun Court first-play observation\n"
           +"camera toward visible lamp before the gap: "+(approach?"yes":"no")+"\n"
           +"camera toward lower paper before solving: "+(firstGap?"yes":"no")+"\n"
           +"camera toward lower paper during a low-angle turn: "+(clip?"yes":"no")+"\n"
           +"physically crossed the north gate: "+(crossed?"yes":"no")+"\n"
           +"Direction is a proxy, not eye tracking or evidence the player understood.\n"
           +"No name, image, audio, keystrokes or raw position history. Not transmitted.\n";
       LastSummary=body;
       if(!writeLocal)return;
       try{
          var path=Path.Combine(Application.persistentDataPath,"First-play observation");
          Directory.CreateDirectory(path);
          File.WriteAllText(Path.Combine(path,Guid.NewGuid().ToString("N").Substring(0,8)+".txt"),body);
       }catch(IOException){}catch(UnauthorizedAccessException){}
    }
}
