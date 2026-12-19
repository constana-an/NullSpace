using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ModelCityCargoCapture
{
    public static void Preview()
    {
        string qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");
        try
        {
            var s=EditorSceneManager.OpenScene("Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
            var l=s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<ModelCityQ056>(true)).Single();
            qa=Path.Combine(qa,l.cargo.transform.Cast<Transform>().Any(t=>t.name=="P2I / one recognisable room at every scale")?"cargo-after":"cargo-before");
            Directory.CreateDirectory(qa);l.Initialize(true);
            void Capture(string file,Vector3 foot,Vector3 gaze,int shelf,int anchor,bool inRoom=false,bool travel=false)
            {
                var st=new ModelCityQ056.State{
                    anchor=anchor,
                    glass=JsonUtility.ToJson(new ModelCityQ05.Layout{left=ModelCityQ05.Plate.Stair,right=ModelCityQ05.Plate.Span,visitNorth=true,lastBank=1}),
                    sun=JsonUtility.ToJson(new ModelCityQ06.Record{angle=ModelCityQ06.Detent.Low,bank=1,crossed=true}),
                    north=new ModelCityNorthGallery.Record{visited=true,released=true,crossed=true,notch=1},
                    desk=new ModelCityDesk.Record{crease=2,passed=true},
                    cargo=new ModelCityCargo.Record{shelf=shelf,entered=inRoom,passed=inRoom}
                };
                if(!l.Load(JsonUtility.ToJson(st)))throw new Exception("bad mounted state fixture");
                l.glass.player.enabled=false;l.Body.position=foot;l.RefreshCargoLabels();
                var c=l.Eyes;var eye=foot+Vector3.up*1.65f;
                if(travel){
                    if(!l.cargo.Operate(false))throw new Exception("true control could not start rail");
                    for(int i=0;i<43;i++)l.cargo.Advance(.02f);
                    // The label is a physical sign. Use the reachable side of the rail to inspect the actual 12 mm item.
                    foot=new Vector3(144.24f,6.35f,60.16f);eye=foot+Vector3.up*1.65f;
                    l.Body.position=foot;gaze=l.cargo.shell.position;
                }
                c.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(gaze-eye));c.fieldOfView=64;
                var b=new RenderTexture(1000,562,24,RenderTextureFormat.ARGB32){antiAliasing=4};b.Create();c.targetTexture=b;c.Render();c.Render();
                RenderTexture.active=b;var im=new Texture2D(1000,562,TextureFormat.RGB24,false);
                im.ReadPixels(new Rect(0,0,1000,562),0,0,false);im.Apply();
                File.WriteAllBytes(Path.Combine(qa,file+".jpg"),im.EncodeToJPG(90));
                c.targetTexture=null;RenderTexture.active=null;b.Release();l.glass.player.enabled=true;
                File.AppendAllText(Path.Combine(qa,"review.txt"),$"{file}: same unique R09 at {l.cargo.shell.localScale.x:F3} m; camera {eye:F2}\n");
            }
            var foot=new Vector3(142.88f,6.35f,58.17f);var gaze=new Vector3(143.06f,7.48f,60.01f);
            Capture("01_Original_on_Tray",foot,gaze,0,11);
            Capture("02_One_Item_on_Rail",foot,gaze,0,11,false,true);
            Capture("03_Mounted_R09",new Vector3(145.04f,6.35f,63.85f),new Vector3(146.55f,7.61f,64.79f),2,10);
            Capture("04_Inside_R09",new Vector3(155.12f,6.35f,59.57f),new Vector3(151.91f,7.86f,59.55f),2,12,true);
            Capture("05_Shutter_still_closed",new Vector3(144.68f,6.35f,63.71f),new Vector3(148.35f,7.69f,63.74f),1,10);
            Capture("06_Aligned_room_front_at_player_scale",new Vector3(145.06f,6.35f,63.71f),new Vector3(148.37f,7.74f,63.75f),2,10);
            Capture("07_Same_return_cut_from_inside",new Vector3(153.87f,6.35f,59.61f),new Vector3(151.90f,7.86f,59.53f),2,12,true);
            Capture("08_Daylight_leads_through_the_room",new Vector3(153.02f,6.35f,59.56f),new Vector3(158.13f,7.50f,59.53f),2,12,true);
            Capture("09_Natural_walk_in_from_fold",new Vector3(137.55f,6.35f,63.69f),new Vector3(147.63f,7.66f,63.72f),0,10);
            Capture("10_Offset_across_the_cut",new Vector3(154.24f,6.35f,58.95f),new Vector3(158.76f,7.98f,61.94f),2,12,true);
            Capture("11_Into_the_light_at_the_sill",new Vector3(156.24f,6.35f,59.86f),new Vector3(157.32f,8.04f,66.19f),2,12,true);
            EditorApplication.Exit(0);
        }
        catch(Exception ex){File.WriteAllText(Path.Combine(qa,"preview-failure.txt"),ex.ToString());Debug.LogException(ex);EditorApplication.Exit(85);}
    }
}
