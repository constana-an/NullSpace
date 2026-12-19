using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ModelCityLineFromDoorCapture {
  static Vector3 W(float x,float y,float z)=>ModelCityBeyond.W(x,y,z);
  public static void Preview(){
    string qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");
    try{
      bool old=Environment.GetCommandLineArgs().Contains("-p3a-old");
      var s=EditorSceneManager.OpenScene(old?"Assets/P3ABaselineQA.unity":"Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
      var l=s.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<ModelCityQ056>(true)).Single();
      string outdir=Path.Combine(qa,old?"draft-before":"draft-after");Directory.CreateDirectory(outdir);
      l.Initialize(true);
      void C(string n,Vector3 at,Vector3 look,int anchor){
       var st=new ModelCityQ056.State{
        anchor=anchor,
        glass=JsonUtility.ToJson(new ModelCityQ05.Layout{left=ModelCityQ05.Plate.Stair,right=ModelCityQ05.Plate.Span,visitNorth=true,lastBank=1}),
        sun=JsonUtility.ToJson(new ModelCityQ06.Record{angle=ModelCityQ06.Detent.Low,bank=1,crossed=true}),
        north=new ModelCityNorthGallery.Record{visited=true,released=true,crossed=true,notch=1},
        desk=new ModelCityDesk.Record{crease=2,passed=true},
        cargo=new ModelCityCargo.Record{shelf=2,entered=true,passed=true},
        exhibit=new ModelCityExhibit.Record{visited=true,owned=7,installed=7,paired=true,exited=true},
        beyond=new ModelCityBeyond.Record{visited=true,open=true,crossed=anchor>=20,finished=anchor>=21}};
       if(!l.Load(JsonUtility.ToJson(st)))throw new Exception("bad state "+n);
       l.glass.player.enabled=false;l.Body.position=at;l.RefreshCargoLabels();
       var c=l.Eyes;var e=at+Vector3.up*1.65f;
       c.transform.SetPositionAndRotation(e,Quaternion.LookRotation(look-e));c.fieldOfView=64;
       var rt=new RenderTexture(1120,630,24,RenderTextureFormat.ARGB32){antiAliasing=4};rt.Create();
       c.targetTexture=rt;c.Render();c.Render();RenderTexture.active=rt;
       var t=new Texture2D(1120,630,TextureFormat.RGB24,false);t.ReadPixels(new Rect(0,0,1120,630),0,0,false);t.Apply();
       File.WriteAllBytes(Path.Combine(outdir,n+".jpg"),t.EncodeToJPG(93));
       File.AppendAllText(Path.Combine(outdir,"framing.txt"),$"{n}: native camera design fixture at {e:F3} towards {look:F3}, FOV 64.\n");
       c.targetTexture=null;RenderTexture.active=null;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(t);l.glass.player.enabled=true;
      }
      C("01_opened_red_frame",W(-1.62f,0,-4.36f),W(-1.57f,1.04f,-12f),19);
      C("02_first_steps_on_the_mat",W(-1.59f,-.24f,-7.14f),W(-.33f,.43f,-12.14f),20);
      C("03_tip_and_actual_plan",W(-4.64f,-.24f,-10.18f),W(.26f,.07f,-11.30f),20);
      C("04_unchanged_room_after_turn",ModelCityBeyond.OutFeet,W(1.14f,2.47f,-.51f),21);
      C("05_offset_inspection_of_the_same_old_room",W(-13.22f,-.24f,-12.32f),W(-1.35f,2.20f,-.07f),21);
      C("06_held_sheet_above_the_stool",W(-1.94f,-.24f,-16.12f),W(-5.88f,-4.3f,-22.04f),21);
      EditorApplication.Exit(0);
    }catch(Exception e){File.WriteAllText(Path.Combine(qa,"p3a-preview-failure.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(88);}
  }
}
