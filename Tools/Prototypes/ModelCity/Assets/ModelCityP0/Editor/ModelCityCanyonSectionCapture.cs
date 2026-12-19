using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
public static class ModelCityCanyonSectionCapture
{
    public static void Review()
    {
       string dir=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");
       try{
          var b3=Environment.GetCommandLineArgs().Contains("-p3b-before");
          var c3=Environment.GetCommandLineArgs().Contains("-p3c-before");
          var d3=Environment.GetCommandLineArgs().Contains("-p3d-before");
          var e3=Environment.GetCommandLineArgs().Contains("-p3e-before");
          var f3=Environment.GetCommandLineArgs().Contains("-p3f-before");
          var g3=Environment.GetCommandLineArgs().Contains("-p3g-before");
          var old=b3||c3||d3||e3||f3||g3;
          var s=EditorSceneManager.OpenScene(g3?"Assets/P3GExteriorQA.unity":f3?"Assets/P3FLightQA.unity":e3?"Assets/P3EStreetQA.unity":d3?"Assets/P3DMountQA.unity":c3?"Assets/P3CBackgroundQA.unity":b3?"Assets/P3BCanyonQA.unity":"Assets/ModelCityP0/ModelCity_P0.unity");
          var p=s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<ModelCityP0>(true)).Single();
          bool after=p.city.Cast<Transform>().Any(o=>o.name=="P2D / continuous draft bed beneath the pencil");
          string f=Path.Combine(dir,g3?"p3g-before":f3?"p3f-before":e3?"p3e-before":d3?"p3d-before":c3?"p3c-before":b3?"p3b-before":after?"candidate":"baseline");Directory.CreateDirectory(f);
          p.Initialize(true);
          void C(string name,Vector3 feet,Vector3 look,int stage,int zone=1)
          {
             bool active=p.TestLoad(JsonUtility.ToJson(new ModelCityP0.Progress{stage=stage,at=zone==1?"penW":"studio"}));
             if(!active||p.Zone!=zone)throw new Exception("invalid local photo setup");
             p.player.enabled=false;p.Body.position=feet;
             var c=p.playerCamera;var eye=feet+Vector3.up*1.65f;
             if(c.fieldOfView!=64)throw new Exception("FOV should remain the real game value");
             c.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(look-eye));
             var rt=new RenderTexture(1000,562,24,RenderTextureFormat.ARGB32){antiAliasing=4};rt.Create();
             c.targetTexture=rt;c.Render();RenderTexture.active=rt;
             var t=new Texture2D(1000,562,TextureFormat.RGB24,false);t.ReadPixels(new Rect(0,0,1000,562),0,0,false);t.Apply();
             File.WriteAllBytes(Path.Combine(f,name+".jpg"),t.EncodeToJPG(92));
             c.targetTexture=null;RenderTexture.active=null;rt.Release();p.player.enabled=true;
             File.AppendAllText(Path.Combine(f,"camera-views.txt"),$"{name}: eye {eye:F3} -> {look:F3}, fixed 64 FOV\n");
          }
          C("01_first_descent",new Vector3(62.87f,2.7f,31.10f),new Vector3(81.92f,.92f,31.18f),8);
          C("02_open_gap",new Vector3(72.81f,0,31.04f),new Vector3(80.30f,-.58f,31.38f),8);
          C("03_look_down_before",new Vector3(72.81f,0,31.04f),new Vector3(78.72f,-4.47f,29.08f),8);
          C("04_same_gap_now_with_pencil",new Vector3(72.81f,0,31.04f),new Vector3(80.30f,-.58f,31.38f),10);
          C("05_crossing_to_the_other_bank",new Vector3(77.42f,0,31.02f),new Vector3(86.10f,1.0f,31.02f),10);
          C("06_left_shavings_midspan",new Vector3(77.42f,0,31.05f),new Vector3(80.25f,-4.40f,26.81f),10);
          C("07_right_offset_midspan",new Vector3(78.26f,0,30.75f),new Vector3(75.5f,-4.60f,36.99f),10);
          C("08_natural_look_back",new Vector3(85.65f,0,31.0f),new Vector3(64.25f,2.19f,31.20f),10);
          C("09_matching_desktop",ModelCityP0.At(0,-.32f,1.25f),ModelCityP0.At(0,-.28f,2.37f,1.045f),9,0);
          C("10_close_to_the_resting_blue_pencil",new Vector3(-35.55f,0,1.40f),new Vector3(-35.27f,1.03f,2.58f),9,0);
          C("11_turn_to_the_pulled_out_chair",new Vector3(62.87f,2.7f,31.10f),new Vector3(101.0f,2.25f,20.4f),10);
          C("12_chair_and_original_gate",new Vector3(78.12f,0,31.04f),new Vector3(117.2f,2.30f,20.5f),10);
          C("13_return_with_both_model_boards",new Vector3(85.65f,0,31.0f),new Vector3(59.0f,-1.05f,41.3f),10);
          C("14_bridge_side_glance_at_first_holdfast",new Vector3(78.18f,0,31.14f),new Vector3(64.2f,-3.15f,40.1f),10);
          C("15_left_side_court_then_main_gate",new Vector3(73.10f,0,31.0f),new Vector3(97.5f,.78f,43.2f),10);
          C("16_folded_plates_from_mid_bridge",new Vector3(78.25f,0,31.12f),new Vector3(105.0f,4.0f,51.1f),10);
          C("17_leave_the_soft_shadow_on_the_pencil",new Vector3(75.90f,.044f,31.15f),new Vector3(86.28f,.19f,31.10f),10);
          C("18_daylight_leads_through_original_gate",new Vector3(84.65f,0,31.10f),new Vector3(87.15f,.92f,31.05f),10);
          C("19_real_sash_beyond_the_original_rail",new Vector3(72.81f,0,31.04f),new Vector3(91.8f,5.64f,32.9f),10);
          C("20_same_eye_height_from_the_other_half",new Vector3(76.48f,.044f,31.13f),new Vector3(95.47f,5.684f,32.99f),10);
          var dump=p.city.GetComponentsInChildren<MeshRenderer>(true)
             .Where(r=>r.bounds.max.x>72&&r.bounds.min.x<84&&r.bounds.max.z>22&&r.bounds.min.z<41)
             .Select(r=>$"{r.enabled}|{r.gameObject.activeInHierarchy}|{r.name}|{r.bounds.min:F2}|{r.bounds.max:F2}|<{r.transform.parent.name}>");
          File.WriteAllLines(Path.Combine(f,"visible-objects.txt"),dump);
          EditorApplication.Exit(0);
       }catch(Exception e){File.WriteAllText(Path.Combine(dir,"preview-failure.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(78);}
    }
}
