using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
public static class ModelCityNorthCinematicCapture
{
    public static void Review()
    {
       string dir=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");
       try{
          var s=EditorSceneManager.OpenScene("Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
          var l=s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<ModelCityQ056>(true)).Single();
          bool after=l.northGallery.transform.Cast<Transform>().Any(t=>t.name=="P2C / one real structure for the three views");
          string f=Path.Combine(dir,after?"candidate":"baseline");Directory.CreateDirectory(f);
          l.Initialize(true);
          void C(string name,Vector3 at,Vector3 look,int anchor,int notch,bool clasp,bool crossed){
             var a=new ModelCityQ056.State{
                anchor=anchor,
                glass=JsonUtility.ToJson(new ModelCityQ05.Layout{left=ModelCityQ05.Plate.Stair,right=ModelCityQ05.Plate.Span,visitNorth=true,lastBank=1}),
                sun=JsonUtility.ToJson(new ModelCityQ06.Record{angle=ModelCityQ06.Detent.Low,bank=1,crossed=true}),
                north=new ModelCityNorthGallery.Record{visited=true,released=clasp,crossed=crossed,notch=notch}};
             if(!l.Load(JsonUtility.ToJson(a)))throw new Exception("broken replay fixture "+name);
             l.glass.player.enabled=false;l.Body.position=at;l.RefreshCargoLabels();
             var c=l.Eyes;var eye=at+Vector3.up*1.65f;
             c.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(look-eye));c.fieldOfView=64;
             var rt=new RenderTexture(1000,562,24,RenderTextureFormat.ARGB32){antiAliasing=4};rt.Create();
             c.targetTexture=rt;c.Render();c.Render();RenderTexture.active=rt;
             var t=new Texture2D(1000,562,TextureFormat.RGB24,false);t.ReadPixels(new Rect(0,0,1000,562),0,0,false);t.Apply();
             File.WriteAllBytes(Path.Combine(f,name+".jpg"),t.EncodeToJPG(92));
             c.targetTexture=null;RenderTexture.active=null;rt.Release();l.glass.player.enabled=true;
             File.AppendAllText(Path.Combine(f,"camera-views.txt"),$"{name}: eye {eye:F3} -> {look:F3}, 64 degree vertical FOV\n");
          }
          C("01_table",new Vector3(108.91f,4.2f,70.27f),new Vector3(111.49f,6.04f,71.33f),4,0,false,false);
          C("02_bridge_locked",new Vector3(124.12f,8.4f,68.9f),new Vector3(124.11f,8.73f,76.3f),5,2,true,false);
          C("03_bridge_aligned",new Vector3(124.12f,8.4f,68.9f),new Vector3(124.11f,8.73f,76.3f),5,1,true,false);
          C("04_high_window",new Vector3(122.90f,8.4f,76.80f),new Vector3(110.3f,5.14f,66.85f),6,1,true,true);
          C("05_three_banks",new Vector3(122.91f,8.4f,76.80f),new Vector3(111.11f,5.58f,70.60f),6,1,true,true);
          C("06_offset_view",new Vector3(123.35f,8.4f,78.05f),new Vector3(111.17f,5.45f,71.42f),6,1,true,true);
          C("07_slit_latch",new Vector3(111.49f,4.2f,68.40f),new Vector3(122.60f,9.0f,68.40f),4,0,false,false);
          C("08_look_back_from_seat",new Vector3(124.28f,8.4f,76.3f),new Vector3(123.61f,8.21f,68.68f),6,1,true,true);
          C("09_off_axis_toward_lower_model",new Vector3(123.49f,8.4f,77.42f),new Vector3(110.84f,5.39f,71.57f),6,1,true,true);
          C("10_model_from_the_side",new Vector3(109.58f,4.2f,72.4f),new Vector3(111.21f,5.55f,71.31f),4,1,true,false);
          EditorApplication.Exit(0);
       }catch(Exception e){File.WriteAllText(Path.Combine(dir,"preview-failure.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(78);}
    }
}
