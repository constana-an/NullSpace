using System;
using System.Linq;
using System.IO;
using UnityEngine;
using A=ModelCityTwoViewAudit;

public sealed partial class ModelCityP0{
 void P5AOpeningReplay(){
  var root=Path.GetDirectoryName(ModelCityChapterStitch.Report);
  try{
   var art=FindAnyObjectByType<ModelCityFoldedProof>();
   var scale=art.made[0] as MeshRenderer;var small=art.exactBlank as MeshRenderer;var board=art.made[2] as MeshRenderer;
   var hand=studio.GetComponentsInChildren<MeshRenderer>(true).Single(r=>r.name=="P3H actual hand-size folding square");
   var starting=TestSerialization();int beforeEvents=Events.Count;
   A.Need(Zone==0&&State.stage==0&&starting.Length>0&&beforeEvents==0,"real ordinary birth");
   for(int k=0;k<2;k++){
    A.Need(TestLoad(starting)&&Zone==0&&State.stage==0,"same safe fresh position");
    using var r=new A(playerCamera,art,Path.Combine(root,k==0?"workbench-center":"workbench-offset"));
    float arm=k==0?0f:1f;
    const float t=1f/24f;
    void View(float yaw,float down){Body.rotation=Quaternion.Euler(0,yaw,0);pitch=down;playerCamera.transform.localRotation=Quaternion.Euler(down,0,0);r.Frame();}
    void Mark(string s,MeshRenderer a,MeshRenderer b=null)=>r.Mark(s,Body,State.stage,a,b,null,hand);
    void Wait(int n,float yaw,float down){for(int i=0;i<n;i++){SimMove(Vector3.zero,t);View(yaw,down);}}
    void Walk(Vector3 goal,float yaw0,float yaw1,float pitch0,float pitch1,float pace=.86f){
       Vector3 begin=Body.position;float span=(new Vector2(goal.x-begin.x,goal.z-begin.z)).magnitude;int i=0;
       for(;i<510;i++){
          var d=goal-Body.position;d.y=0;if(d.magnitude<.048f)break;
          float f=Mathf.SmoothStep(0,1,1-Mathf.Clamp01(d.magnitude/Mathf.Max(.01f,span)));var prior=Body.position;
          SimMove(d.normalized*Mathf.Min(d.magnitude*10,pace),t);
          A.Need(Mathf.Abs(prior.y-Body.position.y)<.20f&&Vector3.Distance(prior,Body.position)<.20f&&Body.position.y>-.20f,"new art cannot change real floor");
          View(Mathf.Lerp(yaw0,yaw1,f),Mathf.Lerp(pitch0,pitch1,f));
       }
       A.Need(i<510,"blocked opening path "+goal+" actual "+Body.position);Wait(4,yaw1,pitch1);
    }
    Wait(17,20,0);Mark("00-original-spawn",small,board);
    Walk(new Vector3(-38.10f-arm*.26f,0,-3.10f-arm*.19f),20,31+arm*10,0,29+arm*2,.72f);
    Wait(12,31+arm*10,29+arm*2);Mark("01-original-table-approach",small,board);
    Walk(new Vector3(-40.85f,0,-3.48f-arm*.24f),31+arm*10,-4,29+arm*2,2);
    Mark("02-real-red-latch",firstGateRegister.arm.GetComponent<MeshRenderer>());
    var h=hot.Single(a=>a.id=="enter");
    A.Need(InReach(h)&&PressFirstRegister(h),"same old latch only when reached");
    for(int i=0;i<22&&Zone==0;i++){SimMove(Vector3.zero,t);if(Zone==0)View(-4,2);}
    A.Need(Zone==1&&State.stage==1&&Events.Count==k+1&&Mathf.Abs(Body.eulerAngles.y-58)<.08f,
           "real G01 input reaches exact paired landing with unchanged heading");
    Wait(15,58,0);Mark("03-through-old-red-door",scale);
    Walk(new Vector3(13.14f,0,15.56f-arm*.24f),58,60,0,-4);
    Mark("04-same-sawn-stock-overhead",scale);
    Walk(new Vector3(15.42f,0,16.62f-arm*.30f),60,60,-4,-2,.88f);
    Mark("05-ordinary-step-past-bare-ribs",scale);
    Walk(new Vector3(17.63f,0,18.12f-arm*.21f),60,62,-2,0,.90f);
    Wait(11,62,0);Mark("06-open-street",scale);
   }
   ModelCityChapterStitch.Finish(0,"PASS: studio fresh spawn, center and biased real paths, original first latch, authored paired landing and gait, unchanged 64-degree eye. No altered gameplay camera.");
  }catch(Exception e){ModelCityChapterStitch.Finish(94,"FAIL: "+e);}
 }
}
