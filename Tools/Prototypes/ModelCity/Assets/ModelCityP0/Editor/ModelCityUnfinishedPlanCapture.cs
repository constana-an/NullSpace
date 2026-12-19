using System;
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ModelCityUnfinishedPlanCapture {
    public static void Review(){
       var q=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");
       try {
          bool old=Environment.GetCommandLineArgs().Contains("-p3r-before");
          var s=EditorSceneManager.OpenScene(old?"Assets/P3RPlanQA.unity":"Assets/ModelCityP0/ModelCity_P0.unity");
          var p=s.GetRootGameObjects().SelectMany(n=>n.GetComponentsInChildren<ModelCityP0>(true)).Single();
          var outDir=Path.Combine(q,old?"p3r-before":"candidate");Directory.CreateDirectory(outDir);
          p.Initialize(true);
          string csv="file,state,feet,target,field of view\n";
          void C(string name,int stage,Vector3 f,Vector3 aim,int zone=1){
             if(!p.TestLoad(JsonUtility.ToJson(new ModelCityP0.Progress{stage=stage,at=zone==0?"studio":stage>=8?"penW":"entry"}))||p.Zone!=zone)
                 throw new Exception("invalid state for matched pose "+name);
             var cam=p.playerCamera;var eye=f+Vector3.up*1.65f;
             p.player.enabled=false;p.Body.position=f;
             cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye));
             if(cam.fieldOfView!=64)throw new Exception("real field of view changed");
             var rt=new RenderTexture(1000,562,24,RenderTextureFormat.ARGB32){antiAliasing=4};rt.Create();
             cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
             var im=new Texture2D(1000,562,TextureFormat.RGB24,false);
             im.ReadPixels(new Rect(0,0,1000,562),0,0);im.Apply();
             File.WriteAllBytes(Path.Combine(outDir,name+".jpg"),im.EncodeToJPG(95));
             cam.targetTexture=null;RenderTexture.active=null;rt.Release();UnityEngine.Object.DestroyImmediate(im);p.player.enabled=true;
             csv+=FormattableString.Invariant($"{name},{stage},{f:F4},{aim:F4},{cam.fieldOfView:F2}\n");
          }
          C("01_main_table",0,V(-36.05f,0,1.18f),V(-36.14f,1.02f,2.25f),0);
          C("02_desk_torn_proof",9,V(-35.30f,0,1.32f),V(-35.315f,1.03f,2.325f),0);
          C("03_step_out",1,V(23.87f,0,18.04f),V(28.80f,.75f,18.11f));
          C("04_roof_closed",7,V(50.79f,2.70f,27.45f),V(51.63f,6.78f,36.08f));
          C("05_roof_open",8,V(50.79f,2.70f,27.45f),V(51.63f,6.78f,36.08f));
          C("06_descend_into_city",8,V(62.87f,2.70f,31.10f),V(81.92f,.67f,31.11f));
          C("07_gap_keeps_the_cut",8,V(72.81f,0,31.04f),V(78.64f,-2.12f,31.12f));
          C("08_pencil_takes_the_cut",10,V(72.81f,0,31.04f),V(78.64f,-2.12f,31.12f));
          C("09_walk_off_the_pencil",10,V(81.68f,0,31.02f),V(86.63f,1.07f,31.0f));
          C("10_look_back_center",10,V(84.90f,0,31.03f),V(75.9f,-2.05f,31.1f));
          C("11_look_back_offset",10,V(84.68f,0,30.58f),V(77.18f,-1.76f,31.21f));
          File.WriteAllText(Path.Combine(outDir,"poses.csv"),csv);
          EditorApplication.Exit(0);
       }catch(Exception e){File.WriteAllText(Path.Combine(q,"p3r-photo-fail.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(93);}
    }
    static Vector3 V(float x,float y,float z)=>new(x,y,z);
}
