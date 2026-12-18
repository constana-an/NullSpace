using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ModelCityNorthCapture
{
    public static void Review()
    {
        string qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");
        try
        {
            var s=EditorSceneManager.OpenScene("Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
            var link=s.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<ModelCityQ056>(true)).Single();
            var q=link.northGallery;
            link.Initialize(true);
            void Pose(int notch,bool release,bool crossed,int anchor)
            {
                var st=new ModelCityQ056.State{
                    glass=JsonUtility.ToJson(new ModelCityQ05.Layout{left=ModelCityQ05.Plate.Stair,right=ModelCityQ05.Plate.Span,visitNorth=true,lastBank=1}),
                    sun=JsonUtility.ToJson(new ModelCityQ06.Record{angle=ModelCityQ06.Detent.Low,bank=1,crossed=true}),
                    north=new ModelCityNorthGallery.Record{released=release,visited=true,notch=notch,crossed=crossed},anchor=anchor};
                if(!link.Load(JsonUtility.ToJson(st)))throw new Exception("invalid picture fixture");
            }
            void Frame(string name,Vector3 foot,Vector3 look, int notch,bool release,bool crossed,int anchor)
            {
                Pose(notch,release,crossed,anchor);
                var eye=foot+Vector3.up*1.65f;
                link.glass.player.enabled=false;link.Body.position=foot;
                var c=link.Eyes;
                c.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(look-eye));c.fieldOfView=64;
                var b=new RenderTexture(1000,562,24,RenderTextureFormat.ARGB32){antiAliasing=4};b.Create();
                c.targetTexture=b;c.Render();RenderTexture.active=b;
                var a=new Texture2D(b.width,b.height,TextureFormat.RGB24,false);
                a.ReadPixels(new Rect(0,0,a.width,a.height),0,0,false);a.Apply();
                File.WriteAllBytes(Path.Combine(qa,name+".jpg"),a.EncodeToJPG(88));
                c.targetTexture=null;RenderTexture.active=null;b.Release();
                var observed=Physics.Linecast(eye,look,out var hit)?hit.collider.name:"clear";
                File.AppendAllText(Path.Combine(qa,"review.txt"),$"{name}: eye {eye:F2}; target {look:F2}; direct ray {observed}\n");
                link.glass.player.enabled=true;
            }
            Frame("01_North_Model_Table",new Vector3(108.91f,4.2f,70.27f),new Vector3(111.49f,6.04f,71.33f),0,false,false,4);
            Frame("02_Inner_Gallery_Closed",new Vector3(124.12f,8.4f,68.9f),new Vector3(124.11f,8.73f,76.3f),2,true,false,5);
            Frame("03_Inner_Gallery_Seated",new Vector3(124.12f,8.4f,68.9f),new Vector3(124.11f,8.73f,76.3f),1,true,false,5);
            Frame("04_High_Window",new Vector3(122.90f,8.4f,76.80f),new Vector3(110.3f,5.14f,66.85f),1,true,true,6);
            var ray=new Vector3(111.75f,5.85f,68.4f);
            if(Physics.Linecast(ray,q.clamp.position+new Vector3(0,.2f,0),out var occluder))
                File.AppendAllText(Path.Combine(qa,"review.txt"),"L1 clamp occluder: "+occluder.collider.name+" @ "+occluder.point+"\n");
            EditorApplication.Exit(0);
        }
        catch(Exception e){File.AppendAllText(Path.Combine(qa,"review.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(85);}
    }
}
