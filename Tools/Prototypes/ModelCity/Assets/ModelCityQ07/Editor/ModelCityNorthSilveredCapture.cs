using System;
using System.Linq;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
public static class ModelCityNorthSilveredCapture {
  static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
  public static void Review(){
    string qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");
    try{
     var baseline=Environment.GetCommandLineArgs().Contains("-north-mirror-before");
     var s=EditorSceneManager.OpenScene(baseline?"Assets/ModelCityQ056/NorthMirrorBaselineQA.unity":"Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
     var l=s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<ModelCityQ056>(true)).Single();
     var q=l.northGallery; var mirror=q.GetComponentInChildren<NorthInspectionGlass>(true);
     if(!baseline&&!mirror)throw new Exception("no real reflector");
     string dir=Path.Combine(qa,baseline?"north-before":"north-after");Directory.CreateDirectory(dir);
     l.Initialize(true);
     void Shot(string n,Vector3 foot,float yaw,int notch=1){
       var fixture=new ModelCityQ056.State{
        anchor=notch==1?6:5,
        glass=JsonUtility.ToJson(new ModelCityQ05.Layout{left=ModelCityQ05.Plate.Stair,right=ModelCityQ05.Plate.Span,visitNorth=true,lastBank=1}),
        sun=JsonUtility.ToJson(new ModelCityQ06.Record{angle=ModelCityQ06.Detent.Low,bank=1,crossed=true}),
        north=new ModelCityNorthGallery.Record{visited=true,released=true,crossed=notch==1,notch=notch}};
       if(!l.Load(JsonUtility.ToJson(fixture)))throw new Exception("bad fixture "+n);
       l.glass.player.enabled=false;l.Body.position=foot;l.RefreshCargoLabels();
       var c=l.Eyes;c.transform.SetPositionAndRotation(foot+V(0,1.65f,0),Quaternion.Euler(0,yaw,0));c.fieldOfView=64;
       var rt=new RenderTexture(1120,630,24,RenderTextureFormat.ARGB32){antiAliasing=4};rt.Create();
       c.targetTexture=rt;int k=mirror?mirror.RenderCount:0;c.Render();c.Render();
       RenderTexture.active=rt;var t=new Texture2D(1120,630,TextureFormat.RGB24,false);
       t.ReadPixels(new Rect(0,0,1120,630),0,0,false);t.Apply();File.WriteAllBytes(Path.Combine(dir,n+".jpg"),t.EncodeToJPG(93));
       if(mirror){
         bool fits=mirror.ReflectsIntoPane(c.transform.position,q.scaleBeam.position,out var spot);var viewport=c.WorldToViewportPoint(spot);
         File.AppendAllText(Path.Combine(dir,"proof.txt"),$"{n}: real beam {q.scaleBeam.position:F3}; aperture {fits}; root projection {viewport:F3}; live draws {mirror.RenderCount-k}\n");
         if(mirror.RenderCount==k)throw new Exception("real secondary eye not active for "+n);
       }
       c.targetTexture=null;RenderTexture.active=null;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(t);l.glass.player.enabled=true;
     }
     Shot("01_straight_center",V(124.15f,8.4f,74.62f),0);
     Shot("02_fourteen_degrees_ordinary_glance",V(124.35f,8.4f,75.62f),14);
     Shot("03_offset_left",V(123.65f,8.4f,74.57f),4);
     Shot("04_same_eye_different_real_position",V(124.15f,8.4f,74.62f),0,2);
     EditorApplication.Exit(0);
    }catch(Exception ex){File.WriteAllText(Path.Combine(qa,"p2m-capture-fail.txt"),ex.ToString());Debug.LogException(ex);EditorApplication.Exit(84);}
  }
}
