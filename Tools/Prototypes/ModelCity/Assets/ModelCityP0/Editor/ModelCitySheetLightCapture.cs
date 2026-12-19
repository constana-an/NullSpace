using System;
using System.Linq;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class ModelCitySheetLightCapture
{
 public static void Review()
 {
   var q=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(q);
   try {
     bool before=Environment.GetCommandLineArgs().Contains("-p3l-before");
     var d=Path.Combine(q,before?"p3l-before":"candidate");Directory.CreateDirectory(d);
     string csv="frame,scene,stage,feet,target,FOV\n";
     void Snap(string name,Camera cam,int stage,Vector3 feet,Vector3 look,string area)
     {
        var eye=feet+Vector3.up*1.65f;
        var prev=cam.transform.position;var rot=cam.transform.rotation;
        cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(look-eye));
        var rt=new RenderTexture(1000,562,24,RenderTextureFormat.ARGB32){antiAliasing=4};rt.Create();
        var img=new Texture2D(1000,562,TextureFormat.RGB24,false);
        try{
           cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;img.ReadPixels(new Rect(0,0,1000,562),0,0);img.Apply();
           File.WriteAllBytes(Path.Combine(d,name+".jpg"),img.EncodeToJPG(93));
        }finally{cam.targetTexture=null;RenderTexture.active=null;rt.Release();UnityEngine.Object.DestroyImmediate(img);cam.transform.SetPositionAndRotation(prev,rot);}
        if(!name.StartsWith("15_"))csv+=FormattableString.Invariant($"{name},{area},{stage},{feet:F3},{look:F3},{cam.fieldOfView:F2}\n");
     }
     void Map(string n,SceneSetup[] unused,GameObject[] roots,float minx,float maxx,float minz,float maxz)
     {
        File.WriteAllLines(Path.Combine(d,n+".tsv"),roots.SelectMany(g=>g.GetComponentsInChildren<MeshRenderer>(true)).Where(r=>r.bounds.max.x>minx&&r.bounds.min.x<maxx&&r.bounds.max.z>minz&&r.bounds.min.z<maxz).Select(r=>
             FormattableString.Invariant($"{r.name}\t{r.transform.parent?.name}\t{r.bounds.min:F3}\t{r.bounds.max:F3}\t{r.enabled}\t{r.gameObject.activeInHierarchy}\t{r.GetComponent<Collider>()?.GetType().Name}\t{r.sharedMaterial?.name}\t{r.gameObject.layer}")));
     }
     var city=EditorSceneManager.OpenScene(before?"Assets/P3LCityQA.unity":"Assets/ModelCityP0/ModelCity_P0.unity");
     var p=city.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<ModelCityP0>(true)).Single();
     p.Initialize(true);if(!p.TestLoad(JsonUtility.ToJson(new ModelCityP0.Progress{stage=11,at="end"})))throw new Exception("city fixture state");
     Snap("01_Q04_far_pencil_bank",p.playerCamera,11,V(81.87f,.04f,31f),V(87.15f,1.43f,31.01f),"city");
     Snap("02_Q04_same_gate_before_transition",p.playerCamera,11,V(85.69f,0,31),V(94.51f,1.58f,31.01f),"city");
     Snap("03_Q04_from_the_side_of_the_actual_gate",p.playerCamera,11,V(85.35f,0,30.52f),V(92f,1.56f,31.68f),"city");
     Map("city-survey",null,city.GetRootGameObjects(),81,99,27,36);
     var pair=EditorSceneManager.OpenScene(before?"Assets/P3LPairQA.unity":"Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
     var e=pair.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<ModelCityQ056>(true)).Single();
     e.Initialize(true);
     Snap("04_Q05_default_arrival_and_lower_glass",e.Eyes,0,V(92.43f,0,34.27f),V(102.32f,1.42f,37.71f),"pair");
     Snap("05_Q05_turn_back_to_original_return_gate",e.Eyes,0,V(93.54f,0,34.56f),V(91.44f,1.30f,33.73f),"pair");
     Snap("06_Q05_actual_empty_receivers",e.Eyes,0,V(94.70f,0,34.56f),V(103.41f,2.35f,35.74f),"pair");
     if(!e.glass.Command(0,ModelCityQ05.Plate.Stair,false)||!e.glass.Command(1,ModelCityQ05.Plate.Span,false)||!e.glass.HasJoint)throw new Exception("paired specimen state");
     Snap("07_Q05_same_eyes_fitted_glass",e.Eyes,1,V(94.70f,0,34.56f),V(103.41f,2.35f,35.74f),"pair");
     Snap("08_Q05_from_acrylic_span",e.Eyes,1,V(104.33f,3.2f,33.64f),V(109.12f,4.68f,41.55f),"pair");
     Snap("09_Q05_to_Q06_ramp_at_original_seam",e.Eyes,1,V(108.77f,3.26f,41.55f),V(109.04f,5.15f,51.50f),"pair");
     Snap("10_Q06_before_the_gap",e.Eyes,1,V(109.0f,4.2f,49.13f),V(109.4f,4.9f,58.86f),"pair");
     Snap("11_Q06_shadow_table_from_dial_eye",e.Eyes,1,V(110.74f,4.2f,50.61f),V(109.12f,.92f,56.81f),"pair");
     Snap("12_Q06_reverse_looking_back_towards_glass",e.Eyes,1,V(109.0f,4.2f,49.3f),V(108.56f,4.40f,41.33f),"pair");
     var ss=JsonUtility.FromJson<ModelCityQ056.State>(e.Encode());
     ss.anchor=2;
     ss.sun=JsonUtility.ToJson(new ModelCityQ06.Record{angle=ModelCityQ06.Detent.Middle,bank=0});
     if(!e.Load(JsonUtility.ToJson(ss))||!e.shadowLook.LowerIsVisible)throw new Exception("middle snapshot needs both lower shadows");
     Snap("13_Q06_middle_detent_has_two_shadows_below",e.Eyes,2,V(110.74f,4.2f,50.61f),V(109.12f,.92f,56.81f),"pair");
     Snap("16_Q06_step_to_the_original_glass_rail",e.Eyes,2,V(110.38f,4.2f,51.31f),V(109.394f,2.831f,53.742f),"pair");
     ss.sun=JsonUtility.ToJson(new ModelCityQ06.Record{angle=ModelCityQ06.Detent.Low,bank=0});
     if(!e.Load(JsonUtility.ToJson(ss))||!e.sun.ActiveBridge)throw new Exception("low snapshot needs actual supported bridge");
     Snap("14_Q06_solved_bridge_same_eye_and_original_north_gate",e.Eyes,3,V(109.0f,4.2f,49.13f),V(109.4f,4.9f,58.86f),"pair");
     var block=pair.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MeshRenderer>(true)).Single(r=>r.name=="Q06 north office silhouette dies into a real south backdrop");
     if(block.enabled){
       var mats=block.sharedMaterials;var dye=new Material(Shader.Find("Unlit/Color")){color=Color.magenta};
       block.sharedMaterials=mats.Select(m=>dye).ToArray();
       Snap("15_survey_actual_intrusive_Q07_renderer",e.Eyes,3,V(110.74f,4.2f,50.61f),V(109.12f,.92f,56.81f),"pair");
       block.sharedMaterials=mats;UnityEngine.Object.DestroyImmediate(dye);
     }
     Map("pair-survey",null,pair.GetRootGameObjects(),89,115,28,64);
     File.WriteAllText(Path.Combine(d,"poses.csv"),csv);
     EditorApplication.Exit(0);
   }catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(q,"p3l-view-fail.txt"),e.ToString());EditorApplication.Exit(94);}
 }
 static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
}
