using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class ModelCityRegisterCapture {
 static Vector3 V(float x,float y,float z)=>new(x,y,z);
 static Vector3 W(float x,float y,float z)=>ModelCityBeyond.W(x,y,z);
 public static void Review(){
  var qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");
  try{
   bool old=Environment.GetCommandLineArgs().Contains("-p3n-before");
   var s=EditorSceneManager.OpenScene(old?"Assets/P3NRegisterQA.unity":"Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
   var l=s.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<ModelCityQ056>(true)).Single();
   var d=Path.Combine(qa,old?"p3n-before":"candidate");Directory.CreateDirectory(d);
   var map=s.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<MeshRenderer>(true)).Where(r=>{
      var b=r.bounds;return r.gameObject.layer==29||(b.max.x>151&&b.min.x<199&&b.max.z>54&&b.min.z<69);
   }).Select(r=>FormattableString.Invariant($"{r.name}\t{r.transform.parent?.name}\t{r.bounds.min:F3}\t{r.bounds.max:F3}\t{r.enabled}\t{r.gameObject.layer}\t{r.GetComponent<Collider>()?.GetType().Name}\t{r.sharedMaterial?.name}"));
   File.WriteAllLines(Path.Combine(d,"map.tsv"),map);
   l.Initialize(true);
   var state=new ModelCityQ056.State{
     glass=JsonUtility.ToJson(new ModelCityQ05.Layout{left=ModelCityQ05.Plate.Stair,right=ModelCityQ05.Plate.Span,lastBank=1,visitNorth=true}),
     sun=JsonUtility.ToJson(new ModelCityQ06.Record{angle=ModelCityQ06.Detent.Low,bank=1,crossed=true}),
     north=new ModelCityNorthGallery.Record{visited=true,released=true,crossed=true,notch=1},
     desk=new ModelCityDesk.Record{crease=2,passed=true},
     cargo=new ModelCityCargo.Record{shelf=2,entered=true,passed=true},
     beyond=new ModelCityBeyond.Record()
   };
   var conf=new P3LSheetProofFrames(l.Eyes,d);
   void S(string id,Vector3 feet,Vector3 aim,int anchor,int bits=0,bool paired=false){
     state.anchor=anchor;
     state.exhibit=new ModelCityExhibit.Record{visited=anchor>=14,owned=bits,installed=bits,paired=paired,exited=anchor>=17};
     state.beyond=new ModelCityBeyond.Record{visited=anchor>=18,open=anchor>=19,crossed=anchor>=20,finished=anchor>=21};
     if(!l.Load(JsonUtility.ToJson(state)))throw new Exception("invalid pose "+id);
     l.glass.player.enabled=false;l.Body.position=feet;l.RefreshCargoLabels();
     Vector3 eye=feet+Vector3.up*1.65f;
     l.Eyes.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye));
     conf.Still(Path.Combine(d,id+".jpg"));
     l.glass.player.enabled=true;
     File.AppendAllText(Path.Combine(d,"poses.csv"),FormattableString.Invariant($"{id},{anchor},{bits},{paired},{eye:F3},{aim:F3},{l.Eyes.fieldOfView:F4}\n"));
   }
   S("01_r09_threshold",V(157.41f,6.35f,59.55f),V(160.05f,7.46f,59.55f),13);
   S("02_exhibit_before_install",ModelCityExhibit.Entry,V(176.21f,7.58f,61.70f),14);
   S("03_exhibit_all_three_seats",V(173.16f,6.35f,62.12f),V(172.31f,7.15f,60.28f),14,7);
   S("04_on_stair",V(177.77f,7.25f,61.55f),V(187.0f,9.73f,61.55f),15,7);
   S("05_missing_bridge",ModelCityExhibit.UpperFeet,V(190.80f,8.91f,61.55f),15,1);
   S("06_bridge",V(184.8f,8.15f,61.89f),V(192.70f,9.17f,61.59f),15,7);
   S("07_original_red_gate_open",V(191.70f,8.15f,61.55f),V(196.12f,9.37f,61.55f),16,7,true);
   S("08_studio_red_door",W(-1.62f,0,-4.36f),W(-1.57f,1.04f,-12f),19,7,true);
   S("09_first_step_on_the_larger_table",W(-1.59f,-.24f,-7.14f),W(-.33f,.43f,-12.14f),20,7,true);
   S("13_dividers_on_the_real_drawing",W(-5.05f,-.24f,-9.30f),W(-7.0f,-.18f,-14.93f),20,7,true);
   S("10_held_sheet_above_the_stool",W(-1.94f,-.24f,-16.12f),W(-5.88f,-4.3f,-22.04f),21,7,true);
   S("11_turn_back_to_original",ModelCityBeyond.OutFeet,W(1.14f,2.47f,-.51f),21,7,true);
   S("12_offset_turn_back",W(-13.22f,-.24f,-12.32f),W(-1.35f,2.20f,-.07f),21,7,true);
   conf.Dispose();EditorApplication.Exit(0);
  }catch(Exception e){File.WriteAllText(Path.Combine(qa,"p3n-view-fail.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(93);}
 }
}
