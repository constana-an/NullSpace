using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ModelCitySameDeskCapture {
 static Vector3 V(float x,float y,float z)=>new(x,y,z);
 public static void Review(){
   string q=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");
   try{
      bool old=Environment.GetCommandLineArgs().Contains("-p3t-before");
      var s=EditorSceneManager.OpenScene(old?"Assets/P3TReturnQA.unity":"Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
      var l=s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<ModelCityQ056>(true)).Single();
      l.Initialize(true);
      var state=JsonUtility.FromJson<ModelCityQ056.State>(l.Encode());
      state.glass=JsonUtility.ToJson(new ModelCityQ05.Layout{left=ModelCityQ05.Plate.Stair,right=ModelCityQ05.Plate.Span,lastBank=1,visitNorth=true});
      state.sun=JsonUtility.ToJson(new ModelCityQ06.Record{angle=ModelCityQ06.Detent.Low,bank=1,crossed=true});
      state.north=new ModelCityNorthGallery.Record{visited=true,released=true,crossed=true,notch=1};
      state.desk=new ModelCityDesk.Record{crease=2,passed=true};
      state.cargo=new ModelCityCargo.Record{shelf=0};
      var d=Path.Combine(q,old?"p3t-before":"candidate");Directory.CreateDirectory(d);
      var rows=new List<string>{"file,anchor,shelf,installed,open,feet,target,fov"};
      using var cap=new P3LSheetProofFrames(l.Eyes,d);
      void Shot(string name,int anchor,Vector3 feet,Vector3 target){
         state.anchor=anchor;
         if(!l.Load(JsonUtility.ToJson(state)))throw new InvalidOperationException("invalid fixture state "+name);
         l.glass.player.enabled=false;l.Body.position=feet;l.RefreshCargoLabels();
         var eye=feet+Vector3.up*1.65f;l.Eyes.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye));
         cap.Still(Path.Combine(d,name+".jpg"));
         rows.Add(FormattableString.Invariant($"{name},{anchor},{state.cargo.shelf},{state.exhibit.installed},{state.beyond.open},{feet:F4},{target:F4},{l.Eyes.fieldOfView:F2}"));
         l.glass.player.enabled=true;
      }
      Shot("01_carried_room_at_original_rail",11,V(142.99f,6.35f,58.12f),V(142.78f,7.46f,58.91f));
      if(!old){
         l.glass.player.enabled=false;
         var tag=l.cargo.shell.GetComponentsInChildren<MeshRenderer>(true)
            .Single(r=>r.name=="P3T same corner is attached to the one moving shell");
         var e=V(142.99f,8.001f,58.079f);
         l.Eyes.transform.SetPositionAndRotation(e,Quaternion.LookRotation(tag.bounds.center-e));
         int count=cap.Mask(tag);
         File.WriteAllText(Path.Combine(q,"p3t-fixture-tag.txt"),count.ToString());
         if(count<5)throw new InvalidOperationException("actual room viewport doesn't see the case tag at plausible physical reach: "+count);
         l.glass.player.enabled=true;
      }
      state.cargo=new ModelCityCargo.Record{shelf=2,entered=true,passed=false};
      Shot("02_inside_the_same_room",12,V(154.68f,6.35f,59.55f),V(159.74f,7.61f,59.37f));
      Shot("03_joinery_approach",12,V(156.55f,6.35f,59.75f),V(159.55f,7.66f,58.08f));
      state.cargo.passed=true;
      state.exhibit=new ModelCityExhibit.Record{visited=true,owned=7,installed=1};
      Shot("04_gap_is_empty",15,V(180.58f,8.15f,61.55f),V(190.28f,8.94f,61.54f));
      state.exhibit.installed=7;
      Shot("05_same_gap_on_its_real_footway",15,V(180.58f,8.15f,61.55f),V(190.28f,8.94f,61.54f));
      Shot("06_fitted_gate",16,V(189.64f,8.15f,61.55f),V(192.18f,9.82f,61.55f));
      state.exhibit.paired=state.exhibit.exited=true;
      state.beyond=new ModelCityBeyond.Record{visited=true};
      Vector3 W(float x,float y,float z)=>ModelCityBeyond.W(x,y,z);
      Shot("07_old_desk_in_the_recognized_workshop",18,W(.81f,0,-1.05f),W(-1.14f,1.04f,2.33f));
      Shot("08_the_original_leaf",19,W(-1.62f,0,-4.30f),W(-1.54f,1.27f,-11.00f));
      state.beyond.open=true;
      Shot("09_original_door_first_step_out",19,W(-1.62f,0,-4.34f),W(-1.57f,1.03f,-12.18f));
      state.beyond.crossed=true;
      Shot("10_same_desk_seen_from_outside_the_door",20,W(-1.63f,-.24f,-8.75f),W(-1.09f,1.06f,2.35f));
      Shot("11_same_desk_a_step_to_the_left",20,W(-2.33f,-.24f,-9.35f),W(-1.09f,1.06f,2.35f));
      state.beyond.finished=true;
      Shot("12_same_workshop_rests_on_the_larger_desk",21,ModelCityBeyond.OutFeet,W(1.14f,2.47f,-.51f));
      File.WriteAllLines(Path.Combine(d,"poses.csv"),rows);
      EditorApplication.Exit(0);
   }catch(Exception e){File.WriteAllText(Path.Combine(q,"p3t-capture-fail.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(99);}
 }
}
