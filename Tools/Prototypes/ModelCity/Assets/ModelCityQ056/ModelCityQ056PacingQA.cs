using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
public sealed partial class ModelCityQ056
{
    static bool P4UAudit=>Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p4u-guards")>=0&&ModelCitySound.Trace;
    const float P4UDt=.02f;
    void P4UFootStep(Vector3 w){
       Vector3 old=Body.position;int a=glass.Recoveries,b=sun.Recoveries;
       Step(w,P4UDt);ModelCitySound.Frame();
       if(a!=glass.Recoveries||b!=sun.Recoveries||Vector3.Distance(old,Body.position)>.12f)
          throw new InvalidOperationException("P4U real crossing, not relocation or a fall");
    }
    void P4UFootTo(float x,float y,float z,float yaw){
       var t=new Vector3(x,y,z);int i;
       for(i=0;i<730;i++){
          var d=t-Body.position;d.y=0;
          RegisterAim(Mathf.MoveTowardsAngle(Body.eulerAngles.y,yaw,96f*P4UDt),Mathf.MoveTowards(pitch,5f,55f*P4UDt));
          if(d.magnitude<.047f)break;
          P4UFootStep(d.normalized*Mathf.Min(.88f,d.magnitude*9));
       }
       if(i>=730||Math.Abs(Body.position.y-y)>.13f)throw new InvalidOperationException("P4U gate actual reached "+Body.position.ToString("F5")+" vs "+t.ToString("F5"));
    }
    void P4UPause(int frames){for(int i=0;i<frames;i++)P4UFootStep(Vector3.zero);}
    void P4UCancelAudition(string qa)
    {
       if(!P4UAudit)return;
       if(Anchor!=0||glass.HasJoint||OnSunSide)throw new InvalidOperationException("start early audio rollback on real unsolved workshop return");
       string clean=Encode();
       var plan=new List<string>();
       void Need(bool ok,string msg){if(!ok)throw new InvalidOperationException("P4U glass rollback: "+msg);}
       int accepted=ModelCitySound.ProofCount("glass_lock");
       void Seat(){
          P4UFootTo(94.08f,0,32.93f,172);glass.Select(ModelCityQ05.Plate.Stair);
          Need(Operate(false),"first real A");
          P4UFootTo(92.96f,0,32.97f,174);glass.Select(ModelCityQ05.Plate.Span);
          Need(Operate(false)&&glass.HasJoint,"real B already carries immediately, only the sound is allowed to settle");
       }
       ModelCitySound.Begin("p4u-guard",50);
       try{
          Seat();Need(Operate(true)&&!glass.HasJoint,"F undoes the new joint before its delayed physical resonance");P4UPause(16);
          Need(ModelCitySound.ProofCount("glass_lock")==accepted,"canceled physical joint has no delayed success sound");
          plan.Add("PASS: worked the original two E slots, immediate true A/B state, then withdrew with F at the real handle before the ring; no ghost latch after 320 ms.");
          Need(Load(clean)&&Anchor==0&&!glass.HasJoint,"original unsolved safe checkpoint");
          Seat();
          Need(Load(clean)&&Anchor==0&&!glass.HasJoint,"load the original safe checkpoint while resonance was pending");P4UPause(16);
          Need(ModelCitySound.ProofCount("glass_lock")==accepted,"restoring did not emit a delayed click");
          plan.Add("PASS: restoring the safe unsolved checkpoint during the scheduled sound canceled it; no false click or step.");
          Seat();P4UPause(16);
          Need(ModelCitySound.ProofCount("glass_lock")==accepted+1&&glass.HasJoint,
               "one held, physically joined seat gets exactly one response");
          plan.Add("PASS: fitting again and leaving the true joint seated produced exactly one response.");
       }finally{ModelCitySound.End();}
       Need(Load(clean)&&!glass.HasJoint&&Anchor==0,"ordinary signed chapter resumes from the unchanged unsolved gate");
       File.WriteAllLines(Path.Combine(qa,"p4u-guard-proof.txt"),plan);
    }
    void P4UReverseAudition(string qa)
    {
       if(!P4UAudit)return;
       int seams=Traversals,a=glass.Recoveries,b=sun.Recoveries;string checkpoint=Encode();
       if(!OnSunSide||!sun.ActiveBridge||Anchor!=3)throw new InvalidOperationException("P4U reverse proof begins at the actual solved far bank");
       ModelCitySound.Begin("p4u-reverse",50f);
       try{
          P4UFootTo(109,4.2f,55.2f,180);
          if(sun.Request(ModelCityQ06.Detent.High))throw new InvalidOperationException("occupied bridge cannot move; silence never alters lock");
          P4UFootTo(109,4.2f,49.14f,180);P4UFootTo(109,3.82f,45.30f,180);
          P4UFootTo(109,3.44f,42.66f,180);P4UFootTo(108.77f,3.26f,41.55f,180);P4UFootTo(108.39f,3.20f,40.34f,180);P4UPause(12);
          if(OnSunSide||Traversals!=seams+1||!glass.HasJoint||!sun.ActiveBridge)
             throw new InvalidOperationException("P4U reverse solved seam must be the old physical ramp");
          P4UFootTo(108.77f,3.26f,41.55f,0);P4UFootTo(109,3.44f,42.66f,0);
          P4UFootTo(109,3.82f,45.30f,0);P4UFootTo(109,4.20f,49.14f,0);
          P4UFootTo(109,4.20f,55.20f,0);P4UFootTo(109,4.20f,62.07f,0);
          if(!OnSunSide||Traversals!=seams+2||Anchor!=3||!sun.ActiveBridge||a!=glass.Recoveries||b!=sun.Recoveries)
             throw new InvalidOperationException("P4U exact true return reach after both reversible sounds");
       }finally{ModelCitySound.End();}
       if(!Load(checkpoint)||Anchor!=3||!sun.ActiveBridge||!glass.HasJoint)throw new InvalidOperationException("ordinary far-bank checkpoint retained");
       File.WriteAllText(Path.Combine(qa,"p4u-reverse-proof.txt"),
          "PASS: real shadow and ramp back toward glass and forward again, two additional supported seams, existing occupied-bridge lock, no new pose cut, preserved solved checkpoint. Stereo bed envelope is sampled from the native mixer input, not anyone's speakers.\n");
    }
}
