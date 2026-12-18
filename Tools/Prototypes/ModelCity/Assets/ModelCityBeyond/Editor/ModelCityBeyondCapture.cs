using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ModelCityBeyondCapture
{
    static Vector3 W(float x,float y,float z)=>ModelCityBeyond.W(x,y,z);
    public static void Preview()
    {
       string qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");
       try {
          var s=EditorSceneManager.OpenScene("Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
          var l=s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<ModelCityQ056>(true)).Single();l.Initialize(true);
          void C(string file,Vector3 foot,Vector3 gaze,int anchor,bool open)
          {
             var st=new ModelCityQ056.State{
                anchor=anchor,
                glass=JsonUtility.ToJson(new ModelCityQ05.Layout{left=ModelCityQ05.Plate.Stair,right=ModelCityQ05.Plate.Span,visitNorth=true,lastBank=1}),
                sun=JsonUtility.ToJson(new ModelCityQ06.Record{angle=ModelCityQ06.Detent.Low,bank=1,crossed=true}),
                north=new ModelCityNorthGallery.Record{visited=true,released=true,crossed=true,notch=1},
                desk=new ModelCityDesk.Record{crease=2,passed=true},
                cargo=new ModelCityCargo.Record{shelf=2,entered=true,passed=true},
                exhibit=new ModelCityExhibit.Record{visited=true,owned=7,installed=7,paired=true,exited=true},
                beyond=new ModelCityBeyond.Record{visited=true,open=open,crossed=anchor>=20,finished=anchor>=21}
             };
             if(!l.Load(JsonUtility.ToJson(st)))throw new Exception("invalid image fixture");
             l.glass.player.enabled=false;l.Body.position=foot;l.RefreshCargoLabels();
             var c=l.Eyes;var eye=foot+Vector3.up*1.65f;
             c.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(gaze-eye));c.fieldOfView=64;
             var rt=new RenderTexture(1000,562,24,RenderTextureFormat.ARGB32){antiAliasing=4};rt.Create();c.targetTexture=rt;c.Render();c.Render();
             RenderTexture.active=rt;var tex=new Texture2D(1000,562,TextureFormat.RGB24,false);
             tex.ReadPixels(new Rect(0,0,1000,562),0,0,false);tex.Apply();
             File.WriteAllBytes(Path.Combine(qa,file+".jpg"),tex.EncodeToJPG(90));
             c.targetTexture=null;RenderTexture.active=null;rt.Release();l.glass.player.enabled=true;
             File.AppendAllText(Path.Combine(qa,"review.txt"),$"{file}: nominal 1.65 m player pose {eye:F2}, no forced camera in gameplay.\n");
          }
          C("01_Same_Opening_Workshop",W(.81f,0,-2.48f),W(3.14f,1.48f,.26f),18,false);
          C("02_Physical_Leaf",W(-1.46f,0,-4.53f),W(-1.55f,.22f,-6.43f),19,true);
          C("03_Laminate_And_Mat",W(-2.55f,-.24f,-7.40f),W(-1.18f,.65f,-5.24f),20,true);
          C("04_Back_At_The_Full_Workshop",ModelCityBeyond.OutFeet,W(1.14f,2.47f,-.51f),21,true);
          C("05_After_The_Drop_Day_Table",W(-1.58f,-.24f,-8.38f),W(-5.9f,1.4f,-12.01f),20,true);
          C("06_West_Oblique_Lamp_And_Model",W(-14.4f,-.24f,-13.90f),W(-1.6f,8.27f,6.3f),21,true);
          C("07_East_Oblique_Section_Still_Reads",W(10.05f,-.24f,-12.45f),W(-1.10f,3.37f,-3.81f),21,true);
          C("08_The_Whole_Table_Has_An_Edge",W(8.1f,-.24f,-15.8f),W(4.1f,-6.5f,-25.0f),21,true);
          C("09_Forward_Second_Bench",W(-1.49f,-.24f,-7.88f),W(-2.4f,5.2f,-31f),20,true);
          C("10_The_Fold_And_Lower_Floor",W(1.70f,-.24f,-14.62f),W(-3.85f,-5.2f,-23.86f),21,true);
          C("11_The_Fold_At_First_Glance",W(-1.50f,0,-4.73f),W(0f,.15f,-21.0f),19,true);
          C("12_Oblique_Reading_The_Floor",W(-10.7f,-.24f,-14f),W(3.2f,-3.6f,-26.2f),21,true);
          C("13_Down_The_Fold_From_And_Below_The_Desk",W(-1.92f,-.24f,-16.15f),W(-5.53f,-4.6f,-21.4f),21,true);
          C("14_Both_Lamps_In_Your_Normal_Return",W(-8.26f,-.24f,-13.34f),W(.5f,4.70f,2.86f),21,true);
          C("15_Peeled_Card_On_The_Old_Model_Cut",W(-13.3f,-.24f,-12.06f),W(-1.56f,2.70f,-.06f),21,true);
          C("16_Through_Side_Of_The_Same_Workroom",W(8.20f,-.24f,-11.58f),W(1.6f,1.61f,-1.81f),21,true);
          C("17_Turn_To_The_Actual_East_Court",ModelCityBeyond.OutFeet,W(33f,11.2f,15.2f),21,true);
          C("18_Court_From_Off_Axis",W(8.20f,-.24f,-11.58f),W(33f,7.1f,21.3f),21,true);
          C("19_Same_Red_Door_After_Turning_Away",W(8.20f,-.24f,-11.58f),W(-1.6f,1.48f,-4.72f),21,true);
          EditorApplication.Exit(0);
       }catch(Exception e){File.WriteAllText(Path.Combine(qa,"preview-failure.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(85);}
    }
}
