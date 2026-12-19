using System;
using System.Linq;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class ModelCityScaleThresholdCapture
{
 public static void Review()
 {
   string root=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(root);
   try {
     bool h3=Environment.GetCommandLineArgs().Contains("-p3h-before");
     bool i3=Environment.GetCommandLineArgs().Contains("-p3i-before");
     bool old=h3||i3;
     bool j3=Environment.GetCommandLineArgs().Contains("-p3j-before");
     var scene=EditorSceneManager.OpenScene(j3?"Assets/P3JStreetQA.unity":i3?"Assets/P3IPassageQA.unity":h3?"Assets/P3HScaleQA.unity":"Assets/ModelCityP0/ModelCity_P0.unity");
     var p=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<ModelCityP0>(true)).Single();
     p.Initialize(true);string dir=Path.Combine(root,j3?"p3j-before":i3?"p3i-before":h3?"p3h-before":"candidate");Directory.CreateDirectory(dir);
     string csv="frame,feet,look,zone,stage,FOV\n";
     void C(string name,int zone,Vector3 feet,Vector3 look)
     {
        bool loaded=p.TestLoad(JsonUtility.ToJson(new ModelCityP0.Progress{stage=zone==0?0:1,at=zone==0?"studio":"entry"}));
        if(!loaded||p.Zone!=zone)throw new Exception("could not load original scale state");
        p.player.enabled=false;p.Body.position=feet;var cam=p.playerCamera;var eye=feet+Vector3.up*1.65f;
        cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(look-eye));
        if(Mathf.Abs(cam.fieldOfView-64f)>.045f)throw new Exception("different view than the normal player");
        var target=new RenderTexture(1000,562,24,RenderTextureFormat.ARGB32){antiAliasing=4};target.Create();
        cam.targetTexture=target;cam.Render();RenderTexture.active=target;
        var t=new Texture2D(1000,562,TextureFormat.RGB24,false);t.ReadPixels(new Rect(0,0,1000,562),0,0,false);t.Apply();
        File.WriteAllBytes(Path.Combine(dir,name+".jpg"),t.EncodeToJPG(92));
        cam.targetTexture=null;RenderTexture.active=null;target.Release();UnityEngine.Object.DestroyImmediate(t);
        p.player.enabled=true;csv+=FormattableString.Invariant($"{name},{feet:F3},{look:F3},{zone},{p.State.stage},{cam.fieldOfView:F2}\n");
     }
     C("01_workroom_spawn_normal",0,V(-39.78f,0,-4.90f),V(-39.10f,1.47f,-3.02f));
     C("02_shelf_and_real_red_door",0,V(-39.94f,0,-4.66f),V(-39.04f,1.28f,-2.70f));
     C("03_small_tool_before_crossing",0,V(-38.10f,0,-3.10f),V(-37.24f,.865f,-2.18f));
     C("04_first_step_after_real_threshold",1,V(10.03f,0,14.30f),V(19.02f,1.45f,19.90f));
     C("05_under_original_lintel",1,V(13.15f,0,15.52f),V(21.62f,1.45f,20.20f));
     C("06_city_as_the_passage_opens",1,V(17.40f,0,17.43f),V(27.60f,1.53f,22.42f));
     C("07_real_city_eye_height_after_three_steps",1,V(19.92f,0,19.40f),V(30.00f,1.58f,25.0f));
     C("08_left_angle_after_the_cut",1,V(20.97f,0,19.48f),V(24.95f,.81f,23.42f));
     C("09_forward_original_wood_seats",1,V(24.10f,0,18.0f),V(31.45f,.44f,18.55f));
     C("10_as_the_cut_edge_catches_the_opening",1,V(15.64f,0,16.71f),V(24.44f,1.52f,22.12f));
     C("11_gap_from_ordinary_eye",1,V(30.65f,0,18),V(36.15f,.11f,18.08f));
     C("12_same_run_back_to_the_fold",1,V(24.10f,0,18),V(18.32f,.68f,18.0f));
     File.WriteAllText(Path.Combine(dir,"poses.csv"),csv);
     EditorApplication.Exit(0);
   }catch(Exception e){File.WriteAllText(Path.Combine(root,"scale-preview-fail.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(91);}
 }
 static Vector3 V(float a,float b,float c)=>new(a,b,c);
}
