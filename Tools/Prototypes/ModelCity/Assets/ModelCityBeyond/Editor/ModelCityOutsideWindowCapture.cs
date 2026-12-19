using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
public static class ModelCityOutsideWindowCapture
{
 public static void Review(){
   string qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");
   try{
      bool old=Environment.GetCommandLineArgs().Contains("-p3q-before");
      var s=EditorSceneManager.OpenScene(old?"Assets/P3QOutsideQA.unity":"Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
      var d=Path.Combine(qa,old?"p3q-before":"candidate");Directory.CreateDirectory(d);
      var p=s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<ModelCityQ056>(true)).Single();
      File.WriteAllLines(Path.Combine(d,"map.tsv"),p.beyond.exactStudio.parent.GetComponentsInChildren<MeshRenderer>(true).Select(r=>
          FormattableString.Invariant($"{r.name}\t{r.transform.parent?.name}\t{r.bounds.min:F3}\t{r.bounds.max:F3}\t{r.enabled}\t{r.gameObject.layer}\t{r.GetComponent<Collider>()?.GetType().Name}\t{r.sharedMaterial?.name}")));
      p.Initialize(true);
      var st=JsonUtility.FromJson<ModelCityQ056.State>(p.Encode());
      st.glass=JsonUtility.ToJson(new ModelCityQ05.Layout{left=ModelCityQ05.Plate.Stair,right=ModelCityQ05.Plate.Span,visitNorth=true,lastBank=1});
      st.sun=JsonUtility.ToJson(new ModelCityQ06.Record{angle=ModelCityQ06.Detent.Low,bank=1,crossed=true});
      st.north=new ModelCityNorthGallery.Record{visited=true,released=true,crossed=true,notch=1};
      st.desk=new ModelCityDesk.Record{crease=2,passed=true};
      st.cargo=new ModelCityCargo.Record{shelf=2,entered=true,passed=true};
      st.exhibit=new ModelCityExhibit.Record{visited=true,owned=7,installed=7,paired=true,exited=true};
      var poses=new System.Collections.Generic.List<string>();
      using var f=new P3LSheetProofFrames(p.Eyes,d);
      void S(string id,Vector3 feet,Vector3 at,int a,bool open){
         st.anchor=a;st.beyond=new ModelCityBeyond.Record{visited=true,open=open,crossed=a>=20,finished=a>=21};
         if(!p.Load(JsonUtility.ToJson(st)))throw new Exception("bad "+id);
         p.glass.player.enabled=false;p.Body.position=feet;p.RefreshCargoLabels();
         var eye=feet+Vector3.up*1.65f;p.Eyes.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(at-eye));
         f.Still(Path.Combine(d,id+".jpg"));p.glass.player.enabled=true;
         poses.Add(FormattableString.Invariant($"{id}\t{eye:F3}\t{at:F3}\t{a}\t{open}\t{p.Eyes.fieldOfView:F4}"));
      }
      Vector3 W(float x,float y,float z)=>ModelCityBeyond.W(x,y,z);
      S("01_old_room_first_desk",W(.81f,0,-2.48f),W(1.82f,1.28f,1.63f),18,false);
      S("02_old_red_leaf_before_open",W(-1.62f,0,-4.23f),W(-1.57f,1.04f,-12f),19,false);
      S("03_through_open_gate",W(-1.62f,0,-4.36f),W(-1.57f,1.04f,-12f),19,true);
      S("04_first_paper_step",W(-1.59f,-.24f,-7.14f),W(-.33f,.43f,-12.14f),20,true);
      S("05_same_plan_to_near_outside",W(-5.05f,-.24f,-9.30f),W(-7f,-.18f,-14.93f),20,true);
      S("06_walk_to_original_table_edge",W(-3.96f,-.24f,-14.10f),W(-.93f,-.73f,-24.36f),21,true);
      S("07_drop_over_the_old_stool",W(-1.94f,-.24f,-16.12f),W(-5.88f,-4.3f,-22.04f),21,true);
      S("08_look_southward_on_same_edge",W(-1.94f,-.24f,-16.12f),W(-1.04f,.60f,-30.84f),21,true);
      S("09_turn_back_to_original",ModelCityBeyond.OutFeet,W(1.14f,2.47f,-.51f),21,true);
      S("10_turn_back_offset",W(-13.22f,-.24f,-12.32f),W(-1.35f,2.20f,-.07f),21,true);
      S("11_later_side_across_the_old_east_window",W(-7.68f,-.24f,-12.32f),W(13.96f,4.44f,-3.0f),21,true);
      S("12_onward_look_to_lower_workroom",W(-5.93f,-.24f,-14.58f),W(-4.06f,-3.88f,-25.1f),21,true);
      File.WriteAllLines(Path.Combine(d,"poses.csv"),poses);EditorApplication.Exit(0);
   }catch(Exception e){File.WriteAllText(Path.Combine(qa,"p3q-view-fail.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(96);}
 }
}
