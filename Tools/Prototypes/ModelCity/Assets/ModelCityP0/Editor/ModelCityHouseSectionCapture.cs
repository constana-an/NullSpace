using System;
using System.Linq;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class ModelCityHouseSectionCapture
{
 public static void Render()
 {
   var q=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");
   try {
     bool old=Environment.GetCommandLineArgs().Contains("-p3k-before");
     var s=EditorSceneManager.OpenScene(old?"Assets/P3KHouseQA.unity":"Assets/ModelCityP0/ModelCity_P0.unity");
     var p=s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<ModelCityP0>(true)).Single();
     p.Initialize(true);
     string d=Path.Combine(q,old?"p3k-before":"candidate");Directory.CreateDirectory(d);
     string csv="file,state,feet,target,field of view\n";
     void C(string name,int stage,Vector3 feet,Vector3 look)
     {
        int zone=stage==4?0:1;
        if(!p.TestLoad(JsonUtility.ToJson(new ModelCityP0.Progress{stage=stage,at=zone==0?"studio":"entry"}))||p.Zone!=zone)
           throw new Exception("initial state invalid "+name);
        p.player.enabled=false;p.Body.position=feet;
        var cam=p.playerCamera;var eye=feet+Vector3.up*1.65f;cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(look-eye));
        var rt=new RenderTexture(1000,562,24,RenderTextureFormat.ARGB32){antiAliasing=4};rt.Create();
        cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
        var t=new Texture2D(1000,562,TextureFormat.RGB24,false);t.ReadPixels(new Rect(0,0,1000,562),0,0,false);t.Apply();
        File.WriteAllBytes(Path.Combine(d,name+".jpg"),t.EncodeToJPG(93));
        cam.targetTexture=null;RenderTexture.active=null;rt.Release();UnityEngine.Object.DestroyImmediate(t);p.player.enabled=true;
        csv+=FormattableString.Invariant($"{name},{stage},{feet:F3},{look:F3},{cam.fieldOfView:F2}\n");
     }
     C("01_fresh_step_onto_installed_bridge",3,V(31.13f,0,18f),V(41.79f,.85f,20.05f));
     C("02_off_bridge_toward_the_existing_house_opening",3,V(39.38f,0,18.15f),V(44.10f,1.65f,23.68f));
     C("03_first_sight_of_missing_stair",3,V(43.28f,0,23.60f),V(46.95f,1.22f,26.77f));
     C("04_same_workbench_at_hand_scale",4,V(-36.47f,0,1.16f),V(-36.13f,1.04f,2.48f));
     C("05_fitted_stair_same_eye",7,V(43.28f,0,23.60f),V(46.95f,1.22f,26.77f));
     C("06_middle_of_first_flight",7,V(47.54f,1.51f,26.10f),V(52.30f,2.74f,28.17f));
     C("07_roof_closed_from_the_reachable_model",7,V(50.79f,2.70f,27.45f),V(51.42f,4.35f,28.75f));
     C("08_roof_open_from_the_reachable_model",8,V(50.79f,2.70f,27.45f),V(51.42f,4.35f,28.75f));
     C("09_arriving_at_the_upper_landing",8,V(45.02f,5.4f,29.40f),V(45.96f,6.22f,33.10f));
     C("10_look_back_down_to_the_paper_house",8,V(46.24f,5.4f,33.20f),V(50.80f,2.29f,27.92f));
     C("11_follow_daylight_to_the_outside_stair",8,V(55.67f,5.4f,33.14f),V(62.95f,3.38f,29.00f));
     C("12_outside_treads_to_the_separate_window",8,V(58.92f,4.285f,28.80f),V(64.01f,3.75f,30.24f));
     C("13_same_landing_before_the_arched_silhouette",7,V(50.79f,2.70f,27.45f),V(52.17f,6.99f,36.08f));
     C("14_same_landing_after_the_arched_silhouette",8,V(50.79f,2.70f,27.45f),V(52.17f,6.99f,36.08f));
     C("15_matched_wall_stands_on_the_original_jig",4,V(-36.31f,0,1.20f),V(-36.156f,1.057f,2.568f));
     File.WriteAllText(Path.Combine(d,"poses.csv"),csv);
     var rr=p.city.GetComponentsInChildren<MeshRenderer>(true).Concat(p.studio.GetComponentsInChildren<MeshRenderer>(true)).Where(r=>{
          var b=r.bounds;return b.max.x>=35.6f&&b.min.x<=65f&&b.max.z>=15f&&b.min.z<=37||
            b.min.x>-37f&&b.max.x<-35.0f&&b.min.z>1.5f&&b.max.z<3.2f;
     }).ToArray();
     File.WriteAllLines(Path.Combine(d,"map.tsv"),rr.Select(r=>FormattableString.Invariant($"{r.name}\t{r.transform.parent?.name}\t{r.bounds.min:F3}\t{r.bounds.max:F3}\t{r.enabled}\t{r.GetComponent<Collider>()?.GetType().Name}\t{r.sharedMaterial?.name}")));
     EditorApplication.Exit(0);
   }catch(Exception e){File.WriteAllText(Path.Combine(q,"p3k-view-fail.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(91);}
 }
 static Vector3 V(float x,float y,float z)=>new(x,y,z);
}
