using System;
using System.IO;
using System.Linq;
using UnityEngine;
using A=ModelCityTwoViewAudit;

public sealed partial class ModelCityQ056{
 void P5ANorthReplay(){
  var root=Path.GetDirectoryName(ModelCityChapterStitch.Report);
  try{
   var a=FindAnyObjectByType<ModelCityFoldedProof>();
   var paper=a.actualReceiver as MeshRenderer;var section=a.northThreshold as MeshRenderer;
   var opt=FindAnyObjectByType<ModelCityCenteredPaperReceiver>();
   var bench=northGallery.GetComponentsInChildren<MeshRenderer>(true).Single(r=>r.name=="Solid table top");
   var bridge=sun.bridgeSurface.Single() as MeshRenderer;
   var state=Encode();int anchor=Anchor;A.Need(anchor==3&&sun.ActiveBridge&&sun.State.crossed&&glass.HasJoint,"actual completed shadow route save, same original scene");
   float slide=0;
   Vector3 Target(float x,float z,float y=4.20f)=>new(x,y,z);
   for(int v=0;v<2;v++){
      slide=v==0?0:.30f;
      A.Need(Load(state)&&Anchor==3&&sun.ActiveBridge,"cold safe north bank per route");
      using var r=new A(Eyes,a,Path.Combine(root,v==0?"north-center":"north-offset"));
      const float t=1f/24f;
      int falls=glass.Recoveries+sun.Recoveries+northGallery.Falls;
      float cal(float s,float end,float f)=>s+Mathf.DeltaAngle(s,end)*Mathf.SmoothStep(0,1,f);
      void View(float yaw,float p,bool frame){
        Body.rotation=Quaternion.Euler(0,yaw,0);pitch=p;Eyes.transform.localRotation=Quaternion.Euler(p,0,0);if(frame)r.Frame();
      }
      void Wait(float sec,float yaw,float p,bool frame=true){
         for(int i=0;i<Mathf.RoundToInt(sec/t);i++){Step(Vector3.zero,t);View(yaw,p,frame);}
      }
      void Aim(Vector3 point,out float yaw,out float tilt){
         var d=Quaternion.LookRotation(point-Eyes.transform.position,Vector3.up).eulerAngles;yaw=d.y;tilt=Mathf.Clamp(Mathf.DeltaAngle(0,d.x),-42,42);
      }
      void Mark(string label,MeshRenderer m,MeshRenderer n=null,Light l=null,MeshRenderer interesting=null)=>r.Mark(label,Body,Anchor,m,n,l,interesting);
      void Walk(Vector3 goal,float y0,float y1,float p0,float p1,bool film=true){
         var o=Body.position;float total=new Vector2(goal.x-o.x,goal.z-o.z).magnitude;
         int j=0;
         for(;j<740;j++){
           var d=goal-Body.position;d.y=0;if(d.magnitude<.047f)break;
           float k=1-Mathf.Clamp01(d.magnitude/Mathf.Max(.01f,total));
           var old=Body.position;Step(d.normalized*Mathf.Min(.85f,d.magnitude*9f),t);
           A.Need(Vector3.Distance(old,Body.position)<.23f,"nonphysical jump under new section");
           View(cal(y0,y1,k),Mathf.Lerp(p0,p1,k),film);
         }
         A.Need(j<740&&Mathf.Abs(goal.y-Body.position.y)<.16f&&falls==glass.Recoveries+sun.Recoveries+northGallery.Falls,
                "bridge and gallery hold the true step "+goal+" actual "+Body.position);
         Wait(.16f,y1,p1,film);
      }
      Walk(Target(109+slide,60.38f),175,180,0,0,false);
      Walk(Target(109+slide,51.18f),180,180,0,0,false);
      A.Need(sun.ActiveBridge&&Anchor==2,"reverse walked on true shadow");
      Wait(.45f,0,6);Mark("00-real-south-lip",paper,bridge);
      Walk(Target(109+slide,53.36f),0,0,6,10);
      Mark("01-original-supported-entry",paper,bridge,opt.oldSource);
      Aim(new Vector3(110.88f,3.19f,57.54f),out var y,out var p);
      Walk(Target(109+slide,55.46f),0,Mathf.Clamp(y,6,20),10,Mathf.Clamp(p,11,21));
      Mark("02-lit-fold-spills-under-old-span",paper,bridge,opt.oldSource);
      Aim(new Vector3(111.11f,3.31f,58.03f),out y,out p);
      Walk(Target(109+slide,57.81f),17,Mathf.Clamp(y,8,33),16,Mathf.Clamp(p,12,23));
      Mark("03-fold-at-near-crossing",paper,bridge,opt.oldSource);
      Walk(Target(109+slide,60.65f),22,0,19,0);
      Mark("04-shadow-crossed-not-a-fake-board",section,bridge,null,bench);
      A.Need(Anchor==3&&sun.State.crossed&&sun.ActiveBridge,"true state kept");
      Walk(Target(109+slide,62.94f),0,0,0,0);
      Mark("05-look-through-actual-removed-screen",section,null,null,bench);
      Walk(Target(109+slide,66.30f),0,8,0,1);
      Mark("06-real-table-in-depth",section,null,null,bench);
      Walk(Target(109+slide*.75f,69.46f),8,21,1,6);
      Aim(bench.bounds.center,out y,out p);
      Walk(Target(109.13f+slide*.45f,71.42f),21,Mathf.Clamp(y,20,95),6,Mathf.Clamp(p,4,25));
      Wait(.38f,Mathf.Clamp(y,20,95),Mathf.Clamp(p,4,25));Mark("07-worktable-not-another-surface",section,null,null,bench);
      A.Need(northGallery.Active&&sun.State.crossed&&sun.ActiveBridge&&Anchor==4&&!northGallery.State.released,"actual north room reached, same clamp gate");
   }
   ModelCityChapterStitch.Finish(0,"PASS: same real illuminated paper, supported shadow bridge and north working room from two legal continuous inputs; prior reverse route safe, unchanged glass/sun/clamp states. A/B camera frames at same simulated steps.");
  }catch(Exception e){ModelCityChapterStitch.Finish(94,"FAIL: "+e);}
 }
}
