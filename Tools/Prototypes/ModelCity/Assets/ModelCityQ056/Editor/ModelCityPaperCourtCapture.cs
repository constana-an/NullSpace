using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
public static class ModelCityPaperCourtCapture
{
 static Vector3 V(float x,float y,float z)=>new(x,y,z);
 public static void Review(){
  var qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");
  try{
   bool old=Environment.GetCommandLineArgs().Contains("-p3o-before");
   var s=EditorSceneManager.OpenScene(old?"Assets/P3ODayCourtQA.unity":"Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
   var l=s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<ModelCityQ056>(true)).Single();
   var d=Path.Combine(qa,old?"p3o-before":"candidate");Directory.CreateDirectory(d);
   var all=s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MeshRenderer>(true));
   void Map(string name,float ax,float bx,float az,float bz)=>
      File.WriteAllLines(Path.Combine(d,name+".tsv"),all.Where(r=>{
         var v=r.bounds;return r.gameObject.layer==0&&v.max.x>ax&&v.min.x<bx&&v.max.z>az&&v.min.z<bz;
      }).Select(r=>FormattableString.Invariant($"{r.name}\t{r.transform.parent?.name}\t{r.bounds.min:F3}\t{r.bounds.max:F3}\t{r.enabled}\t{r.gameObject.activeInHierarchy}\t{r.GetComponent<Collider>()?.GetType().Name}\t{r.sharedMaterial?.name}")));
   Map("original_early_surroundings",87,133,26,68);
   Map("original_last_exhibit",165,209,53,84);
   l.Initialize(true);
   var state=JsonUtility.FromJson<ModelCityQ056.State>(l.Encode());
   var poses=new System.Collections.Generic.List<string>();
   using var film=new P3LSheetProofFrames(l.Eyes,d);
   void S(string n,int anchor,Vector3 feet,Vector3 target){
      state.anchor=anchor;
      if(!l.Load(JsonUtility.ToJson(state)))throw new Exception("fixture not valid "+n);
      l.glass.player.enabled=false;l.Body.position=feet;l.RefreshCargoLabels();
      var eye=feet+Vector3.up*1.65f;
      l.Eyes.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye));
      film.Still(Path.Combine(d,n+".jpg"));
      poses.Add(FormattableString.Invariant($"{n},{anchor},{state.glass},{state.sun},{eye:F3},{target:F3},{l.Eyes.fieldOfView:F4}"));
      l.glass.player.enabled=true;
   }
   S("01_original_glass_arrival",0,V(92.43f,0,34.27f),V(103.10f,1.50f,37.71f));
   S("02_same_empty_glass_receivers",0,V(94.70f,0,34.56f),V(102.71f,1.95f,35.63f));
   state.glass=JsonUtility.ToJson(new ModelCityQ05.Layout{left=ModelCityQ05.Plate.Stair,right=ModelCityQ05.Plate.Span,visitNorth=true,lastBank=1});
   S("03_same_glass_receivers_installed",0,V(94.70f,0,34.56f),V(102.71f,1.95f,35.63f));
   S("04_from_the_same_upper_tread",1,V(101.50f,3.08f,35.41f),V(110.80f,5.15f,40.14f));
   S("05_walking_the_original_span",1,V(105.90f,3.20f,33.66f),V(110.35f,5.11f,40.7f));
   S("06_real_ramp_towards_light_court",1,V(108.77f,3.26f,41.55f),V(109.2f,5.30f,57.89f));
   S("07_gap_from_the_original_approach",2,V(109,4.2f,49.13f),V(109.11f,4.82f,57.90f));
   S("08_look_to_west_bay",2,V(109,4.2f,51.14f),V(103.60f,5.02f,56.37f));
   state.sun=JsonUtility.ToJson(new ModelCityQ06.Record{angle=ModelCityQ06.Detent.Middle,bank=0});
   S("09_two_shadows_from_the_real_rail",2,V(110.38f,4.2f,51.31f),V(109.394f,2.831f,53.742f));
   state.sun=JsonUtility.ToJson(new ModelCityQ06.Record{angle=ModelCityQ06.Detent.Low,bank=1,crossed=true});
   S("10_solving_same_eye",2,V(109,4.2f,49.13f),V(109.11f,4.82f,57.90f));
   S("11_offset_on_the_real_shadow_bridge",2,V(109.23f,4.2f,56.45f),V(108.45f,5.93f,65.79f));
   state.north=new ModelCityNorthGallery.Record{visited=true,released=true,crossed=true,notch=1};
   state.desk=new ModelCityDesk.Record{crease=2,passed=true};
   state.cargo=new ModelCityCargo.Record{shelf=2,entered=true,passed=true};
   state.exhibit=new ModelCityExhibit.Record{visited=true,owned=7,installed=7};
   S("12_stair_to_last_exhibit_bridge",15,V(179.20f,7.78f,61.55f),V(191.4f,9.53f,61.64f));
   S("13_window_along_last_exhibit_bridge",15,V(184.79f,8.15f,61.91f),V(193.13f,8.88f,69.01f));
   S("14_window_from_the_other_side",16,V(189.2f,8.15f,61.62f),V(185.89f,7.98f,71.04f));
   S("15_final_real_red_gate",16,V(189.54f,8.15f,61.55f),V(195.66f,9.46f,61.55f));
   File.WriteAllLines(Path.Combine(d,"poses.csv"),poses);
   EditorApplication.Exit(0);
  }catch(Exception e){File.WriteAllText(Path.Combine(qa,"p3o-view-fail.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(93);}
 }
}
