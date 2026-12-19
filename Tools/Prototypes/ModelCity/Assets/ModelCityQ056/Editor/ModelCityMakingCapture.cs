using System;
using System.Linq;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
public static class ModelCityMakingCapture
{
  public static void Review()
  {
   var q=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(q);
   try{
     bool old=Environment.GetCommandLineArgs().Contains("-p3m-before");
     var s=EditorSceneManager.OpenScene(old?"Assets/P3MAssemblyQA.unity":"Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
     var e=s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<ModelCityQ056>(true)).Single();
     var d=Path.Combine(q,old?"p3m-before":"candidate");Directory.CreateDirectory(d);
     e.Initialize(true);
     var state=JsonUtility.FromJson<ModelCityQ056.State>(e.Encode());
     state.glass=JsonUtility.ToJson(new ModelCityQ05.Layout{left=ModelCityQ05.Plate.Stair,right=ModelCityQ05.Plate.Span,lastBank=1,visitNorth=true});
     state.sun=JsonUtility.ToJson(new ModelCityQ06.Record{angle=ModelCityQ06.Detent.Low,bank=1,crossed=true});
     string csv="frame,anchor,Q07.notch,Q08.crease,Q09.shelf,feet,look,FOV\n";
     void At(int anchor,bool released,int notch,bool crossed,int fold,bool passed,int shelf,bool inside, bool done=false)
     {
        state.anchor=anchor;
        state.north=new ModelCityNorthGallery.Record{visited=anchor>=5||released||crossed,released=released,notch=notch,crossed=crossed};
        state.desk=new ModelCityDesk.Record{crease=fold,passed=passed};
        state.cargo=new ModelCityCargo.Record{shelf=shelf,entered=inside,passed=done};
        if(!e.Load(JsonUtility.ToJson(state)))throw new Exception("unreachable mock fixture "+anchor);
     }
     void Shot(string n,Vector3 feet,Vector3 look)
     {
        e.glass.player.enabled=false;e.Body.position=feet;
        e.RefreshCargoLabels();
        var cam=e.Eyes;var before=cam.transform.rotation;
        var eye=feet+Vector3.up*1.65f;cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(look-eye));
        var rt=new RenderTexture(1000,562,24,RenderTextureFormat.ARGB32){antiAliasing=4};rt.Create();
        var img=new Texture2D(1000,562,TextureFormat.RGB24,false);
        cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
        img.ReadPixels(new Rect(0,0,1000,562),0,0);img.Apply();
        File.WriteAllBytes(Path.Combine(d,n+".jpg"),img.EncodeToJPG(93));
        cam.targetTexture=null;RenderTexture.active=null;rt.Release();UnityEngine.Object.DestroyImmediate(img);
        cam.transform.rotation=before;e.glass.player.enabled=true;
        csv+=FormattableString.Invariant($"{n},{e.Anchor},{state.north.notch},{state.desk.crease},{state.cargo.shelf},{feet:F3},{look:F3},{cam.fieldOfView:F2}\n");
     }
     At(4,false,0,false,0,false,0,false);
     Shot("01_from_shadow_court_into_north",V(109,4.2f,65.84f),V(109.52f,5.15f,71.35f));
     Shot("02_same_real_model_bench",V(109.34f,4.2f,71.52f),V(109.43f,4.84f,72.53f));
     At(5,false,0,false,0,false,0,false);
     Shot("03_upper_room_at_real_clamp_before_release",V(123.56f,8.4f,68.52f),V(124.72f,8.95f,71.86f));
     At(6,true,1,true,0,false,0,false);
     Shot("04_actual_upper_bridged_landing",V(124.31f,8.4f,75.75f),V(124.42f,9.87f,80.20f));
     Shot("05_three_levels_from_the_original_high_window",V(122.91f,8.4f,76.80f),V(111.54f,5.38f,70.77f));
     At(7,true,1,true,0,false,0,false);
     Shot("06_under_the_old_L1_side_gate_approach_to_ruler",V(111.63f,4.2f,73.69f),V(119.69f,5.65f,73.79f));
     Shot("16_actual_near_reel_from_the_approach",V(114.19f,4.2f,73.69f),V(115.53f,3.94f,75.04f));
     Shot("07_TOP_at_actual_ruler_turn",V(120.69f,5.28f,73.69f),V(123.09f,6.64f,66.64f));
     At(8,true,1,true,0,false,0,false);
     Shot("08_sheet_flat_at_original_printer",V(125.62f,6.35f,63.70f),V(131.78f,6.84f,63.73f));
     At(8,true,1,true,2,false,0,false);
     Shot("09_same_crease_now_real_room",V(125.62f,6.35f,63.70f),V(131.78f,6.84f,63.73f));
     Shot("10_under_raised_paper_looking_into_R09",V(132.17f,6.35f,63.77f),V(138.14f,7.25f,63.76f));
     At(10,true,1,true,2,true,0,false);
     Shot("11_oversize_admission_at_actual_R09_gallery",V(139.05f,6.35f,64.17f),V(145.81f,7.31f,63.77f));
     At(11,true,1,true,2,true,0,false);
     Shot("17_same_eye_on_small_tag_at_press",V(142.99f,6.35f,58.12f),V(143.178f,7.518f,58.921f));
     Shot("12_original_feed_shell_before_scaling",V(142.99f,6.35f,58.12f),V(143.00f,7.48f,61.79f));
     At(10,true,1,true,2,true,2,false);
     Shot("13_same_R09_now_in_actual_frame",V(145.58f,6.35f,63.73f),V(148.82f,7.55f,63.69f));
     At(12,true,1,true,2,true,2,true);
     Shot("14_inside_same_room",V(152.85f,6.35f,59.55f),V(158.96f,7.74f,59.83f));
     Shot("18_same_eye_on_large_tag_in_room",V(156.64f,6.35f,59.93f),V(156.44f,7.729f,58.101f));
     Shot("15_turn_back_inside_same_room",V(156.13f,6.35f,59.88f),V(151.81f,7.43f,59.57f));
     File.WriteAllText(Path.Combine(d,"poses.csv"),csv);
     File.WriteAllLines(Path.Combine(d,"map.tsv"),s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<MeshRenderer>(true)).Where(r=>
     {
        var b=r.bounds;return b.max.x>100f&&b.min.x<161.5f&&b.min.z<83.2f&&b.max.z>55.30f;
     }).Select(r=>FormattableString.Invariant($"{r.name}\t{r.transform.parent?.name}\t{r.bounds.min:F3}\t{r.bounds.max:F3}\t{r.enabled}\t{r.gameObject.layer}\t{r.GetComponent<Collider>()?.GetType().Name}\t{r.sharedMaterial?.name}")));
     EditorApplication.Exit(0);
   }catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(q,"p3m-view-fail.txt"),e.ToString());EditorApplication.Exit(91);}
  }
  static Vector3 V(float x,float y,float z)=>new(x,y,z);
}
