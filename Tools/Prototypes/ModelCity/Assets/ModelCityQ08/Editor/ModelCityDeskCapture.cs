using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ModelCityDeskCapture
{
    public static void Preview()
    {
        string qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");
        try
        {
            var s=EditorSceneManager.OpenScene("Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
            var l=s.GetRootGameObjects().SelectMany(z=>z.GetComponentsInChildren<ModelCityQ056>(true)).Single();
            string dir=Path.Combine(qa, s.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<Transform>(true)).Any(t=>t.name=="P2H / paper folds from drawing to room")?"desk-after":"desk-before");
            Directory.CreateDirectory(dir);l.Initialize(true);
            void Capture(string name,Vector3 foot,Vector3 gaze,int fold,bool entered)
            {
                var st=new ModelCityQ056.State {
                    anchor=entered?9:8,
                    glass=JsonUtility.ToJson(new ModelCityQ05.Layout{left=ModelCityQ05.Plate.Stair,right=ModelCityQ05.Plate.Span,visitNorth=true,lastBank=1}),
                    sun=JsonUtility.ToJson(new ModelCityQ06.Record{angle=ModelCityQ06.Detent.Low,bank=1,crossed=true}),
                    north=new ModelCityNorthGallery.Record{visited=true,released=true,crossed=true,notch=1},
                    desk=new ModelCityDesk.Record{crease=fold,passed=entered}
                };
                if(!l.Load(JsonUtility.ToJson(st)))throw new InvalidOperationException("invalid capture state");
                l.glass.player.enabled=false;l.Body.position=foot;
                var c=l.Eyes;var p=foot+Vector3.up*1.65f;
                c.transform.SetPositionAndRotation(p,Quaternion.LookRotation(gaze-p));c.fieldOfView=64;
                var b=new RenderTexture(1000,562,24,RenderTextureFormat.ARGB32){antiAliasing=4};b.Create();c.targetTexture=b;c.Render();c.Render();
                RenderTexture.active=b;var image=new Texture2D(1000,562,TextureFormat.RGB24,false);
                image.ReadPixels(new Rect(0,0,1000,562),0,0,false);image.Apply();
                File.WriteAllBytes(Path.Combine(dir,name+".jpg"),image.EncodeToJPG(89));c.targetTexture=null;
                RenderTexture.active=null;b.Release();l.glass.player.enabled=true;
                File.AppendAllText(Path.Combine(dir,"review.txt"),$"{name}: {p:F3} toward {gaze:F3}\n");
            }
            Capture("01_Tape_and_Binder",new Vector3(116.04f,4.4f,73.69f),new Vector3(122.68f,5.58f,70.66f),0,false);
            var at=new Vector3(125.92f,6.35f,63.70f);var gaze=new Vector3(132.12f,6.86f,63.73f);
            Capture("02_Wrong_Fold",at,gaze,1,false);Capture("03_Real_Room",at,gaze,2,false);
            Capture("04_Look_Back",new Vector3(134.53f,6.35f,63.64f),new Vector3(125.66f,6.78f,63.36f),2,true);
            Capture("05_Before_The_Fold",at,gaze,0,false);
            Capture("06_Close_To_The_Right_Crease",new Vector3(126.88f,6.35f,63.72f),new Vector3(131.14f,6.89f,64.06f),2,false);
            Capture("07_Approach_The_Real_Draft",new Vector3(123.22f,6.35f,64.22f),new Vector3(129.13f,7.31f,63.57f),0,false);
            Capture("08_Offset_Along_The_Folded_Sheet",new Vector3(129.85f,6.35f,64.19f),new Vector3(134.65f,7.89f,63.75f),2,false);
            EditorApplication.Exit(0);
        }catch(Exception e){File.WriteAllText(Path.Combine(qa,"review-fail.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(85);}
    }
}
