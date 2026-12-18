using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ModelCityExhibitCapture
{
    public static void Preview()
    {
        string qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");
        try{
          var s=EditorSceneManager.OpenScene("Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
          var l=s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<ModelCityQ056>(true)).Single();
          l.Initialize(true);
          void C(string name,Vector3 foot,Vector3 gaze,int mask,int anchor,bool paired)
          {
             var st=new ModelCityQ056.State{
                anchor=anchor,
                glass=JsonUtility.ToJson(new ModelCityQ05.Layout{left=ModelCityQ05.Plate.Stair,right=ModelCityQ05.Plate.Span,visitNorth=true,lastBank=1}),
                sun=JsonUtility.ToJson(new ModelCityQ06.Record{angle=ModelCityQ06.Detent.Low,bank=1,crossed=true}),
                north=new ModelCityNorthGallery.Record{visited=true,released=true,crossed=true,notch=1},
                desk=new ModelCityDesk.Record{crease=2,passed=true},
                cargo=new ModelCityCargo.Record{shelf=2,entered=true,passed=true},
                exhibit=new ModelCityExhibit.Record{visited=true,owned=7,installed=mask,paired=paired,exited=anchor==17}
             };
             if(!l.Load(JsonUtility.ToJson(st)))throw new Exception("invalid image fixture");
             l.glass.player.enabled=false;l.Body.position=foot;l.RefreshCargoLabels();
             var c=l.Eyes;var eye=foot+Vector3.up*1.65f;
             c.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(gaze-eye));c.fieldOfView=64;
             var rt=new RenderTexture(1000,562,24,RenderTextureFormat.ARGB32){antiAliasing=4};rt.Create();c.targetTexture=rt;c.Render();
             RenderTexture.active=rt;var tex=new Texture2D(1000,562,TextureFormat.RGB24,false);
             tex.ReadPixels(new Rect(0,0,1000,562),0,0,false);tex.Apply();
             File.WriteAllBytes(Path.Combine(qa,name+".jpg"),tex.EncodeToJPG(89));
             c.targetTexture=null;RenderTexture.active=null;rt.Release();l.glass.player.enabled=true;
             File.AppendAllText(Path.Combine(qa,"review.txt"),$"{name}: eye {eye:F2}; installed mask {mask}; paired {paired}\n");
          }
          C("01_Three_Independent_Trays",new Vector3(168.78f,6.35f,60.06f),new Vector3(173.6f,6.95f,60.25f),0,14,false);
          var foot=new Vector3(181.32f,8.15f,61.64f);var view=new Vector3(190.96f,8.81f,61.55f);
          C("02_Bridge_Missing",foot,view,1,15,false);
          C("03_Bridge_And_Gate",foot,view,7,15,false);
          C("04_Crossed_G1E",new Vector3(193.48f,8.15f,61.60f),new Vector3(188.18f,8.68f,61.55f),7,17,true);
          EditorApplication.Exit(0);
        }catch(Exception e){File.WriteAllText(Path.Combine(qa,"preview-failure.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(85);}
    }
}
