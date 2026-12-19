using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ModelCityHeightOfLightCapture {
 static Vector3 V(float x,float y,float z)=>new(x,y,z);
 public static void Review(){
   string q=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");
   try{
      bool old=Environment.GetCommandLineArgs().Contains("-p3s-before");
      var s=EditorSceneManager.OpenScene(old?"Assets/P3SBindingQA.unity":"Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
      var l=s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<ModelCityQ056>(true)).Single();
      l.Initialize(true);
      var state=JsonUtility.FromJson<ModelCityQ056.State>(l.Encode());
      var d=Path.Combine(q,old?"p3s-before":"candidate");Directory.CreateDirectory(d);
      var rows=new List<string>{"file,anchor,glass,sun,notch,fold,feet,target,fov"};
      using var cap=new P3LSheetProofFrames(l.Eyes,d);
      void S(string name,int anchor,Vector3 feet,Vector3 target){
         state.anchor=anchor;
         if(!l.Load(JsonUtility.ToJson(state)))throw new InvalidOperationException("invalid fixture state "+name);
         l.glass.player.enabled=false;l.Body.position=feet;l.RefreshCargoLabels();
         var eye=feet+Vector3.up*1.65f;l.Eyes.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye));
         cap.Still(Path.Combine(d,name+".jpg"));
         rows.Add(FormattableString.Invariant($"{name},{anchor},{state.glass},{state.sun},{state.north.notch},{state.desk.crease},{feet:F4},{target:F4},{l.Eyes.fieldOfView:F2}"));
         l.glass.player.enabled=true;
      }
      state.glass=JsonUtility.ToJson(new ModelCityQ05.Layout{left=ModelCityQ05.Plate.Stair,right=ModelCityQ05.Plate.Span,lastBank=1,visitNorth=true});
      S("01_reach_up_through_glass",1,V(101.50f,3.08f,35.41f),V(112.0f,5.10f,38.00f));
      S("02_workshop_through_its_original_side_opening",1,V(105.90f,3.20f,33.66f),V(111.04f,5.06f,37.80f));
      S("03_lamp_seen_before_alignment",2,V(110.74f,4.2f,50.61f),V(111.42f,9.05f,56.59f));
      state.sun=JsonUtility.ToJson(new ModelCityQ06.Record{angle=ModelCityQ06.Detent.Low,bank=1,crossed=true});
      S("04_same_lamp_after_alignment",2,V(110.74f,4.2f,50.61f),V(111.42f,9.05f,56.59f));
      S("05_actual_shadow_way_points_to_north",3,V(109.16f,4.2f,58.04f),V(110.16f,5.55f,65.8f));
      state.north=new ModelCityNorthGallery.Record{visited=true,released=true,crossed=true,notch=1};
      S("06_before_the_turn_on_actual_inner_landing",6,V(124.05f,8.4f,75.73f),V(124.20f,9.44f,80.67f));
      S("07_upper_landing_same_original_lamp_and_shadow_floor",6,V(123.86f,8.4f,75.40f),V(111.80f,6.03f,57.39f));
      S("08_upper_landing_a_step_to_the_left",6,V(122.92f,8.4f,76.55f),V(111.37f,6.23f,57.73f));
      S("09_upper_landing_table_in_foreground_lens_beyond",6,V(122.92f,8.4f,76.74f),V(110.68f,5.07f,64.90f));
      S("10_ruler_turn_toward_the_original_fold",7,V(122.39f,5.79f,69.10f),V(125.43f,7.65f,63.49f));
      S("11_the_old_room_flat",8,V(125.62f,6.35f,63.70f),V(130.67f,7.03f,62.30f));
      state.desk=new ModelCityDesk.Record{crease=2,passed=false};
      S("12_same_eye_the_paper_rises",8,V(125.62f,6.35f,63.70f),V(130.67f,7.03f,62.30f));
      S("13_in_the_raised_room_actual_open_sash",8,V(132.17f,6.35f,63.77f),V(128.89f,8.15f,55.66f));
      File.WriteAllLines(Path.Combine(d,"poses.csv"),rows);
      EditorApplication.Exit(0);
   }catch(Exception e){File.WriteAllText(Path.Combine(q,"p3s-capture-fail.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(95);}
 }
}
